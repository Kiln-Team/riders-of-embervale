// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The ground under a dragon, and the line from its mouth to who it means: further than Kiln looks at once (<see cref="Queries.MaxRayLength"/>). The first lab with a
/// dragon found it: every question of 400 m was an error, and none came.</summary>
public sealed class LongLooksTests : IDisposable
{
    public sealed class LooksMod : Mod;

    private readonly KilnHarness _kiln = new();
    private readonly ModHandle _mod;
    private readonly LiveWorld _world;
    private readonly LiveDragons _sky;

    public LongLooksTests()
    {
        _mod = _kiln.Load<LooksMod>(new ModManifest(HorseKinds.ModId));
        _kiln.Boot();
        _world = new LiveWorld(null!, _mod.Context.Log);          // the ground needs nothing of the mod's
        _sky = new LiveDragons(_world, _mod.Context.Log);
    }

    public void Dispose() => _kiln.Dispose();

    /// <param name="touches">Whether a look that ends on the ground sees it.</param>
    private void FloorAt(double y, bool touches = true) => _kiln.Queries.Voxels = ray =>
        ray.From.Y >= y && (touches ? ray.To.Y <= y : ray.To.Y < y) ? FakeVoxelAnswer.Hit(ray.From with { Y = y }, 0x2f2607aa, 0x6c01) : FakeVoxelAnswer.Clear;

    private (Probe Found, WorldPosition At) Ground(double from, double down) => _kiln.As(_mod, () => _world.Ground(new(3, from, 5), down));
    private bool? Clear(WorldPosition from, WorldPosition to) => _kiln.As(_mod, () => _sky.Clear(from, to));

    private double[] Lengths()
    {
        double[] all = [.. _kiln.Queries.Rays.Select(r => Math.Sqrt(Math.Pow(r.To.X - r.From.X, 2) + Math.Pow(r.To.Y - r.From.Y, 2) + Math.Pow(r.To.Z - r.From.Z, 2)))];
        Assert.All(all, length => Assert.InRange(length, 0.001, Queries.MaxRayLength));
        return all;
    }

    /// <summary>Kiln fetches a piece of the world with the first question about it, and answers from the next step or two on. For a walk that is no ground, and it goes round; a game asks again.</summary>
    [Fact]
    public void WhoeverWaitsHearsThatTheGroundIsStillBeingLoaded()
    {
        IWildHost game = new LiveWild(_world, null!, _mod.Context.Log);
        (Probe Found, WorldPosition At) Waits() => _kiln.As(_mod, () => game.Awaits(new(3, 120, 5), 40));
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused("NotLoaded");
        Assert.Equal(Probe.No, Ground(120, 40).Found);
        Assert.Equal(Probe.Later, Waits().Found);
        FloorAt(100);
        Assert.Equal((Probe.Yes, new WorldPosition(3, 100, 5)), Waits());
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Clear;
        Assert.Equal(Probe.No, Waits().Found);
    }

    [Theory]
    [InlineData(150, 1)]
    [InlineData(355, 1)]
    [InlineData(356, 2)]
    [InlineData(400, 2)]
    [InlineData(700, 3)]
    public void TheGroundIsFoundHoweverHighItIsAskedFrom(double from, int looks)
    {
        FloorAt(100);
        Assert.Equal((Probe.Yes, new WorldPosition(3, 100, 5)), Ground(from, 800));
        Assert.Equal(looks, Lengths().Length);
    }

    /// <summary>In the lab a rider on a dragon was 1,097 m high, the ground was looked for from 1,157.6 m, and 256 m down from there are 256.00006 in the game's floats: Kiln takes no such look.</summary>
    [Fact]
    public void FromAnyHeightInTheMountainsTheGroundCanBeLookedFor()
    {
        FloorAt(700);
        double[] heights = [.. Enumerable.Range(0, 1500).Select(i => 1000 + i * 1.0137)];
        Assert.Contains(heights, y => (float)y - (float)(y - Queries.MaxRayLength) > (float)Queries.MaxRayLength);
        foreach (var y in heights)
        {
            // All mods together may look only so often in one step.
            _kiln.Step();
            Assert.Equal((Probe.Yes, new WorldPosition(3, 700, 5)), Ground(y, 2000));
        }
    }

    /// <summary>The next look begins on the ground itself: that is no rock around it.</summary>
    [Fact]
    public void GroundJustWhereOneLookEndsIsGround()
    {
        FloorAt(100, touches: false);
        Assert.Equal((Probe.Yes, new WorldPosition(3, 100, 5)), Ground(100 + Queries.MaxRayLength, 400));
        Assert.Equal(2, Lengths().Length);
    }

    [Fact]
    public void NothingIsLookedAtTwiceAndNothingFurtherThanAsked()
    {
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Clear;
        Assert.Equal((Probe.No, default), Ground(500, 400));
        Assert.Equal(400, Lengths().Sum(), 3);
        Assert.Equal(100, _kiln.Queries.Rays[^1].To.Y, 3);
    }

