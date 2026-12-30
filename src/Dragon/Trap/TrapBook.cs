// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the world keeps of the traps players have set up. Saved as JSON with the world: members only get added.</summary>
public sealed class TrapsRecord
{
    /// <summary>The oldest first: a dragon comes to that one first.</summary>
    public List<TrapRecord> Traps { get; set; } = [];
    /// <summary>By character: how many traps they still have to get back.</summary>
    public Dictionary<string, int> Owed { get; set; } = [];
    /// <summary>The characters who have learned to make one (<see cref="TrapRecipe"/>).</summary>
    public HashSet<string> Makers { get; set; } = [];
}

/// <summary>One trap: whose it is and where all of it stands, so that nobody has to ask the land again to put it up once more.</summary>
public sealed class TrapRecord
{
    /// <summary>The character who set it up.</summary>
    public string Owner { get; set; } = "";
    /// <summary>The bait, on the ground.</summary>
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    /// <summary>Degrees: the way a dragon looks that stands at the bait.</summary>
    public float Yaw { get; set; }
    /// <summary>The knot is beside the post that is on the left of whoever looks at the bait from the front.</summary>
    public bool KnotFirst { get; set; } = true;
    /// <summary>How much higher than the bait the ground is: under that post, under the other, and where her feet stand.</summary>
    public float FirstUp { get; set; }
    public float OtherUp { get; set; }
    public float FeetUp { get; set; }
    /// <summary>Seconds with a hunter near until a dragon smells it.</summary>
    public double Smells { get; set; }
    /// <summary>The net fell with no dragon in it: it lies on the ground until somebody takes the trap down.</summary>
    public bool Fallen { get; set; }

    internal WorldPosition Bait => new(X, Y, Z);
    internal bool Sound => Owner is { Length: > 0 } && double.IsFinite(X + Y + Z + Smells) && float.IsFinite(Yaw + FirstUp + OtherUp + FeetUp);

    internal static TrapRecord Of(string owner, HuntTrap trap, double smells)
    {
        var says = TrapSays.Of(new(0, default, false), new(TrapNo.None, trap));
        return new()
        {
            Owner = owner, X = trap.Bait.X, Y = trap.Bait.Y, Z = trap.Bait.Z, Yaw = MathF.Atan2(trap.Ahead.X, trap.Ahead.Z) * 180 / MathF.PI,
            KnotFirst = says.KnotFirst, FirstUp = says.FirstUp, OtherUp = says.OtherUp, FeetUp = trap.Ground, Smells = smells,
        };
    }

    internal HuntTrap Trap()
    {
        var ahead = new TrapPose(Bait, Yaw).Ahead;
        var (first, other) = Posts(Bait, ahead, FirstUp, OtherUp);
        return new(Bait, ahead, FeetUp, KnotFirst ? [first, other] : [other, first], Between(first, other));
    }

    /// <summary>The feet of the two posts, the one first that is on the left of whoever looks at the bait from the front.</summary>
    internal static (WorldPosition First, WorldPosition Other) Posts(WorldPosition bait, Vector3 ahead, float firstUp, float otherUp)
    {
        var side = new Vector3(ahead.Z, 0, -ahead.X) * (HuntNumbers.PostsApart / 2);
        var back = -ahead * HuntNumbers.PostsBehind;
        return (HuntTrap.At(bait, back + side + Vector3.UnitY * firstUp), HuntTrap.At(bait, back - side + Vector3.UnitY * otherUp));
    }

    /// <summary>Between their tops.</summary>
    internal static WorldPosition Between(WorldPosition one, WorldPosition other) => new((one.X + other.X) / 2, Math.Max(one.Y, other.Y) + HuntNumbers.PostsHigh, (one.Z + other.Z) / 2);
}
