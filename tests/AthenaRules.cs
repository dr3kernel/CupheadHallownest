using System;
using System.IO;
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

    static byte[] Wave()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new[] { 'R', 'I', 'F', 'F' });
        writer.Write(50);
        writer.Write(new[] { 'W', 'A', 'V', 'E', 'J', 'U', 'N', 'K' });
        writer.Write(1);
        writer.Write((short)0);
        writer.Write(new[] { 'f', 'm', 't', ' ' });
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(48000);
        writer.Write(192000);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write(new[] { 'd', 'a', 't', 'a' });
        writer.Write(4);
        writer.Write((short)-32768);
        writer.Write((short)32767);
        return stream.ToArray();
    }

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
        Require(Near(ParryRules.BounceVelocity(Scale), 1620f * Scale), "Parry bounce velocity matches 1620 px/s source scale");

        float turn = BallisticRules.OrbitAngle(0, 25f / 20f, 20f, 25f);
        float halfTurn = BallisticRules.OrbitAngle(0, 25f / 40f, 20f, 25f);
        Require(Near(turn, 2f * (float)Math.PI) && Near(halfTurn, (float)Math.PI), "orbit phase follows elapsed time");
        int initialBudget = BallisticRules.TurretDamageRemaining(30, BallisticRules.TurretShots);
        int launchAfterTwoShots = BallisticRules.TurretDamageRemaining(30, BallisticRules.TurretShots - 2);
        Require(initialBudget == 30 && launchAfterTwoShots == 20 &&
                BallisticRules.TurretDamageRemaining(30, 0) == 0, "turret launch spends only the remaining budget");
        int pulses = 0;
        while (BallisticRules.SuperPulseDue(true, pulses, 12, 0.35f, 0.10f)) pulses++;
        Require(pulses == 4 && !BallisticRules.SuperPulseDue(false, pulses, 12, 1f, 0.10f) &&
                !BallisticRules.SuperPulseDue(true, 12, 12, 2f, 0.10f), "Super catches up without pulsing past cancellation or cap");

        byte[] wav = Wave();
        Require(WavPcm16.TryRead(wav, out int channels, out int rate, out int offset, out int samples) &&
                channels == 2 && rate == 48000 && samples == 2 && BitConverter.ToInt16(wav, offset) == -32768,
                "WAV supports padded metadata and returns the actual PCM payload");
        Require(!WavPcm16.TryRead(wav[..^1], out _, out _, out _, out _), "truncated WAV rejected");
        wav[16] = 255;
        wav[17] = 255;
        wav[18] = 255;
        wav[19] = 255;
        Require(!WavPcm16.TryRead(wav, out _, out _, out _, out _), "negative WAV chunk cannot loop");
        wav = Wave();
        wav[30] = 3;
        Require(!WavPcm16.TryRead(wav, out _, out _, out _, out _), "non-PCM format rejected");
    }
}
