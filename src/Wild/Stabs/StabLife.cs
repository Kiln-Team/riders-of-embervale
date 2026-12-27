// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// How an animal fights whoever has jumped on its back that has a tail to do it with (parts.herds.stabs): it stands on its place and stabs over its own back at them, to their left or to their right, and they lean
/// out of the way. Every stab they get out of makes the next one come sooner; one that hits them costs grip, all of a mistake's at once, and it stabs once more for it. How many, how long
/// they have to answer, and what a mistake costs stands in <c>bucks</c>, as for all.
/// </summary>
internal sealed class StabLife : IThrowRow
{
    /// <summary>In a stab's own time, seconds: until when they can still get out of its way, and when the sting is gone again. The sting is there at <see cref="Kick"/>.</summary>
    public (double From, double Until) Counts { get; }
    public double Kick { get; }

    /// <summary>It stabs to its rider's left, and to the right.</summary>
    internal WildAct Left { get; }
    internal WildAct Right { get; }
    /// <summary>While they climb up: its sting still sticks, and it holds still. Then it pulls, and tears it out.</summary>
    internal WildAct Holds { get; }
    internal WildAct Pulls { get; }
    internal WildAct TearsLoose { get; }
    /// <summary>Between two stabs.</summary>
    internal WildAct Waits { get; }
    /// <summary>What it does when it has given up, one after the other.</summary>
    internal IReadOnlyList<WildAct> GivesUp { get; }

    internal StabLife(MountPart part, MountPart seconds)
    {
        (Counts, Kick) = (part.Two("counts"), part.Number("kick"));
        var clips = part["clips"];
        (Left, Right, Holds) = (Read("left"), Read("right"), Read("holds", loops: true));
        (Pulls, TearsLoose, Waits) = (Read("pulls", loops: true), Read("tears_loose"), Read("waits", loops: true));
        GivesUp = [.. clips.Words("gives_up").Select(clip => WildAct.Read(clip, seconds))];
        if (!(Counts.From > 0 && Counts.Until > Counts.From && Kick > Counts.From && Kick <= Counts.Until && Counts.Until <= Math.Min(Left.Seconds, Right.Seconds)))
            throw part.Wrong("counts", "has to go from early to late within a stab, with the kick in between");

        WildAct Read(string name, bool loops = false) => WildAct.Read(clips.Text(name), seconds, loops);
    }

    internal WildAct Of(BuckThrow kind) => kind == BuckThrow.Left ? Left : Right;

    /// <summary>The clips that go round for as long as it lasts, and so do its rider's in them.</summary>
    internal static IEnumerable<string> GoesRound(MountPart part) => [part["clips"].Text("pulls"), part["clips"].Text("waits"), StabRide.Idles];

    // ------------------------------------------------------------------------------------------------------- the row

    /// <summary>It pulls for one round, and tears its sting out.</summary>
    public double SecondsIn => Pulls.Seconds + TearsLoose.Seconds;
    public bool Once => true;
    public bool Presses => true;
    /// <summary>Struck from the left they go off to the right.</summary>
    public bool Across => true;
    public double SecondsOf(BuckThrow kind) => Of(kind).Seconds;

    /// <summary>To the left or to the right, never three times to the same side, and each comes sooner than the one before.</summary>
    public BuckMove[] Row(WildDice dice, WildNumbers.Kind kind)
    {
        List<BuckMove> row = [];
        while (row.Count < kind.Throws) row.Add(Next(row, ref dice, kind));
        return [.. row];
    }

    public BuckMove? Again(IReadOnlyList<BuckMove> row, ref WildDice dice, WildNumbers.Kind kind) => Next(row, ref dice, kind);

    private BuckMove Next(IReadOnlyList<BuckMove> row, ref WildDice dice, WildNumbers.Kind of)
    {
        BuckThrow kind;
        do kind = dice.Share() < 0.5 ? BuckThrow.Left : BuckThrow.Right;
        while (row.Count > 1 && row[^1].Kind == kind && row[^2].Kind == kind);
        // From the longest breath to the shortest over the stabs there are to begin with; whatever comes after them has the shortest.
        var share = of.Throws > 1 ? Math.Min(1, row.Count / (of.Throws - 1.0)) : 1;
        return new(kind, double.Lerp(of.PauseMost, of.PauseLeast, share), SecondsOf(kind));
    }

    public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => new StabRide(host, horse, this, bucking);
}
