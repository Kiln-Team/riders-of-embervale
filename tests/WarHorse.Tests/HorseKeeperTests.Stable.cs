// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

// Several horses for one player, one of them out. TheHorse and Body still mean: there is one, and only one, with Kiln.
public sealed partial class HorseKeeperTests
{
    private static readonly HorseGifts Swift = new(.9, .6, .5, .4, .3, .7), Strong = new(.2, .5, .5, .5, 1, .9);

    private IReadOnlyList<HorseState> Horses => _kiln.As(_mod, () => _keeper.HorsesOf(_ada.Entity.Id));
    private HorseState Horse(string coat) => Assert.Single(Horses, h => h.Livery == coat);
    private Guid Id(string coat) => Horse(coat).Id;

    private void Give(string coat, HorseGifts? gifts = null) => Assert.Equal("admin/given", Ask(p => _keeper.Give(p, coat, gifts)).Key);

    private StableReply Call(string coat)
    {
        _world.UtcNow += TimeSpan.FromSeconds(6);
        var id = Id(coat);
        return Ask(p => _keeper.Call(p, id));
    }

    private StableReply Free(Guid horse) => Ask(p => _keeper.Free(p, horse));

    // ------------------------------------------------------------------------------------------- what beta.1 left behind

    /// <summary>The note as 1.0.0-beta.1 (test build 8, 97242df) writes it.</summary>
    private static string Beta1(Guid pet, string livery = "black", string name = "\"Bess\"", string share = "null", string healthMax = "120",
        string homeSince = "null", string fellAt = "null", bool comes = false) =>
        $"{{\"Pet\":\"{pet}\",\"Livery\":\"{livery}\",\"Name\":{name},\"Share\":{share},\"HealthMax\":{healthMax},\"HomeSince\":{homeSince},\"FellAt\":{fellAt},\"Comes\":{(comes ? "true" : "false")}}}";

    private void LoadBeta1(string note) => _world.Records[Ada] = JsonSerializer.Deserialize<HorseRecord>(note)!;

    [Fact]
    public void TheNoteIsStillWrittenAsBeta1ReadsIt()
    {
        var pet = Guid.NewGuid();
        Assert.Equal(Beta1(pet, share: "0.35", homeSince: "\"2026-12-22T17:40:00Z\"", comes: true), JsonSerializer.Serialize(new HorseRecord
        {
            Pet = pet, Livery = "black", Name = "Bess", Share = 0.35, HealthMax = 120, HomeSince = new(2026, 12, 22, 17, 40, 0, DateTimeKind.Utc), Comes = true,
        }));
    }

