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

        public int InitialCapacity => 40;
        public int ActiveCount => active.Count;
        public int PeakActive { get; private set; }
        public int ExpansionCount { get; private set; }
        public int ReturnedCount { get; private set; }

        internal BulletPool()
        {
            instance = this;
            poolRoot = new GameObject("CH_BulletPool");
            Object.DontDestroyOnLoad(poolRoot);

            // Pre-warm pool with 40 reusable bullet instances
            for (int i = 0; i < 40; i++)
            {
                var bullet = CreateNewBullet();
                bullet.gameObject.SetActive(false);
                available.Enqueue(bullet);
            }
        }

        private CupheadBullet CreateNewBullet()
        {
            var go = new GameObject("CH_BulletInstance");
            go.transform.SetParent(poolRoot.transform, false);
            go.tag = "Nail Attack";
            go.layer = 17; // Hero Attack layer

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.25f;

            var art = new GameObject("Visual");
            art.transform.SetParent(go.transform, false);
            art.AddComponent<SpriteRenderer>();

            // Attach damages_enemy PlayMakerFSM so BreakableObject, VinePlatformCut, BreakablePoleSimple, etc.
            // satisfy their contract and never throw NullReferenceException
            var fsm = go.AddComponent<PlayMakerFSM>();
            fsm.FsmName = "damages_enemy";
            fsm.FsmVariables.GetFsmFloat("direction");
            fsm.FsmVariables.GetFsmInt("attackType");
            fsm.FsmVariables.GetFsmInt("damageDealt");
            fsm.FsmVariables.GetFsmBool("circleDirection");
            fsm.FsmVariables.GetFsmBool("Ignore Invuln");
            fsm.FsmVariables.GetFsmFloat("magnitudeMult");
            fsm.FsmVariables.GetFsmBool("moveDirection");
            fsm.FsmVariables.GetFsmInt("Special Type");

            var bullet = go.AddComponent<CupheadBullet>();
            bullet.InitFsm(fsm);
            return bullet;
        }

        internal CupheadBullet Spawn()
        {
            CupheadBullet bullet = null;
            while (available.Count > 0 && bullet == null)
            {
                bullet = available.Dequeue();
            }

            if (bullet == null)
            {
                bullet = CreateNewBullet();
                ExpansionCount++;
            }

            active.Add(bullet);
            if (active.Count > PeakActive) PeakActive = active.Count;

            bullet.gameObject.SetActive(true);
            return bullet;
        }

        internal void Despawn(CupheadBullet bullet)
        {
            if (bullet == null) return;
            if (active.Remove(bullet))
            {
                ReturnedCount++;
                bullet.gameObject.SetActive(false);
                bullet.transform.SetParent(poolRoot.transform, false);
                available.Enqueue(bullet);
            }
        }

        internal void DespawnAll()
        {
            var buffer = new CupheadBullet[active.Count];
            active.CopyTo(buffer);
            for (int i = 0; i < buffer.Length; i++)
            {
                if (buffer[i] != null) Despawn(buffer[i]);
            }
            active.Clear();
        }

        internal void Dispose()
        {
            DespawnAll();
            available.Clear();
            if (poolRoot != null) Object.Destroy(poolRoot);
            if (instance == this) instance = null;
        }
    }

    /// <summary>
    /// High-performance object pool for Muzzle Flash and Impact VFX sparks.
    /// Completely eliminates heap garbage allocation during sustained gunfire.
    /// </summary>
    internal sealed class VisualFXPool
    {
        private static VisualFXPool instance;
        internal static VisualFXPool Instance => instance;

        private readonly GameObject poolRoot;
        private readonly Queue<VisualFX> available = new Queue<VisualFX>();
        private readonly HashSet<VisualFX> active = new HashSet<VisualFX>();

        public int InitialCapacity => 30;
        public int ActiveCount => active.Count;
        public int PeakActive { get; private set; }
        public int ExpansionCount { get; private set; }
        public int ReturnedCount { get; private set; }

        internal VisualFXPool()
        {
            instance = this;
            poolRoot = new GameObject("CH_VisualFXPool");
            Object.DontDestroyOnLoad(poolRoot);

            for (int i = 0; i < 30; i++)
            {
                var fx = CreateNewFX();
                fx.gameObject.SetActive(false);
                available.Enqueue(fx);
            }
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

        internal VisualFX Spawn(Vector3 pos, Sprite[] fxFrames, float angle, float worldSize)
        {
            if (fxFrames == null || fxFrames.Length == 0) return null;

            VisualFX fx = null;
            while (available.Count > 0 && fx == null)
            {
                fx = available.Dequeue();
            }

            if (fx == null)
            {
                fx = CreateNewFX();
                ExpansionCount++;
            }

            active.Add(fx);
            if (active.Count > PeakActive) PeakActive = active.Count;

            fx.transform.position = pos;
            fx.transform.rotation = Quaternion.Euler(0, 0, angle);
            fx.Activate(fxFrames, worldSize);
            fx.gameObject.SetActive(true);
            return fx;
        }

        internal void Despawn(VisualFX fx)
        {
            if (fx == null) return;
            if (active.Remove(fx))
            {
                ReturnedCount++;
                fx.gameObject.SetActive(false);
                fx.transform.SetParent(poolRoot.transform, false);
                fx.transform.localScale = Vector3.one;
                fx.transform.localPosition = Vector3.zero;
                fx.transform.localRotation = Quaternion.identity;
                available.Enqueue(fx);
            }
        }

        internal void DespawnAll()
        {
            var buffer = new VisualFX[active.Count];
            active.CopyTo(buffer);
            for (int i = 0; i < buffer.Length; i++)
            {
                if (buffer[i] != null) Despawn(buffer[i]);
            }
            active.Clear();
        }

        internal void Dispose()
        {
            DespawnAll();
            available.Clear();
            if (poolRoot != null) Object.Destroy(poolRoot);
            if (instance == this) instance = null;
        }
    }
}