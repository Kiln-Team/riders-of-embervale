// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A horse in the water: it wades where it can stand, swims where it can't, and does nothing there that needs the ground.</summary>
public sealed class WaterTests : IDisposable
{
    private static Reins Reins => Mounts.Default.Reins;

    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Horse = new(2048);

    private readonly Moments _moments = new();
    public void Dispose() => _moments.Dispose();

    // ------------------------------------------------------------------------------------------------------- its handling

    /// <summary>The reins of a horse in so much water, with a body that does what it is told.</summary>
    private sealed class Reined
    {
        private readonly Handling _horse = new(Mounts.Default.Reins);
        private ulong _step = 10;
        private double _speed, _yaw;
        internal double Water;
        internal bool Swims, Winded;
        internal RiderStance Stance;
        internal readonly List<(double Speed, double Turn, HandlingOrder Order)> Ride = [];

        internal Reined(double speed = 0) => _horse.Take(0, _speed = speed, _step);

        internal double Pace => _horse.Pace;

        internal void Go(double seconds, float forward = 0, float side = 0, bool sprint = false, bool jump = false)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                _step++;
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump,
                    _step, _step, new Vector2(side, forward), Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, jump && i == 0 ? PlayerInputButtons.Jump : 0, 0);
                var order = _horse.Step(new HandlingStep(Dt, keys, Stance, _speed, _yaw, false, false, Winded: Winded, Water: Water, Swims: Swims));
                Ride.Add((_horse.Pace, _horse.Turn, order));
                (_speed, _yaw) = (order.Speed, _horse.Heading);
            }
        }

        internal double Metres(int from) => Ride.Skip(from).Sum(r => r.Speed * Dt);
        /// <summary>The most speed it lost in a second's time, taken step by step.</summary>
        internal double Hardest(int from) => Ride.Skip(from).Zip(Ride.Skip(from + 1), (a, b) => (a.Speed - b.Speed) / Dt).Max();
    }

    [Theory]
    [InlineData(0.0, 12.0)]
    [InlineData(0.4, 12.0)]        // to its knees
    [InlineData(0.75, 7.2)]
    [InlineData(1.1, 2.4)]         // to its belly
    [InlineData(1.7, 2.4)]
    public void TheDeeperItWadesTheSlowerItGoes(double water, double speed)
    {
        var horse = new Reined { Water = water };
        horse.Go(5, 1, sprint: true);
        Assert.Equal(speed, horse.Pace, 0.05);
    }

    [Fact]
    public void AWalkIsAWalkInAnyWater()
    {
        foreach (var water in new[] { 0, 0.6, 1.2, 1.8 })
        {
            var horse = new Reined { Water = water, Stance = RiderStance.Walks };
            horse.Go(3, 1);
            Assert.Equal(Reins.Walk, horse.Pace, 0.05);
        }
    }

    /// <summary>With the keys held or let go: water asks nobody.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void OutOfAGallopTheWaterTakesItsSpeed(float forward)
    {
        var horse = new Reined(Reins.Gallop) { Water = 1.1 };
        horse.Go(0.9, forward, sprint: true);
        Assert.InRange(horse.Pace, 0, Reins.Swim);
        Assert.InRange(horse.Hardest(0), 6, Reins.Drag + 0.01);
        horse.Go(1, 1, sprint: true);
        Assert.Equal(Reins.Walk, horse.Pace, 0.05);
    }

    [Theory]
    [InlineData(1, true, false, 3.8)]
    [InlineData(1, false, false, 3.8)]
    [InlineData(0.3f, false, false, 2.4)]
    [InlineData(1, true, true, 2.4)]        // out of breath
    public void ItSwimsSlowerThanItTrots(float push, bool sprint, bool winded, double speed)
    {
        Assert.True(Reins.Swim < Reins.Trot);
        var horse = new Reined { Water = 1.85, Swims = true, Winded = winded };
        horse.Go(4, push, sprint: sprint);
        Assert.Equal(speed, horse.Pace, 0.05);
    }

    [Fact]
    public void LetGoItGlidesAndPulledUpItLiesStillSooner()
    {
        double Until(float stick)
        {
            var horse = new Reined(Reins.Swim) { Water = 1.85, Swims = true };
            horse.Go(0.5, 1);
            var from = horse.Ride.Count;
            horse.Go(4, stick);
            Assert.Equal(0, horse.Pace);
            Assert.All(horse.Ride, r => Assert.True(r.Speed >= 0, "no horse swims backwards"));
            return horse.Metres(from);
        }
        Assert.InRange(Until(0), 3, 4.5);
        Assert.InRange(Until(-1), 1, 2);
    }

    [Fact]
    public void InDeepWaterItNeitherJumpsNorStepsAside()
    {
        var horse = new Reined { Water = 1.85, Swims = true, Stance = RiderStance.Guards };
        horse.Go(0.5, jump: true);
        Assert.Equal(0, horse.Pace);
        horse.Go(1, 1);
        horse.Go(1, 1, jump: true);
        horse.Go(1, side: 1);
        Assert.DoesNotContain(horse.Ride, r => r.Order.Jump);
        Assert.All(horse.Ride.Where(r => r.Order.Move != Vector2.Zero), r => Assert.True(Vector2.Dot(r.Order.Move, r.Order.Look) > 0.999f, "it goes where it looks"));
    }

    /// <summary>While its hooves are on the ground it can still leap at a bank.</summary>
    [Fact]
    public void WadingItCanJump()
    {
        var horse = new Reined { Water = 1.4 };
        horse.Go(1, 1, jump: true);
        Assert.Contains(horse.Ride, r => r.Order.Jump);
    }

    [Fact]
    public void ItTurnsWideInDeepWater()
    {
        var horse = new Reined { Water = 1.85, Swims = true };
        horse.Go(3, side: 1);
        Assert.Equal(Reins.SwimTurn, horse.Ride[^1].Turn, 0.5);
        horse.Go(3, 1, 1);
        Assert.Equal(Reins.SwimTurn, horse.Ride[^1].Turn, 0.5);
        Assert.True(Reins.SwimTurn < Reins.TurnRate(Reins.Swim));
    }

    [Fact]
    public void WhereTheGroundRisesItWalksOutWithoutAJerk()
    {
        var horse = new Reined(Reins.Swim) { Water = 1.85, Swims = true };
        horse.Go(1, 1);
        var from = horse.Ride.Count;
        horse.Swims = false;
        for (horse.Water = 1.75; horse.Water > 0; horse.Water -= 0.01) horse.Go(Dt, 1);
        horse.Go(2, 1);
        Assert.InRange(horse.Hardest(from), 0, Reins.Settle + 0.01);
        Assert.Equal(Reins.Canter, horse.Pace, 0.05);
    }

    // ----------------------------------------------------------------------------------------------------------- its legs

    private static List<Legs> Shown(HorseLegs legs, double seconds, double pace, double water, bool swims = false, double bend = 0, List<int>? looks = null)
    {
        List<Legs> seen = [];
        for (var t = 0.0; t < seconds; t += Dt)
        {
            var now = legs.Step(new LegsStep(Dt, pace, 0, JumpWatch.Moment.None, false, 0, bend, water, swims));
            if (seen.Count == 0 || seen[^1] != now) seen.Add(now);
            looks?.Add(legs.Looks);
        }
        return seen;
    }

    [Fact]
    public void UpToItsBellyItWalksWithItsHeadUpAndBackwardsAsEver()
    {
        var legs = new HorseLegs(Mounts.Default);
        Assert.Equal([Legs.Walk], Shown(legs, 2.5, 2.4, 0.8));                         // to the middle of a stride
        Assert.Equal([Legs.Walk, Legs.Wade], Shown(legs, 3, 2.4, 1.2));
        Assert.Equal(HorseGait.Walk, legs.Gait);
        // At the edge it doesn't go to and fro.
        Assert.Equal([Legs.Wade], Shown(legs, 3, 2.4, 1.05));
        Assert.Equal([Legs.Wade, Legs.Walk], Shown(legs, 3, 2.4, 0.95));
        Assert.Equal(Legs.Stand, Shown(legs, 2, 0, 1.5)[^1]);
        Assert.Equal(Legs.Walk, Shown(legs, 2, -1.2, 1.5)[^1]);
        Assert.Equal(HorseGait.Backing, legs.Gait);
    }

    /// <summary>Walk and wade have the same steps: they change where both begin, or the legs would cross.</summary>
    [Fact]
    public void FromAWalkItGoesOverInStep()
    {
        for (var more = 0; more < 10; more++)
        {
            var legs = new HorseLegs(Mounts.Default);
            Shown(legs, 0.5, 2.4, 0);
            var steps = 0;
            for (var i = 0; i < (int)((1.05 + more * 0.1) / Dt); i++) legs.Step(new LegsStep(Dt, 2.4, 0, JumpWatch.Moment.None, false, 0));
            var walked = 0.5 + Math.Floor((1.05 + more * 0.1) / Dt) * Dt;
            while (legs.Step(new LegsStep(Dt, 2.4, 0, JumpWatch.Moment.None, false, 0, Water: 1.3)) != Legs.Wade) steps++;
            Assert.InRange(steps * Dt, 0, 1.02);
            Assert.InRange(Math.Abs(Math.IEEERemainder(walked + steps * Dt, HorseClips.StrideOf(Legs.Walk)!.Value)), 0, 0.09);
        }
    }

    [Fact]
    public void WhateverItDidAfloatItSwimsAndOnTheSpotItTreadsWater()
    {
        foreach (var before in new[] { JumpWatch.Moment.TookOff, JumpWatch.Moment.Fell, JumpWatch.Moment.None })
        {
            var legs = new HorseLegs(Mounts.Default);
            Shown(legs, 2, 11, 0);
            legs.Step(new LegsStep(Dt, 11, 0, before, before != JumpWatch.Moment.None, 0));
            Assert.Equal([Legs.Swim], Shown(legs, 1, 6, 1.85, swims: true));
            Assert.Equal(HorseGait.Swimming, legs.Gait);
        }
        var still = new HorseLegs(Mounts.Default);
        Assert.Equal([Legs.Tread], Shown(still, 1, 0, 1.85, swims: true));
        Assert.Equal([Legs.Tread], Shown(still, 1, 0.7, 1.85, swims: true));
        Assert.Equal([Legs.Swim], Shown(still, 1, 0.9, 1.85, swims: true));
        Assert.Equal([Legs.Swim], Shown(still, 1, 0.6, 1.85, swims: true));
        Assert.Equal([Legs.Tread], Shown(still, 1, 0.4, 1.85, swims: true));
        Assert.Equal(HorseGait.Swimming, still.Gait);
        // The ground is there again.
        Assert.Equal(Legs.Wade, Shown(still, 1, 2, 1.7)[^1]);
        Assert.Equal(Legs.Stand, Shown(still, 2, 0, 1.7)[^1]);
    }

    [Fact]
    public void ItsRiderLooksIntoATurnInTheWaterToo()
    {
        var legs = new HorseLegs(Mounts.Default);
        List<int> looks = [];
        Shown(legs, 3, 3.8, 1.85, swims: true, bend: 0.9, looks: looks);
        Assert.Equal(1, looks[^1]);
        Shown(legs, 1, 0, 1.85, swims: true, bend: 0.9, looks: looks);
        Assert.Equal(0, looks[^1]);
    }

    [Fact]
    public void TheSolverOfItsHoovesRestsWhileItSwims()
    {
        Assert.True(HorseSprings.InTheAir(HorseClips.IdOf(Legs.Swim)) && HorseSprings.InTheAir(HorseClips.IdOf(Legs.Tread)));
        Assert.False(HorseSprings.InTheAir(HorseClips.IdOf(Legs.Wade)));
        Assert.Equal(Enum.GetValues<Legs>().Length, Enum.GetValues<Legs>().Select(HorseClips.IdOf).Distinct().Count());
    }

    // ---------------------------------------------------------------------------------------------------------- its rider

    [Fact]
    public void TheRiderSitsInTheWaterAsTheHorseLies()
    {
        static string Pose(HorseGait gait, RiderAct act, Func<string, bool>? live = null) => RiderPose.For(gait, act, live ?? (_ => true));
        Assert.Equal(RiderPose.Swim, Pose(HorseGait.Swimming, RiderAct.None));
        Assert.Equal(RiderPose.Tread, Pose(HorseGait.Swimming, RiderAct.Tread));
        Assert.Equal(RiderPose.Swim + RiderPose.ToTheLeft, Pose(HorseGait.Swimming, RiderAct.Left));
        Assert.Equal(RiderPose.Swim + RiderPose.ToTheRight, Pose(HorseGait.Swimming, RiderAct.Right));
        Assert.Equal(RiderPose.Sit, Pose(HorseGait.Swimming, RiderAct.Tread, _ => false));
        Assert.Equal([RiderPose.Swim, RiderPose.Swim + RiderPose.ToTheLeft, RiderPose.Swim + RiderPose.ToTheRight, RiderPose.Tread],
            RiderPose.Clips.Select(c => c.Name).Where(RiderPose.Floats));
    }

    [Fact]
    public void SwimmingTheyAimFromTheSeatOfAHorseThatStands()
    {
        var aim = new AimSeat();
        aim.Step(new(.03, RiderPose.Swim, AimArms.None, 0, 0));
        Assert.Null(aim.Body);
        aim.Step(new(.03, RiderPose.Swim, AimArms.Bow, 0, 0));
        Assert.Equal((AimSeat.Seats, AimSeat.Hold(AimArms.Bow, 0, 0)), (aim.Body, aim.Held));
        aim.Step(new(.03, RiderPose.Tread, AimArms.Bow, 0, 0));
        Assert.Equal(AimSeat.Seats, aim.Body);
        aim.Step(new(.03, RiderPose.Tread, AimArms.None, 0, 0));
        Assert.Null(aim.Body);
    }

    /// <summary>A blow or a guard lies over the riding clip from the waist up, over the one in the water too: they stay in it, and only turn to where they look.</summary>
    [Fact]
    public void SwimmingTheyStrikeAndWardOffOverTheirClipInTheWater()
    {
        foreach (var (pose, _) in RiderPose.Clips.Where(c => RiderPose.Floats(c.Name)))
            foreach (var arms in Enum.GetValues<AimArms>().Where(a => a.Swing()))
            {
                var aim = new AimSeat();
                aim.Step(new(.03, pose, arms, 85, 0));
                Assert.Null(aim.Body);
                Assert.Null(aim.Held);
                Assert.Equal(AimSeat.Turn(90), aim.Turned);
            }
    }

    // ------------------------------------------------------------------------------------------------------- a whole ride

    /// <summary>A lake across the way: the bed goes down from <paramref name="from"/> metres ahead, a metre each <paramref name="slope"/>, and up again before <paramref name="to"/>.</summary>
    private static Func<WorldPosition, double> Lake(double from, double to, double slope) => at => Math.Clamp(Math.Min(at.Z - from, to - at.Z) / slope, 0, 2.4);

    private sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Horse, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCoordinator Saddle;
        private ulong _step;

        internal Outing(string livery = Liveries.Default)
        {
            World.Characters[Rider] = Owner;
            World.Places[Horse] = new(0, 0, 0);
            World.SetHealth(Horse, 500, 500);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            Saddle.Offer(new HorseBody(Horse, Owner, default, livery));
        }

        internal Outing Up()
        {
            World.Press(Rider, Horse);
            World.SeatAll();
            Go(0.6);
            return this;
        }

        internal FakeView View => World.Views[^1];
        internal double Z => World.Places[Horse].Z;

        internal void Go(double seconds, float forward = 0, PlayerInputButtons press = 0, bool sprint = false, Func<bool>? until = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                var pressed = i == 0 ? press : 0;
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                    new Vector2(0, forward), Vector3.UnitZ, press | (sprint ? PlayerInputButtons.Sprint : 0), pressed, 0);
                World.Obey(Horse, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
            }
        }
    }

    [Fact]
    public void ThroughALakeItWadesSwimsAndWalksOut()
    {
        var ride = new Outing { World = { Lake = Lake(20, 70, 5) } }.Up();
        ride.Go(40, 1, sprint: true, until: () => ride.Z > 90);
        Assert.True(ride.Z > 90, "it comes out on the other side");
        var seen = ride.World.Shows;
        Assert.Equal([Legs.Wade, Legs.Swim, Legs.Wade], seen.Where(l => l is Legs.Wade or Legs.Swim or Legs.Tread));
        Assert.Equal(Legs.Gallop, seen[^1]);
        Assert.Contains("Swimming", _moments.Names);
        Assert.DoesNotContain("Landed", _moments.Names);
        Assert.DoesNotContain("Airborne", _moments.Names);
        Assert.Contains((HorseGait.Swimming, RiderAct.None), ride.View.Shown);
    }

    [Fact]
    public void LetGoInTheMiddleItTreadsWaterAndItsRiderWithIt()
    {
        var ride = new Outing { World = { Lake = Lake(10, 1000, 2) } }.Up();
        ride.Go(8, 1);
        Assert.Equal(Legs.Swim, ride.World.Shows[^1]);
        ride.Go(4);
        Assert.Equal(Legs.Tread, ride.World.Shows[^1]);
        Assert.Equal((HorseGait.Swimming, RiderAct.Tread), ride.View.Shown[^1]);
        Assert.Equal(1, ride.Saddle.RideCount);
    }

    /// <summary>The game takes a horse up at 1.85 m and sets it down right below. Over a bed that goes up and down there it doesn't change its looks with every step.</summary>
    [Fact]
    public void OverAnUnevenBedItSwimsUntilItReallyStands()
    {
        var ride = new Outing { World = { Lake = at => at.Z < 8 ? at.Z / 4 : at.Z < 40 ? (int)(at.Z * 3) % 2 == 0 ? 2 : 1.75 : 1.5 } }.Up();
        ride.Go(20, 1, until: () => ride.Z > 38);
        Assert.Equal([Legs.Wade, Legs.Swim], ride.World.Shows.Where(l => l is Legs.Wade or Legs.Swim or Legs.Tread));
        Assert.Single(_moments.Names, "Swimming");
        ride.Go(5, 1, until: () => ride.Z > 44);
        Assert.Equal(Legs.Wade, ride.World.Shows[^1]);
    }

    /// <summary>The world answers only so many questions in a step.</summary>
    [Fact]
    public void WhereNobodySaysHowDeepItIsTheLastDepthCountsForAMoment()
    {
        var ride = new Outing { World = { Lake = at => Math.Min(1.3, at.Z / 4) } }.Up();
        ride.Go(6, 1, sprint: true);
        Assert.Equal(Reins.Walk, ride.World.Driven[^1].Speed, 0.05);
        ride.World.SaysDepth = false;
        ride.Go(0.8, 1, sprint: true);
        Assert.Equal(Reins.Walk, ride.World.Driven[^1].Speed, 0.05);
        ride.Go(3, 1, sprint: true);
        Assert.InRange(ride.World.Driven[^1].Speed, Reins.Canter, Reins.Gallop);
    }

    /// <summary>A jump off a bank ends in the water: nothing lands there, and nothing jumps out of it.</summary>
    [Fact]
    public void AJumpIntoTheWaterIsNoLandingAndOutOfItThereIsNone()
    {
        var ride = new Outing { World = { Lake = at => at.Z > 22 ? 5 : 0 } }.Up();
        ride.Go(10, 1, sprint: true, until: () => ride.Z > 17);
        ride.Go(2.5, 1, press: PlayerInputButtons.Jump, sprint: true);
        Assert.Equal(["Jumped", "Airborne", "Swimming"], _moments.Names.SkipWhile(n => n != "Jumped"));
        Assert.Equal([Legs.Gallop, Legs.Leap, Legs.Swim], ride.World.Shows.TakeLast(3));
        Assert.Equal(-FakeWorld.FloatsFrom, ride.World.Places[Horse].Y);
        ride.Go(1, 1, press: PlayerInputButtons.Jump);
        ride.Go(2);
        ride.Go(1, press: PlayerInputButtons.Jump);
        Assert.Single(_moments.Names, "Jumped");
        Assert.Equal(-FakeWorld.FloatsFrom, ride.World.Places[Horse].Y);
    }

    [Fact]
    public void InDeepWaterTheirRiderGetsOffAndNobodyGetsOn()
    {
        var ride = new Outing { World = { Lake = Lake(5, 1000, 2) } }.Up();
        Assert.False(ride.World.Prompts.ContainsKey(Horse));
        ride.Go(6, 1);
        ride.Go(4, press: PlayerInputButtons.Sneak);
        Assert.Equal(0, ride.Saddle.RideCount);
        Assert.Equal(0, ride.World.Held);
        ride.Go(0.5);
        Assert.False(ride.World.Prompts.ContainsKey(Horse));
        Assert.Equal([Horse], ride.World.Slowed);
        Assert.Equal("ride/not-now", ride.Saddle.Mount(Rider, Horse).Key);

        ride.World.Lake = _ => 0;
        ride.Go(0.7);
        Assert.True(ride.World.Prompts.ContainsKey(Horse));
        ride.Up();
        Assert.Equal(1, ride.Saddle.RideCount);
        Assert.False(ride.World.Prompts.ContainsKey(Horse));
    }

    /// <summary>The prompt goes when it begins to float, and is not given back to a horse that somebody rides. With nobody on it it swims as fast as with a rider, no faster.</summary>
    [Fact]
    public void AHorseThatFloatsHasNoPromptAndKeepsToTheSpeedOfTheWater()
    {
        var herd = new Outing();
        Assert.True(herd.World.Prompts.ContainsKey(Horse));
        herd.World.Afloat.Add(Horse);
        herd.Go(0.3);
        Assert.False(herd.World.Prompts.ContainsKey(Horse));
        Assert.Equal([Horse], herd.World.Slowed);
        herd.World.Afloat.Clear();
        herd.Go(0.7);
        Assert.True(herd.World.Prompts.ContainsKey(Horse));
        Assert.Empty(herd.World.Slowed);
        herd.Up();
        herd.World.Afloat.Add(Horse);
        herd.Go(0.3);
        Assert.Empty(herd.World.Slowed);
        herd.World.Afloat.Clear();
        herd.Go(0.7);
        Assert.False(herd.World.Prompts.ContainsKey(Horse));
    }

    [Fact]
    public void AtTheEdgeOfTheDeepItsPromptDoesNotComeAndGo()
    {
        var herd = new Outing();
        for (var i = 0; i < 10; i++)
        {
            herd.World.Afloat.Add(Horse);
            herd.Go(0.2);
            herd.World.Afloat.Clear();
            herd.Go(0.3);
            Assert.False(herd.World.Prompts.ContainsKey(Horse));
            Assert.Equal([Horse], herd.World.Slowed);
        }
    }

    /// <summary>Whatever takes a horse away while it floats: nothing of ours stays on it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHorseThatGoesWhileItFloatsKeepsNoSlowedSpeed(bool reset)
    {
        var herd = new Outing();
        herd.World.Afloat.Add(Horse);
        herd.Go(0.3);
        Assert.Equal([Horse], herd.World.Slowed);
        if (reset) herd.Saddle.Reset();
        else herd.Saddle.Withdraw(Horse);
        Assert.Empty(herd.World.Slowed);
        herd.Go(0.3);
        Assert.Empty(herd.World.Slowed);
    }

    [Fact]
    public async Task ACalledHorseThatHasToSwimGallopsNoLonger()
    {
        var world = new FakeWorld();
        var herd = new Herd(world, world, world, world, world, world, world, null!);
        world.Herd = herd;
        world.Characters[Rider] = Owner;
        world.Places[Rider] = new(0, 0, 0);
        world.SetHealth(Horse, 500, 500);
        var coming = herd.Arrival.Expect(Rider, "bay", null);
        herd.Arrival.Tick(HorseEvents.ArrivalLead);
        Assert.True(await coming);
        herd.Saddle.Offer(new HorseBody(Horse, Owner, default, "bay"));
        herd.Arrival.Made(Horse, "bay", new(2, 0, 0));
        ulong step = 0;
        void Go(int steps)
        {
            for (var i = 0; i < steps; i++)
            {
                herd.Saddle.Tick(new SaddleTick(++step, Dt));
                herd.Arrival.Tick(Dt);
            }
        }
        Go(20);
        Assert.True(herd.Arrival.Comes(Horse));
        world.Afloat.Add(Horse);
        Go(SaddleCoordinator.FloatsEvery);
        Assert.False(herd.Arrival.Comes(Horse));
        Assert.True(world.Hurries[0].Disposed);
        Assert.Equal([Horse], world.Slowed);
    }

    /// <summary>A horse that comes when it is called has other speeds for a while. That says nothing of the game, and those are not the ones to give back to it.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(1.6, true)]
    [InlineData(0.5, true)]
    public void AHurriedHorseIsKnownByItsThreeSpeeds(double factor, bool hurried)
    {
        Assert.Equal(hurried, HorseReins.IsHurried(Reins, new Vector3((float)Reins.Walk, (float)Reins.Canter, (float)Reins.Gallop) * (float)factor));
        Assert.False(HorseReins.IsHurried(Reins, new Vector3((float)Reins.Walk, (float)Reins.Swim, (float)Reins.Swim) * (float)factor));
        Assert.False(HorseReins.IsHurried(Reins, default));
    }

    /// <summary>A body that has just come into the world may have no speeds yet: it is asked again, and no other horse goes by it.</summary>
    [Fact]
    public void OnlyABodyWithAHorsesOwnSpeedsIsSteeredByThem()
    {
        Assert.True(HorseReins.AreOwn(Reins, new((float)Reins.Walk, (float)Reins.Canter, (float)Reins.Gallop)));
        Assert.False(HorseReins.AreOwn(Reins, default));
        Assert.False(HorseReins.AreOwn(Reins, new((float)Reins.Walk, (float)Reins.Swim, (float)Reins.Swim)));
    }

    /// <summary>A tap on Jump does nothing in deep water. Held, it takes one with wings out of it, and nobody else.</summary>
    [Theory]
    [InlineData("pegasus", 1)]
    [InlineData("bay", 0)]
    public void OnlyWingsLeaveDeepWater(string livery, int leaves)
    {
        var world = new FakeWorld { SeatBody = Horse, CanDrive = true, KnowsFeet = true };
        var sky = new FakeSky(world, Horse);
        world.Sky = sky;
        world.Characters[Rider] = Owner;
        world.Places[Horse] = new(0, 0, 0);
        world.SetHealth(Horse, 500, 500);
        var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!) { WindOf = _ => null };
        saddle.Offer(new HorseBody(Horse, Owner, default, livery));
        world.Press(Rider, Horse);
        world.SeatAll();
        ulong step = 0;
        void Go(double seconds, bool jump)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                step++;
                world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, step, step, Vector2.Zero, Vector3.UnitZ,
                    jump ? PlayerInputButtons.Jump : 0, jump && i == 0 ? PlayerInputButtons.Jump : 0, 0);
                if (sky.Has) sky.Step(Dt);
                else world.Obey(Horse, Dt);
                saddle.Tick(new SaddleTick(step, Dt));
                world.StepMoves();
            }
        }
        Go(0.6, false);
        world.Afloat.Add(Horse);
        Go(0.1, true);
        Go(0.5, false);
        Assert.Equal(0, sky.TakeOffs);
        Assert.DoesNotContain("Jumped", _moments.Names);
        Go(1, true);
        Assert.Equal(leaves, sky.TakeOffs);
        Assert.Equal(leaves, _moments.Names.Count(n => n == "Jumped"));
    }

    // ------------------------------------------------------------------------------------------------------- left to itself

    [Fact]
    public void AfloatItDoesNothingOfItselfAndWadingItDoesNotGraze()
    {
        var world = new FakeWorld();
        world.Places[Horse] = new(0, 0, 0);
        world.Afloat.Add(Horse);
        var manners = new HorseManners(world, new Random(7));
        manners.Add(new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay"));
        ulong step = 0;
        void Go(double seconds)
        {
            for (var t = 0.0; t < seconds; t += 1 / 30.0) manners.Tick(new SaddleTick(++step, 1 / 30.0));
        }
        Go(120);
        Assert.Empty(world.Manners);
        world.Afloat.Clear();
        world.Lake = _ => 0.8;
        world.Places[Horse] = new(0, -0.8, 0);
        Go(200);
        Assert.Equal([HorseClips.Look], world.Manners.Select(m => m.Name).Distinct());
    }

    [Fact]
    public void AfloatItDoesNotKickOfItself()
    {
        var world = new FakeWorld();
        EntityId foe = new(4096), behind = new(4097);
        world.Characters[Rider] = Owner;
        world.Places[Rider] = new(3, 0, 0);
        world.Places[Horse] = new(0, 0, 0);
        world.SetHealth(Horse, 100);
        (world.Places[foe], world.Places[behind]) = (new(0, 0, 2), new(0, 0, -2.4));
        world.Enemies.UnionWith([foe, behind]);
        var guard = new HorseGuard(world, world, null!);
        guard.Add(new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay"));
        guard.Tick(1);
        guard.Seen(Rider, foe, 10, false);
        world.Afloat.Add(Horse);
        for (var i = 0; i < 90; i++) guard.Tick(1 / 30.0);
        Assert.Empty(world.Clips);
        // Whoever swims has let go of the fight. Ashore again it joins in with the next hit.
        world.Afloat.Clear();
        for (var i = 0; i < 90; i++) guard.Tick(1 / 30.0);
        Assert.Empty(world.Clips);
        guard.Seen(Rider, foe, 10, false);
        for (var i = 0; i < 90; i++) guard.Tick(1 / 30.0);
        Assert.Equal(["kick"], world.Clips.Select(c => c.Name));
    }

    /// <summary>The numbers of the block and those of the code are of one water.</summary>
    [Fact]
    public void ItFloatsWhereTheBlockSays()
    {
        Assert.InRange(Reins.WadesFrom, Reins.WadesUntil + 0.05, FakeWorld.FloatsFrom - 0.5);
        Assert.InRange(Reins.SwimsUntil, Reins.WadesFrom + 0.3, FakeWorld.FloatsFrom - 0.1);
        foreach (var (name, block) in BlockDataTests.Creatures)
        {
            var tune = block!["ai"]!["tune"]!.AsObject().Where(p => p.Key.StartsWith("Locomotion.", StringComparison.Ordinal)).ToDictionary(p => p.Key, p => (string)p.Value!);
            Assert.Equal(FakeWorld.FloatsFrom.ToString(System.Globalization.CultureInfo.InvariantCulture), tune["Locomotion.waterConfig.minSwimWaterDepth"]);
            foreach (var (field, legs) in new[] { ("swimIdle", Legs.Tread), ("swimMove", Legs.Swim), ("swimSprint", Legs.Swim) })
                Assert.True(tune[$"Locomotion.waterConfig.{field}Animation"].Contains(HorseClips.Ours[legs].State.ToString(), StringComparison.OrdinalIgnoreCase), $"{name}: {field}");
        }
    }
}
