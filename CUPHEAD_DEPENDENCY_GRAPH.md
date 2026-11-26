# MAPA DE DEPENDÊNCIAS DO PERSONAGEM ORIGINAL (CUPHEAD v1.3.4)

## 1. Grafo Arquitetural do Personagem Jogável

```mermaid
graph TD
    subgraph Core ["Player Lifecycle & Input"]
        LPC["LevelPlayerController"] --> LPM["LevelPlayerMotor"]
        LPC --> LPAC["LevelPlayerAnimationController"]
        LPC --> LPWM["LevelPlayerWeaponManager"]
        LPC --> LPPC["LevelPlayerParryController"]
        LPC --> PSM["PlayerStatsManager"]
        PI["PlayerInput (Rewired)"] --> LPC
    end

    subgraph Kinematics ["Motor & Física"]
        LPM --> VM["VelocityManager (x: 490 px/s, max Y: 1620 px/s)"]
        LPM --> JM["JumpManager (jumpPower: -0.755, max hold: 0.16s)"]
        LPM --> DM["DashManager (dashSpeed: 1100 px/s, duration: 0.30s)"]
        LPM --> PM["ParryManager (rearm: Ready on Hit / LeaveGround)"]
        LPM --> HM["HitManager (hitStun: 0.30s, knockback: 300 px/s)"]
        LPM --> CM["LevelPlayerColliderManager (BoxCollider2D dynamic)"]
    end

    subgraph Combat ["Armas, Projéteis e Supers"]
        LPWM --> WP["WeaponProperties (Constantes Serializadas)"]
        LPWM --> W_Pea["WeaponPeashot -> WeaponPeashotExProjectile"]
        LPWM --> W_Spr["WeaponSpread -> PlayerLevelSpreadEx"]
        LPWM --> W_Cha["WeaponHoming -> WeaponHomingProjectile"]
        LPWM --> W_Lob["WeaponBouncer -> WeaponBouncerProjectile"]
        LPWM --> W_Chg["WeaponCharge -> WeaponChargeExBurst"]
        LPWM --> W_Rnd["WeaponBoomerang -> WeaponBoomerangProjectile"]
        LPWM --> W_Crk["WeaponCrackshot -> CrackshotHoming"]
        LPWM --> W_Cnv["WeaponWideShot -> WeaponWideShotExProjectile"]
        LPWM --> W_Tws["WeaponUpshot -> WeaponUpshotProjectile / EX"]
        LPWM --> SupI["PlayerSuperBeam (Energy Beam - 87 dmg)"]
        LPWM --> SupII["PlayerSuperInvincible (5.0s invulnerable)"]
        LPWM --> SupIII["PlayerSuperGhost (Giant Ghost Muscular)"]
    end

    subgraph ParrySub ["Subsistema de Parry"]
        LPPC --> APE["AbstractParryEffect / LevelPlayerParryEffect"]
        APE --> P_Hitbox["CircleCollider2D (Raio: 80 px = 1.45-1.6 un HK)"]
        APE --> P_Freeze["Hit-Stop Screen Freeze (0.185s normal / 0.13875s Whetstone)"]
        APE --> P_Buffer["Input Buffer (0.134s pré-unpause)"]
        APE --> P_Meter["Super Meter (+10 un = +1 Carta Completa)"]
    end

    subgraph Presentation ["HUD, Visual e Áudio"]
        HUD["LevelHUD / LevelHUDPlayer"] --> HUD_Cards["LevelHUDPlayerSuperCard (5 cartas, Y-Diff: -30px, Spin)"]
        HUD --> HUD_HP["LevelHUDPlayerHealth (Scale Bounce: 2.0x -> 1.0x)"]
        HUD --> HUD_Wpn["LevelHUDWeapon (Ícones e Troca)"]
        Audio["AudioManager"] --> Sfx_Move["Passos, Pulo, Dash, Morte"]
        Audio --> Sfx_Shoot["Loops e disparos das 9 armas"]
        Audio --> Sfx_Parry["Parry chime, slap, hit-stop, super"]
        Visual["SpriteRenderer & Animator"] --> Atlases["atlas_player (45.2 MB) + atlas_playerfx (1.58 MB)"]
    end
```

---

## 2. Parâmetros Extraídos do Binário (`Assembly-CSharp.dll`)

