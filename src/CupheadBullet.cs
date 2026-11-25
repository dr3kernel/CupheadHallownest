using System;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class CupheadBullet : MonoBehaviour
    {
        private static RaycastHit2D[] CastBuffer = new RaycastHit2D[16];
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
            optionB = wName == "TwistUp" ? spd : optB;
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
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

            radius = ex
                ? ((wName == "Spread" || wName == "Chaser") ? 0.40f :
                   (wName == "Lobber" || wName == "Roundabout") ? 0.65f : wName == "ChargeFull" ? 0.75f : 0.50f)
                : ((wName == "Spread" || wName == "Chaser") ? 0.28f :
                   wName == "Lobber" ? 0.35f : wName == "ChargeFull" ? 0.50f : 0.35f);

            frames = mod.Atlas.Projectile(wName, ex);
            if (renderer != null) renderer.sprite = null;

            if (renderer != null && frames != null && frames.Length > 0)
            {
                renderer.color = Color.white;

                float size = ex ?
                    (wName == "Peashooter" ? 2.20f :
                     (wName == "Spread" || wName == "Chaser") ? 0.85f :
                     (wName == "ChargeFull" || wName == "Lobber") ? 1.40f :
                     wName == "Converge" ? 3.00f : 1.50f)
                    :
                    (wName == "Peashooter" ? 1.25f :
                     wName == "Spread" ? 0.50f :
                     wName == "Chaser" ? 0.45f :
                     wName == "Roundabout" ? 0.65f :
                     wName == "Lobber" ? 0.60f :
                     wName == "ChargeFull" ? 1.35f :
                     wName == "Crackshot" ? 1.10f :
                     wName == "Converge" ? 1.25f :
                     wName == "TwistUp" ? 0.70f : 0.55f);

                artScale = mod.Atlas.ScaleSequence(frames, size);
                renderer.transform.localScale = Vector3.one * artScale;
                SetFrame(frames[0]);

                var orig = owner.GetComponent<MeshRenderer>();
                if (orig != null)
                {
                    renderer.sortingLayerID = orig.sortingLayerID;
                    renderer.sortingOrder = orig.sortingOrder + 2;
                }
            }

            contact.SetPayload(InteractionBridge.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Generic, direction));

            float muzzleSize = ex ? ScaleSystem.MuzzleFlashEXWorldSize : ScaleSystem.MuzzleFlashWorldSize;
            SpawnEffect(mod.Atlas.MuzzleFlash(wName), muzzleSize, false);

            initialDirection = direction;
            velocityVector = initialDirection * speed;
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

                // Ballistic calculations
                if (weaponName == "Roundabout")
                {
                    if (!altered && travel >= optionA)
                    {
                        altered = true;
                        direction = -initialDirection;
                        velocityVector = direction * (speed * 1.6f);
                        transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                        pierceCount = 5;
                        impacts.Clear(); // The returning leg is a separate pass.
                    }
                }
                else if (weaponName == "Lobber")
                {
                    velocityVector.y -= 38f * mod.MotionScale;
                    speed = velocityVector.magnitude;
                    if (speed > 0.01f) direction = velocityVector.normalized;
                }
                else if (weaponName == "TwistUp")
                {
                    velocityVector.y += 28f * mod.MotionScale;
                    speed = velocityVector.magnitude;
                    if (speed > 0.01f) direction = velocityVector.normalized;
                }
                else if (homing)
                {
                    Steer();
                }

                // Sprite animation frame selection
                if (frames != null && frames.Length > 1 && renderer != null)
                {
                    int idx = (int)(age * 24f) % frames.Length;
                    if (renderer.sprite != frames[idx]) SetFrame(frames[idx]);
                }

                float step = Mathf.Min(remaining, speed * Time.fixedDeltaTime);
                Vector2 currentPos = transform.position;

                int hitCount;
                while ((hitCount = Physics2D.CircleCastNonAlloc(currentPos, radius, direction, CastBuffer, step, BulletCollisionMask))
                        == CastBuffer.Length)
                    Array.Resize(ref CastBuffer, CastBuffer.Length * 2);
                InteractionBridge.SortHits(CastBuffer, hitCount);

                var damageHit = InteractionBridge.CreateHit(owner, damage, isEX ? AttackTypes.Spell : AttackTypes.Generic, direction);
                for (int i = 0; i < hitCount; i++)
                {
                    var hit = CastBuffer[i];
                    var collider = hit.collider;
                    if (InteractionBridge.BelongsToHero(collider, owner)) continue;

                    if (InteractionBridge.HitTarget(owner, collider, hit.centroid, contact, impacts, damageHit, !isEX))
                    {
                        if (--pierceCount <= 0)
                        {
                            MoveToContact(hit);
                            End();
                            return;
                        }
                    }

                    if (InteractionBridge.IsSolid(collider))
                    {
                        // Ignore floor grazing for horizontal shots (so bullets skim over ground without detonating prematurely)
                        if (weaponName != "Lobber" && Mathf.Abs(direction.y) < 0.25f && hit.normal.y > 0.6f)
                        {
                            continue;
                        }

                        if (weaponName == "Lobber" && bounces > 0 && hit.normal.y > 0.3f && velocityVector.y < 0f)
                        {
                            bounces--;
                            velocityVector = Vector2.Reflect(velocityVector, hit.normal);
                            velocityVector.y = Mathf.Max(2f, velocityVector.y * 1.3f - 800f * mod.MotionScale);
                            speed = velocityVector.magnitude;
                            direction = velocityVector.normalized;
                            transform.position = new Vector3(hit.centroid.x + hit.normal.x * 0.04f, hit.centroid.y + hit.normal.y * 0.04f, transform.position.z);
                            remaining -= Mathf.Max(0.01f, hit.distance);
                            travel += hit.distance;
                            return;
                        }

                        MoveToContact(hit);
                        End();
                        return;
                    }
                }

                transform.position += (Vector3)(direction * step);
                remaining -= step;
                travel += step;
                if (remaining <= 0f) { End(); }
            }
            catch (Exception e)
            {
                End(false);
                mod.Fail(e);
            }
        }

        private void Steer()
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
                direction = Vector2.MoveTowards(direction, targetDir, 8f * Time.fixedDeltaTime).normalized;
            }
        }

        private void SetFrame(Sprite frame)
        {
            renderer.sprite = frame;
            if (frame != null) renderer.transform.localPosition = Vector3.zero;
        }

        private void MoveToContact(RaycastHit2D hit)
        {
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
