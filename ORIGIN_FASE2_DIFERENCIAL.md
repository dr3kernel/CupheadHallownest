# Project Origin — relatório diferencial da Fase 2

Base `d56454b576a1d2a65003b598bbdb3f0d3d810b5c` na branch `feat/project-origin-integration`. O bundle passou na verificação Git e no SHA-256 do manifesto de importação. Os 18 itens do manifesto conferiram após resolver os documentos no diretório `docs/`. O SHA-256 calculado do ZIP recebido é `29cea18fceffe774be970a0db5c5ffcffd93bab3c044ba2b7bfc7b90fa441beb`. O manifesto interno fornece o hash do bundle e de seus demais membros.

**Parecer:** implementação e regressão local concluídas no escopo abaixo. Build da DLL do plugin, execução de cenas e comparação quadro a quadro dependem das instalações Windows do AGY.

## Autoridades observadas no baseline e integração

| Área | Antes | Autoridade na Fase 2 |
| --- | --- | --- |
| Motor | `MotionBridge` injetava velocidades fixas. A simulação nativa decidia tanto os gates como as escritas de física. | `CupheadMotor` calcula corrida, impulso, sustentação máxima, curva de dash e perfil de queda. Os hooks aplicam correções nos métodos nativos apropriados. O adaptador pode controlar Y no ar comum, com restauração da gravidade nativa antes do próximo passo. Asas, Shade Dash, dash para baixo, Crystal Dash, choque, ácido, escalada e respawn continuam pelo host. |
| Entrada | `DoAttack` e o polling podiam entrar no disparo no mesmo quadro. | `CupheadInputController` é o ponto de entrada de tiro, EX e troca. No modo ativo, `DoAttack` limpa a fila nativa do ferrão. Pulo e dash continuam submetidos a `LookForQueueInput` e aos gates nativos. Após hit-stop, os comandos de pulo e dash precedem o tiro retido. |
| Parry | `ParryBridge` mantinha o relógio e o estado efetivo com outro controller e efeito próprio no mesmo código. O impulso entrava antes do congelamento. A lembrança de um único alvo permitia alternância sem separação. | `CupheadParryEngine` controla tentativa, contato, pausa, recuperação e comandos. O bridge resolve alvos e aplica impulso após a pausa. O histórico retém todas as entidades ainda dentro do alcance. Falha e interrupção bloqueiam a tentativa manual até o solo. P. Sugar usa a saída do solo ou o fim do dash e o contato de cogumelo mantém `BounceLarge`. |
| Armas | As nove armas e EX estavam entrelaçados com o `ModEntry`. | `CupheadWeaponSystem` controla cadência, carga, ciclo, spawn, orientação e consumo de carta. Entidades repetidas do Cyclone têm intervalo de 0,30 s e teto de 37 de dano inteiro por alvo. O port continua usando a trajetória existente do tornado. |
| Combate | Recompensa fixa de 1,5 por hit de arma aceito. | `CupheadCombatSystem` usa a perda real de HP, com 0,0625 no medidor original de 50 traduzido para 0,125 no medidor de 100. Dano excedente, bloqueios e impactos sem perda de HP ficam fora da contagem. Mantém os contratos de Nail, Spell, `damages_enemy`, `IHitResponder`, PlayMaker e imunidade de chefes. |
| Super | Giant Ghost pulsava dano ao redor do herói e usava sua pose visual. | `CupheadSuperSystem` governa as três Super Arts e procura alvos visíveis para o Ghost separado. O efeito é preparado fora do disparo. Beam segura o movimento horizontal durante a arte. Invincibility continua pelas gates de dano nativas. |
| Charms | Dano, HP e recompensas viviam em uma classe com regras misturadas. | `CupheadCharmSystem` decide proteção de Smoke Dash, uso de Whetstone, Heart Ring e compensações de dano/vida. O isolamento do bônus temporário de Heart/Twin Heart continua nos hooks de save e recálculo. |
| Animação | A mídia de Cuphead e o hook de habilitar o Cavaleiro tocavam o renderer separadamente. | `CupheadAnimationSystem` centraliza supressão e restauração do renderer do herói. Registra índice amostrado, sprite, pivô, direção e tintura por quadro, com tempos dos clips locais do port. |
| Áudio | Parte dos sons dependia de vazar pelo disparo nativo ou de aliases. | `CupheadAudioSystem` carrega WAV local. Usa os eventos da arma, tapa, machado, cartão, dash e Super, e recebe perda de máscara do host para dano. O traço identifica o clip efetivamente reproduzido. |
| Efeitos | Cada slap do baseline criava um GameObject, componente e sprite renderer, com nomes de sequências legados. | `CupheadEffectsSystem` seleciona sequências locais do mapa, reutiliza `VisualFXPool` e aplica taxa de relógio não escalada ao slap/axe durante o hit-stop. Poeira de solo, VFX de projéteis e ghost têm vida e descarte no pool/renderer próprio. |
| Mediação | Gravidade, relógio e ataques eram tocados diretamente por consumidores. | `HollowKnightHostAdapter` tem acesso ao corpo e ao colisor, isolando a posse temporária de gravidade, o fator de hit-stop e a fila nativa. O jogo permanece responsável por colisão, permissões de avanço, mapas e persistência. |

