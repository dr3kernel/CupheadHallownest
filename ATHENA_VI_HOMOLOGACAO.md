# Athena VI — Correções e homologação no Windows

A branch `fix/athena-vi-stability` parte de `f2372e92da4f045de509130f91693b2dfcfac474`. A baseline Athena IV é `88609543c62fa39f5d584b0e69912a33db2b0518`. O bundle de entrada passou em `git bundle verify` e teve o SHA-256 conferido como `bedb23e165f9b8c64abeeb4303a3cdcbb199fe936e213d8e501547324f4dfc6b`.

## Correções

| Prioridade | Área | Alteração |
|---|---|---|
| P0 | Saves de teste | Removida a execução local e o mecanismo de backup/restauração sobre saves reais. O launcher exige Windows Sandbox. O executante exige conta descartável, perfil fresco sem redirecionamentos e marcador de sessão na pasta mapeada. O jogo roda em uma cópia descartável. Jogo, assets, scripts e DLL são mapeados somente para leitura. |
| P0 | Build e instalação | O build usa diretórios exclusivos de saída e de intermediários e confere o código do compilador antes de publicar. Builds e instalações usam locks exclusivos. A publicação compara os hashes da origem, estágio, backup e destino e usa renomeação ou substituição atômica. Falhas normais restauram a versão anterior. Se o processo for encerrado à força, o destino contém uma DLL inteira e a próxima execução recupera a transação registrada. |
| P1 | Dano e imunidade | Disparos normais voltaram ao contrato Nail, EX continua Spell e o carrier PlayMaker escreve o tipo efetivo. O código conserva os testes nativos de bloqueio, direção e fase e retira apenas o timer padrão de evasão criado por um projétil de Cuphead, normal ou EX, já aceito pelo receptor direto. Isso preserva projéteis simultâneos distintos sem estender a regra a Parry e Super Arts. Cooldowns anteriores e animações alternativas permanecem sob controle nativo. O histórico identifica cada receptor por projétil ou por perna do Roundabout. |
| P1 | Impactos | A apresentação usa os sprites de Cuphead. Os pontos nativos que instanciavam os prefabs de golpe branco em HealthManager, Breakable e postes são condicionados ao contato do mod. Soul, colisão, partículas ambientais, dano, bloqueio e eventos originais continuam pelo caminho nativo. As âncoras desses patches precisam ser confirmadas no assembly da instalação alvo. |
| P1 | Piso e trajetórias | Só o contato inicial raso de um tiro horizontal com a face plana é reavaliado. Uma nova varredura do mesmo colisor, com folga, continua detectando rampas e paredes compostas. Roundabout faz a curva no ponto previsto, troca a sequência normal e usa velocidade efetiva 1,6× no retorno. Lobber e Twist-Up integram aceleração pelo tempo decorrido, com aceleração derivada dos coeficientes originais a 50 Hz. |
| P1 | Crackshot | Um tiro normal que alcança a distância de mudança sem impacto converte o próprio projétil em `CrackshotHoming`, com a sequência `crack_comet_a`, busca de alvo, 3 de dano e alcance remanescente. Um acerto direto encerra a fase inicial. A distância de 350 px e a velocidade secundária de 1.600 px/s são parâmetros desta integração a homologar. |
| P1 | Parry | O filtro intercepta apenas a borda de pulo. Wall Jump e pulo de tolerância mantêm prioridade. Sem alvo elegível, o Double Jump mantém o comando quando disponível. O tapa usa janela de 0,20 s, um alvo por tentativa, áudio de contato, bounce nativo e uma carta até o limite de carga. P. Sugar tenta automaticamente apenas com alvo. Heart Ring mantém sua contagem e Whetstone agrega o dano ao mesmo tapa. Pogo em espinhos e fungos usa as regras nativas sem apagar perigos. |
| P2 | Animação e áudio | A queda da entrada e a aterrissagem cinematográfica têm condições próprias. Em jogo aéreo normal, o Parry precede a queda comum, e Crystal Dash e dash aéreo mantêm suas poses. O áudio de disparo começa com projétil emitido. O salto usa a faixa Cuphead se o atlas de áudio a tiver, com fallback nativo. O dash conserva seu gatilho único, e a morte encerra o loop e solicita a faixa de morte uma vez. O impacto EX genérico de Peashooter deixou de tocar para outras armas. |
| P2 | Evidência | O JSON histórico foi corrigido para separar cadência configurada de 0,11 s e medição ausente. O modo estendido coleta tempos e eventos próprios da sessão. Duas aplicações de dano em um Crawlid exigem IDs de projétil distintos e HP 8→4→0. As verificações Python usam entradas sintéticas e exercitam o leitor de evidências. |

## Executado neste ambiente

- **25 testes Python** do isolamento e do verificador de evidências. Incluem rejeição de falta de Sandbox, perfil não descartável, dano duplicado, dano em alvo invulnerável, transições de etapa inválidas e falsas confirmações de Parry.
- **22 asserções em .NET 8** executaram as classes de regras compartilhadas com o mod. Cobrem integração a 50 e 120 Hz, retorno, escala de deslocamento, filtro de piso, prioridade de estado e a janela de Parry com contato único e expiração.
- **8 verificações PowerShell** com arquivos temporários e dados de teste. Incluem erro do compilador, divergência de hash, exclusão mútua, rollback e encerramento forçado de um processo filho após a troca atômica.
- Verificação estática do C# e inspeção de assinaturas em metadados da API de modding de referência 1.5.78.11833-77. O projeto aponta para Hollow Knight 1.5.80.11835. O bundle não traz a instalação Windows de Hollow Knight nem as dependências para compilar ou carregar o plugin alvo. Nenhuma versão de Hollow Knight foi iniciada, e nenhum save real foi acessado. As fixtures Unity novas ainda não foram executadas.

