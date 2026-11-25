# AUDIO EVENT MATRIX — CUPHEADHALLOWNEST V1.4
**Total de Áudios Carregados em Memória:** 173 Arquivos WAV Originais  
**Canais do Pool:** 14 AudioSources Estéreo 2D + 2 Canais Dedicados de Looping Contínuo  
**Latência de Reprodução:** 0 ms (Clips pré-decodificados na inicialização)  

---

## 1. CATEGORIAS DE EVENTOS SONOROS

| Categoria | Quantidade de WAVs | Tipo de Execução | Gatilho de Disparo | Condição de Interrupção / Cutoff |
| :--- | :---: | :--- | :--- | :--- |
| **Locomoção / Dash** | 4 | One-Shot (`PlayOneShot`) | `HeroController.HeroDash` (1x por ação) | Término natural do clip (0.28s) |
| **Pulos e Aterrissagens** | 6 | One-Shot | Salto, Aterrissagem Leve e Aterrissagem Pesada | Término natural do clip |
| **Disparo Contínuo** | 18 | Looping Contínuo (`loop = true`) | Manter pressionado Attack (X ou Botão do Gamepad) | Soltar tecla de ataque, troca de cena, menu de pausa ou morte |
| **Disparo One-Shot / Impactos** | 42 | One-Shot aleatório por grupo de variação | Colisão do projétil contra paredes ou inimigos | Término natural |
| **Charge Winding & Ready** | 4 | Loop + One-Shot de Confirmação | Segurar disparo com Charge equipado por >1.0s | Disparo liberado ou interrupção |
| **Ataques EX** | 18 | One-Shot de Alta Prioridade | Pressionar Cast (A/V) com $\ge 1$ Carta | Término natural |
| **Super Arts I, II e III** | 14 | Múltiplas Camadas e Loops | Pressionar Super com 5 Cartas carregadas | Conclusão do timer da Super Art |
| **Parry Slap & Rewards** | 12 | One-Shot com Freeze Frame | Colisão bem-sucedida de Parry no ar | Imediato com congelamento momentâneo |
| **Charms e Efeitos Passivos** | 16 | One-Shot | Ativação de Smoke Bomb, Parry Sugar, Whetstone | Término natural |
| **Dano e Morte** | 15 | One-Shot | `TakeDamage`, `Die` | Interrupção de loops anteriores |
| **Interface e Trocas** | 24 | One-Shot | Troca de Arma (F6) ou Charm (F7) | Término natural |

---

## 2. POLÍTICA DE PREVENÇÃO DE METRALHADORA DE ÁUDIO (LOOP DEDICADO)

Para armas de disparo contínuo (Peashooter, Spreadshot, Chaser, Twist-Up), o sistema **NÃO** invoca `PlayOneShot` a cada frame de disparo. Em vez disso:
1. Ao detectar o primeiro disparo, ativa o `firingLoopSource` com a faixa contínua original de looping gravada pelo Studio MDHR.
2. O loop permanece em execução sem criar alocações nem sobrepor canais.
3. Ao soltar a tecla de ataque, sofrer dano, pausar o jogo ou trocar de arma, `AudioManager.StopFiringLoop()` encerra a reprodução com decaimento suave.
