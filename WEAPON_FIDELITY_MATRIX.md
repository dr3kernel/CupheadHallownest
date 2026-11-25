# WEAPON FIDELITY MATRIX — CUPHEADHALLOWNEST V1.4
**Comparação Direta:** Cuphead v1.3.4 + DLC vs CupheadHallownest v1.4-STABLE  
**Referência Balística Descompilada:** `WeaponProperties.cs`, `LevelPlayerWeaponManager.cs`  

---

## 1. MATRIZ DE ARMAS PRIMÁRIAS

| Arma | Velocidade (Cuphead) | Velocidade (HK un/s) | Dano Base | Intervalo (s) | Cadência (tiros/s) | Alcance (un) | Dispersão / Comportamento |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| **Peashooter** | 2250 px/s | 40.9 un/s | 4.0 | 0.110s | 9.09 | 25.0 | Linear direto, 1 projétil azul reto. |
| **Spread** | 2250 px/s | 40.9 un/s | 1.2 x 5 | 0.130s | 7.69 | 6.8 | Cone piramidal de 5 projéteis vermelhos, alcance curto. |
| **Chaser** | 1000 px/s | 18.2 un/s | 2.8 | 0.150s | 6.67 | 22.0 | Projéteis verdes teleguiados ao alvo mais próximo. |
| **Roundabout** | 1400 px/s | 25.5 un/s | 8.5 | 0.250s | 4.00 | 30.0 | Bumerangue azul celeste: avança, desacelera e retorna com dano aumentado. |
| **Lobber** | 1200 px/s | 21.8 un/s | 11.6 | 0.330s | 3.03 | 20.0 | Balística parabólica pesada (gravidade 3600 px/s²), quica no chão. |
| **Charge** | 2500 px/s | 45.5 un/s | 6.0 / 46.0 | 0.20s / 1.0s | Variável | 35.0 | Tiro não carregado (6 de dano) ou carga completa em 1.0s (46 de dano maciço). |
| **Crackshot** | 1500 px/s | 27.3 un/s | 3.5 / 7.0 | 0.180s | 5.56 | 24.0 | Disparo reto que se estilhaça em estilhaço teleguiado se errar o alvo direto. |
| **Converge** | 2200 px/s | 40.0 un/s | 3.2 x 3 | 0.160s | 6.25 | 28.0 | Três feixes elétricos penetrantes em leque (alinháveis mirando). |
| **Twist-Up** | 1300 px/s | 23.6 un/s | 4.2 x 3 | 0.140s | 7.14 | 22.0 | Tornado ascendente curvado para cima em espiral contínua. |

---

## 2. MATRIZ DE ATAQUES ESPECIAIS (EX) — CUSTO: 1 CARTA (20% SUPER METER)

| Arma | Nome do Ataque EX | Dano Total | Comportamento Balístico / Físico | Áudio Autêntico |
| :--- | :--- | :---: | :--- | :--- |
| **Peashooter** | Mega Blast | 25 | Grande cometa azul penetrante que atravessa múltiplos inimigos. | `sfx_player_weapon_peashoot_ex` |
| **Spread** | Eight Way | 32 (4 x 8) | Explosão radial omnidirecional de 8 agulhas gigantes em 360 graus. | `sfx_player_weapon_spread_ex` |
| **Chaser** | Chaos Orbit | 28 (7 x 4) | 4 orbes verdes protetores orbitam o jogador e disparam contra ameaças. | `sfx_player_weapon_chaser_ex` |
| **Roundabout** | Jumbo Revolve | 35 | Lâmina gigante giratória que permanece cortando no lugar por 2.5 segundos. | `sfx_player_weapon_roundabout_ex` |
| **Lobber** | Kablooey | 30 | Orbe explosivo gigante que detona em área ao colidir. | `sfx_player_weapon_bounce_ex` |
| **Charge** | Rad Barrel | 28 | Explosão instantânea de calor em anel circular ao redor do Xicrinho. | `sfx_player_weapon_charge_ex` |
| **Crackshot** | P-Splitter | 30 | Projétil que para no ar e atira automaticamente estilhaços teleguiados. | `sfx_player_weapon_crackshot_ex` |
| **Converge** | Electro Shock | 36 | Raio elétrico de tela inteira que atinge todos os inimigos alinhados. | `sfx_player_weapon_converge_ex` |
| **Twist-Up** | Cyclone | 34 | Tornado violento que sobe sugando e dilacerando alvos aéreos. | `sfx_player_weapon_twistup_ex` |

---

## 3. MATRIZ DE SUPER ARTS — CUSTO: 5 CARTAS (100% SUPER METER)

| Super Art | Duração | Dano Total | Mecânica & Efeitos | Áudio Autêntico |
| :--- | :---: | :---: | :--- | :--- |
| **Super I: Energy Beam** | 1.20s | 80 (10 ticks x 8) | Feixe horizontal massivo disparado da cabeça, empurrando o jogador para trás. | `sfx_player_super_beam_start_01`, `firing_loop`, `milk_explosion` |
| **Super II: Invincibility** | 4.80s | 0 | Imunidade dourada absoluta contra todo dano, mantendo mobilidade e ataque normais. | `sfx_player_super_invincibility` |
| **Super III: Giant Ghost** | 3.50s | 90 (15 ticks x 6) | O corpo do Xicrinho projeta um fantasma gigante giratório que golpeia tudo ao redor. | `sfx_player_super_ghost_base`, `voice_01` |
