# Athena Absolute — matriz de homologação Windows

Todos os cenários abaixo estão pendentes de execução com a Absolute no Windows. Registre commit, jogo/edição, loader, hashes de produção e de verificação, escala, passo físico e frequência de captura. Use o slot 3 de uma sessão nova do Windows Sandbox e instalações locais licenciadas para os assets.

## Aplicação, build e coleta

```powershell
git clone 'C:\Downloads\CupheadHallownest-Athena-Genesis.bundle' CupheadHallownest-Absolute
Set-Location CupheadHallownest-Absolute
git rev-parse HEAD
git switch -c fix/athena-absolute-fidelity
git am 'C:\Downloads\CupheadHallownest-Athena-Absolute.patch'
$GameRoot = 'C:\Jogos\Hollow Knight'
.\scripts\Build.ps1 -GameRoot $GameRoot
.\scripts\Build.ps1 -GameRoot $GameRoot -AthenaVerification
.\tests\Test-AthenaDeployment.ps1
```

O HEAD antes da aplicação deve ser `fc25d05f1bfe24dbe74d347029dbd2580bce944c`. Use no `git am` o nome efetivamente baixado. Compile produção e sonda com os assemblies do mesmo jogo e anote os SHA-256 emitidos. Faça duas sessões separadas, uma para King's Pass e outra para a trilha de progressão. Na segunda, use `-Extended` e execute também Parry normal e Whetstone em inimigo que receba dano. Um `passed` da sonda cobre suas verificações; os casos manuais exigem suas próprias evidências.

```powershell
.\scripts\Run.ps1 -GameRoot $GameRoot -AssetRoot 'C:\ExtracaoLocalCuphead' -PortablePython 'C:\PythonPortatil' -VerificationDll 'C:\Build-Verificacao\CupheadHallownest.dll' -EvidenceDir 'C:\Evidencias\Athena-Absolute-Extended' -Barrier 'Tute Door 1' -Extended -Timeout 7200
```

| ID | Cenário | Aceitação e evidência |
| --- | --- | --- |
| A01 | Build e instalação | Duas DLLs com SHA-256 identificável e build sem referências faltantes. Os 10 casos de implantação passam em cópia descartável, com rollback e interrupção real do subprocesso. |
| A02 | Acerto, erro e cadeia de Parry | Capture subida e descida, alvos elegíveis e acertos consecutivos acima de cinco, inclusive reentrada no mesmo alvo após separação. Erre no vazio e tente de novo antes e depois de pousar. Cheque eventos por ID, frames, som, incremento de carta e ausência de duplicação. |
| A03 | Hit-stop e buffer | Meça as duas durações solicitadas e observadas em `parry-freeze`. Pressione salto, tiro e dash antes e dentro da janela final de 0,134 s; o bitmask de replay deve refletir só as bordas elegíveis, uma vez. Repita com teclado, gamepad, entradas remapeadas e ações em conjunto. |
| A04 | Restauração temporal | Durante o hit-stop, pause e retome, perca foco, pressione F8, troque de cena e provoque morte no perfil descartável. Pelo debugger ou fixture Windows, injete exceção após aquisição do fator. Verifique a liberação do fator, descarte do buffer e continuidade da pausa nativa. |
| A05 | P. Sugar, Whetstone e Heart Ring | Teste sair do chão e terminar dash com alvo depois de 0,20 s. Teste contra inimigo, inimigo protegido, projétil rosa, P. Turret, espinho e cogumelo. Machado consome só um acerto válido em inimigo por salto. Heart Ring cura 1/3/6 e cada acerto gera carta se houver espaço. |
| A06 | Movimento, escala e aquisição | Meça impulso do Parry, salto e dash em 1/55 e outra escala suportada; varie passo físico e capture ápices e posições. Confirme Wall Jump, Double Jump, Crystal Dash e queda cinematográfica. Levante em separado a unidade e a aplicação de `CupheadTime.FixedDelta` na instalação Cuphead antes de testar outra gravidade. |
| A07 | Nove armas normais | Valide cadência e trajetórias, 8→4→0 em Crawlid, máscara/imunidade legítima, pisos, rampas e paredes. Confira split Crackshot, volta de Roundabout, quiques de Lobber, feixes de Converge e arcos de Twist-Up com múltiplos projéteis. |
| A08 | Nove EX | Capture o anel de Spread, os orbes de Chaser, o pulso de Charge em alcance/oclusão, os cinco tiros e Parry de P. Turret, o orçamento de Peashooter e o feixe de Converge. Compare Roundabout, Lobber e Twist-Up com a gravação do original. Anote arte, início de áudio, pivôs e caixas. |
| A09 | Três Supers | Confira duração, pulsos, imunidade legítima, terreno, obstáculos e eventos do chefe. Interrompa cada Super no meio e confira restauração de áudio, arte e estado de controle. |
| A10 | Save, banco, charms e campanha | Compare com Omega e Athena X. Passe a primeira barreira, Dirtmouth, compra NPC, bancos, Dream Nail/Dream Gate, alavancas, vinhas, Quake e False Knight. Complete rota com chefes multifásicos e final. Reabra o slot de teste e valide máscaras nativas mais bônus transitório. |
| A11 | Auditoria da prova | Arquive `Player.log`, `BepInEx.log`, `regression.json` e vídeo por teste. Relacione o mesmo ID de obstáculo à destruição e travessia, e o mesmo ID de Parry a início, acerto, hit-stop e impulso. Confira que os logs da corrida correspondem ao SHA da DLL gerado na A01. |
