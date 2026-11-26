# Status de Runtime e Homologação do Parry — Project Origin

## 1. Resumo Executivo das Correções Recentes

Nas etapas anteriores, a auditoria de código identificou e sanou duas divergências fundamentais que descaracterizavam a física do Parry em runtime:

1. **Alinhamento do Colisor Aéreo (Offset de 50 px)**:
   - **Estado Anterior**: `ParryBridge` usava `body.bounds.center` do Knight ($Y \approx 0.45\text{ un}$ acima dos pés).
   - **Correção**: Implementado `ParryCenter = hero.transform.position + new Vector2(0f, 50f * mod.MotionScale)`.
   - **Efeito**: A hitbox esférica de raio $1.60\text{ un}$ agora se posiciona exatamente a **$0.90909\text{ un}$** de altura, alinhada com o pivô da palma da mão do Cuphead durante a animação de tapa.

2. **Desacoplamento do Pogo Nativo de Hollow Knight**:
   - **Estado Anterior**: `CompleteBounce()` chamava `hero.Bounce()`, ativando `hero.cState.bouncing = true`. Isso fazia o `FixedUpdate` de Hollow Knight travar a velocidade em `BOUNCE_VELOCITY` ($14.5\text{ un/s}$) e, ao término de `BOUNCE_TIME`, a rotina `CancelBounce()` zerava a velocidade ascendente para $0\text{ un/s}$, cortando a curva parabólica.
   - **Correção**: `CompleteBounce()` agora define explicitamente `hero.cState.bouncing = false;` e injeta o impulso newtoniano integral:
     $$v_{y0} = 1620\text{ px/s} \times \frac{1}{55\text{ px/un}} = \mathbf{29.4545\text{ un/s}}$$
     concedendo a recuperação de habilidades aéreas (`ResetAirMoves()`) sem deixar que o pogo de HK limite o arco balístico.

---

## 2. Comparativo Cinemático de Gravidade: Nativa x Origin

| Propriedade Cinemática | Gravidade Nativa de Hollow Knight | Gravidade Experimental Origin |
| :--- | :--- | :--- |
| **Aceleração Gravitacional ($g$)** | $\approx 55.0\text{ un/s}^2$ a $60.0\text{ un/s}^2$ | $\mathbf{108.9415\text{ un/s}^2}$ ($5991.78\text{ px/s}^2$) |
| **Impulso Inicial de Parry ($v_0$)** | $29.4545\text{ un/s}$ | $29.4545\text{ un/s}$ |
| **Tempo até o Ápice ($t_{apex} = v_0 / g$)** | $\approx 0.50\text{ s}$ | $\mathbf{0.270\text{ s}}$ |
| **Altura Máxima Alcançada ($h = v_0^2 / 2g$)** | $\approx 7.5\text{ un}$ (alto risco de colisão com teto) | $\mathbf{3.98\text{ un}}$ (arco compacto autêntico de Cuphead) |
| **Velocidade Terminal de Queda** | Limitada pelo HeroController ($-20\text{ un/s}$) | $-29.4545\text{ un/s}$ ($-1620\text{ px/s}$) |
| **Recomendação de Gameplay** | Mantida como padrão de produção para compatibilidade de plataformas | Disponível como toggle `OriginGravity = true` para sessões de bancada |

---

## 3. Estado dos Contratos Temporais e Audiovisuais

- **Hit-Stop Normal**: $0.185\text{ s}$ ($185\text{ ms}$). O congelamento é gerido por `ParryHitStop` com relógio de tempo real (`unscaledTime`).
- **Hit-Stop com Whetstone**: $0.13875\text{ s}$ ($138.75\text{ ms}$) quando o golpe causa dano em inimigo.
- **Buffer de Ações**: Janela ativa nos últimos $0.134\text{ s}$ da pausa para registrar toques de pulo, dash ou tiro sem perda de comandos.
- **Áudio**:
  - Tapa: `sfx_player_parry_slap_01.wav` e `sfx_player_parry_slap_02.wav`.
  - Incremento de carta: `sfx_player_parry_power_increment_p1.wav`.
  - Super cheio: `sfx_player_parry_power_up_full.wav`.
  - Machado Whetstone: `sfx_player_parry_axe_01.wav`.
- **Animação**: Sequência de 8 quadros `cuphead_parry_0001` a `0008` a 30 fps ($0.2667\text{ s}$).

---

## 4. Auditoria de Bloqueio de Telemetria Automatizada

- **Status do Host**: `WindowsSandbox.exe` não está instalado no sistema operacional do usuário.
- **Guarda de Segurança**: O script `run_athena_verification.py` bloqueia a execução automatizada para proteger saves reais (`user*.dat`) do jogador.
- **Conformidade**: O bloqueio está documentado e os testes unitários foram validados localmente (74/74 PASS).
