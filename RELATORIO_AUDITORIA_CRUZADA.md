# RELATÓRIO DE AUDITORIA CRUZADA DAS QUATRO FONTES
## Projeto Origin — True Character Port (Cuphead in Hallownest)

### 1. Fontes Auditadas e Procedência
1. **Fonte A — Cuphead Original Local:**
   - Instalação: `Cuphead (v1.3.4.Incl.ALL.DLC)`
   - Assembly C#: `Assembly-CSharp.dll` (5.606.912 bytes, Unity 2017.4.9f1)
   - AssetBundles: `StreamingAssets/AssetBundles` (420 bundles)
   - Descompilação: `Mono.Cecil 0.11.6` & `ICSharpCode.Decompiler 11.2`.
2. **Fonte B — CupheadHallownest (Repositório Local):**
   - Branch base: `feat/origin-gold-master` (commit `c6d3d0f`)
   - Plataforma de destino: `Hollow Knight 1.5.x` (Unity 2020.2.2f1, BepInEx 5.4.x, HarmonyX).
3. **Fonte C — Hollowcup (melty.gg/m/hollowcup by Alex Bunke):**
   - Especificação pública: Conversão direta substituindo o Cavaleiro por Cuphead.
   - Extração dinâmica local de assets proprietários para `%LOCALAPPDATA%\Hollowcup\cache` mantendo saves originais isolados.
   - Limitação conhecida: Foco exclusivo no Peashooter e movimentos básicos, sem todas as 9 armas ou DLC completa.
4. **Fonte D — Referência Audiovisual YouTube (`jtrWF2S-BqM` t=222s):**
   - Gameplay registrado: Combate ativo de Cuphead em Forgotten Crossroads e Greenpath.
   - Observações visuais: Transição contínua de corrida para tiro diagonal (24 FPS), feedback sonoro idêntico ao original, slap parry rosa com estalo de hit-stop, HUD vintage com cartas animadas no rodapé.

---

### 2. Análise Comparativa por Subsistema

#### 2.1 Subsistema de Física e Locomoção
- **Cuphead Original (Fonte A):** `LevelPlayerMotor` opera com `moveSpeed = 490 px/s`, `dashSpeed = 1100 px/s` (duração 0.30s com decaimento senoidal em 0.21s), `jumpPower = -0.755` (velocidade vertical inicial 1223.1 px/s, sustentação 0.16s).
- **CupheadHallownest (Fonte B):** `CupheadMotor.cs` reproduz essas fórmulas exatas via conversão espacial de escala $1/55$ (`SpatialScale = 0.01818182`), gerando corrida a `8.91 un/s` e dash a `20.0 un/s`.
- **Hollowcup (Fonte C):** Aplica constantes fixas no motor do Cavaleiro com aceleração suavizada.
- **Referência Visual (Fonte D):** O salto atinge a mesma curvatura e arco característicos do desenho animado de 1930.
- **Classificação:** `EQUIVALÊNCIA COMPROVADA`.

#### 2.2 Subsistema de Dash e Progressão
- **Cuphead Original (Fonte A):** O dash está disponível desde o início do jogo (tutorial e fase 1) sem pré-requisito de item.
- **CupheadHallownest (Fonte B - Baseline):** Dependia do método nativo `HeroDash()`, que em um save novo de Hollow Knight é bloqueado por `playerData.canDash == false` (Mothwing Cloak).
- **Hollowcup (Fonte C):** Libera o Dash desde o início contornando a checagem nativa.
- **Classificação no Baseline:** `DIVERGÊNCIA` $\rightarrow$ **Resolvida na Branch `feat/origin-true-character-port` via patch em `HeroController.CanDash`** (Permite dash de Cuphead desde o início preservando integridade de saves).

#### 2.3 Sistema de Combate e Armas
- **Cuphead Original (Fonte A):** 9 armas completas (Peashooter, Spread, Chaser, Lobber, Charge, Roundabout, Crackshot, Converge, Twist-Up), cada qual com projétil normal e ataque EX único consumindo 1 carta.
- **CupheadHallownest (Fonte B):** Todas as 9 armas modeladas em `CupheadWeaponSystem.cs`, `CupheadBullet.cs` e `BallisticRules.cs`. Sons autênticos e cadências idênticas extraídas de `WeaponProperties`.
- **Hollowcup (Fonte C):** Implementa predominantemente o Peashooter tradicional.
- **Classificação:** `ORIGINAL RECUPERADO`.

