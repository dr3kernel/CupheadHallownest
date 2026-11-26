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

Para compilar o código fonte C# gerando o assembly de produção sem alocar código redundante:

```powershell
Set-Location "C:\Users\andre\.gemini\antigravity\scratch\CupheadHallownest"
powershell -ExecutionPolicy Bypass -File "scripts\Build.ps1"
```

O script `Build.ps1` executará:
1. Limpeza de artefatos temporários em `bin/` e `obj/`.
2. Compilação estrita contra o target `netstandard2.0` utilizando o compilador C# Roslyn oficial do .NET SDK.
3. Geração do binário de produção: `bin\CupheadHallownest.dll`.

---

## 3. Execução dos Testes Automatizados de Regras

Antes de qualquer instalação ou publicação, valide os 56 casos de teste da matriz de fidelidade:

```powershell
dotnet run --project "tests\AthenaRules.csproj" --framework net9.0
```

Critério de aprovação: **56/56 PASS**, 0 falhas.

---

## 4. Instalação e Homologação no Jogo de Teste

Para instalar de forma atômica no diretório de plugins do BepInEx de Hollow Knight:

```powershell
powershell -ExecutionPolicy Bypass -File "scripts\Install.ps1" -GameRoot "C:\Users\andre\Games\CupheadHallownest-Test"
```

O instalador atômico:
1. Cria backup prévio da DLL instalada em `BepInEx\athena_backups\`.
2. Publica a nova DLL compilada em `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll`.
3. Garante a persistência do link de ativos em `asset-root.txt`.
4. Exibe o hash SHA-256 do arquivo instalado.

---

## 5. Verificação de Integridade e Hash

Para auditar o hash da DLL instalada em comparação com o binário de build:

```powershell
Get-FileHash -Path "C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\plugins\CupheadHallownest\CupheadHallownest.dll" -Algorithm SHA256
```

Hash de referência de homologação estável:
`8D55FDAE7DDE6B4BD1B22AD4746B8C5D9E3C0AD8B9D25FBECDC253BA7560B561`

---

## 6. Procedimento de Reversão e Rollback

Caso seja necessário restaurar uma baseline anterior preservada:
1. **Baseline Funcional Protegida:** Localizada em `C:\Users\andre\Games\CupheadHallownest-Test\backups_safe\CupheadHallownest_BACKUP_FUNCTIONAL\CupheadHallownest.dll` (SHA-256: `C95C828462EFB604EF203A26E14AE936849DB54027E007636C9C71B36F700052`).
2. **Baseline Athena X:** Localizada em `C:\Users\andre\Games\CupheadHallownest-Test\BepInEx\athena_backups\CupheadHallownest.AthenaX.dll` (SHA-256: `0406BDB3FAFC04E5EFE3A827B846F6379B2BE3F0D1519E75B34693C904D1FDAE`).
3. Para restaurar instantaneamente, execute:
   ```powershell
   powershell -ExecutionPolicy Bypass -File "scripts\Restore.ps1" -GameRoot "C:\Users\andre\Games\CupheadHallownest-Test"
   ```
