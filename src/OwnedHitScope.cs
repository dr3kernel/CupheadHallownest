using System;

namespace CupheadHallownest
{
    internal static class OwnedHitScope<TReceiver, TSource>
        where TReceiver : class where TSource : class
    {
        [ThreadStatic] private static TReceiver receiver;
        [ThreadStatic] private static TSource source;
        [ThreadStatic] private static bool rapid;

        internal static bool Matches(TReceiver target, TSource attacker) =>
            target != null && ReferenceEquals(target, receiver) && ReferenceEquals(attacker, source);

        internal static bool IsRapidFor(TReceiver target) => rapid && target != null && ReferenceEquals(target, receiver);

        internal readonly struct Lease : IDisposable
        {
            private readonly TReceiver previousReceiver;
            private readonly TSource previousSource;
            private readonly bool previousRapid;

            internal Lease(TReceiver target, TSource attacker, bool repeat)
            {
                previousReceiver = receiver;
                previousSource = source;
                previousRapid = rapid;
                receiver = target;
                source = attacker;
                rapid = repeat;
            }

            public void Dispose()
            {
                receiver = previousReceiver;
                source = previousSource;
                rapid = previousRapid;
            }
        }
    }
}
