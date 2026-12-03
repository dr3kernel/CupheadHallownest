"""Extract authentic Cuphead Sprite objects from local UnityFS bundles into
Unity Resources PNGs with exact Sprite .meta (PPU, pivot, single-sprite mode)."""

import hashlib
import os
import shutil
import sys
from pathlib import Path
import UnityPy


META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 11
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: -100
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 9
  spritePivot: {{x: {px:.6f}, y: {py:.6f}}}
  spritePixelsToUnits: {ppu:.7f}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
  spritePackingTag: 
  pSDRemoveMatte: 0
  pSDShowRemoveMatteOption: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def make_guid(key: str) -> str:
    return hashlib.md5(key.encode("utf-8")).hexdigest()


def extract_bundle(bundle_path: Path, out_dir: Path) -> int:
    if out_dir.exists():
        shutil.rmtree(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    env = UnityPy.load(str(bundle_path))
    seen = set()
    count = 0

    for obj in env.objects:
        if obj.type.name != "Sprite":
            continue
        data = obj.read()
        name = getattr(data, "m_Name", None) or getattr(data, "name", None)
        if not name:
            continue
        try:
            img = data.image
        except Exception:
            continue
        if img is None:
            continue

        ppu = float(getattr(data, "m_PixelsToUnits", 100.0) or 100.0)
        pivot = getattr(data, "m_Pivot", None)
        px = float(getattr(pivot, "x", 0.5)) if pivot is not None else 0.5
        py = float(getattr(pivot, "y", 0.5)) if pivot is not None else 0.5

        sub = out_dir
        if name in seen:
            # Handle duplicate names with different PPU (e.g. cuphead_super_beam_* dual PPU tracks)
            sub = out_dir / f"ppu_{ppu:.4f}".replace(".", "_")
            sub.mkdir(parents=True, exist_ok=True)
        seen.add(name)

        png_path = sub / f"{name}.png"
        img.save(png_path)
        meta_key = f"cuphead_res:{bundle_path.name}:{sub.name}:{name}"
        guid = make_guid(meta_key)
        sprite_id = make_guid(meta_key + ":sprite")
        meta_text = META_TEMPLATE.format(
            guid=guid, px=px, py=py, ppu=ppu, sprite_id=sprite_id
        )
        (sub / f"{name}.png.meta").write_text(meta_text, encoding="utf-8")
        count += 1

    return count


def main():
    if len(sys.argv) < 3:
        sys.exit("Usage: extract_cuphead_sprites.py <OriginalAssetsDir> <ResourcesCupheadHallownestDir>")
    orig_dir = Path(sys.argv[1])
    res_dir = Path(sys.argv[2])
    total = 0
    for bundle in ("atlas_player", "atlas_weaponcharms_dlc", "atlas_playerfx", "atlas_equip_icons"):
        bp = orig_dir / bundle
        if not bp.is_file():
            print(f"SKIP missing {bundle}")
            continue
        n = extract_bundle(bp, res_dir / bundle)
        total += n
        print(f"EXTRACTED {bundle}: {n} sprites")
    print(f"TOTAL_CUPHEAD_SPRITES_EXTRACTED={total}")
    if total < 2000:
        sys.exit(f"Expected >= 2000 sprites, got {total}")


if __name__ == "__main__":
    main()
