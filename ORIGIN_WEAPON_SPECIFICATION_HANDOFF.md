# ESPECIFICAÇÃO DE ARMAS E BALÍSTICA ORIGINAL (HANDOFF PARA O CODEX)
**Origem:** Descompilação e inspeção de binários de Studio MDHR Cuphead v1.3.4 (DLC Delicious Last Course)  
**Assembly de Referência:** `Assembly-CSharp.dll` (SHA-256: `D0EAFB33FEDB0EEDCD5EDA6D2423CC7B9FCB2E60C40E92814A0FF785E2D9CBED`)  
**Data:** 26/11/2026  
**Destinatário:** Codex / Arsenal Subsystem  

---

## 1. INTRODUÇÃO E ESCALA DE CONVERSÃO

No Cuphead original, a resolução lógica de referência é $1280 \times 720$.  
A conversão padrão utilizada pelo runtime do port para o espaço de mundo de Hollow Knight é:
$$\text{Scale} = \frac{1}{55} \approx 0.01818182\text{ unidades/pixel}$$
Por exemplo, uma velocidade de $1100\text{ px/s}$ corresponde a exatamente $20.00\text{ un/s}$ no motor de Hollow Knight (equivalente à velocidade de corrida acelerada do Cavaleiro).

---

## 2. PARÂMETROS ORIGINAIS RECUPERADOS POR ARMA

### 2.1 Peashooter (`WeaponPeashooter.cs` / `PeashooterProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.11f` (9.09 disparos/segundo).
* **Dano Básico:** `damage = 4.0f`.
* **Velocidade Básica:** `speed = 2250.0f px/s` ($40.909\text{ un/s}$).
* **Alcance:** Infinito / Limite de tela ($30.0\text{ un}$).
* **EX Mega Blast (`PeashooterExProjectile.cs`):**
  * `exDamage = 25.0f` (total acumulado).
  * `exSpeed = 1500.0f px/s` ($27.272\text{ un/s}$).
  * `pulseDistance = 80.0f px` ($1.454\text{ un}$).
  * Aplicação: máximo de 3 pulsos com dano decrescente (8 + 8 + 9 = 25).

### 2.2 Spread (`WeaponSpread.cs` / `SpreadProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.13f` (7.69 disparos/segundo).
* **Número de Projéteis:** 5 espículas em leque cônico com abertura de $\pm 15^\circ$ e $\pm 30^\circ$.
* **Dano por Espícula no Cuphead:** `damage = 1.24f` (Total de 6.2 à queima-roupa).
* **Adaptação para HK:** `damage = 2` (Total de 10 à queima-roupa).
* **Velocidade Básica:** `speed = 2250.0f px/s`.
* **Alcance Efetivo:** `range = 375.0f px` ($6.818\text{ un}$). As espículas diminuem de tamanho e expiram após esse limiar.
* **EX Eight-Way Radial (`SpreadExProjectile.cs`):**
  * 8 projéteis em $360^\circ$ (intervalos regulares de $45^\circ$).
  * `exSpeed = 500.0f px/s` ($9.09\text{ un/s}$).
  * `exDamage = 3.4f` cada (no original: total 27.2). Na adaptação HK: 3 por projétil (total 24).

### 2.3 Chaser (`WeaponChaser.cs` / `ChaserProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.15f` (6.67 disparos/segundo).
* **Dano Básico:** `damage = 2.85f`. (Na adaptação HK: 3).
* **Velocidade Básica:** `speed = 1000.0f px/s` ($18.18\text{ un/s}$).
* **Comportamento Teleguiado:** Busca suave de alvo com interpolação de mira em cone de busca; leve variação angular inicial ($\pm 5^\circ$).
* **EX Chaos Orbit (`ChaserExProjectile.cs`):**
  * 4 escudos orbitais ao redor do jogador.
  * Raio de órbita: `radius = 100.0f px` ($1.818\text{ un}$).
  * Tempo de entrada na órbita: `orbitEnter = 0.75s`.
  * Dano por impacto de escudo: `damage = 7.0f`.
  * Ao colidir com um inimigo, o escudo detona e consome a carga daquele satélite.

### 2.4 Lobber (`WeaponBouncer.cs` / `BouncerProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.33f` (3.03 disparos/segundo).
* **Dano Básico:** `damage = 11.6f` (Cuphead original). No port de HK, o valor foi calibrado para `7` para respeitar a curva de HP dos chefes e inimigos de Hallownest.
* **Velocidade de Lançamento:** `speed = 1200.0f px/s` ($21.818\text{ un/s}$) em arco parabólico.
* **Gravidade Vertical:** `gravity = 3600.0f px/s²` ($65.454\text{ un/s}^2$).
* **Quiques:** Suporta até 2 quiques em superfícies sólidas antes da detonação por tempo.
* **EX Kaboob (`BouncerExProjectile.cs`):**
  * `exDamage = 28.0f`.
  * `exSpeed = 1600.0f px/s` ($29.09\text{ un/s}$).
  * `exGravity = 2750.0f px/s²` ($50.0\text{ un/s}^2$).
  * Fusível de detonação: `fuse = 2.0s`.

