// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// What a horse wears, and the way of an armour between a bag and a horse: never lost, and doubled only by a crash.
public sealed partial class HorseKeeperTests
{
    private FakeArmors Armors => _world.Armors;
    private List<string> Bag => Armors.BagOf(_ada.Entity.Id);
    private StableRecord MyStable => _world.StableOf(Ada);
    private StableReply Dress(Guid horse, string? armor) => Ask(p => _keeper.Dress(p, horse, armor));

    /// <summary>The time after which the keeper looks for armour that still has to reach a bag.</summary>
    private void WaitForTheBag()
    {
        _kiln.As(_mod, () => _keeper.Tick(HorseKeeper.HandOverEvery + 0.1));
        _kiln.Step(5);
    }

    // ------------------------------------------------------------------------------------------- what beta.1 left behind

    [Theory]
    [InlineData("bay", "t4-crimson")]
    [InlineData("black", "t4-violet")]
    [InlineData("grey", "t4-azure")]
    [InlineData("chestnut", "t4-forest")]
    [InlineData("cream", "t4-gilded")]
    public void AHorseOfBeta1WearsTheArmourOfItsLookAndIsAsToughAsBefore(string look, string armor)
    {
        LoadBeta1(Beta1(Guid.NewGuid(), look));
        Assert.Equal((look, armor), (Assert.Single(Horses).Livery, Horses[0].Armor));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(1, _keeper.Bodies.Single().Toughness(_world.Rules));
    }

    /// <summary>The first test builds had one name for all of them.</summary>
    [Fact]
    public void TheFirstNameOfTheArmourIsUnderstood()
    {
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(
            """{"Horses":[{"Id":"11111111-1111-1111-1111-111111111111","Coat":"grey","Armor":"barding"},{"Id":"21111111-1111-1111-1111-111111111111","Coat":"bay","Armor":null}]}""")!;
        Assert.Equal(["t4-azure", null], Horses.Select(h => h.Armor));
    }

    [Fact]
    public void WithoutTamingAnotherLookBringsItsOwnColours()
    {
        Give("bay");
        Call();
        Assert.Equal("livery/changed", Ask(p => _keeper.SetLivery(p, "cream")).Key);
        Assert.Equal(("cream", "t4-gilded"), (State.Livery, State.Armor));
        Bag.Add("t6");
        Assert.True(Dress(State.Id, "t6").Ok);
        Assert.Equal("livery/changed", Ask(p => _keeper.SetLivery(p, "black")).Key);
        Assert.Equal(("black", "t6"), (State.Livery, State.Armor));
    }

    /// <summary>What the effects ask for, at every moment of a horse: Kiln has taken the body away by the time it says that the horse fell.</summary>
    [Fact]
    public void TheArmourAHorseIsSeenInIsKnownUntilItLeavesAndAsItFalls()
    {
        Give("bay");
        Call();
        var (body, seen) = (Body, new List<string?>());
        Assert.Equal("t4-crimson", _keeper.ArmorOn(body));
        Assert.Null(_keeper.ArmorOn(new(4711)));
        void Note(HorseMoment m) => seen.Add(_keeper.ArmorOn(m.Horse));
        HorseEvents.Leaving += Note;
        HorseEvents.Downed += Note;
        HorseEvents.Revived += Note;
        Assert.True(TryLook("t6").Ok);
        Assert.Equal("t6", _keeper.ArmorOn(body));         // what one sees counts, not what it wears
        Assert.True(TryLook(" ").Ok);
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.Equal(["t4-crimson"], seen);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        Call();
        body = Body;
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal(["t4-crimson", "t4-crimson"], seen);
        // The game gives its number to another creature one day.
        _world.UtcNow += TimeSpan.FromSeconds(10);
        Assert.Null(_keeper.ArmorOn(body));
    }

    // ----------------------------------------------------------------------------------------------------- on, over and off

    [Fact]
    public void AnArmourGoesFromTheBagOntoTheHorseAndTheOneBeforeComesBack()
    {
        Give("bay");
        Call();
        Bag.Add("t5");
        Assert.Equal("armor/on", Dress(State.Id, "t5").Key);
        Assert.Equal("t5", State.Armor);
        Assert.Equal(["t4-crimson"], Bag);
        // It counts at once, on the body that is out.
        Assert.Equal(1 / 0.92, _keeper.Bodies.Single().Toughness(_world.Rules), 0.0001);

        Assert.Equal("armor/off", Dress(State.Id, null).Key);
        Assert.Null(State.Armor);
        Assert.Equal(["t4-crimson", "t5"], Bag);
        Assert.Equal(1 / 1.25, _keeper.Bodies.Single().Toughness(_world.Rules), 0.0001);
        Assert.Empty(MyStable.Owed);
        Assert.Null(MyStable.Paying);
        Assert.InRange(Armors.Saves, 3, 5);
    }

