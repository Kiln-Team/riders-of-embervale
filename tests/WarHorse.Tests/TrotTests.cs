// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What <see cref="HorseTrot"/> gave an animal: at most one at a time, and gone for good once it is taken back.</summary>
internal sealed class FakeTrot : ITrot
{
    public double? Top { get; private set; }
    public bool Disposed { get; private set; }
    public int Set { get; private set; }
    public bool Refuses { get; init; }
    public Action? Ends { get; init; }

    public bool Goes(double speed)
    {
        Assert.False(Disposed);
        if (Refuses) return false;
        (Top, Set) = (speed, Set + 1);
        return true;
    }

    public void Dispose()
    {
        Assert.False(Disposed);
        Ends?.Invoke();
        (Top, Disposed) = (null, true);
    }
}

/// <summary>A straight road: an owner, and an animal behind them under the rule of Kiln.Pets. It stops at <c>follows</c>, runs past <c>runs</c> until it is half way in.</summary>
internal sealed class Road : IFollowHost
{
    internal static readonly EntityId Horse = new(2000), Owner = new(10);
    internal HorseBody Body { get; }
    internal HorseTrot Trot { get; }
    internal List<FakeTrot> Trots { get; } = [];
    internal FakeTrot? Held => Trots.LastOrDefault(t => !t.Disposed);
    /// <summary>What everybody saw, one after the other.</summary>
    internal List<string> Seen { get; } = ["stands"];
    internal double At, OwnerAt = 3, Speed, Most;
    internal bool Refuses, Changed, Busy, Swimming, Here = true;
    internal EntityId Rider = EntityId.None;
    internal PetOrder Order = PetOrder.Follow;
    private bool _runs, _stands = true;

    internal Road(Mount mount)
    {
        Body = new(Horse, HarnessPets.Character(1), default, mount.Coats[0].Key);
        Trot = new(this, _ => Busy);
        Trot.Add(Body);
    }

    private Mount Mount => Body.Mount;
    internal double Away => OwnerAt - At;
    internal double Target => (Mount.Kinds.Follows + 3 * Mount.Kinds.Runs) / 4;

    /// <summary>So many seconds with the owner at this pace. The order of the parts in a step is the game's: Kiln.Pets, the mod, then the bodies.</summary>
    internal Road Goes(double seconds, double pace, int hertz = 60, Func<int, double>? shakes = null)
    {
        var dt = 1.0 / hertz;
        for (var i = 0; i < seconds * hertz; i++)
        {
            var away = Math.Abs(Away);
            if (Order != PetOrder.Follow || away <= Mount.Kinds.Follows || _stands && away <= Mount.Kinds.Follows + 0.4) (_runs, _stands) = (false, true);
            else (_runs, _stands) = (away > (_runs ? (Mount.Kinds.Follows + Mount.Kinds.Runs) / 2 : Mount.Kinds.Runs), false);
            Trot.Tick(dt);
            var own = _stands ? 0 : _runs ? Mount.Reins.Canter : Mount.Reins.Walk;
            Speed = Math.Min(own, Held?.Top ?? double.PositiveInfinity);
            var looks = _stands ? "stands" : Held is not null ? "trots" : _runs ? "runs" : "walks";
            if (looks != Seen[^1]) Seen.Add(looks);
            At += Speed * dt;
            OwnerAt += pace * (shakes?.Invoke(i) ?? 1) * dt;
            Most = Math.Max(Most, Away);
        }
        return this;
    }

    public HorseRules Rules { get; } = new(new HorseSettings());
    public EntityId PlayerOf(CharacterKey character) => Here ? Owner : EntityId.None;
    public EntityId RiderOf(EntityId horse) => Rider;
    public EntityTransform? TransformOf(EntityId entity) => new(new(0, 0, entity == Horse ? At : OwnerAt), Quaternion.Identity, Vector3.One);
    public PetOrder? OrderOf(HorseBody horse) => Order;
    public bool CanSenseGround => false;
    public GroundHeightReading? GroundUnder(WorldPosition from, double down) => null;
    public (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse) => null;
    public bool? InAir(EntityId horse) => false;
    public bool Swims(EntityId horse) => Swimming;
    public IGuardSteer? Steer(HorseBody horse) => null;
    ITrot? IFollowHost.Trot(HorseBody horse)
    {
        Assert.Null(Held);
        if (Changed) return null;
        Trots.Add(new() { Refuses = Refuses });
        return Trots[^1];
    }
}

/// <summary>A following mount trots behind an owner who jogs (<see cref="HorseTrot"/>), and nothing of it stays on the animal.</summary>
public sealed class TrotTests
{
    private const double Jog = 5;
    private static bool Can(Mount mount) => mount.Gaits.Has(HorseGait.Trot) && mount.Gaits.Has(HorseGait.Canter);
    public static TheoryData<string> Trotters => [.. Mounts.All.Where(Can).Select(m => m.Coats[0].Key)];
    public static TheoryData<string> Others => [.. Mounts.All.Where(m => !Can(m)).Select(m => m.Coats[0].Key)];