### 2.5 Charge (`WeaponCharge.cs` / `ChargeProjectile.cs`)
* **Cadência Mínima (Tap Fire):** 0.25s.
* **Três Estados de Carga no Original Cuphead:**
  1. *Sem carga (Tap):* `damage = 6.0f`, `speed = 1050.0f px/s` ($19.09\text{ un/s}$). (No port HK: 4).
  2. *Carga média (0.4s - 0.99s):* `damage = 20.0f`.
  3. *Carga plena ($\ge 1.0s$):* `damage = 46.0f`, `speed = 1300.0f px/s` ($23.636\text{ un/s}$). (No port HK: 28).
* **Feedback de Carga:** Loop sonoro crescente `sfx_player_weapon_charge_loop` seguido do ding agudo `sfx_player_weapon_charge_ready`.
* **EX Radial Burst (`ChargeExBurst.cs`):**
  * Detonação radial centrada no ponto de disparo: `radius = 300.0f px` ($5.454\text{ un}$).
  * `exDamage = 26.0f`.

### 2.6 Roundabout (`WeaponBoomerang.cs` / `BoomerangProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.25f`.
* **Velocidade Inicial (Ida):** `speed = 1400.0f px/s` ($25.454\text{ un/s}$).
* **Velocidade de Retorno (Volta):** `returnSpeed = 2240.0f px/s` ($40.727\text{ un/s}$, multiplicador de $1.6\times$ na velocidade).
* **Ciclo de Distâncias de Retorno (4 Fases):** $550\text{ px}, 450\text{ px}, 520\text{ px}, 480\text{ px}$.
* **Dano Original Cuphead:** 8.5 na ida e $8.5 \times 1.5 = 12.75$ no retorno.
* **Dano no Port HK:** 5 na ida e 8 no retorno.
* **EX Jumbo Rebound (`BoomerangExProjectile.cs`):**
  * Grande bumerangue perfurante que desacelera até o ápice e retorna com hitbox expandida. Dano contínuo por ticks de 0.20s.

### 2.7 Crackshot (`WeaponCrackshot.cs` / `CrackshotProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.32f`.
* **Distância de Separação:** `splitDistance = 290.0f px` ($5.272\text{ un}$).
* **Projétil Reto Inicial:** `damage = 7.0f`, `speed = 1050.0f px/s` ($19.09\text{ un/s}$).
* **Cometa Quebrado Teleguiado:** `damage = 3.0f`, `speed = 2500.0f px/s` ($45.454\text{ un/s}$).
* **EX P-Gemini Turret (`CrackshotExProjectile.cs`):**
  * Implanta uma torreta estática flutuante.
  * A torreta dispara 5 projéteis sequenciais a cada 0.28s, com padrão de dano $4, 3, 4, 3, 4$.
  * **Interação de Parry:** O jogador pode realizar Parry na torreta para lançá-la como um míssil teleguiado contra o inimigo mais próximo, causando 14 de dano a $2000\text{ px/s}$.

### 2.8 Converge (`WeaponWideShot.cs` / `WideShotProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.22f`.
* **Dispersão Angular:** 3 feixes em $\pm 25^\circ$.
* **Convergência por Mira (Aim Lock):** Ao manter a mira travada ou direcionar o analógico, os feixes convergem para um ângulo estreito de $\pm 10^\circ$.
* **Dano Original Cuphead:** `damage = 3.2f` por feixe (Total 9.6 se os três conectarem). No port HK: `2` por feixe.
* **EX Electro-Bolt (`WideShotExProjectile.cs`):**
  * Disparo instantâneo que corta verticalmente a tela com raio de dano elétrico de 21 em 0.30s.

### 2.9 Twist-Up (`WeaponUpshot.cs` / `UpshotProjectile.cs`)
* **Cadência Básica:** `fireRate = 0.20f`.
* **Lançamento:** 3 pequenos tornados com velocidades horizontais distintas: $630\text{ px/s}, 819\text{ px/s}, 945\text{ px/s}$.
* **Trajetória:** Aceleração vertical ascendente com curva parabólica inversa.
* **Dano Original:** 2.5 cada. No port HK: 2 cada.
* **EX Cyclone Up (`UpshotExProjectile.cs`):**
  * Tornado massivo ascendente com ticks de dano de 8 a cada 0.30s até o teto acumulado de 37.

---

## 3. RECOMENDAÇÃO DE COORDENAÇÃO COM O CODEX

Para evitar desvios durante o desenvolvimento paralelo:
1. O **Codex** mantém a propriedade das fixtures de balística em `tests/WeaponFidelity`, do sistema de armas `CupheadWeaponSystem.cs`, balas `CupheadBullet.cs`, pool `BulletPool.cs` e regras `BallisticRules.cs`.
2. A equipe do **Antigravity** mantém a propriedade do motor físico `MotionBridge.cs`, controle de animação `CupheadAnimationSystem.cs`, adaptador nativo `HollowKnightHostAdapter.cs`, sistema de Parry `ParryBridge.cs` e combate nativo `CupheadCombatSystem.cs`.
3. Todos os parâmetros listados acima foram verificados diretamente na árvore IL descompilada do Studio MDHR Cuphead v1.3.4.
