// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>One horse for each character, whatever is asked and whatever breaks in between.</summary>
public sealed partial class HorseKeeperTests : IDisposable
{
    private static readonly CharacterKey Ada = HarnessPets.Character(1), Ben = HarnessPets.Character(2);

    private readonly KilnHarness _kiln = new();
    private readonly FakeWorld _world = new();
    private readonly Moments _moments = new();
    private readonly ModHandle _mod;
    private readonly HorseKeeper _keeper;
    private readonly PlayerRef _ada;

    public HorseKeeperTests()
    {
        _keeper = new HorseKeeper(_world, null!);
        try
        {
            _mod = Stand.Start(_kiln);
            _kiln.As(_mod, () =>
            {
                Stand.Define(_world.Rules);
                _keeper.Listen();
            });
            _ada = Join(Ada);
        }
        catch
        {
            // The next test waits for the harness of this one.
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _moments.Dispose();
        _kiln.Dispose();
    }

    private PlayerRef Join(CharacterKey who)
    {
        var player = _kiln.Pets.Join(who, new WorldPosition(0, 0, 0));
        _world.Characters[player.Entity.Id] = who;
        _world.Places[player.Entity.Id] = new(0, 0, 0);
        return player;
    }

    private void Leave(CharacterKey who)
    {
        _kiln.Pets.Leave(who);
        _world.Characters.Remove(_world.PlayerOf(who));
        _kiln.Step(5);
    }

    private StableReply Ask(Func<EntityId, Task<StableReply>> request, PlayerRef? player = null)
    {
        var task = _kiln.As(_mod, () => request((player ?? _ada).Entity.Id));
        _kiln.StepUntil(() => task.IsCompleted, maxSteps: 600);
        Assert.True(task.IsCompleted, "the request never ended");
        var answer = task.GetAwaiter().GetResult();
        _kiln.Step(3);
        if (answer.Key.Length > 0) Assert.True(Texts.EnglishLines.ContainsKey(answer.Key), $"no words for {answer.Key}");
        return answer;
    }

    /// <summary>A call after the horn has rested.</summary>
    private StableReply Call()
    {
        _world.UtcNow += TimeSpan.FromMinutes(0.1);
        return Ask(_keeper.Call);
    }

    private HorseState State => _kiln.As(_mod, () => _keeper.StateOf(_ada.Entity.Id));
    private PetSnapshot TheHorse(CharacterKey? who = null) => Assert.Single(_kiln.Pets.Of(who ?? Ada), p => p.Life != PetLife.Released);
    private EntityId Body => Assert.Single(_kiln.Pets.Bodies).Id;

    private void PlaceBody(double metres) => _world.Places[Body] = new(metres, 0, 0);

    // --------------------------------------------------------------------------------------------------------- calling

    [Fact]
    public void TheFirstCallGivesAHorseAndTheNextOnesBringTheSame()
    {
        Assert.Equal(HorseWhereabouts.None, State.Where);
        Assert.Equal("horse/first", Call().Key);
        var horse = TheHorse();
        Assert.Equal(HorseKinds.DefinitionOf(Liveries.Default), horse.Definition);
        Assert.Equal(HorseWhereabouts.Out, State.Where);
        Assert.Equal(["Called", "Arrived"], _moments.Names);

        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal(HorseWhereabouts.Home, State.Where);
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(horse.Id, TheHorse().Id);
        Assert.Equal(["Called", "Arrived", "Leaving", "Called", "Arrived"], _moments.Names);
    }

    [Fact]
    public void ThereIsAWaitBetweenTwoCalls()
    {
        Call();
        var answer = Ask(_keeper.Call);
        Assert.Equal("horse/call-wait", answer.Key);
        Assert.Equal("You can call again in 3 s.", answer.For(_ada.Entity.Id));
        Assert.Equal(TimeSpan.FromSeconds(3), State.CallReadyIn);
        Assert.Equal(["Called", "Arrived"], _moments.Names);
    }

    [Fact]
    public void ACallBesideTheHorseMounts()
    {
        Call();
        PlaceBody(3);
        Assert.Equal("", Call().Key);
        Assert.Equal([(_ada.Entity.Id, Body)], _world.Mounts);
    }

    [Fact]
    public void ACallBringsAHorseThatWasToldToWait()
    {
        Call();
        PlaceBody(20);
        Assert.Equal("horse/stays", Ask(_keeper.Stay).Key);
        Assert.Equal(HorseOrder.Stay, State.Order);
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(PetOrder.Follow, TheHorse().RequestedOrder);
        Assert.Single(_world.Expected);
    }

    /// <summary>What it is told, by whom ever, from a distance: Kiln has a horse fallen whose body it can't hand over within five seconds, and
    /// that is every body without a player near. (The owner flew half a kilometre, landed, and it lay where they had left it.)</summary>
    [Theory]
    [InlineData("call", 40)]
    [InlineData("call", 300)]
    [InlineData("follow", 300)]
    [InlineData("the mod's own", 300)]
    public void OneThatIsFarAwayComesAsANewBody(string how, double metres)
    {
        Call();
        Assert.True(Ask(_keeper.Stay).Ok);
        var (pet, old) = (TheHorse().Id, Body);
        PlaceBody(metres);
        var ordered = new List<EntityId>();
        _kiln.As(_mod, () => Events.On<PetCommandChangedEvent>(e => ordered.Add(e.Change.Before.Body.Id)));
        if (how == "call") Assert.Equal("horse/coming", Call().Key);
        else if (how == "follow") Assert.Equal("horse/follows", Ask(_keeper.Follow).Key);
        else Assert.True(Sent(PetOrder.Follow));

        Assert.NotEqual(old, Body);
        Assert.DoesNotContain(old, ordered);
        Assert.Equal((pet, PetLife.Ready, PetOrder.Follow), (TheHorse().Id, TheHorse().Life, TheHorse().RequestedOrder));
        Assert.Equal((_ada.Entity.Id, Liveries.Default, null), _world.Expected[^1]);
        Assert.Equal(2, _world.Expected.Count);
        Assert.Single(_keeper.Bodies);
        Assert.Equal(["Leaving", "Arrived"], _moments.Names[^2..]);
        Assert.Empty(_world.Told);
    }

    private bool Sent(PetOrder order)
    {
        var sent = _kiln.As(_mod, () => _keeper.Send(_keeper.Bodies.Single(), order));
        _kiln.StepUntil(() => sent.IsCompleted, maxSteps: 600);
        _kiln.Step(3);
        return sent.Result;
    }

    /// <summary>In a wood it can't gallop up. From near it walks; from far off it is better beside its owner than lost.</summary>
    [Theory]
    [InlineData(45, false)]
    [InlineData(300, true)]
    public void WithoutOpenGroundItWalksIfItCan(double metres, bool anew)
    {
        Call();
        Ask(_keeper.Stay);
        var old = Body;
        PlaceBody(metres);
        _world.OpenGround = false;
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(anew, old != Body);
        Assert.Equal(PetOrder.Follow, TheHorse().RequestedOrder);
    }

    [Theory]
    [InlineData("fallen", "horse/fallen-first")]
    [InlineData("mounted", "horse/friend-rides")]
    public void WhatHappensToItWhileItIsFetchedCounts(string what, string answer)
    {
        Call();
        PlaceBody(300);
        var (old, search) = (Body, new TaskCompletionSource<bool>());
        _world.Searches.Enqueue(search.Task);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.StepUntil(() => _world.Expected.Count == 2, maxSteps: 100);
        if (what == "fallen") _kiln.Pets.Down(TheHorse().Id);
        else _world.Riders[old] = new EntityId(99);
        _kiln.Step(5);
        search.SetResult(true);
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 100);
        Assert.Equal(answer, call.Result.Key);
        Assert.DoesNotContain("Leaving", _moments.Names);
        if (what == "mounted") Assert.Equal(old, Body);
    }

