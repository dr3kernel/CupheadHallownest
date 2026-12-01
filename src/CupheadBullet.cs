using System;
using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class CupheadBullet : MonoBehaviour
    {
        private static readonly QueryBuffers<RaycastHit2D> Casts = new QueryBuffers<RaycastHit2D>();
        private static readonly QueryBuffers<Collider2D> Overlaps = new QueryBuffers<Collider2D>();

        // A native hit callback may start a second query before the first dispatch finishes.
        private sealed class QueryBuffers<T>
        {
            private readonly Stack<T[]> available = new Stack<T[]>(2);

            internal QueryBuffers()
            {
                available.Push(new T[16]);
                available.Push(new T[16]);
            }

            internal T[] Rent() => available.Count == 0 ? new T[16] : available.Pop();

            internal void Return(T[] results)
            {
                Array.Clear(results, 0, results.Length);
                available.Push(results);
            }
        }
        private static readonly int BulletCollisionMask = ~LayerMask.GetMask("Hero", "Ignore Raycast", "Hero Attack");
        private readonly ImpactHistory impacts = new ImpactHistory(8);
        private readonly PeashooterExPulses peaExPulseHistory = new PeashooterExPulses();
        private readonly CycloneHits timedExHits = new CycloneHits();
        private readonly RoundaboutExHits reboundHits = new RoundaboutExHits();

        private ModEntry mod;
        private HeroController owner;
        private Vector2 direction;
        private float speed, remaining;
        private int damage;
        private bool done, homing, isEX;
        private string weaponName;
        private HealthManager tracked;
        private Collider2D trackedCollider;
        private Collider2D orbitBody, muzzleObstruction;
        private float orbitAngle;
        private int turretShotsRemaining;
        private float nextTurretShot;
        private Vector2 reboundLegStart, reboundLegEnd;
        private float lobberRiseAt;
        private float projectileFreezeUntil;
        private float reboundPhaseTime;
        private Vector2 launchPoint;
        private float spiralTime, spiralDirection;
        private Vector2 turretBasePos;
        private bool LobberEx => isEX && weaponName == "Lobber";
        private bool RoundaboutEx => isEX && weaponName == "Roundabout";
        private bool UsesFlightTimeInsteadOfRange => LobberEx || RoundaboutEx || UsesCycloneShape;
        private bool TurretDeploying => isEX && weaponName == "Crackshot" && !altered;
        private bool TurretAnchored => isEX && weaponName == "Crackshot" && altered && !homing;
        private SpriteRenderer renderer;
        private SpriteRenderer nearTrail, farTrail;
        private struct TrailSample
        {
            internal Vector3 Position;
            internal Quaternion Rotation;
        }
        private readonly TrailSample[] trailHistory = new TrailSample[6];
        private int trailIndex, trailSamplesSeen, trailVariant;
        private Sprite[] frames;
        private float born;
        private Vector2 velocityVector, initialDirection;
        private float travel, optionA, optionB;
        private int bounces;
        private bool altered;
        private int pierceCount = 1;
        private float radius;
        private Vector2 shapeSize, shapeOffset;
        private Sprite[] introFrames, trailFrames;
        private float nextTrail;
        private float artMultiplier;
        private float projectilePixelScale;
        private Vector3 previousPosition;
        private float lastFixedTime;
        private AttackContact contact;
        private static int nextProjectileId;

        internal void SetContact(AttackContact value) { contact = value; }

        internal int ProjectileId => contact.ProjectileId;

        internal bool IsCurrent(int projectileId) => !done && ProjectileId == projectileId;

        internal static bool Spawn(ModEntry mod, HeroController owner, Vector3 pos, Vector2 direction, int damage, float speed, float range, bool homing, string weaponName, bool isEX = false, float optionA = 0f, float optionB = 0f, Collider2D muzzleObstruction = null)
            => SpawnPooled(mod, owner, pos, direction, damage, speed, range, homing, weaponName,
                isEX, optionA, optionB, muzzleObstruction, deferOrbit: false) != null;

        internal static CupheadBullet SpawnPooled(ModEntry mod, HeroController owner, Vector3 pos, Vector2 direction,
            int damage, float speed, float range, bool homing, string weaponName, bool isEX,
            float optionA, float optionB, Collider2D muzzleObstruction, bool deferOrbit, int originalMilliDamage = 0,
            bool? aimFacingRight = null, int artVariant = 0)
        {
            var pool = mod.Pool;
            var bullet = pool?.Spawn();
            if (bullet == null) return null;

            int projectileId = ++nextProjectileId;
            try
            {
                bullet.Init(projectileId, mod, owner, pos, direction, damage, speed, range, homing, weaponName, isEX, optionA, optionB,
                    muzzleObstruction, deferOrbit, originalMilliDamage, aimFacingRight, artVariant);
                return bullet.IsCurrent(projectileId) ? bullet : null;
            }
            catch
            {
                if (bullet.IsCurrent(projectileId)) pool.Despawn(bullet);
                throw;
            }
        }

        private void Awake()
        {
            var visual = transform.Find("Visual");
            if (visual != null) renderer = visual.GetComponent<SpriteRenderer>();
            nearTrail = transform.Find("Trail1")?.GetComponent<SpriteRenderer>();
            farTrail = transform.Find("Trail2")?.GetComponent<SpriteRenderer>();
        }

        private void Init(int projectileId, ModEntry modRef, HeroController ownerRef, Vector3 pos, Vector2 dir,
                          int dmg, float spd, float rng, bool home, string wName, bool ex, float optA, float optB,
                          Collider2D obstruction, bool deferOrbit, int originalMilliDamage, bool? aimFacingRight, int artVariant)
        {
            contact.ProjectileId = projectileId;
            contact.ProjectileWeapon = wName;
            contact.OriginalMilliDamage = originalMilliDamage;
            done = false;
            mod = modRef;
            owner = ownerRef;
            direction = dir.normalized;
            damage = dmg;
            speed = spd;
            remaining = rng;
            homing = home;
            isEX = ex;
            weaponName = wName;
            optionA = optA;
            optionB = optB;
            altered = false;
            travel = 0f;
            born = Time.time;
            tracked = null;
            trackedCollider = null;
            muzzleObstruction = obstruction;
            orbitBody = !deferOrbit && ex && wName == "Chaser" ? (mod.Host?.BodyCollider ?? owner.GetComponent<Collider2D>()) : null;
            orbitAngle = Mathf.Atan2(direction.y, direction.x);
            turretShotsRemaining = ex && wName == "Crackshot" ? BallisticRules.TurretShots : 0;
            bounces = wName == "Lobber" && !ex ? WeaponProfiles.LobberGroundBounces : 0;
            launchPoint = pos;
            turretBasePos = Vector2.zero;
            spiralTime = 0f;
            spiralDirection = (aimFacingRight ?? MuzzleRules.FacesRight(dir.x, owner.cState.facingRight)) ? 1f : -1f;
            reboundPhaseTime = 0f;
            lobberRiseAt = float.NegativeInfinity;
            projectileFreezeUntil = float.NegativeInfinity;
            impacts.Clear();
            peaExPulseHistory.Clear();
            timedExHits.Clear();
            reboundHits.Clear();
            // Repeated-hit EX projectiles stop according to their damage ledger.
            pierceCount = wName == "Converge" ||
                (ex && (wName == "Peashooter" || wName == "Roundabout" || wName == "TwistUp")) ? int.MaxValue : 1;

            ResetPresentation(pos);
            if (UsesDelayedTrails)
            {
                trailIndex = trailSamplesSeen = 0;
            }
            PointArt(dir);

            projectilePixelScale = mod.Visual?.PixelScale ?? mod.VisualScale;
            artMultiplier = 1f;
            SetContactShape();
            if (!ex && wName == "ChargeFull") SampleChargeShape(0f);
            if (ex && wName == "ChargeFull") PointArt(Vector2.right);
            if (UsesCycloneShape)
            {
                artMultiplier = .5f;
                transform.rotation = Quaternion.identity;
                if (renderer != null) renderer.flipX = dir.x < 0f;
            }
            SetAnimation(wName == "Spread" && !ex && optionA == 2f ? "SpreadLarge" : wName, artVariant);
            nextTrail = Time.time;
            trailVariant = 0;
            if (!IsCurrent(projectileId)) return;
            if (renderer != null)
            {
                renderer.color = Color.white;
                renderer.enabled = true;
                if (mod.Visual != null && mod.Visual.HasRenderer)
                {
                    renderer.sortingLayerID = mod.Visual.SortingLayerId;
                    renderer.sortingOrder = mod.Visual.SortingOrder + 2;
                }
                else
                {
                    var orig = owner.GetComponent<MeshRenderer>();
                    if (orig != null)
                    {
                        renderer.sortingLayerID = orig.sortingLayerID;
                        renderer.sortingOrder = orig.sortingOrder + 2;
                    }
                }
            }

            contact.SetPayload(CupheadCombatSystem.CreateHit(owner, damage, ex ? AttackTypes.Spell : AttackTypes.Nail, direction));

            initialDirection = direction;
            velocityVector = !ex && wName == "TwistUp" ? Vector2.right * speed : initialDirection * speed;
            mod.TraceProjectile(projectileId, "spawn", wName, ex, renderer, pos, direction, damage, radius, speed, remaining);
            if (!IsCurrent(projectileId)) return;
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveProjectile("spawn", contact.ProjectileId, weaponName, isEX, damage, radius, SpriteExtent(), remaining,
                pos, direction, renderer, speed);
#endif
        }

        private void FixedUpdate()
        {
            if (done) return;
            if (mod == null || owner == null || !ModEntry.Applies(owner)) { End(false); return; }
            if (GameManager.instance == null || GameManager.instance.isPaused) return;
            if (owner.cState == null || owner.cState.dead || owner.cState.transitioning ||
                owner.cState.hazardDeath || owner.cState.hazardRespawning) { End(false); return; }

            var activeMod = mod;
            int tickProjectileId = ProjectileId;
            try
            {
                previousPosition = transform.position;
                lastFixedTime = Time.fixedTime;
                if (UsesDelayedTrails && Time.fixedTime >= projectileFreezeUntil)
                {
                    trailIndex = (trailIndex + 1) % trailHistory.Length;
                    trailHistory[trailIndex] = new TrailSample { Position = transform.position, Rotation = transform.rotation };
                    trailSamplesSeen = Mathf.Min(trailSamplesSeen + 1, trailHistory.Length);
                }
                float age = Time.time - born;
                if (UsesCycloneShape && age >= 4f) { End(impactSound: false); return; }
                if (RoundaboutEx && altered && TryCatchRebound()) return;
                float dt = Mathf.Min(Time.fixedDeltaTime, Time.fixedTime - projectileFreezeUntil);
                if (dt <= .000001f) return;
                if (age > 6f || (!UsesFlightTimeInsteadOfRange && remaining <= 0f)) { End(impactSound: false); return; }

                if (CupheadCombatSystem.IsSolid(muzzleObstruction))
                {
                    int projectileId = contact.ProjectileId;
                    if (LobberEx)
                    {
                        Vector2 center = mod.Host.BodyCollider.bounds.center;
                        Vector2 offset = (Vector2)transform.position - center;
                        if (CupheadCombatSystem.TryTerrainRay(center, offset.normalized, offset.magnitude + radius, out var floor) &&
                            floor.collider == muzzleObstruction && floor.normal.y > .3f)
                            DetonateLobber(floor.point + floor.normal * (radius + .04f), muzzleObstruction);
                        else
                            DetonateLobber(transform.position, muzzleObstruction);
                        return;
                    }
                    var hit = CupheadCombatSystem.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Nail, direction);
                    CupheadCombatSystem.HitCupheadContact(owner, muzzleObstruction, transform.position, contact, impacts, hit,
                        !isEX, rapidProjectile: true, weaponDamage: true);
                    if (IsCurrent(projectileId)) End();
                    return;
                }
                muzzleObstruction = null;

                if (isEX && weaponName == "ChargeFull")
                {
                    if (age >= 15f / 24f) { End(false); return; }
                    Vector2 origin = transform.position;
                    HitArea(origin + shapeOffset, origin, radius);
                    return;
                }
                if (isEX && weaponName == "Converge")
                {
                    if (age >= BallisticRules.ConvergeExDuration) End(false);
                    else TickConvergeBeam();
                    return;
                }
                if (!isEX && weaponName == "ChargeFull") SampleChargeShape(age);
                if (orbitBody != null)
                {
                    TickOrbit(age);
                    return;
                }
                if (TurretDeploying)
                {
                    TickTurretDeployment(dt);
                    return;
                }
                if (TurretAnchored)
                {
                    TickTurret();
                    return;
                }
                if (RoundaboutEx)
                {
                    TickJumboRebound(dt);
                    return;
                }

                if (isEX && weaponName == "TwistUp")
                {
                    TickCyclone(dt);
                    return;
                }
                if (weaponName == "Roundabout" && TickBasicRebound(ref dt)) return;
                bool stagePending = !altered && weaponName == "Crackshot";
                if (stagePending)
                {
                    float first = BallisticRules.TimeToStage(speed, travel, optionA, dt);
                    if (first > 0f && !Sweep(direction * (speed * first), first, 0f, out _)) return;
                    if (travel + 0.0001f >= optionA) BeginSecondStage();
                    if (!IsCurrent(tickProjectileId)) return;
                    dt -= first;
                    if (TurretAnchored) return;
                }

                while (dt > 0.000001f)
                {
                    bool lobber = weaponName == "Lobber";
                    bool twist = weaponName == "TwistUp";
                    float acceleration = lobber ? BallisticRules.LobberAcceleration(mod.MotionScale) :
                        twist ? BallisticRules.TwistUpAcceleration(mod.MotionScale, optionA) : 0f;
                    float slice = BallisticRules.SliceAtApex(velocityVector.y, acceleration, dt);
                    if (twist && acceleration > 0f)
                    {
                        float cap = WeaponProfiles.TwistVerticalSpeedPixels * mod.MotionScale;
                        float timeToCap = (cap - velocityVector.y) / acceleration;
                        if (timeToCap > .000001f) slice = Mathf.Min(slice, timeToCap);
                        else { velocityVector.y = cap; acceleration = 0f; }
                    }
                    Vector2 displacement;
                    if (lobber && Time.fixedTime < lobberRiseAt)
                    {
                        if (!Sweep(new Vector2(velocityVector.x * slice, 0f), slice, 0f, out float used)) return;
                        dt -= used;
                        continue;
                    }
                    if (lobber || twist)
                    {
                        displacement = new Vector2(velocityVector.x * slice,
                            BallisticRules.Displacement(velocityVector.y, acceleration, slice));
                        // Twist-Up uses the same local arc for every aiming axis.
                        if (twist)
                            displacement = initialDirection * displacement.x +
                                new Vector2(-initialDirection.y, initialDirection.x) * (displacement.y * spiralDirection);
                    }
                    else
                    {
                        if (homing) Steer(slice);
                        displacement = direction * (speed * slice);
                    }
                    if (!Sweep(displacement, slice, acceleration, out float elapsed)) return;
                    dt -= elapsed;
                }
            }
            catch (Exception e)
            {
                if (IsCurrent(tickProjectileId)) End(false);
                activeMod?.Fail(e);
            }
        }

        private void LateUpdate()
        {
            if (done || renderer == null || GameManager.instance == null || GameManager.instance.isPaused) return;
            float alpha = MuzzleRules.Interpolation(Time.time, lastFixedTime, Time.fixedDeltaTime);
            Vector3 basePosition = Vector3.Lerp(previousPosition, transform.position, alpha);
            if (TurretAnchored)
            {
                Vector2 hover = TurretHover(Time.time - born);
                renderer.transform.position = new Vector3(basePosition.x + hover.x, basePosition.y + hover.y, basePosition.z);
            }
            else
            {
                renderer.transform.position = basePosition;
            }
            Animate();
            if (UsesDelayedTrails)
            {
                float fade = weaponName == "TwistUp" ? spiralTime * .2f : 0f;
                UpdateDelayedTrail(nearTrail, 2, .503f - fade);
                UpdateDelayedTrail(farTrail, 5, .251f - fade);
            }
            if (trailFrames != null && renderer.enabled && Time.time >= nextTrail)
            {
                nextTrail = Time.time + 2f / 24f;
                Sprite[] sequence = LobberEx ? mod.Atlas.ProjectileTrail(weaponName, true, trailVariant) : trailFrames;
                if (LobberEx) trailVariant = (trailVariant + 1) % 3;
                mod.Effects.Spawn(renderer.transform.position, sequence, transform.rotation.eulerAngles.z,
                    ScaleSystem.ImpactSparkWorldSize, false, origin: "projectile-trail");
            }
        }

        private bool UsesDelayedTrails => isEX && (weaponName == "Roundabout" || weaponName == "TwistUp");

        private void UpdateDelayedTrail(SpriteRenderer trail, int steps, float opacity)
        {
            if (trail == null) return;
            trail.enabled = renderer.enabled && renderer.sprite != null && opacity > 0f && trailSamplesSeen > steps;
            if (!trail.enabled) return;
            var sample = trailHistory[(trailIndex + trailHistory.Length - steps) % trailHistory.Length];
            trail.transform.position = sample.Position;
            trail.transform.rotation = sample.Rotation;
            trail.transform.localScale = renderer.transform.localScale;
            trail.sortingLayerID = renderer.sortingLayerID;
            trail.sortingOrder = renderer.sortingOrder - steps;
            trail.sprite = renderer.sprite;
            trail.flipX = renderer.flipX;
            trail.color = new Color(1f, 1f, 1f, opacity);
        }

        private void ResetPresentation(Vector3 position)
        {
            transform.position = position;
            previousPosition = position;
            lastFixedTime = Time.fixedTime;
            if (renderer != null) renderer.transform.localPosition = Vector3.zero;
        }

        private void Animate()
        {
            if (frames == null || renderer == null) return;
            int index = Mathf.Max(0, (int)((Time.time - animationStart) * animationRate));
            int introLength = introFrames?.Length ?? 0;
            int flightIndex = index - introLength;
            Sprite frame = index < introLength ? introFrames[index] :
                isEX && weaponName == "Converge" ? (flightIndex < frames.Length ? frames[flightIndex] : null) :
                frames[isEX && weaponName == "ChargeFull" ? Mathf.Min(flightIndex, frames.Length - 1) : flightIndex % frames.Length];
            SetFrame(frame);
        }

        private void SetContactShape()
        {
            float circle = 5f;
            Vector2 size = Vector2.zero, offset = Vector2.zero;
            switch (weaponName)
            {
                case "Peashooter":
                    if (isEX) { circle = 70f; offset = new Vector2(120f, -5f); }
                    break;
                case "Spread":
                    circle = isEX ? 50f : 24f;
                    offset = isEX ? new Vector2(20f, 0f) : new Vector2(10f, -3f);
                    break;
                case "Chaser": circle = isEX ? 10f : 5f; break;
                case "Roundabout":
                    circle = isEX ? 60f : 30f;
                    if (!isEX && !altered) size = new Vector2(70f, 30f);
                    break;
                case "Lobber": circle = isEX ? 40f : 20f; break;
                case "Charge":
                case "ChargeFull":
                    if (isEX) { circle = WeaponProfiles.ChargeExRadiusPixels; offset.x = WeaponProfiles.ChargeExColliderOffsetPixels; }
                    else { size = new Vector2(62.397675f, 18.988297f); offset.x = -6.2346344f; }
                    break;
                case "Crackshot": if (isEX) circle = 40f; break;
                case "Converge":
                    if (isEX) circle = WeaponProfiles.ConvergeExHeightPixels * .5f;
                    else size = new Vector2(204f, 36f);
                    break;
                case "TwistUp":
                    if (isEX) { size = new Vector2(180f, 180f); offset.y = -10f; }
                    else { circle = 15.56f; offset.y = -1.8f; }
                    break;
            }
            float scale = mod.MotionScale;
            shapeSize = size * scale;
            shapeOffset = offset * scale;
            radius = (size.x > 0f ? size.y * .5f : circle) * scale;
        }

        // Sampled BoxCollider2D keys from anim_charge_full_intro (237) and
        // the constant box in anim_charge_full_loop (238).
        private void SampleChargeShape(float age)
        {
            Vector2 size, offset;
            if (age >= 3f / 24f)
            {
                size = new Vector2(152.40141f, 80f);
                offset = new Vector2(38.76723f, 0f);
            }
            else
            {
                float t = age * 24f;
                size = t < 1f
                    ? new Vector2(Mathf.Lerp(130.0752f, 140.1588f, t), Mathf.Lerp(34.6897f, 52.00745f, t))
                    : new Vector2(Mathf.Lerp(140.1588f, 139.4714f, t - 1f), Mathf.Lerp(52.00745f, 69.3252f, t - 1f));
                offset = t < 1f
                    ? new Vector2(Mathf.Lerp(44.2293f, 49.9638f, t), Mathf.Lerp(0f, -1.0392f, t))
                    : new Vector2(Mathf.Lerp(49.9638f, 50.3128f, t - 1f), Mathf.Lerp(-1.0392f, -2.0782f, t - 1f));
            }
            shapeSize = size * mod.MotionScale;
            shapeOffset = offset * mod.MotionScale;
            radius = shapeSize.y * .5f;
        }

        private void TickConvergeBeam()
        {
            int projectileId = contact.ProjectileId;
            Vector2 pivot = transform.position;
            float scale = mod.MotionScale;
            float center = WeaponProfiles.ConvergeExCenterPixels * scale;
            float halfLength = remaining * .5f;
            SweepBeamHalf(pivot, direction, halfLength + center);
            if (IsCurrent(projectileId)) SweepBeamHalf(pivot, -direction, halfLength - center);
        }

        private void SweepBeamHalf(Vector2 pivot, Vector2 axis, float length)
        {
            if (length <= 0f) return;
            int projectileId = contact.ProjectileId;
            float thickness = Mathf.Min(mod.MotionScale, length);
            Vector2 origin = pivot + axis * (thickness * .5f);
            Vector2 crossSection = new Vector2(thickness, radius * 2f);
            float angle = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
            var hits = Casts.Rent();
            try
            {
                int count;
                // Two rectangular sweeps preserve the local pivot and stop each half at its own wall.
                while ((count = Physics2D.BoxCastNonAlloc(origin, crossSection, angle, axis, hits,
                        length - thickness, BulletCollisionMask)) == hits.Length)
                    hits = new RaycastHit2D[hits.Length * 2];
                CupheadCombatSystem.SortHits(hits, count);
                var hit = CupheadCombatSystem.CreateHit(owner, damage, AttackTypes.Spell, axis);
                for (int i = 0; i < count; i++)
                {
                    var sample = hits[i];
                    var collider = sample.collider;
                    if (CupheadCombatSystem.BelongsToHero(collider, owner)) continue;
                    bool solid = CupheadCombatSystem.IsSolid(collider);
                    bool contacted = CupheadCombatSystem.HitCupheadContact(owner, collider, sample.point, contact, impacts, hit,
                        false, weaponDamage: true);
                    if (!IsCurrent(projectileId)) return;
                    if (contacted) ShowImpact(new Vector3(sample.point.x, sample.point.y, transform.position.z));
                    if (solid) break;
                }
            }
            finally { Casts.Return(hits); }
        }

        private void DetonateLobber(Vector2 point, Collider2D direct = null)
        {
            int projectileId = contact.ProjectileId;
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            if (direct != null)
            {
                var hit = CupheadCombatSystem.CreateHit(owner, damage, AttackTypes.Spell, direction);
                CupheadCombatSystem.HitCupheadContact(owner, direct, direct.ClosestPoint(point), contact, impacts, hit,
                    false, weaponDamage: true);
            }
            if (!IsCurrent(projectileId)) return;
            HitArea(point, point, WeaponProfiles.LobberExplosionPixels * mod.MotionScale);
            if (IsCurrent(projectileId)) End();
        }

        private void TickJumboRebound(float dt)
        {
            int projectileId = contact.ProjectileId;
            while (dt > .000001f)
            {
                Vector2 position = transform.position;
                float duration = optionA / speed * (altered ? 2f : 1f);
                float step = Mathf.Min(dt, duration - reboundPhaseTime);
                float phase = Mathf.Clamp01((reboundPhaseTime + step) / duration);
                Vector2 next;
                if (altered)
                {
                    float progress = (1f - Mathf.Cos(phase * Mathf.PI)) * .5f;
                    next = reboundLegStart + (reboundLegEnd - reboundLegStart) * progress;
                }
                else
                {
                    Vector2 perpendicular = new Vector2(-initialDirection.y, initialDirection.x) * spiralDirection;
                    Vector2 turn = initialDirection * optionA + perpendicular * (optionB * .5f);
                    next = launchPoint + turn * BallisticRules.ReboundOutDistance(phase, 1f, 1f);
                }
                bool moved = Sweep(next - position, step, 0f, out float elapsed);
                if (!IsCurrent(projectileId)) return;
                reboundPhaseTime += elapsed;
                if (altered && TryCatchRebound()) return;
                if (!moved || reboundPhaseTime + .000001f < duration) return;
                altered = true;
                reboundPhaseTime = 0f;
                dt -= step;
                reboundLegStart = transform.position;
                Vector2 ownerPivot = owner.transform.position;
                reboundLegEnd = ownerPivot + (ownerPivot - reboundLegStart).normalized * optionA;
            }
        }

        private bool TryCatchRebound()
        {
            var body = mod.Host.BodyCollider.bounds;
            float reach = body.extents.x + radius;
            if (((Vector2)(transform.position - body.center)).sqrMagnitude >= reach * reach) return false;
            End(impactSound: false);
            return true;
        }

        private bool TickBasicRebound(ref float dt)
        {
            float duration = optionA / speed * (Mathf.PI * .5f);
            if (duration <= .000001f || reboundPhaseTime >= 2f * duration) return false;
            int projectileId = ProjectileId;
            Vector2 across = new Vector2(-initialDirection.y, initialDirection.x) * spiralDirection;
            while (dt > .000001f && reboundPhaseTime < 2f * duration)
            {
                float end = altered ? 2f * duration : duration;
                float step = Mathf.Min(dt, end - reboundPhaseTime);
                float phase = Mathf.Clamp01((reboundPhaseTime + step - (altered ? duration : 0f)) / duration);
                float angle = phase * Mathf.PI * .5f;
                float forward = optionA * (altered ? Mathf.Cos(angle) : Mathf.Sin(angle));
                float sideways = optionB * .5f * (altered ? 1f + Mathf.Sin(angle) : 1f - Mathf.Cos(angle));
                Vector2 next = launchPoint + initialDirection * forward + across * sideways;
                if (!Sweep(next - (Vector2)transform.position, step, 0f, out _) || !IsCurrent(projectileId)) return true;
                reboundPhaseTime += step;
                dt -= step;
                if (reboundPhaseTime + .000001f < end) return true;
                reboundPhaseTime = end;
                if (!altered)
                {
                    BeginSecondStage();
                    if (!IsCurrent(projectileId)) return true;
                }
                else direction = -initialDirection;
            }
            return dt <= .000001f;
        }

        private void TickCyclone(float dt)
        {
            int projectileId = contact.ProjectileId;
            float t = Mathf.Min(4f, spiralTime + dt);
            dt = t - spiralTime;
            float offset = BallisticRules.LinearRateIntegral(WeaponProfiles.CycloneAngularStart,
                WeaponProfiles.CycloneAngularEnd, WeaponProfiles.CycloneEaseSeconds, t);
            float angle = Mathf.Atan2(initialDirection.y, initialDirection.x) + offset * spiralDirection * Mathf.Deg2Rad;
            float distance = BallisticRules.LinearRateIntegral(WeaponProfiles.CycloneRadialStart,
                WeaponProfiles.CycloneRadialEnd, WeaponProfiles.CycloneEaseSeconds, t) * mod.MotionScale;
            Vector2 next = launchPoint + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            artMultiplier = Mathf.Lerp(.5f, 1f, Mathf.Clamp01(Mathf.Round(t * 24f) / 24f * 5f));
            transform.rotation = Quaternion.identity;
            Sweep(next - (Vector2)transform.position, dt, 0f, out float elapsed);
            if (IsCurrent(projectileId)) spiralTime += elapsed;
        }

        private void StopOnPulse(Vector2 center, float distance, float freeze, bool exhausted)
        {
            transform.position = new Vector3(center.x, center.y, transform.position.z);
            travel += distance;
            remaining -= distance;
            CupheadAudioSystem.PlayImpact(weaponName, true);
            if (exhausted) { End(impactSound: false); return; }
            projectileFreezeUntil = Time.fixedTime + freeze;
        }

        private void TickOrbit(float age)
        {
            Vector2 center = orbitBody.bounds.center;
            var target = FindHomingTarget(transform.position, out var targetCollider);
            if (target != null || age >= WeaponProfiles.ChaserFlightSeconds)
            {
                ReleaseOrbit(owner);
                if (target != null)
                {
                    tracked = target;
                    trackedCollider = targetCollider;
                }
                return;
            }
            var extents = orbitBody.bounds.extents;
            float distance = BallisticRules.OrbitDistance(Mathf.Max(extents.x, extents.y) + radius, mod.MotionScale, age);
            float angle = BallisticRules.OrbitAngle(orbitAngle, age, speed, remaining);
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 point = center + distance * direction;
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            PointArt(new Vector2(-direction.y, direction.x));
            bool clear = CupheadCombatSystem.HasLineOfSight(center, point, projectile: true);
            if (renderer != null) renderer.enabled = clear;
            int projectileId = contact.ProjectileId;
            if (clear && HitArea(point, center, radius) && IsCurrent(projectileId)) End();
        }

        internal void ArmOrbit(HeroController hero)
        {
            if (owner == hero && !done && isEX && weaponName == "Chaser")
                orbitBody = mod.Host?.BodyCollider ?? hero.GetComponent<Collider2D>();
        }

        internal void ReleaseOrbit(HeroController hero)
        {
            if (owner != hero || orbitBody == null) return;
            orbitBody = null;
            homing = true;
            direction = new Vector2(-direction.y, direction.x);
            PointArt(direction);
            if (renderer != null && !renderer.enabled)
                ResetPresentation(hero.transform.position);
            if (renderer != null) renderer.enabled = true;
        }

        internal bool TurretLaunched => isEX && weaponName == "Crackshot" && altered && homing;

        internal bool CanParryTurret(HeroController hero) => owner == hero && !done &&
            (TurretAnchored || (TurretLaunched && Time.time - born >= WeaponProfiles.TurretSecondParrySeconds));

        internal bool CanReplaceTurret(HeroController hero) => owner == hero && !done && (TurretDeploying || TurretAnchored);

        private Vector2 TurretHover(float age) =>
            new Vector2(BallisticRules.TurretHoverOffsetX(age, initialDirection.x, mod.MotionScale),
                        BallisticRules.TurretHoverOffsetY(age, mod.MotionScale));

        internal Vector2 TurretHoverOffset => TurretAnchored ? TurretHover(Time.time - born) : Vector2.zero;

        internal Vector2 TurretPosition => TurretAnchored ? turretBasePos + TurretHoverOffset : (Vector2)transform.position;

        internal void LaunchTurret(Vector2 heading)
        {
            if (done) return;
            if (TurretLaunched) { End(); return; }
            if (!TurretAnchored && !TurretDeploying) return;
            CupheadAudioSystem.StopTurretLoop(ProjectileId);
            CupheadAudioSystem.Play("sfx_player_weapon_crackshot_turret_parry");
            Vector2 pos = TurretPosition;
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
            ResetPresentation(transform.position);
            altered = true;
            homing = true;
            damage = BallisticRules.TurretParryDamage;
            speed = optionB;
            Vector2 start = transform.position;
            tracked = FindHomingTarget(start, out trackedCollider);
            Vector2 towardTarget = tracked != null ? (Vector2)tracked.transform.position - start : Vector2.zero;
            direction = towardTarget.sqrMagnitude > .000001f ? towardTarget.normalized : heading.normalized;
            impacts.Clear();
            PointArt(direction);
            born = Time.time;
            SetAnimation("CrackshotLaunch");
        }

        private void TickTurretDeployment(float dt)
        {
            int id = ProjectileId;
            float nextPhase = Mathf.Min(WeaponProfiles.TurretDeploySeconds, reboundPhaseTime + dt);
            float distance = optionA * Mathf.Sin(nextPhase / WeaponProfiles.TurretDeploySeconds * Mathf.PI * .5f);
            Vector2 next = launchPoint + initialDirection * distance;
            if (!Sweep(next - (Vector2)transform.position, nextPhase - reboundPhaseTime, 0f, out _) || !IsCurrent(id)) return;
            reboundPhaseTime = nextPhase;
            if (nextPhase >= WeaponProfiles.TurretDeploySeconds) BeginSecondStage();
        }

        private void TickTurret()
        {
            int projectileId = contact.ProjectileId;
            Vector2 start = TurretPosition;
            HitArea(start, start, radius, turretBody: true);
            if (!IsCurrent(projectileId) || !TurretAnchored || Time.time < nextTurretShot) return;
            nextTurretShot = Time.time + BallisticRules.TurretCadenceSeconds;
            if (!mod.Pool.HasCapacity(1)) return;
            var target = FindHomingTarget(start, out _);
            if (target == null) return;
            Vector2 heading = ((Vector2)target.transform.position - start).normalized;
            int shotDamage = BallisticRules.TurretShotDamage(BallisticRules.TurretShots - turretShotsRemaining);
            if (!Spawn(mod, owner, start, heading, shotDamage, optionB, remaining, true, "CrackshotHoming", true))
                return;
            CupheadAudioSystem.TryPlayVariation("sfx_player_weapon_crackshot_turret_shoot");
            if (--turretShotsRemaining == 0) End(impactSound: false);
        }

        private bool HitArea(Vector2 center, Vector2 origin, float extent, bool turretBody = false)
        {
            int projectileId = contact.ProjectileId;
            var colliders = Overlaps.Rent();
            try
            {
                int count;
                while ((count = Physics2D.OverlapCircleNonAlloc(center, extent, colliders, BulletCollisionMask))
                        == colliders.Length)
                    colliders = new Collider2D[colliders.Length * 2];
                for (int i = 0; i < count; i++)
                {
                    var col = colliders[i];
                    if (CupheadCombatSystem.BelongsToHero(col, owner) || !col.isActiveAndEnabled ||
                        (turretBody && !IsTargetable(CupheadCombatSystem.FindEnemyBody(col))) ||
                        !CupheadCombatSystem.HasLineOfSight(origin, col, projectile: !turretBody)) continue;
                    Vector2 point = col.ClosestPoint(center);
                    var hit = CupheadCombatSystem.CreateHit(owner, damage, AttackTypes.Spell, (point - origin).normalized);
                    bool contacted = CupheadCombatSystem.HitCupheadContact(owner, col, point, contact, impacts, hit, false, weaponDamage: true);
                    if (!IsCurrent(projectileId) || (turretBody && !TurretAnchored) ||
                        (contacted && orbitBody != null)) return true;
                }
                return false;
            }
            finally { Overlaps.Return(colliders); }
        }

        private float animationStart, animationRate;

        private void SetAnimation(string key, int variant = 0)
        {
            int projectileId = ProjectileId;
            var animation = mod.Atlas.Projectile(key, isEX && key != "CrackshotHoming", variant);
            if (!IsCurrent(projectileId)) return;
            introFrames = mod.Atlas.ProjectileIntro(key, isEX, variant);
            trailFrames = mod.Atlas.ProjectileTrail(key, isEX);
            if (animation == null || animation.Length == 0)
            {
                if (!altered)
                {
                    frames = null;
                    if (renderer != null) renderer.sprite = null;
                }
                return;
            }
            frames = animation;
            animationStart = Time.time;
            animationRate = !isEX && key == "Crackshot" ? 30f : 24f;
            if (renderer == null) return;
            SetFrame(introFrames != null ? introFrames[0] : frames[0]);
        }

        private void BeginSecondStage()
        {
            int projectileId = ProjectileId;
            altered = true;
            if (weaponName == "Roundabout")
            {
                direction = -initialDirection;
                velocityVector = direction * speed;
                PointArt(direction);
                SetContactShape();
                if (!isEX)
                {
                    damage = WeaponProfiles.RoundaboutReturnHostDamage;
                    if (contact.OriginalMilliDamage > 0)
                        contact.OriginalMilliDamage = WeaponProfiles.ToMilliDamage(WeaponProfiles.RoundaboutReturnOriginalDamage);
                    pierceCount = 5;
                    SetAnimation("RoundaboutReturn");
                    if (!IsCurrent(projectileId)) return;
                }
                impacts.Clear();
            }
            else if (isEX)
            {
                nextTurretShot = Time.time;
                turretBasePos = transform.position;
                CupheadAudioSystem.StartTurretLoop(ProjectileId);
            }
            else
            {
                SpawnEffect(mod.Atlas.CrackshotSplitEffect(), ScaleSystem.ImpactSparkWorldSize, true);
                if (!IsCurrent(projectileId)) return;
                weaponName = "CrackshotHoming";
                SetContactShape();
                homing = true;
                speed = optionB;
                damage = BallisticRules.CrackshotCometDamage;
                if (contact.OriginalMilliDamage > 0)
                    contact.OriginalMilliDamage = WeaponProfiles.ToMilliDamage(WeaponProfiles.CrackshotCometOriginalDamage);
                SetAnimation(weaponName);
                CupheadAudioSystem.TryPlayVariation("sfx_player_weapon_crackshot_shootfast");
                if (!IsCurrent(projectileId)) return;
            }
            contact.ProjectileWeapon = weaponName;
            mod.TraceProjectile(contact.ProjectileId, "second-stage", weaponName, isEX, renderer, transform.position, direction, damage, radius, speed, remaining);
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveProjectile("second-stage", contact.ProjectileId, weaponName, isEX, damage, radius,
                SpriteExtent(), remaining, transform.position, direction, renderer, speed);
#endif
        }

        private bool Sweep(Vector2 displacement, float dt, float acceleration, out float elapsed)
        {
            int projectileId = contact.ProjectileId;
            elapsed = dt;
            float step = UsesFlightTimeInsteadOfRange ? displacement.magnitude : Mathf.Min(remaining, displacement.magnitude);
            if (step <= .000001f)
            {
                if (!UsesFlightTimeInsteadOfRange && remaining <= .000001f)
                {
                    End(impactSound: false);
                    return false;
                }
                velocityVector.y += acceleration * dt;
                return true;
            }
            direction = displacement.normalized;
            bool cycloneShape = isEX && weaponName == "TwistUp";
            Vector2 localAxis = cycloneShape ? Vector2.right :
                weaponName == "Roundabout" && !isEX ? initialDirection : direction;
            float shapeScale = cycloneShape ? artMultiplier : 1f;
            if (!cycloneShape && weaponName == "TwistUp") PointArt(direction);
            Vector2 start = transform.position;
            Vector2 center = start + (localAxis * shapeOffset.x +
                new Vector2(-localAxis.y, localAxis.x) * shapeOffset.y) * shapeScale;
            bool unrestricted = CupheadCombatSystem.UnrestrictedCombat && weaponName != "Lobber";
            Vector2 centerOffset = center - start;
            if (!unrestricted && shapeOffset.x > 0f && CupheadCombatSystem.TryTerrainRay(start, centerOffset.normalized,
                centerOffset.magnitude, out var ahead) && CupheadCombatSystem.IsSolid(ahead.collider))
            {
                var hit = CupheadCombatSystem.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Nail, direction);
                CupheadCombatSystem.HitCupheadContact(owner, ahead.collider, ahead.point, contact, impacts, hit, !isEX,
                    rapidProjectile: true, weaponDamage: true);
                if (!IsCurrent(projectileId)) return false;
                if (CupheadCombatSystem.IsSolid(ahead.collider)) { End(); return false; }
            }
            Vector2 box = shapeSize * shapeScale;
            float angle = Mathf.Atan2(localAxis.y, localAxis.x) * Mathf.Rad2Deg;
            var hits = Casts.Rent();
            try
            {
                int count;
                while ((count = CastShape(center, box, angle, hits, step, BulletCollisionMask))
                        == hits.Length)
                    hits = new RaycastHit2D[hits.Length * 2];
                int contacts = 0;
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (weaponName != "Lobber" && CupheadCombatSystem.IsSolid(hit.collider))
                        hit = ResolveFloorContact(center, box, angle, step, hit);
                    if (!CupheadCombatSystem.BelongsToHero(hit.collider, owner) && hit.collider.isActiveAndEnabled)
                        hits[contacts++] = hit;
                }
                count = contacts;
                CupheadCombatSystem.SortHits(hits, count);
                var hitPayload = CupheadCombatSystem.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Nail, direction);
                var pulses = isEX && weaponName == "Peashooter" ? peaExPulseHistory : null;
                var timedHits = isEX && weaponName == "TwistUp" ? timedExHits : null;
                var rebound = RoundaboutEx ? reboundHits : null;
                float spacing = BallisticRules.PeashooterExPulseDistancePixels * mod.MotionScale;
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    var collider = hit.collider;
                    if (CupheadCombatSystem.BelongsToHero(collider, owner) || !collider.isActiveAndEnabled) continue;
                    bool solid = !unrestricted && CupheadCombatSystem.IsSolid(collider);
                    var enemy = LobberEx || TurretDeploying ? CupheadCombatSystem.FindEnemyBody(collider) : null;
                    if (LobberEx && (enemy != null || solid))
                    {
                        Vector2 point = start + direction * hit.distance;
                        DetonateLobber(solid ? point + hit.normal * .04f : point, collider);
                        return false;
                    }
                    int budget = PulseProgress(pulses, timedHits, rebound);
                    bool contacted = (!TurretDeploying || IsTargetable(enemy)) && CupheadCombatSystem.HitCupheadContact(
                        owner, collider, hit.point, contact, impacts, hitPayload, !isEX, rapidProjectile: true, pulses: pulses,
                        distance: travel + hit.distance, spacing: spacing, weaponDamage: true, cyclone: timedHits, rebound: rebound);
                    if (!IsCurrent(projectileId)) return false;
                    if (PulseProgress(pulses, timedHits, rebound) != budget)
                    {
                        elapsed = dt * Mathf.Clamp01(hit.distance / step);
                        FreezePulse(start + direction * hit.distance, hit.point, hit.distance, pulses, timedHits, rebound);
                        return false;
                    }
                    if (contacted && !TurretDeploying)
                    {
                        if (--pierceCount <= 0)
                        {
                            MoveToContact(start, hit.distance);
                            End(enemyImpact: true);
                            return false;
                        }
                        if (!CupheadCombatSystem.IsSolid(collider))
                            ShowImpact(hit.distance > 0.0001f ? new Vector3(hit.point.x, hit.point.y, transform.position.z) : transform.position);
                    }
                    if (!solid || !CupheadCombatSystem.IsSolid(collider)) continue;

                    if (weaponName == "Lobber" && bounces > 0 && hit.normal.y > 0.3f)
                    {
                        float along = velocityVector.x * direction.x + velocityVector.y * direction.y;
                        float contactTime = BallisticRules.SweepContactTime(along, acceleration * direction.y, hit.distance, dt);
                        Vector2 atContact = velocityVector + Vector2.up * (acceleration * contactTime);
                        if (atContact.y < 0f)
                        {
                            float reboundSpeed = atContact.magnitude * WeaponProfiles.LobberBounceRatio -
                                WeaponProfiles.LobberBounceLossPixels * mod.MotionScale;
                            if (reboundSpeed <= 0f) { MoveToContact(start, hit.distance); End(); return false; }
                            bounces--;
                            velocityVector = Vector2.Reflect(atContact.normalized, hit.normal) * reboundSpeed;
                            if (velocityVector.y > 0f) lobberRiseAt = Time.fixedTime + 1f / 24f;
                            StartLobberBounceArt();
                            transform.position = new Vector3(hit.centroid.x + hit.normal.x * 0.04f,
                                hit.centroid.y + hit.normal.y * 0.04f, transform.position.z);
                            remaining -= Mathf.Max(0.01f, hit.distance);
                            travel += hit.distance;
                            elapsed = Mathf.Max(0.000001f, contactTime);
                            if (remaining <= 0f) { End(); return false; }
                            return true;
                        }
                    }
                    MoveToContact(start, hit.distance);
                    End();
                    return false;
                }

                if (count == 0)
                {
                    var colliders = Overlaps.Rent();
                    try
                    {
                        int overlapCount;
                        while ((overlapCount = OverlapShape(center, box, angle, colliders))
                                == colliders.Length)
                            colliders = new Collider2D[colliders.Length * 2];
                        for (int j = 0; j < overlapCount; j++)
                        {
                            var col = colliders[j];
                            if (CupheadCombatSystem.BelongsToHero(col, owner) || !col.isActiveAndEnabled ||
                                !CupheadCombatSystem.HasLineOfSight(start, col, projectile: !TurretDeploying)) continue;
                            var enemy = LobberEx || TurretDeploying ? CupheadCombatSystem.FindEnemyBody(col) : null;
                            if (LobberEx && enemy != null)
                            {
                                DetonateLobber(start, col);
                                return false;
                            }
                            if (TurretDeploying && !IsTargetable(enemy)) continue;
                            int budget = PulseProgress(pulses, timedHits, rebound);
                            bool contacted = CupheadCombatSystem.HitCupheadContact(owner, col, start, contact, impacts, hitPayload,
                                !isEX, rapidProjectile: true, pulses: pulses, distance: travel, spacing: spacing,
                                weaponDamage: true, cyclone: timedHits, rebound: rebound);
                            if (!IsCurrent(projectileId)) return false;
                            if (PulseProgress(pulses, timedHits, rebound) != budget)
                            {
                                elapsed = 0f;
                                FreezePulse(start, col.ClosestPoint(start), 0f, pulses, timedHits, rebound);
                                return false;
                            }
                            if (!contacted || TurretDeploying) continue;
                            if (--pierceCount <= 0)
                            {
                                End(enemyImpact: true);
                                return false;
                            }
                            ShowImpact(transform.position);
                        }
                    }
                    finally { Overlaps.Return(colliders); }
                }

                velocityVector.y += acceleration * dt;
                transform.position += (Vector3)(direction * step);
                if (!UsesFlightTimeInsteadOfRange) remaining -= step;
                travel += step;
                if (UsesFlightTimeInsteadOfRange || remaining > 0f) return true;
                End(impactSound: false);
                return false;
            }
            finally { Casts.Return(hits); }
        }

        private static int PulseProgress(PeashooterExPulses pea, CycloneHits cyclone, RoundaboutExHits rebound) =>
            pea?.Remaining ?? cyclone?.Remaining ?? rebound?.Remaining ?? 0;

        private void FreezePulse(Vector2 bodyPoint, Vector2 impactPoint, float traveled,
                                 PeashooterExPulses pea, CycloneHits cyclone, RoundaboutExHits rebound)
        {
            if (pea != null || rebound != null)
            {
                // Peashot's HitFxRoot sits 188 pixels ahead of the body. Roundabout uses its root.
                var sparkPoint = pea != null ? bodyPoint + direction * (188f * projectilePixelScale) : bodyPoint;
                mod.Effects.Spawn(new Vector3(sparkPoint.x, sparkPoint.y, transform.position.z),
                    mod.Atlas.SharedExContactEffect(), 0f, ScaleSystem.ImpactSparkWorldSize, true, origin: "weapon-ex-contact");
            }
            if (pea != null)
                StopOnPulse(bodyPoint, traveled, WeaponProfiles.PeashooterExFreezeSeconds, pea.Remaining == 0);
            else if (rebound != null)
                StopOnPulse(bodyPoint, traveled, WeaponProfiles.RoundaboutExFreezeSeconds, rebound.Remaining == 0);
            else
            {
                mod.Effects.Spawn(new Vector3(impactPoint.x, impactPoint.y, transform.position.z),
                    mod.Atlas.CycloneContactEffect(), 0f, ScaleSystem.ImpactSparkWorldSize, true, origin: "cyclone-contact");
                StopOnPulse(bodyPoint, traveled, WeaponProfiles.CycloneFreezeSeconds, cyclone != null && cyclone.Remaining == 0);
            }
        }

        private bool UsesCycloneShape => isEX && weaponName == "TwistUp";

        private int CastShape(Vector2 center, Vector2 box, float angle, RaycastHit2D[] results, float step, int mask)
        {
            if (box.x <= 0f) return Physics2D.CircleCastNonAlloc(center, radius, direction, results, step, mask);
            if (!UsesCycloneShape) return Physics2D.BoxCastNonAlloc(center, box, angle, direction, results, step, mask);
            // Conservative slices of prefab 5914's upright 48-to-180 px polygon.
            var scratch = Casts.Rent();
            try
            {
                int total = 0;
                for (int i = 0; i < CycloneStrips; i++)
                {
                    CycloneStrip(center, box, i, out var origin, out var size);
                    int count;
                    while ((count = Physics2D.BoxCastNonAlloc(origin, size, 0f, direction, scratch, step, mask)) == scratch.Length)
                        scratch = new RaycastHit2D[scratch.Length * 2];
                    if (total + count >= results.Length) return results.Length;
                    Array.Copy(scratch, 0, results, total, count);
                    total += count;
                }
                return total;
            }
            finally { Casts.Return(scratch); }
        }

        private int OverlapShape(Vector2 center, Vector2 box, float angle, Collider2D[] results)
        {
            if (box.x <= 0f) return Physics2D.OverlapCircleNonAlloc(center, radius, results, BulletCollisionMask);
            if (!UsesCycloneShape) return Physics2D.OverlapBoxNonAlloc(center, box, angle, results, BulletCollisionMask);
            var scratch = Overlaps.Rent();
            try
            {
                int total = 0;
                for (int i = 0; i < CycloneStrips; i++)
                {
                    CycloneStrip(center, box, i, out var origin, out var size);
                    int count;
                    while ((count = Physics2D.OverlapBoxNonAlloc(origin, size, 0f, scratch, BulletCollisionMask)) == scratch.Length)
                        scratch = new Collider2D[scratch.Length * 2];
                    if (total + count >= results.Length) return results.Length;
                    Array.Copy(scratch, 0, results, total, count);
                    total += count;
                }
                return total;
            }
            finally { Overlaps.Return(scratch); }
        }

        private const int CycloneStrips = 8;

        private static void CycloneStrip(Vector2 center, Vector2 box, int index, out Vector2 origin, out Vector2 size)
        {
            float width = 48f + 132f * (index + 1) / CycloneStrips;
            size = new Vector2(box.x * (width / 180f), box.y / CycloneStrips);
            origin = center + Vector2.up * (size.y * (index + .5f - CycloneStrips * .5f));
        }

        private RaycastHit2D ResolveFloorContact(Vector2 start, Vector2 box, float angle, float step, RaycastHit2D hit)
        {
            // A horizontal shot can start just grazing an exactly flat supporting face.
            // Re-sweep that same collider with clearance, so a ramp or wall in its
            // composite shape still blocks the projectile at the correct distance.
            if (Mathf.Abs(direction.y) >= 0.025f || hit.distance > 0.005f) return hit;
            Vector2 surface = hit.collider.ClosestPoint(start);
            float separation = start.y - surface.y;
            if (!BallisticRules.IsFlatStartContact(direction.y, hit.distance, surface.x - start.x, separation, radius))
            {
                // A ducking fingertip sits closer to the floor. Require a flat
                // supporting face below it before extending the launch clearance.
                if (!BallisticRules.IsLowFlatCandidate(surface.x - start.x, separation, radius) ||
                    !CupheadCombatSystem.TryTerrainRay(start, Vector2.down, radius, out var floor) ||
                    floor.collider != hit.collider || floor.normal.y < 0.999f)
                    return hit;
            }
            // The original-height ray retains short solid steps below the cleared cast.
            if (CupheadCombatSystem.TryTerrainRay(start, direction, step, out var centerHit) && centerHit.collider == hit.collider)
                return centerHit;
            Vector2 cleared = start + Vector2.up * (Mathf.Max(0f, radius - separation) + 0.01f);
            var grazing = Casts.Rent();
            try
            {
                int count;
                while ((count = CastShape(cleared, box, angle, grazing, step, CupheadCombatSystem.TerrainMask))
                        == grazing.Length)
                    grazing = new RaycastHit2D[grazing.Length * 2];
                RaycastHit2D nearest = default;
                for (int i = 0; i < count; i++)
                {
                    var candidate = grazing[i];
                    if (candidate.collider == hit.collider && (nearest.collider == null || candidate.distance < nearest.distance))
                        nearest = candidate;
                }
                return nearest;
            }
            finally { Casts.Return(grazing); }
        }

        private void PointArt(Vector2 heading)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);
        }

        private void Steer(float dt)
        {
            Vector2 start = transform.position;
            bool limited = !isEX && weaponName == "CrackshotHoming";
            float minDot = limited ? Mathf.Cos(WeaponProfiles.CrackshotCometMaxAngle * Mathf.Deg2Rad) : -1f;
            if (!IsTargetable(tracked) || trackedCollider == null || !trackedCollider.isActiveAndEnabled ||
                !CupheadCombatSystem.HasLineOfSight(start, trackedCollider, projectile: true) ||
                !WithinCone(start, tracked.transform.position, initialDirection, minDot))
                tracked = FindHomingTarget(start, out trackedCollider, initialDirection, minDot);

            if (tracked == null) return;
            Vector2 target = (Vector2)tracked.transform.position - start;
            if (target.sqrMagnitude <= .000001f) return;
            if (!isEX && weaponName == "Chaser")
            {
                float angle = Mathf.Atan2(direction.x * target.y - direction.y * target.x,
                    direction.x * target.x + direction.y * target.y);
                float age = Mathf.Max(0f, Time.time - born - dt);
                float step = BallisticRules.HomingStep(age, dt, WeaponProfiles.ChaserHomingDegreesPerSecond,
                    WeaponProfiles.ChaserHomingEaseSeconds) * Mathf.Deg2Rad;
                float heading = Mathf.Atan2(direction.y, direction.x) + Mathf.Clamp(angle, -step, step);
                direction = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
            }
            else direction = Vector2.MoveTowards(direction, target.normalized, WeaponProfiles.ChaserTurnRate * dt).normalized;
            PointArt(direction);
        }

        private static bool WithinCone(Vector2 start, Vector2 target, Vector2 heading, float minDot)
        {
            if (minDot <= -1f) return true;
            Vector2 offset = (target - start).normalized;
            return heading.x * offset.x + heading.y * offset.y >= minDot;
        }

        private static bool IsTargetable(HealthManager health) => health != null && !health.isDead &&
            !health.IsInvincible && health.isActiveAndEnabled;

        private static HealthManager FindHomingTarget(Vector2 start, out Collider2D selectedCollider,
                                                     Vector2 heading = default, float minDot = -1f)
        {
            HealthManager closest = null;
            selectedCollider = null;
            float best = float.PositiveInfinity;
            var colliders = Overlaps.Rent();
            try
            {
                int count;
                while ((count = Physics2D.OverlapCircleNonAlloc(start, WeaponProfiles.HomingScanRadius, colliders, BulletCollisionMask))
                        == colliders.Length)
                    colliders = new Collider2D[colliders.Length * 2];
                for (int i = 0; i < count; i++)
                {
                    var col = colliders[i];
                    if (col == null || !col.isActiveAndEnabled) continue;
                    var health = col.GetComponentInParent<HealthManager>();
                    if (!IsTargetable(health)) continue;
                    float distance = ((Vector2)health.transform.position - start).sqrMagnitude;
                    if (distance >= best || !WithinCone(start, health.transform.position, heading, minDot) ||
                        !CupheadCombatSystem.HasLineOfSight(start, col, projectile: true)) continue;
                    best = distance;
                    closest = health;
                    selectedCollider = col;
                }
                return closest;
            }
            finally { Overlaps.Return(colliders); }
        }

        private void SetFrame(Sprite frame)
        {
            if (renderer.sprite != frame) renderer.sprite = frame;
            if (frame != null)
            {
                float scale = ScaleSystem.SpriteScale(projectilePixelScale, frame.pixelsPerUnit,
                    WeaponProfiles.ProjectileSourcePpu) * artMultiplier;
                if (renderer.transform.localScale.x != scale) renderer.transform.localScale = Vector3.one * scale;
            }
        }

