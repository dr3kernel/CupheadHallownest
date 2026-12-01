using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GlobalEnums
{
    public enum CollisionSide { Left }
    public enum HazardType { NON_HAZARD, SPIKES }
    public enum AttackDirection { Normal }
    public enum HeroSounds { JUMP, WALLJUMP, DASH, TAKE_HIT }
    public enum HeroTransitionState { WAITING_TO_TRANSITION, EXITING_SCENE, WAITING_TO_ENTER_LEVEL, ENTERING_SCENE, DROPPING_DOWN, WAITING }
    public enum GatePosition { other, top }
    public enum ActorStates { idle, hard_landing, no_input }
}

public enum AttackTypes { Nail, Spell }

public sealed class HealthManager : MonoBehaviour, IHitResponder
{
    public bool isDead, IsInvincible;
    public int hp = 500;
    public int Id;
    internal bool Evading { get; set; }
    internal Action OnHit { get; set; }
    internal Action<HitInstance> OnAttempt { get; set; }
    internal int? BlockedDirection { get; set; }
    public bool IsBlockingByDirection(int direction, AttackTypes type) =>
        IsInvincible && (!BlockedDirection.HasValue || BlockedDirection.Value == direction);
    public void Hit(HitInstance hit)
    {
        OnAttempt?.Invoke(hit);
        if (Evading || (IsBlockingByDirection(DirectionUtils.GetCardinalDirection(hit.Direction), hit.AttackType)
            && !hit.IgnoreInvulnerable)) return;
        hp -= hit.DamageDealt;
        CupheadHallownest.FixtureCombat.Hits.Add((Id, hit.DamageDealt, hit.AttackType));
        OnHit?.Invoke();
    }
}

public interface IHitResponder { void Hit(HitInstance hit); }

public struct HitInstance
{
    public int DamageDealt;
    public AttackTypes AttackType;
    public GameObject Source;
    public float Direction, MagnitudeMultiplier, Multiplier;
    public bool CircleDirection, IgnoreInvulnerable;
}

public sealed class Breakable : MonoBehaviour, IHitResponder
{
    public bool isBroken;
    internal bool RefuseHit { get; set; }
    public void Hit(HitInstance hit) { if (!RefuseHit) isBroken = true; }
}
public sealed class BreakablePole : MonoBehaviour { }
public sealed class BreakableObject : MonoBehaviour { }
public sealed class BreakablePoleSimple : MonoBehaviour { }
public sealed class BreakableInfectedVine : MonoBehaviour { }
public sealed class VinePlatformCut : MonoBehaviour { }
public sealed class BridgeLever : MonoBehaviour { }
public sealed class GeoRock : MonoBehaviour { }
public sealed class EnemyDeathEffects : MonoBehaviour { }
public sealed class NonBouncer : MonoBehaviour { public bool active; }
public sealed class DamageHero : MonoBehaviour
{
    public int damageDealt = 1, hazardType = (int)GlobalEnums.HazardType.SPIKES;
    public bool resetOnEnable;
}
public sealed class BounceShroom : MonoBehaviour
{
    public bool active;
    public void BounceLarge(bool _) { }
}
public static class DirectionUtils
{
    public static int GetCardinalDirection(float degrees) => (int)((degrees + 45f) / 90f) % 4;
}

public sealed class CameraController : MonoBehaviour
{
    public enum CameraMode { FROZEN, FOLLOWING, LOCKED, PANNING, FADEOUT, FADEIN, PREVIOUS }
    public CameraMode mode = CameraMode.FOLLOWING;
    public float dampTimeY = 0.25f;
    public float dampTimeFalling = 0.08f;
    public float maxVelocity = 12f;
    public float maxVelocityFalling = 25f;
    public float maxVelocityCurrent = 12f;
    public void LateUpdate() { }
}

public sealed class GameManager
{
    public static GameManager instance;
    public bool isPaused;
    public bool RespawningHero;
    public bool IsInSceneTransition;
    public bool IsLoadingSceneTransition;
}

public static class TimeController { public static float GenericTimeScale = 1f; }

