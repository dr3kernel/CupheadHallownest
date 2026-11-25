# AGENTS.md — GUIA OPERACIONAL PARA DESENVOLVEDORES E AGENTES AUTÔNOMOS

Este documento define a governança técnica, contratos de arquitetura, restrições não-negociáveis e diretrizes de desenvolvimento para o projeto **CupheadHallownest**.

---

## 1. RESTRIÇÕES NÃO-NEGOCIÁVEIS (CONSTRAINTS)

1. **Escopo Estrito de Personagem:**
   - O projeto suporta EXCLUSIVAMENTE o **Xicrinho (Cuphead)** como personagem jogável em modo single-player local.
   - **NÃO implemente:** Multiplayer, Caneco (Mugman), Senhorita Cálice (Ms. Chalice), Android, iOS ou crossplay.
2. **Mira Direcional Pura (8-Way Aiming):**
   - A mira é controlada EXCLUSIVAMENTE pelo direcional (D-Pad / Teclas direcionais / Analógico).
   - **ZERO dependência de mouse:** A posição do cursor do mouse jamais deve influenciar a direção do disparo.
3. **Preservação Sagrada de Salvamentos:**
   - NUNCA sobrescreva, modifique ou corrompa arquivos de salvamento reais do usuário (`user1.dat`, `user2.dat`, etc.).
   - Testes com Hollow Knight usam o slot 3 de uma sessão nova do Windows Sandbox. O Windows descarta o perfil ao fechar o Sandbox. Testes do verificador de logs usam dados locais de teste e independem do jogo.
4. **Interface Unobstrusiva (HUD):**
   - HUD posicionado estritamente no canto inferior esquerdo (Cartas EX e HP). Zero poluição no centro da tela.
5. **Zero Alocação no Hot-Path:**
   - Proibido instanciar `new GameObject()`, `new Component()` ou alocar arrays na thread de física (`FixedUpdate`) ou renderização (`Update`).
   - Todo projétil e efeito visual deve usar **Object Pooling** (`BulletPool`, `VisualFXPool`).
   - Consultas de física devem utilizar `Physics2D.*NonAlloc` com buffers estáticos redimensionáveis por saturação (16 -> 32 -> 64).

---

## 2. ARQUITETURA E SEPARAÇÃO DE DOMÍNIOS DE ESCALA

Um dos erros mais graves do histórico do projeto foi a contaminação cruzada entre diferentes sistemas de escala. O subsistema `ScaleSystem.cs` desacopla estritamente esses domínios:

| Domínio | Constante / Propriedade | Valor Canônico | Descrição |
|---|---|---|---|
| **Escala Visual** | `ScaleSystem.BaseVisualScale` | `0.01168014f` | $1.50\text{ un} / 128.423\text{ px}$. Cuphead mede 1.50 un de altura no mundo, idêntico ao Cavaleiro (1.48 un). |
| **Escala Física** | `ScaleSystem.StandardMotionScale` | `1f / 55f` ($0.01818$) | Conversão física de Cuphead ($55\text{ px} = 1\text{ un}$ de Hollow Knight). Walk $= 490 \times (1/55) = 8.91\text{ un/s}$, Dash $= 1100 \times (1/55) = 20.0\text{ un/s}$. |
| **Escala de Colisor** | `ScaleSystem.HitboxScale` | `1.0f` | Raio dos colisores físicos de projéteis e trigger de parry. |
| **Escala de Efeitos** | `MuzzleFlashWorldSize` / `ImpactSparkWorldSize` | $0.42\text{ un}$ / $0.48\text{ un}$ | Efeitos visuais renderizados em proporção autêntica relativa ao personagem. |

### Regra de Ouro do VisualFX (PPU = 1.0)
No atlas de Cuphead, os sprites possuem `PixelsToUnits (PPU) = 1.0`. Logo, `bounds.size` expressa o tamanho em pixels (ex: 200 a 300 unidades).
**NUNCA aplique escala direta:** `transform.localScale = Vector3.one * scale` resultará em explosões de 135 unidades (a tela do jogo tem apenas 28 unidades de largura!).
**Sempre normalize:**
$$\text{artScale} = \frac{\text{targetWorldSize}}{\max(0.01, \max(\text{bounds.size.x}, \text{bounds.size.y}))}$$

---

## 3. CONTRATOS DO SISTEMA DE COMBATE E PROGRESSÃO (`InteractionBridge`)

Para que Cuphead progrida 100% no jogo sem necessitar retornar ao Cavaleiro:
1. **Contrato de Breakables (`damages_enemy` PlayMakerFSM):**
   - Qualquer GameObject com tag `"Nail Attack"` no Hollow Knight dispara callbacks em `BreakableObject`, `BreakablePoleSimple` e `VinePlatformCut`.
   - Esses scripts buscam estritamente: `PlayMakerFSM.FindFsmOnGameObject(col, "damages_enemy")`.
   - Se o FSM não existir, Unity lança `NullReferenceException` e o objeto **nunca quebra**.
   - **Obrigatório:** Todos os projéteis instanciados no `BulletPool` carregam o componente `PlayMakerFSM` nomeado `"damages_enemy"` com as variáveis de evento (`direction`, `attackType`, `damageDealt`, `magnitudeMult`, `Ignore Invuln`).
2. **Contrato IHitResponder:**
   - Todo impacto em inimigos ou objetos interativos deve rotear por `InteractionBridge.HitTarget()`.
   - Projéteis normais aplicam `AttackTypes.Nail`. Projéteis EX e Super Arts aplicam `AttackTypes.Spell`.
   - O `Source` do `HitInstance` deve ser referenciado como o `owner.gameObject` (o herói), garantindo cálculo correto de knockback, geo drops e alma.

---

## 4. FLUXO DE COMPILAÇÃO E TESTE

```powershell
# 1. Compilação Release
dotnet build src/CupheadHallownest.csproj -c Release -p:GameRoot="<Caminho_Para_Hollow_Knight>"

# 2. Deploy seguro
Copy-Item src/bin/Release/netstandard2.0/CupheadHallownest.dll bin/CupheadHallownest.dll -Force
Copy-Item bin/CupheadHallownest.dll "<GameRoot>/BepInEx/plugins/CupheadHallownest/CupheadHallownest.dll" -Force

# 3. Verificação Criptográfica
Get-FileHash bin/CupheadHallownest.dll -Algorithm SHA256

# 4. Execução de Auditoria Automatizada em Tempo Real
# Compile a DLL de verificação separadamente e siga ATHENA_III_REGRESSION.md.
python scripts/run_athena_verification.py launch --help
```
