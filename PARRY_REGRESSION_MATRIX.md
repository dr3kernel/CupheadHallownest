# Project Origin · Matriz de regressão do Parry · Fase 5A

A baseline de comparação é `baseline-fase4d` (`d0a170b`). A matriz separa os resultados de regras C#, fixtures e inspeção estática da homologação do executável. A validação local usa uma instalação Windows com arquivos licenciados e um perfil de jogo descartável.

## Regras e integração automatizadas

| ID | Caso | Critério | Evidência disponível |
|---|---|---|---|
| TC-01 | Impulso de 1620 px/s | 29,4545 un/s com escala de movimento 1/55. O Parry comum limpa `hero.cState.bouncing`; `BounceShroom` mantém `BounceLarge(false)`. | Conversão em C# e inspeção da preservação de `912f104`. |
| TC-02 | Congelamento normal | 185 ms no relógio não escalado. | Regra C# de duração. |
| TC-03 | Congelamento Whetstone | 138,75 ms após dano aceito contra inimigo. | Regra C# de relógio e de consumo. |
| TC-04 | Buffer | Captura salto, dash e tiro apenas nos 134 ms finais. Reproduz cada borda uma vez e entrega ações nativas antes do tiro. | Regra C# e fluxo do motor testado. |
| TC-05 | Raio, centro e escala | 70 px de raio e 50 px acima dos pés em escala visual. Alterar o tamanho não muda o impulso. | Regras C# comparadas com o JSON e testes de conversão. |
| TC-06 | Associação rosa | Oito pares exatos. Importações com dimensões, pivô ou PPU divergentes usam o mesmo quadro normal. | Regras C# contra o mapa e teste de geometria do par. |
| TC-07 | Quadro e espelhamento | Sprite e orientação permanecem estáveis no hit-stop. A liberação volta ao quadro normal e aceita a próxima pose. | Teste do latch usado pelo renderizador e da fórmula de espelhamento. |
| TC-08 | P. Sugar | Arma na saída do chão ou no fim de um dash aéreo, com consumo por sequência. | Regras e engine testados. |
| TC-09 | Whetstone | Gasta apenas com dano aceito contra alvo hostil. Nenhum gasto em plataforma, projétil ou bloqueio. | Regra de consumo testada. Identidade e defesa exigem o jogo. |
| TC-10 | Heart Ring | Parries 1 a 6 sem Super Meter. Nos contatos 1, 3 e 6, cura e omite a faísca normal. No 7º, volta a conceder 20 de Super Meter, sujeito ao teto. | Sete contatos executados pelo motor, com teste de recompensa única em impacto, durante hit-stop e ao retomar. |
| TC-11 | Faíscas e aura | 9/24 s para a faísca, 5/24 s para Whetstone e 2/24 s de duração de clipe para aura. | Duração e identificação dos quadros cruzadas com os JSONs. |
| TC-12 | Áudio | Tapa no contato, Whetstone após dano aceito, som de carta apenas quando o medidor sobe. | Inspeção do despacho de eventos. Decodificação WAV testada com fixture. |
| TC-13 | Recuperação | Novos contatos após recuperação, uso de Wall Jump e Double Jump quando aplicáveis e bloqueio da tentativa fracassada até aterrissar. | Regras e motor C# exercitados. |
| TC-14 | Progressão e Fase 4D | Alcance adaptado preservado para alvos nativos no perfil híbrido. | Teste de seleção de perfil. Balística e rotas de impacto anteriores exercitadas por regras e fixtures. |
| TC-15 | Saída de cancelamento | Restaura fator temporal próprio, libera sprite e descarta reprodução e recuperação pendentes. Fator temporal de outro subsistema prevalece. | Composição de engine, latch e escopo de relógio em teste. |
| TC-16 | Rollback de alcance | `Compatibility` reutiliza `ParryRadiusWorld` configurado e o centro anterior em todos os alvos. | Regras C# incluindo configuração antiga personalizada e limites. |

## Homologação Windows pendente

| ID | Cenário | Critério e evidência mínima |
|---|---|---|
| WIN-01 | Atlas local e hit-stop visual | Listar `CH_PARRY_SPRITES`, `CH_PARRY_FX` e `CH_PARRY_AUDIO`. Capturar o mesmo índice rosa de início a fim a partir de subida e descida e nos dois lados. Comparar contorno, deltas entre pés e mão, pivô e PPU com o normal. Confirmar sequência de oito quadros a 24 FPS e a restauração no quadro equivalente. |
| WIN-02 | Sete contatos Heart Ring | Começar com vida faltante e medidor longe do teto. Observar cura nos contatos 1, 3 e 6, ausência da faísca normal nesses três, ausência de ganho de medidor até o 6º e avanço de 20 no 7º. Repetir a cura com vida cheia para verificar a política do port. |
| WIN-03 | Faísca, machado e áudio | Registrar posição do alvo em movimento antes do consumo, ponto do contato Whetstone e duração dos efeitos. Conferir clipes de tapa e machado, som da cura e do medidor, além do som de medidor cheio uma vez. |
| WIN-04 | Aura | Conferir a faixa de referências de sprites em `anim_effect_player_parry_a` PathID 101, incluindo o modo de atualização do Animator. Selecionar somente um par identificado. Comparar o seguimento do corpo no ar e em espelhamento. Verificar posição e ordem de render do pool no mesmo quadro. |
| WIN-05 | Perfis e ajustes existentes | Comparar valores efetivos de `SizeMultiplier`, `VerticalOffset`, `UnitsPerPixel` e `ParryRadiusWorld`. Testar bordas de contato, alvo atrás de parede, P. Turret, projétil marcado, inimigo e cogumelo em `OriginWithProgression` e `Compatibility`. `Original` é a opção de comparação para todos os alvos. |
| WIN-06 | Recursos de progressão | Parry de cogumelos, espinhos e alvos especiais. Depois compare passagem por portas, barreiras, alavancas e cipós e a luta completa contra False Knight. Testar Double Jump sem alvo, Wall Jump, Crystal Dash e retomada do jogo após diálogos e banco. |
| WIN-07 | Tempo, morte e transições | Interromper durante janela e hit-stop com pausa, morte, hazard, F8, mudança de cena e perda de foco. Verificar restauração do relógio e ausência de replay tardio, faísca, aura ou sprite rosa residual. Testar também pouso, dash e cast. |
| WIN-08 | Encadeamento, falha e Whetstone | Tentar dois alvos sobrepostos, repetir um alvo depois de sair do círculo e medir impulso no passo seguinte. Whetstone só usa 138,75 ms quando o dano foi aceito. Confirmar que paredões com `HealthManager` não consomem o Charm. |
| WIN-09 | Combate da Fase 4D | Conferir um flash por disparo, origem direcional e radial, tiros agachados perto de chão, imunidades, obstáculos e efeitos do Ferrão após F8. Verificar colisão, render interpolado e novo respawn de projéteis e VFX sob saturação. |
| WIN-10 | Build, hash e segurança | Compilar produção com os assemblies locais `net472`. Conferir o hash do arquivo instalado e trocar de volta à DLL protegida em pasta isolada. O runner automatizado deve recusar execução sem o Windows Sandbox. |

Use `ORIGIN_WINDOWS_VALIDATION.md` para aplicar o patch, coletar os registros passivos e reverter a geometria.
