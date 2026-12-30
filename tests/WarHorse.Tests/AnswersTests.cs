// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the game's answers about a thing or a body of ours mean, and what they don't: an answer that isn't there is no "no".</summary>
public sealed class AnswersTests
{
    /// <summary>Of an enemy that comes for a turtle. Whoever the game can't say anything about still has to be reckoned with: the turtle was won in the step after the last of them had come.</summary>
    [Theory]
    // The game says so: it lives, or is dead, or gone.
    [InlineData(true, false, true, 60_000, true), InlineData(true, true, true, 60_000, false), InlineData(false, null, true, 60_000, false)]
    // It can't say in this step, of the body or of anything.
    [InlineData(true, null, true, 60_000, true), InlineData(null, null, true, 60_000, true), InlineData(null, null, false, 60_000, true)]
    // Just made, and not in the game's lists yet; or never come at all.
    [InlineData(false, null, false, 100, true), InlineData(false, null, false, 60_000, false)]
    // Killed in the moment it came; and its body taken away with all it held, so that its number may be somebody else's: nobody is told to leave in its place.
    [InlineData(false, null, true, 100, false), InlineData(true, true, true, 100, false)]
    public void OnlyWhatTheGameSaysIsDeadOrGoneIs(bool? exists, bool? dead, bool seen, long ago, bool lives) =>
        Assert.Equal(lives, LiveRaid.Lives(exists, dead, seen, ago));

    /// <summary>Killed enemies of a turtle were no harvest by their experience, but their bodies still held what is on their kind's list (last-1).</summary>
    [Fact]
    public void WhoCameForAnAnimalLeavesNothing()
    {
        var spoils = new RaiderSpoils();
        var (raider, nameless, late) = (new EntityRef(new EntityId(7), 70), new EntityId(8), RaiderSpoils.KeptMs + 1);
        spoils.None(raider.Id, raider, 0);
        spoils.None(nameless, EntityRef.None, 0);

        // Its body, and once more for a bag beside it. A server may have stood still meanwhile: it is the same one, however long ago it came.
        Assert.True(spoils.Takes(raider.Id, raider, 200_000));
        Assert.True(spoils.Takes(raider.Id, raider, late));
        // The body has gone, and only the bag beside it is left: then nobody has that number (EntityRef.Of gives none, not the number without its serial).
        Assert.True(spoils.Takes(raider.Id, EntityRef.None, 200_000));
        // The game couldn't say who it was as it came.
        Assert.All((EntityRef[])[EntityRef.None, new(nameless, 0), new(nameless, 80)], has => Assert.True(spoils.Takes(nameless, has, 200_000)));

        // Nobody else's: not those of the game, and not whoever was given the number after it.
        Assert.False(spoils.Takes(new EntityId(9), new(new EntityId(9), 90), 200_000));
        Assert.False(spoils.Takes(raider.Id, raider with { Serial = 71 }, 200_000));
        // Where only the number tells, it does so no longer than a raid can last.
        Assert.False(spoils.Takes(raider.Id, EntityRef.None, late));
        Assert.False(spoils.Takes(nameless, new(nameless, 80), late));
        spoils.None(new EntityId(10), new(new EntityId(10), 100), 0);
        spoils.Clear();
        Assert.False(spoils.Takes(new EntityId(10), new(new EntityId(10), 100), 0));
    }

    /// <summary>What they leave is kept for longer than the longest raid there can be: until the first strike, to its end in any case, until the last has run off, and until the game has made a bag of the body.</summary>
    [Fact]
    public void ItIsKnownForLongerThanARaidLasts()
    {
        var ends = WildTurtle.Life.Islands!.GivesUp;
        Assert.True((ends.Quiet + ends.AtMost + 30) * 1000 + LiveRaid.LeavesMs < RaiderSpoils.KeptMs);
    }

