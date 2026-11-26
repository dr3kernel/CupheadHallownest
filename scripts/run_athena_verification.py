"""Run the Athena DLL in a disposable Windows Sandbox or validate its saved logs."""
import argparse
import csv
from contextlib import ExitStack
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import stat
from statistics import median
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
OBSTACLES = {"Breakable", "BreakableObject", "BreakablePoleSimple"}
SANDBOX_ROOT = Path(r"C:\Athena")
ORIGIN_TRACE_FIELDS = {
    "origin-physics": ("scene", "frame", "fixed_time_s", "fixed_dt_s", "x", "y", "vx", "vy",
                       "gravity_scale", "vertical_owner", "grounded", "jumping", "dashing", "parry_frozen"),
    "origin-visual": ("scene", "frame", "unscaled_s", "pose", "keyframe", "sprite", "pivot_x_px",
                      "pivot_y_px", "flip_x", "red", "green", "blue"),
    "origin-effect": ("frame", "unscaled_s", "action", "first_sprite", "x", "y", "extent"),
    "origin-audio": ("frame", "unscaled_s", "action", "clip", "pitch"),
    "origin-parry": ("frame", "unscaled_s", "attempt", "event", "phase", "target_or_input_mask",
                     "value", "host_time_factor"),
}
EXPECTED_FIELDS = {
    **{kind: len(fields) for kind, fields in ORIGIN_TRACE_FIELDS.items()},
    "session": 2, "hero": 12, "obstacle": 11, "fixture": 1, "assert": 2,
    "rendered": 4, "sequence": 4, "super": 4, "dreamnail": 2, "damage": 6, "bossfsm": 4,
    "shot": 5, "projectile": 17, "projectile-hit": 9, "parry": 5, "parry-freeze": 5, "pose": 2,
}


