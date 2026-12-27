// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What is asked about a place for a trap.</summary>
internal interface IHuntPlace
{
    /// <summary>The height of the ground there; null: nobody can tell now.</summary>
    double? Ground(WorldPosition place);
    /// <summary>Nothing solid between two places. Null: nobody can tell now.</summary>
    bool? Clear(WorldPosition from, WorldPosition to);
    /// <summary>Where that look ended, when something solid was between the two. Null: nobody can say.</summary>
    WorldPosition? Struck(WorldPosition from, WorldPosition to) => null;
    /// <summary>Whoever stands there dies of the Shroud in seconds. Null: nobody can tell now.</summary>
    bool? Deadly(WorldPosition feet);
    bool NearBase(WorldPosition place);
    /// <summary>What players have made is there, a base or a trap: she doesn't come down on it.</summary>
    bool Taken(WorldPosition feet) => false;
    /// <summary>What reaches into that box and can be bumped into: trees and rocks, which no look from one place to another sees.</summary>
    IHuntLook Around(WorldPosition min, WorldPosition max);
    /// <summary>That is why no trap stands here.</summary>
    void Blocks(in HuntSolid by);
}

/// <summary>A tree, a rock, a piece of a ruin: what the game calls it, and the box around it.</summary>
/// <param name="One">Which one it is; none: nobody said.</param>
internal readonly record struct HuntSolid(string Name, WorldPosition Min, WorldPosition Max, EntityId One = default);

/// <summary>The place at which it fails, when that is the land's fault.</summary>
/// <param name="By">Metres the ground is higher there than under the bait, or lower.</param>
internal readonly record struct HuntWhere(WorldPosition At, double By);

/// <summary>Why no trap can stand somewhere.</summary>
internal enum HuntNo : byte { None, NotReady, Uneven, Blocked, AtBase, Shroud }

/// <summary>Where everything of a trap stands. By the numbers of <see cref="HuntNumbers"/>, measured from the bait along the way she will look when she stands there.</summary>
/// <param name="Ground">The height of the ground where her feet will stand, from the bait.</param>
/// <param name="Posts">Their feet. Each has a core that holds the net's ropes, on its outer side; the one at the first post is that which arrows have to reach.</param>
internal sealed record HuntTrap(WorldPosition Bait, Vector3 Ahead, float Ground, IReadOnlyList<WorldPosition> Posts, WorldPosition Net)
{
    /// <summary>Metres over the ground from which nothing may be in her way, and how far to each side her wings reach while she lands.</summary>
    private const float Made = DragonNumbers.MadeAt, Over = 1.6f * Made;
    internal const float Wings = 11 * Made;

    internal static WorldPosition At(WorldPosition of, Vector3 off) => new(of.X + off.X, of.Y + off.Y, of.Z + off.Z);
    /// <summary>The ground there. Null: nobody can tell now.</summary>
    internal static WorldPosition? On(IHuntPlace place, WorldPosition of, Vector3 off) => At(of, off) is var there && place.Ground(there with { Y = there.Y + 8 }) is { } ground ? there with { Y = ground } : null;

    /// <summary>Metres: how much room her feet, the bait, the knot and a post need, and up to what height things don't matter there. A stone of 0.9 m once refused a whole meadow (in the game,
    /// 23 December): the code stands her on the ground, not on the stone, a bait and a post stand beside or in one, and an arrow goes over it.</summary>
    private const float FeetNeed = 2.5f * Made, FeetOver = 1.2f, BaitNeeds = 0.9f, KnotNeeds = 1, PostNeeds = 0.9f, Low = 1.4f;
    /// <summary>The way she comes down, so far to each side, and what may stand there; and the same under her wings.</summary>
    private const float BodyWide = 5 * Made, BodyOver = 2.5f * Made, WingsOver = 5 * Made;

    /// <summary>An arrow is shot from about so far, that high over the ground there; and the look ends a little under the core's middle, for an arrow needs some room over the land.</summary>
    private const float ShotFrom = 13, BowHigh = 1.3f, KnotLow = TrapParts.KnotHigh - TrapParts.KnotWide;
    /// <summary>It is asked from so many sides, and from so many of them is enough.</summary>
    internal const int Sides = 8, SidesEnough = 6;

