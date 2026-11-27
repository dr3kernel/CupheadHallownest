# CODEX HANDOFF — ABSOLUTE FIDELITY RUNTIME SPECIFICATION

**Data:** 27 de novembro de 2026  
**Baseline Obrigatória:** `fea955e4300e0968496028554bd63e0edd91c1b1`  
**Branch de Destino:** `feat/origin-absolute-fidelity-runtime`  
**Autoridade de Referência:** Cuphead v1.3.4 (The Delicious Last Course) — `Cuphead_Data\Managed\Assembly-CSharp.dll`  
**Status da Suíte de Testes:** 88 testes aprovados (82 existentes + 6 regressões adicionadas, 0 falhas) — validação completa de saves, bancos, HUD fluido e escala 1:1 PixelScale  
**DLL de Produção (SHA-256):** `A972E591C2A55ECA5F2067963A72007C74D331D93417472BB1CD9B4760E5A9FC`

---

## 1. Escopo e Propósito do Handoff

Este documento estabelece o contrato definitivo de transferência técnica para a conclusão integral da fidelidade mecânica do personagem Cuphead dentro do motor de Hollow Knight. Todos os parâmetros foram obtidos diretamente da desmontagem gerenciada de `Assembly-CSharp.dll` (v1.3.4) de Cuphead e confrontados com `src/`.

---

## 2. Especificação do Arsenal (9 Armas e 9 Tiros EX)

A conversão espacial obedece estritamente à escala analítica $S = \frac{1}{55} \approx 0.01818182\text{ un/px}$.

### 2.1 Peashooter (`LevelWeaponPeashot`)
- **Básico:** Dano `4.0`, cadência fixa `0.11s`, velocidade `2250 px/s` ($40.91\text{ un/s}$), raio de colisão `0.35 un`, escala de renderização 1:1 (`PixelScale = 0.01168014f`) eliminando a redução indevida de 26% anterior.
- **EX:** Dano `8.334` por pulso (teto de `25.0`), 3 pulsos compartimentados com espaçamento mínimo, velocidade `1500 px/s`, escala 1:1 autêntica, freeze local de `0.05s` no projétil sem paralisar o herói ou o mundo.

### 2.2 Spread (`LevelWeaponSpreadshot`)
- **Básico:** Cone autêntico de 5 espículas ($0^\circ, \pm 15^\circ, \pm 30^\circ$), dano `1.24` por projétil, alcance curto `375 px` ($6.82\text{ un}$), cadência `0.13s`, velocidade `2250 px/s`.
- **EX:** Anel radial central de 8 espículas distribuídas a cada $45^\circ$, velocidade `500 px/s`, alcance de expansão `100 px`, dano `4.3` por espícula.

### 2.3 Chaser (`LevelWeaponHoming`)
- **Básico:** Dano `2.85`, velocidade `1000 px/s`, aceleração angular suave (`easeSeconds = 0.40s`). Com mira travada (Aim Lock), rampa de aceleração de cadência de `0.50s` partindo de `0.15s` até `0.11s`, com reinicialização instantânea ao soltar o travamento.
- **EX:** 4 orbes orbitais que formam barreira defensiva a `100 px` do herói, dano de `7.0` cada, liberação ao detectar inimigo em linha de visão, soltura de gatilho ou tempo limite de `2.5s`.

### 2.4 Lobber (`LevelWeaponBouncer`)
- **Básico:** Balística parabólica em $50\text{ Hz}$ e $120\text{ Hz}$, gravidade $3600\text{ px/s}^2$ ($65.45\text{ un/s}^2$), velocidade inicial $1200\text{ px/s}$, dano `11.6`, máximo de 2 quiques no piso antes da expiração.
- **EX:** Projétil pesado com velocidade $1600\text{ px/s}$, gravidade $2750\text{ px/s}^2$, detonação de área imediata ao contato com inimigo (28 Spell dmg) e fusível temporizado de `2.0s` ao repousar sobre terreno ou plataformas móveis.

### 2.5 Roundabout (`LevelWeaponBoomerang`)
- **Básico:** Disparo para frente a $1400\text{ px/s}$, cruzamento de limiar cinemático com reversão vetorial suave, multiplicador de retorno de `1.6x` ($2240\text{ px/s}$), dano `8.5`.
- **EX:** Jumbo Rebound lançado para frente que desacelera até estagnar a $400 \times 110\text{ px}$ em `0.40s`, retém freeze, desfecha até 7 cortes de `5.0` (teto compartilhado de `35.0` dano), retornando com `EaseInSine` para ser capturado pelo jogador.

### 2.6 Charge (`LevelWeaponCharge`)
- **Básico:** Limiar binário rigoroso de `1.0s`. Toque rápido causa dano `6.0` (calibração HK: 4) a $1050\text{ px/s}$; carga completa acumulada causa dano `46.0` (calibração HK: 28) a $1300\text{ px/s}$.
- **EX:** Explosão radial instantânea de raio `300 px` ($5.45\text{ un}$) posicionada a $+125\text{ px}$ de deslocamento frontal, dano único de `26.0`.

