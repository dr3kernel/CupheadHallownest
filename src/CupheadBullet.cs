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

        private ModEntry mod;
        private HeroController owner;
        private Vector2 direction;
        private float speed, remaining;
        private int damage;
        private bool done, homing, isEX;
        private string weaponName;
        private HealthManager tracked;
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
        private AttackContact contact;
#if ATHENA_VERIFICATION
        private static int nextProjectileId;
#endif

        internal void SetContact(AttackContact value) { contact = value; }

        internal static void Spawn(ModEntry mod, HeroController owner, Vector3 pos, Vector2 direction, int damage, float speed, float range, bool homing, string weaponName, bool isEX = false, float optionA = 0f, float optionB = 0f)
        {
            var bullet = BulletPool.Instance != null ? BulletPool.Instance.Spawn() : null;
            if (bullet == null) return;

            bullet.Init(mod, owner, pos, direction, damage, speed, range, homing, weaponName, isEX, optionA, optionB);
        }

        private void Awake()
        {
            var visual = transform.Find("Visual");
            if (visual != null) renderer = visual.GetComponent<SpriteRenderer>();
        }

        internal void Init(ModEntry modRef, HeroController ownerRef, Vector3 pos, Vector2 dir, int dmg, float spd, float rng, bool home, string wName, bool ex, float optA, float optB)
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
            bounces = wName == "Lobber" ? (ex ? 1 : 2) : 0;
            impacts.Clear();
            pierceCount = ex ? (wName == "Peashooter" ? 5 : wName == "Roundabout" ? 7 : wName == "Converge" ? 3 : 1)
                             : wName == "Converge" ? int.MaxValue : 1;

            transform.position = pos;
            PointArt(dir);

            radius = ex
                ? ((wName == "Spread" || wName == "Chaser") ? 0.40f :
                   (wName == "Lobber" || wName == "Roundabout") ? 0.65f : wName == "ChargeFull" ? 0.75f : 0.50f)
                : ((wName == "Spread" || wName == "Chaser") ? 0.28f :
                   wName == "ChargeFull" ? 0.50f : BallisticRules.PeashooterRadius);

            float size = ex
                ? (wName == "Peashooter" ? 2.20f :
                  (wName == "Spread" || wName == "Chaser") ? 0.85f :
                  (wName == "ChargeFull" || wName == "Lobber") ? 1.40f :
                  wName == "Converge" ? 3.00f : 1.50f)
                : (wName == "Peashooter" ? BallisticRules.PeashooterExtent :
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
                var orig = owner.GetComponent<MeshRenderer>();
                if (orig != null)
                {
                    renderer.sortingLayerID = orig.sortingLayerID;
                    renderer.sortingOrder = orig.sortingOrder + 2;
                }
            }

            contact.SetPayload(InteractionBridge.CreateHit(owner, damage, ex ? AttackTypes.Spell : AttackTypes.Nail, direction));

            float muzzleSize = ex ? ScaleSystem.MuzzleFlashEXWorldSize : ScaleSystem.MuzzleFlashWorldSize;
            SpawnEffect(mod.Atlas.MuzzleFlash(wName), muzzleSize, false);

            initialDirection = direction;
            velocityVector = initialDirection * speed;