    /// <summary>From how many sides an arrow would get to the core at that post. The trap may stand on a low bank, and the edge of that takes every arrow from below: nine arrows in the labs of 23 December.</summary>
    /// <param name="unknown">What a side counts of which nobody can tell now.</param>
    internal int Reached(IHuntPlace place, int post, bool unknown)
    {
        var (foot, other) = (Posts[post], Posts[1 - post]);
        var outwards = Vector3.Normalize(new Vector3((float)(foot.X - other.X), 0, (float)(foot.Z - other.Z)));
        // It hangs on its post, so high over that one's foot.
        var knot = At(foot, outwards * TrapParts.KnotBeyond + Vector3.UnitY * KnotLow);
        var free = 0;
        for (var i = 0; i < Sides; i++)
            if (On(place, knot, Vector3.Transform(outwards, HuntWay.Level(i * 360f / Sides)) * ShotFrom) is { } from ? place.Clear(At(from, Vector3.UnitY * BowHigh), knot) ?? unknown : unknown) free++;
        return free;
    }

    /// <summary>The same trap with its other post as the first; null: something stands beside that.</summary>
    internal HuntTrap? Mirrored(IReadOnlyList<HuntSolid> solids)
    {
        Vector3 side = new(Ahead.Z, 0, -Ahead.X);
        var knot = -side * (HuntNumbers.PostsApart / 2 + TrapParts.KnotBeyond) - Ahead * HuntNumbers.PostsBehind;
        foreach (var solid in solids)
        {
            var (x, z) = (Math.Max(Math.Max(solid.Min.X - (Bait.X + knot.X), Bait.X + knot.X - solid.Max.X), 0), Math.Max(Math.Max(solid.Min.Z - (Bait.Z + knot.Z), Bait.Z + knot.Z - solid.Max.Z), 0));
            if (solid.Max.Y - solid.Min.Y > Low && x * x + z * z < KnotNeeds * KnotNeeds) return null;
        }
        return this with { Posts = [Posts[1], Posts[0]] };
    }

    /// <summary>The first thing that would stop her, push her aside, or keep an arrow from the knot.</summary>
    internal static HuntSolid? InTheWay(IReadOnlyList<HuntSolid> solids, WorldPosition bait, Vector3 ahead)
    {
        foreach (var solid in AllInTheWay(solids, bait, ahead)) return solid;
        return null;
    }

    /// <summary>All of them. Boxes only: a tree's is that of its trunk.</summary>
    internal static IEnumerable<HuntSolid> AllInTheWay(IReadOnlyList<HuntSolid> solids, WorldPosition bait, Vector3 ahead)
    {
        Vector3 side = new(ahead.Z, 0, -ahead.X);
        foreach (var solid in solids)
        {
            Vector3 middle = new((float)((solid.Min.X + solid.Max.X) / 2 - bait.X), 0, (float)((solid.Min.Z + solid.Max.Z) / 2 - bait.Z));
            var (wide, deep) = ((float)(solid.Max.X - solid.Min.X) / 2, (float)(solid.Max.Z - solid.Min.Z) / 2);
            // The box as the trap sees it: along her way, and from the first post's side to the other.
            var (z, x) = (Vector3.Dot(middle, ahead), Vector3.Dot(middle, side));
            var (dz, dx) = (wide * MathF.Abs(ahead.X) + deep * MathF.Abs(ahead.Z), wide * MathF.Abs(side.X) + deep * MathF.Abs(side.Z));
            float Far(float ox, float oz) => new Vector2(MathF.Max(MathF.Abs(x - ox) - dx, 0), MathF.Max(MathF.Abs(z - oz) - dz, 0)).Length();
            bool Within(float half, float back, float front) => MathF.Abs(x) - dx < half && z + dz > back && z - dz < front;
            var (tall, top) = ((float)(solid.Max.Y - solid.Min.Y), (float)(solid.Max.Y - bait.Y));

            const float feet = -HuntNumbers.StandsBehind, posts = -HuntNumbers.PostsBehind, post = HuntNumbers.PostsApart / 2;
            var low = tall > FeetOver && Far(0, feet) < FeetNeed
                || tall > Low && (Far(0, 0) < BaitNeeds || Far(post, posts) < PostNeeds || Far(-post, posts) < PostNeeds || Far(post + TrapParts.KnotBeyond, posts) < KnotNeeds);
            var body = top > BodyOver && Within(BodyWide, posts - 2 * Made, 6 * Made);
            var wings = top > WingsOver && Within(Wings, posts + 5 * Made, 3 * Made);
            // Up again she goes straight on, a little less than a metre up with each metre.
            var up = Within(BodyWide, 6 * Made, 28) && top > Made + 0.8f * (MathF.Max(z - dz, 6 * Made) - feet);
            if (low || body || wings || up) yield return solid;
        }
    }