    /// <summary>In the turtle's first lab its enemies strolled about for 20 seconds, then took the bot beside it for their target and stood there until it was won by waiting. Now each is told whom it goes for as soon
    /// as it is there, and again before that is over: what it came for, until a player strikes it; then that player, for as long as they are there.</summary>
    [Fact]
    public void AnEnemyGoesForWhatItCameForUntilAPlayerStrikesIt()
    {
        var (aim, there, fights) = (new RaiderAim(), true, true);
        List<(long Ago, EntityId Foe)> told = [];
        void Goes(long from, long to)
        {
            told.Clear();
            for (var ago = from; ago < to; ago += 50)
                if (aim.Asks(_ => there, ago, fights)) told.Add((ago, aim.Foe));
        }

        Goes(0, 20_000);
        Assert.Equal(0, told[0].Ago);
        Assert.All(told, one => Assert.True(one.Foe.IsNone));
        Assert.All(told.Zip(told.Skip(1)), two => Assert.InRange(two.Second.Ago - two.First.Ago, 1, 2500));
        // What is no player's blow turns it on nobody.
        aim.Struck(EntityId.None);
        Goes(20_000, 21_000);
        Assert.True(aim.Foe.IsNone);

        aim.Struck(new(7));
        Goes(21_000, 40_000);
        Assert.Equal((21_000, new EntityId(7)), told[0]);
        Assert.All(told, one => Assert.Equal(new(7), one.Foe));
        Assert.All(told.Zip(told.Skip(1)), two => Assert.InRange(two.Second.Ago - two.First.Ago, 1, 2500));
        // Somebody else strikes it: it turns on them.
        aim.Struck(new(8));
        Goes(40_000, 41_000);
        Assert.Equal((40_000, new EntityId(8)), told[0]);

        // They lie there or have gone: back to what it came for, at once.
        there = false;
        Goes(41_000, 42_000);
        Assert.Equal((41_000, EntityId.None), told[0]);

        // One that only stands there is told much sooner again: the game had dropped its target, and it stood with its back to it until it was sent away (many-1).
        fights = false;
        Goes(44_000, 50_000);
        Assert.All(told.Zip(told.Skip(1)), two => Assert.InRange(two.Second.Ago - two.First.Ago, 1, 600));
    }

    /// <summary>One had strolled onto a cliff 20 metres off and held the turtle in its shell for two and a half minutes (isle-3). Who comes no nearer for ten seconds has given up, once and for good.</summary>
    [Fact]
    public void AnEnemyThatGetsNoNearerGivesUp()
    {
        // At its shell, or after a player who leads it away: never.
        var way = new RaiderWay();
        long ago = 0;
        for (; ago < 60_000; ago += 50) Assert.False(way.Goes(ago < 30_000 ? 1.5 : 30, true, ago));
        // The player is gone, and it walks back: 30 metres at 2 a second.
        for (; ago < 74_000; ago += 50) Assert.False(way.Goes(30 - (ago - 60_000) / 500.0, false, ago));
        // It stands there at two metres, and steps to and fro.
        var left = ago;
        while (!way.Goes(2 + ago / 50 % 2 * 0.5, false, ago)) ago += 50;
        Assert.InRange(ago - left, RaiderWay.StuckMs - 1000, RaiderWay.StuckMs);
        Assert.True(way.GivenUp);
        Assert.False(way.Goes(2, false, ago + 50));

        // One that never sets off.
        way = new();
        for (ago = 400; ago < RaiderWay.StuckMs + 400; ago += 50) Assert.False(way.Goes(28, false, ago));
        Assert.True(way.Goes(28, false, ago));
    }

    /// <summary>As long as Kiln holds a body in the air no order on foot moves it: its leap over, it has to be let fall. It hung there for good. Suspended (API 0.2.80+) also stays in the air.</summary>
    [Fact]
    public void WhatKilnHoldsInTheAirHasToBeLetDown()
    {
        Assert.Equal([FlightPhase.TakingOff, FlightPhase.Airborne, FlightPhase.Landing, FlightPhase.Suspended],
            Enum.GetValues<FlightPhase>().Where(LiveWild.HangsInTheAir).OrderBy(phase => phase switch { FlightPhase.TakingOff => 0, FlightPhase.Airborne => 1, FlightPhase.Landing => 2, _ => 3 }));
    }

    /// <summary>From Kiln API 0.2.80 on, a body whose chunk waits reads FlightPhase.Suspended instead of Airborne: our flight must treat it as in the air, not lost.</summary>
    [Fact]
    public void SuspendedFlightCountsAsInTheAir()
    {
        var now = LiveFlight.Of(new FlightReading { Step = 42, Phase = FlightPhase.Suspended });
        Assert.Equal(AirPlace.Air, now.Place);
    }
}
