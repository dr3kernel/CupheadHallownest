#if ORIGIN_PRODUCTION_POOL
using System;

namespace CupheadHallownest
{
    internal static class PoolLifecycleProgram
    {
        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
        }

        private static void Main()
        {
            var pool = new BulletPool();
            var first = pool.Spawn();
            var second = pool.Spawn();
            int nestedCalls = 0;
            first.gameObject.OnActiveChange = active =>
            {
                if (active) return;
                nestedCalls++;
                pool.DespawnAll();
                Check(pool.Spawn() == null && !pool.HasCapacity(1), "rentals are blocked during scene cleanup");
            };
            pool.DespawnAll();
            Check(nestedCalls == 1 && pool.ActiveCount == 0 && pool.ReturnedCount == 2 &&
                  pool.HasCapacity(pool.InitialCapacity), "nested cleanup returns every rental once");
            first.gameObject.OnActiveChange = null;
            Console.WriteLine("PASS production pool blocks nested rentals during scene cleanup and recovers full capacity");

            for (int i = 0; i < pool.InitialCapacity; i++)
                Check(pool.Spawn() != null, "each prewarmed instance is available");
            Check(pool.Spawn() == null && pool.SaturationCount == 1, "saturation cannot allocate a new bullet");
            second.gameObject.OnActiveChange = active =>
            {
                if (!active) pool.Dispose();
            };
            pool.DespawnAll();
            Check(pool.ActiveCount == 0 && pool.Spawn() == null && !pool.HasCapacity(1),
                "dispose called during draining cannot reopen rentals");
            Console.WriteLine("PASS production pool saturates and stays closed after reentrant disposal");
        }
    }
}
#endif
