// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her storm on one player's screen: the ring of fire is where its course says, each beat sends out its front, the wind is heard and felt as it blows, and nothing of it outlives her.</summary>
public sealed class DragonStormTests
{
    private static readonly WorldPosition Under = new(1000, 100, 2000);
    private static readonly EntityId She = new(7);
    private const float From = 38;
    private static readonly StormCourse Course = new(From);
    private static readonly string[] Whole = [DragonKinds.StormRing, DragonKinds.StormLicks, DragonKinds.StormDrawn];

    private sealed class Host : IDragonShowHost
    {
        internal readonly List<DragonFeltWord> Felt = [];
        /// <summary>How high the ground lies there; null: nobody knows.</summary>
        internal Func<double, double, double?> Floor = (_, _) => 100;
        public double? Ground(WorldPosition from, double down) => Floor(from.X - Under.X, from.Z - Under.Z) is { } y && y <= from.Y && y >= from.Y - down ? y : null;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => (Under with { Y = 108 }, Quaternion.Identity);
        public float Size(EntityId body) => 1;
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonFeltWord word) => Felt.Add(word);
        public void Tell(DragonStruckWord word) { }
        public void Tell(DragonCloudWord word) { }
        public EffectsAmount Amount => EffectsAmount.Full;
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) { }
        public void Jolts(EntityId rider, double metres) { }
        public void Tell(DragonBurnsWord word) { }
    }

    /// <summary>The screen of somebody so many metres from the middle, with its picture taken from there.</summary>
    private sealed class Screen(float far = 12) : IFeltScreen, IWindPlayer
    {
        internal sealed class Seen(string look, double since, double? lasts, float[] numbers)
        {
            internal readonly string Look = look;
            internal readonly double Since = since;
            internal readonly double? Lasts = lasts;
            internal readonly float[] Numbers = numbers;
            internal WorldPosition At;
            internal double Gone = double.PositiveInfinity;
            internal readonly List<(double At, float To)> Told = [(since, numbers[0])];
        }

        internal readonly List<Seen> All = [];
        internal readonly List<(string Cue, EntityId From, double At)> Cues = [];
        internal readonly List<(double At, Vector3 Way, double Metres)> Knocks = [];
        internal readonly List<(string Cue, float Loud)> Loops = [];
        internal double Clock, Trembles, Hardest;
        internal WorldPosition Stands = Under with { X = Under.X + far };
        internal FlightFeel Feels = FlightFeel.Full;
        internal StormFelt? Felt;
        internal bool Day;

        internal IEnumerable<Seen> Now => All.Where(s => s.Gone > Clock && Clock < s.Since + (s.Lasts ?? 3));
        internal Seen One(string look) => Assert.Single(Now, s => s.Look == look);
        internal float Loud(string cue) => Loops.FirstOrDefault(l => l.Cue == cue).Loud;

        public WorldPosition? Here() => Stands;
        public FlightFeel Wanted => Feels;
        public StormFelt? Pushed => Felt;
        public bool Bright => Day;
        public IWindPlayer Winds => this;
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way) { (mouth, way) = (Under, Vector3.UnitZ); return JawsSeen.Nowhere; }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => New(look, at, null, float.NaN, []);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => New(look, at, lasts, number0, []);
        public VfxHandle Lies(string look, WorldPosition at, float size, float number0, IReadOnlyList<float> ground, double? lasts, float share)
        {
            Assert.Equal((1, 1, 7), (size, share, ground.Count));
            return New(look, at, lasts, number0, ground);
        }
        public VfxHandle Wear(string look, EntityId body, Slot slot) => New(look, Under, null, 1, []);
        public void CallsOff(VfxHandle look) => throw new InvalidOperationException("nothing of a storm is called off");
        public void Stops(VfxHandle look) => Ends(look);
        public void Gone(VfxHandle look) => Ends(look);
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) => Of(look).At = at;
        public void Turns(VfxHandle look, int number, float to)
        {
            Assert.True(float.IsFinite(to));
            Of(look).Numbers[number] = to;
            if (number == 0) Of(look).Told.Add((Clock, to));
        }
        public void Shake(double now, double metres, double hertz, double down) => (Trembles, Hardest) = (metres, Math.Max(Hardest, metres));
        public void Knock(double now, Vector3 way, double metres, bool thrown) => Knocks.Add((now, way, metres));
        public void Sounds(string cue, EntityId from, double loud) => Cues.Add((cue, from, Clock));

        private Seen Of(VfxHandle look)
        {
            var one = All[(int)look.Value - 1];
            Assert.True(one.Gone == double.PositiveInfinity, $"{one.Look} is told something though it is gone");
            return one;
        }
        private void Ends(VfxHandle look) => Of(look).Gone = Clock;
        private VfxHandle New(string look, WorldPosition at, double? lasts, float number0, IReadOnlyList<float> ground)
        {
            All.Add(new(look, Clock, lasts, [number0, .. ground]) { At = at });
            return new VfxHandle((uint)All.Count);
        }

        SoundHandle IWindPlayer.Begin(string cue, float volume) { Loops.Add((cue, volume)); return new SoundHandle((uint)Loops.Count); }
        bool IWindPlayer.Plays(SoundHandle loop) => true;
        void IWindPlayer.Turn(SoundHandle loop, float volume, TimeSpan within) => Loops[(int)loop.Value - 1] = (Loops[(int)loop.Value - 1].Cue, volume);
        void IWindPlayer.End(SoundHandle loop, TimeSpan within) => Loops[(int)loop.Value - 1] = ("", 0);
    }

    private static DragonSign Says(DragonPhase phase, double seconds = 0) => new(DragonDoes.Storm, phase, She, Under, Vector3.UnitZ, From, Seconds: (float)seconds);

    /// <summary>What the server says, through the wire.</summary>
    private static DragonFeltWord Word(in DragonSign sign, Host? on = null)
    {
        var host = on ?? new Host();
        new DragonShow(host).Does(sign);
        var w = new NetWriter();
        host.Felt[^1].Encode(w);
        var reader = new NetReader(w.ToArray());
        var word = DragonFeltWord.Decode(ref reader);
        Assert.Equal(host.Felt[^1].Ground, word.Ground);
        Assert.Equal(host.Felt[^1] with { Ground = [] }, word with { Ground = [] });
        Assert.True(word.Sound);
        return word;
    }

    private static DragonFeltWord Sign(Host? on = null) => Word(Says(DragonPhase.Sign, StormCourse.Sign), on);
    private static DragonFeltWord Now(Host? on = null) => Word(Says(DragonPhase.Now, StormCourse.Over), on);
    private static DragonFeltWord Over() => Word(Says(DragonPhase.Over));

    /// <summary>The second at which she hangs over the middle, by the clock of the screen.</summary>
    private const double Zero = 100;

    private static void Runs(DragonFeels feels, Screen screen, double to, Action? each = null)
    {
        while (screen.Clock < to - 1e-9)
        {
            screen.Clock = Math.Min(screen.Clock + 1 / 60.0, to);
            feels.Step(screen.Clock);
            each?.Invoke();
        }
    }

    /// <summary>From its sign on, until so many seconds after she hangs there.</summary>
    private static DragonFeels Storms(Screen screen, double until, Action? each = null, Func<DragonFeltWord, DragonFeltWord>? as_ = null)
    {
        var feels = new DragonFeels(screen);
        screen.Clock = Zero - StormCourse.Sign;
        feels.Hear((as_ ?? (w => w))(Sign()));
        feels.Step(screen.Clock);
        Runs(feels, screen, Math.Min(Zero, Zero + until), each);
        if (until <= 0) return feels;
        feels.Hear((as_ ?? (w => w))(Now()));
        Runs(feels, screen, Zero + until, each);
        return feels;
    }

    private static (float Far, float Flare, float Grown) Ring(float word) => ((int)word % 1024 / 16f, (int)word / 1024 % 64 / 63f, (int)word / 65536 / 63f);

    // ------------------------------------------------------------------------------------------------- the ring

    /// <summary>Nobody may be hurt by fire they don't see, or see it where it doesn't hurt.</summary>
    [Fact]
    public void TheRingIsWhereItsCourseSaysAtEveryMoment()
    {
        var (screen, steps) = (new Screen(), 0);
        var feels = Storms(screen, StormCourse.Over - 0.1, () =>
        {
            var t = screen.Clock - Zero;
            var ring = Ring(screen.One(DragonKinds.StormRing).Numbers[0]);
            Assert.Equal(screen.One(DragonKinds.StormRing).Numbers[0], screen.One(DragonKinds.StormLicks).Numbers[0]);
            // Between the last picture of the sign and the word that she hangs there lies one step.
            Assert.InRange(ring.Far, Course.RingAt(t) - 0.2f, Course.RingAt(t) + 0.2f);
            // It stands before it begins to run, and is whole when it is closed.
            if (t > Course.Starts + 0.6) Assert.True(ring.Grown > 0.6f, $"{t:0.00}: {ring}");
            if (t > 0) Assert.Equal(1, ring.Grown);
            // Its lights stand in it.
            foreach (var light in screen.Now.Where(s => s.Look == DragonKinds.StormLight))
                Assert.InRange(Math.Sqrt(Math.Pow(light.At.X - Under.X, 2) + Math.Pow(light.At.Z - Under.Z, 2)), ring.Far - 1, ring.Far + 0.2);
            steps++;
        });
        Assert.True(steps > 600);
        Assert.Equal(3, screen.Now.Count(s => s.Look == DragonKinds.StormLight));
        // One of them where the player looks at the ring from the nearest.
        Assert.Contains(screen.Now, s => s.Look == DragonKinds.StormLight && Math.Abs(s.At.X - Under.X - StormCourse.Ring) < 1 && Math.Abs(s.At.Z - Under.Z) < 0.1);
        feels.End();
        Assert.Empty(screen.Now);
    }

    /// <summary>Whoever runs through the middle and out on the other side: its lights go along the ring after them and never jump. And they are where they belong soon after.</summary>
    [Fact]
    public void ItsLightsNeverJump()
    {
        var screen = new Screen(12);
        var feels = Storms(screen, StormCourse.Closed + 0.2);
        var was = Lights();
        Runs(feels, screen, screen.Clock + 5, () =>
        {
            screen.Stands = screen.Stands with { X = Math.Max(screen.Stands.X - 8 / 60.0, Under.X - 12), Z = Under.Z + 0.3 };
            var now = Lights();
            Assert.All(now.Zip(was), two => Assert.True(two.First.DistanceTo(two.Second) < 1, $"{screen.Clock - Zero:0.00} s: {two.Second} {two.First}"));
            was = now;
        });
        Assert.Contains(was, l => Math.Abs(l.X - Under.X + StormCourse.Ring) < 1 && Math.Abs(l.Z - Under.Z) < 1);
        WorldPosition[] Lights() => [.. screen.Now.Where(s => s.Look == DragonKinds.StormLight).Select(s => s.At)];
    }

    /// <summary>By day another look burns in the same place, told the same numbers; and it stays the one it began as, though the sun goes down meanwhile.</summary>
    [Theory]
    [InlineData(true, DragonKinds.StormRingDay, DragonKinds.StormRing), InlineData(false, DragonKinds.StormRing, DragonKinds.StormRingDay)]
    public void TheRingBurnsAsTheSkyBehindItAsks(bool day, string shown, string other)
    {
        var screen = new Screen { Day = day };
        Storms(screen, 5, () =>
        {
            Assert.Equal(screen.One(DragonKinds.StormLicks).Numbers, screen.One(shown).Numbers);
            // The day is one more bit of the same number, and takes nothing of what else it says.
            var word = screen.One(shown).Numbers[0];
            Assert.Equal(day, word >= Storm.DayWord);
            Assert.InRange(Ring(word % Storm.DayWord).Far, StormCourse.Ring, From);
            Assert.Equal((int)word, word);
            if (screen.Clock > Zero + 1) screen.Day = !day;
        });
        Assert.DoesNotContain(screen.All, s => s.Look == other);
    }

    [Theory]
    [InlineData(12, true), InlineData(5.6, true), InlineData(18.4, true), InlineData(5.4, false), InlineData(18.6, false), InlineData(0, false), InlineData(23.9, false)]
    public void TheSkyIsBrightFromBeforeSunriseUntilAfterSunset(double hours, bool bright) => Assert.Equal(bright, Daylight.Bright(hours, 6, 18));

    /// <summary>All that burns by night burns by day, too; but no flame of the day has the picture of the night's, which is pale before a bright sky.</summary>
    [Fact]
    public void TheRingOfTheDayHasFlamesOfItsOwn()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip });
        (int Kind, string Picture)[] Of(string look) => [.. doc.RootElement.GetProperty("vfx").GetProperty(look).GetProperty("particles").EnumerateArray()
            .Select(p => (p.GetProperty("shader").GetProperty("constants")[0].GetInt32() % 64, p.GetProperty("texture").GetString()!))];
        var (night, day) = (Of(DragonKinds.StormRing), Of(DragonKinds.StormRingDay));
        Assert.Empty(night.Select(p => p.Kind).Except(day.Select(p => p.Kind)));
        Assert.Empty(night.Where(p => p.Kind != 1).Intersect(day));
        var shader = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders", "storm.hlsl"));
        Assert.Equal(Storm.DayWord - 0.5, double.Parse(Regex.Match(shader, @"byDay\(KilnContext c\) \{ return c\.numbers0\.x > ([0-9.]+)f").Groups[1].Value, CultureInfo.InvariantCulture));
    }

    /// <summary>It flares when a front gets to it, and not with her beat.</summary>
    [Fact]
    public void ItFlaresAsAFrontGetsThere()
    {
        var (screen, most) = (new Screen(), new float[StormCourse.Pushes.Count]);
        Storms(screen, StormCourse.Over - 0.1, () =>
        {
            var (t, flare) = (screen.Clock - Zero, Ring(screen.One(DragonKinds.StormRing).Numbers[0]).Flare);
            for (var i = 0; i < most.Length; i++)
            {
                var since = t - StormCourse.Pushes[i] - StormCourse.Ring / StormCourse.FrontRuns;
                if (since is > 0 and < 0.5) most[i] = Math.Max(most[i], flare);
                if (since is > -0.1 and < 0) Assert.True(flare < 0.5f, $"push {i}: {flare} before its front is there");
            }
        });
        // The last one may still be on its way as it ends.
        Assert.All(most.Where((_, i) => StormCourse.Pushes[i] + StormCourse.Ring / StormCourse.FrontRuns + 0.5 < StormCourse.Over), m => Assert.True(m > 0.95f));
        Assert.True(most[1] > 0.95f);
    }

    [Fact]
    public void WhenItIsOverItSinksAndNothingIsLeft()
    {
        var screen = new Screen();
        var feels = Storms(screen, StormCourse.Over);
        feels.Hear(Over());
        var last = 1f;
        Runs(feels, screen, Zero + StormCourse.Over + Storm.Gone - 0.05, () =>
        {
            var ring = Ring(screen.One(DragonKinds.StormRing).Numbers[0]);
            Assert.True(ring.Grown <= last + 1e-4f);
            last = ring.Grown;
            Assert.Equal(StormCourse.Ring, ring.Far);
        });
        Assert.InRange(last, 0, 0.05f);
        Runs(feels, screen, Zero + StormCourse.Over + Storm.Gone + 0.1);
        Assert.Empty(screen.Now);
        Assert.False(feels.Any);
        Assert.All(screen.Loops, l => Assert.Equal(0, l.Loud));
    }

    /// <summary>The word that it is over gets lost, or is said twice: it ends all the same, once.</summary>
    [Theory]
    [InlineData(0), InlineData(2)]
    public void ItEndsByItselfAndOnlyOnce(int said)
    {
        var screen = new Screen();
        var feels = Storms(screen, StormCourse.Over);
        for (var i = 0; i < said; i++) feels.Hear(Over());
        Runs(feels, screen, Zero + StormCourse.Over + Storm.Gone + 1.2);
        Assert.Empty(screen.Now);
        Assert.Single(screen.All, s => s.Look == DragonKinds.StormRing);
        Assert.False(feels.Any);
    }

    // ------------------------------------------------------------------------------------------------- the wind

    [Fact]
    public void EachBeatSendsOutItsFront()
    {
        var screen = new Screen();
        Storms(screen, StormCourse.Over);
        foreach (var look in (string[])[DragonKinds.StormGust, DragonKinds.StormTorn])
        {
            var fronts = screen.All.Where(s => s.Look == look).ToArray();
            Assert.Equal(StormCourse.Pushes.Count, fronts.Length);
            Assert.All(fronts.Zip(StormCourse.Pushes), f => Assert.InRange(f.First.Since - Zero - f.Second, 0, 0.04));
            // Each is drawn until it is gone out there.
            Assert.All(fronts, f => Assert.True(f.Lasts > StormCourse.FrontTo / StormCourse.FrontRuns + 0.5));
        }
        Assert.Equal(StormCourse.Pushes.Count, screen.Cues.Count(c => c.Cue == DragonKinds.StormBeat && c.From == She));
        Assert.Single(screen.Cues, c => c.Cue == DragonKinds.StormLights);
    }

    /// <summary>She draws the air in until her first beat, and that is told in the effect's own seconds: both words have to agree on it.</summary>
    [Fact]
    public void TheAirIsDrawnInUntilSheBeats()
    {
        var screen = new Screen();
        var feels = Storms(screen, 0.5);
        var drawn = screen.One(DragonKinds.StormDrawn);
        Assert.InRange(drawn.Since + drawn.Numbers[0] - Zero, StormCourse.Pushes[0] - 0.04, StormCourse.Pushes[0] + 0.04);
        Runs(feels, screen, Zero + StormCourse.Pushes[0] + Storm.Lets + 0.1);
        Assert.DoesNotContain(screen.Now, s => s.Look == DragonKinds.StormDrawn);
    }

    /// <summary>What goes through the player's own view follows the gusts at their place, is less for who wins against them, and nothing for who wants none of it.</summary>
    [Fact]
    public void APlayerFeelsEachGustWhereTheyStand()
    {
        var most = 0.0;
        (double Knocked, float Rush) Feels(FlightFeel wanted, float? gains, float far = 12)
        {
            var (screen, rush) = (new Screen(far) { Feels = wanted }, 0f);
            most = 0;
            // Her last front comes past though it is over by then.
            Storms(screen, StormCourse.Over + 0.9, () =>
            {
                var t = screen.Clock - Zero;
                var gust = StormCourse.Gust(t, far) * StormCourse.Share(far);
                screen.Felt = gains is { } wins ? new(gust, Vector3.UnitX, wins) : null;
                if (t < StormCourse.Pushes[0] + 1) return;
                var line = screen.All.LastOrDefault(s => s.Look == DragonKinds.StormRush)?.Numbers[0] ?? 0;
                rush = Math.Max(rush, line);
                // The step before it is what a player hears of now.
                if (gust == 0 && StormCourse.Gust(t - 0.02, far) == 0) Assert.True(line < 0.03f, $"{t:0.00}: {line} between two gusts");
                most = Math.Max(most, screen.Trembles);
            });
            Assert.All(screen.Knocks, k => Assert.True(k.Way.X > 0.99f, "it presses outwards"));
            return (screen.Knocks.Sum(k => k.Metres), rush);
        }

        var stands = Feels(FlightFeel.Full, -4.5f);
        Assert.InRange(stands.Knocked, 0.9 * Storm.Presses * StormCourse.Pushes.Count, 1.01 * Storm.Presses * StormCourse.Pushes.Count);
        Assert.True(stands.Rush > 0.95f && most <= 0.12);
        var wins = Feels(FlightFeel.Full, 1.5f);
        Assert.InRange(wins.Knocked / stands.Knocked, Storm.Winning - 0.05, Storm.Winning + 0.05);
        Assert.InRange(wins.Rush, Storm.Winning - 0.05, Storm.Winning + 0.05);
        // Who isn't in it, and is pushed by nothing, feels it pass.
        var looksOn = Feels(FlightFeel.Full, null);
        Assert.InRange(looksOn.Knocked / stands.Knocked, Storm.Beside - 0.05, Storm.Beside + 0.05);
        Assert.InRange(looksOn.Rush, Storm.Beside - 0.05, Storm.Beside + 0.05);
        // Under her it is nearly still.
        Assert.True(Feels(FlightFeel.Full, -4.5f, 1).Knocked < 0.3 * stands.Knocked);
        Assert.Equal((0, 0f), Feels(FlightFeel.Off, -4.5f));
    }

    /// <summary>One hears the next gust coming: loud in it, far less between two, and the fire the nearer one is to it.</summary>
    [Fact]
    public void TheWindIsHeardAsItBlows()
    {
        var (screen, loud, still) = (new Screen(), new List<float>(), new List<float>());
        Storms(screen, StormCourse.Over, () =>
        {
            var t = screen.Clock - Zero;
            if (t < StormCourse.Pushes[1]) return;
            var both = screen.Loud(DragonKinds.StormWind) + screen.Loud(DragonKinds.StormHowl);
            if (StormCourse.Gust(t, 12) > 0.99f && StormCourse.Gust(t - 0.3, 12) > 0.99f) loud.Add(both);
            else if (StormCourse.Gust(t, 12) == 0 && StormCourse.Gust(t - 0.25, 12) == 0) still.Add(both);
        });
        Assert.True(loud.Count > 5 && still.Count > 5);
        Assert.True(loud.Average() > 1.7f * still.Average(), $"{loud.Average()} in it, {still.Average()} between");
        Assert.True(still.Min() > 0.05f);

        float Fire(float far)
        {
            var near = new Screen(far);
            Storms(near, 6);
            return near.Loud(DragonKinds.StormFire);
        }
        Assert.True(Fire(17) > 1.5f * Fire(3));
    }

    // ------------------------------------------------------------------------------------------------- when it goes otherwise

    /// <summary>Struck down in the middle of it: no wind, no more fronts, and those on their way fade at once. The ring sinks.</summary>
    [Theory]
    [InlineData(nameof(DragonDoes.Crashes)), InlineData(nameof(DragonDoes.Dazed)), InlineData(nameof(DragonDoes.Dies)), InlineData(nameof(DragonDoes.Storm))]
    public void StruckDownAllOfItStops(string what)
    {
        var how = Enum.Parse<DragonDoes>(what);
        var screen = new Screen();
        var struck = StormCourse.Pushes[2] + 0.5;
        var feels = Storms(screen, struck);
        Assert.Equal(1, screen.Now.Count(s => s.Look == DragonKinds.StormGust && s.Numbers[0] == 0 && screen.Clock - s.Since < 1));
        feels.Hear(how == DragonDoes.Storm ? Over() : new DragonFeltWord(how, DragonPhase.Now, She, Under, default, 1));
        Runs(feels, screen, Zero + struck + Storm.Breaks / 2);
        Assert.All(screen.Now.Where(s => s.Look is DragonKinds.StormGust or DragonKinds.StormTorn), s => Assert.InRange(s.Numbers[0], -0.7f, -0.3f));
        Runs(feels, screen, Zero + struck + Storm.Breaks + 0.05);
        Assert.DoesNotContain(screen.Now, s => s.Look is DragonKinds.StormGust or DragonKinds.StormTorn or DragonKinds.StormBlows);
        Assert.NotNull(screen.One(DragonKinds.StormRing));
        Runs(feels, screen, Zero + struck + Storm.Gone + 0.1);
        Assert.Equal(3, screen.All.Count(s => s.Look == DragonKinds.StormGust));
        Assert.DoesNotContain(screen.Now, s => s.Look.StartsWith("dragon-storm", StringComparison.Ordinal));
        // The third front never got to them.
        Assert.Equal(2, screen.Knocks.Count);
    }

    [Fact]
    public void AStormThatDoesNotComeTakesItsSignWithIt()
    {
        var screen = new Screen();
        var feels = Storms(screen, -0.5);
        Assert.Equal(Whole.Order(), screen.Now.Select(s => s.Look).Where(l => l != DragonKinds.StormLight).Order());
        feels.Hear(Over());
        Runs(feels, screen, Zero + 5);
        Assert.Empty(screen.Now);
        Assert.DoesNotContain(screen.All, s => s.Look is DragonKinds.StormGust or DragonKinds.StormBlows);
        Assert.False(feels.Any);
    }

    /// <summary>Somebody comes near in the middle of it, or missed its sign: the ring is where it is for everybody, and only the fronts still to come are theirs.</summary>
    [Fact]
    public void WhoComesLateSeesWhatIsStillToCome()
    {
        var screen = new Screen { Clock = Zero };
        var feels = new DragonFeels(screen);
        feels.Hear(Now());
        feels.Hear(Now());
        feels.Step(Zero);
        Runs(feels, screen, Zero + 4);
        Assert.Single(screen.All, s => s.Look == DragonKinds.StormRing);
        Assert.Equal((StormCourse.Ring, 1f), (Ring(screen.One(DragonKinds.StormRing).Numbers[0]).Far, Ring(screen.One(DragonKinds.StormRing).Numbers[0]).Grown));
        // The next one, later: again a whole storm.
        feels.Hear(Over());
        Runs(feels, screen, Zero + 5);
        feels.Hear(Sign());
        Runs(feels, screen, Zero + 5.5);
        Assert.Equal(Course.RingAt(-2), Ring(screen.One(DragonKinds.StormRing).Numbers[0]).Far, 0.3f);
        feels.End();
        Assert.Empty(screen.Now);
    }

    /// <summary>Somebody leaves the world in the middle of it. In the menu no step comes; at the first one of the next world the ring, the wind and its sound are gone, and what that world's server has said meanwhile counts.</summary>
    [Fact]
    public void WhoLeavesTheWorldTakesNothingOfItAlong()
    {
        var screen = new Screen();
        var feels = Storms(screen, 5);
        Assert.NotEmpty(screen.Now);
        Assert.Contains(screen.Loops, l => l.Loud > 0);
        feels.Hear(Over());
        feels.WorldLeft();
        Assert.True(feels.Any);
        screen.Clock += 2;
        feels.Step(screen.Clock);
        Assert.Empty(screen.Now);
        Assert.All(screen.Loops, l => Assert.Equal(0, l.Loud));
        Assert.False(feels.Any);
        // And one that begins there while they come in.
        feels.WorldLeft();
        feels.Hear(Sign());
        feels.Step(screen.Clock);
        Assert.Single(screen.Now, s => s.Look == DragonKinds.StormRing);
        feels.End();
        Assert.Empty(screen.Now);
    }

    /// <summary>The picture hung through two beats: their fronts are long gone and none is sent after them.</summary>
    [Fact]
    public void AfterAPictureThatHungNoFrontComesLate()
    {
        var screen = new Screen();
        var feels = Storms(screen, StormCourse.Pushes[0] + 0.1);
        screen.Clock = Zero + StormCourse.Pushes[2] + 0.6;
        feels.Step(screen.Clock);
        Assert.Single(screen.All, s => s.Look == DragonKinds.StormGust);
        Assert.InRange(screen.Knocks.Count, 0, 1);
    }

    /// <summary>A server that shows less: the ring and the fronts are what one has to see, and stay whole.</summary>
    [Fact]
    public void WithLessTheRingAndTheFrontsStay()
    {
        var screen = new Screen();
        Storms(screen, StormCourse.Over, as_: w => w with { Less = true });
        Assert.Contains(screen.All, s => s.Look == DragonKinds.StormRing);
        Assert.Equal(StormCourse.Pushes.Count, screen.All.Count(s => s.Look == DragonKinds.StormGust));
        Assert.DoesNotContain(screen.All, s => s.Look is DragonKinds.StormLicks or DragonKinds.StormTorn);
        Assert.Single(screen.All, s => s.Look == DragonKinds.StormLight);
    }

    // ------------------------------------------------------------------------------------------------- on the ground as it is

    /// <summary>Seven bearings, from +z on by way of +x, as shaders/storm_places.hlsli counts them.</summary>
    [Fact]
    public void AllOfItLiesOnTheGroundAsItIs()
    {
        // It rises towards +x, one metre in eight.
        var slope = new Host { Floor = (x, _) => 100 + 0.125 * x };
        var word = Now(slope);
        Assert.Equal(7, word.Ground.Count);
        var screen = new Screen { Clock = Zero - StormCourse.Sign };
        var feels = new DragonFeels(screen);
        feels.Hear(Sign(slope));
        feels.Step(screen.Clock);
        void Fits(float[] numbers)
        {
            for (var i = 0; i < 28; i++)
                foreach (var far in (float[])[8, 19, 27, 38])
                {
                    var bearing = Math.Tau * i / 28;
                    Assert.InRange(Storm.Height(numbers[1..], bearing, far) - 0.125 * far * Math.Sin(bearing), -0.55, 0.55);
                }
        }
        Fits(screen.One(DragonKinds.StormRing).Numbers);
        Runs(feels, screen, Zero);
        feels.Hear(word);
        Runs(feels, screen, Zero + StormCourse.Pushes[0] + 0.3);
        foreach (var look in (string[])[DragonKinds.StormRing, DragonKinds.StormLicks, DragonKinds.StormGust, DragonKinds.StormBlows]) Fits(screen.Now.Last(s => s.Look == look).Numbers);
        // The light stands over the slope as well.
        Assert.All(screen.Now.Where(s => s.Look == DragonKinds.StormLight), l => Assert.InRange(l.At.Y - 100 - 0.125 * (l.At.X - Under.X), 1.5, 3));
        // Where nobody knows the ground it is as beside that place, and level where nobody knows any.
        Assert.All(Now(new Host { Floor = (_, _) => null }).Ground, g => Assert.Equal(0, g));
        Assert.Empty(Over().Ground);
    }

    /// <summary>The same bearing on any turn in either direction reads the same ground height.</summary>
    [Fact]
    public void HeightRepeatsAtEveryFullTurn()
    {
        var slope = new Host { Floor = (x, z) => 100 + 0.125 * x + 0.08 * z };
        var near = Now(slope).Ground;
        var words = Storm.Words(near, [.. near.Select(h => h * Storm.Wide / StormCourse.Ring)]);
        foreach (var far in (float[])[8, StormCourse.Ring, 32])
        {
            for (var i = 0; i < 28; i++)
            {
                var bearing = Math.Tau * i / 28;
                var expected = Storm.Height(words, bearing, far);
                foreach (var turns in (int[])[-3, -2, -1, 1, 2, 3])
                    Assert.Equal(expected, Storm.Height(words, bearing + turns * Math.Tau, far), 1e-4f);
            }
            foreach (var bearing in (double[])[-7.59, -7.0, -6.5, -Math.Tau, -1e-16])
                Assert.Equal(Storm.Height(words, bearing + 2 * Math.Tau, far), Storm.Height(words, bearing, far), 1e-4f);
        }
    }

    /// <summary>Circling the middle in either direction keeps the storm visible and its lights over the ground.</summary>
    [Theory]
    [InlineData(-1, 3), InlineData(1, 3), InlineData(-1, 10)]
    public void CirclingTheMiddleKeepsTheStormAndItsLightsOverTheGround(int way, float radius)
    {
        var slope = new Host { Floor = (x, z) => 100 + 0.125 * x + 0.08 * z };
        var angle = way * 3.0;
        var screen = new Screen { Clock = Zero - StormCourse.Sign, Stands = At(angle) };
        var feels = new DragonFeels(screen);
        feels.Hear(Sign(slope));
        feels.Step(screen.Clock);
        void Step()
        {
            angle += way * 1.2 / 60.0;
            screen.Stands = At(angle);
            Assert.NotNull(screen.One(DragonKinds.StormRing));
            var lights = screen.Now.Where(s => s.Look == DragonKinds.StormLight).ToArray();
            Assert.Equal(3, lights.Length);
            Assert.All(lights, l => Assert.InRange(l.At.Y - (100 + 0.125 * (l.At.X - Under.X) + 0.08 * (l.At.Z - Under.Z)), 1.5, 3));
        }
        Runs(feels, screen, Zero, Step);
        feels.Hear(Now(slope));
        Runs(feels, screen, Zero + 6, Step);
        feels.End();
        Assert.Empty(screen.Now);

        WorldPosition At(double bearing) => new(Under.X + radius * Math.Sin(bearing), Under.Y, Under.Z + radius * Math.Cos(bearing));
    }

    /// <summary>In the air no wing of hers lies on the ground or is dragged over it: the front of the storm is the wind, and on the ground all is as it was.</summary>
    [Theory]
    [InlineData(StormCourse.FrontTo, true), InlineData(12, false)]
    public void APushFromAboveIsWindAlone(float reach, bool above)
    {
        var screen = new Screen { Clock = 10 };
        var feels = new DragonFeels(screen);
        feels.Hear(Word(new DragonSign(DragonDoes.Gust, DragonPhase.Now, She, Under, Vector3.UnitZ, reach)));
        Runs(feels, screen, 12);
        Assert.Equal(!above, screen.All.Any(s => s.Look == DragonKinds.GustThuds));
        Assert.Equal(!above, screen.All.Any(s => s.Look == DragonKinds.GustWind));
        Assert.True(screen.Hardest > 0.01);
    }

    // ------------------------------------------------------------------------------------------------- the shaders go by the same numbers

    [Fact]
    public void TheShadersCountAsTheCourseDoes()
    {
        var places = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders", "storm_places.hlsli")) + File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders", "gust.hlsl"));
        double Of(string name) => double.Parse(Regex.Match(places, $@"\b{name} = ([0-9.]+)f").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Equal((StormCourse.Ring, Storm.Wide), (Of("Stands"), Of("Wide")));
        Assert.Equal((StormCourse.FrontRuns, StormCourse.FrontTo), (Of("Fast"), Of("Ends")));
    }

    /// <summary>The game counts 1,200 pieces at once as what a fight may cost: the ring, the draught or two fronts, the wind, and room for the burning ground behind the ring.</summary>
    [Fact]
    public void AllOfItAtOnceStaysWithinItsRoom()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip });
        int Of(string look) => doc.RootElement.GetProperty("vfx").GetProperty(look).GetProperty("particles").EnumerateArray().Sum(p => p.GetProperty("maxCount").GetInt32());
        var (ring, front) = (Math.Max(Of(DragonKinds.StormRing), Of(DragonKinds.StormRingDay)) + Of(DragonKinds.StormLicks), Of(DragonKinds.StormGust) + Of(DragonKinds.StormTorn));
        Assert.InRange(ring + Of(DragonKinds.StormDrawn), 1, 1200);
        Assert.InRange(ring + 2 * front + Of(DragonKinds.StormBlows) + Of(DragonKinds.StormRush), 1, 1200);
    }
}
