// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Traps that players have set up: until a dragon comes, somebody takes them down, or the server starts again.</summary>
public sealed class StandingTrapsTests
{
    private const double Step = 0.1;
    private static readonly WorldPosition Meadow = new(2000, 100, -500);
    private static readonly TrapHunter Ada = new(new(1), "ada", HuntTrap.At(Meadow, new(20, 0, 0))), Bo = new(new(2), "bo", HuntTrap.At(Meadow, new(-30, 0, 0)));

    private static HuntTrap TrapAt(WorldPosition bait)
    {
        var (first, other) = TrapRecord.Posts(bait, Vector3.UnitZ, 0, 0);
        return new(bait, Vector3.UnitZ, 0, [first, other], TrapRecord.Between(first, other));
    }

    private sealed class Body : ITrapBody
    {
        internal required Server All;
        internal required Action<EntityId> Cut, Takes;
        internal bool Fell, Prompt, Gone;
        public bool? Builds() => All.Stands;
        public void Falls() => Fell = true;
        public bool Offers(bool on)
        {
            Prompt = on;
            return true;
        }

        public void Remove() => Gone = true;
    }

    private sealed class Server : ITrapsHost
    {
        internal TrapsRecord? World { get; set; } = new();
        internal List<TrapHunter> Here { get; set; } = [Ada];
        internal bool? Stands { get; set; } = true;
        internal bool GiveWorks { get; set; } = true;
        internal bool AtBase { get; set; }
        internal StableReply? None { get; set; }
        internal List<Body> Bodies { get; } = [];
        internal List<(EntityId Who, string Key)> Told { get; } = [];
        internal List<EntityId> Given { get; } = [];
        internal (EntityId By, Action<TrapEnd> Ended)? Hunt { get; set; }
        internal int KnotHits { get; private set; }

        public TrapsRecord? Book => World;
        public IReadOnlyList<TrapHunter> Hunters() => Here;
        public bool NearBase(WorldPosition place) => AtBase;
        public ITrapBody Raise(HuntTrap trap, EntityId near, Action<EntityId> cut, Action<EntityId> takes, bool fallen)
        {
            Bodies.Add(new() { All = this, Cut = cut, Takes = takes, Fell = fallen });
            return Bodies[^1];
        }

        public bool Busy => Hunt is not null;
        public StableReply? Hunts(HuntTrap trap, ITrapBody body, EntityId by, Action<TrapEnd> ended)
        {
            if (None is { } no) return no;
            Hunt = (by, ended);
            return null;
        }

        internal void Ends(TrapEnd how)
        {
            var hunt = Hunt!.Value;
            Hunt = null;
            hunt.Ended(how);
        }

        public void KnotHit(EntityId by) => KnotHits++;
        public void Gives(EntityId player, Action<bool> given)
        {
            if (GiveWorks) Given.Add(player);
            given(GiveWorks);
        }

        public void Answer(EntityId player, StableReply line) => Told.Add((player, line.Key));
        public double Draw() => 0;
    }

    private readonly Server _server = new();
    private StandingTraps _traps;

    public StandingTrapsTests() => _traps = new(_server);

    private void Runs(double seconds)
    {
        for (var t = 0.0; t < seconds; t += Step) _traps.Tick(Step);
    }

    private Body Lays()
    {
        Assert.Null(_traps.Refuses("ada", Meadow));
        _traps.Lay("ada", TrapAt(Meadow));
        Runs(1);
        return Assert.Single(_server.Bodies);
    }

    [Fact]
    public void ADragonSmellsItAfterAWhileAndThenItIsUsedUp()
    {
        var body = Lays();
        Assert.True(body.Prompt);
        Runs(TrapNumbers.SmellsLeast - 5);
        Assert.Null(_server.Hunt);
        Runs(6);
        Assert.Equal(Ada.Entity, _server.Hunt!.Value.By);
        // Nobody packs up a trap a dragon is on its way to, and its knot is the hunt's.
        Assert.False(body.Prompt);
        body.Takes(Ada.Entity);
        body.Cut(Ada.Entity);
        Assert.Equal((1, false, 0), (_server.KnotHits, body.Gone, _server.Given.Count));
        _server.Ends(TrapEnd.Used);
        Runs(300);
        // What is left of it is the hunt's to clear away.
        Assert.Equal((0, 0, false, 1), (_traps.Count, _server.World!.Traps.Count, body.Gone, _server.Bodies.Count));
        Assert.Null(_traps.Refuses("ada", Meadow));
    }

