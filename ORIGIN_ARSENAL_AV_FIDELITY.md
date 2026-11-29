# Project Origin — Arsenal & Audiovisual Fidelity

Base `665b5fcee370411cb1475e1de0adba2b30d83d92`. Os IDs referem-se a Cuphead 1.3.4, `sharedassets8.assets`. Os tamanhos de arte conservam a conversão por PPU. As formas dos projéteis usam a escala de movimento. Energy Beam e Giant Ghost usam a mesma escala de apresentação para arte e área de dano.

| Arma | Correção implementada e evidência |
| --- | --- |
| Peashooter | O básico usa o círculo de 5 px. EX usa o círculo de 70 px deslocado em (120, −5), a intro de três exposições, o loop e a saída dos clipes 280–282. As duas partes com grafias diferentes de `EX` foram reunidas em ordem numérica. O áudio de pulso segue o dano aceito e o ledger continua limitando três pulsos e 25 de dano. |
| Spread | `WeaponSpread.fireBasic` define velocidades ×1, ×0,50 e ×0,75 com reduções de alcance de 0, 20 e 40 px. As duas pistas externas usam a trilha grande do clipe 283. Os círculos normal e EX usam os raios e centros dos prefabs 5530 e 5541. |
| Chaser | Os contatos usam círculos de 5 e 10 px. As variantes têm trilhas separadas de atlas. A saída da órbita preserva a tangente inicial e volta à perseguição sob o filtro de visibilidade existente. |
| Roundabout | As duas curvas do básico usam seno/cosseno e os pares de distâncias de `WeaponBoomerang`. Os clipes 213–214 alternam caixa de 70 × 30 e círculo de 30 px. EX usa o círculo de 60 px, a lateral de 55 px no ponto de retorno e dois rastros com atrasos de 2 e 5 passos. A captura aciona a saída e solicita o áudio de recuperação. |
| Lobber | `WeaponBouncerProjectile.HitGround` aplica o fator 1,3 e a perda de 800 px/s à magnitude. O mod mantém reflexão pela normal em rampas e usa as duas transições de quique. EX separa o círculo de voo de 40 px da explosão de 140 px do prefab 5442, com deduplicação e oclusão. |
| Charge | O tiro básico usa a trilha `weapon_charge_loop` do clipe 233 e a caixa do prefab 5585. O tiro pleno usa as chaves amostradas do clipe 237 e a caixa constante de 152,4 × 80 px do clipe 238. EX usa a área do prefab 5466, raio 119,68 px e centro X −14,05 px, e expira no evento de 15/24 s do clipe 239. |
| Crackshot | Normal e fragmento usam os círculos de 5 px e a intro do cometa. P. Turret usa o círculo de 40 px, chegada senoidal em 0,5 s, trilhas próprias de lançamento e impacto e áudio vinculado à instância. Substituir o EX lança a torreta anterior. O primeiro Parry mantém 0,1 carta e a segunda oportunidade fica disponível após 0,15 s, conforme `WeaponCrackshotExProjectile`. |
| Converge | Básico usa caixa de 204 × 36 px. EX avança o pivô em 100 px até o limite do terreno e usa a caixa 2000 × 80 com centro local X 925. As duas varreduras preservam o bloqueio por terreno e compartilham a deduplicação. |
| Twist-Up | O básico acompanha a tangente e usa o círculo de 15,56 px com Y −1,8. O EX conserva a trajetória espiral, avança a emissão 120 px, cresce de 50% a 100%, mantém a lâmina na vertical e usa quatro faixas conservadoras para o trapézio do prefab 5914. Os dois rastros reciclam com o projétil. |

Energy Beam usa a caixa de 1532 × 460 px e o nó (46, 76) do prefab 6423, com início após 37/24 s, bloqueio por terreno, cinco pulsos e trilhas separadas de abertura, disparo e saída. Giant Ghost usa o evento aos 63/24 s, a caixa 200 × 300 com centro Y 175 do prefab 5534, duas camadas de invocação e os quadros 17–24 no giro rápido. Invincibility mantém apresentação e proteção independentes. Heart Ring usa a faísca do clipe 94 e cinco partículas do clipe 93, com reciclagem no pool.

## Pendências de fidelidade

- A etapa foi aferida com consultas de física instrumentadas e assemblies reais na compilação. Ritmo visual, oclusão das artes pelo cenário, mixagem, alcance efetivo em salas reais e progressão aguardam captura no jogo.
- Os WAVs locais não incluem a recuperação de Roundabout, a detonação de Lobber nem a cura específica de Heart Ring. A nuvem original de estrelas de Peashooter EX pertence a um prefab de partículas e não foi substituída por sprites de outro ataque. O flash de material do Heart Ring permanece pendente.
- O fusível de Lobber EX em solo, o retorno de Roundabout EX ao jogador e a condução e duração de combate de Giant Ghost conservam adaptações de Hallownest. As inclinações contínuas do trapézio de Twist-Up EX e as exposições repetidas de alguns clipes de invocação ainda são aproximações.

## Revisão S10

- `WeaponBoomerangProjectile.ex_cr` fixa o destino de cada trecho na virada. Cada retorno usa uma senoide de 0,8 s, com captura radial pelo centro do jogador. O clipe 217 tem apenas o evento de fim da animação de morte. A recuperação usa essa saída visual e mantém o limite de segurança de Hallownest para projéteis perdidos.
- `WeaponBouncer.fireEx` usa 1.200 px/s e 3.600 px/s². `WeaponBouncerProjectile.HitGround` detona o EX no primeiro contato descendente. `WeaponArcProjectile.timedExplode_cr` é a origem do fusível atribuído incorretamente ao Lobber. O raio de 140 px do prefab 5442, a oclusão e o contrato nativo de dano permanecem ativos.
- O prefab 5914 define os extremos do trapézio em X ±24/Y −100 e X ±90/Y 80. Twist-Up EX usa oito faixas conservadoras, a lâmina vertical desde a emissão e uma vida máxima de quatro segundos, inclusive durante congelamento de impacto. O movimento mantém integração contínua entre passos do host.
- `PlayerSuperGhost.FixedUpdate` e `WeaponProperties.LevelSuperGhost` confirmam condução direcional com retenção da última direção, aceleração em dois estágios, combate de 1,8 + 3,8 s e pulsos de 5,1 a cada 0,22 s. O host conserva dano inteiro, oclusão e encerramento por transição. A voz e o som de início do giro usam os WAVs originais disponíveis.
- Efeitos de saída de Roundabout EX e Twist-Up EX ficam reservados para o término. Permanecem pendentes os prefabs dos efeitos de contato, incluindo as estrelas de Peashooter EX, o mapeamento do evento genérico de áudio dos EX, o WAV de detonação do Lobber no conjunto instalado e a calibração visual da captura. O coração de Giant Ghost, seu limite pela câmera original e a validação audiovisual em jogo também permanecem pendentes.
