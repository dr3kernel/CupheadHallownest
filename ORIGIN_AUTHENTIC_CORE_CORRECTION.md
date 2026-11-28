# Project Origin — Authentic Core Correction

Base `27693553b040f19659dab4f9c0e97c91a332a477`.

## Parry

- `LevelPlayerMotor.ForceParry` inicia a tentativa no salto e no fim do Dash. `AbstractParryEffect.lifetime_cr` dispensa o limite de 200 ms quando P. Sugar está equipado, inclusive para tentativas manuais. O mod adiava a pose automática até o contato e impedia a abertura após um Dash que cancelasse a tentativa anterior. Agora a pose começa na abertura, o Dash cancela e rearma o efeito aéreo até o primeiro sucesso, e o Parry manual continua disponível para encadear acertos.
- `AbstractParryEffect.OnCollision` e `hit_cr` separam projéteis, entidades, interruptores e Whetstone. A bofetada deixou de enviar dano genérico. Cogumelos, espinhos e inimigos identificáveis, alcançados por baixo do jogador durante a descida, mantêm pogo de progressão. O alcance adicional vale apenas para esses contatos, inclusive em `Compatibility`. Projéteis marcados de Hallownest só têm seu dano retirado quando `DamageHero.OnEnable` garante que ele será restaurado na próxima ativação.
- `hit_cr` consome a carga aérea de Whetstone no primeiro Parry bem-sucedido. A classificação veta dano em inimigo imune. Em Hallownest, o machado precisa de dano aceito para conceder o hit-stop curto e o rebote. A aura inicia no impacto, de acordo com a ativação de `sprites` no original.
- `PlayerStatsManager.HealerCharm` e `CalculateHealthMax` concedem também capacidade máxima nas curas 1, 3 e 6. O mod aplica esse bônus transitório pelo mesmo escopo que isola Heart e Twin Heart dos saves, respeitando Joni e Shell Binding. Os seis primeiros Parry de projétil não geram cartas com Heart Ring. O primeiro rebote de P. Turret vale 0,1 carta, pois `OnParry` define `parryTimeOut` antes da leitura de `ParryMeterMultiplier`.
- A recuperação cancela a sustentação do salto duplo nativo antes de escrever o impulso. `LevelPlayerMotor.OnParryComplete` não reabre o Dash aéreo de Cuphead. O mod conserva o gasto desse Dash em contatos originais e conserva a recuperação nativa de habilidades nos pogos de progressão.

## Movimento

- `PlayerInput.GetAxisInt` e `LevelPlayerMotor.HandleWalking` quantizam a direção e impedem corrida ao agachar. A corrida usa a zona morta radial de 0,375 e o corte horizontal de 0,38268. A entrada de agachamento usa o corte vertical de −0,705 no chão. Motor, pose e ponto de emissão usam a mesma decisão, com exceção da movimentação nativa em zonas de caminhada.
- `LevelPlayerMotor.HandleDash` aplica 1100 px/s até `DashComplete` aos 300 ms. Os campos `dashEase` e `dashEndTime` declarados em `Properties` não são lidos pelo motor recuperado. O mod removia velocidade aos 210 ms. O Dash comum no chão também passa a usar os 100 ms de recuperação de origem, com as variantes nativas de progressão sob o jogo hospedeiro.
- `LevelPlayerMotor.HandleJumping` deixa de sustentar o impulso na soltura, sem zerar a velocidade de subida. O hook de `JumpReleased` mantém o cancelamento nativo da sustentação e das filas, preservando a velocidade apenas nas subidas controladas por Cuphead. A gravidade de origem passa a atuar também no passo sustentado e usa o mesmo limite de queda no clamp nativo e no adaptador.

## Pendências observáveis

- Homologar em jogo a curva de salto e Dash, o contato com espinhos e cogumelos e os encontros com inimigos imunes. O adaptador aplica P. Sugar somente no ar, portanto o caso de Dash concluído no chão conserva o comportamento do hospedeiro.
- O áudio e o prefab específicos de cura do Heart Ring ainda precisam de integração audiovisual. Entidades marcadas sem contrato nativo verificável conservam seu ciclo de vida. A janela de buffer de 134 ms continua usando a fila de ações do hospedeiro.
