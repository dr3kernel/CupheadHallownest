# Build, instalação e comparação em runtime no Windows

## Aplicar a série

```powershell
git clone --branch feat/project-origin '<BUNDLE_LOCAL>' CupheadHallownest-Origin
Set-Location CupheadHallownest-Origin
git rev-parse HEAD
git switch -c feat/project-origin-integration
git am '<ARQUIVO_PATCH_EXTRAÍDO>'
```

O primeiro HEAD deve ser `d56454b576a1d2a65003b598bbdb3f0d3d810b5c`. Confira o ZIP ou o patch com `Get-FileHash -Algorithm SHA256` e o manifesto de entrega. Mantenha os scripts sob a política vigente da máquina e o antivírus ativo.

## Compilar e preparar cópia de teste

```powershell
$GameRoot = '<INSTALAÇÃO_DE_HOLLOW_KNIGHT_NO_WINDOWS>'
$AssetRoot = '<RAIZ_DOS_ATIVOS_EXTRAÍDOS_LOCALMENTE>'
$PortablePython = '<DIRETÓRIO_DE_PYTHON_EMBUTÍVEL>'
dotnet run --project tests/AthenaRules.csproj --framework net9.0 -p:TargetFrameworks=net9.0
python -m unittest discover -s scripts -p 'test_*.py' -v
python scripts/verify_athena_v_ballistics.py -v
.\tests\Test-AthenaDeployment.ps1
.\scripts\Build.ps1 -GameRoot $GameRoot
.\scripts\Build.ps1 -GameRoot $GameRoot -AthenaVerification
```

O build imprime os caminhos, logs e SHA-256 dos assemblies. A DLL de verificação fica em `bin/verification/<execução>/dll/`. Para instalar a DLL de produção em uma cópia descartável, grave `asset-root.txt` na raiz do checkout e use o instalador transacional.

```powershell
Set-Content -LiteralPath asset-root.txt -Value $AssetRoot -Encoding UTF8
$ProductionHash = (Get-FileHash -LiteralPath bin/CupheadHallownest.dll -Algorithm SHA256).Hash
.\scripts\Install.ps1 -GameRoot $GameRoot -ExpectedSha256 $ProductionHash
```

## Registrar uma execução comparável

```powershell
$VerificationDll = '<DLL_DE_VERIFICAÇÃO>'
.\scripts\Run.ps1 -GameRoot $GameRoot -AssetRoot $AssetRoot -PortablePython $PortablePython -VerificationDll $VerificationDll -EvidenceDir '<PASTA_NOVA_DE_EVIDÊNCIA>' -Barrier 'Tute Door 1' -OriginTrace
```

Use `-OriginGravity` em uma segunda corrida curta para medir o perfil alternativo, com a mesma entrada e o mesmo passo físico. Use `-Extended` em outra corrida para progressão e chefes. A sonda roda dentro de Windows Sandbox descartável. O diagnóstico registra SHA da DLL, `Player.log`, `BepInEx.log`, `regression.json` e os CSVs `origin-physics`, `origin-visual`, `origin-effect`, `origin-audio` e `origin-parry`, com hashes no resultado. Compare vídeos usando o mesmo evento inicial e alinhe as capturas pelo primeiro quadro de movimento, contato ou som correspondente.

## Matriz de comparação

Todos os cenários abaixo aguardam execução em Windows.

| ID | Cenário | Aceitação |
| --- | --- | --- |
| O01 | Instalação e isolamento | Builds de produção e verificação com hashes distintos e todos os casos PowerShell aprovados. Cada execução usa slot 3 em sessão nova do sandbox e preserva os perfis do host. |
| O02 | Movimento, dash e salto | Compare as curvas vx/vy, entrada, saída e tempo de contato em 50, 60 e 120 Hz quando disponíveis. Verifique mira travada, saltos curtos, teto, paredes, plataformas, dash para baixo, Asas e Crystal Dash. Compare os dois perfis de queda. |
| O03 | Parry manual e auto | Tentativa aérea de 0,20 s, falha sem impulso, travamento até pousar, múltiplos acertos sem limite artificial e deduplicação até separar dos alvos. P. Sugar arma ao decolar/terminar dash. Confira cogumelos, espinhos, terreno, projétil rosa e P. Turret. |
| O04 | Relógio, inputs e Charm | Ligue os IDs a contato, pausa, fim e impulso. Compare 0,185 s e 0,13875 s e buffer final de 0,134 s. Repita com esquiva, tiro, pulo, pausa, perda de foco, F8, morte e cenas. Valide Whetstone contra inimigos e Heart Ring em 1/3/6. |
| O05 | Animação e mídia | Confira frame e pivô antes, durante e depois de salto, dash, tapa/machado, tiro, knockout e pouso. Pegue os clips WAV reais e posicionamento das partículas. Procure frames com sprites ausentes ou troca involuntária para o Cavaleiro. |
| O06 | Armas, EX e Supers | Teste as nove armas, nove EX e três Supers. Observe munição junto a Crawlid, canto, rampa e obstáculo. Confira orçamento/cadência do Cyclone, bloqueio em terreno, busca do Ghost e retorno da autoridade visual ao cancelar. |
| O07 | Campanha e saves | Primeira barreira, Dirtmouth, NPCs, bancos, Dream Nail, georochas, Quake, False Knight e chefes multifásicos. Confira máscaras após voltar ao save descartável. Compare com o baseline antes de usar a configuração Origin fora do sandbox. |
