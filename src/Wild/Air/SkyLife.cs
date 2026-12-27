// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What it does to get rid of somebody up there. Each is a piece of its own flight, not a clip.</summary>
internal enum SkyFigure
{
    /// <summary>Only a beat of its wings: nobody has to do anything.</summary>
    None,
    BankLeft, BankRight,
    /// <summary>Steeply up, all at once.</summary>
    Climbs,
    /// <summary>It lets itself fall.</summary>
    Drops,
    RollLeft, RollRight,
}

/// <summary>
/// How an animal with wings lives in the wild, and how it is won (parts.herds.soars): it circles over the height it lives on, comes down to graze, flies off when it is frightened, and goes up with whoever has got on
/// its bare back. Up there it throws them about as it flies. Staying on is the same as on a horse (<see cref="Bucking"/>): each figure has a sign, and they lean against it. Nobody comes off it in the air: who has lost it
/// is carried down first.
/// </summary>
internal sealed class SkyLife : IThrowRow
{
    // ---- its day
    /// <summary>It circles so wide, so high over the ground it lives on, and beats its wings once it has come down by between so much of that.</summary>
    internal double Wide { get; }
    internal double High { get; }
    internal (double Least, double Most) Sinks { get; }
    /// <summary>It comes over to whoever is within the first, and circles so near to them that they see all of it: the middle of its circle is no farther off than the second.</summary>
    internal double ComesOver { get; }
    internal double Beside { get; }
    /// <summary>Seconds it stays up before it comes down to graze, and seconds it grazes before it goes up again when nobody is near.</summary>
    internal (double Least, double Most) Flies { get; }
    internal (double Least, double Most) Grazes { get; }
    /// <summary>It comes down at once for somebody on their feet who is so near to where it grazes.</summary>
    internal double ComesDownFor { get; }
    /// <summary>It goes up for its own pleasure only while nobody is this near.</summary>
    internal double AloneWithin { get; }

    // ---- frightened
    /// <summary>It flies to a place so far from whoever frightened it, in sight if there is one; else as far as the last.</summary>
    internal double FleesLeast { get; }
    internal double FleesSeen { get; }
    internal double FleesMost { get; }
    /// <summary>Quiet seconds there until it flies home, and seconds it circles where there is no other place.</summary>
    internal double HomeAfter { get; }
    internal double CirclesFor { get; }

    // ---- with somebody on its back
    /// <summary>It rises to so many metres over the ground before it begins, in about so many seconds.</summary>
    internal double RisesTo { get; }
    public double SecondsIn { get; }
    /// <summary>So much air it keeps under it while it throws them.</summary>
    internal double Air { get; }
    /// <summary>It goes round the place where they got on, so wide.</summary>
    internal double Round { get; }
    /// <summary>In a figure's own time, seconds: from when to when the lean counts, and when they lose their hold if they do.</summary>
    public (double From, double Until) Counts { get; }
    public double Kick { get; }
    public bool Once => false;
    public bool Hurries => true;
    /// <summary>Seconds each figure takes until it glides again.</summary>
    internal double Banks { get; }
    internal double Climbs { get; }
    internal double Drops { get; }
    internal double Rolls { get; }
    /// <summary>One figure in so many is a barrel roll, by how good it is; 0: it doesn't roll.</summary>
    internal IReadOnlyList<int> RollsEach { get; }
    /// <summary>So many times in a ride two of them come on each other's heels, and the sign of the second so many seconds after that of the first, both by how good it is.</summary>
    internal IReadOnlyList<int> Doubles { get; }
    internal IReadOnlyList<double> DoublesAfter { get; }
    /// <summary>Metres it comes down in its drop at the most: with less than that and <see cref="Air"/> under it, it doesn't.</summary>
    internal double Falls { get; }
    /// <summary>Between two figures, where there is time for it, it beats hard once with this: it tosses its head and kicks out behind. Nothing counts then. Null: it has no clip for that.</summary>
    internal AirState? Flings { get; }
    /// <summary>Seconds it goes level by itself when it has given up, before they have the reins.</summary>
    internal double Calms { get; }
    /// <summary>Seconds in which it has to be down with them when they have lost it or let go.</summary>
    internal double DownWithin { get; }

