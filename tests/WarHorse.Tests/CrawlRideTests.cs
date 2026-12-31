// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;
using static WarHorse.WallSense;

namespace WarHorse.Tests;

/// <summary>Riding is all it takes: up a face, over its lip and down over an edge the same keys go on, and nothing stops, jumps or falls.</summary>
public sealed class CrawlRideTests
{
    private const int Trot = 0, Gallop = 1;

    /// <summary>No step is longer than its pace makes it, and its body comes round softly.</summary>
    private static void NothingJumps(CrawlRide ride, string where)
    {
        for (var i = 1; i < ride.Went.Count; i++)
        {
            var (was, now) = (ride.Went[i - 1], ride.Went[i]);
            var turned = 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(was.Lies, now.Lies)))) * 180 / Math.PI / (now.When - was.When);
            Assert.True(now.Pace < 14.5, $"{where}: {now.Pace:0.0} m/s at {now.At}, {now.When:0.00} s");
            Assert.True(turned < 330, $"{where}: comes round at {turned:0} degrees/s at {now.At}, {now.When:0.00} s");
        }
    }

    [Theory]
    [InlineData(Trot, 20)]
    [InlineData(Trot, 30)]
    [InlineData(Trot, 60)]
    [InlineData(Gallop, 30)]
    [InlineData(Gallop, 60)]
    public void UpAFaceAndOnOverTheTop(int gait, int hertz)
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(8), new(0, 0, -14), hertz: hertz);
        ride.Forward(14, gait == Gallop, () => ride.Feet.Z > 9);
        Assert.True(ride.OnItsFeet || ride.Ride.Crawls);
        Assert.InRange(ride.Feet.Y, 7.8, 8.2);
        Assert.Equal((1, 0), (ride.Launches, ride.Falls.Count));
        NothingJumps(ride, $"gait {gait}");
        // On rock it goes on at more than a walk, and never stands.
        var rock = ride.Went.Where(w => w.Clings && !w.Air).ToList();
        Assert.True(rock.Average(w => w.Pace) > (gait == Gallop ? 4.3 : 2.8), $"{rock.Average(w => w.Pace):0.0} m/s on rock");
        Assert.All(ride.Went.Where(w => w.When > ride.Went[0].When + 1.5), w => Assert.True(w.Pace > 1.2, $"{w.Pace:0.0} m/s at {w.At}"));
        ride.Forward(3);
        Assert.True(ride.OnItsFeet && !ride.Ride.Crawls);
        Assert.Equal((1, 1), (ride.Drops, ride.Landings));
    }

    /// <summary>What is no higher than its body is long is no obstacle: over it at three fifths of its pace at the least, on its feet or crawling, and nobody sees which.</summary>
    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    [InlineData(2.5f)]
    public void OverALedgeAtItsPace(float high)
    {
        foreach (var gallop in new[] { false, true })
        {
            using var up = new CrawlRide(ShapeLand.Ledge(high), new(0, 0, -16));
            Over(up, gallop, high, $"up {high} m");
            using var down = new CrawlRide(ShapeLand.Brink(high), new(0, high, -16));
            Over(down, gallop, 0, $"down {high} m");
        }

        static void Over(CrawlRide ride, bool gallop, double ends, string where)
        {
            ride.Forward(2.2, gallop);
            var pace = ride.Went[^1].Pace;
            ride.Went.Clear();
            ride.Forward(8, gallop, () => ride.Feet.Z > 10);
            Assert.InRange(ride.Feet.Y, ends - 0.1, ends + 0.15);
            Assert.True(ride.Went.Min(w => w.Goes) > 0.6 * pace, $"{where}, {pace:0.0} m/s: {ride.Went.Min(w => w.Goes):0.0} m/s at the least");
            Assert.True(ride.Falls.All(f => f < 1), where);
            NothingJumps(ride, where);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DownOverAnEdgeAndOutAtTheFoot(bool gallop)
    {
        using var ride = new CrawlRide(ShapeLand.Brink(9), new(0, 9, -22));
        ride.Forward(2, gallop);
        ride.Went.Clear();
        ride.Forward(14, gallop, () => ride.Feet.Z > 8);
        Assert.InRange(ride.Feet.Y, -0.1, 0.15);
        Assert.Equal((1, 0), (ride.Launches, ride.Falls.Count));
        NothingJumps(ride, "down");
        // It braces itself before the edge, and goes down headfirst.
        Assert.InRange(ride.Went.Where(w => w.At.Z is > -1 and < 0.5).Max(w => w.Pace), 2, 6.5);
        Assert.True(ride.Went.Min(w => Vector3.Transform(Vector3.UnitZ, w.Lies).Y) < -0.9f);
        ride.Forward(3);
        Assert.True(ride.OnItsFeet);
    }

    /// <summary>12-31, on a server that took steps of 17 and 33 ms in turn: at a gallop it rode a metre off the rock for seconds, though nothing held it.</summary>
    [Fact]
    public void FeetThatOnlyRunAFewOrdersLateDoNotLiftIt()
    {
        const double Frame = 1 / 60.0;
        using var both = TwoMounts.Load();
        var how = Mounts.Find("salamander")!.Clings!;
        var orders = Enumerable.Repeat(new WorldPosition(0, 0, 0), 3).ToList();
        var lift = new LiftOff(orders[0]);
        for (var i = 1; i <= 240; i++)
        {
            var (late, share) = (WallSense.Delta(orders[^2], orders[^3]), i % 3 == 0 ? 1f : 0.55f);
            Assert.False(lift.Behind(WallSense.Add(orders[^3], late * share), how, Frame));
            Assert.Equal(0, lift.By);
            orders.Add(lift.Off(new(0, 0, 0.15 * i), Vector3.UnitY));
        }
        // And what really is held up still lifts itself off.
        var stuck = orders[^2];
        var held = 0;
        for (var i = 241; i <= 270; i++)
        {
            held += lift.Behind(stuck, how, Frame) ? 1 : 0;
            lift.Off(new(0, 0, 0.15 * i), Vector3.UnitY);
        }
        Assert.InRange(held, 24, 30);
        Assert.InRange(lift.By, 0.7f, how.Length);
    }

    /// <summary>Something no look finds holds it on level ground, and its feet have to get over that. Never over an edge as well: they would walk off it, and it falls as deep as that is.</summary>
    [Theory]
    [InlineData(-1.2, false)]
    [InlineData(-2.4, false)]
    [InlineData(-2.4, true)]
    [InlineData(-8, true)]
    public void HeldBeforeAnEdgeItStillGoesDownThatByItsToes(double at, bool gallop)
    {
        using var ride = new CrawlRide(ShapeLand.LedgeAndBrink(14, 17), new(0, 14, -26)) { Unseen = (at, at + 0.4, 17.8) };
        ride.Forward(24, gallop, () => ride.Feet.Z > 8);
        Assert.True(ride.Stopped > 8, $"held for {ride.Stopped} steps");
        Assert.True(ride.Falls.All(f => f < 1.5), $"fell {string.Join(", ", ride.Falls.Select(f => f.ToString("0.0")))} m");
        Assert.InRange(ride.Feet.Y, -0.1, 0.15);
    }

    /// <summary>Straight on it stops before a gap that is too low for it and its rider, and back it gets away from there.</summary>
    [Theory]
    [InlineData(0.8f)]
    [InlineData(1.3f)]
    [InlineData(1.8f)]
    public void WhereItDoesNotFitItStandsBeforeIt(float roof)
    {
        using var ride = new CrawlRide(ShapeLand.Under(roof), new(0, 0, -10));
        ride.Forward(6, until: () => ride.Went.Count > 60 && ride.Went[^1].Goes < 0.1);
        Assert.InRange(ride.Feet.Z, -1, 0.1);
        Assert.True(ride.Ride.Crawls);
        ride.Go(4, -Vector2.UnitY);
        Assert.True(ride.Feet.Z < -2, $"{ride.Feet}");
    }

    [Fact]
    public void AlongAFaceOrWithoutForwardItStaysOnItsFeet()
    {
        using var along = new CrawlRide(new(p => Math.Min(p.Y, 3 - p.X)), new(0, 0, -6));
        along.Forward(4);
        Assert.Equal(0, along.Launches);
        using var walks = new CrawlRide(ShapeLand.Slope(28, 9), new(0, 0, -6));
        walks.Forward(8);
        Assert.Equal(0, walks.Launches);
        Assert.InRange(walks.Feet.Y, 8.9, 9.1);
        using var stands = new CrawlRide(ShapeLand.Ledge(8), new(0, 0, -5));
        stands.Go(3);
        Assert.Equal(0, stands.Launches);
    }

    [Theory]
    [InlineData(ShapeLand.Lava, true, false)]
    [InlineData(ShapeLand.Tar, true, false)]
    [InlineData(ShapeLand.Block, false, false)]
    [InlineData(ShapeLand.Block, true, true)]
    [InlineData(ShapeLand.Rock, false, true)]
    public void WhatItMayClimb(ushort made, bool built, bool climbs)
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(8, made), new(0, 0, -6));
        ride.Game.Rules.ClimbBuiltWalls = built;
        ride.Forward(6);
        Assert.Equal(climbs, ride.Feet.Y > 4);
        if (climbs) return;
        Assert.InRange(ride.Feet.Y, -0.1, 1.6);
        ride.Go(3, -Vector2.UnitY);
        Assert.True(ride.Feet.Z < -3 && ride.Feet.Y < 0.2, $"{ride.Feet}");
    }

    [Fact]
    public void WithoutWallGripItIsAnAnimalAsAnyOther()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(8), new(0, 0, -6));
        ride.Game.Rules.WallClimbing = false;
        ride.Forward(4);
        Assert.Equal((0, true), (ride.Launches, ride.Feet.Y < 0.1));
    }

    /// <summary>The keys are those of the ground: left and right turn its nose, on a wall too, and back steps back.</summary>
    [Fact]
    public void ItTurnsByTheSameReinsOnAWall()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(40), new(0, 0, -5));
        ride.Forward(6, until: () => ride.Feet.Y > 6);
        Assert.True(ride.Ahead.Y > 0.95f);
        ride.Go(4, new(0.7f, 0.7f), until: () => ride.Ahead.Y < 0.1f);
        Assert.True(ride.Ahead.X > 0.9f, $"{ride.Ahead}");
        ride.Forward(1);
        var at = ride.Feet;
        ride.Forward(1);
        Assert.True(ride.Feet.X > at.X + 2 && Math.Abs(ride.Feet.Y - at.Y) < 0.5, $"from {at} to {ride.Feet}");
        ride.Go(1.5);
        at = ride.Feet;
        ride.Go(2);
        Assert.True(ride.Feet.DistanceTo(at) < 0.02);
        ride.Go(2, -Vector2.UnitY);
        Assert.True(ride.Feet.X < at.X - 0.5, $"from {at} to {ride.Feet}");
        NothingJumps(ride, "on a wall");
    }

    [Fact]
    public void AtEaseItCostsNoBreathAndHurryingWhatAGallopCosts()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(200), new(0, 0, -5));
        ride.Forward(3);
        Assert.True(ride.Ride.Clings);
        ride.Wind.Spend(0.4, WindRules.Of(ride.Game.Rules));
        ride.Forward(2.5);
        var has = ride.Wind.Share;
        ride.Forward(3);
        Assert.True(ride.Wind.Share >= has - 1e-6);
        has = ride.Wind.Share;
        ride.Forward(3, gallop: true);
        Assert.True(ride.Wind.Share < has);
        has = ride.Wind.Share;
        ride.Go(4);
        Assert.True(ride.Wind.Share > has && ride.Ride.Clings);
        // Out of breath it goes on at ease, and never lets go.
        ride.Wind.Spend(1, WindRules.Of(ride.Game.Rules));
        var at = ride.Feet;
        ride.Forward(3, gallop: true);
        Assert.True(ride.Feet.Y > at.Y + 3 && ride.Falls.Count == 0);
    }

    [Fact]
    public void AJumpGoesOffAndTheNextFaceCatchesIt()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -5));
        ride.Forward(6, until: () => ride.Feet.Y > 8);
        var at = ride.Feet;
        ride.Go(0.4, tap: true);
        Assert.True(ride.Feet.Z < at.Z - 1, $"from {at} to {ride.Feet}");
        ride.Go(4);
        Assert.True(ride.Feet.Y < 0.3, $"{ride.Feet}");

        // Out of the air on to a face, with Forward held.
        using var flies = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -8));
        flies.Forward(0.9);
        flies.Go(0.1, Vector2.UnitY, tap: true);
        flies.Forward(1.5);
        Assert.True(flies.Ride.Clings, $"{flies.Feet}");
    }

    [Fact]
    public void ToldToGetOffItGoesDownFirst()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -5));
        ride.Forward(6, until: () => ride.Feet.Y > 5);
        ride.Go(0.1, crouch: true);
        Assert.Empty(ride.Game.Shown);
        ride.Go(12, until: () => !ride.Rides);
        Assert.False(ride.Rides);
        Assert.InRange(ride.Feet.Y, -0.05, 0.1);
        Assert.Single(ride.Game.Shown);
        Assert.Empty(ride.Falls);
    }

    /// <summary>Across a wall that is as long as you like, and on its way down it.</summary>
    [Theory]
    [InlineData(0.1f)]
    [InlineData(-0.5f)]
    public void ToldToGetOffAcrossAWallItGoesDownToo(float nose)
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -5));
        ride.Forward(6, until: () => ride.Feet.Y > 6);
        ride.Go(5, new(0.7f, 0.7f), until: () => ride.Ahead.Y < nose);
        ride.Forward(0.5);
        var at = ride.Feet;
        ride.Go(0.1, crouch: true);
        ride.Go(16, until: () => !ride.Rides);
        Assert.False(ride.Rides, $"from {at} to {ride.Feet}");
        Assert.InRange(ride.Feet.Y, -0.05, 0.1);
        Assert.InRange(ride.Feet.X - at.X, -4, 4);
        Assert.Empty(ride.Falls);
    }

    /// <summary>The world ends with somebody on a wall: they are let go of there, for on their feet they can't get down.</summary>
    [Fact]
    public void AWorldThatEndsLetsGoOfThemOnTheWall()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -5));
        ride.Forward(4);
        Assert.True(ride.Ride.Clings);
        ride.Saddle.Reset();
        Assert.Equal((1, false), (ride.Game.LetGoCalls, ride.Flying));
    }

    [Fact]
    public void ItsMovesWorkOnRockAsOnTheGround()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(60), new(0, 0, -5));
        var fire = Assert.IsType<FakeHeat>(ride.Game.Fire);
        ride.Forward(4);
        var (its, rules) = (ride.Ride, ride.Game.Rules);
        Assert.True(its.Clings);
        its.Heat!.Warm(1, "ready");
        var hud = MountainHud.Of(its, rules);
        Assert.Equal(MountainCue.None, hud.Cue);
        Assert.Equal([1, 2, 3, 4], MountMoveModel.RowFor(its.Horse.Mount, hud).Select(m => m.Slot));
        ride.Saddle.AsksMove(CrawlRide.Rider, 2);
        ride.Go(0.1);
        Assert.Equal(1, fire.Shields);
        its.Heat.Warm(1, "ready");
        ride.Saddle.AsksMove(CrawlRide.Rider, 1);
        ride.Forward(1.5);
        Assert.NotEmpty(fire.Prints);
        // The updraft goes up from wherever it hangs.
        rules.Vents.Add(ride.Feet);
        its.Heat.Warm(1, "ready");
        ride.Go(1);
        ride.Saddle.AsksMove(CrawlRide.Rider, 3);
        ride.Go(0.1);
        Assert.Equal(1, fire.Columns);
        Assert.True(its.Clings);
        ride.Saddle.Withdraw(CrawlRide.Body);
        ride.Go(0.3);
        Assert.False(ride.Flying);
    }

    [Fact]
    public void WhatTheGameRefusesLeavesItOnItsFeet()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(8), new(0, 0, -5));
        ride.Refuses = true;
        ride.Forward(3);
        Assert.True(ride.OnItsFeet && !ride.Ride.Crawls);
        ride.Refuses = false;
        ride.Forward(2);
        Assert.True(ride.Ride.Crawls);
        ride.RefusesOrders = true;
        ride.Go(3);
        Assert.False(ride.Ride.Crawls || ride.Flying);

        // Ground the game hasn't loaded: it holds on to what it knows.
        using var late = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -5));
        late.Forward(3);
        late.Ground.Missing = true;
        late.Forward(1);
        Assert.True(late.Falls.Count == 0 && late.Ride.Crawls);
        late.Ground.Missing = false;
        late.Forward(2);
        Assert.True(late.Ride.Crawls);
    }

    /// <summary>Kiln closes some rides at once and others in steps. Either way its rider falls from there unhurt, and the animal, which nobody can bring down any more, goes out of the world and comes again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARideThatEndsOnAWallHurtsNobodyAndLeavesNothingHanging(bool inSteps)
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(30), new(0, 0, -5));
        ride.Forward(4);
        Assert.True(ride.Ride.Clings);
        Assert.True(ride.Game.Falls!(CrawlRide.Body, 40) && ride.Game.Falls!(CrawlRide.Rider, 40));
        var hangs = 0;
        ride.Saddle.LeftInTheAir += _ => hangs++;
        if (inSteps)
        {
            ride.Game.SetSeat(RideStatus.Exiting, RideReason.Disconnected);
            ride.Go(0.1);
        }
        ride.Game.SetSeat(RideStatus.Ended, RideReason.Disconnected);
        ride.Go(0.5);
        Assert.False(ride.Rides || ride.Flying);
        Assert.Equal(1, hangs);
        Assert.True(ride.Game.Falls!(CrawlRide.Rider, 40));
        Assert.False(ride.Game.Falls!(CrawlRide.Rider, 40));
    }

    /// <summary>It costs few looks, whatever it does.</summary>
    [Fact]
    public void ItLooksNoMoreThanItHasTo()
    {
        using var ride = new CrawlRide(ShapeLand.Ledge(8), new(0, 0, -12));
        ride.Forward(1);
        ride.Ground.Rolls = 0;
        var steps = ride.Went.Count;
        ride.Forward(8);
        Assert.InRange(ride.Ground.Rolls / (double)(ride.Went.Count - steps), 1, 60);
    }

    /// <summary>Most of a ride is on level ground, and there it costs next to nothing.</summary>
    [Theory]
    [InlineData(1, 10)]
    [InlineData(0, 6)]
    public void OnLevelGroundItHardlyLooks(float ahead, double most)
    {
        using var ride = new CrawlRide(ShapeLand.Slope(0, 0), new(0, 0, 0));
        ride.Go(2, new(0, ahead));
        ride.Ground.Rolls = 0;
        var steps = ride.Went.Count;
        ride.Go(4, new(0, ahead));
        Assert.InRange(ride.Ground.Rolls / (double)(ride.Went.Count - steps), 0, most);
        Assert.Equal(0, ride.Launches);
    }

    /// <summary>On every screen: on rock it lies as its server says, and as its own feet have it again it neither jumps nor tips over.</summary>
    [Fact]
    public void NobodySeesWhoLaysItsBodyOnTheGround()
    {
        const double Frame = 1 / 60.0;
        using var both = TwoMounts.Load();
        var mount = Mounts.Find("salamander")!;
        var (crawls, trots) = (mount.Clings!.State("crawl"), HorseClips.IdOf(Legs.Trot));
        var body = new HorseSprings.Body();
        body.Is(mount);
        Assert.True(body.FliesIn(crawls) && !body.FliesIn(trots));
        var lies = Quaternion.CreateFromYawPitchRoll(0.4f, -0.35f, 0.1f);
        HorseSprings.Stance? was = null;
        double now = 0, most = 0, turns = 0;
        for (var i = 0; i < 150; i++, now += Frame)
        {
            var rock = i < 60;
            body.Shows = rock ? crawls : trots;
            body.Flies = body.FliesIn(body.Shows);
            // Its server lets it stand up all at once, a hand lower.
            var sent = new HorseSprings.Stance { Z = (long)(4 * now * HorseSprings.Stance.One), Y = (long)((rock ? 0.12 : 0) * HorseSprings.Stance.One), Turn = rock ? lies : Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.4f) };
            var drawn = body.Draw(sent, now);
            if (i is > 0 and < 60) Assert.Equal((sent.Y, sent.Turn), (drawn.Y, drawn.Turn));
            if (was is { } before)
            {
                most = Math.Max(most, Math.Abs(drawn.Y - before.Y) / HorseSprings.Stance.One);
                turns = Math.Max(turns, 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(before.Turn, drawn.Turn)))) * 180 / Math.PI);
            }
            was = drawn;
        }
        Assert.InRange(most, 0.005, 0.03);
        Assert.InRange(turns, 1, 4);
        Assert.InRange(was!.Value.Y / HorseSprings.Stance.One, -0.002, 0.002);
        Assert.True(Vector3.Transform(Vector3.UnitY, was.Value.Turn).Y > 0.99999f);
    }
}
