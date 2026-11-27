using System;
using CupheadHallownest;

static partial class AthenaRules
{
    static void TestGoldMasterMotion()
    {
        var native = new CupheadMotor.RunSpeeds(10, 12, 14, 6);
        var normal = native.ForMove(Scale, locked: false);
        var locked = native.ForMove(Scale, locked: true);
        Require(Near(normal.Standard, 490f / 55f) && normal.Charmed == 12 &&
                normal.Combined == 14 && normal.Walk == 6,
                "free movement preserves native charm and walk speed variants");
        Require(locked.Standard == 0 && locked.Charmed == 0 && locked.Combined == 0 && locked.Walk == 0 &&
                native.Standard == 10 && native.Charmed == 12 && native.Combined == 14 && native.Walk == 6,
                "aim and Beam locks cover every native speed path without losing the snapshot");
        Require(CupheadMotor.JumpHoldSteps(float.NaN) == 0 && CupheadMotor.JumpHoldSteps(0f) == 0 &&
                CupheadMotor.JumpHoldSteps(0.02f) == 7, "jump hold handles invalid clocks and preserves the 50 Hz budget");
        Require(MuzzleRules.IsBenchPose("Bench Sit") && MuzzleRules.IsBenchPose("Sit Idle") &&
                !MuzzleRules.IsBenchPose("Scene Transition") && !MuzzleRules.IsBenchPose("Idle"),
                "cinematic transition and nearby idle do not select the seated pose");
    }

    static void TestGoldMasterCombat()
    {
        Require(!BallisticRules.LobberFuseElapsed(true, "Lobber", 1.9999f) &&
                BallisticRules.LobberFuseElapsed(true, "Lobber", 2f) &&
                !BallisticRules.LobberFuseElapsed(false, "Lobber", 2f) &&
                !BallisticRules.LobberFuseElapsed(true, "Roundabout", 2f),
                "Lobber EX detonates after its own documented ground fuse");
        var hits = new ImpactHistory(4);
        Require(hits.TryRemember(11) && !hits.TryRemember(11) && hits.TryRemember(22),
                "a pending native callback reserves only its own target against reentry");
        hits.Forget(11);
        Require(hits.TryRemember(11) && !hits.TryRemember(22),
                "a refused callback can retry without releasing a different target");
    }

    static void TestGoldMasterMeter()
    {
        var meter = new SuperMeter();
        var profile = new object();
        meter.Bind(profile);
        Require(meter.Cards == 2 && meter.IsBound, "initial two-card Hallownest adaptation");
        meter.Add(10f);
        Require(meter.CardFill(0) == 1 && meter.CardFill(1) == 1 &&
                Near(meter.CardFill(2), 0.5f) && meter.CardFill(3) == 0,
                "five-card HUD separates full, partial and empty cards");
        Require(meter.Spend(SuperMeter.CardCost) && Near(meter.Value, 30f) &&
                !meter.Spend(SuperMeter.Capacity), "EX costs one card and insufficient Super spends nothing");
        meter.Bind(profile);
        meter.Bind(null);
        Require(Near(meter.Value, 30f), "reattaching or a transient null profile cannot refill the meter");
        meter.Add(150f);
        meter.Add(float.NaN);
        Require(meter.Cards == 5 && meter.Spend(SuperMeter.Capacity) && meter.Value == 0f,
                "Super spends the full bounded meter once");
        meter.Bind(new object());
        Require(meter.Cards == 2, "a new profile receives its own meter");
        meter.Clear();
        Require(!meter.IsBound && meter.Cards == 0, "leaving gameplay can drop the profile and remove the HUD");
        Require(CharmHealthRules.HealthBonus(2, false, false) == 2 &&
                CharmHealthRules.HealthBonus(2, true, false) == 0 &&
                CharmHealthRules.HealthBonus(2, false, true) == 0 &&
                CharmHealthRules.ClampMasks(7, 5) == 5 && CharmHealthRules.ClampMasks(0, 5) == 0,
                "Heart bonuses respect Joni and Pantheon Shell, and release clamps mask snapshots");
        Require(CharmHealthRules.ProtectsContact(true, false) &&
                !CharmHealthRules.ProtectsContact(true, true) && !CharmHealthRules.ProtectsContact(false, false),
                "Smoke Bomb and Super II preserve native hazard respawn");
        var hero = new object();
        using (new OwnedHitScope<object, object>.Lease(hero, null, false))
        {
            using (new OwnedHitScope<object, object>.Lease(null, null, false))
                Require(!OwnedHitScope<object, object>.Matches(hero, null),
                    "nested environmental damage can temporarily clear contact protection");
            Require(OwnedHitScope<object, object>.Matches(hero, null),
                    "nested hazard unwinding restores only the original contact scope");
        }
    }
}
