// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the horse's own clips say with their sounds (<see cref="HorseSteps"/>), and what the bell and the dragon make of it (<see cref="ArmorSounds"/>).</summary>
public sealed class HorseStepsTests
{
    private static readonly EntityId Horse = new(2048), Second = new(2049);
    private const double Frame = 1.0 / 30, GallopStride = 32.0 / 60;
    private const string Bell = ArmorSounds.Bell, Scales = ArmorSounds.Scales, Swords = ArmorSounds.Swords;

    private readonly List<(EntityId Horse, ArmorMoment What)> _told = [];
    private readonly List<(EntityId Horse, ArmorMoment What, HorseGait Gait, WorldPosition? At)> _moved = [];
    private readonly List<(double At, string Cue, EntityId Horse, float Loud)> _played = [];
    private readonly HorseSteps _steps;
    private readonly ArmorSounds _sounds;
    private Func<double> _dice = () => 0.5;
    private double _now;

    public HorseStepsTests()
    {
        _sounds = new((cue, horse, loud) => _played.Add((_now, cue, horse, loud)), () => _dice());
        _steps = new(IdOf, (horse, what) =>
        {
            _told.Add((horse, what));
            _sounds.Happens(horse, what);
        }, (horse, what, gait, at) => _moved.Add((horse, what, gait, at)));
        Hear("hoof-gallop");
        Hear("tack-gallop");                        // before it has learned its cues it knows none
        _steps.Learn();
    }

    private static SoundId IdOf(string cue) => new(BlockIds.Derive("test", "cue", cue));
    private void Hear(string cue, EntityId? horse = null, WorldPosition? at = null) => _steps.Heard(IdOf(cue), horse ?? Horse, at);

    private void Run(double seconds)
    {
        for (var i = 0; i < Math.Round(seconds / Frame); i++)
        {
            _now += Frame;
            _steps.Tick(Frame, default(WorldPosition));
            _sounds.Tick(Frame);
        }
    }

    /// <summary>A gait for so many strides.</summary>
    private void Goes(string cue, int strides, double each = GallopStride)
    {
        for (var i = 0; i < strides; i++)
        {
            Hear(cue);
            Run(each);
        }
    }

    // ------------------------------------------------------------------------------------------------ what is heard

    /// <summary>The clips really have these sounds, at the moments this counts on: one a stride for each gait, and none of them where it would be another thing.</summary>
    [Fact]
    public void EveryCueIsOnAClipAndAStrideIsThereOnce()
    {
        using var cook = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var clips = new List<(string Name, string[] Cues)>();
        Look(cook.RootElement);
        Assert.NotEmpty(clips);
        Assert.Equal([], HorseSteps.Cues.Keys.Concat(HorseSteps.Hooves.Keys).Concat(HorseSteps.Beats).Except(clips.SelectMany(c => c.Cues)));
        Assert.Empty(HorseSteps.Cues.Keys.Intersect(HorseSteps.Hooves.Keys.Concat(HorseSteps.Beats)));
        foreach (var gait in new[] { "walk", "trot", "canter", "gallop" })
            foreach (var clip in clips.Where(c => c.Name == gait))
                Assert.Equal(clip.Cues.Count(c => c.StartsWith($"hoof-{gait}", StringComparison.Ordinal)), 4 * clip.Cues.Count(c => c == $"tack-{gait}"));     // four hooves
        Assert.All(clips.Where(c => c.Cues.Contains("death-groan")), c => Assert.DoesNotContain("tack-shift", c.Cues));

        void Look(JsonElement at)
        {
            if (at.ValueKind == JsonValueKind.Array) foreach (var one in at.EnumerateArray()) Look(one);
            if (at.ValueKind != JsonValueKind.Object) return;
            if (at.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Array)
                clips.Add((at.TryGetProperty("animation", out var name) ? name.GetString()! : "",
                    [.. events.EnumerateArray().Where(e => e.TryGetProperty("sound", out _) && e.TryGetProperty("comment", out _)).Select(e => e.GetProperty("comment").GetString()!)]));
            foreach (var one in at.EnumerateObject()) Look(one.Value);
        }
    }