#if ATHENA_VERIFICATION
        private float SpriteExtent()
        {
            if (renderer == null || renderer.sprite == null) return 0f;
            var size = renderer.sprite.bounds.size;
            return Mathf.Max(size.x, size.y) * renderer.transform.localScale.x;
        }
#endif

        private void MoveToContact(Vector2 start, float distance)
        {
            if (distance > 0.0001f)
            {
                Vector2 point = start + direction * distance;
                transform.position = new Vector3(point.x, point.y, transform.position.z);
            }
        }

        private void StartLobberBounceArt()
        {
            introFrames = mod.Atlas.LobberBounce(bounces == 1);
            animationStart = Time.time;
            if (introFrames != null && renderer != null) SetFrame(introFrames[0]);
        }

        private void SpawnEffect(Sprite[] sequence, float size, bool impact)
        {
            mod.Effects.Spawn(transform.position, sequence, transform.rotation.eulerAngles.z, size, impact);
        }

        private void ShowImpact(Vector3 point, bool playSound = true, bool enemyImpact = false)
        {
            float extent = isEX ? ScaleSystem.ImpactExplosionEXWorldSize : ScaleSystem.ImpactSparkWorldSize;
            string phase = isEX && weaponName == "Crackshot" && homing ? "CrackshotLaunch" :
                weaponName == "Spread" && !isEX && optionA == 2f ? "SpreadLarge" : weaponName;
            Sprite[] sequence = enemyImpact && !isEX && weaponName == "Spread" ?
                mod.Atlas.SpreadContactEffect(phase == "SpreadLarge") :
                mod.Atlas.ImpactEffect(phase, isEX && weaponName != "CrackshotHoming");
            mod.Effects.Spawn(point, sequence, transform.rotation.eulerAngles.z, extent, true);
            if (playSound) CupheadAudioSystem.PlayImpact(phase == "SpreadLarge" ? "Spread" : phase, isEX);
        }

        private void End(bool effect = true, bool impactSound = true, bool enemyImpact = false)
        {
            if (done) return;
            done = true;
            int projectileId = ProjectileId;
            var pool = mod?.Pool;

            try
            {
                if (effect && mod != null && mod.Atlas != null) ShowImpact(transform.position, impactSound, enemyImpact);
            }
            finally
            {
                if (ProjectileId == projectileId)
                {
                    if (pool != null) pool.Despawn(this);
                    else Destroy(gameObject);
                }
            }
        }

        internal void Release()
        {
            if (isEX && weaponName == "Crackshot") CupheadAudioSystem.StopTurretLoop(ProjectileId);
            done = true;
            owner = null;
            mod = null;
            tracked = null;
            trackedCollider = null;
            orbitBody = muzzleObstruction = null;
            frames = introFrames = trailFrames = null;
            contact.ProjectileId = 0;
            contact.ProjectileWeapon = null;
            contact.OriginalMilliDamage = 0;
            if (contact.Collider != null) contact.Collider.transform.localPosition = Vector3.zero;
            contact.SetPayload(default);
            previousPosition = Vector3.zero;
            lastFixedTime = 0f;
            if (renderer != null)
            {
                renderer.sprite = null;
                renderer.enabled = false;
                renderer.flipX = false;
                renderer.transform.localPosition = Vector3.zero;
                renderer.transform.localScale = Vector3.one;
            }
            ClearTrail(nearTrail);
            ClearTrail(farTrail);
        }

        private static void ClearTrail(SpriteRenderer trail)
        {
            if (trail == null) return;
            trail.sprite = null;
            trail.enabled = false;
        }

        internal static void ClearAll()
        {
            if (BulletPool.Instance != null)
            {
                BulletPool.Instance.DespawnAll();
            }
        }
    }

    /// <summary>
    /// Lightweight non-allocating visual animation effect component for Muzzle and Impact sparks.
    /// Runs for the exact duration of the sprite sequence at 24 FPS and recycles via VisualFXPool.
    /// Normalizes sprite bounds (PPU=1.0) to authentic target world size to prevent screen-covering effects.
    /// </summary>
    internal sealed class VisualFX : MonoBehaviour
    {
        private SpriteRenderer sr;
        private int poolLayer, poolOrder;
        private Sprite[] frames;
        private float birth;
        private float duration;
        private float frameRate;
        private Vector3 driftOrigin;
        private Vector2 driftVelocity;
        private bool realClock;
        private CupheadAnimationSystem attachment;
        private int attachmentOrder;
        internal ParryEffectKind ParryKind { get; private set; }

        internal void InitComponent(SpriteRenderer renderer)
        {
            sr = renderer;
            poolLayer = sr.sortingLayerID;
            poolOrder = sr.sortingOrder;
        }

#if ATHENA_VERIFICATION
        private float expectedExtent;
        private bool isImpact, reportProjectile;
#endif

        internal void Activate(Sprite[] fxFrames, float scale, float worldSize, bool impact, bool unscaled, bool projectile,
                               ParryEffectKind parry, CupheadAnimationSystem visual, int order,
                               float framesPerSecond, Vector2 drift)
        {
            frames = fxFrames;
            ParryKind = parry;
            sr.color = parry == ParryEffectKind.Preview ? new Color(1f, .45f, .75f, 1f) : Color.white;
            attachment = visual;
            attachmentOrder = order;
            if (attachment != null) FollowAttachment();
            realClock = unscaled;
            birth = realClock ? Time.unscaledTime : Time.time;
            frameRate = framesPerSecond;
            duration = frames.Length / frameRate;
            driftOrigin = transform.position;
            driftVelocity = drift;
            transform.localScale = Vector3.one * scale;
#if ATHENA_VERIFICATION
            expectedExtent = worldSize;
            isImpact = impact;
            reportProjectile = projectile;
            if (reportProjectile) AthenaProbe.ExpectEffect(isImpact, expectedExtent, frames, scale);
#endif
            SetFrame(0);
        }

        private int lastFrame;

        private void SetFrame(int index)
        {
            lastFrame = index;
            sr.sprite = frames[index];
#if ATHENA_VERIFICATION
            if (reportProjectile && sr.sprite != null) AthenaProbe.ObserveEffect(isImpact, index, expectedExtent, sr.bounds.size, sr.sprite.bounds.size, transform.lossyScale);
#endif
        }

        internal void Release()
        {
            frames = null;
            attachment = null;
            attachmentOrder = 0;
            driftVelocity = Vector2.zero;
            ParryKind = ParryEffectKind.None;
            if (sr != null)
            {
                sr.sprite = null;
                sr.flipX = false;
                sr.sortingLayerID = poolLayer;
                sr.sortingOrder = poolOrder;
            }
        }

        internal void FollowAttachment()
        {
            if (attachment == null) return;
            if (!attachment.HasRenderer)
            {
                VisualFXPool.Instance?.Despawn(this);
                return;
            }
            transform.position = attachment.ParryVisualCenter;
            sr.flipX = !attachment.FacingRight;
            sr.sortingLayerID = attachment.SortingLayerId;
            sr.sortingOrder = attachment.SortingOrder + attachmentOrder;
        }

        private void Update()
        {
            if (frames == null) return;
            float age = (realClock ? Time.unscaledTime : Time.time) - birth;
            if (age >= duration)
            {
                VisualFXPool.Instance?.Despawn(this);
                return;
            }

            if (driftVelocity.sqrMagnitude > 0f)
                transform.position = driftOrigin + (Vector3)(driftVelocity * (age * (1f - age / duration)));
            int frame = Mathf.Min(frames.Length - 1, (int)(age * frameRate));
            if (frame != lastFrame) SetFrame(frame);
        }
    }
}
