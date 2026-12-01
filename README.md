# CupheadHallownest 1.0.0 — Windows Single-player Edition

**Portabilidade e Engenharia Reversa Nativa do Controlador de Cuphead 1.3.4 + DLC para Hollow Knight (Windows Single-player)**

Este repositório contém a reconstrução matemática, cinemática, balística e temporal do controlador de Cuphead baseada na descompilação de `Cuphead v1.3.4 (The Delicious Last Course)`, com prioridade absoluta no subsistema autêntico de **Parry** e sua orquestração com salto, dash, armas, cartas de Super, áudio e Charms.

---

## 🏛️ Governança e Especificações de Engenharia Reversa

Todas as decisões de implementação são fundamentadas em evidências extraídas dos binários originais:

| Documentação | Descrição |
| :--- | :--- |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Arquitetura modular desacoplada de 11 subsistemas (`CupheadMotor`, `CupheadParryEngine`, `HollowKnightHostAdapter`, etc.) e garantia de autoridade única. |
| [CUPHEAD_CHARACTER_SPEC.md](CUPHEAD_CHARACTER_SPEC.md) | Especificação técnica completa de Cuphead 1.3.4 (cinemática, 9 armas, 9 EX, 3 Supers, 6 Charms, constantes físicas). |
| [PARRY_STATE_MACHINE.md](PARRY_STATE_MACHINE.md) | Máquina de estados cirúrgica do Parry (janela 0.20s, hit-stop 0.185s / 0.13875s, buffer 0.134s, impulso 1620 px/s = 29.45 un/s). |
| [PARRY_ORIGINAL_PARAMETERS.json](PARRY_ORIGINAL_PARAMETERS.json) | Parâmetros canônicos extraídos de `Assembly-CSharp.dll` com tokens de código e resolução analítica de gravidade ($5991.78\text{ px/s}²$). |
| [HOLLOW_KNIGHT_CONTRACTS.md](HOLLOW_KNIGHT_CONTRACTS.md) | Mapeamento detalhado dos contratos de `HeroController` (68 pontos de `rb2d.velocity`), `TakeDamage`, `PlayMakerFSM`, e saves. |
| [ASSET_REFERENCE_MAP.json](ASSET_REFERENCE_MAP.json) | Vínculos diretos entre código e assets (`atlas_player`, `atlas_playerfx`, `atlas_weaponcharms_dlc`, 173 arquivos WAV). |
| [FIDELITY_TEST_MATRIX.md](FIDELITY_TEST_MATRIX.md) | Matriz comparativa entre Cuphead e Hollow Knight modificado (8 ações obrigatórias e 56 casos de teste automatizados). |
| [REBUILD_INSTRUCTIONS.md](REBUILD_INSTRUCTIONS.md) | Passo a passo reprodutível de compilação, testes, instalação no jogo e mecanismos de rollback. |
| [REVERSE_ENGINEERING_MANIFEST.json](REVERSE_ENGINEERING_MANIFEST.json) | Inventário criptográfico de todos os executáveis, assemblies e bundles auditados. |
| [PROGRESS.json](PROGRESS.json) | Ledger de progresso, marcos concluídos e orientações para o Codex. |
| [AGENTS.md](AGENTS.md) | Guia operacional para desenvolvedores, Codex e agentes autônomos. |

---

## 🎮 Esquema de Controles Autêntico (Zero Dependência de Mouse)

| Ação | Teclado | Gamepad / Controle | Descrição Técnica |
| :--- | :--- | :--- | :--- |
| **Movimento / Mira** | **Setas Direcionais** (WASD opcional) | **D-Pad** / **Analógico Esquerdo** | Mira direcional em 8 direções estritas (0°, ±45°, ±90°, ±135°, 180°). Sem interpolação ou mouse. |
| **Pulo / Parry** | **Z** / **Espaço** | **Botão A** (Cross) | Perfil vertical configurável (`Hybrid` padrão). Janela de Parry 200 ms, hit-stop 185 / 138,75 ms, buffer 134 ms. |
| **Disparo Contínuo** | **X** (alternativa opcional `ShootAltKey`) | **Botão X** (Square) | Fogo contínuo enquanto pressionado. Ativa looping sonoro autêntico de armas contínuas. |
| **Dash (Esquiva)** | **C** | **Gatilho RT** / **Botão RB** | Dash autêntico Cuphead (`dashSpeed = 1100 px/s` = 20.0 un/s, duração 0.30s). Com Smoke Bomb concede invencibilidade total. |
| **Ataque EX** | **V** | Ação Cast | Consome 1 carta (20%) para Ataque EX da arma ativa. |
| **Super Art** | **B** | Ação Cast (5 cartas) | Consome 5 cartas (100%) para executar a Super Art equipada. |
| **Cura (Focus)** | **A** | Ação Focus | Usa SOUL nativo de Hollow Knight para recuperar 1 máscara. |
| **Travar Mira (Lock Aim)**| **Left Ctrl** / **Left Shift** / **Right Shift** | Ação Super Dash | Imobiliza o personagem permitindo mirar nas 8 direções. Suporta modo segurar (padrão) ou alternância opcional (`AimLockToggle`). |
| **Diagonal Superior-Esquerda (NumPad)** | **NumPad7** (opcional) | — | Quando `Controls.EnableNumPadUpLeft = true`, mira na diagonal superior-esquerda apenas enquanto pressionado fisicamente (`NumPad7 + X`). |
| **Trocar Arma (A/B)** | **Tab** | Ação Dream Nail | Alterna entre as armas equipadas nos slots A e B. |
| **Ciclar Super Art / Charm** | **F7** / **F9** | — | Cicla Super Arts (I, II, III) e Charms (Smoke Bomb, Coffee, Heart, Twin Heart, P. Sugar, Whetstone, Heart Ring, Astral Cookie). |

