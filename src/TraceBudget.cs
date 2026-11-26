namespace CupheadHallownest
{
    internal sealed class TraceBudget
    {
        private int remaining;

        internal TraceBudget(int capacity) { remaining = capacity; }

        internal bool TryTake()
        {
            if (remaining <= 0) return false;
            remaining--;
            return true;
        }
    }
}
