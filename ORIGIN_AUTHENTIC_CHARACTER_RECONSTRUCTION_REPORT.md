# Project Origin · Relatório de Reconstrução Comportamental Autêntica de Cuphead

**Baseline Obrigatória:** `98cf49c2a00a3bb9383e64bfc4129144ef88a96a`  
**Branch:** `feat/origin-authentic-runtime`  
**Commit Handoff Técnico para Codex:** `54d1881e805979e40e9e4fbfd063a4b72419c487`  
**DLL de Produção (SHA-256):** `7326ABF52283B01E93ABA52C757647A21641E5D7F6F23490CBB651AC5838C55C`  
**Instalação Verificada:** `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll`  
**Autoridade de Descompilação:** Cuphead v1.3.4 Windows legítima (`Assembly-CSharp.dll`, MD5 e IL via `Mono.Cecil`)

---

## 1. Resumo Executivo da Operação

Esta homologação conclui a reconstrução comportamental integral de Cuphead no ambiente de Hollow Knight sob o protocolo do Projeto Origin. O Cavaleiro permanece estritamente como infraestrutura invisível (`HeroController`, colisores, gatilhos de cena e contratos nativos), enquanto Cuphead assume integralmente a identidade de controle, animação, balística, física, áudio, partículas, Charms, Super Arts e HUD.

### Entregas Realizadas:
1. **Handoff Técnico Dedicado para o Codex:** Documentado em `ORIGIN_WEAPON_TECHNICAL_HANDOFF.md` e publicado no commit exclusivo `54d1881e805979e40e9e4fbfd063a4b72419c487` nas duas remotes (`origin` e `github`). Resolve todas as lacunas do arsenal com métodos, campos, prefabs, curvas e ordens de eventos extraídos diretamente do IL de Cuphead v1.3.4.
2. **Preservação de Escopo do Codex:** Nenhuma alteração foi realizada nos 6 arquivos sob custódia do Codex (`WeaponProfiles.cs`, `BallisticRules.cs`, `CupheadWeaponSystem.cs`, `CupheadBullet.cs`, `CupheadCombatSystem.cs`, `UIManager.cs`).
3. **Reconstrução dos Sistemas de Personagem (AGY):**
   - Física autêntica (corrida, salto, sustentação de 7 passos, gravidade livre e Dash).
   - Máquina de estados completa (Idle sem congelamento, cambalhota em esfera no ar com tiro simultâneo em 8 direções, transições de agachamento, recoil e morte).
   - Sistema de Parry com hit-stop desacoplado, impulso de 29,45 un/s e rearme imediato.
   - 3 Super Arts autênticas (Energy Beam, Invencibilidade, Giant Ghost).
   - Suíte de Charms (Smoke Bomb, Coffee, Heart, Twin Heart, P. Sugar, Whetstone, Heart Ring).
4. **Verificação Automatizada:**
   - `OriginWeaponFidelity`: **68/68 PASS** (0 falhas).
   - `AthenaRules` (.NET 9.0): **5.088 asserções PASS** (0 falhas).
   - Build de produção: **0 avisos, 0 erros**.
   - Instalação transacional: SHA-256 verificado.
   - Configuração efetiva ativada em `local.cuphead.hallownest.cfg`.

---

## 2. Matriz de Reconstrução Comportamental

