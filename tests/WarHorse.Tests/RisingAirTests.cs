// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class RisingAirTests
{
    private static readonly AirColumn Vent = new(new(20, 0, -8), new(20, 32, -8), 10, 6, 8, new(7));
    private static readonly WorldPosition Centre = new(20, 10, -8);

    [Fact]
    public void AColumnHasSoftSidesFootAndCeiling()
    {
        var air = new RisingAir();
        Assert.True(air.Add(Vent) > 0);
        Assert.Equal(6, air.LiftAt(Centre));
        Assert.Equal(0, air.LiftAt(Vent.Foot));
        Assert.Equal(3, air.LiftAt(Centre with { Y = 1 }));
        Assert.Equal(3, air.LiftAt(Centre with { Y = 28 }));
        Assert.Equal(0, air.LiftAt(Vent.Top));
        Assert.Equal(3, air.LiftAt(Centre with { X = 28 }));
        Assert.Equal(0, air.LiftAt(Centre with { Z = -18 }));
    }

    [Fact]
    public void EverybodySharesTheStrongestUntilItEnds()
    {
        var air = new RisingAir();
        var id = air.Add(Vent with { Seconds = double.PositiveInfinity, Strength = 4 });
        var vent = air.Add(Vent);
        Assert.NotEqual(id, vent);
        Assert.Equal(6, air.LiftAt(Centre));
        Assert.Equal(0, new RisingAir().LiftAt(Centre));
        air.Tick(7.5);
        Assert.Equal(6, air.LiftAt(Centre));
        air.Tick(0.125);
        Assert.Equal(4.5, air.LiftAt(Centre));
        air.Tick(0.125);
        Assert.Equal(4, air.LiftAt(Centre));
        air.Tick(0.25);
        Assert.Equal(4, air.LiftAt(Centre));
        air.Remove(vent);
        Assert.Equal(4, air.LiftAt(Centre));
        air.Remove(id);
        Assert.Equal(0, air.LiftAt(Centre));
        Assert.Equal(0, air.Add(Vent with { Radius = 0 }));
        Assert.Equal(0, air.Add(Vent with { Top = Vent.Foot }));
        Assert.Equal(0, air.Add(Vent with { Strength = double.NaN }));
    }
}
