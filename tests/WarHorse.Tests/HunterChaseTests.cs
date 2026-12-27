// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>Who is hit by her leap and who isn't, over many hunts that all begin a little differently (<see cref="HunterChase"/>). She is won by being missed: whoever does something in time has to get away, and whoever just runs on never does.</summary>
public sealed class HunterChaseTests : IDisposable
{
    private const int Hunts = 20;
    private readonly IDisposable _lives = WildCat.Lives();
    public void Dispose() => _lives.Dispose();

    private static HunterChase[] All(Plays plays, Tries tries = Tries.Nothing, double before = 0) => [.. Enumerable.Range(1, Hunts).Select(seed => HunterChase.Runs(plays, tries, before, seed))];
    private static string Says(HunterChase[] all) => string.Join("\n", all.SelectMany(one => one.Notes));

    [Theory]
    [InlineData(Plays.Stands), InlineData(Plays.SprintsOff), InlineData(Plays.SprintsAcross), InlineData(Plays.SprintsAtHer)]
    internal void WhoStandsOrRunsStraightOnIsHit(Plays plays)
    {
        var all = All(plays);
        Assert.True(all.All(one => one is { Hit: true, Missed: false }), Says(all));
        // Out of a gallop there is no sign; and the order comes no longer before the blow than it takes to see it.
        Assert.All(all, one => Assert.Equal(plays is Plays.Stands or Plays.SprintsAtHer, one.Signs));
        Assert.InRange(all.Average(one => one.Blow - one.Leapt), 0.5, 0.75);
    }

    [Theory]
    [InlineData(Plays.Stands, Tries.RollsAside, 0.3), InlineData(Plays.SprintsOff, Tries.RollsAside, 0.3), InlineData(Plays.SprintsOff, Tries.RollsOn, 0.3)]
    [InlineData(Plays.Stands, Tries.RollsAside, 0.15), InlineData(Plays.SprintsOff, Tries.RollsAside, 0.15)]
    [InlineData(Plays.Stands, Tries.StepsAside, 0.4), InlineData(Plays.SprintsOff, Tries.TurnsAside, 0.4), InlineData(Plays.SprintsOff, Tries.Stops, 0.4)]
    internal void WhoGetsOutOfTheWayInTimeIsMissed(Plays plays, Tries tries, double before)
    {
        var all = All(plays, tries, before);
        Assert.True(all.All(one => one is { Hit: false, Missed: true }), Says(all));
        // She never strikes at the empty air: whoever sees that clip is hit.
        Assert.All(all, one => Assert.DoesNotContain(WildCat.Life.Hunts!.Struck.Id, one.Shown));
        Assert.All(all, one => Assert.Contains(WildCat.Life.Hunts!.Missed.Id, one.Shown));
    }

    [Theory]
    [InlineData(Plays.Stands, Tries.StepsAside), InlineData(Plays.SprintsOff, Tries.TurnsAside), InlineData(Plays.SprintsOff, Tries.Stops)]
    internal void WhoThinksOfItTooLateIsHit(Plays plays, Tries tries)
    {
        var all = All(plays, tries, 0.1);
        Assert.True(all.All(one => one.Hit), Says(all));
    }

    [Theory]
    [InlineData(Tries.TurnsAside), InlineData(Tries.Stops)]
    internal void ALastFifthOfASecondIsTooLate(Tries tries)
    {
        var all = All(Plays.SprintsOff, tries, 0.2);
        Assert.Equal(Hunts, all.Count(one => one.Hit));
    }

    [Fact]
    public void SometimesSheCatchesWhoeverZigzags()
    {
        var hunts = Enumerable.Range(1, 100).Select(seed => HunterChase.Runs(Plays.Zigzags, Tries.Nothing, 0, seed)).ToArray();
        Assert.All(hunts, hunt => Assert.True(hunt.Hit || hunt.Missed));
        Assert.InRange(hunts.Count(one => one.Hit), 40, 60);
    }

    /// <summary>What the next one who tells of a leap is answered with.</summary>
    [Theory]
    [InlineData(Plays.Stands, Tries.Nothing, "out of the sign", "hits, and they go down"), InlineData(Plays.SprintsOff, Tries.Nothing, "out of the run", "hits, and they go down")]
    [InlineData(Plays.SprintsOff, Tries.RollsAside, "out of the run", "misses, they got out of its way")]
    internal void EachLeapIsOneLineInTheLog(Plays plays, Tries tries, string from, string how)
    {
        foreach (var one in All(plays, tries, 0.3))
        {
            var line = Assert.Single(one.Notes);
            Assert.Contains(from, line);
            Assert.Contains(how, line);
            if (plays == Plays.SprintsOff && tries == Tries.Nothing) Assert.Contains("from behind", line);
        }
    }
}
