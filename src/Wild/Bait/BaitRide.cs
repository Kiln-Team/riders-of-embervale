// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// <c>parts.herds.baits.ride</c>: the ride on one that takes whoever has got on under the water (<see cref="BaitRider"/>). It rolls to one side or the other, and whoever leans against it wins that roll. The bar on their
/// screen is their air: it goes by itself all the while, and a roll that goes round takes a piece more.
/// </summary>
internal sealed class BaitRide
{
    /// <summary>Rolls they have to win, seconds of air, share of the bar that a roll takes which goes round, and seconds the sign shows before the lean counts: by how good it is.</summary>
    internal IReadOnlyList<int> Rolls { get; }
    internal IReadOnlyList<double> Air { get; }
    internal IReadOnlyList<double> Costs { get; }
    internal IReadOnlyList<double> Answers { get; }
    /// <summary>Seconds into a roll at which it is decided.</summary>
    internal double Kick { get; }

    // ---- under water
    /// <summary>Metres of water over its long axis where the water is deep enough for that, metres that axis is above its feet, and metres it keeps its feet from the bed.</summary>
    internal double Deep { get; }
    internal double Axis { get; }
    internal double Bed { get; }
    /// <summary>Metres a second it glides and goes up or down, and degrees a second it turns.</summary>
    internal double Glides { get; }
    internal double Rises { get; }
    internal double Turns { get; }
    /// <summary>Seconds into its last clip by which it is at the surface, and seconds they sit on it there before it lets them down.</summary>
    internal double Surfaces { get; }
    internal double Sits { get; }
    /// <summary>So many times it loses them for want of air, and is gone for the day.</summary>
    internal int Drowns { get; }
    /// <summary>The player's own way off it when their air is out: rows of seconds, metres out to the side, up and ahead, and degrees turned to it.</summary>
    internal double[][] Off { get; }

    // ---- what it shows. Its rider's pose for each is named as on a horse that bucks (WildPoses.Of).
    internal WildAct Gets { get; }
    internal WildAct Glide { get; }
    internal WildAct Left { get; }
    internal WildAct Right { get; }
    internal WildAct LeftHeld { get; }
    internal WildAct RightHeld { get; }
    internal WildAct Won { get; }
    /// <summary>Their pose when it floats with them after that.</summary>
    internal string SitPose { get; }

    private const int Kinds = 5;

    /// <summary>The held rolls: they begin part of the way in, on the server's clock (<see cref="HorseClips"/>).</summary>
    internal static IEnumerable<WildAct> Timed =>
        Mounts.All.Select(mount => mount.Wild?.Baits).OfType<BaitLife>().SelectMany(baits => new[] { baits.Ride.LeftHeld, baits.Ride.RightHeld }).DistinctBy(act => act.Name);

    internal BaitRide(MountPart part, MountPart seconds)
    {
        Rolls = [.. part.Numbers("rolls", Kinds).Select(rolls => (int)rolls)];
        (Air, Costs, Answers, Kick) = (part.Numbers("air", Kinds), part.Numbers("costs", Kinds), part.Numbers("answer", Kinds), part.Number("kick"));
        if (Rolls.Any(rolls => rolls < 1)) throw part.Wrong("rolls", "has to be 1 or more for every kind");
        if (Air.Any(air => air <= 0) || Costs.Any(share => share is < 0 or > 1)) throw part.Wrong("air", "has to be more than 0, and costs a share of it");
        (Deep, Axis, Bed) = (part.Number("deep"), part.Number("axis"), part.Number("bed"));
        (Glides, Rises, Turns) = (part.Number("glides"), part.Number("rises"), part.Number("turns"));
        if (!(Deep > 0 && Axis >= 0 && Bed >= 0 && Glides > 0 && Rises > 0 && Turns > 0)) throw part.Wrong("deep", "and glides, rises and turns have to be more than 0");
        (Surfaces, Sits, Drowns) = (part.Number("surfaces"), part.Number("sits"), part.Whole("drowns"));
        Off = part.Rows("off", 5);
        if (Off.Length < 2 || Off.Zip(Off.Skip(1)).Any(rows => rows.Second[0] <= rows.First[0])) throw part.Wrong("off", "has to have two rows or more, their seconds going up");

        var clips = part["clips"];
        (Gets, Glide) = (Read("gets"), Read("glides", loops: true));
        (Left, Right, LeftHeld, RightHeld, Won) = (Read("left"), Read("right"), Read("left_held"), Read("right_held"), Read("won"));
        SitPose = WildPoses.Prefix + part.Text("sits_pose");
        if (!(Kick > 0 && Kick < Math.Min(Left.Seconds, Right.Seconds))) throw part.Wrong("kick", "has to be within the clips of the rolls");
        if (!(Surfaces > 0 && Surfaces <= Won.Seconds)) throw part.Wrong("surfaces", "has to be within the clip of the won ride");

        WildAct Read(string name, bool loops = false) => WildAct.Read(clips.Text(name), seconds, loops);
    }

    private static int Of(HorseRarity rarity) => Math.Clamp((int)rarity, 0, Kinds - 1);
    internal int RollsFor(HorseRarity rarity) => Rolls[Of(rarity)];
    internal double AirFor(HorseRarity rarity) => Air[Of(rarity)];
    internal double CostFor(HorseRarity rarity) => Costs[Of(rarity)];

    /// <summary>The numbers of the throws as <see cref="Bucking"/> takes them: the lean neither takes from the grip nor gives to it, for the air is counted by what rides them.</summary>
    internal WildNumbers.Kind Kind(HorseRarity rarity) => new(0, 0, RollsFor(rarity), Answers[Of(rarity)], Glide.Seconds, Glide.Seconds, 0, 0, 0);
}

/// <summary>The rolls of one ride, for <see cref="Bucking"/>: more of them than the air is good for, to one side and the other. What was stood of them <see cref="BaitRider"/> counts.</summary>
/// <param name="deep">The ground under the deep water by where it lives (<see cref="Shore.Deep"/>).</param>
/// <param name="tar">That is tar and no water.</param>
/// <param name="land">In tar: firm ground it takes them to, won or lost.</param>
/// <param name="drowned">Their air is out.</param>
internal sealed class BaitRow(BaitLife life, HorseRarity rarity, WorldPosition? deep, TarBath? tar, Flat? land, Action drowned, Action drops) : IThrowRow
{
    private const int Most = 30;

    private BaitRide Ride => life.Ride;
    public double SecondsIn => Ride.Gets.Seconds;
    public (double From, double Until) Counts => (0, Ride.Kick);
    public double Kick => Ride.Kick;
    public bool Once => false;
    public double SecondsOf(BuckThrow kind) => kind == BuckThrow.Right ? Ride.Right.Seconds : Ride.Left.Seconds;

    public BuckMove[] Row(WildDice dice, WildNumbers.Kind kind)
    {
        var row = new BuckMove[Most];
        for (var i = 0; i < row.Length; i++)
        {
            BuckThrow side;
            do side = dice.Whole(0, 1) == 0 ? BuckThrow.Left : BuckThrow.Right;
            // The same one twice is fine, three times is dull.
            while (i > 1 && row[i - 1].Kind == side && row[i - 2].Kind == side);
            // It glides for one round of that clip between two rolls, so that a roll begins where the clip does.
            row[i] = new(side, kind.PauseLeast, SecondsOf(side));
        }
        return row;
    }

    public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => new BaitRider(host, horse, rider, bucking, life, rarity, deep, tar is null ? host.Depths : new TarDepths(host, horse, rider, tar), tar is null ? null : land, drowned, drops);
}
