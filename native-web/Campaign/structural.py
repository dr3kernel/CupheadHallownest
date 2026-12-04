"""Guarded source and asset overlays for the isolated WebGL campaign."""

from hashlib import file_digest, sha256
from io import BytesIO
import mmap
from pathlib import Path
import re
import struct
import wave


VIDEOS = (
    "Blacksmith", "CharmSlugKiss", "FinalA", "FinalB", "FinalC", "FinalD", "FinalE", "Fountain",
    "Intro", "MaskShatter", "MrMushroom", "Nailsmith", "NailsmithPaint", "Prologue",
    "StagTunnelRun", "Telescope",
)


def patch_save(text):
    for name in ("WriteSaveSlot", "ClearSaveSlot"):
        pattern = re.compile(rf"(?ms)^(\tpublic override void {name}\([^\n]*\n.*?^\t\t\}}\n).*?^\t\}}$")
        matches = list(pattern.finditer(text))
        if len(matches) != 1:
            raise ValueError(f"Expected one DesktopPlatform.{name} method.")
        method = matches[0]
        action = "WriteLocalSaveSlot(slotIndex, bytes)" if name == "WriteSaveSlot" else "ClearLocalSaveSlot(slotIndex)"
        call = (
            "\t\tHorizonWebGLBootstrap.PersistSaveSlot(GetSaveSlotPath(slotIndex, SaveSlotFileNameUsage.Primary),\n"
            "\t\t\tGetSaveSlotPath(slotIndex, SaveSlotFileNameUsage.Backup),\n"
            f"\t\t\t() => {action}, callback);\n"
        )
        old_call = f"\t\tHorizonWebGLBootstrap.PersistSaveSlot(() => {action}, callback);\n"
        if call in method[0]:
            continue
        if old_call in method[0]:
            replaced = method[0].replace(old_call, call, 1)
            text = text[:method.start()] + replaced + text[method.end():]
            continue
        if f"onlineSubsystem.{name}(" not in method[1] or "callback(successful);" not in method[0]:
            raise ValueError(f"Unexpected online dispatch or callback in DesktopPlatform.{name}.")
        result = method[1] + (
            "#if UNITY_WEBGL && !UNITY_EDITOR\n"
            + call +
            "#else\n"
            f"\t\tbool successful = {action};\n"
            "\t\tCoreLoop.InvokeNext(() => callback?.Invoke(successful));\n"
            "#endif\n\t}"
        )
        text = text[:method.start()] + result + text[method.end():]
    if "private bool WriteLocalSaveSlot(" in text:
        return text
    insertion = "\tprivate int GetBackupNumber(string backupPath)\n"
    if text.count(insertion) != 1:
        raise ValueError("Expected DesktopPlatform.GetBackupNumber.")
    return text.replace(insertion, LOCAL_SAVE_METHODS + insertion, 1)


LOCAL_SAVE_METHODS = """	private bool WriteLocalSaveSlot(int slotIndex, byte[] bytes)
	{
		string path = GetSaveSlotPath(slotIndex, SaveSlotFileNameUsage.Primary);
		string temp = path + "." + Guid.NewGuid().ToString("N") + ".new";
		try
		{
			// A failed write or close must never reach Replace or Move.
			using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				file.Write(bytes, 0, bytes.Length);
			}
			if (File.Exists(path))
			{
				string backup = GetSaveSlotPath(slotIndex, SaveSlotFileNameUsage.Backup);
				File.Replace(temp, path, backup + GetBackupNumber(backup));
			}
			else
			{
				File.Move(temp, path);
			}
		}
		catch (Exception error)
		{
			Debug.LogException(error);
			return false;
		}
		finally
		{
			try
			{
				File.Delete(temp);
			}
			catch (Exception error)
			{
				Debug.LogException(error);
			}
		}
		try
		{
			File.WriteAllBytes(path.Replace(".dat", "") + "_1.5.80.11835.dat", bytes);
		}
		catch (Exception error)
		{
			Debug.LogException(error);
		}
		return true;
	}

	private bool ClearLocalSaveSlot(int slotIndex)
	{
		try
		{
			File.Delete(GetSaveSlotPath(slotIndex, SaveSlotFileNameUsage.Primary));
			return true;
		}
		catch (Exception error)
		{
			Debug.LogException(error);
			return false;
		}
	}

"""


def resource_ranges(data):
    magic = b"UnityWebData1.0\0"
    if data[:len(magic)] != magic:
        raise ValueError("Expected uncompressed UnityWebData1.0 Player.data.")
    cursor = len(magic) + 4
    end, = struct.unpack_from("<I", data, len(magic))
    if not cursor <= end <= len(data):
        raise ValueError("Invalid UnityWebData header length.")
    while cursor < end:
        if cursor + 12 > end:
            raise ValueError("Truncated UnityWebData entry.")
        offset, size, name_length = struct.unpack_from("<III", data, cursor)
        cursor += 12
        if cursor + name_length > end or not end <= offset <= offset + size <= len(data):
            raise ValueError("Invalid UnityWebData entry.")
        name = data[cursor:cursor + name_length].decode("utf-8")
        cursor += name_length
        if name.endswith(".resource"):
            yield name, offset, size