    /// <summary>Whether the ground is even enough for all of it there, nobody dies of the Shroud beside her, and nothing the land is made of is in her way.</summary>
    internal static HuntNo Stands(IHuntPlace place, WorldPosition bait, Vector3 looks, Vector3 ahead, out HuntTrap? trap) => Stands(place, bait, looks, ahead, out trap, out _);

    /// <param name="where">Where it fails: the worst place of the ground, or what a look into the air ended at.</param>
    internal static HuntNo Stands(IHuntPlace place, WorldPosition bait, Vector3 looks, Vector3 ahead, out HuntTrap? trap, out HuntWhere? where)
    {
        (trap, where) = (null, null);
        var feet = -ahead * HuntNumbers.StandsBehind;
        var side = looks * (HuntNumbers.PostsApart / 2);
        List<WorldPosition> stands = [];
        // Under the posts, under her, and round about where she turns.
        var round = Enumerable.Range(0, 8).Select(i => feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 45)) * HuntNumbers.Around);
        foreach (var off in (IEnumerable<Vector3>)[-ahead * HuntNumbers.PostsBehind - side, -ahead * HuntNumbers.PostsBehind + side, feet, .. round])
        {
            if (On(place, bait, off) is not { } here) return HuntNo.NotReady;
            var by = here.Y - bait.Y;
            if (Math.Abs(by) > HuntNumbers.Uneven && Math.Abs(by) > Math.Abs(where?.By ?? 0)) where = new(here, by);
            stands.Add(here);
        }
        if (where is not null) return HuntNo.Uneven;

        // Where she lies dazed somebody climbs onto her, and whoever hunts her stands round about: at the bait, under her, and on four sides of her. The game answers only so many such questions in a step.
        foreach (var here in (IEnumerable<WorldPosition>)[bait, stands[2], stands[3], stands[5], stands[7], stands[9]])
        {
            if (place.Deadly(here) is not { } deadly) return HuntNo.NotReady;
            if (!deadly) continue;
            where = new(here, here.Y - bait.Y);
            return HuntNo.Shroud;
        }

        // The way she falls: over the net onto the bait, with her wings; and up again, straight on.
        var (gate, stand) = (-ahead * (HuntNumbers.PostsBehind - HuntNumbers.GateAhead) + Vector3.UnitY * HuntNumbers.GateHigh, feet + Vector3.UnitY * (DragonNumbers.Turns.Y + Over));
        foreach (var beside in new[] { -Wings, 0, Wings })
        {
            var off = looks * beside;
            foreach (var (a, b) in new[] { (gate - ahead * 45 + Vector3.UnitY * 28 + off, gate + off), (gate + off, stand + off), (stand + off, stand + ahead * HuntNumbers.RisesOn + Vector3.UnitY * HuntNumbers.RisesHigh + off) })
            {
                if (place.Clear(At(bait, a), At(bait, b)) is not { } clear) return HuntNo.NotReady;
                if (clear) continue;
                where = place.Struck(At(bait, a), At(bait, b)) is { } struck ? new(struck, struck.Y - bait.Y) : null;
                return HuntNo.Blocked;
            }
        }
        var (near, far) = (stands[0], stands[1]);
        // Between their tops.
        WorldPosition net = new((near.X + far.X) / 2, Math.Max(near.Y, far.Y) + HuntNumbers.PostsHigh, (near.Z + far.Z) / 2);
        trap = new(bait, ahead, (float)(stands[2].Y - bait.Y), [near, far], net);
        return HuntNo.None;
    }
}