#if ATHENA_VERIFICATION
            contact.ProjectileId = ++nextProjectileId;
            contact.ProjectileWeapon = weaponName;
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

            try
            {
                float age = Time.time - born;
                if (age > 6f || remaining <= 0f) { End(); return; }

                float dt = Time.fixedDeltaTime;
                bool stagePending = !altered && (weaponName == "Roundabout" || (weaponName == "Crackshot" && !isEX));
                if (stagePending)
                {
                    float first = BallisticRules.TimeToStage(speed, travel, optionA, dt);
                    if (first > 0f && !Sweep(direction * (speed * first), first, 0f, out _)) return;
                    if (travel + 0.0001f >= optionA) BeginSecondStage();
                    dt -= first;
                }

                while (dt > 0.000001f)
                {
                    float acceleration = weaponName == "Lobber" ? BallisticRules.LobberAcceleration(mod.MotionScale)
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

                if (frames != null && frames.Length > 1 && renderer != null)
                {
                    int idx = (int)((Time.time - animationStart) * 24f) % frames.Length;
                    if (renderer.sprite != frames[idx]) SetFrame(frames[idx]);
                }
            }
            catch (Exception e)
            {
                End(false);
                mod.Fail(e);
            }
        }

        private float animationStart;

        private void SetAnimation(string key, float size)
        {
            var animation = mod.Atlas.Projectile(key, isEX);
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
            artScale = mod.Atlas.ScaleSequence(frames, size);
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
                pierceCount = 5;
                impacts.Clear();
                if (!isEX) SetAnimation("RoundaboutReturn", 0.65f);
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
#if ATHENA_VERIFICATION
            contact.ProjectileWeapon = weaponName;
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
                if (weaponName != "Lobber" && InteractionBridge.IsSolid(CastBuffer[i].collider))
                    CastBuffer[i] = ResolveFloorContact(start, step, CastBuffer[i]);
            }
            InteractionBridge.SortHits(CastBuffer, count);
            var hitPayload = InteractionBridge.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Nail, direction);
            for (int i = 0; i < count; i++)
            {
                var hit = CastBuffer[i];
                var collider = hit.collider;
                if (InteractionBridge.BelongsToHero(collider, owner)) continue;
                if (InteractionBridge.HitCupheadContact(owner, collider, hit.centroid, contact, impacts, hitPayload, !isEX,
                        rapidProjectile: true) &&
                    --pierceCount <= 0)
                {
                    MoveToContact(hit);
                    End();
                    return false;
                }
                if (!InteractionBridge.IsSolid(collider)) continue;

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

            if (count == 0 && step > 0f)
            {
                int overlapCount = Physics2D.OverlapCircleNonAlloc(start, radius, OverlapBuffer, BulletCollisionMask);
                for (int j = 0; j < overlapCount; j++)
                {
                    var col = OverlapBuffer[j];
                    if (InteractionBridge.BelongsToHero(col, owner)) continue;
                    if (InteractionBridge.HitCupheadContact(owner, col, start, contact, impacts, hitPayload, !isEX, rapidProjectile: true) &&
                        --pierceCount <= 0)
                    {
                        End();
                        return false;
                    }
                }
            }

            velocityVector.y += acceleration * dt;
            transform.position += (Vector3)(direction * step);
            remaining -= step;
            travel += step;
            if (remaining > 0f) return true;
            End();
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
                return hit;
            Vector2 cleared = start + Vector2.up * (Mathf.Max(0f, radius - separation) + 0.01f);
            int count;
            while ((count = Physics2D.CircleCastNonAlloc(cleared, radius, direction, GrazingBuffer, step, InteractionBridge.TerrainMask))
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
                tracked = null;
                float best = 14f;
                int count;
                while ((count = Physics2D.OverlapCircleNonAlloc(start, 9f, OverlapBuffer, BulletCollisionMask))
                        == OverlapBuffer.Length)
                    Array.Resize(ref OverlapBuffer, OverlapBuffer.Length * 2);
                for (int i = 0; i < count; i++)
                {
                    var c = OverlapBuffer[i];
                    if (c == null) continue;
                    var hm = c.GetComponentInParent<HealthManager>();
                    if (hm != null && !hm.isDead && hm.gameObject.activeInHierarchy)
                    {
                        float d = (hm.transform.position - (Vector3)start).magnitude;
                        if (d < best) { best = d; tracked = hm; }
                    }
                }
            }

            if (tracked != null)
            {
                Vector2 targetDir = ((Vector2)tracked.transform.position - (Vector2)transform.position).normalized;
                direction = Vector2.MoveTowards(direction, targetDir, 8f * dt).normalized;
                if (weaponName == "CrackshotHoming") PointArt(direction);
            }
        }

        private void SetFrame(Sprite frame)
        {
            renderer.sprite = frame;
            if (frame != null) renderer.transform.localPosition = Vector3.zero;
        }

        private void MoveToContact(RaycastHit2D hit)
        {
            if (hit.distance > 0.0001f && hit.point != Vector2.zero)
                transform.position = new Vector3(hit.point.x, hit.point.y, transform.position.z);
        }

        private void SpawnEffect(Sprite[] sequence, float size, bool impact)
        {
            if (sequence == null || mod.FXPool == null) return;
            mod.FXPool.Spawn(transform.position, sequence, transform.rotation.eulerAngles.z,
                             mod.Atlas.ScaleSequence(sequence, size), size, impact);
        }

        private void End(bool effect = true)
        {
            if (done) return;
            done = true;

            if (effect && mod != null && mod.Atlas != null)
            {
                float impactSize = isEX ? ScaleSystem.ImpactExplosionEXWorldSize : ScaleSystem.ImpactSparkWorldSize;
                SpawnEffect(mod.Atlas.ImpactEffect(weaponName, isEX), impactSize, true);
                AudioManager.PlayImpact(weaponName, isEX);
            }

            if (BulletPool.Instance != null)
            {
                BulletPool.Instance.Despawn(this);
            }
            else
            {
                Destroy(gameObject);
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
        private Sprite[] frames;
        private float birth;
        private float duration;

        internal void InitComponent(SpriteRenderer renderer)
        {
            sr = renderer;
        }

#if ATHENA_VERIFICATION
        private float expectedExtent;
        private bool isImpact;
#endif

        internal void Activate(Sprite[] fxFrames, float scale, float worldSize, bool impact)
        {
            frames = fxFrames;
            birth = Time.time;
            duration = frames.Length / 24f;
            transform.localScale = Vector3.one * scale;
#if ATHENA_VERIFICATION
            expectedExtent = worldSize;
            isImpact = impact;
            AthenaProbe.ExpectEffect(isImpact, expectedExtent, frames, scale);
#endif
            SetFrame(0);
        }

        private int lastFrame;

        private void SetFrame(int index)
        {
            lastFrame = index;
            sr.sprite = frames[index];
#if ATHENA_VERIFICATION
            if (sr.sprite != null) AthenaProbe.ObserveEffect(isImpact, index, expectedExtent, sr.bounds.size, sr.sprite.bounds.size, transform.lossyScale);
#endif
        }

        private void Update()
        {
            float age = Time.time - birth;
            if (age >= duration)
            {
                VisualFXPool.Instance?.Despawn(this);
                return;
            }

            int frame = Mathf.Min(frames.Length - 1, (int)(age * 24f));
            if (frame != lastFrame) SetFrame(frame);
        }
    }
}