    internal SkyLife(MountPart part, int kinds)
    {
        var circle = part["circles"];
        (Wide, High, Sinks) = (circle.Number("wide"), circle.Number("high"), circle.Two("sinks"));
        (ComesOver, Beside) = (circle.Number("comes_over"), circle.Number("beside"));
        if (!(Wide >= 20 && High > Sinks.Most && Sinks.Least > 0 && Sinks.Most >= Sinks.Least)) throw circle.Wrong("wide", "has to be 20 or more, and high more than it sinks by");
        var day = part["day"];
        (Flies, Grazes, ComesDownFor, AloneWithin) = (day.Two("flies"), day.Two("grazes"), day.Number("comes_down_for"), day.Number("alone_within"));
        var flees = part["flees"];
        (FleesLeast, FleesSeen, FleesMost) = (flees.Number("least"), flees.Number("seen"), flees.Number("most"));
        (HomeAfter, CirclesFor) = (flees.Number("home_after"), flees.Number("circles_for"));
        if (!(FleesLeast > 0 && FleesLeast < FleesSeen && FleesSeen < FleesMost)) throw flees.Wrong("least", "seen and most have to rise");
        var ride = part["ride"];
        (RisesTo, SecondsIn, Air, Round) = (ride.Number("rises_to"), ride.Number("rises_for"), ride.Number("air"), ride.Number("round"));
        (Counts, Kick, Falls) = (ride.Two("counts"), ride.Number("kick"), ride.Number("falls"));
        (Banks, Climbs, Drops, Rolls) = (ride.Number("banks"), ride.Number("climbs"), ride.Number("drops"), ride.Number("rolls"));
        RollsEach = [.. ride.Numbers("rolls_each", kinds).Select(each => (int)each)];
        var doubles = ride["doubles"];
        (Doubles, DoublesAfter) = ([.. doubles.Numbers("throws", kinds).Select(many => (int)many)], doubles.Numbers("after", kinds));
        (Calms, DownWithin) = (ride.Number("calms"), ride.Number("down_within"));
        Flings = ride.Find("flings") is { } flings ? new(flings.Text("clip"), flings.Number("seconds"), false, flings.Number("blend_in")) { GoOverAt = flings.Number("go_over_at") } : null;
        if (Flings is { } fling && !(fling.GoOverAt > fling.BlendIn && fling.GoOverAt <= fling.Seconds)) throw ride.Wrong("flings", "go_over_at has to come after blend_in and within its seconds");
        if (!(Counts.From > 0 && Counts.From < Kick && Kick <= Counts.Until && Counts.Until <= Math.Min(Math.Min(Banks, Climbs), Math.Min(Drops, Rolls))))
            throw ride.Wrong("counts", "has to lie within each figure, with the kick between its two");
        if (!(RisesTo >= Air + Falls)) throw ride.Wrong("rises_to", "has to be at least air and falls together, or it can never drop");
    }

    // ------------------------------------------------------------------------------------------------------- the row

    /// <summary>Which way they are thrown by it, and so where they have to lean.</summary>
    internal static BuckThrow KindOf(SkyFigure figure) => figure switch
    {
        SkyFigure.BankLeft or SkyFigure.RollLeft => BuckThrow.Left,
        SkyFigure.BankRight or SkyFigure.RollRight => BuckThrow.Right,
        SkyFigure.Climbs => BuckThrow.Back,
        SkyFigure.Drops => BuckThrow.Forward,
        _ => BuckThrow.Hop,
    };

    internal static SkyFigure Of(in BuckMove move) => (SkyFigure)move.Figure;

    internal static string OfMove(BuckMove move) => Of(move).ToString();

    internal BuckMove Move(SkyFigure figure, double pause) => new(KindOf(figure), pause, SecondsOf(figure), (int)figure);

    internal double SecondsOf(SkyFigure figure) => figure switch
    {
        SkyFigure.Climbs => Climbs,
        SkyFigure.Drops => Drops,
        SkyFigure.RollLeft or SkyFigure.RollRight => Rolls,
        _ => Banks,
    };

    public double SecondsOf(BuckThrow kind) => kind switch { BuckThrow.Back => Climbs, BuckThrow.Forward => Drops, _ => Banks };

