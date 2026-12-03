"""Inventory a local Unity text export without opening Unity."""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
from os import scandir
from pathlib import Path, PurePosixPath
import re
import sys

GUID = re.compile(rb"\{fileID: -?\d+,\s*guid: ([a-fA-F0-9]{32})\b")
META_GUID = re.compile(rb"(?m)^guid: ([a-fA-F0-9]{32})\b")
DOCUMENT = re.compile(rb"(\d+) &(-?\d+)(?: stripped)?\r?\n")
NAME = re.compile(rb"(?m)^  m_Name: *([^\r\n]*)")
OWNER = re.compile(rb"(?m)^  m_GameObject: \{fileID: (-?\d+)")
SCRIPT = re.compile(rb"(?m)^  m_Script: [^\r\n]*guid: ([a-fA-F0-9]{32})")
FIELD = re.compile(rb"(?m)^ +(?:- )?(targetScene|entryPoint|sceneNameToLoad|altSceneNameToLoad|sceneName|playerDataBool|needsPlayerDataBool|id|sceneNameOnGet|respawnScene|respawnMarkerName): *([^\r\n]*)")
FSM = re.compile(rb"(?m)^ {4}name: *([^\r\n]*)")
ACTION_LIST = re.compile(rb"(?m)^( +)actionNames:\r?\n((?:\1- [^\r\n]+\r?\n)+)")
ACTION_CATEGORY = re.compile(rb"PlayerData|Persistent(?:Bool|Int)|Conversation|Dialogue|Transition|LoadLevel|Boss(?:Scene|Sequence)|SetRespawn")
NATIVE = re.compile(r'\bDllImport\s*\(\s*"([^"]+)"')
STATIC_LOAD = re.compile(r'\b(?:SceneManager\.LoadScene(?:Async)?|(?:BeginSceneTransition|ChangeToScene|LoadScene))\s*\(\s*"([^"]+)"')
YAML_ASSETS = {".unity", ".prefab", ".asset", ".mat", ".anim", ".controller",
               ".overridecontroller", ".playable", ".mixer", ".spriteatlas", ".rendertexture", ".mask", ".preset", ".physicmaterial", ".physicsmaterial2d"}
COMPONENTS = {
    "TransitionPoint", "ScenePreloader", "SceneAdditiveLoadConditional", "BossScene",
    "BossSceneController", "BossSequence", "BossSequenceDoor", "BossStatue", "DialogueBox",
    "LookAnimNPC", "PersistentBoolItem", "PersistentIntItem", "GeoRock", "BreakableObject",
    "BreakablePoleSimple", "VinePlatformCut", "HealthManager", "HazardRespawnMarker",
    "SceneManager", "Bench", "DreamNailReaction",
}
KEY_SCENES = {"Pre_Menu_Intro", "Menu_Title", "Opening_Sequence", "Knight_Pickup", "Tutorial_01"}
DYNAMIC_GATES = {"dreamGate"}
EXPECTED_SCENES = 501
ORDER_BASELINE = Path(__file__).with_name("scene-order.sha256")


def scalar(value):
    text = value.decode("utf-8").strip()
    if text.startswith('"') and text.endswith('"'):
        return json.loads(text)
    if text.startswith("'") and text.endswith("'"):
        return text[1:-1].replace("''", "'")
    return text


def index_meta(meta):
    data = meta.read_bytes()
    own = META_GUID.search(data)
    if not own:
        return None
    guid = own[1].lower().decode()
    dependencies = {value.lower().decode() for value in GUID.findall(data)} - {guid}
    return meta.with_suffix(""), guid, dependencies


def asset_files(project):
    sizes = {}
    pending = [project / "Assets"]
    while pending:
        with scandir(pending.pop()) as entries:
            for entry in entries:
                path = Path(entry.path)
                if entry.is_dir(follow_symlinks=False):
                    pending.append(path)
                elif entry.is_file(follow_symlinks=False):
                    sizes[path.relative_to(project).as_posix()] = entry.stat(follow_symlinks=False).st_size
    return sizes


