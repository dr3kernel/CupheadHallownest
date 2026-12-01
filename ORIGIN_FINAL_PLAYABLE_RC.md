# Project Origin — Windows 1.0 Release Candidate

**Branch:** `feat/origin-master-finalization`  
**Data:** 1 de dezembro de 2026  

## Resumo da Entrega (1.0 RC)

- **Física Vertical — Hybrid Motion V2:** Três perfis configuráveis em `Movement.VerticalPhysicsProfile` (`Native`, `Hybrid` [padrão] e `Cuphead`). O perfil `Hybrid` preserva 100% da altura, impulso inicial, controle variável, pogo, Parry (`hero.Bounce()`), salto duplo, escalada e Dash nativos do Cavaleiro, aplicando gravidade descendente dinâmica baseada em Cuphead (`65%` de `OriginGravity`, `~70.81 un/s²`) exclusivamente na descida livre (`velocity.y <= 0`), com sincronização imediata da animação `jump_descend` e telemetria `vertical_owner` (`native` / `hybrid` / `origin`).
- **HUD Cuphead Classic:** HUD retrô no canto inferior esquerdo com xícara medidora de SOUL (canudo listrado, nível líquido e reserva), HP retrô (`hud_hp_1..9` + bounce), 5 cartas EX originais a 24 FPS, slots de armas A/B (ícone colorido/cinza), Charm equipado e Geo. Preserva todos os sistemas nativos e oferece fallback para o HUD anterior via `UI.ClassicHUD = false`.
- **Super Arts I / II / III:** `Energy Beam` com suspensão gravitacional aérea e restauração segura; `Invincibility` com pulso visual dourado e aviso acelerado nos últimos `0.85s` sem sobrescrever o flash do Heart Ring; `Giant Ghost` com limites espaciais de combate (`14 × 9 un`) relativos ao herói.
- **Mira Diagonal & Combate:** Recuperação de eixos diagonais em teclados com ghosting estendida ao `Aim Lock` (Shift/Ctrl), além de Shoot/EX. Mortal ofensivo (8 HP), Whetstone (16 HP), 9 armas e 9 tiros EX preservados.
- **Performance & Pooling:** Eliminadas chamadas `GetComponent<MeshRenderer>()` e `GetComponent<Collider2D>()` por projétil disparado; `VisualFXPool` protegido contra reentrância/descarte (`draining`/`disposed`); rastreamento de renderizadores do HUD nativo em `O(1)` via `HashSet<Renderer>`.
- **Validação Automatizada:** `OriginWeaponFidelity` (138/138 PASS), `AthenaRules` (PASS), `OriginPresentation` (PASS), Python Athena (`test_athena_verification.py`, `test_athena_isolation.py`, `test_origin_trace.py` PASS) e instalador transacional (`Test-AthenaDeployment.ps1` 10/10 PASS).

## Limitações Conhecidas e Escopo

- **Homologação prática in-game:** Recomenda-se sessão manual ao vivo no Windows para confirmar sensação tátil da descida Hybrid V2 em saltos longos e leitura visual do HUD Classic em todas as resoluções (o host não dispõe de Windows Sandbox).
- **Fora de escopo da 1.0 RC:** Multiplayer, Ms. Chalice (`Astral Cookie`) e armas de fases aéreas (Shmup).
- **Acervo local:** Alguns áudios PCM opcionais (recuperação de Roundabout, detonação de Lobber e cura dedicada do Heart Ring) permanecem com fallback seguro quando ausentes no acervo local.
