# Horizon — campanha WebAssembly

## Recuperação estrutural de scripts-05

Prepare uma nova cópia descartável com Unity fechada. O comando verifica as fontes locais e prepara os arquivos. A compilação fica para uma etapa posterior.

~~~powershell
python -B native-web/Campaign/pass7.py surgical-structural-01 --snapshot "<export-pass7>" --reuse-cache --video-evidence "<attempt-scripts-05>/Player" --cuphead-data "<Cuphead_Data>"
~~~

- **S01.** O overlay grava em um temporário exclusivo e só o promove após o fechamento bem-sucedido. No WebGL, serializa as operações e aguarda o callback de IDBFS e o evento complete da transação. No framework de scripts-05, o callback antigo ocorria após a última requisição individual, quando a transação ainda podia abortar.
- **S02.** A prova compara por SHA-256 os 16 WebM da origem, de StreamingAssets e de regiões internas do DATA. Em scripts-05, as regiões somaram 102.377.734 bytes. O overlay altera apenas embeddedVideoClip dos 16 CinematicVideoReference após conferir os GUIDs. Preserva StreamingAssets, as fontes e os eventos das cinemáticas. Hashes e offsets ficam no pass7-patches.json local.
- **S03.** O portal requer novo staging. As URLs incluem a revisão SHA-256 dos recursos. O Worker aplica revalidação privada com ETag por sessão e verifica a sessão e a revisão antes de responder 304.
- **S04.** Cuphead_Data/sharedassets8.assets contém os originais sfx_DLC_Player_CharmHealer_ExtraHeart_01/02, path IDs 619 e 449. O importador local usa UnityPy, valida o SHA-256 do arquivo fonte e dos WAVs mono a 48 kHz, e grava as duas variações no grupo que o Heart Ring já procura. O diagnóstico reconhece esse grupo. A mídia fica na cópia descartável.
- **S05.** Os Animators de Dreamer Appear orb em level400, level401 e level402 têm path IDs 336, 332 e 330. Os três resolvem Remasker em sharedassets400.assets, path ID 12. O original contém zero camadas e zero clipes. O controlador e os FSMs foram preservados.

Testes leves a partir da raiz do repositório.

~~~powershell
python -B -m unittest discover -s native-web/Campaign
node --test native-web/Campaign/test-save-sync.mjs
npm.cmd --prefix native-web/portal test
~~~

Na futura validação do player, registre o hash de um slot válido em perfil descartável. Injete erro na escrita ou no fechamento do temporário, com um .new antigo presente. Confira retorno falso e hash preservado após recarga. Force abort do IndexedDB após sucesso da última requisição e confira o mesmo hash persistido. Retire a falha, grave novamente e compare o novo hash após recarga. Esses testes exigem uma build WebGL posterior.

### Checkpoint de integração recovery-06

A branch integra as alterações de efb9387 e fb3b04f sobre f26d889. O preflight estrutural usa uma cópia nova de integração-01 e o cache compatível. O comando abaixo prepara apenas o projeto. Em um clone já criado, omita --copy.

~~~powershell
python -B native-web/Campaign/recovery_preflight.py recovery-06 --copy --source-run integration-01 --cuphead-data "<Cuphead_Data>"
~~~

- A ponte WebGL aguarda uma sincronização anterior, suspende o sincronizador automático e captura o estado do slot antes da mutação. Em falha, aborta a transação e restaura o primário, a cópia de compatibilidade, os backups e os temporários do slot. Se a restauração falhar, suspende novas gravações e sincronizações pelo resto da sessão. Os testes simulados cobrem aborto tardio, sincronização automática após rollback, fila, callbacks e nova gravação.
- O relatório local structural-preflight.json registra a ordem das 501 cenas, as provas dos 16 WebM, os hashes dos dois WAVs importados e os hashes preservados do player de cinemáticas, Remasker e cenas dos Sonhadores. A importação pela Unity e os callbacks AOT ainda exigem a futura build.
- O patch visual existente recebeu correções em Multiply, no contrato de cinco passes de FastBlur, nos bindings de TMP Bitmap e no stencil condicional de TMP. Heat Effect usa as propriedades originais de velocidade e magnitude. TMP, UIBlur e Heat Effect seguem como aproximações. A revisão complementar de V05–V07 fica com o AGY. A aplicação do patch visual e a classificação gráfica restante ficaram fora deste checkpoint. Na retomada, aplique o patch visual depois dos genéricos e confira a preservação dos 24 shaders antes de abrir a Unity.
- O checkpoint termina antes da compilação integral. A comparação de tamanho, desempenho e capturas ainda depende de um player recovery-06. scripts-05 continua sendo a referência funcional.

### Final Forge