def sha256(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()



def export_origin_trace(log, run_id, output):
    """Write comparable CSVs from one verification session."""
    prefix = f"CH_ATHENA {run_id}|"
    paths = {kind: output / f"{kind}.csv" for kind in ORIGIN_TRACE_FIELDS}
    counts = dict.fromkeys(paths, 0)
    with ExitStack() as stack:
        writers = {}
        for kind, path in paths.items():
            stream = stack.enter_context(path.open("x", encoding="utf-8", newline=""))
            writers[kind] = csv.writer(stream)
            writers[kind].writerow(ORIGIN_TRACE_FIELDS[kind])
        for line in log.splitlines():
            if prefix not in line:
                continue
            kind, *row = line.split(prefix, 1)[1].split("|")
            if kind in writers and len(row) == len(ORIGIN_TRACE_FIELDS[kind]):
                writers[kind].writerow(row)
                counts[kind] += 1
    return [{"name": path.name, "rows": counts[kind], "sha256": sha256(path)} for kind, path in paths.items()]


def read_log(path):
    if not path.is_file() or path.stat().st_size == 0:
        raise ValueError(f"log ausente ou vazio: {path}")
    return path.read_text(encoding="utf-8-sig", errors="replace")


WEAPONS = {"Peashooter", "Spread", "Chaser", "Roundabout", "Lobber", "Charge", "Crackshot",
           "Converge", "TwistUp"}


def verify_ballistics(records):
    shots = [row for kind, row in records if kind == "shot"]
    pea_shots = [row for row in shots if row[1] == "Peashooter"]
    configured = {float(row[3]) for row in pea_shots}
    intervals = [
        float(b[2]) - float(a[2]) for a, b in zip(shots, shots[1:])
        if a[:2] == b[:2] and a[1] == "Peashooter"
    ]
    sustained = [delta for delta in intervals if delta < 0.25]
    spawned = {}
    stages = []
    for kind, row in records:
        if kind == "projectile" and row[0] == "spawn":
            spawned[row[1]] = row
        if kind == "projectile" and row[0] == "second-stage":
            stages.append(row)

    checks = {
        "peashooter_cadencia_configurada": bool(configured) and all(abs(x - 0.11) < 0.0001 for x in configured),
        "peashooter_cadencia_medida": len(sustained) >= 3 and min(sustained) >= 0.108 and max(sustained) <= 0.17,
        "nove_armas_disparadas": WEAPONS <= {row[1] for row in shots if int(row[4]) > 0},
        "spread_cinco_projeteis": any(row[1] == "Spread" and row[4] == "5" for row in shots),
        "peashooter_spawn_arte_e_hitbox": any(
            row[2:5] == ["Peashooter", "0", "4"] and abs(float(row[5]) - 0.35) < 0.001 and
            abs(float(row[6]) - 1.25) < 0.001 and abs(float(row[7]) - 30.0) < 0.001 and
            bool(row[12]) and float(row[13]) == float(row[14]) == 0.0 and 0 < float(row[15]) <= 1.251
            for row in spawned.values()
        ),
        "crackshot_transformacao": any(
            row[1] in spawned and spawned[row[1]][2:5] == ["Crackshot", "0", "5"] and
            row[2:5] == ["CrackshotHoming", "0", "3"] and row[12] and row[12] != spawned[row[1]][12] and
            float(row[16]) > float(spawned[row[1]][16]) > 0.0 and 0 < float(row[7]) < float(spawned[row[1]][7])
            for row in stages
        ),
        "roundabout_retorno": any(
            row[1] in spawned and row[2:4] == ["Roundabout", "0"] and row[12] and
            row[12] != spawned[row[1]][12] and
            abs(float(row[16]) - 1.6 * float(spawned[row[1]][16])) < 0.002 and
            abs(float(row[10]) + float(spawned[row[1]][10])) < 0.002 and
            abs(float(row[11]) + float(spawned[row[1]][11])) < 0.002
            for row in stages
        ),
    }

    impacts = [row for kind, row in records if kind == "projectile-hit"]
    native = [row for row in impacts if row[8] == "1" and int(row[6]) > 0]
    checks["imunidade_nativa_respeitada"] = bool(native) and all(row[6] == row[7] for row in native)
    crawlers = {}
    for row in impacts:
        if row[1] == "Peashooter" and row[5] == "Nail" and re.search("crawlid|crawler", row[3], re.I):
            if row[2] not in spawned or spawned[row[2]][2:5] != ["Peashooter", "0", "4"]:
                continue
            crawlers.setdefault((row[0], row[4]), []).append(row)
    checks["crawlid_dano_cumulativo_sem_duplicacao"] = any(
        len(rows) == 2 and rows[0][2] != rows[1][2] and rows[0][6:8] == ["8", "4"] and rows[1][6:8] == ["4", "0"]
        for rows in crawlers.values()
    )

    parries = {}
    for kind, row in records:
        if kind == "parry":
            parries.setdefault(row[0], []).append(row[1:])
    for phase in ("rising", "falling"):
        checks[f"parry_{phase}_contato_e_impulso"] = any(
            [row[:2] for row in attempt] == [["start", phase], ["hit", phase], ["bounce", phase]]
            and attempt[1][2] and abs(float(attempt[1][3]) - 20) < 0.001
            and float(attempt[2][3]) > 0
            for attempt in parries.values()
        )
    checks["parry_sem_alvo"] = any(
        len(attempt) == 2 and attempt[0][0] == "start" and attempt[1][:2] == ["miss", attempt[0][1]]
        and attempt[1][2:] == ["", "0"] for attempt in parries.values()
    )
    checks["parry_pose_original"] = any(kind == "pose" and row[0] == "parry" and int(row[1]) > 1 for kind, row in records)
    freezes = {}
    for kind, row in records:
        if kind == "parry-freeze":
            freezes.setdefault(row[0], []).append(row[1:])
    for label, requested in (("normal", 0.185), ("whetstone", 0.13875)):
        checks[f"parry_hit_stop_{label}"] = any(
            len(samples) == 2 and [row[0] for row in samples] == ["start", "end"]
            and samples[0][1] == samples[1][1]
            and abs(float(samples[0][2]) - requested) < 0.00001
            and requested - 0.0001 <= float(samples[1][2]) <= requested + 0.05
            for samples in freezes.values()
        )
    return {
        "checks": checks,
        "configured": {"peashooter_cadence_seconds": sorted(configured)},
        "measured": {"peashooter_intervals_seconds": intervals,
                     "peashooter_sustained_median_seconds": median(sustained) if sustained else None},
    }


def proves_transition(data):
    proofs = {"collider.disabled", "breakable.isBroken" if data[1] == "Breakable" else "trigger.activated"}
    return data[7] == "1" and data[8] in proofs and data[9:] == ["0", "1"]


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
        "charge EX single radial hit", "charge EX respects terrain and reach",
        "converge EX beam blocks on terrain and hits one time per entity",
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
        scene, type_name, name, identity, minimum, maximum, attack, _, evidence, _, _ = data
        if (scene != "Tutorial_01" or type_name not in OBSTACLES or (barrier != "ANY" and name != barrier) or
                attack != "Nail" or not proves_transition(data)):
            continue
        try:
            left, right = float(minimum), float(maximum)
            int(identity)
        except ValueError:
            continue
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
                             "world_x": [left, right], "proof": evidence, "crossing_index": crossing, "reached_town": town})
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

    ballistics = verify_ballistics(records)
    if extended:
        checks.update(ballistics["checks"])
        for check in ("peashooter grazing shot 1", "peashooter grazing shot 2", "peashooter terrain occlusion"):
            checks[check] = ("assert", [check, "1"]) in records
        checks["dream_nail_reacao_nativa"] = any(kind == "dreamnail" for kind, _ in records)
        checks["wall_jump_nativo"] = any(sample[3] == "1" and sample[7] == "1" for _, sample in heroes)
        checks["crystal_dash_nativo"] = any(sample[3] == "1" and sample[8] == "1" for _, sample in heroes)
        quake = [index for index, sample in heroes if sample[3] == "1" and sample[9] == "1"]
        checks["quake_progressao"] = bool(quake) and any(
            index > quake[0] and sample[3] == "1" and sample[11] == "1" for index, sample in heroes
        )
        checks["super_em_obstaculo_nativo"] = any(
            kind == "obstacle" and data[1] in OBSTACLES and data[6] == "Spell" and proves_transition(data)
            for kind, data in records
        )
        checks["mecanismo_nativo_de_progressao"] = any(
            kind == "obstacle" and data[1] in {"BridgeLever", "VinePlatformCut"} and proves_transition(data)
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
        "ballistics": ballistics,
    }


