"""Run the Athena DLL in a disposable Windows Sandbox or validate its saved logs."""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import time
from uuid import UUID, uuid4
from xml.etree.ElementTree import Element, SubElement, ElementTree

EXCEPTIONS = re.compile(
    r"\b\w*Exception\b|CH_(?:INIT|RUNTIME)_FAILED|"
    r"\[(?:Error|Fatal)\s*:|\b(?:Crash!!!|StackOverflowError)\b",
    re.IGNORECASE,
)
OBSTACLES = {"BreakableObject", "BreakablePoleSimple"}
SANDBOX_ROOT = Path(r"C:\Athena")
EXPECTED_FIELDS = {
    "session": 2, "hero": 12, "obstacle": 8, "fixture": 1, "assert": 2,
    "rendered": 4, "sequence": 4, "super": 4, "dreamnail": 2, "damage": 6, "bossfsm": 4,
}


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def read_log(path):
    if not path.is_file() or path.stat().st_size == 0:
        raise ValueError(f"log ausente ou vazio: {path}")
    return path.read_text(encoding="utf-8-sig", errors="replace")


def verify_logs(bepinex, player, run_id, barrier, extended):
    prefix = f"CH_ATHENA {run_id}|"
    records = []
    malformed = []
    for line in bepinex.splitlines():
        if prefix not in line:
            continue
        kind, *fields = line.split(prefix, 1)[1].split("|")
        if len(fields) != EXPECTED_FIELDS.get(kind):
            malformed.append(line)
        else:
            records.append((kind, fields))
    failures = [line for source in (bepinex, player) for line in source.splitlines() if EXCEPTIONS.search(line)]
    checks = {}
    checks["logs_e_atestacao_da_sessao"] = (
        bool(bepinex.strip() and player.strip()) and
        sum(kind == "session" for kind, _ in records) == 1 and
        f"CH_ATHENA_PLAYER {run_id}" in player and not malformed
    )
    checks["sem_excecoes_ou_erros"] = not failures and not any(
        kind == "assert" and data[1] != "1" for kind, data in records
    )
    checks["fixture_unity"] = ("fixture", ["passed"]) in records
    checks["fixture_projeteis"] = ("fixture", ["projectile passed"]) in records
    for check in (
        "damages_enemy", "unrelated tag rejected", "beam terrain and entity deduplication",
        "beam reaches distinct entities on successive pulses", "ghost terrain and entity deduplication",
        "ghost reaches exposed target", "super II starts", "super II restores only its own state",
        *(f"peashooter EX target {i}" for i in range(1, 6)), "peashooter EX piercing cap",
    ):
        checks[check] = ("assert", [check, "1"]) in records

    heroes = [(i, data) for i, (kind, data) in enumerate(records) if kind == "hero"]
    checks["king_pass_slot3_cuphead_visivel"] = any(
        data[0] == "Tutorial_01" and data[3:5] == ["1", "3"] for _, data in heroes
    )
    checks["slot3_exclusivo"] = bool(heroes) and all(data[4] == "3" for _, data in heroes)
    valid_breaks = []
    for i, (kind, data) in enumerate(records):
        if kind != "obstacle":
            continue
        scene, type_name, name, identity, minimum, maximum, attack, contract = data
        if (scene != "Tutorial_01" or type_name not in OBSTACLES or (barrier != "ANY" and name != barrier) or
                attack != "Nail" or contract != "1"):
            continue
        left, right = float(minimum), float(maximum)
        if not math.isfinite(left) or not math.isfinite(right) or left > right:
            continue
        before = [sample for j, sample in heroes if j < i and sample[0] == scene]
        after = [(j, sample) for j, sample in heroes if j > i and sample[0] == scene]
        if not before or before[-1][3:5] != ["1", "3"] or float(before[-1][1]) >= left:
            continue
        crossing = next((j for j, sample in after if sample[3:5] == ["1", "3"] and
                         float(sample[1]) > right + 0.30), None)
        town = crossing is not None and any(j > crossing and sample[0] == "Town" and
                                             sample[3:5] == ["1", "3"] for j, sample in heroes)
        valid_breaks.append({"index": i, "scene": scene, "name": name, "id": identity,
                             "world_x": [left, right], "crossing_index": crossing, "reached_town": town})
    checks["barreira_nativa_identificada_e_destruida"] = bool(valid_breaks)
    checks["barreira_atravessada_e_dirtmouth_alcancada"] = any(x["reached_town"] for x in valid_breaks)

    for effect, expected in (("muzzle", 0.42), ("impact", 0.48)):
        sequences = [data for kind, data in records if kind == "sequence" and data[0] == effect]
        rendered = [data for kind, data in records if kind == "rendered" and data[0] == effect]
        checks[f"{effect}_sequencia_e_renderer"] = (
            any(abs(float(data[1]) - expected) <= 0.002 and abs(float(data[2]) - expected) <= 0.002 and
                int(data[3]) > 1 for data in sequences)
            and any(abs(float(data[1]) - expected) <= 0.002 and
                    0 < float(data[2]) <= expected + 0.002 and
                    0 < float(data[3]) <= expected * math.sqrt(2) + 0.002 for data in rendered)
        )

    if extended:
        checks["dream_nail_reacao_nativa"] = any(kind == "dreamnail" for kind, _ in records)
        checks["wall_jump_nativo"] = any(sample[3] == "1" and sample[7] == "1" for _, sample in heroes)
        checks["crystal_dash_nativo"] = any(sample[3] == "1" and sample[8] == "1" for _, sample in heroes)
        quake = [index for index, sample in heroes if sample[3] == "1" and sample[9] == "1"]
        checks["quake_progressao"] = bool(quake) and any(
            index > quake[0] and sample[3] == "1" and sample[11] == "1" for index, sample in heroes
        )
        checks["super_em_obstaculo_nativo"] = any(
            kind == "obstacle" and data[1] in OBSTACLES and data[6:] == ["Spell", "1"]
            for kind, data in records
        )
        checks["mecanismo_nativo_de_progressao"] = any(
            kind == "obstacle" and data[1] in {"BridgeLever", "VinePlatformCut"} and data[7] == "1"
            for kind, data in records
        )
        boss_damage = [i for i, (kind, data) in enumerate(records) if kind == "damage" and
                       re.search("false knight|maggot", data[1], re.I)]
        phase = any(kind == "bossfsm" and re.search("stun|stagger|recover|head", data[3], re.I)
                    for kind, data in records)
        checks["false_knight_fase_e_derrota"] = (
            bool(boss_damage) and phase and any(j > boss_damage[0] and sample[10] == "1" for j, sample in heroes)
        )
        for name, reasons in (
            ("f8", {"manual F8"}),
            ("morte", {"death"}),
            ("transicao", {"scene changed", "transition"}),
            ("encerramento", {"application quit"}),
            ("duracao", {"completed"}),
        ):
            checks[f"super_cancelamento_{name}"] = any(
                kind == "super" and data[0] == "stop" and data[2] in reasons and data[3] == "1"
                for kind, data in records
            )

    return {
        "status": "passed" if all(checks.values()) else "failed",
        "scope": "extended" if extended else "kings-pass",
        "checks": checks,
        "obstacles": valid_breaks,
        "exceptions": failures,
        "malformed_records": malformed,
        "runtime_records": len(records),
    }