#### 2.4 Sistema de Parry (Slap rosa, Hit-Stop e Recarga)
- **Cuphead Original (Fonte A):** `AbstractParryEffect` gera pausa de 0.185s (`PAUSE_TIME`), raio de 80 px, rearme de mobilidade aérea, recarga de 1 carta (10 un) e permite parries em sequência.
- **CupheadHallownest (Fonte B):** `ParryBridge.cs` e `ParryRules.cs` implementam congelamento via escala temporal/corrotina (0.185s), buffer de comandos (0.134s), raio esférico de 1.6 un HK e incremento de 1 carta.
- **Referência Visual (Fonte D):** O congelamento de tela é perceptível a cada contato em alvos rosa, seguido do impulso vertical para cima.
- **Classificação:** `EQUIVALÊNCIA COMPROVADA`.

#### 2.5 Interface do Jogador (HUD, Cartas e HP)
- **Cuphead Original (Fonte A):** 5 cartas que deslizam de baixo para cima (`Y_DIFF = -30px`) à medida que enchem; ao completarem 100%, entram em animação contínua de rotação/spin. O mostrador de HP no canto inferior esquerdo aumenta de escala (2.0x -> 1.0x) ao sofrer dano ou recuperar vida.
- **CupheadHallownest (Fonte B - Baseline):** Desenhava 5 retângulos monocromáticos amarelos genéricos via `GUI.DrawTexture` no centro inferior da tela.
- **Classificação no Baseline:** `DIVERGÊNCIA` $\rightarrow$ **Resolvida na Branch `feat/origin-true-character-port` com eliminação dos retângulos genéricos e substituição pelo HUD autêntico de Cuphead (cartas animadas com spin 3D, cartas em leque e contador de HP com scale bounce dinâmico)**.

#### 2.6 Exclusividade do Personagem (Sem Alternância)
- **Cuphead Original (Fonte A):** Cuphead é o personagem principal autônomo.
- **CupheadHallownest (Fonte B - Baseline):** Continha alternância via tecla `F8` permitindo desligar Cuphead e retornar ao Cavaleiro.
- **Classificação no Baseline:** `DIVERGÊNCIA` $\rightarrow$ **Resolvida na Branch `feat/origin-true-character-port` com remoção da tecla de alternância; Cuphead é o único personagem jogável permanente**.

---

### 3. Matriz Sintética das Quatro Fontes

| Componente | Fonte A (Original) | Fonte B (Atual) | Fonte C (Hollowcup) | Fonte D (Audiovisual) | Classificação Final |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Corrida e Aceleração** | 490 px/s contínuo | 8.91 un/s ($1/55$) | Equivalente | Fluido a 24 FPS | `EQUIVALÊNCIA COMPROVADA` |
| **Salto e Gravidade** | -0.755 (1223 px/s) | Hook em HeroJump | Salto HK adaptado | Arco de 1930 | `EQUIVALÊNCIA COMPROVADA` |
| **Dash Inicial** | Disponível no início | Requer Mothwing | Disponível no início | Visível sem capa | `ADAPTAÇÃO NECESSÁRIA` |
| **9 Armas Originais** | 9 armas + EX | 9 armas + EX | Apenas Peashooter | Peashooter ativo | `ORIGINAL RECUPERADO` |
| **Parry Hit-Stop** | 0.185s | 0.185s | Pausa curta | Perceptível | `EQUIVALÊNCIA COMPROVADA` |
| **HUD de Cartas** | Cartas animadas/spin | Retângulos amarelos | HUD estilizado | Cartas visíveis | `DIVERGÊNCIA IDENTIFICADA` |
| **Exclusividade** | Personagem único | Alternância por F8 | Personagem único | Cuphead exclusivo | `DIVERGÊNCIA IDENTIFICADA` |
