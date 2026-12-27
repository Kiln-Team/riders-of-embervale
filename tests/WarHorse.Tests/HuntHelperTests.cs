using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Somebody is down, and somebody else helps them up.</summary>
public sealed class HuntHelperTests
{
    /// <summary>Cy lies there, and Ada bends over him; Bo fights on.</summary>
    private static FakeHunt Helps(ulong seed, float right, float ahead, double step = 1 / 30.0)
    {
        var hunt = HuntLooseTests.Loose(step, seed, null, true, (FakeHunt.Ada, right, ahead), (FakeHunt.Bo, 3, 9), (FakeHunt.Cy, right + 1, ahead));
        hunt.For(2);
        hunt.Hunters[FakeHunt.Cy] = hunt.Hunters[FakeHunt.Cy] with { Up = false };
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Helps = FakeHunt.Cy };
        hunt.Harmed.Clear();
        hunt.Played.Clear();
        hunt.Moments.Clear();
        return hunt;
    }

    [Theory]
    [InlineData(-5, 12, 1 / 30.0)]
    [InlineData(-5, 12, 0.1)]
    [InlineData(12, -4, 1 / 30.0)]
    [InlineData(3, 20, 1 / 30.0)]
    public void SheRoarsAtWhoeverHelpsAndThenTheBlowIsTheirs(float right, float ahead, double step)
    {
        var (roared, struck) = (0, 0);
        List<string> told = [];
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var hunt = Helps(seed, right, ahead, step);
            var began = hunt.Clock;
            hunt.Until(h => !h.Mind.Warned.IsNone || h.Clock > began + 14, 15);
            if (hunt.Mind.Warned.IsNone) continue;
            roared++;
            Assert.Equal(FakeHunt.Ada, hunt.Mind.Warned);
            var roars = hunt.Clock;
            told.Add($"{roars - began:0.0}");
            // One breath of time after it, and in that nothing comes but what was on its way over the ground before.
            hunt.Until(h => h.Mind.Warned.IsNone, 5);
            Assert.True(hunt.Clock - roars >= HuntClips.RoarHardEnds + HuntHelpers.Breath - 0.15, $"seed {seed}: {hunt.Clock - roars:0.00} s");
            Assert.Equal(1, hunt.Moments.Count(m => m == DragonMoment.Roars));
            Assert.DoesNotContain(hunt.Harmed, h => h.At > roars + 0.2 && !h.Harm.Lingers && !HuntStroke.IsSlam(h.Harm.Blow));
            Assert.NotEqual(HuntBlow.None, hunt.Mind.Blow);
            hunt.For(4);
            if (hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Ada && h.At > roars)) struck++;
            // Not at once again, however long they go on.
            hunt.Until(h => !h.Mind.Warned.IsNone || h.Clock > roars + 45, 60);
            Assert.True(hunt.Clock - roars >= HuntHelpers.Rests, $"seed {seed}: again after {hunt.Clock - roars:0.0} s");
            Assert.DoesNotContain(hunt.Harmed, h => h.Harm.Who == FakeHunt.Cy);
        }
        Assert.True(roared >= 9 && struck >= roared * 0.7, $"{roared} of 10 roared at, {struck} struck; {string.Join(' ', told)}");
    }

    /// <summary>Whoever lets go when she roars, and runs, gets away with it.</summary>
    [Fact]
    public void WhoeverLetsGoIsLetGo()
    {
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var hunt = Helps(seed, -5, 12);
            hunt.Until(h => !h.Mind.Warned.IsNone, 20).For(0.5);
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Helps = EntityId.None };
            // Her roar ends as it would have.
            hunt.For(HuntClips.RoarHardEnds - 0.4);
            Assert.True(hunt.Mind.Warned.IsNone);
        }
    }

    /// <summary>Back on their feet, with hardly any health, they have a moment in which nothing of hers hurts them, wherever they stand.</summary>
    [Fact]
    public void WhoeverHasJustStoodUpHasAMoment()
    {
        var later = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var hunt = Helps(seed, 0, 6);
            hunt.For(3 + seed / 3.0);
            hunt.Hunters[FakeHunt.Cy] = hunt.Hunters[FakeHunt.Cy] with { Up = true, Health = 0.1 };
            var up = hunt.Clock;
            hunt.For(12);
            Assert.DoesNotContain(hunt.Harmed, h => h.Harm.Who == FakeHunt.Cy && h.At < up + HuntHelpers.Up);
            later += hunt.Harmed.Count(h => h.Harm.Who == FakeHunt.Cy);
        }
        Assert.True(later >= 6, $"{later}");
    }
}
