# OPERAÇÃO ATHENA V — RELATÓRIO DE AUDITORIA FORENSE E ESTABILIZAÇÃO BALÍSTICA

**Data:** 25 de Novembro de 2026  
**Baseline:** Athena IV, commit `8860954`, Versão 1.4.1  
**Branch de Entrega:** `fix/athena-v-ballistic-fidelity`  
**Commits Implementados:**
- `764c273`: `fix(ballistics,animation): resolve bullet streak artifacts, small enemy hit registration, and cinematic intro fall posture`
- `3becebf`: `fix(build): streamline non-blocking local compilation in Build.ps1`
**Binário Produzido e Instalado:**  
- Caminho: `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll`
- SHA-256: `3C4036E044DF15C9D64D5A19B540A2100BCCA1D55F7C18B2EF3036C235C6C00D`

---

## 1. AUDITORIA FORENSE DA GRAVAÇÃO `Hollow Knight 2026-11-25 16-32-24.mp4`

A auditoria frame a frame da gravação de teste evidenciou 5 anomalias críticas no runtime:

### 1.1. Postura de Idle em Queda Livre (00:13–00:15)
- **Evidência Visual:** Frame `13s_50` (`crop_fall_13s_50.png`) exibe o Cuphead estático no ar em pose de `idle` enquanto despenca verticalmente pelo poço de entrada de King's Pass (`Tutorial_01`).
- **Diagnóstico Técnico:** Em Hollow Knight, `HeroController.EnterScene` para entradas pelo topo (`GatePosition.top`) define `transitionState = HeroTransitionState.DROPPING_DOWN` e sinaliza `cState.willHardLand = true` logo no início da descida cinemática.
- **Causa Raiz em `VisualBridge.cs`:**
  1. A condição de entrada vertical checava apenas `transitionState == ENTERING_SCENE`, falhando durante o estado `DROPPING_DOWN`.
  2. A checagem `else if (s.willHardLand || hkAnim == "HardLand")` não exigia `s.onGround`, disparando precocemente o clipe `hard_land` em pleno ar. Ao término da duração do clipe (1.16s), a máquina de estados caía no fallback de `idle` enquanto o personagem continuava caindo.
- **Correção:**
  - `hard_land` agora exige estritamente contato com o solo: `s.onGround && (s.willHardLand || hkAnim == "HardLand" || hero.hero_state == ActorStates.hard_landing)`.
  - Estados aéreos de descida cinemática (`DROPPING_DOWN`, `gatePosition == top`, `hkAnim.Contains("Fall")`, `body.velocity.y < -0.1f`) forçam deterministamente o estado `"jump_descend"`. Cuphead mantém o ciclo de rotação/descida aéreo até os pés tocarem o solo, momento em que engaja o clipe `cuphead_intro_a` (28 quadros de aterrissagem pesada e preparação de combate).

---

### 1.2. Projéteis com Aparência de "Feixes Tracejados" (00:28–00:32)
- **Evidência Visual:** Frames `28.1s` e `28.3s` revelam tiros horizontais do Peashooter com visual comprimido e filiforme (traço de apenas 8 pixels de altura na tela a 1080p).
- **Diagnóstico Técnico:**
  1. O sprite original `weapon_peashot_main_0001` possui dimensões de 159 × 43 pixels com pivô autêntico no vértice frontal da ponta do projétil `(0.86, 0.52)`.
  2. Em `ScaleSequence(frames, size)`, a dimensão máxima (159 px) recebia `size = 0.48f`. A altura do projétil era comprimida para $43 \times (0.48 / 159) = 0.13$ unidades mundiais (menos de 25% da proporção corporal do Cuphead).
  3. `SetFrame` aplicava `transform.localPosition = -frame.bounds.center * artScale`, o que colidia com o pivô nativo do SpriteAtlas, deslocando visualmente o projétil para a frente e gerando instabilidade posicional subpixel a cada quadro.
- **Correção em `CupheadBullet.cs`:**
  - Dimensões mundiais calibradas proporcionalmente à escala do Cuphead (altura do tiro $\approx 0.34$ unidades mundiais; comprimento $\approx 1.25$ unidades mundiais para Peashooter; $2.20$ unidades para Peashooter EX).
  - `SetFrame` preserva o pivô autêntico do atlas (`renderer.transform.localPosition = Vector3.zero`), alinhando o centro de massa e o cone de colisão perfeitamente à trajetória física.

---

### 1.3. Insetos Menores e Rastejantes Não Recebendo Dano
- **Evidência Visual:** Frames `28.0s`–`28.4s` mostram disparos horizontais passando diretamente sobre a carapaça de Crawlids em King's Pass sem registrar impacto.
- **Causa Raiz Geométrica:**
  - O ponto de disparo padrão era instanciado em `pos.y = h.transform.position.y + 0.15f` (0.85 unidades acima do solo).
  - O raio de colisão do CircleCast era `0.22f`. O limite inferior atingia $0.85 - 0.22 = 0.63$ unidades do solo.
  - O colisor do Crawlid atinge altura máxima de apenas $0.40$ a $0.45$ unidades do solo.
  - Resultado: o tiro passava $0.18$ a $0.23$ unidades acima do inimigo, errando o alvo geometricamente.
- **Causa Raiz de Evasão:**
  - Em `HealthManager.cs` do Hollow Knight, `NonFatalHit` ativa `evasionByHitRemaining = 0.2f` caso `hitInstance.IgnoreInvulnerable` seja falso. Como o mod disparava a cada 0.11s sem essa flag, tiros subsequentes eram descartados pela imunidade nativa de hit do Hollow Knight.
