// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Which effect plays at which moment, and that each one ends. The moments are raised through <see cref="HorseEvents"/>.</summary>
[Collection(nameof(HorseEvents))]
public sealed class VfxDirectorTests : IDisposable
{
    private sealed class Stage : IEffectStage
    {
        internal sealed record Play(string Look, double At, double Until, WorldPosition Where, double Yaw, float Count, EntityId On, VfxHandle Handle);

        internal readonly Dictionary<EntityId, EntityTransform> Bodies = [];
        internal readonly Dictionary<EntityId, WorldPosition> Lying = [];
        internal readonly Dictionary<EntityId, EntityId> Out = [];
        internal readonly HashSet<EntityId> Armoured = [];
        internal readonly List<Play> Plays = [];
        internal readonly Dictionary<VfxHandle, double> Stopped = [];
        internal double Now;
        internal bool Silent;

        internal void Put(EntityId who, double x, double z, double yaw = 0) => Bodies[who] = new(new WorldPosition(x, 10, z),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180)), Vector3.One);

        public EntityTransform? TransformOf(EntityId entity) => Bodies.TryGetValue(entity, out var at) ? at : null;
        public WorldPosition? LiesAt(EntityId owner) => Lying.TryGetValue(owner, out var at) ? at : null;
        public EntityId HorseOf(EntityId owner) => Out.TryGetValue(owner, out var horse) ? horse : EntityId.None;
        public bool IsArmoured(EntityId entity) => Armoured.Contains(entity);
        public VfxHandle PlayAt(string look, WorldPosition at, double yawDegrees, float count, TimeSpan lifetime) =>
            Add(look, at, yawDegrees, count, EntityId.None, lifetime);
        public VfxHandle PlayOn(string look, EntityId entity, float count, TimeSpan lifetime) =>
            Add(look, Bodies[entity].Position, 0, count, entity, lifetime);
        public void Stop(VfxHandle handle) => Assert.True(Stopped.TryAdd(handle, Now), "stopped twice");

        private VfxHandle Add(string look, WorldPosition at, double yaw, float count, EntityId on, TimeSpan lifetime)
        {
            Assert.InRange(lifetime.TotalSeconds, 0.1, 30);  // never endless
            if (Silent) return VfxHandle.None;
            var handle = new VfxHandle((uint)Plays.Count + 1);
            Plays.Add(new(look, Now, Now + lifetime.TotalSeconds, at, yaw, count, on, handle));
            return handle;
        }

        internal Play[] Running() => Plays.Where(p => p.Until > Now && !Stopped.ContainsKey(p.Handle)).ToArray();
        internal string[] Looks() => Plays.Select(p => p.Look).ToArray();
    }

    private static readonly EntityId Owner = new(1), Friend = new(2), Horse = new(500), NewBody = new(501), Enemy = new(900);
    private readonly Stage _stage = new();
    private readonly HorseEffectDirector _director;
    private EffectsAmount _amount = EffectsAmount.Full;

    public VfxDirectorTests()
    {
        HorseEvents.Reset();
        _director = new HorseEffectDirector(_stage, () => _amount);
        _director.Listen();
        _stage.Put(Horse, 100, 200, yaw: 90);
        _stage.Put(NewBody, 100, 200, yaw: 90);
        _stage.Put(Enemy, 102, 200);
    }

    public void Dispose()
    {
        _director.Stop();
        HorseEvents.Reset();
    }

    private static HorseMoment At(EntityId horse, EntityId? owner = null) => new(horse, owner ?? Owner, EntityId.None);

    private void Run(double seconds)
    {
        for (var left = seconds; left > 1e-9; left -= 0.04)
        {
            _stage.Now += 0.04;
            _director.Advance(0.04);
        }
    }

    private void Fall()
    {
        HorseEvents.RaiseDowned(At(Horse), null!);
        _stage.Bodies.Remove(Horse);
        _stage.Lying[Owner] = new WorldPosition(101, 10, 200);
    }

    [Fact]
    public void AHorseNobodyAnnouncedSpringsOutOfEmbersAndTrailsThem()
    {
        HorseEvents.RaiseArrived(At(Horse), null!);
        Assert.Empty(_stage.Plays);
        Run(0.04);
        Assert.Equal(["arrive-burst"], _stage.Looks());
        Assert.Equal(90, _stage.Plays[0].Yaw, 3);
        Run(0.4);
        Assert.Equal(["arrive-burst", "arrive-trail"], _stage.Looks());
        Assert.Equal(Horse, _stage.Plays[1].On);
        Run(10);
        Assert.Equal(2, _stage.Plays.Count);
        Assert.Equal(0, _director.Alive);
    }

    /// <summary>A wild horse that is somebody's now has a new body, and one that is set free has too: it is the same horse to everybody who looks.</summary>
    [Fact]
    public void AHorseThatChangesItsBodyOnTheSpotShowsNothing()
    {
        HorseEvents.RaiseArrived(At(Horse) with { OnTheSpot = true }, null!);
        Run(3);
        HorseEvents.RaiseLeaving(At(Horse) with { OnTheSpot = true }, null!);
        Run(3);
        Assert.Empty(_stage.Plays);
        HorseEvents.RaiseLeaving(At(NewBody), null!);
        Assert.Equal(["leave-scatter"], _stage.Looks());
    }

    [Fact]
    public void AnAnnouncedHorseRisesFromTheEmbersThatGathered()
    {
        HorseEvents.RaiseArriving(Owner, new WorldPosition(100, 10, 200), 90, null!);
        Assert.Equal(["arrive-gather"], _stage.Looks());
        Run(HorseEvents.ArrivalLead);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(1);
        Assert.Equal(["arrive-gather", "arrive-trail"], _stage.Looks());

        // The announcement was for that horse, not for the next.
        HorseEvents.RaiseArrived(At(NewBody), null!);
        Run(1);
        Assert.Equal("arrive-burst", _stage.Plays[2].Look);
    }

    /// <summary>Kiln.Pets makes the body beside its owner; it is moved to the announced place some server steps later.</summary>
    [Fact]
    public void TheTrailStartsWhenTheHorseIsAtItsPlace()
    {
        HorseEvents.RaiseArriving(Owner, new WorldPosition(122, 10, 200), 270, null!);
        Run(HorseEvents.ArrivalLead);
        _stage.Put(Horse, 102, 200);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(0.2);
        _stage.Put(Horse, 122, 200);
        Run(1);
        Assert.Equal(["arrive-gather", "arrive-trail"], _stage.Looks());
        Assert.Equal(122, _stage.Plays[1].Where.X);
    }

    /// <summary>A horse that is out but far off is fetched: it is announced, but no body is made.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHorseThatIsFetchedTrailsEmbersToo(bool comes)
    {
        _stage.Out[Owner] = Horse;
        _stage.Put(Horse, 180, 200);
        HorseEvents.RaiseArriving(Owner, new WorldPosition(122, 10, 200), 270, null!);
        Run(HorseEvents.ArrivalLead + 0.1);
        if (comes) _stage.Put(Horse, 122, 200);
        Run(6);
        Assert.Equal(comes ? ["arrive-gather", "arrive-trail"] : ["arrive-gather"], _stage.Looks());
        if (comes) Assert.Equal(Horse, _stage.Plays[1].On);
        Assert.Equal(0, _director.Alive);
    }

    [Fact]
    public void AnAnnouncedHorseThatNeverCameIsForgotten()
    {
        HorseEvents.RaiseArriving(Owner, new WorldPosition(100, 10, 200), 90, null!);
        Run(HorseEffectDirector.AnnouncedFor + 0.1);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(0.1);
        Assert.Equal("arrive-burst", _stage.Plays[^1].Look);
    }

    [Fact]
    public void AHorseThatIsHelpedUpHasItsOwnLookAndNoArrival()
    {
        Fall();
        Run(5);
        _stage.Lying.Clear();
        HorseEvents.RaiseArrived(At(NewBody), null!);
        HorseEvents.RaiseRevived(At(NewBody), null!);
        Run(3);
        Assert.Equal(["downed-embers", "revive-rise"], _stage.Looks());
        Assert.Contains(_stage.Plays[0].Handle, _stage.Stopped.Keys);
    }

    [Fact]
    public void TheEmbersOverAFallenHorseComeAfterTheFallAndLastUntilItIsGone()
    {
        Fall();
        Run(HorseEffectDirector.EmbersAfterFall - 0.1);
        Assert.Empty(_stage.Plays);
        Run(0.2);
        Assert.Equal("downed-embers", Assert.Single(_stage.Plays).Look);
        Assert.Equal(101, _stage.Plays[0].Where.X);
        Assert.Equal(90, _stage.Plays[0].Yaw, 3);

        for (var i = 0; i < 60; i++)
        {
            Run(1);
            Assert.InRange(_stage.Running().Length, 1, 2);  // two while one takes over from the other, never none
        }
        _stage.Lying.Clear();  // it rests at home now, or its owner left: nobody says so
        Run(HorseEffectDirector.LookAgain + 0.05);
        Assert.Empty(_stage.Running());
        var played = _stage.Plays.Count;
        Run(30);
        Assert.Equal(played, _stage.Plays.Count);
    }

    [Fact]
    public void EmbersOfOneFallenHorseStayWhenAnotherIsHelpedUp()
    {
        Fall();
        _stage.Put(NewBody, 0, 0);
        HorseEvents.RaiseDowned(At(NewBody, Friend), null!);
        _stage.Lying[Friend] = default;
        Run(3);
        Assert.Equal(2, _stage.Running().Length);
        HorseEvents.RaiseRevived(At(NewBody, Friend), null!);
        Run(4);
        Assert.Equal("downed-embers", Assert.Single(_stage.Running()).Look);
        Assert.Equal(101, _stage.Running()[0].Where.X);
    }

    [Fact]
    public void WhatHangsOnAHorseEndsWhenItLeaves()
    {
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(0.3);
        Assert.Equal(2, _stage.Running().Length);
        HorseEvents.RaiseLeaving(At(Horse), null!);
        Assert.Equal("leave-scatter", Assert.Single(_stage.Running()).Look);
        Assert.Equal(EntityId.None, _stage.Running()[0].On);
        Run(2);
        Assert.Equal(0, _director.Alive);
    }

    [Fact]
    public void ABodyThatNeverShowsUpPlaysNothing()
    {
        _stage.Bodies.Remove(Horse);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(3);
        _stage.Put(Horse, 0, 0);
        Run(3);
        Assert.Empty(_stage.Plays);
    }

    [Fact]
    public void ACrashOutOfTheAirThrowsUpTheGround()
    {
        // A clip that brings its own needs none of ours.
        HorseEvents.RaiseCrashed(At(Horse), 30, true, null!);
        Run(1);
        Assert.Empty(_stage.Looks());
        HorseEvents.RaiseCrashed(At(Horse), 30, false, null!);
        Run(1);
        Assert.Equal(["rear-slam", "trample-hit"], _stage.Looks());
    }

    [Fact]
    public void ATrampledBodyThrowsDirtWhereItStandsAndMoreWhenTheHorseIsFaster()
    {
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Enemy, 12, null!);
        Run(1);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Enemy, 7.5f, null!);
        Assert.Equal(["trample-hit", "trample-hit"], _stage.Looks());
        Assert.Equal(102, _stage.Plays[0].Where.X, 3);
        Assert.Equal(10, _stage.Plays[0].Where.Y, 3);
        Assert.Equal(1f, _stage.Plays[0].Count);
        Assert.Equal(0.625f, _stage.Plays[1].Count);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AStandingBlowHitsTheNearSideOfTheBodyAndSteelOnlySparksOnArmour(bool kick, bool armoured)
    {
        var blow = kick ? HorseBlow.Kick : HorseBlow.Rear;
        if (armoured) _stage.Armoured.Add(Enemy);
        HorseEvents.RaiseBlowLanded(At(Horse), blow, Enemy, 0, null!);
        Assert.Equal(armoured ? ["blow-hit", "steel-sparks"] : ["blow-hit"], _stage.Looks());
        Assert.All(_stage.Plays, p =>
        {
            Assert.Equal(101.65, p.Where.X, 3);
            Assert.Equal(11.1, p.Where.Y, 3);
        });
    }

    [Fact]
    public void ABlowThatKilledShowsWhereItWent()
    {
        _stage.Bodies.Remove(Enemy);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Enemy, 12, null!);
        Assert.Equal(101.6, _stage.Plays[0].Where.X, 3);  // it looks along +x
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Kick, new EntityId(901), 0, null!);
        Assert.True(_stage.Plays[1].Where.X < 98.5);
        _stage.Bodies.Remove(Horse);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Kick, new EntityId(902), 0, null!);
        Assert.Equal(2, _stage.Plays.Count);
    }

    [Fact]
    public void ACrowdUnderTenHorsesDoesNotPileUpEffects()
    {
        for (var step = 0; step < 100; step++)
        {
            for (var foe = 0u; foe < 30; foe++) HorseEvents.RaiseBlowLanded(At(new(500 + foe % 10)), HorseBlow.Trample, new(900 + foe), 12, null!);
            Run(0.04);
            Assert.InRange(_stage.Running().Length, 0, HorseEffectDirector.MostBlows);
        }
        Assert.True(_stage.Plays.Count > HorseEffectDirector.MostBlows);
    }

    [Fact]
    public void OneBodyShowsOneBlowAtATime()
    {
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Enemy, 12, null!);
        HorseEvents.RaiseBlowLanded(At(NewBody), HorseBlow.Trample, Enemy, 12, null!);
        Assert.Single(_stage.Plays);
    }

    [Fact]
    public void ReducedIsHalfAndOffIsNothing()
    {
        _amount = EffectsAmount.Reduced;
        HorseEvents.RaiseArrived(At(Horse), null!);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Rear, Enemy, 0, null!);
        Run(0.3);
        Assert.Equal(3, _stage.Plays.Count);
        Assert.All(_stage.Plays, p => Assert.Equal(0.5f, p.Count));

        _amount = EffectsAmount.Off;
        Run(0.04);
        Assert.Empty(_stage.Running());  // what still ran ends at once
        Run(1);
        HorseEvents.RaiseArrived(At(NewBody), null!);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Rear, Enemy, 0, null!);
        HorseEvents.RaiseLeaving(At(NewBody), null!);
        HorseEvents.RaiseArriving(Owner, default, 0, null!);
        Fall();
        Run(5);
        Assert.Equal(3, _stage.Plays.Count);

        _amount = EffectsAmount.Full;  // the horse still lies there
        Run(1);
        Assert.Equal("downed-embers", Assert.Single(_stage.Running()).Look);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NothingStaysBehindWhenTheWorldEndsOrTheModUnloads(bool unload)
    {
        Fall();
        Run(HorseEffectDirector.EmbersAfterFall + HorseEffectDirector.EmbersAgain + 0.6);  // both embers at once
        HorseEvents.RaiseArrived(At(NewBody, Friend), null!);
        HorseEvents.RaiseBlowLanded(At(NewBody, Friend), HorseBlow.Kick, Enemy, 0, null!);
        Run(0.3);
        Assert.Equal(5, _stage.Running().Length);
        if (unload) _director.Stop();
        else _director.Forget();
        Assert.Empty(_stage.Running());
        Assert.Equal(0, _director.Alive);
        var played = _stage.Plays.Count;
        Run(20);
        Assert.Equal(played, _stage.Plays.Count);
        if (!unload) return;
        HorseEvents.RaiseArrived(At(NewBody, Friend), null!);
        Run(1);
        Assert.Equal(played, _stage.Plays.Count);
    }

    [Fact]
    public void ALongEveningLeavesNothingBehind()
    {
        var random = new Random(4);
        for (var i = 0; i < 400; i++)
        {
            var horse = new EntityId(500 + (uint)random.Next(6));
            var owner = new EntityId(1 + (uint)random.Next(4));
            _stage.Put(horse, random.Next(50), random.Next(50));
            switch (random.Next(7))
            {
                case 0: HorseEvents.RaiseArrived(At(horse, owner), null!); break;
                case 1: HorseEvents.RaiseLeaving(At(horse, owner), null!); break;
                case 2: HorseEvents.RaiseDowned(At(horse, owner), null!); _stage.Lying[owner] = default; break;
                case 3: _stage.Lying.Remove(owner); HorseEvents.RaiseRevived(At(horse, owner), null!); break;
                case 4: _stage.Bodies.Remove(horse); break;
                case 5: HorseEvents.RaiseBlowLanded(At(horse, owner), HorseBlow.Rear, Enemy, 0, null!); break;
                default: HorseEvents.RaiseArriving(owner, default, 0, null!); break;
            }
            Run(random.NextDouble() * 2);
            Assert.Equal(_stage.Running().Length, _director.Alive);
        }
        _stage.Lying.Clear();
        Run(4);
        Assert.Empty(_stage.Running());
    }

    [Fact]
    public void WithNobodyToSeeThemEffectsAreNotKept()
    {
        _stage.Silent = true;
        HorseEvents.RaiseArrived(At(Horse), null!);
        Fall();
        Run(5);
        Assert.Equal(0, _director.Alive);
    }

    [Theory]
    [InlineData("Enemy_Vukah_Melee_Elite_Armored", true)]
    [InlineData("Enemy_Scavenger_Melee_EliteArmored01", true)]
    [InlineData("Enemy_Fogger_Ranger_Armored", true)]
    [InlineData("Enemy_Scavenger_Melee_Unarmored", false)]
    [InlineData("Enemy_Wolf", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TheGameNamesItsArmouredCreatures(string? template, bool armoured) =>
        Assert.Equal(armoured, HorseEffectDirector.NamesArmour(template));
}
