// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The made-up diver under water (<see cref="Paddlers"/>): down, along and up, never above the water nor into the ground, and up again however its ride ends.</summary>
public sealed class DiveTests : IDisposable
{
    private const double Dt = 0.05;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    private readonly IDisposable _both = Paddlers.Live();
    private readonly Moments _moments = new();

    public void Dispose()
    {
        _moments.Dispose();
        _both.Dispose();
    }

    /// <summary>Kiln's flight on the body under water: it goes exactly as ordered, and the ground stops it.</summary>
    private sealed class Sea(FakeWorld world) : IDiveHost
    {
        internal bool Flying;
        internal string? Refuses;
        /// <summary>As when the ride is gone: nothing can be stopped by it.</summary>
        internal bool DropRefused;
        internal int TakeOffs, Drops, Landings, Breaths;
        private AirOrder? _order;

        public AirNow Read(RideSnapshot ride) =>
            new(Flying ? AirPlace.Air : AirPlace.Ground, world.Places[Body].Y + world.Lake(world.Places[Body]), default, default, LandNo.None, null, null);

        public string? TakeOff(RideSnapshot ride, out bool later)
        {
            later = false;
            if (Refuses is not null) return Refuses;
            (Flying, _order) = (true, null);
            TakeOffs++;
            return null;
        }

        public bool Fly(RideSnapshot ride, in AirOrder order)
        {
            _order = order;
            return true;
        }

        public bool Drop(RideSnapshot ride)
        {
            if (DropRefused || !Flying) return false;
            Drops++;
            Flying = false;
            return true;
        }

        public void Landed(RideSnapshot ride) => Landings++;
        public double WaterOver(WorldPosition ground) => world.Lake(ground) > 0 ? Math.Max(0, -ground.Y) : 0;
        public void Breathe(EntityId horse) => Breaths++;

        internal void Step(double seconds)
        {
            if (_order is not { } order) return;
            var at = world.Places[Body];
            var to = new WorldPosition(at.X + order.Velocity.X * seconds, at.Y + order.Velocity.Y * seconds, at.Z + order.Velocity.Z * seconds);
            world.Places[Body] = to with { Y = Math.Max(to.Y, -world.Lake(to)) };
            world.Yaws[Body] = Math.Atan2(order.Look.X, order.Look.Z) * 180 / Math.PI;
        }
    }

    private sealed class Outing
    {
        internal readonly FakeWorld World;
        internal readonly SaddleCoordinator Saddle;
        internal readonly Sea Sea;
        internal readonly HorseWind Wind;
        internal readonly Mount Mount;
        internal readonly List<string> Left = [];
        /// <summary>Heights of every step in which Kiln flew it.</summary>
        internal readonly List<(double Y, double Bed)> Flown = [];
        private ulong _step;

