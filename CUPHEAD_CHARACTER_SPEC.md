# Especificação Técnica do Personagem — Cuphead 1.3.4 (com The Delicious Last Course)

## 1. Identidade e Escopo de Engenharia Reversa

- **Origem do Binário:** `Assembly-CSharp.dll` (5.606.912 bytes, SHA-256: `D0EAFB33FEDB0EEDCD5EDA6D2423CC7B9FCB2E60C40E92814A0FF785E2D9CBED`).
- **Versão do Jogo:** Cuphead 1.3.4 (DLC The Delicious Last Course integrado).
- **Motor Original:** Unity 2017.4.9f1 Mono x64 / Unity 2D Cinemático.
- **Ambiente Alvo:** Hollow Knight (Unity 2020.2.2f1 Mono x64 / BepInEx 5.4.x).
- **Escala de Conversão Física Padrão:** $S = \frac{1}{55} \approx 0.01818182\text{ un/px}$.

---

## 2. Cinemática e Física do Controlador (`LevelPlayerMotor.Properties`)

| Propriedade Original | Valor Nativo (Cuphead) | Unidade | Valor Traduzido (Hollow Knight, 1/55) | Unidade HK | Descrição Comportamental |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `moveSpeed` | `490.0` | px/s | `8.909` | un/s | Velocidade constante de corrida horizontal terrestre |
| `maxSpeedY` | `1620.0` | px/s | `29.455` | un/s | Velocidade terminal vertical (máxima de queda e ápice de parry) |
| `timeToMaxY` | `7.3` | const | `7.3` | const | Constante de aceleração gravitacional no divisor de 60 Hz |
| **Aceleração Gravitacional ($g$)** | `5991.78` | px/s² | `108.941` | un/s² | Derivado analítico: $\frac{1620 \times 1620}{7.3 \times 60}$ |
| `jumpPower` | `-0.755` | norm [-1, 1] | `22.238` | un/s | Impulso vertical inicial do salto de Cuphead ($1223.1\text{ px/s}$) |
| `jumpHoldMin` | `0.01` | segundos | `0.01` | s | Janela mínima de sustentação do salto analógico |
| `jumpHoldMax` | `0.16` | segundos | `0.16` | s | Janela máxima de sustentação para atingir altura total |
| `dashSpeed` | `1100.0` | px/s | `20.000` | un/s | Velocidade linear do dash terrestre e aéreo |
| `verticalDashSpeed` | `935.0` | px/s | `17.000` | un/s | Velocidade vertical no dash aéreo de Ms. Chalice |
| `dashTime` | `0.30` | segundos | `0.30` | s | Duração total do deslocamento do dash |
| `dashEndTime` | `0.21` | segundos | `0.21` | s | Ponto em que a desaceleração / controle do herói inicia |
| `dashEase` | `easeOutSine` | curva | `easeOutSine` | curva | Perfil cinemático de desaceleração suave do dash |
| `dashParryCooldownTime` | `0.30` | segundos | `0.30` | s | Cooldown para disparar parry após concluir um dash |
| `parryPower` | `-1.0` | norm [-1, 1] | `29.455` | un/s | Impulso vertical ascendente imediato após Parry bem-sucedido ($1620\text{ px/s}$) |
| `parryAttackBounce` | `-1.0` | norm [-1, 1] | `29.455` | un/s | Impulso com Whetstone contra inimigos ($1620\text{ px/s}$) |
| `hitStunTime` | `0.30` | segundos | `0.30` | s | Duração do atordoamento por dano sofrido |
| `hitJumpPower` | `-0.60` | norm | `17.673` | un/s | Quique vertical por dano sofrido ($972\text{ px/s}$) |
| `hitKnockbackPower` | `300.0` | px/s | `5.455` | un/s | Deslocamento horizontal sofrido no impacto |

---

## 3. Distinção Rígida entre Personagens

Para garantir a máxima fidelidade, o controlador de Cuphead isola rigorosamente as mecânicas dos três protagonistas de Studio MDHR:

### 3.1 Cuphead (Personagem Base Portado)
- **Salto:** Salto único com sustentação analógica variável (`jumpHoldMax = 0.16s`). Não possui salto duplo nativo.
- **Dash:** Deslocamento estritamente horizontal (`dashSpeed = 1100 px/s`). Não possui colisor de parry no dash.
- **Parry:** Acionado no ar via segundo toque no botão de pulo (`LevelPlayerParryController`). Pose de tapa no ar.
- **Agachamento:** Pose de pato estática; pode disparar agachado ou travar mira com Lock (`C`).

### 3.2 Mugman (Variante de Apresentação)
- Mecânica física e cinemática 100% idêntica a Cuphead.
- Distinção exclusiva em canais de áudio de voz e atlas visual (`cuphead_` vs `mugman_`).

