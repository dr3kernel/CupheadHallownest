# PROJECT ORIGIN — MATRIZ DE REGRESSÃO E HOMOLOGAÇÃO DO PARRY

## 1. Escopo de Validação e Preservação

Esta matriz define todos os testes automatizados, verificações estruturais e salvaguardas contratuais necessárias para garantir que a implementação da fidelidade definitiva do Parry (Fase 5B) não introduza regressões no combate da Fase 4D ou nas mecânicas originais de Hollow Knight.

---

## 2. Casos de Teste Estruturais e Regras de Negócio

| ID | Subsistema | Caso de Teste | Condição de Sucesso | Status Atual |
| :---: | :--- | :--- | :--- | :---: |
| **TC-01** | **Cinemática** | Retenção do Impulso Vertical de $1620\text{ px/s}$ | `BounceVelocity(scale)` aplica $+29.4545\text{ un/s}$ e não é sobrescrito por `HeroController.Bounce()` ($15.5\text{ un/s}$). | **APROVADO** (Preservado) |
| **TC-02** | **Hit-Stop** | Duração do Congelamento Normal | `ParryHitStop` finaliza exatamente em $185\text{ ms}$ ($0.185\text{s}$) de tempo real não escalado. | **APROVADO** (Unitário) |
| **TC-03** | **Hit-Stop** | Duração do Congelamento Whetstone | `ParryHitStop` finaliza exatamente em $138.75\text{ ms}$ ($0.185 \times 0.75$). | **APROVADO** (Unitário) |
| **TC-04** | **Input Buffer** | Janela de Buffer de $134\text{ ms}$ | `inputs |= pressed` só captura comandos quando `ends - now <= 0.134s`. Comandos antes disso são descartados. | **APROVADO** (Unitário) |
| **TC-05** | **Geometria** | Raio do Colisor Cuphead Normal | Colisor configurado com raio exato de $70\text{ px}$ ($0.8176\text{ unidades}$). | **ESPECIFICADO** (Pendente 5B) |
| **TC-06** | **Apresentação** | Troca de Sprites Desenhados à Mão | Frame rosa autêntico `cuphead_parry_pink_000X` substitui o frame normal sem aplicação de color tint. | **ESPECIFICADO** (Pendente 5B) |
| **TC-07** | **Apresentação** | Resolução dos Pés e Muzzle Points | Posição Y ancorada em `groundY` físico com offset de $+50\text{ px}$. Muzzle de disparos permanece no dedo. | **APROVADO** (Preservado) |
| **TC-08** | **Charms** | P. Sugar Salto Automático | P. Sugar arma no 1º frame aéreo e consome apenas 1 ativação por saída do solo. | **APROVADO** (Unitário) |
| **TC-09** | **Charms** | Whetstone Dano Único por Salto | Whetstone causa dano físico ($16\text{ base} \times \text{NailMult}$) a 1 único inimigo por sequência aérea. | **APROVADO** (Unitário) |
| **TC-10** | **Charms** | Heart Ring Concessão de Cura e Super | Cura concedida nos parries 1, 3 e 6. Durante esses parries, **nenhum** Super Meter é adicionado. | **ESPECIFICADO** (Pendente 5B) |
| **TC-11** | **Efeitos** | Partícula de Faísca Rosa | `Player_Parry_Spark` (9 frames, 24 FPS) é emitido na posição do alvo e suprimido na cura do Heart Ring. | **ESPECIFICADO** (Pendente 5B) |
| **TC-12** | **Áudio** | Eventos Sonoros Originais | Execução determinística de `player_parry`, `player_parry_axe`, `player_parry_power_up` e `full`. | **APROVADO** (Unitário) |
| **TC-13** | **Recuperação** | Encadeamento e Reset Aéreo | Cada Parry bem-sucedido restaura dash aéreo e salto duplo nativo, permitindo cadeias infinitas. | **APROVADO** (Unitário) |
| **TC-14** | **Contratos HK** | Quebra de Breakables e Cogumelos | Mantém interação perfeita com `Breakable`, portas fracas e `BounceShroom` sem regressão. | **APROVADO** (Preservado) |

---

## 3. Diretrizes de Preservação para a Fase 5B

1. **Proteção da DLL Atual**: A DLL instalada (`SHA-256: 36EDAB918C88673E4052EA8AA298D1E77C5F6EFF8EDE8017F26E2F796B36F0C1`) deve ser mantida intacta até o início dos commits da Fase 5B.
2. **Preservação de Pogo**: Nunca remover a linha `hero.cState.bouncing = false;` em `ParryBridge.CompleteBounce()`, pois sua ausência faz a máquina de estados de Hollow Knight sobrescrever o impulso de 1620 px/s no frame seguinte.
3. **Compatibilidade Mono**: Quaisquer novos transpilers ou hooks de substituição de sprite devem mirar `<TargetFramework>net472</TargetFramework>` conforme validado na Fase 4D.
