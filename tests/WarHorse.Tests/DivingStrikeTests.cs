// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeWorld : IStrikeWorld
{
    internal StrikeSight? AimAt;
    internal readonly List<AirEffect> Bursts = [];
    internal readonly List<(WorldPosition At, double Yaw)> BurstsAt = [];
    internal double WallAt = double.PositiveInfinity;
    internal bool MissingCells;
    public StrikeSight SightOf(EntityId rider, StrikeSight otherwise) => AimAt ?? otherwise;
    public void Burst(AirEffect effect, WorldPosition at, double yaw)
    {
        Bursts.Add(effect);
        BurstsAt.Add((at, yaw));
    }

    public Probe Room(in StrikeSweep sweep)
    {
        if (MissingCells) return Probe.Later;
        // In these scenes ground and wall height depend only on Z. Sample along the way and across the whole footprint.
        var (sin, cos) = Math.SinCos(Flying.Radians(sweep.Heading));
        var wide = Math.Abs(sin) * sweep.Half.X + Math.Abs(cos) * sweep.Half.Z;
        var n = Math.Max(1, (int)Math.Ceiling(sweep.From.DistanceTo(sweep.To) / 0.15));
        for (var step = 0; step <= n; ++step)
        {
            var y = double.Lerp(sweep.From.Y, sweep.To.Y, (double)step / n) - sweep.Half.Y;
            var z = double.Lerp(sweep.From.Z, sweep.To.Z, (double)step / n);
            if (z + wide >= WallAt) return Probe.No;
            for (var i = -16; i <= 16; ++i)
                if (Floor(new(0, 0, z + wide * i / 16)) >= y) return Probe.No;
        }
        return Probe.Yes;
    }
}

