# HORIZON — Relatório de aceitação Terminus

**APROVADO PARA TESTE PRIVADO COM RESSALVAS.** Branch `feat/native-web-surgical-integration`. O player de teste é `recovery-06/Attempts/terminus-save-02`. O portal local autenticado passou. A cobertura registrada é direcionada.

## Executar localmente

A partir da raiz do workspace:

~~~powershell
$attempt = 'native-web/obj/campaign-runs/recovery-06/Attempts/terminus-save-02'
python -m http.server 8080 --bind 127.0.0.1 --directory "$attempt/Player"
~~~

Abra `http://127.0.0.1:8080/`. Encerre o servidor pelo terminal após o teste. O pacote Brotli fica em `$attempt/PlayerBrotli`. Para repetir a aceitação autenticada com o staging preservado:

~~~powershell
node native-web/portal/tools/verify-unity-local.mjs "$attempt/PlayerBrotli" "$attempt/portal-check" "<chrome.exe>" --reuse-staging
~~~

O verificador reserva um output Chromium próprio para a retomada. Se ele já existir, use um diretório local novo para a verificação completa ou arquive a sessão anterior antes de reutilizar o staging.

## Comparação com scripts-05

| Medida | scripts-05 | recovery-06 |
|---|---:|---:|
| Cenas / erros / avisos | 501 / 0 / 702 | 501 / 0 / 702 |
| DATA sem compressão | 1.018.228.323 bytes | 915.955.855 bytes |
| DATA Brotli | 846.186.367 bytes | 744.315.390 bytes |
| Pacote Brotli servido | 957.126.094 bytes | 855.218.028 bytes |
| Arquivos no staging / partes do DATA | 57 / 34 | 53 / 30 |
| Inicialização standalone | 14,547 s | 21,134 s |
| Inicialização pelo portal local | 113,101 s | 126,631 s |
| Pico de working set no renderer do portal | 1,81 GiB | 1,96 GiB |
| Pico de working set no renderer em jogo | 2,57 GiB | 2,33 GiB |
| Heap WASM observado em jogo | 512 MiB | 512 MiB |
| FPS em King’s Pass | 60,14 | 59,87 |

O portal reduziu o pacote em 101.908.066 bytes. As medições de pico em jogo vieram de sessões com roteiros diferentes. Para o FPS, as duas versões carregaram o slot descartável em King’s Pass, com canvas de 960 × 600 e cerca de quatro segundos de amostragem no Chromium headless. O contador registra intervalos com chamadas de desenho WebGL2. Tempos de inicialização são amostras locais individuais.

A única build integral concluída, `terminus-01`, levou 3.798 s no BuildReport. A correção de scripts do save levou 3.378 s. O DATA foi atualizado pela Unity durante essa correção. O inventário de 79.207 registros do empacotamento permaneceu igual, e 228 das 230 entradas do contêiner mantiveram o SHA-256. Mudaram os metadados IL2CPP e o contêiner Unity interno. As duas saídas foram preservadas.

| Artefato final | SHA-256 |
|---|---|
| Player.data | `b83ccd9f39d2d3e8f54ed8333a608a59cb26b20ab4279823ca6efdb854d5bcd8` |
| Player.wasm | `8eaf6f3022b0f7d151db0da5c3e2f27faf0f6c22fdfab70a03f1ed7961df7949` |
| Player.data.br | `c06ec59a8c74d0575208a517a8a9fcbfbd27457d347e0edef513dd0d9a75d983` |
| Player.wasm.br | `3b7c7b22b0a5c5dce3fea3ae8aa295c59a15e299d3d1b39dc68176a84ebf1ddc` |

## Aceitação