def script_command(parts):
    def quote(value):
        return "'" + str(value).replace("'", "''") + "'"

    return "& " + " ".join(quote(part) for part in parts)


def sandbox_executable():
    if os.name != "nt":
        raise ValueError("o modo launch requer Windows com Windows Sandbox")
    return Path(os.environ["SystemRoot"]) / "System32" / "WindowsSandbox.exe"


def start_sandbox(args):
    sandbox = sandbox_executable()
    if not sandbox.is_file():
        raise ValueError("Windows Sandbox indisponível; execução bloqueada para proteger os saves")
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
    (evidence / "athena-session").write_text(run_id, encoding="ascii")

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
        *(["--origin-trace"] if args.origin_trace else []),
        *(["--origin-gravity"] if args.origin_gravity else []),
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
    whoami = subprocess.check_output([str(Path(os.environ["SystemRoot"]) / "System32/whoami.exe")], text=True).strip()
    return require_disposable_profile(whoami, Path.home().absolute())


def require_disposable_profile(whoami, profile):
    if whoami.rsplit("\\", maxsplit=1)[-1].casefold() != "wdagutilityaccount":
        raise ValueError("a conta atual não é a conta descartável do Windows Sandbox")
    if profile.name.casefold() != "wdagutilityaccount":
        raise ValueError("perfil Windows Sandbox inesperado")
    persistence = profile / "AppData/LocalLow/Team Cherry/Hollow Knight"
    for path in reversed((persistence, *persistence.parents)):
        try:
            entry = path.lstat()
        except FileNotFoundError:
            continue
        if stat.S_ISLNK(entry.st_mode) or getattr(entry, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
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
        print("Exercite as nove armas e dois tiros de Peashooter no mesmo Crawlid. Faça Parry subindo, caindo e sem alvo.")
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
             f"--athena-run={args.run_id}", *(["--origin-trace"] if args.origin_trace else []),
             *(["--origin-gravity"] if args.origin_gravity else [])],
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
                runtime_log = read_log(bepinex)
                result.update(verify_logs(runtime_log, read_log(player), args.run_id, args.barrier, args.extended))
                if args.origin_trace:
                    result["origin_trace"] = export_origin_trace(runtime_log, args.run_id, output)
            except (OSError, ValueError) as error:
                result["status"] = "failed"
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
    launch.add_argument("--origin-trace", action="store_true", help="Grava quadros de física, visual, FX e áudio")
    launch.add_argument("--origin-gravity", action="store_true", help="Habilita o perfil experimental apenas no sandbox")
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
    run_worker.add_argument("--origin-trace", action="store_true")
    run_worker.add_argument("--origin-gravity", action="store_true")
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
            marker = SANDBOX_ROOT / "evidence/athena-session"
            if not marker.is_file() or marker.read_text(encoding="ascii") != args.run_id:
                raise ValueError("mapeamento de evidências não pertence à sessão descartável")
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