    private static Road Trotting(Mount? mount = null)
    {
        var road = new Road(mount ?? Mounts.Default).Goes(6, Jog);
        Assert.NotNull(road.Held);
        return road;
    }

    [Theory, MemberData(nameof(Trotters))]
    public void ItTrotsBehindAnOwnerWhoJogsAndStaysAsFarBehind(string coat)
    {
        var road = new Road(Mounts.Of(coat)).Goes(5, Jog);
        Assert.Equal(["stands", "walks", "trots"], road.Seen);
        for (var i = 0; i < 60; i++) Assert.InRange(road.Goes(0.5, Jog).Away, road.Target - 1, road.Target + 1);
        Assert.InRange(road.Speed, Jog - HorseTrot.Gives, Jog + HorseTrot.Gives);
        road.Goes(5, 0);
        Assert.Equal(["stands", "walks", "trots", "walks", "stands"], road.Seen);
        Assert.InRange(Assert.Single(road.Trots).Set, 1, 35);
        Assert.Null(road.Held);
    }

    [Theory]
    [InlineData(4.2, 60)]
    [InlineData(4.7, 30)]
    [InlineData(5.0, 30)]
    [InlineData(5.0, 60)]
    public void AnUnsteadyJogDoesntMakeItRestless(double pace, int hertz)
    {
        foreach (var mount in Mounts.All.Where(Can))
        {
            // One step long, one step short, as a player's own steps arrive at the server, and a slow swell over it.
            var road = new Road(mount).Goes(40, pace, hertz, i => (i % 2 == 0 ? 1.6 : 0.4) * (1 + 0.06 * Math.Sin(i / (double)hertz)));
            Assert.Equal(["stands", "walks", "trots"], road.Seen);
            Assert.InRange(road.Away, road.Target - 1.2, road.Target + 1.2);
        }
    }

    [Theory, MemberData(nameof(Others))]
    public void OneWithoutATrotAndACanterOfItsOwnStaysAsItIs(string coat)
    {
        var road = new Road(Mounts.Of(coat)).Goes(20, Jog).Goes(10, 3).Goes(5, 0);
        Assert.Empty(road.Trots);
    }

    [Theory]
    [InlineData(2.0)]
    [InlineData(8.0)]
    public void BehindAnOwnerWhoWalksOrSprintsItNeverTrots(double pace) => Assert.Empty(new Road(Mounts.Default).Goes(20, pace).Trots);

    [Fact]
    public void AnOwnerWhoSprintsOffLetsItRunAtOnceAndLaterItTrotsAgain()
    {
        var road = Trotting().Goes(0.5, 8);
        Assert.Null(road.Held);
        Assert.Equal(Mounts.Default.Reins.Canter, road.Speed);
        road.Goes(3, 8).Goes(12, Jog);
        Assert.Equal(["stands", "walks", "trots", "runs", "trots"], road.Seen);
        Assert.InRange(road.Away, road.Target - 1, road.Target + 1);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(2.0)]
    public void AnOwnerWhoStopsOrWalksOnHasItWalkingWithoutARunInBetween(double pace)
    {
        var road = Trotting().Goes(4, pace);
        Assert.Null(road.Held);
        Assert.Equal(["stands", "walks", "trots", "walks"], road.Seen.Take(4));
        Assert.DoesNotContain("runs", road.Seen);
    }

    [Theory]
    [InlineData("rider")]
    [InlineData("stay")]
    [InlineData("attack")]
    [InlineData("swims")]
    [InlineData("busy")]
    [InlineData("left")]
    [InlineData("far")]
    [InlineData("beside")]
    public void WhateverElseItDoesItHasItsOwnSpeedsInTheSameStep(string what)
    {
        var road = Trotting();
        if (what == "rider") road.Rider = new(77);
        if (what == "stay") road.Order = PetOrder.Stay;
        if (what == "attack") road.Order = PetOrder.Attack;
        if (what == "swims") road.Swimming = true;
        if (what == "busy") road.Busy = true;
        if (what == "left") road.Here = false;
        if (what == "far") road.OwnerAt += 300;
        if (what == "beside") road.OwnerAt = road.At + 2;
        road.Trot.Tick(1 / 60.0);
        Assert.True(Assert.Single(road.Trots).Disposed);
        if (what is "far" or "beside") return;
        road.Goes(10, Jog);
        Assert.Single(road.Trots);
    }

