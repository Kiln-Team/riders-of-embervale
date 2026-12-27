// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// The way of the dragon's armour between a bag and her: that of the horses', which the tests beside this one look at.
public sealed partial class HorseKeeperTests
{
    private readonly TamedDragon _hers = new() { Id = Guid.NewGuid() };

    private StableReply DressHer(string? armor, TamedDragon? hers = null, PlayerRef? player = null) => Ask(p => _keeper.DressDragon(p, hers ?? _hers, armor), player);

    [Fact]
    public void HerArmourGoesOutOfTheBagAndComesBackIntoIt()
    {
        Bag.Add(DragonArmor.Key);
        Assert.Equal([new ArmorChoice(DragonArmor.Key, 1, false)], _keeper.DragonArmorsOf(_ada.Entity.Id));
        Assert.Empty(_keeper.ArmorsOf(_ada.Entity.Id));  // no horse is offered it
        var on = DressHer(DragonArmor.Key);
        Assert.Equal("armor/on", on.Key);
        Assert.Equal((DragonArmor.Key, 0), (_hers.Armor, Bag.Count));
        Assert.Null(MyStable.Paying);
        Assert.Equal("", DressHer(DragonArmor.Key).Key);     // asked for what she wears
        Assert.Equal("armor/off", DressHer(null).Key);
        Assert.Null(_hers.Armor);
        Assert.Equal([DragonArmor.Key], Bag);
        WaitForTheBag();
        Assert.Empty(MyStable.Owed);
        Assert.Equal([DragonArmor.Key], Bag);
    }

    [Fact]
    public void WithAFullBagItWaitsForRoomAndCanGoStraightBackOn()
    {
        Bag.Add(DragonArmor.Key);
        DressHer(DragonArmor.Key);
        Armors.Room = 0;
        Assert.Equal("armor/off-waits", DressHer(null).Key);
        Assert.Equal((null, 0), (_hers.Armor, Bag.Count));
        Assert.Equal([new ArmorChoice(DragonArmor.Key, 1, true)], _keeper.DragonArmorsOf(_ada.Entity.Id));
        Assert.Equal("armor/on", DressHer(DragonArmor.Key).Key);
        Assert.Equal(DragonArmor.Key, _hers.Armor);
        Assert.Empty(MyStable.Owed);
        DressHer(null);
        Armors.Room = 1;
        WaitForTheBag();
        Assert.Equal([DragonArmor.Key], Bag);
        Assert.Empty(MyStable.Owed);
    }

    [Fact]
    public void OnlyHersGoesOnHerAndItGoesOnNoHorse()
    {
        Give("bay");
        Bag.AddRange([DragonArmor.Key, "t5"]);
        Assert.Equal("armor/not-carried", DressHer("t5").Key);
        Assert.Equal("armor/not-carried", Dress(State.Id, DragonArmor.Key).Key);
        Assert.Null(_hers.Armor);
        Assert.Equal([DragonArmor.Key, "t5"], Bag);
        Bag.Remove(DragonArmor.Key);
        Assert.Equal("armor/not-carried", DressHer(DragonArmor.Key).Key);
        Assert.Null(_hers.Armor);
    }

    [Fact]
    public void AnArmourOfALaterVersionStaysOnHer()
    {
        _hers.Armor = "dawn";
        Bag.Add(DragonArmor.Key);
        Assert.Equal("armor/stays", DressHer(null).Key);
        Assert.Equal("armor/stays", DressHer(DragonArmor.Key).Key);
        Assert.Equal(("dawn", 1), (_hers.Armor, Bag.Count));
    }

    [Fact]
    public void TwoPlayersCanPutTheirsOnAtOnceAndOnePlayerIsNotServedTwice()
    {
        var ben = Join(Ben);
        TamedDragon his = new() { Id = Guid.NewGuid() };
        Bag.Add(DragonArmor.Key);
        Armors.BagOf(ben.Entity.Id).Add(DragonArmor.Key);
        TaskCompletionSource held = new();
        Armors.At = where => where == "before the save" ? held.Task : Task.CompletedTask;
        var first = _kiln.As(_mod, () => _keeper.DressDragon(_ada.Entity.Id, _hers, DragonArmor.Key));
        var second = _kiln.As(_mod, () => _keeper.DressDragon(ben.Entity.Id, his, DragonArmor.Key));
        var again = _kiln.As(_mod, () => _keeper.DressDragon(_ada.Entity.Id, _hers, null));
        _kiln.Step(3);
        Assert.Equal("own-dragon/busy", again.Result.Key);
        held.SetResult();
        _kiln.StepUntil(() => first.IsCompleted && second.IsCompleted, maxSteps: 600);
        Assert.Equal(("armor/on", "armor/on"), (first.Result.Key, second.Result.Key));
        Assert.Equal((DragonArmor.Key, DragonArmor.Key), (_hers.Armor, his.Armor));
        Assert.Empty(Bag);
        Assert.Empty(Armors.BagOf(ben.Entity.Id));
    }