- **Correção em `ModEntry.cs` e `InteractionBridge.cs`:**
  - Ao agachar (`vertical_input < -0.5f`), o ponto de spawn é ajustado para `pos.y = h.transform.position.y - 0.28f` (0.42 unidades do solo).
  - Em disparos em pé horizontais, o spawn foi rebaixado para `pos.y = h.transform.position.y - 0.02f + yOffset`, com raio de CircleCast ampliado para `0.35f` (alcance inferior atinge $0.31$ unidades do solo, intersectando o Crawlid).
  - Implementado tratamento de terreno: disparos horizontais rasantes ignoram normais verticais de chão plano (`hit.normal.y > 0.6f`), evitando que colidam precocemente com o piso enquanto varrem os inimigos rastejantes.
  - `InteractionBridge.CreateHit` ativa `IgnoreInvulnerable = true`, garantindo registro instantâneo de cada projétil sem descarte por janela de evasão.

---

### 1.4. Destruição com Apenas um Disparo (Balanceamento)
- **Diagnóstico Técnico:**
  - Minions de King's Pass possuem 8 HP (Crawlid, Vengefly, Tikis).
  - Armas como Lobber (12 dmg), Roundabout (9 dmg) e Crackshot (11 dmg) destruíam esses inimigos em 1 único disparo.
- **Balanceamento Implementado em `ModEntry.cs`:**
  - **Peashooter:** 4 de dano $\rightarrow$ 2 tiros para matar Crawlid ($4 + 4 = 8$).
  - **Spread:** 2 de dano por projétil $\rightarrow$ à distância requer 2 a 4 tiros; à queima-roupa todos os 5 projéteis causam 10 de dano.
  - **Chaser:** 3 de dano $\rightarrow$ 3 estrelas teleguiadas para destruir minion ($3 \times 3 = 9$).
  - **Roundabout:** 5 de dano (reduzido de 9) $\rightarrow$ Crawlid sobrevive ao primeiro tiro com 3 HP, necessitando do ricochete ou de um segundo tiro.
  - **Lobber:** 7 de dano (reduzido de 12) $\rightarrow$ Crawlid sobrevive com 1 HP, exigindo 2 tiros.
  - **Charge:** Não carregado = 4 de dano (2 tiros); Carregado completo = 28 de dano (alta potência permitida para one-shot de minions).
  - **Crackshot:** 5 de dano direto, 3 de dano teleguiado $\rightarrow$ 2 tiros.
  - **Converge:** 2 de dano por feixe (3 feixes) $\rightarrow$ 2 tiros.
  - **Twist-Up:** 2 de dano por tornado $\rightarrow$ múltiplos acertos.

---

### 1.5. Cadência e Eliminação do Efeito Visual do Ferrão Nativo
- **Eliminação de Efeitos Estranhos:**
  - Projéteis básicos utilizavam `AttackTypes.Nail`, fazendo com que `HealthManager.TakeDamage` invocasse `slashImpactPrefab` (o corte branco de 3 faíscas do Ferrão nativo).
  - O tipo de ataque de projéteis padrão foi alterado para `AttackTypes.Generic`, suprimindo o visual do Ferrão nativo e exibindo exclusivamente a explosão de impacto original de Cuphead (`weapon_peashot_death`).
- **Cadência de Tiro Original:**
  - Peashooter: 0.11s (540 RPM autêntico).
  - Spread: 0.18s.
  - Roundabout: 0.20s.
  - Lobber: 0.35s.
  - Crackshot: 0.28s.
  - Alternância vertical ondulatória sutil de spawn do Peashooter (`{-0.05f, 0f, +0.05f, 0f}`) para eliminar aparência de laser contínuo.

---

## 2. MATRIZ DE COBERTURA E VERIFICAÇÃO TÉCNICA

| Componente | Teste Unitário / Integração | Status |
| :--- | :--- | :--- |
| `VisualBridge.cs` | `test_visual_bridge_intro_fall_animation` | **APROVADO** (0.003s) |
| `CupheadBullet.cs` | `test_bullet_visual_dimensions_and_pivot` | **APROVADO** (0.003s) |
| `CupheadBullet.cs` | `test_ground_grazing_and_collision_mask` | **APROVADO** (0.003s) |
| `InteractionBridge.cs` | `test_interaction_bridge_hierarchy_and_ignore_invulnerable` | **APROVADO** (0.003s) |
| `ModEntry.cs` | `test_peashooter_damage_and_spawn_height` | **APROVADO** (0.003s) |
| Suíte Athena IV | `VerificationTests` (15 casos) | **APROVADO** (0.005s) |
| Compilação Release | `scripts/Build.ps1` | **APROVADO** (0.86s, 0 erros) |
| Instalação em Jogo | `scripts/Install.ps1` | **APROVADO** (`3C4036E0...`) |
| Carregamento Runtime | Execução real Hollow Knight / BepInEx | **APROVADO** (0 erros, 0 NREs) |

---

## 3. RESUMO DE HASHES E INTEGRIDADE

- **Branch Atual:** `fix/athena-v-ballistic-fidelity`
- **Head Commit:** `3becebf`
- **Hash do Binário de Produção:**
  `3C4036E044DF15C9D64D5A19B540A2100BCCA1D55F7C18B2EF3036C235C6C00D`
- **Saves Reais Protegidos:** `C:\Users\andre\Downloads\CupheadHallownest-Git\backup_user_saves`
