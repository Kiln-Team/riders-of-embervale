// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// <c>parts.herds.waters</c>: an animal that lives at the water and not in a meadow (<see cref="ShoreWalk"/>). It lies alone in its place, facing the land, and water is no wall to it.
/// </summary>
internal sealed class WildWaters
{
    /// <summary>Metres of water over the ground where it lies: 0 is the edge itself.</summary>
    internal double Least { get; }
    internal double Most { get; }
    /// <summary>So near to that the water is so deep: there it takes whoever is on it. 0: it needs none.</summary>
    internal double Within { get; }
    internal double Deep { get; }

    /// <summary>Somebody has to stand before it to feed it, where its game says (<see cref="MealLife.Stands"/>): the ground there is no more than so many metres higher than where it lies. 0: nobody asks.</summary>
    internal double Before { get; }

    /// <summary>What comes for it (<see cref="IslandLife.Raiders"/>) comes on foot: there has to be a way in from firm ground so many metres off (<see cref="Shore.WaysIn"/>). 0: nobody asks.</summary>
    internal double Lands { get; }

    /// <summary>Places that are known to be good: where one of them lies in a square, its home is looked for there first (<see cref="HerdPlan.Spots"/>). Water is found by going downhill,
    /// and the edge of a tar pool hardly ever.</summary>
    internal IReadOnlyList<Flat> Known { get; }

    /// <summary>The game's tar is as good as deep water to it (<c>parts.swims.tar</c>): its home may be out in it. Null for one that sinks there as everybody does.</summary>
    internal TarBath? Tar { get; }

    internal WildWaters(MountPart part, TarBath? tar)
    {
        Tar = tar;
        (Least, Most) = part.Two("depth");
        if (Least < 0 || Most <= Least) throw part.Wrong("depth", "has to go up from 0 or more");
        if (part.Has("beside")) (Within, Deep) = part.Two("beside");
        Before = part.Has("before") ? part.Number("before") : 0;
        Lands = part.Has("lands") ? part.Number("lands") : 0;
        if (Before < 0 || Lands < 0 || Lands > 0 && Before <= 0) throw part.Wrong("before", "has to be meters, not below 0, and lands as well, with somewhere before it to stand");
        Known = part.Has("known") ? [.. part.Rows("known", 2).Select(row => new Flat(row[0], row[1]))] : [];
        if (part.Has("beside") && (Within <= 0 || Deep <= Most)) throw part.Wrong("beside", "has to be meters and a depth of more than where it lies");
    }

    /// <summary>Whether this is one of the known places, as near as the ground is looked at.</summary>
    internal bool Knows(Flat at) => Known.Any(known => known.To(at) < 1);

    internal bool Fits(double depth) => depth >= Least && depth <= Most;
}
