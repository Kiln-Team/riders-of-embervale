// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

// What happens to the horse over time: home, falls, logins, admins, changed settings.
public sealed partial class HorseKeeperTests
{
    // --------------------------------------------------------------------------------------------- home, falls, coming back

    [Fact]
    public void AtHomeWoundsClose()
    {
        Call();
        _world.RecordOf(Ada).Share = 0.2;
        Ask(_keeper.SendHome);
        _world.UtcNow += TimeSpan.FromMinutes(3);
        Assert.Equal(50, State.Health);
        _world.UtcNow += TimeSpan.FromHours(3);
        Assert.Equal(100, State.Health);
    }

    [Fact]
    public void ALogoutKeepsTheHorseAndALoginBringsItBack()
    {
        _world.Rules.MountsGoHomeByThemselves = false;
        Call();
        var id = TheHorse().Id;
        Leave(Ada);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Empty(_keeper.Bodies);

        Join(Ada);
        _kiln.Step(10);
        Assert.Equal(id, TheHorse().Id);
        Assert.Single(_keeper.Bodies);
        Assert.Equal(["Called", "Arrived", "Arrived"], _moments.Names);
    }

    /// <summary>One that sank into the tar: nothing lies there, nobody is sent to it, and the horn brings it back once it has rested.</summary>
    [Theory]
    [InlineData(5, "horse/sank")]
    [InlineData(0, "horse/sank-rested")]
    public void OneThatTheTarKeepsRestsAtHome(double minutes, string line)
    {
        _world.Rules.RestMinutes = minutes;
        Call();
        List<EntityId> asked = [], lying = [];
        _keeper.Swallowed = body => { asked.Add(body); return true; };
        _keeper.LiesDown += (body, _) => lying.Add(body);
        var body = Assert.Single(_keeper.Bodies).Horse;
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal([body], asked);
        Assert.Empty(lying);
        Assert.Equal([line], _world.KeysTold(_ada.Entity.Id));
        var state = State;
        Assert.Equal((HorseWhereabouts.Downed, null), (state.Where, state.Position));
        // The next one falls on the land.
        _keeper.Swallowed = _ => false;
        _world.UtcNow += TimeSpan.FromMinutes(minutes + 1);
        Call();
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Single(lying);
        Assert.Equal("horse/fell", _world.KeysTold(_ada.Entity.Id).Last());
    }

    [Fact]
    public void AFallenHorseLiesThereAndItsOwnerHelpsItUp()
    {
        Call();
        var falling = 0;
        EntityId lying = default;
        _keeper.Falling += _ => falling++;
        _keeper.LiesDown += (body, owner) => (lying, _) = (body, Assert.IsType<CharacterKey>(owner));
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);

        Assert.Equal(1, falling);
        Assert.False(lying.IsNone);
        Assert.Equal("Downed", _moments.Names[^1]);
        Assert.Equal(["horse/fell"], _world.KeysTold(_ada.Entity.Id));
        Assert.Equal(HorseWhereabouts.Downed, State.Where);
        Assert.Equal(TimeSpan.FromMinutes(5), State.RestsFor);
        Assert.Equal("horse/fallen-first", Ask(_keeper.Follow).Key);
        Assert.Equal("horse/fallen-first", Ask(p => _keeper.SetLivery(p, "black")).Key);

