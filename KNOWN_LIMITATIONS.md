# KNOWN LIMITATIONS & ENGINE CONSTRAINTS — CUPHEADHALLOWNEST V1.4

## 1. RESTRIÇÕES DO MOTOR HOLLOW KNIGHT (UNITY 2020.2 / MONO)

1. **Arquitetura Mono Single-Threaded do Unity:**
   Todas as manipulações de GameObjects, transformações físicas, colisões `Physics2D` e reprodução de áudio `AudioSource` devem obrigatoriamente ser executadas na thread principal do Unity (`Main Thread`). Nenhuma rotina de combate do mod pode ser paralelizada em threads secundárias nativas do C# sem gerar exceções fatais do Unity (`UnityException: get_transform can only be called from the main thread`).

2. **Supressão do MeshRenderer vs Lógica de FSM:**
   O Cavaleiro de Hollow Knight é rigidamente controlado por máquinas de estado PlayMaker acopladas a dezenas de componentes filhos. O mod suprime o modelo visual original alterando `forceRenderingOff = true` no `MeshRenderer` do Cavaleiro, em vez de destruir ou desativar o GameObject do Cavaleiro. Desativar o GameObject raiz quebraria o rastreamento de câmeras (`GameCameras`), gatilhos de transição de cenário e salvamento do jogo.

3. **Interações Especiais de Cutscenes e Vídeos Pré-Renderizados:**
   As cutscenes cinematográficas pré-renderizadas de Hollow Knight (como a introdução em formato de vídeo .mp4) são executadas diretamente pelo subsistema de decodificação de vídeo do Unity. O mod ignora ou substitui as sequências de cena interativas (`OpeningSequence`), mas arquivos de vídeo estáticos pré-renderizados exibem o Cavaleiro desenhado à mão original de Team Cherry.

4. **Compatibilidade com Outros Mods de Substituição Visual:**
   Como o CupheadHallownest assume a renderização completa do protagonista através do `VisualBridge`, ele é incompatível com mods que alteram a textura do Cavaleiro via substituição simples de atlas do Hollow Knight (como Custom Knight). CupheadHallownest deve operar como o único controlador visual do herói.
