# HORIZON — Aceitação final desktop e paridade

**APROVADO PARA TESTE PRIVADO COM RESSALVAS.** Branch `feat/native-web-surgical-integration`. O player selecionado é **recovery-06 / terminus-save-02**, produzido antes desta rodada e homologado inicialmente em `aa28c14`. A rodada preservou os artefatos, sem alteração no runtime ou recompilação. A cobertura vale para os cenários abaixo.

## Execução e integridade

Na raiz do workspace, execute o servidor local e abra `http://127.0.0.1:8080/`. Use Ctrl+C para encerrar.

~~~powershell
$attempt = 'native-web/obj/campaign-runs/recovery-06/Attempts/terminus-save-02'
python -m http.server 8080 --bind 127.0.0.1 --directory "$attempt/Player"
~~~

O status preservado da build registra **501 cenas, zero erros e 702 avisos**. Recalculei o tamanho e SHA-256 dos quatro arquivos de partida e dos 16 vídeos externos do player. Todos correspondem a `$attempt/player-checksums.json`. Os SHA-256 do DATA e do WASM Brotli também conferem. O pacote e a verificação autenticada anteriores ficam em `$attempt/PlayerBrotli` e `$attempt/portal-check`.

| Arquivo | SHA-256 |
|---|---|
| DATA | `b83ccd9f39d2d3e8f54ed8333a608a59cb26b20ab4279823ca6efdb854d5bcd8` |
| WASM | `8eaf6f3022b0f7d151db0da5c3e2f27faf0f6c22fdfab70a03f1ed7961df7949` |
| DATA Brotli | `c06ec59a8c74d0575208a517a8a9fcbfbd27457d347e0edef513dd0d9a75d983` |
| WASM Brotli | `3b7c7b22b0a5c5dce3fea3ae8aa295c59a15e299d3d1b39dc68176a84ebf1ddc` |

## Funcionamento e progressão

As novas capturas e os roteiros de entrada ficam em `$attempt/final-acceptance/browser`. O teste retomou uma cópia descartável do perfil de Dirtmouth.

| Cobertura | Resultado |
|---|---|
| Inicialização e slot em Dirtmouth | Aprovados no Chromium. O slot carregou no banco após recarga. |
| Dirtmouth → Encruzilhadas → Dirtmouth | Aprovado com entrada e retorno jogáveis. O personagem desceu a partir de Dirtmouth e acionou `ASCEND` com ↑ nas Encruzilhadas. Capturas `13.png`, `18.png` e `19.png`. |
| Abertura → King's Pass | Aprovado em slot novo pela sequência normal. O log registra o início de Prologue e Intro. Movimento, salto e tiros no trecho inicial, com ganho de Alma e de Geo no HUD. Capturas `42.png`, `46.png` e `53.png`. |
| Equipamento e combate | Heart Ring selecionado no menu F2, com Crackshot, Spread e Super I visíveis em `5.png`. O EX de Crackshot criou uma torreta rosa em `15.png`. |
| Parry e Heart Ring | O log registra o disparo da animação de Parry. Contato com a torreta, cura por Parry e áudio em jogo ficaram inconclusivos. A captura `17.png` mostra o HP ainda em 5/5. O inventário da build confirma os dois WAVs originais. |
| Salvamento e portal | Evidência Terminus reutilizada. Escrita recusada e abort tardio preservaram o slot. A nova escrita foi recuperada após recarga. Convite, login, revogação, presença administrativa, bloqueio anônimo, isolamento, ETag privado e integridade passaram no staging local anterior. |
| Cobertura restante | Sem veredito para a matriz das nove armas e EX, os três Super Arts, dano, invulnerabilidade, morte, objetos dependentes do Nail, vitórias e eventos de Gruz Mother e False Knight, demais rotas e integração dos Sonhadores. |

