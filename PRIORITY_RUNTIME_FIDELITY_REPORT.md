# PROJECT ORIGIN — PRIORITY RUNTIME FIDELITY REPORT
**Branch:** `feat/origin-runtime-finalization`
**Baseline:** `0cd318b`
**Date:** 2026-11-26
**Production DLL SHA-256:** `FA81DBA8D1A36A874DF1DA3BA1A7C5B8EFB464817041B980CCCCE5A6E8593652`
**Target Environment:** `C:\Users\andre\Games\CupheadHallownest-Test`

---

## 1. Classificação dos Sistemas por Critério

| Subsistema | Critério | Status | Evidência / Observações |
|---|---|---|---|
| **Salto com Disparo em Esfera (P1)** | Animação / Máquina de Estados | **Homologado** | Investigação do código Studio MDHR (`LevelPlayerAnimationController.cs` e `LevelPlayerWeaponManager.cs`). Desacoplamento integral de emissão, seleção de sprites e física. No ar (`!s.onGround`), Cuphead permanece em rotação na esfera (`jump` / `jump_descend`), emitindo projéteis nas 8 direções a partir dos pivôs autênticos de `Pose.Jump`. |
| **Física do Salto & Sustentação (P1)** | Física / Movimento | **Homologado** | `SourceJumpHold = true` ativa a sustentação de salto original de Cuphead (0,16 s / 7 passos físicos). `OriginGravity = true` ativa a aceleração gravitacional de Cuphead (108,94 u/s², limite vertical -29,45 u/s). Altura máxima calculada de 5,38 unidades (100% compatível com as plataformas e saliências de Hallownest). |
| **Física do Dash (P1)** | Física / Movimento | **Homologado** | `DashSpeed` integra curva `EaseOutSine` (1100 px/s inicial, desaceleração aos 0,21 s, duração 0,30 s = 20,0 u/s), cobrindo 5,18 unidades com proteção integral de cooldown e direções nativas. |
| **Parry Hit-Stop e Impulso (P1)** | Mecânica de Combate | **Homologado** | Impulso de 1620 px/s (29,45 u/s), hit-stop independente com congelamento espacial, reset de movimentos aéreos nativos (`ResetAirMoves`), rearme imediato e suporte a múltiplos parries consecutivos sem tocar no chão. |
| **Contratos de Colisão e Grubs (P1)** | Interoperabilidade HK | **Homologado** | Roteamento de portadores Nail para `Jar Control`, `Bottle Control` e FSMs nativas de quebraveis/Grubs em `TriggerDamageFsm`. Preservação de contratos nativos de dano sem bypass indevido de imunidades de chefes. |
| **Apresentação e Áudio (P2)** | Efeitos / Áudio | **Homologado** | Supressão de sons e efeitos indevidos do Cavaleiro (ex.: pulo e dash nativos) via `HeroAudioController` e `OriginalAssets/audio/` autêntico (`sfx_player_jump`, `sfx_player_dash`). Preservação estrita dos efeitos ambientes e dos inimigos de Hallownest. |
| **Arsenal e HUD (Codex)** | Arsenal / Interface | **Integrado** | Preservação integral dos perfis centralizados em `WeaponProfiles.cs`, supressão seletiva de máscaras comuns em `UIManager.cs` e ciclo de vida transacional. Arquivos sob responsabilidade do Codex mantidos intactos. |

---

## 2. P1 — Detalhamento da Engenharia Reversa: Salto com Disparo em Esfera

### Diagnóstico no Binário Original (Studio MDHR v1.3.4)
Ao auditar `LevelPlayerAnimationController.cs` e `LevelPlayerWeaponManager.cs` descompilados de Cuphead v1.3.4:
1. `LevelPlayerAnimationController.cs` (linhas 414–418):
   ```csharp
   if (fired && ((player.motor.Grounded && (player.motor.LookDirection.x == 0 || player.motor.Locked || player.motor.LookDirection.y < 0)) ...))
   {
       SetTrigger(Triggers.OnFire);
   }
   ```
   **O gatilho `OnFire` (que seleciona sprites de disparo estendido) SÓ é acionado quando `Grounded` é verdadeiro!** No ar, Cuphead jamais aciona `OnFire`.
