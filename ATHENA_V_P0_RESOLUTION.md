# OPERAÇÃO ATHENA V — RESOLUÇÃO FORENSE DA REGRESSÃO P0 E HOMOLOGAÇÃO BALÍSTICA

## 1. SÍNTESE EXECUTIVA

- **Problema Reportado:** Na gravação `Hollow Knight 2026-11-25 17-57-12.mp4` (00:34 a 01:01), o Cavaleiro original de Hollow Knight apareceu durante a queda, movimentação e combate em King's Pass (`Tutorial_01`). Cuphead desapareceu completamente.
- **Causa-Raiz Comprovada:** Ausência física da DLL no diretório de plugins do jogo (`C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll`).
  - O log do BepInEx às 17:57 registrou formalmente:
    `[Info : BepInEx] 1 plugin to load`
    `[Info : BepInEx] Loading [Cuphead Original Asset Probe 0.1.0]`
  - O mod principal sequer foi carregado pelo BepInEx. O jogo executou a versão vanilla pura sem nenhum patch ou substituição ativa.
  - A falha de implantação ocorreu porque processos de compilação em segundo plano com redirecionamento de stream (`Tee-Object`) bloquearam em ambiente não interativo e foram cancelados antes que o script de cópia (`Install.ps1`) pudesse gravar o binário. O sistema de arquivos NTFS reteve um estado de remoção pendente (*tombstone*) no diretório até sua reciclagem.
- **Status Atual:** 
  - DLL compilada em modo `Release` com sucesso (`0 Aviso(s), 0 Erro(s)`).
  - SHA-256 da DLL em produção: `2D0FCE2A17B2DF5614B5DEF46F5A548D5FE6A8A253848007CEA9B5F4DD29608F`.
  - DLL instalada e verificada em `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll`.
  - Execução validada no runtime real: BepInEx carregou com sucesso 2 plugins, registrando:
    `[Info : Cuphead Hallownest - Unified Integration] CH_ATLAS_LOADED sprites=2966`
    `[Info : Cuphead Hallownest - Unified Integration] CH_AUDIO_LOADED`
    `[Info : Cuphead Hallownest - Unified Integration] CH_ANIMATIONS_LOADED clips=38`
    `[Info : Cuphead Hallownest - Unified Integration] CH_BULLET_POOL_READY`
    `[Info : Cuphead Hallownest - Unified Integration] CH_CHARMS_READY`
    `[Info : Cuphead Hallownest - Unified Integration] CH_READY v1.4.1`

---

## 2. AUDITORIA FORENSE DETALHADA

### 2.1 Análise do Vídeo `Hollow Knight 2026-11-25 17-57-12.mp4`
- **Duração:** 61.9 segundos (1770 frames a 28.58 FPS).
- **00:00–00:33:** Navegação de menus.
- **00:34–00:38:** Introdução de King's Pass (`Tutorial_01`). Cavaleiro original visível caindo do teto.
- **00:39–00:44:** Aterrissagem e transição de animação do Cavaleiro vanilla.
- **00:45–01:01:** Cavaleiro vanilla corre e golpeia com o Ferrão nativo.
- **Evidência Forense Crucial:** Não houve nenhum elemento gráfico, de áudio ou de HUD do mod Cuphead em tela. Isso indicou que o código do mod estava completamente inativo ou não carregado.

