using System;

namespace CupheadHallownest
{
    internal sealed class ImpactHistory
    {
        private int[] identities;
        private int count;

        internal ImpactHistory(int capacity) { identities = new int[capacity]; }

        internal void Clear() { count = 0; }

        internal bool Contains(int identity)
        {
            for (int i = 0; i < count; i++)
                if (identities[i] == identity) return true;
            return false;
        }

        internal bool TryRemember(int identity)
        {
            if (Contains(identity)) return false;
            Add(identity);
            return true;
        }

        internal void Forget(int identity)
        {
            for (int i = 0; i < count; i++)
            {
                if (identities[i] != identity) continue;
                identities[i] = identities[--count];
                return;
            }
        }

        internal void Add(int identity)
        {
            if (count == identities.Length) Array.Resize(ref identities, count * 2);
            identities[count++] = identity;
        }
    }
}
