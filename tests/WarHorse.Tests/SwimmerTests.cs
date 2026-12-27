// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Animals that are at home in the water: fast there, and from land into it and out again without a stop. The server goes at 20 steps a second.</summary>
public sealed class SwimmerTests : IDisposable
{
    private const double Dt = 1 / 20.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Body = new(2048);

    private readonly IDisposable _both = Paddlers.Live();
    private readonly Moments _moments = new();

    public void Dispose()
    {
        _moments.Dispose();
        _both.Dispose();
    }

    // ------------------------------------------------------------------------------------------------------------ a whole way

    /// <summary>Flat, a beach down into deep water, a sand bar of five metres, a stretch where the bed goes up and down around the depth it floats at, a beach up.
    /// </summary>
    private static double Bed(double z, double floats) =>
        z < 20 || z >= 100 ? 0 : z < 30 ? (z - 20) / 5 : z is >= 50 and < 55 ? 0.2 : z is >= 65 and < 75 ? floats + 0.15 * Math.Sin(z * 4) : z < 90 ? 2 + 0.4 * Math.Sin(z) : (100 - z) / 5;

    private sealed class Outing
    {
        internal readonly FakeWorld World;
        internal readonly SaddleCoordinator Saddle;
        internal readonly Mount Mount;
        internal readonly List<(double Z, double Speed, double Yaw, Legs Shows, HorseGait Gait)> Way = [];
        internal readonly List<(HorseGait From, HorseGait To)> Gaits = [];
        private HorseGait _gait;
        private ulong _step;
        internal readonly HorseWind Wind;

