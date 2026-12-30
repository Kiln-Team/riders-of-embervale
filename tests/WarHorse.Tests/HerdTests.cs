// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The parts together, on Kiln.Pets' real records: from the pet to the saddle and back.</summary>
public sealed class HerdTests : IDisposable
{
    private static readonly CharacterKey Ada = HarnessPets.Character(1);

    private readonly KilnHarness _kiln = new();
    private readonly FakeWorld _world = new();
    private readonly Moments _moments = new();
    private readonly ModHandle _mod;
    private readonly Herd _herd;
    private readonly EntityId _ada;
    private ulong _step = 1000;

    public HerdTests()
    {
        _herd = _world.Herd = new Herd(_world, _world, _world, _world, _world, _world, _world, null!);
        try
        {
            _mod = Stand.Start(_kiln);
            _ada = _kiln.Pets.Join(Ada, new WorldPosition(0, 0, 0)).Entity.Id;
            _world.Characters[_ada] = Ada;
            _world.Places[_ada] = new(0, 0, 0);
            _kiln.As(_mod, () =>
            {
                Stand.Define(_world.Rules);
                _herd.Keeper.Listen();
            });
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _moments.Dispose();
        _kiln.Dispose();
    }

    private void Tick(int steps = 1)
    {
        for (var i = 0; i < steps; i++)
        {
            _kiln.As(_mod, () => _herd.Tick(new SaddleTick(++_step, 1 / 30.0)));
            _kiln.Step();
        }
    }

    private StableReply Ask(Func<EntityId, Task<StableReply>> request)
    {
        _world.UtcNow += TimeSpan.FromSeconds(10);
        var task = _kiln.As(_mod, () => request(_ada));
        for (var i = 0; i < 600 && !task.IsCompleted; i++) Tick();
        var answer = task.GetAwaiter().GetResult();
        Tick(3);
        return answer;
    }

    private EntityId Body => Assert.Single(_kiln.Pets.Bodies).Id;
    private PetSnapshot TheHorse => Assert.Single(_kiln.Pets.Of(Ada), p => p.Life != PetLife.Released);

    private void CallAndMount()
    {
        Assert.Equal("horse/first", Ask(_herd.Keeper.Call).Key);
        _world.Places[Body] = new(2, 0, 0);
        _world.SetHealth(Body, 100);
        _world.SeatBody = Body;
        Assert.True(Ask(_herd.Keeper.Call).Ok);
        _world.SeatAll();
        Tick();
        Assert.Equal(_ada, _herd.Saddle.RiderOf(Body));
    }

    /// <summary>A legendary armour works for whoever sits, and stops when they begin to get off (<see cref="ArmorPowers"/>).</summary>
    [Fact]
    public void WhoSitsInTheSaddleHasWhatTheHorsesArmourGives()
    {
        Assert.Empty(ArmorPowers.Sitting(_herd.Saddle.Rides));
        CallAndMount();
        var ride = Assert.Single(_herd.Saddle.Rides);
        Assert.Equal(new Mounted(_ada, Body, ride.Horse.Worn?.Armor), Assert.Single(ArmorPowers.Sitting(_herd.Saddle.Rides)));
        ride.Horse.Worn!.Armor = "l2";
        Assert.Equal("l2", Assert.Single(ArmorPowers.Sitting(_herd.Saddle.Rides)).Armor);
        _herd.Saddle.EndRide(Body, StableReply.Done("horse/goes-home", "Comet"));
        Tick(90);
        Assert.Empty(ArmorPowers.Sitting(_herd.Saddle.Rides));
    }

    [Fact]
    public void AfterTheRideTheHorseFollowsAlsoWhenItHadBeenToldToWait()
    {
        Ask(_herd.Keeper.Call);
        Assert.Equal("horse/stays", Ask(_herd.Keeper.Stay).Key);
        _world.Places[Body] = new(2, 0, 0);
        _world.SeatBody = Body;
        _world.Press(_ada, Body);
        _world.SeatAll();
        Tick(3);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
        Assert.True(_kiln.As(_mod, () => _herd.Saddle.Dismount(_ada)).Ok);
        Tick(5);
        Assert.Equal(PetOrder.Follow, TheHorse.RequestedOrder);
        Assert.Equal(0, _world.Held);
        Assert.True(_world.Prompts.ContainsKey(Body));
        Assert.Equal(["Called", "Arrived", "Mounted", "Dismounted"], _moments.Names);
    }

    [Theory]
    [InlineData("ride")]
    [InlineData("call")]
    [InlineData("stay")]
    [InlineData("foe")]
    public void AHorseThatGrazesLeavesItsGrassForWhoeverWantsIt(string what)
    {
        Ask(_herd.Keeper.Call);
        _world.Places[Body] = new(2, 0, 0);
        _world.SetHealth(Body, 100);
        _world.SeatBody = Body;
        for (var i = 0; i < 2000 && _world.Manners is not [.., { Clip.Disposed: false }]; i++) Tick();
        var grass = _world.Manners[^1].Clip;
        Assert.False(grass.Disposed);
        var body = new HorseBody(Body, Ada, TheHorse.Id, "bay");
        if (what == "ride") _kiln.As(_mod, () => _herd.Saddle.Mount(_ada, body.Horse));
        if (what == "call")
        {
            _world.Places[Body] = new(12, 0, 0);
            _world.UtcNow += TimeSpan.FromSeconds(10);
            _kiln.As(_mod, () => _ = _herd.Keeper.Call(_ada));
        }
        if (what == "stay") _kiln.As(_mod, () => _ = _herd.Keeper.Stay(_ada));
        if (what == "foe") _kiln.As(_mod, () => _ = _herd.Keeper.Send(body, PetOrder.Attack, new EntityId(3000)));
        Assert.True(grass.Disposed);
    }

    [Fact]
    public void AHorseThatFallsUnderItsRiderLetsThemGoAndLiesThereToBeHelpedUp()
    {
        CallAndMount();
        var body = Body;
        _kiln.Pets.Down(TheHorse.Id);
        Tick(10);
        Assert.Equal(0, _herd.Saddle.RideCount);
        Assert.Equal(0, _world.Held);
        Assert.False(_world.Prompts.ContainsKey(body));
        // Once: the owner hears it from the horse, not from the saddle too.
        Assert.Equal(["horse/fell"], _world.KeysTold(_ada));

        var (lying, prompt) = Assert.Single(_world.Prompts);
        Assert.Equal("prompt/help-up", prompt.Text);
        _kiln.As(_mod, () => _world.Press(_ada, lying));
        _kiln.StepUntil(() => TheHorse.Life == PetLife.Ready && !TheHorse.Body.IsNone, maxSteps: 600);
        Tick(3);
        Assert.Contains("Revived", _moments.Names);
        Assert.Contains("horse/helped-up", _world.KeysTold(_ada));
        Assert.Equal("prompt/ride", _world.Prompts[Body].Text);
    }

    [Fact]
    public void AHorseThatWasHelpedUpStandsUpFirstAndThenCarriesItsOwner()
    {
        CallAndMount();
        _kiln.Pets.Down(TheHorse.Id);
        Tick(10);
        _kiln.As(_mod, () => _world.Press(_ada, _world.Prompts.Keys.Single()));
        _kiln.StepUntil(() => TheHorse.Life == PetLife.Ready && !TheHorse.Body.IsNone, maxSteps: 600);
        _world.Places[Body] = new(2, 0, 0);
        _world.SetHealth(Body, 40);
        _world.SeatBody = Body;
        Tick(2);
        Assert.Equal("rise", Assert.Single(_world.Manners).Name);
        Assert.Equal("ride/not-now", _kiln.As(_mod, () => _herd.Saddle.Mount(_ada, Body)).Key);
        Tick((int)(HorseClips.Seconds(HorseClips.Rise) * 30) + 2);
        Assert.True(_world.Manners[0].Clip.Disposed);
        Assert.True(_kiln.As(_mod, () => _herd.Saddle.Mount(_ada, Body)).Ok);
    }

    [Fact]
    public void SomebodyElseCantHelpItUp()
    {
        CallAndMount();
        _kiln.Pets.Down(TheHorse.Id);
        Tick(10);
        var friend = new EntityId(77);
        _world.Characters[friend] = HarnessPets.Character(9);
        _kiln.As(_mod, () => _world.Press(friend, _world.Prompts.Keys.Single()));
        Assert.Equal(["ride/not-yours"], _world.KeysTold(friend));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOwnerWhoLeavesInTheSaddleLeavesNothingAndFindsTheHorseAgain(bool autoReturn)
    {
        _world.Rules.MountsGoHomeByThemselves = autoReturn;
        CallAndMount();
        var pet = TheHorse.Id;
        _kiln.Pets.Leave(Ada);
        _world.Characters.Remove(_ada);
        Tick(5);
        Assert.Equal(0, _world.Held);
        Assert.Equal(0, _herd.Saddle.RideCount);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Empty(_herd.Keeper.Bodies);

        _kiln.Pets.Join(Ada, new WorldPosition(0, 0, 0));
        _world.Characters[_ada] = Ada;
        Tick(10);
        Assert.Equal(pet, TheHorse.Id);
        Assert.Equal(!autoReturn, TheHorse.WantsSummoned);
        if (autoReturn) Assert.Empty(_herd.Keeper.Bodies);
        else Assert.Single(_herd.Keeper.Bodies);
    }

    [Fact]
    public void ItFightsForItsOwnerAndComesBack()
    {
        Ask(_herd.Keeper.Call);
        var foe = new EntityId(3000);
        _world.Places[Body] = new(3, 0, 0);
        _world.Places[foe] = new(6, 0, 0);
        _world.Enemies.Add(foe);
        _kiln.As(_mod, () => _herd.Guard.Seen(_ada, foe, 10, false));
        Tick(3);
        Assert.Equal([(Body, foe)], _world.Sent);
        _world.Enemies.Remove(foe);
        Tick(30);
        Assert.Equal((Body, EntityId.None), _world.Sent[^1]);
        Assert.Equal(PetOrder.Follow, TheHorse.RequestedOrder);
    }

    /// <summary>Told to wait, it waits: before a fight beside it, and in the middle of one.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToldToWaitItGoesOnWaitingWhenAFightIsOver(bool before)
    {
        Ask(_herd.Keeper.Call);
        var foe = new EntityId(3000);
        _world.Places[Body] = new(3, 0, 0);
        _world.Places[foe] = new(6, 0, 0);
        _world.Enemies.Add(foe);
        if (before) Ask(_herd.Keeper.Stay);
        _kiln.As(_mod, () => _herd.Guard.Seen(_ada, foe, 10, false));
        Tick(3);
        if (!before) Ask(_herd.Keeper.Stay);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
        _world.Enemies.Remove(foe);
        Tick(30);
        if (before) Assert.Empty(_world.Sent);
        else Assert.Equal([(Body, foe)], _world.Sent);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
    }

    [Fact]
    public void IndoorsItWaitsOutsideAndTheWindowStillSaysItFollows()
    {
        Ask(_herd.Keeper.Call);
        _world.Places[Body] = new(3, 0, 0);
        _world.Roof = true;
        Tick(60);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
        Assert.Equal(HorseOrder.Follow, _kiln.As(_mod, () => _herd.Keeper.StateOf(_ada)).Order);
        _world.Roof = false;
        Tick(60);
        Assert.Equal(PetOrder.Follow, TheHorse.RequestedOrder);
    }

    [Theory]
    [InlineData(30, false)]
    [InlineData(470, true)]
    public void AfterAFlightItComesToItsOwnerHoweverFarTheyFlew(double metres, bool anew)
    {
        Ask(_herd.Keeper.Call);
        var (pet, old) = (TheHorse.Id, Body);
        _world.Places[old] = new(3, 0, 0);
        _world.Air = OwnerAir.Flies;
        Tick(60);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
        _world.Places[_ada] = new(3 + metres, 0, 0);
        _world.Air = OwnerAir.No;
        // On the ground for a second and a half, and then the moment it is announced. It lands once, whatever the looks in between say.
        Tick(150);
        Assert.Equal(anew, old != Body);
        Assert.Equal((pet, PetLife.Ready, PetOrder.Follow), (TheHorse.Id, TheHorse.Life, TheHorse.RequestedOrder));
        Assert.False(_herd.Shelter.WaitsOutside(pet));
        Assert.Single(_herd.Keeper.Bodies);
        Assert.Equal(anew ? ["Called", "Arrived", "Leaving", "Arrived"] : ["Called", "Arrived"], _moments.Names);
        Assert.Empty(_world.KeysTold(_ada));
        // It goes on as before with the new body: up again, it waits.
        _world.Places[Body] = new(metres, 0, 0);
        _world.Air = OwnerAir.Flies;
        Tick(60);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
    }

    /// <summary>Where horses don't tire they blow and are heard as they always were; the breath is only what the rider sees and spends.</summary>
    [Fact]
    public void WhereHorsesDontTireNothingListensToTheirBreath()
    {
        Ask(_herd.Keeper.Call);
        Assert.NotNull(_herd.Manners.WindOf(Body));
        _world.Rules.HorsesTire = false;
        Assert.Null(_herd.Manners.WindOf(Body));
        Assert.NotNull(_herd.Saddle.WindOf(Body));
    }

    [Fact]
    public void TheWorldsEndMidRideGivesThePlayerBackAndTheNextWorldStartsClean()
    {
        CallAndMount();
        _kiln.As(_mod, _herd.Reset);
        Assert.Equal(0, _world.Held);
        Assert.Equal(0, _herd.Saddle.RideCount);
        Assert.Equal(0, _herd.Guard.Count);
        Assert.Empty(_herd.Keeper.Bodies);
        Assert.Empty(_world.Listening);
        Assert.Equal(0, _herd.Arrival.Running);
        Tick(3);
    }

    [Theory]
    [InlineData("first call")]
    [InlineData("from home")]
    [InlineData("rested")]
    public void WhateverHappensWhileItIsAnnouncedThereIsOneHorse(string which)
    {
        if (which != "first call") Ask(_herd.Keeper.Call);
        if (which == "from home") Assert.Equal("horse/goes-home", Ask(_herd.Keeper.SendHome).Key);
        if (which == "rested")
        {
            _kiln.Pets.Down(TheHorse.Id);
            Tick(10);
            _world.UtcNow += TimeSpan.FromMinutes(_world.Rules.RestMinutes + 1);
        }
        _world.UtcNow += TimeSpan.FromMinutes(1);
        var announced = 0;
        HorseEvents.Arriving += (_, _, _) => announced++;

        var call = _kiln.As(_mod, () => _herd.Keeper.Call(_ada));
        for (var i = 0; i < 100 && announced == 0; i++) _kiln.Step();
        Assert.Equal(1, announced);
        Assert.False(call.IsCompleted);
        Assert.Equal("horse/busy", Ask(p => _herd.Keeper.SetLivery(p, "black")).Key);
        Assert.Equal("horse/busy", Ask(_herd.Keeper.Call).Key);
        Assert.Equal(PetLife.Ready, TheHorse.Life);
        Assert.Empty(_kiln.Pets.Bodies);
        for (var i = 0; i < 100 && !call.IsCompleted; i++) Tick();
        Assert.True(call.Result.Ok);
        Assert.Equal(TheHorse.Body.Id, Body);
        Assert.Equal(1, announced);
        Assert.Equal(0, _herd.Arrival.Waiting);
    }

    [Fact]
    public void AnOwnerWhoLeavesWhileItIsAnnouncedKeepsTheHorseAtHome()
    {
        Ask(_herd.Keeper.Call);
        Ask(_herd.Keeper.SendHome);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        var call = _kiln.As(_mod, () => _herd.Keeper.Call(_ada));
        _kiln.Step();
        _world.Gone.Add(_ada);
        _world.Characters.Remove(_ada);
        _kiln.Pets.Leave(Ada);
        for (var i = 0; i < 100 && !call.IsCompleted; i++) Tick();
        Assert.False(call.Result.Ok);
        Assert.Equal((PetLife.Ready, true), (TheHorse.Life, TheHorse.Body.IsNone));
        Assert.Equal(0, _herd.Arrival.Waiting);
    }

    /// <summary>Its rider lets go up in the air: the body nobody flies any more goes, and the pegasus is still theirs, whole, and once.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APegasusLeftInTheAirIsNeitherLostNorThereTwice(bool riderLeaves)
    {
        Ask(_herd.Keeper.Call);
        Assert.True(Ask(p => _herd.Keeper.SetLivery(p, "pegasus")).Ok);
        if (_kiln.Pets.Bodies.Count == 0) Ask(_herd.Keeper.Call);
        var (body, pet) = (Body, TheHorse.Id);
        _world.Places[body] = new(2, 0, 0);
        _world.SetHealth(body, 100);
        var sky = new FakeSky(_world, body);
        (_world.Sky, _world.SeatBody, _world.CanDrive) = (sky, body, true);
        _world.Press(_ada, body);
        _world.SeatAll();
        Tick(20);
        Assert.Equal(_ada, _herd.Saddle.RiderOf(body));
        for (ulong step = 1; step < 60; step++)
        {
            _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Jump, step, step,
                default, System.Numerics.Vector3.UnitZ, PlayerInputButtons.Jump, step == 1 ? PlayerInputButtons.Jump : 0, 0);
            if (sky.Has) sky.Step(1 / 30.0);
            Tick();
        }
        Assert.True(sky.Has && _world.Places[body].Y > 3, $"{_world.Places[body].Y:0.0} m");

        if (riderLeaves)
        {
            _world.Gone.Add(_ada);
            _world.Characters.Remove(_ada);
            _kiln.Pets.Leave(Ada);
        }
        else _kiln.As(_mod, () => _herd.Saddle.EndRide(body, StableReply.No("ride/ended-for-you")));
        Tick(40);
        Assert.Equal((0, 1), (_herd.Saddle.RideCount, _world.LetGoCalls));
        Assert.DoesNotContain(_kiln.Pets.Bodies, b => b.Id == body);
        Assert.Equal((pet, PetLife.Ready), (TheHorse.Id, TheHorse.Life));
        Assert.DoesNotContain("Downed", _moments.Names);
        Assert.Equal("pegasus", _world.Records[Ada].Livery);
        if (!riderLeaves) Assert.True(_world.Records[Ada].Comes || _kiln.Pets.Bodies.Count == 1);
    }

    [Fact]
    public void AnotherModsPetIsNoneOfOurBusiness()
    {
        _kiln.As(_mod, () => Assert.True(Pets.Define(HorseKinds.Definition("bay", _world.Rules) with { Id = $"{HorseKinds.ModId}:cat", Creature = "game:cat", AlsoTakes = [] }).Ok));
        var who = _kiln.Pets.Join(Ada, new WorldPosition(0, 0, 0));
        var granted = _kiln.As(_mod, () => Pets.Grant(who, $"{HorseKinds.ModId}:cat", PetRequest.New()));
        _kiln.StepUntil(() => granted.IsCompleted, maxSteps: 50);
        var cat = granted.Result.Pet!.Id;
        var summoned = _kiln.As(_mod, () => Pets.Summon(who, cat, PetRequest.New()));
        _kiln.StepUntil(() => summoned.IsCompleted, maxSteps: 50);
        Tick(3);
        Assert.Empty(_herd.Keeper.Bodies);
        Assert.Empty(_world.Prompts);
        _kiln.Pets.Down(cat);
        Tick(5);
        Assert.Empty(_moments.Names);
        Assert.Empty(_world.Told);
    }

    /// <summary>A damaged stable with a null armor debt must not throw out of Herd.Tick, skip Winds/Manners, or block later players.</summary>
    [Fact]
    public void ANullArmorDebtDoesNotBreakTheHerdTickOrLaterPlayers()
    {
        var benKey = HarnessPets.Character(2);
        var ben = _kiln.Pets.Join(benKey, new WorldPosition(0, 0, 0)).Entity.Id;
        _world.Characters[ben] = benKey;
        _world.Places[ben] = new(0, 0, 0);

        // Ben has a horse out and a waiting armor debt; Ada sits ahead of Ben with a null debt and no pending payment.
        var called = _kiln.As(_mod, () => _herd.Keeper.Call(ben));
        for (var i = 0; i < 600 && !called.IsCompleted; i++) Tick();
        Assert.Equal("horse/first", called.Result.Key);
        var benBody = Body;
        _world.Places[benBody] = new(2, 0, 0);
        _world.StableOf(benKey).Owe("t5");

        // Wind is spent (cleared by one step) and the horse is rising so Winds.Tick and Manners.Tick have visible work on the five-second step.
        var wind = _herd.Winds.Of(benBody)!;
        wind.Spend(0.5, WindRules.Of(_world.Rules));
        Tick(2);
        var shareBefore = wind.Share;
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>("""{"Owed":[null]}""")!;
        _herd.Manners.Rise(_herd.Keeper.Bodies.Single());
        Assert.True(_herd.Manners.IsRising(benBody));

        _kiln.As(_mod, () => _herd.Tick(new SaddleTick(++_step, HorseKeeper.HandOverEvery + 0.1)));
        _kiln.Step(5);

        Assert.Equal(["t5"], _world.Armors.BagOf(ben));
        Assert.Empty(_world.StableOf(benKey).Owed);
        Assert.True(wind.Share > shareBefore, $"expected Winds.Tick to recover breath from {shareBefore}, got {wind.Share}");
        Assert.False(_herd.Manners.IsRising(benBody));
        Assert.Contains(_world.Manners, m => m.Name == "rise");
    }
}
