# Contratos de Destruição e Interação com Obstáculos em Hollow Knight

## 1. Classificação Estrutural de Obstáculos em Hollow Knight

A análise por engenharia reversa do assembly `Assembly-CSharp.dll` de Hollow Knight revelou quatro categorias arquiteturais distintas de objetos destrutíveis:

### Categoria A: Obstáculos `Breakable` de Golpe Único
- **Componentes**: `Breakable`, `BreakableObject`, `BreakablePoleSimple`, `BreakablePoleTopLand`.
- **Mecânica Nativa**:
  Implementam `IHitResponder.Hit(HitInstance damageInstance)`. Não possuem variável de pontos de vida (`hp`). 
  Qualquer golpe aceito com `AttackType == AttackTypes.Nail`, `Spell` ou `Generic` aciona diretamente `Break(flingAngleMin, flingAngleMax, num)`.
- **Comportamento no Jogo Original**: Quebram com **exatamente 1 golpe** do Ferrão ou 1 magia.
- **Integração Cuphead**:
  - 1 disparo de Peashooter (ou qualquer outra arma) quebra o objeto no primeiro contato.
  - O colisor é desativado imediatamente (`bodyCollider.enabled = false; isBroken = true;`).
  - O projétil consome seu contador de perfuração (`pierceCount--`) e explode em partículas de faísca.

### Categoria B: Barreiras e Paredes com Pontos de Vida (`HealthManager`)
- **Componentes**: `HealthManager`, `DamageHero` / `IHitResponder`.
- **Exemplos em Hallownest**:
  - Parede secreta de King's Pass (Tutorial): $hp = 8$.
  - Paredes rachadas do Falso Cavaleiro: $hp = 12$ ou $16$.
  - Tetos de estalactite e blocos de passagem: $hp = 4$ a $16$.
- **Mecânica Nativa de Dano**:
  - Ferrão inicial do Cavaleiro: `damage = 5`.
    - Obstáculo com $hp = 4$: quebra em **1 golpe** ($5 \ge 4$).
    - Obstáculo com $hp = 8$: quebra em **2 golpes** ($5 + 5 = 10 \ge 8$).
    - Obstáculo com $hp = 16$: quebra em **4 golpes** ($4 \times 5 = 20 \ge 16$).
- **Mecânica Cuphead**:
  - Peashooter Básico: `damage = 4` por projétil.
    - Obstáculo com $hp = 4$: quebra em **1 disparo** ($4 \ge 4$).
    - Obstáculo com $hp = 8$: quebra em **2 disparos** ($4 + 4 = 8$). A $0.11\text{ s}$ de cadência, leva $0.22\text{ s}$.
    - Obstáculo com $hp = 16$: quebra em **4 disparos** ($4 \times 4 = 16$).
  - Ataque EX Peashooter (Mega Peashot): `damage = 25` $\rightarrow$ destrói qualquer barreira de $hp \le 25$ em **1 único impacto** perfurante.
  - Lobber Básico: `damage = 11.6` $\rightarrow$ destrói barreiras de $hp \le 11$ em **1 disparo**.
  - Charge Total: `damage = 46.0` $\rightarrow$ destrói barreiras em **1 disparo massivo**.

### Categoria C: Máquinas de Estados PlayMaker (`GeoRock`, Alavancas e Pontes)
- **Componentes**: `PlayMakerFSM`, `GeoRock`, `BridgeLever`, `VinePlatformCut`.
- **Mecânica Nativa**:
  - `GeoRock`: Possui uma variável interna `FsmInt("Hits")` que armazena a quantidade de golpes restantes (ex: 2 a 5 golpes de Geo). A cada impacto com tag `"Nail Attack"` ou transição `"HIT"`, a rocha ejeta Geo e decrementa a variável.
  - `BridgeLever` / Alavancas: Transição direta de estado sob o evento `"HIT"`.
- **Contrato de Deduplicação**:
  - Uma única bala **não pode** despachar múltiplos eventos `"HIT"` para a mesma FSM durante sua passagem.
  - O `CupheadCombatSystem` deduplica pelo `GetInstanceID()` do `GeoRock` ou `PlayMakerFSM` através do `ImpactHistory`, garantindo estritamente 1 golpe por projétil.

### Categoria D: Cipós Infectados (`BreakableInfectedVine`)
- **Componentes**: `BreakableInfectedVine`.
- **Mecânica**: Cortados em 1 hit com efeito de fluido alaranjado de infecção.

---

## 2. Diagnóstico de Riscos e Regras de Preservação

| Risco Identificado | Causa Potencial | Solução Validada no Project Origin |
| :--- | :--- | :--- |
| **Dano Excessivo em Parede** | Dano de arma escalando arbitrariamente | Projétil utiliza `DamageDealt` estrito normalizado ($4\text{ HP}$ para Peashooter), respeitando o $hp$ de `HealthManager`. |
| **Impactos Duplicados** | Entidade com múltiplos colisores filhos | `HitTarget` deduplica por `targetComp.GetInstanceID()` / `health.GetInstanceID()` via `history.Contains(id)`. |
| **Metralhamento Acidental** | Cadência contínua de 9 tiros/s destruindo paredes sem tempo de reação | A cadência respeita os $0.11\text{ s}$ nominais; a física de `evasionByHitRemaining` em `ProjectileHitPresentation` protege inimigos rápidos sem travar obstáculos. |
| **Quebra Forçada de Contrato** | Forçar número arbitrário de tiros para qualquer obstáculo | **Proibido**: Deixar o motor de Hollow Knight decidir pelo seu próprio $hp$ e rotina de destruição nativa. |
