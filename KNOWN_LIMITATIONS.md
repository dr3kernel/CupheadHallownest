# KNOWN LIMITATIONS & ENGINE CONSTRAINTS — CUPHEADHALLOWNEST 1.0.0 (WINDOWS SINGLE-PLAYER EDITION)

## 1. RESTRIÇÕES DO MOTOR HOLLOW KNIGHT (UNITY 2020.2 / MONO)

1. **Arquitetura Mono Single-Threaded do Unity:**
   Todas as manipulações de GameObjects, transformações físicas, colisões `Physics2D` e reprodução de áudio `AudioSource` devem obrigatoriamente ser executadas na thread principal do Unity (`Main Thread`). Nenhuma rotina de combate do mod pode ser paralelizada em threads secundárias nativas do C# sem gerar exceções fatais do Unity (`UnityException: get_transform can only be called from the main thread`).

2. **Supressão do MeshRenderer vs Lógica de FSM:**
   O Cavaleiro de Hollow Knight é rigidamente controlado por máquinas de estado PlayMaker acopladas a dezenas de componentes filhos. O mod suprime o modelo visual original alterando `forceRenderingOff = true` no `MeshRenderer` do Cavaleiro, em vez de destruir ou desativar o GameObject do Cavaleiro. Desativar o GameObject raiz quebraria o rastreamento de câmeras (`GameCameras`), gatilhos de transição de cenário e salvamento do jogo.

3. **Interações Especiais de Cutscenes e Vídeos Pré-Renderizados:**
   As cutscenes cinematográficas pré-renderizadas de Hollow Knight (como a introdução em formato de vídeo .mp4) são executadas diretamente pelo subsistema de decodificação de vídeo do Unity. O mod ignora ou substitui as sequências de cena interativas (`OpeningSequence`), mas arquivos de vídeo estáticos pré-renderizados exibem o Cavaleiro desenhado à mão original de Team Cherry.

4. **Compatibilidade com Outros Mods de Substituição Visual:**
   Como o CupheadHallownest assume a renderização completa do protagonista através do `VisualBridge`, ele é incompatível com mods que alteram a textura do Cavaleiro via substituição simples de atlas do Hollow Knight (como Custom Knight). CupheadHallownest deve operar como o único controlador visual do herói.

## 2. LIMITAÇÃO DE RECONHECIMENTO SIMULTÂNEO DE TECLADO (KEY ROLLOVER)

1. **Bloqueio Físico em Teclados 2KRO/3KRO (`Shift + ↑ + ← + X` e `↑ + ← + X`):**
   Auditoria direta na camada Win32 (`user32.dll!GetAsyncKeyState`) confirmou que determinados teclados bloqueiam fisicamente o acorde simultâneo de `↑ + ← + X` (com ou sem `Shift`/`LeftControl`), deixando de enviar a tecla `←` ao sistema operacional enquanto `↑ + → + X` é entregue normalmente.
2. **Solução Homologada sem Alterar Setas ou Física:**
   - **`Controls.EnableNumPadUpLeft = true`:** habilita **`NumPad7 + X`** (com NumLock ligado) para mirar na diagonal superior-esquerda apenas enquanto a tecla estiver fisicamente pressionada. Homologado em gameplay real.
   - **`Controls.ShootAltKey`:** permite configurar uma tecla alternativa de disparo (ex.: `J`, padrão `None`) fora da linha de matriz de `X`, preservando `X` e todas as setas.
   - **`Controls.AimLockToggle`:** modo opcional de trava de mira por alternância (toque único em `LeftControl`/`Shift`, padrão `false`), com limpeza automática em perda de foco, menus, pausa e transições de cena.

## 3. RECURSOS AUDIOVISUAIS LOCAIS

1. **Ausência de `sfx_player_health_up` nos Ativos Locais Extraídos:**
   O clipe autêntico `sfx_player_health_up` não está presente no conjunto local de WAVs extraídos; o mod registra um aviso explícito (`CH_PARRY_AUDIO sfx_player_health_up`) sem sintetizar ou substituir artificialmente o áudio.
2. **Nenhum Ativo Proprietário Distribuído:**
   Este repositório não distribui binários originais, sprites, clipes de áudio, saves ou dados pessoais. O usuário deve apontar `asset-root.txt` para ativos extraídos localmente de sua própria cópia licenciada.
