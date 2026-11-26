# AGENTS.md — GUIA OPERACIONAL PARA DESENVOLVEDORES, CODEX E AGENTES AUTÔNOMOS

Este documento define a governança técnica, contratos de arquitetura, restrições não-negociáveis e diretrizes operacionais para o projeto **CupheadHallownest — PROJECT ORIGIN**.

---

## 1. RESTRIÇÕES NÃO-NEGOCIÁVEIS (CONSTRAINTS)

1. **Escopo Estrito de Personagem:**
   - O projeto suporta EXCLUSIVAMENTE o **Xicrinho (Cuphead)** como personagem jogável em modo single-player local.
   - **NÃO misture mecânicas de outros personagens:** A física, salto, dash e parry de Cuphead não reutilizam propriedades, hitboxes deslocadas ou pulo duplo de Ms. Chalice nem assets de Mugman.
2. **Mira Direcional Pura (8-Way Aiming):**
   - A mira é controlada EXCLUSIVAMENTE pelo direcional (D-Pad / Teclas direcionais / Analógico).
   - **ZERO dependência de mouse:** A posição do cursor do mouse jamais deve influenciar a direção do disparo.
3. **Preservação Sagrada de Salvamentos e Rollback:**
   - NUNCA sobrescreva, modifique ou corrompa arquivos de salvamento reais do usuário (`user1.dat`, `user2.dat`, etc.).
   - Modificadores de HP transitórios (Charms Heart, Twin Heart, Heart Ring) são geridos em memória no `CharmManager` e isolados da rotina de save em banco de Hollow Knight.
   - Preserve integralmente as baselines históricas (`Athena X`, `Omega`, `Genesis`, `Absolute`, `CupheadHallownest_BACKUP_FUNCTIONAL`).
4. **Governança Git e Branches:**
   - Trabalhe EXCLUSIVAMENTE na branch `feat/project-origin`.
   - **NUNCA faça merge na branch `main`**.
   - Não comite credenciais, caminhos privados absolutos ou dumps binários brutos de descompilação.
5. **Segurança do Host:**
   - Mantenha o Norton 360 ativo e respeite todas as políticas de segurança. Não execute bypasses, injeções arbitrárias de memória ou desativação de proteção.
6. **Zero Alocação no Hot-Path:**
   - Proibido instanciar `new GameObject()`, `new Component()` ou alocar arrays na thread de física (`FixedUpdate`) ou renderização (`Update`).
   - Todo projétil e efeito visual deve usar **Object Pooling** (`BulletPool`, `VisualFXPool`).
   - Consultas de física devem utilizar `Physics2D.*NonAlloc` com buffers estáticos redimensionáveis.

---

## 2. MAPA DE DOCUMENTOS ESSENCIAIS PARA O CODEX

Antes de executar qualquer tarefa de implementação ou refatoração, o Codex e agentes autônomos DEVEM ler e seguir as especificações recuperadas da engenharia reversa:

| Documento | Finalidade e Conteúdo |
| :--- | :--- |
| **`ARCHITECTURE.md`** | Arquitetura modular de 11 componentes (`CupheadMotor`, `CupheadParryEngine`, `HollowKnightHostAdapter`, etc.) e diretrizes de autoridade única. |
| **`CUPHEAD_CHARACTER_SPEC.md`** | Especificação técnica completa de Cuphead 1.3.4 (cinemática, 9 armas, 9 EX, 3 Supers, 6 Charms, constantes). |
| **`PARRY_STATE_MACHINE.md`** | Máquina de estados detalhada do Parry (janela 0.20s, hit-stop 0.185s / 0.13875s, buffer 0.134s, impulso 1620 px/s = 29.45 un/s). |
| **`PARRY_ORIGINAL_PARAMETERS.json`** | Parâmetros exatos extraídos de `Assembly-CSharp.dll` com tokens de código e resolução analítica da gravidade. |
| **`HOLLOW_KNIGHT_CONTRACTS.md`** | Mapeamento de `HeroController`, 68 pontos de `rb2d.velocity`, `PlayMakerFSM`, `TakeDamage`, e contratos de campanha. |
| **`ASSET_REFERENCE_MAP.json`** | Catálogo dos asset bundles (`atlas_player`, `atlas_playerfx`, `atlas_weaponcharms_dlc`) e 173 arquivos WAV. |
| **`FIDELITY_TEST_MATRIX.md`** | Matriz comparativa entre Cuphead original e modificado cobrindo as 8 ações obrigatórias e 56 casos de teste. |
| **`REBUILD_INSTRUCTIONS.md`** | Guia reproduzível de compilação, testes, instalação no jogo e mecanismos de rollback. |
| **`REVERSE_ENGINEERING_MANIFEST.json`** | Inventário criptográfico (SHA-256) de executáveis, assemblies e bundles. |
| **`PROGRESS.json`** | Ledger de checkpoints concluídos e lacunas residuais atribuídas ao Codex. |

---

## 3. ARQUITETURA E SEPARAÇÃO DE DOMÍNIOS DE ESCALA

O subsistema `ScaleSystem.cs` desacopla estritamente esses domínios:

| Domínio | Constante / Propriedade | Valor Canônico | Descrição |
|---|---|---|---|
| **Escala Visual** | `ScaleSystem.BaseVisualScale` | `0.01168014f` | $1.50\text{ un} / 128.423\text{ px}$. Cuphead mede 1.50 un de altura no mundo, idêntico ao Cavaleiro (1.48 un). |
| **Escala Física** | `ScaleSystem.StandardMotionScale` | `1f / 55f` ($0.01818$) | Conversão física de Cuphead ($55\text{ px} = 1\text{ un}$ de Hollow Knight). Walk $= 490 \times (1/55) = 8.91\text{ un/s}$, Dash $= 1100 \times (1/55) = 20.0\text{ un/s}$. |
| **Escala de Colisor** | `ScaleSystem.HitboxScale` | `1.0f` | Raio dos colisores físicos de projéteis e trigger de parry ($1.60\text{ un}$). |
| **Escala de Efeitos** | `MuzzleFlashWorldSize` / `ImpactSparkWorldSize` | $0.42\text{ un}$ / $0.48\text{ un}$ | Efeitos visuais renderizados em proporção autêntica relativa ao personagem. |

### Regra de Ouro do VisualFX (PPU = 1.0)
No atlas de Cuphead, os sprites possuem `PixelsToUnits (PPU) = 1.0`. Logo, `bounds.size` expressa o tamanho em pixels.
**Sempre normalize:**
$$\text{artScale} = \frac{\text{targetWorldSize}}{\max(0.01, \max(\text{bounds.size.x}, \text{bounds.size.y}))}$$

---

## 4. CONTRATOS DO SISTEMA DE COMBATE E PROGRESSÃO (`InteractionBridge`)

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

## 5. FLUXO DE COMPILAÇÃO E VALIDAÇÃO PARA O CODEX

```powershell
# 1. Executar os 56 testes automatizados de fidelidade
dotnet run --project "tests/AthenaRules.csproj" --framework net9.0

# 2. Compilar a DLL de produção
powershell -ExecutionPolicy Bypass -File "scripts/Build.ps1"

# 3. Instalar no jogo de testes
powershell -ExecutionPolicy Bypass -File "scripts/Install.ps1" -GameRoot "C:\Users\andre\Games\CupheadHallownest-Test"

# 4. Validar o hash criptográfico
Get-FileHash -Path "C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll" -Algorithm SHA256
```
