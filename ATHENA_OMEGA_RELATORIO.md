# Athena Omega — relatório técnico

**Parecer: pronta para homologação Windows.** A Athena X é a referência funcional, homologada pelo usuário em oito critérios, incluindo a derrota do False Knight. A Omega foi testada em regras puras, fixtures de logs e publicação transacional. A compilação da DLL do mod e a validação em jogo dependem da instalação Windows e ficam pendentes.

A branch `fix/athena-omega-fidelity` parte de `bca8e4361dfe3741adcc3081858ef439df529717`. O bundle de entrada conferiu com o SHA-256 `e877c0db07b4403c43e2f51dc55a646ddce052a0ebb8f5cd8e6dc8fe231d3946`. A tag anotada `v1.5-athena-x-stable` continua apontando para esse commit. A série Git contém código, testes, scripts e documentação. O jogo e os extratores de assets ficaram fora da entrega.

## Correções

| Área | Mudança e evidência | O que falta conferir em jogo |
| --- | --- | --- |
| P0 — implantação | Build e instalação exigem o helper local. Os testes copiam os três scripts do checkout, simulam ausência e verificam hashes nos caminhos de falha, concorrência, interrupção e rollback. | Execução no NTFS com o Norton ativo e com as políticas normais da máquina. |
| P1 — barreiras | A sonda registra estado anterior/posterior e a origem da prova no mesmo contato. O verificador exige `0 → 1` em `Breakable.isBroken`, ativação do receptor tipado ou desativação do colisor, além de verificar a travessia e a chegada à vila separadamente. | Repetição dos oito critérios da Athena X com logs novos. |
| P1 — EX | Chaos Orbit com órbita e relançamento na reativação. Radial Barrage com um pulso, linha de visão e deduplicação. P. Turret com implantação, disparos próprios e lançamento por Parry, dentro de um orçamento de dano. O custo exige capacidade do pool e o spawn de ao menos um projétil. | Geometria em rampas e plataformas, taxa de disparo da torre, alcance, interação com alvos protegidos e fidelidade audiovisual. |
| P1 — Super Arts | Energy Beam e Giant Ghost processam todos os pulsos vencidos em cada passo dentro do limite original. Invincibility mantém sua duração e o escopo do bloqueio. O cancelamento continua ligado a vida, transição, F8 e desligamento. | Pausa, interrupções, cada tipo de dano e passagem por terreno/interativos. |
| P1 — Parry e movimento | Parry, Crystal Dash e dash têm precedência quando competem com a animação de queda. A queda cinematográfica sem ação concorrente e sua aterrissagem continuam tendo estados específicos. A sonda vincula início, acerto e impulso positivo ao mesmo ID de tentativa. | Segundo toque remapeado, teclado/gamepad, subida/descida, erro sem alvo, bounce e aquisição de Double Jump. |
| P1 — campanha e saves | O bônus Heart/Twin Heart pertence ao objeto do perfil e deixa `maxHealthBase` sob controle nativo. A chamada de save serializa sem o bônus. `CharmUpdate` recalcula antes de reaplicá-lo. A desativação libera os valores transitórios. | Salvar/recarregar, máscara permanente, Joni/Heart nativos, troca de perfil, bancos, NPCs e demais marcos listados na matriz. |
| P2 — memória e áudio | Pools liberam referências de uso no retorno. A sobreposição secundária trata saturação. O leitor WAV valida RIFF/PCM16 e usa o PCM no buffer original; o descarregamento destrói os clipes carregados. | Pico de memória, saturação prolongada e sincronização dos sons com eventos e frames. |

## Campanha e compatibilidade

O caminho do herói permanece nativo em `HeroController`, `PlayerData` e PlayMaker. A auditoria percorreu os patches de entrada e movimento, a seleção visual, `InteractionBridge`, a sonda e o ciclo de vida. Ações de interação e progressão, como conversar, sentar, Dream Nail, Crystal Dash e Quake, mantêm o roteamento da baseline. A modificação de saúde foi verificada estaticamente com metadados e IL públicos da edição Modding API 1.5.78.11833, incluindo `SaveGame(int, Action<bool>)`, a serialização antes de `WriteSaveSlot` e a recomposição de `maxHealth` por `CharmUpdate`. A compatibilidade com a edição Windows alvo 1.5.80.11835 exige o build e a campanha da matriz.

Baseline `1.5.80.11835` e eventual edição Steam diferente devem gerar execuções e logs separados. A sonda de False Knight observa uma fase e o flag nativo de derrota. Isso cobre uma luta e ainda exige verificação visual das fases e de outros chefes.

## Norton

A revisão confirmou a combinação de carregamento dinâmico, uso de `Invoke-Expression` e fallback a conteúdo Git. O fluxo foi removido. O cenário de bloqueio dos arquivos foi reproduzido por ausência em fixture de filesystem. Faltaram histórico do Norton, nome da detecção, ID do alerta e hash do arquivo efetivamente identificado para atribuir causa ou classificar a detecção. A homologação registra esses itens e usa o canal do fabricante para eventual reclassificação, com a proteção ativa. [Procedimento oficial do Norton](https://support.norton.com/sp/en/us/home/current/solutions/kb20090410134005EN)

## Medidas e pendências

- A auditoria de base abrange 85 caminhos, incluindo 26 PNGs de evidência histórica. [Auditoria](ATHENA_OMEGA_AUDITORIA.md)
- As referências públicas sustentam comparações de comportamento e apresentação. Os coeficientes exatos do Cuphead original e a equivalência de pivôs, aceleração, hit-stop, áudio e tempos de todas as armas continuam sem medição conjunta. A energia, raio, modo de colisão, cadência e caps da branch são parâmetros do port descritos na matriz de armas. [Referências](ATHENA_OMEGA_REFERENCIAS.md) · [Matriz de armas](WEAPON_FIDELITY_MATRIX.md)
- A concretização dos três EX prioritários preserva a base numérica para as nove armas primárias e os outros seis EX. Equivalência quadro a quadro, temporização externa de P. Turret e comportamento detalhado dos demais EX dependem das capturas comparativas. A edição do Hollowcup consultada documenta uma demo e fornece um referencial qualitativo.
- Testes concluídos no ambiente: 23 Python de verificação/isolamento, 8 Python de evidência balística/Parry, 32 verificações C# por alvo (.NET 8 e .NET 9), 10 verificações PowerShell de implantação e análise de sintaxe de 22 arquivos C#. O teste C# compila as regras compartilhadas. Os fixtures da sonda Unity (incluindo Charge EX) e o build do plugin dependem de Hollow Knight/BepInEx/PlayMaker. O SHA PowerShell no log identifica uma DLL-fake do teste de instalação.
- As trilhas X e Omega usam esquemas diferentes de registros de obstáculo e Parry. Gere os dois logs de uma sessão nova com a DLL Omega de verificação para obter o relatório desta versão. [Matriz de homologação Windows](ATHENA_OMEGA_HOMOLOGACAO_WINDOWS.md)
