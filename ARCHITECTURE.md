# Arquitetura Modular de Portabilidade — CupheadHallownest Origin

## 1. Princípios de Engenharia e Separação de Autoridade

A arquitetura do projeto abandona aproximações incrementais em prol de um design modular desacoplado em C#. Cada subsistema possui **responsabilidade única e autoridade estrita**, eliminando colisões de estado entre o motor de Cuphead e o motor anfitrião de Hollow Knight.

```mermaid
flowchart TD
    subgraph Cuphead_Subsystems ["Núcleo Cuphead (Autoridade Mecânica e Cinemática)"]
        CM["CupheadMotor\n(Velocidade, Salto, Dash, Gravidade 5991.78 px/s²)"]
        CIC["CupheadInputController\n(Leitura analógica sem alocação de heap)"]
        CPE["CupheadParryEngine\n(Janela 0.20s, Hit-Stop 0.185s, Impulso +29.45 un/s)"]
        CWS["CupheadWeaponSystem\n(9 Armas com balística e cadência originais)"]
        CCS["CupheadCombatSystem\n(Detecção de contato e cálculo de dano)"]
        CSS["CupheadSuperSystem\n(Super Meter 5 Cartas, EX e 3 Super Arts)"]
        CCHS["CupheadCharmSystem\n(P. Sugar, Whetstone, Heart Ring, Smoke Dash)"]
        CAS["CupheadAnimationSystem\n(38 sequências, duração e pivôs autênticos)"]
        CAUD["CupheadAudioSystem\n(Pool de 14 canais, loops estéreo e variações)"]
        CES["CupheadEffectsSystem\n(Sparks, Slap FX, poeira de dash e flashes)"]
    end

    subgraph Host_Adapter ["Camada de Mediação"]
        HKHA["HollowKnightHostAdapter\n(Traduz física, colisões, dano e eventos nativos)"]
    end

    subgraph Native_Hollow_Knight ["Hollow Knight Anfitrião"]
        HC["HeroController"]
        RB["Rigidbody2D"]
        HM["HealthManager"]
        PD["PlayerData"]
        GM["GameManager"]
    end

    CIC --> CM
    CIC --> CWS
    CIC --> CPE
    
    CM --> HKHA
    CPE --> HKHA
    CWS --> CCS
    CCS --> HKHA
    CSS --> CWS
    CCHS --> CM
    CCHS --> CPE
    CAS --> HKHA
    CAUD --> HKHA
    CES --> HKHA

    HKHA --> HC
    HKHA --> RB
    HKHA --> HM
    HKHA --> PD
    HKHA --> GM
```

---

## 2. Decomposição dos 11 Módulos Centrais

### 2.1 `CupheadMotor`
- **Responsabilidade:** Substitui o cálculo de forças nativo pelo motor cinemático autônomo baseado em `LevelPlayerMotor`.
- **Propriedades Físicas:**
  - Corrida linear: $490\text{ px/s} \times \frac{1}{55} = 8.909\text{ un/s}$.
  - Dash horizontal: $1100\text{ px/s} \times \frac{1}{55} = 20.0\text{ un/s}$ com desaceleração `easeOutSine` em $0.30\text{s}$.
  - Salto sustentado: impulso inicial $-0.755 \times 1620\text{ px/s} = 22.238\text{ un/s}$ com sustentação analógica entre $0.01\text{s}$ e $0.16\text{s}$.
  - Aceleração gravitacional: $108.941\text{ un/s}²$ ($5991.78\text{ px/s}²$).
- **Autoridade Única:** Desativa a aplicação dupla de gravidade em `Rigidbody2D`, aplicando aceleração direta em `velocityManager.y`.

### 2.2 `CupheadInputController`
- **Responsabilidade:** Leitura analógica de controles (teclado e controle gamepad) via `HeroActions` e `InControl` com zero alocação de heap.
- **Mapeamento:**
  - Movimento / Mira: D-Pad e Analógico esquerdo (8 direções).
  - Pulo: Botão de Pulo (Jump).
  - Tiro Contínuo: Botão de Ataque (Attack) com disparo automático a cada ciclo de cadência.
  - Dash: Botão de Dash (ou tecla Shift).
  - Trava de Mira (Lock): Gatilho direito ou tecla `C` (permite mirar nas 8 direções parado).
  - Disparo EX / Super: Botão de Conjuração (Cast/Focus).
  - Troca de Arma: Botão Quick Cast ou teclas `1` a `9` / `E`.

### 2.3 `CupheadParryEngine`
- **Responsabilidade:** Único subsistema ativo de parry, orquestrado pela trindade `CupheadParryController`, `CupheadParryEffect` e `ParryRules`.
- **Regras Rígidas:**
  - Janela esférica aberta por $0.20\text{s}$ com raio de $1.60\text{ unidades}$.
  - Detecção com oclusão de terreno (impede parry através de paredes).
  - Hit-stop de $0.185\text{s}$ (normal) ou $0.13875\text{s}$ (Whetstone contra inimigo).
  - Buffer de comandos retendo saltos/tiros se restarem $< 0.134\text{s}$ para unpause.
  - Impulso vertical resultante de $+29.4545\text{ un/s}$ ($1620\text{ px/s}$).
  - Reset imediato da mobilidade aérea (`hero.ResetAirMoves()`).
  - Cadeias consecutivas ilimitadas sem teto artificial.

