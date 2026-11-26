# Relatório de Engenharia Reversa Diferencial — Cuphead Original vs. Athena Omega

## 1. Visão Geral

Este documento apresenta a comparação minuciosa e estruturada entre a implementação original de Cuphead (v1.3.4) e o projeto de integração CupheadHallownest Athena Omega (`research/athena-genesis`). 

A auditoria identificou divergências críticas em subsistemas essenciais de combate e locomoção, definindo as causas raízes, as correções matemáticas aplicadas e a salvaguarda de contratos do motor de Hollow Knight.

---

## 2. Matriz de Auditoria Diferencial por Componente

### 2.1 Subsistema de Parry (`ParryBridge.cs` vs `LevelPlayerParryController.cs` / `AbstractParryEffect.cs`)

| Item | Implementação Original Cuphead | Implementação Prévia Athena Omega | Correção Implementada em Genesis | Riscos de Regressão e Salvaguarda |
| :--- | :--- | :--- | :--- | :--- |
| **Teto de Parries Aéreos Consecutivos** | Ilimitado. `OnParryComplete()` seta `parryManager.state = Ready`, permitindo infinitos parries aéreos sem tocar o chão. Conquista de 5 parries em série. | `ParryBridge.cs` continha `aerialParryCount >= 3`, bloqueando o 4º parry consecutivo no ar. | Removido o teto arbitrário. `aerialParryCount` agora cresce livremente no ar e reseta ao tocar o solo ou agarrar parede (`onGround \|\| wallSliding`). | Nulo. O rastreamento de instâncias atingidas via `used.Add(id)` previne double-hit no mesmo quadro. |
| **Impulso Vertical do Parry** | `velocityManager.y = properties.parryPower` (-1.0 normalizado = $+1620\text{ px/s}$). É 32,45% mais forte que o pulo normal (1223,1 px/s). | Chamava apenas `hero.Bounce()`, que aplica a velocidade nativa de pogo de Hollow Knight ($15.5\text{ un/s}$), muito inferior ao salto escalado ($22.24\text{ un/s}$). | Mantém `hero.Bounce()` para acionar sinalizadores nativos, mas sobrepõe a velocidade com `ParryRules.BounceVelocity(Scale) = 1620 * (1/55) \approx 29.45\text{ un/s}`. | Preserva interação com cogumelos e pontas de espinho nativas sem prender o Cavaleiro. |
| **Recuperação de Mobilidade Aérea** | `LeaveGround()` restaura o estado de salto aéreo. | Não limpava `doubleJumping` nem restaurava o dash aéreo do Hollow Knight. | Adicionada invocação oficial a `hero.ResetAirMoves()`, restaurando Asas do Monarca (Double Jump) e Manto de Asa de Mariposa (Air Dash) após o parry. | Conforme com as regras nativas de Hollow Knight para pogo e com o comportamento aéreo de Cuphead. |
| **Automação do P. Sugar** | `ForceParry()` engatilha parry automaticamente por proximidade ao sair do solo ou concluir dash, mantendo o colisor armado até o contato. | `TryStart` era chamado exclusivamente dentro de `FilterJumpEdge`, exigindo pressionamento físico da tecla de pulo. | Adicionado polling autônomo em `ParryBridge.Tick()`: se o herói estiver no ar, com P. Sugar equipado e sem parry prévio no salto, aciona `TryStart(false)` automaticamente ao detectar alvo no raio de 1.6 un. | Limitado estritamente a 1 acionamento automático por salto (`sugarUsedThisAirborne = true`), idêntico a `hardExitParry` de Cuphead. |
| **Regra de Uso do Whetstone** | `AttackParryUsed = true` no primeiro golpe em inimigo. Causa 16 de dano e só reativa após aterrissar. | `CharmManager.ParryDamage` concedia bônus de 16 de dano em todos os parries do salto indiscriminadamente. | Implementado flag `whetstoneUsedThisAirborne` em `CharmManager`. Apenas o primeiro acerto contra inimigo consome o bônus de dano, resetando em `ResetAirborneParryState()`. | Dano consistente com Cuphead e compatível com o multiplicador de ferrão de Hollow Knight. |
| **Feedback Sonoro de Carta Cheia** | `PlayerStatsManager.cs`: toca som `player_parry_power_up_full` quando o medidor atinge 100%, e som normal de incremento se < 100%. | Tocava invariavelmente `sfx_player_parry_power_increment_p1`. | Condicionado: se `mod.Super.Meter >= 100f`, toca `sfx_player_parry_power_up_full`. Se alvo for P. Turret, toca `sfx_player_weapon_crackshot_turret_parry`. | Fidelidade acústica idêntica à do jogo original. |

---

