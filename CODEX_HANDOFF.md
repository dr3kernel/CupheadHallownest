# CODEX_HANDOFF.md — TRANSFERÊNCIA TÉCNICA E HISTÓRICO DE AUDITORIA

## 1. VISÃO GERAL DO PROJETO

**CupheadHallownest** é uma modificação de engenharia reversa de alta fidelidade para *Hollow Knight* (Unity 2020.2 / BepInEx 5 / Harmony 2), substituindo o Cavaleiro pelo **Xicrinho (Cuphead v1.3.4 + DLC The Delicious Last Course)**.

O projeto transpõe com precisão cirúrgica a jogabilidade balística clássica de Cuphead:
- Sistema de mira ortogonal e diagonal em 8 direções (D-Pad / Analógico).
- 9 armas originais com cadência, dispersão, balística e tiros EX autênticos (Peashooter, Spread, Chaser, Lobber, Roundabout, Charge, Crackshot, Converge, TwistUp).
- 3 Super Arts autênticas (Super I: Energy Beam, Super II: Invincibility, Super III: Giant Ghost).
- Sistema de Charms ativos (Smoke Bomb, Coffee, Heart, P. Sugar, Twin Heart, Whetstone, Astral Cookie).
- Mecânica de Parry contra elementos rosa (projéteis, perigos e gatilhos).
- Banco audiovisual completo extraído diretamente dos AssetBundles originais de Cuphead.

---

## 2. AUDITORIA FORENSE DA GRAVAÇÃO DE GAMEPLAY (OPERAÇÃO ATHENA)

### 2.1 Evidência em Vídeo
- **Arquivo Auditado:** `Hollow Knight 2026-11-25 13-57-16.mp4` (269 MB, gravado na v1.4 pré-Athena).
- **Cenário:** King's Pass (`Tutorial_01`).

### 2.2 Diagnóstico das Falhas e Causa Raiz

#### Defeito 1: Efeitos de Combate Gigantescos Cobrindo a Tela
- **Timestamps:** 00:40–00:58, 01:12, 01:36–01:40, 03:04–03:12, 03:44.
- **Análise Forense:** A extração e medição de contornos no frame 45s revelou um bounding box de **1698 x 948 pixels** com mais de 800.000 pixels acesos, bloqueando totalmente a visão do cenário.
- **Causa Raiz:** O atlas do Cuphead serializa sprites com **`PixelsToUnits (PPU) = 1.0`**, significando que cada pixel equivale a 1 unidade mundial do Unity. `VisualFX.Spawn` aplicava `transform.localScale = Vector3.one * scale`, onde `scale = 0.45f`.
  $$\text{Largura Mundial} = 300\text{ px} \times 1.0 \times 0.45 = \mathbf{135\text{ unidades mundiais}}$$
  Como a câmera de Hollow Knight exibe aproximadamente 28 unidades mundiais de largura, um único clarão ocupava quase 5 vezes a largura da tela inteira!
- **Solução Implementada:** Normalização baseada nas dimensões máximas do sprite (`maxBound`):
  $$\text{artScale} = \frac{\text{TargetWorldSize}}{\max(0.01, \max(\text{bounds.size.x}, \text{bounds.size.y}))}$$
  Definindo `MuzzleFlashWorldSize = 0.42f` (~28% da altura de Cuphead) e `ImpactSparkWorldSize = 0.48f`.
- **Validação:** Em medição pós-correção no King's Pass, o efeito de muzzle flash passou para **28 x 17 pixels** no viewport (0.42 unidades mundiais), eliminando 100% da poluição visual.

#### Defeito 2: Falha na Quebra de Barricadas e Portas de Madeira (F8 Fallback)
- **Timestamps:** 02:56 e 03:28 (o usuário precisou pressionar F8 e voltar ao Cavaleiro para quebrar a porta do King's Pass).
- **Análise Forense:** A descompilação de `BreakableObject.cs` (linha 159) e `VinePlatformCut.cs` (linha 41) de Hollow Knight revelou:
  ```csharp
  if (collision.tag == "Nail Attack") {
      float val = PlayMakerFSM.FindFsmOnGameObject(collision.gameObject, "damages_enemy")
                  .FsmVariables.FindFsmFloat("direction").Value;
      ...
  }
  ```
  O projétil de Cuphead utilizava a tag `"Nail Attack"`, mas **não possuía** a máquina de estados `damages_enemy`. O método retornava `null`, provocando uma `NullReferenceException` não tratada a cada impacto físico. A física do objeto quebrava e a porta permanecia intacta.
- **Solução Implementada:** 
  1. No `BulletPool.CreateNewBullet()`, foi acoplado o componente `PlayMakerFSM` nomeado `"damages_enemy"` com todas as variáveis obrigatórias (`direction`, `attackType`, `damageDealt`, `magnitudeMult`, `Ignore Invuln`).
  2. Implementação do `InteractionBridge.cs`, garantindo tradução idônea de dano para contratos `IHitResponder`, alavancas, geo rocks e barreiras nativas.
- **Validação:** A porta e estacas de King's Pass quebraram instantaneamente ao disparo com Peashooter, e o log registrou **ZERO NullReferenceExceptions**.

---

## 3. VERIFICAÇÃO CRIPTOGRÁFICA E HASHES DE ARQUIVOS

| Binário | Branch / Versão | Algoritmo | Hash SHA-256 |
|---|---|---|---|
| `CupheadHallownest.dll` | `main` (Baseline v1.4) | SHA-256 | `94DF6FF23385F47EC66B72D326AEFDF863B5B821A85BE0565F2F9C7D471ECF62` |
| `CupheadHallownest.dll` | `fix/visual-fidelity` (Athena) | SHA-256 | `3C7382A9B598DE4C7C54AD91581130557347CC6D77DD59B1C836BC6CD1BD802B` |

---

## 4. ESTRUTURA DE BRANCHES NO GIT

- **`main` (Tag: `v1.4-genesis-baseline`):**
  Contém a linha de base funcional v1.4 anterior à auditoria de vídeo da Athena.
- **`fix/visual-fidelity`:**
  Contém as correções críticas de escala de combate (`ScaleSystem`, `VisualFXPool`), o despachante universal `InteractionBridge.cs`, e os testes automatizados de validação de King's Pass.
  *Nota: As branches devem ser mantidas separadas para auditoria independente antes de qualquer merge oficial.*
