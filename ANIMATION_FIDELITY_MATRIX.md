# ANIMATION FIDELITY MATRIX — CUPHEADHALLOWNEST V1.4
**Total de Animações Integradas:** 38 Clips  
**Total de Sprites Mapeados no Atlas:** 2966 Sprites Originais  
**Fonte Original:** Cuphead v1.3.4 + DLC The Delicious Last Course  

---

## 1. MATRIZ DE ANIMAÇÕES DO XICRINHO

| ID do Clip | Frames | FPS Original | Duração (s) | Loop | Ponto de Pivô | Estado Correspondente no Hollow Knight |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `idle` | 16 | 24 | 0.667 | Sim | Pé Centralizado | Cavaleiro Parado no Chão (`Idle`) |
| `run` | 16 | 24 | 0.667 | Sim | Pé Centralizado | Cavaleiro Correndo (`Run`) |
| `run_shooting` | 16 | 24 | 0.667 | Sim | Pé Centralizado | Correndo enquanto Atira na Horizontal |
| `run_shooting_diagonal` | 16 | 24 | 0.667 | Sim | Pé Centralizado | Correndo enquanto Atira em 45 Graus |
| `aim_up` | 5 | 24 | 0.208 | Sim | Pé Centralizado | Mirando para Cima Parado |
| `aim_diagonal_up` | 5 | 24 | 0.208 | Sim | Pé Centralizado | Mirando para Cima-Direita / Cima-Esquerda |
| `aim_straight` | 5 | 24 | 0.208 | Sim | Pé Centralizado | Mirando para Frente Parado |
| `aim_diagonal_down` | 5 | 24 | 0.208 | Sim | Pé Centralizado | Mirando Diagonal Baixo (em solo ou ar) |
| `aim_down` | 5 | 24 | 0.208 | Sim | Pé Centralizado | Mirando para Baixo Parado |
| `shoot_straight` | 3 | 24 | 0.125 | Sim | Pé Centralizado | Disparo Contínuo para Frente |
| `shoot_up` | 3 | 24 | 0.125 | Sim | Pé Centralizado | Disparo Contínuo para Cima |
| `shoot_down` | 3 | 24 | 0.125 | Sim | Pé Centralizado | Disparo Contínuo para Baixo |
| `shoot_diagonal_up` | 3 | 24 | 0.125 | Sim | Pé Centralizado | Disparo Contínuo Diagonal Cima |
| `shoot_diagonal_down` | 3 | 24 | 0.125 | Sim | Pé Centralizado | Disparo Contínuo Diagonal Baixo |
| `duck` | 7 | 24 | 0.292 | Não | Pé no Chão | Agachamento Inicial |
| `duck_idle` | 6 | 24 | 0.250 | Sim | Pé no Chão | Manter Agachado |
| `duck_shoot` | 3 | 24 | 0.125 | Sim | Pé no Chão | Disparo Rasteiro Agachado |
| `jump` | 8 | 24 | 0.333 | Sim | Centro de Massa | Salto Ascendente (`Jump`) |
| `jump_descend` | 8 | 24 | 0.333 | Sim | Centro de Massa | Queda Livre e Descida (`Fall`, Sequência de Abertura) |
| `hard_land` | 28 | 24 | 1.167 | Não | Pé no Chão | Aterrissagem Pesada (Início do Jogo em King's Pass) |
| `dash` | 8 | 24 | 0.300 | Não | Centro de Massa | Dash Terrestre ou Aéreo (`Dash`) |
| `dash_smoke` | 8 | 24 | 0.300 | Não | Centro de Massa | Efeito de Fumaça do Smoke Bomb |
| `parry` | 8 | 24 | 0.333 | Não | Centro de Massa | Pulo com Rotação e Tapa Rosa de Parry |
| `hit` | 6 | 24 | 0.250 | Não | Centro de Massa | Reação a Dano e Recuo (`TakeHit`) |
| `death` | 18 | 24 | 0.750 | Não | Centro de Massa | Derrota e Espírito Subindo (`Death`) |
| `ghost` | 24 | 24 | 1.000 | Sim | Centro de Massa | Forma Espectral Pós-Morte |
| `ex_ground` | 12 | 24 | 0.500 | Não | Pé no Chão | Ataque Especial EX no Chão |
| `ex_air` | 12 | 24 | 0.500 | Não | Centro de Massa | Ataque Especial EX no Ar |
| `super_beam` | 28 | 24 | 1.167 | Não | Centro de Massa | Super Art I (Energy Beam) |
| `super_invincible` | 24 | 24 | 1.000 | Sim | Centro de Massa | Super Art II (Golden Invincibility) |
| `super_ghost` | 32 | 24 | 1.333 | Sim | Centro de Massa | Super Art III (Giant Ghost) |
| `intro` | 28 | 24 | 1.167 | Não | Pé no Chão | Animação de Puxar as Luvas na Abertura |
| `win` | 34 | 24 | 1.417 | Não | Pé no Chão | Celebração de Vitória |
| `portal_enter` | 16 | 24 | 0.667 | Não | Centro de Massa | Entrada em Portais / Transição |
| `portal_exit` | 16 | 24 | 0.667 | Não | Centro de Massa | Saída de Portais |
| `fall` | 8 | 24 | 0.333 | Sim | Centro de Massa | Queda Simples |
| `look_up` | 6 | 24 | 0.250 | Não | Pé no Chão | Olhar para Cima (`LookUp`) |
| `turn` | 4 | 24 | 0.167 | Não | Pé Centralizado | Virada Rápida de Direção (`Turn`) |

---

## 2. FIDELIDADE DOS PIVÔS E ANCORAGEM DOS PÉS

- **Ancoragem:** Todos os sprites de solo (`idle`, `run`, `duck`, `hard_land`) utilizam alinhamento de pivô inferior nos pés (`(0.5, 0.0)` em coordenadas locais de sprite), garantindo que o Xicrinho nunca afunde no terreno nem flutue acima das plataformas de Hallownest.
- **Ancoragem Aérea:** Os sprites aéreos (`jump`, `jump_descend`, `dash`, `parry`) utilizam pivô no centro de gravidade (`(0.5, 0.5)`), mantendo o raio de colisão do Hollow Knight exatamente coincidente com o centro visual do personagem.
