# Relatório Técnico de Fidelidade do Parry — Cuphead & Athena Genesis

## 1. Sumário Executivo

O sistema de **Parry** é o pilar mecânico e rítmico central de Cuphead. Sua adaptação para o motor de Hollow Knight (`CupheadHallownest`) exige conciliar a física autêntica dos anos 1930 de Studio MDHR com os contratos de controle rígidos de Team Cherry em Hallownest.

Este relatório documenta a reimplementação de alta fidelidade realizada na branch `research/athena-genesis`, fundamentada em evidências descompiladas de `Assembly-CSharp.dll` (Cuphead v1.3.4), validada contra a suíte de testes de regras (`AthenaRules`) e homologada em ambiente Windows.

---

## 2. Decomposição das Regras Originais de Cuphead

### 2.1 Temporização e Ciclo de Vida do Colisor
```
[Entrada de Pulo no Ar]
        │
        ▼
[Abertura da Janela] ── Duração: 0.20s (LevelPlayerParryController.DURATION = 0.2f)
        │
        ├── Contato Válido?
        │       ├── NÃO ──> [Fim da Janela em 0.20s] ──> ParryState.Ready (Sem novo parry até pousar)
        │       │
        │       └── SIM (Projétil rosa, switch, inimigo c/ Whetstone, P. Turret)
        │               │
        │               ▼
        │       [Hit-Stop / Congelamento de Tela]
        │               ├── Duração: 0.185s (Normal) ou 0.13875s (Whetstone vs Inimigo)
        │               ├── Áudio: sfx_player_parry_slap_01 + sfx_player_parry_axe (se Whetstone)
        │               ├── Buffer de Comandos: Armazena saltos/tiros se restarem < 0.134s
        │               │
        │               ▼
        │       [Impulso Vertical e Recuperação]
        │               ├── Impulso: parryPower = -1.0 (+1620 px/s = 29.45 un/s HK)
        │               ├── Mobilidade: Chamada a LeaveGround() / ResetAirMoves()
        │               ├── Cartas: +1 carta cheia (10/50 em Cuphead, 20/100 em HK)
        │               └── Rearmamento: Permite novo parry no ar imediatamente (consecutivo)
```

---

## 3. As 10 Dimensões de Fidelidade Implementadas

### 3.1 Segundo Toque de Pulo e Prioridades Nativas
- **Regra:** No ar, o toque em Saltar inicia a janela de Parry se o jogador não estiver colado em parede (Wall Jump tem prioridade absoluta) ou no chão (Coyote Time e salto nativo têm prioridade).
- **Contrato Hollow Knight:** Caso o jogador possua Asas do Monarca (Double Jump), o toque no ar sem alvos passíveis de parry aciona o Double Jump nativo, evitando que o jogador perca alcance em plataformas. Caso haja um alvo elegível na proximidade, o Parry assume precedência prioritária.
- **Evidência no Código:** `ParryRules.ShouldStart(pressed, sugar, target, nativeJump, doubleJump)` em `src/ParryRules.cs`.

### 3.2 Animação e Duração Original
- **Duração da Janela:** `0.20s` cravados (`ParryRules.WindowSeconds = 0.20f`).
- **Pose Visual:** Animação autêntica `parry` da folha de sprites original de Cuphead durante o giro do tapa aéreo.
- **Precedência de Poses:** O Parry sobrepõe poses cinemáticas de descida (`jump_descend`) e queda regular (`ParryRules.AirPose`).

### 3.3 Hitbox e Janela de Contato
- **Raio de Detecção:** Esfera de raio `1.60 unidades` no centro do corpo do herói (`ParryRadius = 1.6f`), correspondente ao colisor esférico de Cuphead.
- **Linha de Visão:** Validação de oclusão de terreno (`InteractionBridge.HasLineOfSight`) com layer mask de terreno para impedir parries através de pisos ou paredes sólidas.

### 3.4 Impulso Vertical e Recuperação Aérea
- **Constante Original:** `properties.parryPower = -1.0f` ($1620\text{ px/s}$).
- **Escala Aplicada:** $1620 \times \frac{1}{55} \approx 29.4545\text{ un/s}$.
- **Comparativo:**
  - Salto normal de Cuphead escalado: $22.24\text{ un/s}$.
  - Salto normal do Cavaleiro de Hollow Knight: $16.65\text{ un/s}$.
  - Pogo nativo de Hollow Knight: $15.50\text{ un/s}$.
  - **Novo Impulso de Parry Genesis:** $+29.45\text{ un/s}$ (altura autêntica de saída rápida).
- **Restauração de Recursos:** Invocação a `hero.ResetAirMoves()`, devolvendo imediatamente a capacidade de Dash Aéreo e Pulo Duplo após cada parry bem-sucedido.