def script_command(parts):
    def quote(value):
        return "'" + str(value).replace("'", "''") + "'"

    return "& " + " ".join(quote(part) for part in parts)


def run_local_isolated(args):
    if args.dll.name != "CupheadHallownest.dll":
        raise ValueError("informe a DLL de verificação CupheadHallownest.dll")
    evidence = args.output.resolve()
    evidence.mkdir(parents=True, exist_ok=True)
    run_id = uuid4().hex
    dll_hash = sha256(args.dll)
    os.environ["CH_ALLOW_LOCAL_VERIFICATION"] = "1"

    user_saves_dir = Path.home() / "AppData/LocalLow/Team Cherry/Hollow Knight"
    backup_dir = user_saves_dir / "backup_saves" / ("athena_backup_" + run_id)
    if user_saves_dir.is_dir():
        backup_dir.mkdir(parents=True, exist_ok=True)
        for s in user_saves_dir.glob("user*.dat*"):
            shutil.copy2(s, backup_dir)

    try:
        result = {"status": "failed", "run": run_id, "verification_dll_sha256": dll_hash}
        with tempfile.TemporaryDirectory(prefix="athena-local-game-") as directory:
            game = Path(directory) / "game"
            shutil.copytree(args.game, game, ignore=shutil.ignore_patterns(
                "plugins", "config", "LogOutput.log", "auto_start_slot3.txt", "skip_opening_video.txt",
                "userdata", "user*.dat", "user*.dat.bak*",
            ))
            plugin = game / "BepInEx/plugins/CupheadHallownest"
            plugin.mkdir(parents=True, exist_ok=True)
            installed = plugin / args.dll.name
            shutil.copyfile(args.dll, installed)
            (plugin / "asset-root.txt").write_text(str(args.assets.resolve()), encoding="utf-8")

            player = evidence / "Player.log"
            bepinex = evidence / "BepInEx.log"

            print(f"[ATHENA_LOCAL] Executando em ambiente isolado local (Run ID: {run_id})...")
            print("Inicie o jogo no Slot 3 pelo menu.")
            print(f"Em King's Pass, use Peashooter contra a barreira {args.barrier!r}, atravesse e chegue a Dirtmouth.")
            if args.extended:
                print("F11 prepara Super Art. Exercite F8, morte, transição, término normal e saída com Super.")

            process = subprocess.Popen(
                [str(game / "Hollow Knight.exe"), "-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720",
                 "-logFile", str(player), f"--athena-run={run_id}"],
                cwd=game,
            )
            try:
                result["exit_code"] = process.wait(timeout=args.timeout)
            except subprocess.TimeoutExpired:
                result["error"] = "tempo esgotado antes do encerramento do jogo"
            finally:
                if process.poll() is None:
                    process.terminate()
                    process.wait(timeout=30)
                source_log = game / "BepInEx/LogOutput.log"
                if source_log.is_file():
                    shutil.copyfile(source_log, bepinex)

            if "error" not in result and bepinex.is_file() and player.is_file():
                try:
                    result.update(verify_logs(read_log(bepinex), read_log(player), run_id, args.barrier, args.extended))
                except Exception as error:
                    result["error"] = str(error)
            result["sandbox_save_path"] = str(user_saves_dir)
            result["logs"] = {p.name: sha256(p) for p in (bepinex, player) if p.is_file()}

            summary = evidence / "regression.json"
            summary.write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
            print(json.dumps(result, indent=2, ensure_ascii=False))
            return 0 if result.get("status") == "passed" else 1
    finally:
        if backup_dir.is_dir():
            for s in backup_dir.glob("user*.dat*"):
                shutil.copy2(s, user_saves_dir)


