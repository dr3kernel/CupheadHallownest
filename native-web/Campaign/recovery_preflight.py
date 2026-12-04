"""Prepare and attest the structural overlay in a disposable Pass 7 clone."""

import argparse
from hashlib import file_digest, sha256
import json
from pathlib import Path
import re
import sys

from inventory import EXPECTED_SCENES, ORDER_BASELINE, read_settings
from pass7 import HERE, SAVE_PLUGIN, SCRIPTS, WORK, assert_unity_idle, copy_snapshot
from structural import (
    clear_embedded_video, heart_ring_wavs, patch_heart_ring_diagnostics, patch_save,
    prove_video_duplicates, unity_guid,
)


def digest(path):
    with path.open("rb") as stream:
        return file_digest(stream, "sha256").hexdigest()


def prepare(source, run, cuphead_data):
    project = run / "Project"
    base = source / "Project"
    player_attempt = source / "Attempts/scripts-05"
    baseline = json.loads((player_attempt / "build-status.json").read_text(encoding="utf-8-sig"))
    if (baseline["result"], baseline["scenes"], baseline["errors"]) != ("Succeeded", EXPECTED_SCENES, 0):
        raise ValueError("Expected a successful scripts-05 baseline with 501 scenes and zero errors.")
    if project.resolve() != project or any(not (project / folder).is_dir() for folder in ("Assets", "Packages", "ProjectSettings")):
        raise ValueError("Expected a complete disposable Unity clone.")

    def target(relative):
        path = project / relative
        if path.resolve() != path:
            raise ValueError(f"Redirected path in recovery project: {relative}")
        return path

    entries = read_settings(target("ProjectSettings/EditorBuildSettings.asset").read_bytes())
    scenes = [path for path, enabled, _ in entries if enabled]
    scene_bytes = ("\n".join(scenes) + "\n").encode()
    order = sha256(scene_bytes).hexdigest()
    if (len(scenes) != EXPECTED_SCENES or order != ORDER_BASELINE.read_text().strip()
            or scene_bytes != (source / "scenes.txt").read_bytes()
            or not all(target(path).is_file() for path in scenes)):
        raise ValueError("The clone does not match the original campaign scene order.")

    mutations = {}

    def patch(relative, transform):
        data = target(relative).read_bytes()
        rewritten = transform(data.decode("utf-8-sig").replace("\r\n", "\n"))
        if transform(rewritten) != rewritten:
            raise ValueError(f"Non-idempotent transformation: {relative}")
        if b"\r\n" in data:
            rewritten = rewritten.replace("\n", "\r\n")
        mutations[relative] = rewritten.encode("utf-8-sig" if data.startswith(b"\xef\xbb\xbf") else "utf-8")

    patch(SCRIPTS + "DesktopPlatform.cs", patch_save)
    patch(SCRIPTS + "CupheadStatic/CupheadAudioSystem.cs", patch_heart_ring_diagnostics)
    mutations["Assets/Scripts/HorizonWebGLBootstrap.cs"] = (HERE.parent / "HorizonWebGLBootstrap.cs").read_bytes()
    mutations[SAVE_PLUGIN] = (HERE / "HorizonSaveSync.jslib").read_bytes()

    proof = prove_video_duplicates(player_attempt / "Player", project)
    video_script = unity_guid(target(SCRIPTS + "CinematicVideoReference.cs.meta"))
    for name, record in proof.items():
        if digest(target(f"Assets/StreamingAssets/Cinematics/{name}.webm")) != record["sha256"]:
            raise ValueError(f"StreamingAssets WebM differs from scripts-05: {name}.")
        guid = unity_guid(target(f"Assets/VideoClip/{name}.webm.meta"))
        patch(f"Assets/MonoBehaviour/{name}.asset",
              lambda text: clear_embedded_video(text, guid, video_script, name))

    audio = {
        f"Assets/Resources/CupheadHallownest/audio/{name}": data
        for name, data in heart_ring_wavs(cuphead_data).items()
    }
    for relative, data in audio.items():
        path = target(relative)
        if path.exists() and path.read_bytes() != data:
            raise ValueError(f"An existing audio asset differs from the verified clip: {relative}.")
    mutations.update(audio)

    controller = "Assets/AnimatorController/Remasker.controller"
    remasker_guid = unity_guid(target(controller + ".meta"))
    if "m_AnimatorLayers: []" not in target(controller).read_text(encoding="utf-8-sig"):
        raise ValueError("Remasker differs from the verified empty original.")
    unchanged = [controller, controller + ".meta", SCRIPTS + "HorizonWebGLVideoPlayer.cs"]
    for dreamer in ("Hegemol", "Lurien", "Monomon"):
        scene = f"Assets/Scenes/Dream/Dream_Guardian_{dreamer}.unity"
        reference = r"m_Controller: \{fileID: 9100000, guid: " + remasker_guid + r", type: 2\}"
        if not re.search(reference, target(scene).read_text(encoding="utf-8-sig")):
            raise ValueError(f"Original Dreamer Animator reference missing: {dreamer}.")
        unchanged.append(scene)
    preserved_hashes = {path: digest(target(path)) for path in unchanged}
    if any(digest(base / path) != value for path, value in preserved_hashes.items()):
        raise ValueError("Dreamer assets or the WebGL cinematic runtime differ from the original copy.")

    outputs = {relative: target(relative) for relative in mutations}
    for relative, path in outputs.items():
        data = mutations[relative]
        if not path.is_file() or path.read_bytes() != data:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
    actual = {name: digest(path) for name, path in outputs.items()}
    if any(sha256(mutations[name]).hexdigest() != value for name, value in actual.items()):
        raise ValueError("The staged files differ from the validated structural overlay.")
    (run / "scenes.txt").write_bytes(scene_bytes)
    marker = json.loads((source / "pass7-patches.json").read_text(encoding="utf-8-sig"))
    marker["structuralRecovery"] = actual
    (run / "pass7-patches.json").write_text(json.dumps(marker, indent=2) + "\n", encoding="utf-8")
    report = {
        "candidate": run.name,
        "baseline": player_attempt.name,
        "unityInvoked": False,
        "scenes": len(scenes),
        "sceneOrderSha256": order,
        "videoDuplicateProof": proof,
        "heartRingAudio": {path: actual[path] for path in audio},
        "preserved": preserved_hashes,
        "structuralOverlay": actual,
    }
    (run / "structural-preflight.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(f"{len(scenes)} scenes, {len(proof)} verified WebM references, {len(audio)} original Heart Ring clips.")
    print(f"Structural evidence: {run / 'structural-preflight.json'}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run")
    parser.add_argument("--source-run", default="integration-01")
    parser.add_argument("--cuphead-data", type=Path, required=True)
    parser.add_argument("--copy", action="store_true", help="Create the new clone using the existing Unity cache.")
    args = parser.parse_args()
    if args.run == args.source_run or any(not re.fullmatch("[a-z0-9-]+", name)
                                         for name in (args.run, args.source_run)):
        parser.error("Use distinct, simple campaign run names.")
    try:
        root = WORK.resolve()
        source = root / args.source_run
        run = root / args.run
        if run.resolve() != run or source.resolve() != source:
            raise ValueError("Recovery run paths may not be redirected.")
        assert_unity_idle()
        if args.copy:
            copy_snapshot(source / "Project", run, reuse_cache=True)
        prepare(source, run, args.cuphead_data.resolve(strict=True))
    except (OSError, ValueError) as error:
        sys.exit(str(error))


if __name__ == "__main__":
    main()