        var up = Ask(_keeper.Revive);
        Assert.True(up.Key == "horse/helped-up", $"{up.Key}: {string.Join("; ", _world.Warnings)}");
        Assert.Equal(HorseWhereabouts.Out, State.Where);
        Assert.Contains("Revived", _moments.Names);
        Assert.Equal("horse/on-its-feet", Ask(_keeper.Revive).Key);
    }

    /// <summary>Among stones there is no room to get up, and Kiln lets a horse get up only where it lies: from home it comes to its owner,
    /// still down, wherever that is.</summary>
    [Fact]
    public void AHorseThatCantGetUpWhereItLiesIsSentHomeAndHelpedUpElsewhere()
    {
        var record = _world.RecordOf(Ada);
        Assert.Equal("horse/no-room-to-rise", HorseKeeper.InWords(PetRefusal.NoSafeGround, record, lies: true).Key);
        Assert.Equal("horse/no-room", HorseKeeper.InWords(PetRefusal.NoSafeGround, record).Key);

        Call();
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.NotNull(State.Distance);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        Assert.Equal((HorseWhereabouts.Downed, null), (State.Where, State.Distance));
        Assert.Equal("horse/at-home", Ask(_keeper.SendHome).Key);
        Assert.Equal("horse/helped-up", Ask(_keeper.Revive).Key);
        Assert.Equal(HorseWhereabouts.Out, State.Where);
    }

    [Theory]
    [InlineData("water")]
    [InlineData("roof")]
    public void AStabledFallenHorseIsNotRevivedInWaterOrUnderALowRoof(string why)
    {
        Call();
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        if (why == "water") _world.OnFeet = false;
        else _world.Roof = true;
        Assert.Equal("horse/no-room", Ask(_keeper.Revive).Key);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal((HorseWhereabouts.Downed, null), (State.Where, State.Distance));

        (_world.OnFeet, _world.Roof) = (true, false);
        Assert.Equal("horse/helped-up", Ask(_keeper.Revive).Key);
        Assert.Equal(HorseWhereabouts.Out, State.Where);
    }

    /// <summary>The coat is changed by then, and the horse is gone from where it stood: "no room here" alone would read as if nothing had
    /// happened and the horse was lost.</summary>
    [Fact]
    public void ANewCoatWithNoRoomToComeBackSaysWhereTheHorseIs()
    {
        var record = _world.RecordOf(Ada);
        record.Name = "Bess";
        var black = Liveries.Find("black")!;
        var answer = HorseKeeper.Dressed(StableReply.No("horse/no-room"), record, black);
        Assert.True(answer.Ok);
        Assert.Equal("Bess now wears Raven Black and waits at home: there is no room for a horse here. Call it on open ground.", answer.For(_ada.Entity.Id));
        Assert.Equal("livery/changed", HorseKeeper.Dressed(StableReply.Done("horse/coming"), record, black).Key);
        Assert.Equal("horse/busy", HorseKeeper.Dressed(StableReply.No("horse/busy"), record, black).Key);
    }

    [Fact]
    public void ARestedHorseComesHomeByTheHornHealedInPart()
    {
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);

        var early = Call();
        Assert.Equal("Bess is still resting. Try again in 5 min.", early.For(_ada.Entity.Id));
        _world.UtcNow += TimeSpan.FromMinutes(5);
        Assert.Equal("horse/rested", Call().Key);
        var horse = TheHorse();
        Assert.Equal(PetLife.Ready, horse.Life);
        Assert.Equal([(Body, 0.3)], _world.Shares);
        Assert.Equal(("Bess", HorseWhereabouts.Out), (State.Name, State.Where));
    }

    /// <summary>It drowned, and what is left of it lies at the bottom of a lake, asleep and far from everybody. The new horse has nothing to do with
    /// that place, and the old body goes with its record.</summary>
    [Fact]
    public void ARestedHorseComesAlsoWhileItsOldBodyLiesUnderWater()
    {
        Call();
        _world.Water = at => at.X > 100;
        PlaceBody(400);
        _world.Asleep.Add(Body);
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        var (old, lying) = (TheHorse().Id, TheHorse().DownedBody.Id);
        if (!lying.IsNone)
        {
            _world.Places[lying] = new(400, -20, 0);
            _world.Asleep.Add(lying);
        }
        _world.UtcNow += TimeSpan.FromMinutes(5);

        // Its owner swims over it: a horse can't stand there, and nothing changes.
        _world.OnFeet = false;
        Assert.Equal("horse/no-room", Call().Key);
        Assert.Equal((old, HorseWhereabouts.Downed), (TheHorse().Id, State.Where));

        _world.OnFeet = true;
        _world.Expected.Clear();
        Assert.Equal("horse/rested", Call().Key);
        Assert.Equal((PetLife.Ready, HorseWhereabouts.Out), (TheHorse().Life, State.Where));
        Assert.NotEqual(old, TheHorse().Id);
        Assert.NotEqual(lying, Body);
        Assert.Equal([(_ada.Entity.Id, "bay", null)], _world.Expected);     // beside its owner, not where it lay
    }

    [Fact]
    public void AnOrderInAFightIsNotTheOwnersOrder()
    {
        Call();
        PlaceBody(5);
        var body = Assert.Single(_keeper.Bodies);
        var sent = _kiln.As(_mod, () => _keeper.Send(body, PetOrder.Follow));
        Assert.True(sent.Result);
        Ask(_keeper.Stay);
        // Told to wait it doesn't run into a fight.
        var foe = _kiln.As(_mod, () => _keeper.Send(body, PetOrder.Attack, new EntityId(77)));
        _kiln.StepUntil(() => foe.IsCompleted, maxSteps: 50);
        Assert.False(foe.Result);
        Assert.Equal(PetOrder.Stay, TheHorse().RequestedOrder);

        // After a ride it goes with its owner again, also one that had been told to wait.
        var after = _kiln.As(_mod, () => _keeper.AfterRide(body));
        _kiln.StepUntil(() => after.IsCompleted, maxSteps: 50);
        Assert.Equal(PetOrder.Follow, TheHorse().RequestedOrder);
    }

    // ---------------------------------------------------------------------------------------------------------- admins

    [Fact]
    public void AnAdminGivesAndTakesOneHorse()
    {
        Assert.Equal("admin/no-horse", Ask(_keeper.Remove).Key);
        Assert.Equal("admin/given", Ask(_keeper.Give).Key);
        Assert.Equal(HorseWhereabouts.Home, State.Where);
        Call();
        _keeper.Rename(_ada.Entity.Id, "Bess");
        _world.Riders[Body] = _ada.Entity.Id;
        var body = Body;

        Assert.Equal("admin/removed", Ask(_keeper.Remove).Key);
        Assert.Equal([body], _world.EndedRides);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal(HorseWhereabouts.None, State.Where);
        Assert.Null(State.Name);
        Assert.Equal("horse/first", Call().Key);
    }

    // ------------------------------------------------------------------------------------------------------- the facade

    [Fact]
    public void TheStableTellsItsListenersAndClosesWithTheMod()
    {
        List<EntityId> changed = [];
        try
        {
            Assert.False(Stable.Ready(out var why));
            Assert.Equal("horse/not-ready", why.Key);
            Assert.Equal("horse/not-ready", Stable.Call(_ada.Entity.Id).Result.Key);
            Stable.Open(_keeper);
            Stable.Changed += changed.Add;
            Assert.True(_kiln.As(_mod, () => Stable.Ready(out _)));
            Assert.Equal("horse/first", Ask(Stable.Call).Key);
            Assert.Contains(_ada.Entity.Id, changed);
            Assert.True(_kiln.As(_mod, () => Stable.StateOf(_ada.Entity.Id)).IsOut);
        }
        finally { Stable.Reset(); }
        Assert.Same(HorseState.None, Stable.StateOf(_ada.Entity.Id));
    }

    [Fact]
    public void SettingsThatChangeWhileTheServerRunsReachTheKinds()
    {
        var known = new HorseRules();
        var rules = new HorseRules { ReviveSeconds = 9, ReviveHealthPercent = 80 };
        _kiln.As(_mod, () =>
        {
            var watch = new HorseKinds.Watch(known, () => rules, HorseKinds.Refresh);
            watch.Tick(1);
            Assert.Equal(4, Pets.Definition(HorseKinds.DefinitionOf("bay"))!.Revive.ChannelDuration.TotalSeconds);
            watch.Tick(5);
        });
        _kiln.Step();
        foreach (var livery in Liveries.All)
        {
            var revive = _kiln.As(_mod, () => Pets.Definition(HorseKinds.DefinitionOf(livery.Key))!.Revive);
            Assert.Equal((9, 0.8), (revive.ChannelDuration.TotalSeconds, revive.HealthFraction));
        }
    }

    [Fact]
    public void WithAutomaticReturnTheSameHorseStaysHomeAtTheNextLogin()
    {
        _world.Rules.MountsGoHomeByThemselves = _world.Rules.MountsNeedCare = true;
        Assert.True(Call().Ok);
        var id = TheHorse().Id;
        MyStable.TheChosen!.Care = new() { Food = 0.1 };
        Leave(Ada);
        var beforeLogin = _moments.Names.Count;
        var back = Join(Ada);
        _kiln.Step(30);
        Assert.Empty(_keeper.Bodies);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.False(TheHorse().WantsSummoned);
        Assert.Equal(0.4, MyStable.TheChosen.Care.Food);
        // Login auto-go-home must stay silent (no Arrived/Leaving puff or sound).
        Assert.Equal(beforeLogin, _moments.Names.Count);
        _world.UtcNow += TimeSpan.FromSeconds(_world.Rules.CallCooldownSeconds + 1);
        Assert.True(Ask(_keeper.Call, back).Ok);
        Assert.Equal(id, TheHorse().Id);
        Assert.Single(_keeper.Bodies);
        Assert.Equal(["Called", "Arrived"], _moments.Names.Skip(beforeLogin));
    }

    [Fact]
    public void LeavingWhileAFollowerWaitsForRoomClearsTheOldCall()
    {
        _world.Rules.MountsGoHomeByThemselves = _world.Rules.MountsNeedCare = true;
        Assert.True(Call().Ok);
        PlaceBody(250);
        _world.Roof = true;
        var mine = MyStable.TheChosen!;
        mine.Care = new() { Food = 0.1 };
        var fetch = new HorseFetch(_world, _keeper);
        for (var i = 0; i < 2; i++)
        {
            _kiln.As(_mod, () => fetch.Tick(1));
            _kiln.Step(5);
        }
        Assert.True(_world.RecordOf(Ada).Comes);
        Leave(Ada);
        _kiln.As(_mod, () => fetch.Tick(1));
        Assert.False(_world.RecordOf(Ada).Comes);
        Assert.Equal(0.4, mine.Care.Food);
        Assert.False(_keeper.AwayFromHome(Ada, mine.Id));
    }
}
