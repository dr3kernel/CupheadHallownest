# Project Origin · Matriz diferencial da finalização de combate

Baseline `0cd318b071a69326a830a0e9a5fdcb958a83b0d8`, branch `feat/origin-unified-runtime`. Implementação em `feat/origin-weapon-finalization`. A produção foi ajustada nas armas, projéteis, orçamento de dano, HUD e no contrato de consulta da Super Art para disparo. [Auditoria independente](ORIGIN_WEAPON_FIDELITY_AUDIT.md) · [Implementação anterior](ORIGIN_WEAPON_FIDELITY_IMPLEMENTATION.md) · [Relatório unificado](ORIGIN_UNIFIED_RUNTIME_REPORT.md)

## Evidência e escopo

A baseline passou nos 61 testes de `OriginWeaponFidelity`. O relatório unificado descrevia cinco correções que o código dessa revisão ainda não executava. Para resolver a diferença, usei o fluxo descrito no relatório de inspeção dos métodos de Cuphead 1.3.4 e verifiquei o comportamento do port chamando seu código no anfitrião sintético. Os assembly, prefabs e saves locais da instalação Windows não estavam disponíveis. Os números atribuídos ao binário original no relatório têm essa proveniência. As escolhas que dependem da geometria de Hallownest aparecem explicitamente na tabela. [Handoff anterior](ORIGIN_WEAPON_SPECIFICATION_HANDOFF.md) · [Mapa de parâmetros](CUPHEAD_ORIGINAL_PARAMETERS.json) · [Mapa de projéteis](PROJECTILE_ASSET_MAP.json)

## Nove armas e respectivos EX

| Arma | Disparo normal nesta revisão | EX nesta revisão | Decisão e lacuna |
| --- | --- | --- | --- |
| Peashooter | Mantém 0,11 s, 4 pontos, 2.250 px/s e alcance de 30 un no host. | Mantém 1.500 px/s, até cinco entidades e pulsos 8/8/9 por entidade espaçados em 80 px de deslocamento. | O handoff enumera 8/8/9 mesmo ao descrever a série como decrescente. A série e o teto 25 são testados. Falta determinar o evento e o escopo de freeze de 0,05 s. |
| Spread | Mantém as cinco direções explícitas 0°, ±15° e ±30°, 0,13 s, 375 px e 2 por espícula no host. | Oito raios a 500 px/s, 4 no host, saídas radiais recortadas por terreno. | O mapa antigo indica cone total de 45° e EX 4,3. O handoff indica raios ±15/±30° e 3,4 para o EX original, com 3 sugerido no host. Mantido o dano do port até haver leitura do atributo no ponto de emissão. Raios de 100 px e a curva de encolhimento ainda precisam de comparação com o prefab. |
| Chaser | Mantém 0,15 s, 1.000 px/s, 3 no host e aquisição de alvos vulneráveis com linha de visão. A curva linear da transição de mira continua adaptação. | Mantém quatro orbes de 7, raio nominal de 100 px e entrada de 0,75 s. A nova rajada só libera a órbita anterior após verificar pool e carta. | Mantidos os 0,15 s descritos nos métodos mais recentes. A forma original da interpolação e o raio mínimo imposto pelo colisor de Hallownest precisam de comparação local. |
| Lobber | Mantém 0,33 s, 7 @ 1.200 px/s, dois quiques e a gravidade documentada de 3.600 px/s². | Agora se fixa no chão e só então inicia o fusível de 2 s. Contato com inimigo detona imediatamente. O pulso de 28 é Spell, deduplicado e ocluído por terreno. Voo usa 1.600 px/s e 2.750 px/s². | `HitGround → timedExplode_cr` substitui o fusível aéreo. Como o relatório não mede a área, a explosão usa **0,65 un**, raio já existente do EX no host. Parede não considerada chão mantém o tratamento nativo de impacto. Pivô, raio e comportamento em piso móvel exigem teste Windows. |
| Roundabout | Mantém 0,25 s, ida de 5 @ 1.400 px/s e volta de 8 @ ×1,6. | Agora usa **35 de orçamento global** por projétil, pulsos de 5 a cada 0,20 s por alvo, freeze local de 0,10 s depois de dano aceito, ida harmônica, retorno com `EaseInSine` e captura ao alcançar o herói. | O relatório de `totalDamage` prevalece sobre a interpretação anterior de 35 por alvo. Imunidade e contatos duplicados não gastam o orçamento. Duração e ápice são calibrados a partir da velocidade nominal e da folga do corpo no host. Alcance de captura usa a largura do corpo e o raio no plano de Hallownest. Falta conferir as curvas do original em vídeo ou dados do prefab. |
| Charge | Reduzido ao teste **binário** de `timeCharged >= 1,0 s`. Tap a **1.000 px/s**, pleno a **1.300 px/s**. Dano padrão 4/28. `UseOriginalChargeDamage=true` seleciona 6/46. | Mantém 26, pulso radial de 300 px, alvo único por identidade e linha de visão. | O pseudofluxo de `WeaponCharge.Fire` no relatório unificado prevalece sobre a etapa 20 @ 0,4 s do handoff anterior. O teste dispara em 0,399, 0,400, 0,999 e 1,000 s. A discrepância 1.000/1.050 px/s deve ser confirmada no atributo do projétil em jogo. |
| Crackshot | Mantém 0,32 s, estágio a 290 px, 1.050 → 2.500 px/s e dano de host 5 → 3. | Corpo causa **12** durante implantação e em contato quando ancorado. Cinco filhos de 4/3/4/3/4. Parry procura inimigo vulnerável e visível e lança míssil de **14** @ 2.000 px/s. | O mesmo inimigo só recebe um toque do corpo nas duas fases. O míssil abre seu próprio contato. Mantidos os 14 do handoff enquanto a indicação 14/20 do relatório não for separada por campo. JSON 10,56/6,7 e handoff 7/3 para o normal continuam divergentes. |
| Converge | Mantém 0,22 s, 3 × 2, 1.800 px/s e 2.000 px. Mira aberta ±25°, travada ±10°. | Passa de varredura circular a **caixa 2.000 × 86,5 px**, centro deslocado **100 px** no eixo longo, **0,30 s** e 21 por alvo. O eixo longo local X é orientado na vertical do port. | As duas metades percorrem 1.100 e 900 px a partir da origem e param separadamente ao ver terreno. A deduplicação é comum. Mantido o pivô de emissão local do port. O relatório não fornece tempos de abertura/fechamento nem o vínculo do analógico, que ainda não têm interpolação própria. |
| Twist-Up | Mantém três projéteis, 0,20 s, 2 e velocidades horizontais 630/819/945 px/s. | Mantém 8 a cada 0,30 s e máximo 37 por entidade. | JSON e handoff concordam no EX. O mapa antigo contém 0,22 s/40 e o dano básico de referência diverge em 2,33/2,5. Sem fonte da curva vertical e da rotação/colisão de cada lâmina, os parâmetros de host foram mantidos. |

