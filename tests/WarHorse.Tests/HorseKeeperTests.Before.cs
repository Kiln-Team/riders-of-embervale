// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// The first start with taming in a world whose player has ridden a horse of the test builds before it, and the way back to one of those.
public sealed partial class HorseKeeperTests
{
    /// <summary>The note as the flight builds write it (flight-3, 6aa3453): with the coat an admin tried out.</summary>
    private static string FlightNote(Guid pet, string livery, string look) => Beta1(pet, livery, "\"Comet\"").Replace("\"Name\"", $"\"Look\":{look},\"Name\"", StringComparison.Ordinal);

    [Theory]
    [InlineData("bay", "null", "models/warhorse")]
    [InlineData("bay", "\"grey\"", "models/warhorse_grey")]
    [InlineData("pegasus", "null", null)]
    public void TheHorseSomebodyHasRiddenForDaysIsTheSameAfterTheUpdate(string coat, string tried, string? drawn)
    {
        _world.Rules.HorsesMustBeTamed = true;  // as the mod comes; the harness has it off
        var pet = Grant(coat);
        var note = FlightNote(pet.Value, coat, tried);
        LoadBeta1(note);
        // Its owner logs in, and Kiln brings it back where it stood. Nobody has blown the horn yet.
        Assert.True(Wait(() => Pets.Summon(_ada, pet, PetRequest.New())).Ok);
        _kiln.Step(3);

        var mine = Assert.Single(_world.StableOf(Ada).Horses);
        Assert.Equal((pet.Value, "Comet", coat), (mine.Pet, mine.Name, mine.Coat));
        var body = Assert.Single(_keeper.Bodies);
        Assert.Equal((mine.Id, coat), (body.Id, body.Livery));
        Assert.Equal(HorseNumbers.Of(HorseGifts.Average.For(coat)), body.Numbers);
        // It is as fast, as strong and as hard to hurt as it was, and looks it.
        Assert.Equal((1d, 1d, 1d, 1d), (body.Numbers.Speed, body.Numbers.Turning, body.Numbers.Health, body.Toughness(_world.Rules)));
        Assert.Equal((1d, 1d, 1d, 1d), (body.Numbers.Stamina, body.Numbers.Recovery, body.Numbers.Jump, body.Numbers.Strength));
        if (coat == "pegasus") Assert.Null(body.Numbers.Air);
        Assert.Equal(drawn is null ? null : HorseModels.IdOf(drawn), _world.LooksOn.GetValueOrDefault(body.Horse));

        // It is theirs without any taming: the horn knows it.
        Assert.Equal((HorseWhereabouts.Out, "Comet"), (State.Where, State.Name));
        Assert.NotEqual("horse/none", Call().Key);
        Assert.Equal((pet, 1), (TheHorse().Id, Horses.Count));

        // Back to the build before: it finds the same record with Kiln under the same name.
        var back = JsonSerializer.Deserialize<HorseRecord>(JsonSerializer.Serialize(_world.RecordOf(Ada)))!;
        Assert.Equal((pet.Value, coat, "Comet"), (back.Pet, back.Livery, back.Name));
        Assert.Equal(tried.Trim('"'), back.Look ?? "null");
    }

    /// <summary>A pegasus without a number for its wings, or with one that is none, flies like the average one. Its owner has to read that too: without a bar for them the window said it had no wings.
    /// In the save it stays as it is.</summary>
    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(-1, 0.5)]
    [InlineData(double.NaN, 0.5)]
    [InlineData(7, 1)]
    [InlineData(0.3, 0.3)]
    public void WhatASaveSaysOfItsWingsIsShownAsItFlies(double saved, double flies)
    {
        Give("black", Strong);
        Give("pegasus", Swift);
        var mine = Assert.Single(MyStable.Horses, h => h.Coat == "pegasus");
        mine.Gifts = Swift with { Flight = saved };
        // In its stall, and as the one that is called.
        foreach (var called in new[] { "black", "pegasus" })
        {
            Assert.Equal("horse/coming", Call(called).Key);
            var card = HorseCard.Of(Horse("pegasus"), _ada.Entity.Id);
            Assert.True(card.HasWings);
            Assert.Equal(flies, card.Gift(HorseGift.Flight), 0.003);
            Assert.False(HorseCard.Of(Horse("black"), _ada.Entity.Id).HasWings);
        }
        var its = Mounts.Of("pegasus");
        Assert.Equal(HorseNumbers.Of(Swift with { Flight = flies }, its), HorseNumbers.Of(mine.Gifts, its));
        Assert.Equal(saved, mine.Gifts.Flight);
    }

    /// <summary>The build before knows one horse, the one that was called last. The others wait for the next one that knows stables.</summary>
    [Fact]
    public void TheWayBackToTheBuildBeforeAndForwardAgainLosesNoHorse()
    {
        var pet = Grant("pegasus");
        LoadBeta1(FlightNote(pet.Value, "pegasus", "null"));
        Assert.Equal("horse/coming", Call().Key);
        Give("black", Swift);
        Assert.Equal("horse/coming", Call("black").Key);
        var stable = JsonSerializer.Serialize(_world.StableOf(Ada));

        // The build before reads and writes only its own note, and has called its horse once more.
        LoadBeta1(FlightNote(_world.RecordOf(Ada).Pet, _world.RecordOf(Ada).Livery, "null"));
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(stable)!;

        Assert.Equal(["pegasus", "black"], Horses.Select(h => h.Livery));
        Assert.Equal((Swift, "Comet"), (Horse("black").Gifts, Horse("black").Name));
        Assert.Equal("horse/coming", Call("pegasus").Key);
        Assert.Equal("kiln-warhorse:horse-pegasus", TheHorse().Definition);
    }

    /// <summary>
    /// What a horse wears, and an armour that still waits for room in a bag, stand in the same note as the horses, and the build before leaves that
    /// alone. What the game does with an armour in a bag while no mod knows that item is the game's: only a real server can show it.
    /// </summary>
    [Fact]
    public void TheWayBackToTheBuildBeforeAndForwardAgainLosesNoArmour()
    {
        var pet = Grant("bay");
        LoadBeta1(FlightNote(pet.Value, "bay", "null"));
        Call();
        Bag.Add("t6");
        Armors.Room = 0;
        Assert.True(Dress(State.Id, "t6").Ok);         // what it had on waits: the bag is full
        Assert.Equal(("t6", "t4-crimson"), (State.Armor, Assert.Single(MyStable.Owed).Armor));
        var stable = JsonSerializer.Serialize(_world.StableOf(Ada));

        LoadBeta1(FlightNote(_world.RecordOf(Ada).Pet, _world.RecordOf(Ada).Livery, "null"));
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(stable)!;
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("t6", State.Armor);
        Armors.Room = 1;
        WaitForTheBag();
        Assert.Equal(["t4-crimson"], Bag);
    }
}