def start_sandbox(args):
    if os.name != "nt":
        raise ValueError("o modo launch requer Windows com Windows Sandbox")
    sandbox = Path(os.environ["SystemRoot"]) / "System32" / "WindowsSandbox.exe"
    if not sandbox.is_file():
        return run_local_isolated(args)
    files = (sandbox, args.game / "Hollow Knight.exe", args.game / "BepInEx/core/BepInEx.dll",
             args.assets / "atlas_player", args.python / "python.exe", args.dll)
    missing = [str(item) for item in files if not item.is_file()]
    if missing:
        raise ValueError("dependências ausentes: " + ", ".join(missing))
    if args.dll.name != "CupheadHallownest.dll":
        raise ValueError("informe a DLL de verificação CupheadHallownest.dll")
    evidence = args.output.resolve()
    evidence.mkdir(parents=True, exist_ok=False)
    run_id = uuid4().hex
    dll_hash = sha256(args.dll)

    config = Element("Configuration")
    SubElement(config, "Networking").text = "Disable"
    mappings = SubElement(config, "MappedFolders")
    for name, path in (
        ("game", args.game), ("assets", args.assets), ("python", args.python),
        ("dll", args.dll.parent), ("scripts", Path(__file__).resolve().parent), ("evidence", evidence),
    ):
        mapping = SubElement(mappings, "MappedFolder")
        SubElement(mapping, "HostFolder").text = str(path.resolve())
        SubElement(mapping, "SandboxFolder").text = str(SANDBOX_ROOT / name)
        SubElement(mapping, "ReadOnly").text = "false" if name == "evidence" else "true"
    command = script_command([
        SANDBOX_ROOT / "python/python.exe", SANDBOX_ROOT / "scripts/run_athena_verification.py",
        "worker", "--run-id", run_id, "--sha256", dll_hash, "--barrier", args.barrier,
        "--timeout", args.timeout, *(["--extended"] if args.extended else []),
    ])
    # EncodedCommand preserves spaces and Unicode without shell re-parsing user arguments.
    import base64

    encoded = base64.b64encode(command.encode("utf-16le")).decode("ascii")
    SubElement(SubElement(config, "LogonCommand"), "Command").text = (
        "powershell.exe -NoLogo -NoExit -EncodedCommand " + encoded
    )
    with tempfile.TemporaryDirectory(prefix="athena-launch-") as directory:
        wsb = Path(directory) / "athena.wsb"
        ElementTree(config).write(wsb, encoding="utf-8", xml_declaration=True)
        subprocess.Popen([str(sandbox), str(wsb)])
        summary = evidence / "regression.json"
        deadline = time.monotonic() + args.timeout + 600
        while not summary.is_file() and time.monotonic() < deadline:
            time.sleep(1)
        if not summary.is_file():
            raise ValueError(f"o Sandbox não produziu {summary}; verifique a inicialização do ambiente")
        result = json.loads(summary.read_text(encoding="utf-8"))
    print(json.dumps(result, indent=2, ensure_ascii=False))
    return 0 if result["status"] == "passed" else 1