def read_settings(data):
    lines = data.decode("utf-8-sig").splitlines()
    start = lines.index("  m_Scenes:") + 1
    entries = []
    while start < len(lines) and lines[start].startswith("  - "):
        enabled = re.fullmatch(r"  - enabled: ([01])", lines[start])
        scene = re.fullmatch(r"    path: (.+)", lines[start + 1])
        guid = re.fullmatch(r"    guid: ([a-fA-F0-9]{32})", lines[start + 2])
        if not (enabled and scene and guid):
            raise ValueError("Unsupported EditorBuildSettings scene entry")
        relative = PurePosixPath(scene[1])
        if (not scene[1].startswith("Assets/") or ".." in relative.parts
                or "\\" in scene[1] or relative.suffix != ".unity"):
            raise ValueError(f"Invalid scene path: {scene[1]}")
        entries.append((scene[1], enabled[1] == "1", guid[1].lower()))
        start += 3
    if not entries or (start < len(lines) and lines[start].startswith("    ")):
        raise ValueError("Incomplete EditorBuildSettings scene table")
    return entries


def read_yaml(data, script_names):
    names, components, evidence, prefab_instances = {}, [], [], 0
    for document in data.split(b"\n--- !u!")[1:]:
        header = DOCUMENT.match(document)
        if not header:
            raise ValueError("Unsupported Unity YAML document header")
        class_id, object_id = header.groups()
        if class_id == b"1":
            name = NAME.search(document)
            if name:
                names[object_id] = scalar(name[1])
        if class_id == b"1001":
            prefab_instances += 1
        if class_id != b"114":
            continue
        script = SCRIPT.search(document)
        kind = script_names.get(script[1].lower()) if script else None
        owner = OWNER.search(document)
        owner_id = owner[1] if owner else b"0"
        if kind in COMPONENTS:
            fields = [(key.decode(), scalar(value)) for key, value in FIELD.findall(document) if value.strip()]
            components.append((kind, owner_id, object_id.decode(), fields))
        if kind == "PlayMaker":
            actions = sorted({line.split(b"- ", 1)[1].rsplit(b".", 1)[-1].decode()
                              for _, listing in ACTION_LIST.findall(document)
                              for line in listing.splitlines() if ACTION_CATEGORY.search(line)})
            if actions:
                name = FSM.search(document)
                evidence.append((owner_id, object_id.decode(), scalar(name[1]) if name else "", actions))
    return {
        "objectNames": sorted(set(names.values()) - {""}),
        "components": [{"kind": kind, "object": names.get(owner, ""), "fileID": file_id, "fields": fields}
                       for kind, owner, file_id, fields in components],
        "playMaker": [{"object": names.get(owner, ""), "fileID": file_id, "fsm": fsm, "actions": actions}
                      for owner, file_id, fsm, actions in evidence],
        "prefabInstances": prefab_instances,
    }


