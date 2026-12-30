// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// A wild horse that is tamed keeps the body it has: the herds let go of it, and Kiln.Pets takes it.
public sealed partial class TamedSeamTests
{
    /// <summary>The herd is there, on a Kiln that takes bodies.</summary>
    /// <param name="taken">Its first horse is the one that Kiln will take, and has the number that the kit gives the first body of a pet.</param>
    private HerdHorse OneToTake(bool taken = true)
    {
        World.TakesBodies = true;
        if (taken) _wild.Numbers.Enqueue(FakeWorld.FirstOfTheKit);
        Comes(_ada);
        Assert.Equal(taken, TheHerd[0].Body == FakeWorld.FirstOfTheKit);
        return TheHerd[0];
    }

    /// <summary>It is won, and Kiln has been asked for it.</summary>
    private void WinsAndKilnIsAsked(HerdHorse horse)
    {
        GetsOn(_ada, horse);
        Assert.True(Until(() => World.BodiesTaken.Count > 0, 60,
            () => World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = _herds.SeenBy(_ada)?.Sign ?? default }));
    }

    private Guid? LookOf(EntityId body) => World.LooksOn.GetValueOrDefault(body);
    private Guid Saddled(string coat) => HorseModels.IdOf(World.Looks.NameOf(coat, null));

    [Fact]
    public void ATamedHorseStaysInItsBody()
    {
        var horse = OneToTake();
        var (wild, born) = (horse.Body, _wild.Born.Count);
        World.Taking = body =>
        {
            // In the step in which Kiln is asked nothing of the herds has a hold of it any more.
            Assert.Equal([body], _wild.HandedOver);
            Assert.DoesNotContain(body, _wild.Guarded);
            Assert.DoesNotContain(body, TheHerd.Select(h => h.Body));
            return Task.FromResult<string?>(null);
        };
        Wins(_ada, horse);

        Assert.Equal((PetIdOf(Ada), wild), Assert.Single(World.BodiesTaken));
        Assert.Equal(wild, BodyOf(Ada));
        Assert.Equal((horse.Deal.Coat, horse.Deal.Gifts, HorseWhereabouts.Out), (HorsesOf(_ada)[0].Livery, HorsesOf(_ada)[0].Gifts, HorsesOf(_ada)[0].Where));
        Assert.Equal("stable/tamed-first", _wild.Lines.Last());
        // Nothing goes and nothing comes, so nobody sees a fire and no place is looked for. But now it has a saddle.
        Assert.DoesNotContain(wild, World.Gone);
        Assert.Empty(World.Expected);
        Assert.Equal((1, true, 0), (_came.Count, _came[0], _left.Count));
        Assert.Equal(Saddled(horse.Deal.Coat), LookOf(wild));
        Assert.Equal(0.8, Assert.Single(World.Shares).Share, 3);

        // The herd goes on without it, and leaves it alone (FakeWild tells).
        Run(60);
        Assert.Equal(Plan.Size - 1, TheHerd.Count);
        Assert.Equal(born, _wild.Born.Count);
        Assert.Equal(TheHerd.Select(h => h.Body), _wild.Guarded);
        Put(_ada, new(9000, 9000));
        Run(10);
        _herds.Reset();
        Assert.Empty(_wild.Bodies);
        Assert.DoesNotContain(wild, World.Gone);
        Assert.Equal([wild], _wild.HandedOver);
    }

    private PetId PetIdOf(CharacterKey owner) => Assert.Single(_kiln.Pets.Of(owner), p => !p.Body.IsNone).Id;

    /// <summary>Then all is as it was before Kiln could do that.</summary>
    [Theory]
    [InlineData("it says no")]
    [InlineData("it throws")]
    [InlineData("nothing to hand over")]
    public void WhenKilnDoesNotTakeItItGetsANewBodyOnTheSpot(string how)
    {
        var horse = OneToTake(taken: false);
        var wild = horse.Body;
        World.Taking = how == "it throws" ? _ => throw new KilnUnavailableException("pets.summon") : _ => Task.FromResult<string?>("ControlRefused: somebody holds it");
        _wild.NothingToHandOver = how == "nothing to hand over";
        GetsOn(_ada, horse);
        var at = World.Places[wild];
        HoldsOn(_ada, horse);

        Assert.NotEqual(wild, BodyOf(Ada));
        Assert.Contains(wild, World.Gone);
        Assert.Empty(_wild.HandedOver);
        Assert.Equal((_ada, horse.Deal.Coat, at), Assert.Single(World.Expected));
        Assert.Equal([true], _came);
        Assert.Empty(_left);
        Assert.False(World.LooksOn.ContainsKey(BodyOf(Ada)));
        Assert.Equal((Plan.Size - 1, HorseWhereabouts.Out), (TheHerd.Count, HorsesOf(_ada)[0].Where));
        Run(60);
        Assert.Equal(Plan.Size - 1, _wild.Bodies.Count);
    }

    /// <summary>Kiln waits a moment until the game has given it the body. The herd is one horse short then, and that one is not lost.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AsLongAsItIsBeingTakenNoOtherComesForIt(bool takes)
    {
        var horse = OneToTake(takes);
        var (wild, born) = (horse.Body, _wild.Born.Count);
        var answer = new TaskCompletionSource<string?>();
        World.Taking = _ => answer.Task;
        WinsAndKilnIsAsked(horse);
        Run(5);
        // Its tamer walks off meanwhile. Where nobody sees it, a herd gets a horse back that it has lost.
        Put(_ada, Home.Along(0, WildNumbers.OutOfSight + 10));
        Run(30);
        Assert.Equal((true, true, born), (horse.Taken, TheHerd.Contains(horse), _wild.Born.Count));
        Assert.NotEqual(wild, _herds.SeenBy(_ada)?.Body);
        _kiln.As(_mod, () => answer.SetResult(takes ? null : "BodyNotReady"));
        Run(2);
        Assert.Equal((false, false, born), (horse.Taken, TheHerd.Contains(horse), _wild.Born.Count));
        Assert.Equal(!takes, World.Gone.Contains(wild));
        Assert.Equal(takes ? [wild] : [], _wild.HandedOver);
        Assert.Equal(HorseWhereabouts.Out, HorsesOf(_ada)[0].Where);
    }

    /// <summary>It was won before, and stands there with a prompt on it: that ends before Kiln gets it.</summary>
    [Fact]
    public void OneThatWaitedForAStallStaysInItsBodyToo()
    {
        World.Rules.HorsesPerPlayer = 2;
        Give(_ada, "bay");
        var horse = OneToTake();
        var wild = horse.Body;
        GetsOn(_ada, horse);
        Give(_ada, "grey");
        HoldsOn(_ada, horse);
        Assert.Equal("stable/full", _wild.Lines.Last());
        Assert.True(Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[1].Id)).Ok);
        Beside(_ada, horse);
        Accepts(_ada, horse, "prompt/take-along");
        Run(1);
        Assert.Equal((wild, "stable/tamed"), (BodyOf(Ada), _wild.Lines.Last()));
        Assert.Equal([wild], _wild.HandedOver);
    }

    /// <summary>Nobody is there any more to give it back to: then it leaves the world like the rest of its herd.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheWildHorsesGoWhileOneIsBeingTaken(bool takes)
    {
        var horse = OneToTake(takes);
        var wild = horse.Body;
        var answer = new TaskCompletionSource<string?>();
        World.Taking = _ => answer.Task;
        WinsAndKilnIsAsked(horse);
        _herds.Reset();
        Assert.Empty(_wild.Bodies);
        Assert.DoesNotContain(wild, World.Gone);
        _kiln.As(_mod, () => answer.SetResult(takes ? null : "OwnerOffline"));
        _kiln.Step(10);
        Assert.Equal(!takes, World.Gone.Contains(wild));
        Assert.Empty(_wild.Bodies);
    }

    /// <summary>Kiln sends no body of wildlife at a foe (CannotFight), and its owner is told so for as long as that is true.</summary>
    [Fact]
    public void ItFightsOnlyOnceItHasBeenHome()
    {
        var horse = OneToTake();
        Wins(_ada, horse);
        Assert.True(Assert.Single(HorsesOf(_ada)).FightsLater);
        World.Rules.HorseDefendsOwner = false;   // here no horse does
        Assert.False(HorsesOf(_ada)[0].FightsLater);
        World.Rules.HorseDefendsOwner = true;
        Assert.True(Ask(_ada, _keeper.SendHome).Ok);
        Assert.False(HorsesOf(_ada)[0].FightsLater);
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        Run(1);
        Assert.Equal((HorseWhereabouts.Out, false), (HorsesOf(_ada)[0].Where, HorsesOf(_ada)[0].FightsLater));
    }

    /// <summary>One that got a new body on the spot is an ordinary horse from the first moment.</summary>
    [Fact]
    public void AHorseWithANewBodyFightsAtOnce()
    {
        var horse = OneToTake(taken: false);
        World.TakesBodies = false;
        Wins(_ada, horse);
        Assert.Equal((HorseWhereabouts.Out, false), (Assert.Single(HorsesOf(_ada)).Where, HorsesOf(_ada)[0].FightsLater));
    }

    /// <summary>Kiln makes its next body of the horse with the saddle.</summary>
    [Fact]
    public void ItsNextBodyIsAnOrdinaryOne()
    {
        var horse = OneToTake();
        Wins(_ada, horse);
        var first = BodyOf(Ada);
        Assert.True(Ask(_ada, _keeper.SendHome).Ok);
        Assert.Equal([false], _left);
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        Run(1);
        Assert.NotEqual(first, BodyOf(Ada));
        Assert.False(World.LooksOn.ContainsKey(BodyOf(Ada)));
        Assert.Single(World.BodiesTaken);
    }

    /// <summary>What it wears later goes on the same body, and without anything on it is not the wild one again.</summary>
    [Fact]
    public void ItIsDressedAndUndressedAsAnyOther()
    {
        var horse = OneToTake();
        Wins(_ada, horse);
        var (body, id, coat) = (BodyOf(Ada), HorsesOf(_ada)[0].Id, horse.Deal.Coat);
        World.Armors.BagOf(_ada).Add("t6");
        Assert.True(Ask(_ada, p => _keeper.Dress(p, id, "t6")).Ok);
        Assert.Equal((body, HorseModels.IdOf(World.Looks.NameOf(coat, "t6"))), (BodyOf(Ada), LookOf(body)));
        Assert.True(Ask(_ada, p => _keeper.Dress(p, id, null)).Ok);
        Assert.Equal(Saddled(coat), LookOf(body));
        World.Riders[body] = _ada;
        Assert.True(_kiln.As(_mod, () => _keeper.TryLook(_ada, "t1")).Ok);
        Assert.True(_kiln.As(_mod, () => _keeper.TryLook(_ada, "")).Ok);
        Assert.Equal(Saddled(coat), LookOf(body));
        Assert.True(_kiln.As(_mod, () => _keeper.TryLook(_ada, coat)).Ok);
        Assert.Equal(Saddled(coat), LookOf(body));
    }

    [Fact]
    public void WinningAWildHorseFromAHerdDismissesAWaitingDragonQuietly()
    {
        World.Rules.HorsesPerPlayer = 1;
        Give(_ada, "bay");
        var nest = new FakeOwn();
        Assert.True(nest.All.Give(FakeOwn.Ann, "b").Ok);
        Assert.Equal("own-dragon/coming", nest.All.Call(FakeOwn.Ann).Key);
        nest.Run(90, () => nest.Ride.Phase == OwnPhase.Waits);
        Assert.Equal((OwnPhase.Waits, true, 1), (nest.Ride.Phase, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));

        var stop = WarHorseMod.WatchHorseSwitch(m => { if (m.Owner == _ada) nest.All.HorseCalled(FakeOwn.Ann); });
        HorseView ViewOf() => HorseView.Of(HorsesOf(_ada), _ada, World.Rules, []) with { Dragon = nest.All.CardOf(FakeOwn.Ann) };
        try
        {
            var horse = OneToTake();
            var wild = horse.Body;
            World.Rules.HorsesPerPlayer = 2;
            GetsOn(_ada, horse);
            // Full stable when the bucking ends: handover fails and the waiting dragon stays out and selected.
            World.Rules.HorsesPerPlayer = 1;
            HoldsOn(_ada, horse);
            Assert.Equal("stable/full", _wild.Lines.Last());
            Assert.Equal((OwnPhase.Waits, OwnEnd.None, true, 1),
                (nest.Ride.Phase, nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, nest.All.Out));
            Assert.Equal(nest.Stalls[FakeOwn.Ann].Chosen!.Id, WindowModel.Of(true, ViewOf(), 0).Picked);

            // Freeing the old mount and taking the won wild horse adopts its body in place and sends the dragon home.
            Assert.True(Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[0].Id)).Ok);
            _moments.Names.Clear();
            Beside(_ada, horse);
            Accepts(_ada, horse, "prompt/take-along");
            Run(1);

            var mine = Assert.Single(HorsesOf(_ada));
            Assert.Equal((wild, HorseWhereabouts.Out), (BodyOf(Ada), mine.Where));
            Assert.Equal([wild], _wild.HandedOver);
            Assert.Empty(World.Expected);
            Assert.Equal([true], _came);
            Assert.DoesNotContain("Called", _moments.Names);
            Assert.Equal(TimeSpan.Zero, mine.CallReadyIn);
            Assert.Equal((OwnEnd.Sent, false, mine.Id),
                (nest.Ride.End, nest.All.CardOf(FakeOwn.Ann)!.Calls, WindowModel.Of(true, ViewOf(), 0).Picked));
            nest.Run(20);
            Assert.Equal(0, nest.All.Out);
        }
        finally
        {
            stop();
        }
    }
}
