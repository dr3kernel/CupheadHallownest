using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;
using Scene = UnityEngine.SceneManagement.Scene;

namespace CupheadHallownest
{
    [BepInPlugin(Id, "Cuphead Hallownest - Unified Integration", PluginVersion.Value)]
    public sealed class ModEntry : BaseUnityPlugin
    {
        public const string Id = "local.cuphead.hallownest";
        internal static ModEntry Instance;

        internal bool Active { get; private set; }
        internal OriginalAtlas Atlas;
        internal AnimationBank Animations;
        internal AudioManager Audio;
        internal BulletPool Pool;
        internal VisualFXPool FXPool;
        internal SuperManager Super;
        internal AttackContact SuperContact;
        internal ParryBridge Parry;
        internal VisualBridge Visual;
        internal InputManager Inputs;
        internal UIManager UI;
        internal CharmManager Charms;

        internal ConfigEntry<float> VisualSize, VisualY;
        internal ConfigEntry<bool> SourceMovement, SourceJumpHold;
        internal ConfigEntry<bool> AutoActivate;
        internal ConfigEntry<bool> EnableDiagnostics;
        internal ConfigEntry<bool> EnableHUD;
        internal ConfigEntry<KeyCode> CupheadGamepadModifier;
        internal ConfigEntry<float> SpatialScale;
        internal ConfigEntry<int> DamageConfig;
        internal ConfigEntry<float> SpeedConfig, RangeConfig, IntervalConfig;

        internal bool manuallyDisabled = false;

        private float lastShot = -100f;
        private float lastHeld = -100f;
        internal bool Shooting => Time.time - lastHeld < 0.0833f || Time.time - lastShot < 0.0833f;
        internal float LastShot => lastShot;
        internal Vector2 LastShotDirection { get; private set; }
        internal bool IsAimLocked => Inputs != null && Inputs.IsAimLocked;

        internal float MotionScale => Mathf.Clamp(SpatialScale.Value, 0.005f, 0.05f);
        internal float VisualScale => ScaleSystem.BaseVisualScale * Mathf.Clamp(VisualSize.Value, 0.25f, 4.0f);

        private HeroController hero;
        private Harmony harmony;
        private float nextShot;
        private int shots;
        private bool ready;
        private Scene lastScene;

        public enum Weapon { Peashooter, Spread, Chaser, Roundabout, Lobber, Charge, Crackshot, Converge, TwistUp }
        private Weapon weapon = Weapon.Peashooter;
        private static readonly string[] WeaponNames = Enum.GetNames(typeof(Weapon));
        public Weapon CurrentWeapon => weapon;

        private bool charging, chargeRelease;
        private float chargeStarted, chargeDuration;
        private int roundaboutIndex;
        private int peashotIndex;
        private static readonly float[] RoundaboutTurn = { 550f, 450f, 520f, 480f };
        private static readonly float[] RoundaboutLateral = { 100f, 50f, 80f, 70f };
        private static readonly float[] TwistUpHorizontal = { 630f, 819f, 945f };
        private static readonly float[] TwistUpRamp = { 1.08f, 0.81f, 0.945f };

        private static readonly AccessTools.FieldRef<HeroController, bool> Gameplay =
            AccessTools.FieldRefAccess<HeroController, bool>("isGameplayScene");
        internal static readonly FieldInfo InputHandlerField = AccessTools.Field(typeof(HeroController), "inputHandler");
        private static readonly AccessTools.FieldRef<HeroController, bool> AttackQueued =
            AccessTools.FieldRefAccess<HeroController, bool>("attackQueuing");
        private static readonly Func<HeroController, bool> CanAttack =
            (Func<HeroController, bool>)Delegate.CreateDelegate(typeof(Func<HeroController, bool>),
                AccessTools.Method(typeof(HeroController), "CanAttack", Type.EmptyTypes));
        private static readonly AccessTools.FieldRef<HeroController, float> ChargeTimer =
            AccessTools.FieldRefAccess<HeroController, float>("nailChargeTimer");

