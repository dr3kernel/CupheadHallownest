# Dependências locais e pacote de evidência para o AGY

Use os caminhos da máquina Windows licenciada. Os itens abaixo ficam locais. Para análise externa, reúna apenas a versão, hashes, identificadores técnicos, medições e logs descritos na tabela.

| Entrada | Em disco, relativo ao diretório escolhido | Evidência mínima para a comparação |
| --- | --- | --- |
| Toolchain | Windows x64, .NET 9 SDK, Git, PowerShell permitido pela política e Python embutível com `python.exe` para o runner | Saída de `dotnet --info`, versões de PowerShell e do contador de FPS e taxa de física efetivas. |
| Runtime anfitrião | `Hollow Knight.exe`, `Hollow Knight_Data/Managed`, `BepInEx/core`. A lista exata de DLLs está em `src/CupheadHallownest.csproj`. | Versão/edição, SHA-256 de `Assembly-CSharp.dll`, `PlayMaker.dll`, `BepInEx.dll` e `0Harmony.dll`, hashes dos builds e `build.log`. |
| Mídia local | `atlas_player`, `atlas_playerfx`, `atlas_weaponcharms_dlc` e diretório `audio/` com WAV PCM16. A raiz desse conjunto é `AssetRoot`. | Hash de cada atlas, nomes e hashes dos WAV relevantes, lista de sprites efetivamente carregados para Parry normal/machado e poeiras. Informe se resolveu pelo prefixo principal ou alias encontrado. |
| Queda, salto e dash | Instalação Cuphead 1.3.4 + DLC do mapa de referências | CSV de posição e velocidade por passo físico do personagem Cuphead, a partir do salto pressionado/solto e do dash, até pousar. Inclua `fixed_dt_s`, unidade observada de `CupheadTime.FixedDelta`, eixo e escala. Para determinar a unidade, bastam a origem do valor no relógio e dois pares de amostras com passos configurados diferentes. |
| Geometria do Parry | Prefab de Cuphead referente a `LevelPlayerParryEffect` e seus pais | Raio/centro serializados, escala e transformação dos pais, ponto de origem e resolução pixels/unidade. Registre o personagem cujo prefab foi inspecionado e a distância no primeiro quadro que acerta à esquerda e à direita. |
| Montagem audiovisual | Sequências locais identificadas no `ASSET_REFERENCE_MAP.json` | CSV com ação, nome do clip/frame, duração, pivô/offset em pixels, ordem, evento de emissão e tempo relativo. Inclua slap, machado, salto, dash, poeira, impactos, tintura e som de medidor cheio. |
| EX e Giant Ghost | Captura de Cuphead 1.3.4 com as ações separadas | Instante do primeiro hit, cadência, percurso, alcance e dano por alvo. Prioridade para atraso do Lobber EX, trajetórias das oito lâminas de Twist-Up, trajetória do Ghost, curva e recuo do Beam. Para projéteis, inclua ponto de origem, trajetória e bloqueio por terreno. |

Mantenha em um único diretório de evidência o manifesto dos SHA-256, os CSVs do Cuphead e do host, os logs e o quadro de resultados da matriz Windows. Os cenários nativos de Hollow Knight usam perfil descartável no Windows Sandbox. [Procedimento e matriz](ORIGIN_WINDOWS.md)
