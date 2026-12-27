// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Who counts as a helper of a player (src/Wild/Helpers.cs): what they do to a wild animal is nobody's blow.</summary>
public sealed class HelpersTests
{
    private static readonly EntityId Ann = new(16), Beast = new(4711), None = EntityId.None;

    [Fact]
    public void WhatFightsForAPlayerDealsNoBlowOfTheirs()
    {
        // Two wolves somebody called: the game puts their bites down to the player.
        Assert.True(Helpers.Deals(new(Beast, Ann, Faction.PlayerAlly)));
        // A companion, or one whose owner has left.
        Assert.True(Helpers.Deals(new(Beast, None, Faction.PlayerAlly)));
        Assert.True(Helpers.Deals(new(Beast, None, Faction.AutomatedPlayer)));
        // A beast somebody has made their own, on whatever side it still is.
        Assert.True(Helpers.Deals(new(Beast, Ann, Faction.WildBeast)));
        // A totem or a skull: the game names the player alone.
        Assert.True(Helpers.Deals(new(Ann, Ann, Summoned: true)));
    }

    [Fact]
    public void APlayersOwnBlowAndAnEnemysStayWhatTheyWere()
    {
        // With the sword, and with an arrow that is a thing of its own in the world.
        Assert.False(Helpers.Deals(new(Ann, Ann)));
        Assert.False(Helpers.Deals(new(Beast, Ann)));
        Assert.False(Helpers.Deals(new(Beast, None, Faction.Fogger)));
        Assert.False(Helpers.Deals(new(None, None)));
        Assert.False(Helpers.Deals(default));
    }
}