    [Fact]
    public void AHorseInItsStallCanBeDressedToo()
    {
        Give("bay");
        Give("grey");
        Bag.Add("t2");
        Assert.True(Dress(Id("grey"), "t2").Ok);
        Assert.Equal(["t4-crimson", "t2"], Horses.Select(h => h.Armor));
        Assert.Equal(["t4-azure"], Bag);
        Assert.Equal("horse/coming", Call("grey").Key);
        Assert.Equal(1 / 1.12, _keeper.Bodies.Single().Toughness(_world.Rules), 0.0001);
    }

    [Fact]
    public void WhatCannotBePutOnChangesNothing()
    {
        Give("bay");
        Call();
        Assert.Equal("armor/not-carried", Dress(State.Id, "t5").Key);
        Assert.Equal("armor/not-carried", Dress(State.Id, "somebody's boots").Key);
        Assert.Equal("stable/not-here", Dress(Guid.NewGuid(), "t5").Key);
        Bag.Add("t5");
        _world.Riders[Body] = _ada.Entity.Id;
        Assert.Equal("horse/get-down-first", Dress(State.Id, "t5").Key);
        Assert.Equal("horse/get-down-first", Dress(State.Id, null).Key);
        _world.Riders.Clear();
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal("horse/fallen-first", Dress(State.Id, "t5").Key);
        Assert.Equal("t4-crimson", State.Armor);
        Assert.Equal(["t5"], Bag);
        Assert.Equal(0, Armors.Saves);
        // Once it rests at home its armour is free for another horse.
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.Equal(HorseWhereabouts.Downed, State.Where);
        Assert.Equal("armor/off", Dress(State.Id, null).Key);
    }

    [Fact]
    public void AnArmourThatLeftTheBagMeanwhileIsNotOnTheHorse()
    {
        Give("bay");
        Bag.Add("t5");
        Armors.At = at =>
        {
            if (at == "before the item is taken") Bag.Clear();
            return Task.CompletedTask;
        };
        Assert.Equal("armor/not-carried", Dress(State.Id, "t5").Key);
        Assert.Equal("t4-crimson", State.Armor);
        Assert.Empty(Bag);
        Assert.Empty(MyStable.Owed);
        Assert.Null(MyStable.Paying);
    }

    /// <summary>The game doesn't say whether the item is gone: then the horse keeps the armour, whatever the bag has.</summary>
    [Fact]
    public void WithoutAReceiptTheHorseKeepsTheArmour()
    {
        Give("bay");
        Bag.Add("t5");
        Armors.LosesReceipts = true;
        Assert.True(Dress(State.Id, "t5").Ok);
        Assert.Equal("t5", State.Armor);
        Assert.Equal(["t4-crimson"], Bag);
    }

    // ---------------------------------------------------------------------------------------------------------- a full bag

    [Fact]
    public void WithAFullBagAnArmourWaitsUntilThereIsRoom()
    {
        Give("bay");
        Armors.Room = 0;
        Assert.Equal("armor/off-waits", Dress(State.Id, null).Key);
        Assert.Null(State.Armor);
        Assert.Empty(Bag);
        Assert.Equal([new ArmorChoice("t4-crimson", 1, Waits: true)], _kiln.As(_mod, () => _keeper.ArmorsOf(_ada.Entity.Id)));
        WaitForTheBag();
        Assert.Empty(Bag);
        // Also over a restart.
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(JsonSerializer.Serialize(MyStable))!;
        Armors.Room = 1;
        WaitForTheBag();
        Assert.Equal(["t4-crimson"], Bag);
        Armors.Room = 1;
        WaitForTheBag();
        Assert.Equal(["t4-crimson"], Bag);
        Assert.Empty(MyStable.Owed);
    }

    /// <summary>Somebody with a full bag may play on like that for hours: that is no reason to write the world every few seconds.</summary>
    [Fact]
    public void AFullBagSavesNothingAgainAndAgain()
    {
        Give("bay");
        Armors.Room = 0;
        Dress(State.Id, null);
        _kiln.Step(5);
        var (saves, changes) = (Armors.Saves, 0);
        _keeper.Changed += _ => changes++;
        for (var i = 0; i < 10; i++) WaitForTheBag();
        Assert.Equal((saves, 0), (Armors.Saves, changes));
        Armors.Room = 1;
        WaitForTheBag();
        Assert.Equal((saves + 1, 1), (Armors.Saves, changes));
        Assert.Equal(["t4-crimson"], Bag);
        Assert.Empty(MyStable.Owed);
    }

