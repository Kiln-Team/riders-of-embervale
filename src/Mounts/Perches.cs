// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>parts.perches. The right foot of each pair, in the held clip before the body pitches. X is half the stance.</summary>
internal sealed class Perches
{
    internal Vector3 Fore { get; }
    internal Vector3 Hind { get; }
    internal float Reach { get; }
    internal float Above { get; }
    internal float Below { get; }
    internal float Inset { get; }
    internal float Shelf { get; }
    internal float Room { get; }
    internal float Tolerance { get; }
    /// <summary>So far off its grip the rock may keep its body, and it holds on all the same: in the game that was 12, 20 and 34 cm. The body is thick, and no ray tells what will be in its way.</summary>
    internal float Snug => 2.5f * Tolerance;
    /// <summary>Metres the rock may differ between left and right, and between its rim and the ground behind it. The game's cells are half a metre wide.</summary>
    internal float Rough { get; }
    /// <summary>Cells of the ground that its talons find no hold in: lava, tar.</summary>
    internal int[] Slips { get; }
    internal float MinPitch { get; }
    internal float MaxPitch { get; }
    internal float Speed { get; }
    internal float Brake { get; }
    internal float Back { get; }
    internal float Up { get; }
    internal float Stand { get; }
    internal float Boots { get; }
    internal float StepOff { get; }
    internal float StepUp { get; }
    internal double Pitched { get; }
    internal double Touch { get; }
    internal double HoldFrom { get; }
    internal double Set { get; }
    internal double Fold { get; }
    internal double Release { get; }
    internal double Flap { get; }
    internal double Over { get; }
    internal double Clearance { get; }
    internal double RiseBy { get; }
    internal double AcrossFrom { get; }
    internal double AcrossBy { get; }
    internal double SettleFrom { get; }
    internal uint Catch { get; }
    internal uint Hold { get; }
    internal uint Look { get; }
    internal uint Spring { get; }
    internal uint Climb { get; }
    /// <summary>How it gets away from a ledge its talons shut beside. Null: it only comes to rest in the air.</summary>
    internal PerchMiss? Miss { get; }
    /// <summary>What each foot knocks off the rock as it takes hold, and when in the catch: left and right in front, then behind. Null: nothing.</summary>
    internal (AirEffect Effect, double[] Feet)? Dust { get; }

    internal Perches(MountPart part)
    {
        (Fore, Hind) = (part.Place("fore"), part.Place("hind"));
        if (!(Fore.X > 0 && Hind.X > 0 && Fore.Z > Hind.Z && Fore.Y > Hind.Y && Vector3.Distance(Fore, Hind) is > 0.5f and < 8))
            throw part.Wrong("fore", "and hind must be right foot positions, fore above and ahead of hind");
        (Reach, Above, Below) = (Read("reach"), Read("above"), Read("below"));
        (Inset, Shelf, Room, Tolerance) = (Read("inset"), Read("shelf"), Read("room"), Read("tolerance"));
        Rough = Read("rough");
        Slips = [.. part.Numbers("slips").Select(cell => (int)cell)];
        (MinPitch, MaxPitch) = (Read("min_pitch"), Read("max_pitch"));
        (Speed, Brake, Back, Up, Stand) = (Read("speed"), Read("brake"), Read("back"), Read("up"), Read("stand"));
        (Boots, StepOff, StepUp) = (Read("boots"), Read("step_off"), Read("step_up"));
        (Pitched, Touch, Set, HoldFrom, Fold) = (Read("pitched"), Read("touch"), Read("set"), Read("hold_from"), Read("fold"));
        (Release, Flap, Over) = (Read("release"), Read("flap"), Read("over"));
        var haul = part["haul"];
        (Clearance, RiseBy, SettleFrom) = (haul.Number("clearance"), haul.Number("rise_by"), haul.Number("settle_from"));
        (AcrossFrom, AcrossBy) = (haul.Number("across_from"), haul.Number("across_by"));
        if (!(Clearance > 0 && Clearance < Room && RiseBy > 0 && RiseBy < SettleFrom && SettleFrom < 1 &&
              AcrossFrom >= 0 && AcrossFrom < AcrossBy && AcrossBy <= 1))
            throw part.Wrong("haul", "needs clearance below room and ordered fractions of the climb");
        if (Rough < Tolerance || Slips.Any(cell => cell is < 1 or > 127)) throw part.Wrong("rough", "must be at least tolerance, and slips cells of the ground");
        if (Inset >= Shelf || Stand <= Shelf) throw part.Wrong("shelf", "must be between inset and stand");
        if (MinPitch >= MaxPitch || MaxPitch > 90) throw part.Wrong("max_pitch", "must exceed min_pitch and be at most 90");
        if (!(Pitched <= Touch && Touch < Set && Set <= HoldFrom && HoldFrom < Fold))
            throw part.Wrong("set", "needs pitched, touch, set, hold_from and fold in that order");
        if (Release >= Flap) throw part.Wrong("flap", "must follow release");
        var clips = part["clips"];
        (Catch, Hold, Look, Spring, Climb) = (Clip("catch"), Clip("hold"), Clip("look"), Clip("spring"), Clip("climb"));

        if (part.Find("miss") is { } miss)
        {
            Miss = new(State(miss.Text("clip")), miss.Number("seconds"), miss.Number("go_over_at"), miss.Number("lets_go"), miss.Number("free"),
                (float)miss.Number("back"), (float)miss.Number("up"));
            if (!(Miss.LetsGo > 0 && Miss.LetsGo < Miss.Free && Miss.Free <= Miss.GoesOver && Miss.GoesOver <= Miss.Seconds && Miss.Back > 0 && Miss.Up >= 0))
                throw miss.Wrong("free", "needs lets_go, free, go_over_at and seconds in that order, and a way back");
        }

        if (part.Find("dust") is { } dust)
        {
            var feet = dust.Numbers("feet", 4);
            if (!(feet[0] > 0 && feet.Zip(feet.Skip(1)).All(two => two.First <= two.Second) && feet[3] <= HoldFrom)) throw dust.Wrong("feet", "needs four moments of the catch in their order");
            Dust = (new(dust.Text("effect"), dust.Number("effect_seconds")), feet);
        }

        float Read(string key) => part.Number(key) is > 0 and <= 100 and var n ? (float)n : throw part.Wrong(key, "must be positive and at most 100");
        uint Clip(string key) => State(clips.Text(key));
        static uint State(string name) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", name));
    }
}

/// <summary>
/// parts.perches.miss: the talons shut on nothing, it throws itself back from the wall and beats hard. Moments in seconds of its clip, metres away from the wall, and metres a second
/// it climbs with when its rider has the reins again.
/// </summary>
/// <param name="GoesOver">From here on the next look comes up, in step with the clip's last beat.</param>
/// <param name="LetsGo">It hangs where it reached until then.</param>
internal sealed record PerchMiss(uint Clip, double Seconds, double GoesOver, double LetsGo, double Free, float Back, float Up)
{
    internal Vector3 Away(PerchGrip grip, double time) => grip.In * (float)(-Back * Wings.Smooth(Share(time)));

    internal double Share(double time) => (time - LetsGo) / (Free - LetsGo);
}