    [Fact]
    public void StridesAndMomentsAreToldInTheirOrderAndOnTheTick()
    {
        Hear("tack-gallop");
        Hear("hoof-gallop-heavy");                  // the hooves are heard too, and say nothing new
        Hear("tack-trot", Second);
        _steps.Heard(IdOf("land"), EntityId.None, null);
        Assert.Empty(_told);                        // that was the game's sound thread
        Run(Frame);
        Assert.Equal([(Horse, ArmorMoment.Gallop), (Second, ArmorMoment.Trot)], _told);
    }

    /// <summary>Each hoof has a print of its own, where it is heard, and each beat of the wings counts once. They are told at once: the next frame shows them.</summary>
    [Fact]
    public void EachHoofAndEachBeatIsToldAtOnceWithItsPlace()
    {
        Assert.Empty(_moved);                       // before it had learned its cues
        Hear("hoof-walk", Horse, new(1, 2, 3));
        Hear("hoof-gallop-heavy", Second, new(4, 5, 6));
        Hear("hoof-grass", Horse, new(1, 2, 3));    // the grass under the same hoof
        Hear("wing-strong");
        Hear("wing-strong-feathers");
        _steps.Heard(IdOf("hoof-trot"), EntityId.None, null);
        Assert.Equal([(Horse, ArmorMoment.Step, HorseGait.Walk, new(1, 2, 3)), (Second, ArmorMoment.Step, HorseGait.Gallop, new(4, 5, 6)), (Horse, ArmorMoment.Beat, HorseGait.Airborne, null)], _moved);
        Run(1);
        Assert.Empty(_told);
    }

    /// <summary>The plates rattle as a horse lands: that is no stride of a gallop.</summary>
    [Fact]
    public void TheRattleOfALandingIsNoStride()
    {
        Hear("land");
        Run(Frame);
        Hear("tack-gallop");
        Run(0.4);
        Hear("tack-gallop");
        Run(Frame);
        Assert.Equal([ArmorMoment.Land, ArmorMoment.Gallop], _told.Select(t => t.What));
    }

    [Fact]
    public void AFallenHorseSaysNothingUntilItIsUpAgain()
    {
        Hear("death-groan");
        Run(1);
        Hear("tack-canter");
        Hear("tack-gallop");
        Run(60);
        Assert.Equal([ArmorMoment.Fell], _told.Select(t => t.What));
        Hear("tack-shift");                         // its rising
        Run(1);
        Hear("snort");
        Hear("tack-shift");                         // and now it only shifts its weight
        Run(1);
        Assert.Equal([ArmorMoment.Fell, ArmorMoment.Rose, ArmorMoment.Snort], _told.Select(t => t.What));

        // Its rising was out of earshot, or it got a new body: the first stride says it as well.
        _told.Clear();
        Hear("death-groan");
        Run(HorseSteps.FallsFor + 1);
        Hear("tack-walk");
        Run(Frame);
        Assert.Equal([ArmorMoment.Fell, ArmorMoment.Rose, ArmorMoment.Walk], _told.Select(t => t.What));
    }

    [Fact]
    public void ItKnowsHowFarOffTheFarthestStrideWas()
    {
        Hear("tack-gallop", Horse, new(3, 0, 4));
        Hear("tack-gallop", Second, new(0, 0, 21));
        Hear("land", Second, new(0, 0, 44));        // no stride: it carries farther
        Run(Frame);
        Assert.Equal(21, _steps.Farthest, 0.001);
    }

    public sealed class EarsMod : Mod;

    private sealed class Listening(Action ends) : IDisposable
    {
        public void Dispose() => ends();
    }

