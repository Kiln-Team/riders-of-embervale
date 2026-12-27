// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class BasesSeenTests
{
    private static PlayerBase Home(uint altar, double x) => new(new(altar), new(x, 10, 0), new Vector3(20, 40, 20), false);
    private static WildVisitor At(double x) => new(new(900), 1, new(x, 10, 0));

    /// <summary>A thicket that a base had kept through a restart stayed for good: the fox doesn't come back so near to a base, and only what it put there itself was looked through.</summary>
    [Fact]
    public void EachBaseIsLookedThroughOnceWhenSomebodyHasBeenInItForAWhile()
    {
        var seen = new BasesSeen();
        PlayerBase[] homes = [Home(1, 0), Home(2, 500)];
        Assert.Null(seen.Due(homes, [At(0)], 1000));
        Assert.Null(seen.Due(homes, [At(0)], 1000 + BasesSeen.AfterMs - 1));
        Assert.Null(seen.Due(homes, [At(100)], 1000 + BasesSeen.AfterMs));      // nobody is there now: it may not be loaded
        // They are back by the flame altar, much later: again it may not be loaded yet.
        Assert.Null(seen.Due(homes, [At(5)], 500_000));
        Assert.Null(seen.Due(homes, [At(5)], 500_000 + BasesSeen.AfterMs - 1));
        Assert.Equal(homes[0], seen.Due(homes, [At(5)], 500_000 + BasesSeen.AfterMs));
        Assert.Null(seen.Due(homes, [At(5)], 900_000));
        Assert.Null(seen.Due(homes, [At(500)], 900_000));
        Assert.Equal(homes[1], seen.Due(homes, [At(500)], 900_000 + BasesSeen.AfterMs));
    }

    [Fact]
    public void EveryThingOfOursThatABaseCanKeepIsKnownByItsKind()
    {
        var things = LiveWild.Kinds();
        Assert.Superset(new HashSet<string> { "kiln-warhorse.fox-thicket", "kiln-warhorse.fox-drift", "kiln-warhorse.fox-boot", "kiln-warhorse.croc-meat", TrapParts.Net, TrapParts.Bait }, things);
        Assert.All(things, thing => Assert.StartsWith("kiln-warhorse.", thing));
    }
}
