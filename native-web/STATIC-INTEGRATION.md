# Integração estática WebGL

Base `c256fab`, branch `feat/native-web-static-port`. O gerador prepara a integração para o `Assembly-CSharp` do projeto WebGL de Hollow Knight. O runtime compartilhado conserva as rotinas de armas e EX, movimento e Dash, Parry, animação, HUD, Charms e Super Arts. O bootstrap usa o ciclo de vida da Unity e o navegador usa as entradas direcionais da Unity e do InControl. O equipamento é persistido por perfil em `PlayerPrefs`. A suspensão da vida adicional dos Charms acompanha o salvamento nativo e restaura o estado num bloco `finally`.

## Aplicação pelo AGY

Use Python 3.9+ e .NET SDK 9. A origem é um snapshot legível do projeto exportado com os ajustes de portabilidade aplicáveis. O destino de `apply` é uma cópia de trabalho separada. Gere e examine a sobreposição em um diretório local novo antes de aplicar.

```powershell
python native-web/integrate.py stage "<snapshot-do-export>" native-web/obj/static-stage --unity "<raiz-da-Unity-2020.2.2f1>"
dotnet run --project native-web/StaticIntegration -- test
python native-web/integrate.py apply "<snapshot-do-export>" "<copia-de-trabalho-do-AGY>"
```

`stage` lê os contratos por assinatura e grava os arquivos sob a árvore `Assets` da sobreposição. O manifesto registra SHA-256 de entrada e saída de cada arquivo. A opção `--unity` usa apenas o compilador C# independente da Unity com a resposta de compilação existente e referências do export. Ela exige o temporário de `Assembly-CSharp` e escreve o DLL, o log e o relatório de diagnóstico no diretório de staging. `apply` verifica todos os hashes antes de escrever, aceita reaplicação idêntica e aborta se a cópia tiver mudanças conflitantes. Para ajustar à fonte atual do AGY, gere a partir de um snapshot dessa fonte. O processo preserva os arquivos `.meta` do host. O rollback é a restauração dos 12 arquivos de origem no destino e a remoção local de `Assets/Scripts/Assembly-CSharp/CupheadStatic` com seu `.meta`, se a Unity já o criou.

O gerador integra os callbacks nativos de ciclo de vida, câmera, movimento, física, áudio, dano, tempo e salvamento. Ele substitui as duas leituras de borda de salto e Dash em `LookForQueueInput` e envolve os trechos visuais de impacto com a checagem de escopo do projétil. As variáveis do FSM `damages_enemy`, a atribuição de `HitInstance.Source` ao herói e o `IHitResponder` permanecem nas rotinas de combate compartilhadas.

## Mídia local

No projeto de trabalho, disponibilize a mídia local autorizada em `Assets/Resources/CupheadHallownest`. Cada atlas abaixo pode ser um `SpriteAtlas` importado pela Unity ou uma pasta com sprites importados. Preserve nome, pivô, dimensões e PPU dos sprites. As duas trilhas de Super I têm nomes de frames iguais e PPUs diferentes. Mantenha ambas como objetos Sprite distintos, em pastas ou atlas distintos sob o mesmo caminho de recurso se necessário.

| Caminho sob `Resources/CupheadHallownest` | Conteúdo |
| --- | --- |
| `atlas_player` | Sprites e sequências do personagem e arsenal base. A ausência desse recurso interrompe a ativação de Cuphead. |
| `atlas_weaponcharms_dlc` | Sprites do arsenal e Charms DLC. |
| `atlas_playerfx` | Efeitos e trilhas de animação adicionais. |
| `atlas_equip_icons` | Ícones originais do equipamento, quando disponíveis. |
| `audio` | WAV importados como `AudioClip`, com os nomes originais. |
| `hud` | PNG importados como `Texture2D`, com os nomes usados em `UIManager.LoadOriginalHUDTextures`. |

Os bundles Windows do runtime anterior servem como referência local de mídia. A compilação WebGL deve importar os sprites, áudios e texturas correspondentes como recursos do projeto. Mantenha a mídia, as sobreposições geradas e o player WebGL em armazenamento local apropriado.

Para testar uma configuração diferente, inclua um `Settings.json` local no mesmo diretório de recursos. Os valores são strings e as chaves correspondem a `seção.nome` nos vínculos de configuração de `ModEntry` e `CupheadCharmSystem`.

```json
{
  "settings": [
    { "key": "Controls.ShootAltKey", "value": "J" },
    { "key": "Controls.EnableNumPadUpLeft", "value": "true" },
    { "key": "UI.HudStyle", "value": "Classic" }
  ]
}
```

## Verificação

- O compilador C# da Unity 2020.2.2f1 aceitou o export com a sobreposição, incluindo 12 arquivos do host e 35 arquivos do runtime, com as definições WebGL do export e sem as definições `UNITY_EDITOR`. A inspeção de metadados confirmou o bootstrap, a ausência de referências ao BepInEx e à Harmony no assembly e a ausência de P/Invoke nos 145 tipos do runtime estático.
- Os cinco testes de equivalência compilam hosts de teste antes e depois da geração. Comparam o comportamento nativo fora do modo Cuphead, testam restauração de vida com exceção em callback, sobrecargas de hit-stop, escopo de efeitos de projétil e rejeição de uma assinatura incompatível.
- As suítes existentes passaram, com 5.104 asserções Athena, 148 casos de fidelidade de armas e oito verificações de apresentação. A matriz `FIDELITY_TEST_MATRIX.md` continua sendo a referência de aceitação no jogo.
- Numa cópia de teste, a aplicação escreveu 47 arquivos e a reaplicação escreveu zero. Um conflito no último arquivo do host foi detectado antes de alterar os demais.
- SHA-256 da amostra local de compilação, `15CA0D5D71058E3FDBB156C7A09F71C4CA25BBDEAC812E96651DDA4C0BCB2490`. SHA-256 do manifesto, `8770725C9C9D5F580351FC21C7577297FFDEA950A4B12C75EDCA294DB043703B`.
- A inspeção do host usou o fonte exportado em modo somente leitura. A sessão tinha a skill reverse-engineer-anything e nenhum servidor REA conectado ou executável `rea` disponível.

O AGY ainda precisa executar IL2CPP e verificar no navegador o carregamento de mídia, controles de teclado e gamepad, os nove pares de arma/EX, as três Super Arts, o HUD, o hit-stop e as transições de cena e perfil. Na verificação de persistência, use perfis descartáveis do navegador.
