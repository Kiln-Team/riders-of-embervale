// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The scorpion in the herds, from its place in the sand into the stable: its fight (src/Wild/Duel), the leap onto its back while its sting sticks, and its stabs (src/Wild/Stabs).</summary>
public sealed class DuelHerdTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);

    private readonly IDisposable _lives = WildSting.Lives();
    private readonly FakeWild _wild = new();
    private readonly WildHerds _herds;
    private readonly Flat _home;
    private ulong _step;
    private EntityId _who = Ann;

    public DuelHerdTests()
    {
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var map = WildSting.Life.Map;
        var plan = (from x in Enumerable.Range(2, 3) from z in Enumerable.Range(2, 3) select HerdPlan.Of(5, new(x, z, map))).MinBy(one => one.Luck)!;
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++)
            {
                _wild.Notes.Nothing(new(x, z), 1);
                _wild.Notes.Nothing(new(x, z, map), 1);
            }
        _home = plan.Spots().First();
        _wild.Notes.Found(plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        _herds = new WildHerds(_wild, _wild.World, null!);
        _wild.World.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
    }

    public void Dispose() => _lives.Dispose();

    private static DuelLife Life => WildSting.Life.Duels!;
    private HerdHorse It => _herds.Herds.Single().Horses[0];
    private DuelMind Mind => (DuelMind)It.Play!;
    private Flat At => Flat.Of(_wild.World.Places[It.Body]);
    private Flat She => Flat.Of(_wild.Players[_who].At);

    private void Put(Flat at)
    {
        _wild.Players[_who] = new WildVisitor(_who, _who.Value, new(at.X, 0, at.Z));
        _wild.World.Places[_who] = new(at.X, 0, at.Z);
    }

    private bool Until(Func<bool> done, double most, Func<Vector2>? keys = null)
    {
        for (var t = 0.0; t < most && !done(); t += Dt)
        {
            _wild.World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = keys?.Invoke() ?? default };
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, Dt));
            _wild.Obey(Dt);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
        }
        return done();
    }

    private void Comes()
    {
        Put(_home.Along(0, 60));
        Assert.True(Until(() => _herds.Herds.Count == 1 && !It.Body.IsNone && It.Play is not null, 6), "nobody lives there");
        Assert.Equal(Life.Lies.Id, _wild.Shows[It.Body].Shows);
        Put(At.Along(It.Yaw, 8));
        Assert.True(Until(() => Mind.Does == Duel.Closes, 10), $"no fight: {Mind.Does}");
    }

    /// <summary>She steps to its left as its tail comes over, and its sting sticks.</summary>
    private void Sticks()
    {
        Assert.True(Until(() =>
        {
            // She stays in reach of it, and goes back from its claws.
            if (Mind.Does is Duel.Closes or Duel.Threatens) Put(At.Along(It.Yaw, 2.4));
            else if (Mind.Does == Duel.Claws) Put(At.Along(It.Yaw, 7));
            else if (Mind.Does == Duel.Draws) Put(At.Along(It.Yaw - 90, 3));
            return Mind.Does == Duel.Stuck;
        }, 60), $"its sting never sticks: {Mind.Does}");
        Until(() => false, 0.1);
    }

    private string? Prompt => _wild.Prompts.TryGetValue(It.Body, out var prompt) ? prompt.Key : null;

    private WildRide GetsOn()
    {
        Sticks();
        _wild.World.SeatBody = It.Body;
        Assert.Equal("prompt/jump-on", Prompt);
        _wild.Prompts[It.Body].Accept(Ann);
        Assert.NotNull(It.Ride);
        return It.Ride;
    }

    [Fact]
    public void WhoStepsAsideJumpsOnAndLeansAwayThreeTimesHasItInTheStable()
    {
        Comes();
        var (horse, ride) = (It, GetsOn());
        // Its tail is still in the ground while she climbs up.
        Assert.Equal(WildSting.Life.Stabs!.Holds.Id, _wild.World.States[^1]);
        Assert.Contains("duel/sticks", _wild.Lines);
        Assert.True(Until(() => ride.Over, 40, () => ride.Bucking.Sign ?? default), "it never gives up");
        Assert.Equal(WildRideEnd.Won, ride.End);
        Assert.True(Until(() => _wild.TakenIn.Count == 1, 5), "nobody gets it");
        Assert.Equal((WildSting.Coat, horse.Deal.Gifts), (_wild.TakenIn[0].Coat, _wild.TakenIn[0].Gifts));
        Assert.Empty(_wild.Harmed);
        Assert.Empty(_wild.Prompts);
    }

    [Fact]
    public void WithoutRoomInTheStableItWaitsForWhoeverHasWonIt()
    {
        Comes();
        var ride = GetsOn();
        // Somebody put another animal into her last place meanwhile.
        _wild.Answer = StableReply.No("stable/full");
        Assert.True(Until(() => ride.Over, 40, () => ride.Bucking.Sign ?? default), "it never gives up");
        Until(() => false, 8);
        Assert.Contains("stable/full", _wild.Lines);
        Assert.False(It.Plays);
        Put(At.Along(It.Yaw - 90, 3));
        Until(() => false, 1);
        Assert.Equal("prompt/take-along", Prompt);
        Assert.Empty(_wild.Harmed);
        (_wild.Answer, _wild.Room) = (StableReply.Done("stable/tamed"), StableReply.Done(""));
        _wild.Prompts[It.Body].Accept(Ann);
        Assert.Empty(_herds.Herds.SelectMany(herd => herd.Horses));
    }

    [Fact]
    public void WhoeverHasWonItAndLeavesItThereHasToFightForItAgain()
    {
        Comes();
        var ride = GetsOn();
        _wild.Answer = StableReply.No("stable/full");
        Assert.True(Until(() => ride.Over, 40, () => ride.Bucking.Sign ?? default), "it never gives up");
        Until(() => false, 8);
        // She goes away for longer than it remembers her, not so far that its herd is put away.
        Put(_home.Along(0, 60));
        Assert.True(Until(() => It.WonBy == 0, 400), "it never forgets her");
        Until(() => false, 30);
        Assert.Equal((true, Duel.Lies), (It.Plays, Mind.Does));
        Put(At.Along(It.Yaw, 8));
        Assert.True(Until(() => Mind.Does == Duel.Closes, 10), $"no fight: {Mind.Does}");
    }

    [Fact]
    public void WhoIsThrownOffHasToGoOnFighting()
    {
        Comes();
        var ride = GetsOn();
        Assert.True(Until(() => ride.Over, 40), "it never throws her");
        Assert.Equal(WildRideEnd.Threw, ride.End);
        Assert.Contains("wild/threw", _wild.Lines);
        Assert.Empty(_wild.TakenIn);
        Until(() => false, Dt);
        Assert.True(It.Plays);
        Assert.Equal(Duel.Threatens, Mind.Does);
        Assert.True(Until(() => Mind.Does is Duel.Claws or Duel.Draws, 15), $"it doesn't go on: {Mind.Does}");
    }

    [Fact]
    public void AfterItHasThrownOneAnotherMayTakeIt()
    {
        Comes();
        var ride = GetsOn();
        Assert.True(Until(() => ride.Over, 40), "it never throws her");
        // She has had enough and leaves; Ben goes on.
        var ben = new EntityId(17);
        _wild.World.Characters[ben] = new CharacterKey(6, Guid.NewGuid());
        _wild.Players.Remove(Ann);
        _who = ben;
        Put(At.Along(It.Yaw, 7));
        Sticks();
        _wild.Prompts[It.Body].Accept(ben);
        Assert.NotNull(It.Ride);
        Assert.DoesNotContain("wild/taken", _wild.Lines);
    }

    [Fact]
    public void WhereTheSeatTakesNobodyItTearsLooseAndGoesOn()
    {
        Comes();
        Sticks();
        _wild.World.NoRiding = "off";
        _wild.Prompts[It.Body].Accept(Ann);
        Assert.Null(It.Ride);
        Assert.Contains("ride/off", _wild.Lines);
        Until(() => false, Dt * 2);
        Assert.Equal(Duel.TearsLoose, Mind.Does);
        Assert.True(Until(() => Mind.Does == Duel.Closes, 5));
    }

    [Fact]
    public void WithAFullStableItSticksForNobody()
    {
        Comes();
        Sticks();
        _wild.Room = StableReply.No("stable/full");
        _wild.Prompts[It.Body].Accept(Ann);
        Assert.Null(It.Ride);
        Assert.Contains("stable/full", _wild.Lines);
        Assert.Equal(Duel.Stuck, Mind.Does);
    }

    /// <summary>With its claws and with its sting.</summary>
    [Fact]
    public void ItsBlowsDoHarmAndABlowAtItCountsThroughItsShell()
    {
        _wild.Settings.Taming.WildHorsesCanBeHurt = true;
        _wild.Counts = _herds.Counts;
        Comes();
        Assert.True(Until(() => Mind.Landed == Life.Wins - 1, 90), $"no blows: {Mind.Does}, {Mind.Landed}");
        _wild.BlowsCountBothWays(It.Body, Ann, Life.Claws.Harm, Life.Shell);
        _wild.BlowsCountBothWays(It.Body, Ann, Life.Sting.Harm, Life.Shell);
    }

    [Fact]
    public void WhoStandsStillIsStruckButNeverKilledAndItLiesDownAgain()
    {
        Comes();
        Assert.True(Until(() => Mind.Does == Duel.GoesHome, 90), $"it never has enough: {Mind.Does}, {Mind.Landed}");
        Assert.Equal(Life.Wins, _wild.Harmed.Count);
        Assert.All(_wild.Harmed, blow => Assert.Equal((Ann, 0.1), (blow.Player, blow.Leaves)));
        Assert.Contains("duel/won", _wild.Lines);
        Put(She.Along(It.Yaw, 6));
        Assert.True(Until(() => Mind.Does == Duel.Lies, 40));
        Until(() => false, 10);
        Assert.Equal((Duel.Lies, Life.Wins), (Mind.Does, _wild.Harmed.Count));
    }

    /// <summary>Outside the allowed side at the last herd look, she moves left while the sting is stuck and presses the fresh jump prompt before the next herd look.</summary>
    [Fact]
    public void AFreshJumpPromptAfterMovingLeftBeforeTheNextHerdLookGetsHerOn()
    {
        Comes();
        Sticks();
        Put(At.Along(It.Yaw + 90, 3));
        Until(() => false, WildNumbers.ThinksEvery + Dt);
        Assert.Equal(Duel.Stuck, Mind.Does);
        Assert.Null(Prompt);
        Put(At.Along(It.Yaw - 90, 2.5));
        Until(() => false, Dt);
        Assert.Equal("prompt/jump-on", Prompt);
        _wild.World.SeatBody = It.Body;
        var looks = 0;
        _wild.OnVisitors = () => looks++;
        _wild.Prompts[It.Body].Accept(Ann);
        _wild.OnVisitors = null;
        Assert.Equal(1, looks);
        Assert.NotNull(It.Ride);
        Assert.Equal(Duel.Carries, Mind.Does);
    }
}