A cobertura anterior de movimento, salto, tiros, Dash e reprodução das duas cinemáticas iniciais permanece registrada em [TERMINUS.md](TERMINUS.md). No caminho do Heart Ring, `src/ParryBridge.cs:476` solicita a recompensa após contato com multiplicador positivo, e `src/CupheadCharmSystem.cs:211` decide se o marco dá cura e chama o áudio. Sem contato e cura comprovados, o trecho não sustenta uma correção nem classificação de defeito.

O `browser-report.json` da sessão mostra a ordem dos carregamentos e as mensagens de console. As aberturas diretas de `Tutorial_01` e `Fungus1_04` produziram falhas de contexto de entrada (`GameManager.cs:1706`) e, em Greenpath, de localização do piso (`HeroController.cs:5870`). A transição natural de volta a Dirtmouth ocorreu antes delas. Também houve mensagens de pointer lock do Chromium e de procura de tilemap em `Opening_Sequence` (`GameManager.cs:2079`–`2099`). A abertura prosseguiu até King’s Pass. A sessão terminou após a amostra de FPS, com fechamento do navegador e do servidor.

## Registro de regressões e investigação visual

**OP-01 · P1 · Parallax percebido.** O comportamento esperado é que planos a profundidades distintas se desloquem a velocidades diferentes durante o movimento de câmera. Em Dirtmouth, movi Cuphead horizontalmente no chão entre as capturas Chromium `11.png` e `12.png`, com a mesma resolução e sem trocar de cena. Por correlação normalizada de recortes em escala de cinza, a grade em primeiro plano deslocou-se **−347 px** e duas referências da casa ao fundo deslocaram-se **−252 px** no mesmo eixo, com **95 px de deslocamento relativo**. A variação vertical medida foi 0 px. Isso comprova parallax geométrico naquele trecho. Desfoque, neblina, luz e Bloom ficaram fora da medida.

Em King's Pass, fiz a mesma verificação após a entrada normal em um slot descartável. Entre `44.png` e `45.png`, uma rocha baixa em primeiro plano moveu-se **−343 px** no eixo horizontal e **−3 px** no vertical. Uma saliência da parede mais ao fundo moveu-se **−270 px** no eixo horizontal e **0 px** no vertical. São **73 px de deslocamento relativo horizontal** durante a mesma panorâmica.

Para reproduzir, use `cv2.matchTemplate` com `TM_CCOEFF_NORMED` nas imagens em escala de cinza. Os recortes `(x, y, largura, altura)` de Dirtmouth são `(823,422,60,50)` para a grade, `(710,232,36,58)` para a fachada e `(848,130,73,43)` para o telhado. Busque ±32 px ao redor do deslocamento indicado e ±12 px no eixo vertical. Os coeficientes foram 0,687, 0,823 e 0,706. Em King's Pass, os recortes são `(695,472,68,38)` e `(759,154,61,47)`. As janelas de busca na segunda imagem foram `[x=230:440, y=410:560]` e `[x=440:680, y=129:236]`, com coeficientes de 0,798 e 0,727.

**Diferencial de câmera.** Em `Assets/Scripts/Assembly-CSharp/tk2dCamera.cs:509`, `UpdateCameraMatrix` mantém perspectiva quando selecionada, ajusta FOV pelo zoom e chama `ResetProjectionMatrix` no ramo de perspectiva. O IL de `Assembly-CSharp.dll` da referência Windows contém a mesma sequência de chamadas de perspectiva, FOV e reset. Os arquivos `tk2dCamera.cs`, `ForceCameraAspect.cs`, `ParallaxSorter.cs` e `BlurPlane.cs` são idênticos entre o export disponível e a cópia recovery-06. `ForceCameraAspect.AutoScaleViewport` ajusta a área de renderização, e `ParallaxSorter.Awake` habilita a remoção de sorting layers. Nenhum deles forneceu evidência de alteração geométrica na região medida.