public sealed class HeroAudioController : MonoBehaviour { }
public sealed class HeroAnimationController : MonoBehaviour
{
    public AnimationFixture animator;
    public sealed class AnimationFixture { public AnimationClipFixture CurrentClip; public int CurrentFrame; }
    public sealed class AnimationClipFixture { public string name; public int[] frames = new int[8]; }
}

public sealed class HeroController : MonoBehaviour
{
    public bool acceptingInput = true, controlReqlinquished;
    public void RegainControl() { controlReqlinquished = false; }
    public void StartAnimationControl() { }
    public void AcceptInput() { acceptingInput = true; }
    public bool CanFocus() => cState.onGround && acceptingInput && !controlReqlinquished;
    public void TakeMP(int amount) { playerData.MPCharge -= amount; }
    public void AddHealth(int amount) { playerData.health += amount; }
    public HeroControllerStates cState = new HeroControllerStates();
    public PlayerState playerData = new PlayerState();
    public InputHandler inputHandler = new InputHandler();
    public readonly Collider2D Body;
    public readonly HeroAnimationController animCtrl;
    public HeroController()
    {
        Body = gameObject.AddComponent<BoxCollider2D>();
        Body.bounds.extents = new Vector3(.5f, .75f, 0f);
        gameObject.AddComponent<MeshRenderer>();
        gameObject.AddComponent<Rigidbody2D>();
        animCtrl = gameObject.AddComponent<HeroAnimationController>();
        animCtrl.animator = new HeroAnimationController.AnimationFixture { CurrentClip = new HeroAnimationController.AnimationClipFixture { name = "Idle" } };
    }
    public GlobalEnums.HeroTransitionState transitionState;
    public GlobalEnums.GatePosition gatePosition;
    public GlobalEnums.ActorStates hero_state;
    public float move_input, vertical_input;
    public static HeroController SilentInstance => CupheadHallownest.ModEntry.Instance.Hero;
    public float RUN_SPEED = 8f, RUN_SPEED_CH = 10f, RUN_SPEED_CH_COMBO = 12f, WALK_SPEED = 5f;
    public float DASH_SPEED = 20f, DASH_TIME = .25f, JUMP_SPEED = 18f;
    public int JUMP_STEPS = 8, JUMP_STEPS_MIN = 3;
    public bool wallLocked, dashingDown, wallSlidingL, wallSlidingR, attackQueuing;
    public bool jumpQueuing, doubleJumpQueuing, airDashed;
    internal bool NativeJump { get; set; }
    internal bool NativeWallJump { get; set; }
    internal bool NativeDoubleJump { get; set; }
    private bool CanWallJump() => NativeWallJump;
    private bool CanJump() => NativeJump;
    private bool CanDoubleJump() => NativeDoubleJump;
    private void CancelDoubleJump() { cState.doubleJumping = false; }
    private void CancelBounce() { cState.bouncing = false; }
    public void CancelHeroJump() { cState.jumping = false; }
    public void Bounce() { cState.bouncing = true; }
    public void ResetAirMoves() { airDashed = false; }
    public float MAX_FALL_VELOCITY = 20f;
    public float dash_timer;
    public float dashCooldownTimer;
}

public sealed class HeroControllerStates
{
    public bool transitioning, dead, hazardDeath, hazardRespawning, casting, focusing,
        recoiling, recoilFrozen, superDashing, onGround, inAcid, swimming,
        recoilingLeft, recoilingRight, backDashing, bouncing, shroomBouncing,
        wallSliding, wallJumping, inWalkZone, shadowDashing, dashing, jumping, doubleJumping, falling, willHardLand;
    public bool facingRight = true;
}

public static class BossSequenceController { public static bool BoundShell, BoundSoul; }

public sealed class PlayerState
{
    public bool equippedCharm_31;
    public int geo;
    public bool atBench;
    public int CurrentMaxHealth => maxHealth;
    public int GetInt(string name) => name == "focusMP_amount" ? 33 : 0;
    public bool hasSuperDash, hasSpell, hasDreamNail, canDash;
    public int health = 3, maxHealth = 5, healthBlue;
    public int maxMP = 99, MPCharge, MPReserve, MPReserveMax;
    public bool soulLimited;
    public bool equippedCharm_27, equippedCharm_29;
}