    /// <summary>The world has a top, a hill of 850 m has a dragon over it at 1,100, and Kiln gives no answer from outside. The first dives in the lab ended there.</summary>
    [Theory]
    [InlineData(1024)]
    [InlineData(1280)]
    [InlineData(1000)]
    public void OverTheTopOfTheWorldThereIsOnlyAir(double top)
    {
        var refused = 0;
        _kiln.Queries.Voxels = ray => Math.Max(ray.From.Y, ray.To.Y) >= top || Math.Min(ray.From.Y, ray.To.Y) < 0 ? Refuse() : ray.To.Y <= 847 && ray.From.Y > 847
            ? FakeVoxelAnswer.Hit(ray.From with { Y = 847 }, 0x2f2607aa, 0x6c01) : FakeVoxelAnswer.Clear;
        Assert.Equal((Probe.Yes, new WorldPosition(3, 847, 5)), Ground(1100, 400));
        Assert.InRange(refused, top > 1100 ? 0 : 1, 5);
        // Now it is known.
        refused = 0;
        Assert.Equal((Probe.Yes, new WorldPosition(3, 847, 5)), Ground(1170, 400));
        Assert.True(Clear(new(3, 1100, 75), new(3, 848.5, 5)));
        Assert.True(Clear(new(3, 850, 5), new(3, 930, 5)));
        Assert.False(Clear(new(3, 1100, 75), new(3, 840, 5)));
        Assert.True(Clear(new(3, 990, 5), new(3, 1070, 5)));
        if (top < 1100) Assert.True(Clear(new(3, 1100, 5), new(3, 1130, 5)));
        Assert.InRange(refused, 0, top > 1100 ? 0 : 1);
        // Where it is not known yet, the line of sight finds it as well.
        var fresh = new LiveDragons(new LiveWorld(null!, _mod.Context.Log), _mod.Context.Log);
        Assert.True(_kiln.As(_mod, () => fresh.Clear(new(3, 1100, 75), new(3, 848.5, 5))));

        FakeVoxelAnswer Refuse()
        {
            refused++;
            return FakeVoxelAnswer.Refused("OutOfGrid");
        }
    }

    /// <summary>Beside the world nothing is known, and that says nothing about its top.</summary>
    [Fact]
    public void BesideTheWorldNothingIsKnown()
    {
        _kiln.Queries.Voxels = ray => ray.From.X < 0 ? FakeVoxelAnswer.Refused("OutOfGrid") : FakeVoxelAnswer.Clear;
        Assert.Null(Clear(new(-5, 300, 0), new(-5, 101, 0)));
        Assert.Equal((Probe.No, default), _kiln.As(_mod, () => _world.Ground(new(-5, 300, 0), 250)));
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Clear;
        Assert.True(Clear(new(5, 900, 0), new(5, 701, 0)));
        Assert.Equal(900, _kiln.Queries.Rays[^1].From.Y);
    }

    /// <summary>The world ends at 0: a look that would go on below it gets no answer at all.</summary>
    [Fact]
    public void NobodyLooksBelowTheWorld()
    {
        FloorAt(40);
        Assert.Equal((Probe.Yes, new WorldPosition(3, 40, 5)), Ground(200, 400));
        Assert.True(_kiln.Queries.Rays[^1].To.Y >= 0);
    }

    [Fact]
    public void InsideRockIsNoGround()
    {
        _kiln.Queries.Voxels = ray => FakeVoxelAnswer.Hit(ray.From, 0x2f2607aa, 0xff01);
        Assert.Equal((Probe.No, default), Ground(500, 400));
    }

    /// <summary>From its mouth to its prey: one look, however far it is, and the end of the way is the prey's. What is left out is the air it comes out of.</summary>
    [Theory]
    [InlineData(100, 100)]
    [InlineData(255, 255)]
    [InlineData(284, 255)]
    [InlineData(600, 255)]
    public void AcrossALongWayTheEndIsLookedAt(double length, double seen)
    {
        WorldPosition from = new(10, 400, -20), to = new(10 + length * 0.6, 400 - length * 0.8, -20);
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Clear;
        Assert.True(Clear(from, to));
        Assert.Equal(seen, Assert.Single(Lengths()), 2);
        Assert.Equal(to, _kiln.Queries.Rays[0].To);
    }

    /// <summary>Land of one height that is loaded within 200 m of (0, 0), as Kiln reads it.</summary>
    private sealed class Loaded(double height) : LoadedLand
    {
        internal int Asked;

        private static bool Knows(WorldPosition at) => Math.Abs(at.X) < 200 && Math.Abs(at.Z) < 200;

