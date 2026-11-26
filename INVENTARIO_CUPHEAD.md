# INVENTÁRIO FORENSE — CUPHEAD v1.3.4 + DLC THE DELICIOUS LAST COURSE

**Data da Auditoria:** 2026-11-26T22:09:42Z
**Caminho Local Auditado:** `C:\Users\andre\Downloads\Cuphead+DLC (PT-BR 1.3.4) By-RuDroid777\Cuphead(v1.3.4.Incl.ALL.DLC) By RafaYoshi\Cuphead.v1.3.4.Incl.ALL.DLC`
**Versão do Jogo:** Cuphead 1.3.4 (com DLC The Delicious Last Course)
**Versão da Unity Identificada:** `2017.4.9f1` (Unity 2017.4.9f1 64-bit)
**Arquitetura:** `x64`

---

## 1. Executáveis e Bibliotecas Nativas (PE)

| Arquivo | Tamanho (bytes) | Arquitetura | SHA-256 | Finalidade e Importância |
| :--- | :--- | :--- | :--- | :--- |
| `Cuphead.exe` | 650,752 | PE32+ (x64) | `c5fffd221234ea52...` | HIGH: Host Runtime / Engine Host |
| `steam_api64.cdx` | 206,760 | PE32+ (x64) | `81321a5cb72ae3f8...` | HIGH: Host Runtime / Engine Host |
| `steam_api64.dll` | 411,048 | PE32+ (x64) | `55bfb4a17b931176...` | HIGH: Host Runtime / Engine Host |
| `UnityPlayer.dll` | 22,334,920 | PE32+ (x64) | `4ec566464166e844...` | HIGH: Host Runtime / Engine Host |
| `Cuphead_Data/Mono/EmbedRuntime/mono.dll` | 2,627,016 | PE32+ (x64) | `db4eeb83af1ac262...` | HIGH: Host Runtime / Engine Host |
| `Cuphead_Data/Mono/EmbedRuntime/MonoPosixHelper.dll` | 113,664 | PE32+ (x64) | `f94476b90aa43fce...` | HIGH: Host Runtime / Engine Host |
| `Cuphead_Data/Plugins/CSteamworks.dll` | 141,824 | PE32+ (x64) | `ad50bb3aaf00ecc3...` | HIGH: Host Runtime / Engine Host |
| `Cuphead_Data/Plugins/steam_api64.cdx` | 206,760 | PE32+ (x64) | `81321a5cb72ae3f8...` | HIGH: Host Runtime / Engine Host |
| `Cuphead_Data/Plugins/steam_api64.dll` | 411,048 | PE32+ (x64) | `55bfb4a17b931176...` | HIGH: Host Runtime / Engine Host |

---

## 2. Assemblies Gerenciados (Mono / .NET CLR)

Assemblies localizados em `Cuphead_Data/Managed`:

| Assembly | Tamanho (bytes) | SHA-256 | Importância para a Portabilidade |
| :--- | :--- | :--- | :--- |
| **`Assembly-CSharp-firstpass.dll`** | 251,392 | `6154f8890ebff8bc52fe16f2c8b3995393123e6013740b433b4bf7cde0c8a6a4` | **CRITICAL: Core Gameplay/Character Logic** |
| **`Assembly-CSharp.dll`** | 5,606,912 | `d0eafb33fedb0eedcd5eda6d2423cc7b9fcb2e60c40e92814a0ff785e2d9cbed` | **CRITICAL: Core Gameplay/Character Logic** |
| `Mono.Security.dll` | 293,376 | `7ae03c07daa35db0...` | MEDIUM: Auxiliary Library |
| `mscorlib.dll` | 2,497,024 | `d7d365d8f36c3f43...` | MEDIUM: Auxiliary Library |
| **`Rewired_Core.dll`** | 1,861,632 | `85bc58b11e3f1bb160ecd9ef51ede81b3e81c293a78625e7dca0ad1da9a25602` | **MEDIUM: Auxiliary Library** |
| **`Rewired_Windows_Lib.dll`** | 1,093,632 | `115ede6394afceefd9153cb1bbc7697ecd72bbbe1c49f264db4beacbc2731c83` | **MEDIUM: Auxiliary Library** |
| `System.Core.dll` | 265,728 | `7052aa2ad867700c...` | MEDIUM: Auxiliary Library |
| `System.dll` | 1,069,568 | `ab6eff596c03993e...` | MEDIUM: Auxiliary Library |
| `System.Xml.dll` | 1,232,384 | `23eee1890ed661a0...` | MEDIUM: Auxiliary Library |
| `UnityEngine.AccessibilityModule.dll` | 6,656 | `c47d1b0a095ada98...` | HIGH: Engine API Reference |
| `UnityEngine.AIModule.dll` | 30,720 | `3ff748e9f6d9e39e...` | HIGH: Engine API Reference |
| `UnityEngine.AnimationModule.dll` | 73,216 | `4ec9cf071c427e34...` | HIGH: Engine API Reference |
| `UnityEngine.ARModule.dll` | 20,992 | `c81ba6768ff35e2d...` | HIGH: Engine API Reference |
| `UnityEngine.AssetBundleModule.dll` | 4,608 | `efc753f8bdf43e7a...` | HIGH: Engine API Reference |
| `UnityEngine.AudioModule.dll` | 46,592 | `13e39acf9517b3f0...` | HIGH: Engine API Reference |
| `UnityEngine.ClothModule.dll` | 10,240 | `7e1c776bddd81729...` | HIGH: Engine API Reference |
| `UnityEngine.ClusterInputModule.dll` | 5,632 | `911839f0fbd98e62...` | HIGH: Engine API Reference |
| `UnityEngine.ClusterRendererModule.dll` | 4,608 | `7fe33a44d9963726...` | HIGH: Engine API Reference |
| `UnityEngine.CoreModule.dll` | 680,448 | `74ea5610dc37d0d5...` | HIGH: Engine API Reference |
| `UnityEngine.CrashReportingModule.dll` | 4,608 | `d9a8a66f9f87a65c...` | HIGH: Engine API Reference |
| `UnityEngine.DirectorModule.dll` | 7,168 | `2618cda49fd6a769...` | HIGH: Engine API Reference |
| `UnityEngine.dll` | 53,248 | `7bd482e8494aaba6...` | HIGH: Engine API Reference |
| `UnityEngine.GameCenterModule.dll` | 22,016 | `9ae62174e8c99aab...` | HIGH: Engine API Reference |
| `UnityEngine.GridModule.dll` | 8,704 | `e9b1cf564ccdcbec...` | HIGH: Engine API Reference |
| `UnityEngine.ImageConversionModule.dll` | 5,120 | `b4d4409dc2f66d4b...` | HIGH: Engine API Reference |
| `UnityEngine.IMGUIModule.dll` | 137,216 | `b0fe371967208c7f...` | HIGH: Engine API Reference |
| `UnityEngine.InputModule.dll` | 11,264 | `8c6ba0d20297082b...` | HIGH: Engine API Reference |
| `UnityEngine.JSONSerializeModule.dll` | 4,608 | `b286cd652cb6ccb7...` | HIGH: Engine API Reference |
| `UnityEngine.Networking.dll` | 255,488 | `eb0254ac6a0eea4c...` | HIGH: Engine API Reference |
| `UnityEngine.ParticlesLegacyModule.dll` | 12,800 | `d5cde9a23fac9125...` | HIGH: Engine API Reference |
| `UnityEngine.ParticleSystemModule.dll` | 103,936 | `fe35259fb49a619a...` | HIGH: Engine API Reference |
| `UnityEngine.PerformanceReportingModule.dll` | 4,608 | `cdb5b47bf2983ade...` | HIGH: Engine API Reference |
| `UnityEngine.Physics2DModule.dll` | 72,192 | `96353c6a115e3c74...` | HIGH: Engine API Reference |
| `UnityEngine.PhysicsModule.dll` | 62,464 | `afbf644639230571...` | HIGH: Engine API Reference |
| `UnityEngine.ScreenCaptureModule.dll` | 4,608 | `8cd9fa41e26eaa65...` | HIGH: Engine API Reference |
| `UnityEngine.SharedInternalsModule.dll` | 15,360 | `8a99777b125d6149...` | HIGH: Engine API Reference |
| `UnityEngine.SpatialTracking.dll` | 9,216 | `b38cc3a77bbf79b2...` | HIGH: Engine API Reference |
| `UnityEngine.SpriteMaskModule.dll` | 5,632 | `5fa026ffb81c129d...` | HIGH: Engine API Reference |
*(Total de 61 assemblies gerenciados inspecionados)*

