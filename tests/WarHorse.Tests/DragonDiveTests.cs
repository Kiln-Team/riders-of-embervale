// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her dive on one player's screen (<see cref="DiveSeen"/>): she burns up into the clouds, is an ember at the top, burns hotter in every second of her fall, the place is shown, the blow comes with its sounds, and nothing of it outlives her.</summary>
public sealed class DragonDiveTests
{
    private static readonly WorldPosition Place = new(1000, 100, 2000);
    private static readonly EntityId She = new(7);
    /// <summary>She is at the top; and she strikes.</summary>
    private const double Tops = 10;
    private static readonly double Strikes = Tops + DiveSeen.Whole;
    private static readonly string[] OnHer = [DragonKinds.DiveFire, DragonKinds.DiveStreak, DragonKinds.DiveLight, DragonKinds.DiveKindles, DragonKinds.DiveLicks, DragonKinds.DiveRim, DragonKinds.DiveLamp, DragonKinds.RageComet, DragonKinds.RageHead, DragonKinds.RageShine];
    private static readonly string[] Blow = [DragonKinds.RageWhite, DragonKinds.RageBall, DragonKinds.DiveFront, DragonKinds.DiveStones, DragonKinds.DiveCloud, DragonKinds.DiveEmbers];

    /// <summary>The screen of somebody who sees her climb as her course has it, and fall: she hangs 240 m up for a second, falls faster and faster, and strikes at 78 m/s.</summary>
    private sealed class Screen : IFeltScreen
    {
        internal sealed class Seen(string look, double since, double? lasts)
        {
            internal readonly string Look = look;
            internal readonly double Since = since;
            internal readonly double? Lasts = lasts;
            internal readonly List<(double At, float[] Numbers)> Told = [];
            internal WorldPosition At;
            internal Quaternion Turn;
            internal float Share = 1, Shines = 1, Size = 1;
            internal IReadOnlyList<float> Ground = [];
            internal double Ended = double.PositiveInfinity;
            /// <summary>All of it at once, also what lasts by itself.</summary>
            internal bool Gone;
        }

        internal readonly List<Seen> All = [];
        internal readonly List<(string Cue, WorldPosition From, double At)> Heard = [];
        internal readonly List<(double At, double Loud)> Roar = [];
        internal double Clock, RoarEnds = double.PositiveInfinity, Shaken;
        internal bool Drawn = true;
        /// <summary>From where this player looks: so far to the side of the place.</summary>
        internal float Aside = 25;

        internal IEnumerable<Seen> Of(string look) => All.Where(s => s.Look == look);
        internal Seen One(string look) => Assert.Single(Of(look));
        internal IEnumerable<string> Burning => All.Where(s => s.Ended > Clock && OnHer.Contains(s.Look)).Select(s => s.Look);

        /// <summary>How high over the place her breast is, and how fast it goes up.</summary>
        internal static (double Up, float Goes) Flies(double t)
        {
            if (t < Tops) return (2 + RageCourse.Up(Climbs(t)), (RageCourse.Up(Climbs(t) + 0.01f) - RageCourse.Up(Climbs(t) - 0.01f)) / 0.02f);
            var (falls, lasts) = (t - Tops - 1, DiveSeen.Whole - 1);
            // She lies there.
            if (falls >= lasts) return (2, 0);
            var pulls = 2 * RageCourse.High / (lasts * lasts);
            return falls <= 0 ? (2 + RageCourse.High, 0) : (2 + RageCourse.High - pulls / 2 * falls * falls, (float)(-pulls * falls));

            static float Climbs(double t) => (float)(t - Tops + RageCourse.Rises);
        }

        public (WorldPosition At, Vector3 Goes)? Flying(EntityId body, Slot slot)
        {
            Assert.Equal(She, body);
            if (!Drawn) return null;
            var (up, goes) = Flies(Clock);
            var on = slot switch { Slot.Chest => 0f, Slot.Pelvis => -5, Slot.Generic03 => 4, Slot.Head => 6, Slot.ArmL or Slot.HandL or Slot.FootRL or Slot.Block or Slot.HandR or Slot.FootRR => 1, _ => throw new InvalidOperationException($"{slot}") };
            // As she hangs her neck points ahead and up; as she climbs straight up, and as she falls straight down.
            var way = Math.Abs(goes) > 5 ? Vector3.UnitY * Math.Sign(goes) : Vector3.Normalize(new(1, 1, 0));
            // Her wings are out to both sides: shoulder, elbow, the foremost finger.
            var aside = slot switch { Slot.ArmL => 1f, Slot.HandL => 5, Slot.FootRL => 11, Slot.Block => -1, Slot.HandR => -5, Slot.FootRR => -11, _ => 0 };
            // Her elbows hang under the line from her shoulders to her wrists.
            if (slot is Slot.HandL or Slot.HandR) up -= Hangs;
            return (new(Place.X + way.X * on, Place.Y + up + way.Y * on, Place.Z + aside), new(0, goes, 0));
        }

        internal const float Hangs = 1.5f;

