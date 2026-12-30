// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Rides <see cref="Handling"/> with a body that does what it is told, a step late: as the game's does on flat ground.</summary>
public sealed class HandlingTests
{
    private static Reins Reins => Mounts.Default.Reins;
    private static Gaits Gaits => Mounts.Default.Gaits;

    private const double Dt = 1 / 60.0;
    private static readonly Vector2 Ahead = new(0, 1), Back = new(0, -1), Right = new(1, 0), AheadRight = Vector2.Normalize(new(1, 1));

    private readonly Handling _horse = new(Mounts.Default.Reins);
    private readonly List<(double Speed, double Turn, double Yaw, HandlingOrder Order)> _ride = [];
    private double _speed, _yaw, _x, _z;
    private ulong _step = 10;
    private bool _airborne, _busy, _late, _wall;
    private RiderStance _stance;

    public HandlingTests() => _horse.Take(0, 0, _step);

    private void Ride(double seconds, Vector2 stick, bool sprint = false, bool jump = false, bool halt = false, double? most = null)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
        {
            _step++;
            var held = (sprint ? PlayerInputButtons.Sprint : 0) | (jump ? PlayerInputButtons.Jump : 0);
            var keys = _late ? default : new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
                PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump, _step, _step, stick, Vector3.UnitZ, held, jump && i == 0 ? PlayerInputButtons.Jump : 0, 0);
            var order = _horse.Step(new HandlingStep(Dt, keys, _stance, _speed, _yaw, _airborne, _busy, Halt: halt, Most: most));
            _ride.Add((_horse.Pace, _horse.Turn, _horse.Heading, order));
            _speed = _wall || order.Move == Vector2.Zero ? 0 : order.Speed;
            _yaw = _horse.Heading;
            (_x, _z) = (_x + order.Move.X * _speed * Dt, _z + order.Move.Y * _speed * Dt);
        }
    }

    private double SecondsUntil(Func<double, bool> speed, int from = 0) => (_ride.FindIndex(from, r => speed(r.Speed)) - from + 1) * Dt;
    // Without the last foot that comes down: from there it stands.
    private double Hardest(int from = 0) => _ride.Skip(from).TakeWhile(r => r.Speed > 0).Zip(_ride.Skip(from + 1), (a, b) => b.Speed == 0 ? 0 : Math.Abs(b.Speed - a.Speed) / Dt).DefaultIfEmpty().Max();

    // ------------------------------------------------------------------------------------------------------- setting off

    [Fact]
    public void ItSetsOffAtOnceAndComesUpThroughItsGaits()
    {
        Ride(2.5, Ahead, sprint: true);
        Assert.True(_ride[0].Speed >= 1, "it moves in the first step");
        Assert.InRange(SecondsUntil(v => v > Gaits.From(HorseGait.Trot)), 0.2, 0.6);
        Assert.InRange(SecondsUntil(v => v > Gaits.From(HorseGait.Canter)), 0.5, 0.9);
        Assert.InRange(SecondsUntil(v => v > Gaits.From(HorseGait.Gallop)), 0.8, 1.3);
        Assert.InRange(SecondsUntil(v => v > 11.7), 1.4, 2.1);
        Assert.Equal(Reins.Gallop, _horse.Pace, 0.05);
    }

    [Theory]
    [InlineData(0.3, 2.4)]
    [InlineData(0.6, 4.6)]
    [InlineData(1.0, 7.5)]
    public void TheStickAsksForAGait(double push, double speed)
    {
        Ride(3, new Vector2(0, (float)push));
        Assert.Equal(speed, _horse.Pace, 0.05);
    }

    [Fact]
    public void AHandThatShakesDoesNotChangeTheGait()
    {
        Ride(2, new Vector2(0, 0.80f));
        var from = _ride.Count;
        for (var i = 0; i < 20; i++) Ride(0.05, new Vector2(0, i % 2 == 0 ? 0.76f : 0.80f));
        Assert.All(_ride.Skip(from), r => Assert.True(r.Speed > 6.9));
    }

    [Fact]
    public void TheWalkKeyKeepsItAtAWalk()
    {
        _stance = RiderStance.Walks;
        Ride(2, Ahead);
        Assert.Equal(Reins.Walk, _horse.Pace, 0.05);
    }

    // --------------------------------------------------------------------------------------------------------- stopping

    [Fact]
    public void LetGoAtAGallopItRunsOutThroughItsGaits()
    {
        Ride(2.5, Ahead, sprint: true);
        var (from, z) = (_ride.Count, _z);
        Ride(2.5, Vector2.Zero);
        Assert.InRange(SecondsUntil(v => v == 0, from), 1.2, 1.7);
        Assert.InRange(_z - z, 5, 11);
        Assert.True(Hardest(from) < 13, $"{Hardest(from):0.0} m/s²");
        Assert.Equal(0, _horse.HardStop);
        Assert.True(_ride.Skip(from).Zip(_ride.Skip(from + 1), (a, b) => b.Speed <= a.Speed).All(slower => slower), "it never speeds up again");
    }

    [Fact]
    public void LetGoAtAWalkItStandsAfterAStep()
    {
        Ride(1.5, new Vector2(0, 0.3f));
        var (from, z) = (_ride.Count, _z);
        Ride(1, Vector2.Zero);
        Assert.InRange(SecondsUntil(v => v == 0, from), 0.1, 0.5);
        Assert.True(_z - z < 0.8);
    }

    [Theory]
    [InlineData(true, 0.95, 6.5, true)]
    [InlineData(false, 0.75, 3.2, true)]
    public void ThePulledReinsStopItHardFromARun(bool sprint, double seconds, double metres, bool hard)
    {
        Ride(2.5, Ahead, sprint);
        var (from, z, pace) = (_ride.Count, _z, _horse.Pace);
        Ride(0.05, Back);
        Assert.Equal(hard, _horse.HardStop > 0);
        Assert.Equal(pace / Reins.Gallop, _horse.HardStop, 0.12);
        Ride(1.5, Back);
        Assert.True(SecondsUntil(v => v <= 0, from) < seconds, $"{SecondsUntil(v => v <= 0, from):0.00} s");
        Assert.True(_ride.Skip(from).Select(r => r.Speed).Where(v => v > 0).Sum() * Dt < metres);
    }

    [Theory]
    [InlineData(0.3)]
    [InlineData(0.6)]
    public void FromAWalkOrATrotItJustStops(double push)
    {
        Ride(2, new Vector2(0, (float)push));
        var from = _ride.Count;
        Ride(0.6, Back);
        Assert.Equal(0, _horse.HardStop);
        Assert.True(SecondsUntil(v => v <= 0, from) < 0.6);
    }

    [Fact]
    public void AfterAStopItWaitsAMomentAndThenStepsBack()
    {
        Ride(2, Ahead);
        var from = _ride.Count;
        Ride(3, Back);
        var stands = SecondsUntil(v => v == 0, from);
        Assert.True(SecondsUntil(v => v < 0, from) - stands > Reins.BackAfter - 0.05);
        Assert.Equal(-Reins.Back, _horse.Pace, 0.05);
        Assert.True(_ride[^1].Order.Move.Y < -0.99 && _ride[^1].Order.Look.Y > 0.99, "it faces where it faced");
        Ride(1, Vector2.Zero);
        Assert.Equal(0, _horse.Pace);
        // From a stand it doesn't wait.
        from = _ride.Count;
        Ride(0.1, Back);
        Assert.True(_ride[from].Speed < 0);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void AHaltStopsABackingMount(float stick)
    {
        Ride(1.5, Back);
        Assert.Equal(-Reins.Back, _horse.Pace, 0.05);
        var from = _ride.Count;
        Ride(0.8, new Vector2(0, stick), halt: true);
        Assert.Equal(0, _horse.Pace);
        Assert.Equal(Vector2.Zero, _ride[^1].Order.Move);
        Assert.True(SecondsUntil(v => v == 0, from) < 0.6, $"{SecondsUntil(v => v == 0, from):0.00} s");
        // Staying halted does not let it start backing again.
        Ride(0.6, Back, halt: true);
        Assert.Equal(0, _horse.Pace);
        Assert.Equal(Vector2.Zero, _ride[^1].Order.Move);
    }

    [Fact]
    public void ABriefHaltWhileBackingDoesNotFreezeReverseMotion()
    {
        Ride(1.5, Back);
        var from = _ride.Count;
        Ride(2 * Dt, Back, halt: true);
        Ride(0.6, Back);
        Assert.Contains(_ride.Skip(from), r => r.Speed == 0);
    }

    [Fact]
    public void NoPushAndNoPullBeginsWithAKick()
    {
        Ride(2.5, Ahead, sprint: true);
        var from = _ride.Count - 1;
        Ride(0.4, Vector2.Zero);
        var push = _ride.Skip(from).Zip(_ride.Skip(from + 1), (a, b) => (b.Speed - a.Speed) / Dt).ToArray();
        Assert.True(push.Zip(push.Skip(1), (a, b) => Math.Abs(b - a)).Max() <= Reins.Build * Dt + 0.01);
    }

    // --------------------------------------------------------------------------------------------------------- turning

    [Fact]
    public void ATurnBuildsUpAndFades()
    {
        Ride(2, Ahead);
        var from = _ride.Count - 1;
        Ride(1.2, AheadRight);
        Ride(1.2, Ahead);
        var turns = _ride.Skip(from).Select(r => r.Turn).ToArray();
        var top = turns.Max();
        Assert.InRange(top, 70, 90);
        var sharpest = turns.Zip(turns.Skip(1), (a, b) => Math.Abs(b - a) / Dt).Max();
        Assert.True(sharpest < 420, $"{sharpest:0} °/s²");
        Assert.True(turns[1] < 5, "the first step hardly turns");
        Assert.Equal(0, turns[^1]);
        Assert.True(turns.Min() >= 0, "and it never swings back");
    }

    [Fact]
    public void ItTurnsTightWhenSlowAndWideWhenFast()
    {
        double Radius(double push, bool sprint)
        {
            Ride(3, new Vector2(0, (float)push), sprint);
            Ride(1.5, sprint ? AheadRight : new Vector2((float)push, (float)push), sprint);
            var r = _horse.Pace / (_horse.Turn * Math.PI / 180);
            Ride(3, Vector2.Zero);
            return r;
        }
        var (walk, trot, canter, gallop) = (Radius(0.3, false), Radius(0.5, false), Radius(0.7, false), Radius(1, true));
        Assert.True(walk < trot && trot < canter && canter < gallop, $"{walk:0.0} {trot:0.0} {canter:0.0} {gallop:0.0} m");
        Assert.InRange(walk, 1, 3.5);
        Assert.InRange(gallop, 8, 13);
    }

    [Fact]
    public void ATapIsASmallCorrection()
    {
        Ride(2, Ahead);
        Ride(0.1, AheadRight);
        Ride(1, Ahead);
        Assert.InRange(_horse.Heading, 1.5, 6);
    }

    [Fact]
    public void StandingItStepsRoundOnTheSpot()
    {
        Ride(1.5, Right);
        Assert.Equal(0, _horse.Pace);
        Assert.Equal(Vector2.Zero, _ride[^1].Order.Move);
        Assert.InRange(_horse.Heading, 110, 175);
        Assert.Equal(Math.Sin(_horse.Heading * Math.PI / 180), _ride[^1].Order.Look.X, 1e-3);
    }

    [Fact]
    public void AgainstAWallTheReinsDoNotWindUp()
    {
        for (var i = 0; i < 90; i++)
        {
            var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move, ++_step, _step, Right, Vector3.UnitZ, 0, 0, 0);
            _horse.Step(new HandlingStep(Dt, keys, 0, 0, 20, false, false));
        }
        Assert.Equal(20 + Reins.Lag, _horse.Heading, 0.01);
    }

    // ------------------------------------------------------------------------------------------------------------ jumps

    [Theory]
    [InlineData(1.0, true)]
    [InlineData(1.0, false)]
    [InlineData(0.6, false)]
    public void AJumpKeepsWhatItHad(double push, bool sprint)
    {
        var stick = new Vector2(0, (float)push);
        Ride(3, stick, sprint);
        var pace = _horse.Pace;
        Ride(Dt, stick, sprint, jump: true);
        Assert.True(_ride[^1].Order.Jump);
        _airborne = true;
        // Whatever the rider does with their hands meanwhile.
        Ride(0.3, stick, sprint);
        Ride(0.5, Vector2.Zero);
        Assert.Equal(pace, _horse.Pace, 1e-6);
        _airborne = false;
        Ride(0.2, stick, sprint);
        Assert.InRange(_horse.Pace, pace - 1.5, pace + 0.1);
        Assert.Single(_ride, r => r.Order.Jump);
    }

    [Fact]
    public void FromAStandItJumpsUpAndALittleForward()
    {
        Ride(Dt, Vector2.Zero, jump: true);
        Assert.True(_ride[^1].Order.Jump);
        Assert.Equal(Reins.HopSpeed, _ride[^1].Order.Speed);
        _airborne = true;
        Ride(0.8, Vector2.Zero);
        Assert.Equal(Reins.HopSpeed, _horse.Pace);
        _airborne = false;
        Ride(0.6, Vector2.Zero);
        Assert.Equal(0, _horse.Pace);
    }

    [Fact]
    public void AJumpThatDoesNotComeLeavesNothingBehind()
    {
        Ride(Dt, Vector2.Zero, jump: true);
        Ride(1.2, Vector2.Zero);
        Assert.Equal(0, _horse.Pace);
    }

    // ---------------------------------------------------------------------------------------------------------- trouble

    [Fact]
    public void KeysThatComeLateDoNotStutter()
    {
        Ride(2, Ahead, sprint: true);
        var from = _ride.Count;
        _late = true;
        Ride(0.3, Vector2.Zero);
        Assert.All(_ride.Skip(from), r => Assert.True(r.Speed > 11.5 && r.Order.Move != Vector2.Zero));
        // Gone for good: the rider has let go.
        Ride(2.5, Vector2.Zero);
        Assert.Equal(0, _horse.Pace);
    }

    [Fact]
    public void AWallTakesTheRun()
    {
        Ride(2, Ahead, sprint: true);
        _wall = true;
        Ride(1.5, Ahead, sprint: true);
        Assert.True(_horse.Pace < 3, $"{_horse.Pace:0.0} m/s");
    }

    [Fact]
    public void WhileItRearsItsLegsAreTaken()
    {
        Ride(1.5, new Vector2(0, 0.3f));
        _busy = true;
        Ride(1, AheadRight);
        Assert.Equal(0, _horse.Pace);
        Assert.Equal(0, _horse.Turn);
    }

    [Theory]
    [InlineData((int)RiderStance.Guards, 1f, 0f, true)]
    [InlineData((int)RiderStance.Guards, 0.97f, 0.24f, true)]
    [InlineData((int)RiderStance.Guards, 0.7f, 0.7f, false)]
    [InlineData((int)(RiderStance.Guards | RiderStance.Walks), 0.7f, 0.7f, true)]
    [InlineData((int)RiderStance.Aims, 1f, 0f, true)]
    [InlineData((int)RiderStance.Aims, 0.7f, 0.7f, false)]
    [InlineData((int)RiderStance.None, 1f, 0f, false)]
    public void BehindAShieldOrABowItStepsAside(int stance, float x, float y, bool aside)
    {
        _stance = (RiderStance)stance;
        Ride(1, new Vector2(x, y));
        var order = _ride[^1].Order;
        Assert.Equal(aside, order.Move.X > 0.5 && order.Look == Vector2.UnitY);
        if (aside) Assert.InRange(order.Speed, 1.5, Reins.Walk + 0.01);
    }

    /// <summary>The shield or the bow changes nothing about a horse that is ridden on: same pace, same turns, same lean, at every gait.</summary>
    [Theory]
    [InlineData((int)RiderStance.Guards, 0.3f, false)]
    [InlineData((int)RiderStance.Guards, 0.6f, false)]
    [InlineData((int)RiderStance.Guards, 1f, false)]
    [InlineData((int)RiderStance.Guards, 1f, true)]
    [InlineData((int)RiderStance.Aims, 0.6f, false)]
    [InlineData((int)RiderStance.Aims, 1f, false)]
    [InlineData((int)RiderStance.Aims, 1f, true)]
    [InlineData((int)(RiderStance.Guards | RiderStance.Aims), 1f, false)]
    public void ShieldAndBowDoNotTakeTheReins(int stance, float push, bool sprint)
    {
        var plain = new HandlingTests();
        _stance = (RiderStance)stance;
        foreach (var rider in new[] { this, plain })
        {
            rider.Ride(1.5, new Vector2(0, push), sprint);
            rider.Ride(1, new Vector2(push, push), sprint);
            rider.Ride(1, new Vector2(-push, push), sprint);
        }
        Assert.Equal(plain._ride, _ride);
        Assert.Equal(plain._horse.Bend, _horse.Bend);
        Assert.True(_ride.Max(r => r.Turn) > 40 && _ride.Min(r => r.Turn) < -40);
    }

    /// <summary>Let go of the pace at a gallop with the shield up, and only the side held: it turns while it runs out, and steps aside from a walk on.</summary>
    [Fact]
    public void AShieldAtAGallopIsNoReasonToSlide()
    {
        Ride(2, Ahead, sprint: true);
        _stance = RiderStance.Guards;
        var from = _ride.Count;
        Ride(2.5, Right);
        Assert.All(_ride.Skip(from).Where(r => r.Speed > Reins.Walk + 0.02), r => Assert.Equal(r.Order.Look, r.Order.Move));
        Assert.True(Vector2.Dot(_ride[^1].Order.Look, _ride[^1].Order.Move) < 0.01, "at the end it goes sideways");
    }

    /// <summary>In and out of a step to the side, and from one side to the other, its way and its speed never jump.</summary>
    [Fact]
    public void AStepAsideAndTheReinsGoOverIntoEachOther()
    {
        _stance = RiderStance.Guards;
        Ride(1, new Vector2(0, 0.3f));
        var from = _ride.Count;
        Ride(0.8, Right);
        Ride(0.8, new Vector2(-1, 0));
        Ride(0.8, new Vector2(0.3f, 0.3f));
        Ride(0.8, Right);
        Ride(0.4, Vector2.Zero);
        var ways = _ride.Skip(from - 1).Select(r => r.Order.Move * (float)r.Order.Speed).ToList();
        // Without the last foot that comes down: from there it stands.
        var hardest = ways.Zip(ways.Skip(1)).Where(w => w.Second != Vector2.Zero).Max(w => (w.Second - w.First).Length() / Dt);
        Assert.True(hardest < 60, $"its way changes by {hardest:0} m/s² at most");
        Assert.True(_ride.Skip(from).Any(r => r.Order.Move.X > 0.95) && _ride.Skip(from).Any(r => r.Order.Move.X < -0.95));
    }

    [Fact]
    public void BeforeAnybodyKnowsWhereItFacesItStands()
    {
        _horse.Take(null, 0, _step);
        Assert.Equal(default, _horse.Step(new HandlingStep(Dt, default, 0, null, null, false, false)));
        _horse.Step(new HandlingStep(Dt, default, 0, null, 77, false, false));
        Assert.Equal(77, _horse.Heading, 1e-6);
    }

    [Theory]
    [InlineData((int)RiderStance.Guards)]
    [InlineData((int)RiderStance.Aims)]
    public void AMovePaceLimitCapsSteppingAsideAndSlowsItDown(int stance)
    {
        _stance = (RiderStance)stance;
        Ride(1.5, Right, most: 0.75);
        Assert.All(_ride, r => Assert.True(r.Order.Speed <= 0.75 + 0.02, $"{r.Order.Speed:0.00} m/s"));
        Assert.Equal(0.75, _horse.Pace, 0.02);
        Assert.True(_ride[^1].Order.Move.X > 0.99);

        Ride(1.5, Right);
        Assert.Equal(Reins.Walk, _horse.Pace, 0.05);
        Ride(1.5, Right, most: 0.75);
        Assert.Equal(0.75, _horse.Pace, 0.02);
        Assert.Equal(0.75, _ride[^1].Order.Speed, 0.02);
    }

    [Fact]
    public void AMovePaceLimitCapsBackingUp()
    {
        Ride(1.5, Back, most: 0.75);
        Assert.All(_ride, r => Assert.True(Math.Abs(r.Speed) <= 0.75 + 0.02, $"{r.Speed:0.00} m/s"));
        Assert.Equal(-0.75, _horse.Pace, 0.02);
    }

    [Theory]
    [InlineData("horse")]
    [InlineData("croc")]
    public void AMovePaceLimitCapsSwimmingAndSlowsASprintDown(string animal)
    {
        var reins = Mounts.Find(animal)!.Reins;
        var handling = new Handling(reins);
        ulong step = 10;
        double speed = 0, yaw = 0;
        handling.Take(0, 0, step);
        List<double> speeds = [];

        void Swim(double seconds, bool sprint, double? most)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                step++;
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
                    PlayerInputFields.Move | PlayerInputFields.Sprint, step, step, Ahead, Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
                var order = handling.Step(new HandlingStep(Dt, keys, RiderStance.None, speed, yaw, false, false, Water: reins.FloatsFrom + 1, Swims: true, Most: most));
                speeds.Add(order.Speed);
                (speed, yaw) = (order.Speed, handling.Heading);
            }
        }

        Swim(3, sprint: true, most: 1.3);
        Assert.All(speeds, s => Assert.True(s <= 1.3 + 0.02, $"{animal} went {s:0.00} m/s"));
        Assert.Equal(1.3, handling.Pace, 0.02);

        Swim(4, sprint: true, most: null);
        Assert.True(handling.Pace > 3.5, $"{animal} only reached {handling.Pace:0.00} m/s");

        var slowing = speeds.Count;
        Swim(6, sprint: true, most: 1.3);
        Assert.All(speeds.Skip(slowing).Zip(speeds.Skip(slowing + 1)), pair => Assert.True(pair.Second <= pair.First + 0.01));
        Assert.Equal(1.3, handling.Pace, 0.02);

        Swim(4, sprint: true, most: 0);
        Assert.Equal(0, handling.Pace, 0.02);
    }
}