[Perfis](src/WeaponProfiles.cs) · [Projéteis](src/CupheadBullet.cs) · [Orçamento e temporização](src/BallisticRules.cs) · [Despacho de dano](src/CupheadCombatSystem.cs)

## Contrato de emissão com AGY

O motor de armas valida estado, entrada nativa, pool, cadência e carta antes de depender da pose. `TryPrepareEmission` continua sendo usado para a origem autoral e a notificação de animação. Se a pose não disponibilizar um sprite ou coordenada, os offsets de `MuzzleRules`, o colisor do herói e a escala visual fornecem a origem de fallback, também recortada contra terreno. O mesmo contrato vale no chão e no ar. Dash, transição cinemática, hard landing nativo, Parry congelado e bloqueio de Super continuam explícitos. A Super expõe uma consulta somente de leitura para o intervalo em que mantém a pose de bloqueio. [Emissão](src/CupheadWeaponSystem.cs) · [Consulta de Super](src/CupheadSuperSystem.cs)

Os arquivos de movimento do herói, controle de animação, entrada e Parry ficam na revisão da baseline. O contrato de dano continua a passar pelo adaptador nativo via Nail e Spell, incluindo prioridade de parede e progresso de objetos.

## HUD

- O HUD de Cuphead continua visível durante bloqueios de input em que ainda pode apresentar informações, como diálogo ou banco. Transições reais, morte, hazards, pausa e situações sem substituto deixam a visibilidade nativa sob controle de Hollow Knight. A máscara nativa só é ocultada com HP e capacidade representáveis pelo HUD customizado, e sua flag é restaurada individualmente.
- `[UI] ShowSoulStatus = true` mostra **Alma e reserva** junto às cartas, incluindo indicação de limite. O padrão é desligado. A leitura vem de `PlayerData`; o Orb nativo continua responsável por feedback visual de feitiços, foco, recipiente e regras de progressão. O catálogo não traz um equivalente de Alma autoral de Cuphead. [HUD](src/UIManager.cs) · [Configuração](src/ModEntry.cs)
- O fallback de cartas mostra o progresso parcial de cada carta em preenchimento. EX consome uma carta e Super Art consome cinco. Sprites ausentes ou falha de decode preservam os indicadores nativos e a leitura textual de Super. [Medidor](src/SuperMeter.cs)

## Verificação independente

| Suíte | Resultado |
| --- | --- |
| OriginWeaponFidelity | 61 na baseline e **68** na finalização. Exercita fusível no solo, explosão, hit-stop local e orçamento de Roundabout EX, box e bloqueio bilateral de Converge, dano e alvo da torre, emissão sem sprite e HUD. |
| AthenaRules | **5.088 asserções** em cada execução .NET 8 e .NET 9. Inclui os casos combinatórios da baseline. |
| OriginPresentation | **6** testes de IL sintético. |
| Python | **24 + 9** testes. |
| Test-AthenaDeployment | **10** testes com diretórios temporários e processos de fixture. |
| Referências de .NET Framework | As fontes do controlador ligadas pela suíte, com dependências sintéticas, compilaram contra referências **net472** com **C# 7.3**. O preflight de produção com `GameRoot` vazio encerrou na ausência de `Assembly-CSharp.dll`. |

Os testes de colisão usam respostas programadas, sem executar Unity. O hash de DLL Windows divulgado no relatório unificado corresponde a uma instalação do AGY e não foi revalidado para esta branch.

### Casos Windows para fechar a integração

| Caso | Evidência a coletar |
| --- | --- |
| Emissão em terra e no ar | Registrar exato momento e origem de tiro com sprite disponível, indisponível, preso a pose, em cinemática e durante Parry. Em um boss, medir movimento vertical, contagem de passos físicos e quadros de animação. |
| EX em chão, parede, móveis e múltiplos alvos | Inspecionar distância de explosão após fusível do Lobber, headroom do Converge, teto/captura/freeze de Roundabout e início de contato/ancoragem da P. Turret. Repetir com alvo imune e chefe com mudança de fase. |
| HUD em progresso de campanha | Testar após receber dano, obter Alma, usar EX/Super, pausar, mudar de sala, sentar no banco, adquirir recipiente, receber HP azul e entrar em Pantheon. Repetir sem assets e com `ShowSoulStatus` ligado. |
| Compilar e executar em Windows | Usar `scripts/Build.ps1` com o `GameRoot` real em ambiente de teste e rodar as suítes da branch. Fazer a instalação transacional e confirmar o hash antes de homologar no perfil descartável. |