    [Fact]
    public void ItWaitsWhileNobodyIsNearAndStandsAfterARestart()
    {
        var body = Lays();
        _server.Here = [Ada with { At = HuntTrap.At(Meadow, new(100, 0, 0)) }];
        Runs(600);
        Assert.Null(_server.Hunt);
        Assert.False(body.Gone);
        _server.Here = [Ada with { At = HuntTrap.At(Meadow, new(400, 0, 0)) }];
        Runs(TrapNumbers.GoneAfter + 1);
        Assert.True(body.Gone);
        Assert.Equal(1, _traps.Count);

        // Saved with the world and read again.
        _traps.Reset();
        _server.World = JsonSerializer.Deserialize<TrapsRecord>(JsonSerializer.Serialize(_server.World));
        _server.Bodies.Clear();
        _traps = new(_server);
        Runs(10);
        Assert.Empty(_server.Bodies);
        _server.Here = [Ada];
        Runs(1);
        Assert.True(Assert.Single(_server.Bodies).Prompt);
        Runs(TrapNumbers.SmellsLeast);
        Assert.NotNull(_server.Hunt);
        // The server stops in the middle of the hunt: the trap is there again as new.
        _server.Ends(TrapEnd.Stopped);
        Runs(1);
        Assert.False(_server.Bodies[^1].Fell);
        _traps.Reset();
        Assert.Single(_server.World!.Traps);
        Assert.All(_server.Bodies, b => Assert.True(b.Gone));
    }

    /// <summary>A server that breaks down in the middle of a hunt says nothing any more: what it saved last has to be enough.</summary>
    [Fact]
    public void AfterABreakdownInTheMiddleOfAHuntNoDragonComesAtOnce()
    {
        Lays();
        Runs(TrapNumbers.SmellsLeast + 1);
        Assert.NotNull(_server.Hunt);
        _server.World = JsonSerializer.Deserialize<TrapsRecord>(JsonSerializer.Serialize(_server.World));
        _server.Hunt = null;
        _server.Bodies.Clear();
        _traps = new(_server);
        Runs(TrapNumbers.SmellsLeast - 5);
        var raised = Assert.Single(_server.Bodies);
        Assert.True(raised.Prompt);
        Assert.False(raised.Fell);
        Assert.Null(_server.Hunt);
        Runs(6);
        Assert.NotNull(_server.Hunt);
    }

    [Fact]
    public void ItsOwnerTakesItDownAndHasItBack()
    {
        var body = Lays();
        _server.Here = [Ada, Bo];
        body.Takes(Bo.Entity);
        Assert.Equal([(Bo.Entity, "trap/not-yours")], _server.Told);
        body.Takes(Ada.Entity);
        Assert.Equal([Ada.Entity], _server.Given);
        Assert.Equal((true, 0, 0), (body.Gone, _traps.Count, _server.World!.Traps.Count));
        // Twice in one moment gives one.
        body.Takes(Ada.Entity);
        Assert.Single(_server.Given);
    }

    [Fact]
    public void ATrapWhoseOwnerIsGoneIsAnybodysAndAFullBagLosesNothing()
    {
        var body = Lays();
        (_server.Here, _server.GiveWorks) = ([Bo], false);
        body.Takes(Bo.Entity);
        Assert.Equal((0, 1), (_traps.Count, _server.World!.Owed["bo"]));
        Runs(20);
        Assert.Equal(1, _server.World.Owed["bo"]);
        _server.GiveWorks = true;
        Runs(6);
        Assert.Equal([Bo.Entity], _server.Given);
        Assert.Empty(_server.World.Owed);
    }

    [Fact]
    public void EachPlayerHasOneAndTheyKeepApart()
    {
        Lays();
        Assert.Equal(TrapNo.YoursStands, _traps.Refuses("ada", HuntTrap.At(Meadow, new(500, 0, 0)))!.No);
        var near = _traps.Refuses("bo", HuntTrap.At(Meadow, new(30, 0, 40)))!;
        Assert.Equal((TrapNo.NearTrap, 50), (near.No, Math.Round(near.Much)));
        var there = HuntTrap.At(Meadow, new(70, 0, 0));
        Assert.Null(_traps.Refuses("bo", there));
        _traps.Lay("bo", TrapAt(there));
        // Both are ready at the same time: the dragon comes to the older one, and to the other after that.
        _server.Here = [Ada, Bo with { At = HuntTrap.At(Meadow, new(60, 0, 0)) }];
        Runs(TrapNumbers.SmellsLeast + 5);
        Assert.Equal(Ada.Entity, _server.Hunt!.Value.By);
        _server.Ends(TrapEnd.Used);
        Runs(1);
        Assert.Equal(Bo.Entity, _server.Hunt!.Value.By);
        Assert.Empty(_server.Told);
    }

