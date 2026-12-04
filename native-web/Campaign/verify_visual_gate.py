"""Verify the shader overlay against the preserved project before WebGL import."""

import argparse
from hashlib import sha256
import json
from pathlib import Path
import re


MARKER = re.compile(r"(?m)^//(?:DummyShaderTextExporter|HorizonWebGLPatch:|HorizonVisualRecovery:)")
PASS = re.compile(r"(?m)^\s*Pass\s*\{")
CONTRACTS = {
    "Hidden/FastBlur": (5, ("fragDownsample", "fragBV", "fragBH", "fragBV", "fragBH"), "_Parameter"),
    "Hidden/FastBloom": (6, ("fragCombine", "fragThresh", "fragBV", "fragBH", "fragBV", "fragBH"), "_Bloom"),
    "Hollow Knight/Light Blur": (2, ("fragH", "fragV"), "_BlurInfo"),
}


def check(baseline, candidate):
    old = {path.relative_to(baseline) for path in (baseline / "Assets").rglob("*.shader")}
    new = {path.relative_to(candidate) for path in (candidate / "Assets").rglob("*.shader")}
    if old != new or len(old) != 111:
        raise ValueError("Expected the same 111 shader paths in both projects.")
    recovered = []
    preserved = []
    guids = set()
    contracts = {}
    for relative in sorted(old):
        src = (baseline / relative).read_bytes()
        dst = (candidate / relative).read_bytes()
        meta = relative.with_suffix(".shader.meta")
        meta_bytes = (candidate / meta).read_bytes()
        if meta_bytes != (baseline / meta).read_bytes():
            raise ValueError(f"Shader metadata changed: {relative}")
        guid = re.search(rb"(?m)^guid: ([0-9a-f]{32})\r?$", meta_bytes)
        if not guid or guid[1] in guids:
            raise ValueError(f"Missing or repeated shader GUID: {relative}")
        guids.add(guid[1])
        before = src.decode("utf-8-sig").replace("\r\n", "\n")
        after = dst.decode("utf-8-sig").replace("\r\n", "\n")
        name = re.search(r'\bShader\s+"([^"]+)"', after)[1]
        row = {"shader": name, "path": relative.as_posix(), "guid": guid[1].decode(), "sha256": sha256(dst).hexdigest()}
        marker = re.search(r"(?m)^//HorizonVisualRecovery:(\w+)$", after)
        if not marker:
            if src != dst:
                raise ValueError(f"Unselected shader changed: {relative}")
            preserved.append(row)
            continue
        if MARKER.split(before, maxsplit=1)[0].rstrip() != after[:marker.start()].rstrip():
            raise ValueError(f"Shader name or serialized Properties changed: {relative}")
        if "__TMP_UI_STATE__" in after or "GrabPass" in after[marker.end():] or src == dst:
            raise ValueError(f"Invalid generated shader body: {relative}")
        recovered.append(row)
        if name in CONTRACTS:
            count, sequence, binding = CONTRACTS[name]
            observed = tuple(re.findall(r"(?m)^\s*#pragma fragment (\w+)", after))
            if len(PASS.findall(after)) != count or observed != sequence or binding not in after[marker.end():]:
                raise ValueError(f"Wrong runtime pass contract: {name}")
            contracts[name] = {"passes": count, "order": observed, "binding": binding}
        if marker[1] == "MultiplyBlend":
            if ("Blend DstColor OneMinusSrcAlpha, One OneMinusSrcAlpha" not in after
                    or "c.rgb *= c.a;" not in after or "o.color = v.color * _Color;" not in after):
                raise ValueError(f"Transparent Multiply would change the destination: {relative}")
    if (len(recovered), len(preserved), len(guids)) != (33, 78, 111) or set(contracts) != set(CONTRACTS):
        raise ValueError(f"Unexpected shader inventory: {len(recovered)} recovered, {len(preserved)} preserved.")
    return {"recovered": recovered, "preserved": preserved, "contracts": contracts, "unchangedGuids": len(guids)}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("report", type=Path)
    args = parser.parse_args()
    result = check(args.baseline, args.candidate)
    args.report.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print("33 recovered shader bodies, 78 byte-identical shaders, 111 intact GUIDs, 3 pass contracts.")
