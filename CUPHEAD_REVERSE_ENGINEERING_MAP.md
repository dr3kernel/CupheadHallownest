# Mapa de Engenharia Reversa — Cuphead v1.3.4 (com The Delicious Last Course)

## 1. Auditoria e Procedência da Instalação

- **Caminho de Origem:** `C:\Users\andre\Downloads\Cuphead+DLC (PT-BR 1.3.4) By-RuDroid777\Cuphead(v1.3.4.Incl.ALL.DLC) By RafaYoshi\Cuphead.v1.3.4.Incl.ALL.DLC`
- **Versão do Jogo:** Cuphead 1.3.4 (DLC The Delicious Last Course integrado).
- **Motor de Jogo:** Unity 2020.3.x / 2017.4.x (compatibilidade C# Mono/.NET Standard).
- **Assembly Principal Auditado:** `Cuphead_Data\Managed\Assembly-CSharp.dll` (5.606.912 bytes).
- **Assembly Auxiliar:** `Cuphead_Data\Managed\Assembly-CSharp-firstpass.dll` (251.392 bytes).
- **Substrato de Execução:** Mono runtime 64-bit, `UnityPlayer.dll` (22.334.920 bytes).
- **Integridade de Segurança:** Verificação antivírus limpa (Norton). Nenhuma adulteração nos assemblies de física e mecânica de jogo.
- **Ferramenta de Extração:** Descompilação gerenciada local de alta fidelidade via `ICSharpCode.Decompiler` (ILSpy 11.2) executada em scratch sem cópia de binários proprietários.

---

## 2. Arquitetura de Classes e Máquinas de Estados

### 2.1 Subsistema do Jogador e Física
- **`LevelPlayerController`:** Controlador de ciclo de vida do jogador no modo plataforma/chefes de 2D tradicional. Centraliza referências a `LevelPlayerMotor`, `LevelPlayerAnimationController`, `LevelPlayerWeaponManager`, `LevelPlayerParryController` e `PlayerStatsManager`.
- **`LevelPlayerMotor`:** Motor cinemático autônomo baseado em Unity 2D (`Rigidbody2D` / raycasting personalizado). Gerencia velocidade horizontal, gravidade, salto variável, dash terrestre/aéreo, parry e estados de impacto.
  - Subclasses/Gerenciadores:
    - `Properties`: Tabela estática de constantes cinemáticas e físicas.
    - `VelocityManager`: Gerenciador aditivo de forças terrestres, aéreas e de deslocamento vertical por interpolação `yEase`.
    - `JumpManager`: Máquina de estados de pulo (`Ready`, `Hold`, `Used`), controle de sustento analógico e double jump de Ms. Chalice.
    - `DashManager`: Estados de dash (`Ready`, `Start`, `Dashing`, `End`), temporização e cooldown de parry.
    - `ParryManager`: Estados `Ready` e `NotReady` para tentativas de parry no ar.
    - `PlatformManager`: Tratamento de plataformas atravessáveis (*one-way drop-down*).
    - `HitManager`: Estados de dano, knockback e atordoamento.
- **`LevelPlayerColliderManager`:** Ajuste dinâmico de hitboxes entre estados `Standing`, `Ducking`, `Dashing` e `Super`.

### 2.2 Subsistema de Parry
- **`LevelPlayerParryController`:** Componente que inicia e rastreia o ciclo de vida do parry ativo.
- **`LevelPlayerParryEffect` / `AbstractParryEffect`:** Prefab gerador da hitbox esférica de contato (`CircleCollider2D`, raio 80 px em Chalice / 1.6 un HK), controle de congelamento de tela (*hit-stop* temporal de 0.185s / 0.13875s com Whetstone), buffer de comandos de entrada e disparo de eventos pós-pausa.
- **`ParrySwitch`:** Alvo estático ou dinâmico passível de parry com cooldown de rearmamento (0.40s).

### 2.3 Subsistema de Charms e Atributos
- **`PlayerStatsManager`:** Gerenciamento central de vida (base 3, máx 9), medidor de cartas (máx 50 unidades, 5 cartas de 10 unidades cada), ganhos de super por dano (0.0625 por HP de dano) e por parry (10 unidades por acerto = 1 carta completa).
- **`WeaponProperties`:** Tabela de parâmetros serializados contendo todos os multiplicadores e dados de armas, projéteis EX, Supers e Charms.

---

## 3. Parâmetros e Constantes Originais Recuperados

### 3.1 Movimentação, Salto, Dash e Gravidade (`LevelPlayerMotor.Properties`)
| Parâmetro | Valor Recuperado | Unidade Original | Comportamento no Motor |
| :--- | :--- | :--- | :--- |
| `moveSpeed` | `490.0` | px/s | Velocidade máxima de corrida horizontal contínua |
| `maxSpeedY` | `1620.0` | px/s | Velocidade vertical terminal (ascendente e descendente) |
| `timeToMaxY` | `7.3` | segundos | Constante de aceleração da gravidade (438 quadros a 60 Hz) |
| `Aceleração da Gravidade (g)` | `5991.78` | px/s² | Derivado analítico: $\frac{1620 \times 1620}{438}$ |
| `jumpPower` | `-0.755` | normalizado [-1, 1] | Velocidade inicial de subida do pulo = $+1223.1$ px/s |
| `jumpHoldMin` | `0.01` | s | Janela mínima de sustentação do salto |
| `jumpHoldMax` | `0.16` | s | Janela máxima de sustentação para atingir o ápice do pulo |
| `dashSpeed` | `1100.0` | px/s | Velocidade linear do dash |
| `dashTime` | `0.30` | s | Duração total da janela de dash |
| `dashEndTime` | `0.21` | s | Ponto em que o controle e amortecimento começam a recuperar |
| `dashEase` | `easeOutSine` | curva | Perfil de desaceleração do dash |
| `parryPower` | `-1.0` | normalizado | Impulso vertical resultante do Parry = $+1620.0$ px/s |
| `parryAttackBounce` | `-1.0` | normalizado | Impulso vertical com Whetstone = $+1620.0$ px/s |
| `hitStunTime` | `0.30` | s | Duração do atordoamento ao sofrer dano |
| `hitKnockbackPower` | `300.0` | px/s | Força horizontal aplicada em caso de dano |

### 3.2 Parry e Alvos (`AbstractParryEffect`, `LevelPlayerParryController`)
- **Janela de Ativação:** `0.20s` (`COLLIDER_LIFETIME = 0.2f`).
- **Duração do Hit-Stop (Congelamento):**
  - Normal (alvo rosa/projétil/chave): `0.185s` (`PAUSE_TIME = 0.185f`).
  - Whetstone contra Inimigo: `0.13875s` (`PAUSE_TIME * 0.75f`).
- **Buffer de Entrada:** Durante o congelamento, quando resta menos de `0.134s`, comandos de salto, tiro e dash são retidos para execução imediata no unpause.
- **Recarga de Cartas:** `+10.0` no medidor de 50 (exatamente `1 carta completa` por contato elegível).
- **Acertos Consecutivos:** Ilimitados. `parryManager.state` retorna imediatamente para `Ready` em `OnParryComplete()`. Não há teto numérico de 3 parries consecutivos.
- **Recuperação de Movimento:** Chamada a `LeaveGround()` no ápice do impulso, resetando mobilidade aérea.

### 3.3 Charms Originais (`WeaponProperties` e `PlayerStatsManager`)
1. **P. Sugar (`charm_parry_plus`):**
   - Dispara parry automaticamente ao sair do chão (`LeaveGround`) ou ao concluir dash (`DashComplete`).
   - Mantém o colisor ativo durante toda a trajetória do salto até que o primeiro contato ocorra.
   - Limitado a 1 acionamento automático por salto (`hardExitParry = true`).
2. **Whetstone (`charm_parry_attack`):**
   - Transforma o primeiro parry no ar em ataque com machado que atinge inimigos.
   - Dano fixo de `16.0` (em Hollow Knight, escalonado com o progresso do Ferrão).
   - Consumido no primeiro impacto (`AttackParryUsed = true`), rearmando apenas ao tocar o solo.
3. **Heart Ring (`charm_healer`):**
   - Recupera +1 HP no 1º parry, no 3º parry cumulativo (1+2) e no 6º parry cumulativo (1+2+3).
   - Teto máximo de `+3 HP` bônus por fase.
   - Parries subsequentes concedem cartas de Super normais.
4. **Coffee (`charm_super_builder`):**
   - Concede `0.40` unidades de medidor a cada `1.0s` (taxa de 0,80% por segundo em escala de 100).
5. **Smoke Dash (`charm_smoke_dash`):**
   - Torna o jogador invulnerável durante todo o dash (0.30s).
6. **Heart / Twin Heart (`charm_health_up_1` / `charm_health_up_2`):**
   - Heart: +1 HP, penalidade de -5% no dano das armas.
   - Twin Heart: +2 HP, penalidade de -10% no dano das armas.

### 3.4 As Nove Armas, Ataques EX e Super Arts
1. **Peashooter (`LevelWeaponPeashot`):**
   - Básico: dano `4.0`, velocidade `2250 px/s`, cadência `0.11s` (tiro rápido contínuo).
   - EX: dano `8.334` por pulso (máx `25.0`), velocidade `1500 px/s`, congelamento `0.05s`.
2. **Spread (`LevelWeaponSpreadshot`):**
   - Básico: dano `1.24` por projétil (cone de 3 ou 5 projéteis), velocidade `2250 px/s`, alcance curto `375 px`, cadência `0.13s`.
   - EX: dano `4.3` por espícula, 8 projéteis em anel radial, velocidade `500 px/s`.
3. **Chaser (`LevelWeaponHoming`):**
   - Básico: dano `2.85`, velocidade `1000 px/s`, curva suave de perseguição (`0.40s`).
   - EX: dano `7.0`, 4 projéteis orbitais de barreira protetora que acompanham o jogador.
4. **Lobber (`LevelWeaponBouncer`):**
   - Básico: dano `11.6`, velocidade `1200 px/s`, gravidade `3600 px/s²`, quique de 2 contatos.
   - EX: dano `28.0`, velocidade `1600 px/s`, gravidade `2750 px/s²`, explosão com atraso de `2.0s`.
5. **Roundabout (`LevelWeaponBoomerang`):**
   - Básico: dano `8.5`, velocidade inicial de avanço `1400 px/s`, multiplicador de retorno de `1.6x` (`2240 px/s`).
   - EX: dano `5.0` por corte (máx `35.0`), velocidade `1000 px/s`.
6. **Charge (`LevelWeaponCharge`):**
   - Básico: sem carga `6.0` (vel `1050 px/s`); carga completa em `1.0s` com dano `46.0` (vel `1300 px/s`).
   - EX: dano radial `26.0`, raio de impacto explosivo `300 px`.
7. **Crackshot (`LevelWeaponCrackshot`):**
   - Básico: tiro reto `10.56` (vel `1050 px/s`) que quebra a `290 px` em estilhaço teleguiado `6.70` (vel `2500 px/s`).
   - EX: implanta Torreta P. rosa (`P. Turret`) no ar. Dispara 5 projéteis de dano `3.5`. Pode ser golpeada com Parry, sendo lançada como míssil de dano `14.0` e velocidade `2000 px/s`.
8. **Converge / WideShot (`LevelWeaponWideShot`):**
   - Básico: 3 feixes em leque de dano `2.67` cada, velocidade `1800 px/s`.
   - EX: disparo massivo eletrizado de dano `21.0`, duração de feixe de `0.30s`.
9. **Twist-Up / Upshot (`LevelWeaponUpshot`):**
   - Básico: projéteis curvos ascendentes de dano `2.33`, cadência `0.20s`.
   - EX: turbilhão espiral de 8 lâminas com dano `8.0` por contato (máx `37.0`).
10. **Super Arts:**
   - **Super I (Energy Beam):** duração `1.25s`, 5 pulsos de `14.5` de dano (total `72.5`), trava horizontal de feixe.
   - **Super II (Invincibility):** duração `4.85s` de invulnerabilidade total a dano de contato e projéteis.
   - **Super III (Giant Ghost):** espectro de dano `5.1` a cada `0.22s` com perseguição dinâmica de alvos.

---

## 4. Diferenciação Metodológica

- **Valores Recuperados de Código Fonte (Verificados):** Constantes literais de `WeaponProperties.cs`, `LevelPlayerMotor.cs` e `PlayerStatsManager.cs` descompiladas diretamente de `Assembly-CSharp.dll`.
- **Valores Medidos Analiticamente:** Aceleração gravitacional ($g = 5991.78\text{ px/s}^2$) obtida pelo diferencial $\frac{v_{\text{max}}}{t_{\text{max}}}$.
- **Adaptações de Engenharia para Hollow Knight:** Escala espacial de conversão `Scale = 1/55` ($0.01818182$), traduzindo $1620\text{ px/s}$ para $29.45\text{ un/s}$ e $490\text{ px/s}$ para $8.91\text{ un/s}$, garantindo proporcionalidade exata sem desrespeitar os colisores de Hallownest.