        public WorldPosition? Here() => Place with { Z = Place.Z + Aside };
        public FlightFeel Wanted => FlightFeel.Full;
        public bool Flashes { get; init; } = true;
        public float Day { get; init; }
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way) { (mouth, way) = (Place, Vector3.UnitZ); return JawsSeen.Nowhere; }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => New(look, at, turn, size, null);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => Show(look, at, turn, size, number0, number7, lasts, 1);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts, float share)
        {
            Assert.DoesNotContain(look, OnHer);
            var seen = New(look, at, turn, size, lasts);
            seen.Told.Add((Clock, [number0]));
            seen.Share = share;
            return Handle;
        }
        public VfxHandle Lies(string look, WorldPosition at, float size, float number0, IReadOnlyList<float> ground, double? lasts, float share)
        {
            Show(look, at, Quaternion.Identity, size, number0, float.NaN, lasts, share);
            All[^1].Ground = ground;
            return Handle;
        }
        public VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines)
        {
            Assert.Contains(look, OnHer);
            var seen = New(look, at, turn, size, IFeltScreen.UntilStops);
            seen.Told.Add((Clock, numbers.ToArray()));
            seen.Shines = shines;
            return Handle;
        }
        public VfxHandle Wear(string look, EntityId body, Slot slot) => throw new InvalidOperationException(look);
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) => (There(look).At, There(look).Turn) = (at, turn);
        public void Tells(VfxHandle look, ReadOnlySpan<float> numbers)
        {
            foreach (var number in numbers) Assert.True(float.IsFinite(number));
            There(look).Told.Add((Clock, numbers.ToArray()));
        }
        public void Shines(VfxHandle light, float much) => There(light).Shines = much;
        public void CallsOff(VfxHandle look) => throw new InvalidOperationException("a number told as a look is stopped never gets to it");
        public void Gone(VfxHandle look) => (There(look).Gone, There(look).Ended) = (true, Clock);
        public void Stops(VfxHandle look) => There(look).Ended = Clock;
        public void Shake(double now, double metres, double hertz, double down) => Shaken = Math.Max(Shaken, metres);
        public void Knock(double now, Vector3 way, double metres, bool thrown) { }
        public void Sounds(DragonCue cue, WorldPosition from, double loud) => Heard.Add((cue.Cue, from, Clock));
        public SoundHandle Loops(DragonCue cue, EntityId on, double loud)
        {
            Assert.Equal((ChargeSeen.Fire, She), (cue, on));
            Assert.Empty(Roar);
            Roar.Add((Clock, loud));
            return new(1);
        }
        public void Louder(SoundHandle loop, double loud) => Roar.Add((Clock, loud));
        public void Quiet(SoundHandle loop) => RoarEnds = Clock;

        private VfxHandle Handle => new((uint)All.Count);
        private Seen There(VfxHandle look)
        {
            var one = All[(int)look.Value - 1];
            Assert.True(one.Ended == double.PositiveInfinity, $"{one.Look} is told something though it is gone");
            return one;
        }
        private Seen New(string look, WorldPosition at, Quaternion turn, float size, double? lasts)
        {
            Seen seen = new(look, Clock, lasts) { At = at, Turn = turn, Size = size };
            All.Add(seen);
            return seen;
        }
    }

    private static DragonFeltWord Says(DragonDoes what, DragonPhase phase, double seconds = 0, bool less = false, float hard = 1) =>
        new(what, phase, She, Place, Vector3.UnitX, hard, DragonNumbers.MadeAt) { Seconds = (float)seconds, Less = less, Ground = [1, 2, 3, 4, 5, 6, 7] };

    /// <summary>One whole dive as the server says it: the top, a moment later the place, and the blow.</summary>
    private sealed class Game
    {
        internal readonly Screen Screen;
        internal readonly DragonFeels Feels;
        private readonly List<(double At, DragonFeltWord Word)> _says = [];
        private double _clock;
        internal Game(bool flashes = true, float day = 0, double from = Tops - 0.1) => (_clock, Feels) = (from, new(Screen = new() { Flashes = flashes, Day = day }));
        internal Game Hears(double at, DragonFeltWord word) { _says.Add((at, word)); return this; }
        internal static Game Whole(bool less = false) => new Game().Hears(Tops, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole, less)).Hears(Strikes - RageCourse.Fixed, Says(DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed, less)).Hears(Strikes, Says(DragonDoes.Bomb, DragonPhase.Now, less: less));
        internal Game Runs(double to)
        {
            for (; _clock <= to; _clock += 1 / 60.0)
            {
                foreach (var said in _says.Where(s => s.At <= _clock).ToArray()) { Feels.Hear(said.Word); _says.Remove(said); }
                Screen.Clock = _clock;
                Feels.Step(_clock);
            }
            return this;
        }
    }

    [Fact]
    public void AtTheTopTheFireKindlesInHerAndInEverySecondOfHerFallSheBurnsHotter()
    {
        var game = Game.Whole().Runs(Tops + 0.7);
        // She hangs there: she is an ember, with the fire in her throat, small flames on both her wings, and the red sky on her edges.
        Burn(game, DragonKinds.DiveFire, DragonKinds.DiveStreak, DragonKinds.DiveLight, DragonKinds.DiveKindles, DragonKinds.DiveLicks, DragonKinds.DiveLicks, DragonKinds.DiveRim);
        game.Runs(Strikes - 0.05);
        Burn(game, DragonKinds.DiveFire, DragonKinds.DiveStreak, DragonKinds.DiveLight, DragonKinds.RageComet, DragonKinds.RageHead, DragonKinds.RageShine);
        var fire = game.Screen.One(DragonKinds.DiveFire).Told;
        double Hot(double left) => fire.First(f => f.At >= Strikes - left).Numbers[0];
        // White long before the end, so that one sees from right under her that she comes; and never colder than a moment before.
        Assert.InRange(Hot(7), 0.1, 0.16);
        Assert.InRange(Hot(5.5), 0.2, 0.4);
        Assert.InRange(Hot(4), 0.6, 0.8);
        Assert.InRange(Hot(2.2), 0.95, 1);
        Assert.All(fire.Zip(fire.Skip(1)), two => Assert.True(two.Second.Numbers[0] >= two.First.Numbers[0] - 1e-4));
        // Its light goes with it, and so does its roar.
        Assert.InRange(game.Screen.One(DragonKinds.DiveLight).Shines, 0.9f, 1);
        Assert.True(game.Screen.Roar[^1].Loud > 0.9 && game.Screen.Roar[0].Loud < 0.3 && game.Screen.RoarEnds == double.PositiveInfinity);
    }

    private static void Burn(Game game, params string[] looks) => Assert.Equal(looks.Order(), game.Screen.Burning.Order());

    /// <summary>One whole dive with the climb before it, which the server says as she springs.</summary>
    private static Game Climbs(float day = 0, bool less = false, double late = 0) => new Game(day: day, from: Tops - RageCourse.Rises - 0.1).Hears(Tops - RageCourse.Rises, Says(DragonDoes.Tops, DragonPhase.Sign, RageCourse.Rises, less))
        .Hears(Tops + late, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole, less)).Hears(Strikes - RageCourse.Fixed + late, Says(DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed, less)).Hears(Strikes + late, Says(DragonDoes.Bomb, DragonPhase.Now, less: less));

    /// <summary>Not before the second stroke of her wings, and then all at once: she is a rocket until the clouds have her. Behind them she is an ember, and that fire is the one she falls with.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void WithTheSecondStrokeSheBurnsUpIntoTheCloudsAndIsAnEmberBehindThem(bool less)
    {
        var game = Climbs(less: less).Runs(Strikes - 10.55);
        Assert.Empty(game.Screen.All);
        Assert.Empty(game.Screen.Roar);
        game.Runs(Strikes - 9.5);
        Burn(game, less ? [DragonKinds.DiveFire, DragonKinds.DiveLight] : [DragonKinds.DiveFire, DragonKinds.DiveLight, DragonKinds.DiveStreak]);
        var fire = game.Screen.One(DragonKinds.DiveFire);
        Assert.InRange(fire.Since, Strikes - 10.5, Strikes - 10.4);
        Assert.InRange(fire.Told[^1].Numbers[0], 0.89, 1);
        // As loud as in the film: it dies down again before she is through the clouds, and comes back as she falls.
        Assert.InRange(game.Screen.Roar[^1].Loud, 0.5, 0.6);
        // Up along the way she goes.
        Assert.True(Vector3.Distance(Vector3.UnitY, Vector3.Transform(Vector3.UnitZ, fire.Turn)) < 0.01f);
        game.Runs(Strikes - 7.5);
        Assert.InRange(fire.Told[^1].Numbers[0], 0.1, 0.25);
        Assert.InRange(game.Screen.Roar[^1].Loud, 0, 0.02);
        Assert.All(fire.Told.Where(t => t.At > Strikes - 8.9).Zip(fire.Told.Where(t => t.At > Strikes - 8.9).Skip(1)), two => Assert.True(two.Second.Numbers[0] <= two.First.Numbers[0] + 1e-4));
        // It never goes out: the same fire is there until she strikes.
        game.Runs(Strikes - 0.05);
        Assert.Equal(double.PositiveInfinity, game.Screen.One(DragonKinds.DiveFire).Ended);
        Assert.All(fire.Told.Where(t => t.At > Strikes - 10.3), t => Assert.True(t.Numbers[0] > 0.1));
        game.Runs(Strikes + 12);
        Assert.False(game.Feels.Any);
    }

    /// <summary>She may be at the top a moment later than it was said, and then all of her fall is later; or never.</summary>
    [Fact]
    public void ATopThatComesLateOrNeverIsWaitedForAndGivenUp()
    {
        var late = Climbs(late: 0.6).Runs(Tops + 0.55);
        // Until it is said that she is there she hangs as she does in the moment before it.
        var throat = late.Screen.One(DragonKinds.DiveKindles);
        Assert.Equal(throat.Told.Last(t => t.At < Tops + 0.02).Numbers[0], throat.Told[^1].Numbers[0], 2);
        late.Runs(Strikes + 0.62);
        Assert.InRange(throat.Ended, Strikes + 0.6 - 4.6, Strikes + 0.6 - 4.4);
        Assert.InRange(late.Screen.One(DragonKinds.RageBall).Since, Strikes + 0.6, Strikes + 0.63);
        foreach (var said in (bool[])[true, false])
        {
            var never = new Game(from: Tops - RageCourse.Rises).Hears(Tops - RageCourse.Rises, Says(DragonDoes.Tops, DragonPhase.Sign, RageCourse.Rises));
            if (said) never.Hears(Tops, Says(DragonDoes.Tops, DragonPhase.Over));
            never.Runs(Tops - 0.1);
            Assert.NotEmpty(never.Screen.Burning);
            never.Runs(said ? Tops + 0.05 : Tops + DiveSeen.Late + 0.05);
            Assert.Empty(never.Screen.Burning);
            Assert.False(never.Feels.Any);
            Assert.True(never.Screen.RoarEnds <= never.Screen.Clock);
            never.Runs(Strikes + 1);
            Assert.Empty(never.Screen.Heard);
        }
    }

    /// <summary>What the red sky does to the picture by day leaves nothing of her shaded side: from the moment she opens her wings up there until they have their own view back, and only then, a light of our own stands before and under her. At night there is none.</summary>
    [Theory]
    [InlineData(0f, 0f), InlineData(0.05f, 0f), InlineData(0.25f, 0.5f), InlineData(0.5f, 1f), InlineData(1f, 1f)]
    public void ByDayALightOfOurOwnShowsHerInTheShotAndOnlyThere(float day, float much)
    {
        var game = Climbs(day: day).Runs(Strikes - RageCourse.Opens - 0.02);
        Assert.Empty(game.Screen.Of(DragonKinds.DiveLamp));
        game.Runs(Tops - 0.3);
        if (much == 0)
        {
            game.Runs(Strikes + 1);
            Assert.Empty(game.Screen.Of(DragonKinds.DiveLamp));
            return;
        }
        var lamp = game.Screen.One(DragonKinds.DiveLamp);
        Assert.InRange(lamp.Since, Strikes - RageCourse.Opens, Strikes - RageCourse.Opens + 0.1);
        Assert.InRange(lamp.Shines, much - 0.011f, much + 0.001f);
        // Ahead of her as she looks (to X), and under her breast.
        var breast = Place.Y + Screen.Flies(game.Screen.Clock).Up;
        Assert.InRange(lamp.At.X - Place.X, 8.9, 9.1);
        Assert.InRange(lamp.At.Y - breast, -6.1, -5.9);
        game.Runs(Strikes - 5.9);
        Assert.InRange(lamp.Ended, Strikes - RageCourse.Back - 0.1, Strikes - RageCourse.Back + 0.02);
        Assert.Single(game.Screen.Of(DragonKinds.DiveLamp));
    }

    /// <summary>She turns in her fall for how she strikes. The film doesn't: its light stays on the side of her that one sees.</summary>
    [Fact]
    public void TheLightOfTheShotStaysThereWhenSheStrikesAnotherWay()
    {
        var game = new Game(day: 1, from: Tops - RageCourse.Rises - 0.1).Hears(Tops - RageCourse.Rises, Says(DragonDoes.Tops, DragonPhase.Sign, RageCourse.Rises))
            .Hears(Tops, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole) with { Way = Vector3.UnitZ }).Hears(Strikes - RageCourse.Fixed, Says(DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed) with { Way = Vector3.UnitZ });
        game.Runs(Strikes - RageCourse.Back - 0.2);
        Assert.InRange(game.Screen.One(DragonKinds.DiveLamp).At.X - Place.X, 8.9, 9.1);
    }

    /// <summary>What everybody sees of her from below: as soon as they have their own view back a head of fire with a tail, and the light on the ground where she will strike. All of it grows until she is there.</summary>
    [Fact]
    public void FromTheMomentTheyHaveTheirOwnViewBackAFireGrowsRoundHerAndTheGroundGetsLight()
    {
        var game = Climbs().Runs(Strikes - 6.35);
        Assert.DoesNotContain(game.Screen.Burning, look => look is DragonKinds.RageComet or DragonKinds.RageHead or DragonKinds.RageShine);
        game.Runs(Strikes - RageCourse.Back);
        var (comet, head, shine) = (game.Screen.One(DragonKinds.RageComet), game.Screen.One(DragonKinds.RageHead), game.Screen.One(DragonKinds.RageShine));
        // It is there in the first picture that is their own again, and small.
        Assert.All((Screen.Seen[])[comet, head, shine], s => Assert.InRange(s.Since, Strikes - 6.31, Strikes - RageCourse.Back));
        Assert.InRange(comet.Told[^1].Numbers[0], 0.45, 0.55);
        Assert.InRange(shine.Shines, 0.01f, 0.1f);
        game.Runs(Strikes - 0.02);
        foreach (var grows in (Screen.Seen[])[comet, head]) Assert.All(grows.Told.Zip(grows.Told.Skip(1)), two => Assert.True(two.Second.Numbers[0] >= two.First.Numbers[0]));
        Assert.InRange(comet.Told[^1].Numbers[0], 0.98, 1);
        Assert.InRange(head.Told[^1].Numbers[0], 1.95, 2);
        Assert.InRange(shine.Shines, 1.2f, 1.33f);
        // The one on her, with its tail along the way she goes; the other where she will strike.
        Assert.Equal((Place.Y + Screen.Flies(game.Screen.Clock).Up, Place), (comet.At.Y, shine.At));
        Assert.Equal((0, Screen.Flies(game.Screen.Clock).Goes, 0), (comet.Told[^1].Numbers[1], comet.Told[^1].Numbers[2], comet.Told[^1].Numbers[3]));
    }

    /// <summary>Whoever stands right under her would look along the tail and see none: for them it is laid a little to the side.</summary>
    [Theory]
    [InlineData(1f), InlineData(-1f), InlineData(60f)]
    public void WhoeverStandsRightUnderHerSeesHerTailToo(float aside)
    {
        var game = Game.Whole();
        game.Screen.Aside = aside;
        game.Runs(Strikes - 1);
        var told = game.Screen.One(DragonKinds.RageComet).Told;
        Assert.All(told, t => Assert.Equal((0f, Math.Sign(aside)), (t.Numbers[5], Math.Sign(t.Numbers[6]))));
        Assert.InRange(Math.Abs(told[0].Numbers[6]), 18, 20);
        Assert.InRange(Math.Abs(told[^1].Numbers[6]), 9, 13);
    }

    [Fact]
    public void ItIsDayBetweenTheHoursTheGameSays()
    {
        Assert.Equal((1, 0), (DiveSeen.Day(14, 6, 22), DiveSeen.Day(2, 6, 22)));
        Assert.InRange(DiveSeen.Day(6, 6, 22), 0.1, 0.2);
        Assert.Equal(DiveSeen.Day(6, 6, 22), DiveSeen.Day(22, 6, 22), 3);
        Assert.Equal(0.5f, DiveSeen.Day(3, 0, 0));
    }

    [Fact]
    public void SmallFlamesStandOnTheBonesOfHerWingsAndStreamBackAsSheTipsOver()
    {
        var game = Climbs().Runs(Tops - 0.4);
        var wings = game.Screen.Of(DragonKinds.DiveLicks).ToArray();
        Assert.Equal(2, wings.Length);
        foreach (var wing in wings)
        {
            var side = Math.Sign(wing.At.Z - Place.Z);
            Assert.Equal(1, Math.Abs(wing.At.Z - Place.Z), 3);
            var told = wing.Told[^1].Numbers;
            // Its elbow 4 m out and the joint of its finger 10 m from the shoulder, both seen from there.
            Assert.Equal((Math.Round(Math.Sqrt(16 + Screen.Hangs * Screen.Hangs), 2), 10), (Math.Round(new Vector3(told[2], told[3], told[4]).Length(), 2), Math.Round(new Vector3(told[5], told[6], told[7]).Length(), 2)));
            var finger = Vector3.Transform(new(told[5], told[6], told[7]), wing.Turn);
            Assert.True(Vector3.Distance(new(0, 0, 10 * side), finger) < 0.01f, $"{finger}");
            Assert.Equal(0, told[1]);
        }
        Assert.NotEqual(wings[0].At.Z, wings[1].At.Z);
        // From the moment she tips over they stream back along her, all of them soon.
        Assert.Equal((0, 0, 1), (DiveSeen.Streams(DiveSeen.TipsOver - 0.5), DiveSeen.Streams(DiveSeen.TipsOver), DiveSeen.Streams(DiveSeen.TipsOver + 0.6)));
        game.Runs(Tops + DiveSeen.TipsOver + 0.65);
        Assert.All(wings, w => Assert.Equal(1, w.Told[^1].Numbers[1]));
        Assert.Equal(1, game.Screen.One(DragonKinds.DiveKindles).Told[^1].Numbers[5]);
        game.Runs(Strikes - 0.05);
        Assert.DoesNotContain(DragonKinds.DiveLicks, game.Screen.Burning);
    }

    [Fact]
    public void WhoeverWantsFewerEffectsSeesHerBurnAndThePlaceGlowWithoutWhatIsOnlyShow()
    {
        var game = Game.Whole(less: true).Runs(Tops + 0.7);
        Burn(game, DragonKinds.DiveFire, DragonKinds.DiveLight, DragonKinds.DiveKindles, DragonKinds.DiveRim);
        game.Runs(Strikes - 0.05);
        // The fire that says from where she comes, and the light that says where to, are there for everybody.
        Burn(game, DragonKinds.DiveFire, DragonKinds.DiveLight, DragonKinds.RageComet, DragonKinds.RageHead, DragonKinds.RageShine);
        Assert.Single(game.Screen.Of(DragonKinds.DiveSign));
        Assert.Single(game.Screen.Of(DragonKinds.DiveEdge));
    }

    [Fact]
    public void ItBurnsWhereSheIsAndTheWaySheGoes()
    {
        var game = Game.Whole().Runs(Tops + 0.9);
        // While she hangs it goes by the way she is stretched: her nose lies straight ahead, 6 m to her head and a hand's breadth more.
        var kindles = game.Screen.One(DragonKinds.DiveKindles);
        Near(Vector3.Normalize(new(1, 1, 0)), Vector3.Transform(Vector3.UnitZ, kindles.Turn));
        Near(new(0, 0, 7.1f), new(kindles.Told[^1].Numbers[2], kindles.Told[^1].Numbers[3], kindles.Told[^1].Numbers[4]));
        game.Runs(Strikes - 0.5);
        var fire = game.Screen.One(DragonKinds.DiveFire);
        Near(-Vector3.UnitY, Vector3.Transform(Vector3.UnitZ, fire.Turn));
        Assert.Equal(Place.Y + Screen.Flies(game.Screen.Clock).Up, fire.At.Y, 6);
        Assert.Equal(-Screen.Flies(game.Screen.Clock).Goes, fire.Told[^1].Numbers[1], 3);
        Near(new(0, 0, 7.1f), new(fire.Told[^1].Numbers[2], fire.Told[^1].Numbers[3], fire.Told[^1].Numbers[4]));
        Assert.Equal(1, fire.Size);

        static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 0.01f, $"{actual}, not {expected}");
    }

    [Fact]
    public void ThePlaceGlowsWhoeverLooksAwayIsShownTheWayAndTheSkyRoars()
    {
        var game = Game.Whole().Runs(Strikes - 0.02);
        var sign = game.Screen.One(DragonKinds.DiveSign);
        Assert.Equal((Place, (float)RageCourse.Fixed), (sign.At, sign.Told[0].Numbers[0]));
        Assert.InRange(sign.Since, Strikes - RageCourse.Fixed, Strikes - RageCourse.Fixed + 0.02);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], sign.Ground);
        Assert.True(sign.Lasts > RageCourse.Fixed);
        var edge = game.Screen.One(DragonKinds.DiveEdge);
        Assert.InRange(Strikes - edge.Since, DiveSeen.Points - 0.05, DiveSeen.Points);
        // Its glow is at its strongest as she strikes.
        Assert.InRange(edge.Since + edge.Told[0].Numbers[0] - Strikes, -0.03, 0.03);
        var (cue, from, at) = Assert.Single(game.Screen.Heard);
        Assert.Equal((DiveSeen.Falls.Cue, Place.Y + 74), (cue, from.Y));
        Assert.InRange(Strikes - at, 1.5, 1.56);
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public void SheStrikesOnceWithAllOfItAndItEndsByItself(bool less)
    {
        var game = Game.Whole(less).Hears(Strikes + 0.1, Says(DragonDoes.Bomb, DragonPhase.Now, less: less)).Hears(Strikes + 3, Says(DragonDoes.Bomb, DragonPhase.Over)).Runs(Strikes + 0.02);
        // Nothing burns on her any more, and the first of it is there in the same step.
        Assert.Empty(game.Screen.Burning);
        Assert.InRange(game.Screen.RoarEnds, Strikes - 0.02, Strikes + 0.02);
        Assert.Equal(new[] { DiveSeen.Falls, DiveSeen.Breaks, DiveSeen.Rolling }.Select(c => c.Cue), game.Screen.Heard.Select(h => h.Cue));
        // What shakes the view is the wall of dust, as it gets there.
        var arrives = Strikes + DiveSeen.FrontAt(25);
        game.Runs(arrives - 0.05);
        Assert.InRange(game.Screen.Shaken, 0.001, 0.06);
        game.Runs(arrives + 0.3);
        Assert.InRange(game.Screen.Shaken, 0.25, 0.5);
        game.Runs(Strikes + 12);
        string[] shown = less ? [.. Blow.Skip(1)] : Blow;
        Assert.Equal(shown, game.Screen.All.Where(s => Blow.Contains(s.Look)).Select(s => s.Look));
        Assert.All(shown, look => Assert.Equal((Place, less && look != DragonKinds.DiveEmbers ? 0.5f : 1, 1f), (game.Screen.One(look).At, game.Screen.One(look).Share, game.Screen.One(look).Size)));
        // Her sign keeps all of itself on every server, as the crater does.
        Assert.Equal(1, game.Screen.One(DragonKinds.DiveSign).Share);
        var embers = game.Screen.One(DragonKinds.DiveEmbers);
        Assert.Equal((DiveSeen.Bowl, true), (embers.Told[0].Numbers[0], Vector3.Distance(Vector3.UnitX, Vector3.Transform(Vector3.UnitZ, embers.Turn)) < 0.001f));
        // The ball round her head would stand there for a minute if it were only stopped (12-26, in the game). Everything else burns out by itself.
        Assert.Equal(game.Screen.One(DragonKinds.RageHead), Assert.Single(game.Screen.All, s => s.Gone));
        var stones = game.Screen.Heard.Where(h => h.Cue == DiveSeen.StoneFalls.Cue).ToArray();
        Assert.Equal(DiveSeen.Stones, stones.Length);
        Assert.All(stones, s => Assert.InRange(s.From.DistanceTo(Place), 36, 62));
        Assert.InRange(stones[0].At - Strikes, 2.69, 2.73);
        Assert.False(game.Feels.Any);
    }

    [Fact]
    public void WhereOnlyTheHoleIsDugItSmouldersInTheHoleAlone()
    {
        var game = new Game().Hears(Strikes, Says(DragonDoes.Bomb, DragonPhase.Now, hard: 0.5f)).Runs(Strikes + 1);
        Assert.Equal(4.5f, game.Screen.One(DragonKinds.DiveEmbers).Told[0].Numbers[0]);
        // Everything else of the blow is as large as ever.
        Assert.All(Blow, look => Assert.Equal((1f, 1f), (game.Screen.One(look).Size, game.Screen.One(look).Share)));
    }

    [Fact]
    public void WhoeverWantsNoFlashesGetsNone()
    {
        var game = new Game(flashes: false).Hears(Strikes, Says(DragonDoes.Bomb, DragonPhase.Now)).Runs(Strikes + 1);
        Assert.Equal(Blow.Skip(1), game.Screen.All.Select(s => s.Look));
    }

    [Theory]
    [InlineData((int)DragonDoes.Bomb, (int)DragonPhase.Over), InlineData((int)DragonDoes.Tops, (int)DragonPhase.Over), InlineData((int)DragonDoes.Dies, (int)DragonPhase.Now), InlineData((int)DragonDoes.Dazed, (int)DragonPhase.Sign), InlineData((int)DragonDoes.Crashes, (int)DragonPhase.Now), InlineData((int)DragonDoes.Cools, (int)DragonPhase.Now)]
    public void ADiveThatDoesNotComeLeavesNothing(int what, int phase)
    {
        var game = new Game().Hears(Tops, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole)).Hears(Strikes - RageCourse.Fixed, Says(DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed)).Hears(Tops + 4, Says((DragonDoes)what, (DragonPhase)phase)).Runs(Tops + 20);
        Assert.Empty(game.Screen.Burning);
        Assert.InRange(game.Screen.RoarEnds, Tops + 4, Tops + 4.1);
        Assert.All(game.Screen.All.Where(s => s.Look is DragonKinds.DiveSign or DragonKinds.DiveEdge), s => Assert.True(s.Gone && s.Ended < Tops + 4.1));
        Assert.DoesNotContain(game.Screen.All, s => Blow.Contains(s.Look));
        Assert.Empty(game.Screen.Heard);
        Assert.False(game.Feels.Any);
    }

    [Fact]
    public void AnEndThatIsNeverSaidAndAScreenThatDoesNotDrawHerLeaveNothingEither()
    {
        var lost = new Game().Hears(Tops, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole)).Hears(Strikes - RageCourse.Fixed, Says(DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed)).Runs(Strikes + DiveSeen.Late + 0.1);
        Assert.Empty(lost.Screen.Burning);
        Assert.False(lost.Feels.Any);
        // She goes out of sight: her fire with her. She comes back: it too.
        var hidden = Game.Whole().Runs(Tops + 4);
        hidden.Screen.Drawn = false;
        hidden.Runs(Tops + 4.3);
        Assert.NotEmpty(hidden.Screen.Burning);
        hidden.Runs(Tops + 4.7);
        Assert.Empty(hidden.Screen.Burning);
        hidden.Screen.Drawn = true;
        hidden.Screen.Roar.Clear();
        hidden.Runs(Tops + 4.8);
        Assert.Contains(DragonKinds.DiveFire, hidden.Screen.Burning);
        // The mod goes in the middle of it.
        hidden.Feels.End();
        Assert.Empty(hidden.Screen.Burning);
        Assert.False(hidden.Feels.Any);
    }

    [Fact]
    public void WhoComesLateSeesWhatIsStillToCome()
    {
        // The place is the first they hear of it: she burns at once as hot as she is by now.
        var late = new Game().Hears(Strikes - 4.2, Says(DragonDoes.Bomb, DragonPhase.Sign, 4.2)).Hears(Strikes, Says(DragonDoes.Bomb, DragonPhase.Now)).Runs(Strikes - 3.7);
        Burn(late, DragonKinds.DiveFire, DragonKinds.DiveLight, DragonKinds.DiveStreak, DragonKinds.RageComet, DragonKinds.RageHead, DragonKinds.RageShine);
        Assert.InRange(late.Screen.One(DragonKinds.DiveFire).Told[0].Numbers[0], 0.6, 0.8);
        late.Runs(Strikes + 1);
        Assert.Equal(Blow, late.Screen.All.Where(s => Blow.Contains(s.Look)).Select(s => s.Look));
        // And the blow alone is a blow.
        var last = new Game().Hears(Strikes, Says(DragonDoes.Bomb, DragonPhase.Now)).Runs(Strikes + 1);
        Assert.Equal(Blow, last.Screen.All.Select(s => s.Look));
    }

    [Fact]
    public void TheSignOfThePlaceIsNotPutOffByAnEchoOfTheTop()
    {
        var game = Game.Whole().Hears(Strikes - 2, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole)).Runs(Strikes - 0.2);
        var fall = Assert.Single(game.Screen.Heard, h => h.Cue == DiveSeen.Falls.Cue);
        Assert.InRange(fall.At, Strikes - DiveSeen.FallsBefore, Strikes - DiveSeen.FallsBefore + 0.05);
    }

    [Fact]
    public void SheDivesAgain()
    {
        var game = Game.Whole().Runs(Strikes + 1);
        game.Hears(Strikes + 1.1, Says(DragonDoes.Tops, DragonPhase.Now, DiveSeen.Whole)).Runs(Strikes + 1.6);
        Assert.Equal(2, game.Screen.Of(DragonKinds.DiveKindles).Count());
        game.Feels.End();
        Assert.Empty(game.Screen.Burning);
    }

    // ------------------------------------------------------------------------------------------------- the front of dust

    [Fact]
    public void TheFrontReachesEverybodyWhenTheDustDoes()
    {
        Assert.Equal((0, 0), (DiveSeen.FrontAt(0), DiveSeen.FrontAt(DiveSeen.FrontFrom)));
        Assert.Equal((0.086, 0.155, 0.503, 1.074), (Math.Round(DiveSeen.FrontAt(9), 3), Math.Round(DiveSeen.FrontAt(12), 3), Math.Round(DiveSeen.FrontAt(25), 3), Math.Round(DiveSeen.FrontAt(40), 3)));
        Assert.True(double.IsPositiveInfinity(DiveSeen.FrontAt(60)) && double.IsPositiveInfinity(DiveSeen.FrontAt(500)));
        // The shader has the same three numbers (blast.hlsl, front()): from where it starts, how fast, how far.
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks/dragon.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip });
        var parts = doc.RootElement.GetProperty("vfx").GetProperty(DragonKinds.DiveFront).GetProperty("particles").EnumerateArray().Select(p => p.GetProperty("shader").GetProperty("constants").EnumerateArray().Select(n => n.GetDouble()).ToArray()).ToArray();
        Assert.All(parts, p => Assert.Equal((5, DiveSeen.FrontRuns, DiveSeen.FrontGets, DiveSeen.FrontFrom), (p[0], p[1], p[2], p[4])));
        // And it takes the grass with it.
        var gust = DragonGrass.Of(Says(DragonDoes.Bomb, DragonPhase.Now))!.Value;
        Assert.Equal((Place, DiveSeen.FrontRuns), (gust.At, gust.Runs));
    }

    /// <summary>The stones are heard where the shader lets them land.</summary>
    [Fact]
    public void TheStonesAreHeardWhereTheyLand()
    {
        var shader = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "shaders/blast.hlsl"));
        foreach (var number in (double[])[DiveSeen.FirstLands, DiveSeen.NextLands, 2.399963, 0.381966]) Assert.Contains(number.ToString(CultureInfo.InvariantCulture), shader);
        var all = Enumerable.Range(0, DiveSeen.Stones).Select(DiveSeen.Lands).ToArray();
        Assert.All(all, s => Assert.InRange(s.From.Length(), 36, 62));
        Assert.Equal(4, all.Select(s => (s.From.X > 0, s.From.Z > 0)).Distinct().Count());
        Assert.InRange(all[^1].After, 4.7, 4.9);
    }

    // ------------------------------------------------------------------------------------------------- what the server says

    [Fact]
    public void ThePlaceGoesOverTheWireWithItsGround()
    {
        var sign = Says(DragonDoes.Bomb, DragonPhase.Sign, 4.2);
        var w = new NetWriter();
        sign.Encode(w);
        Says(DragonDoes.Tops, DragonPhase.Now, 6.2).Encode(w);
        Says(DragonDoes.Tops, DragonPhase.Sign, 7).Encode(w);
        var r = new NetReader(w.ToArray());
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], DragonFeltWord.Decode(ref r).Ground);
        Assert.Equal((DragonDoes.Tops, 6.2f, 0), DragonFeltWord.Decode(ref r) is var top ? (top.What, top.Seconds, top.Ground.Count) : default);
        // Each moment of it is told, though only the blow goes through the view here.
        foreach (var what in (DragonDoes[])[DragonDoes.Tops, DragonDoes.Bomb])
            foreach (var phase in Enum.GetValues<DragonPhase>()) Assert.NotNull(DragonFeel.Told(what, phase));
    }
}
