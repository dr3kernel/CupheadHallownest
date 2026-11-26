# Matriz de Regressão de Combate e Subclasses — Fase 4

## 1. Verificação dos 11 Módulos Arquiteturais

| Módulo | Responsabilidade | Testes Automatizados (.NET 9) | Status de Regressão |
| :--- | :--- | :--- | :--- |
| **`CupheadMotor`** | Cinemática de corrida (490 px/s), dash (1100 px/s), salto e gravidade Origin ($108.94\text{ un/s}^2$). | Regras 1-6, 58-61 | **PASS (0 regressões)** |
| **`CupheadInputController`** | Mapeamento de 8 direções, mira travada, buffer de pulo/dash/tiro. | Regras 20-22, 60 | **PASS (0 regressões)** |
| **`CupheadParryEngine`** | Janela de 0.20s, hit-stop (185ms/138.75ms), buffer de 134ms, recarga no ar. | Regras 11-19, 23-41, 57 | **PASS (0 regressões)** |
| **`CupheadCombatSystem`** | Despacho de hits, deduplicação de colisores, integração com IHitResponder e FSMs. | Regras 7-10, 48-52 | **PASS (0 regressões)** |
| **`CupheadWeaponSystem`** | 9 armas básicas + EX, cadências, dispersão, balística e ricochete. | Regras 42-47, 53-56 | **PASS (0 regressões)** |
| **`CupheadSuperSystem`** | Super I (Beam), Super II (Invencibilidade), Super III (Fantasma), EX cards. | Regras 43-45, 51-52 | **PASS (0 regressões)** |
| **`CupheadCharmSystem`** | P. Sugar, Whetstone, Heart Ring, Coffee, Smoke Bomb, Twin Heart. | Regras 28-36, 53, 63 | **PASS (0 regressões)** |
| **`CupheadAnimationSystem`** | Substituição de mesh por 2.966 sprites, poses de 8 direções, flash rosa de parry. | Regras 13-14, 59 | **PASS (0 regressões)** |
| **`CupheadAudioSystem`** | Reprodução de 173 WAVs autênticos de disparo, passos, dano, cartas e parry. | Regras 54-56 | **PASS (0 regressões)** |
| **`CupheadEffectsSystem`** | Emissão de faíscas de focinho, explosões EX, fumaça de dash e fantasma gigante. | Regras 44-46 | **PASS (0 regressões)** |
| **`HollowKnightHostAdapter`** | Interface não invasiva com HeroController, GameManager e TimeController. | Regras 18-21, 41-42 | **PASS (0 regressões)** |

---

## 2. Matriz de Compatibilidade com o Jogo Original Hollow Knight

| Cenário de Jogo | Comportamento Esperado | Comportamento no Project Origin | Status |
| :--- | :--- | :--- | :--- |
| **King's Pass (Obstáculos)** | Parede secreta de 8 HP quebra com 2 tiros de Peashooter; totens quebram com 1 tiro. | Respeitado via `Breakable` e `HealthManager`. | **CONFORME** |
| **Falso Cavaleiro (Boss)** | Dano normal no capacete; atordoamento PlayMaker preservado; lesma exposta vulnerável. | Respeitado sem sobrescrever estados de FSM. | **CONFORME** |
| **Salto com Pogo em Espinhos** | Parry rosa rebate e recarrega dash/salto; espinhos nativos continuam causando dano se tocados sem parry. | Respeitado pelo `ParryBridge` desacoplado. | **CONFORME** |
| **Alavancas e Pontes** | Disparos ativam alavancas de portão e cortam cordas de pontes elevadiças. | Respeitado via `BridgeLever` e `VinePlatformCut`. | **CONFORME** |
| **Saves e Progressão** | `user1.dat` a `user4.dat` e conquistas do jogo 100% preservados sem corrupção. | Protegidos pela recusa de sandbox bare-metal. | **PRESERVADO** |
