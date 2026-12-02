using System;
using System.IO;
#if !CUPHEAD_STATIC
using BepInEx;
#endif
#if !CUPHEAD_STATIC
using BepInEx.Configuration;
#endif
using GlobalEnums;
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;
using Scene = UnityEngine.SceneManagement.Scene;

namespace CupheadHallownest
{
#if !CUPHEAD_STATIC
    [BepInPlugin(Id, "Cuphead Hallownest - Unified Integration", PluginVersion.Value)]
#endif
#if CUPHEAD_STATIC
    public sealed class ModEntry : MonoBehaviour
#else
    public sealed class ModEntry : BaseUnityPlugin
#endif
    {
        public const string Id = "local.cuphead.hallownest";
        internal static ModEntry Instance;

        internal bool Active { get; private set; }
        internal OriginalAtlas Atlas;
        internal AnimationBank Animations;
        internal CupheadAudioSystem Audio;
        internal BulletPool Pool;
        internal VisualFXPool FXPool;
        internal CupheadEffectsSystem Effects;
        internal HollowKnightHostAdapter Host;
        internal CupheadSuperSystem Super;
        internal readonly SuperMeter Meter = new SuperMeter();
        internal AttackContact SuperContact;
        internal ParryBridge Parry;
        internal CupheadAnimationSystem Visual;
        internal CupheadInputController Inputs;
        private EquipmentPanel equipment;
        internal bool EquipmentCapturesInput => equipment?.CapturesInput == true;
        internal bool EquipmentCapturesMovement => equipment?.CapturesMovement == true;
        internal UIManager UI;
        internal CupheadCharmSystem Charms;

        internal ConfigEntry<float> VisualSize, VisualY, ParryRadiusWorld;
        internal ConfigEntry<ParryGeometryProfile> ParryGeometryMode;
        internal ConfigEntry<ParryAuraVariant> ParryAura;
        internal ConfigEntry<bool> HighlightParryTargets;
        internal ConfigEntry<bool> SourceMovement, SourceJumpHold, OriginGravity, TraceOriginFrames;
        internal ConfigEntry<VerticalMotionProfile> VerticalPhysicsProfile;
        internal bool UsesCupheadVerticalPhysics => VerticalPhysicsProfile?.Value == VerticalMotionProfile.Cuphead;
        internal bool UsesHybridVerticalPhysics => VerticalPhysicsProfile?.Value == VerticalMotionProfile.Hybrid;
        internal ConfigEntry<bool> AutoActivate;
        internal ConfigEntry<bool> EnableDiagnostics;
        internal ConfigEntry<bool> EnableHUD;
        internal ConfigEntry<HudPresentationStyle> HudStyle;
        internal ConfigEntry<bool> ClassicHUD;
        internal ConfigEntry<bool> SuppressNativeHUD;
        internal ConfigEntry<bool> ShowSoulStatus;
        internal ConfigEntry<string> HudAssetDirectory;
        internal string AssetRoot { get; private set; }
        internal ConfigEntry<KeyCode> CupheadGamepadModifier;
        internal ConfigEntry<float> SpatialScale;
        internal ConfigEntry<bool> UseOriginalChargeDamage;
        internal ConfigEntry<bool> UnrestrictedCombat;
        internal ConfigEntry<WeaponDamageProfile> DamageProfile;
        private ConfigEntry<string> keyboardLayout;
        internal ConfigEntry<bool> UseAlternativeWASD;
        internal ConfigEntry<bool> AimLockToggle;
        internal ConfigEntry<KeyCode> ShootAltKey;
        internal ConfigEntry<bool> EnableNumPadUpLeft;
        internal ConfigEntry<bool> ShowPerformance;
        private readonly ActivationGate activation = new ActivationGate();
        private bool CanAutoAttach => activation.CanAttach(ready, AutoActivate?.Value == true);

        internal CupheadWeaponSystem Weapons { get; private set; }
        internal bool Shooting => Weapons?.Shooting == true;
        internal bool IsAimLocked => Inputs != null && Inputs.IsAimLocked;

        internal float MotionScale => Mathf.Clamp(SpatialScale.Value, 0.005f, 0.05f);
        internal float VisualScale => ScaleSystem.BaseVisualScale * Mathf.Clamp(VisualSize.Value, 0.25f, 4.0f);

        private HeroController hero;
#if CUPHEAD_STATIC
        internal readonly ConfigFile Config = new ConfigFile();
        private static readonly StaticLog Logger = new StaticLog();
#else
        private Harmony harmony;
#endif
        private bool ready, wasPaused;
        private Scene lastScene;
        private ConfigEntry<bool> traceManualCombat;
        private readonly TraceBudget emissionSamples = new TraceBudget(96);
        private readonly TraceBudget projectileSamples = new TraceBudget(512);
        private readonly TraceBudget contactSamples = new TraceBudget(144);
        private readonly TraceBudget parrySamples = new TraceBudget(64);

        public enum Weapon { Peashooter, Spread, Chaser, Roundabout, Lobber, Charge, Crackshot, Converge, TwistUp }
        public Weapon CurrentWeapon => Weapons?.CurrentWeapon ?? Weapon.Peashooter;
        internal Weapon EquippedWeaponA => equipment != null ? equipment.WeaponA : CurrentWeapon;
        internal Weapon EquippedWeaponB => equipment != null ? equipment.WeaponB : Weapon.Spread;
        internal bool IsUsingWeaponB => equipment?.IsUsingWeaponB == true;
        private HeroController respawnHero;
        private int respawnSceneHandle;
        private bool respawnEntryComplete;

#if CUPHEAD_STATIC
        private static readonly Func<HeroController, bool> Gameplay = h => h.isGameplayScene;
        private static ref float ChargeTimer(HeroController h) => ref h.nailChargeTimer;
#else
        private static readonly AccessTools.FieldRef<HeroController, bool> Gameplay =
            AccessTools.FieldRefAccess<HeroController, bool>("isGameplayScene");
        private static readonly AccessTools.FieldRef<HeroController, float> ChargeTimer =
            AccessTools.FieldRefAccess<HeroController, float>("nailChargeTimer");
#endif

        private void Awake()
        {
            Instance = this;
            try
            {
#if CUPHEAD_STATIC
                Config.LoadDefaults();
#endif
                SpatialScale = Config.Bind("OriginalCombat", "UnitsPerPixel", ScaleSystem.StandardMotionScale, "Spatial conversion scale from Cuphead pixels to Hollow Knight units (1/55 = 0.01818182).");
                DamageProfile = Config.Bind("OriginalCombat", "DamageProfile", WeaponDamageProfile.HallownestBalanced,
                    "Use original Cuphead weapon damage or retain the Hallownest campaign calibration.");
                keyboardLayout = Config.Bind("Controls", "KeyboardLayout", "Z,X,C,V,B,A,LeftShift,Tab",
                    "Comma-separated keys for Jump, Shoot, Dash, EX, Super, Heal, Aim Lock, Swap. F1/F2 and arrows are reserved.");
                UseAlternativeWASD = Config.Bind("Controls", "UseAlternativeWASD", false,
                    "Enable anti-ghosting WASD 8-way directional aiming (pairs cleanly with Space/J/K/L on keyboards where Z+X+Up+Left hardware-ghosts).");
                AimLockToggle = Config.Bind("Controls", "AimLockToggle", false,
                    "Toggle Aim Lock on key press instead of holding LeftControl/Shift, reducing simultaneous keys to 3 (Up+Left+X) while preserving traditional hold mode when false.");
                ShootAltKey = Config.Bind("Controls", "ShootAltKey", KeyCode.None,
                    "Optional alternate Shoot key (e.g. J) for keyboards whose matrix blocks X+Up+Left simultaneously. Preserves X and all arrow keys.");
                EnableNumPadUpLeft = Config.Bind("Controls", "EnableNumPadUpLeft", false,
                    "Allow NumPad7 (Keypad7) to aim upper-left while physically held, preserving all arrow keys and controls.");
                ShowPerformance = Config.Bind("Diagnostics", "ShowPerformance", false, "Show FPS, frame time and active projectiles.");
                UseOriginalChargeDamage = Config.Bind("OriginalCombat", "UseOriginalChargeDamage", false,
                    "Use the recovered integer Charge damages (6 and 46) instead of the Hallownest calibration (4 and 28).");
                UnrestrictedCombat = Config.Bind("OriginalCombat", "UnrestrictedCombat", false,
                    "Allow Cuphead shots to fire in any direction and pass through terrain obstacles to hit enemies and destructibles (including barrels), while preserving deduplication, range and Lobber floor bounces.");
                AutoActivate = Config.Bind("General", "AutoActivate", true, "Automatically replace the Knight with Cuphead when entering gameplay.");
                SourceMovement = Config.Bind("Movement", "SourceProfile", true, "Use the Athena motion profile (at 1/55 scale: run 8.91 un/s and dash 20.0 un/s).");
                VerticalPhysicsProfile = Config.Bind("Movement", "VerticalPhysicsProfile", VerticalMotionProfile.Hybrid,
                    "Vertical jump and fall profile: Native (Knight), Hybrid (native jump ascent + dynamic Cuphead descent, default), or Cuphead (full Cuphead vertical physics).");
                SourceJumpHold = Config.Bind("Movement", "SourceJumpHold", false, "Legacy setting superseded by VerticalPhysicsProfile = Cuphead.");
                OriginGravity = Config.Bind("Movement", "OriginGravity", false, "Legacy setting superseded by VerticalPhysicsProfile = Cuphead.");
                TraceOriginFrames = Config.Bind("Debug", "TraceOriginFrames", false, "Record each physics/render frame in the verification build.");
                ParryRadiusWorld = Config.Bind("Combat", "ParryRadiusWorld", 1.60f,
                    "World-space radius for Hollow Knight progression pogo targets.");
                ParryGeometryMode = Config.Bind("Combat", "ParryGeometry", ParryGeometryProfile.OriginWithProgression,
                    "OriginWithProgression and Compatibility widen reach only for native progression pogo. Original uses visual geometry for every target.");
                HighlightParryTargets = Config.Bind("OriginalVisual", "HighlightParryTargets", false,
                    "Show a pooled preview on a reachable candidate during airborne play.");
                ParryAura = Config.Bind("OriginalVisual", "ParryAuraVariant", ParryAuraVariant.Composite,
                    "Composite layers A and B together. Disabled keeps the aura off. Existing A/B values now enable the composite.");
                VisualSize = Config.Bind("OriginalVisual", "SizeMultiplier", 1f, "Scale multiplier for Cuphead sprite visual.");
                VisualY = Config.Bind("OriginalVisual", "VerticalOffset", 0f, "Vertical offset in world units.");
                EnableHUD = Config.Bind("UI", "EnableHUD", true, "Show on-screen Cuphead weapon and card status.");
                HudStyle = Config.Bind("UI", "HudStyle", HudPresentationStyle.Hallownest,
                    "HUD visual presentation: Hallownest (integrated Hollow Knight aesthetic, default), Classic (Cuphead bottom-left plaque), or Legacy (previous upper-left row).");
                ClassicHUD = Config.Bind("UI", "ClassicHUD", true,
                    "Legacy toggle preserved for compatibility. Use UI.HudStyle = Classic or Legacy to switch presentation.");
                SuppressNativeHUD = Config.Bind("UI", "SuppressNativeHUD", true,
                    "Replace native HP, Soul and Geo renderers when the Cuphead HUD can present their information.");
                ShowSoulStatus = Config.Bind("UI", "ShowSoulStatus", false,
                    "Show an optional Soul and reserve readout near the Cuphead cards. The native Orb remains visible.");
                HudAssetDirectory = Config.Bind("UI", "HudAssetDirectory", "",
                    "Local directory of extracted HUD sprites. Empty uses the hud subdirectory of asset-root.txt. Relative paths use the same asset root.");
                traceManualCombat = Config.Bind("Debug", "TraceManualCombat", false,
                    "Write bounded observations to the normal plugin log. Does not automate inputs or access save files.");
                EnableDiagnostics = Config.Bind("Debug", "EnableDiagnostics", false, "Enable verbose projectile and hit logs in console.");
                CupheadGamepadModifier = Config.Bind("Input", "CupheadGamepadModifier", KeyCode.JoystickButton9,
                    "Hold this button with Cast, Dream Nail or Super Dash to use the Cuphead action after unlocking the native ability.");

#if CUPHEAD_STATIC
                AssetRoot = "CupheadHallownest";
#else
                var pluginFolder = Path.Combine(Paths.PluginPath, "CupheadHallownest");
                AssetRoot = File.ReadAllText(Path.Combine(pluginFolder, "asset-root.txt")).Trim();
#endif

                // 1. Initialize Asset Atlas
                Atlas = new OriginalAtlas(AssetRoot);
                Logger.LogInfo("CH_ATLAS_LOADED sprites=" + Atlas.Count);

                // 2. Initialize Audio Manager (with 173 pre-decoded in-memory clips)
                Audio = new CupheadAudioSystem(AssetRoot);
                Logger.LogInfo("CH_AUDIO_LOADED");
                string missingParryClips = Audio.MissingParryClips();
                if (!string.IsNullOrEmpty(missingParryClips)) Logger.LogWarning("CH_PARRY_AUDIO " + missingParryClips);

                // 3. Initialize Animation Bank
                Animations = new AnimationBank(Atlas);
                Logger.LogInfo("CH_ANIMATIONS_LOADED clips=" + Animations.Count);
                if (!string.IsNullOrEmpty(Animations.ParrySpriteDiagnostic))
                    Logger.LogWarning("CH_PARRY_SPRITES " + Animations.ParrySpriteDiagnostic);

                // 4. Initialize Object Pools for Projectiles and Visual FX
                Pool = new BulletPool();
                FXPool = new VisualFXPool();
                Weapons = new CupheadWeaponSystem(this);
                Effects = new CupheadEffectsSystem(Atlas, FXPool);
                if (!string.IsNullOrEmpty(Effects.MissingParryAssets))
                    Logger.LogWarning("CH_PARRY_FX " + Effects.MissingParryAssets);
                var contact = new GameObject("CH_SuperContact");
                contact.transform.SetParent(transform, false);
                SuperContact = new AttackContact(contact);
                CupheadCombatSystem.PrepareNativeContracts();
                Logger.LogInfo("CH_BULLET_POOL_READY");

                // 5. Initialize Charm Manager
                Charms = new CupheadCharmSystem(this);
                Logger.LogInfo("CH_CHARMS_READY");

                UI = gameObject.GetComponent<UIManager>();
                if (UI == null) UI = gameObject.AddComponent<UIManager>();
                UI.Init(this);
                equipment = gameObject.AddComponent<EquipmentPanel>();
                equipment.Init(this);

#if !CUPHEAD_STATIC
                // 6. Harmony Patches
                harmony = new Harmony(Id);
                harmony.PatchAll(typeof(ModEntry).Assembly);
#endif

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
                if (UI != null) TryCleanup(UI.ReleaseAssets);
#if !CUPHEAD_STATIC
                if (harmony != null) harmony.UnpatchSelf();
#endif
                if (Pool != null) { Pool.Dispose(); Pool = null; }
                Effects?.Dispose();
                Effects = null;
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
            if (!ready || activation.Faulted) return;
            try
            {
                CheckScene();

                // Autonomous permanent activation on gameplay load (instant visual binding from frame 0)
                if (!Active) OnHeroSpawned(HeroController.SilentInstance);

                if (!Active) return;
                Parry?.AdvanceHitStop();

                if (GameManager.instance != null && GameManager.instance.isPaused)
                {
                    if (!wasPaused) Parry?.CancelHitStop();
                    wasPaused = true;
                    Weapons.Suspend();
                    Host?.RestoreGravity();
                    return;
                }
                wasPaused = false;

                var current = HeroController.SilentInstance;
                if (current == null || (Gameplay != null && !Gameplay(current)))
                {
                    // A scene may temporarily have no HeroController although the
                    // same PlayerData will be rebound in the next room.
                    if (current != null) Meter.Clear();
                    DisableMode("left gameplay");
                    return;
                }
                if (current != hero) Attach(current);
                if (respawnEntryComplete)
                {
                    if (respawnHero == current && respawnSceneHandle == lastScene.handle)
                        Visual?.QueueSaveLoadIntro();
                    respawnHero = null;
                    respawnEntryComplete = false;
                }
                Meter.Bind(current.playerData);
                if (GameManager.instance != null) equipment?.Bind(GameManager.instance.profileID);
                equipment?.Poll();

                Inputs?.PollInput();

#if ATHENA_VERIFICATION
                if (Input.GetKeyDown(KeyCode.F6)) CycleWeapon(true);
                if (Input.GetKeyDown(KeyCode.F7)) Super?.CycleSuper();
                if (Input.GetKeyDown(KeyCode.F9)) Charms?.CycleCharm();
#endif
                Charms?.Tick(current);

            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public void CycleWeapon(bool forward = true) => Weapons?.CycleWeapon(forward);
        internal void SwapEquippedWeapon() => equipment?.Swap();

        private void Attach(HeroController h)
        {
            if (h == hero && Visual != null) return;
            UI?.RecoverForNewSession();
            Parry?.ResetScene();
            Host?.RestoreGravity();
            Super?.CancelSuper("hero changed");
            if (hero != null && hero != h)
            {
                Charms?.ReleaseHealthBonus();
                Pool?.DespawnAll();
                FXPool?.DespawnAll();
            }
            if (Visual != null) Visual.Dispose();
            hero = h;
            Host = new HollowKnightHostAdapter(this, h);
            if (ParryBridge.VerifyNativeContracts(out string missingParryContracts))
            {
                Parry = new ParryBridge(h, this);
            }
            else
            {
                Parry = null;
                Logger.LogError("CH_PARRY_DISABLED missing=" + missingParryContracts);
            }
            Inputs = new CupheadInputController(this, h);
            if (!Inputs.TryApplyKeyboardLayout(keyboardLayout.Value))
                Logger.LogWarning("CH_KEYBOARD_LAYOUT invalid or conflicting, using defaults");

            Super = h.gameObject.GetComponent<CupheadSuperSystem>();
            if (Super == null) Super = h.gameObject.AddComponent<CupheadSuperSystem>();
            Super.Init(this, h);

            Weapons.Reset();
            Visual = new CupheadAnimationSystem(hero, this);
            Logger.LogInfo("CH_HERO_BOUND " + h.name);
        }

        private void LateUpdate()
        {
            if (!Active || Visual == null) return;
            try
            {
                Visual.Tick();
                FXPool?.UpdateParryAttachments();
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
            return Instance?.Inputs?.ReadAim().Direction ?? (h?.cState?.facingRight == false ? Vector2.left : Vector2.right);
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

        internal void TraceEmission(string pose, int index, Sprite sprite, Vector3 muzzle, Vector2 direction, float pixels, bool presented)
        {
            if (!TraceAllowed(emissionSamples)) return;
            Logger.LogInfo(FormattableString.Invariant(
                $"ORIGIN_EMISSION scene={lastScene.name} frame={Time.frameCount} pose={pose} index={index} presented={presented} sprite={sprite.name} ppu={sprite.pixelsPerUnit:F4} scalePerPixel={pixels:F5} pivotX={sprite.pivot.x:F2} pivotY={sprite.pivot.y:F2} muzzleX={muzzle.x:F4} muzzleY={muzzle.y:F4} aimX={direction.x:F3} aimY={direction.y:F3}"));
        }

        internal void TraceProjectile(int id, string stage, string weapon, bool ex, SpriteRenderer art, Vector3 position,
                                     Vector2 direction, int damage, float radius, float speed, float range)
        {
            if (!((traceManualCombat?.Value == true || EnableDiagnostics?.Value == true) && projectileSamples.TryTake())) return;
            var sprite = art != null ? art.sprite : null;
            Vector3 size = sprite != null ? sprite.bounds.size : Vector3.zero;
            Vector3 scale = art != null ? art.transform.lossyScale : Vector3.zero;
            Logger.LogInfo(FormattableString.Invariant(
                $"ORIGIN_PROJECTILE scene={lastScene.name} frame={Time.frameCount} time={Time.time:F4} id={id} stage={stage} weapon={weapon} ex={ex} x={position.x:F4} y={position.y:F4} aimX={direction.x:F3} aimY={direction.y:F3} width={Mathf.Abs(size.x * scale.x):F4} height={Mathf.Abs(size.y * scale.y):F4} damage={damage} radius={radius:F4} speed={speed:F3} range={range:F3} sprite={sprite?.name}"));
        }

        internal bool TryTraceContact() => TraceAllowed(contactSamples);

        internal void TraceParry(string phase, Vector2 center, Vector3 feet, float radius, float velocity, ParryTargetKind target, ParryReward reward)
        {
            if (!TraceAllowed(parrySamples)) return;
            Logger.LogInfo(FormattableString.Invariant(
                $"ORIGIN_PARRY scene={lastScene.name} frame={Time.frameCount} phase={phase} centerX={center.x:F4} centerY={center.y:F4} feetY={feet.y:F4} radius={radius:F4} velocityY={velocity:F4} native={target == ParryTargetKind.NativeShroom} target={target} heal={reward.Heal} meter={reward.Meter:F2} profile={ParryGeometryMode.Value}"));
        }

        internal void TraceParryFrame(string phase, int index, Sprite sprite, bool facingRight)
        {
            if (TraceAllowed(parrySamples))
                Logger.LogInfo(FormattableString.Invariant(
                    $"ORIGIN_PARRY_FRAME frame={Time.frameCount} real={Time.realtimeSinceStartupAsDouble:F5} phase={phase} index={index} sprite={sprite?.name} facingRight={facingRight}"));
        }

        private bool TraceAllowed(TraceBudget budget) => traceManualCombat?.Value == true && budget.TryTake();

        internal void BlockCharge(HeroController h)
        {
            ChargeTimer(h) = 0f;
        }

        private void CheckScene()
        {
            Scene current = UnitySceneManager.GetActiveScene();
            if (current.handle == lastScene.handle) return;
            equipment?.Close();
            if (respawnSceneHandle != current.handle)
            {
                respawnHero = null;
                respawnEntryComplete = false;
            }
            UI?.RecoverForNewSession();
            Super?.CancelSuper("scene changed");
            Host?.RestoreGravity();
            Weapons?.Reset();
            if (Pool != null) Pool.DespawnAll();
            if (FXPool != null) FXPool.DespawnAll();
            Parry?.ResetScene();
            Inputs?.ResetAimLock();
            Visual?.ResetScene();
            Charms?.ResetScene();
            if (Active && EnableDiagnostics.Value) Logger.LogInfo("CH_SCENE " + lastScene.name + " -> " + current.name);
            lastScene = current;
        }

        internal void Fail(Exception e)
        {
            if (!activation.TryFault()) return;
            Logger.LogError("CH_RUNTIME_FAILED: " + e);
            DisableMode("runtime error");
            if (UI != null) TryCleanup(UI.ReleaseAssets);
        }

        internal void Log(string msg)
        {
            Logger.LogInfo(msg);
        }

        internal void OnHeroSpawned(HeroController h)
        {
            if (!CanAutoAttach || !isActiveAndEnabled || h == null || h.cState == null ||
                GameManager.instance == null || (Gameplay != null && !Gameplay(h))) return;
            Attach(h);
            Active = true;
            Logger.LogInfo("CH_HERO_SPAWNED_ATTACH " + h.name);
        }

        internal void TrackNativeRespawn(HeroController h)
        {
            if (!CanAutoAttach || !isActiveAndEnabled) return;
            respawnHero = h;
            respawnSceneHandle = UnitySceneManager.GetActiveScene().handle;
            respawnEntryComplete = false;
        }

        internal void OnNativeEntryComplete(HeroController h)
        {
            if (respawnHero == h && respawnSceneHandle == UnitySceneManager.GetActiveScene().handle)
                respawnEntryComplete = true;
        }

        private void DisableMode(string why)
        {
            equipment?.Close();
            Active = false;
            respawnHero = null;
            respawnEntryComplete = false;
            wasPaused = false;
            if (UI != null) TryCleanup(UI.ResetNativeHud);
            if (Parry != null) TryCleanup(Parry.CancelHitStop);
            if (Host != null) TryCleanup(Host.RestoreGravity);
            if (Super != null) TryCleanup(() => Super.CancelSuper(why));
            Super = null;
            if (Charms != null) TryCleanup(Charms.ReleaseHealthBonus);
            if (Weapons != null) TryCleanup(Weapons.Reset);
            if (Pool != null) TryCleanup(Pool.DespawnAll);
            if (FXPool != null) TryCleanup(FXPool.DespawnAll);
            if (Visual != null) TryCleanup(Visual.Dispose);
            Visual = null;
            Parry = null;
            Inputs = null;
            Host = null;
            hero = null;
            Logger.LogInfo("CH_DISABLED " + why);
        }

        private void TryCleanup(Action cleanup)
        {
            try { cleanup(); }
            catch (Exception error) { Logger.LogError("CH_CLEANUP_FAILED: " + error); }
        }

        private void OnDisable()
        {
            if (Active) DisableMode("plugin disabled");
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SuspendApplicationMode();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SuspendApplicationMode();
        }

        private void SuspendApplicationMode()
        {
            Parry?.CancelHitStop();
            Inputs?.ResetAimLock();
            Host?.RestoreGravity();
            Weapons?.Suspend();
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
            Meter.Clear();
#if !CUPHEAD_STATIC
            if (harmony != null) harmony.UnpatchSelf();
#endif
            if (Pool != null) { Pool.Dispose(); Pool = null; }
            Effects?.Dispose();
            Effects = null;
            if (FXPool != null) { FXPool.Dispose(); FXPool = null; }
            if (Audio != null) { Audio.Dispose(); Audio = null; }
            if (Atlas != null) { Atlas.Dispose(); Atlas = null; }
            Instance = null;
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "Start")]
#endif
    internal static class HeroStartPatch
    {
        internal static void Postfix(HeroController __instance)
        {
            try
            {
                ModEntry.Instance?.OnHeroSpawned(__instance);
            }
            catch (Exception error) { ModEntry.Instance?.Fail(error); }
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "SceneInit")]
#endif
    internal static class HeroSceneInitPatch
    {
        internal static void Postfix(HeroController __instance)
        {
            try
            {
                ModEntry.Instance?.OnHeroSpawned(__instance);
            }
            catch (Exception error) { ModEntry.Instance?.Fail(error); }
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "EnableRenderer")]
#endif
    internal static class HeroEnableRendererPatch
    {
        private static float nextErrorLogAt;

        internal static void Postfix(HeroController __instance)
        {
            try
            {
                if (ModEntry.Applies(__instance))
                    ModEntry.Instance.Visual?.SuppressHostRenderer();
            }
            catch (Exception error)
            {
                if (Time.unscaledTime >= nextErrorLogAt)
                {
                    nextErrorLogAt = Time.unscaledTime + 5f;
                    ModEntry.Instance?.Log("CH_RENDERER_SUPPRESS_ERROR " + error.Message);
                }
            }
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "Respawn")]
#endif
    internal static class HeroRespawnIntroPatch
    {
        // Respawn returns an iterator. Native entry completes later when Unity runs it.
        internal static void Postfix(HeroController __instance)
        {
            ModEntry.Instance?.TrackNativeRespawn(__instance);
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "FinishedEnteringScene")]
#endif
    internal static class HeroEntryCompleteIntroPatch
    {
        internal static void Postfix(HeroController __instance)
        {
            ModEntry.Instance?.OnNativeEntryComplete(__instance);
        }
    }

}
