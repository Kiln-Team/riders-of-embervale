// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a harpoon thrower does. The numbers go over the network: a new one goes to the end.</summary>
internal enum ThrowerDoes : byte
{
    /// <summary>It stands there covered, and nobody can do anything with it.</summary>
    Sleeps,
    Wakes,
    /// <summary>Its bow is slack. Somebody can wind it.</summary>
    Stands,
    Winds,
    /// <summary>A bolt lies in it, whether anybody stands at it or not.</summary>
    Loaded,
    Shoots,
    /// <summary>After a miss: the chain is drawn in, and it is wound again.</summary>
    Rewinds,
    /// <summary>Its chain holds her.</summary>
    Holds,
    Breaks,
    /// <summary>For the rest of her time in the air.</summary>
    Broken,
    Folds,
}

/// <summary>Where a bolt holds in her: seven places on her skin.</summary>
/// <param name="Slot">The slot of her body whose joint it is on.</param>
/// <param name="Body">About where that is as she flies, from the point she turns about: X right, Y up, Z ahead. The rules go by this one.</param>
/// <param name="OnHer">And where it really is, in that joint's axes, for the picture; and the way a bolt goes in there.</param>
internal sealed record ChainHold(string Slot, Vector3 Body, Vector3 OnHer, Vector3 Went)
{
    // Measured on her skin, shot at from below, over the clips she flies with (out/dragon/chains/holds). With her beats her trunk goes up and down by half a metre and her arms by one: within what a bolt may miss by.
    internal static readonly IReadOnlyList<ChainHold> All =
    [
        new("Chest", new(0, -1.8f, 0.3f), new(-0.41f, -1.99f, 0), new(-0.16f, 0.99f, 0)),
        new("Chest", new(-1.6f, -0.7f, 0.5f), new(-0.5f, -0.86f, -1.57f), new(0.17f, 0.58f, 0.79f)),
        new("Chest", new(1.6f, -0.7f, 0.5f), new(-0.5f, -0.86f, 1.57f), new(0.17f, 0.58f, -0.79f)),
        new("ArmL", new(-2.5f, 0.9f, 0), new(-1.87f, -0.42f, 0.09f), new(0.16f, 0.96f, -0.21f)),
        new("Block", new(2.5f, 0.9f, 0), new(-1.87f, -0.42f, -0.09f), new(0.16f, 0.96f, 0.21f)),
        new("Pelvis", new(-1.3f, -1, -1.9f), new(-0.02f, -0.49f, -1.31f), new(-0.18f, 0.55f, 0.82f)),
        new("Pelvis", new(1.3f, -1, -1.9f), new(-0.02f, -0.5f, 1.31f), new(-0.18f, 0.55f, -0.82f)),
    ];

    /// <summary>Her trunk; and each of her arms from the shoulder to the elbow, and on to the wrist.</summary>
    private static readonly (Vector3 From, Vector3 To)[] s_body =
    [
        (new(0, -0.6f, -2.4f), new(0, 0.2f, 2.4f)),
        (new(-1, -0.2f, 0.5f), new(-2.6f, 1, -0.1f)), (new(1, -0.2f, 0.5f), new(2.6f, 1, -0.1f)),
        (new(-2.6f, 1, -0.1f), new(-5.2f, 2.4f, 0.6f)), (new(2.6f, 1, -0.1f), new(5.2f, 2.4f, 0.6f)),
    ];

    /// <summary>Metres from a place in those axes to her trunk, her shoulders or the arms of her wings.</summary>
    internal static float Off(Vector3 place)
    {
        var least = float.PositiveInfinity;
        foreach (var (from, to) in s_body)
        {
            var along = to - from;
            var share = Math.Clamp(Vector3.Dot(place - from, along) / along.LengthSquared(), 0, 1);
            least = MathF.Min(least, Vector3.DistanceSquared(place, Vector3.Lerp(from, to, share)));
        }
        return MathF.Sqrt(least);
    }

