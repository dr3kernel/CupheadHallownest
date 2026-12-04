"""Prepare and build a disposable Unity project for the full WebGL campaign."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

from inventory import EXPECTED_SCENES, ORDER_BASELINE, inventory, write_reports

HERE = Path(__file__).resolve().parent
WORK = HERE.parent / "obj/campaign-runs"
MEDIA_KEYS = ("atlas_player", "atlas_weaponcharms_dlc", "atlas_playerfx", "audio", "hud")
UNITY_VERSION = "2020.2.2f1"
TRANSITION_FINDINGS = {"transition-target-not-enabled", "landing-gate-not-declared"}


def reject_links(directory, entries):
    for entry in entries:
        path = Path(directory) / entry
        if path.is_symlink() or path.is_junction():
            raise ValueError(f"Project copy contains a symbolic link or junction: {path}")
    return []


def prepare(source, media, work, diagnostic=False):
    if any(root == work or root in work.parents or work in root.parents for root in (source, media)):
        raise ValueError("The run, source and media must be in separate directory trees.")
    expected_version = f"m_EditorVersion: {UNITY_VERSION}"
    if expected_version not in (source / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8-sig").splitlines():
        raise ValueError(f"Expected a Unity {UNITY_VERSION} source project.")
    for key in MEDIA_KEYS:
        if not any(item.name == key or item.stem == key for item in media.iterdir() if item.suffix != ".meta"):
            raise ValueError(f"Missing local Cuphead resource group: {key}")
    if (source / "Assets/Resources/CupheadHallownest").exists():
        raise ValueError("Use a host snapshot without Cuphead resources. Supply media separately with -Media.")
    if WORK.resolve() != WORK or work.resolve() != work:
        raise ValueError("The run directory cannot be redirected.")

    work.mkdir(parents=True)
    report = inventory(source, EXPECTED_SCENES, ORDER_BASELINE.read_text(encoding="ascii").strip(), progress=True)
    findings = write_reports(report, work)
    if any(not diagnostic or item["code"] not in TRANSITION_FINDINGS for item in findings):
        raise ValueError(f"Campaign preflight failed. See {work / 'inventory.json'}.")
    if findings:
        print("Diagnostic build with unresolved transitions. See inventory.json.", file=sys.stderr)

    project = work / "Project"
    for folder in ("Assets", "Packages", "ProjectSettings"):
        if (source / folder).resolve() != source / folder:
            raise ValueError(f"Source directory is redirected: {folder}")
        shutil.copytree(source / folder, project / folder, ignore=reject_links)
    settings = project / "ProjectSettings/EditorBuildSettings.asset"
    if sha256(settings.read_bytes()).hexdigest() != report["buildSettingsSha256"]:
        raise ValueError("Source scene settings changed during preparation.")
    shutil.copytree(media, project / "Assets/Resources/CupheadHallownest", ignore=reject_links)
    subprocess.run([sys.executable, str(HERE.parent / "integrate.py"), "apply",
                    str(source), str(project)], check=True)
    editor = project / "Assets/Editor"
    editor.mkdir(parents=True, exist_ok=True)
    with (editor / "HorizonCampaignBuild.cs").open("xb") as output:
        output.write((HERE / "HorizonCampaignBuild.cs").read_bytes())
    print(f"Prepared {project}")


def assert_unity_idle():
    state = subprocess.run(
        ["powershell.exe", "-NoProfile", "-NonInteractive", "-Command",
         "if (Get-Process -Name Unity -ErrorAction SilentlyContinue) { 'busy' } else { 'idle' }"],
        check=True, capture_output=True, text=True,
    )
    if state.stdout.strip() != "idle":
        raise ValueError("Unity is already running or its state could not be checked.")


def build(editor, work, attempt=None, scripts_only_from=None):
    import msvcrt

    # The same ignored root is shared by all run names in this workspace.
    with (WORK / "unity.lock").open("a+b") as lock:
        lock.seek(0)
        try:
            msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
        except OSError as error:
            raise ValueError("Another campaign runner holds the Unity launch lock.") from error
        assert_unity_idle()
        output = work
        environment = dict(os.environ)
        environment.pop("HORIZON_CAMPAIGN_ATTEMPT", None)
        environment.pop("HORIZON_CAMPAIGN_SCRIPTS_ONLY", None)
        if attempt:
            output = work / "Attempts" / attempt
            if output.resolve() != output:
                raise ValueError("The attempt directory may not be redirected.")
            output.mkdir(parents=True)
            environment["HORIZON_CAMPAIGN_ATTEMPT"] = attempt
        elif (output / "unity.log").exists():
            raise ValueError("The run already has a Unity log. Use a fresh attempt identifier.")
        if scripts_only_from:
            baseline = work / "Attempts" / scripts_only_from
            if baseline.resolve() != baseline:
                raise ValueError("The baseline attempt directory may not be redirected.")
            base_status = json.loads((baseline / "build-status.json").read_text(encoding="utf-8-sig"))
            if (base_status.get("result") != "Succeeded" or base_status.get("errors") != 0 or
                    base_status.get("scenes") != EXPECTED_SCENES or not (baseline / "Player/index.html").is_file()):
                raise ValueError("A scripts-only attempt needs a clean player for all 501 scenes.")
            shutil.copytree(baseline / "Player", output / "Player", ignore=reject_links)
            environment["HORIZON_CAMPAIGN_SCRIPTS_ONLY"] = "1"
        log = output / "unity.log"
        result = subprocess.run(
            [str(editor), "-batchmode", "-nographics", "-quit", "-buildTarget", "WebGL",
             "-projectPath", str(work / "Project"), "-executeMethod", "HorizonCampaignBuild.Build",
             "-logFile", str(log)],
            env=environment,
            creationflags=subprocess.CREATE_NO_WINDOW,
        )
        status_path = output / "build-status.json"
        if result.returncode or not status_path.is_file():
            raise ValueError(f"Unity failed or did not finish the campaign build. See {log}")
        status = json.loads(status_path.read_text(encoding="utf-8-sig"))
        if (status.get("result") != "Succeeded" or status.get("errors") != 0
                or status.get("scenes") != EXPECTED_SCENES or not (output / "Player/index.html").is_file()):
            raise ValueError(f"Unity did not produce a clean campaign player. See {status_path} and {log}")
        print(f"Local WebGL player at {output / 'Player'}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("media", type=Path)
    parser.add_argument("run")
    parser.add_argument("--unity", type=Path)
    parser.add_argument("--prepare-only", action="store_true")
    parser.add_argument("--diagnostic", action="store_true",
                        help="Build for investigation even with unresolved transition targets or gates.")
    args = parser.parse_args()
    if not args.run or not all(c in "abcdefghijklmnopqrstuvwxyz0123456789-" for c in args.run):
        parser.error("Use a new run name with lowercase ASCII letters, digits or hyphens.")
    if not args.prepare_only and (sys.platform != "win32" or not args.unity):
        parser.error("Supply the Windows Unity editor root with --unity or use --prepare-only.")
    try:
        editor = None
        if not args.prepare_only:
            directory = args.unity.resolve(strict=True) / "Editor"
            editor = directory / "Unity.exe"
            if not editor.is_file() or not (directory / "Data/PlaybackEngines/WebGLSupport").is_dir():
                raise ValueError("Unity or the existing WebGL module is missing.")
            assert_unity_idle()
        work = WORK / args.run
        prepare(args.source.resolve(strict=True), args.media.resolve(strict=True), work, args.diagnostic)
        if editor:
            build(editor, work)
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))


if __name__ == "__main__":
    main()