    /// <summary>
    /// Banks, climbs and drops, and for the better ones a barrel roll among so many, and now and then two on each other's heels. Never the same one twice running, and the first is a bank by itself: whoever sits there for
    /// the first time learns with that. Before it, and after so many others again, it takes the time to fling itself about.
    /// </summary>
    public BuckMove[] Row(WildDice dice, WildNumbers.Kind of)
    {
        var row = new BuckMove[of.Throws];
        var (seconds, rolls) = Places(ref dice, of);
        var (last, flung) = (SkyFigure.None, 0);
        for (var i = 0; i < row.Length; i++)
        {
            var (joined, leads, heels) = (seconds.Contains(i), seconds.Contains(i + 1), SkyMoves.Heels(last));
            SkyFigure figure;
            do
                figure = joined ? heels[dice.Whole(0, heels.Count - 1)]
                    : rolls.Contains(i) ? (SkyFigure)dice.Whole((int)SkyFigure.RollLeft, (int)SkyFigure.RollRight)
                    : (SkyFigure)dice.Whole((int)SkyFigure.BankLeft, (int)(i == 0 ? SkyFigure.BankRight : leads ? SkyFigure.Climbs : SkyFigure.Drops));
            while (figure == last);
            var pause = dice.Between(of.PauseLeast, of.PauseMost);
            if (!joined && Flings is { } flings && (i == 0 || i - flung >= SkyNumbers.FlingsEach)) (flung, pause) = (i, Math.Max(pause, Says(of) + flings.GoOverAt + SkyNumbers.FlingsTakes));
            // Out of a turn to the other side it has to come level first, or its body would still say that one when the sign is there.
            if (!joined && Leans(last) * Leans(figure) < 0) pause = Math.Max(pause, Says(of) + SkyNumbers.LevelsIn);
            row[i] = Move(last = figure, pause);
            if (joined) (row[i - 1], row[i]) = Joins(row[i - 1], row[i], of);
        }
        return row;
    }

    /// <summary>The side it is turned to as a figure ends: -1 left, 1 right, 0 neither.</summary>
    private static int Leans(SkyFigure figure) => figure switch
    {
        SkyFigure.BankLeft or SkyFigure.RollLeft => -1,
        SkyFigure.BankRight or SkyFigure.RollRight => 1,
        _ => 0,
    };

    /// <summary>Which of a row come on the heels of the one before them, and which are barrel rolls: each kind spread over the whole ride, and a roll is neither of two that belong together.</summary>
    private (HashSet<int> Seconds, HashSet<int> Rolls) Places(ref WildDice dice, WildNumbers.Kind of)
    {
        var (seconds, rolls) = (new HashSet<int>(), new HashSet<int>());
        var (doubles, each) = (At(Doubles, of), At(RollsEach, of));
        // The first throw is by itself.
        for (int i = 0, wide = doubles > 0 ? (of.Throws - 1) / doubles : 0; i < doubles && wide >= 2; i++) seconds.Add(2 + i * wide + dice.Whole(0, wide - 2));
        int[] free = [.. Enumerable.Range(1, of.Throws - 1).Where(i => !seconds.Contains(i) && !seconds.Contains(i + 1))];
        var many = each > 0 ? Math.Min(of.Throws / each, free.Length) : 0;
        for (var i = 0; i < many; i++) rolls.Add(free[dice.Whole(i * free.Length / many, (i + 1) * free.Length / many - 1)]);
        return (seconds, rolls);
    }

    /// <summary>Two throws as they come on each other's heels: the first stops counting as the sign of the second comes.</summary>
    internal (BuckMove First, BuckMove Second) Joins(in BuckMove first, in BuckMove second, WildNumbers.Kind of) =>
        (first with { Seconds = At(DoublesAfter, of) - Says(of) }, second with { Pause = Says(of), Joined = true });

    /// <summary>So many seconds before a throw its sign comes.</summary>
    private double Says(WildNumbers.Kind of) => Math.Max(0, of.Answer - Counts.From);

    /// <summary>Whether two can come on each other's heels with so much time to answer: the first one has to count for a while before the sign of the second is there.</summary>
    internal bool Fits(WildNumbers.Kind of) => At(Doubles, of) == 0 || At(DoublesAfter, of) - Says(of) >= Counts.From + SkyNumbers.CountsLeast;

    private static T At<T>(IReadOnlyList<T> list, WildNumbers.Kind of) where T : struct => of.Rank >= 0 && of.Rank < list.Count ? list[of.Rank] : default;

    public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => new SkyRide(host, horse, rider, this, bucking);
}
