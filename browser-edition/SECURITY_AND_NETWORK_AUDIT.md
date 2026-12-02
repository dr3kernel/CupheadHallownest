# CupheadHallownest Browser Edition — Auditoria de Segurança, Rede e Procedência

- **Baseline do Jogo:** `v1.0.0` (commit `30f106b`, DLL SHA-256 `C293B9BFF555947DF05632BA9862A90013B921AE8A14B361442D66F957EBA9D2`).
- **Branch Isolada:** `feat/browser-edition` (`main` e `v1.0.0` permanecem intocados).
- **Candidato Principal:** [`linckosz/moonlight-web`](https://github.com/linckosz/moonlight-web) **`v0.5.0`** (GPL-3.0, publicado em `2026-11-28`).

---

## 1. Auditoria de Procedência e Dependências (`moonlight-web v0.5.0`)

| Item | Resultado da Auditoria |
| :--- | :--- |
| **Versão Estável** | `v0.5.0` (release não-prerelease, construída via GitHub Actions `release.yml`) |
| **Artefato Windows x64** | `MoonlightWeb-installer-0.5.0-win-x64.exe` (46.5 MB, Inno Setup 6) |
| **SHA-256 Oficial (GitHub)** | `e859aacefb347fd786152189300678adde46ed3dafa6d632db83e7b805060485` |
| **Assinatura Authenticode** | **Não assinado** (política oficial do autor prevê assinatura futura via SignPath Foundation). Exige confirmação explícita de UAC/SmartScreen pelo operador. |
| **Motor de Captura/Codificação** | Nativo (D3D11 + **AMD AMF H.264** na GPU `AMD Radeon(TM) Graphics` / Ryzen 7 5700U). Não requer Sunshine nem servidor secundário. |
| **Drivers / Dependências** | Instala **ViGEmBus** (gamepad virtual Xbox/PS para Windows), VC++ Runtime e **MoonlightWeb Virtual HID** (assinado com certificado próprio; Secure Boot permanece ativo). |
| **Transporte e Áudio** | WebRTC (H.264 + Opus estéreo, UDP prioritário com fallback TCP), sem APK no celular ou plugin no navegador. |
| **Controles no Navegador** | Gamepad virtual multitouch personalizável (retrato/paisagem, Xbox/PS/Switch), teclado e controle físico USB/Bluetooth. |

---

## 2. Auditoria de Rede, CGNAT e Firewall

- **Host:** Windows 11 Pro for Workstations (x64), CPU AMD Ryzen 7 5700U (8C/16T), GPU AMD Radeon Graphics.
- **Interface LAN:** `Wi-Fi` em sub-rede privada local (`/24`, `<LAN_IP>`), selecionada via rota padrão `0.0.0.0/0` com filtragem explícita contra adaptadores virtuais/VPN (`vEthernet`, `Hyper-V`, `WSL`, `Docker`, `Tailscale`, `WireGuard`, `OpenVPN`, etc.).
- **Firewall do Windows:**
  - Perfis `Domain`, `Private` e `Public` todos **ATIVOS** (`True`). Antivírus mantido ativo.
  - O instalador upstream (`backend/installer/moonlightweb.iss`) cria uma regra permissiva (`name="MoonlightWeb"`, `profile=any`). O script `Setup-BrowserEdition.ps1` **remove todas as regras anteriores** associadas ao nome ou ao executável `MoonlightWeb.exe`, cria exclusivamente `CupheadHallownest MoonlightWeb (LAN Only)` com **`Profile=Private` e `RemoteAddress=LocalSubnet`**, e audita todas as regras efetivas de entrada para o binário.
- **Auditoria CGNAT / NAT:**
  - `tracert -d -h 4 1.1.1.1` revelou saltos intermediários em faixa privada RFC 1918 do provedor (`172.16.x.x`) com NAT/CGNAT de saída (IP público omitido por privacidade).
  - **Decisão de Transporte:** **Rede Local (LAN) prioritária** (`https://<LAN_IP>`). Nenhum redirecionamento de portas públicas nem UPnP habilitado (`internet_access_enabled = false`).

---

## 3. Modelo de Isolamento e Segurança para Convidados

1. **Conta Windows Isolada (`CupheadStream`) — Execução Interativa Obrigatória:**
   - Criada usando SIDs independentes de idioma: `S-1-5-32-545` (`Users`/`Usuários`), com validação negativa contra `S-1-5-32-544` (`Administrators`/`Administradores`).
   - Permissões mínimas em `<GameRoot>` (`RX` na raiz do jogo, `M` apenas em `BepInEx`), sem acesso ao perfil pessoal do operador ou aos saves reais.
   - `Start-CupheadStream.ps1` exige logon na **sessão interativa** de `CupheadStream` (não-administradora), garantindo que o jogo e o `MoonlightWeb` rodem na mesma sessão isolada com save descartável em `C:\Users\CupheadStream\AppData\LocalLow\Team Cherry\Hollow Knight`.
2. **Hardening no Caminho Oficial (`%APPDATA%\MoonlightWeb\MoonlightWeb\settings.json`):**
   - Caminho confirmado em `docs/wiki/07-Settings-Reference.md` (`v0.5.0`).
   - Chaves obrigatoriamente definidas como `false` e **revalidadas após reinicialização** do `MoonlightWeb`:
     - `internet_access_enabled: false` (desativa UPnP e túneis externos)
     - `remote_admin_enabled: false` (admin restrito exclusivamente a `https://localhost`)
     - `remote_admin_internet: false`
     - `pair_request_internet: false`
     - `viewer_mic_allowed: false`
     - `share_guests_admin_windows: false` (bloqueia janelas administrativas mesmo se houver entrada)
     - `share_in_booth_mode: false`
3. **Convites Share com Papel `Gamer` ou `Viewer` (Sem `--new-pin`):**
   - **Proibido** compartilhar `--new-pin` com convidados (PIN geral concede autenticação ampla ao host).
   - Convidados recebem exclusivamente convites temporários de **Share** via rotas oficiais `v0.5.0` (`/api/share/slots/:n/permissions` + `/api/share/slots/:n/activate` com `ttl_secs` limitado, ex.: `3600`s):
     - **Jogador ativo (1 slot):** papel **`Gamer`** (`gamepad: true, keyboardMouse: false, hid: false`) — sem desktop, terminal, clipboard ou privilégios administrativos.
     - **Espectadores:** papel **`Viewer`** (`gamepad: false, keyboardMouse: false, hid: false`).
     - Papéis `Desktop` e `Full` **nunca** são concedidos.
4. **Encerramento Seguro e Revogação Efetiva (`Stop-CupheadStream.ps1`):**
   - Desativa todos os slots Share (`/api/share/slots/2..4/deactivate`), revoga sessões remotas (`/api/auth/sessions/revoke`) e invalida tokens/PINs restantes (`/api/auth/regenerate`) antes de encerrar o servidor `MoonlightWeb`.
   - Solicita encerramento gracioso do jogo (`CloseMainWindow()`) com espera configurável, **sem `Stop-Process -Force`**, evitando risco de corromper gravação de saves.
5. **Limites de Qualidade:**
   - Perfil prioritário: **720p @ 60 FPS (H.264)**.
   - Fallback para redes móveis/Wi-Fi congestionado: **480p @ 30 FPS (H.264)**.

---

## 4. Limitações Conhecidas

- O instalador `MoonlightWeb-installer-0.5.0-win-x64.exe` não possui assinatura Authenticode comercial; a instalação exige aprovação manual de UAC pelo administrador.
- A conta Windows isolada (`CupheadStream`) e o driver `ViGEmBus` exigem execução elevada (Administrador) única durante o setup inicial.
- Acesso externo à Internet permanece desativado por padrão devido ao NAT da operadora (`172.16.x.x`) e à política de zero exposição de portas/UPnP.
- Em dispositivos iOS/Safari e Android/Chrome na LAN com certificado autoassinado, o navegador exibirá aviso inicial de certificado HTTPS local antes da tela de PIN do convite Share.
- Nenhum ativo proprietário de Hollow Knight ou Cuphead é redistribuído neste repositório.