public sealed class InputHandler { public readonly HeroActions inputActions = new HeroActions(); }
public sealed class ActionState { public bool IsPressed, WasPressed; }
public sealed class MoveVectorAction { public Vector2 Vector; }
public sealed class HeroActions
{
    public MoveVectorAction moveVector;
    public readonly ActionState left = new ActionState(), right = new ActionState(),
        up = new ActionState(), down = new ActionState();
    public readonly ActionState jump = new ActionState(), dash = new ActionState(), attack = new ActionState(),
        cast = new ActionState(), dreamNail = new ActionState(), superDash = new ActionState();
}

namespace CupheadHallownest
{
    public enum CupheadCharm { None, SmokeBomb, Coffee, Heart, TwinHeart, PSugar, Whetstone, HeartRing }
    internal sealed class Setting<T> { internal T Value { get; set; } }

    internal sealed class ModEntry
    {
        internal enum Weapon { Peashooter, Spread, Chaser, Roundabout, Lobber, Charge, Crackshot, Converge, TwistUp }
        internal static ModEntry Instance;
        internal readonly HeroController Hero = new HeroController();
        internal readonly SuperMeter Meter = new SuperMeter();
        internal bool IsAimLocked => Inputs.IsAimLocked;
        internal readonly Setting<bool> SourceMovement = new Setting<bool> { Value = true };
        internal readonly Setting<VerticalMotionProfile> VerticalPhysicsProfile = new Setting<VerticalMotionProfile> { Value = VerticalMotionProfile.Hybrid };
        internal bool UsesCupheadVerticalPhysics => VerticalPhysicsProfile.Value == VerticalMotionProfile.Cuphead;
        internal bool UsesHybridVerticalPhysics => VerticalPhysicsProfile.Value == VerticalMotionProfile.Hybrid;
        internal readonly Setting<bool> SourceJumpHold = new Setting<bool> { Value = false };
        internal readonly Setting<bool> OriginGravity = new Setting<bool> { Value = false };
        internal readonly Setting<bool> UseOriginalChargeDamage = new Setting<bool>();
        internal readonly Setting<bool> UnrestrictedCombat = new Setting<bool>();
        internal readonly Setting<bool> EnableDiagnostics = new Setting<bool>();
        internal readonly Setting<bool> UseAlternativeWASD = new Setting<bool>();
        internal readonly Setting<bool> AimLockToggle = new Setting<bool>();
        internal readonly Setting<KeyCode> ShootAltKey = new Setting<KeyCode>();
        internal readonly Setting<bool> EnableNumPadUpLeft = new Setting<bool>();
        internal readonly Setting<KeyCode> CupheadGamepadModifier = new Setting<KeyCode>();
        internal readonly CupheadAnimationSystem Visual;
        internal readonly AnimationBank Animations = new AnimationBank();
        internal readonly Setting<float> VisualY = new Setting<float>();
        internal readonly Setting<WeaponDamageProfile> DamageProfile = new Setting<WeaponDamageProfile>();
        internal readonly Setting<float> VisualSize = new Setting<float> { Value = 1f };
        internal bool Shooting => Weapons.Shooting;
        internal readonly OriginalAtlas Atlas = new OriginalAtlas();
        internal readonly CupheadEffectsSystem Effects = new CupheadEffectsSystem();
        internal UIManager UI { get; set; }
        internal string AssetRoot = "fixture-no-game";
        internal readonly Setting<string> HudAssetDirectory = new Setting<string>();
        internal readonly Setting<bool> EnableHUD = new Setting<bool> { Value = true };
        internal readonly Setting<HudPresentationStyle> HudStyle = new Setting<HudPresentationStyle> { Value = HudPresentationStyle.Legacy };
        internal readonly Setting<bool> ClassicHUD = new Setting<bool> { Value = false };
        internal readonly Setting<bool> ShowSoulStatus = new Setting<bool>();
        internal readonly Setting<bool> SuppressNativeHUD = new Setting<bool> { Value = true };
        internal Weapon EquippedWeaponA => Weapons?.CurrentWeapon ?? Weapon.Peashooter;
        internal Weapon EquippedWeaponB { get; set; } = Weapon.Spread;
        internal bool IsUsingWeaponB { get; set; }
        internal readonly CupheadCharmSystem Charms = new CupheadCharmSystem();
        internal readonly AttackContact SuperContact = new AttackContact(new GameObject());
        internal readonly BulletPool Pool = new BulletPool();
        internal readonly HollowKnightHostAdapter Host;
        internal readonly FixtureParryAdapter Parry = new FixtureParryAdapter();
        internal readonly CupheadWeaponSystem Weapons;
        internal readonly CupheadInputController Inputs;
        internal readonly CupheadSuperSystem Super = new CupheadSuperSystem();
        internal readonly List<ProjectileSample> Trace = new List<ProjectileSample>();
        internal (string Pose, Vector3 Muzzle, Vector2 Direction) LastEmission;
        internal bool Active = true;
        internal bool EquipmentCapturesInput { get; set; }
        internal bool EquipmentCapturesMovement { get; set; }
        internal readonly Setting<bool> HighlightParryTargets = new Setting<bool>();
        internal readonly Setting<float> ParryRadiusWorld = new Setting<float> { Value = 1.6f };
        internal readonly Setting<ParryGeometryProfile> ParryGeometryMode = new Setting<ParryGeometryProfile>();
        internal readonly Setting<ParryAuraVariant> ParryAura = new Setting<ParryAuraVariant>();
        internal readonly List<string> ParryEvents = new List<string>();
        internal float MotionScale = ScaleSystem.StandardMotionScale;
        internal float VisualScale = ScaleSystem.BaseVisualScale;

