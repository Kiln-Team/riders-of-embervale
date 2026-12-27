// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What she wears while she charges herself up and springs (<see cref="ChargeSeen"/>), on one player's screen: each look with its second, nothing left when it is over, and what somebody without flashes or with fewer effects gets.</summary>
public sealed class ChargeSeenTests
{
    private const double Step = 1 / 60.0;
    private static readonly EntityId She = new(7);
    private static readonly WorldPosition Place = new(1000, 60, 1000);

    private sealed class Look
    {
        internal string Name = "";
        internal double Began, Ended = double.NaN;
        /// <summary>All of it at once, also what lasts by itself.</summary>
        internal bool Gone;
        internal float Shines, Size;
        internal float[] Numbers = [];
        internal readonly List<(double At, float[] Numbers, float Shines)> Told = [];
    }

    private sealed class Screen : IFeltScreen
    {
        /// <summary>The second of her charge.</summary>
        internal double At;
        internal bool Drawn = true;
        internal readonly List<Look> Held = [];
        internal readonly List<(double At, string Look, double? Lasts, float Share, WorldPosition Where)> Played = [];

        internal double Far = 16;
        internal readonly List<(double At, string Cue, double Loud, WorldPosition From)> Heard = [];
        internal readonly Dictionary<int, double> Quieted = [];

        public WorldPosition? Here() => Place with { X = Place.X + Far };
        public SoundHandle Starts(DragonCue cue, WorldPosition from, double loud)
        {
            Assert.Contains(cue, ChargeSeen.Cues);
            Heard.Add((At, cue.Cue, loud, from));
            return new((uint)Heard.Count);
        }
        public void Quiet(SoundHandle loop) => Quieted.Add((int)loop.Value - 1, At);
        public FlightFeel Wanted => FlightFeel.Full;
        public bool Flashes { get; set; } = true;
        internal double? Height = Place.Y;
        public double? Ground(WorldPosition at) => Height;
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = (Place with { Y = Place.Y + 4, Z = Place.Z + 6 }, Vector3.UnitZ);
            return Drawn ? JawsSeen.Drawn : JawsSeen.Nowhere;
        }

        public (WorldPosition At, Vector3 Goes)? Flying(EntityId body, Slot slot)
        {
            if (!Drawn) return null;
            var since = (float)(At - RageCourse.Charges);
            var (high, goes) = (RageCourse.Up(since), (RageCourse.Up(since + 0.01f) - RageCourse.Up(since)) * 100);
            var (x, y, z) = slot == Slot.Chest ? (0, 3.2, 2) : slot == Slot.Pelvis ? (0, 3, -2) : slot == Slot.ArmL ? (-1, 3.6, 2.2) : slot == Slot.Block ? (1, 3.6, 2.2) : slot == Slot.HandL ? (-3, 3, 2) : slot == Slot.HandR ? (3, 3, 2) : (0.5, 2.5, 3.0);
            return (new(Place.X + x, Place.Y + y + high, Place.Z + z), new(0, goes, 0));
        }

        public Quaternion? Turned(EntityId body, Slot slot) => Drawn ? Quaternion.Identity : null;