### 3.3 Ms. Chalice (Mecânicas DLC Não Reutilizadas em Cuphead)
- **Salto Duplo:** Primeiro salto reduzido (`chaliceFirstJumpPower = -0.63f`), segundo salto mais leve (`chaliceSecondJumpPower = -0.55f`).
- **Dash Parry:** Colisor de parry embutido no próprio dash (`offset = (29.5f, 10.0f)`, `radius = 80f`).
- **Esquiva Agachada:** Rolamento terrestre com invulnerabilidade.
- **Proibição de Reúso:** O controlador de Cuphead não adota colisores deslocados, pulo duplo modificado ou dash parry como se fossem de Cuphead.

---

## 4. O Arsenal de 9 Armas, Ataques EX e Super Arts

### 4.1 Armas Primárias e Disparos EX (`WeaponProperties`)

1. **Peashooter (`LevelWeaponPeashot`):**
   - *Básico:* dano `4.0`, velocidade `2250 px/s` ($40.91\text{ un/s}$), cadência `0.11s`, tiro contínuo linear.
   - *EX (Mega Blast):* dano `8.334` por pulso (teto `25.0`), velocidade `1500 px/s`, congelamento `0.05s`.
2. **Spread (`LevelWeaponSpreadshot`):**
   - *Básico:* dano `1.24` por espícula, leque de 3 a 5 projéteis, alcance curto `375 px` ($6.82\text{ un}$), cadência `0.13s`.
   - *EX (Eight Way):* dano `4.3`, anel de 8 projéteis radiais de velocidade `500 px/s`.
3. **Chaser (`LevelWeaponHoming`):**
   - *Básico:* dano `2.85`, velocidade `1000 px/s` ($18.18\text{ un/s}$), perseguição suave de `0.40s`.
   - *EX (Chaos Orbit):* dano `7.0`, 4 projéteis de barreira orbital que protegem o herói antes de serem lançados.
4. **Lobber (`LevelWeaponBouncer`):**
   - *Básico:* dano `11.6`, lançamento `1200 px/s`, gravidade balística `3600 px/s²`, quique duplo de solo.
   - *EX (Kabooinng):* dano `28.0`, lançamento `1600 px/s`, gravidade `2750 px/s²`, explosão temporizada `2.0s`.
5. **Roundabout (`LevelWeaponBoomerang`):**
   - *Básico:* dano `8.5`, avanço frontal `1400 px/s`, retorno acelerado a $1.6\times$ ($2240\text{ px/s}$).
   - *EX (Jumbo Revolve):* dano de corte contínuo `5.0` (teto `35.0`), avanço lento de penetração.
6. **Charge (`LevelWeaponCharge`):**
   - *Básico:* tiro fraco `6.0` ($1050\text{ px/s}$); tiro totalmente carregado em `1.0s` com dano massivo `46.0` ($1300\text{ px/s}$).
   - *EX (Rad Barrel):* explosão radial de dano `26.0`, raio de área `300 px` ($5.45\text{ un}$).
7. **Crackshot (`LevelWeaponCrackshot`):**
   - *Básico:* tiro reto inicial `10.56` que quebra a `290 px` em fragmento teleguiado de dano `6.70` ($2500\text{ px/s}$).
   - *EX (P. Turret):* implanta torreta rosa parryable que atira 5 projéteis de `3.5`. O parry a lança como foguete de dano `14.0` a $2000\text{ px/s}$.
8. **Converge / WideShot (`LevelWeaponWideShot`):**
   - *Básico:* 3 feixes de leque largo de dano `2.67` cada, velocidade `1800 px/s`.
   - *EX (Electro Bolt):* raio elétrico maciço de dano `21.0`, duração de feixe `0.30s`.
9. **Twist-Up / Upshot (`LevelWeaponUpshot`):**
   - *Básico:* arcos curvos ascendentes de dano `2.33`, cadência `0.20s`.
   - *EX (Cyclone):* turbilhão de 8 lâminas de dano `8.0` por contato (teto `37.0`).

### 4.2 Super Arts Originais

1. **Super I — Energy Beam:** Duração `1.25s`, 5 pulsos de dano `14.5` (total `72.5`), trava horizontal de feixe e recuo cinemático.
2. **Super II — Invincibility:** Duração `4.85s` de imunidade absoluta a dano de contato e projéteis com trilha visual dourada.
3. **Super III — Giant Ghost:** Espectro invocado com dano de `5.1` a cada `0.22s` por perseguição autônoma de entidades inimigas.

---

## 5. Medidor de Super e Regras de Cartas (`PlayerStatsManager`)

- **Capacidade Máxima:** 5 Cartas de Super (50 unidades no medidor original de Cuphead, adaptado para 100 no HUD de Hallownest).
- **Geração de Cartas:**
  - Acerto de Parry: $+1\text{ Carta Cheia}$ instantaneamente ($+10$ unidades / $+20$ no adaptador).
  - Dano Causado por Armas: $0.0625$ unidades por ponto de dano infligido.
  - Charm Coffee: $+0.40$ unidades a cada $1.0\text{s}$ passivamente.
- **Consumo:**
  - Disparo EX: consome exatamente $1\text{ Carta}$.
  - Super Art: consome todas as $5\text{ Cartas}$ ($100\%$ do medidor).