    [Theory]
    [InlineData("healthy")]
    [InlineData("wounded")]
    [InlineData("fallen")]
    [InlineData("on its way")]
    public void AHorseOfBeta1IsTheFirstOfTheStableAndNothingOfItIsLost(string how)
    {
        var pet = Grant("black");
        if (how == "fallen")
        {
            Assert.True(Wait(() => Pets.Summon(_ada, pet, PetRequest.New())).Ok);
            _kiln.Pets.Down(pet);
            _kiln.Step(5);
        }
        _world.UtcNow = new(2026, 12, 22, 18, 0, 0, DateTimeKind.Utc);
        LoadBeta1(how switch
        {
            // Six minutes at home give it 60 % of its health back.
            "wounded" => Beta1(pet.Value, share: "0.25", homeSince: "\"2026-12-22T17:54:00Z\""),
            "fallen" => Beta1(pet.Value, fellAt: "\"2026-12-22T17:58:00Z\""),
            "on its way" => Beta1(pet.Value, share: "0.5", homeSince: "\"2026-12-22T18:00:00Z\"", comes: true),
            _ => Beta1(pet.Value),
        });

        var horse = Assert.Single(Horses);
        Assert.Equal(("Bess", "black", HorseGifts.Average), (horse.Name, horse.Livery, horse.Gifts));
        Assert.NotEqual(Guid.Empty, horse.Id);
        Assert.Equal((horse.Id, "Bess", "t4-violet"), (State.Id, State.Name, State.Armor));     // and it looks as it did
        Assert.Equal(pet.Value, _world.RecordOf(Ada).Pet);
        if (how == "wounded") Assert.Equal((102, 120), (horse.Health, horse.HealthMax));
        if (how == "on its way") Assert.Equal(LeftBehind.Away, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        if (how == "fallen")
        {
            Assert.Equal((HorseWhereabouts.Downed, TimeSpan.FromMinutes(3)), (horse.Where, horse.RestsFor));
            Assert.Equal("horse/helped-up", Ask(_keeper.Revive).Key);
        }
        else Assert.Equal("horse/coming", Call().Key);

        // The same record with Kiln, so beta.1 still finds its horse, and the same horse in the stable.
        Assert.Equal((pet, "kiln-warhorse:horse-black"), (TheHorse().Id, TheHorse().Definition));
        Assert.Equal(pet.Value, _world.RecordOf(Ada).Pet);
        Assert.Equal(horse.Id, Assert.Single(Horses).Id);
        if (how == "wounded") Assert.Equal(0.85, Assert.Single(_world.Shares).Share, 0.02);
        if (how == "on its way") Assert.Equal(0.5, Assert.Single(_world.Shares).Share, 0.02);
    }

    /// <summary>Kiln brings a horse that was out back at the login, before anybody asks for anything.</summary>
    [Fact]
    public void AHorseOfBeta1ThatWasOutIsTakenOverAsItComes()
    {
        var pet = Grant("grey");
        LoadBeta1(Beta1(pet.Value, "grey"));
        Assert.True(Wait(() => Pets.Summon(_ada, pet, PetRequest.New())).Ok);
        _kiln.Step(3);
        var mine = Assert.Single(_world.StableOf(Ada).Horses);
        Assert.Equal((mine.Id, "grey"), (_world.StableOf(Ada).Chosen, mine.Coat));
        Assert.Equal((mine.Id, HorseGifts.Average), (Assert.Single(_keeper.Bodies).Id, _keeper.Bodies.Single().Gifts));
    }

    /// <summary>Back to beta.1 and forward again: that build knows one horse, the one whose turn it was, and may have given it another coat.</summary>
    [Fact]
    public void WhatBeta1DidToTheHorseMeanwhileCounts()
    {
        Give("bay");
        Give("grey", Swift);
        Assert.Equal("horse/coming", Call("grey").Key);
        var (id, note) = (Id("grey"), _world.RecordOf(Ada));
        Assert.Equal((TheHorse().Id.Value, "grey"), (note.Pet, note.Livery));

        Ask(_keeper.SendHome);
        var painted = Grant("cream");
        Assert.True(Wait(() => Pets.Release(_ada, new PetId(note.Pet), PetRequest.New())).Ok);
        LoadBeta1(Beta1(painted.Value, "cream", "\"Snow\""));

        Assert.Equal(["bay", "cream"], Horses.Select(h => h.Livery));
        Assert.Equal((id, "Snow", Swift), (Horse("cream").Id, Horse("cream").Name, Horse("cream").Gifts));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(painted, TheHorse().Id);
    }

    // ------------------------------------------------------------------------------------------------------ one of several

    [Fact]
    public void OfSeveralHorsesTheOneThatIsCalledComesAndTheOtherGoesHome()
    {
        Give("bay");
        Give("black", Swift);
        Give("cream", Strong);
        Assert.Equal((3, "bay"), (Horses.Count, State.Livery));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("horse/coming", Call("black").Key);

        Assert.Equal("kiln-warhorse:horse-black", TheHorse().Definition);
        Assert.Equal((Id("black"), Swift), (Assert.Single(_keeper.Bodies).Id, _keeper.Bodies.Single().Gifts));
        Assert.Equal(HorseNumbers.Of(Swift), _keeper.Bodies.Single().Numbers);
        Assert.Equal((HorseWhereabouts.Home, HorseWhereabouts.Out, HorseWhereabouts.Home), (Horse("bay").Where, Horse("black").Where, Horse("cream").Where));
        Assert.Equal([false, true, false], Horses.Select(h => h.Chosen));
        Assert.Equal(["Called", "Arrived", "Leaving", "Called", "Arrived"], _moments.Names);

        // From now on it is "the horse": the horn alone calls it, and an order is for it.
        PlaceBody(20);
        Assert.Equal("horse/stays", Ask(_keeper.Stay).Key);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("black", State.Livery);
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal("stable/not-here", Ask(p => _keeper.Call(p, Guid.NewGuid())).Key);
    }

    [Fact]
    public void EachHorseKeepsItsNameAndItsWoundsInItsStall()
    {
        Give("bay");
        Give("black");
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        Assert.Equal("horse/named", _keeper.Rename(_ada.Entity.Id, "Coal", Id("black")).Key);
        Assert.Equal(("Bess", "Coal", "Bess"), (Horse("bay").Name, Horse("black").Name, State.Name));
        _world.RecordOf(Ada).Share = 0.2;
        Assert.True(Call("black").Ok);
        Assert.Equal((20, 100), (Horse("bay").Health, Horse("bay").HealthMax));
        // The one that came is not wounded.
        Assert.Empty(_world.Shares);
        _world.UtcNow += TimeSpan.FromMinutes(3);
        Assert.Equal(50, Horse("bay").Health);
        Assert.Equal("Coal", State.Name);

        Assert.True(Call("bay").Ok);
        Assert.Equal(0.51, Assert.Single(_world.Shares).Share, 0.01);
        Assert.Equal(("Bess", "bay"), (State.Name, State.Livery));
        Assert.Equal("stable/not-here", _keeper.Rename(_ada.Entity.Id, "Nobody", Guid.NewGuid()).Key);
    }

    [Fact]
    public void AFallenHorseRestsInItsStallWhileAnotherIsOut()
    {
        Give("bay");
        Give("black");
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal((HorseWhereabouts.Downed, null), (Horse("bay").Where, Horse("bay").Position));
        Assert.Equal(HorseWhereabouts.Out, State.Where);
        Assert.InRange(Horse("bay").RestsFor.TotalMinutes, 4, 5);

        Assert.Equal("horse/rests", Call("bay").Key);
        // Nothing has changed: the other one is still there.
        Assert.Equal(("black", HorseWhereabouts.Out), (State.Livery, State.Where));
        _world.UtcNow += TimeSpan.FromMinutes(5);
        Assert.Equal("horse/rested", Call("bay").Key);
        Assert.Equal(0.3, Assert.Single(_world.Shares).Share, 0.01);
        Assert.Equal(("Bess", HorseWhereabouts.Out), (State.Name, State.Where));
        Assert.Equal(PetLife.Ready, TheHorse().Life);
    }

    /// <summary>The one that fell is still the one that was called last, but its record with Kiln is gone (an older build's doing, or a stop in between).</summary>
    [Fact]
    public void AChosenHorseThatRestsWithoutARecordAnswersAsAnyOther()
    {
        Give("bay");
        var mine = _world.StableOf(Ada).Horses[0];
        mine.FellAt = _world.UtcNow;
        Assert.Equal(HorseWhereabouts.Downed, State.Where);
        Assert.Equal("horse/rests", Call().Key);
        Assert.Equal("horse/rests", Ask(_keeper.Revive).Key);
        Assert.Equal(HorseWhereabouts.Downed, State.Where);
        _world.UtcNow += TimeSpan.FromMinutes(5);
        Assert.Equal("horse/rested", Ask(_keeper.Revive).Key);
        Assert.Equal(HorseWhereabouts.Out, State.Where);
    }

    [Fact]
    public void AHorseSomebodyRidesIsNotSentHomeForAnother()
    {
        Give("bay");
        Give("black");
        Call();
        PlaceBody(1);
        _world.Riders[Body] = _ada.Entity.Id;
        Assert.Equal("horse/get-down-first", Call("black").Key);
        _world.Riders[Body] = new EntityId(99);
        Assert.Equal("horse/friend-rides", Call("black").Key);
        Assert.Equal(("bay", HorseWhereabouts.Ridden), (State.Livery, State.Where));
    }

    [Theory]
    [InlineData("roof")]
    [InlineData("water")]
    [InlineData("wait")]
    public void WhereNoHorseCanComeTheOldOneStays(string why)
    {
        Give("bay");
        Give("black");
        Call();
        var old = Body;
        if (why == "roof") _world.Roof = true;
        if (why == "water") _world.OnFeet = false;
        var id = Id("black");
        if (why != "wait") _world.UtcNow += TimeSpan.FromMinutes(1);
        Assert.Equal(why == "wait" ? "horse/call-wait" : "horse/no-room", Ask(p => _keeper.Call(p, id)).Key);
        Assert.Equal((old, "bay"), (Body, State.Livery));
    }

    /// <summary>Kiln's record of the horse is lost (a save that was put back). The horse isn't: it gets a new one.</summary>
    [Fact]
    public void AHorseOutlivesItsRecordWithKiln()
    {
        Give("bay", Swift);
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        var id = State.Id;
        Ask(_keeper.SendHome);
        Assert.True(Wait(() => Pets.Release(_ada, TheHorse().Id, PetRequest.New())).Ok);
        Assert.Equal((HorseWhereabouts.Home, "Bess"), (State.Where, State.Name));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal((id, "Bess", Swift), (State.Id, State.Name, State.Gifts));
    }

    /// <summary>A horse's own maximum: hits on a sturdy horse take less, which is the same as having more.</summary>
    [Fact]
    public void ASturdyHorseShowsMoreHealth()
    {
        Give("cream", Strong);
        Call();
        Assert.Equal((140, 140), (State.Health, State.HealthMax));
        Give("bay");
        Call("bay");
        Assert.Equal((100, 100), (State.Health, State.HealthMax));
        Assert.Equal((140, 140), (Horse("cream").Health, Horse("cream").HealthMax));
    }

    // ------------------------------------------------------------------------------------------------- coming and going

    [Fact]
    public void AFullStableTakesNoMoreAndASmallerOneLosesNobody()
    {
        _world.Rules.HorsesPerPlayer = 2;
        Give("bay");
        Give("black");
        Assert.Equal("stable/full", Tame(Wild("cream")).Reply.Key);
        Assert.False(_kiln.As(_mod, () => _keeper.MayTame(_ada.Entity.Id)).Ok);
        _world.Rules.HorsesPerPlayer = 1;
        Assert.Equal(2, Horses.Count);
        Assert.True(Call("black").Ok);
        // What an admin gives comes on top of that, up to what the window can be told of.
        Give("cream");
        Assert.Equal("stable/full", Tame(Wild("cream")).Reply.Key);
        while (Horses.Count < HorseView.MostHorses) Give("grey");
        Assert.Equal("admin/stable-full", Ask(p => _keeper.Give(p, "cream", null)).Key);
    }

    /// <summary>A line that counts them all says horses only where all are some, whatever else has a name of its own.</summary>
    [Theory]
    [InlineData("bay", true), InlineData("croc-swamp", false)]
    public void AFullStableWithAPegasusFirstSaysHorsesOnlyOfHorses(string second, bool horses)
    {
        _world.Rules.HorsesPerPlayer = 2;
        Give("pegasus");
        Give(second);
        var full = Tame(Wild("cream")).Reply;
        Assert.Equal("stable/full", full.Key);
        Assert.Equal(horses, WordsTests.NamesAHorse(full.For(_ada.Entity)));
    }

    [Fact]
    public void AHorseSetFreeLeavesTheStableAndTheNextOneIsCalled()
    {
        Give("bay");
        Give("black", Swift);
        List<(TamedHorse Horse, WorldPosition At, double? Yaw)> free = [];
        _keeper.SetFree += (horse, at, yaw) => free.Add((horse, at, yaw));
        Call("black");
        _keeper.Rename(_ada.Entity.Id, "Coal");
        PlaceBody(12);
        _world.Yaws[Body] = 75;
        _world.Riders[Body] = new EntityId(99);
        Assert.Equal("horse/friend-rides", Free(State.Id).Key);
        _world.Riders.Clear();

        Assert.Equal("stable/set-free", Free(State.Id).Key);
        var (horse, at, yaw) = Assert.Single(free);
        Assert.Equal(("black", "Coal", Swift, new WorldPosition(12, 0, 0), 75), (horse.Coat, horse.Name, horse.Gifts, at, Math.Round(yaw!.Value, 3)));
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal(("bay", null), (Assert.Single(Horses).Livery, State.Name));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("kiln-warhorse:horse-bay", TheHorse().Definition);

        Assert.Equal("stable/not-here", Free(horse.Id).Key);
        Assert.Equal("stable/set-free", Free(State.Id).Key);
        Assert.Equal(HorseWhereabouts.None, State.Where);
        Assert.False(_world.RecordOf(Ada).HasHorse);
    }

    [Fact]
    public void OneInItsStallIsSetFreeWithoutTouchingTheOneThatIsOut()
    {
        Give("bay");
        Give("black");
        Call();
        var (old, freed) = (Body, 0);
        _keeper.SetFree += (_, at, yaw) =>
        {
            freed++;
            Assert.Equal((new WorldPosition(0, 0, 0), null), (at, yaw));   // where its owner stands
        };
        Assert.True(Free(Id("black")).Ok);
        Assert.Equal((1, old, "bay"), (freed, Body, Assert.Single(Horses).Livery));
    }

    [Fact]
    public void AFallenHorseIsNotSetFree()
    {
        Give("bay");
        Call();
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal("horse/fallen-first", Free(State.Id).Key);
        Assert.Single(Horses);
    }

    // ----------------------------------------------------------------------------------------------------------- taming

    private int _wentWild;

    private WildHorse Wild(string coat, HorseGifts? gifts = null, double share = 1) =>
        new(new EntityId(4711), coat, gifts ?? Swift, new WorldPosition(3, 0, 4), 77, share, () => _wentWild++);

    private TameResult Tame(WildHorse horse)
    {
        var task = _kiln.As(_mod, () => _keeper.Take(_ada, horse));
        _kiln.StepUntil(() => task.IsCompleted, maxSteps: 600);
        _kiln.Step(3);
        var tamed = task.Result;
        Assert.True(tamed.Reply.Key.Length == 0 || Texts.EnglishLines.ContainsKey(tamed.Reply.Key), $"no words for {tamed.Reply.Key}");
        return tamed;
    }

    [Fact]
    public void ATamedHorseStandsWhereTheWildOneStood()
    {
        _world.Rules.HorsesMustBeTamed = true;
        Assert.True(_kiln.As(_mod, () => _keeper.MayTame(_ada.Entity.Id)).Ok);
        var tamed = Tame(Wild("chestnut", Swift, share: 0.6));
        Assert.True(tamed.Reply.Ok);
        Assert.Equal((true, "stable/tamed-first"), (tamed.First, tamed.Reply.Key));
        Assert.Equal((Body, 1), (tamed.Body, _wentWild));
        Assert.Equal((_ada.Entity.Id, "chestnut", new WorldPosition(3, 0, 4)), Assert.Single(_world.Expected));
        Assert.Equal(77, Assert.Single(_world.Facing));
        Assert.Equal(0.6, Assert.Single(_world.Shares).Share, 0.001);
        Assert.Equal((tamed.Horse!.Id, "chestnut", Swift, HorseOrder.Follow, null), (State.Id, State.Livery, State.Gifts, State.Order, State.Armor));
        Assert.Equal(_world.UtcNow, tamed.Horse.TamedAt);

        // The second one takes its place, also from under a friend.
        _world.Riders[Body] = new EntityId(99);
        var next = Tame(Wild("grey", Strong));
        Assert.Equal((true, false), (next.Reply.Ok, next.First));
        Assert.Equal(["chestnut", "grey"], Horses.Select(h => h.Livery));
        Assert.Equal((next.Horse!.Id, HorseWhereabouts.Home), (State.Id, Horse("chestnut").Where));
        Assert.Equal(["ride/sent-home"], _world.KeysTold(new EntityId(99)));
    }

    /// <summary>A fault of somebody who only listens must not leave the wild one there: it could be won a second time.</summary>
    [Fact]
    public void ATamedHorseIsNeverThereTwice()
    {
        _world.Rules.HorsesMustBeTamed = true;
        _keeper.Changed += _ => throw new InvalidOperationException("a listener's fault");
        var tamed = Tame(Wild("grey"));
        Assert.Equal(("stable/tamed-first", 1, 1), (tamed.Reply.Key, Horses.Count, _wentWild));
        Assert.Equal((Body, HorseWhereabouts.Out), (tamed.Body, State.Where));
    }

    /// <summary>It is nobody's any more, so it has to be out there, whatever happens to its armour.</summary>
    [Fact]
    public void AHorseSetFreeIsOutThereAlsoWhenItsArmourCannotBeGiven()
    {
        Give("bay");
        TamedHorse? wild = null;
        _keeper.SetFree += (horse, _, _) => wild = horse;
        Armors.At = at => at == "before the item is given" ? throw new KilnUnavailableException("kiln.items") : Task.CompletedTask;
        Assert.Equal("stable/set-free", Free(State.Id).Key);
        Assert.Equal("bay", wild?.Coat);
        Assert.Equal(["t4-crimson"], MyStable.Owed.Select(o => o.Armor));
        Armors.At = _ => Task.CompletedTask;
        WaitForTheBag();
        Assert.Equal(["t4-crimson"], Bag);
    }

    /// <summary>The taming is over and won. Whatever is in the way then, the horse is the player's, and it comes by itself.</summary>
    [Fact]
    public void ATamedHorseThatCantStandThereYetComesByItself()
    {
        _world.Rules.HorsesMustBeTamed = true;
        _kiln.As(_mod, () => Assert.True(Pets.Define(Pets.Definition(HorseKinds.DefinitionOf("grey"))! with
            { Limits = new PetLimits { RetainedPerCharacter = 2, LivePerCharacter = 8, LivePerWorld = 1 } }).Ok));
        var ben = Join(Ben);
        Assert.True(Ask(p => _keeper.Give(p, "grey", null), ben).Ok);
        Assert.True(Ask(_keeper.Call, ben).Ok);
        var tamed = Tame(Wild("grey"));
        Assert.True(tamed.Reply.Ok);
        Assert.Equal((EntityId.None, 1), (tamed.Body, _wentWild));
        Assert.Equal((HorseWhereabouts.Home, Swift), (State.Where, State.Gifts));
        Assert.Equal(LeftBehind.Away, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        Ask(_keeper.SendHome, ben);
        Assert.Equal("horse/coming", Ask(_keeper.ComeAfter).Key);
        Assert.Equal(HorseWhereabouts.Out, State.Where);
    }

    /// <summary>In the moment they win it another horse of theirs may just be on its way to them, and nobody asked for that.</summary>
    [Fact]
    public void ATamingThatIsWonWaitsForWhatRunsAlready()
    {
        Give("bay");
        var search = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(search.Task);
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(5);
        Assert.False(call.IsCompleted);
        // Not for ever.
        var waited = _world.StepsWaited;
        Assert.Equal("horse/busy", Tame(Wild("grey")).Reply.Key);
        Assert.Equal((HorseKeeper.WaitsForItsTurn, 0), (_world.StepsWaited - waited, _wentWild));

        Queue<TaskCompletionSource> steps = [];
        _world.Step = () =>
        {
            steps.Enqueue(new());
            return steps.Last().Task;
        };
        var take = _kiln.As(_mod, () => _keeper.Take(_ada, Wild("grey")));
        for (var i = 0; i < 3; i++)
        {
            _kiln.As(_mod, () => steps.Dequeue().SetResult());
            _kiln.Step();
        }
        Assert.False(take.IsCompleted);
        search.SetResult(true);
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 600);
        Assert.True(call.Result.Ok);
        _kiln.As(_mod, () => steps.Dequeue().SetResult());
        _kiln.StepUntil(() => take.IsCompleted, maxSteps: 600);
        Assert.Equal(("stable/tamed", 1), (take.Result.Reply.Key, _wentWild));
        Assert.Equal("grey", State.Livery);
    }

    /// <summary>If the winning player leaves during Take's busy wait and another character takes their slot, that character must not receive the mount.</summary>
    [Fact]
    public void ATamingThatWaitsOnBusyIsNeverGivenToTheNextCharacterInThatSlot()
    {
        var cam = HarnessPets.Character(3);
        Give("bay");
        var search = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(search.Task);
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(5);
        Assert.False(call.IsCompleted);

        Queue<TaskCompletionSource> steps = [];
        _world.Step = () =>
        {
            steps.Enqueue(new());
            return steps.Last().Task;
        };
        var take = _kiln.As(_mod, () => _keeper.Take(_ada, Wild("grey")));
        for (var i = 0; i < 3; i++)
        {
            _kiln.As(_mod, () => steps.Dequeue().SetResult());
            _kiln.Step();
        }
        Assert.False(take.IsCompleted);

        search.SetResult(true);
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 600);
        Assert.True(call.Result.Ok);
        Leave(Ada);
        // Another character occupies Ada's old entity slot before Take resumes.
        _world.Characters[_ada.Entity.Id] = cam;
        _world.Places[_ada.Entity.Id] = new(0, 0, 0);
        _kiln.As(_mod, () => steps.Dequeue().SetResult());
        _kiln.StepUntil(() => take.IsCompleted, maxSteps: 600);

        Assert.Equal(("horse/not-ready", 0), (take.Result.Reply.Key, _wentWild));
        Assert.Empty(_world.StableOf(cam).Horses);

        // Even without a busy wait, a stale PlayerRef for Ada must not grant to Cam in that slot.
        _world.Step = null;
        var stale = Tame(Wild("cream"));
        Assert.Equal(("horse/not-ready", 0), (stale.Reply.Key, _wentWild));
        Assert.Empty(_world.StableOf(cam).Horses);
    }