        private void Awake()
        {
            Instance = this;
            try
            {
                SpatialScale = Config.Bind("OriginalCombat", "UnitsPerPixel", ScaleSystem.StandardMotionScale, "Spatial conversion scale from Cuphead pixels to Hollow Knight units (1/55 = 0.01818182).");
                AutoActivate = Config.Bind("General", "AutoActivate", true, "Automatically replace the Knight with Cuphead when entering gameplay.");
                SourceMovement = Config.Bind("Movement", "SourceProfile", true, "Use the Athena motion profile (at 1/55 scale: run 8.91 un/s and dash 20.0 un/s).");
                SourceJumpHold = Config.Bind("Movement", "SourceJumpHold", false, "Experimental jump hold.");
                VisualSize = Config.Bind("OriginalVisual", "SizeMultiplier", 1f, "Scale multiplier for Cuphead sprite visual.");
                VisualY = Config.Bind("OriginalVisual", "VerticalOffset", 0f, "Vertical offset in world units.");
                EnableHUD = Config.Bind("UI", "EnableHUD", true, "Show on-screen Cuphead weapon and card status.");
                EnableDiagnostics = Config.Bind("Debug", "EnableDiagnostics", false, "Enable verbose projectile and hit logs in console.");
                CupheadGamepadModifier = Config.Bind("Input", "CupheadGamepadModifier", KeyCode.JoystickButton9,
                    "Hold this button with Cast, Dream Nail or Super Dash to use the Cuphead action after unlocking the native ability.");
                DamageConfig = Config.Bind("Combat", "BaseDamage", 4, "Base damage per projectile.");
                SpeedConfig = Config.Bind("Combat", "BaseSpeed", 22f, "Base projectile speed.");
                RangeConfig = Config.Bind("Combat", "BaseRange", 25f, "Base projectile range.");
                IntervalConfig = Config.Bind("Combat", "BaseInterval", 0.15f, "Base firing interval.");

                var pluginFolder = Path.Combine(Paths.PluginPath, "CupheadHallownest");
                string assetRoot = File.ReadAllText(Path.Combine(pluginFolder, "asset-root.txt")).Trim();

                // 1. Initialize Asset Atlas
                Atlas = new OriginalAtlas(assetRoot);
                Logger.LogInfo("CH_ATLAS_LOADED sprites=" + Atlas.Count);

                // 2. Initialize Audio Manager (with 173 pre-decoded in-memory clips)
                Audio = new AudioManager(assetRoot);
                Logger.LogInfo("CH_AUDIO_LOADED");

                // 3. Initialize Animation Bank
                Animations = new AnimationBank(Atlas);
                Logger.LogInfo("CH_ANIMATIONS_LOADED clips=" + Animations.Count);

                // 4. Initialize Object Pools for Projectiles and Visual FX
                Pool = new BulletPool();
                FXPool = new VisualFXPool();
                var contact = new GameObject("CH_SuperContact");
                contact.transform.SetParent(transform, false);
                SuperContact = new AttackContact(contact);
                InteractionBridge.PrepareNativeContracts();
                Logger.LogInfo("CH_BULLET_POOL_READY");

                // 5. Initialize Charm Manager
                Charms = new CharmManager(this);
                Logger.LogInfo("CH_CHARMS_READY");

                // 6. Harmony Patches
                harmony = new Harmony(Id);
                harmony.PatchAll(typeof(ModEntry).Assembly);

                lastScene = UnitySceneManager.GetActiveScene();
                ready = true;
#if ATHENA_VERIFICATION
                AthenaProbe.Initialize(this);
#endif
                Logger.LogInfo("CH_READY v" + PluginVersion.Value);
            }
            catch (Exception e)
            {
                ready = false;
                if (harmony != null) harmony.UnpatchSelf();
                if (Pool != null) { Pool.Dispose(); Pool = null; }
                if (FXPool != null) { FXPool.Dispose(); FXPool = null; }
                if (Audio != null) { Audio.Dispose(); Audio = null; }
                if (Atlas != null) { Atlas.Dispose(); Atlas = null; }
                Logger.LogError("CH_INIT_FAILED: " + e);
            }
        }

        internal static bool Applies(HeroController h)
        {
            var p = Instance;
            return p != null && p.ready && p.Active && h != null && h == p.hero;
        }