### ⚠️ Limitação de Reconhecimento Simultâneo de Teclado (Key Rollover) e Solução Homologada

Em teclados com matriz 2KRO/3KRO, combinações como `Shift + ↑ + ← + X` e até `↑ + ← + X` podem ser bloqueadas fisicamente pelo hardware antes de chegarem ao Windows (`GetAsyncKeyState`), enquanto `↑ + → + X` funciona normalmente. Sem alterar as setas direcionais, a física ou as trajetórias, a versão 1.0.0 disponibiliza três opções em `BepInEx\config\local.cuphead.hallownest.cfg` (`[Controls]`):

1. **`EnableNumPadUpLeft = true` (solução homologada em gameplay):** segure **`NumPad7 + X`** (com NumLock ligado) para mirar e atirar na diagonal superior-esquerda.
2. **`ShootAltKey = J`** (ou outra tecla `KeyCode`, padrão `None`): tecla alternativa de disparo sem conflito na matriz de `X`.
3. **`AimLockToggle = true`** (padrão `false`): alterna a trava de mira com um toque em `LeftControl`/`Shift`, com reset automático ao pausar, abrir menus, perder foco ou trocar de sala.

---

## 📦 Instalação, Diagnósticos e Rollback (Windows Single-player)

- **Requisitos:** Hollow Knight (Windows x64) com BepInEx 5.4+ e cópia local de ativos extraídos de Cuphead 1.3.4 + DLC (nenhum ativo proprietário ou binário original é distribuído neste repositório).
- **Compilação Release:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "scripts\Build.ps1" -GameRoot "<HollowKnightRoot>" -Configuration Release
  ```
- **Instalação transacional com verificação SHA-256:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File "scripts\Install.ps1" -GameRoot "<HollowKnightRoot>" -ExpectedSha256 "<SHA256>"
  ```
- **Diagnósticos:** desativados por padrão (`Debug.EnableDiagnostics = false`, `Debug.TraceManualCombat = false`, `Debug.TraceOriginFrames = false`) para gameplay limpa; podem ser reativados manualmente em `local.cuphead.hallownest.cfg` quando necessário.
- **Rollback:** backups da DLL e da configuração são mantidos em `<HollowKnightRoot>\BepInEx\athena_backups\`. Para reverter, copie o arquivo desejado de volta para `BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll` (e/ou `BepInEx\config\local.cuphead.hallownest.cfg`). Veja detalhes completos em [REBUILD_INSTRUCTIONS.md](REBUILD_INSTRUCTIONS.md).

---

## 🔫 As 9 Armas Autênticas Reconstruídas

1. **Peashooter:** Disparo padrão contínuo (cadência 0.11s, 4 de dano). EX: Mega Blast (fogo penetrante gigante, 25 de dano).
2. **Spread:** Disparo cônico de curto alcance em leque (5 projéteis, 1.24 de dano cada). EX: Eight Way (explosão circular omnidirecional em 8 projéteis de 4.3 de dano).
3. **Chaser:** Projéteis verdes teleguiados em arco de busca suave (2.85 de dano). EX: Chaos Orbit (escudo protetor orbital de 4 projéteis que orbitam o Xicrinho).
4. **Roundabout:** Bumerangue balístico que desacelera no ar e retorna a $1.6\times$ (8.5 de dano). EX: Jumbo Rebound (projétil rotativo que corta inimigos múltiplas vezes).
5. **Lobber:** Projéteis de ricochete parabólico de alta densidade (11.6 de dano). EX: Kablooey (bomba de grande impacto em área, 28 de dano).
6. **Charge:** Disparo acumulativo de 2 estágios (1.0s para carga total com sino sonoro, 46 de dano). EX: Radical Charge (explosão radial instantânea de 26 de dano).
7. **Crackshot (DLC):** Projétil cometa que se parte no ar em fragmento teleguiado veloz (10.56 / 6.70 de dano). EX: P. Turret (torreta rosa parryable que dispara e pode ser lançada a 2000 px/s).
8. **Converge (DLC):** Feixe elétrico de três linhas paralelas que atravessa a tela inteira (2.67 de dano). EX: Electro-Bolt (raio massivo de 21 de dano).
9. **Twist-Up (DLC):** Projéteis em trajetória espiral ascendente de vórtice ciclônico (2.33 de dano). EX: Cyclone (ciclone devastador de 8 lâminas).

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