        public override GroundHeightReading? Under(WorldPosition from, double down)
        {
            Asked++;
            Assert.InRange(down, 0.001, Queries.MaxRayLength);
            return !Knows(from) ? new(false, "NotLoaded", false, 0) : from.Y <= height ? new(true, null, true, from.Y) { Inside = true } : new(true, null, from.Y - down <= height, height);
        }

        public override ShapeCastReading? Between(WorldPosition from, WorldPosition to)
        {
            Asked++;
            var length = Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2) + Math.Pow(to.Z - from.Z, 2));
            Assert.InRange(length, 0.001, Queries.MaxCastLength);
            if (!Knows(from) || !Knows(to)) return new(false, "NotLoaded", false, 0, length, from);
            var share = from.Y <= height ? 0 : to.Y <= height ? (from.Y - height) / (from.Y - to.Y) : 1;
            return new(true, null, share < 1, length * share, length, new(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share, from.Z + (to.Z - from.Z) * share));
        }
    }

    private LiveDragons Over(Loaded land) => new(new LiveWorld(null!, _mod.Context.Log) { Land = land }, _mod.Context.Log);

    /// <summary>In lab 6 every ray said "NotLoaded" with a player standing there. What is loaded is read directly, and no ray is needed.</summary>
    [Fact]
    public void WhatTheServerHasLoadedIsKnownAtOnce()
    {
        var land = new Loaded(100);
        var sky = Over(land);
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused("NotLoaded");
        _kiln.As(_mod, () =>
        {
            Assert.Equal(100, sky.Ground(new(3, 350, 5)));
            Assert.Equal(100, sky.Ground(new(3, 480, 5)));
            Assert.Null(sky.Ground(new(3, 550, 5)));           // 400 m down there is none yet
            Assert.Null(sky.Ground(new(3, 90, 5)));            // in the rock
            Assert.True(sky.Clear(new(70, 340, 0), new(0, 101.5, 0)));
            Assert.True(sky.Clear(new(0, 101.9, 0), new(0, 181.9, 0)));
            Assert.False(sky.Clear(new(70, 340, 0), new(0, 90, 0)));
            Assert.StartsWith("at 2.8 100.0 0.0, 10 m from it", sky.Between);
        });
        Assert.Empty(_kiln.Queries.Rays);
        Assert.InRange(land.Asked, 6, 24);
    }

    /// <summary>The wild pegasus had no room for any figure in its first lab: 60 m up no ray got an answer in time. Where the land isn't loaded either, it waits.</summary>
    [Fact]
    public void WhoFliesInTheWildReadsTheLandToo()
    {
        var world = new LiveWorld(null!, _mod.Context.Log) { Land = new Loaded(100) };
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused("NotLoaded");
        _kiln.As(_mod, () =>
        {
            Assert.Equal((Probe.Yes, new WorldPosition(3, 100, 5)), world.FromAbove(new(3, 190, 5), 160));
            Assert.Equal(Probe.No, world.FromAbove(new(3, 300, 5), 160).Found);
            Assert.Equal(Probe.No, world.FromAbove(new(3, 90, 5), 160).Found);         // in the rock
            Assert.Equal(Probe.Yes, world.ClearAbove(new(0, 160, 0), new(90, 150, 0)));
            Assert.Equal(Probe.No, world.ClearAbove(new(0, 160, 0), new(90, 90, 0)));
            Assert.Empty(_kiln.Queries.Rays);
            Assert.Equal(Probe.Later, world.FromAbove(new(260, 190, 5), 160).Found);
            Assert.Equal(Probe.Later, world.ClearAbove(new(150, 160, 0), new(260, 150, 0)));
        });
    }

    [Fact]
    public void WhereNothingIsLoadedARayIsAsked()
    {
        var sky = Over(new(100));
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused("NotLoaded");
        Assert.Null(_kiln.As(_mod, () => sky.Clear(new(150, 300, 0), new(260, 101, 0))));
        Assert.Equal("nobody could look: NotLoaded", sky.Between);
        FloorAt(80);
        Assert.True(_kiln.As(_mod, () => sky.Clear(new(150, 300, 0), new(260, 101, 0))));
        Assert.Equal(80, _kiln.As(_mod, () => sky.Ground(new(260, 300, 0))));
    }

    /// <summary>All mods share half a millisecond of looks in a step. The first dives in the lab ended there: "nobody could look" counted as a wall.</summary>
    [Fact]
    public void WhatNobodyCouldLookAtIsNotKnown()
    {
        WorldPosition from = new(0, 300, 0), to = new(40, 101, 0);
        foreach (var why in new[] { "BudgetExceeded", "FrameBudget", "NotLoaded", "WorldNotReady" })
        {
            _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused(why);
            Assert.Null(Clear(from, to));
            Assert.Contains(why, _sky.Between);
        }
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Hit(new(20, 200.5, 0), 0x2f2607aa, 0xff02);
        Assert.False(Clear(from, to));
        Assert.Equal("at 20.0 200.5 0.0, 101 m from it", _sky.Between);
    }
}
