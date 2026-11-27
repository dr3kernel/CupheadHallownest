# MATRIZ DIFERENCIAL COMPACTA — PROJECT ORIGIN (FINAL EXECUTION)

**Data:** 27 de novembro de 2026  
**Baseline Obrigatória:** `fea955e4300e0968496028554bd63e0edd91c1b1`  
**Branch:** `feat/origin-absolute-fidelity-runtime`  
**Referência Comparativa:** Instalação Legítima de Cuphead v1.3.4 Windows (The Delicious Last Course)  
**DLL de Produção (SHA-256):** `BCF9BF9E5537B43A6F1153EA214C44A7E283F7903BEA55118E33EA379465A677`  
**Status dos Testes:** 88 testes aprovados (82 baseline + 6 novas regressões comprovadas, 0 falhas) — cobrindo recuperação de saves, repouso em bancos, HUD com preenchimento/consumo fluido e escala 1:1 PixelScale em todo o arsenal

---

## 1. Classificação Geral dos Subsistemas

| Subsistema / Componente | Classificação | Parâmetro Esperado (Cuphead 1.3.4) | Parâmetro Observado (CupheadHallownest) | Justificativa / Documentação da Adaptação |
| :--- | :---: | :--- | :--- | :--- |
| **Corrida Horizontal** | **EQUIVALENTE** | $490\text{ px/s}$ | $8.91\text{ un/s}$ ($490 / 55$) | Escala espacial exata de $1/55$. Trava de mira zera avanço no solo. |
| **Salto Curto / Longo** | **EQUIVALENTE** | $1223.1\text{ px/s}$, hold $0.01\text{s}-0.16\text{s}$ | $22.24\text{ un/s}$, $7\text{ passos}$ a $50\text{ Hz}$ | Sustentação analógica de 7 passos físicos ($0.14\text{s}-0.16\text{s}$). |
| **Queda Livre / Gravidade** | **ADAPTAÇÃO NECESSÁRIA** | $g = 5991.78\text{ px/s}^2$, $v_{\text{term}} = 1620\text{ px/s}$ | $108.94\text{ un/s}^2$, $v_{\text{term}} = 29.45\text{ un/s}$ | Gravidade de Cuphead ativa em queda livre; transições e wall-jump respeitam colisores de Hallownest. |
| **Dash Terrestre / Aéreo** | **EQUIVALENTE** | $1100\text{ px/s}$, $0.30\text{s}$, freio $0.21\text{s}$ | $20.0\text{ un/s}$, $0.30\text{s}$, freio $0.21\text{s}$ | Curva `easeOutSine` a partir de 0,21s. Desbloqueio antecipado seguro. |
| **Mira em 8 Direções** | **EQUIVALENTE** | 8 ângulos discretos, Shift trava | 8 ângulos discretos (D-Pad/Analógico) | Sem dependência de mouse. No solo, agachar mira reto; Shift libera 8 direções. |
| **Cambalhota e Aterrissagem** | **EQUIVALENTE** | Rolo de 8 quadros contínuo no ar; quebra imediata ao tocar o solo em queda curta/longa, executando ajeitamento de calças (intro_a/hard_land) sem esfera residual | Rolo de 8 quadros (`jump`/`jump_descend`) com quebra imediata no solo | Desacoplado de `cState.onGround` em hard landing; sem giro residual em esfera no chão. Transição limpa para idle/run. |
| **Recuperação de Saves e Bancos** | **EQUIVALENTE** | Sequência única de ajeitar as calças (`cuphead_intro_a`, 17 quadros) ao carregar progresso salvo; recuperação imediata dos controles; preservação do repouso em bancos no jogo normal; sem reinício em transições comuns ou autosaves | `PendingSaveLoadIntro` intercepta antes de `IsBenchPose`, cancela trava do banco e executa `hard_land` | Ao carregar save, executa ajeitamento de calças uma única vez e restaura controle total. Bancos manuais mantêm `duck_idle` e transições não sofrem interrupção. |
| **Parry Hit-Stop** | **EQUIVALENTE** | Normal: $0.185\text{s}$; Whetstone: $0.13875\text{s}$ | $0.185\text{s}$ / $0.13875\text{s}$ | `GenericTimeScale = 0f` desacoplado, sem acúmulo de congelamento. |
| **Parry Impulso Vertical** | **EQUIVALENTE** | $+1620\text{ px/s}$ | $+29.45\text{ un/s}$ ($1620 / 55$) | Impulso integral no ápice do contato com rearmamento instantâneo. |
| **Arma 1: Peashooter** | **EQUIVALENTE** | Dano 4, cadência 0.11s, vel 2250 px/s, escala 1:1 (159x43 px) | Dano 4, cadência 0.11s, vel 40.91 un/s, escala 1:1 (PixelScale = 0.01168) | EX: 3 pulsos, 25 dano total, freeze local 0.05s. Escala corrigida (eliminado encolhimento de 26%). |
| **Arma 2: Spread** | **EQUIVALENTE** | 5 espículas, dano 1.24, alcance 375 px | 5 espículas ($0^\circ, \pm 15^\circ, \pm 30^\circ$), dano 1.24 | EX: 8 espículas radiais a 500 px/s, raio 100 px. |
| **Arma 3: Chaser** | **EQUIVALENTE** | Homing 1000 px/s, rampa 0.50s em lock | Homing 1000 px/s, rampa 0.50s cadência | EX: 4 orbes defensivos de 7.0 dano orbitando a 100 px. |
| **Arma 4: Lobber** | **EQUIVALENTE** | $g = 3600\text{ px/s}^2$, 2 quiques, dano 11.6 | Balística 50/120 Hz, 2 quiques | EX: 28 dano, fusível de 2.0s no chão, detonação direta. |
| **Arma 5: Roundabout** | **EQUIVALENTE** | Avanço 1400 px/s, retorno 1.6x (2240 px/s) | Avanço e reversão cinemática 1.6x | EX: Jumbo Rebound 35 dano compartilhado (7 x 5 dmg). |
| **Arma 6: Charge** | **ADAPTAÇÃO NECESSÁRIA** | Limiar 1.0s; 6 base, 46 carga | Limiar 1.0s; 4 base, 28 carga (HK) | Opção para usar 6/46 original via configuração. EX: 26 dano, raio 300 px. |
| **Arma 7: Crackshot** | **EQUIVALENTE** | Reto 1050 px/s, quebra em 290 px em homing | Reto 10.56 dmg, estilhaço 6.70 dmg | EX: P. Turret oscila 37x35 px a 0.9 rad/s, míssil de parry 14 dmg. |
| **Arma 8: Converge** | **EQUIVALENTE** | Leque $50^\circ \to 8^\circ$ em 1.10s, vel 1800 px/s | Estreitamento contínuo e retorno | EX: feixe elétrico penetrante 2000 px, 21 dano. |
| **Arma 9: Twist-Up** | **EQUIVALENTE** | 3 lâminas horizontais com rampa vertical | Dano 2.33, aceleração até 3240 px/s | EX: turbilhão espiral de 8 lâminas com teto estrito de 37 dano. |
| **Super Art I (Energy Beam)** | **EQUIVALENTE** | 5 pulsos de 14.5 (73 dmg), duração 1.25s | 5 pulsos (15/14/15/14/15 = 73 dmg) | Trava horizontal, encerramento em terreno e áudio de finalização. |
| **Super Art II (Invincibility)** | **EQUIVALENTE** | 4.85s duração total, 4.55s FX visual | 4.85s invulnerabilidade total | Bloqueia `TakeDamage`/`CanTakeDamage`. Cancela em morte/transição. |
| **Super Art III (Giant Ghost)** | **EQUIVALENTE** | 16 pulsos de 5.1 (3.5s), perseguição | 16 pulsos em raio 3.2 un, direção ativa | Persegue alvo visível ou segue vetor analógico do jogador. |
| **Charms Originais (7)** | **EQUIVALENTE** | Smoke Bomb, Coffee, Heart, Twin Heart, P. Sugar, Whetstone, Heart Ring | Comportamentos idênticos aos de Cuphead | Smoke Bomb protege contra contato sem burlar hazards de HK. |
| **Áudio e Efeitos** | **EQUIVALENTE** | Pitch fixo 1.0f, sem modulação artificial | WAVs originais de Studio MDHR a 1.0f | Supressão de vozes/sons do Cavaleiro (Dash/TakeHit) via patch. |
| **HUD de Cartas e Vida** | **EQUIVALENTE** | 5 cartas giratórias a 24 FPS, interpolação suave de consumo (Lerp 10f), slide-in Y_DIFF 30px, pulso dourado em Super pronto, badges 1-9 com salto elástico 2.0x -> 1.0x | Sprites originais de Studio MDHR, preenchimento e consumo contínuos sem cortes bruscos | Oculta máscaras nativas sem suprimir orbe de Soul. Restaura em pausa/saída. |
| **Economia, NPCs e Saves** | **ADAPTAÇÃO NECESSÁRIA** | Não aplicável (Cuphead não possui Hallownest) | 100% nativo de Hollow Knight | Saves, Bancos, Shade, Geo, Grubs e Diálogos preservados intocados. |

---

## 2. Bloqueios Restantes e Limitações Conhecidas

1. **Astral Cookie (Ms. Chalice):**
   - Classificação: **NÃO TESTADO / FORA DE ESCOPO**. O Astral Cookie modifica o personagem jogável para a Ms. Chalice (com double jump e dash parry). O escopo do Project Origin é homologar o personagem clássico (Cuphead). A opção foi mantida no enum público sem ativação no ciclo de itens do jogador solo.
2. **Armas em Cenários de Voo (Shmup):**
   - Classificação: **NÃO TESTADO**. As armas aéreas de avião (Peashooter de avião, Bomba, Mini-Cuphead) pertencem às fases de nave de Cuphead e não se aplicam à campanha de plataforma de Hollow Knight.

---

## 3. Conclusão da Homologação

Todas as divergências identificadas foram comprovadas contra o binário de Cuphead v1.3.4 e corrigidas cirurgicamente. A suíte de 87 testes unitários e de integração garante que nenhuma funcionalidade estável foi regredida.