    /// <summary>So far from a thrower is that place on her.</summary>
    /// <param name="her">The point she turns about, from the place the thrower does.</param>
    internal static float Far(int sits, Vector3 her, Quaternion turn) => (her + Vector3.Transform(All[sits].Body, turn)).Length();
    /// <summary>Its chain gets there. A bolt may still miss her by some metres and hold, but no chain is longer for that.</summary>
    internal static bool Reaches(int sits, Vector3 her, Quaternion turn) => Far(sits, her, turn) <= ChainNumbers.BoltFar;

    /// <summary>The one nearest to a place in those axes.</summary>
    internal static int Nearest(Vector3 place)
    {
        var (which, least) = (0, float.PositiveInfinity);
        for (var i = 0; i < All.Count; i++)
            if (Vector3.DistanceSquared(All[i].Body, place) is var off && off < least) (which, least) = (i, off);
        return which;
    }
}

/// <summary>A bolt on its way, in seconds since it left the thrower. The same on the server and on every screen.</summary>
internal readonly record struct ChainBolt(Vector3 From, Vector3 Way)
{
    /// <summary>So far ahead of the place the thrower turns about its point is as it leaves; and so far off the line of the view and that of the bolt meet.</summary>
    internal const float Leaves = ChainNumbers.BoltLong + ChainNumbers.RestsIn, Meets = 24;

    internal Vector3 At(double age) => From + Way * (ChainNumbers.BoltFast * (float)age) - Vector3.UnitY * (ChainNumbers.BoltFalls / 2 * (float)(age * age));
    internal Vector3 Goes(double age) => Way * ChainNumbers.BoltFast - Vector3.UnitY * (ChainNumbers.BoltFalls * (float)age);

    /// <summary>Shorten the last step to where the chain runs out, allowing for the drop of the bolt.</summary>
    internal bool Ends(Vector3 pivot, double before, ref double age)
    {
        const float reach = ChainNumbers.BoltFar * ChainNumbers.BoltFar;
        if (Vector3.DistanceSquared(At(age), pivot) < reach) return false;
        var after = age;
        for (var i = 0; i < 16; i++)
        {
            var middle = (before + after) / 2;
            if (Vector3.DistanceSquared(At(middle), pivot) < reach) before = middle;
            else after = middle;
        }
        age = before;
        return true;
    }

    /// <summary>Steeper than this look they don't go round any more: straight up there is no side to turn to.</summary>
    private const float Level = 0.062f;

    /// <summary>How the thrower, and whoever stands at it, is turned for a look: radians round the upright, from +z by way of +x. Their eye is beside it, so the steeper they look the more that is off the look's own.</summary>
    /// <param name="looks">One metre long.</param>
    internal static float Round(Vector3 looks) => MathF.Atan2(looks.X, looks.Z) + MathF.Asin(ChainNumbers.SeesAt.X / (Meets * MathF.Max(Flat(looks), Level)));
    private static float Flat(Vector3 way) => MathF.Sqrt(way.X * way.X + way.Z * way.Z);

    /// <summary>Which way the thrower points so that its bolt goes to what is in the middle of the view: that is beside the thrower and over it.</summary>
    /// <param name="looks">The way of that view, one metre long.</param>
    internal static Vector3 Points(Vector3 looks)
    {
        // As the thrower is turned the place where the two lines meet is straight ahead of it.
        var (at, flat) = (ChainNumbers.SeesAt, Meets * MathF.Max(Flat(looks), Level));
        var (ahead, high) = (at.Z + MathF.Sqrt(flat * flat - at.X * at.X), at.Y + Meets * looks.Y);
        // No farther up or down than it turns.
        var up = Math.Clamp(MathF.Atan2(high, ahead), ChainNumbers.TiltsLeast * MathF.PI / 180, ChainNumbers.TiltsMost * MathF.PI / 180);
        var ((sin, cos), (rises, along)) = (MathF.SinCos(Round(looks)), MathF.SinCos(up));
        return new(sin * along, rises, cos * along);
    }

    /// <summary>The other way round: how somebody has to look for the thrower to point that way.</summary>
    /// <param name="points">One metre long, and no steeper than the thrower turns.</param>
    internal static Vector3 LooksFor(Vector3 points)
    {
        var at = About(MathF.Atan2(points.X, points.Z));
        var along = Vector3.Dot(points, at);
        return Vector3.Normalize(points * (along + MathF.Sqrt(along * along - at.LengthSquared() + Meets * Meets)) - at);
    }

    /// <summary>Where the view of whoever aims is, from the place the thrower turns about: behind the point it goes round, which is a place on their body.</summary>
    internal static Vector3 Eye(Vector3 looks) => About(Round(looks)) - looks * ChainNumbers.SeesFrom;
    private static Vector3 About(float round) => Vector3.Transform(ChainNumbers.SeesAt, Quaternion.CreateFromAxisAngle(Vector3.UnitY, round));

    /// <param name="pivot">The place the thrower turns about.</param>
    internal static ChainBolt Shot(Vector3 pivot, Vector3 looks) => Points(looks) is var way ? new(pivot + InItsRail(way), way) : default;

    /// <summary>Its point as it lies in the rail of a thrower that points so, from the place that turns about: a hand's breadth over the line through it, where the chain runs too. So nothing jumps as it leaves.</summary>
    internal static Vector3 InItsRail(Vector3 way)
    {
        var over = Vector3.UnitY - way * way.Y;
        return way * Leaves + (over.LengthSquared() > 1e-6f ? Vector3.Normalize(over) * ChainNumbers.RunsHigh : default);
    }
}

