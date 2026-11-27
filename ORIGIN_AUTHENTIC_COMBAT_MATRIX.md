# Project Origin · Matriz diferencial de combate

A implementação parte de `98cf49c2a00a3bb9383e64bfc4129144ef88a96a`. Não havia um novo handoff com parâmetros originais nas referências remotas verificadas durante a operação. Mantive os valores do port que ainda dependem dessa evidência. [Matriz de finalização](ORIGIN_WEAPON_FINALIZATION_MATRIX.md) · [Relatório mecânico](ORIGIN_MECHANICAL_FIDELITY_INTEGRATION_REPORT.md) · [Relatório original de runtime](PRIORITY_RUNTIME_FIDELITY_REPORT.md) · [Handoff anterior](ORIGIN_WEAPON_SPECIFICATION_HANDOFF.md)

| Arma | Normal | EX | Evidência a fechar com o handoff |
| --- | --- | --- | --- |
| Peashooter | Mantém emissão, velocidade e cadência da baseline. | Os pulsos 8/8/9 e o limite de cinco entidades só avançam quando o host aceita dano. Preserva o espaçamento percorrido de 80 px. | Qual método, evento e relógio disparam o hit-stop de 0,05 s. |
| Spread | Os cinco raios em 0°, ±15° e ±30° continuam cobertos pelos testes. | Mantém oito raios e recorte contra terreno. | Enumeração dos ângulos, raio/offset inicial, dano 3,4 ou 4,3 e curva de encolhimento. |
| Chaser | Mantém busca por alvos vulneráveis e visíveis. | Mantém órbita anterior se a nova rajada falhar por saturação ou erro. | Curvas de aquisição, rotação e velocidade da órbita. |
| Lobber | Mantém os dois ricochetes e a integração a 50/120 Hz. | Mantém detonação direta e fusível armado no chão, com 28 base e deduplicação por inimigo. | Forma, dimensão e pivô da explosão. O raio de 0,65 un é adaptação da baseline. |
| Charge | Mantém limiar binário de 1 s e testes para os dois danos e duas velocidades. Dano 4/28 no host, 6/46 no perfil opcional. | O ataque radial mantém seus próprios resultados mesmo se um callback disparar uma busca da P. Turret. | Velocidade de tiro fraco (1.000/1.050 px/s), momento da emissão e coordenadas autorais. |
| Roundabout | Mantém ida e retorno com cargas de dano próprias. | O mesmo caminho de confirmação de dano mantém 35 por projétil e freeze local após aceitação. | Curvas, momento dos pulsos e limiares originais de retorno e captura. |
| Crackshot | Mantém fragmentação por distância e dano adaptado 5 → 3. | Busca de alvo da P. Turret evita invalidar a consulta do ataque que acionou o callback. Mantém a separação do contato corporal, dos filhos e do míssil por Parry. | Dano original do reto/cometa, condição exata de ancoragem e divergência 14/20 no míssil. |
| Converge | Mantém o leque calibrado aberto/travado. | Mantém caixa e oclusão bilateral. A consulta vazia já aquecida não alocou bytes gerenciados na fixture. | Curvas/taxas de abertura e fechamento, origem, pivô e orientação originais do EX. |
| Twist-Up | Mantém as três velocidades horizontais da baseline. | Reservas recusadas não reduzem a sequência até 37 ou o intervalo disponível de 0,30 s por inimigo. | Curvas de aceleração, velocidade angular, colisões e evidência que resolve 0,22 s/40 versus 0,30 s/37. |

### Contratos e HUD

- O ledger reserva um pulso antes de chamar o adaptador nativo e confirma depois de observar a perda de HP ou a destruição do receptor. A reutilização do projétil durante um callback invalida a reserva antiga. Os limites continuam em unidades de payload antes das conversões e descontos do host. O roteamento dos Grubs, obstáculos, imunidades e as fases nativas continuam no adaptador existente. [Adaptador](src/CupheadCombatSystem.cs) · [Regras](src/BallisticRules.cs)
- Consultas de colisão e homing usam resultados próprios até o fim do despacho, ainda que o callback faça outra consulta. O buffer expande se necessário, pode ser reutilizado entre consultas e devolve os resultados sem reter referências aos colisores. [Projéteis](src/CupheadBullet.cs)
- Se uma transição começar depois de `LateUpdate`, o `Repaint` que retém o HUD de Cuphead restaura a posse dos renderizadores nativos. Máscaras especiais e o Orb continuam nativos. As regressões de HP, cartas fracionárias, consumo EX e Super, Alma opcional e recursos ausentes permanecem na suíte. [HUD](src/UIManager.cs)
- Emissão e esfera continuam usando o contrato do AGY da baseline. Os testes existentes cobrem emissão na subida, descida e pouso. Para uma futura mudança no registro de uma rajada cancelada, o contrato a acrescentar é uma consulta de origem sem efeito visual, seguida de notificação após o commit do pool. [Controlador do AGY](src/CupheadAnimationSystem.cs) · [Suíte](tests/WeaponFidelity/Program.cs)

### Evidência independente

| Execução | Resultado |
| --- | --- |
| `OriginWeaponFidelity` em `98cf49c` | 68 passaram. Os dois novos casos de imunidade falharam contra a baseline. |
| Após corrigir pulsos, antes das correções de consulta e HUD | 70 passaram e os três novos casos de sobrescrita, retenção de referência e transição entre eventos falharam. |
| `OriginWeaponFidelity` final | **74 passaram**. Inclui 512 ticks de consulta vazia aquecida sem nova alocação gerenciada na fixture .NET 9. |
| Demais suítes | **5.088** asserções em cada execução .NET 8 e .NET 9. **6** de IL sintético, **24 + 9** Python e **10** de implantação transacional. |
| Compatibilidade | O código ligado à suíte compilou com referências `net472` e C# 7.3, com host sintético. |

A física das fixtures devolve colisões programadas. O teste de alocação mede apenas a thread da fixture. As dependências de produção do jogo e os prefabs do original não estavam disponíveis. Unity, progressão completa, áudio, DLL Windows e equivalência visual permanecem sem homologação nesta execução.
