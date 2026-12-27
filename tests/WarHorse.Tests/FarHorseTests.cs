// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Reflection;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Kiln.Pets in a game that works only the bodies near a player, which the test kit's own world leaves out. A body that sleeps keeps the
/// order it has. One that is told something new is given up for lost, and the pet with it. (Test build 5: the owner glided 470 m and
/// landed, the horse was told to follow, and five seconds later it "had fallen".)
/// </summary>
public class SleepyPets : DispatchProxy
{
    private object _real = null!;
    private Func<EntityId, bool> _asleep = null!;
    private readonly HashSet<EntityId> _lost = [];

    /// <summary>What a body has left of its health, where it isn't all.</summary>
    public Dictionary<EntityId, int> Health { get; } = [];
    public Action<EntityId>? Made { get; set; }
    /// <summary>No ground for a horse beside its owner.</summary>
    public bool NoGround { get; set; }
    /// <summary>So many searches for ground end without an answer: all mods together have so many looks at the ground in a step.</summary>
    public int NoAnswers { get; set; }
    /// <summary>Kiln loses every body as soon as it is there.</summary>
    public bool LosesAll { get; set; }
    /// <summary>A body that should go doesn't.</summary>
    public bool KeepsBodies { get; set; }
    public int LookedForGround { get; private set; }
    public int Bodies { get; private set; }

    public void Lose(EntityId body) => _lost.Add(body);

    public static SleepyPets On(Func<EntityId, bool> asleep)
    {
        const BindingFlags inside = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        var roster = typeof(Pets).Assembly.GetType("Kiln.PetsRuntime")!.GetProperty("Roster", inside)!.GetValue(null)!;
        var world = roster.GetType().GetField("_world", inside)!;
        var sleepy = (SleepyPets)Create(world.FieldType, typeof(SleepyPets));
        (sleepy._real, sleepy._asleep) = (world.GetValue(roster)!, asleep);
        world.SetValue(roster, sleepy);
        return sleepy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "SafeGround")
        {
            LookedForGround++;
            if (NoGround || NoAnswers > 0 && NoAnswers-- > 0) return null;
        }
        if (method.Name == "Retire" && KeepsBodies) return false;
        var answer = method.Invoke(_real, args);
        if (method.Name == "CreateBody" && answer is not null)
        {
            Bodies++;
            Health[IdOf(answer)] = (int)Math.Round(100 * (double)Get(args![0]!, "HealthFraction"));
            Made?.Invoke(IdOf(answer));
            if (LosesAll) _lost.Add(IdOf(answer));
        }
        if (method.Name == "Classify" && answer is not null)
        {
            foreach (var what in (string[])["Exists", "Alive", "EnemyAi"]) Set(answer, what, true);
            Set(answer, "Faction", Faction.Fogger);
        }
        if (method.Name == "Order" && _asleep(IdOf(args![0]!))) _lost.Add(IdOf(args[0]!));
        if (method.Name == "Read" && answer is not null)
        {
            var body = IdOf(args![0]!);
            if (Health.TryGetValue(body, out var left)) Set(answer, "Health", left);
            if (_lost.Contains(body)) Set(answer, "ControlLost", "ControlFailed: TimedOut: BodyNotReady: the body is not ready for gameplay (no player near?) after 5 s");
        }
        return answer;
    }

    private static EntityId IdOf(object body) => ((EntityRef)Get(body, "Entity")).Id;
    private static object Get(object of, string name) => of.GetType().GetProperty(name)!.GetValue(of)!;
    private static void Set(object reading, string name, object value) => reading.GetType().GetProperty(name)!.SetValue(reading, value);
}

/// <summary>A horse whose owner is suddenly far away: it comes after them as it was, and it never "fell".</summary>
public sealed class FarHorseTests : IDisposable
{
    private static readonly CharacterKey Ada = HarnessPets.Character(1);
    private static readonly WorldPosition Start = new(0, 0, 0), Far = new(470, 0, 0);

    private readonly KilnHarness _kiln = new();
    private readonly FakeWorld _world = new();
    private readonly Moments _moments = new();
    private readonly ModHandle _mod;
    private readonly Herd _herd;
    private readonly SleepyPets _pets;
    private readonly EntityId _ada;
    private ulong _step = 1000;