`BlurPlane.OnEnable` em `BlurPlane.cs:56` compara `PlaneZ` consigo mesmo. A mesma variável e o mesmo getter aparecem nas duas chamadas consecutivas do IL nativo. A comparação antecede a portabilidade, e seu efeito sobre uma possível regressão visual localizada permanece sem reprodução. O gate preservado aprovou 33 shaders recuperados em GLES3, 78 shaders restantes e 111 GUIDs. Esse gate valida a importação, enquanto a medida de Dirtmouth valida o movimento em jogo.

**Limites do diagnóstico.** A comparação dinâmica com Windows em câmera equivalente permanece pendente. A inspeção do assembly foi somente leitura. O teste em Greenpath usou abertura direta de `Fungus1_04` e deixou o enquadramento sem pontos estáveis para comparar, como mostram `31.png`–`34.png`. O resultado não localiza uma divergência entre Windows, export, Pass 5, Pass 7, scripts-05 e recovery-06. A correção mínima permanece por determinar. Mudar projeção, clipping, coordenadas Z ou ordenação sem reprodução poderia afetar o enquadramento e a sobreposição em toda a campanha. Nenhuma nova compilação foi justificada.

## Desempenho e publicação

| Medida local reutilizada | scripts-05 | recovery-06 |
|---|---:|---:|
| DATA | 1.018.228.323 bytes | 915.955.855 bytes |
| DATA Brotli | 846.186.367 bytes | 744.315.390 bytes |
| Pacote Brotli | 957.126.094 bytes | 855.218.028 bytes |
| Inicialização standalone | 14,547 s | 21,134 s |
| Inicialização pelo portal | 113,101 s | 126,631 s |
| Pico do renderer no portal | 1,81 GiB | 1,96 GiB |
| Pico do renderer em jogo | 2,57 GiB | 2,33 GiB |
| Heap WASM | 512 MiB | 512 MiB |
| FPS em King's Pass | 60,14 | 59,87 |

**P2 · Inicialização.** As amostras anteriores mostram +6,587 s standalone e +13,530 s pelo portal, apesar da redução em 101.908.066 bytes do pacote. O teste do portal do candidato usou o relay local corrigido para corpos descomprimidos pelo Miniflare. Os relatórios disponíveis registram o tempo total, sem intervalos que permitam atribuir os deltas à transferência, à descompressão, ao WASM ou à Unity. Também foram usados roteiros diferentes para os picos de memória em jogo. Causa-raiz e alteração de desempenho permanecem pendentes.

A nova sessão standalone registrou **21,767 s** até o player ficar pronto, **512 MiB** de heap WASM, **2,67 GiB** de pico de working set no renderer e **59,28 FPS** em 4,015 s amostrados em King's Pass. O pico abrange uma sessão com recargas e várias cenas. Use as amostras emparelhadas da tabela para a comparação de FPS.

O staging de 53 arquivos com 30 partes do DATA de até 24 MiB cabe nos limites de 20.000 assets por versão e 25 MiB por arquivo do Workers Free. O DATA Brotli agregado excede o limite de 512 MB por objeto de cache CDN. Os cabeçalhos privados atuais exigem revalidação autenticada. Em produção ainda é necessário medir CPU, memória, subrequisições e volume no Worker. Os limites do Free são 10 ms de CPU por invocação, 128 MB de memória, 50 subrequisições por invocação e 100.000 invocações por dia. D1 limita a 5 milhões de linhas lidas e 100 mil escritas por dia, com até 500 MB por banco. [Workers](https://developers.cloudflare.com/workers/platform/limits/) · [Cache CDN](https://developers.cloudflare.com/cache/concepts/default-cache-behavior/) · [Cotas D1](https://developers.cloudflare.com/d1/platform/pricing/) · [Limites D1](https://developers.cloudflare.com/d1/platform/limits/)

Para publicação autorizada, valide direitos de distribuição, bindings, segredos e cotas no ambiente aprovado. O pacote existente pode ser verificado com `npm.cmd --prefix native-web/portal run deploy:check` conforme o [procedimento do portal](../portal/README.md). Esta rodada mantém os recursos e as capturas locais e não inclui deploy.
