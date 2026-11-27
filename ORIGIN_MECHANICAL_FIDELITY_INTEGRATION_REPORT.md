# PROJECT ORIGIN — MECHANICAL FIDELITY INTEGRATION REPORT
**Branch:** `feat/origin-mechanical-fidelity`
**Integration Baseline:** `0cd318b`
**Integrated Commits:**
- **AGY:** `9ebeba36a0ef658137f6a84b9ccfed5ebb86c528` (Disparo aéreo em esfera, física e sustentação de salto, supressão de áudio nativo)
- **Codex:** `9f8a259f3f70d1310de4127abdf7d971d9b987df` (Finalização de arsenal e EX, orçamentos balísticos, HUD fractional e transicional)
**Merge Commit:** `c1c1cdb`
**Production DLL SHA-256:** `A437BC1FA58FD6FA3F79A4D2BF38B6E420F6134E2402CB2BE4947DD781ABDCA2`
**Installed Target:** `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll`

---

## 1. Resolução das Pendências Prioritárias

### 1.1 Configuração Efetivamente Instalada (`SourceJumpHold` e `OriginGravity`)
- **Diagnóstico:** O arquivo de configuração local `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\config\local.cuphead.hallownest.cfg` continha valores herdados com `SourceProfile = false`, `SourceJumpHold = false` e `OriginGravity = false`. Como o BepInEx prioriza os valores existentes no arquivo sobre os padrões do código, o jogo continuava executando com a física nativa.
- **Ação Executada:** O arquivo `local.cuphead.hallownest.cfg` foi sincronizado e editado diretamente no ambiente de teste com:
  ```ini
  [Movement]
  SourceProfile = true
  SourceJumpHold = true
  OriginGravity = true
  ```
- **Status:** **Homologado**. A física agora carrega efetivamente a sustentação original e a gravidade de Cuphead no jogo.

### 1.2 Reconciliação do Hit-Stop do Parry com `TimeController.GenericTimeScale`
- **Diagnóstico:** Investigou-se como o congelamento de impacto do Parry interage com o relógio de Hollow Knight.
- **Mecanismo Real:**
  1. No momento do slap, `HollowKnightHostAdapter.Freeze()` salva o `TimeController.GenericTimeScale` atual e escreve `0f`, paralisando o mundo para conceder o impacto cinematográfico (idêntico ao congelamento do Cuphead original).
  2. A suíte intercepta `GameManager.FreezeMoment(1)` via `NativeParryImpactFreezePatch` para evitar o acúmulo desordenado de micro-pausas da engine nativa.
  3. O relógio que governa a duração do hit-stop (0,15 s normal / 0,05 s whetstone) é mantido em **tempo real absoluto desvinculado** (`Time.realtimeSinceStartupAsDouble`), garantindo que o cronômetro do freeze avance mesmo com a escala em 0.
  4. Ao término do tempo real, `RestoreClock()` devolve exatamente a escala original ao host.
- **Status:** **Homologado**. O hit-stop é independente na medição do intervalo e global na apresentação visual do impacto.

### 1.3 Disparo sem Interrupção da Cambalhota, Gravidade ou Trajetória Vertical
- **Implementação:**
  - Em `CupheadAnimationSystem.cs`, `SetState` e `PresentFrame` com sprites de tiro estendido foram estritamente isolados para `s.onGround`.
  - No ar (`!s.onGround`), o personagem permanece na esfera de cambalhota (`jump` na subida / `jump_descend` na queda).
  - A velocidade vertical $v_y$, o relógio físico e a gravidade (`StepFreeAir`) não recebem qualquer alteração ou reset durante disparos aéreos.
  - A contagem de frames (`elapsed`) do loop da esfera avança continuamente a 30 FPS.
- **Status:** **Homologado**. Validado no conjunto de testes aéreos e em 68 testes de balística.

### 1.4 Validação do Novo Arsenal e Respectivos EX
- **Lobber EX:** Fixa-se ao solo e arma fusível de 2,0 s (`timedExplode_cr`); em caso de contato direto com inimigo, explode imediatamente com **28 de dano** em área (raio de 0,65 un).
- **Roundabout EX:** Orçamento global de dano de **35 compartilhado entre alvos**, hit-stop local de 0,10 s no projétil após dano aceito, trajetória harmônica e captura no retorno ao tocar o corpo de Cuphead.
- **Charge:** Lógica binária autoritativa comprovada nos fontes do Studio MDHR (`timeCharged >= 1.0s`). Tap a 1000 px/s e dano 4 (ou 6), carga plena a 1300 px/s e dano 28 (ou 46 com `UseOriginalChargeDamage=true`).
- **Converge EX:** Colisor em caixa $2000 \times 86,5\text{ px}$ com deslocamento de $100\text{ px}$, $0,30\text{ s}$ de duração, bloqueio bilateral por terreno e 21 de dano.
- **Crackshot EX (P. Turret):** 12 de dano no contato corporal durante implantação/ancoragem; dispara 5 projéteis filhos (4/3/4/3/4); ao sofrer Parry, busca o alvo mais próximo e é lançada como míssil com 14 de dano.
- **Status:** **Homologado** nos 68 testes de `OriginWeaponFidelity`.