def require_fresh_sandbox():
    if os.name != "nt":
        raise ValueError("a execução requer Windows Sandbox")
    whoami = subprocess.check_output(["whoami.exe"], text=True).strip()
    if whoami.rsplit("\\", maxsplit=1)[-1].casefold() != "wdagutilityaccount":
        raise ValueError("a conta atual não é a conta descartável do Windows Sandbox")
    profile = Path.home().resolve()
    if profile.name.casefold() != "wdagutilityaccount":
        raise ValueError("perfil Windows Sandbox inesperado")
    persistence = profile / "AppData/LocalLow/Team Cherry/Hollow Knight"
    for path in (persistence, *persistence.parents):
        if path.exists() and path.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise ValueError(f"caminho de persistência contém redirecionamento: {path}")
    if os.path.lexists(persistence):
        raise ValueError(f"a sessão não está limpa: {persistence}")
    return persistence


def worker(args, expected_path):
    output = SANDBOX_ROOT / "evidence"
    dll = SANDBOX_ROOT / "dll/CupheadHallownest.dll"
    if sha256(dll) != args.sha256:
        raise ValueError("hash da DLL não corresponde ao informado pelo host")
    print("Na instalação descartável, inicie um novo jogo no slot 3 pelo menu.")
    print(f"Em King's Pass, use Peashooter contra a barreira {args.barrier!r}, atravesse e chegue a Dirtmouth.")
    if args.extended:
        print("F11 prepara uma Super Art nesta DLL. Exercite F8, morte, transição, término normal e saída com uma Super ativa.")
        print("Exercite Dream Nail, Wall Jump, Crystal Dash, progressão Quake e as fases de False Knight.")
    print("Ao concluir, feche o jogo normalmente para coletar os logs.", flush=True)

    result = {"status": "failed", "run": args.run_id, "verification_dll_sha256": args.sha256}
    with tempfile.TemporaryDirectory(prefix="athena-game-") as directory:
        game = Path(directory) / "game"
        shutil.copytree(SANDBOX_ROOT / "game", game, ignore=shutil.ignore_patterns(
            "plugins", "config", "LogOutput.log", "auto_start_slot3.txt", "skip_opening_video.txt",
            "userdata", "user*.dat", "user*.dat.bak*",
        ))
        plugin = game / "BepInEx/plugins/CupheadHallownest"
        plugin.mkdir(parents=True)
        installed = plugin / dll.name
        shutil.copyfile(dll, installed)
        (plugin / "asset-root.txt").write_text(str(SANDBOX_ROOT / "assets"), encoding="utf-8")
        if sha256(installed) != args.sha256:
            raise ValueError("a DLL instalada na cópia descartável diverge da DLL de verificação")
        player = output / "Player.log"
        bepinex = output / "BepInEx.log"
        process = subprocess.Popen(
            [str(game / "Hollow Knight.exe"), "-screen-fullscreen", "0", "-logFile", str(player),
             f"--athena-run={args.run_id}"],
            cwd=game,
        )
        try:
            result["exit_code"] = process.wait(timeout=args.timeout)
            if result["exit_code"] != 0:
                result["error"] = "o jogo terminou com código diferente de zero"
        except subprocess.TimeoutExpired:
            result["error"] = "tempo esgotado antes do encerramento do jogo"
        finally:
            if process.poll() is None:
                process.terminate()
                process.wait(timeout=30)
            source_log = game / "BepInEx/LogOutput.log"
            if source_log.is_file():
                shutil.copyfile(source_log, bepinex)

        if "error" not in result:
            try:
                result.update(verify_logs(read_log(bepinex), read_log(player), args.run_id, args.barrier, args.extended))
            except (OSError, ValueError) as error:
                result["error"] = str(error)
        result["sandbox_save_path"] = str(expected_path)
        result["logs"] = {path.name: sha256(path) for path in (bepinex, player) if path.is_file()}
    return result