    public FarHorseTests()
    {
        _herd = _world.Herd = new Herd(_world, _world, _world, _world, _world, _world, _world, null!);
        try
        {
            _mod = Stand.Start(_kiln);
            _pets = SleepyPets.On(_world.Asleep.Contains);
            // As WarHorseMod does it: in the step in which a body is made.
            _pets.Made = body =>
            {
                var owner = _world.Places[_ada];
                _world.Places[body] = owner with { X = owner.X + 3 };
                _herd.Arrival.Made(body, _world.RecordOf(Ada).Livery, _world.Places[body]);
            };
            _ada = _kiln.Pets.Join(Ada, Start).Entity.Id;
            _world.Characters[_ada] = Ada;
            _world.Places[_ada] = Start;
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

    private void Seconds(double seconds) => Tick((int)(seconds * 30));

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
    private HorseState State => _kiln.As(_mod, () => _herd.Keeper.StateOf(_ada));

    /// <summary>Bess, five metres from her owner, with 40 of 100 health left.</summary>
    private EntityId Bess()
    {
        Assert.Equal("horse/first", Ask(_herd.Keeper.Call).Key);
        _herd.Keeper.Rename(_ada, "Bess");
        var body = Body;
        _world.Places[body] = new(5, 0, 0);
        _pets.Health[body] = 40;
        Seconds(11);
        Assert.Equal(40, TheHorse.Health);
        _world.Shares.Clear();
        // The horn has rested.
        _world.UtcNow += TimeSpan.FromMinutes(1);
        return body;
    }

    /// <summary>The owner is somewhere else, and nobody is near the horse any more.</summary>
    private void Leave(EntityId horse, WorldPosition to)
    {
        _world.Places[_ada] = to;
        _world.Asleep.Add(horse);
    }

    private void AssertNothingHappenedTo(EntityId horse)
    {
        Assert.Equal(horse, Body);
        Assert.Equal(PetLife.Ready, TheHorse.Life);
        AssertItNeverFell();
    }

    private void AssertItNeverFell()
    {
        Assert.DoesNotContain("horse/fell", _world.KeysTold(_ada));
        Assert.DoesNotContain("Downed", _moments.Names);
        Assert.NotEqual(HorseWhereabouts.Downed, State.Where);
        Assert.Equal(TimeSpan.Zero, State.RestsFor);
    }

    /// <summary>It is with its owner, in another body, and nothing else about it is new.</summary>
    private void AssertItCame(EntityId from)
    {
        AssertItNeverFell();
        Assert.NotEqual(from, Body);
        Assert.Equal((PetLife.Ready, PetOrder.Follow), (TheHorse.Life, TheHorse.RequestedOrder));
        Assert.Equal((HorseWhereabouts.Out, HorseOrder.Follow, "Bess", Liveries.Default), (State.Where, State.Order, State.Name, State.Livery));
        Assert.InRange(ShareNow, 0.39, 0.42);
        Assert.Equal(TimeSpan.Zero, State.CallReadyIn);
        // At a gallop, from where its owner can see it.
        Assert.Equal(Body, _world.Moves[^1].Horse);
        Assert.InRange(_world.Places[_ada].DistanceTo(_world.Moves[^1].At), HorseArrival.Nearest - 1, HorseArrival.Distance + 1);
    }

    /// <summary>What the mod gave the new body, or else what Kiln.Pets gave it by itself.</summary>
    private double ShareNow => _world.Shares is [.., var last] && last.Horse == Body ? last.Share : TheHorse.Health / 100.0;

    // ------------------------------------------------------------------------------------------------------- it is left

    [Theory]
    [InlineData(40)]
    [InlineData(60)]
    [InlineData(470)]
    public void WhoGlidesAwayAndLandsGetsTheirHorseAtAGallop(double metres)
    {
        var there = new WorldPosition(5 + metres, 0, 0);
        var bess = Bess();
        var pet = TheHorse.Id;
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
        Leave(bess, there with { Y = 90 });
        Seconds(20);
        AssertNothingHappenedTo(bess);

        (_world.Air, _world.Places[_ada]) = (OwnerAir.No, there);
        Seconds(5);
        AssertItCame(bess);
        Assert.Equal(pet, TheHorse.Id);
        Assert.Single(_moments.Names, "Called");
        Seconds(60);
        Assert.Equal(2, _pets.Bodies);
    }

    /// <summary>Kiln.Pets puts a horse that follows beside its owner by itself, where it can.</summary>
    [Fact]
    public void AHorseThatIsBesideItsOwnerAfterAllIsLeftAlone()
    {
        var bess = Bess();
        Leave(bess, Far);
        var announced = 0;
        HorseEvents.Arriving += (_, _, _) => announced++;
        for (var i = 0; i < 200 && announced == 0; i++) Tick();
        Assert.Equal(1, announced);
        _world.Places[bess] = Far with { X = Far.X + 3 };
        Seconds(5);
        AssertNothingHappenedTo(bess);
        Assert.Equal(PetOrder.Follow, TheHorse.RequestedOrder);
    }

    /// <summary>They blow the horn while it is announced already.</summary>
    [Fact]
    public void WhoCallsRightAfterLandingHearsThatItIsOnItsWay()
    {
        var bess = Bess();
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        Leave(bess, Far);
        var announced = 0;
        HorseEvents.Arriving += (_, _, _) => announced++;
        _world.Air = OwnerAir.No;
        for (var i = 0; i < 200 && announced == 0; i++) Tick();
        Assert.Equal("horse/coming", Ask(_herd.Keeper.Call).Key);
        Seconds(5);
        AssertItCame(bess);
        Assert.Equal((1, 2), (announced, _pets.Bodies));
    }

    /// <summary>Kiln can't take its body out of the world. It isn't announced again and again.</summary>
    [Fact]
    public void AHorseThatCantLeaveIsLetAlone()
    {
        var bess = Bess();
        _pets.KeepsBodies = true;
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        Leave(bess, Far);
        var announced = 0;
        HorseEvents.Arriving += (_, _, _) => announced++;
        _world.Air = OwnerAir.No;
        for (var i = 0; i < 30; i++)
        {
            _world.UtcNow += TimeSpan.FromSeconds(1);
            Seconds(1);
        }
        Assert.InRange(announced, 1, 6);
        AssertNothingHappenedTo(bess);
        _pets.KeepsBodies = false;
        _world.UtcNow += TimeSpan.FromSeconds(10);
        Seconds(5);
        Assert.NotEqual(bess, Body);
        AssertItNeverFell();
    }

    [Theory]
    [InlineData("in the air")]
    [InlineData("in the water")]
    [InlineData("in a house")]
    public void ItNeverComesWhereItCantStand(string where)
    {
        var bess = Bess();
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        Leave(bess, Far);
        _world.Air = where == "in the air" ? OwnerAir.Falls : OwnerAir.No;
        _world.OnFeet = where != "in the water";
        _world.Roof = where == "in a house";
        Seconds(30);
        // It stands well where it is.
        AssertNothingHappenedTo(bess);
        if (where != "in the air") Assert.Equal("horse/no-room", Ask(_herd.Keeper.Call).Key);
        AssertNothingHappenedTo(bess);
        _world.UtcNow += TimeSpan.FromMinutes(1);

        (_world.Air, _world.OnFeet, _world.Roof) = (OwnerAir.No, true, false);
        Seconds(5);
        AssertItCame(bess);
    }

    /// <summary>A flame altar in a house, a bed: the horse follows, and its owner is on the other side of the world, under a roof.</summary>
    [Fact]
    public void WhoTravelsIntoAHouseFindsTheirHorseOutside()
    {
        var bess = Bess();
        var pet = TheHorse.Id;
        _world.Roof = true;
        Leave(bess, Far);
        Seconds(30);
        AssertItNeverFell();
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal(HorseWhereabouts.Home, State.Where);

        _world.Roof = false;
        Seconds(5);
        AssertItCame(bess);
        Assert.Equal(pet, TheHorse.Id);
    }

    [Fact]
    public void WhoWakesUpFarAwayGetsTheirHorse()
    {
        var bess = Bess();
        // They lie dead beside it, and then stand at their flame altar.
        _world.OnFeet = false;
        Seconds(5);
        AssertNothingHappenedTo(bess);
        Leave(bess, Far);
        _world.OnFeet = true;
        Seconds(5);
        AssertItCame(bess);
    }

    [Fact]
    public void AFightThatItsOwnerLeavesFarBehindIsOver()
    {
        var bess = Bess();
        var foe = new EntityId(3000);
        _world.Places[foe] = new(6, 0, 0);
        _world.Enemies.Add(foe);
        _kiln.As(_mod, () => _herd.Guard.Seen(_ada, foe, 10, false));
        Tick(3);
        // Kiln knows no such creature offline, so the order itself is the test's.
        var ordered = _kiln.As(_mod, () => Pets.Command(_world.RefOf(_ada), TheHorse.Id, PetOrder.Attack, new EntityRef(foe, 1), PetRequest.New()));
        Tick(3);
        Assert.True(ordered.Result.Ok, ordered.Result.Reason);
        Assert.Equal(PetOrder.Attack, TheHorse.RequestedOrder);
        Leave(bess, Far);
        Seconds(5);
        AssertItCame(bess);
    }

    /// <summary>Somebody else is near the horse, so the game works it. It comes all the same, and at a gallop.</summary>
    [Fact]
    public void AHorseWithOthersAroundItComesToo()
    {
        var bess = Bess();
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        (_world.Air, _world.Places[_ada]) = (OwnerAir.No, Far);
        Seconds(5);
        AssertItCame(bess);
    }

    [Fact]
    public void WhereTheGameDoesNotSayWhoSleepsTheDistanceDoes()
    {
        var bess = Bess();
        _world.SaysWhoSleeps = false;
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        Leave(bess, new(90, 0, 0));
        _world.Air = OwnerAir.No;
        Seconds(5);
        AssertItCame(bess);
    }

    // -------------------------------------------------------------------------------------------------- what stays the same

    [Fact]
    public void AfterAShortGlideTheSameHorseWalksUp()
    {
        var bess = Bess();
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        (_world.Air, _world.Places[_ada]) = (OwnerAir.No, new(45, 0, 0));
        Seconds(5);
        AssertNothingHappenedTo(bess);
        Assert.Equal(PetOrder.Follow, TheHorse.RequestedOrder);
    }

    /// <summary>Its owner is back beside it, and the ground around them isn't there yet for the game.</summary>
    [Fact]
    public void AHorseThatIsJustWakingUpIsToldAMomentLater()
    {
        var bess = Bess();
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        _world.Asleep.Add(bess);
        _world.Air = OwnerAir.No;
        Seconds(5);
        AssertNothingHappenedTo(bess);
        Assert.Equal(PetOrder.Stay, TheHorse.RequestedOrder);
        _world.Asleep.Clear();
        Seconds(2);
        AssertNothingHappenedTo(bess);
        Assert.Equal(PetOrder.Follow, TheHorse.RequestedOrder);
    }

    // --------------------------------------------------------------------------------------------------------- told to stay

    [Fact]
    public void ToldToStayItStaysHoweverFarItsOwnerGoes()
    {
        var bess = Bess();
        Assert.Equal("horse/stays", Ask(_herd.Keeper.Stay).Key);
        Leave(bess, Far);
        Seconds(30);
        foreach (var (air, roof) in ((OwnerAir, bool)[])[(OwnerAir.Flies, false), (OwnerAir.No, true), (OwnerAir.No, false)])
        {
            (_world.Air, _world.Roof) = (air, roof);
            Seconds(10);
        }
        AssertNothingHappenedTo(bess);
        Assert.Equal((HorseWhereabouts.Out, HorseOrder.Stay), (State.Where, State.Order));
        // Said once more it stays all the same.
        Assert.Equal("horse/stays", Ask(_herd.Keeper.Stay).Key);
        Seconds(10);
        AssertNothingHappenedTo(bess);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACallOrAWordBringsAHorseThatStaysFarAway(bool call)
    {
        var bess = Bess();
        Ask(_herd.Keeper.Stay);
        Leave(bess, Far);
        Seconds(10);
        Assert.Equal(call ? "horse/coming" : "horse/follows", Ask(call ? _herd.Keeper.Call : _herd.Keeper.Follow).Key);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        AssertItCame(bess);
    }

    [Fact]
    public void WaitHereSaidOverAHorseThatWaitsFarAwayHolds()
    {
        var bess = Bess();
        _world.Air = OwnerAir.Flies;
        Seconds(3);
        Leave(bess, Far);
        Assert.Equal("horse/stays", Ask(_herd.Keeper.Stay).Key);
        _world.Air = OwnerAir.No;
        Seconds(20);
        AssertNothingHappenedTo(bess);
        Assert.Equal(HorseOrder.Stay, State.Order);
    }

    [Fact]
    public void WaitThereCantBeSaidToAHorseThatFollowsOutOfReach()
    {
        var bess = Bess();
        Leave(bess, Far);
        Assert.Equal("horse/too-far", Ask(_herd.Keeper.Stay).Key);
        AssertItNeverFell();
        Seconds(5);
        AssertItCame(bess);
    }

    // ------------------------------------------------------------------------------------------------- lost all the same

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHorseThatKilnLosesDidNotFallAndComesBack(bool stays)
    {
        var bess = Bess();
        if (stays) Ask(_herd.Keeper.Stay);
        Leave(bess, Far);
        if (!stays) _world.Air = OwnerAir.Flies;
        _pets.Lose(bess);
        Tick(10);
        AssertItNeverFell();
        // Nothing lies there for anybody to help up.
        Assert.Empty(_world.Prompts);
        _world.Air = OwnerAir.No;
        Seconds(5);
        AssertItCame(bess);
        Assert.Single(_kiln.Pets.Of(Ada), p => p.Life != PetLife.Released);
    }

    [Theory]
    [InlineData("call")]
    [InlineData("coat")]
    [InlineData("help up")]
    [InlineData("home")]
    public void WhoAsksForALostHorseGetsAHealthyAnswer(string what)
    {
        var bess = Bess();
        Leave(bess, Far);
        _world.Roof = true;
        _pets.Lose(bess);
        Tick(10);
        Assert.Equal((HorseWhereabouts.Home, 40), (State.Where, State.Health));
        if (what == "call") _world.Roof = false;
        Assert.Equal(what switch { "call" => "horse/coming", "coat" => "livery/changed", "help up" => "horse/on-its-feet", _ => "horse/goes-home" }, Ask(what switch
        {
            "call" => _herd.Keeper.Call,
            "coat" => p => _herd.Keeper.SetLivery(p, "black"),
            "help up" => _herd.Keeper.Revive,
            _ => _herd.Keeper.SendHome,
        }).Key);
        Assert.Equal(PetLife.Ready, TheHorse.Life);
        _world.Roof = false;
        Seconds(10);
        // Sent home it stays at home. In every other case it was on its way.
        Assert.Equal(what == "home" ? 0 : 1, _kiln.Pets.Bodies.Count);
        AssertItNeverFell();
        Assert.Equal(what == "coat" ? "black" : Liveries.Default, State.Livery);
    }

    [Fact]
    public void WhoLeavesTheGameWhileTheirHorseIsAwayFindsItWhenTheyComeBack()
    {
        var bess = Bess();
        _world.Roof = true;
        Leave(bess, Far);
        Seconds(5);
        Assert.Empty(_kiln.Pets.Bodies);
        _kiln.Pets.Leave(Ada);
        _world.Characters.Remove(_ada);
        Seconds(5);
        _kiln.Pets.Join(Ada, Start);
        _world.Characters[_ada] = Ada;
        _world.Roof = false;
        Seconds(5);
        AssertItCame(bess);
    }

    [Fact]
    public void AHorseThatIsHitForGoodFarAwayFell()
    {
        var bess = Bess();
        Ask(_herd.Keeper.Stay);
        Leave(bess, Far);
        _kiln.Pets.Down(TheHorse.Id);
        Seconds(5);
        Assert.Equal(["horse/fell"], _world.KeysTold(_ada));
        Assert.Equal(HorseWhereabouts.Downed, State.Where);
        Assert.Contains("Downed", _moments.Names);
        Assert.Equal("horse/rests", Ask(_herd.Keeper.Call).Key);
    }

    /// <summary>It gets off like from a horse that goes home: nobody fell under them.</summary>
    [Fact]
    public void AFriendInTheSaddleOfALostHorseGetsDown()
    {
        var bess = Bess();
        _world.Rules.FriendsMayRide = true;
        var friend = new EntityId(77);
        _world.Characters[friend] = HarnessPets.Character(9);
        _world.Places[friend] = new(6, 0, 0);
        _world.SetHealth(bess, 40);
        _world.SeatBody = bess;
        _world.Press(friend, bess);
        _world.SeatAll();
        Tick(3);
        Assert.Equal(friend, _herd.Saddle.RiderOf(bess));
        // Ridden by a friend it is where it is, however far that is.
        _world.Places[_ada] = Far;
        Seconds(5);
        AssertNothingHappenedTo(bess);

        _pets.Lose(bess);
        Seconds(5);
        Assert.Equal(0, _herd.Saddle.RideCount);
        Assert.Equal(["ride/ended-for-you"], _world.KeysTold(friend));
        AssertItCame(bess);
    }

    // -------------------------------------------------------------------------------------------------------- as it was

    [Fact]
    public void ItsBreathComesAlong()
    {
        var bess = Bess();
        var rules = WindRules.Of(_world.Rules);
        _herd.Winds.Of(bess)!.Step(rules.Lasts * 0.9, WindEffort.Strains, rules);
        Leave(bess, Far);
        Seconds(3);
        AssertItCame(bess);
        Assert.InRange(_herd.Winds.Of(Body)!.Share, 0.1, 0.1 + 6 / rules.Returns);
        // From home it still comes with all of it.
        _herd.Winds.Of(Body)!.Step(rules.Lasts * 0.5, WindEffort.Strains, rules);
        Ask(_herd.Keeper.SendHome);
        Ask(_herd.Keeper.Call);
        Assert.Equal(1, _herd.Winds.Of(Body)!.Share, 0.01);
        Assert.Equal(1, _herd.Winds.Count);
    }

    /// <summary>The game puts a body to sleep that nobody is near, also one that is not a hundred metres away.</summary>
    [Fact]
    public void ANewCoatIsNotPutOnAHorseOutOfReach()
    {
        var bess = Bess();
        Ask(_herd.Keeper.Stay);
        Leave(bess, new(60, 0, 0));
        Assert.Equal("horse/too-far", Ask(p => _herd.Keeper.SetLivery(p, "black")).Key);
        Seconds(5);
        AssertNothingHappenedTo(bess);
        Assert.Equal((Liveries.Default, HorseOrder.Stay), (State.Livery, State.Order));
    }

    // ------------------------------------------------------------------------------------------------- not over and over

    /// <summary>Kiln says "no ground" also when it could not look: then the horn must not say that there is no room for a horse.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(HorseKeeper.GroundTries - 1)]
    public void AHorseThatIsCalledComesThoughKilnCouldNotLookAtTheGroundAtFirst(int times)
    {
        Bess();
        Assert.True(Ask(_herd.Keeper.SendHome).Ok);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        var steps = _world.StepsWaited;
        _pets.NoAnswers = times;
        Assert.Equal("horse/coming", Ask(_herd.Keeper.Call).Key);
        Assert.Equal((0, HorseWhereabouts.Out), (_pets.NoAnswers, State.Where));
        // Each time in another step: in the same one the answer would be the same.
        Assert.True(_world.StepsWaited - steps >= times);
    }

    [Fact]
    public void WhereThereIsNoGroundTheHornSaysSoAfterAFewTries()
    {
        Bess();
        Assert.True(Ask(_herd.Keeper.SendHome).Ok);
        _world.UtcNow += TimeSpan.FromMinutes(1);
        _pets.NoGround = true;
        var before = _pets.LookedForGround;
        Assert.Equal("horse/no-room", Ask(_herd.Keeper.Call).Key);
        Assert.Equal(HorseKeeper.GroundTries, _pets.LookedForGround - before);
        Assert.Equal((0, HorseWhereabouts.Home), (_herd.Arrival.Waiting, State.Where));
    }

    [Fact]
    public void WithoutAPlaceForItItIsTriedAgainMoreAndMoreSeldom()
    {
        var bess = Bess();
        _pets.NoGround = true;
        Leave(bess, Far);
        var before = _pets.LookedForGround;
        Seconds(120);
        Assert.InRange(_pets.LookedForGround - before, 3 * HorseKeeper.GroundTries, 8 * HorseKeeper.GroundTries);
        AssertItNeverFell();
        Assert.Equal(HorseWhereabouts.Home, State.Where);
        // Its owner reads once that it isn't where it stood.
        Assert.Equal(["horse/no-room"], _world.KeysTold(_ada));
        _pets.NoGround = false;
        Seconds(62);
        AssertItCame(bess);
    }

    [Fact]
    public void AHorseThatKilnLosesAgainAndAgainDoesNotFlicker()
    {
        var bess = Bess();
        _pets.LosesAll = true;
        _pets.Lose(bess);
        var before = _pets.Bodies;
        Seconds(180);
        Assert.InRange(_pets.Bodies - before, 3, 8);
        AssertItNeverFell();
        _pets.LosesAll = false;
        Seconds(62);
        Assert.Equal(HorseWhereabouts.Out, State.Where);
    }

    [Fact]
    public void WhoTakesOffWhileItIsAnnouncedIsNotFollowedIntoTheAir()
    {
        var bess = Bess();
        var announced = 0;
        HorseEvents.Arriving += (_, _, _) => announced++;
        Leave(bess, Far);
        for (var i = 0; i < 200 && announced == 0; i++) Tick();
        Assert.Equal(1, announced);
        _world.Air = OwnerAir.Flies;
        Seconds(20);
        Assert.Empty(_kiln.Pets.Bodies);
        AssertItNeverFell();
        _world.Air = OwnerAir.No;
        Seconds(10);
        AssertItCame(bess);
    }
}