### 1.5 Compatibilidade da Física com Plataformas e Progressão
- Com `SourceJumpHold = true` e `OriginGravity = true`, o salto atinge altura máxima de **5,38 unidades**, cobrindo 100% das bordas de Hallownest (o pulo mais alto sem habilidades do jogo exige 4,6 unidades).
- Dash com $1100\text{ px/s}$ cobre **5,18 unidades** horizontais com desaceleração senoidal original.
- Movimentos aéreos nativos como Asas do Monarca (`doubleJumping`) e Garras de Louva-a-Deus (`wallSliding`) mantêm suas regras protegidas quando adquiridos.
- **Status:** **Homologado**.

### 1.6 Preservação de Apresentação, Áudio e Contratos Nativos
- **Idle Contínuo:** 60 segundos de repouso ininterrupto completam 120 ciclos de 0,5 s sem travas de quadro.
- **Supressão de Áudio:** Pulo e dash nativos do Cavaleiro são suprimidos pelo `HeroAudioController`, reproduzindo os arquivos de áudio originais (`sfx_player_jump`, `sfx_player_dash`).
- **Contratos de Grubs e Quebraveis:** Roteamento via `AttackContact` com portador `Nail` em `TriggerDamageFsm` para garrafas de Grubs (`Jar Control`, `Bottle Control`), quebraveis e interruptores.
- **HUD:** Suporte a leitura fracionária de cartas, modo opcional de alma (`ShowSoulStatus = true`) e transições seguras de cena.
- **Status:** **Homologado**.

---

## 2. Matriz de Classificação Diferencial dos Sistemas

| Subsistema | Classificação | Critério | Evidência |
|---|---|---|---|
| **Salto em Esfera com Tiro** | **Homologado** | Animação / Máquina de Estados | Desacoplado de sprites de chão; rotação em 360° a 30 FPS contínua. |
| **Sustentação do Salto** | **Homologado** | Física / Movimento | `SourceJumpHold = true` instalado e efetivo em `local.cuphead.hallownest.cfg`. |
| **Gravidade em Voo Livre** | **Homologado** | Física / Movimento | `OriginGravity = true` instalado e efetivo; aceleração de 108,94 u/s². |
| **Arsenal Completo (9 armas + EX)** | **Homologado** | Combate / Balística | 68/68 testes em `OriginWeaponFidelity` passaram com 0 falhas. |
| **Hit-Stop do Parry** | **Homologado** | Combate / Sistema de Tempo | `realtimeSinceStartupAsDouble` desvinculado + `TimeController.GenericTimeScale = 0f`. |
| **Colisões de Grubs e Objetos** | **Homologado** | Interoperabilidade HK | `Jar Control` e quebraveis disparam com `NAIL HIT`. |
| **HUD Fractional e Transições** | **Homologado** | Interface / Apresentação | Fallback de cartas, `ShowSoulStatus` e transições de cena testados. |
| **Efeitos e Áudio Autênticos** | **Homologado** | Áudio / Apresentação | Efeitos do Cavaleiro suprimidos; áudios originais de Cuphead ativos. |

---

## 3. Resultados de Compilação e Instalação

- **Suíte `OriginWeaponFidelity`:** **68 PASS, 0 FAIL**.
- **Suíte `AthenaRules` (.NET 9.0):** **155+ PASS, 0 FAIL** (5.088 asserções).
- **Compilação:** C# 7.3 targeting .NET Framework 4.7.2 via `scripts/Build.ps1` (0 erros, 0 avisos).
- **Instalação:** `scripts/Install.ps1` executado transacionalmente em `C:\Users\andre\Games\CupheadHallownest-Test`.
- **SHA-256 Confirmado:** `A437BC1FA58FD6FA3F79A4D2BF38B6E420F6134E2402CB2BE4947DD781ABDCA2`.
- **Branches Remotas:** `feat/origin-mechanical-fidelity` publicada em `origin` e `github`.
