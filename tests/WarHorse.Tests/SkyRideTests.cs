// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A whole ride through the air on one that isn't won yet (src/Wild/Air/SkyRide.cs), from the first step beside it to their feet on the ground again. The flight is the real one, the world is made up.</summary>
public sealed class SkyRideTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Wings = new(40), Ann = new(16);

    private readonly IDisposable _lives = WildWings.Lives();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true, SeatBody = Wings, KnowsFeet = true };
    private readonly FakeSky _sky;
    private WildRide _ride = null!;
    private ulong _step;
    private bool _current = true;

    public SkyRideTests()
    {
        _world.Sky = _sky = new FakeSky(_world, Wings) { Tells = true };
        _world.GroundAt = above => (Probe.Yes, above with { Y = _world.Floor(above) });
    }

    public void Dispose() => _lives.Dispose();

    private SkyRide Run => (SkyRide)_ride.Run!;
    private WorldPosition At => _world.Places[Wings];
    private double Under => At.Y - _world.Floor(At);

    private WildRide Gets(ulong seed = 1, HorseRarity rarity = HorseRarity.Common)
    {
        _sky.Place = AirPlace.Ground;
        _world.Places[Wings] = new(0, _world.Floor(default), 0);
        _world.Places[Ann] = new(1.6, _world.Floor(default), 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _ride = new WildRide(_world, new HorseBody(Wings, CharacterKey.None, default, WildWings.Coat), Ann, _world.Characters[Ann], default, new Bucking(seed, rarity, 1, WildWings.Life), () => _current, null!);
        return _ride;
    }

    private void Run_(double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Dt)
        {
            each?.Invoke();
            if (_sky.Has) _sky.Step(Dt);
            else _world.Obey(Wings, Dt);
            _ride.Tick(new SaddleTick(++_step, Dt), false);
            _world.StepMoves();
            _world.SeatAll();
        }
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var t = 0.0; t < most; t += Dt)
        {
            if (done()) return true;
            Run_(Dt, each);
        }
        return done();
    }

    private void SitsOn(ulong seed = 1, HorseRarity rarity = HorseRarity.Common)
    {
        Gets(seed, rarity);
        Assert.True(Until(() => _ride.Bucks, 6), "they never sit on it");
    }

    /// <summary>They lean where the sign says.</summary>
    private void Answers() => _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = _ride.Bucking.Sign ?? default };
    private void Nothing() => _world.Input.Current = FakeWorld.Keys(_step + 1);

    private string Notes => string.Join("\n", _world.Notes.TakeLast(60));

    /// <summary>One ride after another, each in a world of its own.</summary>
    private static void Each(int rows, HorseRarity rarity, Action<ulong, SkyRideTests> rides)
    {
        for (var seed = 1UL; seed <= (ulong)rows; seed++)
        {
            using var one = new SkyRideTests();
            one.Gets(seed, rarity);
            rides(seed, one);
        }
    }

    private void Sits() => Assert.True(Until(() => _ride.Bucks, 6), "they never sit on it");

    /// <summary>What a whole ride looked like: how low it threw them, how far it went, and how long it took.</summary>
    private sealed class Seen
    {
        internal double Seconds, Farthest, Highest, Lowest = double.MaxValue;
        internal HashSet<SkyFigure> Figures { get; } = [];
    }

    private Seen Watches(Action keys, double most = 80)
    {
        var seen = new Seen();
        Assert.True(Until(() => !_ride.Bucks, most, () =>
        {
            keys();
            seen.Seconds += Dt;
            (seen.Farthest, seen.Highest) = (Math.Max(seen.Farthest, Flat.Of(At).To(default)), Math.Max(seen.Highest, Under));
            if (Run.Figure != SkyFigure.None) seen.Figures.Add(Run.Figure);
            if (Run.Figure != SkyFigure.None) seen.Lowest = Math.Min(seen.Lowest, Under);
        }), $"it is never decided\n{Notes}");
        return seen;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WhoAnswersEverySignWinsItUpThereAndItNeverComesNearTheGround(int rarity)
    {
        var life = WildWings.Life.Soars!;
        HashSet<SkyFigure> figures = [];
        Each(12, (HorseRarity)rarity, (seed, one) =>
        {
            one.Sits();
            var seen = one.Watches(one.Answers);
            Assert.True(one._ride.End == WildRideEnd.Won, $"row {seed}: {one._ride.End}\n{one.Notes}");
            Assert.True(seen.Lowest >= life.Air - 0.5, $"row {seed}: {seen.Lowest:0.0} m over the ground");
            Assert.True(seen.Farthest <= 200, $"row {seed}: {seen.Farthest:0} m off");
            Assert.True(seen.Highest <= 110, $"row {seed}: {seen.Highest:0} m up");
            Assert.InRange(seen.Seconds, 22, 48);
            figures.UnionWith(seen.Figures);
            Assert.Empty(one._world.Warnings);
        });
        SkyFigure[] all = rarity < 2 ? [SkyFigure.BankLeft, SkyFigure.BankRight, SkyFigure.Climbs, SkyFigure.Drops]
            : [SkyFigure.BankLeft, SkyFigure.BankRight, SkyFigure.Climbs, SkyFigure.Drops, SkyFigure.RollLeft, SkyFigure.RollRight];
        Assert.Equal(all, figures.Order());
    }

    /// <summary>
    /// Whoever watches it instead of the sign leans the right way: as the sign comes it flies level and straight, and from then on its body goes nowhere but the way of the throw. It is there by the time their lean counts.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void FromTheSignOnItsBodySaysWhereItThrowsThem(int rarity)
    {
        Dictionary<(ulong Row, int At), (SkyFigure Figure, List<(double Clock, double Turn, double Path, double Up)> Steps)> all = [];
        HashSet<(ulong Row, int At)> joined = [];
        Each(12, (HorseRarity)rarity, (seed, one) =>
        {
            one.Sits();
            one.Watches(() =>
            {
                one.Answers();
                var (run, bucking) = (one.Run, one._ride.Bucking);
                if (run.Figure is var figure && figure == SkyFigure.None) return;
                if (!all.TryGetValue((seed, bucking.At), out var seen)) all[(seed, bucking.At)] = seen = (figure, []);
                if (bucking.Now is { Joined: true }) joined.Add((seed, bucking.At));
                seen.Steps.Add((run.Clock, one._sky.Pictures[^1].Turn, run.Flight!.Wings.Path, one.At.Y));
            });
        });
        Assert.True(all.Count > 40, $"{all.Count} figures");
        // Now and then there is no way for two on each other's heels, and they come one by one.
        var doubles = 12 * WildWings.Life.Soars!.Doubles[rarity];
        Assert.InRange(joined.Count, doubles * 0.9, doubles);
        foreach (var ((row, at), (figure, steps)) in all)
        {
            var way = $"row {row}, {figure}: " + string.Join(" / ", steps.Where(static (_, i) => i % 3 == 0).Take(14).Select(s => $"{s.Clock:0.0} turn {s.Turn:0.00} path {s.Path:0} high {s.Up:0.0}"));
            var there = steps.First(static s => s.Clock >= WildWings.Life.Soars!.Counts.From);
            var before = steps.TakeWhile(static s => s.Clock < 0.4).ToList();
            if (figure is SkyFigure.Climbs or SkyFigure.Drops)
            {
                var up = figure == SkyFigure.Climbs ? 1 : -1;
                Assert.True(before.All(s => s.Path * up > -3 && (s.Up - before[0].Up) * up > -0.5), way);
                Assert.True(there.Path * up > 20, way);
                continue;
            }
            // What is left of the turn it flew before may be the other way: little, and less with every step.
            var side = figure is SkyFigure.BankLeft or SkyFigure.RollLeft ? -1 : 1;
            // On the heels of another it comes out of the turn of that one, or out of its climb, and is upright when their lean begins to count; one by itself is on its side by then.
            var (heels, rolls) = (joined.Contains((row, at)), figure is SkyFigure.RollLeft or SkyFigure.RollRight);
            Assert.True(heels || Math.Max(0, -before[0].Turn * side) < 0.5, way);
            // With every step it goes over, unless it is there already. A roll goes right over from there, and turns less.
            Assert.True(before.Zip(before.Skip(1)).Where(static two => two.First.Clock > 0.1).All(two => two.First.Turn * side > 0.04 || (two.Second.Turn - two.First.Turn) * side > 0), way);
            Assert.True(there.Turn * side > (heels ? 0 : rolls ? 0.2 : 0.35) && steps.Last(static s => s.Clock <= 0.82).Turn * side > (rolls ? 0.2 : heels ? 0.4 : 0.6), way);
        }
    }

    /// <summary>In its first lab every throw became none, for no ray got down to the ground in time: whoever sat still had won it.</summary>
    [Fact]
    public void ItThrowsThemAboutOnARealServerToo() => Each(6, HorseRarity.Common, (seed, one) =>
    {
        one._world.RaysEnd = true;
        one.Sits();
        var seen = one.Watches(one.Nothing);
        Assert.True(one._ride.End == WildRideEnd.Threw, $"row {seed}: {one._ride.End}\n{one.Notes}");
        Assert.NotEmpty(seen.Figures);
        Assert.DoesNotContain("has no room", one.Notes);
    });

    /// <summary>Whoever hears of a sign late gets it so much sooner, and its body says it with the sign.</summary>
    [Fact]
    public void ASlowLineTakesNothingFromTheTimeToAnswer()
    {
        static (double Sign, double Body) Of(double line)
        {
            using var one = new SkyRideTests();
            one.SitsOn(3, HorseRarity.Legendary);
            Queue<(double At, byte Number)> under = [];
            var (now, last, body) = (0.0, (byte)0, double.NaN);
            Assert.True(one.Until(() => one._ride.Bucking.Sign is not null, 20, () =>
            {
                now += Dt;
                if (one._ride.Number != last) under.Enqueue((now + line, last = one._ride.Number));
                while (under.TryPeek(out var word) && word.At <= now + 1e-9) one._ride.Saw(under.Dequeue().Number);
                one.Nothing();
            }));
            Assert.InRange(last, 2, 12);
            var bucking = one._ride.Bucking;
            one.Until(() => one.Run.Figure != SkyFigure.None, 1, one.Nothing);
            return ((bucking.Phase == BuckPhase.Gathered ? bucking.Left : -bucking.Into) + WildWings.Life.Soars!.Counts.From, one.Run.Clock);
        }
        var (quick, slow, silent) = (Of(0), Of(0.2), Of(99));
        Assert.InRange(slow.Sign - quick.Sign, 0.13, 0.25);
        Assert.InRange(slow.Body - quick.Body, -0.25, -0.13);
        Assert.InRange(silent.Sign, quick.Sign - 0.05, quick.Sign + 0.05);
    }

    [Fact]
    public void NoKeyCountsWhileItGoesUp()
    {
        SitsOn();
        Until(() => _ride.Bucking.Phase != BuckPhase.In, 12, () =>
        {
            Nothing();
            Assert.Equal(1, _ride.Bucking.Grip);
        });
        Assert.InRange(Under, 40, 60);
    }

    [Fact]
    public void WonItGoesLevelByItselfAndThenTheyHaveTheReins()
    {
        SitsOn();
        Watches(Answers);
        Assert.Equal(WildRideEnd.Won, _ride.End);
        // They still lean against the last throw with all they have, and it steers nothing.
        void Leans() => _world.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Sprint) with { Move = new(-1, -1) };
        var from = Under;
        Assert.True(Until(() => Run.Theirs, 4, () =>
        {
            Leans();
            Assert.True(Math.Abs(Under - from) < 12, $"{from:0} m, then {Under:0} m");
        }), Notes);
        Assert.InRange(Run.Flight!.Wings.Path, -12, 12);
        Assert.InRange(Math.Abs(Run.Flight.Wings.Turn), 0, 40);

        // Now it goes where they want, as long as they want, and costs what flying costs.
        var heading = Run.Flight.Wings.Heading;
        Run_(1.2, () => _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = new(1, 1) });
        Assert.True(Handling.Off(Run.Flight.Wings.Heading, heading) > 20, $"{Run.Flight.Wings.Heading - heading:0} degrees");
        Run_(20, Nothing);
        Assert.False(_ride.Over);
        Assert.True(Run.Up);
        Assert.Equal(WildRideEnd.Won, _ride.End);
    }

    [Fact]
    public void WonTheyLandItAndGetOffBesideIt()
    {
        SitsOn();
        Watches(Answers);
        Assert.True(Until(() => Run.Theirs, 4, Nothing));
        Assert.True(Until(() => !Run.Up, 40, () => _world.Input.Current = FakeWorld.Keys(_step + 1, _step % 60 < 3 ? PlayerInputButtons.Sneak : 0)), $"it never lands\n{Notes}");
        Assert.Equal(0, _world.LetGoCalls);
        Assert.True(Until(() => _ride.Over, 10, Nothing), Notes);
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.Equal(0, _world.LetGoCalls);
        Assert.InRange(_world.Riding[Ann].Position.Y, _world.Floor(At) - 0.4, _world.Floor(At) + 0.4);
        Assert.Null(_world.Falls);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    [InlineData(4UL)]
    [InlineData(5UL)]
    public void LostItCarriesThemDownAndShakesThemOffThere(ulong seed)
    {
        SitsOn(seed);
        Watches(Nothing);
        Assert.Equal(WildRideEnd.Threw, _ride.End);
        Assert.True(_ride.TakesBack);
        var highest = Under;
        var down = 0.0;
        Assert.True(Until(() => !Run.Up, 25, () =>
        {
            Nothing();
            down += Dt;
            Assert.True(_ride.Seated);
        }), $"it never comes down\n{Notes}");
        Assert.True(highest > 20, $"only {highest:0} m up");
        Assert.True(down <= WildWings.Life.Soars!.DownWithin + 1.5, $"{down:0.0} s to come down");
        Assert.True(Until(() => _ride.Over, 10, Nothing), Notes);
        Assert.Equal(0, _world.LetGoCalls);
        Assert.InRange(_world.Riding[Ann].Position.Y, _world.Floor(At) - 0.4, _world.Floor(At) + 0.4);
        Assert.InRange(Flat.Of(At).To(default), 0, 240);
        Assert.Null(_world.Falls);
        Assert.Empty(_world.Warnings);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(3.0)]
    [InlineData(8.0)]
    [InlineData(14.0)]
    public void WhoLetsGoIsCarriedDownFirst(double after)
    {
        SitsOn(2);
        Run_(after, Answers);
        Assert.True(Until(() => !_ride.Bucks, 1, () => _world.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Sneak)));
        Assert.Equal(WildRideEnd.Threw, _ride.End);
        Assert.True(Until(() => _ride.Over, 35, Nothing), $"they never get off\n{Notes}");
        Assert.Equal(0, _world.LetGoCalls);
        Assert.InRange(_world.Riding[Ann].Position.Y, _world.Floor(At) - 0.4, _world.Floor(At) + 0.4);
    }

    /// <summary>Their line breaks, their character is another one, the mod stops: the seat lets them go up there, and no fall of theirs hurts.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoIsGoneUpThereIsLetGoWithoutHarm(bool stops)
    {
        SitsOn();
        Run_(12, Answers);
        Assert.True(Under > 25);
        if (stops) _ride.Stop();
        else _current = false;
        Run_(0.2);
        Assert.True(_ride.Over);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.False(Run.Rides);
    }

    [Fact]
    public void WhereNobodyCanSteerItAnyMoreTheyAreLetGo()
    {
        SitsOn();
        Run_(12, Answers);
        _sky.Place = AirPlace.Lost;
        // A moment of that is nothing.
        Run_(2);
        Assert.False(_ride.Over);
        Assert.True(Until(() => _ride.Over, 2), Notes);
        Assert.Equal(1, _world.LetGoCalls);
        Assert.NotEqual(WildRideEnd.Won, _ride.End);
    }

    [Fact]
    public void WhereItCannotTakeOffItLetsThemOffAndNobodyIsToBlame()
    {
        _sky.Refuses = "NoRoom";
        SitsOn();
        Assert.True(Until(() => _ride.Over, 20), Notes);
        Assert.Equal(WildRideEnd.Stopped, _ride.End);
        Assert.Equal(0, _world.LetGoCalls);
        Assert.Contains(_world.Warnings, line => line.Contains("take off", StringComparison.Ordinal));
    }

    [Fact]
    public void AKilnThatCannotFlyLetsThemOffToo()
    {
        _world.Sky = null;
        Gets();
        Assert.True(Until(() => _ride.Over, 20));
        Assert.Equal(WildRideEnd.Stopped, _ride.End);
    }

    /// <summary>A high plain behind them: it finds the ground nearer than it was, and goes up before it throws them again.</summary>
    [Fact]
    public void OverAMountainItKeepsItsAir()
    {
        Each(12, HorseRarity.Rare, (seed, one) =>
        {
            one._sky.GroundAt = at => 45 * Math.Clamp((at.Z - 20) / 60, 0, 1);
            one.Sits();
            var seen = one.Watches(one.Answers);
            Assert.True(seen.Lowest >= WildWings.Life.Soars!.Air - 6, $"row {seed}: {seen.Lowest:0.0} m over the ground\n{one.Notes}");
            Assert.Equal(WildRideEnd.Won, one._ride.End);
        });
    }

    /// <summary>
    /// Whoever looks at it from behind sees how they sit, in every figure and between them: its nose is never shown far down, though in a drop it falls as deep as ever. And the moment it is won is a calm one: from the end of
    /// its last throw on it begins no beat, and soon it glides with its wings wide.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void TheyAreInSightInEveryThrowAndItIsWonInAGlide(int rarity)
    {
        var deepest = 0.0;
        Each(12, (HorseRarity)rarity, (seed, one) =>
        {
            one.Sits();
            double from = 0, since = 0; List<(double At, AirLook Look, double Nose)> won = [];
            void Sees()
            {
                if (one._sky.Pictures.Count == 0) return;
                var picture = one._sky.Pictures[^1];
                var nose = Math.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitZ, picture.Lean).Y, -1, 1)) * 180 / Math.PI;
                Assert.True(nose > -SkyNumbers.NoseDownMost - 1, $"row {seed}: {one.Run.Figure} at {one.Run.Clock:0.00}, {picture.Look}: its nose {nose:0} degrees\n{one.Notes}");
                if (one._ride.Bucks) return;
                won.Add((since += Dt, picture.Look, nose));
            }
            one.Watches(() =>
            {
                one.Answers();
                if (one.Run.Figure == SkyFigure.Drops) deepest = Math.Max(deepest, (from = one.Run.Clock < Dt * 1.01 ? one.At.Y : from) - one.At.Y);
                Sees();
            });
            Assert.Equal(WildRideEnd.Won, one._ride.End);
            var high = one.At.Y;
            Assert.True(one.Until(() => one.Run.Theirs, 4, () =>
            {
                one.Nothing();
                Sees();
            }));
            var shown = string.Join(" ", won.Select(w => w.Look).Distinct());
            Assert.True(won.All(w => w.Look is AirLook.Glide or AirLook.Unfurl), $"row {seed}, won out of {SkyLife.Of(one._ride.Bucking.Row[^1])}: {shown}");
            Assert.InRange(one.At.Y - high, -12, 6);
        });
        Assert.True(deepest > 15, $"its deepest drop is {deepest:0.0} m");
    }

    /// <summary>For a while nobody knows what stands ahead of it, or something does everywhere: a throw that can't come then comes after the others, and who does nothing doesn't win it by that.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AThrowItHasNoRoomForComesAfterTheOthers(bool known)
    {
        var ahead = known ? Probe.No : Probe.Later;
        Each(6, HorseRarity.Common, (seed, one) =>
        {
            one.Sits();
            var (throws, sight, up) = (one._ride.Bucking.Row.Count, one._world.Sight, 0.0);
            one._world.Sight = (from, to) => up is > 8 and < 26 ? ahead : sight(from, to);
            one.Watches(() =>
            {
                up += Dt;
                one.Nothing();
            });
            Assert.True(one._ride.End == WildRideEnd.Threw, $"row {seed}: {one._ride.End}\n{one.Notes}");
            Assert.InRange(one._ride.Bucking.Row.Count, throws + 1, throws + SkyNumbers.MakesUpMost);
        });
    }

    /// <summary>Where that never ends the ride ends all the same.</summary>
    [Fact]
    public void WhereItNeverHasRoomTheRideEndsAllTheSame()
    {
        Each(3, HorseRarity.Legendary, (_, one) =>
        {
            one.Sits();
            var throws = one._ride.Bucking.Row.Count;
            var sight = one._world.Sight;
            var up = 0.0;
            one._world.Sight = (from, to) => up > 4 ? Probe.Later : sight(from, to);
            one.Watches(() =>
            {
                up += Dt;
                one.Answers();
            }, 240);
            Assert.Equal(WildRideEnd.Won, one._ride.End);
            Assert.InRange(one._ride.Bucking.Row.Count, throws, throws + SkyNumbers.MakesUpMost);
        });
    }

    [Fact]
    public void ItDoesNotDiveOverWhatPlayersHaveBuilt()
    {
        Each(6, HorseRarity.Common, (_, one) =>
        {
            one.Sits();
            one.Run.May = _ => Probe.No;
            Assert.DoesNotContain(SkyFigure.Drops, one.Watches(one.Answers).Figures);
        });
    }

    [Fact]
    public void TheRiderHasAPoseInEveryStep()
    {
        SitsOn(3, HorseRarity.Legendary);
        HashSet<string> poses = [];
        Watches(() =>
        {
            Answers();
            Assert.NotNull(Run.Pose);
            poses.Add(Run.Pose.Value.Name);
        });
        Assert.All(poses.Where(pose => pose != "bare_sits"), pose => Assert.StartsWith("bare_", pose));
        Assert.Contains("bare_air_roll_left", poses);
    }

    /// <summary>In the drop the back falls away from under them, and that seat goes with nothing else. A game without its clip has the twins of the saddle's.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InADropTheyFloatOffItsBack(bool has)
    {
        var drops = 0;
        Each(8, HorseRarity.Rare, (_, one) =>
        {
            if (!has) one._world.NoClip.Add(WildPoses.Falls);
            one.Sits();
            one.Watches(() =>
            {
                one.Answers();
                var falls = one.Run.Pose?.Name == WildPoses.Falls;
                if (falls) drops++;
                Assert.False(falls && !(has && one.Run.Figure == SkyFigure.Drops && one.Run.Clock >= 0));
                if (has && one.Run.Figure == SkyFigure.Drops && one.Run.Clock is > 0.1 and < 1) Assert.True(falls, $"{one.Run.Clock:0.00}: {one.Run.Pose}");
            });
        });
        Assert.Equal(has, drops > 0);
    }

    /// <summary>The view is told of every drop once, as it begins, and of no other throw. That push is over before the throw is, so before the next sign and before it gives up.</summary>
    [Fact]
    public void TheViewComesAfterItOnlyInADrop()
    {
        var fall = Mounts.Find("pegasus")!.Air!.Marks.Camera(FlightFeel.Full)!.Fall;
        var lasts = fall.Rises + fall.Falls;
        Assert.InRange(lasts, 1, WildWings.Life.Soars!.Drops - 0.05);
        var (drops, last) = (0, 0);
        Each(24, HorseRarity.Epic, (seed, one) =>
        {
            one.Sits();
            var (told, fell, since) = (0, new HashSet<int>(), double.PositiveInfinity);
            one.Watches(() =>
            {
                one.Answers();
                since += Dt;
                if (since < lasts) Assert.True(one._ride.Bucking.Sign is null || fell.Contains(one._ride.Bucking.At), $"seed {seed}: the next sign {since:0.00} s after it fell");
                var now = ((FakeView)one._ride.View!).Pushes.Count(p => p.Push == AirPush.Falls);
                var falls = one.Run.Figure == SkyFigure.Drops && one.Run.Clock >= 0;
                if (now > told) Assert.True(falls && one.Run.Clock < 0.1 && fell.Add(one._ride.Bucking.At), $"seed {seed}: told in {one.Run.Figure} at {one.Run.Clock:0.00}");
                if (falls && one.Run.Clock is > 0.1 and < 1) Assert.Contains(one._ride.Bucking.At, fell);
                if (now > told) since = 0;
                told = now;
            });
            Assert.True(since >= lasts, $"seed {seed}: it gave up {since:0.00} s after it fell");
            Assert.Equal(fell.Count, told);
            drops += told;
            if (fell.Contains(one._ride.Bucking.Row.Count - 1)) last++;
        });
        Assert.True(drops > 10 && last > 0, $"{drops} drops, {last} of them the last throw");
    }

    /// <summary>
    /// As it falls away from under them it goes down in the picture, and then the view comes after it. Without the push it would rise there: the view looks at a point ahead on its way (<see cref="AirCamera.Leads"/>), and that
    /// is under it then.
    /// </summary>
    [Fact]
    public void InADropItSinksInThePictureFirst()
    {
        var full = Mounts.Find("pegasus")!.Air!.Marks.Camera(FlightFeel.Full)!;
        List<(double Begins, double Sinks, double Rises, double Rose, double End)> drops = [];
        Each(12, HorseRarity.Epic, (seed, one) =>
        {
            one.Sits();
            AirCameraTests.Eased ahead = new(full.Leads.Ease);
            var was = one.At.Y;
            one.Watches(() =>
            {
                one.Answers();
                var down = (was - one.At.Y) / Dt;
                was = one.At.Y;
                // Metres over the middle of the picture: the view turns about a point under it, and the push takes the view up.
                var over = ahead.Step(Math.Clamp(down * full.Leads.Seconds, -full.Leads.Most, full.Leads.Most), Dt);
                if (one.Run.Figure != SkyFigure.Drops || one.Run.Clock is < 0 or > 2.2) return;
                var seen = over - full.Fall.Up * full.Fall.At(one.Run.Clock);
                if (one.Run.Clock < Dt * 1.01 || drops.Count == 0) drops.Add((seen, 0, double.MinValue, 0, 0));
                var d = drops[^1];
                drops[^1] = (d.Begins, Math.Min(d.Sinks, seen), Math.Max(d.Rises, seen), Math.Max(d.Rose, over), seen);
            });
        });
        Assert.True(drops.Count > 5, $"only {drops.Count} drops");
        var all = string.Join("\n", drops.Select(d => $"begins at {d.Begins:0.0}, sinks {-d.Sinks:0.0} m, rises {d.Rises:0.0}, without the push {d.Rose:0.0}, at the end {d.End:0.0}"));
        Assert.True(drops.All(d => d.Rose > 2 && d.Sinks < -1 && d.Rises < Math.Max(0, d.Begins) + 0.7 && Math.Abs(d.End) < 0.7), all);
    }

    /// <summary>Lost in the middle of a drop, they sit on its back again from the next step on, and don't float down over it to the ground.</summary>
    [Fact]
    public void LostInADropTheySitAgainAtOnce()
    {
        var lost = 0;
        Each(8, HorseRarity.Rare, (seed, one) =>
        {
            one.Sits();
            if (!one.Until(() => !one._ride.Bucks || one.Run.Figure == SkyFigure.Drops && one.Run.Clock > 0.4, 80, one.Answers) || !one._ride.Bucks) return;
            Assert.Equal(WildPoses.Falls, one.Run.Pose?.Name);
            Assert.True(one.Until(() => !one._ride.Bucks, 1, () => one._world.Input.Current = FakeWorld.Keys(one._step + 1, PlayerInputButtons.Sneak)));
            Assert.Equal(WildRideEnd.Threw, one._ride.End);
            lost++;
            one.Run_(2 * Dt);
            Assert.True(one.Until(() => one._ride.Over, 35, () =>
            {
                one.Nothing();
                Assert.NotEqual(WildPoses.Falls, one.Run.Pose?.Name);
            }), $"seed {seed}: they never get off\n{one.Notes}");
        });
        Assert.True(lost > 1, $"only {lost} drops");
    }

    /// <summary>
    /// With a clip for it, it flings itself about before its first throw and now and then between two: always for as long as that lasts, never while a sign or its body says what comes, and never once it has given up.
    /// </summary>
    [Fact]
    public void ItFlingsItselfAboutOnlyWhereNothingCounts()
    {
        const double lasts = 1.1;
        var all = "";
        foreach (var rarity in Enum.GetValues<HorseRarity>())
        {
            var (first, later, most) = (0, 0, WildWings.Life.Of(rarity).Throws);
            for (var seed = 1UL; seed <= 6; seed++)
            {
                using var one = new SkyRideTests();
                using var _ = WildWings.Lives(herds => herds["soars"]!["ride"]!["flings"] = new System.Text.Json.Nodes.JsonObject { ["clip"] = "flings", ["seconds"] = 1.2, ["blend_in"] = 0.15, ["go_over_at"] = lasts });
                var state = WildWings.Life.Soars!.Flings!.Id;
                one.SitsOn(seed, rarity);
                List<(bool Shows, bool First)> steps = [];
                one.Watches(() =>
                {
                    one.Answers();
                    if (one._sky.Pictures.Count == 0) return;
                    var shows = one._sky.Pictures[^1].State == state;
                    steps.Add((shows, one._ride.Bucking.At == 0));
                    if (!shows) return;
                    Assert.Equal(SkyFigure.None, one.Run.Figure);
                    Assert.Null(one._ride.Bucking.Sign);
                    Assert.False(one.Run.Theirs);
                    Assert.Equal(AirLook.FlapHard, one._sky.Pictures[^1].Look);
                });
                for (var i = 1; i < steps.Count; i++)
                {
                    if (!steps[i].Shows || steps[i - 1].Shows) continue;
                    var length = steps.Skip(i).TakeWhile(step => step.Shows).Count() / 30.0;
                    Assert.InRange(length, lasts - 0.1, lasts + 0.1);
                    if (steps[i].First) first++;
                    else later++;
                }
            }
            all += $"{rarity}: {first} before the first throw, {later} in between, in 6 rides of {most} throws\n";
            Assert.True(first <= 6 && first + later >= 5 && later <= 6 * (most / 2), all);
        }
    }

    /// <summary>"Tame without quick keys": each sign is answered for them, whatever they press, and the ride goes its whole way.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void AnsweredForThemItIsWonThoughTheyPressAllTheWrongKeys(int rarity)
    {
        SitsOn((ulong)rarity + 3, (HorseRarity)rarity);
        _ride.Bucking.Answered = true;
        Assert.True(Until(() => !_ride.Bucks, 80, () => _world.Input.Current = FakeWorld.Keys(_step + 1) with { Move = -(_ride.Bucking.Sign ?? new(1, 0)) }));
        Assert.Equal(WildRideEnd.Won, _ride.End);
        Assert.True(_ride.Bucking.Decided > 0);
        Assert.Equal(_ride.Bucking.Decided, _ride.Bucking.Rights);
    }
}
