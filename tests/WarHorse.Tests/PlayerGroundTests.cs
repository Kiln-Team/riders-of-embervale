// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class PlayerGroundTests
{
    private static readonly EntityId Ada = new(7), Eve = new(8);

    private static void Storm(HuntFlat flat, Func<double, HuntBody[]> bodies)
    {
        for (var t = -StormCourse.Sign; !flat.Done; t += 0.03)
        {
            Assert.True(t < 30);
            flat.Step(t, bodies(t));
        }
    }

    // The cells change at once. For half a second the game still lets a runner, a jumper
    // or somebody already lifted stand at the old height. The last write can end the storm.
    [Theory]
    [InlineData(0.95, 0)]
    [InlineData(3, 0.2)]
    [InlineData(3, 0.4)]
    public void TheOldFootingCanOutliveTheLastWave(double depth, double enters)
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        WorldPosition bait = new(4070, 820, 4118);
        var cells = new FlatCells((x, z) => Math.Abs(x) < 1 && Math.Abs(z) < 1 ? -3 : 0);
        var flat = new HuntFlat(cells, new FlatWorld(), _ => 0, default, []);
        var runner = kiln.Players.Join("Runner", position: bait).Entity;
        var standing = kiln.Players.Join("Standing", position: bait).Entity;
        var y = bait.Y;
        var moves = 0;
        var world = new LiveWorld(null!, mod.Context.Log)
        {
            Land = new Floor(bait.Y - 3), // even the height cache has not caught up
            SendPlayer = (who, to, _) =>
            {
                Assert.Equal(runner, who);
                Assert.True(y < bait.Y - 0.4);
                y = to.Y;
                moves++;
                return Task.FromResult(new TeleportResult(TeleportStatus.Moved, who, to, to, 0, default, 2, ""));
            },
        };
        cells.OnRise = (at, radius) => world.Raised(cells, bait, at, radius);
        for (var t = -StormCourse.Sign; t < 0; t += 0.03) flat.Step(t, []);
        // Catch up all at once. The square under the runner is at the middle.
        flat.Step(StormCourse.Over, []);
        Assert.Equal(0, cells.High(0, 0));
        for (var step = 0; step < 20; step++)
        {
            var time = step * 0.05;
            if (time >= enters && time < enters + 0.5) y = Math.Max(bait.Y - depth, y - (step == (int)(enters / 0.05) ? depth : 0.14));
            else y = bait.Y;
            kiln.Entities.SetPosition(runner, bait with { Y = y });
            kiln.Step();
            kiln.As(mod, () => world.WatchFills(0.05, _ => false));
            Assert.True(y >= bait.Y - 0.5, $"at {time} s, feet at {y}, cells at {bait.Y}");
        }
        Assert.InRange(moves, 2, 4);
        Assert.False(standing.IsNone);
    }

    [Fact]
    public void ARunnerCrossesAHoleDugSinceTheSurvey()
    {
        var cells = new FlatCells((_, _) => 0);
        var world = new FlatWorld();
        var flat = new HuntFlat(cells, world, _ => 0, default, []);
        var dug = false;
        Storm(flat, t =>
        {
            if (t < 0) return [];
            if (!dug)
            {
                for (var y = -0.25f; y > -3; y -= 0.5f) cells.Puts(0, y, 0, Voxel.Air);
                dug = true;
            }
            Assert.Equal(-3, cells.High(0, 0));
            return [new(Ada, new(0, -3, 0))];
        });
        Assert.Equal(-3, cells.High(0, 0));
    }

    [Fact]
    public void JumpingAboveTheOldFloorDoesNotLetTheLastWaveCloseOverThem()
    {
        var cells = new FlatCells((x, z) => Math.Abs(x) < 3 && Math.Abs(z) < 3 ? -3 : 0);
        var flat = new HuntFlat(cells, new FlatWorld(), _ => 0, default, []);
        var feet = -3f;
        Storm(flat, t =>
        {
            Assert.True(cells.High(0, 0) <= feet + 0.1f);
            if (t >= StormCourse.Pushes[^1]) feet = -0.4f;
            return [new(Ada, new(0, feet, 0))];
        });
        Assert.True(cells.High(0, 0) <= feet + 0.1f);
    }

    [Fact]
    public void TheFirstLiftIsNoPermissionToBuryThemUphill()
    {
        var cells = new FlatCells((x, _) => x * 0.1f - 2);
        var world = new FlatWorld();
        var flat = new HuntFlat(cells, world, at => at.X * 0.1f, default, []);
        var low = new Vector3(-12, cells.High(-12, 0), 0);
        var high = new Vector3(12, cells.High(12, 0), 0);
        Storm(flat, _ => world.Put.Count == 0 ? [new(Ada, low), new(Eve, high)] : [new(Ada, high)]);
        Assert.Contains(world.Put, p => p.Who == Ada);
        Assert.True(cells.High(12, 0) <= high.Y + 0.1f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoLiftBesideABlockEvenIfItArrivedAfterTheSurvey(bool late)
    {
        var cells = new FlatCells((_, _) => -1.5f);
        var world = new FlatWorld();
        var flat = new HuntFlat(cells, world, _ => 0, default, []);
        Storm(flat, t =>
        {
            if (!late || t >= 0) cells.Puts(0.5f, 1.75f, 0, Voxel.Of(155));
            return [new(Ada, new(0, -1.5f, 0))];
        });
        Assert.Empty(world.Put);
        Assert.Equal(-1.5f, cells.High(0, 0));
    }

    [Fact]
    public void AHeapPostponedToAnotherStepChecksWhoHasWalkedIn()
    {
        var earth = new FakeEarth();
        var ground = new HuntGround(earth, null, 1) { NetHangs = false };
        ground.Struck(HuntScar.Fall, default);
        for (var i = 0; i < 50 && earth.Dug.Count == 0; i++) ground.Step(0.03, []);
        Assert.NotEmpty(earth.Dug);
        earth.StepMs = 0;
        for (var i = 0; i < 50 && ground.Count.Heaps == 0; i++) ground.Step(0.03, []);
        Assert.Equal(1, ground.Count.Heaps);
        var players = (from x in Enumerable.Range(-10, 21) from z in Enumerable.Range(-10, 21) select new Vector3(x, 0, z)).ToArray();
        for (var i = 0; i < 6; i++) ground.Step(0.03, players);
        Assert.DoesNotContain(earth.Dug, dig => dig.Heap);
    }

    private sealed class Floor(double y) : LoadedLand
    {
        internal double Height = y;

        public override GroundHeightReading? Under(WorldPosition from, double down) =>
            from.Y <= Height ? new(true, null, true, from.Y) { Inside = true } : new(true, null, from.Y - down <= Height, Height);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFloorCanRiseBeforeOrDuringTheStormLift(bool during)
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        WorldPosition at = new(42, 100, -12);
        var ada = kiln.Players.Join("Ada", position: at).Entity;
        kiln.Step();
        var floor = new Floor(during ? 100 : 102);
        List<WorldPosition> sent = [];
        var world = new LiveWorld(null!, mod.Context.Log)
        {
            Land = floor,
            SendPlayer = (who, to, _) =>
            {
                sent.Add(to);
                floor.Height = 102;
                return Task.FromResult(new TeleportResult(TeleportStatus.Moved, who, to, to, 0, default, 2, ""));
            },
        };
        kiln.As(mod, () => Earth(world, mod.Context.Log, at).Lifts(ada, Vector3.Zero));
        Assert.Equal(during ? 2 : 1, sent.Count);
        Assert.Equal((at.X, at.Z), (sent[^1].X, sent[^1].Z));
        Assert.InRange(sent[^1].Y, 102, 102.1);
        Assert.Empty(world.Arrivals);
    }

    private static LiveHuntGround Earth(LiveWorld world, Logger log, WorldPosition bait) =>
        new(world, new LiveDragons(world, log), (_, _) => throw new InvalidOperationException(), bait, new(2000), log);

    [Fact]
    public void TheStormChecksLateArrivalsAndDestinationsOfMovesInFlight()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var log = mod.Context.Log;
        WorldPosition at = new(42, 100, -12);
        var ada = kiln.Players.Join("Ada", position: at).Entity;
        kiln.Step();
        var world = new LiveWorld(null!, log);
        world.Arrivals.Add(at with { X = at.X + 10 });
        kiln.As(mod, () =>
        {
            var earth = Earth(world, log, at);
            List<HuntBody> bodies = [];
            earth.Others(Vector3.Zero, 30, bodies);
            Assert.Contains(bodies, b => b.Who == ada && b.Loose && b.At == Vector3.Zero);
            Assert.Contains(bodies, b => b.Loose && b.At == Vector3.UnitX * 10);
            Assert.True(earth.SomeoneUnder(new(Vector3.Zero, 2, false, true)));
            Assert.True(earth.SomeoneUnder(new(Vector3.UnitX * 10, 2, false, true)));
            Assert.False(earth.SomeoneUnder(new(Vector3.UnitX * 20, 2, false, true)));
        });
    }

    [Fact]
    public void AnUnansweredRayIsNoPlaceToSendAnybodyAndInsideIsNotClear()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var world = new LiveWorld(null!, mod.Context.Log);
        kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused("NotLoaded");
        WorldPosition at = new(42, 100, -12);
        Assert.Null(kiln.As(mod, () => world.PlayerAt(at)));
        kiln.Queries.Voxels = ray => FakeVoxelAnswer.Hit(ray.From with { Y = Math.Min(102, ray.From.Y) }, 1, 1);
        Assert.InRange(kiln.As(mod, () => world.PlayerAt(at))!.Value.Y, 102, 102.1);
        kiln.Queries.Voxels = ray => FakeVoxelAnswer.Hit(ray.From, 1, 1);
        Assert.Null(kiln.As(mod, () => world.PlayerAt(at)));
    }
}