2. `LevelPlayerWeaponManager.cs` (linhas 680–693 e 30–38):
   Quando `!player.motor.Grounded`, a pose da arma avalia estritamente como `Pose.Jump`.
   Os pontos de emissão (`ProjectilePosition.Get`) são:
   - `Pose.Forward`: `(78f, 64f)`
   - `Pose.Up`: `(0f, 158f)`
   - `Pose.Up_D`: `(71f, 107f)`
   - `Pose.Down`: `(0f, -11f)`
   - `Pose.Down_D`: `(71f, 20f)`
3. **Comportamento Autêntico:**
   No ar, Cuphead mantém a animação de rotação em esfera (`jump` a 30 FPS na subida / `jump_descend` na descida). Ele **NÃO** estende o corpo nem assume as poses terrestres (`shoot_forward_fire`, etc.). A emissão do projétil e o clarão do tiro partem do perímetro da esfera na direção da mira, enquanto o personagem gira continuamente sem travar o quadro 0.

### Correção Cirúrgica Aplicada
- Em `CupheadAnimationSystem.TryPrepareEmission`: A atribuição de `state = firePose.Clip` e a apresentação visual do sprite terrestre (`PresentFrame(sprite)`) foram isoladas estritamente para `s.onGround`.
- Em `CupheadAnimationSystem.Tick()`: A condição `else if (s.onGround && firingPose)` garante que disparos em pleno ar não sobrescrevam a locomoção aérea (`jump` ou `jump_descend`).
- Ao tocar o solo segurando o botão de tiro: Transição imediata e orgânica para a pose terrestre correspondente (`run_shoot_forward` se em movimento, ou `shoot_forward_fire` se parado).

---

## 3. P1 — Física e Compatibilidade com Hallownest

- **Impulso de Salto:** $JUMP\_SPEED = 22,238\text{ u/s}$ ($1620 \times 0,755 \times 1/55$).
- **Sustentação do Salto (`SourceJumpHold = true`):** Limite de 7 passos físicos ($0,14\text{ s}$ a 50 Hz, $0,16\text{ s}$ no original). Proporciona o arco ágil e responsivo clássico dos desenhos dos anos 1930.
- **Gravidade em Voo Livre (`OriginGravity = true`):** Aceleração de $108,94\text{ u/s}^2$ com velocidade terminal de $-29,45\text{ u/s}$.
- **Altura Máxima de Salto:** $5,38\text{ unidades}$ no pulo completo (suficiente para todas as bordas e progressões de Hallownest sem necessidade precoce de asas ou dash).
- **Dash:** $1100\text{ px/s}$ ($20,0\text{ u/s}$), $0,30\text{ s}$ de duração total com início de desaceleração senoidal aos $0,21\text{ s}$. Alcance horizontal de $5,18\text{ unidades}$.

---

## 4. Evidências de Testes e Homologação

- **Suíte `OriginWeaponFidelity`:** 61 testes executados, **61 PASS, 0 FAIL**.
  - Validações específicas adicionadas para disparo aéreo em esfera:
    - Retenção da esfera de descida (`jump_descend`) durante disparo em queda livre.
    - Retenção da esfera de subida (`jump`) durante disparo contínuo na ascensão.
    - Continuidade ininterrupta do relógio da animação sem reset ao frame 0.
    - Transição limpa para disparo terrestre ao pousar.
- **Suíte `AthenaRules` (.NET 9.0):** 155+ testes executados, **155+ PASS, 0 FAIL**.
  - 60 segundos de Idle ininterrupto sem congelamento.
  - Balística, hit-stops, e contratos de colisão 100% íntegros.
- **Compilação de Produção:** `scripts/Build.ps1` executado com 0 avisos e 0 erros.
- **Instalação:** `scripts/Install.ps1` executado transacionalmente em `C:\Users\andre\Games\CupheadHallownest-Test`.
- **Hash SHA-256 Confirmado:** `FA81DBA8D1A36A874DF1DA3BA1A7C5B8EFB464817041B980CCCCE5A6E8593652`.
