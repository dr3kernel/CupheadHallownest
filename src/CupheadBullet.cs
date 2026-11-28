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
        private bool lobberGrounded;
        private float groundedAt;
        private float projectileFreezeUntil;
        private float reboundPhaseTime;
        private Vector2 launchPoint;
        private float spiralTime, spiralDirection;
        private Vector2 turretBasePos;
        private Collider2D lobberGround;
        private Vector3 lobberLocalAnchor;
        private bool LobberEx => isEX && weaponName == "Lobber";
        private bool RoundaboutEx => isEX && weaponName == "Roundabout";
        private bool TurretDeploying => isEX && weaponName == "Crackshot" && !altered;
        private bool TurretAnchored => isEX && weaponName == "Crackshot" && altered && !homing;
        private SpriteRenderer renderer;
        private Sprite[] frames;
        private float born;
        private Vector2 velocityVector, initialDirection;
        private float travel, optionA, optionB;
        private int bounces;
        private bool altered;
        private int pierceCount = 1;
        private float radius;
        private float artScale;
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
            float optionA, float optionB, Collider2D muzzleObstruction, bool deferOrbit, int originalMilliDamage = 0)
        {
            var pool = mod.Pool;
            var bullet = pool?.Spawn();
            if (bullet == null) return null;

            int projectileId = ++nextProjectileId;
            try
            {
                bullet.Init(projectileId, mod, owner, pos, direction, damage, speed, range, homing, weaponName, isEX, optionA, optionB,
                    muzzleObstruction, deferOrbit, originalMilliDamage);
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
        }

        private void Init(int projectileId, ModEntry modRef, HeroController ownerRef, Vector3 pos, Vector2 dir,
                          int dmg, float spd, float rng, bool home, string wName, bool ex, float optA, float optB,
                          Collider2D obstruction, bool deferOrbit, int originalMilliDamage)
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
            orbitBody = !deferOrbit && ex && wName == "Chaser" ? owner.GetComponent<Collider2D>() : null;
            orbitAngle = Mathf.Atan2(direction.y, direction.x);
            turretShotsRemaining = ex && wName == "Crackshot" ? BallisticRules.TurretShots : 0;
            bounces = wName == "Lobber" && !ex ? WeaponProfiles.LobberGroundBounces : 0;
            lobberGrounded = false;
            lobberGround = null;
            launchPoint = pos;
            turretBasePos = Vector2.zero;
            spiralTime = 0f;
            spiralDirection = MuzzleRules.FacesRight(dir.x, owner.cState.facingRight) ? 1f : -1f;
            groundedAt = reboundPhaseTime = 0f;
            projectileFreezeUntil = float.NegativeInfinity;
            impacts.Clear();
            peaExPulseHistory.Clear();
            timedExHits.Clear();
            reboundHits.Clear();
            // Repeated-hit EX projectiles stop according to their damage ledger.
            pierceCount = wName == "Converge" ||
                (ex && (wName == "Peashooter" || wName == "Roundabout" || wName == "TwistUp")) ? int.MaxValue : 1;

            ResetPresentation(pos);
            PointArt(dir);

            radius = ex
                ? ((wName == "Spread" || wName == "Chaser") ? 0.40f :
                   wName == "Lobber" ? WeaponProfiles.LobberExHostRadius : wName == "Roundabout" ? .65f : wName == "ChargeFull" ? mod.MotionScale * BallisticRules.ChargeExRadiusPixels :
                   wName == "Converge" ? mod.MotionScale * BallisticRules.ConvergeExHeightPixels * 0.5f : 0.50f)
                : ((wName == "Spread" || wName == "Chaser") ? 0.28f :
                   wName == "ChargeFull" ? 0.50f : BallisticRules.PeashooterRadius);

            float pixelScale = mod.Visual?.PixelScale ?? mod.VisualScale;
            float size = ex
                ? (wName == "Peashooter" ? MuzzleRules.PeashooterExWidthPixels * pixelScale :
                  (wName == "Spread" || wName == "Chaser") ? 0.85f :
                  wName == "ChargeFull" ? BallisticRules.ChargeExExtent : wName == "Lobber" ? 1.40f :
                  wName == "Converge" ? 3.00f : 1.50f)
                : (wName == "Peashooter" ? MuzzleRules.PeashooterWidthPixels * pixelScale :
                  wName == "Spread" ? 0.50f :
                  wName == "Chaser" ? 0.45f :
                  wName == "Roundabout" ? 0.65f :
                  wName == "Lobber" ? 0.60f :
                  wName == "ChargeFull" ? 1.35f :
                  wName == "Crackshot" ? 1.10f :
                  wName == "Converge" ? 1.25f :
                  wName == "TwistUp" ? 0.70f : 0.55f);

            SetAnimation(wName, size);
            if (!IsCurrent(projectileId)) return;
            if (renderer != null)
            {
                renderer.color = Color.white;
                renderer.enabled = true;
                var orig = owner.GetComponent<MeshRenderer>();
                if (orig != null)
                {
                    renderer.sortingLayerID = orig.sortingLayerID;
                    renderer.sortingOrder = orig.sortingOrder + 2;
                }
            }

            contact.SetPayload(CupheadCombatSystem.CreateHit(owner, damage, ex ? AttackTypes.Spell : AttackTypes.Nail, direction));

            initialDirection = direction;
            velocityVector = initialDirection * speed;
            mod.TraceProjectile(projectileId, "spawn", wName, ex, renderer, pos, direction, damage, radius, speed, remaining);
            if (!IsCurrent(projectileId)) return;
#if ATHENA_VERIFICATION
            AthenaProbe.ObserveProjectile("spawn", contact.ProjectileId, weaponName, isEX, damage, radius, size, remaining,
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
                float age = Time.time - born;
                if (lobberGrounded)
                {
                    if (lobberGround != null && lobberGround.isActiveAndEnabled)
                        transform.position = lobberGround.transform.TransformPoint(lobberLocalAnchor.x, lobberLocalAnchor.y, lobberLocalAnchor.z);
                    else lobberGround = null;
                    if (BallisticRules.LobberFuseElapsed(isEX, weaponName, Time.fixedTime - groundedAt))
                        DetonateLobber(transform.position);
                    return;
                }
                float dt = Mathf.Min(Time.fixedDeltaTime, Time.fixedTime - projectileFreezeUntil);
                if (dt <= .000001f) return;
                if (age > 6f || (!LobberEx && remaining <= 0f)) { End(impactSound: false); return; }

                if (CupheadCombatSystem.IsSolid(muzzleObstruction))
                {
                    int projectileId = contact.ProjectileId;
                    if (LobberEx)
                    {
                        Vector2 center = mod.Host.BodyCollider.bounds.center;
                        Vector2 offset = (Vector2)transform.position - center;
                        if (CupheadCombatSystem.TryTerrainRay(center, offset.normalized, offset.magnitude + radius, out var floor) &&
                            floor.collider == muzzleObstruction && floor.normal.y > .3f)
                        {
                            AnchorLobber(floor.collider, floor.point + floor.normal * radius, floor.normal);
                            return;
                        }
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
                    Vector2 center = transform.position;
                    int projectileId = contact.ProjectileId;
                    HitArea(center, center, radius);
                    if (!IsCurrent(projectileId)) return;
                    SpawnEffect(frames, BallisticRules.ChargeExExtent, true);
                    End(false);
                    return;
                }
                if (isEX && weaponName == "Converge")
                {
                    if (age >= BallisticRules.ConvergeExDuration) End(false);
                    else TickConvergeBeam();
                    return;
                }
                if (orbitBody != null)
                {
                    TickOrbit(age);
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
                bool stagePending = !altered && (weaponName == "Roundabout" || weaponName == "Crackshot");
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
                    float acceleration = lobber ? BallisticRules.LobberAcceleration(mod.MotionScale, isEX) :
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
                    if (lobber || twist)
                    {
                        displacement = new Vector2(velocityVector.x * slice,
                            BallisticRules.Displacement(velocityVector.y, acceleration, slice));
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
            if (frames == null || frames.Length <= 1 || renderer == null) return;
            int index = (int)((Time.time - animationStart) * 24f) % frames.Length;
            if (renderer.sprite != frames[index]) SetFrame(frames[index]);
        }

        private void TickConvergeBeam()
        {
            int projectileId = contact.ProjectileId;
            float offset = WeaponProfiles.ConvergeExOffsetPixels * mod.MotionScale;
            float halfLength = remaining * .5f;
            SweepBeamHalf(direction, halfLength + offset);
            if (IsCurrent(projectileId)) SweepBeamHalf(-direction, halfLength - offset);
        }

        private void SweepBeamHalf(Vector2 axis, float length)
        {
            if (length <= 0f) return;
            int projectileId = contact.ProjectileId;
            float thickness = Mathf.Min(mod.MotionScale, length);
            Vector2 origin = (Vector2)transform.position + axis * (thickness * .5f);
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

        private void AnchorLobber(Collider2D ground, Vector2 center, Vector2 normal)
        {
            lobberGrounded = true;
            lobberGround = ground;
            velocityVector = Vector2.zero;
            groundedAt = Time.fixedTime;
            Vector2 point = center + normal * .04f;
            var position = new Vector3(point.x, point.y, transform.position.z);
            lobberLocalAnchor = ground.transform.InverseTransformPoint(position);
            // Follow the local anchor while keeping ownership and lifetime in BulletPool.
            ResetPresentation(position);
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
            HitArea(point, point, radius);
            if (IsCurrent(projectileId)) End();
        }

        private void TickJumboRebound(float dt)
        {
            int projectileId = contact.ProjectileId;
            float duration = optionA / speed;
            if (!altered)
            {
                float step = Mathf.Min(dt, duration - reboundPhaseTime);
                float normalizedTime = Mathf.Min(1f, (reboundPhaseTime + step) / duration);
                float longitudinal = BallisticRules.ReboundOutDistance(normalizedTime, 1f, optionA);
                float lateral = Mathf.Sin(normalizedTime * Mathf.PI) * WeaponProfiles.RoundaboutExLateralPixels * mod.MotionScale;
                Vector2 perpendicular = new Vector2(-initialDirection.y, initialDirection.x);
                Vector2 next = launchPoint + initialDirection * longitudinal + perpendicular * lateral;
                bool moved = Sweep(next - (Vector2)transform.position, step, 0f, out float elapsed);
                if (!IsCurrent(projectileId)) return;
                reboundPhaseTime += elapsed;
                if (!moved || reboundPhaseTime + .000001f < duration) return;
                altered = true;
                reboundPhaseTime = 0f;
                dt -= step;
            }

            var body = mod.Host.BodyCollider.bounds;
            float reach = WeaponProfiles.RoundaboutExCatchPixels * mod.MotionScale;
            Vector2 position = transform.position;
            if (WithinBodyReach(position, body, reach)) { End(false); return; }
            if (dt <= .000001f) return;
            Vector2 toHero = (Vector2)body.center - position;
            direction = toHero.normalized;
            PointArt(direction);
            float eased = BallisticRules.ReboundReturnDistance(reboundPhaseTime + dt, duration, speed) -
                BallisticRules.ReboundReturnDistance(reboundPhaseTime, duration, speed);
            float advance = speed * dt + (WeaponProfiles.RoundaboutReturnMultiplier - 1f) * eased;
            bool movedBack = Sweep(direction * Mathf.Min(advance, toHero.magnitude), dt, 0f, out float used);
            if (!IsCurrent(projectileId)) return;
            reboundPhaseTime += used;
            if (movedBack && WithinBodyReach(transform.position, body, reach)) End(false);
        }

        private static bool WithinBodyReach(Vector2 point, Bounds body, float reach)
        {
            var nearest = new Vector2(Mathf.Clamp(point.x, body.min.x, body.max.x),
                Mathf.Clamp(point.y, body.min.y, body.max.y));
            return (point - nearest).sqrMagnitude <= reach * reach;
        }

        private void TickCyclone(float dt)
        {
            int projectileId = contact.ProjectileId;
            float t = spiralTime + dt;
            float offset = BallisticRules.LinearRateIntegral(WeaponProfiles.CycloneAngularStart,
                WeaponProfiles.CycloneAngularEnd, WeaponProfiles.CycloneEaseSeconds, t);
            float angle = Mathf.Atan2(initialDirection.y, initialDirection.x) + offset * spiralDirection * Mathf.Deg2Rad;
            float distance = BallisticRules.LinearRateIntegral(WeaponProfiles.CycloneRadialStart,
                WeaponProfiles.CycloneRadialEnd, WeaponProfiles.CycloneEaseSeconds, t) * mod.MotionScale;
            Vector2 next = launchPoint + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            Sweep(next - (Vector2)transform.position, dt, 0f, out float elapsed);
            if (IsCurrent(projectileId)) spiralTime += elapsed;
        }

        private void StopOnPulse(Vector2 center, float distance, float freeze, bool exhausted)
        {
            transform.position = new Vector3(center.x, center.y, transform.position.z);
            travel += distance;
            remaining -= distance;
            if (exhausted) { End(); return; }
            projectileFreezeUntil = Time.fixedTime + freeze;
            ShowImpact(transform.position);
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
            bool clear = CupheadCombatSystem.HasLineOfSight(center, point);
            if (renderer != null) renderer.enabled = clear;
            int projectileId = contact.ProjectileId;
            if (clear && HitArea(point, center, radius) && IsCurrent(projectileId)) End();
        }

        internal void ArmOrbit(HeroController hero)
        {
            if (owner == hero && !done && isEX && weaponName == "Chaser")
                orbitBody = hero.GetComponent<Collider2D>();
        }

        internal void ReleaseOrbit(HeroController hero)
        {
            if (owner != hero || orbitBody == null) return;
            orbitBody = null;
            homing = true;
            if (renderer != null && !renderer.enabled)
                ResetPresentation(hero.transform.position);
            if (renderer != null) renderer.enabled = true;
        }

        internal bool CanParryTurret(HeroController hero) => owner == hero && !done && TurretAnchored;

        private Vector2 TurretHover(float age) =>
            new Vector2(BallisticRules.TurretHoverOffsetX(age, initialDirection.x, mod.MotionScale),
                        BallisticRules.TurretHoverOffsetY(age, mod.MotionScale));

        internal Vector2 TurretHoverOffset => TurretAnchored ? TurretHover(Time.time - born) : Vector2.zero;

        internal Vector2 TurretPosition => TurretAnchored ? turretBasePos + TurretHoverOffset : (Vector2)transform.position;

        internal void LaunchTurret(Vector2 heading)
        {
            if (!TurretAnchored || done) return;
            Vector2 pos = TurretPosition;
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
            ResetPresentation(transform.position);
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
            CupheadAudioSystem.PlayEX("Crackshot");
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
                        !CupheadCombatSystem.HasLineOfSight(origin, col)) continue;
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

        private float animationStart;

        private void SetAnimation(string key, float size)
        {
            int projectileId = ProjectileId;
            var animation = mod.Atlas.Projectile(key, isEX && key != "CrackshotHoming");
            if (!IsCurrent(projectileId)) return;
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
            if (renderer == null) return;
            float pixelScale = mod.Visual?.PixelScale ?? mod.VisualScale;
            artScale = pixelScale;
            renderer.transform.localScale = Vector3.one * artScale;
            SetFrame(frames[0]);
        }

        private void BeginSecondStage()
        {
            int projectileId = ProjectileId;
            altered = true;
            if (weaponName == "Roundabout")
            {
                direction = -initialDirection;
                speed *= BallisticRules.RoundaboutReturnMultiplier;
                velocityVector = direction * speed;
                PointArt(direction);
                if (!isEX)
                {
                    damage = WeaponProfiles.RoundaboutReturnHostDamage;
                    if (contact.OriginalMilliDamage > 0)
                        contact.OriginalMilliDamage = WeaponProfiles.ToMilliDamage(WeaponProfiles.RoundaboutReturnOriginalDamage);
                    pierceCount = 5;
                    SetAnimation("RoundaboutReturn", 0.65f);
                    if (!IsCurrent(projectileId)) return;
                }
                impacts.Clear();
            }
            else if (isEX)
            {
                nextTurretShot = Time.time;
                turretBasePos = transform.position;
            }
            else
            {
                SpawnEffect(mod.Atlas.ImpactEffect("Crackshot"), ScaleSystem.ImpactSparkWorldSize, true);
                if (!IsCurrent(projectileId)) return;
                weaponName = "CrackshotHoming";
                homing = true;
                speed = optionB;
                damage = BallisticRules.CrackshotCometDamage;
                if (contact.OriginalMilliDamage > 0)
                    contact.OriginalMilliDamage = WeaponProfiles.ToMilliDamage(WeaponProfiles.CrackshotCometOriginalDamage);
                SetAnimation(weaponName, 0.70f);
                if (!IsCurrent(projectileId)) return;
            }
            contact.ProjectileWeapon = weaponName;
            mod.TraceProjectile(contact.ProjectileId, "second-stage", weaponName, isEX, renderer, transform.position, direction, damage, radius, speed, remaining);
#if ATHENA_VERIFICATION
            float stageExtent = weaponName == "CrackshotHoming" ? 0.70f : isEX ? 1.50f : 0.65f;
            AthenaProbe.ObserveProjectile("second-stage", contact.ProjectileId, weaponName, isEX, damage, radius,
                stageExtent, remaining, transform.position, direction, renderer, speed);
#endif
        }

        private bool Sweep(Vector2 displacement, float dt, float acceleration, out float elapsed)
        {
            int projectileId = contact.ProjectileId;
            elapsed = dt;
            float step = LobberEx ? displacement.magnitude : Mathf.Min(remaining, displacement.magnitude);
            if (step <= .000001f)
            {
                if (!LobberEx && remaining <= .000001f)
                {
                    End(impactSound: false);
                    return false;
                }
                velocityVector.y += acceleration * dt;
                return true;
            }
            direction = displacement.normalized;
            Vector2 start = transform.position;
            var hits = Casts.Rent();
            try
            {
                int count;
                while ((count = Physics2D.CircleCastNonAlloc(start, radius, direction, hits, step, BulletCollisionMask))
                        == hits.Length)
                    hits = new RaycastHit2D[hits.Length * 2];
                int contacts = 0;
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (weaponName != "Lobber" && CupheadCombatSystem.IsSolid(hit.collider))
                        hit = ResolveFloorContact(start, step, hit);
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
                    bool solid = CupheadCombatSystem.IsSolid(collider);
                    var enemy = LobberEx || TurretDeploying ? CupheadCombatSystem.FindEnemyBody(collider) : null;
                    if (LobberEx && enemy != null)
                    {
                        DetonateLobber(start + direction * hit.distance, collider);
                        return false;
                    }
                    if (LobberEx && solid && hit.normal.y > .3f && velocityVector.y + acceleration * dt < 0f)
                    {
                        AnchorLobber(collider, hit.centroid, hit.normal);
                        return false;
                    }
                    int budget = PulseProgress(pulses, timedHits, rebound);
                    bool contacted = (!TurretDeploying || IsTargetable(enemy)) && CupheadCombatSystem.HitCupheadContact(
                        owner, collider, hit.centroid, contact, impacts, hitPayload, !isEX, rapidProjectile: true, pulses: pulses,
                        distance: travel + hit.distance, spacing: spacing, weaponDamage: true, cyclone: timedHits, rebound: rebound);
                    if (!IsCurrent(projectileId)) return false;
                    if (PulseProgress(pulses, timedHits, rebound) != budget)
                    {
                        elapsed = dt * Mathf.Clamp01(hit.distance / step);
                        FreezePulse(start + direction * hit.distance, hit.distance, pulses, timedHits, rebound);
                        return false;
                    }
                    if (contacted && !TurretDeploying)
                    {
                        if (--pierceCount <= 0)
                        {
                            MoveToContact(hit);
                            End();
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
                            bounces--;
                            velocityVector = Vector2.Reflect(atContact, hit.normal);
                            velocityVector.y = Mathf.Max(WeaponProfiles.LobberBounceMinimum,
                                velocityVector.y * WeaponProfiles.LobberBounceRatio - WeaponProfiles.LobberBounceLossPixels * mod.MotionScale);
                            transform.position = new Vector3(hit.centroid.x + hit.normal.x * 0.04f,
                                hit.centroid.y + hit.normal.y * 0.04f, transform.position.z);
                            if (!LobberEx) remaining -= Mathf.Max(0.01f, hit.distance);
                            travel += hit.distance;
                            elapsed = Mathf.Max(0.000001f, contactTime);
                            if (!LobberEx && remaining <= 0f) { End(); return false; }
                            return true;
                        }
                    }
                    MoveToContact(hit);
                    End();
                    return false;
                }

                if (count == 0)
                {
                    var colliders = Overlaps.Rent();
                    try
                    {
                        int overlapCount;
                        while ((overlapCount = Physics2D.OverlapCircleNonAlloc(start, radius, colliders, BulletCollisionMask))
                                == colliders.Length)
                            colliders = new Collider2D[colliders.Length * 2];
                        for (int j = 0; j < overlapCount; j++)
                        {
                            var col = colliders[j];
                            if (CupheadCombatSystem.BelongsToHero(col, owner) || !col.isActiveAndEnabled ||
                                !CupheadCombatSystem.HasLineOfSight(start, col)) continue;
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
                                FreezePulse(start, 0f, pulses, timedHits, rebound);
                                return false;
                            }
                            if (!contacted || TurretDeploying) continue;
                            if (--pierceCount <= 0)
                            {
                                End();
                                return false;
                            }
                            ShowImpact(transform.position);
                        }
                    }
                    finally { Overlaps.Return(colliders); }
                }

                velocityVector.y += acceleration * dt;
                transform.position += (Vector3)(direction * step);
                if (!LobberEx) remaining -= step;
                travel += step;
                if (LobberEx || remaining > 0f) return true;
                End(impactSound: false);
                return false;
            }
            finally { Casts.Return(hits); }
        }

        private static int PulseProgress(PeashooterExPulses pea, CycloneHits cyclone, RoundaboutExHits rebound) =>
            pea?.Remaining ?? cyclone?.Remaining ?? rebound?.Remaining ?? 0;

        private void FreezePulse(Vector2 point, float traveled, PeashooterExPulses pea, CycloneHits cyclone, RoundaboutExHits rebound)
        {
            if (pea != null)
                StopOnPulse(point, traveled, WeaponProfiles.PeashooterExFreezeSeconds, pea.Remaining == 0);
            else if (rebound != null)
                StopOnPulse(point, traveled, WeaponProfiles.RoundaboutExFreezeSeconds, rebound.Remaining == 0);
            else
                StopOnPulse(point, traveled, WeaponProfiles.CycloneFreezeSeconds, cyclone != null && cyclone.Remaining == 0);
        }

        private RaycastHit2D ResolveFloorContact(Vector2 start, float step, RaycastHit2D hit)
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
                while ((count = Physics2D.CircleCastNonAlloc(cleared, radius, direction, grazing, step, CupheadCombatSystem.TerrainMask))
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
                !CupheadCombatSystem.HasLineOfSight(start, trackedCollider) ||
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
                        !CupheadCombatSystem.HasLineOfSight(start, col)) continue;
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
            renderer.sprite = frame;
        }

        private void MoveToContact(RaycastHit2D hit)
        {
            if (hit.distance > 0.0001f)
                transform.position = new Vector3(hit.point.x, hit.point.y, transform.position.z);
        }

        private void SpawnEffect(Sprite[] sequence, float size, bool impact)
        {
            mod.Effects.Spawn(transform.position, sequence, transform.rotation.eulerAngles.z, size, impact);
        }

        private void ShowImpact(Vector3 point, bool playSound = true)
        {
            float extent = isEX ? ScaleSystem.ImpactExplosionEXWorldSize : ScaleSystem.ImpactSparkWorldSize;
            Sprite[] sequence = mod.Atlas.ImpactEffect(weaponName, isEX && weaponName != "CrackshotHoming");
            mod.Effects.Spawn(point, sequence, transform.rotation.eulerAngles.z, extent, true);
            if (playSound) CupheadAudioSystem.PlayImpact(weaponName, isEX);
        }

        private void End(bool effect = true, bool impactSound = true)
        {
            if (done) return;
            done = true;
            int projectileId = ProjectileId;
            var pool = mod?.Pool;

            try
            {
                if (effect && mod != null && mod.Atlas != null) ShowImpact(transform.position, impactSound);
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
            done = true;
            owner = null;
            mod = null;
            tracked = null;
            trackedCollider = null;
            lobberGround = null;
            orbitBody = muzzleObstruction = null;
            frames = null;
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
                renderer.transform.localPosition = Vector3.zero;
                renderer.transform.localScale = Vector3.one;
            }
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
                               ParryEffectKind parry, CupheadAnimationSystem visual, int order)
        {
            frames = fxFrames;
            ParryKind = parry;
            sr.color = parry == ParryEffectKind.Preview ? new Color(1f, .45f, .75f, 1f) : Color.white;
            attachment = visual;
            attachmentOrder = order;
            if (attachment != null) FollowAttachment();
            realClock = unscaled;
            birth = realClock ? Time.unscaledTime : Time.time;
            duration = ParryArt.Duration(frames.Length);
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

            int frame = Mathf.Min(frames.Length - 1, (int)(age * ParryArt.FramesPerSecond));
            if (frame != lastFrame) SetFrame(frame);
        }
    }
}
