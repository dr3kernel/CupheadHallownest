using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace CupheadHallownest
{
    /// <summary>
    /// Reconstructed pure Cuphead Parry Subsystem.
    /// Faithfully reproduces Cuphead 1.3.4 DLC architecture:
    /// - LevelPlayerParryController (state machine, durations, events, whetstone tracking)
    /// - AbstractParryEffect / LevelPlayerParryEffect (hitstop, input buffering, sparks, audio)
    /// - LevelPlayerParryAnimator (pink tint flash during hitstop)
    /// - Authentic slap spark & whetstone axe impact presentation
    /// </summary>
    internal sealed class CupheadParryController
    {
        public enum ParryState
        {
            Init,
            Ready,
            Parrying
        }

        public const float DURATION = 0.20f;

        private ParryState state = ParryState.Init;
        public ParryState State => state;

        public bool AttackParryUsed { get; set; }
        public bool HasHitEnemy { get; set; }

        public event Action OnParryStartEvent;
        public event Action OnParryEndEvent;

        private float parryTimer = 0f;

        public void Initialize()
        {
            state = ParryState.Ready;
            parryTimer = 0f;
            AttackParryUsed = false;
            HasHitEnemy = false;
        }

        public void OnGround()
        {
            AttackParryUsed = false;
            if (state == ParryState.Parrying)
            {
                Cancel();
            }
        }

        public bool StartParry()
        {
            if (state == ParryState.Parrying) return false;
            state = ParryState.Parrying;
            parryTimer = DURATION;
            OnParryStartEvent?.Invoke();
            return true;
        }

        public void Tick(float dt)
        {
            if (state != ParryState.Parrying) return;
            parryTimer -= dt;
            if (parryTimer <= 0f)
            {
                CompleteWindow();
            }
        }

        public void CompleteWindow()
        {
            if (state != ParryState.Parrying) return;
            state = ParryState.Ready;
            OnParryEndEvent?.Invoke();
            HasHitEnemy = false;
        }

        public void Cancel()
        {
            state = ParryState.Ready;
            parryTimer = 0f;
            HasHitEnemy = false;
            OnParryEndEvent?.Invoke();
        }
    }

    /// <summary>
    /// Reconstructed Parry Effect & Hit-Stop engine.
    /// Implements authentic 185ms (or 138.75ms Whetstone) time suspension,
    /// 134ms input replay buffer, and contact callbacks.
    /// </summary>
    internal sealed class CupheadParryEffect
    {
        public const float PAUSE_TIME = 0.185f;
        public const float WHETSTONE_PAUSE_TIME = 0.13875f;
        public const float INPUT_BUFFER_WINDOW = 0.134f;

        private readonly HeroController hero;
        private readonly ModEntry mod;

        private bool isFrozen = false;
        public bool IsFrozen => isFrozen;

        private double freezeStart = 0.0;
        private float freezeDuration = 0f;
        private int freezeSceneHandle = -1;
        private ParryInput capturedInputs = ParryInput.None;
        private ParryInput replayBuffer = ParryInput.None;
        private float originalTimeScale = 1f;
        private bool ownsTimeScale = false;

        public CupheadParryEffect(HeroController h, ModEntry m)
        {
            hero = h;
            mod = m;
        }

        public void BeginFreeze(bool hitEnemyWhetstone, int attemptId, string phase)
        {
            if (hero == null) return;

            freezeDuration = hitEnemyWhetstone ? WHETSTONE_PAUSE_TIME : PAUSE_TIME;
            freezeStart = Time.realtimeSinceStartupAsDouble;
            freezeSceneHandle = UnitySceneManager.GetActiveScene().handle;
            capturedInputs = ParryInput.None;

            if (!ownsTimeScale)
            {
                originalTimeScale = TimeController.GenericTimeScale;
                ownsTimeScale = true;
            }

            isFrozen = true;
            TimeController.GenericTimeScale = 0f;

            // Trigger pink tint flash on hero
            mod.Visual?.SetParryPinkFlash(true);

#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParryFreeze(attemptId, "start", phase, freezeDuration, ParryInput.None);
#endif
        }

        public void UpdateFreeze(double now, ParryInput currentInput, int attemptId, string phase, Action onUnpause)
        {
            if (!isFrozen) return;

            // Check if scene changed or hero is dead/invalid
            if (UnitySceneManager.GetActiveScene().handle != freezeSceneHandle ||
                hero == null || hero.cState == null || hero.cState.dead || hero.cState.hazardDeath ||
                GameManager.instance == null || GameManager.instance.isPaused)
            {
                CancelFreeze();
                return;
            }

            double elapsed = now - freezeStart;
            double remaining = freezeDuration - elapsed;

            // Authentic Cuphead input buffering: only within the final 134ms of the hit-stop
            if (remaining <= INPUT_BUFFER_WINDOW && remaining >= 0.0)
            {
                capturedInputs |= currentInput;
            }

            if (elapsed >= freezeDuration)
            {
                EndFreeze(attemptId, phase, onUnpause);
            }
        }

        private void EndFreeze(int attemptId, string phase, Action onUnpause)
        {
            isFrozen = false;
            RestoreTimeScale();

            // Clear pink flash on hero
            mod.Visual?.SetParryPinkFlash(false);

            replayBuffer |= capturedInputs;

#if ATHENA_VERIFICATION
            AthenaProbe.ObserveParryFreeze(attemptId, "end", phase, (float)(Time.realtimeSinceStartupAsDouble - freezeStart), replayBuffer);
#endif

            onUnpause?.Invoke();
        }

        public void CancelFreeze()
        {
            if (!isFrozen && !ownsTimeScale) return;
            isFrozen = false;
            capturedInputs = ParryInput.None;
            replayBuffer = ParryInput.None;
            mod.Visual?.SetParryPinkFlash(false);
            RestoreTimeScale();
        }

        public void OnExternalTimeFactorWritten()
        {
            if (ownsTimeScale && isFrozen)
            {
                // External system took control of GenericTimeScale (e.g. pause menu or death)
                CancelFreeze();
            }
        }

        private void RestoreTimeScale()
        {
            if (ownsTimeScale)
            {
                if (TimeController.GenericTimeScale == 0f)
                {
                    TimeController.GenericTimeScale = originalTimeScale;
                }
                ownsTimeScale = false;
            }
        }

        public bool TakeBufferedInput(ParryInput input)
        {
            bool had = (replayBuffer & input) != 0;
            replayBuffer &= ~input;
            return had;
        }
    }

    /// <summary>
    /// Spawns and manages authentic Cuphead slap spark and whetstone axe impact visual effects.
    /// </summary>
    internal sealed class CupheadParrySpark : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private float frameTime = 0.0333f; // 30 FPS authentic Cuphead FX
        private float elapsed = 0f;
        private int currentFrame = 0;

        public static void SpawnSlapSpark(Vector3 position, OriginalAtlas atlas, float scale)
        {
            if (atlas == null) return;
            var seq = atlas.TrySequence("cuphead_slap_spark");
            if (seq == null || seq.Length == 0) return;

            var go = new GameObject("CH_SlapSpark");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (scale * 2.5f);

            var spark = go.AddComponent<CupheadParrySpark>();
            spark.Initialize(seq, 0.0333f);
        }

        public static void SpawnWhetstoneSpark(Vector3 position, OriginalAtlas atlas, float scale)
        {
            if (atlas == null) return;
            var seq = atlas.TrySequence("mm_charm_parry_attack_spark") ?? atlas.TrySequence("ch_charm_parry_attack_spark");
            if (seq == null || seq.Length == 0)
            {
                // Fallback to slap spark if whetstone spark not in current atlas
                SpawnSlapSpark(position, atlas, scale);
                return;
            }

            var go = new GameObject("CH_WhetstoneSpark");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (scale * 2.5f);

            var spark = go.AddComponent<CupheadParrySpark>();
            spark.Initialize(seq, 0.0333f);
        }

        public void Initialize(Sprite[] animationFrames, float speed)
        {
            frames = animationFrames;
            frameTime = speed;
            spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingLayerName = "Actors";
            spriteRenderer.sortingOrder = 3000;
            if (frames != null && frames.Length > 0)
            {
                spriteRenderer.sprite = frames[0];
            }
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0)
            {
                Destroy(gameObject);
                return;
            }

            // FX advances in unscaled delta time so it plays during hitstop or normal time
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= frameTime)
            {
                elapsed -= frameTime;
                currentFrame++;
                if (currentFrame >= frames.Length)
                {
                    Destroy(gameObject);
                    return;
                }
                spriteRenderer.sprite = frames[currentFrame];
            }
        }
    }
}