        internal ModEntry()
        {
            Instance = this;
            Host = new HollowKnightHostAdapter(this, Hero);
            Weapons = new CupheadWeaponSystem(this);
            Inputs = new CupheadInputController(this, Hero);
            Visual = new CupheadAnimationSystem(Hero, this);
            Super.Init(this, Hero);
        }

        internal static bool Applies(HeroController hero) => Instance.Active && hero == Instance.Hero;
        internal void Fail(Exception e) { throw new InvalidOperationException("The controller reported a fixture failure", e); }
        internal void Log(string text) { }
        internal void BlockCharge(HeroController hero) { }
        internal static Vector2 Aim(HeroController hero) => Vector2.right;
        internal void ParryLog(string detail) => ParryEvents.Add(detail);
        internal void TraceParry(string phase, Vector2 center, Vector3 feet, float radius, float velocity,
            ParryTargetKind kind, ParryReward reward) { }
        internal void LogSuper(string text) { }
        internal void MotionLog(string text) { }
        internal void LogVisual(string text) { }
        internal void TraceParryFrame(string phase, int index, Sprite sprite, bool right) { }
        internal void TraceEmission(string pose, int index, Sprite sprite, Vector3 muzzle, Vector2 direction, float pixels, bool shown) =>
            LastEmission = (pose, muzzle, direction);
        internal bool TryTraceContact() => false;
        internal void CycleWeapon(bool forward) => Weapons.CycleWeapon(forward);
        internal void SwapEquippedWeapon() => CycleWeapon(true);
        internal void TraceProjectile(int id, string stage, string weapon, bool ex, SpriteRenderer renderer,
            Vector3 point, Vector2 direction, int damage, float radius, float speed, float range) =>
            Trace.Add(new ProjectileSample(id, stage, weapon, ex, point, direction, damage, radius, speed, range));
    }

    internal sealed class ProjectileSample
    {
        internal readonly int Id, Damage;
        internal readonly string Stage, Weapon;
        internal readonly bool EX;
        internal readonly Vector3 Position;
        internal readonly Vector2 Direction;
        internal readonly float Radius, Speed, Range;
        internal ProjectileSample(int id, string stage, string weapon, bool ex, Vector3 position, Vector2 direction,
            int damage, float radius, float speed, float range)
        {
            Id = id; Stage = stage; Weapon = weapon; EX = ex; Position = position;
            Direction = direction; Damage = damage; Radius = radius; Speed = speed; Range = range;
        }
    }