        public VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines)
        {
            Assert.Contains(look, DragonKinds.Effects);
            Assert.InRange(MathF.Abs(turn.Length() - 1), 0, 0.01f);
            Held.Add(new() { Name = look, Began = At, Size = size, Numbers = numbers.ToArray(), Shines = shines });
            return new((uint)Held.Count);
        }

        private Look Of(VfxHandle look)
        {
            var one = Held[(int)look.Value - 1];
            Assert.True(double.IsNaN(one.Ended), $"{one.Name} is told something after its end");
            return one;
        }
        public void Tells(VfxHandle look, ReadOnlySpan<float> numbers)
        {
            foreach (var number in numbers) Assert.True(float.IsFinite(number));
            var one = Of(look);
            one.Numbers = numbers.ToArray();
            one.Told.Add((At, one.Numbers, one.Shines));
        }
        public void Shines(VfxHandle light, float much) => Of(light).Shines = much;
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) => Of(look);
        public void Stops(VfxHandle look) => Of(look).Ended = At;
        public void CallsOff(VfxHandle look) => throw new InvalidOperationException("a number told as a look is stopped never gets to it");
        public void Gone(VfxHandle look)
        {
            Of(look).Gone = true;
            Stops(look);
        }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => Played.Add((At, look, null, 1, at));
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => Show(look, at, turn, size, number0, number7, lasts, 1);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts, float share)
        {
            Assert.Contains(look, DragonKinds.Effects);
            Played.Add((At, look, lasts, share, at));
            return VfxHandle.None;
        }
        public VfxHandle Wear(string look, EntityId body, Slot slot) => VfxHandle.None;
        internal double Shaken;
        public void Shake(double now, double metres, double hertz, double down) => Shaken = metres + down;
        public void Knock(double now, Vector3 way, double metres, bool thrown) { }
    }

    /// <summary>A charge as the server says it: every second, and once more as she springs.</summary>
    private static (Screen Screen, ChargeSeen Seen) Runs(double from = 0, double to = 27, bool less = false, bool flashes = true, double silentFrom = 99, Action<Screen, ChargeSeen, double>? does = null)
    {
        var screen = new Screen { Flashes = flashes };
        ChargeSeen? seen = null;
        double said = -9;
        var (sprang, goes) = (false, true);
        for (var at = from; at < to && goes; at += Step)
        {
            screen.At = at;
            var springs = at >= RageCourse.Charges && !sprang;
            if (at < silentFrom && (springs || at < RageCourse.Charges && at - said >= 1))
            {
                (said, sprang) = (at, springs);
                var word = new DragonFeltWord(DragonDoes.Charges, springs ? DragonPhase.Now : DragonPhase.Sign, She, Place, Vector3.UnitZ, 1, DragonNumbers.MadeAt) { Seconds = (float)(RageCourse.Begins - at), Less = less };
                if (seen is null) seen = new(screen, word, at);
                else seen.Hears(word, at);
            }
            if (seen is null) continue;
            does?.Invoke(screen, seen, at);
            goes = seen.Step(at);
        }
        return (screen, seen!);
    }

    [Fact]
    public void EachLookComesWithItsSecondAndNothingIsLeft()
    {
        var (screen, _) = Runs();
        void Is(string look, double from, double to, int times = 1)
        {
            var all = screen.Held.Where(h => h.Name == look).ToArray();
            Assert.Equal(times, all.Length);
            Assert.All(all, one => Assert.InRange(one.Began, from - 0.11, from + 0.25));
            Assert.All(all, one => Assert.InRange(one.Ended, to - 0.6, to + 0.05));
        }
        Is(DragonKinds.RageHeart, 2.5, 16.6);
        Is(DragonKinds.RageNeck, 2.5, 19.8);
        Is(DragonKinds.RageArm, 2.5, 19.8, 2);
        Is(DragonKinds.RageHand, 2.5, 19.8, 2);
        Is(DragonKinds.RageFinger, 2.5, 19.8, 2);
        Is(DragonKinds.RageGathers, 9, 13.72);
        Is(DragonKinds.RageInwards, 8.9, 13.8);
        Is(DragonKinds.RageClouds, 20 - 14, 26.3);
        Assert.All(screen.Held, one => Assert.False(double.IsNaN(one.Ended), $"{one.Name} is left"));
        Assert.Equal([(DragonKinds.RageBlast, 6.7), (DragonKinds.RageLaunch, 14), (DragonKinds.RageFlash, 14), (DragonKinds.RageSecond, 15.6), (DragonKinds.RageBlast, 15.8)], screen.Played.Select(static p => (p.Look, Math.Round(p.At, 1))));
        // The second stroke is where she is by then, and not where she sprang.
        Assert.True(screen.Played.Single(p => p.Look == DragonKinds.RageSecond).Where.Y > Place.Y + 8);
    }

    /// <summary>In the last quarter of a second before she springs nothing of it beats and nothing is drawn in.</summary>
    [Fact]
    public void SheHoldsHerBreath()
    {
        var (screen, _) = Runs(to: 14);
        Assert.DoesNotContain(screen.Held, h => double.IsNaN(h.Ended) && h.Name is DragonKinds.RageGathers or DragonKinds.RageInwards && double.IsNaN(h.Ended));
        var heart = screen.Held.Single(h => h.Name == DragonKinds.RageHeart).Told.Where(t => t.At is > 13.8 and < 13.97).Select(t => t.Numbers[0]).ToArray();
        Assert.True(heart.Max() - heart.Min() < 0.12f, $"{heart.Min()} to {heart.Max()}");
    }

    [Fact]
    public void HerHeartBeatsWithTheMusicAndNotForWhoeverWantsNoFlashes()
    {
        double Beats(bool flashes)
        {
            var told = Runs(to: 6.5, flashes: flashes).Screen.Held.Single(h => h.Name == DragonKinds.RageHeart).Told.Where(t => t.At is > 4 and < 6).ToArray();
            // How far it goes up and down within one second.
            return told.GroupBy(t => Math.Floor(t.At)).Max(g => (g.Max(t => t.Numbers[0]) - g.Min(t => t.Numbers[0])) / g.Average(t => t.Numbers[0]));
        }
        Assert.True(Beats(true) > 0.6);
        // It only grows: a third more from the fourth second to the fifth.
        Assert.True(Beats(false) < 0.4, $"{Beats(false)}");
        // On each full second of her charge, that is where the music has it.
        foreach (var second in (double[])[3, 4, 5, 6, 7, 8]) Assert.True(ChargeSeen.Beat(second + 0.05) > 2 * ChargeSeen.Beat(second - 0.1));
        Assert.DoesNotContain(Runs(flashes: false).Screen.Played, p => p.Look == DragonKinds.RageFlash);
        var floor = Runs(flashes: false).Screen.Held.Single(h => h.Name == DragonKinds.RageGround);
        Assert.All(floor.Told, tick => Assert.Equal(tick.At, tick.Numbers[0] - 32, 4));
    }

    [Fact]
    public void WhoeverWantsFewerEffectsGetsFewer()
    {
        var (screen, _) = Runs(less: true);
        Assert.DoesNotContain(screen.Held, h => h.Name is DragonKinds.RageEmbers or DragonKinds.RageBack or DragonKinds.RageTail or DragonKinds.RageFinger);
        Assert.DoesNotContain(screen.Played, p => p.Look == DragonKinds.RageFlash);
        Assert.All(screen.Played, p => Assert.Equal(DiveSeen.Fewer, p.Share));
        // What says that she is about to do something is there for everybody.
        Assert.Contains(screen.Held, h => h.Name == DragonKinds.RageHeart);
        Assert.Contains(screen.Held, h => h.Name == DragonKinds.RageGround);
    }

    /// <summary>Whoever comes in the middle of it sees it as it is by then, and none of what is over.</summary>
    [Fact]
    public void WhoComesLateSeesItAsItIs()
    {
        var (screen, _) = Runs(from: 11);
        var ground = screen.Held.First(h => h.Name == DragonKinds.RageGround);
        Assert.InRange(ground.Told[0].Numbers[0], 11, 11.1f);
        Assert.DoesNotContain(screen.Played, p => p.At < 13.9);
        Assert.Contains(screen.Played, p => p.Look == DragonKinds.RageLaunch);
    }

    [Theory]
    [InlineData(5), InlineData(12), InlineData(16)]
    public void CalledOffNothingIsLeftOfIt(double when)
    {
        var (screen, seen) = Runs(does: (_, seen, at) =>
        {
            if (at >= when && !seen.Over) seen.Hears(new(DragonDoes.Charges, DragonPhase.Over, She, Place, Vector3.UnitZ, 1, DragonNumbers.MadeAt), at);
        });
        Assert.True(seen.Over);
        Assert.NotEmpty(screen.Held);
        Assert.All(screen.Held, one => Assert.InRange(one.Ended, 0, when + 0.05));
        Assert.DoesNotContain(screen.Played, p => p.At > when + 0.05);
    }

    /// <summary>A server that says nothing more, in the middle of it: after four seconds it is over, and she never springs on that screen.</summary>
    [Fact]
    public void SilenceEndsItToo()
    {
        var (screen, _) = Runs(silentFrom: 8);
        Assert.All(screen.Held, one => Assert.InRange(one.Ended, 0, 12.2));
        Assert.DoesNotContain(screen.Played, p => p.Look == DragonKinds.RageLaunch);
    }

    /// <summary>Her sounds are the film's, each in its second and as loud as there; and in the quarter of a second before she springs there is none.</summary>
    [Fact]
    public void SheIsHeardAsInTheFilm()
    {
        var (screen, _) = Runs();
        Assert.Equal(36, screen.Heard.Count);
        void Is(string cue, params (double Left, double Loud)[] film)
        {
            var heard = screen.Heard.Where(h => h.Cue == cue).ToArray();
            Assert.Equal(film.Select(f => f.Loud), heard.Select(h => h.Loud));
            Assert.All(film.Zip(heard), two => Assert.InRange(two.Second.At - (RageCourse.Begins - two.First.Left), -0.001, 0.05));
        }
        Is("rage-lands", (26, 0.50), (17.02, 0.55), (12, 0.60));
        Is("rage-claws", (16.88, 0.50), (16.6, 0.42), (16.22, 0.30), (15.74, 0.30));
        Is("rage-groan-3", (14, 0.48));
        Is("rage-wings", (11.75, 0.70), (10.45, 0.80), (8.25, 0.45));
        Is("rage-bursts", (19.3, 0.40), (12, 0.75), (10.4, 0.85));
        Is("rage-tips", (7.35, 0.50));
        // The skin of her wings lasts three quarters of a second, a claw's drag two and a half, a growl four.
        double Lasts(string cue) => cue == "rage-skin" ? 0.75 : cue is "rage-breath" or "rage-tail" ? 1.7 : 4;
        var hush = RageCourse.Begins - ChargeSeen.Hush;
        for (var i = 0; i < screen.Heard.Count; i++)
        {
            var one = screen.Heard[i];
            if (one.At > hush) Assert.True(one.At >= RageCourse.Charges, $"{one.Cue} in the silence");
            else Assert.True((screen.Quieted.TryGetValue(i, out var ends) ? ends + ChargeSeen.GoesOut : one.At + Lasts(one.Cue)) <= hush + 0.02, $"{one.Cue} is still heard in the silence");
        }
        // From where she is by then.
        Assert.InRange(screen.Heard.Single(h => h.Cue == "rage-tips").From.Y - Place.Y, 200, 260);
    }

    [Fact]
    public void WhoeverIsFarOffHearsOnlyHerWayUpAndCalledOffNothing()
    {
        Assert.All(Runs(does: (screen, _, _) => screen.Far = 160).Screen.Heard, h => Assert.True(h.At >= RageCourse.Charges, h.Cue));
        Assert.InRange(Runs(does: (screen, _, _) => screen.Far = 90).Screen.Heard[0].Loud, 0.2, 0.4);
        var (off, _) = Runs(does: (_, seen, at) =>
        {
            if (at >= 13 && !seen.Over) seen.Hears(new(DragonDoes.Charges, DragonPhase.Over, She, Place, Vector3.UnitZ, 1, DragonNumbers.MadeAt), at);
        });
        Assert.DoesNotContain(off.Heard, h => h.At > 13.05);
        Assert.InRange(off.Quieted[off.Heard.FindIndex(h => h.Cue == "rage-groan-3")], 12.9, 13.1);
        // Nobody has said that she springs: none of what comes then.
        Assert.DoesNotContain(Runs(silentFrom: 13.5).Screen.Heard, h => h.At > 13.9);
    }

    /// <summary>What burns on her: all at once with the second stroke, nothing while she hangs there, and louder and louder as she falls.</summary>
    [Fact]
    public void HerFireIsAsLoudAsInTheFilm()
    {
        Assert.All([11, 10.25, 7.5, 6.5, 6.05], left => Assert.Equal(0, ChargeSeen.FireLoud(left), 3));
        Assert.InRange(0.47 * ChargeSeen.FireLoud(10), 0.28, 0.36);
        Assert.InRange(0.47 * ChargeSeen.FireLoud(8.7), 0.12, 0.2);
        Assert.InRange(0.47 * ChargeSeen.FireLoud(3), 0.18, 0.24);
        Assert.InRange(0.47 * ChargeSeen.FireLoud(0.2), 0.45, 0.48);
        for (var left = 12.0; left > 0; left -= 0.01) Assert.InRange(Math.Abs(ChargeSeen.FireLoud(left) - ChargeSeen.FireLoud(left - 0.01)), 0, 0.12);
    }

    /// <summary>The sky hums, but not while she holds her breath.</summary>
    [Fact]
    public void TheSkyHoldsItsBreathWithHer()
    {
        Assert.All([19, 13, 11, 5, -3, double.NaN], left => Assert.Equal(1, RedSky.Hums(left), 3));
        Assert.All([12.24, 12.15, 12.05], left => Assert.Equal(0, RedSky.Hums(left), 3));
    }

    /// <summary>What a stop leaves standing: sprites that last a minute, whoever leads them. In the game (12-26) the ball round her head stayed where she had struck.</summary>
    private static readonly string[] s_last = [.. DragonFilesTests.Lasting().Where(look => look.StartsWith("dragon-rage-", StringComparison.Ordinal) || look.StartsWith("dragon-dive-", StringComparison.Ordinal))];

    /// <summary>What is on her goes with its last second, whole. The ground and the clouds outlast her blow.</summary>
    [Fact]
    public void NothingThatLastsByItselfIsLeftHangingWhereSheWas()
    {
        string[] stays = [DragonKinds.RageGround, DragonKinds.RageClouds];
        Assert.Equal(new[] { DragonKinds.RageHeart, DragonKinds.RageNeck, DragonKinds.RageArm, DragonKinds.RageHand, DragonKinds.RageFinger, DragonKinds.RageBack, DragonKinds.RageTail, DragonKinds.RageHead }.Concat(stays).Order(), s_last.Order());
        var (whole, _) = Runs();
        Assert.All(whole.Held, look => Assert.Equal(s_last.Contains(look.Name) && !stays.Contains(look.Name), look.Gone));
        // She is beaten, or flies off: then nothing of it stays at all.
        var (off, _) = Runs(does: (_, seen, at) => { if (at >= 13 && !seen.Over) seen.CallsOff(); });
        Assert.All(off.Held.Where(look => look.Ended >= 12.9), look => Assert.Equal(s_last.Contains(look.Name), look.Gone));
        Assert.All(stays, look => Assert.True(off.Held.Single(h => h.Name == look).Gone));
    }

    /// <summary>A game that doesn't draw her for a while loses what hangs on her, and gets it back with her.</summary>
    [Fact]
    public void WhereSheIsNotDrawnNothingHangsInTheAir()
    {
        var (screen, _) = Runs(to: 12, does: (screen, _, at) => screen.Drawn = at is < 5 or > 7);
        var hearts = screen.Held.Where(h => h.Name == DragonKinds.RageHeart).ToArray();
        Assert.Equal(2, hearts.Length);
        Assert.InRange(hearts[0].Ended, 5.4, 5.7);
        Assert.InRange(hearts[1].Began, 7, 7.1);
    }

    [Fact]
    public void LostDuringTheLastHalfSecondSheLeavesNoClouds()
    {
        var (screen, _) = Runs(does: (screen, _, at) => screen.Drawn = at < 26.15);
        Assert.Contains(screen.Held, look => look.Name == DragonKinds.RageClouds);
        Assert.All(screen.Held, look => Assert.True(double.IsFinite(look.Ended), look.Name));
    }

    [Fact]
    public void TheGroundCanLoadAfterTheFirstWord()
    {
        var screen = new Screen { Height = null };
        var seen = new ChargeSeen(screen, new(DragonDoes.Charges, DragonPhase.Sign, She, Place, Vector3.UnitZ, 1, DragonNumbers.MadeAt) { Seconds = 20 }, 0);
        seen.Step(0);
        screen.Height = Place.Y + 2;
        seen.Step(0.5);
        var ground = Assert.Single(screen.Held, look => look.Name == DragonKinds.RageGround);
        Assert.Equal(DragonFeltWord.Bearings + 1, ground.Numbers.Length);
        Assert.All(ground.Numbers.Skip(1), height => Assert.Equal(2, height));
    }

    [Theory]
    [InlineData((int)DragonDoes.Tops)]
    [InlineData((int)DragonDoes.RedSky)]
    public void CalledOffOnTheWayUpTheChargeEndsToo(int what)
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(new DragonFeltWord(DragonDoes.Charges, DragonPhase.Now, She, Place, Vector3.UnitZ, 1, DragonNumbers.MadeAt) { Seconds = 12 });
        feels.Step(0);
        Assert.NotEmpty(screen.Held);
        feels.Hear(new DragonFeltWord((DragonDoes)what, DragonPhase.Over, She, Place, Vector3.UnitZ, 1, DragonNumbers.MadeAt));
        feels.Step(0.1);
        Assert.All(screen.Held, look => Assert.True(double.IsFinite(look.Ended), look.Name));
        var count = screen.Heard.Count;
        feels.Step(0.5);
        Assert.Equal(0, screen.Shaken);
        Assert.DoesNotContain(screen.Played, look => look.Look == DragonKinds.Crater5);
        feels.Step(1.6);
        Assert.Equal(count, screen.Heard.Count);
    }
}
