# Athena Omega — matriz única de homologação Windows

**Estado inicial de todos os cenários Windows: pendente.** Registre o commit da branch, o SHA-256 da DLL, a versão de Hollow Knight/Cuphead, o loader e as condições do teste em cada execução. Use o slot 3 de um Windows Sandbox novo para gameplay e uma cópia descartável para exercícios de implantação.

## Preparação

Partindo de uma cópia com a tag da Athena X e o patch baixado:

```powershell
git rev-parse 'v1.5-athena-x-stable^{commit}'
git switch -c fix/athena-omega-fidelity v1.5-athena-x-stable
git am 'C:\Downloads\CupheadHallownest-Athena-Omega.patch'
$GameRoot = 'C:\Jogos\Hollow Knight'
.\scripts\Build.ps1 -GameRoot $GameRoot
.\scripts\Build.ps1 -GameRoot $GameRoot -AthenaVerification
```

O primeiro comando deve devolver `bca8e4361dfe3741adcc3081858ef439df529717`. Anote os dois hashes impressos pelo build e o caminho da DLL de verificação. Informe uma pasta nova para a evidência de cada sessão.

```powershell
.\tests\Test-AthenaDeployment.ps1
.\scripts\Run.ps1 -GameRoot $GameRoot -AssetRoot 'C:\ExtracaoLocalCuphead' -PortablePython 'C:\PythonPortatil' -VerificationDll 'C:\CaminhoDoBuild\CupheadHallownest.dll' -EvidenceDir 'C:\Evidencias\Omega-KingsPass' -Barrier 'Tute Door 1'
```

Use `-Extended` em outra pasta para coletar a jornada de progressão. Ajuste `-Timeout` à duração planejada. A trilha automatizada requer `Player.log`, `BepInEx.log` e `regression.json` com o mesmo ID de execução. Capture vídeo e logs como evidência complementar para as linhas manuais. O verificador aceita `-Barrier 'Tute Door 1'` com o nome nativo da Athena X. Registre qualquer alteração de nome junto à versão de jogo.

| ID | Cenário | Ação e aceitação | Evidência |
| --- | --- | --- | --- |
| W01 | Build e publicação | Produção e verificação geram SHA-256 e DLLs distintas. Execute os 10 testes PowerShell. Em cópia descartável, confirme que o hash de destino corresponde à DLL de produção instalada. | Logs + SHA-256. |
| W02 | Norton e isolamento de saves | Com a proteção ativa, simule helper indisponível em cópia e confirme bloqueio antes de publicar. Com Windows Sandbox indisponível, o runner bloqueia. Em sessão disponível, confirme conta descartável, slot 3, jogo/assets mapeados somente para leitura e pasta de evidência externa à persistência. Se houver alerta, anote produto/versão, detecção, ID, arquivo, SHA-256 e horário. | Log PowerShell, `.wsb`, caminho declarado da sessão e alerta local, se houver. |
| W03 | Base X e primeira barreira | Use Peashooter no mesmo obstáculo de King's Pass. Associe a mudança de estado e a prova de travessia ao mesmo ID e depois chegue a Dirtmouth com Cuphead visível. Repita após encostar sem disparar e confirme ausência de evento de destruição. | JSON da sonda + vídeo. |
| W04 | Peashooter, colisões e imunidades | Acerte o mesmo Crawlid vulnerável com dois projéteis distintos. Verifique 8→4→0 na configuração de início, ramo rasante, alvo novo atrás de parede sem dano e defesa/fase imune intacta. | IDs/HP em `projectile-hit`, telemetria de cadência e vídeo. |
| W05 | Nove armas normais | Dispare as nove, em pé, agachado, no ar, em diagonal e contra rampa/teto. Confirme cones/feixes, alcance, troca de arte do Crackshot, retorno do Roundabout, quiques do Lobber e arcos do Twist-Up. Repita com outros passos físicos em fixture instrumentado, se disponível. | Spawns, segundo estágio, tempo entre disparos, frames e contatos. |
| W06 | Nove EX | Com uma a quatro cartas, dispare cada EX. Chaos Orbit acompanha o herói e a próxima ativação lança o restante. Radial Barrage acerta dos dois lados ao alcance, sem duplicar e sem atravessar parede. P. Turret para, dispara com linha de visão e pode ser lançada por Parry. Teste gasto sob saturação e os outros seis EX da matriz. | Vídeo por arma, medidor e logs. A fixture Unity verifica pulso, alcance e terreno de Charge EX. |
| W07 | Três Super Arts | Teste Beam, Invincibility e Giant Ghost. Verifique pulsos, parede, obstáculos e imunidades; interrompa cada uma por morte, transição, F8 e saída e confira recuperação de animação, áudio e estado nativo. | Eventos `super`, logs e vídeo. |
| W08 | Movimento, pivôs e som | Grave corrida, salto, aterrissagem cinematográfica, dash aéreo, Crystal Dash, esquiva e dano. Compare a entrada em quadros equivalentes, altura de spawn, extensão completa dos efeitos, clips de tiro/salto/dash/impacto/morte e ausência de sobreposição indevida. | Capturas de versões identificadas e registro de tempos. |
| W09 | Parry e Charms | Exercite segundo toque na subida e na descida, alvo elegível/imune/encoberto, tentativa no vazio, Sugar, Whetstone, Heart Ring e P. Turret. Confirme tapa, som, impulso e uma carta por acerto com espaço no medidor. Repita com Double Jump e Wall Jump disponíveis, inclusive sem alvo. | Mesmo ID para início/acerto/impulso, vídeo da troca de estados e medidor. |
| W10 | Bancos, NPCs e persistência | Sente e salve, converse, compre itens, equipe Heart/Twin Heart, alterne Charm nativo, adquira máscara permanente, feche/reabra e teste F8. Repita em outro perfil descartável de sessão nova. O bônus acompanha o perfil e só existe enquanto equipado e ativo. | Sequência de tela, limites de vida antes/depois e hash dos saves descartáveis, sem exportá-los. |
| W11 | Habilidades e mecanismos | Use Dream Nail/Dream Gate, Wall Jump, Double Jump, Crystal Dash, Quake, alavancas, vinhas, georochas e bancos; percorra as rotas necessárias da campanha com Cuphead visível. Repita após desbloqueios com o modificador do gamepad solto e pressionado conforme o gesto. | Aceite nativo por habilidade, vídeo/marcadores de abertura e cena alcançada. |
| W12 | Chefes e fechamento da campanha | Repita False Knight e fases, verifique o drop/flag e avanço. Complete a rota até um final com chefes multifásicos, incluindo a batalha final e seus sinais de invulnerabilidade/retomada. | Fases correlacionadas ao chefe, eventos de dano e registro de final. |
| W13 | Desempenho e recursos | Dispare continuamente com múltiplos projéteis e efeitos, troque cenas e recarregue o perfil. Observe picos, saturação e retornos dos pools, alocações na física, memória de clipes e logs de erro. Refaça com as mesmas condições na Athena X. | Perfil de frame/memória, hashes dos builds e logs. |

## Leitura do resultado

Um resultado `passed` do runner cobre os critérios que ele verifica e as fixtures executadas na sessão. Registre cada linha manual como aprovada, reprovada ou pendente por execução. Preserve a execução original de Athena X como controle e associe o resultado Omega aos hashes Omega.