    /// <summary>What is on her comes back to her owner when she is theirs no more.</summary>
    [Fact]
    public void WhatReturnsGoesIntoTheBag()
    {
        Assert.Null(_kiln.As(_mod, () => _keeper.Returns(_ada.Entity.Id, DragonArmor.Key)));
        WaitForTheBag();
        Assert.Equal([DragonArmor.Key], Bag);
        Assert.Empty(MyStable.Owed);
        Assert.Equal(DragonArmor.Busy, _kiln.As(_mod, () => _keeper.Returns(new EntityId(999), DragonArmor.Key))?.Key);     // nobody knows who that is: then it isn't taken off her
    }

    /// <summary>They look into their bag as soon as she is gone. It isn't there before whoever asked is done: until then she wears it, and a save would have it twice.</summary>
    [Fact]
    public void WhatReturnsIsInTheBagWithTheNextStep()
    {
        Assert.Null(_kiln.As(_mod, () => _keeper.Returns(_ada.Entity.Id, DragonArmor.Key)));
        Assert.Empty(Bag);
        Assert.Equal(DragonArmor.Key, Assert.Single(MyStable.Owed).Armor);
        _kiln.As(_mod, () => _keeper.Tick(0.03));
        Assert.Equal([DragonArmor.Key], Bag);
        _kiln.Step(5);
        Assert.Empty(MyStable.Owed);
        WaitForTheBag();
        Assert.Equal([DragonArmor.Key], Bag);
    }

    /// <summary>No room for it: it is owed until there is some, and then it is there once.</summary>
    [Fact]
    public void WhatReturnsToAFullBagWaitsForRoom()
    {
        Armors.Room = 0;
        Assert.Null(_kiln.As(_mod, () => _keeper.Returns(_ada.Entity.Id, DragonArmor.Key)));
        _kiln.As(_mod, () => _keeper.Tick(0.03));
        _kiln.Step(5);
        WaitForTheBag();
        Assert.Empty(Bag);
        Assert.Equal([new ArmorChoice(DragonArmor.Key, 1, true)], _keeper.DragonArmorsOf(_ada.Entity.Id));
        Armors.Room = 1;
        WaitForTheBag();
        WaitForTheBag();
        Assert.Equal([DragonArmor.Key], Bag);
        Assert.Empty(MyStable.Owed);
    }

    /// <summary>She can't be set free while her armour is on its way to her. If the bag has lost it meanwhile, it would be theirs twice.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatIsOnItsWayToHerCannotReturnYet(bool stillThere)
    {
        Bag.Add(DragonArmor.Key);
        TaskCompletionSource held = new();
        Armors.At = where => where == "before the save" ? held.Task : Task.CompletedTask;
        var on = _kiln.As(_mod, () => _keeper.DressDragon(_ada.Entity.Id, _hers, DragonArmor.Key));
        _kiln.Step(3);
        Assert.Equal(DragonArmor.Key, _hers.Armor);
        Assert.Equal(DragonArmor.Busy, _kiln.As(_mod, () => _keeper.Returns(_ada.Entity.Id, DragonArmor.Key))?.Key);
        Assert.Empty(MyStable.Owed);
        if (!stillThere) Bag.Clear();                                            // into a chest, say
        held.SetResult();
        _kiln.StepUntil(() => on.IsCompleted, maxSteps: 600);
        Assert.Equal(stillThere ? "armor/on" : "armor/not-carried", on.Result.Key);
        Assert.Equal(stillThere ? DragonArmor.Key : null, _hers.Armor);
        Assert.Equal(stillThere, _hers.Armor is { } worn && _kiln.As(_mod, () => _keeper.Returns(_ada.Entity.Id, worn)) is null);
        WaitForTheBag();
        Assert.Equal(stillThere ? [DragonArmor.Key] : [], Bag);
        Assert.Empty(MyStable.Owed);
    }

    /// <summary>An older version sees no such item in a bag, and must not take that for its not being there: the version that knows it would give it a second time.</summary>
    [Fact]
    public void WhatALaterVersionHasGivenIsNotGivenAgainAfterAnOlderOneRan()
    {
        Armors.Items.Remove(DragonArmor.Key);
        MyStable.Owed.Add(new OwedArmor { Id = Guid.NewGuid(), Armor = DragonArmor.Key, Given = true });
        var saves = Armors.Saves;
        for (var i = 0; i < 3; i++) WaitForTheBag();
        Assert.True(Assert.Single(MyStable.Owed).Given);
        Assert.Equal(saves, Armors.Saves);
        Armors.Items.Add(DragonArmor.Key);                                       // the later one again, and the bag as it was
        Bag.Add(DragonArmor.Key);
        WaitForTheBag();
        Assert.Equal([DragonArmor.Key], Bag);
        Assert.Empty(MyStable.Owed);
    }
}