    /// <summary>The game's sounds are only listened to once a horse in armour is drawn, and never where Kiln doesn't know how: up to 33.27 the call isn't there.</summary>
    [Fact]
    public void ItListensFromTheFirstArmourOnAndOnlyWhereItCan()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<EarsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        kiln.Step();
        var (can, ready, asked, ended) = (false, false, 0, 0);
        var ears = new ArmorEars(mod.Context.Log, IdOf, new ArmorShow(new Nobody(), [], () => EffectsAmount.Full), () => can, _ =>
        {
            asked++;
            return ready ? new Listening(() => ended++) : null;
        });
        void Waits(double seconds) => kiln.As(mod, () => { for (var i = 0; i < seconds * 30; i++) ears.Tick(Frame); });
        can = true;
        Waits(20);
        Assert.Equal(0, asked);
        can = false;
        ears.Wears(Horse, "t2");
        Waits(20);
        Assert.Equal(0, asked);
        can = true;
        Waits(20);
        Assert.InRange(asked, 3, 5);                // Kiln finds the game's calls a while after the start
        (ready, asked) = (true, 0);
        Waits(20);
        Assert.Equal((1, 0), (asked, ended));
        ears.End();
        ears.End();
        Assert.Equal(1, ended);
    }

    /// <summary>The Hushblade's hooves are wrapped in cloth: what its horse's clips sound of hooves and plates is quieter, its voice and every other horse is as ever.</summary>
    [Fact]
    public void OneArmourMakesItsHorseGoQuietly()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<EarsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        kiln.Step();
        Func<SoundId, EntityId, WorldPosition?, float> hears = (_, _, _) => -1;
        var ears = new ArmorEars(mod.Context.Log, IdOf, new ArmorShow(new Nobody(), [], () => EffectsAmount.Full), () => true, heard =>
        {
            hears = heard;
            return new Listening(() => { });
        });
        float Loud(string cue, EntityId horse) => hears(IdOf(cue), horse, null);
        ears.Wears(Horse, "l3");
        ears.Wears(Second, "l2");
        kiln.As(mod, () => ears.Tick(Frame));
        foreach (var cue in HorseSteps.Hooves.Keys.Concat(["hoof-grass", "tack-walk", "tack-gallop"]))
            Assert.Equal((ArmorEars.Hush, 1f, 1f), (Loud(cue, Horse), Loud(cue, Second), Loud(cue, new(9))));
        Assert.Equal((1f, 1f, 1f, 1f), (Loud("land", Horse), Loud("squeal", Horse), Loud("somebody-elses", Horse), Loud("hoof-walk", EntityId.None)));
        ears.Wears(Horse, null);
        Assert.Equal(1f, Loud("hoof-gallop", Horse));
        ears.Wears(Horse, "l3");
        Assert.Equal(ArmorEars.Hush, Loud("hoof-gallop", Horse));
        // Each of these is on a clip: a cue that is renamed would be loud again and nobody told.
        var clips = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json"));
        Assert.All(ArmorEars.Hushes, cue => Assert.Contains($"\"comment\": \"{cue}\"", clips));
    }

    /// <summary>Without the cooked sounds the mod still loads, and says once what is missing.</summary>
    [Fact]
    public void WithoutItsCuesItIsOnlyDeaf()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<EarsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        kiln.Step();
        var ears = new ArmorEars(mod.Context.Log, cue => SoundId.Named(mod.Context, cue), new ArmorShow(new Nobody(), [], () => EffectsAmount.Full), () => true,
            _ => throw new Xunit.Sdk.XunitException("asked without its cues"));
        ears.Wears(Horse, "t2");
        kiln.As(mod, () => { for (var i = 0; i < 600; i++) ears.Tick(Frame); });
        Assert.Single(kiln.LogsOf(mod), line => line.Level >= LogLevel.Warn && line.ToString()!.Contains("No bell", StringComparison.Ordinal));
        ears.End();
    }

    /// <summary>The armours' own four are asked for at the start too, not at the first stroke.</summary>
    [Theory]
    [InlineData(ArmorSounds.Bell)]
    [InlineData(ArmorSounds.Scales)]
    [InlineData(ArmorSounds.AllScales)]
    [InlineData(ArmorSounds.Swords)]
    public void WithoutOneOfTheArmoursOwnSoundsItIsDeafFromTheStart(string missing)
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<EarsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        kiln.Step();
        var ears = new ArmorEars(mod.Context.Log, cue => cue == missing ? throw new InvalidOperationException(cue) : IdOf(cue),
            new ArmorShow(new Nobody(), [], () => EffectsAmount.Full), () => true, _ => throw new Xunit.Sdk.XunitException("asked without its cues"));
        ears.Wears(Horse, "t2");
        kiln.As(mod, () => { for (var i = 0; i < 600; i++) ears.Tick(Frame); });
        Assert.Single(kiln.LogsOf(mod), line => line.Level >= LogLevel.Warn && line.ToString()!.Contains(missing, StringComparison.Ordinal));
        ears.End();
    }

    private sealed class Nobody : IShowPlayer
    {
        public EntityTransform? Where(EntityId horse) => null;
        public HorseBearing? Bears(EntityId horse) => null;
        public double Metres(EntityId horse) => 0;
        public void Once(EntityId horse, ArmorOnce row, (WorldPosition At, System.Numerics.Quaternion Turn)? ground, ShowWord word) { }
        public void Post(Action step) { }
        public VfxHandle Begin(EntityId horse, ArmorRow row, ShowWord word) => VfxHandle.None;
        public bool Plays(VfxHandle effect) => false;
        public void Tell(VfxHandle effect, ShowWord word) { }
        public void Alive(VfxHandle effect, int count) { }
        public void End(VfxHandle effect) { }
    }

    // ------------------------------------------------------------------------------------------------ the bell

    private (double At, string Cue, EntityId Horse, float Loud)[] Strokes => [.. _played.Where(p => p.Cue == Bell)];

    [Fact]
    public void ABellForEverySecondStrideOfAGallopAndEveryFourthOfTheOthers()
    {
        _sounds.Wears(Horse, "t2");
        Goes("tack-gallop", 20);
        Assert.Equal(10, Strokes.Length);
        Assert.All(Strokes, s => Assert.Equal((Horse, ArmorSounds.Beat), (s.Horse, s.Loud)));
        _played.Clear();
        Goes("tack-canter", 20, 0.6);
        Goes("tack-trot", 20, 0.75);
        Assert.Equal(10, Strokes.Length);
        Assert.All(Strokes, s => Assert.Equal(ArmorSounds.Half, s.Loud));
        _played.Clear();
        Goes("tack-walk", 20, 1);
        Assert.Empty(_played);
    }

    /// <summary>With real dice: about one in five fails, about one in eight is a double, and it is never like a clock.</summary>
    [Fact]
    public void ItIsNoClock()
    {
        var random = new Random(7);
        _dice = random.NextDouble;
        _sounds.Wears(Horse, "t2");
        const int beats = 2000;
        Goes("tack-gallop", beats * 2);
        var first = Strokes.Where(s => s.Loud == ArmorSounds.Beat).ToArray();
        var second = Strokes.Where(s => s.Loud == ArmorSounds.Beat / 2).ToArray();
        Assert.InRange(first.Length / (double)beats, 0.77, 0.83);
        Assert.InRange(second.Length / (double)beats, 0.105, 0.145);
        Assert.All(second, s => Assert.Contains(first, f => s.At - f.At is > 0.08 and < 0.17));
        var off = first.Select(s => s.At % (2 * GallopStride)).ToArray();
        Assert.True(off.Max() - off.Min() > 0.06, $"{off.Min()} to {off.Max()}");
    }

    [Fact]
    public void ABlowIsOneHardStroke()
    {
        _sounds.Wears(Horse, "t2");
        foreach (var blow in new[] { "land", "rear-stomp", "kick-grunt" })
        {
            _played.Clear();
            Goes("tack-gallop", 1);
            Hear("tack-gallop");
            Hear(blow);                             // the stroke that was coming is this one
            Run(1);
            Assert.Equal([ArmorSounds.Hard], Strokes.Select(s => s.Loud));
        }
    }

    [Fact]
    public void AHorseThatBlowsWhereItStandsRingsSoftly()
    {
        _sounds.Wears(Horse, "t2");
        Run(2);
        Hear("snort");
        Run(1);
        Assert.Equal([ArmorSounds.Soft], Strokes.Select(s => s.Loud));
        Goes("tack-walk", 2, 1);
        Hear("snort");
        Run(1);
        Assert.Single(Strokes);
    }

    [Fact]
    public void AFallenOneIsSilentAndSoIsOneThatTookItOff()
    {
        _sounds.Wears(Horse, "t2");
        Goes("tack-gallop", 1);
        Hear("tack-gallop");
        Hear("death-groan");
        Run(1);
        Hear("snort");
        Run(1);
        Assert.Empty(_played);
        Run(5);
        Hear("tack-shift");
        Goes("tack-gallop", 3);
        Hear("tack-gallop");
        Run(Frame);
        Assert.Single(Strokes);                     // the second one is still coming
        _sounds.Wears(Horse, "t3");
        Run(1);
        Goes("tack-gallop", 8);
        Assert.Single(Strokes);
    }

    /// <summary>The legendary ones are heard at a kick, once the hooves are out, and as they rear.</summary>
    [Theory]
    [InlineData("l2", "kick-grunt", "l2-crack", 0.15)]
    [InlineData("l3", "kick-grunt", "l3-knife", 0.15)]
    [InlineData("l4", "squeal", "l4-lantern", 0)]
    public void ALegendaryOneIsHeardAtItsMoment(string armor, string moment, string sound, double after)
    {
        _sounds.Wears(Horse, armor);
        Goes("tack-gallop", 4);
        Assert.Empty(_played);
        var from = _now;
        Hear(moment);
        Run(1);
        var (at, cue, horse, loud) = Assert.Single(_played);
        Assert.Equal((sound, Horse, 1f), (cue, horse, loud));
        Assert.InRange(at - from, after, after + 2.5 * Frame);
        Assert.Contains(sound, ArmorSounds.All);
        // One that falls in that moment kicks no more.
        Hear(moment);
        Hear("death-groan");
        Run(1);
        Assert.Single(_played);
    }

    /// <summary>An armour that is drawn on a pegasus is heard on it.</summary>
    [Fact]
    public void OnAPegasusItIsHeardToo()
    {
        var model = HorseModels.Made.ModelOn("pegasus", "pegasus", "t2");
        Assert.NotNull(model);
        _sounds.Wears(Horse, HorseModels.Made.ArmorOf(model.Value));
        Goes("tack-gallop", 8);
        Assert.NotEmpty(_played);
    }

    // ------------------------------------------------------------------------------------------------ the dragon

    [Fact]
    public void TheDragonsScalesSlideWithEveryStrideAndASwordShakesNowAndThen()
    {
        var random = new Random(3);
        _dice = random.NextDouble;
        _sounds.Wears(Horse, "t4");
        Goes("tack-gallop", 400);
        Assert.Equal(400, _played.Count(p => p.Cue == Scales));
        Assert.InRange(_played.Count(p => p.Cue == Swords), 75, 125);
        _played.Clear();
        Goes("tack-canter", 10, 0.6);
        Assert.Equal(Enumerable.Repeat(Scales, 10), _played.Select(p => p.Cue));
        _played.Clear();
        Goes("tack-trot", 10, 0.75);
        Assert.Equal(5, _played.Count);
        Assert.All(_played, p => Assert.True(p.Cue == Scales && p.Loud < 0.5f));
        _played.Clear();
        Goes("tack-walk", 10, 1);
        Assert.Empty(_played);
        Hear("squeal");
        Hear("kick-grunt");
        Hear("land");
        Run(1);
        Assert.Equal([ArmorSounds.AllScales, Swords, Swords], _played.Select(p => p.Cue));
    }

    /// <summary>The five colours of tier 4 were never dragons, and nobody else has a bell or scales.</summary>
    [Fact]
    public void NobodyElseIsHeard()
    {
        foreach (var armor in HorseArmors.All.Select(a => a.Key).Except([ArmorSounds.Bellwether, ArmorSounds.Dragon]))
        {
            _sounds.Wears(Horse, armor);
            Goes("tack-gallop", 4);
            Hear("land");
            Run(1);
        }
        Assert.Empty(_played);
    }
}
