using System;
using CupheadHallownest;

static partial class AthenaRules
{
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
        Require(CharmHealthRules.HealthBonus(2, false) == 2 &&
                CharmHealthRules.HealthBonus(2, true) == 0 &&
                CharmHealthRules.ClampMasks(7, 5) == 5 && CharmHealthRules.ClampMasks(0, 5) == 0,
                "Heart bonuses do not undo Joni conversion and release clamps native mask snapshots");
        Require(CharmHealthRules.ProtectsContact(true, false) &&
                !CharmHealthRules.ProtectsContact(true, true) && !CharmHealthRules.ProtectsContact(false, false),
                "Smoke Bomb and Super II preserve native hazard respawn");
    }
}