### 2.7 Crackshot (`LevelWeaponCrackshot`)
- **Básico:** Projétil reto inicial a $1050\text{ px/s}$ com dano `10.56`. Ao atingir `290 px` ($5.27\text{ un}$), desmembra-se em estilhaço secundário teleguiado de dano `6.70` a $2500\text{ px/s}$.
- **EX:** Implantação da P. Turret no ar. A torreta oscila em padrão senoidal de $37 \times 35\text{ px}$ com frequência de $0.9\text{ rad/s}$ e fase de $\frac{\pi}{2}$. Causa 12 de dano de contato, dispara 5 projéteis de 3,5 de dano. Pode ser golpeada com Parry para ser arremessada como míssil teleguiado de 14 de dano a $2000\text{ px/s}$.

### 2.8 Converge (`LevelWeaponWideShot`)
- **Básico:** Leque trifurcado de feixes elétricos penetrantes, velocidade $1800\text{ px/s}$, dano `2.67` por feixe. Com mira travada, ângulo de abertura fecha de $50^\circ$ para $8^\circ$ ao longo de `1.10s`, reabrindo em `1.80s`.
- **EX:** Feixe colossal de $2000 \times 86.5\text{ px}$, dano penetrante de `21.0`, duração de sustentação de `0.30s`.

### 2.9 Twist-Up (`LevelWeaponUpshot`)
- **Básico:** 3 lâminas arqueadas lançadas horizontalmente (630, 819 e 945 px/s) que aceleram verticalmente até $3240\text{ px/s}$, cadência de `0.20s`, dano `2.33` por lâmina.
- **EX:** Turbilhão espiral de 8 lâminas com dano base de `8.0` por pulso, limitado por teto global estrito de `37.0` de dano por projétil contra entidades múltiplas ou alvos isolados.

---

## 3. Super Arts e Charms

### 3.1 Super Arts
- **Super I (Energy Beam):** Duração de `1.25s`, trava horizontal de movimento, emissão de exatamente 5 pulsos de dano ($15, 14, 15, 14, 15 = 73\text{ dano total}$), interrupção ao contato com parede sólida e encerramento com áudio autêntico `sfx_player_super_beam_end_ground` + explosão.
- **Super II (Invincibility):** Duração total de `4.85s` (`durationInvincible`) e `4.55s` de efeitos visuais (`durationFX`). Bloqueio estrito de dano em `CanTakeDamage` e `TakeDamage`. Encerramento imediato em morte nativa ou transição.
- **Super III (Giant Ghost):** Duração de `3.50s`. 16 pulsos de dano em área circular de raio `3.2 un` ($5.1\text{ dano}$ a cada `0.22s`). Movimenta-se entre $700$ e $1250\text{ px/s}$ perseguindo o inimigo mais próximo em linha de visão ou seguindo o vetor direcional analógico do jogador.

### 3.2 Charms
- **Smoke Bomb:** Invulnerabilidade total durante toda a janela de Dash (`0.30s`), mantendo suscetibilidade a hazards ambientais para preservar a progressão de Hollow Knight.
- **Coffee:** Construção contínua passiva de medidor ($+0.80\%\text{ / s}$ no medidor de 100 = 1 carta a cada 25s).
- **Heart & Twin Heart:** $+1\text{ HP}$ (penalidade $-5\%$ no dano) e $+2\text{ HP}$ (penalidade $-10\%$ no dano).
- **P. Sugar:** Arme de parry automático ao deixar o solo ou concluir Dash, consumido no primeiro contato elegível.
- **Whetstone:** Primeiro parry aéreo converte-se em machado de 16 de dano contra qualquer inimigo.
- **Heart Ring:** Concede $+1\text{ HP}$ nos parries de índice 1, 3 e 6 acumulados.

---

## 4. Integração do Hospedeiro e Eliminação de Interferências

1. **Supressão de Áudio Nativo (`CupheadHeroAudioPatch`):**
   - Interceptação de `HeroAudioController.PlaySound` para suprimir vocalizações e sons do Cavaleiro (`DASH`, `TAKE_HIT`), substituindo-os pelos efeitos autênticos de Cuphead (`sfx_player_dash`, `sfx_player_damage_crack_level1-4`).
   - `JUMP` e `WALLJUMP` redirecionados com exclusividade para `sfx_player_jump`.
2. **Preservação da Cambalhota em Esfera e Correção de Aterrissagem:**
   - Durante saltos e quedas aéreas, o personagem permanece no rolo de 8 quadros (`jump` / `jump_descend`) mesmo efetuando disparos contínuos nas 8 direções, respeitando a animação original de Cuphead.
   - Ao tocar o solo após quedas de qualquer altura, a esfera se desfaz imediatamente. Em quedas longas com `ActorStates.hard_landing`, o estado executa instantaneamente a sequência autêntica de ajeitar as calças (`cuphead_intro_a`/`hard_land`), desacoplada da defasagem de `cState.onGround`, retornando a `idle` sem rotação residual no piso.
3. **Preservação de Hollow Knight:**
   - Saves, Bancos, Shade, Geo, NPCs, Diálogos, Cutscenes e Progressão permanecem 100% nativos e inalterados.
4. **Hotfix de Inicialização Segura de Cenas e Respawn:**
   - Eliminação da tela preta ao carregar saves e no respawn: `PendingSaveLoadIntro` agora aguarda o término completo da transição e fade de câmera do motor (`GameManager.IsInSceneTransition`, `GameManager.IsLoadingSceneTransition`, `hero.transitionState != ENTERING_SCENE/DROPPING_DOWN`, `!cState.transitioning`).
   - O desbloqueio de controles e a animação de ajeitar as calças ocorrem uma única vez após a cena estar plenamente carregada, preservando a câmera e impedindo sobreposição prematura do HUD.
