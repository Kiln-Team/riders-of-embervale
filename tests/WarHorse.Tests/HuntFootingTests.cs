// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

public sealed class HuntFootingTests
{
    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.8f)]
    public void SheAvoidsDeepHolesUnlessThereIsNoOtherWay(float depth)
    {
        var earth = new FakeEarth();
        var (floor, ground) = HuntGroundTests.Clearing(earth);
        var middle = floor.Middle;
        earth.Rises(new(middle.X, middle.Z), 2, -depth);
        floor.Changed(middle, 2);
        HuntGroundTests.Run(ground, floor, 1);
        Assert.Equal(depth, floor.Dug(middle), 2);
        var lands = floor.Footing(middle, 5);
        Assert.NotNull(lands);
        Assert.True(floor.Dug(lands.Value) <= 0.4f);
        Assert.Equal(depth < 0.4f, floor.CanWalk(middle - Vector3.UnitX * 4, Vector3.UnitX, 8));
        Assert.True(floor.CanWalk(middle, Vector3.UnitX, 4));
        Assert.Equal(floor.Near(middle, 5, OnlyMiddle), floor.Footing(middle, 5, OnlyMiddle));
        bool OnlyMiddle(Vector3 feet) => DragonPrey.Flat(feet - middle) < 1;
    }

    [Fact]
    public void TheCrackFromHerHandsDoesNotRunBackUnderHer()
    {
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var earth = new FakeEarth();
            var (floor, ground) = HuntGroundTests.Clearing(earth, seed);
            var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(15 * seed));
            var hands = floor.Middle + ahead * HuntNumbers.SlamAhead;
            ground.Struck(HuntScar.Slam, hands, ahead);
            HuntGroundTests.Run(ground, floor, 2);
            Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.CraterOpens);
            Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.FurrowOpens);
            Assert.True(floor.Dug(hands) > 1);
            Assert.True(floor.Dug(floor.Middle) <= 0.4f);
        }
    }
}
