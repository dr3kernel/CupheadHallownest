# Instruções de Reconstrução, Compilação, Instalação e Rollback — CupheadHallownest 1.0.0 (Windows Single-player Edition)

## 1. Pré-Requisitos e Ambiente

1. **Sistema Operacional:** Windows 10 / 11 64-bit (Single-player).
2. **.NET SDK:** .NET SDK 9.0+ instalado (`dotnet`).
3. **Integridade:** Compile sempre binários limpos e verificáveis por SHA-256, sem bypass de antivírus ou injeções fora do BepInEx.
4. **Instalações Locais (Fornecidas pelo Usuário — Não Versionadas):**
   - **Cuphead 1.3.4 + DLC (ativos extraídos localmente):** `<CupheadOriginalAssetsRoot>` (referenciado via `asset-root.txt`)
   - **Hollow Knight (instalação Windows com BepInEx 5.4+):** `<HollowKnightRoot>`

---

## 2. Processo de Compilação da DLL

Para compilar o código fonte C# gerando o assembly de produção (`net472`, C# 7.3):

```powershell
powershell -ExecutionPolicy Bypass -File "scripts\Build.ps1" -GameRoot "<caminho-do-Hollow-Knight>" -Configuration Release
```

Para compilar com instrumentação de verificação (`ATHENA_VERIFICATION`):

```powershell
powershell -ExecutionPolicy Bypass -File "scripts\Build.ps1" -GameRoot "<caminho-do-Hollow-Knight>" -Configuration Release -AthenaVerification
```

O script `Build.ps1` executa:
1. Validação das referências obrigatórias em `-GameRoot` (`Assembly-CSharp.dll`, `PlayMaker.dll`, `BepInEx.dll`, `0Harmony.dll`).
2. Compilação contra o target `net472` (`src\CupheadHallownest.csproj`) em diretório isolado `bin\<production|verification>\<guid>\dll\`.
3. Geração de `SHA256SUMS.txt` e publicação atômica do binário de produção em `bin\CupheadHallownest.dll` (via `AthenaDeployment.ps1`).

---

## 3. Execução dos Testes Automatizados

Antes de qualquer instalação ou publicação, execute as três suítes de testes:

```powershell
dotnet run --project "tests\AthenaRules.csproj" --framework net9.0
dotnet run --project "tests\Presentation\OriginPresentation.csproj"
dotnet run --project "tests\WeaponFidelity\OriginWeaponFidelity.csproj"
```

Critério de aprovação: **0 falhas** em todas as suítes.

---

## 4. Instalação Transacional no Jogo

Para instalar a DLL de produção no diretório de plugins do BepInEx (com verificação opcional de SHA-256 via `-ExpectedSha256`):

```powershell
powershell -ExecutionPolicy Bypass -File "scripts\Install.ps1" -GameRoot "<caminho-do-Hollow-Knight>"
```

O script `Install.ps1`:
1. Adquire lock em `bin/` e no diretório alvo `BepInEx\plugins\CupheadHallownest` via `AthenaDeployment.ps1`.
2. Valida a presença de `bin\CupheadHallownest.dll` (e compara o hash se `-ExpectedSha256` for informado).
3. Publica `CupheadHallownest.dll` (e `asset-root.txt`, se presente na raiz do repositório) e exibe o hash SHA-256 instalado.

---

## 5. Verificação de Integridade e Hash

Para auditar o hash da DLL instalada em comparação com o binário de build:

```powershell
Get-FileHash -Path "<caminho-do-Hollow-Knight>\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll" -Algorithm SHA256
```

---

## 6. Rollback e Restauração

Antes de cada instalação, faça backup da DLL e da configuração em `<HollowKnightRoot>\BepInEx\athena_backups\`:

```powershell
Copy-Item "<HollowKnightRoot>\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll" "<HollowKnightRoot>\BepInEx\athena_backups\CupheadHallownest.backup.dll" -Force
Copy-Item "<HollowKnightRoot>\BepInEx\config\local.cuphead.hallownest.cfg" "<HollowKnightRoot>\BepInEx\athena_backups\local.cuphead.hallownest.backup.cfg" -Force
```

Para reverter para uma versão anterior (rollback):

```powershell
Copy-Item "<HollowKnightRoot>\BepInEx\athena_backups\<arquivo-backup>.dll" "<HollowKnightRoot>\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll" -Force
Copy-Item "<HollowKnightRoot>\BepInEx\athena_backups\<arquivo-backup>.cfg" "<HollowKnightRoot>\BepInEx\config\local.cuphead.hallownest.cfg" -Force
Get-FileHash -Path "<HollowKnightRoot>\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll" -Algorithm SHA256
```

Para remover arquivos transitórios legados de automação (`skip_opening_video.txt`, `auto_start_slot3.txt`):

```powershell
powershell -ExecutionPolicy Bypass -File "scripts\Restore.ps1" -GameRoot "<HollowKnightRoot>"
```
