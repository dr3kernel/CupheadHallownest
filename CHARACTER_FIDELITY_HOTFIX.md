# Character Fidelity Hotfix

O clipe `anim_player_parry_attack` de Cuphead 1.3.4, ID 191 em `sharedassets8.assets`, referencia `ch_charm_parry_attack_0001` a `0008` em ordem a 30 FPS e dispara `SoundParryAxe` no instante inicial. O atlas local usa pivô normalizado (0,50, 0,38) e 1 PPU nos oito sprites. O mod usa os pivôs do atlas. Durante o hit-stop, o quadro do machado permanece visível.

A colisão usa o mesmo volume do Parry, com raio de 70 px e centro 50 px acima dos pés no perfil visual. O ataque mantém o impulso de 1620 px/s, o hit-stop de 138,75 ms e o efeito de impacto de cinco quadros no contato. Um golpe de machado aceito aplica 16 de dano base pelo contrato de acerto de Hollow Knight. O ataque a uma entidade inimiga fica sem a recompensa de medidor do Parry convencional, conforme o fluxo de contato do original. As adaptações de Parry para alvos de progressão mantêm seus contratos.

## Inventário original ainda ausente

| Componente | Estado no mod |
| --- | --- |
| Shot-A e Shot-B | O mod alterna diretamente entre armas. Faltam dois slots equipáveis independentes e a troca restrita a esse par. |
| Super | Há seleção por atalho. Falta o slot de equipamento do inventário. |
| Charm | Há seleção por atalho. Falta o slot de equipamento do inventário. |
| Persistência | Falta gravar e restaurar esse equipamento por perfil. Os saves de Hollow Knight continuam sob controle do jogo. |
