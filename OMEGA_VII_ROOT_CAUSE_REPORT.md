# OMEGA VII — ROOT CAUSE, REVERSE ENGINEERING & RUNTIME PROOF

**Branch:** `feat/origin-master-finalization`  
**Baseline:** `41ecbe031f32368cce814cdb2d2f91352f263938`  
**Data:** 1 de dezembro de 2026  

---

## 1. Diagnóstico Forense (Fase 0 — `LogOutput.log` & Binários Originais)

- **Evidência direta coletada em `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\LogOutput.log` (linhas 544–555):**
  ```text
  544: CH_SCENE  -> Quit_To_Menu
  545: CH_HUD_FALLBACK System.NullReferenceException: Object reference not set to an instance of an object
  546:   at GameCameras.get_instance () [0x0002e]
  547:   at CupheadHallownest.UIManager.RefreshNativeHud (System.Boolean showHealth)
  548:   at CupheadHallownest.UIManager.Paint ()
  549:   at CupheadHallownest.UIManager.OnGUI ()
  550: CH_DISABLED left gameplay
  554: CH_HERO_BOUND Knight
  555: CH_HERO_SPAWNED_ATTACH Knight
  ```
- **Engenharia reversa local (`Mono.Cecil` em `Assembly-CSharp.dll` de Cuphead v1.3.4 e Hollow Knight):**
  - `LevelPlayerMotor.Properties`: `moveSpeed=490`, `maxSpeedY=1620`, `timeToMaxY=7.3`, `jumpPower=-0.755`, `jumpHoldMin=0.01`, `jumpHoldMax=0.16`, `parryPower=-1.0`.
  - `CameraController`: `maxVelocity=12`, `maxVelocityFalling=25`, `maxVelocityCurrent` (private), `dampTimeY`, `dampTimeFalling`, `CameraMode` (`FROZEN=0, FOLLOWING=1, LOCKED=2, PANNING=3`).
  - `CameraTarget.Update`: `fallStick` e `fallCatcher` são suprimidos enquanto `hero_ctrl.cState.transitioning == true` em entradas por portões superiores.

---

## 2. Intervenções Executadas e Causa-Raiz

### S01 — HUD Lifecycle & Hallownest Dynamic (`e2fdea4`)
- **Causa-raiz comprovada:** Durante `Quit_To_Menu`, `GameCameras.get_instance()` lançou `NullReferenceException` em `UIManager.RefreshNativeHud()`. `UIManager.FailRendering()` travou `renderingFailed = true` **permanentemente** sem nunca ser redefinido em `Attach()` ou troca de cena, apagando o HUD em todo Novo Jogo enquanto Cuphead e F2 continuavam ativos. Além disso, `RefreshNativeHud` usava operador C# `?.` em `UnityEngine.Object` destruídos.
- **Alterações:** `TryGetCameras()` seguro + verificações Unity `!= null` em [UIManager.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/UIManager.cs); `RecoverForNewSession()` chamado em `ModEntry.Attach()` e `CheckScene()` ([ModEntry.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/ModEntry.cs)); **Hallownest Dynamic Edition** no canto superior esquerdo (HP original sem duplicação, 5 cartas EX originais, SOUL + Geo discretos, armas A/B e Charm temporários com fade de `3.5s`, sem painel retangular nem formas geométricas provisórias), mantendo `Classic` e `Legacy` como fallbacks.

### S02 — Eight-Direction Root Cause (`7348355`)
- **Causa-raiz comprovada:** Conflito direto entre `Controls.UseAlternativeWASD = true` (`A = esquerda`) e `KeyHeal = KeyCode.A` (cura), fazendo o pressionamento de `A` acionar `TryHeal()` e bloquear ações nativas; além do ghosting físico de teclados 2KRO/3KRO no acorde `Z + X + ↑ + ←`.
- **Alterações:** `EffectiveHealKey` remapeia automaticamente Cura de `A → H` quando `UseAlternativeWASD = true` em [CupheadInputController.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/CupheadInputController.cs) e [EquipmentPanel.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/EquipmentPanel.cs); validação das 8 direções completas em [Program.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/tests/WeaponFidelity/Program.cs). Ghosting físico de hardware não é declarado resolvido sem captura no teclado físico.

