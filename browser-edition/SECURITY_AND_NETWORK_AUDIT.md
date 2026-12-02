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
- **Interface LAN:** `Wi-Fi` em sub-rede privada local (`/24`, `<LAN_IP>`).
- **Firewall do Windows:** Perfis `Domain`, `Private` e `Public` todos **ATIVOS** (`True`). Antivírus mantido ativo.
- **Auditoria CGNAT / NAT:**
  - `tracert -d -h 4 1.1.1.1` revelou saltos intermediários em faixa privada RFC 1918 do provedor (`172.16.x.x`) com NAT/CGNAT de saída (IP público omitido por privacidade).
  - **Decisão de Transporte:** **Rede Local (LAN) prioritária** (`https://<LAN_IP>`). Nenhum redirecionamento de portas públicas nem UPnP habilitado (`internet_access_enabled = false`).

---

## 3. Modelo de Isolamento e Segurança para Convidados

1. **Conta Windows Isolada (`CupheadStream`):**
   - Conta padrão (**não-administradora**), sem acesso a `C:\Users\<operador>` nem aos saves reais de Hollow Knight.
   - Perfil de save descartável em `C:\Users\CupheadStream\AppData\LocalLow\Team Cherry\Hollow Knight`.
2. **Hardening do `MoonlightWeb` (`settings.json`):**
   - `internet_access_enabled: false` (bloqueia UPnP e túneis externos).
   - `remote_admin_enabled: false` (painel administrativo restrito exclusivamente a `https://localhost` na máquina host).
   - `remote_admin_internet: false` e `pair_request_internet: false`.
   - `viewer_mic_allowed: false`.
3. **Papéis de Convidado e Controle de Sessão:**
   - **Convite temporário com PIN de 6 dígitos** (`MoonlightWeb.exe --new-pin`, uso único com rotação automática).
   - **Jogador ativo (1 por sessão):** papel **`Gamer`** (somente gamepad virtual/físico no jogo — sem desktop, terminal, clipboard ou privilégios administrativos).
   - **Espectadores:** papel **`Viewer`** (somente visualização e áudio, sem entrada).
   - **Revogação imediata:** via painel local `https://localhost` (`Sessions -> Revoke`) ou encerrando o servidor (`Stop-CupheadStream.ps1`).
4. **Limites de Qualidade:**
   - Perfil prioritário: **720p @ 60 FPS (H.264)**.
   - Fallback para redes móveis/Wi-Fi congestionado: **480p @ 30 FPS (H.264)**.

---

## 4. Limitações Conhecidas

- O instalador `MoonlightWeb-installer-0.5.0-win-x64.exe` não possui assinatura Authenticode comercial; a instalação exige aprovação manual de UAC pelo administrador.
- A conta Windows isolada (`CupheadStream`) e o driver `ViGEmBus` exigem execução elevada (Administrador) única durante o setup inicial.
- Acesso externo à Internet permanece desativado por padrão devido ao NAT da operadora (`172.16.x.x`) e à política de zero exposição de portas/UPnP.
- Em dispositivos iOS/Safari e Android/Chrome na LAN com certificado autoassinado, o navegador exibirá aviso inicial de certificado HTTPS local antes da tela de PIN.
- Nenhum ativo proprietário de Hollow Knight ou Cuphead é redistribuído neste repositório.