### 3.5 Acertos Consecutivos (Chain Parries)
- **Eliminação do Teto Arbitrário:** Removida a barreira de 3 parries aéreos. O contador `aerialParryCount` agora cresce sem limite superior enquanto houver alvos sucessivos no ar, espelhando o design de Cuphead que premia malabarismo aéreo contínuo.
- **Prevenção de Colisão Dupla:** O histórico circular `used.Add(instanceId)` impede que um mesmo projétil ou entidade seja consumido duas vezes no mesmo frame.

### 3.6 Efeitos Visuais e Sonoros Autênticos
- **Tapa de Contato:** Execução imediata de `sfx_player_parry_slap_01.wav` e congelamento temporal de 4 quadros (`FreezeMoment(4)`).
- **Medidor Parcial:** `sfx_player_parry_power_increment_p1.wav`.
- **Medidor Cheio:** Se o parry carregar a 5ª carta (100%), dispara `sfx_player_parry_power_up_full.wav`.
- **Whetstone:** Ao acertar inimigo com o charme, dispara `sfx_player_parry_axe_01.wav`.
- **P. Turret:** Ao acertar a torreta de Crackshot, dispara `sfx_player_weapon_crackshot_turret_parry.wav`.

### 3.7 Recarga do Medidor de Cartas
- **Incremento:** $+20$ unidades no medidor de 100 pontos ($+1\text{ carta inteira}$ por parry).
- **Escalonamento:** Equivalência exata aos $+10$ pontos de Cuphead (em medidor de 50).

### 3.8 Integração dos Charms Específicos
1. **P. Sugar (`charm_parry_plus`):**
   - Polling automático em `ParryBridge.Tick()`: aciona parry sozinho quando o jogador se aproxima de um alvo no ar.
   - Limitado a 1 acionamento automático por salto (`sugarUsedThisAirborne = true`), idêntico à regra de Cuphead.
2. **Whetstone (`charm_parry_attack`):**
   - Primeiro acerto aéreo contra inimigo causa $8 + \text{RoundToInt}(16 \times \text{NailMultiplier})$ de dano.
   - Consumido no primeiro impacto com inimigo, impedindo spam de dano em cadeia aérea (`whetstoneUsedThisAirborne = true`).
3. **Heart Ring (`charm_healer`):**
   - Concede $+1\text{ HP}$ no 1º, 3º e 6º parry bem-sucedido na fase/sessão.
   - Respeita o teto de 3 curas bônus.

### 3.9 Interação Balística e P. Turret
- A torreta implantada pelo ataque EX da Crackshot (`CupheadBullet`) nasce com a tag parryable rosa.
- O golpe de parry interrompe sua ancoragem e a arremessa na direção da mira com velocidade de $2000\text{ px/s}$ ($36.36\text{ un/s}$) e dano de impacto massivo, abatendo inimigos e gastando apenas o saldo balístico restante (`BallisticRules.TurretDamageRemaining`).

### 3.10 Matriz de Compatibilidade com o Mundo de Hallownest
- **Spikes & Pogo:** Pontas de espinhos nativas de Hollow Knight respondem com quique vertical sem dano ao Cavaleiro.
- **Bounce Shrooms:** Cogumelos roxos de Fungal Wastes acionam `BounceLarge(false)` nativo, integrando-se sem desvios de colisão.
- **Projéteis de Inimigos:** Projéteis com sinalizador rosa/parryable são neutralizados no contato, desativando sua hitbox ofensiva.
- **Inimigos com Casca/Escudo:** Respeitam o status `IsInvincible` do `HealthManager`, permitindo o impulso vertical de parry sem causar dano indevido a chefes invulneráveis em transição de fase.

---

## 4. Testes de Regressão Executados

1. **`AthenaRules.exe` (Suíte Standalone C#):**
   - 33 testes executados, 33 aprovados (100% PASS).
   - Validação da velocidade de impulso: `Require(Near(ParryRules.BounceVelocity(Scale), 1620f * Scale))`.
   - Validação da janela de 0.20s: acerto em t=2.12s, perda após janela em t=4.21s.
   - Validação de precedência: Wall Jump > Coyote > P. Sugar > Salto manual.
2. **`Test-AthenaDeployment.ps1` (Script PowerShell):**
   - 10 cenários de instalação atômica, reversão e tolerância a falhas aprovados (10/10 PASS).
3. **Compilação das DLLs:**
   - Produção: `CupheadHallownest.dll` (0 avisos, 0 erros).
   - Verificação: `CupheadHallownest.dll` com flags `ATHENA_VERIFICATION` e instrumentação de telemetria completa.