- **Salvamento.** A versão integral reproduziu um travamento no abort tardio. Unity tentou concluir `FS.syncfs` duas vezes. Na correção, o resultado é encaminhado uma vez por transação. No Chromium, uma escrita recusada e um abort após a escrita preservaram o mesmo SHA-256 do slot. A próxima gravação mudou o SHA-256, e a recarga manteve o novo valor. As falhas foram injetadas no navegador em perfil descartável. A falha de escrita do temporário foi simulada nos testes leves.
- **Banco e rota.** Uma cópia do perfil descartável anterior carregou em Dirtmouth. O banco atualizou o hash do slot e a descida jogável levou de Dirtmouth às Encruzilhadas. Uma abertura direta das Encruzilhadas serviu somente de diagnóstico. A subida por esse roteiro direto deu aviso de contexto de entrada e ficou fora da cobertura natural.
- **Jogo e recursos.** King’s Pass e Dirtmouth renderizaram com HUD, fontes e iluminação visíveis. Movimento, salto, tiros e Dash foram observados. Houve visual do EX de Crackshot e animação de Parry. O impacto de Parry e a cura com reprodução audível do Heart Ring ficaram sem confirmação. Os dois WAVs originais constam no inventário empacotado. Prologue e Intro tocaram no Chromium após a recuperação visual. Os 16 WebM externos passaram por verificação SHA-256 no pacote e no portal.
- **Visual.** O gate real GLES3 aprovou 33 shaders. Os 78 restantes e os 111 GUIDs foram preservados. TMP, UIBlur, Heat Effect e Planar Reflection permanecem aproximações. Chefes, progressão integral e equivalência gráfica ficaram fora da evidência de aceitação.
- **Portal.** A primeira execução autenticada falhou porque o relay local recebia o corpo descomprimido pelo Miniflare com o comprimento Brotli ainda no cabeçalho. O teste de regressão cobre os dois formatos de entrega. Com a correção, a mesma revisão abriu no Chromium. Convite, login, presença administrativa, revogação, isolamento entre sessões, bloqueio anônimo, ETag privado e integridade dos quatro arquivos de partida passaram.

Os cinco testes leves do bridge de save e os dez testes do portal passaram. As capturas locais ficam no diretório da tentativa corretiva. Abra `browser-save-verified/5.png` para King’s Pass com tiros, `browser-bench/3.png` para o banco em Dirtmouth e `portal-check/chromium-retry/authenticated-player.png` para o portal. Os registros principais são `browser-save-verified/browser-report.json`, `browser-bench/browser-report.json`, `portal-check/verification-report.json` e `player-checksums.json`.

## Hospedagem

Os 53 arquivos do staging e as partes de até 24 MiB cabem nos tetos de arquivos estáticos do Workers Free. A entrega do DATA usa 30 buscas por partes, mais o índice e a sessão. O DATA agregado de 744,3 MB excede o limite de 512 MB por objeto no cache CDN. A inicialização fria transfere cerca de 753 MB. A borda Free ainda exige medição de CPU, memória e tráfego diário. [Limites do Workers](https://developers.cloudflare.com/workers/platform/limits/) · [Limites do cache CDN](https://developers.cloudflare.com/cache/concepts/default-cache-behavior/)

D1 atende sessões, convites e presença. No Free, as cotas são 5 milhões de linhas lidas por dia, 100 mil escritas por dia e 500 MB por banco. O jogo executa WebAssembly no navegador a partir dos assets estáticos protegidos, sem depender de um PC ligado para executar o jogo. [Cotas D1](https://developers.cloudflare.com/d1/platform/pricing/) · [Limites D1](https://developers.cloudflare.com/d1/platform/limits/)

Para uma publicação autorizada, confirme os direitos de distribuição e a aprovação do responsável pelo ambiente. Prepare o staging Brotli e rode `npm.cmd --prefix native-web/portal run deploy:check`. Configure os bindings e segredos no ambiente aprovado, valide as cotas reais e siga [o procedimento do portal](../portal/README.md). Esta execução encerrou os servidores locais e manteve o pacote e as capturas no workspace.