    internal sealed class FixtureParryAdapter
    {
        internal readonly CupheadParryEngine Engine = new CupheadParryEngine();
        internal ParryBridge Live { get; set; }
        internal bool IsFrozen => Live?.IsFrozen ?? Engine.IsFrozen;
        internal bool PoseActive { get; set; }
        internal bool GroundSugarActive { get; set; }
        internal bool NativeReplayPending => Live?.NativeReplayPending ?? Engine.NativeReplayPending;
        internal bool TakeBufferedInput(ParryInput input) => Live?.TakeBufferedInput(input) ?? Engine.TakeInput(input);
        internal bool FilterJumpEdge(bool pressed) => Live.FilterJumpEdge(pressed);
        internal void Tick() => Live.Tick();
        internal void AdvanceHitStop() => Live.AdvanceHitStop();
        internal void OnExternalTimeFactorWrite() => Live?.OnExternalTimeFactorWrite();
        internal bool DispatchingParryDamage => Live?.DispatchingParryDamage == true;
        internal void InterruptByAction() { Engine.InterruptWindow(); }
        internal void CancelHitStop() { Engine.CancelRecovery(); }
    }

    // Synthetic frames with stable names allow a test to read the state actually presented.
    internal sealed class AnimationBank
    {
        internal sealed class Clip
        {
            internal readonly Sprite[] Frames;
            internal readonly float Duration;
            private readonly float framesPerSecond;
            internal Clip(string name, float duration)
            {
                Duration = duration;
                framesPerSecond = name == "parry_axe" || name == "parry" ? ParryArt.ActionFramesPerSecond : 24f;
                Frames = new Sprite[name == "dash_ground" || name == "dash_air" ? 6 : 8];
                for (int i = 0; i < Frames.Length; i++)
                    Frames[i] = new Sprite { name = name + ":" + i };
            }
            internal int SampleIndex(float age) => Math.Min(Frames.Length - 1, (int)(Math.Max(0f, age) * framesPerSecond));
            internal Sprite Sample(float age) => Frames[SampleIndex(age)];
        }

        internal readonly Sprite[] PinkParryFrames = new Clip("pink", .3333f).Frames;
        internal bool HasClip(string name) => true;
        internal bool HasWhetstonePose => true;
        private readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        internal Clip Get(string key)
        {
            if (!clips.TryGetValue(key, out Clip result))
            {
                float duration = key == "super_invincible" ? 32f / 24f :
                    key == "parry_axe" || key == "parry" ? ParryArt.ActionDuration(ParryArt.PoseFrames) :
                    key == "dash_ground" || key == "dash_air" ? CupheadMotor.DashSeconds :
                    key.StartsWith("shoot_", StringComparison.Ordinal) ? .125f : .3333f;
                result = new Clip(key, duration);
                clips.Add(key, result);
            }
            return result;
        }
    }

    internal sealed class OriginalAtlas
    {
        internal Sprite TryExact(string name) => null;
        private static readonly Sprite[] Frames = { new Sprite() };
        internal Sprite[] ProjectileFrames = { new Sprite { pixelsPerUnit = 2f } };
        internal readonly List<int> ArtVariants = new List<int>();
        internal bool HasWeapon(string name) => true;
        internal Sprite[] MuzzleFlash(string name) => Frames;
        internal Action OnProjectile { get; set; }
        internal Sprite[] Projectile(string name, bool ex, int variant = 0)
        {
            ArtVariants.Add(variant);
            OnProjectile?.Invoke();
            return ProjectileFrames;
        }
        internal Sprite[] ImpactEffect(string name, bool ex = false) => Frames;
        internal Sprite[] IntroFrames { get; set; }
        internal Sprite[] ProjectileIntro(string name, bool ex, int variant = 0) => IntroFrames;
        internal Sprite[][] TrailVariants { get; set; }
        internal Sprite[] ProjectileTrail(string name, bool ex, int variant = 0) => TrailVariants?[variant];
        internal Sprite[] LobberBounce(bool first) => null;
        internal Sprite[] WeaponExDust(int variant) => Frames;
        internal Sprite[] CrackshotSplitEffect() => Frames;
        internal Sprite[] SharedExContactEffect() => Frames;
        internal Sprite[] CycloneContactEffect() => Frames;
        internal Sprite[] SpreadContactEffect(bool large) => Frames;
        internal float ScaleSequenceWidth(Sprite[] frames, float width) => width;
        internal float ScaleSequence(Sprite[] frames, float extent) => extent;
    }

