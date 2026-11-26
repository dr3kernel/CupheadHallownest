# Máquina de Estados e Subsistema de Parry — Cuphead 1.3.4 & Athena Origin

## 1. Visão Geral Arquitetural

No motor original de Cuphead (Unity 2017.4.9f1), o subsistema de Parry é composto por uma orquestração hierárquica entre três componentes centrais descompilados de `Assembly-CSharp.dll`:
1. **`LevelPlayerParryController`:** Controlador do ciclo de vida, estado de prontidão (`ParryState`) e gatilhos de evento.
2. **`LevelPlayerParryEffect` / `AbstractParryEffect`:** Entidade efêmera instanciada que gerencia a hitbox esférica, detecção de colisões, hit-stop (`PauseManager`), buffer de comandos (`player.BufferInputs()`) e desfechos.
3. **`LevelPlayerMotor`:** Motor cinemático que aplica o impulso vertical de $1620\text{ px/s}$ (`properties.parryPower = -1.0f`), transiciona `velocityManager.y` e invoca `LeaveGround()`.

---

## 2. Diagrama de Estados do Parry

```mermaid
stateDiagram-v2
    [*] --> Grounded_Ready: Inicialização / Tocou Solo
    
    state Grounded_Ready {
        [*] --> Idle
        Idle --> Airborne: Pulo / Queda
    }
    
    state Airborne {
        [*] --> Airborne_Ready: parryManager.state = Ready
        
        Airborne_Ready --> Parry_Window_Active: Segundo Toque em Jump (sem Wall Jump ativo)
        Airborne_Ready --> Parry_Window_Active: P. Sugar Trigger (ao sair do chão/terminar dash)
        
        state Parry_Window_Active {
            [*] --> Checking_Contacts: Instancia AbstractParryEffect (CircleCollider2D r=80px)
            Checking_Contacts --> Valid_Hit: Colisão com Projétil Rosa / Switch / Inimigo (Whetstone)
            Checking_Contacts --> Window_Expired: t >= 0.20s sem contato elegível
            Checking_Contacts --> Cancelled_By_Action: Dano sofrido / Aterrissagem / Dash
        }
        
        state HitStop_Suspension {
            [*] --> Freeze_Time: PauseManager.Pause() / CupheadTime.GlobalSpeed = 0
            Freeze_Time --> Buffer_Inputs: Falta < 0.134s para unpause
            Buffer_Inputs --> Unpause_Execute: t >= 0.185s (Normal) ou 0.13875s (Whetstone)
        }
        
        Valid_Hit --> HitStop_Suspension: Trigger de pausa, áudio e slap spark
        
        HitStop_Suspension --> Apex_Bounce: OnParryComplete()
        
        state Apex_Bounce {
            [*] --> Apply_Impulse: velocityManager.y = -1.0 (+1620 px/s / +29.45 un/s)
            Apply_Impulse --> Restore_Air_Moves: LeaveGround() + ResetAirMoves()
            Restore_Air_Moves --> Airborne_Ready: Permite novo Parry no ar (Cadeias Consecutivas)
        }
        
        Window_Expired --> Airborne_Locked: parryManager.state = NotReady (Sem novo parry até pousar)
        Cancelled_By_Action --> Airborne_Locked
    }
    
    Airborne_Locked --> Grounded_Ready: Tocou Solo (OnGrounded)
    Apex_Bounce --> Grounded_Ready: Tocou Solo (OnGrounded)
```

---

## 3. Estados, Transições e Condições de Disparo

### 3.1 Transição de Entrada (`StartParry`)
- **Origem:** `LevelPlayerMotor.HandleJump()`
- **Condição:**
  - Jogador não está no chão (`!Grounded`).
  - `jumpManager.state != JumpManager.State.Ready` (não é o primeiro pulo saindo do solo).
  - Botão de pulo pressionado (`player.input.actions.GetButtonDown(1)`).
  - `parryManager.state == ParryManager.State.Ready`.
  - Não estar executando Wall Jump ou Coyote Time nativo.
- **Efeito:**
  - `parryController.StartParry()` é invocado.
  - `state = ParryState.Parrying`.
  - Instancia `AbstractParryEffect` (`CircleCollider2D`, raio 80 px / 1.60 unidades).
  - Inicia corrotina `lifetime_cr` com duração cravada de `0.20s`.

### 3.2 Janela Ativa e Cancelamentos
- **Duração Máxima:** `0.20s` (`LevelPlayerParryController.DURATION = 0.2f`).
- **Cancelamentos:**
  - **Dano Sofrido (`OnHitCancel`):** Interrompe imediatamente a corrotina, cancela o colisor e chama `motor.OnParryHit()`.
  - **Aterrissagem (`OnGroundedCancel`):** Se o jogador colidir com o chão durante a janela de 0.20s sem acertar nada, o efeito é destruído e a pose cancelada.
  - **Dash / EX / Super:** Se o jogador iniciar um Dash terrestre/aéreo ou gastar uma carta em EX/Super, a janela de Parry fecha imediatamente.

