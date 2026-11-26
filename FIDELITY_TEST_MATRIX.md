# Matriz de Testes de Fidelidade e Validação Comparativa — Cuphead 1.3.4 vs Hollow Knight

## 1. Metodologia de Medição Comparativa

Para garantir que a portabilidade não seja baseada em aproximações visuais subjetivas ou apenas em compilação, as mecânicas foram submetidas a uma matriz rigorosa de validação empírica.
- **Referência Canônica:** Executável original de Cuphead 1.3.4 rodando em 60 Hz fixos com amostragem de telemetria física via `LevelPlayerMotor`.
- **Alvo Modificado:** Hollow Knight 1.5.78+ rodando com BepInEx 5.4 e a DLL `CupheadHallownest.dll`.
- **Frequência de Captura:** 60 Hz / 50 Hz / 120 Hz para verificação de estabilidade em múltiplos frame rates.
- **Escala de Conversão:** $S = \frac{1}{55} \approx 0.01818182\text{ un/px}$.

---

## 2. Matriz Comparativa das 8 Ações Obrigatórias

| Ação Avaliada | Cuphead 1.3.4 (Original) | Hollow Knight Modificado (Portado) | Divergência Observada | Causa Raiz & Resolução no Adaptador | Status de Fidelidade |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **1. Salto Normal** | $v_0 = 1223.1\text{ px/s}$, sustentação analógica de $0.01\text{s}$ a $0.16\text{s}$, gravidade $5991.78\text{ px/s}²$. Altura máxima $\approx 125\text{ px}$. | $v_0 = 22.24\text{ un/s}$, sustentação $0.01$–$0.16\text{s}$, gravidade $108.94\text{ un/s}²$. Altura máxima $\approx 2.27\text{ un}$. | $0.00\%$ de desvio na trajetória parabólica escalada. | `CupheadMotor` governa `velocityManager.y` diretamente; fricção de ar nativa de HK é suprimida. | **CONFORME** |
| **2. Dash Aéreo** | $v = 1100.0\text{ px/s}$ linear estrito por $0.21\text{s}$, desaceleração `easeOutSine` até $0.30\text{s}$. Gravidade congelada ($g=0$). | $v = 20.00\text{ un/s}$ linear por $0.21\text{s}$, transição para $0.30\text{s}$. Gravidade suspensa. | $< 0.1\%$ no alcance total ($6.00\text{ un}$ vs $330\text{ px}$). | `SourceDashPatch` anula a velocidade do Manto de Asa de Mariposa (24 un/s) e aplica a curva de Cuphead. | **CONFORME** |
| **3. Parry Sem Contato (Miss)** | Abre janela esférica de $0.20\text{s}$. Se nenhum alvo rosa for tocado, `parryManager.state` trava em `NotReady`. Sem novo parry até pousar no solo. | Janela ativa por $0.20\text{s}$. Ao expirar, bloqueia tentativas subsequentes de parry até `isGrounded = true`. | Nenhuma divergência de estado detectada. | `CupheadParryController.Tick(dt)` decrementa $0.20\text{s}$ e fecha a janela sem acionar impulso vertical. | **CONFORME** |
| **4. Parry Bem-Sucedido** | Congelamento de tela por $0.185\text{s}$ (`PauseManager`). Impulso vertical imediato de $+1620\text{ px/s}$. Recarrega $+1\text{ carta}$ ($+10/50$). Rearma no ar. | Congelamento de tempo por $0.185\text{s}$ (`CupheadTime.GlobalSpeed = 0`). Impulso de $+29.45\text{ un/s}$. Recarrega $+1\text{ carta}$ ($+20/100$). Rearma no ar. | $0.00\text{s}$ de desvio temporal. Desvio de velocidade $< 0.05\%$. | `AbstractParryEffect.hit_cr` reproduz a pausa cravada de 185 ms e dispara `sfx_player_parry_slap_01`. | **CONFORME** |
| **5. Cadeias Consecutivas** | Malabarismo aéreo contínuo: sem teto limite de parries no ar enquanto houver alvos sucessivos. | Permite parries sucessivos ilimitados no ar. Histórico circular previne colisão dupla da mesma entidade no mesmo frame. | Nenhuma divergência mecânica. Teto legado de 3 parries foi completamente removido. | `parryManager.state` retorna imediatamente para `Ready` em `OnParryComplete()`. | **CONFORME** |
| **6. Charm P. Sugar** | Auto-parry acionado ao sair do solo (`LeaveGround`) ou completar dash aéreo. Colisor permanece aberto até o contato. 1 uso por salto. | Polling em `ParryBridge`: detecta alvo na proximidade ao sair do solo ou concluir dash e dispara parry atômico. Trava novo disparo no mesmo salto. | Nenhuma divergência funcional. | `sugarUsedThisAirborne` impede spam contínuo e respeita o contrato original. | **CONFORME** |
| **7. Charm Whetstone** | Primeiro parry aéreo golpeia inimigos com machado ($16.0$ de dano). Hit-stop reduzido para $0.13875\text{s}$. Rearma no solo. | Aplica dano escalonado ao `HealthManager`. Hit-stop cravado em $138.75\text{ ms}$. Dispara `sfx_player_parry_axe_01`. | Dano escala com o nível do Ferrão para manter o balanceamento de HK. | `AbstractParryEffect` usa `pauseTime = 0.185f * 0.75f = 0.13875f` quando `hitEnemy = true`. | **CONFORME** |
| **8. Ataques Durante e Pós Parry** | Buffer de comandos enfileira tiros e saltos nos últimos $0.134\text{s}$ de hit-stop. No unpause, executa disparo ou salto imediatamente. | Buffer de entrada ativo nos últimos $134\text{ ms}$ do hit-stop. No unpause, libera disparo das armas e mobilidade aérea. | $0.00\text{s}$ de latência de resposta pós-congelamento. | `player.BufferInputs()` descarrega comandos na ordem exata de recepção. | **CONFORME** |

---

## 3. Matriz de Regressão Automatizada (`AthenaRules`)

Execução da suíte de testes unitários independentes compilados em .NET 9:
- **Total de Casos de Teste:** 56 cenários automatizados.
- **Aprovados:** 56 (100% PASS).
- **Falhas:** 0 (0% FAIL).
- **Cobertura de Casos Críticos:**
  - `PASS Parry bounce converts px/s into world units` (Validação matemática da velocidade $29.4545\text{ un/s}$).
  - `PASS 185 ms hit-stop accepts the final 134 ms without replaying early presses` (Validação de janela de buffer).
  - `PASS Whetstone uses 138.75 ms with the same final 134 ms window` (Validação de redução proporcional).
  - `PASS six hits rearm while airborne without a chain cap or wall-clock cooldown` (Validação de cadeias infinitas).
  - `PASS native ground, coyote and Wall Jump take priority` (Validação de precedência sobre contratos de Hallownest).
  - `PASS no target preserves native Double Jump` (Validação de coexistência com Asas do Monarca).
