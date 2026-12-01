# Instruções de Reconstrução, Compilação e Deploy — Project Origin

## 1. Pré-Requisitos e Ambiente

1. **Sistema Operacional:** Windows 10 / 11 64-bit.
2. **.NET SDK:** .NET SDK 9.0+ instalado (`C:\Program Files\dotnet\dotnet.exe`).
3. **Antivírus & Integridade:** Norton 360 mantido ativo. Não utilize mecanismos de bypass, exclusão cega de pastas ou injeções de memória não autorizadas. Toda compilação deve gerar binários limpos e verificáveis.
4. **Instalações Locais (Fontes Somente Leitura):**
   - **Cuphead 1.3.4 + DLC:** `C:\Users\andre\Downloads\Cuphead+DLC (PT-BR 1.3.4) By-RuDroid777\Cuphead(v1.3.4.Incl.ALL.DLC) By RafaYoshi\Cuphead.v1.3.4.Incl.ALL.DLC`
   - **Hollow Knight Teste:** `C:\Users\andre\Games\CupheadHallownest-Test`
   - **Assets Originais Vinculados:** `C:\Users\andre\.gemini\antigravity\scratch\Cuphead-Hallownest\OriginalAssets`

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

## 6. Limpeza de Arquivos de Automação (`Restore.ps1`)

Para remover arquivos transitórios legados de automação (`skip_opening_video.txt`, `auto_start_slot3.txt`) da instalação indicada:

```powershell
powershell -ExecutionPolicy Bypass -File "scripts\Restore.ps1" -GameRoot "<caminho-do-Hollow-Knight>"
```
