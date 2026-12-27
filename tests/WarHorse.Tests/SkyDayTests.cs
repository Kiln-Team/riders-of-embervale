// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The day of a wild one with wings that nobody sits on (src/Wild/Air/SkyDay.cs): round over its height, down to graze, off to another one when it is frightened, and home again. It flies as under a rider.</summary>
public sealed class SkyDayTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Wings = new(40);

    private readonly IDisposable _lives = WildWings.Lives();
    private readonly FakeWorld _world = new() { CanDrive = true, SeatBody = Wings, KnowsFeet = true };
    private readonly FakeSky _sky;
    private readonly List<string> _says = [];
    private readonly List<SkySeen> _people = [];
    private Func<WorldPosition, Probe> _stands = static _ => Probe.Yes;
    private SkyDay _day = null!;
    private Flat? _scare;
    private double _time;

    public SkyDayTests()
    {
        _world.Sky = _sky = new FakeSky(_world, Wings) { Tells = true };
        _world.GroundAt = above => (Probe.Yes, above with { Y = _world.Floor(above) });
    }

    public void Dispose() => _lives.Dispose();

    private static SkyLife Life => WildWings.Life.Soars!;
    private WorldPosition At => _world.Places[Wings];
    private double Under => At.Y - _world.Floor(At);

    /// <summary>It lives in the middle of the world, on a hill of that height.</summary>
    private void Lives(ulong seed = 1, double hill = 0)
    {
        if (hill > 0) _world.Floor = at => hill * Math.Exp(-(at.X * at.X + at.Z * at.Z) / (2 * 60.0 * 60));
        _world.Places[Wings] = new(0, _world.Floor(default), 0);
        _day = new SkyDay(_sky, _world, new HorseBody(Wings, CharacterKey.None, default, WildWings.Coat, WasWild: true), Life, _world.Places[Wings], _world.Places[Wings], new WildDice(seed),
            (Flat at, double from, out double y) =>
            {
                var (found, ground) = _world.Ground(new(at.X, from, at.Z), SkyNumbers.LooksDown);
                y = ground.Y;
                return found;
            }, _world.Clear, at => _stands(at), _says.Add);
    }

    private void Runs(double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Dt)
        {
            each?.Invoke();
            _day.Step(Dt, _world.TransformOf(Wings)!.Value, new(_people, Scare: _scare));
            _scare = null;
            if (_sky.Has) _sky.Step(Dt);
            _time += Dt;
        }
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most; t += Dt)
        {
            if (done()) return true;
            Runs(Dt, each);
        }
        return done();
    }

    /// <summary>Somebody stands there, or goes about.</summary>
    private void Comes(double x, double z, double noise = 0)
    {
        _people.Clear();
        _people.Add(new(new(x, _world.Floor(new(x, 0, z)), z), noise));
    }

    private string Notes => string.Join("\n", _says.Concat(_world.Notes.TakeLast(30)));

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    public void AsSoonAsItIsThereItGoesUpAndCirclesCalmlyOverItsHeight(ulong seed)
    {
        Lives(seed, hill: 40);
        Comes(135, 0);
        Assert.True(Until(() => _day.Aloft, 1), Notes);
        Runs(18);
        var (lowest, highest, nearest, farthest, fastest) = (double.MaxValue, 0.0, double.MaxValue, 0.0, 0.0);
        HashSet<AirLook> looks = [];
        Runs(25, () =>
        {
            Assert.True(_day.Circles);
            (lowest, highest) = (Math.Min(lowest, Under), Math.Max(highest, At.Y));
            var far = Flat.Of(At).To(new(135 - Life.Beside, 0));
            (nearest, farthest, fastest) = (Math.Min(nearest, far), Math.Max(farthest, far), Math.Max(fastest, _day.Flight.Wings.Speed));
            looks.Add(_day.Flight.Look);
        });
        Assert.True(lowest > SkyNumbers.KeepsOver, $"{lowest:0} m over the ground");
        Assert.InRange(highest, 40, 110);
        // They see the whole of its circle: nothing is drawn farther off than 98 m along the ground.
        Assert.InRange(farthest, 30, 98 - Life.Beside + 15);
        Assert.True(fastest < 22, $"{fastest:0} m/s");
        Assert.Contains(AirLook.Glide, looks);
        Assert.True(looks.Overlaps([AirLook.Flap, AirLook.SurgeUp]), string.Join(", ", looks));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    public void ItComesDownForWhoeverStandsThereQuietlyAndGrazesNotRightBeforeThem(ulong seed)
    {
        Lives(seed, hill: 40);
        Comes(120, 0);
        Runs(25);
        Comes(20, 10, WildNumbers.Sneaking);
        Assert.True(Until(() => !_day.Aloft, 45), $"it never comes down\n{Notes}");
        Assert.InRange(Flat.Of(At).To(_people[0].Flat), 16, 60);
        Assert.InRange(Flat.Of(At).To(default), 0, SkyNumbers.AtHome);
        Assert.False(_day.Away);
        // It stays as long as they are there.
        Runs(400, () => Assert.False(_day.Aloft));
        // Alone it goes up again.
        _people.Clear();
        Assert.True(Until(() => _day.Aloft, 5), Notes);
    }

    [Fact]
    public void ItDoesNotComeDownToSomebodyWhoRunsAboutThere()
    {
        Lives(hill: 40);
        Comes(20, 10, WildNumbers.Sprinting);
        _people.Clear();
        Runs(20);
        Comes(20, 10, WildNumbers.Sprinting);
        Runs(150, () => Assert.True(_day.Aloft));
        Comes(20, 10);
        Assert.True(Until(() => !_day.Aloft, 45), Notes);
    }

    [Fact]
    public void WhereSomebodyIsBesideItAlreadyItStaysOnTheGround()
    {
        Lives();
        Comes(30, 0);
        Runs(60, () => Assert.False(_day.Aloft));
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    [InlineData(6UL)]
    public void FrightenedItFliesToAnotherHeightAndHomeAfterAWhile(ulong seed)
    {
        // Another hill beside its own.
        _world.Floor = at => 40 * Math.Exp(-(at.X * at.X + at.Z * at.Z) / 7200) + 30 * Math.Exp(-((at.X + 70) * (at.X + 70) + (at.Z - 45) * (at.Z - 45)) / 4000);
        Lives(seed);
        Comes(10, 0);
        Runs(3);
        Assert.False(_day.Aloft);
        _scare = _people[0].Flat;
        Runs(Dt);
        Assert.True(_day.Aloft);
        WorldPosition? to = null;
        Assert.True(Until(() => _day.Fled(out to), 5), Notes);
        Assert.NotNull(to);
        Assert.False(_day.Fled(out _));
        // On top of the other one, or as near to it as it looked.
        Assert.True(to.Value.Y > 24, $"{to}: {to.Value.Y:0} m high");
        Assert.InRange(Flat.Of(to.Value).To(new(10, 0)), Life.FleesLeast, Life.FleesMost);
        var took = _time;
        Assert.True(Until(() => !_day.Aloft, 60), $"it never comes down\n{Notes}");
        Assert.InRange(_time - took, 5, 50);
        Assert.InRange(Flat.Of(At).To(Flat.Of(to.Value)), 0, 8);
        Assert.True(_day.Away);
        // As long as somebody is near it stays there; then it flies home.
        Comes(At.X + 15, At.Z);
        Runs(Life.HomeAfter + 20, () => Assert.False(_day.Aloft));
        _people.Clear();
        Assert.False(Until(() => _day.Aloft, Life.HomeAfter - 5));
        Assert.True(Until(() => _day.Aloft, 10));
        Assert.True(Until(() => !_day.Aloft, 160), Notes);
        Assert.False(_day.Away);
    }

    [Fact]
    public void WithNoOtherPlaceItCirclesAndComesBack()
    {
        _stands = at => Flat.Of(at).To(default) < 40 ? Probe.Yes : Probe.No;
        Lives();
        Comes(5, 0);
        Runs(1);
        _scare = _people[0].Flat;
        WorldPosition? to = default(WorldPosition);
        Assert.True(Until(() => _day.Fled(out to), 6), Notes);
        Assert.Null(to);
        _people.Clear();
        var took = _time;
        Assert.True(Until(() => !_day.Aloft, 130), Notes);
        Assert.True(_time - took > Life.CirclesFor - 10, $"after {_time - took:0} s");
        Assert.False(_day.Away);
    }

    [Fact]
    public void WhereTheGameLetsItNotTakeOffItStaysAHorse()
    {
        _sky.Refuses = "NoRoom";
        Lives();
        Runs(30, () => Assert.False(_day.Aloft));
        // It asks now and then, not in every step.
        Assert.InRange(_world.Notes.Count(line => line.Contains("refused", StringComparison.Ordinal)), 1, 2);
        _sky.Refuses = null;
        Assert.True(Until(() => _day.Aloft, 10));
    }

    [Fact]
    public void LeftAloneUpThereItFliesOnAndComesDownByItself()
    {
        Lives();
        _world.Places[Wings] = new(20, 60, 10);
        _day.Drifts(90, 17);
        Runs(Dt);
        Assert.True(_day.Aloft);
        Runs(5);
        Assert.True(Under > 25, $"{Under:0} m");
        Assert.True(Until(() => !_day.Aloft, 160), Notes);
        Assert.False(_day.Away);
    }

    /// <summary>A steep mountain, seen from below: nothing it does brings it into the ground, whoever comes from wherever.</summary>
    /// <summary>It was on its way down and nothing there takes it, near or far: it doesn't go round low over that for ever, it flies on and comes down at home once it can.</summary>
    [Fact]
    public void WhereNothingFarAndWideTakesItItFliesOnAndHome()
    {
        Lives(hill: 40);
        Comes(120, 0);
        Runs(25);
        Comes(20, 10, WildNumbers.Sneaking);
        Assert.True(Until(() => _says.Any(s => s.StartsWith("comes down")), 30), Notes);
        _people.Clear();
        _sky.Site = LandNo.Uneven;
        _stands = static _ => Probe.No;
        Assert.True(Until(() => _says.Any(s => s.Contains("no place for it to stand")), 150), $"it looks for ever\n{Notes}");
        Assert.True(Until(() => At.Y > 60, 40), $"{At.Y:0} m\n{Notes}");
        _sky.Site = LandNo.None;
        _stands = static _ => Probe.Yes;
        Comes(20, 10, WildNumbers.Sneaking);
        Assert.True(Until(() => !_day.Aloft, 90), Notes);
        Assert.False(_day.Away);
    }

    [Fact]
    public void ItNeverFliesIntoItsMountain()
    {
        for (var seed = 1UL; seed <= 8; seed++)
        {
            using var one = new SkyDayTests();
            one._world.Floor = at => 120 * Math.Clamp(1.15 - Math.Sqrt(at.X * at.X + at.Z * at.Z) / 130, 0, 1);
            one.Lives(seed);
            var way = seed * 45 * Math.PI / 180;
            var far = 150.0;
            one.Runs(120, () =>
            {
                far = Math.Max(30, far - 1.5 * Dt);
                one.Comes(far * Math.Sin(way), far * Math.Cos(way), WildNumbers.Jogging);
                Assert.True(one._day.Flight.Crash <= 0, $"seed {seed}, after {one._time:0} s\n{one.Notes}");
            });
        }
    }
}