        private void Update()
        {
            if (!ready) return;
            try
            {
                CheckScene();

                // F8: Toggle mod
                if (Input.GetKeyDown(KeyCode.F8))
                {
                    if (Active)
                    {
                        manuallyDisabled = true;
                        DisableMode("manual F8");
                        return;
                    }
                    manuallyDisabled = false;
                    var candidate = HeroController.SilentInstance;
                    if (candidate == null || !Gameplay(candidate) || !candidate.acceptingInput ||
                        candidate.cState == null || candidate.cState.dead || candidate.controlReqlinquished ||
                        GameManager.instance == null || GameManager.instance.isPaused)
                    {
                        Logger.LogWarning("CH_ENABLE_REFUSED: Please enter gameplay and stand still.");
                        return;
                    }
                    Attach(candidate);
                    Active = true;
                    Logger.LogInfo("CH_ENABLED v" + PluginVersion.Value);
                }

                // Autonomous activation on gameplay load (instant visual binding from frame 0)
                if (!Active && AutoActivate.Value && !manuallyDisabled)
                {
                    var candidate = HeroController.SilentInstance;
                    if (candidate != null && candidate.cState != null && GameManager.instance != null &&
                        (Gameplay == null || Gameplay(candidate)))
                    {
                        Attach(candidate);
                        Active = true;
                        Logger.LogInfo("CH_AUTO_ACTIVATED_UPDATE | Cuphead autonomous active from scene load!");
                    }
                }

                if (!Active) return;
                Parry?.AdvanceHitStop();

                if (GameManager.instance != null && GameManager.instance.isPaused)
                {
                    AudioManager.StopFiringLoop();
                    charging = false;
                    return;
                }

                var current = HeroController.SilentInstance;
                if (current == null || (Gameplay != null && !Gameplay(current)))
                {
                    DisableMode("left gameplay");
                    return;
                }
                if (current != hero) Attach(current);

                Inputs?.PollInput();

                if (Input.GetKeyDown(KeyCode.F6)) CycleWeapon(true);
                Charms?.Tick(current);

            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void CycleWeapon(bool forward = true)
        {
            charging = false;
            AudioManager.StopFiringLoop();
            for (int i = 0; i < 9; i++)
            {
                int delta = forward ? 1 : -1;
                int next = (int)weapon + delta;
                if (next < 0) next = 8;
                else if (next > 8) next = 0;
                weapon = (Weapon)next;

                if (Atlas.HasWeapon(weapon.ToString())) break;
            }
            nextShot = 0;
            AudioManager.Play("sfx_player_weapon_swap");
            if (UI != null) UI.ShowNotification("WEAPON: " + weapon.ToString().ToUpperInvariant());
            if (EnableDiagnostics.Value) Logger.LogInfo("CH_WEAPON_SELECTED " + weapon);
        }

        private void Attach(HeroController h)
        {
            if (h == hero && Visual != null) return;
            Parry?.ResetScene();
            Super?.CancelSuper("hero changed");
            if (Visual != null) Visual.Dispose();
            hero = h;
            Parry = new ParryBridge(h, this);
            Inputs = new InputManager(this, h);

            Super = h.gameObject.GetComponent<SuperManager>();
            if (Super == null) Super = h.gameObject.AddComponent<SuperManager>();
            Super.Init(this, h);

            if (EnableHUD.Value)
            {
                UI = h.gameObject.GetComponent<UIManager>();
                if (UI == null) UI = h.gameObject.AddComponent<UIManager>();
                UI.Init(this);
            }

            charging = false;
            lastShot = lastHeld = -100f;
            LastShotDirection = Vector2.zero;
            Visual = new VisualBridge(hero, this);
            nextShot = 0;
            Logger.LogInfo("CH_HERO_BOUND " + h.name);
        }

        private void LateUpdate()
        {
            if (!Active || Visual == null) return;
            try
            {
                Visual.Tick();
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveHero(hero, Visual);
#endif
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        internal static Vector2 Aim(HeroController h)
        {
            return InputManager.GetAimDirection(h, Instance != null && Instance.IsAimLocked);
        }

        internal void TryShoot(HeroController h)
        {
            if (Parry?.IsFrozen == true || (weapon == Weapon.Charge && !chargeRelease)) return;
            if (!Applies(h) || Time.time < nextShot || !h.acceptingInput || h.controlReqlinquished ||
                GameManager.instance == null || GameManager.instance.isPaused)
                return;

            var s = h.cState;
            if (s == null || s.transitioning || s.dead || s.hazardDeath || s.hazardRespawning ||
                s.casting || s.recoiling || s.recoilFrozen || s.superDashing || !CanAttack(h))
                return;

            var collider = h.GetComponent<Collider2D>();
            if (collider == null) return;

            bool ducking = h.cState.onGround && h.vertical_input < -0.5f;
            Vector2 dir = Aim(h);
            Vector3 pos;
            if (ducking)
            {
                // Crouching / Ducking shot: low near the floor to cleanly sweep crawling insects
                pos = h.transform.position + new Vector3(dir.x * 0.40f, -0.28f, -0.03f);
            }
            else if (Mathf.Abs(dir.y) < 0.2f)
            {
                // Standing horizontal shot: torso level with subtle authentic Cuphead vertical alternation
                pos = h.transform.position + new Vector3(dir.x * 0.35f, BallisticRules.StandingShotY(peashotIndex++), -0.03f);
            }
            else
            {
                // Diagonal / Up / Down shot
                pos = h.transform.position + new Vector3(dir.x * 0.35f, 0.15f + dir.y * 0.20f, -0.03f);
            }

            float k = MotionScale;
            float cadence = 0.15f;
            int activeBefore = Pool.ActiveCount;

            switch (weapon)
            {
                case Weapon.Spread:
                    cadence = BallisticRules.SpreadCadence;
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, i * 15f) * (Vector3)dir);
                        CupheadBullet.Spawn(this, h, pos, d, 2, 2250f * k, 375f * k, false, "Spread");
                    }
                    break;

                case Weapon.Chaser:
                    cadence = 0.15f;
                    Vector2 varied = (Vector2)(Quaternion.Euler(0, 0, UnityEngine.Random.Range(-5f, 5f)) * (Vector3)dir);
                    float homingSpeed = 1000f * k;
                    CupheadBullet.Spawn(this, h, pos, varied, 3, homingSpeed, homingSpeed * 2.5f, true, "Chaser");
                    break;

                case Weapon.Roundabout:
                    cadence = 0.25f;
                    int index = roundaboutIndex++ & 3;
                    CupheadBullet.Spawn(this, h, pos, dir, 5, 1400f * k, 30f, false, "Roundabout", false, RoundaboutTurn[index] * k, RoundaboutLateral[index] * k);
                    break;

                case Weapon.Lobber:
                    cadence = 0.33f;
                    float lobAngle = Mathf.Abs(dir.y) < 0.1f ? 22.5f * Mathf.Sign(dir.x) :
                                     (dir.y < -0.1f && Mathf.Abs(dir.x) > 0.1f ? 10f * Mathf.Sign(dir.x) : 0f);
                    Vector2 lob = (Vector2)(Quaternion.Euler(0, 0, lobAngle) * (Vector3)dir);
                    CupheadBullet.Spawn(this, h, pos, lob, 7, 1200f * k, 30f, false, "Lobber");
                    break;

                case Weapon.Charge:
                    cadence = 0.25f;
                    bool full = chargeDuration >= 1f;
                    CupheadBullet.Spawn(this, h, pos, dir, full ? 28 : 4, (full ? 1300f : 1050f) * k, 30f, false, full ? "ChargeFull" : "Charge");
                    break;

                case Weapon.Crackshot:
                    cadence = BallisticRules.CrackshotCadence;
                    CupheadBullet.Spawn(this, h, pos, dir, 5, 1050f * k, 30f, false, "Crackshot", false,
                        BallisticRules.CrackshotSplitPixels * k, BallisticRules.CrackshotCometPixelsPerSecond * k);
                    break;

                case Weapon.Converge:
                    cadence = 0.22f;
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, i * 25f) * (Vector3)dir);
                        CupheadBullet.Spawn(this, h, pos, d, 2, 1800f * k, Mathf.Min(30f, (2000f - 20f * (i + 2)) * k), false, "Converge");
                    }
                    break;

