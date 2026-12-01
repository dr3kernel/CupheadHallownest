using System.Collections.Generic;
using UnityEngine;

namespace CupheadHallownest
{
    internal sealed class BulletPool
    {
        private static BulletPool instance;
        internal static BulletPool Instance => instance;

        private readonly GameObject poolRoot;
        private readonly Queue<CupheadBullet> available = new Queue<CupheadBullet>();
        private readonly HashSet<CupheadBullet> active = new HashSet<CupheadBullet>();
        private bool draining;
        private bool disposed;

        private const int Capacity = 96;
        private readonly CupheadBullet[] recycle = new CupheadBullet[Capacity];
        public int InitialCapacity => Capacity;
        public int ActiveCount => active.Count;
        public int PeakActive { get; private set; }
        public int SaturationCount { get; private set; }
        public int ReturnedCount { get; private set; }

        internal BulletPool()
        {
            instance = this;
            poolRoot = new GameObject("CH_BulletPool");
            Object.DontDestroyOnLoad(poolRoot);

            for (int i = 0; i < Capacity; i++)
            {
                var bullet = CreateNewBullet();
                bullet.gameObject.SetActive(false);
                available.Enqueue(bullet);
                active.Add(bullet);
            }
            active.Clear();
        }

        private CupheadBullet CreateNewBullet()
        {
            var go = new GameObject("CH_BulletInstance");
            go.transform.SetParent(poolRoot.transform, false);
            var art = new GameObject("Visual");
            art.transform.SetParent(go.transform, false);
            art.AddComponent<SpriteRenderer>();
            for (int i = 1; i <= 2; i++)
            {
                var trail = new GameObject(i == 1 ? "Trail1" : "Trail2");
                trail.transform.SetParent(go.transform, false);
                trail.AddComponent<SpriteRenderer>().enabled = false;
            }

            var carrier = new GameObject("NativeContact");
            carrier.transform.SetParent(go.transform, false);
            var bullet = go.AddComponent<CupheadBullet>();
            bullet.SetContact(new AttackContact(carrier));
            return bullet;
        }

        internal bool HasCapacity(int count) => !disposed && !draining && available.Count >= count;

        internal void ReleaseChaserOrbit(HeroController hero)
        {
            foreach (var bullet in active)
                if (bullet != null) bullet.ReleaseOrbit(hero);
        }

        internal void ReplaceTurret(HeroController hero, CupheadBullet replacement, Vector2 aim)
        {
            CupheadBullet previous = null;
            foreach (var bullet in active)
                if (bullet != null && bullet != replacement && bullet.CanReplaceTurret(hero)) { previous = bullet; break; }
            previous?.LaunchTurret(aim);
        }

        internal CupheadBullet FindParryTurret(HeroController hero, Vector2 center, float maxDistanceSquared)
        {
            CupheadBullet closest = null;
            foreach (var bullet in active)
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

        internal CupheadBullet Spawn()
        {
            if (disposed || draining) return null;
            CupheadBullet bullet = null;
            while (available.Count > 0 && bullet == null)
            {
                bullet = available.Dequeue();
            }

            if (bullet == null)
            {
                SaturationCount++;
                return null;
            }

            active.Add(bullet);
            if (active.Count > PeakActive) PeakActive = active.Count;

            bullet.gameObject.SetActive(true);
            return bullet;
        }

        internal void Despawn(CupheadBullet bullet)
        {
            if (!active.Remove(bullet) || bullet == null) return;
            ReturnedCount++;
            bullet.gameObject.SetActive(false);
            bullet.Release();
            if (!disposed)
            {
                bullet.transform.SetParent(poolRoot.transform, false);
                available.Enqueue(bullet);
            }
        }

        internal void DespawnAll()
        {
            if (draining) return;
            draining = true;
            int count = active.Count;
            try
            {
                active.CopyTo(recycle);
                for (int i = 0; i < count; i++) Despawn(recycle[i]);
            }
            finally
            {
                System.Array.Clear(recycle, 0, count);
                draining = false;
            }
        }

        internal void Dispose()
        {
            if (disposed) return;
            disposed = true;
            DespawnAll();
            available.Clear();
            if (poolRoot != null) Object.Destroy(poolRoot);
            if (instance == this) instance = null;
        }
    }

    /// <summary>
    /// Recycles muzzle and impact effects. Saturation drops a cosmetic effect.
    /// </summary>
    internal sealed class VisualFXPool
    {
        private static VisualFXPool instance;
        internal static VisualFXPool Instance => instance;

