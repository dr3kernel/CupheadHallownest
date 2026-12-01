# AUDITORIA FASE 1 — CupheadHallownest

Revisão auditada: [ba257d917c72bffbf607f75bb669db8e7f398660](https://github.com/andrehenri0710-code/CupheadHallownest/commit/ba257d917c72bffbf607f75bb669db8e7f398660). Branch: feat/origin-master-finalization. Data: 2026-12-01.

Escopo: leitura estática, preservando o Parry portado ao HeroController. Nenhuma alteração de código, compilação ou execução de Unity nesta fase. Os diffs são propostas não aplicadas; comentários de instrumentação indicam trabalho pendente, não patches compiláveis. Valores do original provêm dos relatórios de engenharia reversa versionados, não de nova inspeção dos binários locais. FATO identifica comportamento observável no código ou documentação; HIPÓTESE identifica consequência ainda não demonstrada. Adaptações deliberadas não são automaticamente bugs. Todos os locais referem-se à revisão auditada, não ao HEAD futuro.

## Fase 0 — Mapeamento

Árvore recursiva não truncada: 196 entradas; src/ contém 35 arquivos C# e um csproj. Diretórios: src/, scripts/, tests/ (Presentation/, WeaponFidelity/), evidence/ (absolute-fidelity/, athena_iv/, athena_v/, grand-finale/). Raiz contém documentação, matrizes e parâmetros JSON. Arquivos centrais: ModEntry, ParryBridge, ParryRules, CupheadParryEngine, ParryPresentationRules, HollowKnightHostAdapter, MotionBridge, NailSuppressionPatch, CupheadInputController, CupheadCombatSystem, CupheadCharmSystem, CupheadAnimationSystem, CupheadEffectsSystem, CupheadAudioSystem, OriginalAtlas, UIManager, SuperMeter, BulletPool, CupheadBullet e CupheadWeaponSystem.

| Dependência | Evidência / versão |
|---|---|
| Plugin | src/CupheadHallownest.csproj:6 — 1.4.1 |
| Framework / linguagem | csproj:3–4 — net472, C# 7.3 |
| Mono / Unity | assemblies locais do HK; histórico: HK 1.5.80.11835, Unity 2020.2.2f1; verificar instalação |
| BepInEx | csproj:42; 5.4.23.2 reportado no Windows; verificar versão efetiva |
| Harmony | csproj:43, 0Harmony.dll; versão HarmonyX não fixada; verificar assembly |
| PlayMaker | csproj:41 |
| Cuphead | PARRY_ORIGINAL_PARAMETERS.json:4–9 — 1.3.4 DLC, Unity 2017.4.9f1 Mono x64 |
| Assemblies | csproj:25–44 — GameRoot/Managed: mscorlib, Assembly-CSharp, firstpass, UnityEngine e módulos Core, Physics2D, InputLegacy, AssetBundle, Audio, Animation, IMGUI, TextRendering, ImageConversion, UnityWebRequest e Audio; PlayMaker; BepInEx/core |

As referências usam GameRoot e Private=false. Não há comprovação de compatibilidade BepInEx 6 ou IL2CPP.

Entrada: ModEntry.Awake (98), PatchAll (192–193), remoção em falha de boot (206) e OnDestroy (507–519). CheckScene (389–410), HeroStart/SceneInit, Respawn e FinishedEnteringScene gerenciam ciclo de vida. FSM: CupheadCombatSystem.cs:85–90,390–412,552,570–578 — damages_enemy, variáveis de dano, Hits, HIT e eventos de receptores. Não se identifica necessidade de substituir toda FSM do Cavaleiro.

| Arquivo em src/ | Alvos Harmony (linhas dos atributos ou resolução) |
|---|---|
| ModEntry.cs | HeroController.Start, SceneInit, EnableRenderer, Respawn, FinishedEnteringScene: 523,536,549,563,573 |
| NailSuppressionPatch.cs | DoAttack, Attack, LookForQueueInput, LookForInput, CanNailCharge, CanNailArt: 10,21,30,108,120,132; CanCast, CanFocus, CanDreamNail, CanDreamGate, CanSuperDash, CanTalk: 145–154 |
| MotionBridge.cs | Move, CanDash, HeroDash, HeroJump, Dash, DoWallJump, CancelJump, Jump, JumpReleased, HeroAudioController.PlaySound: 35,82,105,125,140,176,188,197,242,265 |
| HollowKnightHostAdapter.cs | FixedUpdate, AffectedByGravity, CameraController.LateUpdate, TakeDamage: 151,181,190,256 |
| ParryBridge.cs | TimeController.GenericTimeScale setter, GameManager.FreezeMoment: 646,652 |
| CupheadCharmSystem.cs | SaveGame, CharmUpdate: 258,272 |
| CupheadSuperSystem.cs | TakeDamage, CanTakeDamage: 366,379 |
| ProjectileHitPresentation.cs | HealthManager.TakeDamage, Breakable.Hit, NonFatalHit: 11,103,143 |
| AthenaProbe.cs | EnemyDreamnailReaction.RecieveDreamImpact (verificação): 416 |

Fluxo: LookForQueueInput → CupheadQueueInputPatch → ParryBridge → CupheadParryEngine/ParryRules → Bounce, dano/FSM, recompensa, apresentação.

| Elemento do Parry | Equivalente no mod | Arquivo em src/ |
|---|---|---|
| Segundo salto / janela | FilterJumpEdge, ParryAttempt | ParryBridge.cs, ParryRules.cs |
| Estado e buffer | CupheadParryEngine, ParryHitStop | CupheadParryEngine.cs, ParryRules.cs |
| Alvos e colisor | Tags, OverlapCircle, classificação | ParryBridge.cs, ParryPresentationRules.cs |
| Impulso / reset aéreo | Bounce ou velocidade original, ResetAirMoves | ParryBridge.cs |
| Hit-stop | Relógio com escopo e restauração | HollowKnightHostAdapter.cs |
| Recompensas / cartas | ClaimParryReward, SuperMeter | CupheadCharmSystem.cs, SuperMeter.cs |
| P. Sugar / Whetstone / Heart Ring | Estados e dano de charms | ParryRules.cs, CupheadCharmSystem.cs |
| P. Turret | Torre EX e lançamento | CupheadBullet.cs, BulletPool.cs |
| Pose rosa / faíscas / aura | ParryFrameLatch e pool de efeitos | CupheadAnimationSystem.cs, CupheadEffectsSystem.cs |
| Áudio | Clips locais e variações | CupheadAudioSystem.cs |
| Pogo nativo | Bounce/BounceShroom | ParryBridge.cs |
| Cooldown específico ParrySwitch | Lacuna: sem contrato dedicado identificado | — |
| I-frame específico | Verificar necessidade no original | — |
| Pontuação original | Sem equivalente dedicado; fora do objetivo salvo aprovação | — |

### Referência numérica

| Parâmetro | Original documentado | Mod |
|---|---|---|
| Janela | 0,20 s (12 frames nominais a 60 Hz) | 0,20 s |
| Hit-stop normal / Whetstone | 0,185 / 0,13875 s | mesmos valores |
| Buffer | 0,134 s | 0,134 s |
| Raio / centro visual | 70 px / +50 px sobre pés, segundo prefab | 70 px / +50 px |
| Impulso | 1620 px/s (29,45 un/s a 1/55) | Bounce nativo no Hybrid; valor original no perfil Cuphead fora de pogo de progressão |
| Reset de dash | sim | condicional |
| Whetstone | 16 | 16 |
| Carta normal | 10/50 = 20% | 20/100 × multiplicador |
| Heart Ring | 1º, 3º, 6º contatos elegíveis | mesmos limiares; elegibilidade e reset diferem |
| ParrySwitch cooldown | 0,40 s | verificar |

Fontes: PARRY_ORIGINAL_PARAMETERS.json:11–105; PARRY_PREFAB_REFERENCE.json:24,88,102–105; PARRY_STATE_MACHINE_VERIFIED.md:48–95; src/ParryRules.cs:126–167; src/ParryPresentationRules.cs:12–13,38–39; src/ParryBridge.cs:444–480. A equivalência temporal nominal não comprova a ordem dos callbacks. O JSON antigo atribui 80 px ao Cuphead; o prefab específico distingue 70 px de Cuphead e 80 px de Ms. Chalice.

## Parte A — Fidelidade do Parry

### A01 — Política de recompensa por alvo | Alta | FATO (diferença de política; multiplicadores originais específicos a verificar)
**Local:** [src/ParryPresentationRules.cs:38–39](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryPresentationRules.cs#L38-L39), ParryGeometry.RewardMultiplier; ParryBridge.ApplyParry:375–376,403; CupheadCharmSystem.ClaimParryReward:207–231.
**Esperado vs. atual:** Parry normal documentado concede 1 carta; MarkedProjectile concede 1, Turret normalmente 0,1, Marked e demais tipos 0; o segundo contato da torre tem tratamento próprio. Heart Ring só recebe contatos premiados.
**Causa:** classificação e recompensa condensadas em política única.
**Diff proposto, somente após confirmar quais objetos Marked merecem carta:**
~~~diff
- target == ParryTargetKind.MarkedProjectile ? 1f :
+ target == ParryTargetKind.MarkedProjectile || target == ParryTargetKind.Marked ? 1f :
~~~
**Risco:** farm de cartas/HP; não aplicar indiscriminadamente a switches, pogo ou mortal.
**Validar:** comparar projétil, objeto marcado, torre, Whetstone e Heart Ring, registrando recompensa por identidade. Log proposto: PARRY_REWARD kind=Marked multiplier=1 meterDelta=20.

### A02 — Mutação do alvo antes da elegibilidade final | Alta | FATO
**Local:** [src/ParryBridge.cs:378–387](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryBridge.cs#L378-L387), ParryBridge.ApplyParry.
**Esperado vs. atual:** contato aceito antecede efeitos irreversíveis; LaunchTurret e damageDealt=0 ocorrem antes da última checagem de recuperação/elegibilidade.
**Causa:** ordem de operações; callbacks podem modificar estados.
**Diff proposto:** adicionar pré-checagem antes de LaunchTurret, mantendo a checagem posterior.
~~~diff
+ if (!engine.RecoveryPending || !Eligible()) { CancelHitStop(); return; }
  if (target.Turret != null)
      target.Turret.LaunchTurret(ModEntry.Aim(hero));
~~~
**Risco:** alterar ordem de callbacks legítimos.
**Validar:** contato elegível e cancelado, torre e projétil; verificar se alvo recusado permanece intacto. Log proposto: PARRY_REJECTED reason=Ineligible targetMutated=false.

### A03 — Perda de contatos rápidos entre amostras | Média | HIPÓTESE
**Local:** [src/ParryBridge.cs:506–538](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryBridge.cs#L506-L538), ParryBridge.FindParryTarget.
**Esperado vs. atual:** original documenta eventos de entrada do colisor (PARRY_STATE_MACHINE_VERIFIED.md:51–58); mod amostra OverlapCircle no fluxo de input.
**Causa potencial:** deslocamento entre amostras supera região de contato.
**Diff esquemático, somente se reproduzido:**
~~~diff
  // Consulta OverlapCircle existente
+ // Complementar com teste de trajetória entre amostras da tentativa ativa.
~~~
**Risco:** falsos contatos, aumento de consultas Physics2D. Verificar API e filtro antes de codificar.
**Validar:** projéteis rápidos em taxas diferentes de quadros; comparar sobreposição, deslocamento e contato aceito. Log proposto: PARRY_CONTACT_SAMPLE frame=... distance=... accepted=....

## Parte B — Integração com o Cavaleiro

### B01 — Prioridade sobre Monarch Wings | Alta | HIPÓTESE
**Local:** [src/ParryBridge.cs:229–245](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryBridge.cs#L229-L245), ParryBridge.FilterJumpEdge; Tick:318–323.
**Esperado vs. atual:** Parry e salto duplo devem respeitar intenção válida; candidato encontrado permite abrir tentativa e limpar filas nativas antes de confirmar contato.
**Causa potencial:** candidato pode desaparecer ou recusar dano durante a janela.
**Diff esquemático:**
~~~diff
  BeginPose();
+ // Registrar se a tentativa interceptou salto duplo.
  JumpQueue(hero) = false;
  DoubleQueue(hero) = false;
~~~
Na expiração, restaurar intenção somente se o contrato nativo da fila permitir. Verificar IL; não chamar segundo salto arbitrariamente.
**Risco:** duplicação de salto ou quebra de progressão.
**Validar:** com/sem Wings, parede, alvo imune/recusado, contato válido e miss. Log proposto: PARRY_JUMP_PRIORITY nativeDouble=... result=....

### B02 — Reset de Dash condicional | Média | FATO (adaptação deliberada)
**Local:** [src/ParryBridge.cs:475–476](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryBridge.cs#L475-L476), ParryBridge.CompleteBounce.
**Esperado vs. atual:** original reseta dash aéreo (PARRY_STATE_MACHINE_VERIFIED.md:94–95); mod restaura airDashed anterior quando não é pogo de progressão.
**Causa:** política deliberada contra acesso indevido.
**Diff ilustrativo de fidelidade estrita, NÃO recomendado globalmente:**
~~~diff
  hero.ResetAirMoves();
- if (!progressionPogo) AirDashed(hero) = hadAirDash;
~~~
Se aprovado, restringir a alvos originais legítimos, preservando adaptações.
**Risco:** cadeias aéreas infinitas e bypass de plataformas.
**Validar:** Dash → Parry → Dash por tipo de alvo, com mortal/Whetstone, cogumelos e espinhos. Log proposto: PARRY_AIR_RESET kind=... dashBefore=... dashAfter=....

### B03 — Diagonal superior esquerda não comprovada | Alta | FATO (limitação de recuperação; causa física ainda não confirmada)
**Local:** [src/CupheadInputController.cs:260–297](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/CupheadInputController.cs#L260-L297), CupheadInputController.ReadDirectionalInput; ReadAim:235–257; MuzzleRules.AimAxes; teste AimIntegrityAllEightDirectionsAndAntiGhostingPreset.
**Esperado vs. atual:** setas ↑+← durante Z+X devem resultar em (-0,7071,+0,7071), emissão e trajetória. O algoritmo só recupera um eixo se outra fonte o reportar; testes injetam entradas simuladas e validam vetor, não teclado físico nem projétil real.
**Causa potencial:** ghosting, resolução, recusa de emissão ou ClipMuzzle. Não há evidência de proibição matemática a 135°.
**Diff esquemático de diagnóstico:**
~~~diff
  var arrows = new Vector2((right ? 1 : 0) - (left ? 1 : 0),
      (up ? 1 : 0) - (down ? 1 : 0));
+ // Trace limitado: teclas físicas, InControl, frame e direção resolvida.
~~~
Rastrear CanShoot, muzzle e ORIGIN_PROJECTILE; não inferir tecla ausente.
**Risco:** logs excessivos e falsa direção se recuperação for especulativa.
**Validar:** oito direções com setas, solo/ar, diferentes ordens das teclas, EX, após hit-stop. Logs propostos: AIM_TEST jump=1 shoot=1 up=1 left=1; AIM_RESOLVED x=-0.7071 y=0.7071; ORIGIN_PROJECTILE aimX=-0.707 aimY=0.707. Se hardware omitir tecla em todas as fontes, testar remapeamento comprovado.

## Parte C — Camada técnica

### C01 — Transpiler depende do primeiro acesso ao campo | Alta | FATO
**Local:** [src/NailSuppressionPatch.cs:41–49](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/NailSuppressionPatch.cs#L41-L49), CupheadQueueInputPatch.InsertEdgeFilter.
**Esperado vs. atual:** localizar padrão IL completo; FindIndex localiza primeiro ldfld, depois exige get_WasPressed imediatamente seguinte.
**Causa:** dependência de ordem e forma do IL; alteração nativa ou de terceiros pode causar falha de patch.
**Diff proposto:**
~~~diff
- int edge = code.FindIndex(i => i.opcode == OpCodes.Ldfld && Equals(i.operand, action));
+ int edge = -1;
+ for (int i = 0; i + 1 < code.Count; i++)
+     if (code[i].opcode == OpCodes.Ldfld && Equals(code[i].operand, action) &&
+         code[i + 1].operand is MethodInfo read && read.Name == "get_WasPressed")
+     { edge = i; break; }
~~~
Verificar unicidade, stack, labels e blocos de exceção antes da injeção.
**Risco:** selecionar acesso semanticamente incorreto.
**Validar:** IL real e fixtures com acesso anterior não correspondente, zero/múltiplos padrões e aplicação única. Log proposto: CH_INPUT_PATCH target=LookForQueueInput matches=1.

### C02 — Reflection de membros privados sem preflight uniforme | Alta | FATO
**Local:** [src/ParryBridge.cs:35–49](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryBridge.cs#L35-L49), ParryBridge, inicialização estática.
**Esperado vs. atual:** validar membros obrigatórios antes de ativar; CancelDoubleJump usa CreateDelegate direto, enquanto CancelBounce admite fallback. FieldRef também depende de membros privados.
**Causa:** ausência de resolução homogênea dos contratos privados.
**Diff proposto (usar nome qualificado ou importar System.Reflection):**
~~~diff
- (Action<HeroController>)Delegate.CreateDelegate(typeof(Action<HeroController>),
-     AccessTools.Method(typeof(HeroController), "CancelDoubleJump", Type.EmptyTypes));
+ AccessTools.Method(typeof(HeroController), "CancelDoubleJump", Type.EmptyTypes)
+     is System.Reflection.MethodInfo method
+     ? (Action<HeroController>)Delegate.CreateDelegate(typeof(Action<HeroController>), method)
+     : null;
~~~
Preflight obrigatório deve impedir ativação do subsistema quando membro necessário faltar; null sozinho não é correção completa.
**Risco:** estados nativos simultâneos se cancelar salto for omitido.
**Validar:** conferir assinatura, tipos e hashes locais; simular ausência de membro e confirmar fallback seguro. Log proposto: PARRY_CONTRACT member=CancelDoubleJump status=OK/UNSUPPORTED.

### C03 — Exceção de renderização silenciada | Média | FATO
**Local:** [src/ModEntry.cs:552–559](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ModEntry.cs#L552-L559), HeroEnableRendererPatch.Postfix.
**Esperado vs. atual:** diagnóstico de falhas ao ocultar renderer nativo; catch vazio.
**Causa:** supressão indiscriminada de exceções.
**Diff proposto:**
~~~diff
- catch { }
+ catch (Exception error) { ModEntry.Instance?.Log("CH_RENDERER_PATCH_FAILED " + error); }
~~~
Limitar frequência.
**Risco:** spam de logs.
**Validar:** morte, respawn, banco, retorno ao menu, portão superior; confirmar ausência de duplicação/sumiço e log em falha induzida.

## Parte D — Game feel e balanceamento

### D01 — Visibilidade global desativada pelo modo irrestrito | Alta | FATO
**Local:** [src/CupheadCombatSystem.cs:142–149](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/CupheadCombatSystem.cs#L142-L149), CupheadCombatSystem.HasLineOfSight; ParryBridge.FindParryTarget:544,565,594; BulletPool.FindParryTurret:78–90.
**Esperado vs. atual:** tiros podem atravessar terreno sem alterar contatos de Parry/Whetstone; UnrestrictedCombat torna consulta comum sempre verdadeira.
**Causa:** opção específica de projéteis aplicada a utilitário compartilhado.
**Diff proposto:**
~~~diff
- internal static bool HasLineOfSight(Vector2 start, Vector2 point)
+ internal static bool HasLineOfSight(Vector2 start, Vector2 point, bool projectile = false)
  {
-     if (UnrestrictedCombat) return true;
+     if (projectile && UnrestrictedCombat) return true;
~~~
Propagar política nas sobrecargas e chamadores de projéteis; revisar também filtro de receptor compartilhado. Não alterar demais mecânicas inadvertidamente.
**Risco:** bloquear armas irrestritas se algum chamador não for atualizado.
**Validar:** modo on/off, tiros através da parede, Parry/Whetstone/torre bloqueados pelo mesmo obstáculo; deduplicação e progressão. Log proposto: CH_LOS context=parry blocked=true.

### D02 — Impulso original versus Bounce nativo | Média | FATO (adaptação aprovada)
**Local:** [src/ParryBridge.cs:457–474](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ParryBridge.cs#L457-L474), ParryBridge.CompleteBounce.
**Esperado vs. atual:** original 1620 px/s = 29,45 un/s; perfil padrão chama hero.Bounce(), sem valor efetivo conhecido nesta auditoria.
**Causa:** adaptação para plataformas nativas.
**Diff de medição, sem mudança de física:**
~~~diff
  hero.Bounce();
+ // Amostrar velocidade, ápice e aterrissagem nos passos físicos seguintes.
~~~
Aproveitar AthenaProbe existente; preservar Natural Hybrid +4% de salto normal.
**Risco:** reintroduzir regressões de acessibilidade ao trocar impulso; instrumentação limitada tem baixo risco.
**Validar:** trajetória real, plataformas anteriormente acessíveis, Parry consecutivo e pogo. Log existente ORIGIN_PARRY phase=bounce e telemetria pós-passo.

### D03 — Câmera pode continuar atrasada | Média | HIPÓTESE
**Local:** [src/HollowKnightHostAdapter.cs:190–255](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/HollowKnightHostAdapter.cs#L190-L255), CameraFollowPatch.Prefix/Finalizer.
**Esperado vs. atual:** personagem visível durante queda e Parry, respeitando lock/cinemática; patch ajusta velocidade e amortecimento temporários, não corrige diretamente atualização do CameraTarget.
**Causa potencial:** alvo desatualizado, não apenas velocidade máxima.
**Diff esquemático:**
~~~diff
+ // Medir posição do herói, alvo, câmera e viewport por frame diagnóstico.
~~~
Não alterar CameraTarget até identificar contrato nativo e reproduzir a falha.
**Risco:** jitter, exposição fora do mapa, quebra de cinemática.
**Validar:** King's Pass, poços, quedas longas, cadeias de Parry, arena bloqueada. Log proposto: CH_CAMERA frame=... viewportY=... mode=....

## Parte E — Assets, animação e áudio

### E01 — Falhas silenciosas de atlas opcionais | Média | FATO
**Local:** [src/OriginalAtlas.cs:38–44](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/OriginalAtlas.cs#L38-L44), OriginalAtlas, construtor.
**Esperado vs. atual:** distinguir asset opcional ausente/inválido; catch vazio para atlas_playerfx e atlas_equip_icons.
**Causa:** diagnóstico descartado.
**Diff proposto (replicar para equip_icons):**
~~~diff
  try { Load(root, "atlas_playerfx"); }
- catch { }
+ catch (Exception error) { UnityEngine.Debug.LogWarning("CH_ATLAS_PLAYERFX_FAILED " + error.Message); }
~~~
Load também retorna quando arquivo não existe (64–67); registrar ausência de forma separada se relevante.
**Risco:** baixo; manter fallback opcional.
**Validar:** atlas válido, ausente e inválido em cópia de teste, sem tocar originais; verificar efeito e log.

### E02 — Retorno de reprodução de áudio descartado | Baixa | FATO
**Local:** [src/CupheadAudioSystem.cs:452–485](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/CupheadAudioSystem.cs#L452-L485), CupheadAudioSystem.PlayVariation/TryPlayVariation.
**Esperado vs. atual:** identificar falha de evento individual; wrapper descarta bool, que também pode representar pausa ou sistema indisponível. Há diagnóstico de clips ausentes (414–421).
**Causa:** resultado de áudio não é observado pelo chamador.
**Diff esquemático:**
~~~diff
- TryPlayVariation(groupPrefix, volumeMultiplier);
+ if (!TryPlayVariation(groupPrefix, volumeMultiplier))
+ { /* Diagnóstico limitado, distinguindo ausência de clip de pausa. */ }
~~~
**Risco:** falsos alertas em pausa/menu.
**Validar:** slap, axe, Heart Ring, carta cheia, torre; confirmar clip efetivo em verificação e motivo de falha. Log proposto: CH_AUDIO_EVENT cue=... status=....

Preservar validação de pivô/PPU e fallback rosa (AnimationBank.AddParry:255–282), congelamento e restauração de sprite (CupheadAnimationSystem:166–195), ancoragem ao colisor e sorting nativo. Sem evidência para reconstrução desses sistemas.

## Parte F — Compatibilidade e estabilidade

### F01 — Momento de serialização de bônus de HP | Alta | HIPÓTESE
**Local:** [src/CupheadCharmSystem.cs:258–269](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/CupheadCharmSystem.cs#L258-L269), NativeSaveHealthPatch.Prefix/Finalizer; HealthScope:164–200.
**Esperado vs. atual:** save exclui bônus temporário; escopo suspende bônus antes de SaveGame e restaura ao retorno. Assinatura Action<bool> não comprova quando snapshot é serializado.
**Causa potencial:** serialização posterior à restauração.
**Diff de diagnóstico:**
~~~diff
  __state.Restore(recomputed: false);
+ // Registrar término do escopo, comparar com snapshot efetivamente persistido.
~~~
Não mover restauração para callback sem verificar assembly.
**Risco:** corrupção de HP persistido se escopo for alterado incorretamente.
**Validar:** save descartável com Heart/Twin Heart/Heart Ring, banco, recarga, comparação de campos. Log proposto: CH_SAVE_HEALTH base=... saved=... restored=....

### F02 — HUD nativo oculto sem substituto desenhado | Média | FATO
**Local:** [src/UIManager.cs:426–436](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/UIManager.cs#L426-L436), UIManager.Paint; lógica de atualização:126–155.
**Esperado vs. atual:** só suprimir HUD nativo quando substituto disponível; ramo !CanDraw pode chamar RefreshNativeHud(true) e retornar sem desenhar.
**Causa:** CanOwnHud e CanDraw não formam decisão única de ownership.
**Diff proposto:**
~~~diff
  if (!CanDraw(hero))
  {
-     if (!CanOwnHud() || !mod.SuppressNativeHUD.Value) RestoreNativeHud();
-     else if (hero != null && ModEntry.Applies(hero) && TryGetCameras() != null) RefreshNativeHud(true);
+     RestoreNativeHud();
      return;
  }
~~~
Unificar decisão no fluxo de atualização; respeitar ocultações nativas intencionais.
**Risco:** HUD nativo piscar durante transição se houver disputa entre métodos.
**Validar:** novo jogo, menu, carregamento, banco, morte, respawn, pausa e transição; PNG real e log proposto CH_HUD_OWNER custom/native reason=....

### F03 — Heart Ring reinicia por sala | Média | FATO (política de ciclo de vida a aprovar)
**Local:** [src/ModEntry.cs:405–407](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/src/ModEntry.cs#L405-L407), ModEntry.CheckScene; src/CupheadCharmSystem.cs:69–73, CupheadCharmSystem.ResetScene.
**Esperado vs. atual:** reset por tentativa/campanha deve ter fronteira definida; cada mudança de cena redefine contador Heart Ring e Whetstone.
**Causa:** divisão de salas do HK usada como equivalente de fase de Cuphead.
**Diff proposto, somente após definir fronteiras de campanha:**
~~~diff
  internal void ResetScene()
  {
-     heartRing.Reset();
      whetstone.Reset();
  }
+ internal void ResetRun() { heartRing.Reset(); whetstone.Reset(); }
~~~
Ligar ResetRun a eventos reais verificados de morte/reinício/perfil, sem presumir APIs.
**Risco:** bônus indevido após morte ou troca de perfil; farm ou perda de cura.
**Validar:** três contatos válidos, troca/retorno de sala, morte, banco e perfil distinto. Log proposto: CH_HEART_RING count=... resetReason=....

## Parte G — Repositório, build e documentação

### G01 — Instruções de compilação contraditórias | Média | FATO
**Local:** [REBUILD_INSTRUCTIONS.md:20–27](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/REBUILD_INSTRUCTIONS.md#L20-L27); src/CupheadHallownest.csproj:3–4; scripts/Build.ps1:5–6,19–29,45.
**Esperado vs. atual:** documentação reproduz comando atual; informa netstandard2.0 em vez de net472 e omite GameRoot obrigatório. Há caminhos pessoais em exemplos.
**Causa:** documentação histórica não sincronizada.
**Diff proposto:**
~~~diff
- Compilação contra netstandard2.0.
+ Compilação contra net472, C# 7.3 e assemblies locais.
- powershell -ExecutionPolicy Bypass -File "scripts/Build.ps1"
+ ./scripts/Build.ps1 -GameRoot "<instalacao-de-teste>"
~~~
**Risco:** apenas instruções incorretas se não verificar localização do binário.
**Validar:** workspace limpo, dependências locais, build Release, hash e testes; documentar saída real.

### G02 — Raio original contraditório | Baixa | FATO
**Local:** [PARRY_ORIGINAL_PARAMETERS.json:55–62](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/PARRY_ORIGINAL_PARAMETERS.json#L55-L62); PARRY_PREFAB_REFERENCE.json:24,80–88.
**Esperado vs. atual:** referência de Cuphead normal 70 px segundo prefab; JSON antigo indica 80 px, valor do override de Ms. Chalice.
**Causa:** confusão entre prefab padrão e override.
**Diff proposto após revalidação de proveniência:**
~~~diff
- "cuphead_radius_pixels": 80.0,
+ "cuphead_radius_pixels": 70.0,
~~~
**Risco:** verificar consumidores do JSON; não alterar escala do mod por consequência documental.
**Validar:** leitura do prefab original e identificação do override, com hash e referência do recurso.

### G03 — Distribuição e licença | Média | FATO
**Local:** árvore Git da revisão auditada, evidence/*.png e subpastas; ausência de LICENSE na raiz; [.gitignore:1–20](https://github.com/andrehenri0710-code/CupheadHallownest/blob/ba257d9/.gitignore#L1-L20).
**Esperado vs. atual:** separar código autoral e recursos proprietários. Capturas PNG de gameplay estão versionadas e podem conter propriedade intelectual de terceiros; não há LICENSE identificado. Nenhum DLL, EXE ou asset binário original identificado na árvore atual pelas extensões inspecionadas. Não se verificou todo o histórico, nem se conclui que capturas por si só constituam infração.
**Causa:** regras de distribuição e licenciamento incompletas.
**Diff proposto (ajustar exceções para recursos autorais):**
~~~diff
+ *.wav
+ *.ogg
+ *.bank
+ *.nsp
+ *.iso
~~~
Licença autoral somente por decisão do titular; separar evidências privadas de materiais autorizados. .gitignore não remove arquivos já rastreados.
**Risco:** excluir recursos próprios necessários ou interpretar incorretamente direitos de terceiros.
**Validar:** git ls-files, auditoria de histórico/objetos quando autorizada, inventário e aprovação de licença. Não publicar binários originais.

## Fechamento — Fase 1

| Parte | Crítica | Alta | Média | Baixa | Total |
|---|---:|---:|---:|---:|---:|
| A | 0 | 2 | 1 | 0 | 3 |
| B | 0 | 2 | 1 | 0 | 3 |
| C | 0 | 2 | 1 | 0 | 3 |
| D | 0 | 1 | 2 | 0 | 3 |
| E | 0 | 0 | 1 | 1 | 2 |
| F | 0 | 1 | 2 | 0 | 3 |
| G | 0 | 0 | 2 | 1 | 3 |
| **Total** | **0** | **8** | **10** | **2** | **20** |

16 fatos e 4 hipóteses. O total acima corrige a inconsistência de contagem no resumo anterior do chat. Não há divergência crítica comprovada; severidade não equivale a falha observada.

### Dependências e ordem de correção

1. C (C01–C03): preflight/diagnóstico dos contratos e patches.
2. B (B01–B03): diagnosticar primeiro B03, proteger input nativo; B02 só após aprovação explícita de política.
3. A (A01–A03): A02 primeiro; validar elegibilidade, multiplicadores e detecção; não aplicar A01/A03 sem evidência.
4. D (D01–D03): separar política de colisão (D01), medir câmera e física sem recalibrar especulativamente.
5. F (F01–F03): proteger save, HUD e ciclo de vida de charms.
6. E (E01–E02): diagnósticos de apresentação.
7. G (G01–G03): documentação/build/distribuição.

Fase 2 somente após aprovação, um commit por parte, build e testes a cada etapa, rollback se regressão. Prioridades práticas B03, D01, A02; preservar mortal 8, Whetstone 16, Bounce nativo, Natural Hybrid +4%, janela 200 ms, hit-stop 185/138,75 ms, buffer 134 ms, armas/Super Arts homologadas, pools, saves e transições. Não introduzir funcionalidades ou multiplayer.

### Verificar em runtime

- Teclado físico e oito disparos reais; diferenciar ghosting de lógica/emissão/colisão.
- Timing de janela, hit-stop, buffer e recuperação; contatos rápidos e consecutivos.
- Monarch Wings, wall jump, Dash, pogo, magia, Cyclone, Dream Nail, Super Dash, dano, hazards e transição.
- P. Sugar, Whetstone, Heart Ring, P. Turret, recompensas e cooldown de switch; i-frames, knockback e screen shake originais a verificar.
- Acessibilidade vertical, câmera e viewport em quedas, boss fights e Godhome.
- HUD no novo jogo, banco, morte, respawn, menu e saves; serialização de HP temporário.
- Frame time, CPU, GC, RAM, consultas Physics2D e ocupação de pools antes de otimizar.
- Versões/hashes/assinaturas dos assemblies; Steam/GOG e interação com outros mods.
- Capturas PNG reais e CSV correlacionados, em perfil descartável. Logs propostos neste documento não existem necessariamente na build atual.

### Limitações e autorização

Inventário da árvore atual e 35 fontes C#, inspeção direcionada dos métodos críticos, patches, testes e relatórios. Não é revisão formal exaustiva linha a linha, não comprova ausência de outros defeitos. Não houve nova descompilação dos assemblies proprietários, build, benchmark ou execução de gameplay. Relatório de auditoria é o único arquivo que esta entrega autoriza gravar. Aguardar aprovação da Fase 2.
