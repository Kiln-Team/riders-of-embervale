// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Why a trap can't stand just there. Goes over the wire: members only get added.</summary>
internal enum TrapNo : byte
{
    None, NotReady, TooFar, AtBase, NoSky, Uneven, InTheWay, Land, NearTrap, YoursStands,
    /// <summary>Not because of the place.</summary>
    Sits, CantBuild,
    /// <summary>The Shroud kills there.</summary>
    Shroud,
}

/// <summary>What the judge says about one place.</summary>
/// <param name="Trap">Where all of it stands; it is there as soon as it fits.</param>
/// <param name="Where">The place that is wrong: the worst of the ground, what a look into the air ended at, the other trap.</param>
/// <param name="Much">Metres: how much higher the ground is there, how far away the other trap or the base is.</param>
/// <param name="Things">What is in the way, the nearest to the bait first.</param>
internal sealed record TrapVerdict(TrapNo No, HuntTrap? Trap = null, WorldPosition? Where = null, double Much = 0, IReadOnlyList<HuntSolid>? Things = null);

/// <summary>Whether a trap can stand at exactly one place, turned exactly so. The same rules as <see cref="HuntSearch"/>, which looks around for a better place; this one says what is wrong with this one.</summary>
/// <param name="ahead">The way she looks when she stands there: from the net to the bait and on.</param>
internal sealed class TrapJudge(IHuntPlace place, IReadOnlyList<HuntSolid> solids, WorldPosition bait, Vector3 ahead)
{
    /// <summary>So often one thing is asked again while nobody can tell: a step has only so many looks for everybody.</summary>
    private const int Again = 5;

    private readonly Vector3 _ahead = (ahead with { Y = 0 }).Length() < 0.01f ? Vector3.UnitZ : Vector3.Normalize(ahead with { Y = 0 });
    private WorldPosition? _bait;
    private HuntTrap? _fits;
    private int? _nearer;
    private int _asked;

    /// <summary>One step. Null: it goes on.</summary>
    internal TrapVerdict? Step()
    {
        if (_bait is not { } on)
        {
            if (HuntTrap.On(place, bait, Vector3.Zero) is not { } ground) return Waits();
            if (place.NearBase(ground)) return new(TrapNo.AtBase);
            // Before the trees: in deadly Shroud there is no better place a few steps on, and whoever looks for one dies.
            if (place.Deadly(ground) is true) return new(TrapNo.Shroud, Where: ground);
            if (place.Clear(HuntTrap.At(ground, Vector3.UnitY * 2), HuntTrap.At(ground, Vector3.UnitY * (float)TrapNumbers.Sky)) is not { } open) return Waits();
            if (!open) return new(TrapNo.NoSky, Where: ground);
            (_bait, _asked) = (ground, 0);
            if (HuntTrap.AllInTheWay(solids, ground, _ahead).OrderBy(s => Off(s, ground)).Take(TrapNumbers.ShowsMost).ToArray() is { Length: > 0 } things) return new(TrapNo.InTheWay, Things: things);
            return null;
        }
        if (_fits is not { } fits)
        {
            // From the first post to the other, as HuntTrap.AllInTheWay has it.
            Vector3 across = new(-_ahead.Z, 0, _ahead.X);
            switch (HuntTrap.Stands(place, on, across, _ahead, out var trap, out var where))
            {
                case HuntNo.None:
                    (_fits, _asked) = (trap, 0);
                    return null;
                case HuntNo.Uneven: return new(TrapNo.Uneven, Where: where?.At, Much: where?.By ?? 0);
                case HuntNo.Shroud: return new(TrapNo.Shroud, Where: where?.At);
                case HuntNo.Blocked: return new(TrapNo.Land, Where: where?.At, Much: where?.By ?? 0);
                default: return Waits();
            }
        }
        // Last of all beside which post the knot goes. Each is a step of its own.
        if (_nearer is not { } nearer)
        {
            _nearer = fits.Reached(place, 0, true);
            return _nearer < HuntTrap.SidesEnough ? null : new(TrapNo.None, fits);
        }
        return new(TrapNo.None, fits.Reached(place, 1, false) > nearer + 1 && fits.Mirrored(solids) is { } other ? other : fits);
    }

    private TrapVerdict? Waits() => ++_asked < Again ? null : new(TrapNo.NotReady);

    /// <summary>Metres from the bait to the nearest side of its box.</summary>
    private static double Off(in HuntSolid solid, WorldPosition from)
    {
        var (x, z) = (Math.Max(Math.Max(solid.Min.X - from.X, from.X - solid.Max.X), 0), Math.Max(Math.Max(solid.Min.Z - from.Z, from.Z - solid.Max.Z), 0));
        return Math.Sqrt(x * x + z * z);
    }
}

/// <summary>What a thing in the way is, in words.</summary>
internal enum TrapThing : byte { Something, Tree, Bush, Rock, Ruin }

internal static class TrapThings
{
    /// <summary>The game's names for its things, the first that fits: a "Tree_Stump" is a tree, and so is a palm.</summary>
    private static readonly (string Word, TrapThing Is)[] s_words =
    [
        ("Bush", TrapThing.Bush), ("Fern", TrapThing.Bush), ("Shrub", TrapThing.Bush), ("Plant", TrapThing.Bush), ("Flower", TrapThing.Bush), ("Cactus", TrapThing.Bush), ("Mushroom", TrapThing.Bush),
        ("Tree", TrapThing.Tree), ("Palm", TrapThing.Tree), ("Trunk", TrapThing.Tree), ("Stump", TrapThing.Tree), ("Log", TrapThing.Tree), ("Root", TrapThing.Tree),
        ("Rock", TrapThing.Rock), ("Stone", TrapThing.Rock), ("Boulder", TrapThing.Rock), ("Cliff", TrapThing.Rock), ("Ore", TrapThing.Rock), ("Crystal", TrapThing.Rock),
        ("Wall", TrapThing.Ruin), ("Ruin", TrapThing.Ruin), ("Pillar", TrapThing.Ruin), ("Column", TrapThing.Ruin), ("Tower", TrapThing.Ruin), ("House", TrapThing.Ruin), ("Fence", TrapThing.Ruin), ("Arch", TrapThing.Ruin),
    ];

    /// <summary>"Scatter_Loot_DeepForest_Above_Tree_01_c" is a tree. The place it is from comes first in its name ("DeepForest") and is no word of these.</summary>
    internal static TrapThing Of(string name)
    {
        foreach (var part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
            foreach (var (word, kind) in s_words)
                if (part.StartsWith(word, StringComparison.OrdinalIgnoreCase) || part.EndsWith(word, StringComparison.OrdinalIgnoreCase)) return kind;
        return TrapThing.Something;
    }
}