        /// <param name="deep">Metres of water from five metres on.</param>
        internal Outing(double deep = 40, string key = Paddlers.Diver)
        {
            Mount = Paddlers.Of(key);
            Wind = new HorseWind(Mount.Gaits);
            World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, CanMoveRiders = true, FloatsAt = Mount.Reins.FloatsFrom };
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            World.Lake = at => Math.Clamp(at.Z - 5, 0, deep);
            World.Depths = Sea = new Sea(World);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => Wind };
            Saddle.LeftInTheAir += _ => Left.Add("under");
            Saddle.Dismounted += _ => Left.Add("afloat");
            Saddle.Offer(new HorseBody(Body, Owner, default, Mount.Coats[0].Key));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
        }

        internal double Y => World.Places[Body].Y;
        internal double Floats => Mount.Reins.FloatsFrom;
        internal bool Ridden => Saddle.Rides.Any();

        /// <summary>Out into the deep, where it swims.</summary>
        internal Outing Out()
        {
            Go(9, 1, hold: PlayerInputButtons.Sprint);
            Go(2);
            Assert.Equal(-Floats, Y, 0.01);
            return this;
        }

        internal Outing Down(double seconds = 2)
        {
            Go(seconds, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
            Assert.True(Sea.Flying, "it is under");
            return this;
        }

        internal void Go(double seconds, float forward = 0, PlayerInputButtons hold = 0, PlayerInputButtons press = 0, double pitch = 0, Func<bool>? until = null, int holds = 0)
        {
            var look = new Vector3(0, (float)Math.Sin(pitch * Math.PI / 180), (float)Math.Cos(pitch * Math.PI / 180));
            for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                if (holds > 0 && i % 4 == 0) Saddle.HoldsMove(Rider, holds);
                var pressed = i == 0 ? press : 0;
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint | PlayerInputFields.Look, _step, _step,
                    new Vector2(0, forward), look, hold | pressed, pressed, 0);
                if (Sea.Flying) Sea.Step(Dt);
                else World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                Wind.EndStep(Dt, WindRules.Of(World.Rules));
                World.StepMoves();
                World.SeatAll();
                if (Sea.Flying) Flown.Add((Y, World.Lake(World.Places[Body])));
            }
        }

        /// <summary>Never above the height it floats at, never into the ground.</summary>
        internal void StayedBetween() => Assert.All(Flown, one => Assert.True(one.Y <= -Floats + 0.01 && one.Y >= -one.Bed - 0.01, $"at {one.Y:0.00} over {-one.Bed:0.00}"));
    }

    [Fact]
    public void CrouchHeldTakesItDownItSwimsAlongAndJumpBringsItUp()
    {
        var eel = new Outing().Out().Down();
        Assert.InRange(eel.Y, -eel.Floats - 6, -eel.Floats - 3);
        eel.Go(0.1);                                             // the order of the last step still runs
        var (deep, from) = (eel.Y, eel.World.Places[Body].Z);
        eel.Go(3, 1);
        Assert.Equal(deep, eel.Y, 0.05);
        Assert.InRange(eel.World.Places[Body].Z - from, 12, 18.5);
        eel.Go(8, hold: PlayerInputButtons.Jump, until: () => !eel.Sea.Flying);
        Assert.False(eel.Sea.Flying, "it is up");
        eel.Go(1);
        Assert.Equal(-eel.Floats, eel.Y, 0.01);
        eel.StayedBetween();
        Assert.True(eel.Ridden);
        Assert.Equal((1, 1), (eel.Sea.TakeOffs, eel.Sea.Landings));
        Assert.True(eel.Sea.Breaths >= 2, "the animal doesn't drown");
        Assert.Contains(eel.Mount.Reins.Swimmer!.Dive!.Clip!.Value, eel.World.States);
        Assert.True(HorseClips.Afloat(eel.Mount.Reins.Swimmer!.Dive!.Clip!.Value));
    }

    [Fact]
    public void UnderWaterItSwimsWhereItsRiderLooks()
    {
        var eel = new Outing().Out().Down();
        var was = eel.Y;
        eel.Go(1, 1, pitch: -45);
        Assert.True(eel.Y < was - 1.5, "looking down it goes down");
        was = eel.Y;
        eel.Go(1, pitch: -45);
        Assert.InRange(eel.Y, was - 2, was);                     // no key pushed: it only stops
        eel.Go(10, 1, pitch: 60, until: () => !eel.Sea.Flying);
        Assert.False(eel.Sea.Flying, "looking up it comes up by itself");
        eel.StayedBetween();
    }

    [Fact]
    public void JumpAtTheSurfaceTakesItNoHigher()
    {
        var eel = new Outing().Out();
        eel.Go(1, hold: PlayerInputButtons.Sneak | PlayerInputButtons.Jump, press: PlayerInputButtons.Sneak);
        eel.Go(2, hold: PlayerInputButtons.Jump);
        Assert.False(eel.Sea.Flying);
        eel.StayedBetween();
    }

    [Fact]
    public void WhereTheGroundIsJustBelowItDoesNotTry()
    {
        var eel = new Outing(deep: 1.8).Out();
        eel.Go(2, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        Assert.Equal(0, eel.Sea.TakeOffs);
        Assert.Empty(eel.World.Sprays);
        Assert.True(eel.Ridden);
    }

    [Theory]
    [InlineData(3.0)]                                            // the ground stops it
    [InlineData(40.0)]                                           // its own depth does
    public void ItStopsOverTheGroundAndAtItsDepth(double deep)
    {
        var eel = new Outing(deep).Out().Down(8);
        var floor = Math.Max(-deep + Diving.Keeps, -eel.Floats - eel.Mount.Reins.Swimmer!.Dive!.Deep);
        Assert.Equal(floor, eel.Y, 0.05);
        Assert.All(eel.Flown, one => Assert.True(one.Y >= floor - 0.01, $"{one.Y:0.00}"));
    }

    [Fact]
    public void ATapOfCrouchGetsOffAsEverywhere()
    {
        var eel = new Outing().Out();
        eel.Go(Dt, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        eel.Go(6);
        Assert.False(eel.Ridden);
        Assert.Equal(0, eel.Sea.TakeOffs);
        Assert.Equal(["afloat"], eel.Left);
    }

    [Fact]
    public void WithNoAirLeftItComesUpByItselfAndTheAirComesBack()
    {
        var eel = new Outing().Out().Down();
        var seconds = eel.Mount.Reins.Swimmer!.Dive!.Air;
        eel.Go(seconds - 4, hold: PlayerInputButtons.Sneak);
        Assert.True(eel.Sea.Flying);
        eel.Go(12, hold: PlayerInputButtons.Sneak, until: () => !eel.Sea.Flying);
        Assert.False(eel.Sea.Flying, "with Crouch still held");
        Assert.True(eel.Ridden);
        eel.StayedBetween();
        // A key still held begins nothing, and out of breath a new hold takes it nowhere either.
        eel.Go(0.2, hold: PlayerInputButtons.Sneak);
        eel.Go(Dt);
        eel.Go(0.4, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        Assert.False(eel.Sea.Flying);
        Assert.True(eel.Ridden);
        eel.Go(eel.Mount.Reins.Swimmer!.Dive!.AirBack);
        eel.Down();
    }

    [Fact]
    public void ToldToGetOffItComesUpFirst()
    {
        var eel = new Outing().Out().Down();
        Assert.True(eel.Saddle.Dismount(Rider).Ok);
        eel.Go(0.5);
        Assert.True(eel.Ridden && eel.Sea.Flying, "still on the way up");
        eel.Go(10);
        Assert.False(eel.Sea.Flying);
        Assert.False(eel.Ridden);
        Assert.Equal(["afloat"], eel.Left);
        eel.StayedBetween();
    }

    [Theory]
    [InlineData(RideReason.Disconnected, false, "afloat")]
    [InlineData(RideReason.Stale, false, "afloat")]
    // Kiln no longer stops a flight for a ride that is gone: the body is put away and comes to its owner, as a pegasus left in the air does.
    [InlineData(RideReason.Disconnected, true, "under")]
    public void ItsRideEndingUnderWaterLetsItUp(RideReason why, bool refused, string then)
    {
        var eel = new Outing().Out().Down();
        eel.Sea.DropRefused = refused;
        eel.World.SetSeat(RideStatus.Ended, why);
        eel.Go(1);
        Assert.False(eel.Ridden);
        Assert.Equal(!refused, !eel.Sea.Flying);
        Assert.Equal([then], eel.Left);
    }

    [Fact]
    public void TheWorldEndingLetsItUp()
    {
        var eel = new Outing().Out().Down();
        eel.Saddle.Reset();
        Assert.False(eel.Sea.Flying);
        Assert.Equal(1, eel.Sea.Drops);
    }

    [Fact]
    public void WhereKilnWontHaveItItStaysOnTop()
    {
        var eel = new Outing().Out();
        eel.Sea.Refuses = "NotReady";
        eel.Go(2, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        Assert.True(eel.Ridden && !eel.Sea.Flying);
        Assert.Equal(-eel.Floats, eel.Y, 0.01);
    }

    [Fact]
    public void GoingUnderAndComingOutSprayOnTheWaterAndAreHeard()
    {
        var eel = new Outing().Out();
        eel.World.Sprays.Clear();
        Assert.Empty(eel.World.Heards);
        eel.Down();
        Assert.Equal([Call.Dives], eel.World.Heards);
        var (look, at, _) = Assert.Single(eel.World.Sprays);
        Assert.Equal("air-splash", look);
        Assert.Equal(0, at.Y, 0.3);
        eel.Go(8, hold: PlayerInputButtons.Jump, until: () => !eel.Sea.Flying);
        eel.Go(0.5);
        Assert.Equal(["air-splash", "air-splash"], eel.World.Sprays.Select(one => one.Look));
        Assert.Equal([Call.Dives, Call.Surfaces], eel.World.Heards);
        Assert.Equal(0, eel.World.Sprays[^1].At.Y, 0.3);
    }

    /// <summary>What the water does around one that swims on top is every screen's own (<see cref="SwimWater"/>).</summary>
    [Fact]
    public void GoingOnTopTheServerSaysNothingOfTheWater()
    {
        var tub = new Outing(key: Paddlers.Boat).Out();
        tub.World.Sprays.Clear();
        tub.Go(3, 1);
        tub.Go(5, 1, hold: PlayerInputButtons.Sprint);
        Assert.Empty(tub.World.Sprays);
        // Every effect an animal names for the water is one of the mod's.
        Assert.All(Mounts.All.Select(mount => mount.Reins.Swimmer?.Splash).OfType<AirEffect>(), effect => Assert.Contains(effect.Look, HorseLooks.OverGround));
    }

    [Fact]
    public void OneThatDoesNotDiveGetsOffAtTheFirstPress()
    {
        var tub = new Outing(key: Paddlers.Boat).Out();
        tub.Go(1, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak);
        tub.Go(5);
        Assert.False(tub.Ridden);
        Assert.Equal(0, tub.Sea.TakeOffs);
    }

    [Fact]
    public void DivingEndsLieLowAndHonorsItsWait()
    {
        var croc = new Outing(key: "croc").Out();
        var ride = croc.Saddle.Rides.Single();
        var lurk = croc.Mount.KeyMoves.Single(move => move.Held is not null);
        croc.Go(3, holds: lurk.Slot);
        Assert.Equal(lurk.Held!.Hides, ride.LiesLow);
        Assert.Equal(lurk.Held.Hides, ArmorPowers.Sitting(croc.Saddle.Rides).Single().Lies);

        // Diving takes control: concealment ends at once and its wait starts, even before the key is released.
        croc.Go(0.5, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak, holds: lurk.Slot);
        Assert.True(croc.Sea.Flying);
        Assert.Null(ride.LiesLow);
        Assert.Null(ArmorPowers.Sitting(croc.Saddle.Rides).Single().Lies);
        Assert.InRange(croc.Saddle.WaitsOf(Body).Left(lurk), 0.1, lurk.Blow.Cooldown);

        // Releasing Lie low under water keeps it off for the rest of the dive and after surfacing.
        croc.Saddle.HoldsMove(Rider, 0);
        croc.Go(2);
        Assert.Null(ride.LiesLow);
        Assert.Null(ArmorPowers.Sitting(croc.Saddle.Rides).Single().Lies);
        croc.Go(8, hold: PlayerInputButtons.Jump, until: () => !croc.Sea.Flying);
        croc.Go(0.5);
        Assert.False(croc.Sea.Flying);
        Assert.Null(ride.LiesLow);
        croc.Go(1, holds: lurk.Slot);
        Assert.Equal(lurk.Held.Hides, ride.LiesLow);

        // A longer wait started by diving still blocks re-entering after a quick surface.
        const string slow = """
            {"format": 1, "key": "slowlurk", "like": "croc", "order": 62, "words": "any",
             "coats": [{"key": "slowlurk-swamp", "model": "models/mounts/croc/croc"}],
             "parts": {"herds": false, "moves": [{"name": "lurk", "slot": 2, "again": 3, "held": {
              "speed": 0.75, "swims": 1.3, "hides": 6, "covers": {"from": 0.45, "angle": 180, "lets": 1},
              "looks": {"idle": {"in": "lie_in", "stays": "lie", "out": "lie_out"}, "walk": {"stays": "lie_walk"}, "tread": {"stays": "low"}, "swim": {"stays": "low_swim"}}}}]}}
            """;
        using var custom = Mounts.With("slowlurk", slow);
        var quick = new Outing(key: "slowlurk").Out();
        var quickRide = quick.Saddle.Rides.Single();
        var slowLurk = quick.Mount.KeyMoves.Single(move => move.Held is not null);
        quick.Go(3, holds: slowLurk.Slot);
        Assert.Equal(6, quickRide.LiesLow);
        quick.Go(0.45, hold: PlayerInputButtons.Sneak, press: PlayerInputButtons.Sneak, holds: slowLurk.Slot);
        Assert.True(quick.Sea.Flying);
        Assert.Null(quickRide.LiesLow);
        quick.Go(3, hold: PlayerInputButtons.Jump, until: () => !quick.Sea.Flying, holds: slowLurk.Slot);
        Assert.False(quick.Sea.Flying);
        quick.Go(1.5, holds: slowLurk.Slot);
        Assert.Null(quickRide.LiesLow);
        quick.Go(2, holds: slowLurk.Slot);
        Assert.Equal(6, quickRide.LiesLow);
    }

    [Fact]
    public void ASpentDiverCannotSprintUnderWaterUntilItsBreathRecovers()
    {
        var croc = new Outing(key: "croc").Out();
        croc.World.Rules.HorsesTire = true;
        croc.Go(3 * croc.World.Rules.GallopSeconds, 1, hold: PlayerInputButtons.Sprint, until: () => croc.Wind.Spent);
        Assert.True(croc.Wind.Spent);

        croc.Go(0.6, 1, hold: PlayerInputButtons.Sneak | PlayerInputButtons.Sprint, press: PlayerInputButtons.Sneak);
        Assert.True(croc.Sea.Flying);
        croc.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        var z0 = croc.World.Places[Body].Z;
        croc.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        Assert.True(croc.Wind.Spent);
        Assert.True(croc.Wind.Share > 0, "spent under water, stamina recovers at normal dive speed");
        Assert.InRange(croc.World.Places[Body].Z - z0, 5.3, 6.7);

        // Once stamina recovers, the paid underwater sprint returns while air stays separate.
        croc.Go(10, 1, hold: PlayerInputButtons.Sprint, until: () => !croc.Wind.Spent);
        Assert.False(croc.Wind.Spent);
        Assert.True(croc.Sea.Flying);
        croc.Go(2.0, 1, hold: PlayerInputButtons.Sprint);
        var (z1, share) = (croc.World.Places[Body].Z, croc.Wind.Share);
        croc.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        Assert.InRange(croc.World.Places[Body].Z - z1, 9.1, 10.9);
        Assert.True(croc.Wind.Share < share);

        // A diver whose underwater sprint is slower than surface halfway still tires under water and recovers.
        var eel = new Outing().Out().Down();
        eel.World.Rules.GallopSeconds = 5;
        eel.World.Rules.RecoverSeconds = 6;
        eel.Go(15, 1, hold: PlayerInputButtons.Sprint, until: () => eel.Wind.Spent);
        Assert.True(eel.Wind.Spent);
        eel.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        var ez0 = eel.World.Places[Body].Z;
        eel.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        Assert.True(eel.Wind.Spent);
        Assert.InRange(eel.World.Places[Body].Z - ez0, 5.3, 6.7);
        eel.Go(10, 1, hold: PlayerInputButtons.Sprint, until: () => !eel.Wind.Spent);
        Assert.False(eel.Wind.Spent);
        eel.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        var ez1 = eel.World.Places[Body].Z;
        eel.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        Assert.InRange(eel.World.Places[Body].Z - ez1, 8.2, 9.8);

        // With stamina off, underwater sprint is unlimited.
        var free = new Outing(key: "croc").Out();
        free.World.Rules.HorsesTire = false;
        free.Down();
        free.Go(4.5, 1, hold: PlayerInputButtons.Sprint);
        var fz = free.World.Places[Body].Z;
        free.Go(1.0, 1, hold: PlayerInputButtons.Sprint);
        Assert.InRange(free.World.Places[Body].Z - fz, 9.1, 10.9);
        Assert.Equal(1, free.Wind.Share);
    }

    [Fact]
    public void ExhaustionOnlyLimitsAPaidDiveSprintAndLeavesAirSeparate()
    {
        var croc = Mounts.Find("croc")!.Reins;
        var dive = croc.Swimmer!.Dive!;
        var keys = new DiveKeys(new(0, 1), 0, 0, false, false, Sprint: true);

        // Paid underwater sprint: slows down to normal dive speed when winded, while air ticks down independently.
        var paid = new Diving(dive, croc.Swimmer, croc.SwimPush, croc.Brakes);
        paid.Begin(dive.Sprint, 0);
        for (var i = 0; i < 40; i++) paid.Step(new DiveStep(Dt, keys, 3, 10, Winded: true));
        Assert.Equal(dive.Speed, paid.Speed, 0.05);
        Assert.Equal(dive.Air - 2, paid.Air, 0.01);

        // Free underwater sprint (SprintCosts == 0): stays at full dive sprint even when winded.
        var unpaid = new Diving(dive, Paddlers.Of(Paddlers.Boat).Reins.Swimmer!, croc.SwimPush, croc.Brakes);
        unpaid.Begin(dive.Speed, 0);
        for (var i = 0; i < 40; i++) unpaid.Step(new DiveStep(Dt, keys, 3, 10, Winded: true));
        Assert.Equal(dive.Sprint, unpaid.Speed, 0.05);
        Assert.Equal(dive.Air - 2, unpaid.Air, 0.01);
    }

    [Theory]
    [InlineData("""{"speed": 6, "sprint": 9, "climb": 3, "depth": 12, "air": 20}""", "parts.swims.dive.air_back is missing")]
    [InlineData("""{"speed": 6, "sprint": 5, "climb": 3, "depth": 12, "air": 20, "air_back": 5}""", "parts.swims.dive.sprint is slower than speed")]
    [InlineData("""{"speed": 6, "sprint": 9, "climb": 0, "depth": 12, "air": 20, "air_back": 5}""", "parts.swims.dive.climb has to be more than 0")]
    [InlineData("""{"speed": 6, "sprint": 9, "climb": 3, "depth": 12, "air": 20, "air_back": 5, "deep": 3}""", "nothing reads mule.parts.swims.dive.deep")]
    public void AMistakeInItIsRefusedWithThePlaceNamed(string dive, string why)
    {
        var swims = $$"""{"sprint": 9, "sprint_push": 8, "turn_costs": 0.1, "turns": [[0, 80, 0.2]], "breath": [0, 0], "dive": {{dive}}}""";
        var text = $$$"""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun", "model": "models/mule"}], "parts": {"swims": {{{swims}}}}}""";
        using (Mounts.With("mule", text)) Assert.Contains(why, Assert.Single(Mounts.Faults));
    }
}