                case Weapon.TwistUp:
                    cadence = 0.20f;
                    float facingSign = h.cState.facingRight ? 1f : -1f;
                    for (int i = 0; i < 3; i++)
                    {
                        CupheadBullet.Spawn(this, h, pos, new Vector2(facingSign, 0), 2, TwistUpHorizontal[i] * k, 30f, false, "TwistUp", false, TwistUpRamp[i]);
                    }
                    break;

                default: // Peashooter
                    cadence = BallisticRules.PeashooterCadence;
                    CupheadBullet.Spawn(this, h, pos, dir, BallisticRules.PeashooterDamage, 2250f * k,
                        BallisticRules.PeashooterRange, false, "Peashooter");
                    break;
            }

            int spawned = Pool.ActiveCount - activeBefore;
            if (spawned <= 0) return;
            string shotWeapon = WeaponNames[(int)weapon];
            if (weapon == Weapon.Charge) AudioManager.ReleaseCharge(chargeDuration >= 1f);
            else if (weapon == Weapon.Peashooter || weapon == Weapon.Spread || weapon == Weapon.Chaser || weapon == Weapon.TwistUp)
                AudioManager.StartFiringLoop(shotWeapon);
            else AudioManager.PlayWeaponFire(shotWeapon);
            lastShot = Time.time;
            LastShotDirection = dir;
            nextShot = lastShot + cadence;
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveShot(shotWeapon, lastShot, cadence, spawned);
#endif
            AttackQueued(h) = false;

