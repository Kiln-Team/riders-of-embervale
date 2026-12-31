// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One air move, on a key that has another use on foot. The attack has its own wait even if its rider lands.</summary>
internal sealed class DivingStrike
{
    internal KeyMove Move { get; }
    /// <summary>Seconds until the next one after a dive that hit nothing.</summary>
    internal double AfterMiss { get; }
    internal double Reach { get; }
    internal double Angle { get; }
    internal double Turn { get; }
    internal double Pitch { get; }
    internal double Down { get; }
    internal double Up { get; }
    internal double Lead { get; }
    internal double Lasts { get; }
    internal double Cue { get; }
    internal double Window { get; }
    internal double Hold { get; }
    internal double Climb { get; }
    internal double Brake { get; }
    internal double Below { get; }
    internal Vector3 Half { get; }
    internal double FullAt { get; }
    internal double Slow { get; }
    internal AirEffect Burst { get; }
    internal LeapClip? Fold { get; }
    internal LeapClip? Dive { get; }
    internal LeapClip? Hit { get; }
    internal LeapClip? Out { get; }

    internal DivingStrike(MountPart part, MountPart file)
    {
        if (file["parts"].Find("flies") is null) throw part.Wrong("slot", "needs wings");
        var slot = part.Whole("slot");
        if (slot is < 1 or > KeyMove.Slots) throw part.Wrong("slot", $"has to be 1 to {KeyMove.Slots}");
        (Reach, Angle, Turn, Pitch, Lead) = (Read("reach"), Read("angle", 90), Read("turn"), Read("pitch"), Read("lead"));
        (Down, Up, Lasts) = (Read("down", 89), Read("up", 89), Read("lasts"));
        Cue = Read("cue");
        (Window, Hold, Climb, Brake) = (Read("window"), Read("hold"), Read("climb"), Read("brake"));
        Below = Read("below");
        var high = (file["made"]["room"].Number("headroom") + Below) / 2;
        if (high is <= 0 or > 4) throw part.Wrong("below", "has to leave room for the rider in an 8 m sweep");
        Half = new((float)Read("half_width", 4), (float)high, (float)Read("half_length", 4));
        (FullAt, Slow) = (Read("full_at"), Read("slow"));
        var strength = Read("strength");
        if (Slow >= strength) throw part.Wrong("slow", "has to be less than strength");
        var push = part.Whole("push");
        if (push is < 0 or > 255) throw part.Wrong("push", "has to be 0 to 255");
        Blow rake = new(HorseBlow.Move, new("", 0), Read("hits_at"), Read("ahead"), Read("radius"), Read("again"), strength, HitReaction.Heavy, (byte)push, double.PositiveInfinity);
        Move = new("strike", slot, rake, Read("height"), Read("stamina", 1));
        AfterMiss = Read("again_after_miss", rake.Cooldown);
        Burst = new(part.Text("effect"), Read("effect_seconds"));
        var clips = part["clips"];
        (Fold, Dive, Hit, Out) = (Clip("fold"), Clip("dive"), Clip("hit"), Clip("out"));

        if (Hit is not null && Hit.Seconds < rake.HitAt) throw part.Wrong("hits_at", "is after the end of the clip");

        double Read(string key, double max = double.PositiveInfinity) => part.Number(key) is > 0 and var value && value <= max
            ? value : throw part.Wrong(key, double.IsFinite(max) ? $"has to be above 0 and at most {max}" : "has to be above 0");

        // A borrowed body uses the equivalent wing role until its own clip has been made.
        LeapClip? Clip(string key) => file["made"]["seconds"].Has(clips.Text(key)) ? LeapClip.Read(clips, key, file) : null;
    }

    internal double Strength(double speed) => double.Lerp(Slow, Move.Blow.Strength, Reins.Share(speed, 0, FullAt));

    internal AirLook? Shown(uint state) => state == Fold?.State || state == Dive?.State ? AirLook.Stoop :
        state == Hit?.State || state == Out?.State ? AirLook.Flap : null;
}