### 2.4 `CupheadCombatSystem`
- **Responsabilidade:** Gerencia detecção física de impactos de projéteis contra inimigos (`HealthManager`), destruição de geo rocks, paredes falsas e chefes.
- **Autoridade:** Encaminha instâncias de `HitInstance` parametrizadas com o dano exato da arma ativa, acionando flash de dano nativo sem duplicação de chamadas.

### 2.5 `CupheadWeaponSystem`
- **Responsabilidade:** Instancia e governa as 9 armas de Cuphead (`Peashooter`, `Spread`, `Chaser`, `Lobber`, `Roundabout`, `Charge`, `Crackshot`, `Converge`, `TwistUp`) e seus respectivos ataques EX.
- **Otimização:** Alimentado por `BulletPool` pré-alocado, garantindo $0\text{ B}$ de alocação de GC durante combate intenso.

### 2.6 `CupheadSuperSystem`
- **Responsabilidade:** Gerencia o Super Meter (0 a 100 em escala de 5 cartas de 20 pontos cada), consumo de 1 carta para ataques EX e disparo das 3 Super Arts:
  1. *Super I (Energy Beam):* Feixe frontal devastador ($72.5$ de dano).
  2. *Super II (Invincibility):* $4.85\text{s}$ de invulnerabilidade com rastro luminoso.
  3. *Super III (Giant Ghost):* Espectro autônomo com perseguição orbital.

### 2.7 `CupheadCharmSystem`
- **Responsabilidade:** Aplica os efeitos dos Charms clássicos com total respeito aos limites de campanha:
  - *Smoke Dash:* Invulnerabilidade durante o dash com efeito de nuvem cinzenta.
  - *P. Sugar:* Auto-parry no primeiro salto ou término de dash.
  - *Whetstone:* Dano cortante com machado de parry em inimigos.
  - *Heart Ring:* Cura escalonada (+1 HP no 1º, 3º e 6º parry).
  - *Coffee:* Acúmulo passivo contínuo de Super.
  - *Heart / Twin Heart:* Vida extra em memória transitória sem poluir o save permanente.

### 2.8 `CupheadAnimationSystem`
- **Responsabilidade:** Controla a apresentação visual com troca precisa de frames a partir do `OriginalAtlas` (`atlas_player`).
- **Mapeamento:** Suprime o modelo 3D do Cavaleiro (`MeshRenderer.forceRenderingOff = true`) e renderiza os sprites originais de Cuphead com cálculo exato de pivô por quadro.

### 2.9 `CupheadAudioSystem`
- **Responsabilidade:** Execução audiovisual autêntica baseada no pool de 14 `AudioSource` estéreo e canais dedicados para looping de tiro e winding de armas.
- **Fidelidade:** Utiliza as gravações originais em formato WAV PCM 16-bit com alternância de variações acústicas.

### 2.10 `CupheadEffectsSystem`
- **Responsabilidade:** Governa os sistemas de partículas e sprites de efeito (`VisualFXPool`):
  - Slap Sparks rosas no ponto exato do tapa de Parry.
  - Flash de tinta rosa em hit-stop (`LevelPlayerParryAnimator`).
  - Poeira de arrancada de dash terrestre.
  - Ondas de choque balísticas em projéteis EX.

### 2.11 `HollowKnightHostAdapter`
- **Responsabilidade:** Camada de mediação entre os 10 subsistemas de Cuphead e o motor de Hollow Knight.
- **Garantias:**
  - Evita controladores concorrentes (desativa o controle padrão de pulo/dash de HK enquanto Cuphead está ativo).
  - Garante uma única autoridade sobre `rb2d.velocity`.
  - Impede aplicação dupla de gravidade.
  - Mantém contratos de transição de telas, diálogos de NPCs e salvamento de campanha.

---

## 3. Diretrizes de Coexistência e Concorrência Zero

| Risco de Concorrência | Causa Potencial | Solução Implementada |
| :--- | :--- | :--- |
| **Gravidade Dupla** | Unity `Rigidbody2D.gravityScale` agindo em conjunto com a aceleração de Cuphead. | `HollowKnightHostAdapter` zera `rb2d.gravityScale = 0f` durante estados aéreos de Cuphead e aplica aceleração pura calculada em `CupheadMotor`. |
| **Dois Parries Ativos** | Coexistência de código experimental legado com `CupheadParryEngine`. | `ParryBridge` desvia 100% da lógica para `CupheadParryController` e `ParryRules`. Nenhum outro colisor ou timer de parry permanece ativo. |
| **Sobrescrita de Velocidade** | 68 atribuições a `rb2d.velocity` dentro de `HeroController.cs`. | Patches Harmony nas bordas de `HeroController.FixedUpdate` garantem que o valor produzido por `CupheadMotor` seja a palavra final no frame físico. |
| **Dano Duplicado** | Colisor de projétil disparando múltiplos triggers de `OnTriggerEnter2D`. | `BulletPool` e `ImpactHistory` retêm o `instanceId` das entidades atingidas, impedindo múltiplos hits no mesmo frame. |
