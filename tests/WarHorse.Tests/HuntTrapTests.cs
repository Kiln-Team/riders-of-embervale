// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class HuntTrapTests
{
    private sealed class Meadow : IHuntPlace
    {
        internal Func<double, double, double?> High { get; init; } = (_, _) => 100;
        internal Func<WorldPosition, WorldPosition, bool?> Sees { get; init; } = (_, _) => true;
        internal bool Base { get; init; }
        public double? Ground(WorldPosition place) => High(place.X, place.Z);
        public bool? Clear(WorldPosition from, WorldPosition to) => Sees(from, to);
        internal Func<WorldPosition, bool?> Kills { get; init; } = _ => false;
        public bool? Deadly(WorldPosition feet) => Kills(feet);
        public bool NearBase(WorldPosition place) => Base;
        internal List<HuntSolid> Stand { get; init; } = [];
        internal List<string> Blamed { get; } = [];
        /// <summary>It is looked at in so many bites.</summary>
        internal int Bites { get; init; } = 1;
        internal int Bitten { get; private set; }
        public IHuntLook Around(WorldPosition min, WorldPosition max) => new Look(this,
            [.. Stand.Where(s => s.Max.X >= min.X && s.Min.X <= max.X && s.Max.Z >= min.Z && s.Min.Z <= max.Z && s.Max.Y >= min.Y && s.Min.Y <= max.Y)]);

        private sealed class Look(Meadow all, List<HuntSolid> near) : IHuntLook
        {
            public IReadOnlyList<HuntSolid>? Next() => ++all.Bitten < all.Bites ? null : near;
        }

        public void Blocks(in HuntSolid by) => Blamed.Add(by.Name);
    }

    private const float Made = DragonNumbers.MadeAt;
    private static readonly WorldPosition Here = new(2000, 100, -500);

    private static HuntNo Try(IHuntPlace place, WorldPosition from, Vector3 looks, out HuntTrap? trap, Action? each = null)
    {
        HuntSearch search = new(place, from, looks);
        for (var i = 0; i < 1000; i++)
        {
            var no = search.Step();
            each?.Invoke();
            if (no is not { } ends) continue;
            trap = search.Trap;
            Assert.Equal(ends == HuntNo.None, trap is not null);
            return ends;
        }
        throw new InvalidOperationException("it never ends");
    }

    /// <summary>A tree stops somebody; a fern can only be picked, and a trap may stand in ferns. Whatever doesn't say what it is for counts.</summary>
    [Theory]
    [InlineData("\"Solid,Walkable,Combat\"", true)]
    [InlineData("\"Combat, Solid\"", true)]
    [InlineData("\"Interaction,Sight\"", false)]
    [InlineData("[\"Interaction\"]", false)]
    [InlineData("[\"Interaction\", \"Solid\"]", true)]
    [InlineData("\"\"", true)]
    [InlineData("5", true)]
    [InlineData("null", true)]
    public void OnlyWhatStopsSomebodyIsInTheWay(string isA, bool counts)
    {
        System.Text.Json.Nodes.JsonNode Data(string more) => System.Text.Json.Nodes.JsonNode.Parse(
            """{"value":{"colliders":[{"dataArray":[{"$type":"SphereColliderData","enabled":true,"offset":{"x":0,"y":1,"z":0},"orientation":{"x":0,"y":0,"z":0,"w":1},"shape":0.5""" + more + "}]}]}}")!;
        Assert.Equal(counts, SolidShapes.Of(Data(",\"flags\":{\"isA\":" + isA + "}")).Any);
        Assert.True(SolidShapes.Of(Data("")).Any);
        Assert.False(SolidShapes.Of(null).Any);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(77)]
    [InlineData(-140)]
    public void SheComesFromTheLeftAndTheFirstPostIsTheNearerOne(float yaw)
    {
        var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, looks + Vector3.UnitY * 0.4f, out var trap));
        Vector3 Seen(WorldPosition at) => Vector3.Transform(new((float)(at.X - Here.X), (float)(at.Y - Here.Y), (float)(at.Z - Here.Z)), Quaternion.Conjugate(HuntWay.Level(yaw)));
        void Near(Vector3 is_, float right, float up, float ahead) => Assert.True((is_ - new Vector3(right, up, ahead)).Length() < 0.01f, $"{is_}");
        Near(Seen(trap!.Bait), 0, 0, 9);
        Near(Vector3.Transform(trap.Ahead, Quaternion.Conjugate(HuntWay.Level(yaw))), 1, 0, 0);
        Near(Seen(trap.Posts[0]), -HuntNumbers.PostsBehind, 0, 9 - HuntNumbers.PostsApart / 2);
        Near(Seen(trap.Posts[1]), -HuntNumbers.PostsBehind, 0, 9 + HuntNumbers.PostsApart / 2);
        Near(Seen(trap.Net), -HuntNumbers.PostsBehind, HuntNumbers.PostsHigh, 9);
        Assert.Equal(0, trap.Ground);
    }

    [Fact]
    public void AMeadowMayHaveASlopeButNoCliff()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow { High = (x, _) => 100 + (x - 2000) * 0.08 }, Here, Vector3.UnitX, out var trap));
        Assert.InRange(trap!.Ground, -1, 1);
        Assert.Equal(HuntNo.Uneven, Try(new Meadow { High = (_, z) => 100 + z * 0.5 }, Here, Vector3.UnitX, out trap));
        Assert.Null(trap);
        // One edge under the posts is no reason either: some metres on all of it lies on the same side.
        Assert.Equal(HuntNo.None, Try(new Meadow { High = (_, z) => z > -488 ? 100 : 90 }, Here, Vector3.UnitX, out trap));
        Assert.All(trap!.Posts, post => Assert.True(post.Y == 90 && post.Z < -488, $"{post}"));
        Assert.Equal(HuntNo.NotReady, Try(new Meadow { High = (x, _) => x > 2005 ? null : 100 }, Here, Vector3.UnitX, out _));
    }

    /// <summary>Whoever climbs onto her or fights her there must live: where the Shroud kills no trap stands, and one that was meant at its edge moves out of it.</summary>
    [Fact]
    public void NobodyIsLuredIntoDeadlyShroud()
    {
        Assert.Equal(HuntNo.Shroud, Try(new Meadow { Kills = _ => true }, Here, Vector3.UnitZ, out _));
        Assert.Equal(HuntNo.NotReady, Try(new Meadow { Kills = _ => null }, Here, Vector3.UnitZ, out _));
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var meant));
        var edge = meant!.Bait.Z + 10;
        Assert.Equal(HuntNo.None, Try(new Meadow { Kills = at => at.Z > edge }, Here, Vector3.UnitX, out var moved));
        var feet = HuntTrap.At(moved!.Bait, -moved.Ahead * HuntNumbers.StandsBehind);
        Assert.True(moved.Bait.Z <= edge && feet.Z + HuntNumbers.Around * 0.7 <= edge, $"{moved.Bait}, the edge is at {edge}");
    }

    /// <summary>Loose she goes about the clearing, and people go after her: never into Shroud that kills.</summary>
    [Fact]
    public void LooseSheStaysOutOfDeadlyShroud()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var trap));
        var asked = 0;
        HuntFloor floor = new(new Meadow { Kills = at => ++asked > 0 && at.Z > trap!.Bait.Z + 20 }, trap!);
        var steps = 0;
        for (var before = 0; !floor.Known; steps++)
        {
            floor.Look();
            Assert.True(asked - before <= 2, $"{asked - before} questions in one step");
            before = asked;
            Assert.True(steps < 200);
        }
        Assert.InRange(asked, 20, 60);
        Assert.All((float[])[0, 5, 10], z => Assert.True(floor.Bears(new(10, 0, z)), $"{z}"));
        Assert.All((float[])[21, 24, 27, 30], z => Assert.False(floor.Bears(new(0, 0, z)), $"{z}"));
    }

    [Fact]
    public void NothingMayStandInHerWayAndNoBaseIsNear()
    {
        Assert.Equal(HuntNo.AtBase, Try(new Meadow { Base = true }, Here, Vector3.UnitZ, out _));
        // A wall beside the bait, where a wing comes down: the trap turns or goes away from it. Walls everywhere: there is no place.
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitZ, out var meant));
        Assert.Equal(HuntNo.None, Try(new Meadow { Sees = (from, to) => Math.Abs(to.Z - (-500 + 9 + HuntTrap.Wings)) > 0.5 }, Here, Vector3.UnitZ, out var beside));
        Assert.NotEqual((meant!.Bait, meant.Ahead), (beside!.Bait, beside.Ahead));
        Assert.Equal(HuntNo.Blocked, Try(new Meadow { Sees = (_, _) => false }, Here, Vector3.UnitZ, out _));
        Assert.Equal(HuntNo.NotReady, Try(new Meadow { Sees = (_, _) => null }, Here, Vector3.UnitZ, out _));
    }

    /// <summary>Something so wide, so deep and so high at a place of the trap: to the side where the first post stands, and ahead, from the bait.</summary>
    private static HuntSolid At(string name, HuntTrap trap, float aside, float ahead, float wide, float high)
    {
        Vector3 side = new(trap.Ahead.Z, 0, -trap.Ahead.X);
        var off = side * aside + trap.Ahead * ahead;
        return new(name, new(trap.Bait.X + off.X - wide / 2, trap.Bait.Y - 0.3, trap.Bait.Z + off.Z - wide / 2), new(trap.Bait.X + off.X + wide / 2, trap.Bait.Y + high, trap.Bait.Z + off.Z + wide / 2));
    }

    /// <summary>What stood round the trap in the lab: she landed on a tree, and every arrow ended in a rock or a trunk before the knot. A look over the land shows none of them.</summary>
    [Theory]
    // The places at the size she is modelled in, the things as large as they are. Where she stands: a trunk, and a rock that reaches to her knee; one that she steps over, or one beside her, doesn't matter.
    [InlineData(1.3f, -5.6f, 0.9f, 9.9f, true)]
    [InlineData(2.4f, -7.5f, 1.2f, 1.5f, true)]
    [InlineData(1, -7, 1, 0.4f, false)]
    // The stone of 0.9 m, which refused a whole meadow on 23 December.
    [InlineData(1, -7, 1, 0.6f, false)]
    [InlineData(0.5f, 0.5f, 1, 0.6f, false)]
    [InlineData(8.5f, -20, 1, 0.6f, false)]
    [InlineData(5.4f, -8, 1.5f, 1.2f, false)]
    // The bait, the posts, the knot beyond the first.
    [InlineData(0.5f, 0.5f, 1, 1.5f, true)]
    [InlineData(-8.5f, -20, 1, 1.5f, true)]
    [InlineData(11.5f, -19, 1, 1.5f, true)]
    [InlineData(-11.5f, -19, 1, 1.5f, false)]
    // A tree on her way down, under a wing, beyond it; behind the net she is still higher than any.
    [InlineData(-3, -14, 1, 12, true)]
    [InlineData(-9, -5, 1, 12, true)]
    [InlineData(9, -5, 2, 3, false)]
    [InlineData(-14, -5, 1, 12, false)]
    [InlineData(0, -26, 1, 17, false)]
    // And up again straight on: a tall one near is in the way, further off she is above it.
    [InlineData(2, 18.7f, 1, 18, true)]
    [InlineData(2, 18.7f, 1, 14, false)]
    [InlineData(9, 18.7f, 1, 18, false)]
    public void NoTreeAndNoRockMayBeInHerWayOrInAnArrows(float aside, float ahead, float wide, float high, bool matters)
    {
        foreach (var yaw in new[] { 0, 90, 180, -90 })
        {
            var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
            Assert.Equal(HuntNo.None, Try(new Meadow(), Here, looks, out var free));
            Assert.Equal(matters, HuntTrap.InTheWay([At("it", free!, aside * Made, ahead * Made, wide, high)], free!.Bait, free.Ahead) is not null);
        }
        // The first post is where the first place says it is.
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var trap));
        Assert.InRange((At("", trap!, HuntNumbers.PostsApart / 2, -HuntNumbers.PostsBehind, 0, 0).Min is var at ? DragonPrey.Flat(new((float)(at.X - trap!.Posts[0].X), 0, (float)(at.Z - trap.Posts[0].Z))) : 9), 0, 0.01);
    }

    /// <summary>One tree is no reason: the trap goes some metres aside. In a wood there is no place for it, and the log says which tree was the first.</summary>
    [Fact]
    public void ATrapGoesRoundATreeButNotIntoAWood()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var meant));
        var one = new Meadow { Stand = { At("a tree", meant!, 0.5f, -HuntNumbers.StandsBehind, 0.8f, 11) } };
        Assert.Equal(HuntNo.None, Try(one, Here, Vector3.UnitX, out var trap));
        // It stays where it was meant or goes a few metres aside, turned or not.
        Assert.InRange(DragonPrey.Flat(new((float)(trap!.Bait.X - meant!.Bait.X), 0, (float)(trap.Bait.Z - meant.Bait.Z))), 0, 13.1);
        Assert.True(Vector3.Dot(trap.Ahead, meant.Ahead) > 0.7f, $"{trap.Ahead}");
        Assert.Null(HuntTrap.InTheWay(one.Stand, trap.Bait, trap.Ahead));
        Assert.Empty(one.Blamed);
        // Not back onto whoever lays it.
        Assert.True(trap.Bait.X - Here.X > 5, $"{trap.Bait.X - Here.X} m ahead");

        var wood = new Meadow();
        for (var x = -40; x <= 40; x += 6) for (var z = -40; z <= 40; z += 6) wood.Stand.Add(At($"tree {x} {z}", meant, x, z, 0.8f, 12));
        Assert.Equal(HuntNo.Blocked, Try(wood, Here, Vector3.UnitX, out trap));
        Assert.Null(trap);
        Assert.StartsWith("tree", Assert.Single(wood.Blamed));
    }

    /// <summary>A lane between trees that runs askew to the way one looks: the trap turns into it, and she still comes down well away from whoever lays it, with the first post the nearer one.</summary>
    [Theory]
    [InlineData(25)]
    [InlineData(-25)]
    [InlineData(45)]
    [InlineData(-45)]
    public void ATrapTurnsIntoALane(float turn)
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var meant));
        var lane = meant! with { Ahead = Vector3.Transform(meant.Ahead, HuntWay.Level(turn)) };
        var wood = new Meadow();
        for (var x = -66; x <= 66; x += 3) for (var z = -66; z <= 66; z += 3) if (Math.Abs(x) > 14 * Made) wood.Stand.Add(At("a tree", lane, x, z, 0.8f, 20));
        Assert.Equal(HuntNo.None, Try(wood, Here, Vector3.UnitX, out var trap));
        Assert.True(Vector3.Dot(trap!.Ahead, lane.Ahead) > 0.9f, $"{trap.Ahead} in a lane along {lane.Ahead}");
        double Far(Vector3 off, WorldPosition of) => Math.Sqrt(Math.Pow(of.X + off.X - Here.X, 2) + Math.Pow(of.Z + off.Z - Here.Z, 2));
        Assert.True(Far(-trap.Ahead * HuntNumbers.StandsBehind, trap.Bait) >= 8.5, $"{Far(-trap.Ahead * HuntNumbers.StandsBehind, trap.Bait)} m from her feet");
        Assert.True(Far(default, trap.Posts[0]) < Far(default, trap.Posts[1]));
    }

    /// <summary>In the labs of 23 December every arrow from 10 m on ended in the edge of a low bank the knot stood on. Now the core hangs at its post, and only a wide bank hides it. At the other post it is free, if nothing stands there.</summary>
    [Fact]
    public void TheKnotGoesWhereArrowsReachIt()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var even));
        HuntTrap On(double nearerBank, double otherBank, bool stone = false)
        {
            WorldPosition Knot(int post) => HuntTrap.At(even!.Posts[post], Vector3.UnitX * (post == 0 ? -TrapParts.KnotBeyond : TrapParts.KnotBeyond));
            double High(double x, double z) => 100 + (Math.Max(Math.Abs(x - Knot(0).X), Math.Abs(z - Knot(0).Z)) < 9 ? nearerBank : Math.Max(Math.Abs(x - Knot(1).X), Math.Abs(z - Knot(1).Z)) < 9 ? otherBank : 0);
            var land = new Meadow
            {
                High = (x, z) => High(x, z),
                Sees = (a, b) => Enumerable.Range(0, 101).All(i => double.Lerp(a.Y, b.Y, i / 100.0) >= High(double.Lerp(a.X, b.X, i / 100.0), double.Lerp(a.Z, b.Z, i / 100.0))),
                Stand = { At("a stone", even!, stone ? -(HuntNumbers.PostsApart / 2 + TrapParts.KnotBeyond) : 60, -HuntNumbers.PostsBehind, 1, 1.2f) },
            };
            Assert.Equal(HuntNo.None, Try(land, Here, Vector3.UnitX, out var trap));
            Assert.Equal((even!.Bait, even.Ahead, even.Net.X, even.Net.Z), (trap!.Bait, trap.Ahead, trap.Net.X, trap.Net.Z));
            return trap;
        }
        bool Nearer(HuntTrap trap) => trap.Posts[0].X < trap.Posts[1].X;

        Assert.True(Nearer(On(0, 0)));
        Assert.False(Nearer(On(2.4, 0)));
        // No better there: then it stays with whoever lays the trap.
        Assert.True(Nearer(On(2.4, 2.4)));
        Assert.True(Nearer(On(2.4, 0, stone: true)));
        Assert.True(Nearer(On(0, 2.4)));
    }

    /// <summary>However much there is to look at: in each step it is one bite of what stands around, or one place looked at closely, and it ends at the first place that fits. A server that does it all at once
    /// stands still for everybody.</summary>
    [Fact]
    public void ALookForAPlaceIsSpreadOverSteps()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var meant));
        int looks = 0, bitten = 0, steps = 0;
        Meadow Land(Func<double, double> high) => new()
        {
            Bites = 12, Stand = { At("a tree", meant!, 0, 0, 0.8f, 11) },
            High = (x, _) => { looks++; return high(x); }, Sees = (_, _) => { looks++; return true; },
        };
        void Each(Meadow land)
        {
            Assert.InRange(land.Bitten - bitten, 0, 1);
            Assert.True(looks <= 24 && (land.Bitten == bitten || looks == 0), $"step {steps}: {looks} looks over the land, {land.Bitten - bitten} bites");
            (looks, bitten, steps) = (0, land.Bitten, steps + 1);
        }

        // One tree, and it goes round it: that is soon found.
        var even = Land(_ => 100);
        Assert.Equal(HuntNo.None, Try(even, Here, Vector3.UnitX, out _, () => Each(even)));
        Assert.InRange(steps, 14, 30);
        // Where the land is never even it looks at a few places, and gives up.
        (looks, bitten, steps) = (0, 0, 0);
        var steep = Land(x => 100 + (x - 2000));
        Assert.Equal(HuntNo.Blocked, Try(steep, Here, Vector3.UnitX, out _, () => Each(steep)));
        Assert.InRange(steps, 15, 50);
    }

    /// <summary>The players are told how wide a clearing has to be: in one of that width there is a place wherever around its middle one stands and looks.</summary>
    [Fact]
    public void InAClearingAsWideAsTheTextSaysThereIsAlwaysAPlace()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var middle));
        int Found(double wide, float tall)
        {
            var wood = new Meadow();
            for (var x = -80; x <= 80; x += 4) for (var z = -80; z <= 80; z += 4) if (Math.Sqrt(x * x + z * z) > wide / 2) wood.Stand.Add(At("a tree", middle!, x, z, 0.8f, tall));
            var found = 0;
            for (var i = 0; i < 24; i++)
            {
                // Up to four metres from the middle, looking anywhere.
                var off = Vector3.Transform(Vector3.UnitZ * (i % 5), HuntWay.Level(i * 77));
                var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 15));
                if (Try(wood, HuntTrap.At(middle!.Bait, off), looks, out _) == HuntNo.None) found++;
            }
            return found;
        }

        string All(float tall) => $"trees {tall} m tall, places out of 24 in a clearing: " + string.Join(", ", Enumerable.Range(0, 12).Select(i => 28 + i * 4).Select(wide => $"{wide} m: {Found(wide, tall)}"));
        Assert.True(Found(HuntNumbers.Clearing, 25) == 24 && Found(HuntNumbers.Clearing - 12, 25) < 24, $"{All(12)}; {All(25)}; {All(40)}");
    }

    [Fact]
    public void AColdFirstLookDoesNotTakeAwayTheClearing()
    {
        Assert.Equal(HuntNo.None, Try(new Meadow(), Here, Vector3.UnitX, out var trap));
        HashSet<(double, double)> asked = [];
        HuntFloor floor = new(new Meadow { High = (x, z) => asked.Add((x, z)) ? null : 101 }, trap!);
        for (var step = 0; step < 200 && !floor.Known; step++) floor.Look();
        Assert.True(floor.Known);
        Assert.Equal(1f, floor.Height(floor.Middle));
        Assert.NotNull(floor.Near(floor.Middle, HuntFloor.Around));
    }
}