    [Fact]
    public void OneThatIsTooFarAwayIsToldNothingElse()
    {
        Call();
        var old = Body;
        PlaceBody(300);
        Assert.Equal("horse/too-far", Ask(_keeper.Stay).Key);
        Assert.Equal("horse/too-far", Ask(p => _keeper.SetLivery(p, "black")).Key);
        Assert.False(Sent(PetOrder.Stay));
        Assert.False(Sent(PetOrder.Attack));
        _world.Roof = true;
        Assert.Equal((old, PetOrder.Follow, Liveries.Default), (Body, TheHorse().RequestedOrder, State.Livery));

        PlaceBody(20);
        Assert.Equal("horse/stays", Ask(_keeper.Stay).Key);
        PlaceBody(300);
        // It waits already: nothing has to reach it.
        Assert.Equal("horse/stays", Ask(_keeper.Stay).Key);
        Assert.Equal("horse/no-room", Ask(_keeper.Follow).Key);
        Assert.Equal(old, Body);
        Assert.Equal(PetLife.Ready, TheHorse().Life);
    }

    [Fact]
    public void UnderALowRoofNoHorseComes()
    {
        _world.Roof = true;
        Assert.Equal("horse/no-room", Call().Key);
        Assert.Empty(_kiln.Pets.Of(Ada));
        // Beside the horse the roof doesn't matter: nobody comes, somebody gets on.
        _world.Roof = false;
        Call();
        PlaceBody(2);
        _world.Roof = true;
        Assert.True(Call().Ok);
    }