O patch visual consolida 0cd3bcc com a recuperação estrutural de 4af45b4. O gate compara a cópia descartável com o projeto preservado da integração, confere os três contratos de pós-processamento e valida os 33 shaders em um AssetBundle estrito com WebGL/GLES3. FastBlur usa cinco passes, FastBloom seis e LightBlur dois. Os 78 outros shaders e os 111 arquivos de metadados permanecem idênticos. TMP, UIBlur, Heat Effect e as reflexões continuam aproximações.

O gate usa HorizonVisualImportGate.Verify após copiar HorizonVisualImportGate.cs para Assets/Editor da cópia descartável. O resultado fica em gles3-shader-gate/gate.txt e shader-import.log. O AssetBundle é um artefato de teste local. O comando da build integral, depois de aprovado o gate e com Unity fechada, é o seguinte.

~~~powershell
python -B native-web/Campaign/pass7.py recovery-06 --build-only --unity "<Unity-2020.2.2f1>"
~~~

Para abrir o player isolado no Chromium, execute a partir da raiz do repositório. O roteiro opcional exercita as cenas iniciais, Dirtmouth e o slot 2 de um perfil descartável. A opção comparison usa somente a rota comum de medição, sem falhas injetadas. O contador de FPS mede intervalos do navegador em que o canvas recebeu chamadas de desenho WebGL2.

~~~powershell
$run = "native-web/obj/campaign-runs/recovery-06"
node native-web/Campaign/forge-route.mjs functional | Set-Content "$run/browser-steps.json" -Encoding ASCII
node native-web/Campaign/chromium.mjs "<chrome.exe>" "$run/Player" "$run/browser-functional" "$run/browser-steps.json" 240
node native-web/portal/tools/encode-unity-local.mjs "$run/Player" "$run/PlayerBrotli"
node native-web/portal/tools/verify-unity-local.mjs "$run/PlayerBrotli" "$run/portal-check" "<chrome.exe>"
~~~

A integração atual parte de 3680dad e incorpora o Pass 7 em 9f42b91. Use o export já preparado pelo AGY. O comando abaixo copia o projeto para o diretório descartável local, mantém a mídia importada e aplica somente os ajustes da campanha. A opção de cache usa a mesma versão do editor e exclui locks, PlayerDataCache e resultados de build anteriores.

~~~powershell
python native-web/Campaign/pass7.py integration-01 --snapshot "<export-pass7>" --reuse-cache --unity "<unity-2020.2.2f1>"
~~~

A cópia contém 3.101 PNGs nos quatro grupos de sprites, 176 WAVs e 36 PNGs de HUD. A verificação de entrada exige esses grupos e os arquivos já integrados do runtime estático. Os 111 shaders conferidos são idênticos byte a byte aos do export do Pass 7. O script preserva a lista de 501 cenas e seus índices, corrige por fileID seis destinos literais e a chegada de Crossroads_21 em Crossroads_22. A porta dinâmica de Dream_Backer_Shrine conserva o FSM Door Control como responsável pelo destino. Seus campos de fallback apontavam para um valor sem cena.

