# CODEX / GITHUB HANDOFF ARCHITECTURE SPECIFICATION
**Projeto:** CupheadHallownest  
**Objetivo:** Guia de transição de arquitetura para desacoplamento de lógica pura em C# e testes unitários automatizados em ambientes headless / Codex Cloud.  

---

## 1. SEPARAÇÃO DE LÓGICA PURA EM C# VS DEPENDÊNCIAS DO MOTOR UNITY

Para permitir a auditoria autônoma do código e execução de suites de testes unitários contínuos em servidores remotos (Codex Cloud / GitHub Actions Linux/Windows) sem necessidade de executar uma instância completa de Hollow Knight com interface gráfica, o código foi estruturado em duas camadas:

```
┌────────────────────────────────────────────────────────┐
│            CAMADA PURA C# (.NET Standard 2.0)          │
│  - ScaleSystem.cs (Fórmulas balísticas e conversões)   │
│  - Balística matemática (Trajetórias de armas)         │
│  - Máquinas de Estado de Armas, Charms e Super Meter   │
│  - Tabelas de Cadência, Dano e Consumo de Cartas       │
└──────────────────────────┬─────────────────────────────┘
                           │ Interfaces / Abstrações
┌──────────────────────────▼─────────────────────────────┐
│          CAMADA DE INTEGRAÇÃO COM UNITY ENGINE         │
│  - VisualBridge.cs (SpriteRenderer, Pivôs)             │
│  - MotionBridge.cs (Rigidbody2D, HeroController)       │
│  - AudioManager.cs (AudioSource, AudioClip)            │
│  - Harmony Patches (Interceptação de métodos do jogo)  │
└────────────────────────────────────────────────────────┘
```

---

## 2. ROTEIRO DE TESTES UNITÁRIOS RECOMENDADOS PARA CODEX

Ao importar o projeto no Codex Cloud ou configurar CI/CD no GitHub, os seguintes testes unitários devem ser mantidos na suite automatizada:

1. **`ScaleSystemTests`:**
   - Validar que $1 / 55 \approx 0.01818182$ unidades físicas por pixel.
   - Validar que a escala visual $0.008625337 \times 1.35417 \approx 0.01168014$ produz altura exata de $1.50$ unidades de mundo para o sprite de $128$ pixels.
   - Validar conversão de velocidade de corrida: $490 \times (1/55) \times 1.6734 \approx 14.91$ un/s.
   - Validar conversão de velocidade de dash: $1100 \times (1/55) \times 1.4545 \approx 29.09$ un/s.

2. **`WeaponCadenceTests`:**
   - Validar cálculo de intervalo para Peashooter ($0.11s$), Spread ($0.13s$), Chaser ($0.15s$), Lobber ($0.33s$) e Charge ($1.0s$).
   - Validar fórmula de acúmulo de Super Meter: 1 parry slap $= +20\%$ ($1$ carta), Super Art ativável exclusivamente com $100\%$ ($5$ cartas).

3. **`CharmLogicTests`:**
   - Validar que ciclar Charms de coração nunca altera o valor de dano sofrido prévio em `health`.
   - Validar que `Smoke Bomb` sinaliza término de invulnerabilidade no exato tick de encerramento do dash.

---

## 3. CHECKLIST PARA PUBLICAÇÃO NO GITHUB

- [x] Eliminação completa de dependências de caminhos absolutos hardcoded em arquivos fonte.
- [x] Inclusão de `asset-root.txt` relativo ao diretório do plugin BepInEx.
- [x] Scripts PowerShell portáveis (`Build.ps1`, `Install.ps1`, `Run.ps1`, `Collect.ps1`, `Restore.ps1`).
- [x] Relatórios e matrizes forenses completos em formato Markdown e CSV.
- [x] Verificação criptográfica de hashes SHA-256 idênticos entre compilação e runtime.