/// <summary>Seat, move keys, a flight read one step late and real flight orders. Measure before the game can push anyone back out.</summary>
public sealed class DivingStrikeTests(ITestOutputHelper output) : IDisposable
{
    private static readonly CharacterKey Owner = new(5, Guid.NewGuid());
    private static readonly EntityId Rider = new(16), Body = new(2048), Foe = new(3000), Other = new(3001);
    private readonly IDisposable _both = TwoMounts.Load();
    private readonly Moments _events = new();
    private readonly FakeWorld _world = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true, Level = 20 };
    private readonly HorseWind _wind = new(Mounts.Default.Gaits);
    private FakeSky _sky = null!;
    private SaddleCoordinator _saddle = null!;
    private Flight _flight = null!;
    private Mount Animal => Mounts.Of("gryphon-gold");
    private DivingStrike Strike => Animal.Strikes!;
    private double _dt = 1 / 30.0, _bodyLow = double.PositiveInfinity, _riderLow = double.PositiveInfinity;
    private ulong _step;
    private int _pushes;
    private Vector3 _look;
    private readonly List<string> _last = [];

    public void Dispose()
    {
        _events.Dispose();
        _both.Dispose();
    }

    private void Begin(double y = 22, double z = 36, double speed = 15, bool mark = true)
    {
        Assert.Empty(Mounts.Faults);
        _world.Rules.CrashHarm = true;
        _world.Rules.HorsesTire = true;
        _world.Characters[Rider] = Owner;
        _world.Places[Body] = _world.Places[Rider] = default;
        _world.SetHealth(Body, 500, 500);
        _sky = new(_world, Body) { Tells = true };
        _world.Sky = _sky;
        _saddle = new(_world, new SaddleCombatEngine(_world), null!) { WindOf = _ => _wind };
        _saddle.Offer(new HorseBody(Body, Owner, default, Animal.Coats[0].Key));
        _world.Press(Rider, Body);
        _world.SeatAll();
        for (var i = 0; i < 30; i++) Step();
        var ride = Assert.Single(_saddle.Rides);
        _flight = ride.Flight!;
        _world.Places[Body] = new(0, y, 0);
        Assert.True(_flight.TakesOver(new(_dt, default, false, _world.TransformOf(Body)!.Value), ride.Snapshot, 0, speed));
        _world.Places[Foe] = new(0, _world.Floor(new(0, 0, z)), z);
        _world.SetHealth(Foe, 500, 500);
        if (mark) _world.Enemies.Add(Foe);
        _look = Vector3.Normalize(new Vector3(0, (float)(_world.Places[Foe].Y + 1 - y - Animal.Headroom), (float)z));
        Step();
    }

    private void Step(bool? hold = false, bool press = false, float back = 0, float side = 0, bool sprint = false, PlayerInputButtons tap = 0)
    {
        ++_step;
        _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
            PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Jump | PlayerInputFields.Sneak | PlayerInputFields.Sprint,
            _step, _step, new(side, back), _look, (sprint ? PlayerInputButtons.Sprint : 0) | tap, tap, 0);
        if (_sky.Has) _sky.Step(_dt);
        else _world.Obey(Body, _dt);
        if (press) _saddle.AsksMove(Rider, 1);
        if (hold is { } said) _saddle.HoldsMove(Rider, said ? 1 : 0);
        _saddle.Tick(new SaddleTick(_step, _dt));
        _wind.EndStep(_dt, WindRules.Of(_world.Rules));
        _world.StepMoves();
        if (!_sky.Has || _sky.Orders.Count == 0) return;
        if (_flight.Pushes.Push == AirPush.Hits) ++_pushes;
        Assert.Equal(0, _flight.Crash);
        var order = _sky.Orders[^1];
        var actual = StrikeRoom.After(_sky.Now, order.Velocity, SaddleTick.Moved(_dt));
        var facing = order.Attitude ?? Quaternion.Identity;
        // Tip of each forefoot, both hind feet, and the rider at their boots in the mount's own frame.
        foreach (float x in new[] { -0.5f, 0.5f })
            foreach (float z in new[] { -1.5f, 1.7f })
                _bodyLow = Math.Min(_bodyLow, Above(new(x, 0, z)));
        _riderLow = Math.Min(_riderLow, Above(Animal.Times.Seat.Position));
        _last.Add($"{_flight.Look} {_sky.Now.Y:F2}/{_sky.Now.Z:F2} -> {order.Velocity.Y:F2}m/s {_flight.PullOut}");
        double Above(Vector3 point)
        {
            var there = StrikeRoom.After(actual, Vector3.Transform(point, facing), 1);
            return there.Y - _world.Floor(there);
        }
    }

    private string Trace => string.Join(" | ", _last.TakeLast(35));

    private void Fly(double after = 0.18, bool back = false, double runs = 0, float side = 0)
    {
        var before = _wind.Share;
        Step(true, true);
        Assert.True(_flight.Striking);
        Assert.Equal(before - Strike.Move.Stamina, _wind.Share, 4);
        var since = double.NaN;
        for (var i = 0; i < 400 && _flight.Striking; ++i)
        {
            if (_flight.PullOut && double.IsNaN(since)) since = 0;
            since += SaddleTick.Moved(_dt);
            var pull = after < 0 || since >= after;
            var at = _world.Places[Foe];
            _world.Places[Foe] = at with { X = at.X + runs * SaddleTick.Moved(_dt) };
            Step(!pull || back, back: pull && back ? -1 : 0, side: side, sprint: pull && back && runs > 0);
            Assert.False(_flight.Catching);
        }
        output.WriteLine($"Minimum clearance, m: body {_bodyLow:F3}, boots {_riderLow:F3}. {Trace}");
        Assert.False(_flight.Striking, Trace);
        Assert.Equal(FlightPart.Flies, _flight.Part);
        Assert.Equal(-1, _sky.Struck);
        Assert.True(_bodyLow > 0.25 && _riderLow > 1, $"Body {_bodyLow:F3}, boots {_riderLow:F3}. {Trace}");
        Assert.Single(_saddle.Rides);
        Assert.Equal(1, _world.SolidsAsked);
        // A hit costs the whole wait. After a dive that came to nothing the next one is there sooner, and the rider's keys say so.
        Assert.Equal(_world.Strikes.Count > 0 ? [Strike.Move.Blow.Cooldown] : [Strike.Move.Blow.Cooldown, 3], _world.Waits.Select(wait => Math.Round(wait.Seconds, 6)));
    }

    [Theory]
    [InlineData(60, 0, false)]
    [InlineData(30, 3, true)]
    [InlineData(20, -4, false)]
    [InlineData(10, 2, false)]
    public void AReleaseOrBackRakesAMovingFoeThenClimbsWithTheSpeedItEarned(int ticks, double runs, bool back)
    {
        _dt = 1.0 / ticks;
        Begin();
        Fly(back: back, runs: runs);
        Assert.True(_world.Strikes.Count == 1, Trace);
        var hit = Assert.Single(_world.Strikes);
        Assert.Equal((Foe, Rider, HitReaction.ThrowIntoAir, Strike.Move.Blow.PushBack), (hit.Target, hit.Attacker, hit.Reaction, hit.Push));
        Assert.Equal(1, _pushes);
        Assert.Equal(Strike.Burst, Assert.Single(_world.Bursts));
        var speed = Assert.Single(_events.Blows).Speed;
        Assert.True(speed > 15);
        Assert.Equal(Balance.Damage(Strike.Move.Blow with { Strength = Strike.Strength(speed) }, 20, 1), hit.Amount);
        Assert.Contains(_sky.Orders, order => order.Velocity == default);
        Assert.True(_flight.Wings.Speed > speed * 0.7 && _flight.Wings.Up > 2);
        Step(true, true);
        Assert.False(_flight.Striking);
        Assert.Single(_world.Waits);
    }

    [Fact]
    public void LockedAndCloseEnemiesReceiveOneBlowEachAndAHeavyOneStaysOnTheGround()
    {
        Begin();
        _world.AimAt = new(default, Vector3.UnitX, Foe);
        _world.Unthrowable.Add(Foe);
        _world.Enemies.Add(Other);
        _world.Places[Other] = _world.Places[Foe] with { X = 1 };
        Fly();
        Assert.Equal(2, _world.Strikes.Count);
        var big = Assert.Single(_world.Strikes, hit => hit.Target == Foe);
        Assert.Equal((HitReaction.Heavy, (byte)0), (big.Reaction, big.Push));
        Assert.Single(_world.Strikes, hit => hit.Target == Other);
        Assert.Equal(1, _pushes);
    }

    [Theory]
    [InlineData("early")]
    [InlineData("late")]
    [InlineData("steer")]
    [InlineData("plain")]
    [InlineData("tree")]
    [InlineData("wall")]
    [InlineData("missing")]
    public void MissesAndObstacles(string why)
    {
        Begin(mark: why != "plain");
        if (why == "tree")
        {
            _sky.Ball(0, 6, 33, 3);
            _world.Solids.Add(new("tree", new(-3, 3, 30), new(3, 9, 36)));
        }
        if (why == "wall") _sky.Wall(0, _world.WallAt = 35, 180);
        _world.MissingCells = why == "missing";
        Fly(why is "early" or "plain" ? -1 : why == "late" ? double.PositiveInfinity : 0.18, side: why == "steer" ? -1 : 0);
        Assert.Empty(_world.Strikes);
        Assert.Empty(_world.Bursts);
        Assert.Equal(0, _pushes);
        if (why is "early" or "plain") Assert.True(_flight.Wings.Up > 0);
        else if (why != "steer") Assert.Equal(0, _flight.Wings.Speed);
    }

    [Theory]
    [InlineData(0.15, 0, 15)]
    [InlineData(0.12, 5, 21)]
    [InlineData(0, 6, 29)]
    [InlineData(0, 0, 36)]
    public void ATargetOnUnevenGroundOrInAHollow(double slope, double depth, double speed)
    {
        _world.Floor = p => slope * p.Z + 0.25 * Math.Sin(p.Z) - depth * Math.Exp(-Math.Pow((p.Z - 40) / 13, 2));
        Begin(24, 40, speed);
        Fly();
        Assert.True(_world.Strikes.Count == 1, Trace);
    }

    [Fact]
    public void TheDiveWaitsForTheFirstWordOfTheHeldKey()
    {
        Begin(40);
        Step(null, true);
        for (var i = 0; i < 8; ++i) Step(null);
        Assert.True(_flight.Striking && _flight.Wings.Up < -5, Trace);
        for (var i = 0; i < 3; ++i) Step(true);
        Assert.True(_flight.Striking && _flight.Look is AirLook.Tuck or AirLook.Stoop, Trace);
    }

    [Fact]
    public void ADiveThatHitNothingIsThereAgainAfterThreeSeconds()
    {
        Begin(40, mark: false);
        Step(true, true);
        for (var i = 0; i < 6; ++i) Step(true);
        while (_flight.Striking) Step();
        var told = _world.Waits[^1].Seconds;
        Assert.Equal(3, told, 6);
        var opened = _step;
        for (var i = 0; i < 200 && !_flight.Striking; ++i) Step(true, true);
        Assert.InRange((_step - opened) * _dt, told - Strike.Climb - _dt, told);
        Assert.Equal(3, _world.Waits.Count);
    }

    [Fact]
    public void WithoutAMarkItDivesAndClimbsPastANewFoeWithoutRaking()
    {
        Begin(mark: false);
        Step(true, true);
        for (var i = 0; i < 24; ++i) Step(true);
        Assert.True(_flight.Wings.Up < -5);
        var speed = _flight.Wings.Speed;
        _world.Enemies.Add(Foe);
        _world.Places[Foe] = _sky.Now with { Y = _sky.Now.Y - 1, Z = _sky.Now.Z + 1.5 };
        for (var i = 0; i < 35 && _flight.Striking; ++i) Step();
        Assert.True(_flight.Wings.Up > 2 && _flight.Wings.Speed > speed * 0.7);
        Assert.Empty(_world.Strikes);
        Assert.Equal(1, _world.Searched);
    }

    [Fact]
    public void TheHudAndBothBodiesShowTheFourClipsWhenMade()
    {
        var draft = JsonNode.Parse(TwoMounts.Text("gryphon"))!;
        foreach (var (clip, seconds) in new[] { ("strike_in", 0.6), ("strike", 1.2), ("strike_hit", 0.7), ("strike_out", 1.2) }) draft["made"]!["seconds"]![clip] = seconds;
        using var clips = Mounts.With("gryphon", draft.ToJsonString());
        Begin();
        var riding = Assert.Single(_saddle.Rides);
        var hud = MountainHud.Of(riding, _world.Rules);
        var key = Assert.Single(MountMoveModel.RowFor(Animal, hud));
        Assert.True(key.Hold && key.AlsoPress);
        Assert.Equal("move/strike", key.Key);
        Step(true, true);
        for (var i = 0; i < 120 && !_flight.PullOut; i++) Step(true);
        Assert.Equal(MountainCue.PullOut, MountainHud.Of(riding, _world.Rules).Cue);
        for (var i = 0; i < 80 && _flight.Striking; i++) Step();
        Assert.Single(_world.Strikes);
        foreach (var clip in new[] { Strike.Fold!, Strike.Dive!, Strike.Hit!, Strike.Out! })
        {
            Assert.Contains(_sky.Pictures, picture => picture.State == clip.State && picture.Seat == "saddle_air_" + clip.Clip);
            Assert.NotNull(Strike.Shown(clip.State));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItCannotHitThroughCoverOrHandTheBlowToALateArrival(bool gone)
    {
        Begin();
        Step(true, true);
        for (var i = 0; i < 100 && !_flight.PullOut; ++i) Step(true);
        Assert.True(_flight.PullOut);
        _world.Enemies.Add(Other);
        _world.Places[Other] = _world.Places[Foe];
        if (gone) _world.Gone.Add(Foe);
        else _world.Sight = (_, _) => Probe.No;
        for (var i = 0; i < 60 && _flight.Striking; ++i) Step();
        Assert.Empty(_world.Strikes);
        Assert.Empty(_world.Bursts);
    }

    [Theory]
    [InlineData(18, 15)]
    [InlineData(32, 28)]
    [InlineData(42, 38)]
    public void HoldAllTheWayDownThenLetTheWingsTakeOver(double altitude, double speed)
    {
        Begin(altitude, 36, speed);
        Fly(double.PositiveInfinity);
        Assert.True(_flight.Wings.Speed == 0 && _sky.Now.Y > 1, Trace);
        // The wings take the speed out over the ground. It doesn't stand still from one step to the next.
        for (var i = 1; i < _sky.Orders.Count; ++i)
        {
            var (before, now) = (_sky.Orders[i - 1].Velocity.Z, _sky.Orders[i].Velocity.Z);
            Assert.True(before - now < 7, $"{before:F1} to {now:F1} m/s in one step. {Trace}");
        }
        _look = Vector3.UnitZ;
        for (var i = 0; i < 15; ++i) Step();
        Assert.True(_bodyLow > 0 && _riderLow > 0, Trace);
        Assert.Empty(_world.Strikes);
    }

    [Theory]
    [InlineData("sneak")]
    [InlineData("command")]
    public void WhoeverWantsToLandInADiveIsCaughtByTheWingsFirst(string how)
    {
        Begin(60);
        _world.CanMoveRiders = true;
        Step(true, true);
        for (var i = 0; i < 20; ++i) Step(true);
        Assert.True(_flight.Striking && _flight.Wings.Up < -5, Trace);
        if (how == "sneak") Step(true, tap: PlayerInputButtons.Sneak);
        else Assert.True(_saddle.Dismount(Rider).Ok);
        for (var i = 0; i < 90; ++i)
        {
            var before = _sky.Orders[^1].Velocity;
            Step(true);
            Assert.True((_sky.Orders[^1].Velocity - before).Length() < 7, $"{before} to {_sky.Orders[^1].Velocity}. {Trace}");
        }
        Assert.False(_flight.Striking);
        Assert.Equal(FlightPart.ComesDown, _flight.Part);
        Assert.Empty(_world.Strikes);
    }

    [Fact]
    public void AWallAtItsBackLeavesNoPathThroughTheFoe()
    {
        Begin();
        _sky.Wall(0, _world.WallAt = _world.Places[Foe].Z + 0.3, 180);
        Fly();
        Assert.True(_sky.Now.Z + Strike.Half.Z < _world.WallAt, Trace);
        Assert.Equal(0, _flight.Wings.Speed);
    }

    [Fact]
    public void ASteeperRunPaysOnlyUpToFullSpeed()
    {
        Assert.Equal(0.60, Strike.Strength(0), 3);
        Assert.Equal(1.15, Strike.Strength(18), 3);
        Assert.Equal(1.70, Strike.Strength(36), 3);
        Assert.Equal(Strike.Strength(36), Strike.Strength(50));
    }

    [Fact]
    public void DisabledOrSpentCannotStart()
    {
        Begin();
        _world.Rules.DivingStrike = false;
        Step(true, true);
        Assert.False(_flight.Striking);
        _world.Rules.DivingStrike = true;
        _wind.Spend(1, WindRules.Of(_world.Rules));
        Step(true, true);
        Assert.False(_flight.Striking);
        Assert.Empty(_world.Waits);
    }
}
