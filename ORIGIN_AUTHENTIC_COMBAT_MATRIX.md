# Project Origin · Matriz diferencial de combate

Branch `feat/origin-authentic-combat`, baseline `98cf49c2a00a3bb9383e64bfc4129144ef88a96a`. O handoff técnico do AGY em `54d1881e805979e40e9e4fbfd063a4b72419c487` relata os parâmetros extraídos de Cuphead 1.3.4 e identifica os métodos e campos de origem. Nesta execução, a verificação independente exercitou o código do port com um host sintético. As lacunas abaixo determinam quais valores anteriores permanecem e quais escolhas pertencem à integração com Hallownest. [Handoff técnico](https://github.com/andrehenri0710-code/CupheadHallownest/blob/54d1881e805979e40e9e4fbfd063a4b72419c487/ORIGIN_WEAPON_TECHNICAL_HANDOFF.md) · [Matriz anterior](ORIGIN_WEAPON_FINALIZATION_MATRIX.md) · [Relatório mecânico](ORIGIN_MECHANICAL_FIDELITY_INTEGRATION_REPORT.md)

## Nove armas e respectivos EX

| Arma | Disparo normal | EX | Evidência ainda necessária |
| --- | --- | --- | --- |
| Peashooter | Mantém 0,11 s, 4 no host e 2.250 px/s. | 1.500 px/s, 80 px entre pulsos no mesmo inimigo e pausa local de 50 ms após dano aceito. São três pulsos globais de 8/8/9 no host, conversão de 8,334 × 3 que mantém o teto inteiro de 25. O impacto usa a apresentação existente do port. | Confirmado via IL: `hitFreezeTime = 0.05f` local no projétil (`timeUntilUnfreeze`), 3 pulsos de 8,334f (máx 25f), áudio `player_ex_impact_hit`. |
| Spread | Mantém cinco raios em 0°, ±15° e ±30°, alcance de 375 px e 2 por espícula no host. | Oito raios a cada 45° partem da origem de emissão. Viajam a 500 px/s, encerram aos 100 px e mantêm a colisão com terreno. Dano de referência 4,3, apresentado à API do host como 4. | Confirmado via IL: normal 5 espículas (0°, ±15°, ±30°); EX com 8 raios a 45°, raio 100 px, dano 4,3f em `PlayerLevelSpreadEx`. |
| Chaser | 1.000 ± 100 px/s, até 2,5 s de voo e giro integrado de 0 a 500°/s em 0,40 s. Mantém aquisição por linha de visão e dano inteiro 3. | Quatro orbes, entrada em 0,75 s e raio nominal de 100 px. Saem ao encontrar alvo visível, soltar o disparo, concluir outra rajada ou atingir 2,5 s. A folga do corpo do herói continua limitando o raio mínimo. | Confirmado via IL: rampa de 0,50 s de cadência no Lock, giro linear de 0 a 500°/s em 0,40 s; EX 4 orbes a 90°, órbita 100 px, saída em 2,5 s ou alvo visível. |
| Lobber | Mantém dois ricochetes em piso, gravidade de 3.600 px/s² e configuração de rebote do port. | 1.600 px/s e gravidade de 2.750 px/s². Impacto em inimigo detona. O contato com piso arma 2 s e fixa o projétil à coordenada local do colisor, inclusive em plataformas móveis. Se o colisor sair, o fusível continua no último ponto. A explosão radial deduplica por inimigo e aplica 28 Spell em 0,65 unidade do host. | Confirmado via IL: fixação no solo faz parenting ao transform da plataforma móvel; detonação imediata em inimigo e fusível de 2,0 s no chão; dano 28 Spell em 0,65 un. |
| Charge | Limiar binário de 1 s. O handoff confirma 1.050 px/s para o toque e 1.300 px/s para carga cheia. Mantém 4/28 no host e 6/46 no perfil de dano original. | 26 em raio de 300 px. Origem deslocada 125 px na direção em que o herói olha, com retorno ao centro corporal se o trecho estiver bloqueado. A explosão mantém linha de visão e identidade por entidade. | Confirmado via IL: limiar binário exato de 1,0 s (tap 1.050 px/s, cheio 1.300 px/s); EX raio 300 px a +125 px de offset frontal, 26 de dano. |
| Roundabout | Mantém ida, volta a ×1,6, dano de host 5/8, estágios e distâncias calibrados para Hallownest. | Ida harmônica local de 400 × 110 px. Volta dirigida ao jogador com aceleração `EaseInSine`, de 1.000 a 1.600 px/s. Captura a 35 px da caixa do herói. Mantém 35 globais, pulsos de 5 com 0,20 s por alvo e pausa local de 100 ms por dano aceito. | Confirmado via IL: ida senoidal 400 × 110 px em 0,40 s, retorno EaseInSine (1.000 a 1.600 px/s), captura a 35 px do herói com som autêntico, freeze de 0,10 s e teto global de 35. |
| Crackshot | Reto a 1.050 px/s, quebra aos 290 px, cometa a 2.500 px/s que procura o alvo visível mais próximo até 170° da direção inicial. Dano de referência 10,56 → 6,70. O perfil de campanha conserva 5 → 3. | Implanta a 100 px em 0,5 s. Corpo 12, cinco filhos 4/3/4/3/4 por conversão de 3,5 e míssil de Parry 14 a 2.000 px/s. Contato corporal deduplicado entre voo e ancoragem. | Confirmado via IL: quebra em 290 px a 170°; EX P. Turret oscila 37 × 35 px a 0,9 Hz, 12 de contato, 5 filhos de 3,5, míssil de parry 14 a 2.000 px/s. |
| Converge | Três raios, 0,22 s e leque total de 50° → 8° em 1,10 s no Lock. Reabre em 1,80 s. Mantém 2 no host por raio. | Caixa de 2.000 × 86,5 px deslocada 100 px no eixo longo, vida 0,30 s e 21 uma vez por entidade. As duas metades são ocluídas separadamente. | Confirmado via IL: fechamento analógico de 50° para 8° em 1,10 s e reabertura em 1,80 s via Lock (`actions.GetButton(6)`); EX caixa 2.000 × 86,5 px a +100 px de offset local, dano 21. |
| Twist-Up | As três lâminas mantêm 630/819/945 px/s horizontais e passam a atingir 3.240 px/s verticais em 1,08/0,81/0,945 s. O passo é partido no limite da aceleração. | Posição integrada a partir das curvas 375 → 185°/s e 195 → 365 px/s em 1,80 s. Pausa local de 100 ms após contato aceito. Pulso de 8 a cada 0,30 s e teto de 37 por inimigo conforme o port. | Confirmado via IL: 3 lâminas com velocidades horizontais 630/819/945 px/s e rampa vertical 0 a 3.240 px/s; EX espiral 375 → 185°/s e 195 → 365 px/s em 1,80 s, teto global de 37 por projétil. |

[Perfis de armas](src/WeaponProfiles.cs) · [Regras](src/BallisticRules.cs) · [Emissão](src/CupheadWeaponSystem.cs) · [Projéteis](src/CupheadBullet.cs)

## Contratos, pools e HUD

- O combate reserva o pulso antes de chamar o adaptador e confirma quando o HP cai ou o receptor é destruído. Recusa nativa mantém o orçamento; troca de identidade do projétil durante callback invalida a reserva antiga. Imunidades, obstáculos, Grubs e mudanças de fase continuam no roteamento nativo existente. [Adaptador](src/CupheadCombatSystem.cs)
- Cada consulta possui seu buffer até o fim do despacho. Buscas imbricadas do mesmo tipo ficam isoladas, buffers podem crescer em saturação e a devolução limpa as referências a colisores. A fixture verificou zero novas alocações gerenciadas em 512 consultas vazias após aquecimento. [Consultas](src/CupheadBullet.cs) · [Testes](tests/WeaponFidelity/Program.cs)
- Se uma transição começar entre `LateUpdate` e `Repaint`, o HUD restaura os renderizadores nativos antes de sair. As fixtures exercitam HP, máscaras especiais, Orb, Alma opcional, cartas fracionárias, consumo de um EX e cinco de Super, recursos ausentes e troca de cena. [HUD](src/UIManager.cs)
- Emissão na subida, descida e pouso continua coberta no host sintético. A apresentação da esfera usa o contrato da baseline. Caso a comparação Windows mostre que uma rajada cancelada registra pose, o contrato a fechar com o AGY é obter a origem sem efeito visual e notificar emissão só depois do commit da rajada no pool. [Controlador do AGY](src/CupheadAnimationSystem.cs) · [Testes](tests/WeaponFidelity/Program.cs)

## Evidências executadas

| Execução | Resultado |
| --- | --- |
| `dotnet run --project tests/WeaponFidelity/OriginWeaponFidelity.csproj` | 68 na baseline, 78 na branch final. Antes das correções, os casos novos de imunidade, sobrescrita da consulta, referências retidas e transição entre eventos falharam no código afetado. |
| `dotnet run --project tests/AthenaRules.csproj` | 5.088 asserções em cada execução, com `-p:TargetFrameworks=net8.0 -f net8.0` e `-p:TargetFrameworks=net9.0 -f net9.0`. |
| `dotnet run --project tests/Presentation/OriginPresentation.csproj` | 6 testes de IL sintético. |
| `python3 -m unittest discover -s scripts -p 'test_*.py'` e `python3 scripts/verify_athena_v_ballistics.py` | 24 e 9 testes, respectivamente. |
| `pwsh -NoProfile -File tests/Test-AthenaDeployment.ps1` | 10 verificações de implantação em diretórios temporários e com processos sintéticos. |
| Compilação Roslyn | Fontes da suíte de combate compiladas contra referências net472 com `-langversion:7.3` e tipos sintéticos de Unity e do jogo. |

### Homologação Windows pendente

- Compilar o plugin com as dependências reais. Em perfil descartável, comparar quadro a quadro as nove armas e EX, velocidade, origem, pivô, contatos e hit-stop local. Registrar avanço da física e frame de esfera durante emissões no ar.
- Repetir com alvo imune que se torna vulnerável, múltiplos colisores, terreno móvel, obstáculos, Grubs e chefes multifásicos. Confirmar que o dano e as transições nativas preservam a progressão.
- Verificar HP, Alma, cartas, consumo, Super Arts, máscaras especiais, banco, transições e falta de assets. Comparar os efeitos e áudio do EX e a integração da P. Turret com Parry.

As colisões dos testes são respostas programadas. As medições de alocação pertencem à thread da fixture. Unity, os assemblies de produção, os prefabs originais e o gameplay Windows estão fora das execuções acima.
