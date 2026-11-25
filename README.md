# CupheadHallownest

Integração mecânica, balística, visual e audiovisual definitiva do Xicrinho (*Cuphead v1.3.4 + The Delicious Last Course*) dentro do Hollow Knight.

O projeto usa a versão definida em `src/CupheadHallownest.csproj`. Para compilar e verificar a branch Athena III no Windows, consulte [o relatório de regressão](ATHENA_III_REGRESSION.md).

---

## 🎮 Esquema de Controles Autêntico (Zero Dependência de Mouse)

| Ação | Teclado | Gamepad / Controle | Descrição Técnica |
| :--- | :--- | :--- | :--- |
| **Movimento / Mira** | **Setas Direcionais** / **WASD** | **D-Pad** / **Analógico Esquerdo** | Mira direcional em 8 direções estritas (0°, ±45°, ±90°, ±135°, 180°). Sem interpolação ou mouse. |
| **Pulo / Parry** | **Z** / **Espaço** | **Botão A** (Cross) | Salto de física autêntica Cuphead (`jumpPower = -0.755`, 22.24 un/s). Parry automático em contato. |
| **Disparo Contínuo** | **X** | **Botão X** (Square) | Fogo contínuo enquanto pressionado. Ativa looping sonoro autêntico de armas contínuas. |
| **Dash (Esquiva)** | **C** | **Gatilho RT** / **Botão RB** | Dash autêntico Cuphead (`dashSpeed = 1100 px/s` = 20.0 un/s, duração 0.30s). Com Smoke Bomb concede invencibilidade total. |
| **Ataque EX / Super Art** | **V** | Ação Cast | Consome 1 carta (20%) para Ataque EX da arma ativa; consome 5 cartas (100%) para Super Art equipada. |
| **Travar Mira (Lock Aim)**| **Left Shift** / **Left Ctrl** | Ação Super Dash | Imobiliza o personagem (`RUN_SPEED = 0`) permitindo mirar em todas as 8 direções, inclusive diagonais para baixo no chão. |
| **Trocar Arma** | **Tab** | Ação Dream Nail | Alterna ciclicamente entre as 9 armas autênticas. Exibe notificação discreta no rodapé. |
| **Ciclar Super Art** | **F7** | — | Alterna entre Super I (Energy Beam), Super II (Invincibility) e Super III (Giant Ghost). |
| **Ciclar Charm** | **F9** | — | Alterna entre Smoke Bomb, Coffee, Heart, Twin Heart, P. Sugar, Whetstone, Heart Ring e Astral Cookie. |


Após desbloquear o feitiço, Dream Nail ou Crystal Dash, a respectiva ação direta do controle executa a habilidade de Hollow Knight. Para usar a ação correspondente de Cuphead, segure o modificador configurável `Input.CupheadGamepadModifier` ao pressionar o botão. O padrão é `JoystickButton9` (R3 em controles XInput). **V**, **Tab** e **Shift/Ctrl** continuam disponíveis no teclado.

---

## 🔫 As 9 Armas Autênticas Reconstruídas

1. **Peashooter:** Disparo padrão contínuo (cadência 0.15s, 4 de dano). EX: Mega Blast (fogo penetrante gigante, 32 de dano).
2. **Spread:** Disparo cônico de curto alcance em leque (5 projéteis, 1.2 de dano cada). EX: Eight Way (explosão circular omnidirecional em 8 projéteis de 7.5 de dano).
3. **Chaser:** Projéteis verdes teleguiados em arco de busca suave (2.8 de dano). EX: Chaos Orbit (escudo protetor orbital de 4 projéteis que orbitam o Xicrinho).
4. **Roundabout:** Bumerangue balístico que desacelera no ar e retorna em alta velocidade e largura ampliada (8.5 de dano). EX: Jumbo Rebound (projétil rotativo que corta inimigos múltiplas vezes).
5. **Lobber:** Projéteis de ricochete parabólico de alta densidade (11.6 de dano). EX: Kablooey (bomba de grande impacto em área, 35 de dano).
6. **Charge:** Disparo acumulativo de 2 estágios (1.0s para carga total com toque de sino sonoro, 46 de dano). EX: Radical Charge (explosão radial instantânea de 28 de dano).
7. **Crackshot (DLC):** Projétil cometa que se parte no ar caso perca o alvo, disparando um fragmento teleguiado veloz (11 de dano). EX: P-Cutter (planeta giratório que dispara contra alvos próximos).
8. **Converge (DLC):** Feixe elétrico de três linhas paralelas que atravessa a tela inteira (8.5 de dano). EX: Electro-Bolt (raio massivo que vaporiza inimigos na linha).
9. **Twist-Up (DLC):** Projéteis em trajetória espiral ascendente de vórtice ciclônico (9.5 de dano). EX: Cyclone (ciclone devastador que suga e atinge continuamente).

---

## 🎵 Arquitetura Sonora Autêntica

- **Armas Contínuas:** Peashooter, Spread, Chaser e TwistUp utilizam loop de áudio contínuo (`sfx_player_weapon_peashot_fire_loop`, etc.) que inicia ao pressionar **X** e encerra suavemente na soltura da tecla, eliminando repetição mecânica.
- **Armas Discretas:** Roundabout, Lobber, Converge e Crackshot utilizam seleção round-robin orgânica entre variações genuínas extraídas (`_001` a `_011`) com micro-variação de pitch (0.95 - 1.05).
- **Arma Charge:** Gestão sonora em três etapas: início da carga (`StartCharge`), chime de aviso de carga completa (`ChargeReady`) e detonação de disparo (`sfx_player_weapon_charge_fire_01`).
- **Muzzle Flashes e Impactos:** 9 animações autênticas de faísca no cano (`weapon_*_spark`) e 18 animações de morte de projétil (`weapon_*_death`) acompanhadas dos respectivos SFX de impacto (`PlayImpact`).
- **Super Arts:** Super I (Start + Beam Loop + Milk Explosion), Super II (Invincibility Chime), Super III (Giant Ghost Voice + Roar).

---

## 🎨 Proporções e Apelo Visual

- Altura padronizada de repouso em **1.50 unidades Hollow Knight** com escala de vértices $0.01168014$.
- Ancoragem matemática aos pés do colisor (`collider.bounds.min.y`).
- O Cavaleiro permanece permanentemente desativado desde o quadro 0 da descida no Pico do Rei (`Tutorial_01`), executando a queda original (`jump_descend`) e o clássico impacto com ajuste de calções e soco de palmas (`hard_land`, 28 quadros).
- A iluminação ambiente nativa (`HeroLight`), trajetória de descida, câmera, partículas do solo e eventos de progressão são preservados com 100% de integridade.
- Proteção contínua contra restauração de renderizadores da engine Unity via `forceRenderingOff = true` e patches no `HeroController.EnableRenderer`.
- HUD limpo: substituição da caixa cinza invasiva do IMGUI por notificações discretas e efêmeras no rodapé da tela.
