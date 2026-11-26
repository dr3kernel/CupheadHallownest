# Athena Omega — auditoria da base

Base `bca8e4361dfe3741adcc3081858ef439df529717`, resolvida também pela tag anotada `v1.5-athena-x-stable`. A homologação dos oito critérios da Athena X, incluindo False Knight, foi informada pelo usuário. Esta auditoria usa a árvore desse commit e as evidências já registradas.

## Achados da base

| Prioridade | Local na base | Causa e efeito | Correção ou verificação |
| --- | --- | --- | --- |
| P0 | `scripts/Build.ps1:13–18`, `tests/Test-AthenaDeployment.ps1:4–5` | A ausência do arquivo aciona a execução em memória de `git show`. Os testes também podem testar os scripts de HEAD em vez dos arquivos editados. | Abortar quando o arquivo exigido faltar ou estiver ilegível. Exercitar os arquivos do checkout. |
| P1 | `src/InteractionBridge.cs:211–220`, `scripts/run_athena_verification.py:162–174` | O retorno de `Breakable.Hit` é registrado como destruição sem mudança de estado. Assinatura do contrato, trânsito posterior e nome correto não comprovam que aquele golpe quebrou o obstáculo. | Observar a mudança de estado do mesmo objeto e exigir sua evidência no verificador. |
| P1 | `src/ModEntry.cs:475–503` | Chaser EX nasce com homing imediato, Charge EX viaja como tiro e Crackshot EX consiste em um único projétil pesado. | Corrigir as geometrias e os estados sustentados pelas referências, com calibração do port identificada. |
| P1 | `src/CharmManager.cs:73–89`, `src/ModEntry.cs:639–656` | Heart e Twin Heart escrevem em `maxHealthBase`, `maxHealth` e `health`. O desligamento não devolve o bônus e o controle é compartilhado entre perfis. Há risco de gravar o bônus transitório ou aplicar seu delta ao perfil seguinte. | Isolar os campos transitórios, preservar evolução de máscaras e provar salvar/recarregar em sandbox Windows. |
| P1 | `src/CupheadBullet.cs:324–337` | A consulta secundária de sobreposição usa o buffer inicial sem detectar saturação. Um alvo pode faltar na resposta. | Aplicar o mesmo crescimento já usado nas outras consultas. |
| P2 | `src/ModEntry.cs:95–108,340–415`, `WEAPON_FIDELITY_MATRIX.md` | O texto do perfil de movimento menciona escalas antigas e configurações genéricas de armas não determinam os valores no caminho ativo. A matriz não identifica parâmetros medidos, adaptados e apenas descritos. | Documentar as unidades, a implementação e os limites de comparação. |
| P2 | `src/BulletPool.cs:73–77,165–170`, `src/CupheadBullet.cs` | Pools persistentes deixam referências a alvo, herói, sprites e slots auxiliares nas instâncias devolvidas. | Limpar no retorno, preservando capacidade e buffers. |
| P2 | `src/VisualBridge.cs`, `src/AthenaProbe.cs` | Testes registram estados e extensões amostradas. Isso deixa de fora quadros pulados, ordens de estados concorrentes e animações de NPCs/chefes. | Separar cobertura da sonda, comandos repro e observação humana. |
| P2 | `ARCHITECTURE_MAP.md`, `AGENTS.md:60–73`, `ATHENA_X_VALIDATION_REPORT.md:73` | Trechos históricos documentam cópia direta ou a execução de Git após bloqueio. | Instruções vigentes usam a publicação transacional e o arquivo local. |
| P3 | `ATHENA_X_VALIDATION_REPORT.md`, `src/CupheadHallownest.csproj:6` | A tag marca uma baseline de homologação. O plugin gera sua versão do projeto, que indica 1.4.1. O SHA longo de `593c943` no relatório histórico diverge do objeto local `593c9434315ae49c427a6573a265ccb68bb8f3d2`. | Identificar build, commit e tag separadamente. Manter o relato histórico e a tag íntegros. |

## Inventário dos 85 caminhos

| Grupo | Quantidade | Cobertura |
| --- | ---: | --- |
| Raiz | 20 | `.gitignore`; AGENTS, arquitetura, handoff e README; três matrizes (armas, animação, áudio); cinco relatórios Athena (III, V balística, V P0, VI, X); changelog, limitações, problemas conhecidos, runtime e regressão; dois CSVs de performance. CSVs e relatórios são registros históricos com condições diferentes das desta branch. |
| `evidence/` | 36 | Os 31 PNGs foram identificados e passaram pela verificação estrutural do Pillow. Os outros cinco caminhos são telemetria, build, log e testes anteriores. Capturas são instantes da execução reportada. |
| `scripts/` | 10 | Build, instalação, rollback, coleta, restauração, runner e quatro arquivos Python. A automação de jogo exige Windows Sandbox; as suítes locais exercitam regras e fixtures. |
| `src/` | 21 | Lógica C# de entrada, movimento, animação, áudio, atlas e escala, Parry, combate, interação, Supers, Charms, HUD, integração Harmony, sonda e o projeto de compilação. |
| `tests/` | 3 | Regras C# em executável de teste e suíte PowerShell de publicação em sandbox de arquivos. |

O inventário refere-se aos caminhos rastreados, sem o histórico Git e sem instalações locais de jogos.
