# REGRESSION TEST REPORT — CUPHEADHALLOWNEST V1.4
**Data da Execução:** 25 de Novembro de 2026  
**Ambiente de Teste:** Hollow Knight v1.5.80.11835 | Windows 10 64-bit | BepInEx 5.4.21  
**Modo de Validação:** Automação em Tempo Real com Evidências de Tela e Telemetria  

---

## MATRIZ DE VERIFICAÇÃO DE REGRESSÕES (TESTES A ATÉ S)

| Teste | Descrição da Funcionalidade | Resultado Baseline (v1.3) | Resultado Otimizado (v1.4-RC) | Status Final |
| :---: | :--- | :--- | :--- | :---: |
| **A** | **Escala Visual Autêntica (1.50 unidades)** | OK (1.50 un, $0.01168014$) | Mantido estritamente idêntico. | **APROVADO** |
| **B** | **Substituição na Queda Inicial (Frame 0)** | Cavaleiro aparecia brevemente | Xicrinho ativo desde o frame 0 com animações `jump_descend` e `hard_land`. | **APROVADO** |
| **C** | **Deduplicação de Áudio do Dash** | 15 sons `sfx_player_dash_01` por dash | Exatamente 1 som por dash (`SourceHeroDashPatch`). | **APROVADO** |
| **D** | **Vazamento de Invulnerabilidade (Smoke Bomb)** | Invulnerabilidade permanente após dash | Limpeza instantânea de `invulnerable = false` ao sair do estado de dash. | **APROVADO** |
| **E** | **Exploit de Cura Infinita (Charms de Vida)** | Curava todas as máscaras ao ciclar F7 | Ajuste estrito de `maxHealthBase` sem regenerar dano não curado. | **APROVADO** |
| **F** | **Alocação de Heap no Polling de Entrada** | 480 alocações/s via reflexão | 0 alocações/s (Acesso direto a `InputHandler.inputActions`). | **APROVADO** |
| **G** | **Alocação de Heap nos Efeitos Visuais (VisualFX)** | 25 alocações/s (`new GameObject`) | 0 alocações/s (`VisualFXPool` com 30 instâncias recicladas). | **APROVADO** |
| **H** | **Saturação de Buffers Não-Alocativos** | Descarte de hits quando $> 16$ alvos | Auto-expansão dinâmica exponencial (16 -> 32 -> 64). | **APROVADO** |
| **I** | **Encerramento de Loop de Áudio ao Soltar Tecla** | Áudio continuava tocando em pausas | Interrupção imediata via `AudioManager.StopFiringLoop()`. | **APROVADO** |
| **J** | **Mira Direcional Estrita de 8 Direções** | OK (Sem interferência de mouse) | Mira perfeita em 8 direções via teclado / gamepad. | **APROVADO** |
| **K** | **Ciclo das 9 Armas Primárias (F6)** | OK | Todas as 9 armas funcionais com balística e sons autênticos. | **APROVADO** |
| **L** | **Ciclo e Balística dos 9 Ataques EX** | OK (Custo 1 Carta) | Ataques EX executados com consumo correto de 20% do Super Meter. | **APROVADO** |
| **M** | **Super Arts I, II e III (F9 / Super Meter 100%)** | OK | Energy Beam, Invencibilidade e Giant Ghost operando com áudio e dano. | **APROVADO** |
| **N** | **Parry Slap e Recarga de Super Meter** | OK (+20% Super Meter e Bounce) | Parry perfeitamente responsivo com congelamento momentâneo de tela. | **APROVADO** |
| **O** | **Interface Limpa e HUD sem IMGUI** | Limpo (Sem janelas cinzas na tela) | Notificações inferiores sutis com fading, preservando HUD nativo. | **APROVADO** |
| **P** | **Estabilidade de Taxa de Quadros (FPS)** | 59.8 FPS | 119.0 FPS em modo janela / sustentado a 60 FPS com VSync. | **APROVADO** |
| **Q** | **Latência de Frame Time (P95 e P99)** | P95: 17.4ms / P99: 19.8ms | P95: 8.68ms / P99: 8.98ms (Zero micro-stutters observados). | **APROVADO** |
| **R** | **Preservação de Saves Reais do Usuário** | Saves intactos | Saves `user1` e `user2` intactos e intocados. Slot 3 descartável removido. | **APROVADO** |
| **S** | **Verificação Criptográfica da DLL** | Hash SHA-256 verificado | Binário compilado e instalado conferido identicamente. | **APROVADO** |