    /// <summary>In the moment they join nobody knows what is in their bag: an armour that is in it must not come a second time.</summary>
    [Fact]
    public void BeforeTheBagIsThereNothingIsGivenAgain()
    {
        Give("bay");
        MyStable.Owed.Add(new OwedArmor { Id = Guid.NewGuid(), Armor = "t5", Given = true });
        Bag.Add("t5");
        Armors.BagsKnown = false;
        WaitForTheBag();
        Assert.True(Assert.Single(MyStable.Owed).Given);
        Armors.BagsKnown = true;
        WaitForTheBag();
        Assert.Equal(["t5"], Bag);
        Assert.Empty(MyStable.Owed);
    }

    [Fact]
    public void AnArmourThatWaitsCanGoStraightOntoAHorse()
    {
        Give("bay");
        Give("grey");
        Armors.Room = 0;
        Dress(Id("bay"), null);
        Assert.Equal("armor/on", Dress(Id("grey"), "t4-crimson").Key);
        Assert.Equal([null, "t4-crimson"], Horses.Select(h => h.Armor));
        Assert.Equal(["t4-azure"], MyStable.Owed.Select(o => o.Armor));
        Assert.Empty(Bag);
    }

    [Fact]
    public void AHorseThatIsSetFreeLeavesItsArmourBehind()
    {
        Give("bay");
        Give("grey");
        TamedHorse? wild = null;
        _keeper.SetFree += (horse, _, _) => wild = horse;
        Armors.Room = 0;
        Assert.Equal("stable/set-free", Free(Id("grey")).Key);
        Assert.Null(wild!.Armor);
        Assert.Equal(["t4-azure"], MyStable.Owed.Select(o => o.Armor));
        Armors.Room = 9;
        WaitForTheBag();
        Assert.Equal(["t4-azure"], Bag);
        // An admin takes the horse, not the armour.
        Assert.Equal("admin/removed", Ask(_keeper.Remove).Key);
        WaitForTheBag();
        Assert.Equal(["t4-azure", "t4-crimson"], Bag);
    }

    /// <summary>What fits is one rule (<see cref="HorseArmors.Fits"/>).</summary>
    [Fact]
    public void WhatWasNotMadeForWingsDoesNotFitAHorseThatHasThem()
    {
        // All that can be made fits both. The colours the first horses came in were never made for wings.
        Assert.All(HorseArmors.All, a => Assert.Equal((true, !a.Key.Contains('-')), (HorseArmors.Fits(a, "bay"), HorseArmors.Fits(a, "pegasus"))));
        // The legendary ones are made for both. Any other fits as soon as there is a model of it on the horse with wings.
        HorseModels models = new([new(new() { ["bay"] = "models/warhorse" }, ["t5", "t6"]), new(new() { ["pegasus"] = "models/wild_pegasus" }, ["t6"])]);
        bool Fits(string armor, string coat) => HorseArmors.Fits(HorseArmors.Find(armor)!, coat, models);
        Assert.Equal((false, true, true), (Fits("t5", "pegasus"), Fits("t6", "pegasus"), Fits("l1", "pegasus")));
        Assert.All(HorseArmors.All, a => Assert.True(Fits(a.Key, "bay")));
        Assert.Equal(["l1", "l2", "l3", "l4"], HorseArmors.All.Where(a => a.Legendary).Select(a => a.Key));
        Assert.All(HorseArmors.All, a => Assert.Equal(a.Legendary, a.PowerKey is not null));

        Give("bay");
        Bag.AddRange(["t4-azure", "l2"]);
        (MyStable.Horses[0].Coat, MyStable.Horses[0].Armor) = ("pegasus", null);
        Assert.Equal("armor/no-fit", Dress(MyStable.Horses[0].Id, "t4-azure").Key);
        Assert.Equal((null, 0), (MyStable.Horses[0].Armor, Armors.Saves));
        Assert.Equal(["t4-azure", "l2"], Bag);
        Assert.Equal("armor/on", Dress(MyStable.Horses[0].Id, "l2").Key);
        Assert.Equal(("l2", "t4-azure"), (MyStable.Horses[0].Armor, Bag.Single()));
        // It keeps it when its owner's note is read again, and gives it back as any other.
        Assert.Equal("l2", State.Armor);
        Assert.Equal("armor/off", Dress(MyStable.Horses[0].Id, null).Key);
        Assert.Equal(["t4-azure", "l2"], Bag);
    }

