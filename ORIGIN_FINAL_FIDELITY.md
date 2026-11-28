# Project Origin — Complete Fidelity & Integration

Base de integração `067fe3b52112e637544d60292d1b0e4d78992562`. Primeiro checkpoint funcional `919a867426c49a45f04b343771b41fbcf96d3bc8`. A branch de entrega é `feat/origin-master-finalization`.

SHA-256 da candidata `F11A98D12BA7EE153EA0D8BBFED66DB13FD17E7C19214ADC0D99A594CA79B21A`.

## Implementação e adaptação

| Etapa | Entrega e evidência |
| --- | --- |
| P1 Banco | Repouso usa `duck_idle`. A recuperação começa após a saída e a devolução nativas de controle, usa o mesmo clipe da aterrissagem pesada do mod e ocupa apenas a duração dele. Entradas de gameplay permanecem bloqueadas durante esse intervalo. A recuperação visual, a aterrissagem, a intro de carregamento e Idle têm estados próprios. |
| P2 HUD | Os grupos permanentes Health, Soul Orb e Geo Counter do prefab `Hud Canvas` passam a ser representados pelo mod, inclusive durante a troca de cena sem reexibir os contadores nativos enquanto o mod estiver ativo. A posse é limitada aos renderizadores e revertida na desativação ou falha. HP, cartas, arma e Charm aproveitam a arte disponível. Soul, reservas, Geo e modalidades especiais de HP têm representação textual. Os efeitos nativos identificados de máscara, receptáculo, aviso de vida baixa e recuperação Hiveblood, além dos ícones contextuais de progressão, conservam a renderização nativa. |
| P3 Escala | A interface usa conversão independente com limite horizontal para resoluções estreitas. Escala visual, cinemática e impacto continuam separadas nos sistemas existentes. A calibração integrada de todos os projéteis, efeitos e Supers permanece aberta. |
| P4 Armas | `HallownestBalanced` conserva a calibração existente. `OriginalCuphead` usa `OriginalDamage` no acerto de projéteis contra HP e nas fases de retorno do Roundabout e fragmento do Crackshot. O acumulador usa milésimos em ponto fixo, combina a penalidade do Charm e confirma o saldo após dano aceito. Pulsos e tetos de EX mantêm seus livros-razão existentes. Contratos de cenário continuam recebendo a carga inteira nativa. |
| P5 Supers e Charms | As três Super Arts continuam no sistema existente e são selecionáveis no equipamento. Smoke Bomb oculta o corpo durante a janela do Dash e mostra novamente o corpo ao sair dela, conforme `OnDashStart` e `OnDashEnd` recuperados. A calibração diferencial do efeito de fumaça e dos sete Charms em jogo permanece aberta. |
| P6 Ciclo de vida | Morte corporal seguida do fantasma animado em ascensão. O componente altera apresentação e deixa Shade, Geo, dano por hazard e respawn sob as rotinas de Hollow Knight. |
| P7 Parry | Mantém o giro comum e a pose exclusiva do Whetstone. A opção `HighlightParryTargets`, desativada por padrão, indica um candidato que passou pela busca de alcance, linha de visão e imunidade. A prévia é rosa, temporária e usa o pool. Objetos nativos com tag de Parry conservam seu ciclo de vida original. |
| P8 Equipamento | F2 abre um painel funcional distinto. Shot-A, Shot-B, Super e Charm são armazenados em arquivos BepInEx `equip-v1-slotN.cfg`, separados dos saves. A carga valida enum e disponibilidade de armas. Tab alterna os slots e o gamepad conserva a ação contextual de troca. A interface completa com descrições, ícones por seleção e efeitos de navegação próprios permanece aberta. |
| P9 Controles | F1 alterna o painel de comandos com realce das teclas pressionadas. `KeyboardLayout` persiste os oito comandos configuráveis do mod e rejeita entradas inválidas ou repetidas. Os bindings nativos ainda podem fornecer entradas adicionais de salto, Dash e ataque. F6/F7/F9 ficam restritos ao build Athena. |
| P10 Complementos | `ShowPerformance` é opcional e mostra FPS, tempo de quadro e projéteis ativos. Treino isolado, apresentações novas de chefe, redimensionamento dinâmico de colisores, filtro e loja ainda estão pendentes. A apresentação de aquisição existente foi preservada. |

## Evidência quantitativa

