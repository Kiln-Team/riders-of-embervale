// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class SharedUpdraftTests
{
    public sealed class AirMod : Mod;

    /// <summary>Gliding along a cliff stays as it is in the game. Only what soars is carried there; vents, updrafts and nests carry everybody.</summary>
    [Fact]
    public void ACliffCarriesTheMountThatSoarsAndNoGliderBesideIt()
    {
        using var mounts = TwoMounts.Load();
        using var kit = new KilnHarness();
        var mod = kit.Load<AirMod>(new ModManifest(HorseKinds.ModId));
        WorldPosition here = new(0, 100, 0);
        var pilot = kit.Players.Join("Pilot", position: here).Entity;
        kit.Boot();
        kit.Queries.Voxels = ray => ray.From.X >= 8 && ray.From.Y >= 104 && ray.To.Y <= 104
            ? FakeVoxelAnswer.Hit(ray.From with { Y = 104 }, 0x2f2607aa, 0x6c01) : FakeVoxelAnswer.Clear;
        var air = new RisingAir();
        var ridge = Mounts.Of("gryphon-gold").Air!.Soaring!.Ridge;
        kit.As(mod, () =>
        {
            var live = new LiveWorld(null!, mod.Context.Log);
            var host = new LiveSaddle(null!, live, mod.Context.Log);
            // It soars there for longer than a column lasts, so the current is renewed on the way.
            for (var i = 0; i < 30 * (ridge.Seconds + 4); i++)
            {
                air.Near(new(2048), here);
                air.Step(host, 1.0 / 30, ridge, live);
                Assert.Empty(AirCurrents.All);
            }
            air.Add(new(here with { X = 60, Y = 90 }, here with { X = 60, Y = 122 }, 10, 7, 8, default));
            air.Step(host, 1.0 / 30, ridge, live);
        });
        Assert.NotEmpty(kit.Queries.Rays);
        Assert.Equal(ridge.Strength, air.LiftAt(here));
        var vent = Assert.Single(kit.Run(() => AirCurrents.All));
        var t = (uint)vent.StartClock + 30;
        Assert.Equal(0, kit.AirStep(pilot, t, here).Lift);
        Assert.Equal(0, kit.AirStep(pilot, t, here, prediction: true).Lift);
        Assert.Equal(7, kit.AirStep(pilot, t + 1, here with { X = 60 }).LiftRate, 5);
        kit.As(mod, air.Reset);
        Assert.Empty(kit.Run(() => AirCurrents.All));
    }

    [Fact]
    public void AnOpenGliderAndItsPredictionGetTheSameAirAsTheMount()
    {
        using var kit = new KilnHarness();
        var pilot = kit.Players.Join("Pilot").Entity;
        kit.Boot();
        var air = new RisingAir();
        WorldPosition at = new(0, 10, 0);
        air.Add(new(default, new(0, 32, 0), 10, 7, 8, default));
        kit.Run(() => air.Tick(0.05, gliders: true));
        var order = Assert.Single(kit.Run(() => AirCurrents.All));
        var t = (uint)order.StartClock;
        Assert.Equal(0, kit.AirStep(pilot, t - 1, at).Lift);
        Assert.InRange(kit.AirStep(pilot, t + 10, at).Speed, 1, 5);
        Assert.Equal(air.LiftAt(at), kit.AirStep(pilot, t + 30, at).LiftRate, 5);
        var edge = at with { X = 8, Y = 28 };
        var actual = kit.AirStep(pilot, t + 31, edge);
        Assert.Equal(air.LiftAt(edge), actual.LiftRate, 5);
        Assert.Equal(actual.Lift, kit.AirStep(pilot, t + 31, edge, prediction: true).Lift);
        Assert.Equal(0, kit.AirStep(pilot, t + 32, at, gliding: false).Lift);
        Assert.Equal(0, kit.AirStep(pilot, t + 33, at, seated: true).Lift);
        Assert.Equal(0, kit.AirStep(pilot, t + 34, at, dead: true).Lift);
        Assert.Equal(0, kit.AirStep(pilot, (uint)order.EndClock, at).Lift);
        kit.Run(() => air.Tick(8, gliders: true));
        Assert.Empty(kit.Run(() => AirCurrents.All));
    }

    [Fact]
    public void ALastingColumnCanBeSwitchedOffRemovedOrLeftInTheOldWorld()
    {
        using var kit = new KilnHarness();
        kit.Boot();
        var air = new RisingAir();
        AirColumn nest = new(default, new(0, 32, 0), 10, 6, double.PositiveInfinity, default);
        var id = air.Add(nest);
        kit.Run(() => air.Tick(0.1, gliders: true));
        var handle = Assert.Single(kit.Run(() => AirCurrents.All)).Id;
        kit.Run(() => air.Tick(55, gliders: true));
        Assert.Equal(handle, Assert.Single(kit.Run(() => AirCurrents.All)).Id);
        kit.Run(() => air.Tick(0.1, enabled: false, gliders: true));
        Assert.Empty(kit.Run(() => AirCurrents.All));
        Assert.Equal(0, air.LiftAt(new(0, 10, 0)));
        kit.Run(() => air.Tick(0.1, gliders: true));
        Assert.Single(kit.Run(() => AirCurrents.All));
        kit.Run(() => air.Remove(id));
        Assert.Empty(kit.Run(() => AirCurrents.All));
        air.Add(nest);
        kit.Run(() => air.Tick(0.1, gliders: true));
        kit.Run(air.Reset);
        Assert.Empty(kit.Run(() => AirCurrents.All));
        Assert.Equal(0, air.LiftAt(new(0, 10, 0)));
    }
}