    [Theory]
    [InlineData("yield")]
    [InlineData("gone")]
    [InlineData("reset")]
    public void WhoTakesItHasItWithItsOwnSpeedsBeforeTheCallReturns(string what)
    {
        var road = Trotting();
        if (what == "yield") road.Trot.Yield(Road.Horse);
        if (what == "gone") road.Trot.Remove(road.Body);
        if (what == "reset") road.Trot.Reset();
        Assert.True(Assert.Single(road.Trots).Disposed);
        road.Trot.Tick(1 / 60.0);
        Assert.Null(road.Held);
        road.Goes(10, Jog);
        Assert.Equal(what == "yield" ? 2 : 1, road.Trots.Count);
    }

    [Fact]
    public void SpeedsThatArentItsOwnAreLeftAlone()
    {
        var road = new Road(Mounts.Default) { Changed = true }.Goes(20, Jog);
        Assert.Empty(road.Trots);
        Assert.Contains("runs", road.Seen);
    }

    [Fact]
    public void WhereNoSpeedCanBeSetNothingStaysOnIt()
    {
        var road = new Road(Mounts.Default) { Refuses = true }.Goes(20, Jog);
        Assert.All(road.Trots, t => Assert.True(t.Disposed));
        Assert.InRange(road.Trots.Count, 1, 40);
    }

    [Fact]
    public void OneThatFellFarBehindRunsUpFirst()
    {
        var road = Trotting();
        road.At -= 6;
        road.Goes(0.1, Jog);
        Assert.Null(road.Held);
        Assert.Equal(Mounts.Default.Reins.Canter, road.Speed);
        Assert.NotNull(road.Goes(6, Jog).Held);
        Assert.Equal(["stands", "walks", "trots", "runs", "trots"], road.Seen);
    }
}

/// <summary>The trot among the other parts of a herd, on Kiln.Pets' real records: each of them finds the animal with its own speeds.</summary>
public sealed class TrotHerdTests : IDisposable
{
    private static readonly CharacterKey Ada = HarnessPets.Character(1);
    private readonly KilnHarness _kiln = new();
    private readonly FakeWorld _world = new();
    private readonly Moments _moments = new();
    private readonly ModHandle _mod;
    private readonly Herd _herd;
    private readonly EntityId _ada;
    private readonly List<FakeTrot> _trots = [];
    private readonly List<string> _late = [];
    private ulong _step = 1000;

    public TrotHerdTests()
    {
        _herd = _world.Herd = new Herd(_world, _world, _world, _world, _world, _world, _world, null!, follow: new Host(this));
        _mod = Stand.Start(_kiln);
        _ada = _kiln.Pets.Join(Ada, new WorldPosition(0, 0, 0)).Entity.Id;
        _world.Characters[_ada] = Ada;
        _world.Places[_ada] = new(0, 0, 0);
        _world.FloorUnder = (_, _) => new(true, null, true, 0);
        _kiln.As(_mod, () =>
        {
            Stand.Define(_world.Rules);
            _herd.Keeper.Listen();
        });
        Ask(_herd.Keeper.Call);
        _world.SetHealth(Body, 100);
        _world.SeatBody = Body;
    }

    public void Dispose()
    {
        _moments.Dispose();
        _kiln.Dispose();
    }

    private sealed class Host(TrotHerdTests test) : IFollowHost
    {
        private FakeWorld World => test._world;
        public HorseRules Rules => World.Rules;
        public EntityId PlayerOf(CharacterKey character) => World.PlayerOf(character);
        public EntityId RiderOf(EntityId horse) => test._herd.Saddle.RiderOf(horse);
        public EntityTransform? TransformOf(EntityId entity) => World.TransformOf(entity);
        public PetOrder? OrderOf(HorseBody horse) => World.OrderOf(horse);
        public bool CanSenseGround => true;
        public GroundHeightReading? GroundUnder(WorldPosition from, double down) => World.GroundUnder(from, down);
        public (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse) => null;
        public bool? InAir(EntityId horse) => false;
        public bool Swims(EntityId horse) => World.Swims(horse);
        public IGuardSteer? Steer(HorseBody horse) => World.Steer(horse);
        // Whoever has the reins by the time it ends has read its speeds already, and took ours for its own.
        public ITrot? Trot(HorseBody horse)
        {
            test._trots.Add(new() { Ends = () => { if (World.Driven.Count > 0 || World.Slowed.Count > 0) test._late.Add("the reins were taken before"); } });
            return test._trots[^1];
        }
    }