    /// <summary>A server without wild horses doesn't send anybody to look for one.</summary>
    [Fact]
    public void WhereNoHorsesLiveNobodyIsSentToFindOne()
    {
        _world.Rules.HorsesMustBeTamed = true;
        _world.Settings.Taming.WildHerds = WildHerdsAmount.None;
        Assert.Equal("horse/none-here", Call().Key);
    }

    [Fact]
    public void WhereHorsesMustBeTamedACallGivesNone()
    {
        _world.Rules.HorsesMustBeTamed = true;
        Assert.Equal("horse/in-the-wild", Call().Key);
        Assert.Equal("horse/in-the-wild", Ask(_keeper.Call).Key);      // no horse, so nothing to wait for between two calls
        Assert.Equal("horse/in-the-wild", Ask(_keeper.Follow).Key);
        Assert.Empty(_kiln.Pets.Of(Ada));
        Assert.Empty(_moments.Names);
        Assert.Equal(HorseWhereabouts.None, State.Where);
        // A horse from before stays, and keeps its coat.
        Give("bay");
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("livery/its-own", Ask(p => _keeper.SetLivery(p, "black")).Key);
    }

    private string Hint(PlayerRef? player = null) => _kiln.As(_mod, () => _keeper.HintAboutHerds((player ?? _ada).Entity.Id)).Key;

