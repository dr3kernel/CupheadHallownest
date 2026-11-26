# Matriz de armas — Athena Omega

Valores de configuração em `ModEntry.cs`, `BallisticRules.cs`, `CupheadBullet.cs` e `SuperManager.cs`. A velocidade das armas usa o fator configurável `k = UnitsPerPixel` (padrão 1/55). Dano é o valor base do port antes das regras nativas. Cadência é o intervalo programado entre disparos. As medidas de jogo, a origem dos coeficientes e as diferenças para o original constam em [Athena Omega — referências](ATHENA_OMEGA_REFERENCIAS.md).

## Disparos normais

| Arma | Velocidade inicial | Dano por projétil | Intervalo programado | Alcance e comportamento |
| --- | ---: | ---: | ---: | --- |
| Peashooter | 2250 × k | 4 | 0,11 s | 30 un, projétil único, raio 0,35 un e arte com extensão de 1,25 un. |
| Spread | 2250 × k × fator | 2 | 0,18 s | Cinco projéteis a intervalos de 15°. Alcance `(375 - 20 × índice absoluto) × k`. Fatores de velocidade 1, 0,5 e 0,75. |
| Chaser | (1000 ± 100) × k | 3 | 0,15 s | Um projétil teleguiado. Alcance de 2,5 s à velocidade inicial. |
| Roundabout | 1400 × k | 5 | 0,20 s | 30 un de percurso; inverte em um dos quatro limiares da base e aumenta a velocidade de volta em 1,6×. |
| Lobber | 1200 × k | 7 | 0,35 s | 30 un, gravidade `-38 × 50 × k`, até dois quiques. |
| Charge | 1050 × k ou 1300 × k | 4 ou 28 | 0,25 s | 30 un. Soltar o botão dispara. Carga completa a partir de 1 s. |
| Crackshot | 1050 × k | 5, depois 3 | 0,28 s | 30 un. Sem contato antes de 350 × k, troca para cometa, com arte própria e velocidade de 1600 × k. |
| Converge | 1800 × k | 2 | 0,22 s | Três disparos perfurantes, a 0° e ±25°, alcance máximo de 30 un. |
| Twist-Up | 630/819/945 × k | 2 | 0,20 s | Três trajetórias ascendentes, com aceleração `28 × 50 × k × rampa` e alcance de 30 un. |

## EX e orçamento de dano

| Arma | Comportamento no port | Dano configurado |
| --- | --- | ---: |
| Peashooter | Mega Peashot, até cinco contatos por projétil | 25 por contato |
| Spread | Oito projéteis radiais | 6 por projétil |
| Chaser | Quatro orbes orbitam o herói; uma nova ativação lança os orbes anteriores em homing | 7 por orbe |
| Roundabout | Bumerangue de maior raio com retorno, 7 contatos na ida e até 5 na volta | 25 por contato |
| Lobber | Orbe pesado com um quique | 36 no contato |
| Charge | Radial Barrage, pulso único ao redor do personagem, com alcance de 0,75 un e linha de visão até o alvo | 26 por entidade |
| Crackshot | P. Turret, deslocamento de implantação, até seis disparos enquanto houver alvo e lançamento por Parry | Orçamento de 30 no conjunto dos disparos e lançamento, 5 por disparo |
| Converge | Três feixes a 0° e ±15°, até três contatos por feixe | 9 por contato |
| Twist-Up | Tornado ascendente com aceleração | 25 no contato |

O limite comum de 6 s, o período da órbita calculado da razão alcance/velocidade, o raio derivado do colisor do herói e a divisão inteira do dano da torre são escolhas do port. Roundabout guarda contatos separadamente para ida e volta. Os demais projéteis usam o histórico de cada instância. Os contratos nativos ainda podem recusar um golpe.

## Super Arts

| Super | Duração programada | Contrato no port |
| --- | ---: | --- |
| Energy Beam | 1,20 s | Até 12 pulsos espaçados em 0,10 s, com dano 14 por entidade/pulso. O traçado para no terreno sólido. |
| Invincibility | 4,80 s | Restringe o bloqueio ao fluxo de dano do herói que o patch cobre. Morte, saída de cena e desativação encerram a execução. |
| Giant Ghost | 3,50 s | Até 14 pulsos espaçados em 0,25 s, raio de 3,2 un, dano 6 por entidade/pulso e linha de visão. |