def prove_video_duplicates(player, project):
    """Require a full SHA-256 match in an internal archive for each local WebM."""
    with (player / "Build/Player.data").open("rb") as stream, mmap.mmap(stream.fileno(), 0, access=mmap.ACCESS_READ) as data:
        archives = list(resource_ranges(data))
        proof = {}
        for name in VIDEOS:
            file = name + ".webm"
            external = (player / "StreamingAssets/Cinematics" / file).read_bytes()
            digest = sha256(external).hexdigest()
            if not external.startswith(b"\x1a\x45\xdf\xa3") or digest != sha256(
                    (project / "Assets/VideoClip" / file).read_bytes()).hexdigest():
                raise ValueError(f"External and source WebM differ: {file}")
            matches = []
            for archive, start, size in archives:
                end = start + size
                offset = data.find(external[:256], start, end)
                while offset >= 0 and offset + len(external) <= end:
                    if sha256(data[offset:offset + len(external)]).hexdigest() == digest:
                        matches.append({"archive": archive, "offset": offset - start})
                    offset = data.find(external[:256], offset + 1, end)
            if not matches:
                raise ValueError(f"No byte-identical internal WebM found: {file}")
            proof[name] = {"sha256": digest, "bytes": len(external), "internal": matches}
        return proof


def clear_embedded_video(text, clip_guid, script_guid, name):
    old = f"  embeddedVideoClip: {{fileID: 32900000, guid: {clip_guid}, type: 3}}"
    new = "  embeddedVideoClip: {fileID: 0}"
    if not re.search(rf"(?m)^  m_Name: {re.escape(name)}$", text) or not re.search(
            rf"(?m)^  m_Script: \{{fileID: \d+, guid: {script_guid}, type: 3\}}$", text):
        raise ValueError(f"Unexpected CinematicVideoReference for {name}.")
    if text.splitlines().count(new) == 1 and old not in text:
        return text
    if text.splitlines().count(old) != 1:
        raise ValueError(f"Unexpected embedded VideoClip reference for {name}.")
    return text.replace(old, new, 1)


def unity_guid(path):
    match = re.search(r"(?m)^guid: ([0-9a-f]{32})$", Path(path).read_text(encoding="utf-8-sig"))
    if not match:
        raise ValueError(f"Unity GUID missing from {path.name}.")
    return match[1]


HEART_RING_ARCHIVE = "6300cda754505f4ffabefe405b1dfbe8c35bafcfca0cd2a427cde59bcaf98caf"
HEART_RING_CLIPS = {
    "01": (619, "c97e8566c18e92dc04a1141c55324542b6cdf378718b1730674badd1bf1dbe56"),
    "02": (449, "f8e9f0d0ba77a2cd3ebc0fc8ef70954e959717b76a226f27aeb8258400cfdc35"),
}


def heart_ring_wavs(cuphead_data):
    """Decode only the two verified original CharmHealer variations into memory."""
    try:
        import UnityPy
    except ImportError as error:
        raise ValueError("Heart Ring import requires the local UnityPy decoder.") from error
    archive = cuphead_data / "sharedassets8.assets"
    with archive.open("rb") as stream:
        if file_digest(stream, "sha256").hexdigest() != HEART_RING_ARCHIVE:
            raise ValueError("Heart Ring source archive does not match the verified Cuphead release.")
    objects = {obj.path_id: obj for obj in UnityPy.load(str(archive)).objects if obj.type.name == "AudioClip"}
    clips = {}
    for variant, (path_id, digest) in HEART_RING_CLIPS.items():
        original = f"sfx_DLC_Player_CharmHealer_ExtraHeart_{variant}"
        obj = objects.get(path_id)
        if obj is None or obj.peek_name() != original:
            raise ValueError(f"Expected original AudioClip {original} at pathID {path_id}.")
        try:
            data = obj.read().samples[original + ".wav"]
            with wave.open(BytesIO(data), "rb") as audio:
                valid = (audio.getnchannels(), audio.getframerate(), audio.getsampwidth()) == (1, 48000, 2)
        except (KeyError, RuntimeError, OSError, wave.Error) as error:
            raise ValueError(f"Could not decode original AudioClip {original}.") from error
        if not valid or sha256(data).hexdigest() != digest:
            raise ValueError(f"Unexpected decoded audio for {original}.")
        clips[f"sfx_player_charmhealer_extraheart_{variant}.wav"] = data
    return clips


def patch_heart_ring_diagnostics(text):
    obsolete = ', "sfx_player_health_up"'
    old = 'return string.Join(", ", expected.Where(name => !loadedClips.ContainsKey(name)));'
    new = (
        'var missing = expected.Where(name => !loadedClips.ContainsKey(name)).ToList();\n'
        '            if (!variationGroups.ContainsKey("sfx_player_charmhealer_extraheart") &&\n'
        '                !loadedClips.ContainsKey("sfx_player_health_up"))\n'
        '                missing.Add("sfx_player_charmhealer_extraheart");\n'
        '            return string.Join(", ", missing);'
    )
    if new in text:
        return text
    if text.count(old) != 1 or text.count(obsolete) != 1:
        raise ValueError("The Heart Ring diagnostic anchor changed.")
    return text.replace(obsolete, "", 1).replace(old, new, 1)
