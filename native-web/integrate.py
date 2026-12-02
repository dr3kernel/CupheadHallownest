"""Stage or apply the source overlay, without starting Unity."""

import argparse
from pathlib import Path
import subprocess
import sys
import json
import re


def compile_overlay(source, stage, unity):
    compiler = unity / "Editor/Data/Tools/Roslyn/csc.exe"
    if not compiler.is_file():
        raise ValueError("Unity Roslyn compiler missing")
    responses = []
    for candidate in (source / "Temp").glob("UnityTempFile-*"):
        try:
            lines = candidate.read_text(encoding="utf-8-sig").splitlines()
        except FileNotFoundError:
            continue
        if len(lines) >= 2 and lines[1] == "/out:Temp/Assembly-CSharp.dll":
            responses.append(lines)
    if len(responses) != 1:
        raise ValueError("Expected one Assembly-CSharp compiler response in the source Temp directory")

    manifest = json.loads((stage / "source-manifest.json").read_text(encoding="utf-8"))
    overlay = {entry["Path"]: stage / entry["Path"] for entry in manifest}
    response = []
    for line in responses[0]:
        if not line or line.startswith(("/out:", "/debug:")):
            continue
        if re.match(r"^/define:UNITY_EDITOR($|_)", line):
            continue
        if re.match(r"^/(target|unsafe|optimize|nostdlib|preferreduilang|langversion|define)(?:$|[:+\-])", line):
            response.append(line)
            continue
        if line.startswith("/reference:"):
            path = source / line.removeprefix("/reference:").strip('"')
            response.append(f'/reference:"{path}"')
            continue
        relative = line.strip('"').replace("\\", "/")
        if not relative.endswith(".cs") or Path(relative).is_absolute():
            raise ValueError(f"Unexpected compiler response entry: {line}")
        response.append(f'"{overlay.pop(relative, source / relative)}"')
    for path, absolute in sorted(overlay.items()):
        if "CupheadStatic/" not in path:
            raise ValueError(f"Host source is absent from the compiler response: {path}")
        response.append(f'"{absolute}"')
    response += [
        f'/out:"{stage / "Assembly-CSharp.dll"}"',
        f'/errorlog:"{stage / "compile.sarif"}"',
    ]
    rsp = stage / "compile.rsp"
    rsp.write_text("\n".join(response) + "\n", encoding="utf-8-sig")
    log = stage / "compile.log"
    with log.open("wb") as output:
        result = subprocess.run([str(compiler), "/noconfig", "/nologo", f"@{rsp}"],
                                cwd=stage, stdout=output, stderr=subprocess.STDOUT)
    if result.returncode:
        for line in log.read_text(encoding="utf-8", errors="replace").splitlines():
            if "error " in line:
                print(line, file=sys.stderr)
        raise ValueError(f"Static player C# compilation failed ({result.returncode}). See {log}")
    print("Static player C# compilation passed.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    stage = commands.add_parser("stage")
    stage.add_argument("source", type=Path)
    stage.add_argument("destination", type=Path)
    stage.add_argument("--unity", type=Path, help="Validate the overlay with Unity's standalone C# compiler")
    apply = commands.add_parser("apply")
    apply.add_argument("source", type=Path)
    apply.add_argument("destination", type=Path)
    args = parser.parse_args()

    repo = Path(__file__).resolve().parents[1]
    tool = repo / "native-web/StaticIntegration/StaticIntegration.csproj"
    source = args.source.absolute()
    destination = args.destination.absolute()
    subprocess.run(["dotnet", "run", "--project", str(tool), "--", args.command,
                    str(repo), str(source), str(destination)], check=True)
    if args.command == "stage" and args.unity:
        compile_overlay(source, destination, args.unity.resolve())
        subprocess.run(["dotnet", "run", "--project", str(tool), "--", "verify",
                        str(destination / "Assembly-CSharp.dll")], check=True)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