        private readonly GameObject poolRoot;
        private readonly Queue<VisualFX> available = new Queue<VisualFX>();
        private readonly HashSet<VisualFX> active = new HashSet<VisualFX>();
        private VisualFX auraA, auraB;
        private bool draining;
        private bool disposed;

        internal int AvailableCount => available.Count;

        private const int Capacity = 128;
        private readonly VisualFX[] recycle = new VisualFX[Capacity];
        public int InitialCapacity => Capacity;
        public int ActiveCount => active.Count;
        public int PeakActive { get; private set; }
        public int SaturationCount { get; private set; }
        public int ReturnedCount { get; private set; }

        internal VisualFXPool()
        {
            instance = this;
            poolRoot = new GameObject("CH_VisualFXPool");
            Object.DontDestroyOnLoad(poolRoot);

            for (int i = 0; i < Capacity; i++)
            {
                var fx = CreateNewFX();
                fx.gameObject.SetActive(false);
                available.Enqueue(fx);
                active.Add(fx);
            }
            active.Clear();
        }

        private VisualFX CreateNewFX()
        {
            var go = new GameObject("CH_VisualFX");
            go.transform.SetParent(poolRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Actors";
            sr.sortingOrder = 8;
            var fx = go.AddComponent<VisualFX>();
            fx.InitComponent(sr);
            return fx;
        }

        internal bool Spawn(Vector3 pos, Sprite[] fxFrames, float angle, float scale, float worldSize, bool impact,
                            bool unscaled, string origin, ParryEffectKind parry = ParryEffectKind.None,
                            CupheadAnimationSystem attachment = null, int attachmentOrder = 1,
                            float frameRate = 24f, Vector2 drift = default)
        {
            if (disposed || draining || fxFrames == null || fxFrames.Length == 0) return false;

            VisualFX fx = null;
            while (available.Count > 0 && fx == null)
            {
                fx = available.Dequeue();
            }

            if (fx == null)
            {
                SaturationCount++;
                return false;
            }

            active.Add(fx);
            if (active.Count > PeakActive) PeakActive = active.Count;

            try
            {
                fx.transform.position = pos;
                fx.transform.rotation = Quaternion.Euler(0, 0, angle);
                fx.gameObject.SetActive(true);
                fx.Activate(fxFrames, scale, worldSize, impact, unscaled, origin == "projectile", parry,
                    attachment, attachmentOrder, frameRate, drift);
                if (parry == ParryEffectKind.Aura)
                {
                    if (attachmentOrder == 1) auraA = fx;
                    else auraB = fx;
                }
#if ATHENA_VERIFICATION
                AthenaProbe.ObserveOriginEffect(origin, fxFrames[0], pos, worldSize);
#endif
                return true;
            }
            catch
            {
                Despawn(fx);
                throw;
            }
        }

        internal void UpdateParryAttachments()
        {
            if (auraA != null) auraA.FollowAttachment();
            if (auraB != null) auraB.FollowAttachment();
        }

        internal void Despawn(VisualFX fx)
        {
            if (fx == null) return;
            if (active.Remove(fx))
            {
                ReturnedCount++;
                if (auraA == fx) auraA = null;
                if (auraB == fx) auraB = null;
                fx.gameObject.SetActive(false);
                fx.Release();
                if (!disposed && poolRoot != null)
                {
                    fx.transform.SetParent(poolRoot.transform, false);
                    fx.transform.localScale = Vector3.one;
                    fx.transform.localPosition = Vector3.zero;
                    fx.transform.localRotation = Quaternion.identity;
                    available.Enqueue(fx);
                }
            }
        }

        internal void DespawnParry(bool auraOnly)
        {
            int count = 0;
            foreach (var fx in active)
            {
                if (fx != null && fx.ParryKind != ParryEffectKind.None &&
                    (!auraOnly || fx.ParryKind == ParryEffectKind.Aura))
                    recycle[count++] = fx;
            }
            for (int i = 0; i < count; i++)
            {
                Despawn(recycle[i]);
                recycle[i] = null;
            }
        }

        internal void DespawnAll()
        {
            if (draining) return;
            draining = true;
            int count = active.Count;
            try
            {
                active.CopyTo(recycle);
                for (int i = 0; i < count; i++) Despawn(recycle[i]);
                active.Clear();
            }
            finally
            {
                System.Array.Clear(recycle, 0, count);
                draining = false;
            }
        }

        internal void Dispose()
        {
            if (disposed) return;
            disposed = true;
            DespawnAll();
            available.Clear();
            if (poolRoot != null) Object.Destroy(poolRoot);
            if (instance == this) instance = null;
        }
    }
}
