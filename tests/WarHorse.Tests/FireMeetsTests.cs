// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What everybody sees where a tamed dragon's fire comes down: what it strikes, and that only what is really broken or dug is seen to break.</summary>
public sealed class FireMeetsTests
{
    private static OwnBlast Blast(double x, double z, OwnStruck what) => new(new(x, 100.6, z), 2.3f, what);

    [Fact]
    public void WhereNothingGivesWayItOnlyStrikes()
    {
        var fire = new FireMeets();
        foreach (var on in new[] { FireEnds.Ground, FireEnds.Stands, FireEnds.Water })
        {
            fire.Strikes(new(0, 100, 0), on);
            Assert.Equal(on, fire.Ends(1));
        }
    }

    /// <summary>A trench from its first blast on, and as long as the fire stays in the hole it has dug; where it then goes on without digging the ground is whole.</summary>
    [Fact]
    public void GroundThatIsDugIsATrench()
    {
        var fire = new FireMeets();
        fire.Strikes(new(0, 100, 0), FireEnds.Ground);
        fire.GivesWay(Blast(0, 1, OwnStruck.Ground), 1);
        Assert.Equal(FireEnds.Digs, fire.Ends(1));
        // As deep as it may go: no more blasts, and its bottom isn't taken for whole ground. Nor are its sides for a wall.
        fire.Strikes(new(0, 98.2, 1), FireEnds.Ground);
        Assert.Equal(FireEnds.Digs, fire.Ends(9));
        Assert.InRange(fire.Deep(9), 1.7f, 1.9f);
        fire.Strikes(new(0, 99, 2), FireEnds.Stands);
        Assert.Equal(FireEnds.Digs, fire.Ends(9));
        fire.Strikes(new(0, 100, 8), FireEnds.Ground);
        Assert.Equal(0, fire.Deep(9));
        Assert.Equal(FireEnds.Ground, fire.Ends(9));
        fire.Strikes(new(0, 100, 1), FireEnds.Ground);
        fire.Begins();
        Assert.Equal(FireEnds.Ground, fire.Ends(9));
    }

    [Fact]
    public void AWallFliesApartOnlyWhileItGivesWay()
    {
        var fire = new FireMeets();
        fire.Strikes(new(0, 103, 0), FireEnds.Stands);
        fire.GivesWay(Blast(0, 0.6, OwnStruck.Wall), 1);
        Assert.Equal(FireEnds.Breaks, fire.Ends(1.2));
        Assert.Equal(FireEnds.Stands, fire.Ends(1.01 + FireMeets.Lasts));
        // Under water nothing burns, whatever is dug there.
        fire.Strikes(new(0, 100, 0), FireEnds.Water);
        fire.GivesWay(Blast(0, 0, OwnStruck.Ground), 2);
        Assert.Equal(FireEnds.Water, fire.Ends(2));
    }

    [Fact]
    public void ABlastBelongsToTheFireBesideIt()
    {
        var (one, other) = (new FireMeets(), new FireMeets());
        Assert.Equal(double.PositiveInfinity, one.Off(new(0, 100, 0)));
        one.Strikes(new(0, 100, 0), FireEnds.Ground);
        other.Strikes(new(6, 100, 0), FireEnds.Ground);
        Assert.True(one.Off(new(1, 100, 0)) < other.Off(new(1, 100, 0)));
        Assert.Equal(double.PositiveInfinity, one.Off(new(FireMeets.Own + 1, 100, 0)));
    }
}
