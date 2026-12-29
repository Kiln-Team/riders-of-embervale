// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A whole ride on one that stabs over its own back at its rider (src/Wild/Stabs/StabRide.cs), from the first step beside it to their feet on the ground again.</summary>
public sealed class StabRideTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Tail = new(40), Ann = new(16);

    private readonly IDisposable _lives = WildSting.Lives();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true };
    private WildRide _ride = null!;
    private ulong _step;

    public void Dispose() => _lives.Dispose();

    private static StabLife Life => WildSting.Life.Stabs!;

    private void Gets(ulong seed = 4, HorseRarity rarity = HorseRarity.Common)
    {
        _world.Places[Tail] = new(0, 0, 0);
        _world.Places[Ann] = new(-3, 0, 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _world.SeatBody = Tail;
        _ride = new WildRide(_world, new HorseBody(Tail, CharacterKey.None, default, WildSting.Coat), Ann, _world.Characters[Ann], default, new Bucking(seed, rarity, 1, WildSting.Life), () => true, null!);
        _ride.Run!.Climbs();
    }

    private void Run(double seconds, Func<Vector2>? keys = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Dt)
        {
            _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = keys?.Invoke() ?? default };
            _ride.Tick(new SaddleTick(++_step, Dt), false);
            _world.StepMoves();
            _world.SeatAll();
        }
    }

    private bool Until(Func<bool> done, double most, Func<Vector2>? keys = null)
    {
        for (var t = 0.0; t < most && !done(); t += Dt) Run(Dt, keys);
        return done();
    }

    private void SitsOn(ulong seed = 4, HorseRarity rarity = HorseRarity.Common)
    {
        Gets(seed, rarity);
        Assert.True(Until(() => _ride.Bucks, 8), "they never sit on it");
    }

    private Vector2 Right() => _ride.Bucking.Sign ?? default;
    private Bucking On => _ride.Bucking;
    private FakeView View => _world.Views[^1];
    private string? Sits => View.Swayed.Count > 0 ? View.Swayed[^1]?.Name : null;

    [Fact]
    public void ItHoldsStillWhileTheyClimbThenPullsAndTearsLoose()
    {
        Gets();
        Assert.True(Until(() => _world.States.Count > 0, 4));
        Assert.Equal(Life.Holds.Id, _world.States[^1]);
        Assert.True(Until(() => _ride.Bucks, 8));
        Run(0.1);
        Assert.Equal((Life.Pulls.Id, "bare_sting_stuck"), (_world.States[^1], Sits));
        Run(Life.Pulls.Seconds);
        Assert.Equal((Life.TearsLoose.Id, "bare_sting_free"), (_world.States[^1], Sits));
        Assert.True(Until(() => On.Phase == BuckPhase.Gathered, 3));
        Run(Dt);
        Assert.Equal((Life.Waits.Id, "bare_alert"), (_world.States[^1], Sits));
        Assert.Empty(_world.Clips);
    }

    /// <summary>A player who can't be moved gets on without the climb, and it holds still for that too.</summary>
    [Fact]
    public void WhoCantClimbGetsOnAtOnceAndItStillHoldsStill()
    {
        Gets();
        _world.MoveRefusal = MoveAnswer.Never;
        Assert.True(Until(() => _world.Freed.Contains(Tail), 8), "the climb goes on");
        Assert.False(_ride.Over);
        // Given back, and in the same step told again.
        Assert.Equal(Life.Holds.Id, _world.Showing);
        Assert.True(Until(() => _ride.Bucks, 8), "they never sit on it");
    }

    [Fact]
    public void WhoLeansAwayThreeTimesHasWonAndGetsDown()
    {
        SitsOn(rarity: HorseRarity.Legendary);
        Assert.True(Until(() => !_ride.Bucks, 30, Right));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        // One clip for each stab, asked for a little before it begins, and gone again.
        Assert.Equal(On.Row.Select(stab => Life.Of(stab.Kind).Name), _world.Starts.Select(start => start.Name));
        Assert.All(_world.Starts, start => Assert.InRange(start.In, 0.05, WildNumbers.Ahead + 1e-6));
        Assert.All(_world.Clips, clip => Assert.True(clip.Clip.Disposed));
        // It gets its breath, and only then they get down.
        Run(0.2);
        Assert.Equal(Life.GivesUp[0].Id, _world.States[^1]);
        var down = View.Moves.Count;
        Run(Life.GivesUp[0].Seconds - 0.5);
        Assert.Equal(down, View.Moves.Count);
        Assert.True(Until(() => _ride.Over, 8));
        Assert.Contains(Tail, _world.Freed);
    }

    [Fact]
    public void TheyLeanWithTheKeyAndSitUpAgainWhenTheClipIsOver()
    {
        SitsOn(rarity: HorseRarity.Legendary);
        Assert.True(Until(() => On is { Phase: BuckPhase.Throwing, Into: >= 0.2 }, 12));
        var kind = On.Now!.Value.Kind;
        Assert.Equal("bare_" + Life.Of(kind).Name, Sits);
        var away = Bucking.Against(kind)!.Value;
        Run(Dt, () => away);
        var leans = kind == BuckThrow.Left ? "bare_lean_right" : "bare_lean_left";
        Assert.Equal((leans, 0.0), (Sits, View.Swayed[^1]!.Value.StartsIn));
        // Once is enough, and the sting passes them.
        Assert.True(Until(() => On.Stood is not null, 1));
        Assert.True(On.Stood);
        Assert.Equal(leans, Sits);
        Assert.True(Until(() => On.Phase == BuckPhase.Gathered, 2));
        Assert.True(Until(() => Sits == "bare_alert", 0.3));
    }

    [Fact]
    public void WhoPressesBeforeItBeginsLeansAsItBegins()
    {
        SitsOn();
        Assert.True(Until(() => On is { Phase: BuckPhase.Gathered, Sign: not null }, 12));
        var away = On.Sign!.Value;
        Assert.InRange(On.Left, WildNumbers.Ahead, 1);
        Run(Dt, () => away);
        Assert.Equal("bare_alert", Sits);
        Assert.True(Until(() => Sits!.StartsWith("bare_lean_", StringComparison.Ordinal), 1));
        Assert.Equal(On.Left, View.Swayed[^1]!.Value.StartsIn, 6);
        Assert.Single(_world.Starts);
        Assert.Equal(On.Left, _world.Starts[0].In, 6);
    }

    [Fact]
    public void AMistakeThrowsThemToTheOtherSideAndItFinishesItsStab()
    {
        SitsOn(rarity: HorseRarity.Legendary);
        var kind = On.Row[0].Kind;
        Assert.True(Until(() => !_ride.Bucks, 12));
        Assert.Equal(WildRideEnd.Threw, _ride.End);
        // In the same step, for the way was looked for before.
        Assert.Equal(kind == BuckThrow.Left ? "bare_off_r" : "bare_off_l", View.Moves[^1]);
        Assert.InRange(On.Into, Life.Kick - 1e-6, Life.Kick + 1e-6);
        Assert.False(_world.Clips[^1].Clip.Disposed);
        Run(Life.Left.Seconds - Life.Kick + 0.1);
        Assert.Equal((true, Life.Waits.Id), (_world.Clips[^1].Clip.Disposed, _world.States[^1]));
        Assert.True(Until(() => _ride.Over, 8));
        Assert.Contains(Tail, _world.Freed);
    }

    [Fact]
    public void AMistakeThatIsForgivenShakesThemAndTheyStayOn()
    {
        SitsOn();
        Assert.True(Until(() => On.Stood is not null, 12));
        Assert.False(On.Stood);
        Assert.True(_ride.Bucks);
        Assert.Equal("bare_" + Life.Of(On.Now!.Value.Kind).Name, Sits);
        Assert.Equal(4, On.Row.Count);
        Assert.True(Until(() => !_ride.Bucks, 20, Right));
        Assert.Equal(WildRideEnd.Won, _ride.End);
    }

    /// <summary>Seconds from the first sign until it is too late to answer it, for a player whose game says each number back so much later.</summary>
    private double Sign(double line)
    {
        Gets(rarity: HorseRarity.Legendary);
        Queue<(double At, byte Number)> under = [];
        var (now, last) = (0.0, (byte)0);
        Assert.True(Until(() => On.Sign is not null, 20, () =>
        {
            now += Dt;
            if (_ride.Number != last) under.Enqueue((now + line, last = _ride.Number));
            while (under.TryPeek(out var word) && word.At <= now + 1e-9) _ride.Saw(under.Dequeue().Number);
            return default;
        }));
        Assert.InRange(last, 3, 8);
        return (On.Phase == BuckPhase.Gathered ? On.Left : -On.Into) + Life.Counts.From;
    }

    /// <summary>Whoever hears of a sign late gets it so much sooner.</summary>
    [Fact]
    public void ASlowLineTakesNothingFromTheTimeToAnswer()
    {
        static double Of(double line)
        {
            using StabRideTests one = new();
            return one.Sign(line);
        }
        var (quick, slow, silent) = (Of(0), Of(0.2), Of(99));
        Assert.InRange(slow - quick, 0.13, 0.25);
        Assert.InRange(silent, quick - 0.05, quick + 0.05);
    }

    [Fact]
    public void WhereItCantBeSeenNobodyHasToAnswerIt()
    {
        SitsOn();
        _world.ClipsWork = false;
        Assert.True(Until(() => !_ride.Bucks, 12));
        Assert.Equal(WildRideEnd.Stopped, _ride.End);
        Assert.True(Until(() => View.Moves[^1]?.StartsWith("bare_down_", StringComparison.Ordinal) == true, WildNumbers.SitsFirst + 0.2));
    }

    /// <summary>The clip for getting off begins as they sit quietly: in the middle of a stab they sit down first.</summary>
    [Fact]
    public void WhoLetsGoInTheMiddleOfAStabSitsDownFirst()
    {
        SitsOn(rarity: HorseRarity.Legendary);
        Assert.True(Until(() => On is { Phase: BuckPhase.Throwing, Into: >= 0.3 }, 12));
        Assert.StartsWith("bare_stab_", Sits);
        _ride.LetsGo = true;
        var before = View.Moves.Count;
        var quiet = 0.0;
        while (View.Moves.Count == before && quiet < 3)
        {
            Run(Dt);
            if (View.Moves.Count == before) Assert.Equal("bare_idle", Sits);
            quiet += Dt;
        }
        Assert.InRange(quiet, WildNumbers.SitsFirst, WildNumbers.SitsFirst + 0.2);
        Assert.StartsWith("bare_down_", View.Moves[^1]);
        Assert.True(Until(() => _ride.Over, 8));
    }

    [Fact]
    public void WhoLetsGoGetsDown()
    {
        SitsOn();
        Run(1);
        _ride.LetsGo = true;
        Assert.True(Until(() => _ride.Over, 8));
        Assert.NotEqual(WildRideEnd.Won, _ride.End);
        Assert.Empty(_world.Starts);
    }

    /// <summary>"Tame without quick keys": each sign is answered for them, whatever they press, and the ride goes its whole way.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void AnsweredForThemItIsWonThoughTheyPressAllTheWrongKeys(int rarity)
    {
        SitsOn(seed: (ulong)rarity + 3, rarity: (HorseRarity)rarity);
        _ride.Bucking.Answered = true;
        Assert.True(Until(() => !_ride.Bucks, 40, () => -(On.Sign ?? new(1, 0))));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.True(_ride.Bucking.Decided > 0);
        Assert.Equal(_ride.Bucking.Decided, _ride.Bucking.Rights);
    }
}
