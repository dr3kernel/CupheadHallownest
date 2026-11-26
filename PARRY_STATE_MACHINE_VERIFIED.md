# PROJECT ORIGIN — MAQUINA DE ESTADOS DO PARRY VERIFICADA

## 1. Visão Geral da Arquitetura de Estados

A execução do Parry em Cuphead 1.3.4 DLC opera em uma cadeia determinística e síncrona distribuída entre o motor do jogador (`LevelPlayerMotor`), o controlador de efeito (`LevelPlayerParryController`), o efeito em si (`AbstractParryEffect`), o controlador de animação (`LevelPlayerAnimationController`), o animador especializado de sprites (`LevelPlayerParryAnimator`) e o gerenciador de atributos (`PlayerStatsManager`).

```mermaid
stateDiagram-v2
    [*] --> Ready: LevelPlayerParryController.OnLevelStart()
    
    Ready --> Parrying: HandleParry() / Jump Button Edge
    state Parrying {
        [*] --> SpawnEffect: effect.Create(player)
        SpawnEffect --> WindowOpen: Collider2D Enabled (0.20s window)
        WindowOpen --> OnCollision: Contact with Parryable
        WindowOpen --> MissTimeout: 0.20s Expired without Contact
    }
    
    MissTimeout --> Ready: Collider2D Disabled, Parrying = false
    
    OnCollision --> hit_cr: AbstractParryEffect.OnCollision(Phase.Enter)
    state hit_cr {
        [*] --> PauseWorld: PauseManager.Pause() + Play("player_parry")
        PauseWorld --> OnParryPause: Freeze Animator + StartSet() (Pink Replacement)
        OnParryPause --> HardHitStop: 0.0s to (PauseTime - 0.134s)
        HardHitStop --> InputBuffering: (PauseTime - t < 0.134s) player.BufferInputs()
        InputBuffering --> OnSuccess: t >= PauseTime
    }
    
    OnSuccess --> UnpauseWorld: PauseManager.Unpause()
    UnpauseWorld --> OnUnpaused: ResumeNormanAnim() (StopSet() + Animator Enabled)
    OnUnpaused --> ImpulseLaunch: motor.OnParryComplete() (Y Velocity = +1620 px/s)
    ImpulseLaunch --> Ready: Reset Air Dash, P. Sugar Spent, Parry State Ready
```

---

## 2. Rastreamento Passo a Passo da Cadeia de Execução

### 2.1 HandleParry & StartParry
* **Origem**: `LevelPlayerMotor.HandleParry()` acionado pela borda de subida do botão de salto enquanto no ar (`!cState.onGround`).
* **Verificação de P. Sugar**: Se equipado (`Charm.charm_parry_plus`), o parry é armado automaticamente no primeiro frame de salto ou ao concluir um dash aéreo.
* **Transição**:
  * `parryManager.state = ParryManager.State.NotReady;`
  * `Parrying = true;`
  * Emissão do evento `OnParryEvent()`.
  * `LevelPlayerAnimationController.OnParryStart()` dispara o trigger `Triggers.OnParry` e define `HasParryCharm` / `HasParryAttack`.
  * `LevelPlayerParryController.StartCoroutine(parry_cr())` instancia o prefab `Player_Parry_Effect` em `player.center` (`feet.y + 50 px`) com `CircleCollider2D.radius = 70 px`.
  * Inicia-se o temporizador de vida útil do colisor de $0.20\text{s}$ (`COLLIDER_LIFETIME = 0.2f`).

### 2.2 OnCollision (Detecção de Contato)
* **Origem**: `AbstractParryEffect.OnCollision(GameObject hit, CollisionPhase phase)`
* **Filtros Estritos**:
  * Ignora se `phase != CollisionPhase.Enter` ou `player.IsDead`.
  * `AbstractProjectile`: verifica `component.CanParry`.
  * `ParrySwitch`: verifica `component.IsParryable && component.enabled`.
  * `AbstractLevelEntity`: verifica `component.canParry && component.enabled`.
  * `IParryAttack` (Whetstone): verifica se o alvo é `DamageReceiver.Type.Enemy`.
