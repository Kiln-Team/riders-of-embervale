// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A whole ride on one that runs with its rider (src/Wild/RunRide.cs), from the first step beside it to their feet on the ground again, on ground made up for each test.</summary>
public sealed class RunRideTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Cat = new(40), Ann = new(16);

    private readonly IDisposable _lives = WildCat.Lives();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true };
    private WildRide _ride = null!;
    private ulong _step;
    /// <summary>Metres it has gone, how far it was from where it began at the farthest, and its speed in the last step.</summary>
    private double _gone, _farthest, _speed;

    public void Dispose() => _lives.Dispose();

    private WildRide Gets(string? coat = null, ulong seed = 1, HorseRarity rarity = HorseRarity.Common)
    {
        coat ??= WildCat.Coat;
        _world.Places[Cat] = new(0, 0, 0);
        _world.Places[Ann] = new(1.6, 0, 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _world.SeatBody = Cat;
        var life = Mounts.Of(coat).Wild!;
        _ride = new WildRide(_world, new HorseBody(Cat, CharacterKey.None, default, coat), Ann, _world.Characters[Ann], default, new Bucking(seed, rarity, 1, life), () => true, null!);
        return _ride;
    }

    private void Run(double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Dt)
        {
            each?.Invoke();
            var from = Flat.Of(_world.Places[Cat]);
            _ride.Tick(new SaddleTick(++_step, Dt), false);
            _world.Obey(Cat, Dt);
            _world.StepMoves();
            _world.SeatAll();
            var to = Flat.Of(_world.Places[Cat]);
            (_speed, _gone) = (from.To(to) / Dt, _gone + from.To(to));
            _farthest = Math.Max(_farthest, to.To(default));
        }
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most; t += Dt)
        {
            if (done()) return true;
            Run(Dt, each);
        }
        return done();
    }

    private void SitsOn(string? coat = null, ulong seed = 1, HorseRarity rarity = HorseRarity.Common)
    {
        Gets(coat, seed, rarity);
        Assert.True(Until(() => _ride.Bucks, 6), "they never sit on it");
    }

    /// <summary>They lean where the sign says.</summary>
    private void Answers() => _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = _ride.Bucking.Sign ?? default };

    private FakeView View => _world.Views[^1];

    private static uint State(WildAct act) => act.Id;

    [Fact]
    public void WhoAnswersEverySignStaysUntilSheGivesUpAndGetsDownAsHerFriend()
    {
        var run = WildCat.Life.Runs!;
        SitsOn(rarity: HorseRarity.Legendary);
        Assert.True(Until(() => !_ride.Bucks, 30, Answers));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        // She has gone a long way round her spot, to both sides, and all of it in states of her graph.
        Assert.True(_gone > 40, $"only {_gone:0} m");
        Assert.InRange(_farthest, 10, 35);
        Assert.Contains(_world.States, state => state == State(run.ThrowsLeftTurning) || state == State(run.ThrowsLeft));
        Assert.Contains(_world.States, state => state == State(run.ThrowsRightTurning) || state == State(run.ThrowsRight));
        Assert.Contains(Legs.Gallop, _world.Shows);
        Assert.Empty(_world.Clips);
        // She brakes, stands and gets her breath, and only then they get down.
        var breathes = State(run.GivesUp[0]);
        Assert.True(Until(() => _world.States.Count > 0 && _world.States[^1] == breathes, 5), "she never gets her breath");
        Assert.Equal(0, _speed, 0.05);
        var down = View.Moves.Count;
        Run(run.GivesUp[0].Seconds - 0.2);
        Assert.Equal(down, View.Moves.Count);
        Assert.True(Until(() => _ride.Over, 8));
        Assert.StartsWith("saddle_down_", View.Moves[^1]);
        Assert.Equal(0, _world.LetGoCalls);
        Assert.Contains(Cat, _world.Freed);
    }

    [Fact]
    public void SheLeapsInTheRunAndLandsOnHerFeetAgain()
    {
        var leaps = Mounts.Find(WildCat.Key)!.Leaps!;
        SitsOn(rarity: HorseRarity.Legendary);
        var (highest, sat) = (0.0, false);
        Assert.True(Until(() => !_ride.Bucks, 40, () =>
        {
            Answers();
            highest = Math.Max(highest, _world.Places[Cat].Y);
            sat |= ((RunRide)_ride.Run!).Leaps && View.Swayed.Count > 0 && View.Swayed[^1] is { Name: "bare_leap_spring" or "bare_leap" };
        }));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.InRange(highest, 1.5, 3);
        Assert.Contains(leaps.Springs!.State, _world.States);
        Assert.True(sat, "they never sit through a leap");
        Assert.Equal(0, _world.Places[Cat].Y, 0.01);
    }

    /// <summary>A throw begins in the picture her gallop begins with, also the first one and one after a leap; and a sign that was there stays until then.</summary>
    [Fact]
    public void HerThrowsBeginInStepWithHerGallop()
    {
        var run = WildCat.Life.Runs!;
        uint[] throws = [State(run.ThrowsLeft), State(run.ThrowsRight), State(run.ThrowsLeftTurning), State(run.ThrowsRightTurning)];
        var (gallops, seen, fast) = (0.0, 0, false);
        for (ulong seed = 0; seed < 8; seed++)
        {
            SitsOn(seed: seed, rarity: HorseRarity.Epic);
            var (was, signed, before) = (0u, -1, -1);
            Assert.True(Until(() => !_ride.Bucks, 40, () =>
            {
                Answers();
                var (now, sign) = (_world.Showing, _ride.Bucking.Sign is not null);
                if (now != was && throws.Contains(now) && was == HorseClips.IdOf(Legs.Gallop) && fast)
                {
                    seen++;
                    var off = Math.Abs(gallops / run.Stride - Math.Round(gallops / run.Stride)) * run.Stride;
                    Assert.True(off <= 1.5 * Dt, $"row {seed}: after {gallops:0.00} s of gallop");
                }
                if (now != was) (gallops, fast) = (0, false);
                if (_ride.Bucking is { Phase: BuckPhase.Gathered, At: var at })
                {
                    if (at == before) Assert.True(sign || signed != at, $"row {seed}: the sign of throw {at} went away again");
                    if (sign) signed = at;
                    before = at;
                }
                (was, gallops, fast) = (now, gallops + Dt, _speed > run.Speed * 0.97);
            }));
            Assert.True(Until(() => _ride.Over, 15), $"row {seed}: they never get off");
        }
        Assert.True(seen > 20, $"only {seen} throws out of a gallop");
    }

    /// <summary>No fall of hers or of theirs hurts while they are on her way; after it, the world is as it was.</summary>
    [Fact]
    public void NoFallFromHerHurts()
    {
        SitsOn();
        Assert.True(_world.Falls!(Cat, 3));
        Assert.True(_world.Falls!(Ann, 3));
        Assert.False(_world.Falls!(new EntityId(99), 3));
        _ride.Stop();
        Assert.Null(_world.Falls);
    }

    /// <summary>Where she can't leap she throws instead, and the ride is what it is.</summary>
    [Fact]
    public void WhereSheCannotLeapSheThrowsInstead()
    {
        _world.JumpAvailable = false;
        SitsOn(rarity: HorseRarity.Legendary);
        Assert.True(Until(() => !_ride.Bucks, 40, Answers));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.DoesNotContain(_ride.Bucking.Row, move => move.Kind == BuckThrow.Leap);
        Assert.DoesNotContain(_world.Driven, order => order.Jump);
    }

    [Fact]
    public void WhoAnswersNothingFallsOnceSheHasSlowedAndComesToNoHarm()
    {
        SitsOn();
        Assert.True(Until(() => _ride.Bucking.Phase == BuckPhase.Fell, 30));
        Assert.Equal(WildRideEnd.Threw, _ride.End);
        var fell = _speed;
        Assert.True(fell > 3, $"she was not running: {fell:0.0} m/s");
        var moves = View.Moves.Count;
        Assert.True(Until(() => View.Moves.Count > moves, 2), "they never get off");
        Assert.True(_speed <= RunNumbers.GetsOffBelow + 0.5, $"got off at {_speed:0.0} m/s");
        Assert.True(Until(() => _speed < 0.05, 0.5), "she runs on");
        Assert.True(Until(() => _ride.Over, 6));
        // Their feet or their back are on the ground at the end of it.
        Assert.InRange(_world.Riding[Ann].Position.Y, -0.4f, 0.4f);
    }

    [Fact]
    public void TheyCanLetGoAtAnyTimeOfTheRun()
    {
        SitsOn();
        Run(4, Answers);
        Assert.True(_speed > 6);
        _ride.LetsGo = true;
        var moves = View.Moves.Count;
        Assert.True(Until(() => View.Moves.Count > moves, 1.5), "she doesn't stop for them");
        Assert.True(Until(() => _ride.Over, 6));
        Assert.Equal(WildRideEnd.Threw, _ride.End);
    }

    /// <summary>With no room beside her the seat drops them as it does a rider off a flyer: without harm.</summary>
    [Fact]
    public void WithNoWayDownTheSeatLetsThemGo()
    {
        SitsOn();
        Run(3, Answers);
        _world.Sight = (_, _) => Probe.No;
        _ride.LetsGo = true;
        Assert.True(Until(() => _ride.Over, 8));
        Assert.True(_world.LetGoCalls > 0);
    }

    [Fact]
    public void AWallInTheRoundIsGoneRound()
    {
        _world.Sight = (_, to) => to.X < -12 ? Probe.No : Probe.Yes;
        SitsOn();
        var nearest = 0.0;
        Assert.True(Until(() => !_ride.Bucks, 30, () => { Answers(); nearest = Math.Min(nearest, _world.Places[Cat].X); }));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.True(nearest > -12, $"into the wall at {nearest:0.0}");
        Assert.True(_gone > 30, $"only {_gone:0} m");
    }

    /// <summary>Walled in on every side: she stops, and they get off. That costs them none of her trust.</summary>
    [Fact]
    public void WhereSheFindsNoWayTheyGetOffAndNobodyIsToBlame()
    {
        SitsOn();
        _world.Sight = (_, to) => Flat.Of(to).To(default) > 0.3 ? Probe.No : Probe.Yes;
        Assert.True(Until(() => _ride.Over, 20, Answers));
        Assert.Equal(WildRideEnd.Stopped, _ride.End);
        Assert.True(_farthest < 0.5);
    }

    /// <summary>Where Kiln won't steer her as told, the rider's own keys would: she stands, and the ride ends as above.</summary>
    [Fact]
    public void WhereSheCannotBeSteeredSheStands()
    {
        _world.CanDrive = false;
        SitsOn();
        Assert.True(Until(() => _ride.Over, 20));
        Assert.Equal(WildRideEnd.Stopped, _ride.End);
        Assert.Equal(0, _gone, 0.01);
        Assert.Single(_world.Warnings, line => line.Contains("steered", StringComparison.Ordinal));
    }

    /// <summary>Every state she shows while somebody sits on her has a clip for them, and so has every look she could show.</summary>
    [Fact]
    public void TheRiderAlwaysHasAPose()
    {
        var rider = Mounts.Find(WildCat.Key)!.Rider;
        foreach (var looks in Enum.GetValues<RunLooks>())
            foreach (var side in (int[])[-1, 0, 1])
                Assert.Contains(RunPoses.Of(rider, looks, side), rider.Names.Concat(rider.Bare));
        // Hers has bare clips for all of it: nothing of the saddle shows on a cat without one.
        Assert.Equal("bare_gallop_left", RunPoses.Of(rider, RunLooks.Gallops, -1));
        Assert.Equal("bare_leap_spring", RunPoses.Of(rider, RunLooks.Springs, 0));
        Assert.Equal("bare_left", RunPoses.Of(rider, RunLooks.ThrowsLeft, 1));
        Assert.Equal("bare_sits", RunPoses.Of(rider, RunLooks.Stands, 0));
        for (ulong seed = 0; seed < 6; seed++)
        {
            SitsOn(seed: seed);
            var seen = _world.Views[^1].Swayed.Count;
            Assert.True(Until(() => !_ride.Bucks, 30, Answers));
            Assert.True(Until(() => View.Moves[^1] is { } move && move.StartsWith("saddle_down_", StringComparison.Ordinal), 8));
            foreach (var pose in View.Swayed.Skip(seen).SkipLast(2))
            {
                Assert.NotNull(pose);
                Assert.Contains(pose.Value.Name, rider.Names.Concat(rider.Bare));
            }
            _ride.Stop();
        }
    }

    /// <summary>A bare clip of her own is taken as soon as her file names it.</summary>
    [Fact]
    public void HerOwnBareClipsComeFirst()
    {
        using var _ = Mounts.With(WildCat.Key, Named(["gallop_left", "left"]));
        var rider = Mounts.Find(WildCat.Key)!.Rider;
        Assert.Equal(["bare_gallop_left", "bare_left"], rider.Bare);
        Assert.Equal("bare_gallop_left", RunPoses.Of(rider, RunLooks.Gallops, -1));
        Assert.Equal("bare_left", RunPoses.Of(rider, RunLooks.ThrowsLeft, 1));
        Assert.Equal("saddle_gallop", RunPoses.Of(rider, RunLooks.Gallops, 0));
    }

    private static string Named(string[] bare)
    {
        var file = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(WildCat.Text())!;
        file["rider"]!["bare"] = new System.Text.Json.Nodes.JsonArray([.. bare.Select(name => (System.Text.Json.Nodes.JsonNode)name!)]);
        return file.ToJsonString();
    }

    /// <summary>The horse bucks on its place as it did: nothing drives it, and it is held all the while.</summary>
    [Fact]
    public void TheHorseStillStandsWhileItBucks()
    {
        SitsOn(Mounts.Default.Coats[0].Key);
        Assert.Null(_ride.Run);
        var held = _world.HeldStill;
        Run(3, Answers);
        Assert.True(_ride.Bucks);
        Assert.InRange(_world.HeldStill - held, 85, 95);
        Assert.Empty(_world.Driven);
        Assert.Equal(0, _gone, 0.001);
    }

    /// <summary>"Tame without quick keys": each sign is answered for them, whatever they press, and the ride goes its whole way.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void AnsweredForThemItIsWonThoughTheyPressAllTheWrongKeys(int rarity)
    {
        SitsOn(rarity: (HorseRarity)rarity, seed: (ulong)rarity + 3);
        _ride.Bucking.Answered = true;
        Assert.True(Until(() => !_ride.Bucks, 30, () => _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = -(_ride.Bucking.Sign ?? new(1, 0)) }));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.True(_ride.Bucking.Decided > 0);
        Assert.Equal(_ride.Bucking.Decided, _ride.Bucking.Rights);
    }
}