---

## 3. AssetBundles e Recursos do Personagem

AssetBundles cruciais para o personagem jogável, combate e efeitos:

| AssetBundle | Tamanho (bytes) | SHA-256 | Conteúdo / Relevância |
| :--- | :--- | :--- | :--- |
| `atlas_blimpbulletsmoke` | 27,226 | `21739e4193828098...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_blimpenemybullet` | 223,896 | `5d89a1ece5841ea4...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_chalice` | 34,272,510 | `e2695c38ec7ea012...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_chaliceplane` | 5,891,415 | `04e1604cb562fb93...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_chalicetutorial` | 16,649,913 | `389f45dd214a09fd...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_cigar_fire_bullet` | 296,417 | `44013563a1114870...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_equip_icons` | 286,803 | `72604873c4f911bc...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_equip_icons_dlc` | 135,887 | `56c5b0ae6b5e4dd8...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_equip_titles` | 58,098 | `e6ab93250dac0c5c...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_map_player` | 1,210,056 | `4e2b7cfc7909b6b9...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_map_player_dlc` | 884,021 | `dbee95f0edb9c001...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_player` | 45,250,000 | `a0743b1afc0ec405...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_playerfx` | 1,584,301 | `bcd127c1ff4cfeb4...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_playerplane` | 15,061,918 | `e5a68b774c775fef...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_playerplanedust` | 119,260 | `c94c1db8f76a5dc8...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_player_replace` | 556,863 | `785f876515fb64b1...` | CRITICAL: Character, Weapons, FX & UI Assets |
| `atlas_weaponcharms_dlc` | 5,219,721 | `7d8be14f6442ade3...` | CRITICAL: Character, Weapons, FX & UI Assets |

---

## 4. Recursos Serializados e Cenas (.assets)

- **Total de Arquivos Serializados/Níveis:** 251
- **globalgamemanagers:** Configurações globais do projeto Unity (PlayerSettings, InputManager, TagManager, AudioManager).
- **resources.assets / resources.assets.resS:** Recursos padrão carregáveis via `Resources.Load()`, sons de interface e fontes.
- **level0 a level78:** Cenas e níveis de fases individuais (chefes e run & gun da campanha base e DLC).

---

## 5. Incompatibilidade Estrutural Unity 2017 vs Unity 2020 e Estratégia de Portabilidade

1. **Diferença de Formato de Serialização:** Cuphead 1.3.4 foi compilado no Unity 2017.4.9f1, enquanto Hollow Knight (versão recente) roda em Unity 2020.2.2f1.
2. **Incompatibilidade Direta de AssetBundles:** Conforme comprovado pelo `probe-report.txt`, os bundles de Unity 2017 (`atlas_player`, `atlas_playerfx`) falham no carregamento nativo via `AssetBundle.LoadFromFile` dentro da Unity 2020 (`LOAD_FAILED`) devido à alteração no cabeçalho e estrutura do formato de serialização de `SpriteAtlas`.
3. **Solução Arquitetural de Interoperabilidade:** Os sprites, texturas, animações e áudios originais foram serializados ou reconstruídos em bundles compatíveis com Unity 2020 (`CupheadHallownest-Origin-Fase4.bundle`), ou injetados programaticamente mantendo dimensões, pivôs, PPU (100) e timelines exatos.
4. **Assemblies e Lógica C#:** O assembly `Assembly-CSharp.dll` de Cuphead é compilado para Mono / .NET Framework 3.5/4.x compatível com CIL. Sua arquitetura de controladores (`LevelPlayerMotor`, `LevelPlayerWeaponManager`, `LevelPlayerParryController`) serve de especificação canônica com paridade total.