# ARCHITECTURE MAP — CUPHEADHALLOWNEST

## 1. VISÃO GERAL DA ARQUITETURA DE INTEGRAÇÃO

O projeto CupheadHallownest realiza uma substituição funcional profunda do Cavaleiro de Hollow Knight pelo Xicrinho de Cuphead. Abaixo está o fluxo de controle e limites de subsistemas:

```mermaid
flowchart TD
    subgraph Unity_HollowKnight ["Motor Hollow Knight (Unity 2020.2 / Mono)"]
        HC["HeroController"]
        GM["GameManager"]
        PD["PlayerData"]
        PM["PlayMaker FSMs"]
        Phys["Physics2D / HitTaker"]
    end

    subgraph Harmony_Bridge ["Camada Harmony Patches"]
        P_HeroStart["HeroStartPatch / HeroSceneInitPatch"]
        P_Dash["SourceHeroDashPatch & SourceDashPatch"]
        P_Render["HeroEnableRendererPatch"]
        end

    subgraph Cuphead_Core ["Núcleo CupheadHallownest (C# 7.3)"]
        Mod["ModEntry (Orquestrador Central)"]
        Input["InputManager (Zero Alloc Poller)"]
        Motion["MotionBridge (Conversão Balística)"]
        Visual["VisualBridge (Renderizador & Pivôs)"]
        Anims["AnimationBank (38 Clips / 2966 Sprites)"]
        Atlas["OriginalAtlas (Gerenciador de Texturas)"]
        Audio["AudioManager (173 WAVs / 14 Canais)"]
        Pools["BulletPool & VisualFXPool"]
        Combat["CupheadBullet (9 Armas / 9 EX)"]
        Parry["ParryBridge (Slap Bounce & Freeze)"]
        Super["SuperManager (Super Arts I, II, III)"]
        Charms["CharmManager (6 Charms Autênticos)"]
        UI["UIManager (HUD Inferior Limpo)"]
    end

    HC -->|Interceptação de Ciclo de Vida| P_HeroStart --> Mod
    HC -->|Interceptação de Dash| P_Dash --> Motion
    HC -->|Supressão do Mesh| P_Render --> Visual

    Mod --> Input
    Mod --> Motion
    Mod --> Visual
    Mod --> Audio
    Mod --> Pools
    Mod --> Super
    Mod --> Charms
    Mod --> UI

    Input --> Combat
    Combat --> Pools
    Combat --> Phys
    Parry --> HC
    Parry --> Super
    Charms --> HC
    Charms --> PD
```

---

## 2. SUBSISTEMAS E RESPONSABILIDADES

| Módulo | Tipo de Componente | Responsabilidade Central | Dependências Externas |
| :--- | :--- | :--- | :--- |
| `ModEntry` | `BaseUnityPlugin` | Inicialização, injeção de patches Harmony, orquestração de ticks e controles para arma, Super Art, charm e modo Cuphead (F6 a F9). | BepInEx, HarmonyLib, Unity Engine |
| `VisualBridge` | C# Helper (`IDisposable`) | Vincula o GameObject visual do Xicrinho à raiz do HeroController, suprime o MeshRenderer original e executa troca de sprites por frame. | UnityEngine, AnimationBank |
| `MotionBridge` | C# Helper / Harmony | Aplica o perfil do port de corrida (8,91 un/s) e dash (20 un/s) na escala física padrão (1/55). | HeroController, Rigidbody2D |
| `OriginalAtlas` | C# Helper (`IDisposable`) | Carrega texturas e metadados de sprites descompactados do Cuphead, permitindo busca $O(1)$ por nome de sprite. | UnityEngine, System.IO |
| `AnimationBank` | C# Helper | Mantém o catálogo de 38 animações com duração exata calculada a partir da contagem de frames e FPS original de Cuphead. | OriginalAtlas, UnityEngine.Sprite |
| `AudioManager` | C# Helper (`IDisposable`) | Gerencia o pool de 14 canais de efeitos sonoros estéreo, canais dedicados para looping contínuo de armas e winding do Charge. | UnityEngine.AudioSource, AudioClip |
| `BulletPool` | C# Helper (`IDisposable`) | Mantém instâncias pré-alocadas de `CupheadBullet` e `VisualFX` para eliminação de Garbage Collection durante disparos. | UnityEngine.GameObject |
| `CupheadBullet` | `MonoBehaviour` | Trajetória, alcance e detecção de contatos físicos por projétil. | BulletPool, InteractionBridge, Physics2D |
| `InteractionBridge` | Classe estática | Aplica um contrato de dano por contato e acompanha entidades atingidas por passagem ou pulso. | IHitResponder, PlayMaker, Physics2D |
| `InputManager` | C# Helper | Acesso fortemente tipado aos botões e eixos analógicos do jogador (Attack, Jump, Dash, Cast, Aim) com zero alocação de heap. | InputHandler, HeroActions |
| `CharmManager` | C# Helper | Aplica modificadores funcionais baseados nos Charms equipados: Smoke Bomb (dash com fumaça e invulnerabilidade pontual), Heart/Twin Heart, Coffee, Parry Sugar, Whetstone, Heart Ring. | PlayerData, HeroController |
| `ParryBridge` | C# Helper | Detecta proximidade de alvos cor-de-rosa/inimigos/projéteis durante o pulo, executa o bounce, recarrega o Super Meter e congela frames. | HeroController, SuperManager |
| `SuperManager` | `MonoBehaviour` | Controla o acúmulo de Super Meter (0 a 100 em 5 cartas), disparo de ataques EX e ativação das 3 Super Arts. | HeroController, HitTaker |
| `ScaleSystem` | Classe Estática | Fornece as constantes matemáticas absolutas de conversão física ($1/55 = 0.01818182$) e escala visual ($0.008625337 \times 1.35417 = 0.01168014$). | Nenhuma (C# Puro) |
| `UIManager` | `MonoBehaviour` | Renderiza notificações na parte inferior da tela com fading suave, sem sobrecarregar a UI de Hollow Knight. | UnityEngine.GUI |

---

## 3. LIMITES E ISOLAMENTO DE ACESSO

1. **Persistência de Saves:** O jogo continua responsável por serializar seus saves. O bônus transitório de Heart/Twin Heart fica associado ao perfil em memória. A rotina de save nativa serializa o estado de vida sem esse bônus. A homologação usa exclusivamente perfis descartáveis no Windows Sandbox.
2. **Separação de Renderização:** O modelo do Cavaleiro tem sua renderização suprimida via `forceRenderingOff = true` no `MeshRenderer`, mantendo sua lógica interna de física e colisões perfeitamente ativa para compatibilidade total com o jogo.