def inventory(project, expected_count, expected_order=None, progress=False):
    settings = project / "ProjectSettings/EditorBuildSettings.asset"
    settings_data = settings.read_bytes()
    entries = read_settings(settings_data)
    errors, review = [], []
    sizes = asset_files(project)
    paths = sorted(path for path in sizes if path.endswith(".unity"))
    registered = {path for path, _, _ in entries}
    enabled = [path for path, include, _ in entries if include]
    order_hash = sha256(("\n".join(enabled) + "\n").encode()).hexdigest()
    for path in sorted((set(paths) - registered) | (registered - set(paths))):
        errors.append({"code": "unregistered-scene" if path in paths else "missing-scene", "path": path})
    for values, code in (([path.casefold() for path, _, _ in entries], "duplicate-scene-path"),
                         ([PurePosixPath(path).stem.casefold() for path in enabled], "duplicate-scene-name"),
                         ([guid for _, _, guid in entries], "duplicate-scene-guid")):
        errors.extend({"code": code, "value": value} for value, count in Counter(values).items() if count > 1)
    if expected_count is not None and len(enabled) != expected_count:
        errors.append({"code": "build-scene-count", "expected": expected_count, "actual": len(enabled)})
    if expected_order and order_hash != expected_order:
        errors.append({"code": "build-scene-order-hash", "expected": expected_order, "actual": order_hash})
    by_name = {PurePosixPath(path).stem: path for path in enabled}
    if expected_count is not None:
        errors.extend({"code": "missing-bootstrap-scene", "name": name} for name in sorted(KEY_SCENES - by_name.keys()))
        if not enabled or PurePosixPath(enabled[0]).stem != "Pre_Menu_Intro":
            errors.append({"code": "incorrect-first-scene"})

    guid_paths, script_names, importer_references = {}, {}, {}
    # Keep result order deterministic while overlapping independent metadata reads.
    metas = [project / path for path in sorted(sizes) if path.endswith(".meta") and path[:-5] in sizes]
    with ThreadPoolExecutor(max_workers=16) as readers:
        for entry in readers.map(index_meta, metas):
            if entry is None:
                continue
            asset, guid, dependencies = entry
            relative = asset.relative_to(project).as_posix()
            previous = guid_paths.setdefault(guid, relative)
            if previous != relative:
                errors.append({"code": "duplicate-asset-guid", "guid": guid, "paths": [previous, relative]})
            if asset.suffix == ".cs" or asset.name == "PlayMaker.dll":
                script_names[guid.encode()] = asset.stem
            if dependencies:
                importer_references[relative] = dependencies
    for path, _, guid in entries:
        if guid_paths.get(guid) != path:
            errors.append({"code": "scene-guid-mismatch", "path": path, "guid": guid})

    assets, maps = {}, {}
    pending = set(paths)
    # These root assets can be loaded by name, without a scene PPtr.
    resource_roots = sorted(path for path in guid_paths.values() if "/Resources/" in path)
    pending.update(resource_roots)
    if progress:
        print(f"Indexed {len(guid_paths)} GUIDs. Reading {len(paths)} scene files.", file=sys.stderr, flush=True)
    scanned_scenes = 0
    while pending:
        current = sorted(pending)
        pending.clear()
        for path in current:
            if path in assets:
                continue
            file = project / path
            suffix = file.suffix.lower()
            content = b""
            if suffix in YAML_ASSETS:
                with file.open("rb") as stream:
                    if stream.read(8).lstrip(b"\xef\xbb\xbf").startswith(b"%YAML"):
                        stream.seek(0)
                        content = stream.read()
            if suffix == ".unity" and not content:
                errors.append({"code": "scene-not-unity-text", "path": path})
            ids = {value.lower().decode() for value in GUID.findall(content)}
            ids.update(importer_references.get(path, ()))
            resolved = sorted({guid_paths[guid] for guid in ids if guid in guid_paths} - {path})
            unknown = sorted(guid for guid in ids if guid not in guid_paths and not guid.startswith("0000000000000000"))
            assets[path] = {"bytes": sizes[path], "dependencies": resolved, "unresolvedGuids": unknown}
            pending.update(dependency for dependency in resolved if dependency not in assets)
            if content and suffix in {".unity", ".asset", ".prefab"}:
                detail = read_yaml(content, script_names)
                if suffix == ".unity" or detail["components"] or detail["playMaker"]:
                    maps[path] = detail
            if suffix == ".unity":
                scanned_scenes += 1
                if progress and (scanned_scenes % 100 == 0 or scanned_scenes == len(paths)):
                    print(f"Scanned {scanned_scenes}/{len(paths)} scenes.", file=sys.stderr, flush=True)

    static_edges = []
    for path, detail in maps.items():
        for component in detail["components"]:
            fields = dict(component["fields"])
            kind = component["kind"]
            targets = {"TransitionPoint": ("targetScene",),
                       "ScenePreloader": ("sceneNameToLoad",),
                       "SceneAdditiveLoadConditional": ("sceneNameToLoad", "altSceneNameToLoad"),
                       "BossScene": ("sceneName",)}.get(kind, ())
            for field in targets:
                if field in fields:
                    static_edges.append({"from": path, "object": component["object"], "fileID": component["fileID"],
                                         "kind": kind, "field": field, "to": fields[field],
                                         "gate": fields.get("entryPoint", "") if kind == "TransitionPoint" else ""})

    sources, native_imports = [], []
    scripts = sorted(path for path in sizes if path.endswith(".cs") and path.startswith(("Assets/Scripts/", "Assets/Plugins/")))
    with ThreadPoolExecutor(max_workers=16) as readers:
        texts = readers.map(lambda path: (project / path).read_text(encoding="utf-8-sig", errors="replace"), scripts)
        for path, source in zip(scripts, texts):
            sources.extend({"from": path, "to": target} for target in sorted(set(STATIC_LOAD.findall(source))))
            native_imports.extend({"path": path, "library": library} for library in sorted(set(NATIVE.findall(source))))

    for edge in static_edges:
        if edge["from"] in registered and edge["from"] not in enabled:
            continue
        target = by_name.get(edge["to"], edge["to"] if edge["to"] in enabled else None)
        if target is None:
            errors.append({"code": "transition-target-not-enabled", **edge})
            continue
        destination = maps.get(target)
        gate = edge["gate"]
        if not gate or gate in DYNAMIC_GATES or destination is None:
            continue
        if gate not in destination["objectNames"]:
            item = {"code": "landing-gate-not-declared", **edge}
            (review if destination["prefabInstances"] else errors).append(item)
    for edge in sources:
        if edge["to"] not in by_name and edge["to"] not in enabled:
            review.append({"code": "code-scene-literal-not-enabled", **edge})

    # Keep names of landing candidates rather than copying the entire scene object table.
    gates = {edge["gate"] for edge in static_edges if edge["gate"]}
    for detail in maps.values():
        detail["landingObjects"] = sorted(gates.intersection(detail.pop("objectNames")))
    if settings.read_bytes() != settings_data:
        raise ValueError("EditorBuildSettings changed during inventory. Re-run against a stable snapshot.")
    return {
        "schema": 1,
        "buildSettingsSha256": sha256(settings_data).hexdigest(),
        "sceneOrderSha256": order_hash,
        "scenes": [{"path": path, "guid": guid, "enabled": include} for path, include, guid in entries],
        "diskScenes": paths,
        "resources": resource_roots,
        "assetGraph": assets,
        "serializedEvidence": maps,
        "transitions": static_edges,
        "codeSceneLiterals": sources,
        "nativeImports": native_imports,
        "errors": errors,
        "review": review,
    }


def write_reports(report, output):
    output.mkdir(parents=True, exist_ok=True)
    (output / "inventory.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    enabled = [scene["path"] for scene in report["scenes"] if scene["enabled"]]
    (output / "scenes.txt").write_text("\n".join(enabled) + "\n", encoding="utf-8")
    print(f"{len(enabled)} enabled scenes, {len(report['assetGraph'])} asset nodes, "
          f"{len(report['transitions'])} serialized transitions, {len(report['errors'])} errors, "
          f"{len(report['review'])} review findings.")
    print(f"Scene order SHA-256: {report['sceneOrderSha256']}")
    return report["errors"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--expected-scenes", type=int, default=EXPECTED_SCENES)
    parser.add_argument("--expected-order", default=ORDER_BASELINE.read_text(encoding="ascii").strip())
    args = parser.parse_args()
    project, output = args.project.resolve(), args.output.resolve()
    if project == output or project in output.parents:
        parser.error("Place generated reports outside the reference project.")
    try:
        report = inventory(project, args.expected_scenes, args.expected_order, progress=True)
        return int(bool(write_reports(report, output)))
    except (OSError, ValueError, IndexError) as error:
        print(error, file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
