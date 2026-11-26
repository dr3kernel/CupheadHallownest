# Contratos de Integração com Hollow Knight — CupheadHallownest Origin

## 1. Princípio Fundamental de Mediação e Autoridade Única

A portabilidade autêntica de um personagem de jogo não pode se limitar a substituir seu modelo 3D/sprites mantendo a física nativa, nem pode destruir ou substituir indiscriminadamente o motor do jogo anfitrião.

O **`HollowKnightHostAdapter`** estabelece uma fronteira de autoridade estrita:
1. **Autoridade do Controlador de Cuphead (`CupheadMotor` & `CupheadParryEngine`):**
   - Movimentação horizontal contínua ($490\text{ px/s} = 8.91\text{ un/s}$).
   - Trajetória balística do Dash ($1100\text{ px/s} = 20.0\text{ un/s}$).
   - Ciclo de vida do Parry ($0.20\text{s}$ janela, $0.185\text{s}$ hit-stop, $1620\text{ px/s} = 29.45\text{ un/s}$ impulso ascendente).
   - Sustentação e aceleração de gravidade autêntica ($108.94\text{ un/s}²$).
   - Cadência, trajetórias e colisões balísticas das 9 armas e 9 disparos EX.
   - Apresentação visual e áudio espacial de animações e impactos.
2. **Autoridade do Motor de Hollow Knight (`HeroController`, `GameManager`, `PlayerData`):**
   - Transições de tela e carregamento de cenas (`EnterScene`, `LeaveScene`).
   - Cinematics, conversas com NPCs e descanso em bancos.
   - Progressão de campanha, inventário de itens, mapas e saves permanentes (`user*.dat`).
   - Registro de dano em chefes (`HealthManager`), destruição de geo rocks e paredes quebráveis.
   - Triggers de perigo ambiental (*Hazard Respawn*, espinhos, ácido).

---

## 2. Mapeamento dos Contratos de `HeroController`

| Subsistema HK | Campo / Método Auditado | Ponto de Risco de Conflito | Resolução Arquitetural no Adaptador |
| :--- | :--- | :--- | :--- |
| **Velocidade Vertical** | `rb2d.velocity.y` | HK sobrescreve velocidade em 68 pontos durante pulo, queda, recoil e aterrissagem. | `HollowKnightHostAdapter` monitora `hero.cState` e assume controle de `rb2d.velocity.y` durante os estados ativos de Cuphead (Parry, Dash, Salto Sustentado), sincronizando com `velocityManager.y`. |
| **Velocidade Horizontal** | `rb2d.velocity.x` | `HeroController.FixedUpdate` aplica desaceleração e fricção nativa de Hallownest. | Quando o perfil ativo é Cuphead (`SourceMovement = true`), `MotionBridge` injeta o valor nominal de $8.91\text{ un/s}$ e suprime amortecimentos residuais. |
| **Ataque com Ferrão** | `HeroController.Attack()`, `CanAttack()` | Toque em Attack tenta golpear com o Ferrão, sobrepondo o tiro de Peashooter/armas. | `NailSuppressionPatch` intercepta chamadas nativas de ataque e desvia para o pipeline de armas de Cuphead (`CupheadCombatSystem`), liberando o Ferrão apenas se o modo modificado for desativado. |
| **Dano Sofrido** | `HeroController.TakeDamage(GameObject, CollisionSide, int, int)` | HK aplica recuo (*recoilVector*) e invulnerabilidade temporária. | O adaptador captura o evento de dano para acionar a pose `cuphead_hit_air` / `cuphead_hit`, dispara `sfx_player_damage_crack` e preserva os `invulnerable` frames de Hollow Knight sem aplicar dano duplicado. |
| **Hit-Stop Temporal** | `GameManager.FreezeMoment()` | Conflito entre o congelamento nativo de HK (1 a 4 frames) e o hit-stop de Cuphead (0.185s). | Durante o Parry de Cuphead, o tempo do mundo é suspenso via `CupheadTime.GlobalSpeed = 0` com restauração estrita pós-hitstop, suprimindo o `FreezeMoment` redundante de HK para evitar travamentos de física. |
| **Pulo Duplo e Asas** | `HeroController.DoubleJump()`, `CanDoubleJump()` | Segundo toque no ar pode disparar Asas do Monarca antes do Parry. | `ParryRules` prioriza: se houver alvo passível de parry na esfera de 1.6 unidades, dispara o Parry; caso contrário, preserva o Double Jump nativo de Hollow Knight. |
| **Dash Aéreo e Manto** | `HeroController.Dash()`, `CanDash()` | Manto da Asa de Mariposa possui velocidade diferente (24 un/s) e recarga distinta. | O dash assume a velocidade balística de Cuphead (20 un/s em 0.30s) e invoca `hero.ResetAirMoves()` em parries bem-sucedidos. |
| **Salto em Paredes** | `HeroController.CanWallJump()`, `CanWallSlide()` | Prioridade sobre o comando de pulo quando colado em superfícies verticais. | `ParryRules` confere precedência máxima ao Wall Jump nativo, garantindo que o jogador consiga escalar poços sem disparar parries falsos no ar. |

---

## 3. Matriz de Interação com Inimigos e Obstáculos de Hallownest

```mermaid
flowchart TD
    Cuphead_Action["Ação de Cuphead (Tiro, Parry, EX, Super)"]
    
    Cuphead_Action --> Choice{Tipo de Alvo?}
    
    Choice -->|Projétil Rosa / Entidade Parryable| Parry_Handler["ParryBridge: Absorve projétil, congela tela 0.185s, dá +1 Carta e impulso +29.45 un/s"]
    
    Choice -->|Inimigo com Whetstone| Whetstone_Handler["ParryAttack: Aplica dano ao HealthManager, congela 0.13875s, toca sfx_axe, impulso +29.45 un/s"]
    
    Choice -->|Espinhos de Parede / Chão| Spikes_Handler["Pogo/Spike: Quique vertical sem sofrer dano, preservando física de exploração"]
    
    Choice -->|Cogumelos Roxos (Fungal Wastes)| Shroom_Handler["BounceShroom: Dispara BounceLarge() nativo com trajetória íntegra"]
    
    Choice -->|Inimigo Comum / Chefe| Combat_Handler["InteractionBridge: Aplica HitInstance ao HealthManager com dano exato da arma"]
    
    Choice -->|Paredes Destrutíveis / Geo Rocks| Destructible_Handler["InteractionBridge: Envia HitInstance com dano de corte para liberar caminho/geo"]
```

---

## 4. Salvamento e Isolamento de Saves

1. **Campos Transitórios Não Serializados:**
   - HP bônus concedido por Heart Charm (+1), Twin Heart (+2) ou Heart Ring (+3) é mantido em memória transitória no `CharmManager`.
   - Ao executar save permanente em banco (`SaveGame`), o HP registrado no arquivo `user*.dat` é limitado ao teto nativo de Hollow Knight (`maxHealthBase`), impedindo corrupção de saves.
2. **Proteção Contra Sobrescrita de Mod:**
   - O mod valida a integridade da árvore de save antes de qualquer persistência, preservando mecanismos de rollback em `backups_safe`.
