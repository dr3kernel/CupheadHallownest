"""Apply and validate the campaign changes on an isolated, already integrated Pass 7 copy."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys

from inventory import EXPECTED_SCENES, ORDER_BASELINE, read_settings
from prepare import HERE, WORK, assert_unity_idle, build
from structural import (
    VIDEOS, clear_embedded_video, heart_ring_wavs, patch_heart_ring_diagnostics, patch_save,
    prove_video_duplicates, unity_guid,
)

SCENES = "Assets/Scenes/"
SCRIPTS = "Assets/Scripts/Assembly-CSharp/"
PARRY_SOURCES = ("AnimationBank.cs", "ParryPresentationRules.cs")
TRANSITIONS = (
    ("City/Ruins1_04", "4989", ("Room_nailmsith", "left1"), ("Room_nailsmith", "left1")),
    ("Crossroads/Crossroads_01", "5356", ("bot1", "Town"), ("Town", "bot1")),
    ("Crossroads/Crossroads_21", "5741", ("Crossroads_22", "bot2"), ("Crossroads_22", "bot1")),
    ("Deepnest/Deepnest_East_03", "3733", ("Deepnest_east_07", "bot2"), ("Deepnest_East_07", "bot2")),
    ("Dream/Dream_Backer_Shrine", "1167", ("0.", "left1"), ("", "")),
    ("Fungus/Fungus3_44", "5369", ("Room_Fung_Shaman", "left1"), ("Room_Fungus_Shaman", "left1")),
    ("Room_Final_Boss_Core", "2685", ("Room_Final_Boss_atrium", "right1"), ("Room_Final_Boss_Atrium", "right1")),
    ("Town", "4319", ("Grimm_Tent", "left1"), ("Grimm_Main_Tent", "left1")),
)
SAVE_PLUGIN = "Assets/Plugins/WebGL/HorizonSaveSync.jslib"


def parry_source(name, current):
    prefix = "#define CUPHEAD_STATIC\n"
    if not current.startswith(prefix):
        raise ValueError(f"Expected the static runtime source for {name}.")
    return prefix + (HERE.parent.parent / "src" / name).read_text(encoding="utf-8-sig")


MEDIA = {"atlas_equip_icons": (".png", 111), "atlas_player": (".png", 2392),
         "atlas_playerfx": (".png", 79), "atlas_weaponcharms_dlc": (".png", 519),
         "audio": (".wav", 176), "hud": (".png", 36)}


def exactly_once(text, before, after):
    if text.count(before) != 1:
        raise ValueError("Pass 7 patch anchor changed: " + before[:96].strip())
    return text.replace(before, after, 1)


def patch_transition(text, component_id, guid, before, after):
    pattern = re.compile(rf"(?m)^--- !u!114 &{component_id}\n[\s\S]*?(?=^--- !u!|\Z)")
    match = pattern.search(text)
    if not match or f"guid: {guid}," not in match[0]:
        raise ValueError(f"Missing TransitionPoint {component_id}")
    def fields(values):
        target, gate = values
        return f"  targetScene:{' ' + target if target else ''}\n  entryPoint:{' ' + gate if gate else ''}\n"
    replacement = exactly_once(match[0], fields(before), fields(after))
    return text[:match.start()] + replacement + text[match.end():]


def patch_edit_mesh_cleanup(text):
    if "\tprivate static void DestroyOwnedMesh(Mesh value)\n" in text:
        return text
    for name in ("mesh", "meshColliderMesh"):
        text = exactly_once(text, f"\t\t\tObject.Destroy({name});\n", f"\t\t\tDestroyOwnedMesh({name});\n")
    helper = (
        "\tprivate static void DestroyOwnedMesh(Mesh value)\n\t{\n"
        "#if UNITY_EDITOR\n"
        "\t\tif (!Application.isPlaying)\n\t\t{\n"
        "\t\t\tif (!UnityEditor.EditorUtility.IsPersistent(value)) Object.DestroyImmediate(value);\n"
        "\t\t\treturn;\n\t\t}\n"
        "#endif\n"
        "\t\tObject.Destroy(value);\n\t}\n\n"
    )
    return exactly_once(text, "\tpublic override void Build()\n", helper + "\tpublic override void Build()\n")


def patch_persistent_asset_guard(text):
    guard = "\t\t\tif (!Application.isPlaying && UnityEditor.EditorUtility.IsPersistent(obj)) return;\n"
    if guard in text:
        return text
    call = "\t\t\tObject.DestroyImmediate(obj);\n"
    return exactly_once(text, call, "#if UNITY_EDITOR\n" + guard + "#endif\n" + call)


def copy_snapshot(source, run, reuse_cache):
    if source in run.parents or run in source.parents or source == run:
        raise ValueError("Source and run must be in separate directory trees.")
    if not (source / "ProjectSettings/ProjectVersion.txt").is_file():
        raise ValueError("Expected a Unity snapshot.")
    if reuse_cache and (source / "ProjectSettings/ProjectVersion.txt").read_text().splitlines()[0] != "m_EditorVersion: 2020.2.2f1":
        raise ValueError("The cache must come from the Pass 7 Unity editor version.")
    run.mkdir(parents=True)
    folders = ("Assets", "Packages", "ProjectSettings") + (("Library",) if reuse_cache else ())
    for folder in folders:
        log = run / f"copy-{folder}.log"
        options = ["/E", "/MT:16", "/XJ", "/R:1", "/W:1", "/NP", "/NFL", "/NDL", f"/LOG:{log}"]
        if folder == "Library":
            options += ["/XD", "TempArtifacts", "PlayerDataCache", "ProcessService", "PackageManager",
                        "/XF", "*-lock", "*.lock", "LastBuild.buildreport"]
        result = subprocess.run(["robocopy.exe", str(source / folder), str(run / "Project" / folder), *options])
        if result.returncode >= 8:
            raise ValueError(f"Snapshot copy failed for {folder}. See {log}.")
        print(f"Copied {folder}.", flush=True)


def configure(run, video_evidence=None, cuphead_data=None):
    if run.parent != WORK.resolve() or run.resolve() != run:
        raise ValueError("Expected a disposable run under the local campaign-runs directory.")
    project = run / "Project"
    if project.resolve() != project or (project / "Assets").resolve() != project / "Assets":
        raise ValueError("The disposable project may not be redirected.")
    for folder in ("Assets", "Packages", "ProjectSettings"):
        if not (project / folder).is_dir():
            raise ValueError(f"Snapshot copy is incomplete: {folder}")
    marker = run / "pass7-patches.json"
    if marker.exists():
        raise ValueError("Pass 7 campaign changes are already staged. Use --build-only to compile.")
    media = project / "Assets/Resources/CupheadHallownest"
    media_counts = {group: sum(1 for item in (media / group).rglob("*" + suffix) if item.is_file())
                    for group, (suffix, _) in MEDIA.items()}
    if media_counts != {group: count for group, (_, count) in MEDIA.items()}:
        raise ValueError(f"Unexpected Pass 7 media inventory: {media_counts}")
    for path in (SCRIPTS + "CupheadStatic/StaticRuntime.cs", SCRIPTS + "CupheadStatic/ModEntry.cs",
                 "Assets/Scripts/HorizonWebGLBootstrap.cs"):
        if not (project / path).is_file():
            raise ValueError(f"Missing existing Pass 7 integration: {path}")

    entries = read_settings((project / "ProjectSettings/EditorBuildSettings.asset").read_bytes())
    scenes = [path for path, enabled, _ in entries if enabled]
    scene_bytes = ("\n".join(scenes) + "\n").encode()
    if (len(scenes) != EXPECTED_SCENES or sha256(scene_bytes).hexdigest() != ORDER_BASELINE.read_text().strip()
            or not all((project / path).is_file() for path in scenes)):
        raise ValueError("The Pass 7 copy does not match the 501 original scene paths and order.")

    changes = {}
    def stage(path, transform):
        target = project / path
        if target.resolve() != target:
            raise ValueError(f"Redirected patch path: {path}")
        data = target.read_bytes()
        text = data.decode("utf-8-sig").replace("\r\n", "\n")
        rewritten = transform(text)
        if b"\r\n" in data:
            rewritten = rewritten.replace("\n", "\r\n")
        changes[path] = rewritten.encode("utf-8-sig" if data.startswith(b"\xef\xbb\xbf") else "utf-8")

    guid = re.search(r"(?m)^guid: ([0-9a-f]{32})", (project / (SCRIPTS + "TransitionPoint.cs.meta")).read_text())[1]
    for scene, component, old, new in TRANSITIONS:
        stage(SCENES + scene + ".unity", lambda text: patch_transition(text, component, guid, old, new))

    def fix_config_component(text):
        pattern = re.compile(r"(?m)^--- !u!114 &364\n[\s\S]*?(?=^--- !u!|\Z)")
        match = pattern.search(text)
        if not match or "guid: a7d7d5b18e322b2332606cc42e6d42c1," not in match[0]:
            raise ValueError("Pre_Menu_Intro ConfigManager component did not match Pass 7.")
        return exactly_once(pattern.sub("", text, count=1), "  - component: {fileID: 364}\n", "")
    stage(SCENES + "Pre_Menu_Intro.unity", fix_config_component)
    stage(SCRIPTS + "tk2dSprite.cs", patch_edit_mesh_cleanup)
    stage(SCRIPTS + "tk2dUtil.cs", patch_persistent_asset_guard)
    stage(SCRIPTS + "DesktopPlatform.cs", patch_save)
    for name in PARRY_SOURCES:
        stage(SCRIPTS + "CupheadStatic/" + name, lambda text: parry_source(name, text))
    stage(SCRIPTS + "CupheadStatic/CupheadAudioSystem.cs", patch_heart_ring_diagnostics)

    stage(SCRIPTS + "PlayMakerUnity2DProxy.cs", lambda text: exactly_once(text,
        "\tpublic void Start()\n\t{\n",
        "\tpublic void Start()\n\t{\n#if UNITY_WEBGL && !UNITY_EDITOR\n"
        "\t\tHorizonWebGLBootstrap.EnsurePlayMakerUnity2D();\n#endif\n"))
    stage(SCRIPTS + "PlayMakerUnity2d.cs", lambda text: exactly_once(text,
        "\t\tfsmProxy = GetComponent<PlayMakerFSM>();",
        "#if UNITY_WEBGL && !UNITY_EDITOR\n\t\tif (fsmProxy != null) return;\n#endif\n"
        "\t\tfsmProxy = GetComponent<PlayMakerFSM>();"))
    stage(SCRIPTS + "CinematicVideoPlayer.cs", lambda text: exactly_once(text,
        "\t\treturn new XB1CinematicVideoPlayer(config);",
        "#if UNITY_WEBGL && !UNITY_EDITOR\n\t\treturn new HorizonWebGLVideoPlayer(config);\n#else\n"
        "\t\treturn new XB1CinematicVideoPlayer(config);\n#endif"))
    stage("Assets/Scripts/HorizonWebGLBootstrap.cs", lambda _: (HERE.parent / "HorizonWebGLBootstrap.cs").read_text(encoding="utf-8"))

    destination = project / "Assets/StreamingAssets/Cinematics"
    additions = {SCRIPTS + "HorizonWebGLVideoPlayer.cs": HERE / "HorizonWebGLVideoPlayer.cs",
                 "Assets/Editor/HorizonCampaignBuild.cs": HERE / "HorizonCampaignBuild.cs",
                 SAVE_PLUGIN: HERE / "HorizonSaveSync.jslib"}
    for filename in VIDEOS:
        relative = f"Assets/StreamingAssets/Cinematics/{filename}.webm"
        additions[relative] = project / f"Assets/VideoClip/{filename}.webm"
    proof = {}
    if video_evidence is not None:
        proof = prove_video_duplicates(video_evidence, project)
        script_guid = unity_guid(project / (SCRIPTS + "CinematicVideoReference.cs.meta"))
        for name in proof:
            clip_guid = unity_guid(project / f"Assets/VideoClip/{name}.webm.meta")
            stage(f"Assets/MonoBehaviour/{name}.asset",
                  lambda text: clear_embedded_video(text, clip_guid, script_guid, name))
    if destination.exists() or any((project / path).exists() for path in additions):
        raise ValueError("An output file already exists. Use a fresh copy or --build-only.")
    if any(not original.is_file() for original in additions.values()):
        raise ValueError("An input for the local video or build overlay is missing.")
    audio = {} if cuphead_data is None else {
        f"Assets/Resources/CupheadHallownest/audio/{name}": data
        for name, data in heart_ring_wavs(cuphead_data).items()
    }
    if any((project / path).exists() for path in audio):
        raise ValueError("A Heart Ring destination already exists.")
    if any((project / path).resolve() != project / path for path in (*additions, *audio)):
        raise ValueError("An overlay output path is redirected.")

    for path, data in changes.items():
        (project / path).write_bytes(data)
    for path, original in additions.items():
        output = project / path
        output.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(original, output)
    for path, data in audio.items():
        (project / path).write_bytes(data)
    (run / "scenes.txt").write_bytes(scene_bytes)
    marker.write_text(json.dumps({"media": media_counts, "modified": sorted(changes),
                                  "added": sorted((*additions, *audio)), "sceneCount": len(scenes),
                                  "heartRingAudio": {path: sha256(data).hexdigest() for path, data in audio.items()},
                                  "videoDuplicateProof": proof}, indent=2) + "\n")
    print(f"Pass 7 media verified. Staged {len(changes)} edits for {len(scenes)} scenes.", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run")
    parser.add_argument("--snapshot", type=Path)
    parser.add_argument("--reuse-cache", action="store_true")
    parser.add_argument("--unity", type=Path)
    parser.add_argument("--build-only", action="store_true")
    parser.add_argument("--attempt", help="Keep the new player and log in a separate named attempt.")
    parser.add_argument("--scripts-only-from", help="Copy a clean attempt and ask Unity to build only scripts.")
    parser.add_argument("--video-evidence", type=Path,
                        help="Prove duplication using the baseline Player directory before clearing embedded clip references.")
    parser.add_argument("--cuphead-data", type=Path, help="Import the verified Heart Ring clips from local Cuphead_Data.")
    args = parser.parse_args()
    if not re.fullmatch(r"[a-z0-9-]+", args.run):
        parser.error("Invalid campaign run name.")
    if args.attempt and (not args.build_only or not re.fullmatch(r"[a-z0-9-]+", args.attempt)):
        parser.error("--attempt requires --build-only and a lowercase identifier.")
    if args.scripts_only_from and (not args.attempt or args.scripts_only_from == args.attempt or
                                  not re.fullmatch(r"[a-z0-9-]+", args.scripts_only_from)):
        parser.error("--scripts-only-from requires distinct lowercase identifiers for the base and new attempt.")
    if args.build_only and args.unity is None:
        parser.error("--build-only requires --unity.")
    if args.reuse_cache and args.snapshot is None or args.build_only and args.snapshot:
        parser.error("Use --reuse-cache with --snapshot and prepare the copy before using --build-only.")
    if args.build_only and (args.video_evidence or args.cuphead_data):
        parser.error("--video-evidence and --cuphead-data require configuring a fresh WebGL copy.")
    try:
        run = WORK.resolve() / args.run
        if args.build_only:
            if not (run / "pass7-patches.json").is_file():
                raise ValueError("Run was not prepared with the Pass 7 overlay.")
            if args.attempt:
                assert_unity_idle()
                project = run / "Project"
                targets = (project / (SCRIPTS + "tk2dSprite.cs"), project / (SCRIPTS + "tk2dUtil.cs"),
                           project / (SCRIPTS + "DesktopPlatform.cs"), project / "Assets/Editor/HorizonCampaignBuild.cs",
                           project / "Assets/Scripts/HorizonWebGLBootstrap.cs", project / SAVE_PLUGIN)
                parry = tuple(project / (SCRIPTS + "CupheadStatic/" + name) for name in PARRY_SOURCES)
                if any(target.resolve() != target for target in targets + parry):
                    raise ValueError("Retry patch paths may not be redirected.")
                mesh, utilities, desktop, method, bootstrap, save_plugin = targets
                for target, patch in ((mesh, patch_edit_mesh_cleanup), (utilities, patch_persistent_asset_guard),
                                      (desktop, patch_save)):
                    original = target.read_text(encoding="utf-8-sig")
                    updated = patch(original)
                    if updated != original:
                        target.write_text(updated, encoding="utf-8")
                for target in parry:
                    current = target.read_text(encoding="utf-8-sig")
                    updated = parry_source(target.name, current)
                    if updated != current:
                        target.write_text(updated, encoding="utf-8")
                shutil.copyfile(HERE / method.name, method)
                shutil.copyfile(HERE.parent / bootstrap.name, bootstrap)
                save_plugin.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(HERE / save_plugin.name, save_plugin)
        else:
            assert_unity_idle()
            if args.snapshot:
                copy_snapshot(args.snapshot.resolve(strict=True), run, args.reuse_cache)
            configure(run, args.video_evidence.resolve(strict=True) if args.video_evidence else None,
                      args.cuphead_data.resolve(strict=True) if args.cuphead_data else None)
        if args.unity:
            editor = args.unity.resolve(strict=True) / "Editor/Unity.exe"
            if not editor.is_file() or not (editor.parent / "Data/PlaybackEngines/WebGLSupport").is_dir():
                raise ValueError("Unity WebGL module not found.")
            build(editor, run, args.attempt, args.scripts_only_from)
    except (OSError, ValueError) as error:
        sys.exit(str(error))


if __name__ == "__main__":
    main()