            if (EnableDiagnostics.Value && (++shots <= 12 || shots % 25 == 0))
            {
                Logger.LogInfo("CH_SHOT count=" + shots + " weapon=" + weapon + " dir=" + dir);
            }
        }

        internal void TriggerEXShot(HeroController h)
        {
            if (!Applies(h) || Inputs == null || !Inputs.IsInputAllowed() || h.cState.casting ||
                h.cState.focusing || h.cState.superDashing || Super == null) return;

            var collider = h.GetComponent<Collider2D>();
            int required = weapon == Weapon.Spread ? 8 : weapon == Weapon.Chaser ? 4 : 1;
            if (collider == null || Pool == null || !Pool.HasCapacity(required) || !Super.CanUseEX()) return;

            bool ducking = h.cState.onGround && h.vertical_input < -0.5f;
            Vector2 dir = Aim(h);
            Vector3 pos;
            if (ducking)
            {
                pos = h.transform.position + new Vector3(dir.x * 0.40f, -0.28f, -0.03f);
            }
            else if (Mathf.Abs(dir.y) < 0.2f)
            {
                pos = h.transform.position + new Vector3(dir.x * 0.35f, -0.02f, -0.03f);
            }
            else
            {
                pos = h.transform.position + new Vector3(dir.x * 0.35f, 0.15f + dir.y * 0.20f, -0.03f);
            }

            float k = MotionScale;
            int activeBefore = Pool.ActiveCount;
            switch (weapon)
            {
                case Weapon.Spread:
                    // Spread EX: 8-way radial blast (360 degrees, 45 degree intervals)
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f * Mathf.Deg2Rad;
                        Vector2 blastDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(this, h, collider.bounds.center, blastDir, 4,
                            BallisticRules.SpreadExSpeedPixels * k, 18f, false, "Spread", true);
                    }
                    break;

                case Weapon.Chaser:
                    // Launch the previous orbit before placing its replacement.
                    Pool.ReleaseChaserOrbit(h);
                    float baseAngle = Mathf.Atan2(dir.y, dir.x);
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = baseAngle + (i * 90f * Mathf.Deg2Rad);
                        Vector2 swirlDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(this, h, collider.bounds.center, swirlDir, 7, BallisticRules.ChaserExSpeedPixels * k, 25f, false, "Chaser", true);
                    }
                    break;

                case Weapon.Roundabout:
                    // Roundabout EX: Jumbo Rebound (large piercing projectile)
                    CupheadBullet.Spawn(this, h, pos, dir, 5, 1000f * k, 30f, false, "Roundabout", true, 0.4f);
                    break;

                case Weapon.Lobber:
                    // Lobber EX: Kaboob heavy bouncing explosive orb
                    CupheadBullet.Spawn(this, h, pos, dir, 28, 1600f * k, 25f, false, "Lobber", true);
                    break;

                case Weapon.Charge:
                    // Radial Barrage applies once around the hero.
                    CupheadBullet.Spawn(this, h, collider.bounds.center, dir, 26, 0f, BallisticRules.ChargeExRadiusPixels * k,
                        false, "ChargeFull", true);
                    break;

                case Weapon.Crackshot:
                    // The P. Turret deploys, then fires separately from its anchored position.
                    CupheadBullet.Spawn(this, h, pos, dir, BallisticRules.TurretParryDamage, 950f * k, 25f, false, "Crackshot", true,
                        BallisticRules.CrackshotSplitPixels * k, BallisticRules.TurretProjectileSpeedPixels * k);
                    break;

                case Weapon.Converge:
                    CupheadBullet.Spawn(this, h, pos, dir, BallisticRules.ConvergeExDamage, 0f, 28f,
                        false, "Converge", true);
                    break;

                case Weapon.TwistUp:
                    // TwistUp EX: Cyclone Up ascending tornado
                    CupheadBullet.Spawn(this, h, pos, dir, 25, 1100f * k, 25f, false, "TwistUp", true);
                    break;

                case Weapon.Peashooter:
                default:
                    // Peashooter EX: Mega Peashot (high speed, 25 damage, multi-pierce)
                    CupheadBullet.Spawn(this, h, pos, dir, BallisticRules.PeashooterExMaxDamage,
                        BallisticRules.PeashooterExSpeedPixels * k, 30f, false, "Peashooter", true);
                    break;
            }

            if (Pool.ActiveCount == activeBefore || !Super.ConsumeEXCard()) return;
            AudioManager.PlayEX(WeaponNames[(int)weapon]);
            if (EnableDiagnostics.Value) Logger.LogInfo("CH_EX_TRIGGERED weapon=" + weapon + " cardsRemaining=" + Super.Cards);
        }

        internal void HandleAttackInput(HeroController h, bool isHeld)
        {
            if (!Applies(h)) return;

            bool eligible = h.acceptingInput && !h.controlReqlinquished && GameManager.instance != null &&
                            !GameManager.instance.isPaused && !h.cState.dead && !h.cState.transitioning &&
                            !h.cState.hazardDeath && !h.cState.hazardRespawning && !h.cState.casting &&
                            !h.cState.focusing && !h.cState.superDashing;

            if (!eligible)
            {
                charging = false;
                AudioManager.StopFiringLoop();
                return;
            }

            if (weapon == Weapon.Charge)
            {
                if (isHeld)
                {
                    lastHeld = Time.time;
                    if (!charging)
                    {
                        charging = true;
                        chargeStarted = Time.time;
                        AudioManager.StartCharge();
                    }
                    else if (Time.time - chargeStarted >= 1.0f)
                    {
                        AudioManager.ChargeReady();
                    }
                }
                else if (charging)
                {
                    charging = false;
                    chargeDuration = Time.time - chargeStarted;
                    chargeRelease = true;
                    try { TryShoot(h); }
                    finally { chargeRelease = false; }
                }
                return;
            }

            if (isHeld)
            {
                lastHeld = Time.time;
                TryShoot(h);
            }
            else
            {
                AudioManager.StopFiringLoop();
            }
        }

        internal void MotionLog(string detail) { Logger.LogInfo("CH_MOTION " + detail); }
        internal void ParryLog(string detail) { if (EnableDiagnostics.Value) Logger.LogInfo("CH_PARRY " + detail); }
        internal void LogVisual(string detail) { Logger.LogInfo("CH_VISUAL " + detail); }
        internal void LogSuper(string detail) { Logger.LogInfo("CH_SUPER " + detail); }
        internal void LogProjectile(string detail) { if (EnableDiagnostics.Value) Logger.LogInfo("CH_PROJECTILE " + detail); }
        internal void LogHit(string target, int before, string after, string weaponName)
        {
            if (EnableDiagnostics.Value) Logger.LogInfo("CH_HIT " + target + " weapon=" + weaponName + " hp=" + before + "->" + after);
        }

        internal void BlockCharge(HeroController h)
        {
            ChargeTimer(h) = 0f;
        }

        private void CheckScene()
        {
            Scene current = UnitySceneManager.GetActiveScene();
            if (current.handle == lastScene.handle) return;
            Super?.CancelSuper("scene changed");
            charging = false;
            AudioManager.StopFiringLoop();
            if (Pool != null) Pool.DespawnAll();
            if (FXPool != null) FXPool.DespawnAll();
            if (Parry != null) Parry.ResetScene();
            if (Charms != null) Charms.ResetScene();
            if (Active && EnableDiagnostics.Value) Logger.LogInfo("CH_SCENE " + lastScene.name + " -> " + current.name);
            lastScene = current;
        }

        internal void Fail(Exception e)
        {
            Logger.LogError("CH_RUNTIME_FAILED: " + e);
            DisableMode("runtime error");
        }

        internal void Log(string msg)
        {
            Logger.LogInfo(msg);
        }

        internal void OnHeroSpawned(HeroController h)
        {
            if (h == null || !ready || !isActiveAndEnabled) return;
            Attach(h);
            Active = true;
            Logger.LogInfo("CH_HERO_SPAWNED_ATTACH " + h.name);
        }

        private void DisableMode(string why)
        {
            Parry?.CancelHitStop();
            Super?.CancelSuper(why);
            Super = null;
            Charms?.ReleaseHealthBonus();
            Active = false;
            charging = false;
            AudioManager.StopFiringLoop();
            if (Pool != null) Pool.DespawnAll();
            if (FXPool != null) FXPool.DespawnAll();
            if (Visual != null) Visual.Dispose();
            Visual = null;
            Parry = null;
            Inputs = null;
            if (UI != null) { Destroy(UI); UI = null; }
            hero = null;
            Logger.LogInfo("CH_DISABLED " + why);
        }

        private void OnDisable()
        {
            if (Active) DisableMode("plugin disabled");
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Parry?.CancelHitStop();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Parry?.CancelHitStop();
        }

        private void OnApplicationQuit()
        {
            ready = false;
            if (Active) DisableMode("application quit");
        }

        private void OnDestroy()
        {
            ready = false;
            DisableMode("plugin unload");
            if (harmony != null) harmony.UnpatchSelf();
            if (Pool != null) { Pool.Dispose(); Pool = null; }
            if (FXPool != null) { FXPool.Dispose(); FXPool = null; }
            if (Audio != null) { Audio.Dispose(); Audio = null; }
            if (Atlas != null) { Atlas.Dispose(); Atlas = null; }
            Instance = null;
        }
    }

    [HarmonyPatch(typeof(HeroController), "Start")]
    internal static class HeroStartPatch
    {
        private static void Postfix(HeroController __instance)
        {
            try
            {
                if (ModEntry.Instance != null && ModEntry.Instance.AutoActivate.Value && !ModEntry.Instance.manuallyDisabled)
                {
                    ModEntry.Instance.OnHeroSpawned(__instance);
                }
            }
            catch (Exception error) { ModEntry.Instance?.Fail(error); }
        }
    }

    [HarmonyPatch(typeof(HeroController), "SceneInit")]
    internal static class HeroSceneInitPatch
    {
        private static void Postfix(HeroController __instance)
        {
            try
            {
                if (ModEntry.Instance != null && ModEntry.Instance.AutoActivate.Value && !ModEntry.Instance.manuallyDisabled)
                {
                    ModEntry.Instance.OnHeroSpawned(__instance);
                }
            }
            catch (Exception error) { ModEntry.Instance?.Fail(error); }
        }
    }

    [HarmonyPatch(typeof(HeroController), "EnableRenderer")]
    internal static class HeroEnableRendererPatch
    {
        private static void Postfix(HeroController __instance)
        {
            try
            {
                if (ModEntry.Applies(__instance))
                {
                    var mr = __instance.GetComponent<MeshRenderer>();
                    if (mr != null) mr.forceRenderingOff = true;
                }
            }
            catch { }
        }
    }

}
