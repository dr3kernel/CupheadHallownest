# Project Origin · Implementação de fidelidade das armas

A branch `feat/origin-weapon-fidelity` parte dos testes em `659ac3b007af3a7d9ec8ff63c1f8e2367af88818` e da produção em `6ce8f7e29ea89de89a0f377a2a91ea98fdcc407b`. Os commits `dd00468` e `ef3bbfb` registram respectivamente a correção do HUD e do desligamento fatal, e a centralização do arsenal com suas regressões. O diff de produção contém somente os arquivos autorizados e duas regras puras. O handoff adicional em `d6ebfa7` foi lido durante a operação. Seus controladores ficaram fora da branch de implementação. [Handoff do AGY](https://github.com/andrehenri0710-code/CupheadHallownest/blob/d6ebfa7ec8bfa9baf7ae0c275c9701c81c8e0fda/ORIGIN_WEAPON_SPECIFICATION_HANDOFF.md) [Auditoria de partida](ORIGIN_WEAPON_FIDELITY_AUDIT.md)

## Arsenal

A tabela em `WeaponProfiles.cs` mantém valores atribuídos a Cuphead 1.3.4 e valores inteiros de Hallownest lado a lado. As cadências alimentam tanto os disparos quanto a duração da pose de corrida com tiro. As rajadas seguradas preservam o resíduo de quantização de um frame. Uma pausa longa descarta o atraso. As velocidades em pixels e as distâncias documentadas são convertidas pela escala física uma vez. Raios visuais, alcance ajustado ao host e dano aceito pelo inimigo continuam em domínios separados. [Perfis](src/WeaponProfiles.cs) · [Emissão](src/CupheadWeaponSystem.cs) · [Fontes do AGY](CUPHEAD_ORIGINAL_PARAMETERS.json) · [Mapa de projéteis](PROJECTILE_ASSET_MAP.json)

Cada rajada passa pela validação de capacidade, inicializa os projéteis e só então consome a carta de EX. Rejeição ou exceção durante a inicialização devolve os projéteis preparados. Chaser conserva a órbita anterior até a confirmação da nova, e a emissão normal só atualiza a cadência depois da rajada completa. Os testes verificam a posse no pool e o saldo de cartas, inclusive na falha após a inicialização de parte da rajada. [Transação](src/CupheadWeaponSystem.cs#L119-L154)

| Arma | Normal | EX | Dados pendentes |
| --- | --- | --- | --- |
| Peashooter | **0,11 s**, 4 @ 2.250 px/s. Cadência de rajada contínua corrige a quantização de frame. | 8/8/9 por entidade admitida, intervalo espacial de 80 px, no máximo cinco entidades. Admitir a quinta mantém ativos os pulsos que ainda faltam. | Evento e escopo do hit-stop de 0,05 s. |
| Spread | **0,13 s**, 5 × 2 @ 2.250 px/s. Usa os cinco raios explícitos do handoff, com 0°, ±15° e ±30°, e alcance de 375 px. | Oito espículas de 4 @ 500 px/s. O port aplica os 100 px documentados à posição no anel e corta a emissão de cada raio quando há terreno. | O mapa anterior traz cone de 45° e dano EX 4,3. O handoff traz direções explícitas e dano EX 3,4, com adaptação sugerida de 3. O port usa as direções do handoff e mantém o dano EX de produção de 4. Solicito a sequência de ângulos, os danos e a aplicação do raio de 100 px por fase do prefab. |
| Chaser | **0,15 s**, 3 @ 1.000 px/s. Aquisição e revalidação evitam alvos inválidos, invulneráveis ou ocluídos. O port usa rampa linear no intervalo recuperado de 0,40 s. | Quatro orbes de 7 @ 1.500 px/s. Nova órbita confirmada lança a antiga. A órbita ainda usa a folga do colisor do host. | Curva de rotação original, velocidade angular e condição de saída da órbita. |
| Lobber | **0,33 s**, 7 @ 1.200 px/s. A posição integra gravidade por passo, subdivide no ápice e resolve o tempo do contato ao longo da direção consultada. Mantém dois quiques com calibração do host. | 28 @ 1.600 px/s e gravidade própria de 2.750 px/s². O limite de 25 unidades não antecipa o fim em voo livre. O fusível de 2 s, contado desde a emissão no port, produz a apresentação existente. | Estado original que inicia a detonação, reação a impacto/solo e colisor, alcance, dano e filtro de uma eventual explosão de área. |
| Roundabout | **0,25 s**, 5 @ 1.400 px/s, volta com 8 a ×1,6. O handoff assinala 8,5/12,75 no original. O passo preserva o limiar de retorno quando ele cai entre dois ticks. | 5 por entidade a cada 0,20 s, teto de 35 por entidade e histórico contínuo através da virada. | Escopo original de `maxDamage`, evento/escopo do freeze de 0,10 s, movimento lateral e condição de retorno do EX. A virada EX em 0,4 unidade segue a adaptação preexistente. |
| Charge | **0,25 s** de cooldown no host e carga plena em 1 s. Padrão **4/28**. `[OriginalCombat] UseOriginalChargeDamage = true` seleciona **6/20/46**, com limiares em **0,4/1,0 s**. A fase intermediária usa 1.050 px/s e arte fraca no port até haver referência de velocidade própria. A etapa plena conserva 1.300 px/s. A soltura aguarda cooldown ou capacidade e é cancelada ao suspender, trocar de arma ou confirmar EX de Charge. | Pulso radial único de 26, raio de 300 px e linha de visão. | Solicito velocidade, colisor, arte e sincronização sonora da fase intermediária. Validar 6/20/46 contra HP efetivo, Charms, ganho de cartas e chefes. |
| Crackshot | **0,32 s**, 5 → 3 @ 1.050 → 2.500 px/s. A divisão a 290 px afeta arte, dano, velocidade e homing. | P. Turret conserva cinco tiros de 4/3/4/3/4 @ 2.000 px/s e lançamento por Parry de 14. Busca e tentativas falhas respeitam os 0,28 s do host, inclusive se o pool estiver cheio. | O handoff registra 7/3, o JSON 10,56/6,70 e a adaptação atual 5/3. Solicito as leituras da lógica de dano e o colisor/fase de `collideDamage=12`, além do instante de ancoragem. |
| Converge | **0,22 s**, 3 × 2 @ 1.800 px/s e 2.000 px uniformes para o leque perfurante. Mira abre a ±25° e fecha a ±10° com a trava explícita. | Feixe vertical de 21, 0,30 s, altura de colisão derivada dos 86,5 px e alcance de 28 un do host. Linha varrida bloqueada por terreno e deduplicada por entidade. | Solicito origem/pivô, extensão e forma exata do colisor vertical, a condição independente de convergência pelo analógico e a origem de 3,2 no handoff frente a 2,67 no JSON. |
| Twist-Up | **0,20 s**, três tiros de 2. Aceleração e saídas continuam calibradas para Hallownest. | 8 por contato, cap 37 e intervalo de 0,30 s conforme o JSON de parâmetros e a implementação existente. | Mapa de projéteis diverge em 0,22 s e 40. JSON e handoff concordam em 0,30 s e 37, mas divergem em dano normal (2,33 e 2,5). Solicito a fonte da curva física normal e o fluxo de colisão/rotação das lâminas. |

Todos os danos da tabela são payloads anteriores às regras nativas. Os valores fracionários originais de Spread, Chaser, Lobber, Roundabout, Crackshot, Converge e Twist-Up foram mantidos para comparação. Os valores inteiros de progressão existentes continuam padrão. O Chaser usa os 0,15 s que já constam no código e no relatório cirúrgico. O grafo publicado apresenta 0,133 s e deve ser reconciliado com o dado original. [Grafo técnico](CUPHEAD_DEPENDENCY_GRAPH.md#23-sistema-de-armas-e-projéteis-weaponproperties) · [Matriz da revisão cirúrgica](SURGICAL_RECOMPILATION_AUDIT.md)

### Contratos solicitados ao AGY

1. Enviar os valores e a ordem de estados para os pontos em aberto da última coluna, com método ou prefab, unidades e contexto de execução. Prioridade para a apresentação do Charge intermediário, o pivô do Converge EX, a fase e área do Lobber EX, o split/freeze de Roundabout e a colisão da P. Turret. Uma tabela de parâmetros e trechos de telemetria são suficientes.
2. Na camada de combate, preservar a passagem por `HitCupheadContact`, o tipo Nail/Spell, a deduplicação por identidade e a recusa de imunidades nativas. O tipo `CycloneHits` mantém a assinatura anterior e agora representa tanto Cyclone quanto Jumbo Rebound. O contrato atual reserva o pulso antes de saber se houve perda de HP. Para contabilizar só pulsos aceitos sem duplicar contatos e sem perder objetos de progressão, é necessário expor no adaptador a diferença entre tentativa, efeito no alvo e dano aceito. O evento da prisão do Grub permanece com o AGY. [Adaptador atual](src/CupheadCombatSystem.cs#L177-L295)
3. Em animação e telemetria, manter `CurrentCadence`, `TryPrepareEmission`, `ResetEmission` e a posse nativa de Parry, Super Arts e dano. A duração aérea do Lobber EX é temporal. O campo de alcance de spawn sai com 0 para essa modalidade. Os spans de controle de tiro e rotação podem usar essa distinção para evitar inferir o alcance a partir de uma medição de FPS. [Dados de emissão](src/ModEntry.cs) · [Regra de fusível](src/BallisticRules.cs)

## HUD e ciclo de vida

- `[UI] HudAssetDirectory` aceita diretório local absoluto ou relativo à raiz de `asset-root.txt`. Vazio usa a subpasta `hud`. A carga ocorre uma vez por configuração, registra ausência ou falha, libera texturas na troca de raiz, ao destruir o componente e após falha fatal. Alterar a configuração ou recarregar o plugin permite repetir a carga.
- `SuppressNativeHUD` toma apenas os renderers de máscaras comuns quando o HUD pode mostrar HP e capacidade. Alma continua nativa. Máscaras azuis, Joni, Hiveblood, Bound Shell, ausência de sprites e estado sem HUD do mod deixam visíveis os indicadores nativos. Cartas incompletas usam uma contagem textual de Super. A UI não altera valores de HP.
- A restauração libera apenas os renderers cuja flag `forceRenderingOff` foi assumida pelo mod. O estado nativo `enabled` e renderers previamente ocultos são preservados. Troca de câmera, cena e herói, pausa, mudança de opção e desativação restauram a posse. A atualização usa buffers `List<Renderer>` reutilizáveis e consulta a hierarquia no máximo uma vez por intervalo de 0,5 s por câmera estável. Sem pacote utilizável ela não consulta a hierarquia.
- A falha fatal bloqueia a ativação pelo `Update` e pelos hooks de spawn até reiniciar o plugin. O caminho normal continua ativando Cuphead automaticamente. Na desativação, cada ação de limpeza tem seu próprio tratamento para que um erro não impeça as outras.

[HUD](src/UIManager.cs) · [Ciclo de vida](src/ModEntry.cs) · [Trava de falha](src/ActivationGate.cs)

## Testes executados

| Validação | Resultado |
| --- | --- |
| `tests/WeaponFidelity` | **61 passaram**, os 42 casos herdados reaproveitados e 19 adicionais. Inclui rollback de rajada, fonte de dano do Charge, cancelamento de soltura, oclusão e memória de projéteis, dois quiques em 50/120 Hz, EX com fusível e pulsos, mudança de câmera, falha de decode e flag fatal. |
| `tests/AthenaRules` | **155 passaram** no .NET 8 e **155** no .NET 9. |
| `tests/Presentation` | **6 passaram** em IL de alvos sintéticos. |
| `scripts/test_*.py` e verificador histórico | **24 + 9 passaram**. |
| `tests/Test-AthenaDeployment.ps1` | **10 passaram** em diretórios e processos de teste. |
| Roslyn com referências Microsoft .NET Framework 4.7.2 | `WeaponProfiles`, `BallisticRules` e `ActivationGate` compilaram com C# 7.3. |

Os testes chamam os controladores do mod com um host sintético, consultas de colisão programadas e texturas de teste. O ambiente Linux não tinha a instalação nem as dependências completas para compilar o plugin de produção. A build Windows, o comportamento de Unity/PlayMaker, a fidelidade visual/sonora, a progressão e as métricas de GC/FPS seguem sem homologação desta implementação.

```powershell
dotnet run --project tests/WeaponFidelity/OriginWeaponFidelity.csproj
dotnet run --project tests/AthenaRules.csproj --framework net8.0
dotnet run --project tests/AthenaRules.csproj --framework net9.0
dotnet run --project tests/Presentation/OriginPresentation.csproj
python -m unittest discover -s scripts -p "test_*.py"
python scripts/verify_athena_v_ballistics.py
pwsh -NoProfile -File tests/Test-AthenaDeployment.ps1
```

### Aceitação Windows

- Repetir o cenário anterior de pulo com tiro, com e sem trava, e coletar velocidade, pose, relógio e eventos de emissão. Validar mira de oito direções, transições, pausa e recuperação do Parry.
- Medir o mesmo inimigo com várias hurtboxes sob Peashooter e Roundabout EX. Registrar tempo por pulso, teto após contatos repetidos, imunidade e Stagger de chefe. Repetir Spread junto à parede, ricochete de Lobber e P. Turret em passagens estreitas.
- Registrar Charge com configuração padrão e com 6/20/46 em perfil descartável. Confirmar que saldo, dano, cadência e cancelamento não afetam aquisição de habilidades, obstáculos, NPCs, sono, Soul ou o ato de gravar o jogo.
- Validar HUD com diretório padrão, override e recursos incompletos, após banco, troca de câmera, pausa, dano, máscaras especiais e falha simulada. Coletar captura de Profiler se for necessário confirmar custo, intervalo de buscas, GC e memória.
