// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class RidgeSoarTests
{
    private sealed class Ride
    {
        private readonly EntityId _body = new(2048);
        private readonly RideSnapshot _ride = new(default, new(16), SaddlePolicy.ModId, RideStatus.Active, RideReason.None);
        private readonly FakeWorld _world = new();
        private readonly FakeSky _sky;
        private ulong _step;
        internal readonly Flight Flight;
        internal readonly HorseWind Wind;
        internal int Lifts;
        internal WorldPosition At => _world.Places[_body];
        internal HorseRules Rules => _world.Rules;
        internal Vector3 Velocity => _sky.Orders[^1].Velocity;

        internal Ride(string coat = "gryphon-gold")
        {
            _world.Places[_body] = new(0, 100, 0);
            _sky = new(_world, _body) { Tells = true };
            _world.Sky = _sky;
            HorseBody body = new(_body, default, default, coat);
            Wind = new(body.Mount.Gaits);
            Flight = new(_sky, _world, body, Wind);
            Assert.True(Flight.TakesOver(new(1.0 / 30, default, false, _world.TransformOf(_body)!.Value), _ride, 0, 12));
        }

        internal bool Lands() => Flight.Land(_ride);

        internal int Column(double radius = 15, double top = 160) =>
            Rules.RisingAir.Add(new(new(5, 95, 0), new(5, top, 0), radius, 6, 60, default));

        internal void Fly(double seconds, float side = 1, float forward = 0, PlayerInputButtons held = 0, double dt = 1.0 / 30)
        {
            for (var i = 0; i < Math.Round(seconds / dt); i++)
            {
                _step++;
                _sky.Step(dt);
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                    new(side, forward), Vector3.UnitZ, held, i == 0 ? held : 0, 0);
                Rules.RisingAir.Tick(dt, Rules.RisingAirEnabled);
                Assert.True(Flight.Air(new(dt, keys, false, _world.TransformOf(_body)!.Value), _ride));
                if (Flight.Pushes.Push == AirPush.Opens) Lifts++;
                Wind.EndStep(dt, WindRules.Of(Rules));
            }
        }
    }

    [Fact]
    public void OneHeldTurnStaysInTheColumnAndRestoresBreath()
    {
        using var mounts = TwoMounts.Load();
        var ride = new Ride();
        var bar = ride.Wind.Share;
        var id = ride.Column();
        ride.Fly(6);
        Assert.InRange(ride.At.Y, 123, 133);
        Assert.True(ride.Wind.Share > bar);
        Assert.Equal(1, ride.Lifts);
        Assert.True(ride.Flight.Picture.Climb > 0);
        ride.Rules.RisingAir.Remove(id);
        ride.Fly(1);
        Assert.True(ride.Velocity.Y < 0);
        Assert.True(ride.Flight.Picture.Climb < 0);
    }

    /// <summary>The graph mixes the two clips by the turn, so there is one look for both sides. The rider sits in it as in the glide, and it brakes and dives out of it as out of that.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void CirclingInRisingAirItSoarsAndStraightThroughItItGlides(float side)
    {
        using var mounts = TwoMounts.Load();
        var ride = new Ride();
        var id = ride.Column(200);
        ride.Fly(4, side: 0);
        Assert.Equal((1, AirLook.Glide), (ride.Lifts, ride.Flight.Look));
        List<AirLook> seen = [];
        for (var i = 0; i < 180; i++)
        {
            ride.Fly(1.0 / 30, side);
            if (seen.Count == 0 || seen[^1] != ride.Flight.Look) seen.Add(ride.Flight.Look);
        }
        Assert.Equal([AirLook.Glide, AirLook.Soar], seen);
        var picture = ride.Flight.Picture;
        var looks = Mounts.Of("gryphon-gold").Air!.Looks;
        Assert.Equal(looks.Of(AirLook.Soar).Id, picture.State);
        Assert.Equal(side, picture.Turn, 0.3);
        Assert.StartsWith(AirLooks.Seats + "glide", picture.Seat, StringComparison.Ordinal);
        Assert.False(AirLead.Of(looks, AirLook.Soar).IsOff);
        ride.Fly(0.3, side: 0, forward: -1);
        Assert.True(ride.Flight.Look is AirLook.ReinIn or AirLook.Brake, $"{ride.Flight.Look}");

        // Without the wind, and without the turn, the glide comes back.
        foreach (var straight in new[] { false, true })
        {
            ride.Fly(3, side: 0);
            ride.Fly(4, side);
            Assert.Equal(AirLook.Soar, ride.Flight.Look);
            if (!straight) ride.Rules.RisingAir.Remove(id);
            ride.Fly(2.5, straight ? 0 : side);
            Assert.Equal(AirLook.Glide, ride.Flight.Look);
            if (!straight) ride.Column(400, 400);
        }
    }

    [Theory]
    [InlineData(1.0 / 30)]
    [InlineData(0.1)]
    public void TheEightSecondVentCanCarryATurnAndLetsGoGently(double dt)
    {
        using var mounts = TwoMounts.Load();
        var ride = new Ride();
        ride.Rules.RisingAir.Add(new(new(5, 98, 0), new(5, 130, 0), 10, 7, 8, default));
        ride.Fly(6, dt: dt);
        // At ten ticks per second the game moves a body for only three of those six seconds.
        var moving = SaddleTick.Moved(dt) / dt;
        Assert.InRange(ride.At.Y, 100 + 20 * moving, Math.Min(130, 100 + 6 * 7 * moving));
        Assert.Equal(1, ride.Lifts);
        ride.Fly(2, dt: dt);
        var whenItEnds = ride.At.Y;
        ride.Fly(1, dt: dt);
        Assert.True(ride.At.Y < whenItEnds);
        Assert.True(ride.Velocity.Y < 0);
    }

    [Fact]
    public void TheTopHoldsAndNeitherHoverNorDivingFightsTheRider()
    {
        using var mounts = TwoMounts.Load();
        var ride = new Ride();
        ride.Column(top: 115);
        ride.Fly(10);
        Assert.InRange(ride.At.Y, 113, 115);
        ride.Fly(2, forward: -1, held: PlayerInputButtons.Sprint);
        Assert.True(ride.Flight.Wings.Hovers);
        Assert.InRange(ride.Velocity.Y, -0.1f, 0.1f);
        ride.Flight.Goes(_ => new(new(0, 0, false, false, false, 0, null, -70), false, false, null));
        ride.Fly(1.5);
        Assert.True(ride.Velocity.Y < -5);
    }

    [Fact]
    public void ASteadyBankCatchesMoreWindThanStraightOrRockingAndOwnCanUseIt()
    {
        using var mounts = TwoMounts.Load();
        var (bank, level, changing, own) = (new Ride(), new Ride(), new Ride(), new Ride());
        foreach (var ride in new[] { bank, level, changing, own }) ride.Column(200);
        bank.Fly(5);
        level.Fly(5, side: 0);
        for (var i = 0; i < 20; i++) changing.Fly(0.25, side: i % 2 == 0 ? 1 : -1, dt: 0.05);
        own.Flight.Goes(_ => new(new(0, -1, false, false, false, 0, null, Wings.LevelLook), false, false, null));
        own.Fly(5);
        Assert.InRange(level.At.Y, 109, 114);
        Assert.True(bank.At.Y > level.At.Y + 8);
        Assert.True(bank.At.Y > changing.At.Y + 8);
        Assert.Equal(bank.At.Y, own.At.Y, 4);
    }

    [Fact]
    public void ALandingInRisingAirSinksOutOfItWithoutAJerk()
    {
        using var mounts = TwoMounts.Load();
        var ride = new Ride();
        ride.Column(200);
        ride.Fly(6);
        var rises = ride.Velocity.Y;
        Assert.True(rises > 3);
        Assert.True(ride.Lands());
        for (var i = 0; i < 90; i++)
        {
            var before = ride.Velocity.Y;
            ride.Fly(1.0 / 30, side: 0);
            Assert.True(Math.Abs(ride.Velocity.Y - before) < 1.2, $"{before:0.00} to {ride.Velocity.Y:0.00} m/s in one step");
        }
        Assert.True(ride.Velocity.Y < -1);
    }

    [Fact]
    public void PaidBeatsAndBoostsStillCostAndTheServerCanSwitchTheWindOff()
    {
        using var mounts = TwoMounts.Load();
        var (ride, still) = (new Ride(), new Ride());
        ride.Column(100);
        var bar = ride.Wind.Share;
        ride.Fly(1, held: PlayerInputButtons.Jump);
        still.Fly(1, held: PlayerInputButtons.Jump);
        Assert.Equal(still.Wind.Share, ride.Wind.Share);
        Assert.True(ride.Wind.Share < bar);
        bar = ride.Wind.Share;
        ride.Fly(2, forward: 1, held: PlayerInputButtons.Sprint);
        still.Fly(2, forward: 1, held: PlayerInputButtons.Sprint);
        Assert.Equal(still.Wind.Share, ride.Wind.Share);
        Assert.True(ride.Wind.Share < bar);
        ride.Rules.RisingAirEnabled = false;
        ride.Fly(8);
        Assert.True(ride.Velocity.Y < 0);
    }

    [Fact]
    public void AFlightWithoutThePartReceivesExactlyTheSameOrders()
    {
        using var mounts = TwoMounts.Load();
        var (still, wind) = (new Ride("pegasus"), new Ride("pegasus"));
        wind.Column(100);
        for (var i = 0; i < 120; i++)
        {
            still.Fly(1.0 / 30);
            wind.Fly(1.0 / 30);
            Assert.Equal(still.Velocity, wind.Velocity);
            Assert.Equal(still.Flight.Picture, wind.Flight.Picture);
            Assert.Equal(still.Wind.Share, wind.Wind.Share);
        }
        Assert.Equal(0, wind.Lifts);
    }
}
