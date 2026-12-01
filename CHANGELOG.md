# CHANGELOG — CupheadHallownest

## [1.0.0] — 2026-12-01 (Windows Single-player Edition)

### Consolidação Definitiva 1.0.0
- **Versão 1.0.0 Windows Single-player Edition:** consolidação final com todas as mecânicas, 9 armas, 9 EX, 3 Super Arts, amuletos (incluindo Whetstone e Heart Ring), HUD integrado ao Hollow Knight e persistência de saves homologados.
- **Contratos IL e Preflight Seguros:** validação rigorosa de padrão único em `LookForQueueInput`, preflight de membros privados no Parry e validação de equivalência de destino efetivo em `ProjectileHitPresentation.cs` (resolvendo `CH_HIT_PRESENTATION_CONTRACT_UNMATCHED` preservando dano, SOUL, Geo e destruição).
- **Câmera em Quedas e Entradas Verticais:** correção de enquadramento em `Tutorial_01` (King's Pass) e `Crossroads_01` respeitando o limite superior nativo (`yLockMax`/`yLimit`) sem alterar arenas ou transições.
- **Telemetria `BOUNCE_APEX`:** acompanhamento real do próximo passo físico pós-`CompleteBounce()`, separando `verticalProfile=Hybrid` de `geometryProfile=OriginWithProgression`.
- **Resolução Definitiva de Rollover de Teclado (B03):** suporte a `LeftControl` como trava de mira com fallback `Shift`, `AimLockToggle` configurável, `ShootAltKey` configurável e `EnableNumPadUpLeft` (**`NumPad7 + X`** homologado em gameplay físico para diagonal superior-esquerda), preservando integralmente setas direcionais, `X` e física.
- **Estabilidade de Memória e Diagnósticos:** liberação explícita de texturas em `OriginalAtlas.Dispose()`, correção do ícone `"healer"` do Heart Ring no painel de equipamentos e diagnósticos verbosos desativados por padrão (`EnableDiagnostics = false`, `TraceManualCombat = false`, `TraceOriginFrames = false`), com ativação opcional.

## [1.4.1] — 2026-11-25

- Isolamento da verificação Athena em Windows Sandbox, com evidência de progresso e validação de logs.
- Roteamento de impactos por contratos nativos e deduplicação por entidade, com tratamento explícito de terreno.
- Cancelamento das Super Arts no ciclo de vida do herói e do plugin, com restauração de áudio e estado visual.
- Escala de efeitos calculada sobre a sequência inteira e versão compartilhada pelo projeto e pelo BepInEx.

## [1.3.1] — 2026-11-24

### 🎬 Integração Total da Sequência de Abertura e Queda Inicial
- **Substituição Visual desde o Frame Zero:** Eliminada completamente a aparição do Cavaleiro na queda inicial do Pico do Rei (`Tutorial_01`).
- **Engenharia de Renderização Robusta (`forceRenderingOff`):** O `MeshRenderer` do Cavaleiro agora utiliza `forceRenderingOff = true` contínuo e Harmony patch em `HeroController.EnableRenderer`, impedindo que chamadas internas da engine Unity restaurem a malha do Cavaleiro durante transições ou cutscenes.
- **Acoplamento Antecipado de Spawn:** Removidas as travas de `acceptingInput` e `controlReqlinquished` na inicialização, vinculando o Xicrinho instantaneamente no `HeroController.Start` e `HeroController.SceneInit`.
- **Animações Originais de Queda e Aterrissagem:**
  - `jump_descend` (8 quadros, 24 FPS) executada durante toda a queda livre pelo portão `top1`.
  - `hard_land` (`cuphead_intro_a`, 28 quadros, 24 FPS) reproduzida integralmente no primeiro impacto com o solo, executando a clássica animação do Xicrinho ajeitando os calções e batendo palmas antes de entrar em repouso.
- **Preservação Ambiental:** Iluminação da lanterna (`HeroLight`), partículas de impacto com o solo, trajetória física de queda (`SPEED_TO_ENTER_SCENE_DOWN`), câmera orbital e eventos de progressão preservados integralmente sem qualquer distorção.
- **Auditoria de Estados Cinematográficos:** Cobertura estendida para descanso em bancos (`duck_idle`), morte com fantasma autêntico (`player_death_ghost`), recuperação de dano e aquisição de habilidades.

## [1.3.0] — 2026-11-24

### 🚀 Destaques Principais
- **Remoção Total e Irreversível do Mouse:** Eliminadas todas as rotinas analógicas `ScreenToWorldPoint`, cliques esquerdo/direito e roda de rolagem. A mira agora é 100% autêntica de Cuphead em 8 direções estritas (Setas / WASD / D-Pad).
- **Postura Travar Mira (Lock Aim):** Implementada via `Left Shift` / `Left Ctrl` / `Gatilho LT`. Ao segurar, imobiliza o personagem permitindo atirar livremente nas 8 direções (inclusive diagonais para baixo no chão).
- **HUD Limpo e Transparente:** Substituída a caixa retangular cinza fixa do IMGUI (`GUI.Box`) por um sistema de notificação discreto e elegante com fade-out gradual no rodapé, preservando 100% a imersão visual nativa do Hollow Knight.
- **Fidelidade Balística das 9 Armas:** Reconstrução integral de todas as trajetórias, velocidades, cadências e hitboxes baseadas no código descompilado de Cuphead v1.3.4 (Peashooter, Spread, Chaser, Roundabout, Lobber, Charge, Crackshot, Converge, Twist-Up).
- **9 Ataques EX Autênticos:** Cada arma possui seu comportamento EX genuíno com consumo exato de 1 carta (20% de super meter).
- **3 Super Arts Originais:** Super I (Energy Beam com 12 ticks de dano contínuo), Super II (Invencibilidade Dourada temporária) e Super III (Giant Ghost omnidirecional).
- **Engenharia de Áudio Reversa Completa:**
  - Looping contínuo para Peashooter, Spread, Chaser e TwistUp.
  - Variações orgânicas round-robin (`_001` - `_011`) com modulação de tom (0.95 - 1.05) para disparos discretos.
  - Sistema de 3 tempos sonoros para o Charge (início, chime de carga completa e detonação).
  - Áudios autênticos de impacto e morte de projétil vinculados ao ciclo de vida de cada bala.
- **Muzzle Flashes e Efeitos de Impacto:** Implementados os 9 sparks originais de boca de cano e as 18 animações de impacto registradas no atlas `atlas_playerfx`.
- **Física e Escala Perfeita:** Mantida a escala de vértices de $0.01168014$ com 1.50 unidades de altura no repouso, ancoragem exata aos pés no colisor, e velocidades autênticas (490 px/s de corrida e 1100 px/s de dash).