### 2.1 Cinemática do Motor (`LevelPlayerMotor.Properties`)
- **Velocidade de Corrida (`moveSpeed`):** `490.0 px/s` $\rightarrow$ No Hollow Knight com escala $1/55$: `8.909 un/s`.
- **Velocidade Terminal Vertical (`maxSpeedY`):** `1620.0 px/s` $\rightarrow$ `29.45 un/s`.
- **Aceleração da Gravidade ($g$):** `5991.78 px/s²` $\rightarrow$ $\frac{1620 \times 1620}{7.3 \times 60}$.
- **Impulso de Salto (`jumpPower`):** `-0.755` normalizado $\rightarrow$ Velocidade inicial ascendente: `1223.1 px/s` (`22.24 un/s`).
- **Sustentação Máxima de Pulo (`jumpHoldMax`):** `0.16s` (`JumpHoldSteps = 8` quadros a 60 Hz).
- **Velocidade de Dash (`dashSpeed`):** `1100.0 px/s` $\rightarrow$ `20.0 un/s`.
- **Duração do Dash (`dashTime`):** `0.30s` (com frenagem e desaceleração senoidal iniciando em `0.21s`).

### 2.2 Sistema de Parry (`LevelPlayerParryController` & `AbstractParryEffect`)
- **Duração do Colisor Ativo:** `0.20s` (`COLLIDER_LIFETIME = 0.2f`).
- **Pausa Temporal (*Hit-Stop*):** `0.185s` padrão; `0.13875s` com Machado Whetstone.
- **Buffer de Entrada Pós-Parry:** Janela residual de `0.134s` antes do término do congelamento.
- **Impulso Vertical de Rebote:** `1620.0 px/s` (`parryPower = -1.0`), $1.3245\times$ a altura do pulo padrão.
- **Recarga de Cartas:** `+10` unidades (capacidade total 50 unidades, 5 cartas $\rightarrow$ exatamente 1 carta por parry).
- **Parries Consecutivos:** Sem limite rígido; o estado rearma para `Ready` no frame de colisão exitosa.

### 2.3 Sistema de Armas e Projéteis (`WeaponProperties`)
| Arma | Cadência Original | Dano Base (HK eq) | Projétil EX | Custo EX |
| :--- | :--- | :--- | :--- | :--- |
| **Peashooter** | 0.150s (6.67 tiros/s) | 4 | Peashot EX Mega (Penetrante, 18 dmg) | 1 Carta (10 un) |
| **Spread** | 0.200s (5 tiros/s, 5 pellets) | 2 por pellet (10 máx) | Eight-Way Radial Burst (24 dmg) | 1 Carta |
| **Chaser** | 0.133s (7.5 tiros/s) | 3 (guiado) | Orbit Shield (4 projéteis de defesa) | 1 Carta |
| **Lobber** | 0.400s (2.5 tiros/s) | 11 (arco balístico) | Kablooey Mine (Explosão em área, 28 dmg) | 1 Carta |
| **Charge** | 0.150s base / 1.00s carga | 4 (rápido) / 27 (carregado) | Radial Burst Flash (30 dmg) | 1 Carta |
| **Roundabout** | 0.180s (5.5 tiros/s) | 5 (ida) / 7 (volta ampla) | Jumbo Boomerang (Percorre tela toda, 30 dmg) | 1 Carta |
| **Crackshot** | 0.160s (projétil reto + homing) | 4 reto / 3 estilhaço | Crackshot Mine (Torreta estática) | 1 Carta |
| **Converge** | 0.220s (3 feixes eletrificados) | 3 por feixe (9 máx) | Electro Wide Wave (Atravessa telas) | 1 Carta |
| **Twist-Up** | 0.160s (3 ciclones em arco ascendente) | 4 por ciclone (12 máx) | Cyclone Vortex (Vórtice ascendente, 26 dmg) | 1 Carta |

### 2.4 Super Arts (`PlayerSuper`)
- **Super I (Energy Beam):** Raio contínuo de leite concentrado horizontal, travando o jogador no ar durante 2.5s, causando dano massivo contínuo (87 dano equivalente).
- **Super II (Invincibility):** 5.0 segundos de invulnerabilidade total a dano de contato e projéteis, com brilho dourado e rastro de partículas.
- **Super III (Giant Ghost):** Evocação do espírito muscular de Cuphead que gira ao redor do jogador acertando inimigos adjacentes durante 4.0s.

### 2.5 Charms Originais
- **Smoke Bomb (`charm_smoke_dash`):** Torna o dash completamente invisível e intangível (sem hitboxes de dano).
- **P. Sugar (`charm_parry_plus`):** Executa o primeiro parry de qualquer salto automaticamente ao aproximar-se de alvo rosa.
- **Whetstone (`charm_parry_attack`):** Permite usar parry como ataque cortante corpo a corpo em qualquer inimigo.
- **Coffee (`charm_coffee`):** Preenchimento passivo contínuo do medidor de super (+1 carta a cada 15 segundos).
- **Heart / Twin Heart:** Concede máscaras extras com redução proporcional compensatória.
- **Astral Cookie:** Habilita mobilidade completa de Ms. Chalice (salto duplo e rolamento).