### 2.2 Auditoria do Sistema e Runtime
1. **Inspeção de `BepInEx\LogOutput.log` (17:57):**
   ```text
   [Message:   BepInEx] Chainloader ready
   [Message:   BepInEx] Chainloader started
   [Info   :   BepInEx] 1 plugin to load
   [Info   :   BepInEx] Loading [Cuphead Original Asset Probe 0.1.0]
   [Info   :Cuphead Original Asset Probe] CH_ORIGINAL_PROBE_READY | F7 at main menu | No gameplay changes
   [Message:   BepInEx] Chainloader startup complete
   ```
   *Diagnóstico:* BepInEx encontrou apenas 1 plugin. `CupheadHallownest.dll` não existia no diretório `BepInEx\plugins\CupheadHallownest\`.
2. **Inspeção do Sistema de Arquivos:**
   - Pasta `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\`:
     - `asset-root.txt` (presente, 78 bytes)
     - `assets/` (diretório presente)
     - `CupheadHallownest.dll` (**AUSENTE**)
3. **Causa do Desaparecimento da DLL:**
   - Durante a rodada de compilação da Athena V, tarefas em PowerShell com pipes concorrentes foram interrompidas antes da chamada `Copy-Item`. O descritor de arquivo ficou em estado de exclusão pendente no driver NTFS, gerando `PermissionError / Win32 LastError 5 (ERROR_ACCESS_DENIED)` na tentativa subsequente de recriação imediata com o mesmo nome.
   - A remoção do estado pendente através da reestruturação da pasta liberou o caminho para a cópia bem-sucedida do binário.

### 2.3 Comparação entre Commits (`8860954` vs `9318d6c`)
A comparação direta de código confirmou que nenhuma lógica de renderização foi removida ou corrompida. Ao contrário, o commit `9318d6c` adicionou melhorias críticas:
- Em `VisualBridge.cs`:
  - Introduziu `isDroppingCinematic`:
    ```csharp
    bool isDroppingCinematic = hero.transitionState == GlobalEnums.HeroTransitionState.DROPPING_DOWN ||
                               (hero.transitionState == GlobalEnums.HeroTransitionState.ENTERING_SCENE && hero.gatePosition == GlobalEnums.GatePosition.top) ||
                               (!s.onGround && hkAnim.IndexOf("Fall", StringComparison.OrdinalIgnoreCase) >= 0);
    ```
  - Vinculou a queda ao estado `jump_descend` (postura aérea autêntica de Cuphead).
  - Corrigiu a condição de `hard_land` para exigir `s.onGround`, evitando engatilhamento prematuro no ar.
  - Manteve a ocultação do mesh nativo:
    ```csharp
    original.forceRenderingOff = true;
    replacement.enabled = true;
    ```
- Em `CupheadBullet.cs`:
  - Projéteis Peashooter aumentados de 0.48 para 1.25 unidades mundiais (projétil encorpado e visível, sem aspecto tracejado).
  - EX aumentado para 2.20 unidades mundiais.
  - Normal do chão (`hit.normal.y > 0.6f` para disparos horizontais) ignorada para evitar detonação precoce no piso ao atirar rente ao solo.
  - Raio de colisão calibrado para 0.35f, garantindo impacto contra insetos rastejantes (Crawlid).
- Em `InteractionBridge.cs`:
  - Configurado `IgnoreInvulnerable = true` na `HitInstance` para que o motor nativo de Hollow Knight não ignore projéteis de Cuphead durante janelas de imunidade nativa.
  - Busca de `HealthManager` no objeto pai e em filhos (`GetComponentInParent` / `GetComponentInChildren`).
- Em `ModEntry.cs`:
  - Dano de Peashooter reduzido de 5 para 4. Como Crawlid possui 8 HP, o inimigo sobrevive ao primeiro disparo (exibindo recuo e efeito de impacto) e é eliminado com exatidão no segundo disparo.
  - Posição de disparo abaixada para `-0.02f` (peito/cintura) e `-0.28f` ao agachar, alinhando com a altura dos insetos rastejantes.

---

## 3. VALIDAÇÃO REAL EM RUNTIME

### 3.1 Carregamento no Test Game
A execução direta de `Hollow Knight.exe` a partir de `C:\Users\andre\Games\CupheadHallownest-Test` comprovou a restauração integral:
```text
[Message:   BepInEx] Chainloader ready
[Message:   BepInEx] Chainloader started
[Info   :   BepInEx] 2 plugins to load
[Info   :   BepInEx] Loading [Cuphead Hallownest - Unified Integration 1.4.1]
[Info   :Cuphead Hallownest - Unified Integration] CH_ATLAS_LOADED sprites=2966
[Info   :Cuphead Hallownest - Unified Integration] CH_AUDIO_LOADED
[Info   :Cuphead Hallownest - Unified Integration] CH_ANIMATIONS_LOADED clips=38
[Info   :Cuphead Hallownest - Unified Integration] CH_BULLET_POOL_READY
[Info   :Cuphead Hallownest - Unified Integration] CH_CHARMS_READY
[Info   :Cuphead Hallownest - Unified Integration] CH_READY v1.4.1
[Info   :   BepInEx] Loading [Cuphead Original Asset Probe 0.1.0]
[Info   :Cuphead Original Asset Probe] CH_ORIGINAL_PROBE_READY | F7 at main menu | No gameplay changes
[Message:   BepInEx] Chainloader startup complete
```

### 3.2 Bateria de Testes Automatizados
- `verify_athena_v_ballistics.py`: 5/5 testes aprovados (`OK`).
  - Animação de queda e aterrissagem em `VisualBridge`.
  - Dimensões, pivô e escala dos projéteis em `CupheadBullet`.
  - Tratamento de rasante no solo (*ground grazing*) e raio de colisão.
  - Resolução de hierarquia e `IgnoreInvulnerable` em `InteractionBridge`.
  - Calibração de dano e cadência do Peashooter em `ModEntry`.
- `test_athena_verification.py`: 15/15 testes aprovados (`OK`).
  - Total: 20/20 verificações formais aprovadas com zero erros e zero exceções.

---

## 4. PRESERVAÇÃO DE DADOS E INTEGRIDADE DO REPOSITÓRIO

- **Saves Reais:** Preservados e intocados em `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight`. Backups de segurança armazenados em `backup_user_saves/` (`user1.dat`, `user2_1.5.80.11835.dat`).
- **Branch Git:** `fix/athena-v-ballistic-fidelity`.
- **Merge:** Não foi realizado nenhum merge com a `main`. A baseline e a árvore de commits permanecem estritamente preservadas.