    [Fact]
    public void ANetThatFallsForNothingCostsNothing()
    {
        var body = Lays();
        body.Cut(Bo.Entity);
        body.Cut(Bo.Entity);
        Assert.True(body.Fell);
        Assert.Equal([(Bo.Entity, "trap/fell")], _server.Told);
        Runs(600);
        Assert.Null(_server.Hunt);
        Assert.True(body.Prompt);
        body.Takes(Ada.Entity);
        Assert.Single(_server.Given);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFallenNetStaysDownWhenTheClearingEmptiesAndAfterAReload(bool duringCall)
    {
        var body = Lays();
        if (duringCall)
        {
            Runs(TrapNumbers.SmellsLeast + 1);
            Assert.NotNull(_server.Hunt);
            _server.Ends(TrapEnd.FellEarly);
            Runs(1);
        }
        else
        {
            body.Cut(Bo.Entity);
            Assert.True(body.Fell);
            Assert.Equal([(Bo.Entity, "trap/fell")], _server.Told);
        }
        Assert.True(body.Prompt);

        // Everyone leaves until its pieces are lowered, then returns.
        _server.Here = [Ada with { At = HuntTrap.At(Meadow, new(400, 0, 0)) }];
        Runs(TrapNumbers.GoneAfter + 1);
        Assert.True(body.Gone);
        Assert.Equal(1, _traps.Count);

        _server.Here = [Ada];
        Runs(TrapNumbers.SmellsLeast + 60);
        var raised = _server.Bodies[^1];
        Assert.NotSame(body, raised);
        Assert.True(raised.Fell);
        Assert.Null(_server.Hunt);
        Assert.True(raised.Prompt);
        var told = _server.Told.Count;
        raised.Cut(Bo.Entity);
        Assert.Equal(told, _server.Told.Count);

        // Saved with the world and reloaded: still fallen, still recoverable.
        _traps.Reset();
        _server.World = JsonSerializer.Deserialize<TrapsRecord>(JsonSerializer.Serialize(_server.World));
        _server.Bodies.Clear();
        _traps = new(_server);
        Runs(TrapNumbers.SmellsLeast + 60);
        var reloaded = Assert.Single(_server.Bodies);
        Assert.True(reloaded.Fell);
        Assert.Null(_server.Hunt);
        Assert.True(reloaded.Prompt);
        reloaded.Takes(Ada.Entity);
        Assert.Equal((true, 0, 0), (reloaded.Gone, _traps.Count, _server.World!.Traps.Count));
        Assert.Equal([Ada.Entity], _server.Given);
    }

    [Theory]
    [InlineData(false, "trap/none-comes")]
    [InlineData(true, "trap/base-now")]
    public void WhereNoneCanComeItIsSaidOnce(bool atBase, string says)
    {
        Lays();
        _server.AtBase = atBase;
        if (!atBase) _server.None = StableReply.No("admin/dragon-there");
        Runs(TrapNumbers.SmellsLeast + 5 * TrapNumbers.SmellsAgain);
        Assert.Equal([(Ada.Entity, says)], _server.Told);
        (_server.AtBase, _server.None) = (false, null);
        Runs(TrapNumbers.SmellsAgain + 1);
        Assert.NotNull(_server.Hunt);
        // Called, and she didn't come: it goes on standing.
        _server.Ends(TrapEnd.NoneCame);
        Assert.Equal(1, _traps.Count);
        Runs(1);
        Assert.True(_server.Bodies[^1].Prompt);
    }

    [Fact]
    public void OneThatCantBePutUpGoesBackIntoTheBag()
    {
        _server.Stands = null;
        _traps.Lay("ada", TrapAt(Meadow));
        Runs(TrapNumbers.RaisesAgain * TrapNumbers.RaisesMost + 10);
        Assert.Equal((TrapNumbers.RaisesMost, 0), (_server.Bodies.Count, _traps.Count));
        Assert.Equal([Ada.Entity], _server.Given);
        Assert.Equal([(Ada.Entity, "trap/cant-stand")], _server.Told);
    }

    [Fact]
    public void ABrokenRecordIsLeftOut()
    {
        _server.World = JsonSerializer.Deserialize<TrapsRecord>("""{"Traps":[null,{"Owner":""},{"Owner":"bo","X":1,"Y":2,"Z":3}],"Owed":null}""");
        Runs(1);
        Assert.Equal(1, _traps.Count);
        _server.World = null;
        Assert.Equal(TrapNo.NotReady, new StandingTraps(_server).Refuses("ada", Meadow)!.No);
    }
}
