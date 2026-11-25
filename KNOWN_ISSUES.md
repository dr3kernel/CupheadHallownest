# KNOWN_ISSUES.md — REGISTRO DE COMPORTAMENTOS CONHECIDOS E OBSERVAÇÃO

## 1. ITENS AUDITADOS E RESOLVIDOS NA OPERAÇÃO ATHENA

| ID | Subsistema | Sintoma Anterior | Causa Raiz | Status |
|---|---|---|---|---|
| **ATH-01** | `VisualFXPool` / `CupheadBullet` | Efeitos de disparo cobrindo quase toda a tela (00:40–00:58, 01:12). | `PPU = 1.0` no SpriteAtlas multiplicada por escala direta resultava em $135\text{ unidades mundiais}$. | **RESOLVIDO.** Normalização por `maxBound` para $0.42\text{ un}$ (muzzle) e $0.48\text{ un}$ (impacto). |
| **ATH-02** | `InteractionBridge` / `BulletPool` | Portas e barricadas de madeira não quebravam no King's Pass (02:56, 03:28). | Ausência da FSM `damages_enemy` no projétil com tag `"Nail Attack"` disparava `NullReferenceException` em `BreakableObject`. | **RESOLVIDO.** FSM acoplada na inicialização do pool e despachante centralizado. |
| **ATH-03** | `InteractionBridge` | Interações com mecanismos FSM (Alavancas, Toll Machines, Geo Rocks). | Tentativa de disparar eventos em nós sem contrato de dano. | **RESOLVIDO.** Roteamento seguro com `IHitResponder`, `HitTaker.Hit()` e envio de eventos `HIT` / `TAKE DAMAGE`. |

---

## 2. ITENS SOB OBSERVAÇÃO E PONTOS DE ATENÇÃO

| ID | Componente | Descrição / Comportamento Atual | Recomendação para Marcos Futuros |
|---|---|---|---|
| **OBS-01** | `HeroAnimationController` | Ao sentar em bancos (Bench resting), Cuphead permanece em animação idle em vez de sentar. | Manter como está por ora; no futuro mapear para sprite temático sentado caso seja desejado esteticamente. |
| **OBS-02** | `DreamNail` | Interações com o Ferrão dos Sonhos requerem corte corpo-a-corpo do Cavaleiro original. | Avaliar se um tiro especial (ex: tiro carregado ou EX) pode ativar diálogos de sonho sem comprometer a identidade balística. |
| **OBS-03** | `BossStagger` | Chefes com FSM de multi-fase e armadura (ex: False Knight). | Monitorar transições de atordoamento (stagger) para assegurar que dano do tipo `Spell` ou `Nail` acione a exposição da cabeça sem desvios. |

---

## 3. ESCOPO EXPLÍCITO NÃO SUPORTADO (FORA DO PROJETO)

1. **Multiplayer / Caneco (Mugman):** Não suportado por diretriz de projeto. A arquitetura física de Hollow Knight é estritamente single-player.
2. **Plataformas Móveis (Android / iOS):** Não suportado.
3. **Controle por Mira de Mouse:** O projeto adota a jogabilidade clássica de plataforma run-and-gun com mira 8-direcional no controle ou teclado.