    private EntityId Body => Assert.Single(_kiln.Pets.Bodies).Id;
    private FakeTrot? Held => _trots.LastOrDefault(t => !t.Disposed);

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
        return task.GetAwaiter().GetResult();
    }

    /// <summary>The owner jogs along, the animal as far behind as a trot begins.</summary>
    private void Jogs(double seconds, double away = 9.2)
    {
        for (var i = 0; i < seconds * 30; i++)
        {
            var at = _world.Places[_ada];
            _world.Places[_ada] = at with { Z = at.Z + 5 / 30.0 };
            _world.Places[Body] = new(0, 0, at.Z + 5 / 30.0 - away);
            Tick();
        }
    }

    private FakeTrot Trots()
    {
        _world.Places[Body] = _world.Places[_ada] with { X = 2 };
        for (var i = 0; i < 400 && (i < 40 || _herd.Arrival.Comes(Body)); i++) Tick();
        Jogs(2);
        return Held ?? throw new InvalidOperationException("it doesn't trot");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItTrotsWithAutoPathingAndWithout(bool pathing)
    {
        _world.Settings.Riding.AutoPathing = pathing;
        Trots();
        Assert.Single(_trots);
    }

    [Theory]
    [InlineData("mount")]
    [InlineData("stay")]
    [InlineData("call")]
    [InlineData("home")]
    [InlineData("unload")]
    public void WhateverIsAskedOfItFindsItWithItsOwnSpeeds(string what)
    {
        var trot = Trots();
        _world.UtcNow += TimeSpan.FromSeconds(10);
        _kiln.As(_mod, () =>
        {
            if (what == "mount") _herd.Saddle.Mount(_ada, Body);
            if (what == "stay") _ = _herd.Keeper.Stay(_ada);
            if (what == "call") _ = _herd.Keeper.Call(_ada);
            if (what == "home") _ = _herd.Keeper.SendHome(_ada);
            if (what == "unload") _herd.Reset();
        });
        if (what is not ("mount" or "unload")) for (var i = 0; i < 5 && !trot.Disposed; i++) Tick();
        Assert.True(trot.Disposed);
        Assert.Empty(_late);
        if (what == "unload") return;
        Tick(3);
        Assert.Null(Held);
    }

    [Fact]
    public void ItRidesOffWithItsOwnSpeedsAndTrotsAgainAfterwards()
    {
        Trots();
        _kiln.As(_mod, () => _herd.Saddle.Mount(_ada, Body));
        _world.SeatAll();
        Tick(30);
        Assert.Equal(_ada, _herd.Saddle.RiderOf(Body));
        Assert.Null(Held);
        Assert.Single(_trots);
        Assert.Empty(_late);
        Assert.True(_kiln.As(_mod, () => _herd.Saddle.Dismount(_ada)).Ok);
        Tick(5);
        Assert.Null(Held);
        Jogs(2);
        Assert.Equal(2, _trots.Count);
        Assert.NotNull(Held);
    }

    [Fact]
    public void ThatItFloatsIsKnownBeforeItIsSlowedDown()
    {
        var trot = Trots();
        _world.Driven.Clear();
        _world.Afloat.Add(Body);
        Tick();
        Assert.True(trot.Disposed);
        Assert.Contains(Body, _world.Slowed);
        Assert.Empty(_late);
    }

    [Fact]
    public void AFallenOneIsLeftInPeace()
    {
        var trot = Trots();
        _world.SetHealth(Body, 0);
        Tick();
        Assert.True(trot.Disposed);
        Jogs(3);
        Assert.Single(_trots);
    }

    /// <summary>A dead owner lies where they fell, then has no body, then wakes at a flame far away.</summary>
    [Theory]
    [InlineData("lies")]
    [InlineData("gone")]
    [InlineData("wakes")]
    public void AnOwnerWhoDiesLeavesItWithItsOwnSpeeds(string what)
    {
        var trot = Trots();
        _world.SetHealth(_ada, 0);
        var fell = _world.Places[_ada];
        if (what == "gone") _world.Characters.Remove(_ada);
        if (what == "wakes") _world.Places[_ada] = fell with { X = 300 };
        if (what == "lies")
            for (var away = 9.0; away > 5 && !trot.Disposed; away -= 0.1)
            {
                _world.Places[Body] = fell with { Z = fell.Z - away };
                Tick();
            }
        else Tick();
        Assert.True(trot.Disposed);
        Tick(60);
        Assert.Null(Held);
        Assert.Single(_trots);
        Assert.Empty(_late);
    }

    /// <summary>The helping hand over a ledge drives by the same three speeds.</summary>
    [Fact]
    public void AHelpingHandFindsItWithItsOwnSpeeds()
    {
        var trot = Trots();
        _world.Driven.Clear();
        var edge = _world.Places[Body].Z + 3;
        _world.FloorUnder = (from, down) =>
        {
            var floor = from.Z >= edge ? 1.0 : 0;
            return from.Y < floor ? new(true, null, true, floor) { Inside = true } : new(true, null, from.Y - down <= floor, floor);
        };
        for (var i = 0; i < 60 && _world.Driven.Count == 0; i++) Jogs(1 / 30.0);
        Assert.NotEmpty(_world.Driven);
        Assert.True(trot.Disposed);
        Assert.Empty(_late);
        Assert.Null(Held);
    }
}
