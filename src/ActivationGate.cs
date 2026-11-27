namespace CupheadHallownest
{
    internal sealed class ActivationGate
    {
        internal bool Faulted { get; private set; }

        internal bool CanAttach(bool ready, bool autoActivate) => ready && autoActivate && !Faulted;

        internal bool TryFault()
        {
            if (Faulted) return false;
            Faulted = true;
            return true;
        }
    }
}