### 2.2 Subsistema de Locomoção (`MotionBridge.cs` vs `LevelPlayerMotor.cs`)

| Atributo | Original Cuphead | Athena Omega | Diferença Matemática e Temporal | Adaptação e Contrato |
| :--- | :--- | :--- | :--- | :--- |
| **Velocidade de Corrida** | `490 px/s` | `490 * (1/55) = 8.91 un/s` | Cavaleiro nativo corre a `8.30 un/s`. Cuphead é ~7% mais veloz. | Injetado via prefix/finalizer em `HeroController.Move`. Travado a `0` se segurar mira (`IsAimLocked`). |
| **Velocidade de Dash** | `1100 px/s` | `1100 * (1/55) = 20.00 un/s` | Cavaleiro nativo possui `20.00 un/s`. Coincidência dimensional exata na escala 1/55. | Duração do dash mantida em `0.30s` (vs `0.25s` de Hollow Knight), com áudio autêntico `sfx_player_dash_01`. |
| **Impulso de Salto** | `1223.1 px/s` (0.755 de 1620) | `1223.1 * (1/55) = 22.24 un/s` | Salto de Hollow Knight é `16.65 un/s`. Salto de Cuphead é ~33% mais veloz na arrancada. | Sustentação analógica (`jumpHoldMax = 0.16s`) preservada no loop de FixedUpdate. |
| **Aceleração da Gravidade** | `5991.78 px/s²` | `5991.78 * (1/55) = 108.94 un/s²` | Gravidade nativa de Hollow Knight varia entre 80 e 90 un/s². | Queda nítida e responsiva com sustentação cinemática e pose `jump_descend`. |

---

### 2.3 Subsistema de Charms (`CharmManager.cs` vs `WeaponProperties.cs`)

| Charm | Comportamento Original Cuphead | Comportamento Athena Omega | Diferencial e Ajuste |
| :--- | :--- | :--- | :--- |
| **Coffee (Super Builder)** | Adiciona 0.40 unidades/segundo em escala de 50 (taxa de 0.80%/s). | Adicionava 0.40 unidades/segundo em escala de 100 (metade da taxa real). | **Corrigido para 0.80 unidades/s**, levando exatamente 25 segundos para completar uma carta (20 unidades). |
| **Heart / Twin Heart** | +1 HP (-5% dano) / +2 HP (-10% dano). | +1 HP / +2 HP aplicados dinamicamente via `HealthScope`. | Proteção estrita contra vazamento em saves nativos de Hollow Knight (`NativeSaveHealthPatch`). |
| **Heart Ring** | Cura no 1º, 3º e 6º parry (máx 3 HP). | Cura no 1º, 3º e 6º parry acionando `hero.AddHealth(1)`. | Parries após 3 curas geram apenas cartas normais de Super, idêntico a Cuphead. |
| **Smoke Bomb** | Invulnerabilidade total durante o dash (0.30s). | Aciona frames de invulnerabilidade e efeito de fumaça. | Compatível com Manto Sombrio nativo de Hollow Knight. |

---

### 2.4 Subsistema Balístico e Projéteis (`CupheadBullet.cs` e `BallisticRules.cs`)

- **Peashooter:** Taxa de disparo `0.11s` (9 tiros/s), dano base `4.0`, velocidade `2250 px/s` ($40.91\text{ un/s}$). Projétil EX com múltiplos pulsos de 8.334 até teto de 25.
- **Lobber:** Trajetória parabólica de aceleração gravitacional $3600\text{ px/s}^2$ ($65.45\text{ un/s}^2$) com dois quiques angulares e detonação em contato com inimigo.
- **Roundabout:** Lançamento frontal a $1400\text{ px/s}$ ($25.45\text{ un/s}$) desacelerando até inversão retrógrada a $2240\text{ px/s}$ ($40.73\text{ un/s}$, fator $1.6\times$).
- **Crackshot & P. Turret:** Projétil reto que se fragmenta no alcance de 290 px; versão EX cria a torreta flutuante rosa passível de parry para lançamento balístico direto.

---

## 3. Avaliação de Impacto e Isolamento de Segurança

1. **Norton e Execução Windows:** Nenhum componente executa comandos não autorizados ou fora do sandbox local. Todos os testes de isolamento atômico em `Test-AthenaDeployment.ps1` foram validados (10/10 PASS).
2. **Preservação de Saves Nativos:** `CharmManager.HealthScope` retira os pontos de vida temporários antes da serialização de save em bancos de Hollow Knight, evitando corrupção de perfis reais.
3. **Rollback Garantido:** A branch `fix/athena-omega-homologation` permanece intacta como baseline de rollback sob o commit `94c3820`. Todas as modificações residem de forma limpa na branch independente `research/athena-genesis`.
