// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public class StrikeSightTests
{
    [Fact]
    public void TheLockBeatsTheCrosshairOnlyForAFoeInReach()
    {
        var world = new FakeWorld();
        HorseMoment who = new(new(2000), new(4), new(5));
        EntityId left = new(3000), ahead = new(3001);
        WorldPosition from = new(0, 21, 0);
        world.Places[left] = new(-8, 0, 20);
        world.Places[ahead] = new(0, 0, 20);
        world.Enemies.Add(ahead);
        StrikeSight sight = new(new(0, 25, -4), new(0, -1, 1), left);
        Assert.Equal(ahead, sight.Pick(world, who, from, 60, 8));
        world.Enemies.Add(left);
        Assert.Equal(left, sight.Pick(world, who, from, 60, 8));
        world.Places[left] = new(0, -90, 20);
        Assert.Equal(ahead, sight.Pick(world, who, from, 60, 8));
        Assert.True((sight with { Look = Vector3.UnitX }).Pick(world, who, from, 60, 8).IsNone);
        Assert.True(sight.Pick(world, who, from, 15, 8).IsNone);
    }

    [Fact]
    public void ATreeCanCoverAFoeThatTheVoxelsCanSee()
    {
        var world = new FakeWorld { SolidsTake = 1 };
        WorldPosition at = new(0, 3, 10);
        world.Solids.Add(new("tree", new(-1, 2, 11), new(1, 6, 13)));
        var room = new StrikeRoom(world, at, 40, new(1, 2, 2), 1);
        room.Look();
        Assert.False(room.Reaches(at, new(0, 0, 13)));
        room.Look();
        Assert.False(room.Reaches(at, new(0, 0, 13)));
        Assert.True(room.Reaches(at, new(0, 0, 8)));
        Assert.Equal(Probe.No, room.Free(at, Vector3.UnitZ, 0));
        Assert.Equal(1, world.SolidsAsked);
    }
}