    internal sealed class CupheadEffectsSystem
    {
        internal bool GhostActive { get; private set; }
        internal Vector2 GhostPoint { get; private set; }
        internal float GhostAge { get; private set; }
        internal Vector2 BeamPoint { get; private set; }
        internal int BeamImpacts { get; private set; }
        internal readonly List<(string Origin, Sprite[] Frames, float Fps)> Effects =
            new List<(string Origin, Sprite[] Frames, float Fps)>();
        internal void Spawn(Vector3 point, Sprite[] frames, float angle, float extent, bool impact,
            bool unscaled = false, string origin = "projectile", float frameRate = 24f)
        {
            if (frames != null) Effects.Add((origin, frames, frameRate));
        }
        internal void BeginGhost(Vector2 point, float pixelScale, bool facingRight) { GhostActive = true; GhostPoint = point; }
        internal void UpdateGhost(Vector2 point, float elapsed, float horizontal) { GhostPoint = point; GhostAge = elapsed; }
        internal void EndGhost() { GhostActive = false; }
        internal void FinishGhost(Vector2 point) { }
        internal void UpdateBeam(Vector2 point, float direction, float age, float scale) { BeamPoint = point; }
        internal void EndBeam() { }
        internal void FinishBeam(Vector2 point, float direction, float scale) { }
        internal void BeamImpact(Vector2 point) { BeamImpacts++; }
        internal void GroundDash(Vector3 feet) { }
        internal void GroundJump(Vector3 feet) { }
        internal void CancelParryEffects(bool auraOnly = false) { }
        internal void PreviewParryTarget(Vector3 point, CupheadAnimationSystem visual) { }
        internal void ParryAura(CupheadAnimationSystem visual, ParryAuraVariant variant) { }
        internal void ParrySpark(Vector3 origin, Vector3 point, bool whetstone, bool suppressSlap) { }
    }

    internal static class CupheadAudioSystem
    {
        internal static readonly List<string> Events = new List<string>();
        internal static bool Charging { get; private set; }
        internal static void Play(string name) { Events.Add(name); }
        internal static void PlayDamage(int remainingMasks) { }
        internal static void PlayVariation(string name) { }
        internal static bool TryPlayVariation(string name) => true;
        internal static void PlayWeaponFire(string name) { }
        internal static void StartFiringLoop(string name) { }
        internal static void StopFiringLoop() { Charging = false; }
        internal static void StartCharge() { Charging = true; }
        internal static void ChargeReady() { }
        internal static void ReleaseCharge(bool full) { Charging = false; }
        internal static void PlayImpact(string name, bool ex) { Events.Add(name + (ex ? "/EX-impact" : "/impact")); }
        internal static void PlayEX(string name) { }
        internal static void StartTurretLoop(int projectileId) { Events.Add("turret-start/" + projectileId); }
        internal static void StopTurretLoop(int projectileId) { Events.Add("turret-stop/" + projectileId); }
        internal static void PlaySuper(int channel, string name, bool loop = false) { }
        internal static void StopSuper() { }
    }