## Adaptações e lacunas

- O perfil de queda Origin reproduz a derivação dos documentos quando `CupheadTime.FixedDelta` é expresso em segundos, com cerca de 108,94 un/s² a 1/55. Está disponível por configuração ou via runner no sandbox. A comparação da trajetória e do getter continua pendente; a produção usa a gravidade nativa por padrão. As transições de sustentação curta observadas em Cuphead não estão demonstradas em uma captura local.
- A caixa de Parry usa centro do colisor deste herói e raio calibrado de 1,60 un por padrão. A interpretação de 80 px no fator 1/55 resultaria em cerca de 1,45 un. A medição do prefab de Cuphead, sua escala hierárquica e o alinhamento real precisam ser registrados.
- A curva de dash aplica ease-out sine ao progresso da desaceleração a partir de 0,21 s. A integração dessa curva prevê alcance menor que os 6,00 un de um dash estritamente linear; o texto da matriz de origem apresenta ambos como equivalentes. Teste travessias de borda, rampas e plataformas antes de aprovar.
- O Ghost usa velocidades de 700 a 1.250 px/s com rampa linear em 1 s e mantém o tempo e raio de impacto do port. Rotação do Ghost, raio de aquisição equivalente ao alcance do Beam, recuo do Beam, atraso da explosão do Lobber EX, oito lâminas individuais e range original de outras armas continuam hipóteses ou calibrações a confrontar com captura local.
- Os prefixos de efeitos documentados são carregados localmente quando encontrados; a sonda registra quais sprites e clips tocaram. Binários e arte ficam nas instalações licenciadas. Disponibilidade, pivôs de montagem e intervalos exatos dos clips precisam de confirmação da versão local. [Manifesto de dependências](ORIGIN_DEPENDENCIAS_LOCAIS.md) · [Matriz e instruções Windows](ORIGIN_WINDOWS.md)

## Resultado observado

| Suíte | Base | Fase 2 |
| --- | ---: | ---: |
| C# de regras e integração do motor puro, .NET 8 | 56 | 74 |
| C# de regras e integração do motor puro, .NET 9 | 56 | 74 |
| Casos Python de isolamento, verificação e traço | 32 | 33 |
| Verificações PowerShell com fixtures de disco e rollback | 10 | 10 |

A análise de sintaxe abrange o fonte C# do plugin. As assinaturas foram conferidas estaticamente na referência disponível da família Hollow Knight 1.5.78, e o build de produção continua dependente dos assemblies locais descritos no manifesto. As suítes acima comprovam regras e comportamento dos fixtures, sem comprovação de gameplay Unity. O acesso ao repositório pelo conector GitHub ficou indisponível; os commits e a entrega se baseiam no bundle local.