* **Emissão de Partículas**:
  * Projéteis/Objetos normais: instancia `Player_Parry_Spark` em `component.transform.position`.
  * **Regra de Exceção Heart Ring**: Se `player.stats.NextParryActivatesHealerCharm() == true`, a faísca normal é **suprimida** (`sparks.Add` não é chamado), pois o efeito visual de cura assume o protagonismo.
  * Whetstone: instancia `Player_Parry_Attack` no ponto do raio de colisão (`contactsBuffer[0].point`).

### 2.3 hit_cr & OnParryPause (Hit-Stop e Congelamento Visual)
* **Duração do Hit-Stop**:
  * Normal: `0.185f` ($185\text{ ms}$).
  * Whetstone contra inimigo: `0.13875f` ($0.185 \times 0.75 = 138.75\text{ ms}$).
* **Ações no Frame 0 do Impacto**:
  1. `PauseManager.Pause()`: Congela a escala de tempo física global.
  2. `AudioManager.Play("player_parry")`: Toca o áudio original de bofetada (`sfx_player_parry_slap_01/02`).
  3. `OnParryPause()`:
     * `animator.enabled = false;`: Congela o animator no frame atual da pose.
     * `LevelPlayerParryAnimator.StartSet()`: Inicia as corrotinas `set_cr` (Update) e `setLate_cr` (EndOfFrame), que substituem o sprite atual (`cuphead_parry_000X`) pelo frame rosa idêntico desenhado à mão (`cuphead_parry_pink_000X`).
  4. Atribuição de Super Meter / Heart Ring via `player.stats.OnParry()`:
     * Se Heart Ring equipado e `HealerHPReceived < 3`: incrementa `HealerHPCounter` e **NÃO adiciona Super Meter**. Ao atingir o limiar (1º, 3º e 6º parries), adiciona +1 HP e aciona `animationController.OnHealerCharm()`.
     * Se normal ou `HealerHPReceived >= 3`: adiciona $+10$ unidades de Super Meter ($+20\%$ na escala 100 de HK) e toca `player_parry_power_up` (ou `player_parry_power_up_full` se cheio).

### 2.4 Janela de Input Buffering
* Durante o loop de hit-stop `while (t < pauseTime)`:
  * Quando `pauseTime - t < 0.134f` (últimos $134\text{ ms}$):
  * Invoca `player.BufferInputs()` a cada `WaitForFixedUpdate()`.
  * Buffers capturados: Salto, Dash, Disparo.

### 2.5 OnSuccess & OnUnpaused (Saída do Hit-Stop e Transição Visual)
* Ao concluir o tempo de hit-stop:
  1. `OnSuccess()`: Chama `animationController.OnParrySuccess()` (reseta `HasParryCharm`, `HasParryAttack` e define alfa 1.0).
  2. `PauseManager.Unpause()`: Restaura o fluxo de tempo global.
  3. `OnUnpaused()`:
     * `animationController.ResumeNormanAnim()`: invoca `LevelPlayerParryAnimator.StopSet()` (interrompe a substituição de sprites rosa) e reativa `animator.enabled = true`.
     * `levelPlayer.motor.OnParryComplete()`:
       * Se P. Sugar: define `hardExitParry = true`.
       * `LeaveGround();`
       * `parryManager.state = ParryManager.State.Ready;`
       * Define a velocidade vertical: `velocityManager.y = properties.parryPower;` ($-1.0\text{f} \rightarrow +1620\text{ px/s}$).
       * Reseta contadores aéreos (dash e pulo duplo).

### 2.6 OnEnd & Finalização
* `OnEnd()`: Desvincula o transform (`transform.parent = null;`), desativa o colisor (`GetComponent<Collider2D>().enabled = false;`), e chama `animationController.OnParryAnimEnd()`.
