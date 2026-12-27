// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>From the prompt to the first step onto a dragon's neck: whoever walks is stopped first and set out from where they stand, and nobody is held for longer than that.</summary>
public sealed class DragonAskersTests
{
    private const double Step = 0.05;
    private static readonly EntityId Ann = new(7), Dragon = new(3);

    private sealed class World : IAskerHost
    {
        internal readonly EntityTransform Her = new(new(1000, 50, -300), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.1f), Vector3.One);
        internal bool Gone, Knows = true;
        /// <summary>Where Ann is on her, and how fast she walks.</summary>
        internal Vector3 At, Walks;
        internal int Held, Holds;
        /// <summary>Metres the ground is higher at a place on her, and whether something stands there.</summary>
        internal Func<Vector3, float?> Land = _ => 0;
        internal Func<Vector3, Probe> Free = _ => Probe.Yes;
        internal readonly DragonAskers All;
        internal World() => All = new(this);

        internal WorldPosition Place => SaddleRoom.InWorld(Her, At);
        public EntityTransform? TransformOf(EntityId entity) => entity == Dragon ? Her : Gone ? null : new(Place, Her.Rotation, Vector3.One);
        public double? Ground(WorldPosition from, double down) => Knows ? 50 + Land(SaddleRoom.OnHorse(Her, from)) : null;
        public bool Wet(WorldPosition ground) => false;
        public Probe Clear(WorldPosition from, WorldPosition to) => Knows ? Free(SaddleRoom.OnHorse(Her, to)) : Probe.Later;
        public IDisposable HoldWalk(EntityId player)
        {
            (Held, Holds) = (Held + 1, Holds + 1);
            return new Hold(this);
        }

        private sealed class Hold(World world) : IDisposable
        {
            public void Dispose() => world.Held--;
        }