    [Fact]
    public void HowToComeNearAHerdIsSaidOnceToEachPlayer()
    {
        var ben = Join(Ben);
        Assert.Equal("", _kiln.As(_mod, () => _keeper.HintAboutHerds(new EntityId(999))).Key);
        Assert.Equal("wild/too-quick", Hint());
        Assert.Equal("", Hint());
        Assert.Equal("wild/too-quick", Hint(ben));
        // After a restart they still know.
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(JsonSerializer.Serialize(_world.Stables[Ada]))!;
        Assert.Equal("", Hint());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoHasTamedAHorseKnowsHowToComeNearAHerd(bool setsItFree)
    {
        _world.Rules.HorsesMustBeTamed = true;
        Assert.True(Tame(Wild("grey")).Reply.Ok);
        if (setsItFree)
        {
            Assert.True(Free(Id("grey")).Ok);
            Assert.Empty(Horses);
        }
        Assert.Equal("", Hint());
    }

    /// <summary>A horse that was a gift taught them nothing about herds.</summary>
    [Fact]
    public void WhoWasGivenAHorseIsStillTold()
    {
        Give("bay");
        Assert.Equal("wild/too-quick", Hint());
    }

    [Fact]
    public void WhetherAPlayerHasAHorseIsOnlyToldOnceTheirCharacterIsKnown()
    {
        Assert.False(Has(_ada.Entity.Id));
        Assert.Null(Has(new EntityId(999)));
        Give("bay");
        Assert.True(Has(_ada.Entity.Id));
        // One of beta.1 counts from the first moment on.
        _world.Stables.Clear();
        LoadBeta1(Beta1(Guid.NewGuid()));
        Assert.True(Has(_ada.Entity.Id));
        _world.Ready = false;
        Assert.Null(Has(_ada.Entity.Id));

        bool? Has(EntityId player) => _kiln.As(_mod, () => _keeper.HasHorse(player));
    }

    // ------------------------------------------------------------------------------------------------------ what is saved

    [Fact]
    public void TheStableSurvivesItsSave()
    {
        Give("bay");
        Give("black", new HorseGifts(.9, .6, .5, .4, .3, .7, .8));
        Assert.Equal(0, Horse("black").Gifts.Flight);  // it has no wings
        // Every gift is saved, that one too.
        _world.StableOf(Ada).Find(Id("black"))!.Gifts = new HorseGifts(.9, .6, .5, .4, .3, .7, .8);
        _keeper.Rename(_ada.Entity.Id, "Coal", Id("black"));
        var saved = JsonSerializer.Serialize(_world.StableOf(Ada));
        var back = JsonSerializer.Deserialize<StableRecord>(saved)!;
        Assert.Equal(saved, JsonSerializer.Serialize(back));
        Assert.Equal((_world.StableOf(Ada).Chosen, .8, "Coal"), (back.Chosen, back.Horses[1].Gifts.Flight, back.Horses[1].Name));
        Assert.DoesNotContain("Rarity", saved);
        Assert.DoesNotContain("Mean", saved);

        // What an update adds is not in an older save, and nonsense in one harms nobody.
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(
            """{"Horses":[null,{"Coat":"bay","Gifts":null},{"Id":"00000000-0000-0000-0000-000000000001","Coat":"black","Gifts":{"Speed":7}}]}""")!;
        _world.Records.Remove(Ada);
        Assert.Equal(["bay", "black"], Horses.Select(h => h.Livery));
        Assert.Equal(2, Horses.Select(h => h.Id).Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, Horses.Select(h => h.Id));
        Assert.Equal(HorseGifts.Average, Horse("bay").Gifts);
        Assert.Equal(1.15, HorseNumbers.Of(Horse("black").Gifts).Speed, 6);
        Assert.Equal("horse/coming", Call().Key);
    }

    /// <summary>KitModTests types all of them in chat, where no horse can be made.</summary>
    [Fact]
    public void EachCommandForAHorseDoesItsOwn()
    {
        try
        {
            _kiln.As(_mod, () =>
            {
                Stable.Open(_keeper);
                _ = Commands.RegisterAll(new KitCommands(null!, () => null, () => null, () => null));
            });
            foreach (var (typed, done) in new (string, Func<HorseState, bool>)[]
            {
                ("horse call", h => h.Where == HorseWhereabouts.Out), ("horse stay", h => h.Order == HorseOrder.Stay),
                ("warhorse follow", h => h.Order == HorseOrder.Follow), ("horse home", h => h.Where == HorseWhereabouts.Home),
            })
            {
                Assert.False(done(State), typed);
                var result = _kiln.RunCommand(CommandSource.ForPlayer(_ada.Entity.Id, "Ada"), typed);
                Assert.True(result.Error is null, $"{typed}: {result.Error}");
                _kiln.StepUntil(() => done(State), maxSteps: 600);
                _kiln.Step(5);
            }
        }
        finally { Stable.Reset(); }
    }

    // ------------------------------------------------------------------------------------------------------------ admins

    [Fact]
    public void AnAdminGivesListsAndTakesAwayHorses()
    {
        try
        {
            _kiln.As(_mod, () =>
            {
                Stable.Open(_keeper);
                _ = Commands.RegisterAll(new KitCommands(null!, () => null, () => null, () => null));
            });
            // Commands know a player by name.
            const string who = "Eve";
            var eve = _kiln.Players.Join(who).Entity;
            _kiln.Step();
            _world.Characters[eve] = Ben;
            string[] Coats() => [.. _kiln.As(_mod, () => _keeper.HorsesOf(eve)).Select(h => h.Livery)];
            Assert.Contains(Texts.Get("en", "admin/no-horse"), Run($"horse list {who}"));
            Assert.Contains("a coat (bay, black", Run($"horse give {who} purple"));
            Assert.Contains("a new horse: Black, Legendary", Run($"horse give {who} black legendary"));
            Assert.Contains("a new horse: Gray, Uncommon", Run($"horse give {who} 90 50 50 50 60 50 grey"));
            var list = Run($"horse list {who}");
            Assert.Contains("1. Black: Black, Legendary, At home. Speed ", list);
            Assert.Contains("2. Gray: Gray, Uncommon, At home. Speed 90, Stamina 50, Jump 50, Turning 50, Health 60, Strength 50. Steel Barding, Azure.", list);

            // It can't be undone: with two of them it has to be said which one.
            Assert.Contains("That player has 2 horses.", Run($"horse remove {who}"));
            Assert.Contains("That player has 2 horses.", Run($"horse remove {who} 3"));
            Assert.Equal(["black", "grey"], Coats());
            Assert.Contains("Black is gone for good.", Run($"horse remove {who} 1"));
            Assert.Equal(["grey"], Coats());
            Assert.Contains("Gray is gone for good.", Run($"horse remove {who}"));
            Assert.Contains(Texts.Get("en", "admin/no-horse"), Run($"horse remove {who}"));
        }
        finally { Stable.Reset(); }

        string Run(string line)
        {
            var result = _kiln.RunCommand(line);
            _kiln.Step(5);
            return result.Error + string.Join("\n", result.Output);
        }
    }
}