Os seis GUIDs encontrados no levantamento anterior identificavam parâmetros expostos de quatro AudioMixers. A busca de dependências agora exige a forma serializada de PPtr com fileID e GUID. O runtime WebGL passa a usar o proxy PlayMaker persistente, sem depender só da presença de um GameObject com o nome esperado. Os vídeos originais já presentes no export são copiados localmente para o player e acessados por URL pelo VideoPlayer WebGL. O fluxo de cenas do host e as rotinas de salvamento continuam responsáveis pela progressão. [API de caminho para vídeo WebGL, Unity 2020.2](https://docs.unity3d.com/es/2020.2/ScriptReference/Application-streamingAssetsPath.html)

Para inspecionar no Chromium um player local, use um novo diretório de evidência sob obj. O teste registra os eventos do console, recursos HTTP, heap Wasm e métricas do navegador em um perfil descartável. O argumento de passos aceita uma lista JSON com cliques, teclas, esperas e capturas. Um passo `{"expectScenes":["Pre_Menu_Intro","Menu_Title"],"seconds":60}` exige essas cenas na ordem indicada. Um passo `{"reload":true}` aguarda a inicialização de uma nova página na mesma origem. Para reabrir o mesmo perfil descartável em outra execução, forneça o caminho de `browser-report.json` depois do arquivo de passos e do tempo de inicialização.

O passo `{"diagnosticScene":"Town"}` chama `GameManager.LoadScene` e exige o evento de carregamento. Reserve essa opção para visualizar a cena ou iniciar um teste em uma região. A chegada por um portão e a progressão anterior exigem um percurso com os controles do jogo.

~~~powershell
node native-web/Campaign/chromium.mjs "<chrome.exe>" "<player>" native-web/obj/chromium-attempt-01
node native-web/portal/tools/stage-unity.mjs --inspect "<player>"
node native-web/portal/tools/encode-unity-local.mjs "<player>" native-web/obj/portal-encoded-01
node native-web/portal/tools/verify-unity-local.mjs native-web/obj/portal-encoded-01 native-web/obj/portal-attempt-01 "<chrome.exe>"
~~~

O planejamento do portal mede os arquivos reais, a quantidade de partes por recurso e o total de arquivos resultantes. Workers Free permite 25 MiB por ativo, 20.000 arquivos por versão e até 50 subrequisições por requisição. O portal usa a divisão já existente com partes de 24 MiB e até 44 por recurso. A primeira build integral contém 1.155.022.831 bytes nos recursos servidos, incluindo 1.018.227.966 bytes no .data. A cópia Brotli local reduz o total a 957.098.742 bytes e o .data a 846.181.392 bytes. Essa variante usa 57 arquivos do jogo, com 34 partes para o .data, e passou no workerd local por meio de sessões autenticadas. Trata-se de viabilidade pelos limites de arquivos e requisições. O tempo de CPU, a latência e a memória em produção ainda exigem medição. [Limites do Cloudflare Workers](https://developers.cloudflare.com/workers/platform/limits/)

O verificador local provisiona um convite e credenciais descartáveis no Miniflare. Testa autenticação de jogador e administrador, presença e os quatro recursos reais do player. Também testa o bloqueio de acesso anônimo, o tipo `video/webm` e a integridade de cada arquivo local de `StreamingAssets/Cinematics`. A primeira build integral em Brotli passou com os 16 vídeos. O verificador grava os hashes retornados pelo Worker em `verification-report.json` no diretório de saída.

Com o caminho opcional do Chromium, o verificador abre o portal em loopback e usa outro convite descartável para passar pelo formulário, receber a sessão e abrir `/play`. O teste aguarda o canvas do Unity concluir a inicialização e grava a captura, os eventos HTTP e uma amostra dos processos em `chromium/browser-report.json`. No Pass 7, esse percurso chegou ao player em cerca de 34,9 s a partir do clique em **Jogar**.

No pacote Brotli verificado, a resposta maior usa 34 leituras de partes, duas consultas a Static Assets e uma consulta D1 de sessão. São 37 operações no caminho observado no código, abaixo do limite de 50 do Workers Free. Para 50 jogadores durante oito horas, um heartbeat a cada 120 segundos produz 12.000 chamadas e até 12.000 atualizações de presença, antes de logins e cargas. As cotas diárias da conta incluem 100.000 chamadas Workers, 100.000 linhas escritas e cinco milhões de linhas lidas no D1, que tem 5 GB de armazenamento por conta. O Worker pode entregar a resposta de `.data` acima de 512 MB, mas esse tamanho ultrapassa o limite de cache CDN por arquivo no plano Free. As partes estáticas individuais ficam abaixo de 25 MiB. O desempenho dentro dos limites de 10 ms de CPU por requisição e 128 MB de memória por isolate, além da experiência de download em produção, exige medição no serviço. [Limites do Cloudflare Workers](https://developers.cloudflare.com/workers/platform/limits/) · [Cotas Cloudflare D1](https://developers.cloudflare.com/d1/platform/pricing/)

Uma tentativa nova reutiliza a cópia existente e escreve Player, logs e relatórios num diretório próprio. A primeira build gerou o player das 501 cenas e concluiu IL2CPP e Emscripten. A Unity sinalizou 11.290 erros de limpeza no editor, com 7.333 em `tk2dSprite` e 3.957 em `tk2dUtil`. A tentativa `clean-02` gerou um player com os 3.957 erros de `tk2dUtil` e nenhum erro de `tk2dSprite`. O lançador rejeitou os dois resultados. As correções do 2D Toolkit preservam os ativos persistentes durante a compilação e conservam a limpeza normal no player em execução.

`clean-03` chegou a 501 cenas abertas com zero ocorrências das duas mensagens de descarte do 2D Toolkit. O log termina na compilação do shader `Hidden/Internal-DeferredShading`, perto do encerramento com status `-1` após o limite da sessão. O diretório da tentativa contém o relatório de dependências e o log. O player, o relatório final da Unity e o relatório de arquivos empacotados ficaram pendentes. A próxima tentativa usa o mesmo projeto e `Library` com um novo diretório de saída.

~~~powershell
python native-web/Campaign/pass7.py integration-01 --build-only --attempt clean-04 --unity "<unity-2020.2.2f1>"
~~~

Após uma build limpa, `--scripts-only-from` copia seu player para a nova tentativa e solicita à Unity a recompilação dos scripts. A opção serve para mudanças de código em uma campanha com os mesmos dados importados e a mesma lista de cenas. A tentativa original conserva o player e os relatórios.

~~~powershell
python native-web/Campaign/pass7.py integration-01 --build-only --attempt scripts-05 --scripts-only-from clean-04 --unity "<unity-2020.2.2f1>"
~~~

### Resultado de `clean-04`

A Unity concluiu a build das 501 cenas em 3.813 s com resultado `Succeeded`, **zero erros** e 702 avisos. O relatório de dependências tem uma entrada para cada cena. As duas mensagens anteriores de descarte do 2D Toolkit tiveram zero ocorrências. O player e os relatórios estão em `obj/campaign-runs/integration-01/Attempts/clean-04`.

| Medida do player | Resultado |
| --- | ---: |
| Recursos servidos, sem Brotli | 1.155.019.157 bytes |
| Recursos servidos, com Brotli | 957.153.342 bytes |
| `.data.br` | 846.231.795 bytes em 34 partes |
| `.wasm.br` | 7.976.631 bytes |
| Arquivos do jogo preparados para Static Assets | 57 |
| Clique em **Jogar** até inicialização autenticada no Chromium local | 112,5 s |
| Pico de working set do renderer durante esse carregamento | 1,80 GiB |

O carregamento autenticado de `clean-04` passou no Chromium. A verificação local confirmou o convite, as sessões de jogador e administrador, a presença, os hashes dos quatro arquivos principais e dos 16 vídeos. O relatório `obj/portal-full-04-chromium/verification-report.json` e o registro em `chromium/browser-report.json` na mesma saída contêm os detalhes. O caminho de maior resposta mantém 37 operações no Worker. A medição local cobre a inicialização do jogo pelo portal e a memória naquele carregamento.

No teste jogável, o relatório `obj/chromium-clean-04-play/browser-report.json` identifica o Wasm pelo SHA-256 `e0478d725623bbf7efc166ad9225b27219ada1cda22c043e38782eaeaaa54ba7`. O runtime carregou os 45 clipes sem emitir `CH_PARRY_SPRITES`, após a validação dos oito pares. A sessão abriu o slot descartável em Dirtmouth e desceu pelo poço para as Encruzilhadas Esquecidas. O heap Wasm era de 512 MiB e o renderer atingiu 2,49 GiB de working set. A sessão ainda não confirmou a troca rosa durante um Parry bem-sucedido.

### Candidato `scripts-05` para homologação pelo AGY

O player local fica em `obj/campaign-runs/integration-01/Attempts/scripts-05/Player`. Preserve `clean-04` como rollback. A Unity 2020.2.2f1 abriu novamente as cenas com a opção `BuildScriptsOnly` e concluiu em 3.613 s, com 501 cenas, zero erros e 702 avisos. O SHA-256 do Wasm sem compressão é `093674fb02f3764e98f2fd4cbaf5e874c4d9514bcef7b89dca814d849f462720`.

O pacote em `obj/full-05-encoded` contém 957.126.094 bytes servidos. O `Player.data.br` tem 846.186.367 bytes e usa 34 partes. O `Player.wasm.br` tem 7.994.811 bytes. `obj/portal-full-05-chromium/verification-report.json` registra 57 arquivos do jogo, os hashes dos quatro arquivos principais e 16 vídeos. O teste local com convite e presença carregou o Unity em 113,1 s e registrou pico de 1,81 GiB no renderer. O pacote e as capturas ficam no disco local.

Os limites de arquivos e subrequisições do Free comportam o candidato. A resposta maior usa 37 operações estimadas no Worker. O pacote inicial exige cerca de 855 MB de transferência pelos quatro arquivos principais, o equivalente a aproximadamente 4 min 34 s a 25 Mbit/s antes de sobrecarga. A resposta agregada excede o teto de cache CDN de 512 MB por arquivo no Free. Cada parte estática cabe no limite individual de 25 MiB. CPU, memória do isolate e tempo de download em produção ainda precisam de medição na infraestrutura real. [Limites do Cloudflare Workers](https://developers.cloudflare.com/workers/platform/limits/) · [Cotas Cloudflare D1](https://developers.cloudflare.com/d1/platform/pricing/)

Para a homologação independente, use o candidato local e um perfil descartável do Chromium. A matriz ao fim deste documento identifica os percursos de campanha, combate e progressão a cobrir. Registre a versão do navegador, o SHA-256 do player, as cenas percorridas e capturas dos resultados. Priorize progressão natural e a passagem por cenas de chefes até a vitória. As aberturas diretas registradas neste relatório cobrem diagnósticos específicos.

O teste de regressão em `obj/chromium-save-05` criou o slot 2 em um perfil descartável, chegou a Dirtmouth pela subida das Encruzilhadas e sentou no banco (`8.png`). O IndexedDB passou a conter `user2.dat` antes de qualquer saída pelo menu. O slot reapareceu na seleção após recarregar a página e Cuphead voltou ao mesmo banco (`9.png`, `10.png`). `slot-before-bench.json`, `slot-after-bench.json` e `slot-after-reload.json` registram os hashes observados.

No mesmo perfil, o menu F2 exibiu as nove opções no Shot A (`11.png` a `19.png`). `Tab` ativou Spread no Shot B e voltou a Crackshot no Shot A (`21.png`, `22.png`). Uma segunda recarga conservou as duas armas e o charm Coffee no slot 2 (`24.png`). A verificação do catálogo cobre seleção e persistência. A matriz de combate ainda exige os EX e Supers correspondentes em jogo.

Na descida seguinte às Encruzilhadas, o EX de Crackshot abriu uma torre rosa (`26.png`). O Parry mostrou a pose rosa de Cuphead no contato (`29.png`) e lançou a torre para a direita (`30.png`). O `browser-report.json` da sessão identifica o Wasm do candidato e registra 45 clipes carregados sem aviso `CH_PARRY_SPRITES`. O heap Wasm foi de 512 MiB, com pico de 2,57 GiB de working set do renderer durante a sessão jogável. O console ainda sinaliza a ausência de `sfx_player_health_up`, usado pelo Heart Ring.

O candidato está pronto para a rodada independente. A cobertura atual inclui o banco e a seleção de armas, o EX e o Parry descritos acima, além dos percursos e combates de diagnóstico listados abaixo. Permanecem abertos os percursos completos de progressão, as vitórias contra chefes e a matriz integral de combate.

## Evidência no Chromium

- O relatório local em obj/chromium-full-play/browser-report.json registra Pre_Menu_Intro, Menu_Title, Opening_Sequence, Knight_Pickup e Tutorial_01. Prologue e Intro emitiram os eventos de preparação e início. A captura 4.png mostra Cuphead e seu HUD no tutorial.
- A sessão `obj/chromium-full-resume` registrou combate básico com coleta de Alma e Geo, efeito de EX com consumo de carta (`17.png`) e Dash com deslocamento e animação (`70.png`). Após recarregar a página, a seleção de perfil mostrou King’s Pass e 20 Geo (`47.png`). O carregamento devolveu o controle de Cuphead com 20 Geo (`48.png`). O dano baixou o HP de 5 para 4 (`114.png`), Focus restaurou 1 HP por 33 de Alma (`115.png`) e, depois de outra sequência de dano, a morte e o retorno a King’s Pass repuseram 5 HP e zeraram o Geo (`136.png` e `137.png`). O relatório da sessão registra o carregamento de `Tutorial_01` após a morte. O teste usou o primeiro player de diagnóstico e um perfil descartável.
- No tutorial, o teste mediu 512 MiB de heap Wasm. O renderer associado ao jogo estava com cerca de 2,21 GiB de working set e 2,18 GiB de memória privada. São amostras naquele ponto da sessão.
- A primeira build rejeitou os oito pares rosas de Parry. Os 16 PNGs locais têm tamanhos de recorte distintos entre cada par. Os metadados coincidem em todos os pares, com pivô normalizado `(0,50, 0,38)` e PPU `0,9142857`. A integração WebGL trata PNGs independentes que ocupam a textura inteira como recortes distintos e compara seus pivôs normalizados. A troca mantém os sprites já importados e a sequência de oito quadros a 30 FPS. A verificação de atlas empacotado continua exigindo o retângulo e pivô em pixels.
- Em `obj/chromium-campaign-diagnostic`, Dirtmouth abriu por carregamento direto (`2.png`). Pelo poço, os controles do jogo acionaram a descida para `Crossroads_01` (`8.png`) e a subida para Dirtmouth (`39.png`). O relatório registra ambas as transições como aditivas. Cuphead usou o banco (`30.png`, `42.png`) e ouviu Elderbug (`34.png`). O texto do diálogo teve contraste baixo. Em dois testes, recarregar a página após sentar retornou a King’s Pass (`35.png`, `36.png`, `43.png`, `44.png`), inclusive após chegar a Dirtmouth pela subida nativa. O resultado do banco difere do teste de persistência após sair pelo menu.
- A arena `GG_Gruz_Mother` abriu por carregamento direto. Gruz Mother atacou Cuphead e os disparos do jogador atingiram a chefe e renderam Alma (`45.png`, `52.png`, `55.png`). A entrada por Godhome e a vitória continuam pendentes.
- `obj/chromium-regions-check/browser-report.json` registra a abertura direta de Greenpath, City of Tears, Crystal Peak e Deepnest. City of Tears também carregou `Ruins1_17` pela rota aditiva durante o percurso. Na arena `GG_False_Knight`, aberta por diagnóstico, o jogador disparou enquanto o chefe saltava e atacava (`16.png`, `19.png`).
- O mesmo relatório registra duas operações de troca do arquivo de slot. Ao sentar no banco, o jogo gravou no sistema de arquivos virtual, porém o SHA-256 do slot persistido permanecia igual depois de quatro segundos. Ao escolher **Quit to Menu**, o navegador registrou a sincronização, o hash mudou e o slot abriu novamente em Dirtmouth (`31.png`, `33.png`). O patch usa `JS_FileSystem_Sync` da Unity após gravação ou limpeza bem-sucedida de um slot WebGL. [Persistência do sistema de arquivos WebGL](https://docs.unity3d.com/es/2018.3/Manual/webgl-debugging.html)

## Baseline de auditoria

A base da branch é o portal em 02e4f9e, que contém a integração estática c33579c. O commit 51722ad do AGY está em outra linha de desenvolvimento e serviu de referência para a inicialização com cinco cenas, o editor, o formato Wasm e a exclusão dos SDKs Windows. A campanha usa a ordem de EditorBuildSettings.asset do export, incluindo as cenas auxiliares entre o menu e o tutorial. Trocar a ordem alteraria os índices nativos.

## Inventário e testes

Requer Python 3.12+ e, para a integração estática, .NET SDK 9. Execute a partir da raiz do repositório.

~~~powershell
python native-web/Campaign/inventory.py "<export-local>" native-web/obj/campaign-audit
python -m unittest discover -s native-web/Campaign -v
dotnet run --project native-web/StaticIntegration -- test
dotnet run --project tests/AthenaRules.csproj --framework net9.0 -p:TargetFrameworks=net9.0
~~~

O inventário preserva a ordem validada de 501 cenas. O total coincide com as entradas habilitadas no export, os arquivos .unity do disco e os arquivos levelN da instalação Windows de teste. O checksum de cenas detecta remoção, substituição, reordenação ou desabilitação. O SHA-256 de EditorBuildSettings.asset identifica a entrada usada para gerar a lista.

| Saída local | Conteúdo |
| --- | --- |
| scenes.txt | Caminhos habilitados na ordem original. |
| inventory.json / assetGraph | Relações diretas por GUID no YAML e nos metadados, tamanho em disco e GUIDs sem resolução local. Os nós transitivos são alcançáveis a partir da cena ou do recurso. |
| inventory.json / transitions | Origem, objeto, fileID, destino e portão de cada TransitionPoint, nome de cena dos BossScene e cargas aditivas ou antecipadas serializadas. |
| inventory.json / serializedEvidence | Objetos e componentes de chefes, diálogos, NPCs, bancos, persistência e obstáculos. Para FSMs relevantes, identifica objeto, FSM e ações declaradas de navegação, conversa, respawn e progressão. |
| inventory.json / codeSceneLiterals | Destinos literais reconhecidos no C# do host. |
| inventory.json / nativeImports | Bibliotecas indicadas por DllImport no C# do host. |
| inventory.json / errors e review | Falhas verificáveis de registro, destino ou portão e candidatos que dependem de prefab ou de código. |

O teste de portão procura o nome de um GameObject no destino porque a entrada nativa aceita esse fallback. A presença do nome deixa pendente o teste de ativação, cena aditiva, duplicidade efetiva e posição do herói. dreamGate é calculado em execução. A ferramenta preserva ações declaradas de PlayMaker, inclusive ações condicionais e desabilitadas. Ela não executa os FSMs, resolve destinos montados em variáveis nem atribui a cada NPC um roteiro completo. O diagnóstico de GUIDs também pode incluir referências a pacotes ou importadores ausentes do recorte local. Use o relatório do AssetDatabase para confrontar a visão do importador.

No export local, a ferramenta encontrou 25.029 nós de dependência e 1.006 referências serializadas de destino. São 923 em TransitionPoint, 64 em BossScene e 19 em SceneAdditiveLoadConditional. O catálogo inclui 5.000 FSMs com ações relevantes, 63 BossSceneController e 2.343 PersistentBoolItem. Seis GUIDs de dependência ficaram sem resolução local.

Sete destinos de componentes TransitionPoint habilitados estão fora da lista de build. Entre eles, Deepnest_east_07 diverge da capitalização registrada e Crossroads_01 traz bot1 no destino e Town no portão. A passagem de Crossroads_21 para Crossroads_22 indica bot2, ausente entre os objetos serializados do destino. O C# também referencia Intro_Cutscene e TestInputManager, ausentes na lista. A auditoria registra esses casos para reproduzir em execução, pois o estado da cena ou um FSM pode alterar o destino efetivo.

## Compilação local

Use o editor Unity 2020.2.2f1 existente com seu módulo WebGL. Forneça uma pasta local com a mídia importável de Cuphead descrita em [Integração estática](../STATIC-INTEGRATION.md). Ela deve conter atlas_player, atlas_weaponcharms_dlc, atlas_playerfx, audio e hud. Cada atlas pode ser um SpriteAtlas ou uma árvore de sprites com seus metadados de importação.

~~~powershell
python native-web/Campaign/prepare.py "<export-local>" "<midia-cuphead>" campaign-01 --unity "<unity-2020.2.2f1>"
~~~

O script escreve sob native-web/obj/campaign-runs/campaign-01. Ele valida o inventário, copia Assets, Packages e ProjectSettings, adiciona a integração estática e executa apenas a cópia descartável. A opção --prepare-only termina depois da preparação sem abrir o editor. Use um nome novo para cada tentativa. O lançador verifica processos Unity antes de preparar e imediatamente antes de abrir o editor. Um bloqueio de arquivo impede lançamentos concorrentes pelo script neste workspace Windows. Mantenha as aberturas manuais do editor fora da janela do build.

O método Unity confere a lista importada e escreve unity-dependencies.jsonl, com dependências transitivas por cena via AssetDatabase.GetDependencies. O relatório detalhado registra os bytes de cada entrada empacotada em unity-packed-assets.jsonl e o resultado em build-status.json. O critério do script é resultado Succeeded, zero erros e index.html presente. O build de diagnóstico começa com 512 MiB no heap, stripping gerenciado Low, engine stripping desligado e compressão desabilitada para facilitar a comparação local com o AGY. A pasta Player é uma saída local. Mantenha o projeto de trabalho, os relatórios gerados e o player sob obj, fora do Git e do portal.

O preflight bloqueia problemas de lista, GUID, destino e portão. A opção --diagnostic permite compilar para investigar destinos ou portões já sinalizados no inventário. Uma cena ausente, desabilitada ou fora da ordem validada continua impedindo a compilação.

Para rodar um player gerado em PC, inicie um servidor local por HTTP em uma origem de teste e abra o endereço fornecido pelo servidor. Use um perfil descartável. Se precisar reproduzir o ambiente móvel, use um servidor de teste restrito aos aparelhos autorizados. Registre versão do navegador, dispositivo e commit do build.

## Diagnóstico de compatibilidade

| Evidência | Implicação para a campanha |
| --- | --- |
| O REA 6.7.0 inspecionou Assembly-CSharp.dll da instalação de teste. Identificou Unity Mono/CIL, 15 entradas ImplMap e referências gerenciadas a PlayMaker, GalaxyCSharp e XGamingRuntime. SHA-256 5e3196585646feeaf8e99289fc1a7c35be27a9972595a9acb2f3305f400cbaa5. Evidência ev_73a40cf00a8f046ddc14f80f799c21dbc85764386c25383d11ac265902b7970a. | O binário original tem dependências de plataforma. O export também declara InControlNative e XInputInterface32/64. Verifique a seleção de entrada WebGL e exercite menu, teclado e gamepad no player. O build aplica as exclusões Galaxy e Xbox do AGY na cópia. |
| O log do tutorial AGY marca Succeeded com 85 erros e 644 avisos. O Inspector da abertura acusa um script inválido em ConfigManager, na cena Pre_Menu_Intro. | Use o log da campanha para reproduzir e localizar cada erro de importação e serialização. Resolva os componentes inválidos na revisão portátil do host antes de aceitar o build. |
| O export contém 16 arquivos de vídeo .webm, com cerca de 102 MB no total. A campanha passa por abertura, viagens e finais. | Verifique áudio iniciado por gesto do usuário, suporte ao codec, evento de conclusão e avanço ao pular cena. Teste os finais com Safari em aparelho real. |
| O host usa Application.persistentDataPath e o runtime estático usa PlayerPrefs, com os hooks de suspensão de HP transitório no salvamento. | Verifique ida e volta de salvamento por slot, carregamento após fechar a aba e menu após morte. Use perfis de navegador descartáveis e controle a origem HTTP de cada build. |
| O host carrega cenas por nome, valores do PlayerData, FSMs e cenas aditivas. O PlayMaker e a reflexão atravessam o linker IL2CPP. | Comece com Low e engine stripping desligado. Aumente stripping após medir o ganho e cobrir tipos alcançados por FSM, reflexão e serialização com verificações de execução. |

O REA confirmou metadados do PE gerenciado sem executar ou decompilar o assembly. A contagem dos arquivos levelN e o mapa de cena vieram dos arquivos locais e do YAML. Os cinco testes de equivalência dos hooks passaram. O staging casou as assinaturas de 12 arquivos do host e gerou 35 arquivos do runtime. O Roslyn da Unity compilou o overlay com a resposta de compilação WebGL local ajustada para o novo staging, e a verificação de metadados passou para os 145 tipos estáticos. A função de build também foi compilada contra as APIs locais da Unity 2020.2.2f1. Essas verificações cobrem a integração por código. A cobertura de cena real ainda depende de importação, IL2CPP e execução no navegador.

## Carregamento e perfil de memória

Mantenha o pacote inteiro local ao player. Preserve o fluxo do host em GameManager e SceneLoad. O host já carrega a próxima cena de forma assíncrona e aditiva, controla a ativação e tem pontos para descarregar a anterior e chamar Resources.UnloadUnusedAssets. A primeira iteração deve medir o custo desse fluxo antes de acrescentar preloads. Reserve a sobreposição de cenas para passagens confirmadas pelo jogo e faça o descarregamento em telas de transição quando o perfil mostrar benefício. Registre separadamente os recursos globais residentes, incluindo atlases e áudio de Cuphead carregados via Resources.

O tutorial local contém 148.409.086 bytes de .data e 29.800.957 bytes de Wasm. Use esses números como referência de partida para cinco cenas. O tamanho em disco dos YAML do export, 3.628.161.254 bytes, não estima sozinho o player, porque há dependências compartilhadas e formatos de importação diferentes. Para cada build registre bytes de .data e Wasm, pico do processo/aba, tamanho e pico do heap Wasm, texturas, áudio e latência até controle. O navegador mantém a versão descomprimida do .data no sistema de arquivos virtual. Descarregar objetos reduz memória residente do motor, enquanto compactar a resposta HTTP reduz a transferência. [Manual de memória WebGL, Unity 2020.2](https://docs.unity3d.com/2020.2/Documentation/Manual/webgl-memory.html)

| Alvo | Experimento |
| --- | --- |
| PC | Compare início frio e quente, carga de vídeo, retorno ao menu e repetição de uma transição pesada. Use os maiores itens de unity-packed-assets.jsonl para priorizar textura, áudio e vídeo. Meça resolução nativa e buffers de renderização. |
| Android | Use Chrome em aparelho intermediário e pressione o limite com aba em segundo plano, retomada e repetição de cargas aditivas. Compare escala de renderização e importação WebGL de textura. Confira suporte ao formato de compressão no dispositivo e custo de fallback. |
| iOS | Use Safari em modelos físicos com diferentes capacidades. Registre recarga da aba, perda do contexto, áudio após gesto e persistência após fechar e reabrir. Compare resolução reduzida e cenas com picos de vídeo. |

O manual WebGL dessa versão exclui dispositivos móveis do suporte oficial. Android e iOS são alvos experimentais e os orçamentos finais de memória dependem dos picos medidos em dispositivos reais. Pare a rodada se houver morte da aba, erro de alocação, perda de contexto ou falha de progressão. [Compatibilidade de navegadores, Unity 2020.2](https://docs.unity3d.com/2020.2/Documentation/Manual/webgl-browsercompatibility.html)

## Aceitação no navegador

| Percurso | Verificação |
| --- | --- |
| Abertura, menu, tutorial, Dirtmouth e primeira descida | Cena e portão corretos, um único herói, câmera, cutscene, ativação de Cuphead, saída e retorno ao menu. |
| Cidade, estações, bancos e NPCs | Conversa e loja, banco, ida e volta de Stag, morte, respawn, save/reload e slots independentes. |
| Habilidades, portas e obstáculos | Aquisição e desbloqueio de habilidades, transições com travas, pranchas, vinhas, paredes falsas e pogo em perigos. Confira a ponte damages_enemy e a autoria de IHitResponder. |
| Campanha, sonhos, Coliseu e Godhome | Mudanças de fase, cena aditiva, entrada e retorno de sonho, restauração de HP no Pantheon, variantes de chefes, retorno às rotas normais e finais. |
| Personagem e combate | Oito direções usando somente teclado/direcional/analógico, nove armas e EX, três Supers, HUD, parry e hit-stop mesmo ao mudar de sala. Use a matriz de fidelidade do repositório. |

Na auditoria de 3680dad, a mídia de Cuphead consultada era parcial. A integração atual usa os recursos já importados no Pass 7.