    [Theory]
    [InlineData("first", "water")]
    [InlineData("first", "roof")]
    [InlineData("rested", "water")]
    [InlineData("rested", "roof")]
    public void AFirstOrRestedCallAbortsIfItsOwnerEntersWaterOrGoesIndoorsDuringTheDelay(string which, string why)
    {
        if (which == "rested")
        {
            Call();
            _kiln.Pets.Down(TheHorse().Id);
            _kiln.Step(5);
            _world.UtcNow += TimeSpan.FromMinutes(_world.Rules.RestMinutes + 1);
        }
        var search = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(search.Task);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        var before = _world.Expected.Count;
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.StepUntil(() => _world.Expected.Count > before, maxSteps: 100);
        Assert.False(call.IsCompleted);
        if (why == "water") _world.OnFeet = false;
        else _world.Roof = true;
        search.SetResult(false);
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 100);
        Assert.Equal("horse/no-room", call.Result.Key);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal(HorseWhereabouts.Home, State.Where);
    }

    [Fact]
    public void ACallWhileSomebodyRidesSaysWho()
    {
        Call();
        PlaceBody(1);
        _world.Riders[Body] = _ada.Entity.Id;
        Assert.Equal("horse/riding", Call().Key);
        Assert.Equal(HorseWhereabouts.Ridden, State.Where);
        _world.Riders[Body] = new EntityId(99);
        Assert.Equal("horse/friend-rides", Call().Key);
    }

    [Fact]
    public void ARiderOnTheHorseIsToldAsWhatTheyAre()
    {
        Call();
        PlaceBody(1);
        _world.Riders[Body] = _ada.Entity.Id;
        Assert.Equal("horse/get-down-first", Ask(_keeper.Stay).Key);
        Assert.Equal("horse/get-down-first", Ask(_keeper.SendHome).Key);
        Assert.Equal("horse/get-down-first", Ask(p => _keeper.SetLivery(p, "black")).Key);

        _world.Riders[Body] = new EntityId(99);
        Assert.Equal("horse/friend-rides", Ask(_keeper.Stay).Key);
        Assert.Equal("horse/friend-rides", Ask(p => _keeper.SetLivery(p, "black")).Key);
        // Its owner gets it back from anybody.
        var body = Body;
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        Assert.Equal([body], _world.EndedRides);
        Assert.Empty(_kiln.Pets.Bodies);
    }

    [Fact]
    public void TwoRequestsAtOnceAreOneRequestAndABusyLine()
    {
        var both = _kiln.As(_mod, () => (_keeper.Call(_ada.Entity.Id), _keeper.Call(_ada.Entity.Id)));
        _kiln.StepUntil(() => both.Item1.IsCompleted && both.Item2.IsCompleted, maxSteps: 100);
        Assert.Equal("horse/first", both.Item1.Result.Key);
        Assert.Equal("horse/busy", both.Item2.Result.Key);
        TheHorse();
    }

    [Fact]
    public void ARequestFromTheLastWorldDoesNotOpenTheDoorInThisOne()
    {
        TaskCompletionSource<bool> last = new(), now = new();
        _world.Searches.Enqueue(last.Task);
        _world.Searches.Enqueue(now.Task);
        Task<StableReply> Ring() => _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        var old = Ring();
        _kiln.StepUntil(() => _world.Expected.Count == 1, maxSteps: 100);
        _keeper.Reset();
        var running = Ring();
        _kiln.StepUntil(() => _world.Expected.Count == 2, maxSteps: 100);
        last.SetResult(true);
        _kiln.StepUntil(() => old.IsCompleted, maxSteps: 100);

        _world.UtcNow += TimeSpan.FromMinutes(1);
        Assert.Equal("horse/busy", Ask(_keeper.Call).Key);
        now.SetResult(true);
        _kiln.StepUntil(() => running.IsCompleted, maxSteps: 100);
        Assert.True(running.IsCompleted);
        TheHorse();
    }

    [Fact]
    public void WithoutAHorseEveryRequestSaysHowToGetOne()
    {
        Assert.Equal("horse/none", Ask(_keeper.SendHome).Key);
        Assert.Equal("horse/none", Ask(_keeper.Follow).Key);
        Assert.Equal("horse/none", Ask(_keeper.Revive).Key);
        Assert.Equal("horse/none", Ask(p => _keeper.SetLivery(p, "black")).Key);
        Assert.Equal("horse/none", _keeper.Rename(_ada.Entity.Id, "Bess").Key);
    }

    [Fact]
    public void AServerThatIsNotReadyRefusesInWordsAndTouchesNothing()
    {
        _world.Ready = false;
        Assert.Equal("horse/not-ready", Call().Key);
        Assert.Equal("horse/not-ready", _keeper.Rename(_ada.Entity.Id, "Bess").Key);
        Assert.Same(HorseState.None, State);
        Assert.Empty(_kiln.Pets.Of(Ada));
    }

    [Fact]
    public void EachPlayerHasTheirOwn()
    {
        var ben = Join(Ben);
        Call();
        Assert.Equal("horse/first", Ask(_keeper.Call, ben).Key);
        Assert.NotEqual(TheHorse().Id, TheHorse(Ben).Id);
        Assert.Equal(2, _keeper.Bodies.Count);
    }

    // ----------------------------------------------------------------------------------------------------- name and coat

    [Fact]
    public void ANameIsOneShortCleanLine()
    {
        Call();
        Assert.Equal("horse/named", _keeper.Rename(_ada.Entity.Id, "  <b>Old\u200b   Bess</b>\n ").Key);
        Assert.Equal("bOld Bess/b", State.Name);
        _keeper.Rename(_ada.Entity.Id, new string('x', 80));
        Assert.Equal(HorseKeeper.LongestName, State.Name!.Length);
        Assert.Equal("horse/unnamed", _keeper.Rename(_ada.Entity.Id, " \t").Key);
        Assert.Null(State.Name);
    }

    [Fact]
    public void ANewCoatKeepsNameWoundsPlaceAndOrder()
    {
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        PlaceBody(12);
        Ask(_keeper.Stay);
        _world.RecordOf(Ada).Share = 0.35;
        var old = TheHorse().Id;

        var answer = Ask(p => _keeper.SetLivery(p, "black"));
        Assert.Equal("Bess now wears Raven Black.", answer.For(_ada.Entity.Id));
        var horse = TheHorse();
        Assert.NotEqual(old, horse.Id);
        Assert.Equal("kiln-warhorse:horse-black", horse.Definition);
        Assert.Equal(PetOrder.Stay, horse.RequestedOrder);
        Assert.Equal([(Body, 0.35)], _world.Shares);
        Assert.Equal(new WorldPosition(12, 0, 0), _world.Expected[^1].At);
        Assert.Equal(("Bess", "black"), (State.Name, State.Livery));
        Assert.Equal("livery/worn", Ask(p => _keeper.SetLivery(p, "BLACK")).Key);
        Assert.Equal("livery/unknown", Ask(p => _keeper.SetLivery(p, "zebra")).Key);
    }

    [Fact]
    public void ANewCoatAtHomeLeavesTheHorseAtHomeStillHealing()
    {
        Call();
        Ask(_keeper.SendHome);
        _world.RecordOf(Ada).Share = 0.5;
        Assert.True(Ask(p => _keeper.SetLivery(p, "grey")).Ok);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal((50, 100), (State.Health, State.HealthMax));
        _world.UtcNow += TimeSpan.FromMinutes(2);
        Assert.Equal(70, State.Health);
        Call();
        Assert.Equal(0.7, _world.Shares[^1].Share, 0.02);
    }

    [Fact]
    public void ANewCoatAtHomeHealsNothingTwice()
    {
        Call();
        _world.RecordOf(Ada).Share = 0.2;
        Ask(_keeper.SendHome);
        _world.UtcNow += TimeSpan.FromMinutes(3);
        Assert.Equal(50, State.Health);
        foreach (var livery in (string[])["black", "grey", "cream"]) Assert.True(Ask(p => _keeper.SetLivery(p, livery)).Ok);
        Assert.Equal(50, State.Health);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        Assert.Equal(60, State.Health);
    }

    [Fact]
    public void WhoRunsTheServerReadsWhyNoHorseCame()
    {
        _kiln.As(_mod, () => Assert.True(Pets.Define(Pets.Definition(HorseKinds.DefinitionOf(Liveries.Default))! with
            { Limits = new PetLimits { RetainedPerCharacter = 2, LivePerCharacter = 8, LivePerWorld = 1 } }).Ok));
        Assert.True(Ask(_keeper.Call, Join(Ben)).Ok);
        _world.Notes.Clear();
        Assert.Equal("horse/world-full", Call().Key);
        Assert.Contains("Capacity", Assert.Single(_world.Notes));
        Assert.Empty(_world.Warnings);
    }

    [Fact]
    public void AFirstHorseInACoatThatIsGoneComesInAnother()
    {
        _world.RecordOf(Ada).Livery = "piebald";
        Assert.Equal("horse/first", Call().Key);
        Assert.Equal(Liveries.Default, State.Livery);
    }

    [Fact]
    public void AStopAfterTheNewRecordAndBeforeTheOldOneWentKeepsTheOldHorse()
    {
        Call();
        Ask(_keeper.SendHome);
        var old = TheHorse().Id;
        // The save holds both records, and the note still names the old one.
        Grant("cream");
        (_world.RecordOf(Ada).Share, _world.RecordOf(Ada).HomeSince) = (0.4, null);

        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(old, TheHorse().Id);
        Assert.Equal(Liveries.Default, State.Livery);
        Assert.Equal([(Body, 0.4)], _world.Shares);
    }

    [Fact]
    public void AStopBeforeTheNoteWasWrittenFindsTheNewHorse()
    {
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        Ask(_keeper.SendHome);
        var old = TheHorse().Id;
        var fresh = Grant("cream");
        (_world.RecordOf(Ada).Share, _world.RecordOf(Ada).HomeSince) = (0.4, null);
        Assert.True(Wait(() => Pets.Release(_ada, old, PetRequest.New())).Ok);

        Assert.Equal(HorseWhereabouts.Home, State.Where);
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(fresh, TheHorse().Id);
        Assert.Equal(("Bess", "cream"), (State.Name, State.Livery));
        Assert.Equal([(Body, 0.4)], _world.Shares);
    }

    private PetId Grant(string livery) => Wait(() => Pets.Grant(_ada, HorseKinds.DefinitionOf(livery), PetRequest.New())).Pet!.Id;

    private PetResult Wait(Func<Task<PetResult>> request)
    {
        var task = _kiln.As(_mod, request);
        _kiln.StepUntil(() => task.IsCompleted, maxSteps: 100);
        Assert.True(task.Result.Ok, task.Result.Reason);
        return task.Result;
    }

    [Fact]
    public void AnOldFetchFlagCannotSummonASavedRunaway()
    {
        Assert.True(Call().Ok);
        Assert.True(Ask(_keeper.SendHome).Ok);
        _world.Rules.MountsNeedCare = _world.Rules.MountsCanRunAway = true;
        var mine = _world.StableOf(Ada).TheChosen!;
        mine.Care = new CareRecord { RanAway = new() };
        _world.RecordOf(Ada).Comes = true;
        Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        Assert.False(Ask(_keeper.Follow).Ok);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.True(mine.Care.HasRunAway);
    }

    [Fact]
    public void AutomaticFetchLeavesAFightingMountWithItsOpponent()
    {
        _world.Rules.MountsGoHomeByThemselves = true;
        Assert.True(Call().Ok);
        PlaceBody(160);
        _keeper.Defending = _ => true;
        Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        _keeper.Defending = _ => false;
        Assert.Equal(LeftBehind.Out, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFollowerThatCannotReachItsOwnerEventuallyGoesHome(bool auto)
    {
        _world.Rules.MountsGoHomeByThemselves = auto;
        _world.Rules.MountsNeedCare = true;
        Assert.True(Call().Ok);
        PlaceBody(250);
        _world.Roof = true;
        MyStable.TheChosen!.Care = new() { Food = 0.1 };
        var fetch = new HorseFetch(_world, _keeper);
        void Watch(int steps)
        {
            for (var i = 0; i < steps; i++)
            {
                _kiln.As(_mod, () => fetch.Tick(1));
                _kiln.Step(5);
            }
        }
        Watch(5);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.True(_world.RecordOf(Ada).Comes);
        Watch(65);
        Assert.Equal(!auto, _world.RecordOf(Ada).Comes);
        Assert.Equal(auto ? 0.4 : 0.1, MyStable.TheChosen.Care.Food);
        Assert.Equal(auto, _world.KeysTold(_ada.Entity.Id).Contains("care/went-home"));
    }
}
