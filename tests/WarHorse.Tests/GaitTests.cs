// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class GaitTests
{
    private const double Step = 1 / 60.0;

    private readonly GaitMeter _meter = new(Mounts.Default.Gaits);
    private ulong _step;
    private double _z;

    private HorseGait Run(double speed, int steps = 20, double yaw = 0)
    {
        for (var i = 0; i < steps; i++)
        {
            _z += speed * Step;
            _meter.Observe(new WorldPosition(0, 0, _z), ++_step, Step, yaw);
        }
        return _meter.Gait;
    }

    [Fact]
    public void FromStandingToAGallopAndBack()
    {
        Assert.Equal(HorseGait.Standing, Run(0));
        Assert.Equal(HorseGait.Walk, Run(1.6));
        Assert.Equal(HorseGait.Trot, Run(4.5));
        Assert.Equal(HorseGait.Canter, Run(7));
        Assert.Equal(HorseGait.Gallop, Run(11));
        Assert.Equal(11, _meter.Speed!.Value, 0.01);
        Assert.Equal(HorseGait.Standing, Run(0));
    }

    [Theory]
    [InlineData(4, 3, nameof(HorseGait.Trot), 2.5, nameof(HorseGait.Walk))]
    [InlineData(7, 5.8, nameof(HorseGait.Canter), 5, nameof(HorseGait.Trot))]
    [InlineData(11, 8.1, nameof(HorseGait.Gallop), 7, nameof(HorseGait.Canter))]
    public void AGaitHoldsBelowTheSpeedThatStartedIt(double starts, double holds, string held, double ends, string next)
    {
        Run(starts);
        Assert.Equal(held, Run(holds).ToString());
        Assert.Equal(next, Run(ends).ToString());
    }

    [Fact]
    public void AHorseThatMovesTailFirstBacksUp()
    {
        Assert.Equal(HorseGait.Backing, Run(1.2, yaw: 180));
        Assert.Equal(HorseGait.Walk, Run(1.2, yaw: 90));
        Assert.Equal(HorseGait.Walk, Run(1.2, yaw: 0));
    }

    [Fact]
    public void ATeleportOrAGapIsNotSpeed()
    {
        Run(11);
        _z += 25;
        Assert.Equal(HorseGait.Standing, _meter.Observe(new WorldPosition(0, 0, _z), ++_step, Step, 0));
        Assert.Null(_meter.Speed);
        Assert.Equal(HorseGait.Walk, Run(1.6));
        _step += 5;
        _meter.Observe(new WorldPosition(0, 0, _z), ++_step, Step, 0);
        Assert.Null(_meter.Speed);
        Assert.Equal(HorseGait.Standing, _meter.Observe(new WorldPosition(double.NaN, 0, 0), ++_step, Step, 0));
    }

    private readonly JumpWatch _watch = new();
    private double _y, _up;

    /// <summary>One step of the body, with a pull up and down in m/s².</summary>
    private JumpWatch.Moment Body(double pull, bool ordered = false)
    {
        _up += pull * Step;
        return _watch.Observe(_y += _up * Step, Step, ordered);
    }

    private List<JumpWatch.Moment> Fly(double up)
    {
        List<JumpWatch.Moment> moments = [];
        var ground = _y;
        _up = up + 25 * Step;
        do moments.Add(Body(-25)); while (_y + _up * Step > ground);
        return moments;
    }

    private List<JumpWatch.Moment> Ground(double up, int steps = 20)
    {
        List<JumpWatch.Moment> moments = [];
        for (var i = 0; i < steps; i++)
        {
            _up = up;
            moments.Add(Body(0));
        }
        return moments.FindAll(m => m != JumpWatch.Moment.None);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]  // it lands downhill at a gallop: it never comes to rest up and down
    [InlineData(4)]
    public void AJumpBeginsWithItsFirstStepAndEndsWithTheFirstOnTheGround(double slope)
    {
        Body(0);
        Body(0, ordered: true);
        var flight = Fly(9.6);
        Assert.Equal(JumpWatch.Moment.TookOff, flight[0]);
        Assert.All(flight.Skip(1), m => Assert.Equal(JumpWatch.Moment.None, m));
        Assert.True(_watch.Airborne);
        _up = slope;
        Assert.Equal(JumpWatch.Moment.Landed, Body(0));
        Assert.False(_watch.Airborne);
        Assert.Empty(Ground(slope));
    }

    [Fact]
    public void ASlopeIsNoJump()
    {
        Body(0);
        // The owner's horse, at 12 m/s up a slope of 20 degrees, with the jump key down: the game didn't jump.
        _up = 4.4;
        Assert.Equal(JumpWatch.Moment.None, Body(0, ordered: true));
        Assert.Empty(Ground(4.4));
        // Long after the key even a push from below isn't one.
        for (var i = 0; i < 30; i++) Body(0);
        _up = 9;
        Assert.Equal(JumpWatch.Moment.None, Body(0));
    }

    [Fact]
    public void ABumpIsNoFallAndALedgeIs()
    {
        Ground(0);
        for (var i = 0; i < 4; i++) Assert.Equal(JumpWatch.Moment.None, Body(-25));
        Assert.Empty(Ground(0));
        List<JumpWatch.Moment> moments = [];
        for (var i = 0; i < 20; i++) moments.Add(Body(-25));
        Assert.Equal([JumpWatch.Moment.Fell], moments.Where(m => m != JumpWatch.Moment.None));
        Assert.Equal([JumpWatch.Moment.Landed], Ground(0));
    }

    [Fact]
    public void AJumpOntoAWallEndsWhereItStandsAndNoneLastsForever()
    {
        Body(0);
        Body(0, ordered: true);
        _up = 9.6;
        Body(0);
        while (_up > 0.3) Body(-25);
        Assert.Equal([JumpWatch.Moment.Landed], Ground(0));

        Body(0, ordered: true);
        _up = 9.6;
        Body(0);
        var landed = false;
        for (var t = 0.0; t < JumpWatch.LongestSeconds + 0.1; t += Step) landed |= Body(-25) == JumpWatch.Moment.Landed;
        Assert.True(landed);
    }

    /// <summary>A lab server under load (December 22): steps of two to four sixtieths, and a body that moves for at most a twentieth in each.
    /// The heights alone looked like a landing on the way up.</summary>
    [Fact]
    public void OnAServerThatFallsBehindTheGameItselfSaysWhenItLands()
    {
        (int Clock, double Y, bool InAir)[] steps =
        [
            (3, 0, false), (4, 0.010, false), (3, 0.448, true), (2, 0.823, true), (3, 1.045, true), (3, 1.316, true), (4, 1.524, true), (3, 1.670, true), (3, 1.753, true),
            (3, 1.774, true), (3, 1.733, true), (3, 1.629, true), (3, 1.462, true), (3, 1.233, true), (3, 0.942, true), (3, 0.588, true), (3, 0.175, true), (4, 0.186, false), (3, 0.199, false),
        ];
        List<JumpWatch.Moment> moments = [];
        for (var i = 0; i < steps.Length; i++) moments.Add(_watch.Observe(steps[i].Y, steps[i].Clock / 60.0, i == 1, steps[i].InAir));
        Assert.Equal(2, moments.IndexOf(JumpWatch.Moment.TookOff));
        Assert.Equal(17, moments.IndexOf(JumpWatch.Moment.Landed));
        Assert.Equal(2, moments.Count(m => m != JumpWatch.Moment.None));
    }

    [Fact]
    public void TheGameSaysWhenItRidesOffALedge()
    {
        var y = 0.0;
        List<JumpWatch.Moment> moments = [];
        // Three steps in the air are a bump; more are a fall.
        foreach (var steps in (int[])[3, 30])
        {
            for (var i = 0; i < 5; i++) moments.Add(_watch.Observe(y, Step, false, false));
            for (var i = 0; i < steps; i++) moments.Add(_watch.Observe(y -= 0.02 * i, Step, false, true));
        }
        moments.Add(_watch.Observe(y, Step, false, false));
        Assert.Equal([JumpWatch.Moment.Fell, JumpWatch.Moment.Landed], moments.Where(m => m != JumpWatch.Moment.None));
    }
}
