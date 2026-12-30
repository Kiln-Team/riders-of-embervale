// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed partial class HorseKeeperTests
{
    private (SaddleCoordinator Saddle, SaddleCombatEngine Combat, HorseWind Wind) RideWithCare()
    {
        _world.Rules.MountsNeedCare = true;
        Give("cream", Strong);
        Assert.True(Call().Ok);
        var body = Assert.Single(_keeper.Bodies);
        _world.SeatBody = body.Horse;
        _world.CanDrive = true;
        _world.Places[body.Horse] = new(0, 0, 0);
        _world.SetHealth(body.Horse, 100);
        var combat = new SaddleCombatEngine(_world);
        var wind = new HorseWind(body.Mount.Gaits);
        var saddle = new SaddleCoordinator(_world, combat, null!) { WindOf = _ => wind };
        Assert.True(saddle.Offer(body));
        _world.Press(_ada.Entity.Id, body.Horse);
        _world.SeatAll();
        saddle.Tick(new(1, 1 / 60.0));
        Assert.Equal(_ada.Entity.Id, saddle.RiderOf(body.Horse));
        return (saddle, combat, wind);
    }

    [Fact]
    public void CareDuringARideChangesSpeedAndStaminaEvenBelowTheGallopClip()
    {
        var (saddle, _, wind) = RideWithCare();
        var horse = Assert.Single(_keeper.Bodies);
        var usual = horse.Mount.Reins.Gallop * HorseNumbers.Of(Strong, horse.Mount).Speed;
        ulong step = 1;
        double Gallop()
        {
            for (var i = 0; i < 300; i++)
            {
                ++step;
                _world.Input.Current = new(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sprint, step, step, Vector2.UnitY, Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);
                _world.Obey(horse.Horse, 1 / 60.0);
                saddle.Tick(new(step, 1 / 60.0));
            }
            return _world.Driven[^1].Speed;
        }

        Assert.Equal(usual * 1.05, Gallop(), 0.05);
        MyStable.TheChosen!.Care = new() { Rested = 0, Water = 0 };
        Assert.Equal(usual * 0.7, Gallop(), 0.05);
        var before = wind.Share;
        Assert.Equal(usual * 0.7, Gallop(), 0.05);
        Assert.Equal(5 / (_world.Rules.GallopSeconds * HorseNumbers.Of(Strong).Stamina * 0.7), before - wind.Share, 1e-6);
        _world.Rules.MountsNeedCare = false;
        Assert.Equal(usual, Gallop(), 0.05);
        Assert.Equal(Strong, MyStable.TheChosen.Gifts);
    }

    [Fact]
    public void CareOnTheCardAndHitsTransferredToTheHorseUseTheSameHealth()
    {
        var (_, combat, _) = RideWithCare();
        var rider = _ada.Entity.Id;
        var foe = new EntityId(4343);
        _world.Enemies.Add(foe);
        var horse = Assert.Single(_keeper.Bodies);
        var full = HorseCard.Of(Assert.Single(Horses), rider);
        Assert.Equal((147, "cream", "t4-gilded", HorseCard.Pack(Strong)), (full.HealthMax, full.Livery, full.Armor, full.Gifts));
        MyStable.TheChosen!.Care = new() { Food = 0 };
        var hungry = HorseCard.Of(Assert.Single(Horses), rider);
        Assert.Equal((98, 98, full.Gifts), (hungry.HealthMax, hungry.Health, hungry.Gifts));
        Assert.Equal(0.98, horse.Toughness(_world.Rules), 1e-9);
        var blow = new SaddleHurtContext { Attacker = foe, Target = rider, Amount = 150 };
        combat.ProcessHurt(ref blow);
        Assert.Equal(hungry.Health, Assert.Single(_world.Forwarded).Amount);
        Assert.Equal(52, blow.Amount);
        _world.Rules.MountsNeedCare = false;
        Assert.Equal(140, HorseCard.Of(Assert.Single(Horses), rider).HealthMax);
    }

    [Fact]
    public void CareChangesTheNextAttackWithoutGettingOff()
    {
        var (saddle, _, _) = RideWithCare();
        var foe = new EntityId(4343);
        var rear = Mounts.Default.Fights.Front!;
        _world.Enemies.Add(foe);
        _world.Places[foe] = new(0, 0, rear.Ahead);
        MyStable.TheChosen!.Care = new() { Food = 0 };
        _world.Dodge = true;
        for (ulong i = 2; i <= 120; i++) saddle.Tick(new(i, 1 / 60.0));
        Assert.Equal(Balance.Damage(rear, 12, HorseNumbers.Of(Strong).Strength * 0.7), Assert.Single(_world.Strikes).Amount);
    }

    [Theory]
    [InlineData("call")]
    [InlineData("coat")]
    [InlineData("follow")]
    public void CareDuringABodyReplacementOnlyRecoversOnARealTripHome(string how)
    {
        _world.Rules.MountsNeedCare = true;
        Assert.True(Call().Ok);
        var original = Body;
        var mine = MyStable.TheChosen!;
        mine.Care = new() { Food = 0, Water = 0.15, Rested = 0.75, ZeroSeconds = 630 };
        if (how == "coat")
        {
            PlaceBody(2);
            Assert.True(Ask(p => _keeper.SetLivery(p, "black")).Ok);
        }
        else
        {
            Assert.True(Ask(_keeper.Stay).Ok);
            PlaceBody(300);
            Assert.True((how == "follow" ? Ask(_keeper.Follow) : Call()).Ok);
        }
        Assert.NotEqual(original, Body);
        Assert.Equal(mine.Id, State.Id);
        Assert.Equal(new CareSnapshot(0, 0.15, 0.75), State.Care);
        Assert.Equal(630, mine.Care.ZeroSeconds);

        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.Equal(new CareSnapshot(0.4, 0.4, 0.75), State.Care);
        Assert.Equal(0, mine.Care.ZeroSeconds);
        Assert.True(Call().Ok);
        mine.HomePlace = Guid.NewGuid();
        mine.Care.Food = 0.1;
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.True(Call().Ok);
        Assert.Equal(0.1, State.Care.Food);
    }

    [Fact]
    public void ACallReservesTheHorseUntilThePetBodyArrives()
    {
        _world.Rules.MountsNeedCare = true;
        Give("cream", Strong);
        var mine = MyStable.TheChosen!;
        mine.HomePlace = Guid.NewGuid();
        var waiting = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(waiting.Task);
        _keeper.VacateHomeBody = (_, _, _) => (new(5, 0, 0), 71);
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.StepUntil(() => _world.Expected.Count > 0, maxSteps: 30);
        Assert.Equal(71, Assert.Single(_world.Facing));
        Assert.Empty(_keeper.Bodies);
        var reserved = _keeper.AwayFromHome(Ada, mine.Id);
        _kiln.As(_mod, () => waiting.SetResult(true));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 60);
        Assert.True(call.IsCompletedSuccessfully);
        Assert.Equal(mine.Id, Assert.Single(_keeper.Bodies).Id);
        Assert.True(reserved);
        Assert.True(_keeper.AwayFromHome(Ada, mine.Id));
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.False(_keeper.AwayFromHome(Ada, mine.Id));
    }

    [Fact]
    public void AFallenHorseCannotStandInItsStableWhileItsOwnerIsAway()
    {
        _world.Rules.MountsNeedCare = true;
        Assert.True(Call().Ok);
        var mine = MyStable.TheChosen!;
        mine.HomePlace = Guid.NewGuid();
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(4);
        Assert.Empty(_keeper.Bodies);
        Assert.True(_keeper.AwayFromHome(Ada, mine.Id));
        Leave(Ada);
        Assert.True(_keeper.AwayFromHome(Ada, mine.Id));
    }

    [Fact]
    public void CallingMidNoCutHomeClipWaitsForClipToFinishWithoutDespawningOrDoubleBodies()
    {
        _world.Rules.MountsNeedCare = true;
        Give("leopard-snow", Strong);
        var mine = MyStable.TheChosen!;
        mine.HomePlace = Guid.NewGuid();

        var spinDone = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        var searchDone = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(searchDone.Task);
        _keeper.WaitVacateHomeBody = (_, _, _) => spinDone.Task;

        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(2);

        // While waiting for the no-cut home clip to finish in view:
        // - AwayFromHome stays false so HomeLife does not cut/despawn the spinning home body.
        // - No pet body exists yet (never two bodies).
        // - A second Call returns horse/busy cleanly.
        Assert.False(call.IsCompleted);
        Assert.False(_keeper.AwayFromHome(Ada, mine.Id));
        Assert.Empty(_keeper.Bodies);
        Assert.Equal("horse/busy", Ask(_keeper.Call).Key);

        // Clip ends -> home body despawns and completes waiter -> AwayFromHome immediately reserves the mount while Summon runs!
        _kiln.As(_mod, () => spinDone.SetResult((new(7, 0, 3), 42)));
        _kiln.StepUntil(() => _world.Expected.Count > 0, maxSteps: 30);
        Assert.True(_keeper.AwayFromHome(Ada, mine.Id));
        Assert.Equal(42, Assert.Single(_world.Facing));
        Assert.Empty(_keeper.Bodies);

        _kiln.As(_mod, () => searchDone.SetResult(true));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 60);
        Assert.True(call.IsCompletedSuccessfully);
        Assert.True(call.Result.Ok);
        Assert.Equal(mine.Id, Assert.Single(_keeper.Bodies).Id);
        Assert.True(_keeper.AwayFromHome(Ada, mine.Id));

        // If the caller loses room while waiting for the clip to finish, the call aborts cleanly with horse/no-room.
        Assert.True(Ask(_keeper.SendHome).Ok);
        _world.UtcNow += TimeSpan.FromSeconds(10);
        var spinDone2 = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        _keeper.WaitVacateHomeBody = (_, _, _) => spinDone2.Task;
        var call2 = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(2);
        Assert.False(call2.IsCompleted);
        _world.Roof = true;
        _kiln.As(_mod, () => spinDone2.SetResult((new(7, 0, 3), 42)));
        _kiln.StepUntil(() => call2.IsCompleted, maxSteps: 30);
        Assert.True(call2.IsCompletedSuccessfully);
        Assert.Equal("horse/no-room", call2.Result.Key);
        Assert.Empty(_keeper.Bodies);
        Assert.False(_keeper.AwayFromHome(Ada, mine.Id));
    }

    [Theory]
    [InlineData("session")]
    [InlineData("world")]
    [InlineData("replacement")]
    [InlineData("leave")]
    [InlineData("dead")]
    public void ACallWaitingForAHomeTurnBelongsToOneSessionAndMount(string lost)
    {
        Give("leopard-snow", Strong);
        var mine = MyStable.TheChosen!;
        mine.HomePlace = Guid.NewGuid();
        var done = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        _keeper.WaitVacateHomeBody = (_, _, _) => done.Task;
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(3);
        Assert.False(call.IsCompleted);
        switch (lost)
        {
            case "session": _world.Session++; break;
            case "world": _kiln.As(_mod, _keeper.Reset); break;
            case "replacement": mine.Id = MyStable.Chosen = Guid.NewGuid(); break;
            case "leave": Leave(Ada); break;
            case "dead": _world.OnFeet = false; break;
        }
        _kiln.As(_mod, () => done.SetResult(null));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 30);
        Assert.True(call.IsCompletedSuccessfully);
        Assert.False(call.Result.Ok);
        Assert.Empty(_world.Expected);
        Assert.Empty(_kiln.Pets.Bodies);
    }

    [Fact]
    public void TheWindowHearsTheCallBeforeTheHomeTurnEnds()
    {
        Give("leopard-snow", Strong);
        MyStable.TheChosen!.HomePlace = Guid.NewGuid();
        var done = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        _keeper.WaitVacateHomeBody = (_, _, _) => done.Task;
        var heard = false;
        _keeper.Changed += p => heard |= p == _ada.Entity.Id && _keeper.StateOf(p).Where == HorseWhereabouts.Changing;
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(3);
        Assert.False(call.IsCompleted);
        var heardInTime = heard;
        Assert.Equal("horse/busy", Ask(_keeper.Call).Key);
        _kiln.As(_mod, () => done.SetResult(null));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 30);
        Assert.True(call.Result.Ok);
        Assert.True(heardInTime);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHomeTurnStaysVisibleWhileKilnCreatesThePetRecord(bool chosen)
    {
        Give("leopard-snow", Strong);
        if (!chosen) Give("black", Strong);
        var mine = chosen ? MyStable.TheChosen! : MyStable.Find(Id("black"))!;
        mine.HomePlace = Guid.NewGuid();
        var done = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        var asked = false;
        _keeper.WaitVacateHomeBody = (_, _, _) => { asked = true; return done.Task; };
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id, mine.Id));
        var away = _keeper.AwayFromHome(Ada, mine.Id);
        _kiln.StepUntil(() => asked, maxSteps: 30);
        _kiln.As(_mod, () => done.SetResult(null));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 30);
        Assert.True(call.Result.Ok);
        Assert.False(away);
    }

    [Fact]
    public void CallingADragonCannotBypassAPendingHorseCallForTheSamePlayer()
    {
        Give("leopard-snow", Strong);
        MyStable.TheChosen!.HomePlace = Guid.NewGuid();
        var ben = Join(Ben);
        var done = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        _keeper.WaitVacateHomeBody = (_, _, _) => done.Task;
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(3);
        Assert.False(call.IsCompleted);
        Assert.False(_keeper.WaitingAtHome(ben.Entity.Id));

        var nest = new FakeOwn();
        nest.All.HorseCallPending = _ => _keeper.WaitingAtHome(_ada.Entity.Id);
        Assert.True(nest.All.Give(FakeOwn.Ann, "b").Ok);
        var second = nest.All.Call(FakeOwn.Ann);
        _kiln.As(_mod, () => done.SetResult(null));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 30);
        Assert.True(call.Result.Ok);
        Assert.False(_keeper.WaitingAtHome(_ada.Entity.Id));
        Assert.Equal("any:horse/busy", second.Key);
        Assert.Equal(0, nest.HorsesHome);
        Assert.Null(nest.All.RideOf(FakeOwn.Ann));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADelayedCallChecksForTravelAndBorrowingAnotherPlayersMount(bool traveling)
    {
        var ben = Join(Ben);
        Assert.True(Ask(_keeper.Call, ben).Ok);
        var borrowed = Body;
        Give("leopard-snow", Strong);
        MyStable.TheChosen!.HomePlace = Guid.NewGuid();
        var done = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
        _keeper.WaitVacateHomeBody = (_, _, _) => done.Task;
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.Step(3);
        Assert.False(call.IsCompleted);
        if (traveling) _world.Gone.Add(_ada.Entity.Id);
        else _world.Riders[borrowed] = _ada.Entity.Id;
        _kiln.As(_mod, () => done.SetResult(null));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 30);
        Assert.Equal(traveling ? "horse/not-ready" : "horse/get-down-first", call.Result.Key);
        Assert.Equal(borrowed, Body);
        Assert.Single(_world.Expected);
    }

    [Fact]
    public void LiveHomeRideCheckLetsTheKeeperSayYes()
    {
        Give("bay", Strong);
        var bay = MyStable.TheChosen!;
        var world = new LiveWorld(null!, _mod.Context.Log)
        {
            Herd = new Herd(_world, _world, _world, _world, _world, _world, _world, _mod.Context.Log)
        };
        var live = new LiveHomeLife(world, null!, null!, null!, null!, null!, _mod.Context.Log);
        var place = new PlaceEntry(new PlaceRecord(), StableBlocks.Of(StablePieceKind.StrawBed));
        place.Record.Assign(Ada, bay.Id, false, "Bay", bay.Coat, null);
        _kiln.As(_mod, () =>
        {
            Assert.Null(world.Herd.Keeper.CanMountFromHome(_ada.Entity.Id, bay.Id));
            Assert.Null(live.CanMountFromHome(_ada.Entity.Id, place, new(400)));
            _world.OnFeet = false;
            Assert.Equal("ride/not-now", live.CanMountFromHome(_ada.Entity.Id, place, new(400))?.Key);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACancelledHomeHandoverCannotSummonAnotherBody(bool takesBodies)
    {
        _world.TakesBodies = takesBodies;
        Give("bay", Strong);
        var bay = MyStable.TheChosen!;
        var calls = 0;
        var reply = Ask(p => _keeper.MountFromHome(p, bay.Id, () => { calls++; return null; }, new(5, 0, 5), 0));
        Assert.False(reply.Ok);
        Assert.Equal(1, calls);
        Assert.Empty(_keeper.Bodies);
        Assert.Empty(_world.Expected);
        Assert.Empty(_world.Mounts);
    }

    [Fact]
    public void ARefusedAdoptionAfterReconnectingReleasesTheDetachedBodyWithoutSeatingTheNewSession()
    {
        Give("bay", Strong);
        var bay = MyStable.TheChosen!;
        _world.TakesBodies = true;
        _world.Taking = _ =>
        {
            _world.Session++;
            return Task.FromResult<string?>("owner left");
        };
        var releases = 0;
        var reply = Ask(p => _keeper.MountFromHome(p, bay.Id, () =>
            (new EntityId(400), () => releases++), new(5, 0, 5), 35));
        Assert.False(reply.Ok);
        Assert.Equal(1, releases);
        Assert.Empty(_world.Expected);
        Assert.Empty(_world.Mounts);
    }

    [Fact]
    public void ARefusedAdoptionRetainsTheDetachedVisualUntilTheReplacementIsThere()
    {
        Give("bay", Strong);
        var bay = MyStable.TheChosen!;
        _world.TakesBodies = true;
        _world.Taking = _ => Task.FromResult<string?>("cannot adopt");
        var takenBack = new List<EntityId>();
        var at = new WorldPosition(5, 0, 5);
        var reply = Ask(p => _keeper.MountFromHome(p, bay.Id, () =>
            (new EntityId(400), () => takenBack.Add(Assert.Single(_keeper.Bodies).Horse)), at, 35));
        Assert.True(reply.Ok);
        Assert.Equal(Assert.Single(_world.Mounts).Horse, Assert.Single(takenBack));
        Assert.Equal(at, Assert.Single(_world.Expected).At);
        Assert.Equal(35, Assert.Single(_world.Facing));
    }

    [Fact]
    public void ARefusedAdoptionDoesNotSummonAReplacementAfterTheCallerLosesTheirFeet()
    {
        Give("bay", Strong);
        var bay = MyStable.TheChosen!;
        _world.TakesBodies = true;
        _world.Taking = _ =>
        {
            _world.OnFeet = false;
            return Task.FromResult<string?>("cannot adopt");
        };
        var releases = 0;
        var reply = Ask(p => _keeper.MountFromHome(p, bay.Id, () =>
            (new EntityId(400), () => releases++), new(5, 0, 5), 35));
        Assert.Equal("ride/not-now", reply.Key);
        Assert.Equal(1, releases);
        Assert.Empty(_keeper.Bodies);
        Assert.Empty(_world.Expected);
        Assert.Empty(_world.Mounts);
    }

    [Fact]
    public void MountingFromHomeAdoptsTheLivingBodyWithoutSwapRestoresGearAndHealthAndSendsOtherHorseHome()
    {
        _world.Rules.MountsNeedCare = true;
        _world.TakesBodies = true;
        Give("bay", Strong);
        Give("black", Strong);
        var bay = MyStable.Find(Id("bay"))!;
        var black = MyStable.Find(Id("black"))!;
        bay.Name = "Comet";
        black.Name = "Shadow";
        black.Armor = "t4";
        black.Share = 0.62;
        black.HomeSince = _world.UtcNow;
        black.Care = new() { Food = 0.55, Water = 0.72, Rested = 0.88 };
        black.HomePlace = Guid.NewGuid();

        // Bay is currently out.
        Assert.True(Ask(p => _keeper.Call(p, bay.Id)).Ok);
        var bayBody = Assert.Single(_keeper.Bodies).Horse;

        // Next pet body created by the test kit is FirstOfTheKit + 1 (since bay took FirstOfTheKit).
        var homeBody = new EntityId(FakeWorld.FirstOfTheKit.Value + 1);
        _world.LooksOn[homeBody] = HorseModels.IdOf("models/wild_black");
        var arrivedOnTheSpot = new List<bool>();
        void OnArrived(HorseMoment m) => arrivedOnTheSpot.Add(m.OnTheSpot);
        HorseEvents.Arrived += OnArrived;
        try
        {
            var takenBack = false;
            var handedOver = false;
            var reply = Ask(p => _keeper.MountFromHome(p, black.Id, () =>
            {
                handedOver = true;
                return (homeBody, () => takenBack = true);
            }, new(12, 0, 8), 45));

            Assert.True(reply.Ok);
            Assert.True(handedOver);
            Assert.False(takenBack);
            // Adopted the exact living home body with KeepHealth = false, no body swap, no wild restriction!
            Assert.Equal(homeBody, Assert.Single(_keeper.Bodies).Horse);
            Assert.NotEqual(bayBody, homeBody);
            Assert.Equal(homeBody, Assert.Single(_world.BodiesTaken).Body);
            Assert.False(Assert.Single(_world.KeepHealths));
            Assert.False(State.FightsLater);
            Assert.Equal(black.Id, State.Id);
            Assert.Equal("Shadow", State.Name);
            // Bare home override replaced by saved armor t4, and arrival puff fires (OnTheSpot == false).
            Assert.Equal(_world.Looks.ModelOn("black", "black", "t4"), _world.LooksOn[homeBody]);
            Assert.False(arrivedOnTheSpot[^1]);
            // Exact injured health share and care values preserved (nothing healed or lost).
            Assert.Equal(0.62, _world.Shares[^1].Share, 3);
            Assert.Equal(new CareSnapshot(0.55, 0.72, 0.88), State.Care);
            // Immediately mounted the owner on the adopted body!
            Assert.Equal((_ada.Entity.Id, homeBody), _world.Mounts[^1]);
        }
        finally
        {
            HorseEvents.Arrived -= OnArrived;
        }
    }

    [Fact]
    public void MountingUnarmoredHorseFromHomeClearsBareOverrideBackToSaddledModel()
    {
        _world.TakesBodies = true;
        Give("bay", Strong);
        var bay = MyStable.TheChosen!;
        bay.Armor = null;
        bay.HomePlace = Guid.NewGuid();
        var homeBody = FakeWorld.FirstOfTheKit;
        _world.LooksOn[homeBody] = HorseModels.IdOf("models/wild_bay");

        var reply = Ask(p => _keeper.MountFromHome(p, bay.Id, () => (homeBody, () => { }), new(5, 0, 5), 0));
        Assert.True(reply.Ok);
        Assert.Equal(homeBody, Assert.Single(_keeper.Bodies).Horse);
        // SetLook(homeBody, null) removes the bare override so the war-horse creature shows its saddled model.
        Assert.Null(_world.LooksOn[homeBody]);
    }

    [Fact]
    public void CallingADragonDuringAHorsesApproachOrArmorSaveIsRefusedAsBusy()
    {
        Give("bay", Strong);
        var ben = Join(Ben);
        var nest = new FakeOwn();
        nest.All.HorseCallPending = _ => _keeper.IsBusy(_ada.Entity.Id);
        Assert.True(nest.All.Give(FakeOwn.Ann, "b").Ok);
        var dragonId = nest.Stalls[FakeOwn.Ann].Chosen!.Id;
        bool Busy(EntityId p) => _kiln.As(_mod, () => _keeper.IsBusy(p));

        // 1. After RaiseCalled and during the 0.45 s ExpectBody arrival lead, WaitingAtHome is already false.
        var search = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(search.Task);
        var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.StepUntil(() => _world.Expected.Count == 1, maxSteps: 60);
        Assert.False(call.IsCompleted);
        Assert.Contains("Called", _moments.Names);
        Assert.False(_keeper.WaitingAtHome(_ada.Entity.Id));
        Assert.Equal(HorseWhereabouts.Changing, State.Where);
        Assert.True(Busy(_ada.Entity.Id));
        Assert.False(Busy(ben.Entity.Id));

        Assert.Equal("any:horse/busy", _kiln.As(_mod, () => nest.All.Call(FakeOwn.Ann)).Key);
        Assert.Equal("any:horse/busy", _kiln.As(_mod, () => nest.All.CanMountFromRoost(FakeOwn.Ann, dragonId, EntityId.None))?.Key);
        Assert.Equal(0, nest.HorsesHome);
        Assert.Null(nest.All.RideOf(FakeOwn.Ann));

        _kiln.As(_mod, () => search.SetResult(true));
        _kiln.StepUntil(() => call.IsCompleted, maxSteps: 60);
        Assert.True(call.Result.Ok);
        Assert.Single(_keeper.Bodies);
        Assert.False(Busy(_ada.Entity.Id));

        // 2. An out horse with a pending armor save is also busy: a dragon call cannot bypass it.
        Bag.Add("t5");
        var saveGate = new TaskCompletionSource();
        Armors.At = where => where == "before the save" ? saveGate.Task : Task.CompletedTask;
        var dress = _kiln.As(_mod, () => _keeper.Dress(_ada.Entity.Id, State.Id, "t5"));
        _kiln.StepUntil(() => MyStable.Paying is not null, maxSteps: 30);
        Assert.False(dress.IsCompleted);
        Assert.True(State.IsOut);
        Assert.False(_keeper.WaitingAtHome(_ada.Entity.Id));
        Assert.True(Busy(_ada.Entity.Id));
        Assert.False(Busy(ben.Entity.Id));

        Assert.Equal("any:horse/busy", _kiln.As(_mod, () => nest.All.Call(FakeOwn.Ann)).Key);
        Assert.Equal("any:horse/busy", _kiln.As(_mod, () => nest.All.CanMountFromRoost(FakeOwn.Ann, dragonId, EntityId.None))?.Key);
        Assert.Equal(0, nest.HorsesHome);
        Assert.Null(nest.All.RideOf(FakeOwn.Ann));

        Armors.At = _ => Task.CompletedTask;
        _kiln.As(_mod, () => saveGate.SetResult());
        _kiln.StepUntil(() => dress.IsCompleted, maxSteps: 60);
        Assert.True(dress.Result.Ok);
        Assert.Equal("t5", State.Armor);
        Assert.False(Busy(_ada.Entity.Id));
    }

    [Fact]
    public void SendsHorseHomeWaitsOutAnApproachingHorsePendingArmorSaveAndLeftBehindReturn()
    {
        Queue<TaskCompletionSource> steps = [];
        _world.Step = () =>
        {
            var next = new TaskCompletionSource();
            steps.Enqueue(next);
            return next.Task;
        };
        void TickSteps(int count = 1)
        {
            for (var i = 0; i < count; i++)
            {
                var queued = steps.Count;
                for (var j = 0; j < queued; j++) _kiln.As(_mod, () => steps.Dequeue().SetResult());
                _kiln.Step();
            }
        }

        try
        {
            _kiln.As(_mod, () => Stable.Open(_keeper));
            Give("bay", Strong);

            // 1. Horse is Changing during ExpectBody (IsOut == false): SendsHorseHome waits for arrival and sends it home.
            var search = new TaskCompletionSource<bool>();
            _world.Searches.Enqueue(search.Task);
            var call = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
            _kiln.StepUntil(() => _world.Expected.Count == 1, maxSteps: 60);
            Assert.Equal(HorseWhereabouts.Changing, State.Where);
            Assert.False(State.IsOut);

            var dragonServes = true;
            var goHome1 = _kiln.As(_mod, () => LiveOwnDragons.SendsHorseHomeAsync(_ada.Entity.Id, _ => dragonServes));
            TickSteps(3);
            Assert.False(call.IsCompleted);

            _kiln.As(_mod, () => search.SetResult(true));
            for (var i = 0; i < 60 && !(call.IsCompleted && goHome1.IsCompleted); i++) TickSteps();
            Assert.True(call.IsCompleted && call.Result.Ok);
            Assert.True(goHome1.IsCompletedSuccessfully);
            Assert.Equal(HorseWhereabouts.Home, State.Where);
            Assert.Empty(_keeper.Bodies);

            // 2. Out horse with a pending armor save while taming a wild dragon (OwnDragons.Takes): waits for save, then sends horse home.
            Assert.True(Call().Ok);
            Assert.True(State.IsOut);
            Bag.Add("t5");
            var saveGate = new TaskCompletionSource();
            Armors.At = where => where == "before the save" ? saveGate.Task : Task.CompletedTask;
            var dress = _kiln.As(_mod, () => _keeper.Dress(_ada.Entity.Id, State.Id, "t5"));
            _kiln.StepUntil(() => MyStable.Paying is not null, maxSteps: 30);

            var nest = new FakeOwn();
            Task? goHome2 = null;
            nest.OnSendsHorseHome = _ => goHome2 = LiveOwnDragons.SendsHorseHomeAsync(_ada.Entity.Id, _ => nest.All.RideOf(FakeOwn.Ann) is { Serves: true });
            DragonHandover handover = new(new(77), new RideSnapshot(new(1, new(77), 1, 900), FakeOwn.Ann, SaddlePolicy.ModId, RideStatus.Active, RideReason.None),
                new(new(0, 0, 26), Quaternion.Identity, 0, 0), DragonClips.Glide, 1.2);
            Assert.True(_kiln.As(_mod, () => nest.All.Takes(FakeOwn.Ann, "b", handover, () => nest.Receives(handover, default))));
            Assert.NotNull(goHome2);
            TickSteps(3);

            Armors.At = _ => Task.CompletedTask;
            _kiln.As(_mod, () => saveGate.SetResult());
            for (var i = 0; i < 60 && !(dress.IsCompleted && goHome2!.IsCompleted); i++) TickSteps();
            Assert.True(dress.IsCompleted && dress.Result.Ok);
            Assert.True(goHome2!.IsCompletedSuccessfully);
            Assert.Equal("t5", State.Armor);
            Assert.Equal(HorseWhereabouts.Home, State.Where);
            Assert.Empty(_keeper.Bodies);
            Assert.True(nest.All.RideOf(FakeOwn.Ann)?.Serves == true);

            // 3. Horse taken away and waiting to return (record.Comes == true, IsOut == false): dragon call clears Comes so HorseFetch will not bring it back.
            Assert.True(Call().Ok);
            PlaceBody(300);
            Assert.True(Ask(_keeper.TakeAway).Ok);
            Assert.Equal(HorseWhereabouts.Home, State.Where);
            Assert.False(State.IsOut);
            Assert.True(_world.RecordOf(Ada).Comes);
            Assert.Equal(LeftBehind.Away, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));

            var nest2 = new FakeOwn();
            Assert.True(nest2.All.Give(FakeOwn.Ann, "b").Ok);
            Task? goHome3 = null;
            nest2.OnSendsHorseHome = _ => goHome3 = LiveOwnDragons.SendsHorseHomeAsync(_ada.Entity.Id, _ => nest2.All.RideOf(FakeOwn.Ann) is { Serves: true });
            Assert.True(_kiln.As(_mod, () => nest2.All.Call(FakeOwn.Ann)).Ok);
            Assert.NotNull(goHome3);
            for (var i = 0; i < 60 && !goHome3!.IsCompleted; i++) TickSteps();
            Assert.True(goHome3!.IsCompletedSuccessfully);
            Assert.False(_world.RecordOf(Ada).Comes);
            Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        }
        finally { Stable.Reset(); }
    }

    [Fact]
    public void PendingDragonHorseDismissalStopsWhenDragonLeavesNewCallStartsOrOwnerDisconnects()
    {
        Queue<TaskCompletionSource> steps = [];
        _world.Step = () =>
        {
            var next = new TaskCompletionSource();
            steps.Enqueue(next);
            return next.Task;
        };
        void TickSteps(int count = 1)
        {
            for (var i = 0; i < count; i++)
            {
                var queued = steps.Count;
                for (var j = 0; j < queued; j++) _kiln.As(_mod, () => steps.Dequeue().SetResult());
                _kiln.Step();
            }
        }

        try
        {
            _kiln.As(_mod, () => Stable.Open(_keeper));
            Give("bay", Strong);
            Assert.True(Call().Ok);
            var onceWarnings = new List<string>();

            // 1. Dragon stops serving while SendsHorseHome waits for an armor save: horse stays out.
            Bag.Add("t5");
            var saveGate = new TaskCompletionSource();
            Armors.At = where => where == "before the save" ? saveGate.Task : Task.CompletedTask;
            var dress = _kiln.As(_mod, () => _keeper.Dress(_ada.Entity.Id, State.Id, "t5"));
            _kiln.StepUntil(() => MyStable.Paying is not null, maxSteps: 30);

            var dragonServes = true;
            var goHome = _kiln.As(_mod, () => LiveOwnDragons.SendsHorseHomeAsync(_ada.Entity.Id, _ => dragonServes, (_, line) => onceWarnings.Add(line)));
            TickSteps(2);
            dragonServes = false;

            Armors.At = _ => Task.CompletedTask;
            _kiln.As(_mod, () => saveGate.SetResult());
            for (var i = 0; i < 60 && !(dress.IsCompleted && goHome.IsCompleted); i++) TickSteps();
            Assert.True(dress.IsCompleted && dress.Result.Ok);
            Assert.True(goHome.IsCompletedSuccessfully);
            Assert.Equal(HorseWhereabouts.Out, State.Where);
            Assert.Single(_keeper.Bodies);
            Assert.Empty(onceWarnings);

            // 2. A newer horse call supersedes a waiting SendsHorseHome before its next step runs: horse stays out.
            Assert.True(Ask(_keeper.SendHome).Ok);
            MyStable.TheChosen!.HomePlace = Guid.NewGuid();
            var saveGate2 = new TaskCompletionSource();
            Armors.At = where => where == "before the item is given" ? saveGate2.Task : Task.CompletedTask;
            var undress = _kiln.As(_mod, () => _keeper.Dress(_ada.Entity.Id, State.Id, null));
            _kiln.Step(3);
            Assert.False(undress.IsCompleted);

            var goHome2 = _kiln.As(_mod, () => LiveOwnDragons.SendsHorseHomeAsync(_ada.Entity.Id, _ => true, (_, line) => onceWarnings.Add(line)));
            TickSteps(1);
            Assert.False(goHome2.IsCompleted);
            Armors.At = _ => Task.CompletedTask;
            _kiln.As(_mod, () => saveGate2.SetResult());
            _kiln.StepUntil(() => undress.IsCompleted, maxSteps: 60);
            Assert.True(undress.Result.Ok);
            // Before goHome2's next step runs, the player calls their horse again.
            Assert.True(Call().Ok);
            for (var i = 0; i < 60 && !goHome2.IsCompleted; i++) TickSteps();
            Assert.True(goHome2.IsCompletedSuccessfully);
            Assert.Equal(HorseWhereabouts.Out, State.Where);
            Assert.Single(_keeper.Bodies);
            Assert.Empty(onceWarnings);

            // 3. Owner disconnects while SendsHorseHome waits for a delayed home turn: exits cleanly with no warnings.
            Assert.True(Ask(_keeper.SendHome).Ok);
            _world.UtcNow += TimeSpan.FromMinutes(1);
            var turnDone = new TaskCompletionSource<(WorldPosition At, double Yaw)?>();
            _keeper.WaitVacateHomeBody = (_, _, _) => turnDone.Task;
            var pendingCall = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
            _kiln.Step(3);
            Assert.False(pendingCall.IsCompleted);

            var goHome3 = _kiln.As(_mod, () => LiveOwnDragons.SendsHorseHomeAsync(_ada.Entity.Id, _ => true, (_, line) => onceWarnings.Add(line)));
            TickSteps(2);
            Leave(Ada);
            _kiln.As(_mod, () => turnDone.SetResult(null));
            for (var i = 0; i < 60 && !(pendingCall.IsCompleted && goHome3.IsCompleted); i++) TickSteps();
            Assert.True(goHome3.IsCompletedSuccessfully);
            Assert.Empty(_world.Warnings);
            Assert.Empty(onceWarnings);
        }
        finally { Stable.Reset(); }
    }

    private static FakeOwn WaitingDragon()
    {
        var nest = new FakeOwn();
        Assert.True(nest.All.Give(FakeOwn.Ann, "b").Ok);
        Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
        nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, nest.Ride.Phase);
        return nest;
    }

    private static FakeOwn MountedLandedDragon()
    {
        var nest = WaitingDragon();
        nest.AnnAt = nest.Dragon.Feet + new Vector3(0, 0, 5);
        var dragonId = nest.Stalls[FakeOwn.Ann].Chosen!.Id;
        Assert.True(nest.All.Asked(FakeOwn.Ann, dragonId, KitAsk.DragonMount).Ok);
        nest.Run(20, () => nest.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, nest.Ride.Phase);
        Assert.True(nest.All.Carries(FakeOwn.Ann));
        return nest;
    }

    [Fact]
    public void RefusedHorseCallsLeaveAWaitingDragonInService()
    {
        Give("bay", Strong);
        Give("black", Strong);
        var nest = WaitingDragon();
        var stop = WarHorseMod.WatchHorseSwitch(m => { if (m.Owner == _ada.Entity.Id) nest.All.HorseCalled(FakeOwn.Ann); });
        try
        {
            // Low roof refuses both the usual horse and another horse without dismissing the waiting dragon.
            _world.Roof = true;
            Assert.Equal("horse/no-room", Call().Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, 1), (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));
            Assert.Empty(_keeper.Bodies);
            Assert.DoesNotContain("Called", _moments.Names);

            Assert.Equal("horse/no-room", Call("black").Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, "bay"), (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, State.Livery));
            Assert.Empty(_keeper.Bodies);
            Assert.DoesNotContain("Called", _moments.Names);

            // Water / off-feet also leaves the waiting dragon in service.
            (_world.Roof, _world.OnFeet) = (false, false);
            Assert.Equal("horse/no-room", Call().Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            Assert.Empty(_keeper.Bodies);
            Assert.DoesNotContain("Called", _moments.Names);

            // A valid call on open ground switches cleanly from the waiting dragon to the usual horse.
            _world.OnFeet = true;
            Assert.Equal("horse/coming", Call().Key);
            Assert.Single(_keeper.Bodies);
            Assert.Equal((OwnEnd.Sent, false), (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);

            // A fallen horse that still rests (or has rested while under a low roof) leaves a waiting dragon in service.
            _kiln.Pets.Down(TheHorse().Id);
            _kiln.Step(5);
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
            nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
            _moments.Names.Clear();

            Assert.Equal("horse/rests", Call().Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            Assert.DoesNotContain("Called", _moments.Names);

            _world.Roof = true;
            Assert.Equal("horse/no-room", Ask(_keeper.Revive).Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));

            _world.UtcNow += TimeSpan.FromMinutes(_world.Rules.RestMinutes + 1);
            Assert.Equal("horse/no-room", Call().Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            Assert.DoesNotContain("Called", _moments.Names);

            // Back on open ground, calling the rested horse brings it out and sends the waiting dragon home.
            _world.Roof = false;
            Assert.Equal("horse/rested", Call().Key);
            Assert.Single(_keeper.Bodies);
            Assert.Equal((OwnEnd.Sent, false), (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);

            // Helping up a fallen horse at home on open ground sends a waiting dragon home once revived.
            _kiln.Pets.Down(TheHorse().Id);
            _kiln.Step(5);
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
            nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
            Assert.Equal("horse/helped-up", Ask(_keeper.Revive).Key);
            Assert.Single(_keeper.Bodies);
            Assert.Equal((OwnEnd.Sent, false), (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);

            // Choosing another horse on open ground also switches cleanly from a waiting dragon.
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
            nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
            Assert.Equal("horse/coming", Call("black").Key);
            Assert.Equal(("black", HorseWhereabouts.Out), (State.Livery, State.Where));
            Assert.Equal((OwnEnd.Sent, false), (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);
        }
        finally
        {
            stop();
        }
    }

    [Fact]
    public void CallingAHorseWhileRidingALandedDragonKeepsTheDragonAndLeavesTheHorseHome()
    {
        Give("bay", Strong);
        Give("black", Strong);
        var nest = MountedLandedDragon();
        _keeper.SitsElsewhere = p => p == _ada.Entity.Id && nest.All.Carries(FakeOwn.Ann);
        var stop = WarHorseMod.WatchHorseSwitch(m => { if (m.Owner == _ada.Entity.Id) nest.All.HorseCalled(FakeOwn.Ann); });
        try
        {
            Assert.Equal("horse/get-down-first", Call().Key);
            Assert.Equal((HorseWhereabouts.Home, "bay"), (State.Where, State.Livery));
            Assert.Empty(_keeper.Bodies);
            Assert.Equal((OwnPhase.Stands, true, true), (nest.Ride.Phase, nest.All.Carries(FakeOwn.Ann), nest.All.CardOf(FakeOwn.Ann)!.Calls));
            Assert.DoesNotContain("Called", _moments.Names);

            Assert.Equal("horse/get-down-first", Call("black").Key);
            Assert.Equal((HorseWhereabouts.Home, "bay"), (State.Where, State.Livery));
            Assert.Empty(_keeper.Bodies);
            Assert.Equal((OwnPhase.Stands, true, true), (nest.Ride.Phase, nest.All.Carries(FakeOwn.Ann), nest.All.CardOf(FakeOwn.Ann)!.Calls));
            Assert.DoesNotContain("Called", _moments.Names);

            // Even a direct HorseCalled while carrying leaves the dragon's selection untouched.
            nest.All.HorseCalled(FakeOwn.Ann);
            Assert.Equal((OwnPhase.Stands, true, true), (nest.Ride.Phase, nest.All.Carries(FakeOwn.Ann), nest.All.CardOf(FakeOwn.Ann)!.Calls));

            // Once dismounted, the normal switch to the horse works and sends the waiting dragon home.
            nest.Run(4);
            nest.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
            nest.Hold().Run(15, () => nest.Ride.Phase == OwnPhase.Waits);
            Assert.False(nest.All.Carries(FakeOwn.Ann));

            Assert.Equal("horse/coming", Call().Key);
            Assert.Equal(("bay", HorseWhereabouts.Out), (State.Livery, State.Where));
            Assert.Single(_keeper.Bodies);
            Assert.Equal((OwnEnd.Sent, false), (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);
        }
        finally
        {
            stop();
        }
    }

    [Fact]
    public void WinningAWildMountDismissesAWaitingDragonAndSelectsTheNewMount()
    {
        _world.Rules.HorsesMustBeTamed = true;
        _world.Rules.HorsesPerPlayer = 4;
        var nest = WaitingDragon();
        List<bool> onTheSpot = [];
        void NoteArrived(HorseMoment m) { if (m.Owner == _ada.Entity.Id) onTheSpot.Add(m.OnTheSpot); }
        HorseEvents.Arrived += NoteArrived;
        var stop = WarHorseMod.WatchHorseSwitch(m => { if (m.Owner == _ada.Entity.Id) nest.All.HorseCalled(FakeOwn.Ann); });
        HorseView ViewOf() => HorseView.Of(Horses, _ada.Entity.Id, _world.Rules, []) with { Dragon = nest.All.CardOf(FakeOwn.Ann) };
        try
        {
            Assert.Equal((OwnPhase.Waits, true, nest.Stalls[FakeOwn.Ann].Chosen!.Id),
                (nest.Ride.Phase, nest.All.CardOf(FakeOwn.Ann)!.Calls, WindowModel.Of(true, ViewOf(), 0).Picked));

            // Quiet in-place adoption of a wild body sends the waiting dragon home and selects the new mount.
            _world.TakesBodies = true;
            var wild = new WildHorse(FakeWorld.FirstOfTheKit, "chestnut", Swift, new(3, 0, 4), 77, 0.8, () => _wentWild++, () => () => { });
            var tamed = Tame(wild);
            Assert.Equal((true, FakeWorld.FirstOfTheKit, HorseWhereabouts.Out), (tamed.Reply.Ok, tamed.Body, State.Where));
            Assert.Equal((OwnEnd.Sent, false, tamed.Horse!.Id),
                (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, WindowModel.Of(true, ViewOf(), 0).Picked));
            Assert.Empty(_world.Expected);
            Assert.Equal(TimeSpan.Zero, State.CallReadyIn);
            Assert.DoesNotContain("Called", _moments.Names);
            Assert.Equal([true], onTheSpot);
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);

            // Fallback on-the-spot summon also sends a waiting dragon home quietly and selects the new mount.
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
            nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
            _moments.Names.Clear();
            onTheSpot.Clear();
            _world.TakesBodies = false;

            var fallback = Tame(Wild("grey", Strong));
            Assert.Equal((true, HorseWhereabouts.Out), (fallback.Reply.Ok, State.Where));
            Assert.Equal((OwnEnd.Sent, false, fallback.Horse!.Id),
                (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, WindowModel.Of(true, ViewOf(), 0).Picked));
            Assert.Equal(TimeSpan.Zero, State.CallReadyIn);
            Assert.DoesNotContain("Called", _moments.Names);
            Assert.Equal([true], onTheSpot);
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);

            // When the new mount cannot spawn yet, the waiting dragon stays until ComeAfter brings it out.
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
            nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
            _kiln.As(_mod, () => Assert.True(Pets.Define(Pets.Definition(HorseKinds.DefinitionOf("cream"))! with
                { Limits = new PetLimits { RetainedPerCharacter = 2, LivePerCharacter = 8, LivePerWorld = 1 } }).Ok));
            var ben = Join(Ben);
            Assert.True(Ask(p => _keeper.Give(p, "cream", null), ben).Ok);
            Assert.True(Ask(_keeper.Call, ben).Ok);

            var delayed = Tame(Wild("cream", Swift));
            Assert.Equal((true, EntityId.None, HorseWhereabouts.Home), (delayed.Reply.Ok, delayed.Body, State.Where));
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, 1),
                (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));

            Assert.True(Ask(_keeper.SendHome, ben).Ok);
            Assert.Equal("horse/coming", Ask(_keeper.ComeAfter).Key);
            Assert.Equal(HorseWhereabouts.Out, State.Where);
            Assert.Equal((OwnEnd.Sent, false, delayed.Horse!.Id),
                (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, WindowModel.Of(true, ViewOf(), 0).Picked));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);
        }
        finally
        {
            stop();
            HorseEvents.Arrived -= NoteArrived;
        }
    }

    [Fact]
    public void FailedWildHandoverKeepsTheWaitingDragon()
    {
        _world.Rules.HorsesMustBeTamed = true;
        _world.Rules.HorsesPerPlayer = 1;
        Give("bay", Strong);
        var nest = WaitingDragon();
        var stop = WarHorseMod.WatchHorseSwitch(m => { if (m.Owner == _ada.Entity.Id) nest.All.HorseCalled(FakeOwn.Ann); });
        try
        {
            // Full stable refuses the handover and leaves the waiting dragon out and selected.
            Assert.Equal("stable/full", Tame(Wild("grey", Swift)).Reply.Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, 1),
                (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));
            Assert.Empty(_keeper.Bodies);

            // Missing Kept id refuses the handover and leaves the waiting dragon out and selected.
            Assert.Equal("stable/not-here", Tame(Wild("pegasus") with { Kept = Guid.NewGuid() }).Reply.Key);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, 1),
                (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));
            Assert.Empty(_keeper.Bodies);

            // Another player winning a wild mount never dismisses Ada's waiting dragon.
            var ben = Join(Ben);
            var benTame = _kiln.As(_mod, () => _keeper.Take(ben, Wild("cream", Swift)));
            _kiln.StepUntil(() => benTame.IsCompleted, maxSteps: 600);
            _kiln.Step(3);
            Assert.True(benTame.Result.Reply.Ok);
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, 1),
                (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));

            // Mounting the landed dragon before handover completes refuses the handover without spawning beside her.
            _world.Rules.HorsesPerPlayer = 2;
            nest.AnnAt = nest.Dragon.Feet + new Vector3(0, 0, 5);
            Assert.True(nest.All.Asked(FakeOwn.Ann, nest.Stalls[FakeOwn.Ann].Chosen!.Id, KitAsk.DragonMount).Ok);
            nest.Run(20, () => nest.Ride.Phase == OwnPhase.Stands);
            _keeper.SitsElsewhere = p => p == _ada.Entity.Id && nest.All.Carries(FakeOwn.Ann);

            Assert.Equal("horse/get-down-first", Tame(Wild("grey", Swift)).Reply.Key);
            Assert.Equal((OwnPhase.Stands, true, true, 1),
                (nest.Ride.Phase, nest.All.Carries(FakeOwn.Ann), nest.All.CardOf(FakeOwn.Ann)!.Calls, Horses.Count));
        }
        finally
        {
            stop();
        }
    }

    [Fact]
    public void RidingAnotherMountBlocksCallsReviveAndDelayedSummonWhileSendHomeStillWorks()
    {
        var ben = Join(Ben);
        Assert.True(Ask(_keeper.Call, ben).Ok);
        var benHorse = Body;

        Give("bay", Strong);
        Give("black", Strong);
        _moments.Names.Clear();

        // Riding a friend's horse blocks calling one's own horse or switching to another.
        _world.Riders[benHorse] = _ada.Entity.Id;
        Assert.Equal("horse/get-down-first", Call().Key);
        Assert.Equal("horse/get-down-first", Call("black").Key);
        Assert.Equal((HorseWhereabouts.Home, "bay"), (State.Where, State.Livery));
        Assert.Single(_keeper.Bodies);
        Assert.DoesNotContain("Called", _moments.Names);
        _world.Riders.Remove(benHorse);

        // Climbing onto another mount during the ExpectBody arrival lead aborts the summon.
        var sitsElsewhere = false;
        _keeper.SitsElsewhere = p => p == _ada.Entity.Id && sitsElsewhere;
        var search = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(search.Task);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        var pending = _kiln.As(_mod, () => _keeper.Call(_ada.Entity.Id));
        _kiln.StepUntil(() => _world.Expected.Count == 2, maxSteps: 60);
        sitsElsewhere = true;
        _kiln.As(_mod, () => search.SetResult(true));
        _kiln.StepUntil(() => pending.IsCompleted, maxSteps: 60);
        Assert.Equal("horse/get-down-first", pending.Result.Key);
        Assert.Equal(HorseWhereabouts.Home, State.Where);
        Assert.Single(_keeper.Bodies);

        // Sitting elsewhere also blocks Revive, CanMountFromHome, MountFromHome, and automatic fetch.
        sitsElsewhere = false;
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal(2, _keeper.Bodies.Count);

        // SendHome must still succeed while sitting elsewhere (OwnDragons.Takes / MountFromRoost send the old horse home).
        sitsElsewhere = true;
        Assert.False(_kiln.As(_mod, () => _keeper.MayCome(_ada.Entity.Id)));
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        Assert.Equal(HorseWhereabouts.Home, State.Where);
        Assert.Single(_keeper.Bodies);

        // Fallen horse at home cannot be revived or called while sitting elsewhere.
        sitsElsewhere = false;
        Assert.Equal("horse/coming", Call().Key);
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        sitsElsewhere = true;
        Assert.Equal("horse/get-down-first", Ask(_keeper.Revive).Key);
        _world.UtcNow += TimeSpan.FromMinutes(_world.Rules.RestMinutes + 1);
        Assert.Equal("horse/get-down-first", Call().Key);
        Assert.Equal("horse/get-down-first", _kiln.As(_mod, () => _keeper.CanMountFromHome(_ada.Entity.Id, Id("black")))?.Key);
        Assert.Equal("horse/get-down-first", Ask(p => _keeper.MountFromHome(p, Id("black"), () => null, new(5, 0, 5), 0)).Key);
        Assert.Equal(HorseWhereabouts.Downed, State.Where);
        Assert.Single(_keeper.Bodies);
    }
}
