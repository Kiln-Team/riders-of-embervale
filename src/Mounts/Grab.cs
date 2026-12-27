// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// A move on a key that takes an enemy between its jaws (parts.moves, "grabs"): it snaps at whoever is ahead, holds them, rolls with them and throws them off. One that is too strong for that is only bitten.
/// How it ends is known as it begins: the clips of the three ends are the same picture for picture until they part. What happens in a ride: <see cref="Grabbing"/>.
/// </summary>
internal sealed class Grab
{
    /// <summary>It snaps at an enemy so many metres away at most, and so many degrees to either side of its nose.</summary>
    internal double Reach { get; }
    internal double Angle { get; }
    /// <summary>Degrees a second it turns to them until the jaws shut.</summary>
    internal double Turns { get; }
    /// <summary>The jaws shut, and whoever is no farther from them than so many metres is between them.</summary>
    internal double Bites { get; }
    internal double Catches { get; }
    /// <summary>It stands so many seconds after it began, however fast it came.</summary>
    internal double Stops { get; }
    /// <summary>It has them so many metres above their feet.</summary>
    internal double Holds { get; }
    /// <summary>What letting go does to whoever is thrown.</summary>
    internal double Throw { get; }
    internal byte Push { get; }
    /// <summary>On the ground and afloat; null: it can't there.</summary>
    internal GrabWay? Land { get; }
    internal GrabWay? Water { get; }

    private Grab(MountPart part, MountPart mount)
    {
        (Reach, Angle, Turns) = (Spring.Positive(part, "reach"), Spring.Positive(part, "angle"), Spring.Positive(part, "turns"));
        (Bites, Catches, Stops, Holds) = (Spring.Positive(part, "bites"), Spring.Positive(part, "catches"), Spring.Positive(part, "stops"), Spring.Positive(part, "holds"));
        var throws = part["throws"];
        Throw = Spring.Positive(throws, "strength");
        var push = throws.Whole("push");
        Push = push is >= 0 and <= byte.MaxValue ? (byte)push : throw throws.Wrong("push", "has to be 0 to 255");
        (Land, Water) = (Way("land"), Way("water"));
        if (Land is null && Water is null) throw part.Wrong("land", "is missing, and so is water");

        GrabWay? Way(string name) => part.Find(name) is { } way ? new(way, mount, Bites) : null;
    }

    internal static Grab? Read(MountPart? part, MountPart mount) => part is null ? null : new(part, mount);
}

/// <summary>How it goes in one element. All times are seconds since the move began.</summary>
internal sealed class GrabWay
{
    /// <summary>It rolls with whom it has, rolls once and slips off, or snaps at nothing.</summary>
    internal LeapClip Rolls { get; }
    internal LeapClip Slips { get; }
    internal LeapClip Misses { get; }
    /// <summary>When the roll hurts whoever is held.</summary>
    internal double[] Hits { get; }
    /// <summary>When it throws them, and when the jaws slip off one that is too strong.</summary>
    internal double LetsGo { get; }
    internal double SlipsAt { get; }
    /// <summary>Where the jaws are while they are shut: when, metres to its right, up and ahead of its place, and how many degrees the head is rolled, its left side up.</summary>
    private readonly double[][] _way;

    internal GrabWay(MountPart part, MountPart mount, double bites)
    {
        (Rolls, Slips, Misses) = (LeapClip.Read(part, "rolls", mount), LeapClip.Read(part, "slips", mount), LeapClip.Read(part, "misses", mount));
        (Hits, LetsGo, SlipsAt) = (part.Numbers("hits"), part.Number("lets_go"), part.Number("slips_at"));
        if (!(LetsGo > bites && LetsGo < Rolls.Seconds)) throw part.Wrong("lets_go", $"has to be after the bite and before the clip ends at {Rolls.Seconds} s");
        if (!(SlipsAt > bites && SlipsAt < Slips.Seconds)) throw part.Wrong("slips_at", $"has to be after the bite and before the clip ends at {Slips.Seconds} s");
        var before = bites;
        foreach (var hit in Hits)
        {
            if (!(hit > before && hit < LetsGo)) throw part.Wrong("hits", "have to come one after the other, between the bite and the throw");
            before = hit;
        }
        _way = part.Rows("way", 5);
        if (_way.Length < 2 || _way[0][0] > bites || _way[^1][0] < LetsGo) throw part.Wrong("way", "has to go from the bite to the throw");
        for (var i = 1; i < _way.Length; i++)
            if (_way[i][0] <= _way[i - 1][0]) throw part.Wrong("way", "has to go on in time");
    }

    /// <summary>Where the jaws are after so many seconds, and how far the head is rolled.</summary>
    internal (Vector3 At, double Rolled) Jaws(double seconds)
    {
        var i = 1;
        while (i < _way.Length - 1 && _way[i][0] < seconds) i++;
        var (a, b) = (_way[i - 1], _way[i]);
        var share = Math.Clamp((seconds - a[0]) / (b[0] - a[0]), 0, 1);
        // Degrees go round: always the short way.
        return (Vector3.Lerp(new((float)a[1], (float)a[2], (float)a[3]), new((float)b[1], (float)b[2], (float)b[3]), (float)share), a[4] + Math.IEEERemainder(b[4] - a[4], 360) * share);
    }
}
