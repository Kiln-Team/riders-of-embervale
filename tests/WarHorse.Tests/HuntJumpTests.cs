// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

public sealed class HuntJumpTests
{
    private static FakeHunt Loose(FakeEarth earth)
    {
        var hunt = new FakeHunt(seed: 3, clearing: true, land: earth) { Dry = true };
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        hunt.Put(FakeHunt.Ada, hunt.Beside(4, 12));
        return hunt;
    }

    private static void Blow(FakeHunt hunt, HuntBlow blow)
    {
        Assert.Equal(HuntDo.Begins, hunt.Mind.Order(new(blow, null), FakeHunt.Ada));
        hunt.Until(h => h.Mind.Blow == HuntBlow.None, 12);
    }

    [Theory]
    [InlineData((int)HuntBlow.Leap, 4f, 2.5f)]
    [InlineData((int)HuntBlow.Drops, 3.75f, 2.25f)]
    [InlineData((int)HuntBlow.Belly, 3.5f, 5f)]
    public void SheBreaksWhatStandsThereAndScorchesTheSurface(int blow, float breaks, float paint)
    {
        var earth = new FakeEarth();
        var hunt = Loose(earth);
        Blow(hunt, (HuntBlow)blow);
        HuntGroundTests.Run(hunt.Mind.Scarred!, hunt.Floor!, 1);
        Assert.Contains(earth.Broke, b => !b.Burnt && b.Radius == breaks);
        Assert.Equal(blow == (int)HuntBlow.Belly, earth.Broke.Exists(b => b.Burnt));
        Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.GroundBurnt && m.Size == paint);
        Assert.All(earth.Dug, d => Assert.True(d.Paint));
        Assert.Equal(0, earth.Deepest());
    }

    [Fact]
    public void TwoLandingsLeaveTheFullAllowanceForHerHands()
    {
        var earth = new FakeEarth();
        var hunt = Loose(earth);
        Blow(hunt, HuntBlow.Leap);
        Blow(hunt, HuntBlow.Drops);
        var before = earth.Broke.Count;
        Blow(hunt, HuntBlow.Slam);
        HuntGroundTests.Run(hunt.Mind.Scarred!, hunt.Floor!, 1);
        Assert.Contains(earth.Broke.Skip(before), b => b.Radius == 4 && !b.Burnt);
        Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.CraterOpens);
        Assert.True(earth.Deepest() > 1);
    }

    [Theory]
    [InlineData((int)HuntAct.Down)]
    [InlineData((int)HuntAct.Strip)]
    public void SheComesBackDownOnHerFeetWithoutACrater(int act)
    {
        var earth = new FakeEarth();
        var hunt = Loose(earth);
        Assert.Equal(HuntDo.TakesOff, hunt.Mind.Order(new(HuntBlow.None, (HuntAct)act), FakeHunt.Ada));
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Lands, 90);
        var (before, broken) = (earth.Dug.Count, earth.Broke.Count);
        hunt.Until(HuntStage.Loose, 30);
        HuntGroundTests.Run(hunt.Mind.Scarred!, hunt.Floor!, 1);
        Assert.Contains(DragonMoment.HitsGround, hunt.Moments);
        // Ground work from the strip can still arrive as she lands. Check the place her weight hits.
        var landing = Assert.Single(earth.Broke.Skip(broken), b => !b.Burnt && b.Radius == 4);
        var there = earth.Dug.Skip(before).Where(d => DragonPrey.Flat(d.At - landing.At) < 0.1f);
        Assert.Contains(there, d => d.Paint && d.Radius == 2.5f);
        Assert.DoesNotContain(there, d => !d.Paint);
    }

    [Fact]
    public void TheSlamInFrontOfHerStillDigs()
    {
        var earth = new FakeEarth();
        var hunt = Loose(earth);
        Blow(hunt, HuntBlow.Slam);
        HuntGroundTests.Run(hunt.Mind.Scarred!, hunt.Floor!, 1);
        Assert.Contains(earth.Shown, m => m.What == HuntGroundWord.CraterOpens);
        Assert.True(earth.Deepest() > 1);
    }
}
