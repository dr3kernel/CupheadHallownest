using System;
using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CupheadHallownest
{
    [BepInPlugin(Id, "Cuphead Hallownest - Unified Integration", "1.4.0")]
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
        internal ConfigEntry<float> SpatialScale;
        internal ConfigEntry<int> DamageConfig;
        internal ConfigEntry<float> SpeedConfig, RangeConfig, IntervalConfig;

        internal bool manuallyDisabled = false;

        private float lastShot = -100f;
        private float lastHeld = -100f;
        internal bool Shooting => Time.time - lastHeld < 0.0833f || Time.time - lastShot < 0.0833f;
        internal float LastShot => lastShot;
        internal Vector2 LastShotDirection { get; private set; }
        internal bool IsAimLocked { get; private set; }

        internal float MotionScale => Mathf.Clamp(SpatialScale.Value, 0.005f, 0.05f);
        internal float VisualScale => ScaleSystem.BaseVisualScale * Mathf.Clamp(VisualSize.Value, 0.25f, 4.0f);

        private HeroController hero;
        private Harmony harmony;
        private float nextShot;
        private int shots;
        private bool ready;
        private string lastScene;
        private bool slot3AutoTriggered = false;

        public enum Weapon { Peashooter, Spread, Chaser, Roundabout, Lobber, Charge, Crackshot, Converge, TwistUp }
        private Weapon weapon = Weapon.Peashooter;
        public Weapon CurrentWeapon => weapon;

        private bool charging, chargeRelease;
        private float chargeStarted, chargeDuration;
        private int roundaboutIndex;

        private static readonly FieldInfo Gameplay = AccessTools.Field(typeof(HeroController), "isGameplayScene");
        internal static readonly FieldInfo InputHandlerField = AccessTools.Field(typeof(HeroController), "inputHandler");
        private static readonly FieldInfo Queue = AccessTools.Field(typeof(HeroController), "attackQueuing");
        private static readonly MethodInfo CanAttack = AccessTools.Method(typeof(HeroController), "CanAttack", Type.EmptyTypes);
        private static readonly FieldInfo ChargeTimer = AccessTools.Field(typeof(HeroController), "nailChargeTimer");

        private void Awake()
        {
            Instance = this;
            try
            {
                SpatialScale = Config.Bind("OriginalCombat", "UnitsPerPixel", ScaleSystem.StandardMotionScale, "Spatial conversion scale from Cuphead pixels to Hollow Knight units (1/55 = 0.01818182).");
                AutoActivate = Config.Bind("General", "AutoActivate", true, "Automatically replace the Knight with Cuphead when entering gameplay.");
                SourceMovement = Config.Bind("Movement", "SourceProfile", true, "Use authentic Cuphead run (14.9 un/s) and dash (29.1 un/s).");
                SourceJumpHold = Config.Bind("Movement", "SourceJumpHold", false, "Experimental jump hold.");
                VisualSize = Config.Bind("OriginalVisual", "SizeMultiplier", 1f, "Scale multiplier for Cuphead sprite visual.");
                VisualY = Config.Bind("OriginalVisual", "VerticalOffset", 0f, "Vertical offset in world units.");
                EnableHUD = Config.Bind("UI", "EnableHUD", true, "Show on-screen Cuphead weapon and card status.");
                EnableDiagnostics = Config.Bind("Debug", "EnableDiagnostics", false, "Enable verbose projectile and hit logs in console.");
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
                Logger.LogInfo("CH_BULLET_POOL_READY");

                // 5. Initialize Charm Manager
                Charms = new CharmManager(this);
                Logger.LogInfo("CH_CHARMS_READY");

                // 6. Harmony Patches
                harmony = new Harmony(Id);
                harmony.PatchAll(typeof(ModEntry).Assembly);

                lastScene = global::UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                ready = true;
                Logger.LogInfo("CH_READY v1.4.0 | CupheadHallownest v1.4-RC fully loaded.");
            }
            catch (Exception e)
            {
                if (harmony != null) harmony.UnpatchSelf();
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
                    if (candidate == null || !(bool)Gameplay.GetValue(candidate) || !candidate.acceptingInput ||
                        candidate.cState == null || candidate.cState.dead || candidate.controlReqlinquished ||
                        GameManager.instance == null || GameManager.instance.isPaused)
                    {
                        Logger.LogWarning("CH_ENABLE_REFUSED: Please enter gameplay and stand still.");
                        return;
                    }
                    Attach(candidate);
                    Active = true;
                    Logger.LogInfo("CH_ENABLED_V1.3.0 | Cuphead classic mode active!");
                }

                // F10: Automated New Game Test in Profile 3
                if (Input.GetKeyDown(KeyCode.F10))
                {
                    if (GameManager.instance != null)
                    {
                        Logger.LogInfo("CH_TRIGGER_SLOT3_START");
                        GameManager.instance.profileID = 3;
                        GameManager.instance.StartNewGame(false, false);
                    }
                }

                // Automation hook: auto start Slot 3 if trigger file exists in Menu_Title
                if (!slot3AutoTriggered && GameManager.instance != null)
                {
                    string sceneName = global::UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                    if (sceneName == "Menu_Title")
                    {
                        string triggerFile = Path.Combine(Paths.GameRootPath, "auto_start_slot3.txt");
                        if (File.Exists(triggerFile))
                        {
                            slot3AutoTriggered = true;
                            try { File.Delete(triggerFile); } catch { }
                            Logger.LogInfo("CH_AUTO_TRIGGER_SLOT3_START in Menu_Title");
                            GameManager.instance.profileID = 3;
                            GameManager.instance.StartNewGame(false, false);
                        }
                    }
                }

                // Autonomous activation on gameplay load (instant visual binding from frame 0)
                if (!Active && AutoActivate.Value && !manuallyDisabled)
                {
                    var candidate = HeroController.SilentInstance;
                    if (candidate != null && candidate.cState != null && GameManager.instance != null &&
                        (Gameplay == null || (bool)Gameplay.GetValue(candidate)))
                    {
                        Attach(candidate);
                        Active = true;
                        Logger.LogInfo("CH_AUTO_ACTIVATED_UPDATE | Cuphead autonomous active from scene load!");
                    }
                }

                if (!Active) return;

                if (GameManager.instance != null && GameManager.instance.isPaused)
                {
                    AudioManager.StopFiringLoop();
                    charging = false;
                    return;
                }

                var current = HeroController.SilentInstance;
                if (current == null || !(bool)Gameplay.GetValue(current))
                {
                    DisableMode("left gameplay");
                    return;
                }
                if (current != hero) Attach(current);

                // Unified Input Layer (Mouse & Keyboard)
                if (Inputs != null)
                {
                    Inputs.PollInput();
                }

                // F6: Cycle Weapon forward
                if (Input.GetKeyDown(KeyCode.F6))
                {
                    CycleWeapon(true);
                }

                // F7: Cycle Super Art
                if (Input.GetKeyDown(KeyCode.F7) && Super != null)
                {
                    Super.CycleSuper();
                }

                // F9: Cycle Charm
                if (Input.GetKeyDown(KeyCode.F9) && Charms != null)
                {
                    Charms.CycleCharm();
                }

                // Tick passive charms (Coffee, Heart, etc.)
                if (Charms != null)
                {
                    Charms.Tick(current);
                }

                // Left Shift / Lock Aim stance
                IsAimLocked = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.LeftShift);

                // Keyboard EX / Super Art hotkey (X)
                if (Input.GetKeyDown(KeyCode.X))
                {
                    if (Super != null)
                    {
                        if (Super.CanUseSuper())
                        {
                            Super.TriggerSuper();
                        }
                        else if (Super.CanUseEX())
                        {
                            TriggerEXShot(hero);
                        }
                    }
                }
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
            if (weapon == Weapon.Charge && !chargeRelease) return;
            if (!Applies(h) || Time.time < nextShot || !h.acceptingInput || h.controlReqlinquished ||
                GameManager.instance == null || GameManager.instance.isPaused)
                return;

            var s = h.cState;
            if (s == null || s.transitioning || s.dead || s.hazardDeath || s.hazardRespawning ||
                s.casting || s.recoiling || s.recoilFrozen || s.superDashing || !(bool)CanAttack.Invoke(h, null))
                return;

            var collider = h.GetComponent<Collider2D>();
            if (collider == null) return;

            Vector2 dir = Aim(h);
            Vector3 pos = h.transform.position + new Vector3(dir.x * 0.35f, 0.15f + dir.y * 0.20f, -0.03f);

            float k = MotionScale;
            float cadence = 0.15f;
            float dmgMult = Charms != null ? Charms.GetDamageMultiplier() : 1.0f;

            switch (weapon)
            {
                case Weapon.Spread:
                    cadence = 0.13f;
                    for (int i = -2; i <= 2; i++)
                    {
                        int n = Mathf.Abs(i);
                        float factor = n == 0 ? 1f : n == 1 ? 0.5f : 0.75f;
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, i * 15f) * (Vector3)dir);
                        CupheadBullet.Spawn(this, h, pos, d, 2, 2250f * k * factor, (375f - 20f * n) * k, false, "Spread");
                    }
                    break;

                case Weapon.Chaser:
                    cadence = 0.15f;
                    Vector2 varied = (Vector2)(Quaternion.Euler(0, 0, UnityEngine.Random.Range(-5f, 5f)) * (Vector3)dir);
                    float homingSpeed = (1000f + UnityEngine.Random.Range(-100f, 100f)) * k;
                    CupheadBullet.Spawn(this, h, pos, varied, 3, homingSpeed, homingSpeed * 2.5f, true, "Chaser");
                    break;

                case Weapon.Roundabout:
                    cadence = 0.25f;
                    AudioManager.PlayWeaponFire("Roundabout");
                    float[] forward = { 550f, 450f, 520f, 480f };
                    float[] lateral = { 100f, 50f, 80f, 70f };
                    int index = roundaboutIndex++ % forward.Length;
                    CupheadBullet.Spawn(this, h, pos, dir, 9, 1400f * k, 30f, false, "Roundabout", false, forward[index] * k, lateral[index] * k);
                    break;

                case Weapon.Lobber:
                    cadence = 0.33f;
                    AudioManager.PlayWeaponFire("Lobber");
                    float lobAngle = Mathf.Abs(dir.y) < 0.1f ? 22.5f * Mathf.Sign(dir.x) :
                                     (dir.y < -0.1f && Mathf.Abs(dir.x) > 0.1f ? 10f * Mathf.Sign(dir.x) : 0f);
                    Vector2 lob = (Vector2)(Quaternion.Euler(0, 0, lobAngle) * (Vector3)dir);
                    CupheadBullet.Spawn(this, h, pos, lob, 12, 1200f * k, 30f, false, "Lobber");
                    break;

                case Weapon.Charge:
                    cadence = 0.25f;
                    bool full = chargeDuration >= 1f;
                    AudioManager.ReleaseCharge(full);
                    CupheadBullet.Spawn(this, h, pos, dir, full ? 46 : 6, (full ? 1300f : 1050f) * k, 30f, false, full ? "ChargeFull" : "Charge");
                    break;

                case Weapon.Crackshot:
                    cadence = 0.32f;
                    AudioManager.PlayWeaponFire("Crackshot");
                    CupheadBullet.Spawn(this, h, pos, dir, 11, 1050f * k, 30f, false, "Crackshot");
                    break;

                case Weapon.Converge:
                    cadence = 0.22f;
                    AudioManager.PlayWeaponFire("Converge");
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector2 d = (Vector2)(Quaternion.Euler(0, 0, i * 25f) * (Vector3)dir);
                        CupheadBullet.Spawn(this, h, pos, d, 3, 1800f * k, Mathf.Min(30f, (2000f - 20f * (i + 2)) * k), false, "Converge");
                    }
                    break;

                case Weapon.TwistUp:
                    cadence = 0.20f;
                    float[] horizontal = { 630f, 819f, 945f };
                    float[] ramp = { 1.08f, 0.81f, 0.945f };
                    float facingSign = h.cState.facingRight ? 1f : -1f;
                    for (int i = 0; i < 3; i++)
                    {
                        CupheadBullet.Spawn(this, h, pos, new Vector2(facingSign, 0), 2, horizontal[i] * k, 30f, false, "TwistUp", false, ramp[i]);
                    }
                    break;

                default: // Peashooter
                    cadence = 0.11f;
                    CupheadBullet.Spawn(this, h, pos, dir, 4, 2250f * k, 30f, false, "Peashooter");
                    break;
            }

            lastShot = Time.time;
            LastShotDirection = dir;
            nextShot = Time.time + cadence;
            Queue.SetValue(h, false);

            if (EnableDiagnostics.Value && (++shots <= 12 || shots % 25 == 0))
            {
                Logger.LogInfo("CH_SHOT count=" + shots + " weapon=" + weapon + " dir=" + dir);
            }
        }

        internal void TriggerEXShot(HeroController h)
        {
            if (Super == null || !Super.ConsumeEXCard()) return;

            var collider = h.GetComponent<Collider2D>();
            if (collider == null) return;

            Vector2 dir = Aim(h);
            Vector3 pos = h.transform.position + new Vector3(dir.x * 0.35f, 0.15f + dir.y * 0.20f, -0.03f);

            float k = MotionScale;
            float dmgMult = Charms != null ? Charms.GetDamageMultiplier() : 1.0f;
            AudioManager.PlayEX(weapon.ToString());

            switch (weapon)
            {
                case Weapon.Spread:
                    // Spread EX: 8-way radial blast (360 degrees, 45 degree intervals)
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f * Mathf.Deg2Rad;
                        Vector2 blastDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(this, h, pos, blastDir, 6, 1100f * k, 18f, false, "Spread", true);
                    }
                    break;

                case Weapon.Chaser:
                    // Chaser EX: 4 homing projectiles radiating outward
                    for (int i = 0; i < 4; i++)
                    {
                        float baseAngle = Mathf.Atan2(dir.y, dir.x);
                        float angle = baseAngle + (i * 90f * Mathf.Deg2Rad);
                        Vector2 swirlDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(this, h, pos, swirlDir, 7, 1300f * k, 25f, true, "Chaser", true);
                    }
                    break;

                case Weapon.Roundabout:
                    // Roundabout EX: Jumbo Rebound (large piercing projectile)
                    CupheadBullet.Spawn(this, h, pos, dir, 25, 1200f * k, 30f, false, "Roundabout", true, 0.4f);
                    break;

                case Weapon.Lobber:
                    // Lobber EX: Kaboob heavy bouncing explosive orb
                    CupheadBullet.Spawn(this, h, pos, dir, 36, 1100f * k, 25f, false, "Lobber", true);
                    break;

                case Weapon.Charge:
                    // Charge EX: Radical Charge explosive burst
                    CupheadBullet.Spawn(this, h, pos, dir, 26, 1400f * k, 25f, false, "ChargeFull", true);
                    break;

                case Weapon.Crackshot:
                    // Crackshot EX: P-Cutter heavy projectile
                    CupheadBullet.Spawn(this, h, pos, dir, 30, 950f * k, 25f, false, "Crackshot", true);
                    break;

                case Weapon.Converge:
                    // Converge EX: 3 large electro-bolts in wide formation
                    for (int i = -1; i <= 1; i++)
                    {
                        float baseAngle = Mathf.Atan2(dir.y, dir.x);
                        float angle = baseAngle + (i * 15f * Mathf.Deg2Rad);
                        Vector2 boltDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        CupheadBullet.Spawn(this, h, pos, boltDir, 9, 1600f * k, 28f, false, "Converge", true);
                    }
                    break;

                case Weapon.TwistUp:
                    // TwistUp EX: Cyclone Up ascending tornado
                    CupheadBullet.Spawn(this, h, pos, dir, 25, 1100f * k, 25f, false, "TwistUp", true);
                    break;

                case Weapon.Peashooter:
                default:
                    // Peashooter EX: Mega Peashot (high speed, 25 damage, multi-pierce)
                    CupheadBullet.Spawn(this, h, pos, dir, 25, 1600f * k, 30f, false, "Peashooter", true);
                    break;
            }

            if (EnableDiagnostics.Value) Logger.LogInfo("CH_EX_TRIGGERED weapon=" + weapon + " cardsRemaining=" + Super.Cards);
        }

        internal void HandleAttackInput(HeroController h, bool isHeld)
        {
            if (!Applies(h)) return;

            bool eligible = h.acceptingInput && !h.controlReqlinquished && GameManager.instance != null &&
                            !GameManager.instance.isPaused && !h.cState.dead && !h.cState.transitioning &&
                            !h.cState.hazardDeath && !h.cState.casting;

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
                if (weapon == Weapon.Peashooter || weapon == Weapon.Spread || weapon == Weapon.Chaser || weapon == Weapon.TwistUp)
                {
                    AudioManager.StartFiringLoop(weapon.ToString());
                }
                TryShoot(h);
            }
            else
            {
                AudioManager.StopFiringLoop();
            }
        }

        internal void PollAttack(HeroController h)
        {
            if (!Applies(h)) return;

            var handler = InputHandlerField != null ? InputHandlerField.GetValue(h) as InputHandler : null;
            if (handler == null || handler.inputActions == null) return;

            bool held = handler.inputActions.attack != null && handler.inputActions.attack.IsPressed;
            HandleAttackInput(h, held);
        }

        internal bool JumpPressed(HeroController h)
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Z)) return true;

            var handler = InputHandlerField != null ? InputHandlerField.GetValue(h) as InputHandler : null;
            if (handler == null || handler.inputActions == null) return false;

            return handler.inputActions.jump != null && handler.inputActions.jump.WasPressed;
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
            ChargeTimer.SetValue(h, 0f);
        }

        private void CheckScene()
        {
            string current = global::UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (current == lastScene) return;
            charging = false;
            AudioManager.StopFiringLoop();
            if (Pool != null) Pool.DespawnAll();
            if (Parry != null) Parry.ResetScene();
            if (Charms != null) Charms.ResetScene();
            if (Active && EnableDiagnostics.Value) Logger.LogInfo("CH_SCENE " + lastScene + " -> " + current);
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
            if (h == null) return;
            Attach(h);
            Active = true;
            Logger.LogInfo("CH_HERO_SPAWNED_ATTACH " + h.name);
        }

        private void DisableMode(string why)
        {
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

        private void OnDestroy()
        {
            DisableMode("plugin unload");
            if (harmony != null) harmony.UnpatchSelf();
            if (Atlas != null) { Atlas.Dispose(); Atlas = null; }
            if (Audio != null) { Audio.Dispose(); Audio = null; }
            if (Pool != null) { Pool.Dispose(); Pool = null; }
            if (FXPool != null) { FXPool.Dispose(); FXPool = null; }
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
            catch { }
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
            catch { }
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

    [HarmonyPatch(typeof(OpeningSequence), "Start")]
    internal static class OpeningSequencePatch
    {
        private static bool Prefix(OpeningSequence __instance, ref IEnumerator __result)
        {
            try
            {
                string trigger = Path.Combine(Paths.GameRootPath, "skip_opening_video.txt");
                if (File.Exists(trigger))
                {
                    try { File.Delete(trigger); } catch { }
                    if (ModEntry.Instance != null) ModEntry.Instance.Log("CH_FAST_SKIP_OPENING_SEQUENCE");
                    __result = FastStart(__instance);
                    return false;
                }
            }
            catch (Exception e)
            {
                if (ModEntry.Instance != null) ModEntry.Instance.Log("CH_OPENING_PATCH_EX: " + e.Message);
            }
            return true;
        }

        private static IEnumerator FastStart(OpeningSequence os)
        {
            if (GameManager.instance != null && GameManager.instance.ui != null)
            {
                GameManager.instance.ui.SetState(UIState.CUTSCENE);
            }
            AsyncOperation asyncKnightLoad = global::UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Knight_Pickup", global::UnityEngine.SceneManagement.LoadSceneMode.Additive);
            asyncKnightLoad.allowSceneActivation = true;
            yield return asyncKnightLoad;

            if (GameManager.instance != null)
            {
                GameManager.instance.OnWillActivateFirstLevel();
                GameManager.instance.nextSceneName = "Tutorial_01";
            }
            AsyncOperation asyncWorldLoad = global::UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Tutorial_01", global::UnityEngine.SceneManagement.LoadSceneMode.Single);
            asyncWorldLoad.allowSceneActivation = true;
            yield return asyncWorldLoad;

            if (GameManager.instance != null)
            {
                GameManager.instance.SetupSceneRefs(refreshTilemapInfo: true);
                GameManager.instance.BeginScene();
                GameManager.instance.OnNextLevelReady();
            }
            if (GameCameras.instance != null)
            {
                GameCameras.instance.EnableImageEffects(isGameplayLevel: true, isBloomForced: false);
            }
        }
    }
}