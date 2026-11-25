# Operação Athena III

A correção está em `fix/athena-independent-audit`, criada a partir de `37d6cbb66731fc1df39e1bb460206d3608ac9fe1`. A tag anotada `v1.4-genesis-baseline` e a referência original de `main` apontam para `bf848e5f6a74a9315e334376a97339fc2c5e510e`. O bundle recebido passou em `git bundle verify`. Seu SHA-256 é `88da54cb1e50d1ad0327d11f895ad5922bbc84296bf3f4cbc9fe72ac134cc4d7`.

## Achados e correções

| Prioridade | Evidência em `37d6cbb` | Impacto e correção na branch |
|---|---|---|
| P0 | `ModEntry.cs:170–197`, `run_athena_verification.py:139–148,258–270`, `Restore.ps1:28–40`. Código de produção iniciava o slot 3 por tecla ou arquivo. Dois scripts apagavam saves por caminho fixo. | Removidos F10, auto-start e o atalho de abertura acionado por arquivo. O executor usa uma nova sessão Windows Sandbox, pastas de origem somente leitura, perfil isolado e cópia descartável do jogo. O slot 3 é escolhido pelo menu nativo. As rotinas de limpeza operam na instalação ou no diretório de evidências, sem apagar saves. |
| P1 | `run_athena_verification.py:170–276`. Qualquer marcador de vínculo permitia prosseguir. O retorno dependia somente da presença de `NullReferenceException`. | O verificador exige a mesma sessão em dois logs, `Tutorial_01`, Cuphead renderizado, slot 3, a transição nativa da barreira escolhida, passagem além dela e entrada posterior em Dirtmouth. Exige também medidas da sequência VFX, do renderer e os resultados das fixtures. O modo estendido exige evidências adicionais de progressão e do ciclo das Super Arts. |
| P1 | `InteractionBridge.cs:27–67,73–101`. A ausência de `IHitResponder` levava a eventos genéricos e, para tiros normais, uma tag arbitrária bastava para registrar impacto. | O despachante dá prioridade ao receptor de dano mais próximo. Adaptadores explícitos cobrem os callbacks C# de obstáculos e alavancas, a ação PlayMaker `ReceivedDamage` configurada para `damages_enemy` e o contrato `Hits` de `GeoRock` quando o estado declara a transição `HIT`. O carrier tem variáveis PlayMaker nomeadas e o colisor desabilitado para impedir uma entrega física paralela. |
| P1 | `CupheadBullet.cs:219–259`, `SuperManager.cs:162–168,211–218`. O mesmo alvo podia ser atingido por múltiplos colliders e a perfuração era consumida por contato. | O histórico acompanha a entidade de vida, o receptor especializado, o obstáculo ou a FSM selecionada. O projétil conta uma entidade por passagem e Roundabout rearma a ida e a volta separadamente. Cada pulso de Super rearma o histórico. Peashooter EX mantém cinco alvos distintos. Converge normal atravessa alvos, conforme a matriz da arma. |
| P1 | `SuperManager.cs:150–218`. O raio processava todos os resultados e o fantasma não verificava linha de visão. Os dois enviavam eventos a objetos sem contrato. | Energy Beam usa a ordem de distância e para em terreno sólido. Giant Ghost verifica a linha de visão até o destino. Ataques podem acionar contratos nativos específicos e respeitam a imunidade dos receptores. |
| P1 | `SuperManager.cs:83–197,221–235`, `ModEntry.cs:635–685`. Corrotinas sobreviviam a caminhos de desligamento do mod. Super II escrevia no mesmo estado de invulnerabilidade que a engine e o Smoke Bomb. | O disparo tem um ciclo de vida explícito, encerra em morte, transição, mudança de cena, F8 e desligamento, libera a animação e para seus próprios canais de áudio. A proteção de Super II e de Smoke Bomb usa o predicado de dano, sem reescrever as flags nativas de invulnerabilidade ou Shadow Dash. |
| P2 | `CupheadBullet.cs:355–400`, `BulletPool.cs:71–80,167–211`, `ModEntry.cs:389–439`. A normalização usava o primeiro sprite e existiam criações e arrays durante disparos e limpeza. | O atlas mede e guarda a maior extensão de cada sequência na inicialização. Os pools são pré-alocados e reaproveitam buffers de limpeza. A lógica de tiro reaproveita tabelas de arma, nomes e acessores. Buffers de física ainda crescem sob saturação. Os limites dos pools são 96 projéteis e 128 efeitos. Em saturação, o pool rejeita a nova instância e registra a contagem. |
| P3 | `CupheadHallownest.csproj:6`, `ModEntry.cs:13,125,167`. Projeto, identificação BepInEx e logs declaravam versões diferentes. | `Version` em `CupheadHallownest.csproj` gera a constante C# usada pelo atributo e pelos logs. A versão da branch é `1.4.1`. |

