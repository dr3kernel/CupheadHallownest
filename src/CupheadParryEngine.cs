using System;

namespace CupheadHallownest
{
    // The host supplies the clocks and contact result. This engine owns the
    // attempt, hit-stop interval and replay for one attached character.
    internal sealed class CupheadParryEngine
    {
        private ParryAttempt attempt;
        private ParryHitStop hitStop;
        private ParryInput replay;
        private bool recoveryPending, rewardClaimed;

        internal bool CanCheckContact => attempt.Active || attempt.SugarArmed;
        internal bool ManualWindow => attempt.Active;
        internal bool IsFrozen => hitStop.Active;
        internal bool RecoveryPending => recoveryPending;
        internal bool NativeReplayPending => (replay & (ParryInput.Jump | ParryInput.Dash)) != 0;
        internal ParryInput ReplayMask => replay;
        internal bool HasReplay => replay != ParryInput.None;

        internal bool TryStart(float now, bool nativeJump, bool nativeDoubleJump, bool contact, bool sugarEquipped = false)
        {
            return !IsFrozen && !recoveryPending &&
                   ParryRules.ShouldStart(true, contact, nativeJump, nativeDoubleJump) && attempt.Open(now, sugarEquipped);
        }

        internal bool ObserveSugarBoundary(bool equipped, bool takeoff, bool dashEnded) =>
            !IsFrozen && !recoveryPending && attempt.ObserveSugarBoundary(equipped, takeoff, dashEnded);

        internal ParryOutcome ObserveContact(float now, bool contact,
                                              bool sugarEquipped = false, bool progressionPogo = false)
        {
            if (IsFrozen || recoveryPending) return ParryOutcome.Pending;
            var outcome = attempt.Poll(now, contact, sugarEquipped, progressionPogo);
            if (outcome == ParryOutcome.Hit)
            {
                recoveryPending = true;
                rewardClaimed = false;
            }
            return outcome;
        }

        internal bool TryClaimContactReward()
        {
            if (!recoveryPending || rewardClaimed) return false;
            rewardClaimed = true;
            return true;
        }

        internal bool TryBeginFreeze(double now, bool whetstone)
        {
            if (!recoveryPending || hitStop.Active) return false;
            hitStop.Begin(now, whetstone);
            return true;
        }

        internal bool AdvanceFreeze(double now, ParryInput input)
        {
            hitStop.Capture(now, input);
            if (!hitStop.TryFinish(now, out ParryInput commands)) return false;
            replay |= commands;
            return true;
        }

        internal bool CompleteRecovery()
        {
            if (IsFrozen || !recoveryPending) return false;
            recoveryPending = false;
            return true;
        }

        internal bool TakeInput(ParryInput input)
        {
            if (IsFrozen || recoveryPending || (input == ParryInput.Shoot && NativeReplayPending))
                return false;
            bool available = (replay & input) != 0;
            replay &= ~input;
            return available;
        }

        internal void InterruptWindow() { attempt.Interrupt(); }

        internal void CancelRecovery()
        {
            hitStop.Cancel();
            recoveryPending = rewardClaimed = false;
            replay = ParryInput.None;
        }

        internal void Reset()
        {
            attempt.Reset();
            CancelRecovery();
        }
    }

    internal sealed class ParryContactHistory
    {
        private struct Contact
        {
            internal int Id;
            internal bool Present;
        }

        private Contact[] contacts = new Contact[8];
        private int count;

        internal bool Any => count != 0;
        internal void Clear() { count = 0; }

        internal void BeginScan()
        {
            for (int i = 0; i < count; i++) contacts[i].Present = false;
        }

        internal bool See(int id)
        {
            for (int i = 0; i < count; i++)
            {
                if (contacts[i].Id != id) continue;
                contacts[i].Present = true;
                return true;
            }
            return false;
        }

        internal void EndScan()
        {
            int kept = 0;
            for (int i = 0; i < count; i++)
                if (contacts[i].Present) contacts[kept++] = contacts[i];
            count = kept;
        }

        internal void Remember(int id)
        {
            if (See(id)) return;
            if (count == contacts.Length) Array.Resize(ref contacts, contacts.Length * 2);
            contacts[count++] = new Contact { Id = id, Present = true };
        }
    }

}
