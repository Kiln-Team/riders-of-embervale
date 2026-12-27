// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// How a wild animal carries somebody off who has got on its bare back and hasn't won it yet (parts.herds.runs): it doesn't buck on its place as a horse does, it runs a round about its own spot, throws them to one side
/// and the other as it goes, and leaps. Staying on is the same as on a horse (<see cref="Bucking"/>): each throw has a sign, and they lean against it.
/// </summary>
internal sealed class RunLife : IThrowRow
{
    /// <summary>The way of the round, metres. It always goes to its left, for its throws are made for that.</summary>
    internal double Round { get; }
    /// <summary>Metres a second, and what it gets faster and slower by in a second.</summary>
    internal double Speed { get; }
    internal double Push { get; }
    internal double Brakes { get; }
    /// <summary>Seconds of one stride of its gallop. A throw begins in the picture the gallop begins with, so it runs whole strides before each.</summary>
    internal double Stride { get; }
    /// <summary>One throw in so many is a leap; 0: it doesn't leap. How high and how far that goes, metres.</summary>
    internal int LeapsEach { get; }
    internal double High { get; }
    internal double Far { get; }
    /// <summary>Seconds a leap takes: getting off the ground, up and down again.</summary>
    internal double LeapSeconds => RunNumbers.LeapsOff + 2 * Math.Sqrt(2 * High / Leaping.Gravity);
    /// <summary>In a throw's own time, seconds: from when to when the lean counts, and when its back hits the rider up.</summary>
    public (double From, double Until) Counts { get; }
    public double Kick { get; }
    /// <summary>Its throws, straight on and in the turn: the last pictures of each are those of the gallop.</summary>
    internal WildAct ThrowsLeft { get; }
    internal WildAct ThrowsRight { get; }
    internal WildAct ThrowsLeftTurning { get; }
    internal WildAct ThrowsRightTurning { get; }
    /// <summary>Over which cliffs it goes, where there are some near it; null: it keeps to its round.</summary>
    internal CliffLife? Cliffs { get; }
    /// <summary>What it does when it has given up: it gets its breath, shakes itself, and rubs its head against them. Null: it only stands.</summary>
    internal IReadOnlyList<WildAct> GivesUp { get; }

    internal RunLife(MountPart part, MountPart seconds, double stride)
    {
        (Round, Speed, Push, Brakes) = (part.Number("round"), part.Number("speed"), part.Number("push"), part.Number("brakes"));
        if (!(Round > 0 && Speed > 0 && Push > 0 && Brakes > 0)) throw part.Wrong("round", "speed, push and brakes have to be more than 0");
        Stride = stride;
        (LeapsEach, High, Far) = (part.Whole("leaps_each"), part.Number("high"), part.Number("far"));
        var clips = part["clips"];
        (ThrowsLeft, ThrowsRight) = (WildAct.Read(clips.Text("left"), seconds), WildAct.Read(clips.Text("right"), seconds));
        (ThrowsLeftTurning, ThrowsRightTurning) = (WildAct.Read(clips.Text("left_turning"), seconds), WildAct.Read(clips.Text("right_turning"), seconds));
        (Counts, Kick) = (part.Two("counts"), part.Number("kick"));
        if (!(Counts.From >= 0 && Counts.From < Kick && Kick < Counts.Until && Counts.Until <= Math.Min(ThrowsLeft.Seconds, ThrowsRight.Seconds)))
            throw part.Wrong("counts", "has to lie within a throw, with the kick between its two");
        Cliffs = part.Find("cliffs") is { } cliffs ? new CliffLife(cliffs) : null;
        GivesUp = [.. clips.Words("gives_up").Select(clip => WildAct.Read(clip, seconds))];
    }

    // It has only just set off.
    public double SecondsIn => Bucking.SecondsIn;
    public bool Once => false;
    public double SecondsOf(BuckThrow kind) => kind switch { BuckThrow.Leap => LeapSeconds, BuckThrow.Left => ThrowsLeft.Seconds, _ => ThrowsRight.Seconds };
    public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => new RunRide(host, horse, rider, this, bucking);

    /// <summary>To one side and the other, and among so many throws one leap. The first is no leap: it has only just set off.</summary>
    public BuckMove[] Row(WildDice dice, WildNumbers.Kind of)
    {
        var (row, leaps) = (new BuckMove[of.Throws], -1);
        for (var i = 0; i < row.Length; i++)
        {
            if (LeapsEach > 0 && i % LeapsEach == 0)
                leaps = i + LeapsEach <= row.Length ? i + dice.Whole(i == 0 && LeapsEach > 1 ? 1 : 0, LeapsEach - 1) : -1;
            BuckThrow kind;
            do kind = dice.Share() < 0.5 ? BuckThrow.Left : BuckThrow.Right;
            while (i > 1 && row[i - 1].Kind == kind && row[i - 2].Kind == kind);
            // Whole strides, at least one.
            var pause = Math.Max(1, Math.Round(dice.Between(of.PauseLeast, of.PauseMost) / Stride)) * Stride;
            if (i == leaps) kind = BuckThrow.Leap;
            row[i] = new(kind, pause, SecondsOf(kind));
        }
        return row;
    }
}