        internal Outing(string key, Func<double, double, double>? bed = null)
        {
            Mount = Paddlers.Of(key);
            Wind = new HorseWind(Mount.Gaits);
            World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, CanMoveRiders = true, FloatsAt = Mount.Reins.FloatsFrom };
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            World.Lake = at => Math.Max(0, (bed ?? Bed)(at.Z, Mount.Reins.FloatsFrom));
            HorseEvents.GaitChanged += (_, from, to) =>
            {
                Gaits.Add((from, to));
                _gait = to;
            };
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => Wind };
            Saddle.Offer(new HorseBody(Body, Owner, default, Paddlers.Coat(key)));
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
            Way.Clear();
        }

        internal double Z => World.Places[Body].Z;
        internal FakeView View => World.Views[^1];

        internal void Go(double seconds, float forward = 0, float side = 0, PlayerInputButtons hold = 0, PlayerInputButtons press = 0, Func<bool>? until = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                var pressed = i == 0 ? press : 0;
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint | PlayerInputFields.Look, _step, _step,
                    new Vector2(side, forward), Vector3.UnitZ, hold | press, pressed, 0);
                World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                Wind.EndStep(Dt, WindRules.Of(World.Rules));
                World.StepMoves();
                World.SeatAll();
                Way.Add((Z, World.Driven.Count > 0 ? World.Driven[^1].Speed : 0, World.Yaws.GetValueOrDefault(Body), World.Shows.Count > 0 ? World.Shows[^1] : Legs.Stand, _gait));
            }
        }
    }

    [Theory]
    [InlineData(Paddlers.Boat)]
    [InlineData(Paddlers.Diver)]
    public void ThroughShallowsAndDeepWaterAndOutAgainWithoutAStop(string key)
    {
        var ride = new Outing(key);
        ride.Go(60, 1, hold: PlayerInputButtons.Sprint, until: () => ride.Z > 130);
        Assert.True(ride.Z > 130, "it comes out on the other side");
        var (land, water) = (ride.Mount.Reins.Gallop, ride.Mount.Reins.Swimmer!.Sprint);
        // From the moment it runs, never slower than the slower of its two sides: not on the beach, not over the bar, not where the bed goes up and down.
        var runs = ride.Way.FindIndex(one => one.Speed >= Math.Min(land, water) - 0.01);
        Assert.True(runs >= 0, "it never got to speed");
        Assert.All(ride.Way.Skip(runs), one => Assert.True(one.Speed >= Math.Min(land, water) - 0.01, $"{one.Speed:0.00} m/s at {one.Z:0.0} m"));
        Assert.True(ride.Way.Max(one => one.Speed) >= Mounts.Default.Reins.Gallop, "in the water at least as fast as a horse gallops");
        Assert.All(ride.Way.Zip(ride.Way.Skip(1)), pair => Assert.InRange(Math.Abs(Handling.Off(pair.Second.Yaw, pair.First.Yaw)), 0, 0.01));
        // Into the swim once and out of it once.
        Assert.Single(ride.Gaits, change => change.To == HorseGait.Swimming);
        Assert.Single(ride.Gaits, change => change.From == HorseGait.Swimming);
        Assert.Single(ride.World.Shows, legs => legs == Legs.Swim);
        Assert.DoesNotContain(Legs.Wade, ride.World.Shows);
        Assert.DoesNotContain(Legs.Tread, ride.World.Shows);
        Assert.DoesNotContain("Landed", _moments.Names);
    }

    /// <summary>A diver has a clip for its fast stroke: it shows from halfway between its two speeds.</summary>
    [Fact]
    public void ItStrokesFasterOnlyWithSprintAndOnlyWithAClipForIt()
    {
        var ride = new Outing(Paddlers.Diver, (z, _) => z < 5 ? z / 2 : 2.5);
        ride.Go(6, 1);
        Assert.Empty(ride.World.States);
        ride.Go(4, 1, hold: PlayerInputButtons.Sprint);
        Assert.Equal([Paddlers.Of(Paddlers.Diver).Reins.Swimmer!.Fast!.Value], ride.World.States);
        Assert.True(HorseClips.Afloat(ride.World.States[0]) && HorseSprings.InTheAir(ride.World.States[0]));
        var tub = new Outing(Paddlers.Boat, (z, _) => z < 5 ? z / 2 : 2.5);
        tub.Go(8, 1, hold: PlayerInputButtons.Sprint);
        Assert.Empty(tub.World.States);
    }

    // ----------------------------------------------------------------------------------------------------------------- level

    [Theory]
    [InlineData(Paddlers.Boat, true)]
    [InlineData(Paddlers.Diver, false)]
    public void ASteadyOneStaysLevelInTheWaterAndItsRiderWithIt(string key, bool steady)
    {
        var ride = new Outing(key, (z, _) => Math.Clamp(z - 28, 0, 2.5));
        ride.Go(10, 1, until: () => ride.Z > 24);
        ride.Go(1, 1, 0.6f);
        Assert.True(Math.Abs(ride.World.Bends[^1]) > 0.2, "on land it leans into the turn");
        ride.Go(2, 1, 0.6f);
        Assert.Contains(Legs.Swim, ride.World.Shows);
        var seat = ride.Mount.Times.Seat;
        if (steady)
        {
            Assert.Equal(0, ride.World.Bends[^1]);
            Assert.Equal(seat, ride.World.Riding[Rider]);
        }
        else
        {
            Assert.True(Math.Abs(ride.World.Bends[^1]) > 0.2);
            Assert.NotEqual(seat, ride.World.Riding[Rider]);
        }
        // Coming in it doesn't snap upright.
        Assert.All(ride.World.Bends.Zip(ride.World.Bends.Skip(1)), pair => Assert.InRange(Math.Abs(pair.Second - pair.First), 0, 0.2));
    }

    [Theory]
    [InlineData(Paddlers.Boat, true)]
    [InlineData(Paddlers.Diver, false)]
    public void TheRiderOfASteadyOneSitsStillOnItAfloat(string key, bool steady)
    {
        var ride = new Outing(key, (z, _) => z < 5 ? z / 2 : 2.5);
        ride.Go(8, 1);
        Assert.Contains(Legs.Swim, ride.World.Shows);
        Assert.Equal(steady ? HorseGait.Standing : HorseGait.Swimming, ride.View.Shown[^1].Gait);
    }

    [Theory]
    [InlineData(Paddlers.Boat, true)]
    [InlineData(Paddlers.Diver, false)]
    public void OnlyOneThatAimsAfloatStrikesFromTheWater(string key, bool aims)
    {
        var world = new FakeWorld();
        world.Characters[Rider] = Owner;
        world.Places[Rider] = world.Places[Body] = new(0, 0, 0);
        var blows = new HorseBlows(world, Paddlers.Of(key), new HorseMoment(Body, Rider, Rider), null!);
        blows.Tick(new RideStep(Dt, new(0, 0, 0), 0, 0, HorseGait.Swimming, Dodge: true, Back: false));
        Assert.Equal(aims, blows.Striking);
    }

    /// <summary>The turtle is the boat among them: afloat it never loses a breath however it is ridden, lies level, and its rider sits on it
    /// as on one that stands, so a bow and a staff don't sway there.</summary>
    [Theory]
    [InlineData(0f, false)]
    [InlineData(1f, false)]
    [InlineData(1f, true)]
    public void TheTurtleIsABoat(float forward, bool sprint)
    {
        var ride = new Outing("turtle", (z, _) => z < 5 ? z / 2 : 2.5);
        ride.Go(12, 1);
        Assert.Contains(Legs.Swim, ride.World.Shows);
        ride.Go(3 * ride.World.Rules.GallopSeconds, forward, 0.6f, hold: sprint ? PlayerInputButtons.Sprint : 0);
        Assert.Equal(1, ride.Wind.Share);
        Assert.Equal(0, ride.World.Bends[^1]);
        // Their place was never another than the seat of one that stands.
        Assert.Equal(ride.Mount.Times.Seat, ride.World.Riding.GetValueOrDefault(Rider, ride.Mount.Times.Seat));
        Assert.Equal(HorseGait.Standing, ride.View.Shown[^1].Gait);
    }

    // ----------------------------------------------------------------------------------------------------------------- breath

    [Fact]
    public void ABoatCostsItsBreathNothingAndASwimmerTiresOnlyWithSprint()
    {
        var tub = new Outing(Paddlers.Boat, (z, _) => z < 5 ? z / 2 : 2.5);
        var seconds = 3 * tub.World.Rules.GallopSeconds;
        tub.Go(seconds, 1, hold: PlayerInputButtons.Sprint);
        Assert.Equal(1, tub.Wind.Share);
        Assert.Equal(tub.Mount.Reins.Swimmer!.Sprint, tub.World.Driven[^1].Speed, 0.05);

        var eel = new Outing(Paddlers.Diver, (z, _) => z < 5 ? z / 2 : 2.5);
        var reins = eel.Mount.Reins;
        eel.Go(seconds, 1);
        Assert.Equal(1, eel.Wind.Share);
        eel.Go(seconds, 1, hold: PlayerInputButtons.Sprint, until: () => eel.Wind.Spent);
        Assert.True(eel.Wind.Spent, "a hard stroke costs breath");
        eel.Go(3, 1, hold: PlayerInputButtons.Sprint);
        Assert.Equal(reins.Swim, eel.World.Driven[^1].Speed, 0.05);
        eel.Go(seconds, 1, hold: PlayerInputButtons.Sprint, until: () => !eel.Wind.Spent);
        eel.Go(2, 1, hold: PlayerInputButtons.Sprint);
        Assert.Equal(reins.Swimmer!.Sprint, eel.World.Driven[^1].Speed, 0.05);
    }

    // ----------------------------------------------------------------------------------------------------------------- reins

    /// <summary>The reins alone, on water or land, with a body that does what it is told.</summary>
    private sealed class Reined
    {
        private readonly Handling _animal;
        private ulong _step = 10;
        private double _speed, _yaw;
        internal bool Swims, Winded;
        internal double Water;
        internal readonly List<(double Speed, double Turn, double Heading)> Ride = [];

        internal Reined(string key, double speed = 0) => (_animal = new Handling(Paddlers.Of(key).Reins)).Take(0, _speed = speed, _step);

        internal void Go(double seconds, float forward = 1, float side = 0, bool sprint = false)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                _step++;
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint,
                    _step, _step, new Vector2(side, forward), Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
                var order = _animal.Step(new HandlingStep(Dt, keys, RiderStance.None, _speed, _yaw, false, false, Winded: Winded, Water: Water, Swims: Swims));
                (_speed, _yaw) = (order.Speed, _animal.Heading);
                Ride.Add((_speed, _animal.Turn, _animal.Heading));
            }
        }

        internal double Speed => Ride[^1].Speed;
    }

    [Fact]
    public void AfloatItHasTwoSpeedsAndAHalfPushedStickIsSlower()
    {
        var reins = Paddlers.Of(Paddlers.Boat).Reins;
        var tub = new Reined(Paddlers.Boat) { Swims = true, Water = 1 };
        tub.Go(5);
        Assert.Equal(reins.Swim, tub.Speed, 0.05);
        tub.Go(5, sprint: true);
        Assert.Equal(reins.Swimmer!.Sprint, tub.Speed, 0.05);
        tub.Go(5, 0.3f);
        Assert.Equal(reins.Walk, tub.Speed, 0.05);
    }

    [Fact]
    public void RunningInItKeepsWhatItCanSwimAndComingOutWhatItCanRun()
    {
        var reins = Paddlers.Of(Paddlers.Boat).Reins;
        var tub = new Reined(Paddlers.Boat, reins.Gallop) { Swims = true, Water = 1 };
        tub.Go(3);
        Assert.All(tub.Ride, one => Assert.True(one.Speed >= reins.Gallop - 0.01, $"lost speed coming in: {one.Speed:0.00}"));
        tub.Go(3, sprint: true);
        var from = tub.Ride.Count;
        (tub.Swims, tub.Water) = (false, 0);
        tub.Go(3, sprint: true);
        var after = tub.Ride.Skip(from - 1).ToList();
        // It comes down to what it runs on land, no faster than it settles anywhere, and no lower.
        Assert.All(after.Zip(after.Skip(1)), pair => Assert.InRange(pair.First.Speed - pair.Second.Speed, -0.01, reins.Settle * Dt + 0.01));
        Assert.Equal(reins.Gallop, tub.Speed, 0.05);
    }

    [Theory]
    // A full turn takes a tenth off with Sprint, and less when slower: here a good twentieth.
    [InlineData(false, 6.62, 66.0)]
    [InlineData(true, 11.7, 49.0)]
    public void AfloatItTurnsByItsSpeedAndATightTurnCostsSome(bool sprint, double speed, double rate)
    {
        var tub = new Reined(Paddlers.Boat) { Swims = true, Water = 1 };
        tub.Go(6, side: 1, sprint: sprint);
        Assert.Equal(speed, tub.Speed, 0.2);
        Assert.Equal(rate, tub.Ride[^1].Turn, 2.0);
    }

    [Fact]
    public void InATurnIntoTheWaterAndOutNothingJumps()
    {
        var tub = new Reined(Paddlers.Boat, 5.2);
        for (var i = 0; i < 4; i++)
        {
            (tub.Swims, tub.Water) = (i % 2 == 1, i % 2);
            tub.Go(1.5, side: 1, sprint: true);
        }
        Assert.All(tub.Ride.Zip(tub.Ride.Skip(1)), pair =>
        {
            Assert.InRange(Math.Abs(Handling.Off(pair.Second.Heading, pair.First.Heading)), 0, 80 * Dt + 0.01);
            Assert.InRange(Math.Abs(pair.Second.Turn - pair.First.Turn), 0, 20);
        });
    }

    // ------------------------------------------------------------------------------------------------------------- mistakes

    [Theory]
    [InlineData("""{"sprint_push": 8, "turn_costs": 0.1, "turns": [[0, 80, 0.2]]}""", "parts.swims.sprint is missing")]
    [InlineData("""{"sprint": 9, "sprint_push": 8, "turn_costs": 0.1, "turns": [[0, 80, 0.2]], "breath": [0.5, 0.2]}""", "parts.swims.breath has to be")]
    [InlineData("""{"sprint": 1, "sprint_push": 8, "turn_costs": 0.1, "turns": [[0, 80, 0.2]]}""", "parts.swims.sprint is slower than water.speed")]
    [InlineData("""{"sprint": 9, "sprint_push": 8, "turn_costs": 2, "turns": [[0, 80, 0.2]]}""", "parts.swims.turn_costs has to be")]
    [InlineData("""{"sprint": 9, "sprint_push": 8, "turn_costs": 0.1, "turns": [[5, 80, 0.2], [5, 60, 0.2]]}""", "parts.swims.turns has to go up")]
    [InlineData("""{"sprint": 9, "sprint_push": 8, "turn_costs": 0.1, "turns": [[0, 80, 0.2]], "breath": [0, 0], "sprnt": 1}""", "nothing reads mule.parts.swims.sprnt")]
    [InlineData("""{"sprint": 9, "sprint_push": 8, "turn_costs": 0.1, "turns": [[0, 80, 0.2]], "breath": [0, 0], "clips": {"fats": "x"}}""", "nothing reads mule.parts.swims.clips.fats")]
    public void AMistakeInThePartIsRefusedWithThePlaceNamed(string swims, string why)
    {
        var text = $$$"""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun", "model": "models/mule"}], "parts": {"swims": {{{swims}}}}}""";
        using (Mounts.With("mule", text)) Assert.Contains(why, Assert.Single(Mounts.Faults));
    }
}
