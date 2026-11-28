# HUD e calibração do arsenal

Base `6f7fe17960b4b8af6697e98c4df2058b2ec749b3`.

O medidor de Soul tem trilhas independentes para carga e reservas. Cada trilha usa sua capacidade nativa, mostra os valores atuais e indica limitação por texto e cor. HP, cartas, arma e Charm continuam usando a arte local. Soul usa uma adaptação gráfica do mod e o texto usa a fonte disponível no host. As máscaras especiais e os efeitos de aquisição mantêm os tratamentos existentes.

## Matriz visual

As dimensões abaixo são largura × altura, em pixels, do retângulo de textura recortado da primeira imagem de cada sequência. Os IDs referem-se a `sharedassets8.assets`. A leitura dos dois atlases locais confirmou 1 PPU em todos os quadros das 21 sequências de projéteis listadas abaixo. Os renderizadores principais dos prefabs inspecionados têm escala unitária. Para esse material, `PixelScale × PPU_runtime / 1` preserva o tamanho do sprite em relação ao corpo e compensa diferenças de importação a cada quadro. Pivôs do atlas continuam embutidos no sprite. Dimensões visuais em pixels e dimensões do colisor são evidências distintas.

| Arma | Básico / EX no atlas | Evidência do prefab e verificação pendente |
| --- | --- | --- |
| Peashooter | 159 × 43 / 469 × 197 | IDs 5417/5418. Círculos 5/70 px, EX deslocado em (120, −5). Conferir intro, cauda e contatos do EX em jogo. |
| Spread | 61,9 × 31,8 / 160,9 × 133,8 | IDs 5530/5541. Círculos 24/50 px e deslocamentos (10, −3)/(20, 0). O prefab básico aponta inicialmente para a arte grande. Faltam curva e troca visual observadas. |
| Chaser | 51 × 54 / 79 × 82 | IDs 5646/5446. Círculos 5/10 px. Confirmar trilhas e passagem da órbita à perseguição. |
| Roundabout | 115,9 × 67,8, retorno 103,9 × 95,9 / 156 × 149 | IDs 5517/5615. Básico com caixa 70 × 30 e círculo 30 px, EX com círculo 60 px. Confirmar recuperação, áudio de captura e trilhas. |
| Lobber | 62,9 × 73,9 / 109,8 × 117,8 | IDs 5642/5592. Círculos 20/40 px. O raio do corpo do EX deixa em aberto o volume da detonação e a restituição em rampas. |
| Charge | 74,9 × 78,8, carga plena 286 × 145 / 305,9 × 324,9 | ID 5585, caixa básica 62,4 × 19 px, centro −6,23 no eixo X. Faltam as trocas de geometria por fase e o prefab específico do EX nesta medição. |
| Crackshot | 105,9 × 45,9, fragmento 325,9 × 35,9 / torreta 161,8 × 117,9 | IDs 5414/5415/5416. Círculos 5/40/5 px para normal, torreta e projétil filho. Confirmar trilhas, oscilações e impacto. |
| Converge | 166,8 × 27,9 / 995,9 × 227,9 | IDs 5419/6275, caixas 204 × 36 e 2000 × 80 px. O EX tem deslocamento de 925 px no X do prefab. O perfil atual do host ainda usa 86,5 px de espessura e requer comparação de eixo, pivô e percurso em jogo. |
| Twist-Up | 61,8 × 66,8 / 166,9 × 237,9 | IDs 5915/5914. Normal com círculo 15,56 px, offset Y −1,8. EX usa polígono. Confirmar a rotação e o volume varrido em jogo. |

## Super Arts

- **Energy Beam.** O atlas tem 20 nomes compartilhados entre trilha corporal (0,914286 PPU) e feixe (0,667391 PPU). O índice de animação corporal agora seleciona a trilha correta. O prefab 6423 tem caixa do feixe de 1532 × 460 px, offset X de 766 e nó a (46, 76), em pixels. O alinhamento do feixe, as fases de efeitos e o contato no host ainda precisam de comparação.
- **Invincibility.** O clipe 335 identifica a trilha `Cuphead` de `anim_super_invincible_start`. O mod reproduz as exposições da trilha até `EndPlayerAnimation` aos 32/24 s. O bloqueio de disparo e a janela de proteção continuam independentes dessa apresentação.
- **Giant Ghost.** O clipe 333 liga o giro lento a 16 quadros de `player_ch_superII_ghost_lariat` a 24 FPS. O primeiro mede 487,8 × 344,8 px e tem pivô (0,50, 0,38). O mod usa essa sequência na escala relativa ao corpo. A rotação rápida, as camadas de invocação e o alinhamento do volume de dano com o nó a Y=150 do prefab 5534 permanecem pendentes.

Colisores, cadências, trajetórias mecânicas, perfis de dano, pools e contratos de progressão mantêm o comportamento aprovado. A medição de prefabs registra divergências para avaliação no host. Ela não confirma equivalência prática de sons, partículas, impactos ou trajetórias.