internal static class HuntThrowers
{
    /// <summary>Where they stand by a trap as it was planned: beside its posts, the one with the core first. Metres from the bait, on level ground.</summary>
    internal static IReadOnlyList<Vector3> Feet(Vector3 ahead, float ground)
    {
        var side = new Vector3(ahead.Z, 0, -ahead.X) * (HuntNumbers.PostsApart / 2 + ChainNumbers.Outwards);
        var middle = -ahead * (HuntNumbers.PostsBehind - ChainNumbers.Ahead) + Vector3.UnitY * ground;
        return [middle + side, middle - side];
    }

    /// <summary>Check both heights before putting down either solid. Null while a cell is still loading.</summary>
    internal static IReadOnlyList<Vector3>? Feet(HuntTrap trap, Func<WorldPosition, double, (Probe Found, WorldPosition At)> ground)
    {
        var feet = Feet(trap.Ahead, trap.Ground).ToArray();
        for (var i = 0; i < feet.Length; i++)
        {
            var at = HuntTrap.At(trap.Bait, feet[i]);
            var (found, below) = ground(at with { Y = at.Y + 3 }, 400);
            if (found == Probe.Later) return null;
            if (found == Probe.Yes && Math.Abs(below.Y - at.Y) < 4) feet[i].Y = (float)(below.Y - trap.Bait.Y);
        }
        return feet;
    }
}

/// <summary>One of the two throwers, as the server has it. Places in metres from the bait.</summary>
internal sealed class HuntThrower(int index)
{
    /// <summary>0: at the post with the core that arrows go for.</summary>
    internal int Index => index;
    internal Vector3 Foot { get; set; }
    /// <summary>The place it turns about, and its chain with it.</summary>
    internal Vector3 Pivot => Foot + Vector3.UnitY * ChainNumbers.PivotHigh;
    internal ThrowerDoes Does { get; private set; }
    /// <summary>Seconds since it began to do that.</summary>
    internal double In { get; set; }
    /// <summary>Who stands at it; and since when, by the clock of the fight.</summary>
    internal EntityId Who { get; private set; }
    internal double Since { get; private set; } = double.NegativeInfinity;
    /// <summary>When a burnt thrower is ready. A burst chain stays broken until the next air part.</summary>
    internal double ReadyAt { get; set; } = double.PositiveInfinity;
    /// <summary>The way whoever stands at it looks, as far as the server knows.</summary>
    internal Vector3 Looks { get; set; } = Vector3.UnitZ;