- **Banco e queda pesada.** O atlas local tem 28 imagens distintas `cuphead_intro_a_0001` a `0028`, pivô normalizado x 0,50 e y 0,38, com 0,9142857 PPU. A adaptação já usada na queda toca a sequência linear a 24 FPS por 1,1667 s. O clipe de origem `anim_player_intro_cuphead`, ID 163 de `sharedassets8.assets`, tem repetições e dura 2,1667 s. A recuperação nova equivale à queda do mod. A origem da arte é a intro de Cuphead.
- **Morte.** `anim_player_death_level_start` (ID 56) usa 11 exposições, 24 FPS, 0,4583 s. `anim_player_death_level_idle` (ID 51) usa 24 a 24 FPS, 1 s por ciclo. A leitura dirigida de `PlayerDeathEffect.float_cr` confirmou velocidade inicial de 125 px/s no primeiro fantasma e alternativas de 200 e 275 px/s em revives sucessivos. O mod usa a velocidade solo inicial, ou 2,2727 unidades/s na conversão espacial padrão.
- **Parry.** Os clipes corporais IDs 190 e 191 têm oito quadros, 30 FPS e duração de 0,2667 s. A janela do colisor é 0,20 s. O perfil visual usa raio de 70 px e centro 50 px acima dos pés. A conversão de 1620 px/s dá impulso de 29,4545 unidades/s. Hit-stop configurado em 185 ms para Parry e 138,75 ms para Whetstone.
- **Escalas.** A referência visual de 1,50 unidades para 128,423 px implica 0,01168014 unidades/px. O renderizador mede a malha do Idle quando disponível. A cinemática padrão usa 1/55 unidade/px. Os testes reproduzem o comportamento balístico a 50 e 120 Hz. O HUD parte de uma referência 720p com limite horizontal independente.
- **Dano fracionário.** 25 acertos aceitos de Spread a 1,24 produzem 31 pontos de dano no host inteiro. Um acerto recusado por imunidade mantém HP e saldo. O caso não mede distribuições contra todos os chefes.

## Cobertura do arsenal

As suítes existentes executaram ataques básicos e EX das nove armas, incluindo cadência e o fluxo de emissão em zona de caminhada. Os testes direcionados cobrem pulsos e orçamento do Peashooter, Cone e expansão do Spread, aquisição e órbita do Chaser, percurso de retorno do Roundabout, quique e fusível do Lobber, limiar do Charge, fragmentação e P. Turret do Crackshot, estreitamento e feixe do Converge, bem como curvas e teto do Twist-Up. A referência de Chaser de `0,15/0,15 s` permaneceu no código de acordo com `Homing.Basic.fireRate`. A homologação audiovisual individual ainda exige o jogo.

## Arquivos modificados

- Apresentação: `src/AnimationBank.cs`, `src/CupheadAnimationSystem.cs`, `src/UIManager.cs`, `src/ScaleSystem.cs`.
- Combate: `src/CupheadBullet.cs`, `src/CupheadCharmSystem.cs`, `src/CupheadCombatSystem.cs`, `src/CupheadEffectsSystem.cs`, `src/CupheadSuperSystem.cs`, `src/CupheadWeaponSystem.cs`, `src/ParryBridge.cs`, `src/WeaponProfiles.cs`.
- Equipamento e entrada: `src/EquipmentPanel.cs`, `src/CupheadInputController.cs`, `src/ModEntry.cs`.
- Testes: `tests/WeaponFidelity/FixtureHost.cs`, `FixtureUnity.cs` e `Program.cs`.

## Testes e pendências

- Build de produção `net472` / C# 7.3 com assemblies reais de Hollow Knight, sem avisos ou erros.
- 108 casos comportamentais, 2 de pool, 6 de apresentação, 10 de implantação e 33 em Python. AthenaRules passou. Um teste com o `ConfigFile` real do BepInEx gravou e releu valores isolados em dois arquivos auxiliares em workspace.
- O benchmark Athena do fixture executou 10.000 iterações. Mediu 1,29 µs de média, p95 de 3,80 µs e 40,82 bytes alocados por iteração. O fixture inclui alocações próprias por consulta. Esses números medem a simulação do teste e deixam CPU, GPU e memória de Unity pendentes.
- O Athena bloqueou o lançamento pela ausência de Windows Sandbox. Permanecem em aberto a validação prática de carregamentos e mortes consecutivas, banco em cenas reais, aquisição de fragmentos e receptáculos, responsividade em resoluções variadas, persistência entre slots dentro do jogo, encontros com chefes, NPCs, progressão e comparação com as capturas de referência.
