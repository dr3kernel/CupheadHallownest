# Relatório Diferencial de Combate e Fidelidade Visual — Fase 4

## 1. Muzzle Points e Emissão de Disparos (P0)

### 1.1 O Problema dos Projéteis na Testa
Durante sessões de teste visual, observou-se que os tiros horizontais e diagonais de Cuphead emanavam diretamente de sua face/testa em vez da ponta do dedo estendido.

### 1.2 Diagnóstico Cirúrgico
A implementação em `CupheadWeaponSystem.cs` utilizava a seguinte aproximação arbitrária:
```csharp
// CÓDIGO PROBLEMÁTICO
pos = h.transform.position + new Vector3(dir.x * 0.35f, -0.02f, -0.03f);
```
Em Hollow Knight, `h.transform.position` localiza-se no centro da cintura do Cavaleiro, enquanto os pés de Cuphead estão ancorados em `groundY` ($\approx h.transform.position.y - 0.68\text{ un}$).
Um offset horizontal de $+0.35\text{ un}$ avança apenas $\approx 30\text{ pixels}$ a partir do centro do corpo. No modelo desenhado de Cuphead, o braço estendido atinge **$78\text{ pixels}$** para frente ($0.911\text{ un}$ em escala visual). Como resultado, a bala nascia no meio do rosto/testa.

### 1.3 Solução Arquitetural
Recuperou-se a tabela exata de posições de Cuphead 1.3.4 (`LevelPlayerWeaponManager.ProjectilePosition.Get`):
- **Tiro em pé (Forward)**: Offset $(+78\text{ px}, +64\text{ px})$ em relação aos pés $\rightarrow$ $(+0.911\text{ un}, +0.748\text{ un})$.
- **Tiro correndo (Forward_R)**: Offset $(+70\text{ px}, +46\text{ px})$ $\rightarrow$ $(+0.818\text{ un}, +0.537\text{ un})$.
- **Tiro para cima (Up)**: Offset $(+27\text{ px}, +158\text{ px})$ $\rightarrow$ $(+0.315\text{ un}, +1.845\text{ un})$.
- **Tiro agachado (Duck)**: Offset $(+102\text{ px}, +24\text{ px})$ $\rightarrow$ $(+1.191\text{ un}, +0.280\text{ un})$.

---

## 2. Renderização de Projéteis, Escala e Rastro (P1)

### 2.1 Projéteis Pequenos e Achatados
Em `OriginalAtlas.cs`, o cálculo de escala de sequências usava:
```csharp
internal float ScaleSequence(Sprite[] frames, float worldSize) =>
    worldSize / sequenceExtents[frames];
```
onde `sequenceExtents` media a maior dimensão do sprite (`Mathf.Max(bounds.size.x, bounds.size.y)`). Para projéteis com rastro longo (ex: Peashot, que mede 42x24 px), a largura de 42 px ditava a divisão, comprimindo a altura vertical para metade do tamanho real.
A resolução consiste em fixar a escala na proporção original de pixels em relação a `BaseVisualScale` ($0.01168\text{ un/px}$), preservando tanto o comprimento quanto a espessura autêntica do projétil.

### 2.2 Projéteis Tracejados ou Pulantes
A velocidade de $2250\text{ px/s}$ ($40.91\text{ un/s}$) em um passo fixo de física de $50\text{ Hz}$ faz o projétil saltar $0.82\text{ unidades}$ por quadro. Sem renderização contínua ou sub-stepping visual, o olho humano percebe o projétil como traços intermitentes. A separação entre o passo físico (`Sweep`) e a interpolação visual suave no `Update()` com rotação de rastro soluciona esse artefato.

---

## 3. Destruição de Obstáculos e Contratos Nativos (P0)

### 3.1 Compatibilidade com o Ecossistema de Hallownest
- **Breakables Simples**: Placas, totens de osso e postes quebram em exatamente **1 tiro** de qualquer arma (respeitando `IHitResponder.Hit`).
- **Paredes com Vida (`HealthManager`)**: Paredes com $8\text{ HP}$ (ex: King's Pass) demandam **2 tiros** de Peashooter ($4\text{ HP} \times 2 = 8\text{ HP}$), mantendo paridade com os 2 golpes de Ferrão do jogo original. O ataque EX (Mega Peashot) causa $25\text{ HP}$ de dano perfurante e destrói essas barreiras em **1 tiro**.
- **Deduplicação**: O uso de `ImpactHistory` impede que uma bala registre múltiplos impactos no mesmo obstáculo com múltiplos colisores filhos.

---

## 4. Supressão de Efeitos Nativos Indevidos (P1)

### 4.1 Efeitos Brancos de Ferrão
Quando um projétil ou golpe de Cuphead envia `HitInstance` com `AttackTypes.Nail`, entidades nativas de Hollow Knight instanciam `strikeEffectPrefab` (o clássico corte branco curvado de espada) e `nailHitEffectPrefab` (faíscas laranjas do Ferrão).
### 4.2 Pontos Seguros de Supressão Audiovisual
- O desacoplamento deve ocorrer interceptando `strikeEffectPrefab.Spawn` durante o despacho de projéteis de Cuphead (`ProjectileHitPresentation.Active == true`), permitindo que as partículas originais de Cuphead (faíscas amarelas de Peashot e estilhaços de impacto) apareçam sem a sobreposição do corte branco do Knight.
- O dano, recuo do inimigo, acúmulo de Soul/Super e regras de progressão permanecem 100% inalterados.
