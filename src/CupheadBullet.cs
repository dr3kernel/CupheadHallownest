using System;
using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    public sealed class CupheadBullet : MonoBehaviour
    {
        private static RaycastHit2D[] CastBuffer = new RaycastHit2D[16];
        private static Collider2D[] OverlapBuffer = new Collider2D[16];
        private static int BulletCollisionMask = 0;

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
        private CircleCollider2D col;

        // FSM Bridge for native breakables (BreakableObject, VinePlatformCut, BreakablePoleSimple, etc.)
        private PlayMakerFSM damagesEnemyFsm;
        private HutongGames.PlayMaker.FsmFloat fsmDirection;
        private HutongGames.PlayMaker.FsmInt fsmAttackType;
        private HutongGames.PlayMaker.FsmInt fsmDamageDealt;
        private HutongGames.PlayMaker.FsmBool fsmIgnoreInvuln;
        private HutongGames.PlayMaker.FsmFloat fsmMagnitudeMult;

        public bool IsEX => isEX;
        public int Damage => damage;
        public float Angle => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        internal void InitFsm(PlayMakerFSM fsm)
        {
            damagesEnemyFsm = fsm;
            if (fsm != null && fsm.FsmVariables != null)
            {
                fsmDirection = fsm.FsmVariables.GetFsmFloat("direction");
                fsmAttackType = fsm.FsmVariables.GetFsmInt("attackType");
                fsmDamageDealt = fsm.FsmVariables.GetFsmInt("damageDealt");
                fsmIgnoreInvuln = fsm.FsmVariables.GetFsmBool("Ignore Invuln");
                fsmMagnitudeMult = fsm.FsmVariables.GetFsmFloat("magnitudeMult");
            }
        }

        internal static void Spawn(ModEntry mod, HeroController owner, Vector3 pos, Vector2 direction, int damage, float speed, float range, bool homing, string weaponName, bool isEX = false, float optionA = 0f, float optionB = 0f)
        {
            var bullet = BulletPool.Instance != null ? BulletPool.Instance.Spawn() : null;
            if (bullet == null) return;

            bullet.Init(mod, owner, pos, direction, damage, speed, range, homing, weaponName, isEX, optionA, optionB);
        }

        private void Awake()
        {
            col = GetComponent<CircleCollider2D>();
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
            pierceCount = ex ? (wName == "Peashooter" ? 5 : (wName == "Roundabout" ? 7 : (wName == "Converge" ? 3 : 1))) : 1;

            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

            if (col != null)
            {
                if (ex)
                {
                    col.radius = (wName == "Spread" || wName == "Chaser") ? 0.35f :
                                 (wName == "Lobber" || wName == "Roundabout") ? 0.55f :
                                 wName == "ChargeFull" ? 0.65f : 0.45f;
                }
                else
                {
                    col.radius = (wName == "Spread" || wName == "Chaser") ? 0.16f :
                                 wName == "Lobber" ? 0.28f :
                                 wName == "ChargeFull" ? 0.42f : 0.22f;
                }
            }

            string spriteKey = wName + (ex ? "EX" : "");
            frames = mod.Atlas.Projectile(spriteKey);

            if (renderer != null && frames != null && frames.Length > 0)
            {
                renderer.sprite = frames[0];
                renderer.color = Color.white;

                float size = ex ? ((wName == "Spread" || wName == "Chaser") ? 0.65f : (wName == "ChargeFull" || wName == "Lobber") ? 1.10f : 0.95f) :
                             wName == "Peashooter" ? 0.48f :
                             wName == "ChargeFull" ? 0.85f :
                             wName == "Lobber" ? 0.55f :
                             (wName == "Spread" || wName == "Chaser") ? 0.32f : 0.40f;

                float artScale = size / Mathf.Max(0.01f, Mathf.Max(frames[0].bounds.size.x, frames[0].bounds.size.y));
                renderer.transform.localScale = Vector3.one * artScale;
                renderer.transform.localPosition = -frames[0].bounds.center * artScale;

                var orig = owner.GetComponent<MeshRenderer>();
                if (orig != null)
                {
                    renderer.sortingLayerID = orig.sortingLayerID;
                    renderer.sortingOrder = orig.sortingOrder + 2;
                }
            }

            // Update damages_enemy FSM variables to satisfy native BreakableObject / Vine contracts
            if (fsmDirection != null) fsmDirection.Value = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            if (fsmDamageDealt != null) fsmDamageDealt.Value = damage;
            if (fsmAttackType != null) fsmAttackType.Value = ex ? (int)AttackTypes.Spell : (int)AttackTypes.Nail;
            if (fsmIgnoreInvuln != null) fsmIgnoreInvuln.Value = ex;
            if (fsmMagnitudeMult != null) fsmMagnitudeMult.Value = 0.35f;

            // Authentic Muzzle Flash Spark scaled proportionally to Cuphead (0.42 to 0.65 world units)
            var muzzle = mod.Atlas.MuzzleFlash(wName);
            if (muzzle != null && muzzle.Length > 0)
            {
                float muzzleSize = ex ? ScaleSystem.MuzzleFlashEXWorldSize : ScaleSystem.MuzzleFlashWorldSize;
                VisualFX.Spawn(pos, muzzle, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, muzzleSize);
            }

            initialDirection = direction;
            velocityVector = initialDirection * speed;
        }

        private void FixedUpdate()
        {
            if (done) return;
            if (mod == null || owner == null || !ModEntry.Applies(owner)) { End(); return; }
            if (GameManager.instance == null || GameManager.instance.isPaused) return;
            if (owner.cState.dead || owner.cState.transitioning || owner.cState.hazardDeath) { End(); return; }

            try
            {
                float age = Time.time - born;
                if (age > 6f) { End(); return; }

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
                    renderer.sprite = frames[idx];
                }

                float step = speed * Time.fixedDeltaTime;
                Vector2 currentPos = transform.position;

                // Non-allocating physics cast with dynamic saturation protection
                if (BulletCollisionMask == 0)
                {
                    BulletCollisionMask = ~LayerMask.GetMask("Hero", "Ignore Raycast");
                }
                int hitCount = Physics2D.CircleCastNonAlloc(currentPos, col != null ? col.radius : 0.2f, direction, CastBuffer, step, BulletCollisionMask);
                if (hitCount >= CastBuffer.Length && CastBuffer.Length < 64)
                {
                    CastBuffer = new RaycastHit2D[CastBuffer.Length * 2];
                    hitCount = Physics2D.CircleCastNonAlloc(currentPos, col != null ? col.radius : 0.2f, direction, CastBuffer, step, BulletCollisionMask);
                }

                for (int i = 0; i < hitCount; i++)
                {
                    var hit = CastBuffer[i];
                    var collider = hit.collider;
                    if (collider == null || collider.transform == owner.transform || collider.transform.IsChildOf(owner.transform))
                        continue;

                    int layer = collider.gameObject.layer;

                    // Centralized InteractionBridge dispatch (contracts for IHitResponder, Breakables, Levers, Geo)
                    bool hitTarget = InteractionBridge.HitTarget(this, owner, collider, hit.point, hit.normal);

                    if (hitTarget)
                    {
                        pierceCount--;
                        if (pierceCount <= 0)
                        {
                            End();
                            return;
                        }
                    }

                    // Solid terrain handling (Layers 8: Terrain, 25: Soft Terrain)
                    if ((layer == 8 || layer == 25) && !collider.isTrigger && !hitTarget)
                    {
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
                End();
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
                int count = Physics2D.OverlapCircleNonAlloc(start, 9f, OverlapBuffer);
                if (count >= OverlapBuffer.Length && OverlapBuffer.Length < 64)
                {
                    OverlapBuffer = new Collider2D[OverlapBuffer.Length * 2];
                    count = Physics2D.OverlapCircleNonAlloc(start, 9f, OverlapBuffer);
                }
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

        private void End()
        {
            if (done) return;
            done = true;

            // Authentic Impact Spark & Sound scaled proportionally to Cuphead (0.48 to 1.05 world units)
            if (mod != null && mod.Atlas != null)
            {
                var impact = mod.Atlas.ImpactEffect(weaponName, isEX);
                if (impact != null && impact.Length > 0)
                {
                    float impactSize = isEX ? ScaleSystem.ImpactExplosionEXWorldSize : ScaleSystem.ImpactSparkWorldSize;
                    VisualFX.Spawn(transform.position, impact, transform.rotation.eulerAngles.z, impactSize);
                }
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

        internal void Activate(Sprite[] fxFrames, float targetWorldSize = 0.5f)
        {
            frames = fxFrames;
            birth = Time.time;
            duration = fxFrames != null && fxFrames.Length > 0 ? fxFrames.Length / 24f : 0f;
            if (sr != null && frames != null && frames.Length > 0)
            {
                sr.sprite = frames[0];
                float maxBound = Mathf.Max(0.01f, Mathf.Max(frames[0].bounds.size.x, frames[0].bounds.size.y));
                float artScale = targetWorldSize / maxBound;
                transform.localScale = Vector3.one * artScale;
            }
        }

        internal static void Spawn(Vector3 pos, Sprite[] fxFrames, float angle = 0f, float targetWorldSize = 0.5f)
        {
            if (fxFrames == null || fxFrames.Length == 0) return;
            if (VisualFXPool.Instance != null)
            {
                VisualFXPool.Instance.Spawn(pos, fxFrames, angle, targetWorldSize);
                return;
            }

            var go = new GameObject("CH_VisualFX");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, 0, angle);

            float maxBound = Mathf.Max(0.01f, Mathf.Max(fxFrames[0].bounds.size.x, fxFrames[0].bounds.size.y));
            float artScale = targetWorldSize / maxBound;
            go.transform.localScale = Vector3.one * artScale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 8;
            sr.sprite = fxFrames[0];

            var fx = go.AddComponent<VisualFX>();
            fx.sr = sr;
            fx.frames = fxFrames;
            fx.birth = Time.time;
            fx.duration = fxFrames.Length / 24f;
        }

        private void Update()
        {
            float age = Time.time - birth;
            if (age >= duration)
            {
                if (VisualFXPool.Instance != null)
                {
                    VisualFXPool.Instance.Despawn(this);
                }
                else
                {
                    Destroy(gameObject);
                }
                return;
            }

            int frameIdx = Mathf.Min(frames.Length - 1, (int)(age * 24f));
            if (sr != null && frames != null && frameIdx >= 0 && frameIdx < frames.Length)
            {
                sr.sprite = frames[frameIdx];
            }
        }
    }
}