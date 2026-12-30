// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A whole ride on a horse whose body does what it is told: what it shows, what its rider does with it, and that nothing stops it.</summary>
public sealed class RidingTests : IDisposable
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Horse = new(2048);

    private readonly FakeWorld _world = new() { SeatBody = Horse, CanDrive = true };
    private readonly SaddleCoordinator _saddle;
    private readonly Moments _moments = new();
    private readonly List<double> _speeds = [];
    private ulong _step;

    public RidingTests()
    {
        _world.Characters[Rider] = Owner;
        _world.Places[Horse] = new(0, 0, 0);
        _world.SetHealth(Horse, 500, 500);
        _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!);
        _saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default));
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Go(0.1);
    }

    public void Dispose() => _moments.Dispose();

    private FakeView View => _world.Views[^1];

    [Fact]
    public void TheViewGetsTheLegsOfThisStepAndJustOneLanding()
    {
        Go(3, 1, sprint: true);
        Assert.True(View.Ground is { Pace: > 10, Stride: not null, Landed: false });
        var landings = 0;
        for (var i = 0; i < 120; i++)
        {
            Go(Dt, 1, press: i == 0 ? PlayerInputButtons.Jump : 0, sprint: true);
            if (View.Shown[^1].Gait == HorseGait.Airborne) Assert.Null(View.Ground?.Stride);
            if (View.Ground is not { Landed: true }) continue;
            Assert.Equal(RiderAct.LandRunning, View.Shown[^1].Act);
            landings++;
        }
        Assert.Equal(1, landings);
        _world.Afloat.Add(Horse);
        Go(0.25);
        Assert.Null(View.Ground);
    }

    private void Go(double seconds, float forward = 0, float side = 0, PlayerInputButtons press = 0, bool sprint = false)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
        {
            var pressed = i == 0 ? press : 0;
            _step++;
            _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                new Vector2(side, forward), Vector3.UnitZ, pressed | (sprint ? PlayerInputButtons.Sprint : 0), pressed, 0);
            var before = _world.Places[Horse];
            _world.Obey(Horse, Dt);
            var after = _world.Places[Horse];
            _speeds.Add(double.Hypot(after.X - before.X, after.Z - before.Z) / Dt);
            _saddle.Tick(new SaddleTick(_step, Dt));
            _world.StepMoves();
        }
    }

    [Fact]
    public void ItComesUpThroughItsGaitsAndRunsOutThroughThem()
    {
        Go(2.5, 1, sprint: true);
        Go(3);
        Assert.Equal([Legs.Stand, Legs.Walk, Legs.Trot, Legs.Canter, Legs.Gallop, Legs.Canter, Legs.Trot, Legs.Walk, Legs.Stand], _world.Shows);
        Assert.Equal(["Mounted", "Walk", "Trot", "Canter", "Gallop", "Canter", "Trot", "Walk", "Standing"], _moments.Names);
        Assert.DoesNotContain(View.Shown, s => s.Act != RiderAct.None);
    }

    /// <summary>A clip played on the body takes its legs: the horse would stand still until it is over.</summary>
    [Fact]
    public void NothingARunningHorseDoesIsPlayedOnItsBody()
    {
        Go(2, 1, sprint: true);
        Go(1.5, 1, press: PlayerInputButtons.Jump, sprint: true);
        Go(1.5, -1);
        Go(1.5, press: PlayerInputButtons.Jump);
        Assert.Contains("Jumped", _moments.Names);
        Assert.Contains(Legs.Stop, _world.Shows);
        Assert.Empty(_world.Clips);
        Assert.Empty(_world.Manners);
    }

    [Theory]
    [InlineData(true, 11.5, true)]
    [InlineData(false, 7.2, true)]
    [InlineData(true, 11.5, false)]
    [InlineData(false, 7.2, false)]
    public void AJumpKeepsItsSpeedAndLandsInItsStride(bool sprint, double speed, bool knowsFeet)
    {
        _world.KnowsFeet = knowsFeet;
        var (gait, seen) = sprint ? (Legs.Gallop, HorseGait.Gallop) : (Legs.Canter, HorseGait.Canter);
        Go(2.5, 1, sprint: sprint);
        var from = _speeds.Count;
        Go(2, 1, press: PlayerInputButtons.Jump, sprint: sprint);
        // The game takes the speed away in the step of the take-off; it is back in the next.
        Assert.True(_speeds.Skip(from).Count(v => v < speed) <= 1, string.Join(" ", _speeds.Skip(from).Select(v => $"{v:0.0}")));
        Assert.Equal([gait, Legs.Leap, Legs.LandRunning, gait], _world.Shows.TakeLast(4));
        Assert.Equal(["Jumped", "Airborne", "Landed"], _moments.Names.SkipWhile(n => n != "Jumped").Take(3));
        Assert.Contains(View.Shown, s => s == (seen, RiderAct.LandRunning));
        Assert.Equal(RiderAct.None, View.Shown[^1].Act);
    }

    [Fact]
    public void AJumpFromAStandGoesUpAndALittleForward()
    {
        Go(2, press: PlayerInputButtons.Jump);
        Assert.InRange(_world.Places[Horse].Z, 1, 3.5);
        Assert.Contains(Legs.Hop, _world.Shows);
        Assert.Contains(Legs.Land, _world.Shows);
        Assert.Equal(Legs.Stand, _world.Shows[^1]);
        Assert.Contains(View.Shown, s => s.Act == RiderAct.Land);
    }

    /// <summary>The faster it goes the farther it jumps.</summary>
    [Fact]
    public void ItJumpsFartherTheFasterItGoes()
    {
        double Metres(float stick, bool sprint)
        {
            Go(3, stick, sprint: sprint);
            var from = _world.Places[Horse];
            Go(1 / 60.0, stick, press: PlayerInputButtons.Jump, sprint: sprint);
            while (!_moments.Names.TakeLast(2).Contains("Landed")) Go(1 / 60.0, stick, sprint: sprint);
            var metres = _world.Places[Horse].Z - from.Z;
            _moments.Names.Clear();
            Go(1, stick, sprint: sprint);
            return metres;
        }
        var walk = Metres(0.3f, false);
        var trot = Metres(0.6f, false);
        var canter = Metres(1, false);
        var gallop = Metres(1, true);
        Assert.True(walk < trot && trot < canter && canter < gallop, $"{walk:0.0} {trot:0.0} {canter:0.0} {gallop:0.0}");
        Assert.InRange(gallop, 8, 11);
    }

    /// <summary>Back pulled at a gallop: it sits back while it still slides, not once it stands, and only then.</summary>
    [Fact]
    public void TheHardStopIsSeenWhileItStillGoes()
    {
        Go(2.5, 1, sprint: true);
        Go(0.9, -1);
        var from = View.Shown.FindIndex(s => s.Act == RiderAct.Brake);
        Assert.True(_speeds[from] > 9, $"{_speeds[from]:0.0} m/s when it begins");
        Assert.Single(_world.Shows, l => l == Legs.Stop);
        Go(1);
        Assert.Equal([Legs.Stop, Legs.Stand], _world.Shows.SkipWhile(l => l != Legs.Stop).Take(2));
    }

    /// <summary>A canter ends in a few metres: the long slide of a gallop's stop would be shown on a horse that stands.</summary>
    [Fact]
    public void FromACanterTheStopIsShorter()
    {
        Go(2.5, 1);
        Go(2, -1);
        Assert.Contains(Legs.StopShort, _world.Shows);
        Assert.DoesNotContain(Legs.Stop, _world.Shows);
        Assert.Contains(View.Shown, s => s.Act == RiderAct.BrakeShort);
    }

    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.6f)]
    public void FromAWalkOrATrotItJustStops(float stick)
    {
        Go(2, stick);
        Go(0.6, -1);
        Go(1);
        Assert.DoesNotContain(Legs.Stop, _world.Shows);
        Assert.Equal(Legs.Stand, _world.Shows[^1]);
    }

    [Fact]
    public void RiddenOnInTheMiddleOfAStopItGoes()
    {
        Go(2.5, 1, sprint: true);
        Go(0.4, -1);
        Assert.Equal(Legs.Stop, _world.Shows[^1]);
        Go(0.1, 1);
        Assert.NotEqual(Legs.Stop, _world.Shows[^1]);
    }

    [Fact]
    public void ItStepsRoundWhereItStands()
    {
        Go(1, side: 1);
        Assert.Contains(Legs.TurnRight, _world.Shows);
        Go(0.5);
        Go(1, side: -1);
        Assert.Contains(Legs.TurnLeft, _world.Shows);
        Go(1);
        Assert.Equal(Legs.Stand, _world.Shows[^1]);
        Assert.DoesNotContain("Walk", _moments.Names);
    }

    /// <summary>The rider wants to get off at a gallop: it is pulled up like by its reins, and held still only once it stands.</summary>
    [Fact]
    public void ItIsPulledUpBeforeItsRiderGetsOff()
    {
        _world.CanMoveRiders = true;
        Go(2.5, 1, sprint: true);
        var from = _speeds.Count;
        Go(0.5, 1, press: PlayerInputButtons.Sneak, sprint: true);
        Assert.Equal(0, _world.HeldStill);
        Assert.True(_speeds.Skip(from).Zip(_speeds.Skip(from + 1), (a, b) => (a - b) / Dt).Max() < 25, "no step of it is a jolt");
        Go(1, 1, sprint: true);
        Assert.True(_world.HeldStill > 0);
        Assert.Equal(RidePhase.Leaving, _saddle.Rides.Single().Phase);
    }

    /// <summary>Kiln fetches a piece of the world with the first question about it and has no ground there until then. That is waited for, and they get down as ever.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(6, true)]
    [InlineData(60, false)]
    public void WhereTheGroundIsStillLoadedTheyGetDownAStepOrTwoLater(int steps, bool down)
    {
        _world.CanMoveRiders = true;
        Go(0.5);
        _world.Loads = true;
        Go(Dt, press: PlayerInputButtons.Sneak);
        for (var i = 1; i < steps && _saddle.RideCount == 1; i++) Go(Dt);
        Assert.Equal(down, _saddle.RideCount == 1);
        _world.Loads = false;
        if (!down) return;
        Go(3 * Dt);
        Assert.Equal(RidePhase.Leaving, _saddle.Rides.Single().Phase);
    }

    /// <summary>The rider wants to get off while backing up: it comes to a stand and lets them down normally instead of timing out.</summary>
    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void BackingUpItStopsBeforeItsRiderGetsOff(float forward)
    {
        _world.CanMoveRiders = true;
        Go(1.5, -1);
        Assert.True(_speeds[^1] > 1.2, $"{_speeds[^1]:0.0} m/s");
        Go(Dt, forward, press: PlayerInputButtons.Sneak);
        Assert.Equal(RidePhase.Stopping, _saddle.Rides.Single().Phase);
        var waited = 0.0;
        while (_saddle.RideCount == 1 && _saddle.Rides.Single().Phase == RidePhase.Stopping && waited < MountTimes.LongestStop)
        {
            Go(Dt, forward);
            waited += Dt;
        }
        Assert.Equal(1, _saddle.RideCount);
        Assert.Equal(RidePhase.Leaving, _saddle.Rides.Single().Phase);
        Assert.True(waited < MountTimes.LongestStop - 0.1, $"took {waited:0.00} s to stop");
        Assert.True(_world.HeldStill > 0);
        Assert.True(_speeds[^1] < Ride.Stands, $"still going {_speeds[^1]:0.00} m/s");
    }

    /// <summary>The rider wants to get off in a turn: the horse leans on until it has slowed down, and its rider with it.</summary>
    [Fact]
    public void ARiderWhoGetsOffInATurnStaysInTheSaddleUntilTheHorseStandsStraight()
    {
        _world.CanMoveRiders = true;
        Go(3, 1, side: 1);
        Assert.True(Aside() > 0.05f);
        Go(1 / 60.0, 1, side: 1, press: PlayerInputButtons.Sneak);
        Assert.Equal(RidePhase.Stopping, _saddle.Rides.Single().Phase);
        // As fast as the horse's own back goes straight in the stop, and never back out again.
        List<float> aside = [Aside()];
        while (_saddle.Rides.Single().Phase == RidePhase.Stopping)
        {
            Go(1 / 60.0, 1, side: 1);
            aside.Add(Aside());
        }
        Assert.True(aside[1] > aside[0] / 2, $"{aside[0]} {aside[1]}");
        Assert.All(aside.Zip(aside.Skip(1)), two => Assert.True(two.Second <= two.First + 0.001f, $"{two}"));
        Assert.True(aside[^1] < 0.01f, $"{aside[^1]}");

        float Aside() => (_world.Riding[Rider].Position - SaddlePolicy.SaddleOffset.Position).Length();
    }

    [Fact]
    public void AfterTheRideItsLegsAreItsOwn()
    {
        Go(1, 1);
        _saddle.Reset();
        Assert.Contains(Horse, _world.Freed);
    }
}
