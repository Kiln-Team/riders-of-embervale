// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What every wild animal with a game of its own is built from (src/Wild/Play): where its place goes in a clip, a row of throws of its own, and the game's place in the herds.</summary>
public sealed class WildPlayTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);
    private readonly IDisposable _lives = WildCat.Lives();

    public void Dispose() => _lives.Dispose();

    // ------------------------------------------------------------------------------------------------- where its place goes

    /// <summary>One metre ahead in a second, half a metre to the left, and a quarter round to the left.</summary>
    private static PlaceWay Way() => new([.. Enumerable.Range(0, 31).Select(i => new[] { i / 60.0, i / 30.0, i * 3.0 })]);

    [Fact]
    public void AWayIsReadBetweenItsRowsAndEndsWithItsLast()
    {
        var way = Way();
        Assert.Equal(1, way.Seconds, 6);
        var (right, ahead, turned) = way.At(0.55);
        Assert.Equal((-0.275, 0.55, -49.5), (Math.Round(right, 6), Math.Round(ahead, 6), Math.Round(turned, 6)));
        Assert.Equal(way.At(1), way.At(7));
        Assert.Equal((0.0, 0.0, 0.0), way.At(-1) is var (r, a, t) ? (r + 0.0, a + 0.0, t + 0.0) : default);
        Assert.Equal(Math.Sqrt(1.25), way.Leaves, 6);
    }

    /// <summary>Whatever the server's step is, it ends where the clip does, and faces that way.</summary>
    [Theory]
    [InlineData(1 / 60.0), InlineData(1 / 30.0), InlineData(0.05), InlineData(0.07)]
    public void SteppedThroughItsPlaceEndsWhereTheClipDoes(double dt)
    {
        var mount = Mounts.Find(WildCat.Key)!;
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, HorseGifts.Average, WildCat.Coat));
        var walk = new WildWalk(mount);
        var goes = new PlayWalk(mind, () => walk, new FakeProwl(), 1);
        var (at, yaw, act) = (new Flat(3, 4), 40.0, WildCat.Life.Hunts!.StepsOff!);
        for (var since = 0.0; since < act.Seconds;)
        {
            since += dt;
            goes.Begins(yaw);
            var step = goes.Goes(dt, act, since);
            Assert.Equal(act.Id, step.Shows);
            (at, yaw) = (at.Along(step.Way, step.Speed * dt), step.Yaw);
        }
        Assert.InRange(at.To(new Flat(3, 4).Along(40 + 180, 1.34)), 0, 0.01);
        Assert.InRange(Math.Abs(Handling.Off(yaw, 40)), 0, 0.1);
    }

    /// <summary>The game moves a body no further than <see cref="SaddleTick.Moved"/> in one step. By the clock a slow server ended a leap half way, and one that hung for a moment where it had begun, high over the ground.</summary>
    [Theory]
    [InlineData(1 / 30.0, 0), InlineData(0.05, 0), InlineData(0.1, 0), InlineData(0.2, 0), InlineData(1 / 30.0, 2), InlineData(0.1, 2)]
    public void ALeapComesDownWhereItWasToWhateverTheServersStepIs(double dt, double hangs)
    {
        var game = new FakeProwl();
        var leap = new PlayLeap(game, 1);
        leap.Begins(default, new(0, 0, 5), 0.8, 0);
        for (var i = 0; !leap.Down; i++)
        {
            Assert.True(i < 200, "it never comes down");
            var seconds = i == 5 && hangs > 0 ? hangs : dt;
            game.Moves = SaddleTick.Moved(seconds);
            leap.Step(seconds, 1);
        }
        Assert.Equal(0, game.At.Y);
        Assert.InRange(game.At.Z, 4.6, 5.4);
        Assert.InRange(leap.Air, 0.75, 0.95);
    }

    /// <summary>A refused take-off is asked for again for a second of steps, not for the one moment in which the server hung.</summary>
    [Fact]
    public void OneStepThatHangsDoesntMakeATakeOffRefused()
    {
        var game = new FakeProwl { Refuses = true };
        var leap = new PlayLeap(game, 1);
        leap.Begins(default, new(0, 0, 5), 0.8, 0);
        leap.Step(2, 1);
        Assert.False(leap.Refused);
        game.Refuses = false;
        for (var i = 0; i < 100 && !leap.Down; i++) leap.Step(1 / 30.0, 1);
        Assert.True(leap.Down);
        Assert.InRange(game.At.Z, 4.6, 5.4);
    }

    // --------------------------------------------------------------------------------------------------- throws of its own

    /// <summary>One throw to the left and one to the right, each looked at once.</summary>
    private sealed class Rolls : IThrowRow
    {
        public double SecondsIn => 2;
        public (double From, double Until) Counts => (0.2, 0.75);
        public double Kick => 0.75;
        public bool Once => true;
        public double SecondsOf(BuckThrow kind) => 2.4;
        public BuckMove[] Row(WildDice dice, WildNumbers.Kind kind) => [new(BuckThrow.Left, 0.5, 2.4), new(BuckThrow.Right, 0.5, 2.4)];
        public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => throw new NotSupportedException();
    }

    private static Bucking Thrown() => new(1, WildCat.Life.Of(HorseRarity.Common), 1, new Rolls());

    private static void Until(Bucking bucking, Func<bool> done, Func<Vector2> keys)
    {
        for (var i = 0; i < 60 * 20 && !done(); i++) bucking.Tick(1 / 60.0, keys());
        Assert.True(done(), $"{bucking.Phase} {bucking.At} {bucking.Into:0.00}");
    }

    private static Vector2 Right(Bucking bucking) => bucking.Sign ?? default;

    [Fact]
    public void WhoLeansAsTheSignSaysStandsTheWholeRow()
    {
        var bucking = Thrown();
        Assert.Equal(WildNumbers.Ahead + 2, bucking.Left, 6);
        Until(bucking, () => bucking.Phase == BuckPhase.Throwing, () => Right(bucking));
        Assert.Null(bucking.Stood);
        Until(bucking, () => bucking.Into > 0.8, () => Right(bucking));
        // What comes after the look costs nobody anything.
        Assert.True(bucking.Stood);
        Until(bucking, () => bucking.At == 1, () => new(-1, 0));
        Assert.Null(bucking.Stood);
        Until(bucking, () => bucking.Phase == BuckPhase.Won, () => Right(bucking));
        Assert.Equal((1.0, 1.0), (bucking.Grip, bucking.Done));
    }

    [Theory]
    [InlineData(0), InlineData(-1)]
    public void WhoDoesntIsOffAtTheFirstThrow(int lean)
    {
        var bucking = Thrown();
        Until(bucking, () => bucking.Phase == BuckPhase.Fell, () => new(lean, 0));
        Assert.Equal((BuckThrow.Left, false, 0), (bucking.Fallen, bucking.Stood, bucking.At));
        Assert.InRange(bucking.Into, 0.74, 0.77);
    }

    /// <summary>Only the moment of the look counts: who leaned right before and lets go is off, who comes to it late stays on.</summary>
    [Fact]
    public void OnlyTheMomentOfTheLookCounts()
    {
        var early = Thrown();
        Until(early, () => early.Phase == BuckPhase.Fell, () => early.Phase == BuckPhase.Throwing && early.Into > 0.6 ? default : Vector2.UnitX);
        var late = Thrown();
        Until(late, () => late.At == 1, () => late.Phase == BuckPhase.Throwing && late.Into > 0.6 ? Vector2.UnitX : default);
        Assert.Equal(BuckPhase.Gathered, late.Phase);
    }
}
