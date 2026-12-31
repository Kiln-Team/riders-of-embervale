// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class VentsTests
{
    [Fact]
    public void DensCanShareAShelfAndGoSeparately()
    {
        Vents vents = new();
        WorldPosition place = new(10, 20, 30);
        var first = vents.Add(place);
        var second = vents.Add(place);
        Assert.False(vents.Near(place with { Y = 25 }, 4));
        vents.Remove(first);
        vents.Remove(first);
        Assert.True(vents.Near(place with { X = 14 }, 4));
        vents.Remove(second);
        Assert.False(vents.Near(place, 4));
    }

    [Fact]
    public void ALoadedBankCountsButNotAnUnknownCellOrBuilding()
    {
        WorldPosition place = new(10, 20, 30);
        var calls = 0;
        GroundHeightReading? Under(WorldPosition from, double down)
        {
            calls++;
            Assert.Equal(3, down);
            return from.Z == 28.5 ? new(true, null, true, 20) { Voxel = 0xff22 } : null;
        }
        Assert.True(Vents.ByLava(place, 34, 1.5, Under));
        Assert.Equal(5, calls);
        Assert.False(Vents.ByLava(place, 34, 1.5, (_, _) => new(true, null, true, 20) { Voxel = 0xffa2 }));
        Assert.False(Vents.ByLava(place, 34, 1.5, (_, _) => new(false, "NotLoaded", false, 0) { Voxel = 34 }));
    }
}
