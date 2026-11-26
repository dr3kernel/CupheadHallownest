using System;
using CupheadHallownest;

static class AthenaRules
{
    const float Scale = 1f / 55f;

    static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
    }

    static float Integrate(float v, float acceleration, int count)
    {
        float y = 0, dt = 0.5f / count;
        for (int i = 0; i < count; i++)
        {
            y += BallisticRules.Displacement(v, acceleration, dt);
            v += acceleration * dt;
        }
        return y;
    }

    static bool Near(float a, float b) => Math.Abs(a - b) < 0.0001f;

    static void Main()
    {
        float lob = BallisticRules.LobberAcceleration(Scale);
        Require(Near(Integrate(8, lob, 25), Integrate(8, lob, 60)), "Lobber position at 50 and 120 Hz");
        float twist = BallisticRules.TwistUpAcceleration(Scale, 1.08f);
        Require(Near(Integrate(0, twist, 25), Integrate(0, twist, 60)), "Twist-Up position at 50 and 120 Hz");
        Require(twist > BallisticRules.TwistUpAcceleration(Scale, 0.81f), "Twist-Up respects distinct ramps");
        Require(Near(BallisticRules.TimeToStage(20, 9.8f, 10, 0.02f), 0.01f), "stage boundary splits a fixed tick");
        Require(Near(BallisticRules.RoundaboutReturnMultiplier * 20, 32), "Roundabout return speed");
        Require(Near(BallisticRules.StandingShotY(0), -0.07f) && Near(BallisticRules.StandingShotY(2), 0.03f)
                && Near(BallisticRules.StandingShotY(4), -0.07f), "standing muzzle offset repeats");
        Require(BallisticRules.IsFlatStartContact(0, 0, 0, 0.33f, 0.35f), "initial shallow flat contact qualifies");
        Require(!BallisticRules.IsFlatStartContact(0, 0, 0.07f, 0.33f, 0.35f), "ramp does not qualify");
        Require(!BallisticRules.IsFlatStartContact(-0.7f, 0, 0, 0.33f, 0.35f), "descending projectile still strikes floor");
        Require(!BallisticRules.IsFlatStartContact(0, 0.12f, 0, 0.33f, 0.35f), "new terrain obstruction blocks");
        Require(ParryRules.AirPose(false, true, false, false, false, false, false) == "parry", "Parry while rising");
        Require(ParryRules.AirPose(false, true, false, false, false, false, true) == "parry", "Parry while falling");
        Require(ParryRules.AirPose(true, true, false, false, false, false, true) == "parry", "accepted Parry wins overlapping cinematic pose");
        Require(ParryRules.AirPose(true, false, false, false, false, false, false) == "jump_descend", "cinematic fall has a pose without a drop velocity");
        Require(ParryRules.AirPose(true, false, true, false, false, false, true) == "dash_air", "Crystal Dash wins overlapping cinematic pose");
        Require(ParryRules.AirPose(true, false, false, true, false, false, true) == "dash_air", "air dash wins overlapping cinematic pose");
        Require(ParryRules.AirPose(false, false, true, false, false, false, true) == "dash_air", "Crystal Dash beats fall");
        Require(ParryRules.AirPose(false, false, false, true, false, false, true) == "dash_air", "air dash beats fall");
        Require(ParryRules.ShouldStart(true, false, true, false, true) && ParryRules.MeterPerContact == 20, "eligible contact and one card");
        Require(!ParryRules.ShouldStart(true, false, false, false, true), "no target preserves native Double Jump");
        Require(!ParryRules.ShouldStart(true, false, true, true, false), "native ground, coyote and Wall Jump take priority");
        Require(ParryRules.ShouldStart(true, false, false, false, false), "manual attempt opens a window without a target");
        var attempt = new ParryAttempt();
        attempt.Open(2);
        Require(attempt.Poll(2.05f, false) == ParryOutcome.Pending
                && attempt.Poll(2.12f, true) == ParryOutcome.Hit
                && attempt.Poll(2.14f, true) == ParryOutcome.Pending, "one eligible target consumes the slap once");
        attempt.Open(4);
        Require(attempt.Poll(4.19f, false) == ParryOutcome.Pending
                && attempt.Poll(4.21f, true) == ParryOutcome.Miss
                && !attempt.Active, "no target inside the window yields a miss without a late slap");
        Require(!ParryRules.ShouldStart(false, true, false, false, false)
                && ParryRules.ShouldStart(false, true, true, false, false), "Parry Sugar requires a target");
    }
}