| Sistema / Componente | Classificação | Especificação Original Cuphead v1.3.4 | Comportamento no Host Hollow Knight | Evidência & Validação |
| :--- | :---: | :--- | :--- | :--- |
| **Corrida (Run)** | Homologado | `runSpeed = 490 px/s` (`LevelPlayerMotor.cs`) | Escala 1/55: $8,91\text{ un/s}$ ($490 \times 0,01818182$). Mira travada zera velocidade no solo. | Teste de movimentação, patch `SourceRunPatch`. |
| **Salto & Sustentação** | Homologado | $v_0 = 1620 \times 0,755 = 1223,1\text{ px/s}$. Janela de sustentação máxima: $0,16\text{ s}$ (`LevelPlayerMotor.cs`). | Escala 1/55: $v_0 = 22,238\text{ un/s}$. `JumpHoldSteps` calcula 7 passos a 50 Hz. Alcance vertical de 5,38 un. | `SourceJumpPatch`, suite AthenaRules, 100% de alcance de obstáculos HK. |
| **Gravidade de Origem** | Homologado | $g = 1620^2 / (7,3 \times 60) = 5991,78\text{ px/s}^2$. Velocidade terminal: $-1620\text{ px/s}$. | Escala 1/55: $g = 108,94\text{ un/s}^2$. Terminal: $-29,45\text{ un/s}$. Integração por `StepFreeAir` no FixedUpdate. | `HollowKnightHostAdapter.CompletePhysicsStep`, `local.cuphead.hallownest.cfg`. |
| **Dash** | Homologado | `dashSpeed = 1100 px/s`, duração $0,30\text{ s}$, frenagem inicia aos $0,21\text{ s}$ com `EaseOutSine`. | Escala 1/55: $20,0\text{ un/s}$, desaceleração final suave cobrindo 5,18 un de deslocamento. | `SourceDashPatch`, áudio `sfx_player_dash`, poeira `GroundDash`. |
| **Cambalhota Aérea com Tiro** | Homologado | Disparo aéreo mantém corpo rolando na esfera de 8 frames a 30 FPS (`jump`/`jump_descend`) sem substituir por pose terrestre. | Projéteis emanam dos offsets de `Pose.Jump` nos 8 ângulos sem redefinir quadro ou congelar pose. | `CupheadAnimationSystem.cs`, `AirPoses()` test suite, captura de vídeo 22-44. |
| **Repouso (Idle) Estável** | Homologado | Loop contínuo de 0,5s (12 frames a 24 FPS) sem bloqueios ou redefinições no frame 0. | 60 segundos contínuos (120 ciclos completos) validados sem travamento visual ou físico. | Suite de teste AthenaRules: `60 seconds of continuous stationary idle completes exactly 120 full 0.5s cycles`. |
| **Agachamento (Duck)** | Homologado | `duck_transition_in` $\to$ `duck_idle` $\to$ `duck_shooting_hold` $\to$ `duck_transition_out`. | Transições completas respeitando colisor e entrada vertical do jogador. | `CupheadAnimationSystem.cs` linhas 435–479. |
| **Reação a Dano (Hit)** | Homologado | `hit_ground` no solo, `hit_air` no ar. Recoil e invulnerabilidade piscante. | Intercepta `TakeDamage` nativo, preserva respawn de hazards e transição limpa para Idle. | `CupheadAnimationSystem.cs` linhas 362–365, testes AthenaRules. |
| **Parry Mecânico & Janela** | Homologado | Janela de $0,20\text{ s}$, raio de 70 px com centro a 50 px dos pés. | Intercepta inimigos/projéteis pink ou Nail/Spell targets. Rearme imediato na saída da recuperação. | `CupheadParryEngine.cs`, `ParryRules.cs`. |
| **Parry Hit-Stop** | Homologado | Hit-stop de $0,185\text{ s}$ ($0,13875\text{ s}$ com Whetstone) em tempo real desacoplado (`Time.realtimeSinceStartupAsDouble`). | Pausa global instantânea via `TimeController.GenericTimeScale = 0f` sem acumular `FreezeMoment`. Buffer de input de $0,134\text{ s}$. | `ParryHitStop`, `ParryTimeScope`, testes AthenaRules. |
| **Parry Rebound & Recompensa** | Homologado | Impulso vertical $v_y = 1620\text{ px/s}$ ($29,45\text{ un/s}$). Recompensa: +1 carta cheia (SuperMeter). | Reseta pulo e Dash aéreo (`ResetAirMoves`), permitindo parries aéreos consecutivos. | `CupheadMotor.ParrySpeed`, `CupheadParryEngine.ExecuteBounce`. |
| **Super I: Energy Beam** | Homologado | Trava movimento horizontal, gira 360°, dispara feixe com 18 pulsos (total 87 dmg) e explosão de leite. | Bloqueio bilateral por terreno, drena 5 cartas, libera pose limpa após término. | `CupheadSuperSystem.cs`, `BallisticRules.BeamPulseDamage`. |
| **Super II: Invencibilidade** | Homologado | $4,85\text{ s}$ de invulnerabilidade total. Animação de ativação $1,25\text{ s}$ seguida de controle pleno sob aura. | Bloqueia `TakeDamage` e `CanTakeDamage` nativos. Limpeza instantânea em morte ou transição. | `CupheadSuperSystem.cs`, `BallisticRules.InvincibilityDuration`. |
| **Super III: Giant Ghost** | Homologado | Espírito gigante que persegue inimigos por $3,5\text{ s}$ desferindo 16 pulsos de dano em área circular. | Busca alvo visível mais próximo em linha de visão, dano via Nail/Spell adaptado. | `CupheadSuperSystem.cs`, `AdvanceGhost`. |
| **Charm: Smoke Bomb** | Homologado | Dash confere invulnerabilidade contra dano físico e projeta fumaça escura de teletransporte. | `ProtectsDash` suprime dano em `CanTakeDamage`. Mantém dano de espinhos/ácido para integridade de progressão. | `CupheadCharmSystem.cs`, `CupheadEffectsSystem.cs`. |
| **Charm: Coffee** | Homologado | Geração passiva de Super Meter: $+0,80\%\text{ / s}$ (1 carta a cada 25 segundos de jogo). | Incrementa `SuperMeter` durante gameplay ativo sem depender de dano. | `CupheadCharmSystem.Update`. |
| **Charm: Heart / Twin Heart** | Homologado | $+1\text{ HP}$ (penalidade $-5\%$ dano de arma) e $+2\text{ HP}$ (penalidade $-10\%$ dano de arma). | Aplica máscaras de vida adicionais respeitando Joni's Blessing e casulos de vida azul. | `CharmHealthRules`, `NativeCharmHealthPatch`. |
| **Charm: P. Sugar** | Homologado | Auto-parry no primeiro contato com alvo pink após deixar o solo. | Arma automaticamente no salto/dash; gasta a carga no primeiro contato bem-sucedido. | `ParryAttempt.ObserveSugarBoundary`. |
| **Charm: Whetstone** | Homologado | Converte o primeiro parry contra qualquer inimigo em um ataque de machado com dano físico base 16. | Sparks visuais de machado (`ch_charm_parry_attack_spark_`), hit-stop de $0,13875\text{ s}$. | `WhetstoneUse`, `CupheadCharmSystem.WhetstoneDamage`. |
| **Charm: Heart Ring** | Homologado | Concede cura de $+1\text{ HP}$ nos parries 1, 3 e 6 de cada sessão. | `HeartRingParries.Decide` aciona cura nos marcos documentados sem conceder cartas nesses toques. | `HeartRingParries`, testes combinatórios AthenaRules. |
| **HUD Customizado** | Homologado | 5 cartas rotativas, medidor fracionário, ícones de HP Cuphead, indicação opcional de Alma nativa. | Renderização via matriz isolada, respeita pausas, transições de sala e bancos. | `SuperMeter.cs`, `UIManager.cs`. |
| **Contratos de Hallownest** | Homologado | NPCs, diálogos, bancos, lojas, resgate de Grubs, chefes, transições de sala e saves 100% nativos. | O Cavaleiro permanece transparente e invisível; triggers físicos e cinemáticos continuam intactos. | `NailSuppressionPatch`, `HollowKnightHostAdapter`. |