    /// <summary>Another number for each bolt; and the one that flies, with its age.</summary>
    internal int Shot { get; private set; }
    internal ChainBolt? Bolt { get; private set; }
    internal double Age { get; set; }
    /// <summary>By so much the picture of whoever shot it was late.</summary>
    internal double Late { get; private set; }

    /// <summary>For the log. Who shot the last bolt; how near it has come to her, and how far from here that place on her was then; and of whoever stands at it now: how often they have shot, how far they have turned in all and how fast at the
    /// most, in degrees and degrees a second.</summary>
    internal EntityId By { get; private set; }
    internal (float Off, float Far) Past { get; set; }
    internal int Shots { get; private set; }
    internal double Turned { get; private set; }
    internal double Fastest { get; private set; }
    private Vector3 _looked;

    /// <summary>In every step.</summary>
    internal void Watches(double seconds)
    {
        var turns = Math.Acos(Math.Clamp(Vector3.Dot(_looked, Looks), -1, 1)) * 180 / Math.PI;
        _looked = Looks;
        if (Who.IsNone || seconds <= 0) return;
        (Turned, Fastest) = (Turned + turns, Math.Max(Fastest, turns / seconds));
    }

    internal ChainDoes Chain { get; private set; }
    internal double ChainIn { get; set; }
    /// <summary>0: until something happens.</summary>
    internal double ChainLasts { get; private set; }
    /// <summary>The place in her the bolt sits in (<see cref="ChainHold.All"/>).</summary>
    internal int Sits { get; set; }
    /// <summary>Where a bolt that missed has ended.</summary>
    internal Vector3 Ended { get; private set; }
    /// <summary>The strip its chain whips over once it has burst.</summary>
    internal (Vector3 From, Vector3 Way) Strip { get; set; }

    /// <summary>It counts up with everything that everybody has to hear of.</summary>
    internal int Changes { get; private set; }

    internal bool MayBeTaken => Who.IsNone && Does is ThrowerDoes.Stands or ThrowerDoes.Loaded;
    /// <summary>It is there for somebody: awake, and not broken.</summary>
    internal bool IsAwake => Does is >= ThrowerDoes.Stands and <= ThrowerDoes.Holds;
    internal bool CanBurn(double clock) => IsAwake && Chain is ChainDoes.None or ChainDoes.Falls && clock - Since >= ChainNumbers.SafeFromBreak;

    internal void Goes(ThrowerDoes does)
    {
        if (does == Does) return;
        (Does, In, Changes) = (does, 0, Changes + 1);
    }

    internal void Goes(ChainDoes does, double lasts = 0)
    {
        (Chain, ChainIn, ChainLasts, Changes) = (does, 0, lasts, Changes + 1);
    }

    internal void Takes(EntityId who, double clock) => (Who, Since, Changes, Shots, Turned, Fastest) = (who, clock, Changes + 1, 0, 0, 0);
    internal void Leaves()
    {
        if (!Who.IsNone) (Last, Who, Changes) = (Who, EntityId.None, Changes + 1);
    }
    /// <summary>Who stood there last.</summary>
    internal EntityId Last { get; private set; }

    internal void Shoots(ChainBolt bolt, double late)
    {
        (Bolt, Age, Late, Shot, By, Past, Shots) = (bolt, 0, late, Shot + 1, Who, (float.PositiveInfinity, 0), Shots + 1);
        Goes(ThrowerDoes.Shoots);
        Goes(ChainDoes.Flies);
    }

    internal void Misses(Vector3 at)
    {
        (Bolt, Ended) = (null, at);
        Goes(ChainDoes.Falls, ChainNumbers.Rewinds);
    }

    internal void Hits(int sits)
    {
        (Bolt, Sits) = (null, sits);
        Goes(ThrowerDoes.Holds);
        Goes(ChainDoes.Snaps, ChainNumbers.Snaps);
    }
}