    /// <summary>A horse with wings never wore any, so having nothing on is no weakness of it, also once there is an armour that would fit.</summary>
    [Fact]
    public void AHorseWithWingsIsNeverWorseOffForAnArmourItHasNotGot()
    {
        double Through(string? armor, string coat) => HorseArmors.HitsThrough(armor, coat, _world.Rules);
        Assert.Equal((1, 1.25), (Through(null, "pegasus"), Through(null, "bay")));
        Assert.Equal(0.624, Through("t7", "pegasus"), 0.0001);
        Assert.Equal(0.78, Through("t7", "bay"), 0.0001);
        Assert.Equal((0.576, 0.72), (Math.Round(Through("l1", "pegasus"), 4), Through("l1", "bay")));
        Assert.All(HorseArmors.All, a => Assert.Equal(Through(a.Key, "bay") / Through(null, "bay"), Through(a.Key, "pegasus"), 0.0001));
        // Also where the server's owner has another table.
        var own = new HorseRules(new HorseSettings { Health = { HitsThroughHorseArmor = [2, 1, 1, 1, 1, 1, 1, 0.5] } });
        Assert.Equal((1, 0.25), (HorseArmors.HitsThrough(null, "pegasus", own), HorseArmors.HitsThrough("t7", "pegasus", own)));
    }

    /// <summary>Where horses needn't be tamed a player picks another look, and the horse with wings is one of them.</summary>
    [Fact]
    public void AnotherLookTakesAlongOnlyWhatFitsIt()
    {
        StableRecord With(string coat, string? armor, string look)
        {
            var record = new HorseRecord { Livery = look, Pet = Guid.NewGuid() };
            var stable = new StableRecord();
            stable.Add(new TamedHorse { Coat = coat, Armor = armor, Gifts = HorseGifts.Average.For(coat) });
            stable.Agree(record, default);
            return stable;
        }
        TamedHorse Of(StableRecord stable) => Assert.Single(stable.Horses);

        // The armour in the colours of the coat was part of the look, so there is nothing to give back.
        var winged = With("bay", "t4-crimson", "pegasus");
        Assert.Equal((null, 0.5, 0), (Of(winged).Armor, Of(winged).Gifts.Flight, winged.Owed.Count));
        // Any other was an item, and it still is one.
        winged = With("bay", "t4-azure", "pegasus");
        Assert.Equal((null, "t4-azure"), (Of(winged).Armor, Assert.Single(winged.Owed).Armor));
        // One that fits is still on it.
        winged = With("bay", "l4", "pegasus");
        Assert.Equal(("l4", 0), (Of(winged).Armor, winged.Owed.Count));
        // One without wings again looks as every horse of its coat did, and it can't fly.
        var bay = With("pegasus", null, "bay");
        Assert.Equal(("t4-crimson", 0d, 0), (Of(bay).Armor, Of(bay).Gifts.Flight, bay.Owed.Count));
        // A horse that wears nothing goes on wearing nothing.
        Assert.Null(Of(With("bay", null, "black")).Armor);
    }

    // ------------------------------------------------------------------------------------------------------ other versions

    [Fact]
    public void ArmourOfANewerVersionStaysOnItsHorse()
    {
        Give("bay");
        Call();
        MyStable.Horses[0].Armor = "t8";
        Bag.Add("t5");
        Assert.Equal("t8", State.Armor);
        Assert.Equal("armor/stays", Dress(State.Id, null).Key);
        Assert.Equal("armor/stays", Dress(State.Id, "t5").Key);
        Assert.Equal((1, "t8"), (HorseArmors.Toughness("t8", "bay", _world.Rules), State.Armor));
        // Set free, it is owed until that version is back.
        Ask(_keeper.SendHome);
        Assert.Equal("stable/set-free", Free(State.Id).Key);
        WaitForTheBag();
        Assert.Equal(["t8"], MyStable.Owed.Select(o => o.Armor));
        Armors.Items.Add("t8");
        WaitForTheBag();
        Assert.Equal(["t5", "t8"], Bag);
    }

    [Fact]
    public void WhereTheArmourIsNoItemItStaysOn()
    {
        Give("bay");
        Armors.Items.Clear();
        Assert.Equal("armor/stays", Dress(State.Id, null).Key);
        Assert.Equal("t4-crimson", State.Armor);
        Assert.Empty(MyStable.Owed);
    }

    // ------------------------------------------------------------------------------------------------------------- crashes