### 3.3 Hit-Stop (Congelamento de Tempo)
Ao registrar contato válido (`OnCollision`):
- `PauseManager.Pause()` congela todos os atores no layer Default/Player.
- **Duração do Hit-Stop:**
  - **Alvo Normal / Projétil / Switch / P. Turret:** `0.185s` cravados (`PAUSE_TIME = 0.185f`).
  - **Whetstone contra Inimigo:** `0.13875s` ($0.185 \times 0.75$).
- **Buffer de Comandos:**
  - Enquanto `t < pauseTime`, se `pauseTime - t < 0.134s`, qualquer toque em Salto, Dash ou Tiro é enfileirado (`player.BufferInputs()`).
  - No momento do desfecho (`Unpause`), os comandos enfileirados são descarregados instantaneamente na ordem nativa.

### 3.4 Desfecho de Sucesso e Recuperação Aérea
- `OnSuccess()` dispara `weaponManager.ParrySuccess()` e `animationController.OnParrySuccess()`.
- `PauseManager.Unpause()` restaura o relógio global.
- `motor.OnParryComplete()`:
  - Invoca `LeaveGround()`, resetando contadores aéreos.
  - Define `velocityManager.y = properties.parryPower` ($-1.0f \rightarrow +1620\text{ px/s} \rightarrow +29.4545\text{ un/s}$ em HK).
  - Rearma `parryManager.state = ParryManager.State.Ready`: **permite novo parry aéreo imediatamente**, viabilizando cadeias consecutivas infinitas (malabarismo aéreo).
  - Recarrega $+1\text{ carta}$ de Super Meter ($+10/50$ em Cuphead, $+20/100$ no adaptador HK).

---

## 4. Integração com Charms Originais

| Charm | Identificador | Comportamento Revertido | Implementação no Motor |
| :--- | :--- | :--- | :--- |
| **P. Sugar** | `charm_parry_plus` | Dispara automaticamente ao deixar o solo ou concluir dash aéreo; mantém o colisor aberto até o contato; 1 acionamento por sequência aérea. | `ParryRules.ShouldStart` verifica `sugarAvailable && targetInProximity`. Marca `sugarUsedThisAirborne = true` no impacto. |
| **Whetstone** | `charm_parry_attack` | O 1º parry aéreo golpeia inimigos com machado (dano base 16 + escala do Ferrão). Reduz hit-stop para 0.13875s. Consumido no primeiro impacto. | `AbstractParryEffect.OnCollision` detecta `DamageReceiver.Type.Enemy`, executa `DamageDealer(16f)`, toca `sfx_player_parry_axe_01` e rearma no solo. |
| **Heart Ring** | `charm_healer` | Cura +1 HP no 1º, 3º e 6º parry bem-sucedido na fase/sessão (máximo 3 HP bônus). Parries subsequentes concedem cartas de Super normais. | `PlayerStatsManager.NextParryActivatesHealerCharm()` monitora contador `[1, 3, 6]`. Aplica cura atômica sem sujar saves persistentes. |
| **P. Turret** | `weapon_crackshot_ex` | Torreta implantada com tag rosa. O tapa de parry a arremessa em direção à mira a $2000\text{ px/s}$ ($36.36\text{ un/s}$) causando 14 de dano de colisão. | `BallisticRules.TurretParried(turret, aimDir)` assume autoridade de velocidade e converte dano balístico restante. |

---

## 5. Resolução da Inconsistência de Gravidade e FixedDelta

A auditoria matemática e descompilação de `LevelPlayerMotor.cs` (linhas 1591-1594) comprovou:
$$\Delta y_{\text{frame}} = \frac{\text{maxSpeedY}}{\text{timeToMaxY} \times 60} \times \Delta t_{\text{fixed}} = \frac{1620}{7.3 \times 60} \times \Delta t_{\text{fixed}} = 3.69863 \times \Delta t_{\text{fixed}}$$
Como `velocityManager.Total.y` interpola `Ease(linear, maxY, -maxY, y/2 + 0.5) = -maxY * y = -1620.0 * y`:
$$g = -maxY \times \frac{dy}{dt} = \frac{1620^2}{438} = 5991.78\text{ px/s}^2$$
Traduzido para a escala espacial de Hollow Knight ($S = 1/55$):
$$g_{HK} = 5991.78082 \times \frac{1}{55} = 108.94147\text{ un/s}^2$$
$$v_{\text{parry\_HK}} = 1620.0 \times \frac{1}{55} = 29.45455\text{ un/s}$$
A inconsistência anterior devia-se à falsa suposição de que `timeToMaxY` (7.3) representava segundos lineares de queda até a velocidade terminal, quando na realidade é uma constante ponderada no divisor de quadros do motor de Cuphead.
