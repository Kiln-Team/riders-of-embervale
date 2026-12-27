// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Nobody is kept on the back of a wild animal for good (src/Wild/WildRide.cs), whatever the animal under them does or doesn't do: with one made up here that never comes to rest and never stands still.</summary>
public sealed class StuckRideTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Cat = new(40), Ann = new(16);

    /// <summary>What it does wrong.</summary>
    internal enum Wrong { NeverRests, NeverSlow, NeverQuiet, TakesThemNowhere, CannotEnd }

    /// <summary>One throw, and it is won or lost.</summary>
    private sealed class Short(Wrong wrong) : IThrowRow
    {
        internal Stubborn? Animal { get; private set; }
        public double SecondsIn => 0.5;
        public (double From, double Until) Counts => (0.2, 0.75);
        public double Kick => 0.75;
        public bool Once => true;
        public double SecondsOf(BuckThrow kind) => 1;
        public BuckMove[] Row(WildDice dice, WildNumbers.Kind kind) => [new(BuckThrow.Left, 0.5, 1)];
        public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => Animal = new Stubborn(wrong);
    }

    private sealed class Stubborn(Wrong wrong) : IUnderRider
    {
        internal int Ended;
        internal double Longest;
        public bool Rides => Ended == 0;
        public double Speed => wrong == Wrong.NeverSlow ? RunNumbers.GetsOffBelow + 2 : 0;
        public HorseGait Gait => HorseGait.Standing;
        public BarePose? Pose => null;
        public bool Lost => false;
        public bool Rested => wrong != Wrong.NeverRests;
        public double Quiet => wrong == Wrong.NeverQuiet ? 0 : double.PositiveInfinity;
        public bool Brings => wrong == Wrong.TakesThemNowhere;
        public void Starts() { }
        public void Step(double seconds, RunPart part) => Longest = Math.Max(Longest, seconds);
        public void Ends()
        {
            Ended++;
            if (wrong == Wrong.CannotEnd) throw new InvalidOperationException("its body is gone");
        }
    }

    private readonly IDisposable _lives = WildCat.Lives();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true };
    private WildRide _ride = null!;
    private Short _row = null!;
    private ulong _step;

    public void Dispose() => _lives.Dispose();

    private bool Until(Func<bool> done, double most, bool answers = true, double dt = Dt)
    {
        for (var t = 0.0; t < most && !done(); t += dt)
        {
            _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = answers ? _ride.Bucking.Sign ?? default : default };
            _ride.Tick(new SaddleTick(++_step, dt), false);
            _world.StepMoves();
            _world.SeatAll();
        }
        return done();
    }

    private void SitsOn(Wrong wrong)
    {
        _world.Places[Cat] = new(0, 0, 0);
        _world.Places[Ann] = new(1.6, 0, 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _world.SeatBody = Cat;
        _row = new Short(wrong);
        _ride = new WildRide(_world, new HorseBody(Cat, CharacterKey.None, default, WildCat.Coat), Ann, _world.Characters[Ann], default,
            new Bucking(1, WildCat.Life.Of(HorseRarity.Common), 1, _row), () => true, null!);
        Assert.True(Until(() => _ride.Bucks, 6), "they never sit on it");
    }

    [Theory]
    [InlineData((int)Wrong.NeverRests, true, WildNumbers.RestsMost), InlineData((int)Wrong.NeverSlow, true, WildNumbers.DownMost), InlineData((int)Wrong.NeverSlow, false, WildNumbers.DownMost)]
    [InlineData((int)Wrong.NeverQuiet, true, WildNumbers.DownMost), InlineData((int)Wrong.TakesThemNowhere, false, WildNumbers.BringsMost), InlineData((int)Wrong.CannotEnd, true, 0), InlineData((int)Wrong.CannotEnd, false, 0)]
    public void WhateverItDoesTheyGetOffInTheEnd(int wrong, bool wins, double most)
    {
        SitsOn((Wrong)wrong);
        Assert.True(Until(() => !_ride.Bucks, 10, wins));
        Assert.Equal(wins ? WildRideEnd.Won : WildRideEnd.Threw, _ride.End);
        var begun = _step;
        Assert.True(Until(() => _ride.Over, 100), "they sit there for good");
        Assert.InRange((_step - begun) * Dt, most - 0.5, most + 6);
        // They have their keys back, and the animal is nobody's to steer.
        Assert.Equal(0, _world.Held);
        Assert.True(_row.Animal!.Ended > 0);
    }

    [Fact]
    public void AServerThatHangsIsOneLongStepForIt()
    {
        SitsOn(Wrong.NeverRests);
        _ride.Tick(new SaddleTick(++_step, 2), false);
        Assert.InRange(_row.Animal!.Longest, 0, WildNumbers.LongestStep);
    }
}