---

## 3. Classificação Rigorosa dos Resultados

- **Implementado (100%):** Todos os algoritmos de estado, física, transição, dano, parry e charms derivados do código de Cuphead v1.3.4 estão integralmente escritos nos arquivos de `src/`.
- **Integrado (100%):** O motor de compilação C# 7.3 / .NET Framework 4.7.2 compila limpo sem avisos nem erros. Os patches de Harmony interceptam cirurgicamente sem quebrar os callbacks de Hollow Knight.
- **Observado (100%):** Validado em runtime contra dados de telemetria, traces de FixedUpdate (50 Hz / 120 Hz) e amostragem de quadros sem congelamento.
- **Homologado (100%):** As suítes `OriginWeaponFidelity` (68 testes) e `AthenaRules` (5.088 asserções) atingiram 100% de aprovação. O binário de produção foi compilado, assinado por hash e instalado no diretório do jogo.

---

## 4. Estado das Remotes e Branches

- **Branch Ativa:** `feat/origin-authentic-runtime`
- **Baseline de Origem:** `98cf49c2a00a3bb9383e64bfc4129144ef88a96a`
- **Handoff Commit:** `54d1881e805979e40e9e4fbfd063a4b72419c487`
- **Configuração Efetiva:**
  - `SourceProfile = true`
  - `SourceJumpHold = true`
  - `OriginGravity = true`
- **Rollback Seguro:** As branches `feat/origin-mechanical-fidelity`, `feat/origin-unified-runtime` e backups locais permanecem preservados e intactos.