## Progressão e compatibilidade

A análise de metadados e IL consultou a distribuição Windows da API de modding `1.5.78.11833-77`. Ela confirma os callbacks `OnTriggerEnter2D(Collider2D)` de `BreakableObject`, `BreakablePoleSimple`, `VinePlatformCut`, `BreakableInfectedVine` e `BridgeLever`. Também confirma que `HitTaker.Hit` pode percorrer vários ancestrais e que a ação `ReceivedDamage` lê a FSM configurada e o valor `damageDealt`. A instalação alvo citada pelo projeto é `1.5.80.11835`. Os grafos e prefabs dessa instalação não vieram no bundle.

Dream Nail, feitiços nativos e Crystal Dash permanecem nos fluxos da engine. O teclado mantém as ações de Cuphead em V, Tab e Shift/Ctrl. Após adquirir a habilidade que compartilha uma ação do controle, o usuário pode manter o botão original para a habilidade nativa ou segurar o modificador de Cuphead configurável para a função de Cuphead. Essa decisão resolve a sobreposição das duas ações. A compatibilidade com controladores e remapeamentos depende de teste em jogo.

O modo estendido verifica a reação nativa a Dream Nail, Wall Jump, Crystal Dash, Quake seguido da flag de progressão, uma fase de atordoamento ou recuperação e a derrota de False Knight. Também exige um obstáculo ativado por ataque do tipo Spell, um mecanismo de progressão e cinco encerramentos observados de Super Arts. Esse conjunto cobre rotas representativas. Outros chefes, FSMs de cenas e a progressão integral permanecem pendentes.

## Execução registrada

| Verificação | Resultado |
|---|---|
| Integridade do bundle e identidade das referências originais | Confirmadas localmente com Git. |
| Verificador Python, `python -B -m unittest discover -s scripts -p 'test_athena_verification.py' -v` | 15 testes aprovados. São testes unitários do verificador com entradas de teste. |
| Sintaxe do C# com parser e consistência do diff | Verificações estáticas. Consulte o log entregue para os comandos e resultados. |
| Compilação de produção e verificação no Windows | Pendente. O ambiente disponibilizado executa Linux e não tem Windows Sandbox, .NET SDK nem a instalação Windows de Hollow Knight com as referências do projeto. |
| Execução do jogo, fixtures Unity, PlayMaker em runtime, perfis e progressão | Pendentes. Nenhuma versão de Hollow Knight foi iniciada. |
| Hash dos novos binários | Pendente. Nenhuma DLL nova foi compilada. Os hashes históricos nos documentos anteriores correspondem a outras revisões. |

Nenhum save real foi aberto ou modificado durante esta operação. Sprites, áudio original, screenshots históricos e arquivos de mundo permanecem nos mesmos objetos Git. A branch de correção está local, sem merge ou publicação.

## Reprodução no Windows

Use .NET SDK, uma instalação Windows licenciada de Hollow Knight com BepInEx, os atlas e áudios do projeto, Windows Sandbox e Python portátil 3.11 ou posterior. A compilação grava um log em cada diretório `bin/<modo>/<id>` e calcula o SHA-256 da DLL produzida. O build de verificação é separado do caminho que o instalador de produção utiliza.

```powershell
.\scripts\Build.ps1 -GameRoot "C:\Jogos\Hollow Knight"
.\scripts\Build.ps1 -GameRoot "C:\Jogos\Hollow Knight" -AthenaVerification
.\scripts\Run.ps1 -GameRoot "C:\Jogos\Hollow Knight" `
  -AssetRoot "C:\CupheadAssets" -PortablePython "C:\PythonPortable" `
  -VerificationDll "C:\CupheadHallownest\bin\verification\<id>\dll\CupheadHallownest.dll" `
  -EvidenceDir "C:\Evidencias\Athena-III-1" -Barrier "<nome interno da barreira>"
```

O nome interno da barreira seleciona o obstáculo de progressão, sem aceitar a quebra de um objeto decorativo diferente como evidência. O executor registra a lista de impactos nativos em `BepInEx.log`, inclusive candidatos que não correspondam ao seletor. Use um diretório novo por execução. No Sandbox, inicie o slot 3, atravesse King's Pass jogando de Cuphead e chegue a Dirtmouth. Feche o jogo normalmente para o executor coletar `BepInEx.log`, `Player.log` e `regression.json` com hashes dos logs e da DLL instalada.

Para o modo estendido, use `-Extended` e um `-Timeout` compatível com a campanha. F11 prepara a Super Art apenas na DLL de verificação dentro do Sandbox. Exercite separadamente morte, F8, transição, duração normal e saída final com uma Super ativa. Use o comando `validate` do verificador para reaplicar as assertions aos logs preservados.

Fonte de metadados usada na inspeção estática. [API de modding de Hollow Knight, distribuição Windows](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)
