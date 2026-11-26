using System;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class CupheadBullet : MonoBehaviour
    {
        private static RaycastHit2D[] CastBuffer = new RaycastHit2D[16];
        private static RaycastHit2D[] GrazingBuffer = new RaycastHit2D[16];
        private static Collider2D[] OverlapBuffer = new Collider2D[16];
        private static readonly int BulletCollisionMask = ~LayerMask.GetMask("Hero", "Ignore Raycast", "Hero Attack");
        private readonly ImpactHistory impacts = new ImpactHistory(8);
        private readonly PeashooterExPulses peaExPulseHistory = new PeashooterExPulses();
        private readonly CycloneHits cycloneHistory = new CycloneHits();

        private ModEntry mod;
        private HeroController owner;
        private Vector2 direction;
        private float speed, remaining;
        private int damage;
        private bool done, homing, isEX;
        private string weaponName;
        private HealthManager tracked;
        private Collider2D orbitBody, muzzleObstruction;
        private float orbitAngle;
        private int turretShotsRemaining;
        private float nextTurretShot;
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

        internal static bool Spawn(ModEntry mod, HeroController owner, Vector3 pos, Vector2 direction, int damage, float speed, float range, bool homing, string weaponName, bool isEX = false, float optionA = 0f, float optionB = 0f, Collider2D muzzleObstruction = null)
        {
            var pool = BulletPool.Instance;
            var bullet = pool?.Spawn();
            if (bullet == null) return false;

            try
            {
                bullet.Init(mod, owner, pos, direction, damage, speed, range, homing, weaponName, isEX, optionA, optionB, muzzleObstruction);
                return true;
            }
            catch
            {
                pool.Despawn(bullet);
                throw;
            }
        }

        private void Awake()
        {
            var visual = transform.Find("Visual");
            if (visual != null) renderer = visual.GetComponent<SpriteRenderer>();
        }

        internal void Init(ModEntry modRef, HeroController ownerRef, Vector3 pos, Vector2 dir, int dmg, float spd, float rng, bool home, string wName, bool ex, float optA, float optB, Collider2D obstruction)
        {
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
            done = false;
            altered = false;
            travel = 0f;
            born = Time.time;
            tracked = null;
            muzzleObstruction = obstruction;
            orbitBody = ex && wName == "Chaser" ? owner.GetComponent<Collider2D>() : null;
            orbitAngle = Mathf.Atan2(direction.y, direction.x);
            turretShotsRemaining = ex && wName == "Crackshot" ? BallisticRules.TurretShots : 0;
            bounces = wName == "Lobber" ? (ex ? 1 : 2) : 0;
            impacts.Clear();
            peaExPulseHistory.Clear();
            cycloneHistory.Clear();
            pierceCount = ex ? (wName == "Peashooter" ? 5 : wName == "Roundabout" ? 7 :
                               wName == "Converge" || wName == "TwistUp" ? int.MaxValue : 1)
                             : wName == "Converge" ? int.MaxValue : 1;

            ResetPresentation(pos);
            PointArt(dir);

            radius = ex
                ? ((wName == "Spread" || wName == "Chaser") ? 0.40f :
                   (wName == "Lobber" || wName == "Roundabout") ? 0.65f : wName == "ChargeFull" ? mod.MotionScale * BallisticRules.ChargeExRadiusPixels :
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

            contact.ProjectileId = ++nextProjectileId;
            contact.ProjectileWeapon = weaponName;
            mod.TraceProjectile(contact.ProjectileId, "spawn", wName, ex, renderer, pos, direction, damage, radius, speed, remaining);
            initialDirection = direction;
            velocityVector = initialDirection * speed;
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
            try
            {
                previousPosition = transform.position;
                lastFixedTime = Time.fixedTime;
                float age = Time.time - born;
                if (BallisticRules.LobberFuseElapsed(isEX, weaponName, age))
                {
                    // Use the existing EX detonation FX. The evidence gives a timer,
                    // but no additional blast radius for Hallownest damage.
                    End();
                    return;
                }
                if (age > 6f || remaining <= 0f) { End(impactSound: false); return; }

                if (CupheadCombatSystem.IsSolid(muzzleObstruction))
                {
                    var hit = CupheadCombatSystem.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Nail, direction);
                    CupheadCombatSystem.HitCupheadContact(owner, muzzleObstruction, transform.position, contact, impacts, hit,
                        !isEX, rapidProjectile: true, weaponDamage: true);
                    End();
                    return;
                }
                muzzleObstruction = null;

                if (isEX && weaponName == "ChargeFull")
                {
                    Vector2 center = transform.position;
                    HitArea(center, center, radius);
                    if (done) return;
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

                float dt = Time.fixedDeltaTime;
                bool stagePending = !altered && (weaponName == "Roundabout" || weaponName == "Crackshot");
                if (stagePending)
                {
                    float first = BallisticRules.TimeToStage(speed, travel, optionA, dt);
                    if (first > 0f && !Sweep(direction * (speed * first), first, 0f, out _)) return;
                    if (travel + 0.0001f >= optionA) BeginSecondStage();
                    dt -= first;
                    if (TurretAnchored) return;
                }

                while (dt > 0.000001f)
                {
                    float acceleration = weaponName == "Lobber" ? BallisticRules.LobberAcceleration(mod.MotionScale, isEX)
                        : weaponName == "TwistUp" ? BallisticRules.TwistUpAcceleration(mod.MotionScale, optionA) : 0f;
                    Vector2 displacement;
                    if (acceleration != 0f)
                    {
                        displacement = new Vector2(velocityVector.x * dt,
                            BallisticRules.Displacement(velocityVector.y, acceleration, dt));
                    }
                    else
                    {
                        if (homing) Steer(dt);
                        displacement = direction * (speed * dt);
                    }
                    if (!Sweep(displacement, dt, acceleration, out float elapsed)) return;
                    dt -= elapsed;
                }
            }
            catch (Exception e)
            {
                End(false);
                activeMod?.Fail(e);
            }
        }

        private void LateUpdate()
        {
            if (done || renderer == null || GameManager.instance == null || GameManager.instance.isPaused) return;
            float alpha = MuzzleRules.Interpolation(Time.time, lastFixedTime, Time.fixedDeltaTime);
            renderer.transform.position = Vector3.Lerp(previousPosition, transform.position, alpha);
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
            Vector2 start = transform.position;
            int count;
            while ((count = Physics2D.CircleCastNonAlloc(start, radius, direction, CastBuffer, remaining, BulletCollisionMask))
                    == CastBuffer.Length)
                Array.Resize(ref CastBuffer, CastBuffer.Length * 2);
            for (int i = 0; i < count; i++)
            {
                if (CupheadCombatSystem.IsSolid(CastBuffer[i].collider))
                    CastBuffer[i] = ResolveFloorContact(start, remaining, CastBuffer[i]);
            }
            CupheadCombatSystem.SortHits(CastBuffer, count);
            var hit = CupheadCombatSystem.CreateHit(owner, damage, AttackTypes.Spell, direction);
            for (int i = 0; i < count; i++)
            {
                var sample = CastBuffer[i];
                var collider = sample.collider;
                if (CupheadCombatSystem.BelongsToHero(collider, owner)) continue;
                bool contacted = CupheadCombatSystem.HitCupheadContact(owner, collider, sample.point, contact, impacts, hit,
                    false, weaponDamage: true);
                if (done) return;
                if (contacted) ShowImpact(new Vector3(sample.point.x, sample.point.y, transform.position.z));
                if (CupheadCombatSystem.IsSolid(collider)) break;
            }
        }

        private void TickOrbit(float age)
        {
            Vector2 center = orbitBody.bounds.center;
            var extents = orbitBody.bounds.extents;
            float distance = BallisticRules.OrbitDistance(Mathf.Max(extents.x, extents.y) + radius, mod.MotionScale, age);
            float angle = BallisticRules.OrbitAngle(orbitAngle, age, speed, remaining);
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 point = center + distance * direction;
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            bool clear = CupheadCombatSystem.HasLineOfSight(center, point);
            if (renderer != null) renderer.enabled = clear;
            if (clear && HitArea(point, center, radius)) End();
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

        internal void LaunchTurret(Vector2 heading)
        {
            homing = true;
            damage = BallisticRules.TurretParryDamage;
            speed = optionB;
            direction = heading.normalized;
            PointArt(direction);
            born = Time.time;
        }

        private void TickTurret()
        {
            if (Time.time < nextTurretShot) return;
            Vector2 start = transform.position;
            var target = FindHomingTarget(start, requireLineOfSight: true);
            if (target == null) return;
            Vector2 heading = ((Vector2)target.transform.position - start).normalized;
            int shotDamage = BallisticRules.TurretShotDamage(BallisticRules.TurretShots - turretShotsRemaining);
            if (!Spawn(mod, owner, transform.position, heading, shotDamage, optionB, remaining, true, "CrackshotHoming", true))
                return;
            nextTurretShot = Time.time + BallisticRules.TurretCadenceSeconds;
            CupheadAudioSystem.PlayEX("Crackshot");
            if (--turretShotsRemaining == 0) End(impactSound: false);
        }

        private bool HitArea(Vector2 center, Vector2 origin, float extent)
        {
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(center, extent, OverlapBuffer, BulletCollisionMask))
                    == OverlapBuffer.Length)
                Array.Resize(ref OverlapBuffer, OverlapBuffer.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var col = OverlapBuffer[i];
                if (CupheadCombatSystem.BelongsToHero(col, owner) || !CupheadCombatSystem.HasLineOfSight(origin, col)) continue;
                Vector2 point = col.ClosestPoint(center);
                var hit = CupheadCombatSystem.CreateHit(owner, damage, AttackTypes.Spell, (point - origin).normalized);
                bool contacted = CupheadCombatSystem.HitCupheadContact(owner, col, point, contact, impacts, hit, false, weaponDamage: true);
                if (done || contacted && orbitBody != null) return true;
            }
            return false;
        }

        private float animationStart;

        private void SetAnimation(string key, float size)
        {
            var animation = mod.Atlas.Projectile(key, isEX && key != "CrackshotHoming");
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
            artScale = key == "Peashooter" ? mod.Atlas.ScaleSequenceWidth(frames, size) : mod.Atlas.ScaleSequence(frames, size);
            renderer.transform.localScale = Vector3.one * artScale;
            SetFrame(frames[0]);
        }

        private void BeginSecondStage()
        {
            altered = true;
            if (weaponName == "Roundabout")
            {
                direction = -initialDirection;
                speed *= BallisticRules.RoundaboutReturnMultiplier;
                velocityVector = direction * speed;
                PointArt(direction);
                if (!isEX) pierceCount = 5;
                impacts.Clear();
                if (!isEX) SetAnimation("RoundaboutReturn", 0.65f);
            }
            else if (isEX)
            {
                nextTurretShot = Time.time;
            }
            else
            {
                SpawnEffect(mod.Atlas.ImpactEffect("Crackshot"), ScaleSystem.ImpactSparkWorldSize, true);
                weaponName = "CrackshotHoming";
                homing = true;
                speed = optionB;
                damage = BallisticRules.CrackshotCometDamage;
                SetAnimation(weaponName, 0.70f);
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
            elapsed = dt;
            float step = Mathf.Min(remaining, displacement.magnitude);
            if (step <= 0.000001f)
            {
                velocityVector.y += acceleration * dt;
                return true;
            }
            direction = displacement.normalized;
            Vector2 start = transform.position;
            int count;
            while ((count = Physics2D.CircleCastNonAlloc(start, radius, direction, CastBuffer, step, BulletCollisionMask))
                    == CastBuffer.Length)
                Array.Resize(ref CastBuffer, CastBuffer.Length * 2);
            for (int i = 0; i < count; i++)
            {
                if (weaponName != "Lobber" && CupheadCombatSystem.IsSolid(CastBuffer[i].collider))
                    CastBuffer[i] = ResolveFloorContact(start, step, CastBuffer[i]);
            }
            CupheadCombatSystem.SortHits(CastBuffer, count);
            var hitPayload = CupheadCombatSystem.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Nail, direction);
            var pulses = isEX && weaponName == "Peashooter" ? peaExPulseHistory : null;
            var cyclone = isEX && weaponName == "TwistUp" ? cycloneHistory : null;
            float spacing = BallisticRules.PeashooterExPulseDistancePixels * mod.MotionScale;
            for (int i = 0; i < count; i++)
            {
                var hit = CastBuffer[i];
                var collider = hit.collider;
                if (CupheadCombatSystem.BelongsToHero(collider, owner)) continue;
                bool contacted = !TurretDeploying && CupheadCombatSystem.HitCupheadContact(owner, collider, hit.centroid,
                    contact, impacts, hitPayload, !isEX, rapidProjectile: true, pulses: pulses,
                    distance: travel + hit.distance, spacing: spacing, weaponDamage: true, cyclone: cyclone);
                if (done) return false;
                if (contacted)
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
                if (!CupheadCombatSystem.IsSolid(collider)) continue;

                if (weaponName == "Lobber" && bounces > 0 && hit.normal.y > 0.3f)
                {
                    float contactTime = dt * Mathf.Clamp01(hit.distance / step);
                    Vector2 atContact = velocityVector + Vector2.up * (acceleration * contactTime);
                    if (atContact.y < 0f)
                    {
                        bounces--;
                        velocityVector = Vector2.Reflect(atContact, hit.normal);
                        velocityVector.y = Mathf.Max(2f, velocityVector.y * 1.3f - 800f * mod.MotionScale);
                        transform.position = new Vector3(hit.centroid.x + hit.normal.x * 0.04f,
                            hit.centroid.y + hit.normal.y * 0.04f, transform.position.z);
                        remaining -= Mathf.Max(0.01f, hit.distance);
                        travel += hit.distance;
                        elapsed = Mathf.Max(0.000001f, contactTime);
                        if (remaining <= 0f) { End(); return false; }
                        return true;
                    }
                }
                MoveToContact(hit);
                End();
                return false;
            }

            if (count == 0 && !TurretDeploying)
            {
                int overlapCount;
                while ((overlapCount = Physics2D.OverlapCircleNonAlloc(start, radius, OverlapBuffer, BulletCollisionMask))
                        == OverlapBuffer.Length)
                    Array.Resize(ref OverlapBuffer, OverlapBuffer.Length * 2);
                for (int j = 0; j < overlapCount; j++)
                {
                    var col = OverlapBuffer[j];
                    if (CupheadCombatSystem.BelongsToHero(col, owner)) continue;
                    bool contacted = CupheadCombatSystem.HitCupheadContact(owner, col, start, contact, impacts, hitPayload,
                        !isEX, rapidProjectile: true, pulses: pulses, distance: travel, spacing: spacing,
                        weaponDamage: true, cyclone: cyclone);
                    if (done) return false;
                    if (!contacted) continue;
                    if (--pierceCount <= 0)
                    {
                        End();
                        return false;
                    }
                    ShowImpact(transform.position);
                }
            }

            velocityVector.y += acceleration * dt;
            transform.position += (Vector3)(direction * step);
            remaining -= step;
            travel += step;
            if (remaining > 0f) return true;
            End(impactSound: false);
            return false;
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
            int count;
            while ((count = Physics2D.CircleCastNonAlloc(cleared, radius, direction, GrazingBuffer, step, CupheadCombatSystem.TerrainMask))
                    == GrazingBuffer.Length)
                Array.Resize(ref GrazingBuffer, GrazingBuffer.Length * 2);
            RaycastHit2D nearest = default;
            for (int i = 0; i < count; i++)
            {
                var candidate = GrazingBuffer[i];
                if (candidate.collider == hit.collider && (nearest.collider == null || candidate.distance < nearest.distance))
                    nearest = candidate;
            }
            return nearest;
        }

        private void PointArt(Vector2 heading)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);
        }

        private void Steer(float dt)
        {
            Vector2 start = transform.position;
            if (tracked == null || tracked.isDead || !tracked.gameObject.activeInHierarchy)
            {
                tracked = FindHomingTarget(start, requireLineOfSight: isEX && weaponName.StartsWith("Crackshot", StringComparison.Ordinal));
            }

            if (tracked != null)
            {
                Vector2 targetDir = ((Vector2)tracked.transform.position - (Vector2)transform.position).normalized;
                direction = Vector2.MoveTowards(direction, targetDir, 8f * dt).normalized;
                PointArt(direction);
            }
        }

        private static HealthManager FindHomingTarget(Vector2 start, bool requireLineOfSight)
        {
            HealthManager closest = null;
            float best = 14f * 14f;
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(start, 9f, OverlapBuffer, BulletCollisionMask))
                    == OverlapBuffer.Length)
                Array.Resize(ref OverlapBuffer, OverlapBuffer.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var col = OverlapBuffer[i];
                if (col == null) continue;
                var health = col.GetComponentInParent<HealthManager>();
                if (health == null || health.isDead || !health.gameObject.activeInHierarchy) continue;
                float distance = ((Vector2)health.transform.position - start).sqrMagnitude;
                if (distance >= best || (requireLineOfSight &&
                    (health.IsInvincible || !CupheadCombatSystem.HasLineOfSight(start, col)))) continue;
                best = distance;
                closest = health;
            }
            return closest;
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

            try
            {
                if (effect && mod != null && mod.Atlas != null) ShowImpact(transform.position, impactSound);
            }
            finally
            {
                var pool = BulletPool.Instance;
                if (pool != null) pool.Despawn(this);
                else Destroy(gameObject);
            }
        }

        internal void Release()
        {
            done = true;
            owner = null;
            mod = null;
            tracked = null;
            orbitBody = muzzleObstruction = null;
            frames = null;
            contact.ProjectileId = 0;
            contact.ProjectileWeapon = null;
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