def add_scope(parser):
    parser.add_argument("--barrier", required=True, help="Nome exato da GameObject da barreira de King's Pass")
    parser.add_argument("--extended", action="store_true", help="Exige verificações de progressão e ciclo de vida")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    launch = commands.add_parser("launch")
    for option in ("game", "assets", "python", "dll", "output"):
        launch.add_argument(f"--{option}", required=True, type=Path)
    launch.add_argument("--timeout", type=int, default=900)
    add_scope(launch)
    validate = commands.add_parser("validate")
    for option in ("bepinex", "player"):
        validate.add_argument(f"--{option}", required=True, type=Path)
    validate.add_argument("--run-id", required=True, type=lambda value: UUID(value).hex)
    add_scope(validate)
    run_worker = commands.add_parser("worker", help=argparse.SUPPRESS)
    run_worker.add_argument("--run-id", required=True, type=lambda value: UUID(value).hex)
    run_worker.add_argument("--sha256", required=True)
    run_worker.add_argument("--timeout", type=int, required=True)
    add_scope(run_worker)

    args = parser.parse_args()
    try:
        if args.command == "launch":
            return start_sandbox(args)
        if args.command == "validate":
            result = verify_logs(read_log(args.bepinex), read_log(args.player), args.run_id, args.barrier, args.extended)
        else:
            expected_path = require_fresh_sandbox()
            try:
                result = worker(args, expected_path)
            except (OSError, ValueError, subprocess.SubprocessError) as error:
                result = {"status": "failed", "run": args.run_id, "error": str(error)}
            # Rename only a new evidence file inside the mapped output. Never touch LocalLow.
            evidence = SANDBOX_ROOT / "evidence"
            temporary = evidence / "regression.tmp"
            temporary.write_text(json.dumps(result, indent=2, ensure_ascii=False), encoding="utf-8")
            temporary.replace(evidence / "regression.json")
        print(json.dumps(result, indent=2, ensure_ascii=False))
        return 0 if result["status"] == "passed" else 1
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"Athena: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