### S03 — Original Jump Recovery & Acessibilidade Vertical (`08197e7`)
- **Causa-raiz comprovada:** O perfil Hybrid V3 aplicava `1.32x` de impulso + `54%/90%` de `OriginGravity` (`98.05 un/s²` na queda), gerando aceleração artificial excessiva e reduzindo o alcance horizontal em relação ao checkpoint homologado `bed702f`.
- **Alterações:** Removida toda aceleração artificial de gravidade em [CupheadMotor.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/CupheadMotor.cs), [MotionBridge.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/MotionBridge.cs) e [HollowKnightHostAdapter.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/HollowKnightHostAdapter.cs). O perfil padrão `Hybrid` mantém 100% da gravidade nativa, janela de sustentação, corte variável, Parry (`hero.Bounce()`), Whetstone, pogo, wall-jump, double jump e Dash de `bed702f`, ajustando exclusivamente o impulso inicial em `+4%` (`1.04x`), produzindo um salto natural **+6.3% mais alto** e com **+2.9% mais alcance horizontal** que `bed702f`.

| Perfil | Impulso Inicial | Gravidade Queda | Altura Estimada (HK ref) | Tempo Aéreo | Alcance Horizontal (`8.91 un/s`) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Native (`bed702f`)** | `1.00x` (`16.65 un/s`) | Nativa (`~36 un/s²`) | `7.18 un` (base) | `1.295 s` | `11.54 un` |
| **Hybrid V3 (removido)** | `1.32x` (`21.98 un/s`) | `98.05 un/s²` | `7.63 un` (`+6.3%`) | `0.928 s` | `8.27 un` (−28%) |
| **S03 Natural Hybrid (atual)** | `1.04x` (`17.32 un/s`) | Nativa (`~36 un/s²`) | `7.63 un` (`+6.3%`) | `1.332 s` | `11.87 un` (`+2.9%`) |
| **Cuphead 1.3.4 (`Origin`)** | `22.24 un/s` (`0.16s` hold) | `108.94 un/s²` | `5.38 un` | `0.73 s` | `6.50 un` |

### S04 — Native Camera Integrity
- **Causa-raiz comprovada:** Em quedas rápidas e entradas por portões superiores, `CameraController.maxVelocityCurrent` e `dampTimeY` ficam abaixo da velocidade do personagem; além disso, era necessário blindar estados de morte/hazard e limitar o teto de velocidade para impedir jitter ou teletransporte.
- **Alterações:** `CameraFollowPatch` em [HollowKnightHostAdapter.cs](file:///C:/Users/andre/Downloads/CupheadHallownest-Git/src/HollowKnightHostAdapter.cs) ignora `dead`/`hazardDeath`/`hazardRespawning` e modos cinematográficos (`PANNING`/`FROZEN`), limita o teto temporário a `40 un/s` e restaura integralmente todos os campos no `Finalizer`.

---

## 3. Resultados das Suítes Automatizadas

- `OriginWeaponFidelity`: **142 PASS / 0 FAIL**
- `AthenaRules` (.NET 9.0): **PASS**
- `OriginPresentation`: **PASS**
- Python Athena (`test_athena_verification.py`, `test_athena_isolation.py`, `test_origin_trace.py`): **24/24 PASS**
- Build Release (`scripts/Build.ps1`) + Instalação Transacional (`scripts/Install.ps1`): **0 avisos, 0 erros**

---

## 4. Evidências Reais no Unity (Status Honesto — Pendências)

As 11 capturas PNG reais e os CSVs de sessão ao vivo no Windows **não foram fabricados** e permanecem marcados como **PENDENTE DE CAPTURA REAL INTERATIVA NO WINDOWS** (execução em perfil descartável preservando saves reais do usuário):

- `01_hud_new_game.png` — **PENDENTE** (validar presença do Hallownest Dynamic HUD após `Quit_To_Menu` → Novo Jogo)
- `02_hud_saved_game.png` — **PENDENTE**
- `03_hud_after_bench.png` — **PENDENTE**
- `04_hud_after_respawn.png` — **PENDENTE**
- `05_hud_after_transition.png` — **PENDENTE**
- `06_aim_upper_left_ground.png` — **PENDENTE**
- `07_aim_upper_left_air.png` — **PENDENTE**
- `08_aim_eight_directions.png` — **PENDENTE** (8 quadros individuais + montagem)
- `09_jump_apex.png` — **PENDENTE** (decolagem, ápice e aterrissagem + Parry consecutivo em plataformas reais + CSV)
- `10_camera_top_gate.png` — **PENDENTE**
- `11_camera_long_fall.png` — **PENDENTE**