        /// <summary>One step of the server, in which their game comes to hear that they can't walk <paramref name="late"/> steps after it was told.</summary>
        internal Probe Asks(out ClimbsOnWay? way, bool stops = false)
        {
            All.Tick(Step);
            var found = All.Ask(Dragon, Ann, true, 1, out way);
            if (stops) Walks = default;
            At += Walks * (float)Step;
            return found;
        }
    }

    private static Vector3 Beside => ClimbsOnWay.Stand(MountSide.Left) is var at ? new(at.X - 2, 0, at.Y) : default;

    [Fact]
    public void WhoeverWalksIsStoppedAndSetsOutFromWhereTheyStand()
    {
        World world = new() { At = Beside, Walks = new(0, 0, -5) };
        Assert.Equal(Probe.Later, world.Asks(out _));
        Assert.Equal(1, world.Held);
        // Their game hears of it two steps later.
        Assert.Equal(Probe.Later, world.Asks(out _));
        Assert.Equal(Probe.Later, world.Asks(out var none, stops: true));
        Assert.Null(none);
        Assert.Equal(Probe.Yes, world.Asks(out var way));
        Assert.True((way!.At(0, default).Position - world.At).Length() < 0.01, $"{way.At(0, default).Position} for {world.At}");
        // Until the seat holds them.
        Assert.Equal((1, 1), (world.Held, world.Holds));
        world.All.Done(Ann);
        Assert.Equal(0, world.Held);
    }

    /// <summary>Whoever stands there already sets out one step after the prompt; and whoever can't be stopped, or beside whom the land doesn't become known, doesn't wait for ever.</summary>
    [Theory]
    [InlineData(0, true, 1)]
    [InlineData(-1, true, 9)]
    [InlineData(0, false, 9)]
    public void NobodyWaitsForLong(float walks, bool knows, int steps)
    {
        World world = new() { At = Beside, Walks = new(0, 0, walks), Knows = knows };
        var waits = 0;
        while (world.Asks(out _) == Probe.Later) Assert.True(++waits < 20);
        Assert.InRange(waits, steps - 1, steps);
    }

    [Theory, InlineData("behind her"), InlineData("flies"), InlineData("gone"), InlineData("nobody asks any more"), InlineData("the server stops")]
    public void NobodyIsHeldForNothing(string what)
    {
        World world = new() { At = Beside, Walks = new(0, 0, -5) };
        Assert.Equal(Probe.Later, world.Asks(out _));
        if (what == "behind her") world.At = new(0, 0, -7);
        else if (what == "flies") world.At.Y = 3;
        else if (what == "gone") world.Gone = true;
        else if (what == "nobody asks any more")
        {
            for (var t = 0.0; t < DragonAskers.Forgets + 0.1; t += Step) world.All.Tick(Step);
            Assert.Equal(0, world.Held);
            return;
        }
        else
        {
            world.All.Forget();
            Assert.Equal(0, world.Held);
            return;
        }
        Assert.Equal(Probe.No, world.Asks(out var way));
        Assert.Null(way);
        Assert.Equal(0, world.Held);
        // From there nobody is stopped in the first place.
        Assert.Equal(Probe.No, world.Asks(out _));
        Assert.Equal((0, 1), (world.Held, world.Holds));
    }

    /// <summary>On the way down she is asked about in the world: which side has room, and how high the ground is there. What nobody knows is no wall.</summary>
    [Fact]
    public void TheyComeDownInTheWorldWhereThereIsRoom()
    {
        AttachmentOffset seat = new(DragonMeasures.Rider, DragonMeasures.RiderTurn);
        static bool Left(Vector3 at) => Vector3.Distance(at with { Y = 0 }, ClimbsOffWay.Level(MountSide.Left)) < 1;
        World world = new() { Land = at => Left(at) ? 0.4f : -0.7f };
        var way = world.All.Down(world.Her, seat, 1)!;
        Assert.Equal(MountSide.Left, way.Side);
        Assert.Equal(0.4f, way.Higher, 3);
        world.Free = at => Left(at) ? Probe.No : Probe.Yes;
        way = world.All.Down(world.Her, seat, 1)!;
        Assert.Equal(MountSide.Right, way.Side);
        Assert.Equal(-0.7f, way.Higher, 3);
        world.Free = at => Left(at) ? Probe.Later : Probe.Yes;
        Assert.Equal(MountSide.Left, world.All.Down(world.Her, seat, 1)?.Side);
        world.Knows = false;
        way = world.All.Down(world.Her, seat, 1)!;
        Assert.Equal((MountSide.Left, 0f), (way.Side, way.Higher));
    }

    /// <summary>It takes them three seconds, and meanwhile somebody digs there or builds. So the land is asked once more as they are put on their feet: never into the ground or into the air over it.</summary>
    [Fact]
    public void TheyArePutOnTheGroundAsItIsByThen()
    {
        AttachmentOffset seat = new(DragonMeasures.Rider, DragonMeasures.RiderTurn);
        static bool Left(Vector3 at) => Vector3.Distance(at with { Y = 0 }, ClimbsOffWay.Level(MountSide.Left)) < 1;
        World world = new();
        var way = world.All.Down(world.Her, seat, 1)!;
        Assert.Equal(way.Foot, world.All.Foot(world.Her, seat, 1, way));
        foreach (var high in (float[])[0.7f, -1.6f])
        {
            world.Land = at => Left(at) ? high : 0;
            var (at, yaw) = world.All.Foot(world.Her, seat, 1, way);
            Assert.True(Vector3.Distance(at, way.Foot.At + Vector3.UnitY * high) < 0.001 && yaw == way.Foot.Yaw, $"{at}");
        }
        // A piece of a wall, or a hole without a bottom: on her other side then.
        world.Land = at => Left(at) ? null : 0.2f;
        Assert.True(Vector3.Distance(world.All.Foot(world.Her, seat, 1, way).At, ClimbsOffWay.Level(MountSide.Right) + Vector3.UnitY * 0.2f) < 0.001);
        // There too: up on her neck, where there was room for them.
        world.Land = at => at.X * at.X + at.Z * at.Z < 1 ? 0 : null;
        var top = world.All.Foot(world.Her, seat, 1, way).At;
        Assert.True(Vector3.Distance(top, seat.Position) < 0.51 && top.Y > seat.Position.Y + 0.3, $"{top} for {seat.Position}");
        // And beside a bigger one farther from her.
        world.Land = _ => 0;
        Assert.True(Vector3.Distance(world.All.Foot(world.Her, seat, 1.2f, way).At, way.Foot.At * 1.2f) < 0.001);
    }

    /// <summary>The seat takes a few steps to hold them. Until then their body stands as it stood: a pose of somebody who sits on her would lay them flat on the ground beside her.</summary>
    [Fact]
    public void UntilTheirWayBeginsTheyShowNoPoseOfHers()
    {
        DragonRideCameraTests.Host host = new() { Posed = [] };
        OwnViews views = new(host);
        views.Begins(Ann, Dragon, 1, DragonClimb.Beside);
        views.Poses(Ann, RidePose.ClimbsOn, false);
        for (var i = 0; i < 5; i++) views.Tick(Step);
        Assert.Empty(host.Posed);
        var way = ClimbsOnWay.Plan(true, Beside, Quaternion.Identity, ground: _ => 0)!;
        for (var t = 0.0; t < way.Ends + 0.3; t += Step)
        {
            views.Moves(Ann, way.Clip(t));
            views.Tick(Step);
        }
        Assert.Equal([way.Clip(0)!, "dragon_climb", "dragon_lie"], host.Posed);

        // She gets up before the climb is over: the next clip begins in the step in which that ends, and no other pose is in between, for that would hold it up.
        host.Posed.Clear();
        views.Begins(new(8), Dragon, 1, DragonClimb.Beside);
        views.Poses(new(8), RidePose.ClimbsOn, false);
        for (var t = 0.0; t < way.Ends + 0.3; t += Step)
        {
            if (t >= way.Sits) views.Poses(new(8), RidePose.GetsUp, false);
            views.Moves(new(8), way.Clip(t));
            views.Tick(Step);
            Assert.Equal(t >= way.Ends, host.Posed[^1] == "dragon_gets_up");
        }
        Assert.Equal([way.Clip(0)!, "dragon_climb", "dragon_gets_up"], host.Posed.SkipWhile(p => p != way.Clip(0)));

        // Where the seat takes them without a way they sit there at once.
        host.Posed.Clear();
        views.Begins(Dragon, Dragon, 1, DragonClimb.Beside);
        views.Moves(Dragon, null);
        views.Tick(Step);
        Assert.Equal(["dragon_lie"], host.Posed);
        // And in the air as ever.
        host.Posed.Clear();
        views.Begins(new(9), Dragon);
        views.Tick(Step);
        Assert.Equal([DragonPoses.Of(RidePose.Sits)], host.Posed);
    }

    /// <summary>What a rider does with her on the ground goes onto their body in the world, one time for everybody who sees them: whoever stands beside her has no other pose of theirs. And getting off
    /// begins in the step in which she has lain down.</summary>
    [Fact]
    public void WhatTheyDoOnTheGroundIsOnTheirBodyForEverybody()
    {
        DragonRideCameraTests.Host host = new() { Posed = [] };
        OwnViews views = new(host);
        views.Begins(Ann, Dragon, 1, DragonClimb.Beside);
        views.Moves(Ann, null);
        foreach (var pose in (RidePose[])[RidePose.GetsUp, RidePose.Rides, RidePose.TakesOff, RidePose.Lands, RidePose.Rides, RidePose.LiesDown])
        {
            views.Poses(Ann, pose, false);
            for (var t = 0.0; t < 1; t += Step) views.Tick(Step);
        }
        Assert.Equal(["dragon_gets_up", "dragon_ride", "dragon_takes_off", "dragon_land", "dragon_ride", "dragon_lies_down"], host.Posed);
        views.Poses(Ann, RidePose.GetsOff, false);
        views.Moves(Ann, ClimbsOffWay.ClipOf(MountSide.Right));
        views.Tick(Step);
        Assert.Equal("dragon_get_off_right", host.Posed[^1]);
    }
}
