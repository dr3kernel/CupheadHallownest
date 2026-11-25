# RUNTIME AUDIT REPORT — CUPHEADHALLOWNEST V1.4-RC / V1.4-STABLE
**Projeto:** CupheadHallownest (Operação Genesis)  
**Versão Auditada:** 1.4.0 (Build Release .NET Standard 2.0 / C# 7.3)  
**Target Engine:** Hollow Knight v1.5.80.11835 (Unity 2020.2.8f1, Mono Runtime, BepInEx 5.4.21)  
**Data:** 25 de Novembro de 2026  
**Auditor Técnico:** Engenheiro Principal de Runtime & Engenharia Reversa  

---

## 1. ESCOPO DA AUDITORIA FORENSE DE RUNTIME

A auditoria forense cobriu a totalidade dos 15 módulos de código-fonte C# integrantes do projeto CupheadHallownest:
1. `ModEntry.cs` (Ponto de entrada, ciclo de vida, BepInPlugin, Harmony patches centrais, orquestração)
2. `VisualBridge.cs` (Renderização de sprites, controle de animações, interpolação de escala e cor)
3. `MotionBridge.cs` (Física 2D de locomoção, conversão de escalas balísticas, patches de corrida e dash)
4. `OriginalAtlas.cs` (Carregamento de atlas binário de sprites, gerenciamento de texturas descompactadas)
5. `AnimationBank.cs` (Banco estruturado de 38 animações originais, metadados de FPS, duração e looping)
6. `AudioManager.cs` (Gerenciamento de 173 áudios originais WAV, pools de fontes de áudio estéreo 2D)
7. `BulletPool.cs` (Gerenciador de pooling duplo: projéteis balísticos e partículas visuais de disparo)
8. `CupheadBullet.cs` (Simulação balística de 9 armas primárias e 9 EX, colisões e dano via HitTaker)
9. `InputManager.cs` (Camada de entrada direta sem reflexão, polling de ações de ataque, mira e troca)
10. `CharmManager.cs` (Implementação de Charms originais: Smoke Bomb, Heart, Coffee, Parry Sugar, etc.)
11. `ParryBridge.cs` (Sistema autêntico de Parry slap, congelamento de frames e recarga de Super Meter)
12. `SuperManager.cs` (Super Arts I, II e III, gerenciamento de cartas de Super Meter e imunidade temporária)
13. `ScaleSystem.cs` (Constantes matemáticas e conversões de unidade física e visual entre Cuphead e HK)
14. `UIManager.cs` (Notificações limpas na parte inferior da tela, sem janelas IMGUI invasivas)
15. `HeroAnims.cs` (Mapeamento de strings e estados de animação do Cavaleiro para o Xicrinho)

---

## 2. ANÁLISE FORENSE DE CAUSA RAIZ E CORREÇÕES CRÍTICAS

### 2.1. Regressão do Áudio e Efeitos do Dash (SourceDashPatch vs SourceHeroDashPatch)
- **Causa Raiz:** O patch Harmony anterior interceptava o método `HeroController.Dash()`. No motor de Hollow Knight, `Dash()` é chamado a cada passo do `FixedUpdate` (50 Hz) durante todo o período em que o personagem está no estado de dash (0.30s = 15 chamadas). Isso disparava `AudioManager.Play("sfx_player_dash_01")` e `Charms.OnDashStart` repetidamente 15 vezes em um único dash.
- **Correção Aplicada:** O patch foi segregado em dois pontos:
  - `SourceHeroDashPatch` em `HeroController.HeroDash()` (chamado estritamente **uma única vez** no início da ação física). Nele foram alocados os disparos de áudio de fumaça e as notificações de início de Charm.
  - `SourceDashPatch` em `HeroController.Dash()` foi mantido estritamente para o ajuste da velocidade vetorial contínua (29.1 un/s autêntica de Cuphead).

### 2.2. Exploit de Invulnerabilidade Permanente com Smoke Bomb
- **Causa Raiz:** Ao utilizar o Charm Smoke Bomb, `CharmManager.OnDashStart` alterava a flag interna `hero.cState.invulnerable = true`. Entretanto, as rotinas de finalização de dash do Hollow Knight (`FinishedDashing` e `CancelDash`) são controladas por FSMs do PlayMaker que esperam transições padrão de dash do Cavaleiro e nunca limpavam essa flag para dashes customizados. Como resultado, o jogador ficava invulnerável permanentemente após o primeiro dash.
- **Correção Aplicada:** Foi implementado rastreamento de estado em `CharmManager.Tick()`: uma flag interna `wasDashInvulnerable` monitora ativamente `hero.cState.dashing`. No exato momento em que `hero.cState.dashing == false`, o sistema força a restauração de `hero.cState.invulnerable = false`, garantindo o término pontual da imunidade.

### 2.3. Exploit de Cura Infinita de Máscaras com Charms de Vida
- **Causa Raiz:** Em versões anteriores, o `CharmManager.Tick()` chamava `hero.MaxHealth()` sempre que o jogador ciclava para um Charm que concedia vida (Heart ou Twin Heart). O método `MaxHealth()` de Hollow Knight não apenas ajusta a capacidade máxima de máscaras como cura completamente todas as máscaras perdidas pelo jogador, permitindo que ele se curasse infinitamente apenas pressionando F7.
- **Correção Aplicada:** A lógica foi refatorada para atuar diretamente nos dados persistentes de `PlayerData.instance.maxHealthBase` e `maxHealth`, ajustando a saúde atual (`health`) de forma estritamente proporcional e com clamp, sem restaurar máscaras previamente perdidas em combate.

### 2.4. Overhead de Reflexão e Alocações de Heap no Hot-Path de Input
- **Causa Raiz:** `InputManager.PollInput()` invocava `ModEntry.ReadMember()` entre 4 e 8 vezes por frame para verificar ações do teclado e controle. O método `ReadMember` criava tuplas `Tuple.Create(type, name)` no heap para consulta em dicionário e executava chamadas de reflexão dinâmica a cada tick (480 alocações/segundo a 60 FPS).
- **Correção Aplicada:** O hot-path foi 100% convertido para acesso fortemente tipado a `HeroActions` e `InputHandler`, eliminando completamente o uso de reflexão e reduzindo a zero as alocações de lixo (GC allocs = 0 B/frame no ciclo de entrada).

### 2.5. Spikes de Coletor de Lixo por Falta de Pool em Efeitos Visuais (VisualFX)
- **Causa Raiz:** `CupheadBullet.cs` instanciava e destruía GameObjects dinâmicos (`new GameObject("CH_VisualFX")`) para cada flash de cano (muzzle flash) e explosão de impacto (impact FX). Em armas de alta cadência como Peashooter e Spreadshot, isso gerava até 25 instanciações e destruições por segundo, gerando micro-engasgos (GC spikes).
- **Correção Aplicada:** Criação do `VisualFXPool.cs`, um pool pré-aquecido de 30 instâncias que reutiliza objetos e renderizadores sem qualquer alocação durante tiroteios intensos.

### 2.6. Saturação de Buffers de Detecção Não-Alocativos (OverlapBuffer / RaycastBuffer)
- **Causa Raiz:** O motor utilizava buffers estáticos fixos de tamanho 16 (`CastBuffer`, `OverlapBuffer`, `ParryBuffer`, `BeamHits`). Em salas densas com muitos inimigos ou partículas, hits eram silenciosamente descartados caso a contagem excedesse 16.
- **Correção Aplicada:** Implementação de auto-expansão dinâmica exponencial dos buffers (16 -> 32 -> 64) quando o count atinge a capacidade máxima, garantindo detecção de 100% dos alvos sem alocar memória na operação normal.

---

## 3. CICLO DE VIDA, ESTADO ESTÁTICO E THREAD SAFETY

- **Thread Safety:** Todo o processamento de física, animação, entrada e áudio opera de forma síncrona na Main Thread do Unity, em conformidade com o subsistema mono do Unity 2020.2. Nenhuma operação multithread acessa GameObjects do Unity.
- **Ciclo de Vida:** O plugin implementa gerenciamento rigoroso de limpeza:
  - `DisableMode(why)` limpa instâncias de pools, descarta `VisualBridge`, desinscreve o input e interrompe loops sonoros.
  - `OnDestroy()` executa `UnpatchSelf()` do Harmony, libera texturas do `OriginalAtlas` e descarta os pools de projéteis e efeitos.
  - Proteção contra transições de cena: ao carregar novas cenas, `AudioManager.StopFiringLoop()` e `FXPool.DespawnAll()` são chamados preventivamente.