    internal sealed class CupheadCharmSystem
    {
        private OriginalDamageCarry originalDamageCarry;
        private WhetstoneUse whetstone;
        internal const int WhetstoneDamage = 16;
        internal bool HasPSugar { get; set; }
        internal bool HasWhetstone { get; set; }
        internal bool CanUseWhetstone(bool enemy) => whetstone.CanStrike(HasWhetstone, enemy);
        internal void SpendWhetstoneOnParry() => whetstone.SpendOnParry();
        internal void ResetAirborneParryState() => whetstone.Reset();
        internal ParryReward ClaimParryReward(HeroController hero, CupheadParryEngine engine, float multiplier) => default;
        internal int PreviewOriginalDamage(int milliDamage, out int delta) => originalDamageCarry.Preview(milliDamage, 100, out delta);
        internal void CommitOriginalDamage(int delta) => originalDamageCarry.Commit(delta);
        internal CupheadCharm ActiveCharm => CupheadCharm.SmokeBomb;
        internal string GetDisplayName() => "Smoke Bomb";
        internal bool ProtectsDash(HeroController hero) => hero.cState.dashing;
        internal bool HideDuringSmokeBombDash { get; set; }
        internal bool DashSmokeAvailable { get; set; } = true;
        internal int DashSmokeCount { get; private set; }
        internal bool SpawnDashSmoke(Vector3 point)
        {
            if (!DashSmokeAvailable) return false;
            DashSmokeCount++;
            return true;
        }
        internal void CycleCharm() { }
        internal bool HasWeaponPenalty => false;
        internal int WeaponDamage(int damage, out int remainder) { remainder = 0; return damage; }
        internal void CommitWeaponDamage(int remainder) { }
    }


    internal enum ParryEffectKind { None, Spark, Aura, Preview }

#if !ORIGIN_PRODUCTION_POOL
    internal sealed class VisualFXPool
    {
        internal static VisualFXPool Instance => null;
        internal void Despawn(VisualFX effect) { }
    }

    internal sealed class BulletPool
    {
        internal static BulletPool Instance => ModEntry.Instance.Pool;
        internal readonly List<CupheadBullet> Active = new List<CupheadBullet>();
        private readonly Stack<CupheadBullet> recycled = new Stack<CupheadBullet>();
        internal int Capacity = 128;
        internal int FailOnSpawn = -1;
        private int spawnCalls;
        internal int ActiveCount => Active.Count;
        internal bool HasCapacity(int count) => Active.Count + count <= Capacity;
        internal CupheadBullet Spawn()
        {
            if (++spawnCalls == FailOnSpawn || !HasCapacity(1)) return null;
            CupheadBullet bullet;
            if (recycled.Count > 0) bullet = recycled.Pop();
            else
            {
                bullet = new CupheadBullet();
                var visual = new GameObject("Visual");
                visual.transform.SetParent(bullet.transform, false);
                visual.AddComponent<SpriteRenderer>();
                typeof(CupheadBullet).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(bullet, null);
                bullet.SetContact(new AttackContact(new GameObject()));
            }
            Active.Add(bullet);
            return bullet;
        }
        internal void Despawn(CupheadBullet bullet)
        {
            if (!Active.Remove(bullet)) return;
            bullet.Release();
            recycled.Push(bullet);
        }
        internal void DespawnAll()
        {
            while (Active.Count > 0) Despawn(Active[Active.Count - 1]);
        }
        internal void ReleaseChaserOrbit(HeroController owner)
        {
            foreach (var bullet in Active) bullet.ReleaseOrbit(owner);
        }
        internal void ReplaceTurret(HeroController hero, CupheadBullet replacement, Vector2 aim)
        {
            foreach (var bullet in Active)
                if (bullet != replacement && bullet.CanReplaceTurret(hero)) { bullet.LaunchTurret(aim); return; }
        }
        internal CupheadBullet FindParryTurret(HeroController hero, Vector2 center, float maxDistanceSquared)
        {
            CupheadBullet closest = null;
            foreach (var bullet in Active)
            {
                if (bullet == null || !bullet.CanParryTurret(hero)) continue;
                Vector2 point = bullet.TurretPosition;
                float distanceSquared = (point - center).sqrMagnitude;
                if (distanceSquared >= maxDistanceSquared || !CupheadCombatSystem.HasLineOfSight(center, point)) continue;
                closest = bullet;
                maxDistanceSquared = distanceSquared;
            }
            return closest;
        }
    }
#endif

    internal static class FixtureCombat
    {
        internal static readonly List<(int Id, int Damage, AttackTypes Type)> Hits =
            new List<(int, int, AttackTypes)>();
    }
}
