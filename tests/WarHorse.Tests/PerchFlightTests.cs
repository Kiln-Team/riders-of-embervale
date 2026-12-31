// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>From the real saddle input to the orders the game accepts one step later.</summary>
public sealed class PerchFlightTests : IDisposable
{
    private const PlayerInputButtons Sprint = PlayerInputButtons.Sprint, Jump = PlayerInputButtons.Jump, Sneak = PlayerInputButtons.Sneak;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);
    private readonly IDisposable _mounts = TwoMounts.Load();
    private readonly Moments _moments = new();

    public void Dispose()
    {
        _moments.Dispose();
        _mounts.Dispose();
    }

    private sealed class Run
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly FakeSky Sky;
        internal readonly SaddleCoordinator Saddle;
        internal readonly Flight Flight;
        internal readonly HorseWind Wind = new(Mounts.Default.Gaits);
        internal readonly PerchCliff Cliff;
        internal readonly Ride Ride;
        internal readonly double Dt;
        private ulong _step;
        private PlayerInputButtons _held;

        internal Run(string cliff = "sharp", double speed = 10, double dt = 1.0 / 60, string coat = "gryphon-gold", double high = 0, double far = 6)
        {
            Dt = dt;
            Cliff = new(cliff);
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, high, -far);
            World.SetHealth(Body, 500, 500);
            Sky = new FakeSky(World, Body) { Tells = true };
            World.Sky = Sky;
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => Wind };
            Saddle.Offer(new HorseBody(Body, Owner, default, coat));
            World.Press(Rider, Body);
            World.SeatAll();
            Step();
            Ride = Saddle.Rides.Single();
            Flight = Ride.Flight!;
            Flight.PerchSense = Cliff.Sense();
            // FakeSky.Floor estimates a tangent over a metre. A 20 m step would extend a fictitious
            // wall 10 m above the lip. Use its solid and support ray for the actual two planes.
            Sky.GroundAt = _ => -20;
            Sky.Rock.Add(new(p => Cliff.Gone ? (-100, Vector3.UnitY) : p.Z < -p.Y
                ? (p.Z, -Vector3.UnitZ) : (-p.Y, Vector3.UnitY), 0, 0, Prop: true));
            Assert.True(Flight.TakesOver(new(Dt, World.Input.Current, false, World.TransformOf(Body)!.Value), Ride.Snapshot, 0, speed));
        }

        internal void Step(float forward = 0, PlayerInputButtons held = 0, Vector3? look = null)
        {
            _step++;
            World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                new Vector2(0, forward), look ?? Vector3.UnitZ, held, held & ~_held, 0);
            _held = held;
            var count = Cliff.Rays;
            if (Sky.Has) Sky.Step(Dt);
            Saddle.Tick(new SaddleTick(_step, Dt));
            Wind.EndStep(Dt, WindRules.Of(World.Rules));
            World.StepMoves();
            Assert.InRange(Cliff.Rays - count, 0, 6);
        }

        internal int Flare;

        internal void Until(Func<bool> there, float forward = 0, PlayerInputButtons held = 0)
        {
            for (var left = 3 / Dt; left > 0 && !there(); left--) Step(forward, held);
            Assert.True(there(), string.Join(" ", World.Notes));
        }

        /// <summary>Until the talons go for the ledge.</summary>
        internal Perches Reaches()
        {
            var how = Ride.Horse.Mount.Perches!;
            for (var i = 0; i < 300 && (!Flight.Catching || Flight.Picture.State != how.Catch); i++) Step(-1, Sprint);
            Assert.Equal(how.Catch, Flight.Picture.State);
            return how;
        }

        internal void Catch()
        {
            for (var i = 0; i < 25 && !Flight.Catching; i++) Step(-1, Sprint);
            Flare = Sky.Orders.Count - 1;
            Assert.NotNull(Flight.LipMark);
            var mark = MountainHud.Of(Ride, World.Rules);
            Assert.Equal(MountainCue.Catch, mark.Cue);
            Assert.Equal(Flight.LipMark, mark.Lip);
            for (var i = 0; i < 240 && !Flight.Perched; i++) Step();
            Assert.True(Flight.Perched, string.Join(" ", World.Notes));
            Assert.Null(Flight.LipMark);
            Assert.NotNull(Flight.CaughtLip);
            var rest = MountainHud.Of(Ride, World.Rules);
            Assert.Equal(MountainCue.Spring, rest.Cue);
            Assert.False(rest.Has(MountainMoves.Strike));
            Cliff.Contacts(Sky.Now, Sky.Orders[^1].Attitude!.Value, Ride.Horse.Mount.Perches!);
        }
    }

    [Fact]
    public void AStrikeRequestAtRestCannotStealTheSpringOrChargeASecondTime()
    {
        var run = new Run();
        run.Catch();
        var breath = run.Wind.Share;
        run.Saddle.AsksMove(Rider, 1);
        run.Saddle.HoldsMove(Rider, 1);
        run.Step(-1, Sprint | Jump);
        Assert.Empty(run.World.Waits);
        Assert.False(run.Flight.Striking);
        Assert.True(run.Flight.Catching);
        Assert.False(run.Flight.Perched);
        Assert.Equal(breath, run.Wind.Share);
    }

    [Theory]
    [InlineData(60, 10)]
    [InlineData(30, 12)]
    [InlineData(20, 14)]
    [InlineData(10, 8)]
    [InlineData(2, 6)]
    public void SpeedComesOutOverTheLastMetresAndTheBodyStaysWhenTheRiderLooksAround(int hz, double speed)
    {
        var run = new Run(speed: speed, dt: 1.0 / hz);
        run.Wind.Spend(0.75, WindRules.Of(run.World.Rules));
        run.Catch();
        var sky = run.Sky;
        var dt = SaddleTick.Moved(run.Dt);
        var orders = sky.Orders;
        Assert.InRange(orders[0].Velocity.Z, speed - 3.5, speed + 0.1);
        // Until Flare these are the ordinary hover orders, including the movement about the saddle.
        for (var i = run.Flare; i < orders.Count; i++)
        {
            var delta = (orders[i].Velocity - orders[i - 1].Velocity).Length();
            Assert.True(delta < 40 * dt, $"step {i} of {orders.Count}, {orders[i - 1].Velocity} to {orders[i].Velocity}");
            Assert.True(orders[i].Velocity.Z <= orders[i - 1].Velocity.Z + 0.02f, $"step {i}, {orders[i - 1].Velocity} to {orders[i].Velocity}");
        }
        Assert.True(orders[^1].Velocity.Length() < 0.04);
        Assert.Empty(sky.Ways.Where(p => p.Touched));
        var (at, last, bar) = (sky.Now, orders[^1], run.Wind.Share);
        for (var i = 0; i < hz * 5; i++) run.Step(look: -Vector3.UnitX);
        Assert.True(run.Flight.Perched);
        Assert.Equal(last.Attitude, orders[^1].Attitude);
        Assert.True(at.DistanceTo(sky.Now) < 0.01);
        Assert.True(run.Wind.Share > bar);
        Assert.Equal(0, sky.Drops);
    }

    [Theory]
    [InlineData("sharp")]
    [InlineData("round")]
    [InlineData("step")]
    [InlineData("ceiling")]
    public void FromAHoverTheFeetSetAndTheWingsFoldWithoutChangingAim(string shape)
    {
        var run = new Run(shape, speed: 0);
        run.Catch();
        var how = run.Ride.Horse.Mount.Perches!;
        Assert.Equal(how.Catch, run.Flight.Picture.State);
        for (var i = 0; i < 60; i++) run.Step();
        Assert.Equal(how.Hold, run.Flight.Picture.State);
        CheckAim(AimArms.Bow);
        for (var i = 0; i < 240; i++) run.Step();
        Assert.Equal(how.Look, run.Flight.Picture.State);
        CheckAim(AimArms.Staff);
        run.Cliff.Contacts(run.Sky.Now, run.Sky.Orders[^1].Attitude!.Value, how);

        void CheckAim(AimArms arms)
        {
            var aim = new AimSeat();
            aim.Step(new(run.Dt, run.Flight.Picture.Seat, arms, -90, 35));
            Assert.NotNull(aim.Body);
            Assert.Equal(AimSeat.Hold(arms, -90, 35), aim.Held);
        }
    }

    [Theory]
    [InlineData(-1.4)]
    [InlineData(1.4)]
    public void TheLastMetresBendToAnEdgeAboveOrBelowTheRider(double high)
    {
        var run = new Run(high: high);
        run.Catch();
        var orders = run.Sky.Orders;
        for (var i = run.Flare; i < orders.Count; i++)
        {
            Assert.True((orders[i].Velocity - orders[i - 1].Velocity).Length() < 40 * run.Dt);
            Assert.True(orders[i].Velocity.Length() <= orders[i - 1].Velocity.Length() + 0.02f);
        }
        Assert.True(orders[^1].Velocity.Length() < 0.04);
        Assert.InRange(run.Sky.Now.Y, -1.09, -1.01);
        Assert.InRange(run.Sky.Now.Z, -0.39, -0.31);
    }

    [Fact]
    public void ABrakeOverFlatGroundStillAllowsAnOrdinaryLanding()
    {
        var run = new Run("flat", speed: 4);
        run.Sky.Rock.Clear();
        run.Sky.GroundAt = _ => -2;
        for (var i = 0; i < 60; i++) run.Step(-1, Sprint);
        Assert.False(run.Flight.Catching);
        Assert.InRange(run.Cliff.Rays, 1, 30); // Three heights, eight times a second.
        run.Step(held: Sneak);
        for (var i = 0; i < 420 && run.Flight.Up; i++) run.Step();
        Assert.False(run.Flight.Up);
        Assert.Single(run.Saddle.Rides);
        Assert.Equal(1, run.Sky.TouchDowns);
    }

    [Fact]
    public void ItFliesFreeIfTheWorldStopsAnswering()
    {
        var run = new Run();
        run.Catch();
        run.Cliff.Unknown = true;
        for (var i = 0; i < 100; i++) run.Step();
        Assert.False(run.Flight.Catching);
        Assert.True(run.Flight.Up);
        Assert.Single(run.Saddle.Rides);
        Assert.Equal(0, run.Sky.Drops);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(30)]
    [InlineData(20)]
    public void TalonsThatShutOnNothingThrowItBackAndSoonItsRiderSteersAgain(int hz)
    {
        var run = new Run(dt: 1.0 / hz);
        var miss = run.Reaches().Miss!;
        run.Cliff.Gone = true;
        run.Until(() => run.Flight.Picture.State == miss.Clip, -1, Sprint);
        Assert.Equal(miss.Clip, run.Flight.Picture.State);
        Assert.Equal("saddle_air_circle_back", run.Flight.Picture.Seat);
        var (at, order) = (run.Sky.Now, run.Sky.Orders.Count - 1);
        var (gone, nearest) = (0, at.Z);
        while (run.Flight.Catching)
        {
            Assert.Equal(miss.Clip, run.Flight.Picture.State);
            run.Step(-1, Sprint);
            nearest = Math.Max(nearest, run.Sky.Now.Z);
            Assert.True(++gone < 3 * hz);
        }
        Assert.InRange(gone / (double)hz, 0.75, 1.15);
        Assert.True(nearest < run.Ride.Horse.Mount.Perches!.Tolerance, $"{nearest:0.00} m into where the rock was");
        Assert.InRange(nearest - run.Sky.Now.Z, 2, 3.2);
        Assert.InRange(run.Sky.Now.Y - at.Y, 0.3, 1.5);
        for (var i = order; i < run.Sky.Orders.Count; i++)
        {
            var jumps = (run.Sky.Orders[i].Velocity - run.Sky.Orders[i - 1].Velocity).Length();
            Assert.True(jumps < 40 * SaddleTick.Moved(run.Dt), $"step {i}, {run.Sky.Orders[i - 1].Velocity} to {run.Sky.Orders[i].Velocity}");
        }
        // The reins are theirs again, and the clip still runs to where the next look comes up over it.
        var (heading, shown, leans) = (run.Flight.Wings.Heading, gone, run.Sky.Orders[^1].Attitude!.Value);
        while (run.Flight.Picture.State == miss.Clip)
        {
            run.Step(1, look: Vector3.UnitX);
            shown++;
            Assert.True(shown < 3 * hz);
            var now = run.Sky.Orders[^1].Attitude!.Value;
            Assert.True(Math.Abs(Quaternion.Dot(leans, now)) > Math.Cos(Math.PI / hz), $"turns {Math.Acos(Math.Abs(Quaternion.Dot(leans, now))) * 360 / Math.PI:0} degrees in a step");
            leans = now;
        }
        Assert.InRange(shown / (double)hz, miss.GoesOver - 0.21, miss.GoesOver + 0.21);
        Assert.True(Math.Abs(Handling.Off(run.Flight.Wings.Heading, heading)) > 3, $"{heading} to {run.Flight.Wings.Heading}");
        Assert.True(run.Flight.Up);
        Assert.Equal(0, run.Sky.Drops);
        Assert.Equal(1, run.World.Notes.Count(n => n.Contains("shut on nothing")));
        Assert.Empty(run.World.Bursts);
    }

    /// <summary>In the game catches ended like this, although the ledge was good: the rock held its body 12, 20 and 34 cm off the grip.</summary>
    [Theory]
    [InlineData(60, 0.12, true)]
    [InlineData(20, 0.12, true)]
    [InlineData(60, 0.2, true)]
    [InlineData(20, 0.2, true)]
    [InlineData(60, 0.33, true)]
    [InlineData(60, 0.45, false)]
    public void RockThatHoldsItsBodyALittleOffItsGripDoesNotThrowItBack(int hz, double off, bool holds)
    {
        var free = new Run(dt: 1.0 / hz);
        free.Reaches();
        free.Until(() => free.Flight.Perched);
        var body = WallSense.Add(free.Sky.Now, Vector3.Transform(free.Ride.Horse.Mount.Air!.Wings.BodyLow, free.Sky.Orders[^1].Attitude!.Value));

        var run = new Run(dt: 1.0 / hz);
        var how = run.Reaches();
        for (var into = 0.0; into < how.Pitched; into += SaddleTick.Moved(run.Dt)) run.Step();
        run.Sky.Rock.Add(new(p => (p.Z - (body.Z + run.Ride.Horse.Mount.Air!.Wings.BodyRadius - off), -Vector3.UnitZ), 0, 0, Prop: true));
        for (var left = 2 / run.Dt; left > 0; left--) run.Step();
        Assert.Equal(holds, run.Flight.Perched);
        Assert.Equal(holds ? 0 : 1, run.World.Notes.Count(n => n.Contains("shut on nothing")));
        if (!holds) return;
        Assert.InRange(run.Sky.Now.DistanceTo(free.Sky.Now), off - 0.03, off + 0.02);
        // It rests there and springs off from there, without a jerk to where its grip was.
        var (held, order) = (run.Sky.Now, run.Sky.Orders.Count);
        for (var left = 1 / run.Dt; left > 0; left--) run.Step();
        Assert.InRange(run.Sky.Now.DistanceTo(held), 0, 0.02);
        run.Step(held: Jump);
        run.Until(() => !run.Flight.Catching);
        Assert.True(run.Flight.Up);
        for (var i = order; i < run.Sky.Orders.Count; i++)
        {
            var jumps = (run.Sky.Orders[i].Velocity - run.Sky.Orders[i - 1].Velocity).Length();
            Assert.True(jumps < 60 * SaddleTick.Moved(run.Dt), $"step {i}, {run.Sky.Orders[i - 1].Velocity} to {run.Sky.Orders[i].Velocity}");
        }
    }

    /// <summary>In the game it bumped into the wall under a ledge and hung there for four seconds, the brake held and the lip before its eyes, because its grip lay behind it.</summary>
    [Theory]
    [InlineData(60, 0.1)]
    [InlineData(20, 0.1)]
    [InlineData(60, 0.25)]
    public void WhoHangsRightAtTheWallGoesBackALittleAndTakesHold(int hz, double far)
    {
        var run = new Run(speed: 0, dt: 1.0 / hz, high: -0.3, far: far);
        run.Until(() => run.Flight.Perched, -1, Sprint);
        Assert.InRange(run.Sky.Now.Y, -1.09, -1.01);
        Assert.InRange(run.Sky.Now.Z, -0.39, -0.31);
        Assert.Equal(0, run.World.Notes.Count(n => n.Contains("shut on nothing")));
        for (var i = 1; i < run.Sky.Orders.Count; i++) Assert.True(run.Sky.Orders[i].Velocity.Length() < 4, $"step {i}: {run.Sky.Orders[i].Velocity}");
    }

    [Theory]
    [InlineData(60, "sharp")]
    [InlineData(20, "snow")]
    public void EachFootKnocksDustOffTheRockAsItTakesHoldAndAwayFromTheWall(int hz, string shape)
    {
        var run = new Run(shape, dt: 1.0 / hz);
        var how = run.Reaches();
        var (effect, feet) = how.Dust!.Value;
        List<double> at = [];
        for (var into = 0.0; into < 3; into += SaddleTick.Moved(run.Dt))
        {
            for (var n = at.Count; n < run.World.Bursts.Count; n++) at.Add(into);
            run.Step();
        }
        Assert.True(run.Flight.Perched);
        Assert.Equal([effect, effect, effect, effect], run.World.Bursts);
        foreach (var (moment, seen) in feet.Zip(at)) Assert.InRange(seen, moment - 0.06, moment + 0.11);
        var grip = run.Flight.CaughtLip!.Value;
        Assert.All(run.World.BurstsAt, one => Assert.Equal(-1, Math.Cos(Flying.Radians(one.Yaw)), 1e-3));
        // Left and right on the edge, then left and right on the face below it.
        Assert.Equal([-1, 1, -1, 1], run.World.BurstsAt.Select(one => Math.Sign(one.At.X - grip.X)));
        Assert.All(run.World.BurstsAt.Take(2), one => Assert.True(Math.Abs(one.At.Y - grip.Y) < 0.05 && Math.Abs(one.At.Z - grip.Z) < 0.05, $"{one.At} beside {grip}"));
        Assert.All(run.World.BurstsAt.Skip(2), one => Assert.InRange(one.At.Y - grip.Y, -2, -1));
    }

    [Fact]
    public void NoSecondTryBeforeItHasCircledBack()
    {
        var run = new Run();
        var miss = run.Reaches().Miss!;
        run.Cliff.Gone = true;
        run.Until(() => run.Flight.Picture.State == miss.Clip, -1, Sprint);
        run.Cliff.Gone = false;
        run.Until(() => !run.Flight.Catching);
        // Its rider lets go of the brake, comes back and brakes again before the clip is over.
        var since = miss.Free;
        for (var i = 0; i < 6; i++, since += run.Dt) run.Step();
        for (; since < miss.Seconds - 0.1; since += run.Dt)
        {
            run.Step(-1, Sprint);
            Assert.False(run.Flight.Catching, $"after {since:0.00} s");
        }
        for (var i = 0; i < 60 && !run.Flight.Catching; i++) run.Step(-1, Sprint);
        Assert.True(run.Flight.Catching);
    }

    [Theory]
    [InlineData("before the reach")]
    [InlineData("nobody answers")]
    [InlineData("switched off")]
    public void ItDoesNotThrowItselfBackFromALedgeItNeverReachedFor(string why)
    {
        var run = new Run();
        var how = why == "before the reach" ? run.Ride.Horse.Mount.Perches! : run.Reaches();
        for (var i = 0; i < 25 && !run.Flight.Catching; i++) run.Step(-1, Sprint);
        Assert.True(run.Flight.Catching);
        if (why == "before the reach") run.Cliff.Gone = true;
        else if (why == "nobody answers") run.Cliff.Unknown = true;
        else run.World.Rules.Perching = false;
        for (var i = 0; i < 150; i++)
        {
            run.Step(-1, Sprint);
            Assert.NotEqual(how.Miss!.Clip, run.Flight.Picture.State);
        }
        Assert.False(run.Flight.Catching);
        Assert.True(run.Flight.Up);
    }

    [Fact]
    public void ABeatTheyAskForComesBeforeTheRestOfTheClip()
    {
        var run = new Run();
        var miss = run.Reaches().Miss!;
        run.Cliff.Gone = true;
        run.Until(() => run.Flight.Picture.State == miss.Clip, -1, Sprint);
        run.Until(() => !run.Flight.Catching);
        run.Step();
        Assert.Equal(miss.Clip, run.Flight.Picture.State);
        run.Step(held: Jump);
        for (var i = 0; i < 3; i++) run.Step(held: Jump);
        Assert.NotEqual(miss.Clip, run.Flight.Picture.State);
    }

    [Fact]
    public void JumpSpringsUpAndBackThenHandsTheReinsBack()
    {
        var run = new Run();
        run.Catch();
        var start = run.Sky.Now;
        run.Step(held: Jump);
        for (var i = 0; i < 60; i++) run.Step();
        Assert.False(run.Flight.Catching);
        Assert.True(run.Flight.Up);
        Assert.True(run.Sky.Now.Y > start.Y + 1);
        Assert.True(run.Sky.Now.Z < start.Z - 2);
        Assert.True(run.Sky.Orders[^1].Velocity.Y > 0);
        Assert.Equal(0, run.Sky.Drops);
    }

    [Theory]
    [InlineData("forward")]
    [InlineData("sneak")]
    [InlineData("off")]
    [InlineData("command")]
    public void OnlyTheConfirmedShelfTakesTheRider(string action)
    {
        var run = new Run();
        run.Catch();
        run.World.CanMoveRiders = true;
        if (action == "command") Assert.True(run.Saddle.Dismount(Rider).Ok);
        else if (action == "forward") run.Step(1);
        else run.Step(held: action == "sneak" ? Sneak : Sneak | Jump);
        for (var i = 0; i < 180 && run.Flight.Up; i++)
        {
            Assert.NotEmpty(run.Saddle.Rides);
            run.Step();
        }
        Assert.True(run.Sky.Place == AirPlace.Ground, $"{run.Sky.Now}, calls {run.Sky.TouchDowns}, {string.Join(" ", run.World.Notes)}");
        Assert.Equal(1, run.Sky.TouchDowns);
        Assert.Equal(0, run.Sky.Drops);
        Assert.Equal(0, run.World.LetGoCalls);
        Assert.InRange(run.Sky.Now.Z, 1.45, 1.55);
        // Off the back of an animal that stands they get as anywhere else, and not out of the saddle at once.
        Assert.Single(run.Saddle.Rides);
        Assert.Empty(run.World.Shown);
        for (var i = 0; i < 240; i++) run.Step();
        Assert.Equal(action == "forward" ? 0 : 1, run.World.Shown.Count);
        Assert.Equal(action == "forward", run.Saddle.Rides.Any());
    }

    [Fact]
    public void OnANarrowShelfWaitForBothBootsToArriveBeforeLettingGo()
    {
        var run = new Run("narrow");
        run.Catch();
        run.World.CanMoveRiders = true;
        run.World.MoveTakes = 2;
        run.Step(held: Sneak | Jump);
        for (var i = 0; i < 160 && run.Saddle.Rides.Any(); i++) run.Step();
        Assert.Empty(run.Saddle.Rides);
        Assert.Equal(0, run.Sky.TouchDowns);
        Assert.Equal(1, run.World.LetGoCalls);
        var place = run.World.Riding[Rider];
        var attitude = run.Sky.Orders[^1].Attitude!.Value;
        var feet = WallSense.Add(run.Sky.Now, Vector3.Transform(place.Position, attitude));
        Assert.InRange(feet.Z, 0.46, 0.54);
        Assert.InRange(Math.Abs(feet.Y), 0, 0.04);
        Assert.True(Vector3.Transform(Vector3.UnitY, attitude * place.Orientation).Y > 0.999);
    }

    [Theory]
    [InlineData("seat")]
    [InlineData("blocked")]
    [InlineData("narrow")]
    [InlineData("wide")]
    public void ARefusalOrLostFootingDuringTheExitKeepsTheSeat(string why)
    {
        var run = new Run(why == "wide" ? "sharp" : "narrow");
        run.Catch();
        run.World.CanMoveRiders = true;
        run.Step(held: Sneak);
        for (var i = 0; i < 24; i++) run.Step();
        if (why == "seat") run.World.MoveRefusal = MoveAnswer.Never;
        else if (why == "blocked") run.World.Standing = _ => Probe.No;
        else run.Cliff.Gone = true;
        for (var i = 0; i < 180; i++) run.Step();
        Assert.Equal(0, run.Sky.TouchDowns);
        Assert.Equal(0, run.World.LetGoCalls);
        Assert.NotEmpty(run.Saddle.Rides);
        Assert.True(run.Flight.Up);
        Assert.Equal(why is "seat" or "blocked", run.Flight.Perched);
    }

    [Fact]
    public void ABlockedClimbAndAMissingLedgeNeverEjectTheRider()
    {
        var run = new Run("narrow");
        run.Catch();
        for (var i = 0; i < 60; i++) run.Step(1);
        Assert.True(run.Flight.Perched);
        run.Cliff.Gone = true;
        run.Step(held: Sneak);
        for (var i = 0; i < 70; i++) run.Step();
        Assert.False(run.Flight.Catching);
        Assert.True(run.Flight.Up);
        Assert.NotEmpty(run.Saddle.Rides);
        Assert.Equal(0, run.World.LetGoCalls);
    }

    [Fact]
    public void TheNestUsesTheSameGripAndKeepsItAcrossTheWin()
    {
        var run = new Run("snow");
        run.Flight.Goes(_ => new(new(-1, 0, true, false, false, 0, 0, 0), false, false, null));
        run.Catch();
        var lip = run.Flight.CaughtLip;
        run.Flight.Goes(null, run.World.Input.Current);
        for (var i = 0; i < 30; i++) run.Step();
        Assert.Equal(lip, run.Flight.CaughtLip);
    }

    [Fact]
    public void NoRaysWithoutBrakingOrWithoutThePartAndNoneWhenSwitchedOff()
    {
        var run = new Run();
        for (var i = 0; i < 8; i++) run.Step();
        run.World.Rules.Perching = false;
        for (var i = 0; i < 8; i++) run.Step(-1, Sprint);
        Assert.Equal(0, run.Cliff.Rays);
        var other = new Run(coat: "pegasus");
        for (var i = 0; i < 20; i++) other.Step(-1, Sprint);
        Assert.Equal(0, other.Cliff.Rays);
        Assert.False(other.Flight.Catching);
        Assert.True(other.Flight.Wings.Hovers);
    }

    [Theory]
    [InlineData("creature")]
    [InlineData("water")]
    [InlineData("roof")]
    [InlineData("face")]
    [InlineData("slope")]
    [InlineData("flat")]
    public void MissesKeepTheHover(string shape)
    {
        var run = new Run(shape, speed: 4);
        if (shape == "creature")
        {
            run.Cliff.Gone = true;
            run.Sky.Wall(0, -5.4, 180, alive: true);
        }
        if (shape == "water")
        {
            // FakeSky.GroundAt is the surface of the water. Bed stays at -20 outside and 0 on the flooded shelf.
            run.Sky.GroundAt = p => p.Z < -1 ? -20 : 1;
            run.World.Lake = p => p.Z < -1 ? 0 : p.Z < 0 ? 21 : 1;
        }
        for (var i = 0; i < 90; i++) run.Step(-1, Sprint);
        Assert.False(run.Flight.Catching);
        Assert.True(run.Flight.Wings.Hovers);
    }
}