## Matriz de homologação pelo Antigravity

Execute os cenários em Hollow Knight Windows com BepInEx, assets originais, .NET SDK e Windows Sandbox. Use uma cópia descartável também ao testar falhas de instalação. Guarde o SHA-256 das DLLs compiladas, `build.log`, `BepInEx.log`, `Player.log` e `regression.json`.

| Cenário | Ação | Evidência esperada |
|---|---|---|
| P0 — bloqueio de execução e saves | Tentar launch em máquina sem Sandbox ou chamar o worker em perfil não descartável. Repetir no Sandbox novo e escolher slot 3. | Falha antes de iniciar o jogo nos casos inválidos. Caminho de persistência atestado no Sandbox válido. Hashes dos saves reais permanecem iguais. |
| P0 — falha de build e concorrência | Rodar `tests/Test-AthenaDeployment.ps1` no Windows. Forçar também build com referência ausente e dois processos sobre a mesma instalação descartável. | Código de erro não publica DLL. O segundo processo não obtém o lock. SHA-256 anterior permanece disponível. |
| P0 — rollback e cancelamento | No teste de laboratório, interromper durante staging e após a substituição atômica. Fazer uma instalação pendente falhar ao publicar e depois repetir normalmente. | O destino contém a DLL antiga ou a nova inteira. A próxima execução sob lock resolve o journal. Configuração e DLL retornam ao par anterior em falha normal. O deploy bem-sucedido coincide com o hash declarado. |
| P1 — Crawlid e imunidade | Em King's Pass, acertar um Crawlid de 8 HP com dois tiros normais, em pé e agachado, e disparar contra um inimigo em fase protegida ou com escudo. | Dois IDs, HP 8→4→0, sem dano para o mesmo ID repetido. Imunidade permanece. Impacto Cuphead aparece sem o risco branco do Ferrão. |
| P1 — geometria e armas | Criar linhas de tiro rasantes em piso plano, rampa, plataformas e terreno composto. Disparar todas as nove armas, incluindo o cone com cinco projéteis. Comparar Lobber e Twist-Up a 50 e 120 Hz. | Piso plano não engole o tiro válido. Rampas, faces e paredes ocultam o alvo. Conferir spawn, pivô, tamanho, alcance, hitbox, posições e tempos com telemetria e gravação. |
| P1 — estágios | Deixar Crackshot mudar sem alvo e aproximar um alvo elegível. Deixar Roundabout virar com espaço livre e observar a ida e a volta. | Mesmo ID do Crackshot muda de sequência, velocidade e dano e busca o alvo. O Roundabout retorna na direção contrária a 1,6× com sequência de retorno. |
| P1 — Parry na subida e na descida | No teclado e no controle, soltar o primeiro pulo e tocar de novo na subida e na descida, perto de um alvo elegível, com espaço no medidor. | Pose de Parry, confirmação de tapa, impulso vertical observado e delta de 20. O mesmo contato não recebe novo tapa durante a mesma janela. |
| P1 — Parry sem alvo e Charms | Tocar no ar sem alvo antes de liberar Double Jump. Repetir depois com Double Jump, perto de parede com Wall Jump, e com P. Sugar, Whetstone e Heart Ring. | Expiração sem impulso/carta no caso sem habilidade. Double Jump e Wall Jump quando disponíveis. P. Sugar exige contato, Whetstone aplica uma entrega de dano e Heart Ring cura na contagem prevista. |
| P1 — progressão e fases | Quebrar a barreira de King's Pass com Peashooter, atravessá-la e chegar a Dirtmouth. No escopo estendido, acionar alavanca ou vinha, Dream Nail, Crystal Dash e Quake e completar as fases do False Knight. | Logs do tipo de ataque, FSM, obstáculo e cena registram progressão por contrato nativo. O chefe mantém as fases e as janelas protegidas. |
| P2 — animações e áudio | Gravar a entrada por cima, aterrissagem, queda comum, Parry, dash aéreo, Crystal Dash, tiro, impacto, salto e morte. | Aterrissagem completa, prioridade das poses e sincronização de áudio confirmadas no vídeo. Cadência configurada e intervalos efetivamente observados aparecem em campos distintos. |

### Comandos no Windows

```powershell
.\scripts\Build.ps1 -GameRoot "<instalação Windows>"
.\scripts\Build.ps1 -GameRoot "<instalação Windows>" -AthenaVerification
.\tests\Test-AthenaDeployment.ps1
dotnet run --project tests/AthenaRules.csproj
python -B -m unittest discover -s scripts -p 'test_athena*.py'
python -B scripts/verify_athena_v_ballistics.py
.\scripts\Run.ps1 -GameRoot "<instalação>" -AssetRoot "<assets>" `
  -PortablePython "<Python portátil>" -VerificationDll "<DLL de verificação>" `
  -EvidenceDir "<diretório de evidências novo>" -Barrier "<nome interno da barreira>" `
  -Extended -Timeout 14400
```

Os testes de rotina podem terminar em Dirtmouth. O modo estendido exige a execução dos casos de campanha e combate acima. O parecer de homologação Windows fica pendente dos logs e hashes dessa execução.
