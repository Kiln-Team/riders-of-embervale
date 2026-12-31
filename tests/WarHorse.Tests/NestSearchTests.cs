// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class NestSearchTests
{
    private sealed class Ridge(Func<Flat, double> height) : ISpotHost
    {
        internal int Rays;
        internal bool Loading;
        internal bool Built;
        internal WallSense? Wall;
        internal Func<WorldPosition, Probe>? Fog;
        public Probe Shroud(WorldPosition ground) => Fog?.Invoke(ground) ?? Probe.No;
        internal bool Unknown;
        public Probe Free(WorldPosition from, WorldPosition to)
        {
            Rays++;
            if (Unknown || Rays % 7 == 0) return Probe.Later;
            var far = from.DistanceTo(to);
            for (var on = 0.0; on <= far; on += 0.25)
                if (from.Y + (to.Y - from.Y) * on / far is var y && height(new(from.X + (to.X - from.X) * on / far, from.Z + (to.Z - from.Z) * on / far)) > y) return Probe.No;
            return Probe.Yes;
        }
        public WallSense? NestWall() => Wall;
        internal Biome Land = Biome.ColdHeights;
        public bool Water(WorldPosition at) => false;
        public double? Depth(WorldPosition at) => 0;
        public double Likes(Flat at, WildLife life) => life.Likes(Land);
        public bool Taken(Flat at, WildLife life) => Built;
        public (Probe, WorldPosition, bool) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null)
        {
            Rays++;
            if (Loading || Rays % 7 == 0) return (Probe.Later, default, false);
            var y = height(at);
            return y > from ? (Probe.No, new(at.X, from, at.Z), false)
                : y < from - down ? (Probe.No, default, false)
                : (Probe.Yes, new(at.X, y, at.Z), true);
        }
    }

    private static NestLedge? Find(Ridge ridge, WorldPosition? home = null)
    {
        var search = new NestSearch(home ?? new(0, 1600, 0), Mounts.Find("gryphon")!.Wild!, home is not null);
        for (var i = 0; i < 20000; i++)
        {
            var left = 3;
            var before = ridge.Rays;
            var answer = search.Step(ridge, ref left);
            Assert.Equal(3 - left, ridge.Rays - before);
            Assert.InRange(left, 0, 3);
            if (answer != Probe.Later) return search.Found;
        }
        throw new TimeoutException();
    }

    [Fact]
    public void FindsTheRimAndOnReturnNeedsOnlyTheSavedHome()
    {
        using var both = TwoMounts.Load();
        var ridge = new Ridge(at => at.X > -15 ? 1600 : 1470);
        var ledge = Find(ridge)!.Value;
        Assert.InRange(ledge.Lip.X, -15.25, -14.75);
        Assert.InRange(ledge.Home.X, -12, -8);
        Assert.Equal(ledge, Find(ridge, ledge.Home));
        Assert.Null(Find(new(at => 1600), ledge.Home));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(139, false)]
    public void OnlyWhereAllFourFeetWillHold(ushort cell, bool fits)
    {
        using var both = TwoMounts.Load();
        var ridge = new Ridge(at => at.X >= 0 ? 1600 : 1400);
        VoxelRayResult Ray(WorldPosition a, WorldPosition b)
        {
            var way = WallSense.Delta(b, a);
            var count = (int)Math.Ceiling(way.Length() * 100);
            for (var i = 0; i <= count; i++)
            {
                var here = WallSense.Add(a, way * ((float)i / count));
                if (here.X >= 0 && here.Y < 1600) return new(true, null, new(here, here.DistanceTo(a), 999, cell));
            }
            return new(true, null, null);
        }
        ridge.Wall = new(Ray);
        var search = new NestSearch(new(15, 1600, 0), Mounts.Find("gryphon")!.Wild!);
        for (var i = 0; i < 20000; i++)
        {
            var left = 6;
            var state = search.Step(ridge, ref left);
            Assert.InRange(left, 0, 6);
            if (state == Probe.Later) continue;
            Assert.Equal(fits, state == Probe.Yes);
            return;
        }
        throw new TimeoutException();
    }

    /// <summary>In the lab somebody died of the shroud on the second bank, above a valley full of it. The nest itself lay well over it.</summary>
    [Theory]
    [InlineData(1624, 100, 8)]
    [InlineData(1606, 80, 8)]
    [InlineData(1604, 45, 12)]
    public void TheRideNeverLeadsThroughTheShroud(double top, double ahead, double wide)
    {
        using var both = TwoMounts.Load();
        // A ridge with an edge to the west and one to the east. The better one looks out over the shroud.
        var ridge = new Ridge(at => Math.Abs(at.X) < 13 ? 1600 : 1470);
        var west = Find(ridge)!.Value;
        Assert.Equal(-90, west.Out);
        ridge.Fog = at => at.Y < top && at.X < -13 - ahead + wide && at.X > -13 - ahead - wide ? Probe.Yes : Probe.No;
        var ledge = Find(ridge)!.Value;
        Assert.True(Math.Abs(Handling.Off(ledge.Out, -90)) > 45, $"{ledge.Out}");
        // A nest that the book already has there is given up too.
        Assert.Null(Find(ridge, west.Home));
    }

    /// <summary>What the game still loads is asked again. Where it never answers that alone strikes off no nest.</summary>
    [Fact]
    public void ShroudThatIsStillLoadingIsAskedAgain()
    {
        using var both = TwoMounts.Load();
        var asked = 0;
        var ridge = new Ridge(at => at.X > -13 ? 1600 : 1470) { Fog = _ => ++asked < 9 ? Probe.Later : Probe.Yes };
        Assert.Null(Find(ridge));
        ridge.Fog = _ => Probe.Later;
        Assert.NotNull(Find(ridge));
    }

    /// <summary>On the bench with the game's own land two nests of 54 had a ridge right across the way home, between two looks at the ground. The Gryphon turned back before it for ever.</summary>
    [Theory]
    [InlineData(1599.5, 68, 1.5, -50, 50)]       // right across the way in
    [InlineData(1601.5, 45, 1.5, -50, 50)]
    [InlineData(1604, 88, 2.5, 19, 30)]         // where it turns for home
    [InlineData(1601, 20, 2, 1, 4)]             // a needle that only a wing would meet
    public void NothingStandsInTheWayHome(double top, double ahead, double thick, double left, double right)
    {
        using var both = TwoMounts.Load();
        double Plain(Flat at) => Math.Abs(at.X) < 13 ? 1600 : 1470;
        var west = Find(new(Plain))!.Value;
        Assert.Equal(-90, west.Out);
        // Facing west, north is on the right.
        double Shut(Flat at) => Math.Abs(west.Lip.X - at.X - ahead) < thick && at.Z > west.Lip.Z + left && at.Z < west.Lip.Z + right ? top : Plain(at);
        var ledge = Find(new(Shut));
        Assert.True(ledge is null || Math.Abs(Handling.Off(ledge.Value.Out, -90)) > 20 || Math.Abs(ledge.Value.Lip.Z - west.Lip.Z) > 4, $"{ledge}");
        // One that the book already has there never flies out that way again.
        Assert.NotEqual(-90, Find(new(Shut), west.Home)?.Out);
    }

    /// <summary>What the game still loads there is asked again, and it is no nest before that is known.</summary>
    [Fact]
    public void AWayHomeThatIsStillLoadingIsAskedAgain()
    {
        using var both = TwoMounts.Load();
        var ridge = new Ridge(at => at.X > -13 ? 1600 : 1470) { Unknown = true };
        var search = new NestSearch(new(0, 1600, 0), Mounts.Find("gryphon")!.Wild!);
        var left = 0;
        for (var i = 0; i < 20000 && !search.InVain; i++)
        {
            left = 3;
            Assert.Equal(Probe.Later, search.Step(ridge, ref left));
        }
        Assert.True(search.InVain);
        ridge.Unknown = false;
        while (search.Step(ridge, ref left) == Probe.Later) left = 3;
        Assert.NotNull(search.Found);
    }

    /// <summary>The west wind is no more than what decides between two that are as good.</summary>
    [Fact]
    public void AnEdgeIsAnEdgeWhicheverWayItFaces()
    {
        using var both = TwoMounts.Load();
        for (var turned = 0; turned < 360; turned += 15)
        {
            var (sin, cos) = Math.SinCos(turned * Math.PI / 180);
            var ridge = new Ridge(at => at.X * sin + at.Z * cos < 13 ? 1600 : 1470);
            var ledge = Find(ridge)!.Value;
            Assert.InRange(Math.Abs(Handling.Off(ledge.Out, turned)), 0, 15.1);
            Assert.InRange(ledge.Lip.X * sin + ledge.Lip.Z * cos, 12, 14);
            Assert.Equal(ledge.Home, Find(ridge, ledge.Home)!.Value.Home);
        }
        Assert.Equal(-90, Find(new(at => Math.Abs(at.X) < 13 ? 1600 : 1470))!.Value.Out);
    }

    /// <summary>The best one can lie in the shroud, or right where the player stands.</summary>
    [Fact]
    public void AfterOneThatWontDoItFindsTheNext()
    {
        using var both = TwoMounts.Load();
        CellCliff cliff = new(-90);
        var ridge = new Ridge(at => 1600 + cliff.High(at.X + 15, at.Z)) { Wall = new((a, b) =>
        {
            WorldPosition Down(WorldPosition at) => new(at.X + 15, at.Y - 1600, at.Z);
            var hit = cliff.Cast(Down(a), Down(b)).Hit;
            return new(true, null, hit is { } h ? h with { Position = new(h.Position.X - 15, h.Position.Y + 1600, h.Position.Z) } : null);
        }) };
        var search = new NestSearch(new(0, 1600, 0), Mounts.Find("gryphon")!.Wild!, visit: true);
        List<WorldPosition> homes = [];
        for (var i = 0; i < 40000 && homes.Count < 5; i++)
        {
            var left = 12;
            var answer = search.Step(ridge, ref left);
            Assert.NotEqual(Probe.No, answer);
            if (answer == Probe.Later) continue;
            var ledge = search.Found!.Value;
            Assert.InRange(ledge.Lip.X, -16, -14);
            Assert.DoesNotContain(homes, home => home.DistanceTo(ledge.Home) < 0.5);
            homes.Add(ledge.Home);
            search.Another();
        }
        Assert.Equal(5, homes.Count);
    }

    /// <summary>On a real mountain the high point has no edge of its own: one good piece of it lies somewhere below, behind a slope and round a corner.</summary>
    [Fact]
    public void ItGoesToTheOnlyGoodPieceOfAnEdgeAroundAHighPoint()
    {
        using var both = TwoMounts.Load();
        // A round hill, too steep to lie on. A terrace in it, 9 m each way, that ends in a wall.
        var ridge = new Ridge(at => Math.Abs(at.X - 14) < 4.5 && at.Z is > 8 and < 17 ? 1590 : at.Z >= 17 ? 1560 - at.Z : 1600 - 0.7 * at.To(default));
        var ledge = Find(ridge)!.Value;
        Assert.Equal(0, ledge.Out);
        Assert.Equal(1590, ledge.Home.Y);
        Assert.InRange(ledge.Lip.Z, 16.5, 17.5);
    }

    [Fact]
    public void AMeadowANeedleASlopeOrABaseIsNoHome()
    {
        using var both = TwoMounts.Load();
        Assert.Null(Find(new(at => 1600)));
        Assert.Null(Find(new(at => Math.Abs(at.Z) < 1 && at.X > -11 ? 1600 : 1300)));
        Assert.Null(Find(new(at => 1600 + at.X)));
        Assert.Null(Find(new(at => at.X > -15 ? 1600 : at.X < -72 ? 1680 : 1400)));
        Assert.Null(Find(new(at => at.X > -15 ? 1600 : 1300) { Built = true }));
        Assert.Null(Find(new(at => at.X > -15 ? 1600 : 1300) { Land = Biome.Steppes }));
    }

    [Fact]
    public void TheWorldSearchWaitsForTerrainAndLeavesTheOldMapAlone()
    {
        using var both = TwoMounts.Load();
        var life = Mounts.Find("gryphon")!.Wild!;
        var square = new HerdSquare(15, 16, life.Map);
        var other = square with { Map = "pegasus" };
        var book = new HerdBook(new() { World = 7 });
        var before = HerdPlan.Of(book.World, other);
        book.Found(other, new(12, 13, 14), 1, 1);
        var plan = HerdPlan.Of(book.World, square);
        Assert.NotEqual(before.Seed, plan.Seed);
        Assert.Equal("gryphon:15,16", HerdBook.Key(square));
        var edge = plan.Spots().Max(at => at.X) - 14;
        var ridge = new Ridge(at => at.X > edge ? 1600 : 1400) { Loading = true };
        var search = new SpotSearch(plan, 1);
        for (var i = 0; i < 10; i++) search.Step(ridge, 5);
        Assert.False(search.Over);
        ridge.Loading = false;
        for (var i = 0; i < 3000 && !search.Over; i++)
        {
            var beforeRays = ridge.Rays;
            Assert.InRange(search.Step(ridge, 5), 0, 5);
            Assert.InRange(ridge.Rays - beforeRays, 0, 5);
        }
        Assert.InRange(search.Found!.Value.X, edge + 3, edge + 7);
        book.Found(square, search.Found.Value, search.Likes, search.At + 1);
        book.Lose(plan, plan.Horse(0, 0, ["gryphon-gold"]));
        Assert.Equal(new WorldPosition(12, 13, 14), book.Home(before, 1));
        Assert.Equal(before, HerdPlan.Of(book.World, other));
    }
}
