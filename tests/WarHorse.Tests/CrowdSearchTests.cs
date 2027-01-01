// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Who is near wild animals is looked for beside the world's step.</summary>
public sealed class CrowdSearchTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(10);
    private static readonly WorldPosition Home = new(0, 0, 0), Away = new(500, 0, 0);

    private static (KilnHarness Kiln, Beside Beside) Game()
    {
        KilnHarness kiln = new();
        var mod = kiln.Load<StandMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        Beside beside = new("test");
        kiln.As(mod, () => { beside.Begins(mod.Context); return 0; });
        return (kiln, beside);
    }

    private static List<Bystander>? Until(KilnHarness kiln, CrowdSearch search)
    {
        Assert.True(SpinWait.SpinUntil(() => !kiln.Run(() => search.Out), Soon));
        return kiln.Run(search.Takes);
    }

    [Fact]
    public void EachCreatureIsFoundOnceWithWhatItIsNearToAndNoPlayer()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        CrowdSearch search = new(beside, () => null, () => true, (middle, reach, found) =>
        {
            Assert.Equal(60, reach);
            foreach (var who in middle == Home ? new uint[] { 2000, 2001, 7 } : [2001, 2002]) found.Add(new(who));
            return true;
        });
        Assert.True(kiln.Run(() => search.Asks([Home], [Away], 60)));
        Assert.Equal([new(new(2000), true, false), new(new(2001), true, true), new(new(2002), false, true)], Until(kiln, search)!.OrderBy(n => n.Who.Value).ToArray());
        beside.Ends();
    }

    [Fact]
    public void WhereItCantLookTheStepDoes()
    {
        Assert.False(new CrowdSearch(new Beside("test"), () => null, () => true, (_, _, _) => throw new InvalidOperationException("never")).Asks([Home], [], 60));
        var (kiln, beside) = Game();
        using var _ = kiln;
        CrowdSearch unknown = new(beside, () => null, () => true, (_, _, _) => false);
        Assert.True(kiln.Run(() => unknown.Asks([Home], [], 60)));
        Assert.Null(Until(kiln, unknown));
        beside.Ends();
    }

    /// <summary>Whoever waits for it must not wait for ever.</summary>
    [Fact]
    public void WhenItsThreadEndsNobodyWaitsForIt()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        using ManualResetEventSlim may = new();
        CrowdSearch search = new(beside, () => null, () => true, (_, _, found) => { may.Wait(Soon); found.Add(new(2000)); return true; });
        Assert.True(kiln.Run(() => search.Asks([Home], [], 60)));
        search.Forget();
        beside.Rests();
        may.Set();
        Assert.Null(Until(kiln, search));
        Assert.True(kiln.Run(() => search.Asks([Home], [], 60)));
        Assert.Single(Until(kiln, search)!);
        beside.Ends();
    }

    /// <summary>Whoever looks again and again goes on with what it knew, and has each answer once.</summary>
    [Fact]
    public void AroundSomebodyItIsLookedForBesideTheStep()
    {
        var (kiln, beside) = Game();
        using var _ = kiln;
        using ManualResetEventSlim may = new();
        Around around = new(new(beside, () => null, () => true, (_, _, found) => { may.Wait(Soon); found.Add(new(2000)); return true; }), (_, _) => throw new InvalidOperationException("never in the step"));
        kiln.Run(() => { around.Looks(Home, 12); around.Looks(Home, 12); return 0; });
        Assert.Null(kiln.Run(around.Takes));
        may.Set();
        IReadOnlyList<EntityId>? said = null;
        Assert.True(SpinWait.SpinUntil(() => (said = kiln.Run(around.Takes)) is not null, Soon));
        Assert.Equal([new EntityId(2000)], said!);
        Assert.Null(kiln.Run(around.Takes));
        beside.Ends();
    }

    [Fact]
    public void WhereThatCantBeTheAnswerIsThereAtOnce()
    {
        Around around = new(null, (at, reach) => [new((uint)(at.X + reach))]);
        around.Looks(Away, 12);
        Assert.Equal([new EntityId(512)], around.Takes()!);
        Assert.Null(around.Takes());
    }
}