    /// <summary>What is on the disk: the world, and the characters of the players, which only a save of the world brings there.</summary>
    private sealed record Disk(string World, string Bag);

    public static TheoryData<string, int, bool, bool> Crashes()
    {
        var all = new TheoryData<string, int, bool, bool>();
        foreach (var way in new[] { "on", "over", "off", "twin", "free", "waiting" })
            for (var point = 1; point <= 14; point++)
                foreach (var (world, bag) in new[] { (true, true), (true, false), (false, true) })
                    all.Add(way, point, world, bag);
        return all;
    }

    /// <summary>
    /// The server or the player's game stops at any point of the way, and of the last save only the world, only the character or both have
    /// reached the disk. Afterwards every armour is still there; at worst there is one more.
    /// </summary>
    [Theory]
    [MemberData(nameof(Crashes))]
    public void NoCrashCostsAnArmour(string way, int point, bool worldIsNew, bool bagIsNew)
    {
        Give("bay");
        if (way == "on") MyStable.Horses[0].Armor = null;
        if (way is "on" or "over") Bag.Add("t5");
        // One like it is in the bag already: that one doesn't show that the other got there.
        if (way == "twin") Bag.Add("t4-crimson");
        if (way == "waiting")
        {
            Armors.Room = 0;
            Dress(State.Id, null);
            Armors.Room = 9;
        }
        var before = Everything();
        Disk last = Write(), previous = last;
        Armors.Saving = () => (previous, last) = (last, Write());
        var points = 0;
        var stopped = false;
        Armors.At = _ =>
        {
            stopped |= ++points >= point;
            return stopped ? new TaskCompletionSource().Task : Task.CompletedTask;
        };
        var horse = State.Id;
        _ = _kiln.As(_mod, () => way switch
        {
            "on" or "over" => _keeper.Dress(_ada.Entity.Id, horse, "t5"),
            "off" or "twin" => _keeper.Dress(_ada.Entity.Id, horse, null),
            "free" => _keeper.Free(_ada.Entity.Id, horse),
            _ => Task.FromResult(StableReply.Done("")),
        });
        _kiln.Step(5);
        _kiln.As(_mod, () => _keeper.Tick(HorseKeeper.HandOverEvery + 0.1));
        _kiln.Step(5);
        if (!stopped) (worldIsNew, bagIsNew) = (true, true);
        if (!stopped) last = Write();       // it came to its end, and the game saves when it is closed

        // The start after it.
        _kiln.As(_mod, _keeper.Reset);
        (Armors.At, Armors.Saving) = (_ => Task.CompletedTask, () => { });
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>((worldIsNew ? last : previous).World)!;
        _world.Records[Ada] = new HorseRecord();
        Bag.Clear();
        Bag.AddRange(JsonSerializer.Deserialize<string[]>((bagIsNew ? last : previous).Bag)!);
        for (var i = 0; i < 4; i++) WaitForTheBag();

        var after = Everything();
        foreach (var armor in before.Distinct())
            Assert.True(after.Count(a => a == armor) >= before.Count(a => a == armor), $"{armor} is lost: {string.Join(", ", after)}");
        Assert.InRange(after.Count, before.Count, before.Count + (stopped ? 1 : 0));
        Assert.Empty(MyStable.Owed);
        Assert.Null(MyStable.Paying);

        List<string> Everything() =>
            [.. Bag, .. MyStable.Horses.Select(h => h.Armor).OfType<string>(), .. MyStable.Owed.Where(o => !o.Given).Select(o => o.Armor)];
        Disk Write() => new(JsonSerializer.Serialize(MyStable), JsonSerializer.Serialize(Bag));
    }

    /// <summary>Only the player's game stops, and their character comes back from before the last save.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArmourThatNeverReachedThePlayersDiskIsGivenAgain(bool saved)
    {
        Give("bay");
        Armors.SavesWork = false;
        Assert.Equal("armor/off", Dress(State.Id, null).Key);
        Assert.Equal(["t4-crimson"], Bag);
        Assert.Single(MyStable.Owed);
        if (saved)
        {
            // A later save brings it there: it is no longer owed.
            Armors.SavesWork = true;
            WaitForTheBag();
            Assert.Empty(MyStable.Owed);
        }
        else
        {
            Leave(Ada);
            Bag.Clear();
            _world.Session++;
            Armors.Bags[Join(Ada).Entity.Id] = [];
            WaitForTheBag();
            Assert.Equal(["t4-crimson"], Armors.BagOf(_world.PlayerOf(Ada)));
        }
    }
}
