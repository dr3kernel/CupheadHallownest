# PROJECT ORIGIN — RELATÓRIO DIFERENCIAL DEFINITIVO DO PARRY

## 1. Resumo Executivo da Auditoria

Este relatório documenta a análise comparativa entre os recursos serializados e o código executável de **Cuphead 1.3.4 DLC** (extraídos diretamente de `sharedassets8.assets`, `atlas_player` e `Assembly-CSharp.dll`) e o estado da implementação em **Project Origin (Fase 4D)**.

Foram identificadas 6 divergências fundamentais que impediam a fidelidade total do sistema de Parry, com destaque para a renderização do impacto visual, dimensões do colisor, regras de concessão de Super Meter com Heart Ring e ancoragem espacial.

---

## 2. Matriz Diferencial de Fidelidade

| Subsistema / Elemento | Cuphead 1.3.4 DLC Original (Verificado) | Project Origin Fase 4D (Anterior) | Gravidade | Correção Exigida para Fase 5B |
| :--- | :--- | :--- | :---: | :--- |
| **Apresentação Visual do Impacto** | `LevelPlayerParryAnimator`: substitui o sprite ativo pelo frame desenhado à mão com sufixo `_pink` (`cuphead_parry_pink_0001..0008`). Preserva cor nativa (`Color.white`). | `SetParryPinkFlash`: aplicava uma tonalidade multiplicativa `Color(1f, 0.45f, 0.78f, 1f)` sobre o sprite normal via shader. | **P0** | Integrar o banco de sprites rosas `cuphead_parry_pink_0001..0008` e alternar o sprite de renderização em vez de modular a cor. |
| **Raio do Colisor Normal** | **70.0 px** no prefab `Player_Parry_Effect` (`CircleCollider2D.radius = 70.0f`). O raio de 80.0 px é exclusivo de Ms. Chalice. | **80.0 px** ($1.60\text{ un}$ ou $80 \times 0.01818$), assumindo a propriedade da Chalice como padrão. | **P0** | Ajustar o raio base do colisor para exatamente $70.0\text{ px}$ ($0.8176\text{ unidades}$ no padrão visual HK $0.01168014\text{ un/px}$). |
| **Ancoragem Vertical do Colisor** | Colisor localizado em `player.center`, que no ar é $(0, 50\text{ px})$ acima da origem dos pés (`groundY = 0`). | Offset calculado a partir de `hero.transform.position` (centro do tronco do Knight), gerando desalinhamento vertical. | **P1** | Calcular a posição do Parry como `groundY + (50 * ScaleSystem.BaseVisualScale)`, referenciando os pés físicos. |
| **Heart Ring vs Super Meter** | Nos parries 1 a 6 (enquanto `HealerHPReceived < 3`), o parry cura e **NÃO CONCEDE Super Meter**. Super só é concedido após atingir os 3 HP máximos. | `ApplyParry` concedia $+20$ de Super Meter em **todos** os parries, acumulando Super indevidamente durante a cura. | **P0** | Condicionar `AddMeter` em `ParryBridge.cs` à verificação de Heart Ring: omitir ganho de Super se `HealerHPReceived < 3`. |
| **Supressão de Faíscas no Heart Ring** | Quando o parry ativa uma cura de Heart Ring (`NextParryActivatesHealerCharm() == true`), a faísca normal de bofetada é suprimida. | A faísca rosa de bofetada (`Effects.Parry`) era instanciada mesmo durante o evento de cura do Heart Ring. | **P1** | Suprimir o efeito de faísca rosa padrão quando a cura do Heart Ring for acionada no mesmo frame. |
| **Origem da Faísca de Whetstone** | No contato com inimigos, instancia `Player_Parry_Attack` no ponto de interseção do Raycast (`contactsBuffer[0].point`). | Instanciava na posição central do Transform do inimigo. | **P2** | Utilizar `RaycastNonAlloc` ou o `ClosestPoint` do colisor do inimigo como ponto de impacto do machado. |

---

## 3. Detalhamento Técnico das Divergências Resolvidas

### 3.1 Divergência Visual: Substituição de Sprites vs Tonalidade Rosa
* **Código Original Identificado**:
  ```csharp
  // LevelPlayerParryAnimator.cs
  protected override void Awake() {
      foreach (Sprite sprite in sprites) {
          sprite.name = sprite.name.Replace("_pink", string.Empty);
      }
  }
  private void Set() {
      foreach (Sprite sprite in sprites) {
          if (sprite.name.Contains(r.sprite.name)) {
              r.sprite = sprite;
              break;
          }
      }
  }
  ```
* **Impacto Visual**: A tonalidade rosa deixava os olhos, luvas e copo de Cuphead tingidos de magenta com perda de contraste nos traços pretos a tinta. Os sprites originais desenhados à mão possuem apenas a luva e partes específicas com sombreamento rosa pastel autêntico dos desenhos dos anos 1930.

### 3.2 Divergência Geométrica: Raio de 70 px vs 80 px
* **Comprovação em `sharedassets8.assets`**:
  * GameObject `Player_Parry_Effect` (PathID 5422) possui `CircleCollider2D` (PathID 7012) com `m_Radius: 70.0`.
  * Em `LevelPlayerParryEffect.cs`, o código executa:
    ```csharp
    if (player.stats.Loadout.charm == Charm.charm_chalice) {
        GetComponent<CircleCollider2D>().offset = new Vector2(29.5f, 10f);
        GetComponent<CircleCollider2D>().radius = 80f;
    }
    ```
  * Fica comprovado documental e empiricamente que Cuphead normal nunca possuiu raio de 80 px.

### 3.3 Divergência de Regra: Heart Ring e Super Meter
* **Comprovação em `PlayerStatsManager.cs`**:
  ```csharp
  public void OnParry(float multiplier = 1f, bool countParryTowardsScore = true) {
      if ((Loadout.charm == Charm.charm_healer || ...) && !Level.IsChessBoss) {
          if (HealerHPReceived < 3) {
              HealerCharm(); // Concede cura gradual nos parries 1, 3 e 6
          } else {
              SuperChangedFromParry(multiplier); // Só concede Super após o 3º HP
          }
      } else {
          SuperChangedFromParry(multiplier);
      }
  }
  ```
  Isso equilibra o Charm no jogo original: o jogador escolhe entre ganhar HP ou construir Super Meter rapidamente.
