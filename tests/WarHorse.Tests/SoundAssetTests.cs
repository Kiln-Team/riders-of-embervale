// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The sound files, the game's sounds they stand beside, the cook steps, the sound list and the credits agree.</summary>
public sealed class SoundAssetTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("repository root not found");
    }

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path]));

    private static JsonDocument Json(params string[] path) => JsonDocument.Parse(Text(path));

    private sealed record Cue(string Name, string[] Takes, double MinDistance, double MaxDistance, double Volume, double Slowest, bool Loops);

    private static (Dictionary<string, string> Sounds, Cue[] Cues) Recipe()
    {
        using var doc = Json("assets", "cook.json");
        var steps = doc.RootElement.GetProperty("steps").EnumerateArray()
            .Where(s => s.TryGetProperty("tool", out var tool) && tool.GetString() == "soundcook").ToArray();
        var sounds = steps.Where(s => s.GetProperty("op").GetString() == "sound")
            .ToDictionary(s => s.GetProperty("name").GetString()!, s => s.GetProperty("src").GetString()!);
        var cues = steps.Where(s => s.GetProperty("op").GetString() == "cue")
            .Select(s => new Cue(s.GetProperty("name").GetString()!,
                s.GetProperty("sounds").EnumerateArray().Select(t => t.GetString()!).ToArray(),
                s.TryGetProperty("positional", out var place) ? place.GetProperty("min").GetDouble() : 0, place.ValueKind == JsonValueKind.Object ? place.GetProperty("max").GetDouble() : 0, s.GetProperty("volume").GetDouble(),
                s.GetProperty("pitch").GetDouble() - s.GetProperty("pitchRandomness").GetDouble(), s.TryGetProperty("loop", out var loops) && loops.GetBoolean()))
            .ToArray();
        return (sounds, cues);
    }

    /// <summary>The rows of the sound list: cue, who plays it.</summary>
    private static Dictionary<string, string> Listed() =>
        Regex.Matches(Text("docs", "SOUNDS.md"), @"^\| `([\w-]+)` \|(?:[^|]*\|){7} ([^|]*) \|", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

    private static short[] Samples(string file)
    {
        var bytes = File.ReadAllBytes(file);
        Assert.Equal("RIFF"u8.ToArray(), bytes[..4]);
        Assert.Equal("WAVE"u8.ToArray(), bytes[8..12]);
        short[]? samples = null;
        var formatSeen = false;
        for (var at = 12; at + 8 <= bytes.Length;)
        {
            var id = System.Text.Encoding.ASCII.GetString(bytes, at, 4);
            var size = BitConverter.ToInt32(bytes, at + 4);
            if (id == "fmt ")
            {
                formatSeen = true;
                Assert.Equal(1, BitConverter.ToInt16(bytes, at + 8));       // PCM
                Assert.Equal(1, BitConverter.ToInt16(bytes, at + 10));      // mono
                Assert.Equal(48_000, BitConverter.ToInt32(bytes, at + 12));
                Assert.Equal(16, BitConverter.ToInt16(bytes, at + 22));
            }
            else if (id == "data")
            {
                samples = new short[size / 2];
                Buffer.BlockCopy(bytes, at + 8, samples, 0, samples.Length * 2);
            }
            at += 8 + size + (size & 1);
        }
        Assert.True(formatSeen && samples is not null, $"{file}: not a whole WAV");
        return samples!;
    }

    /// <summary>RMS of the 50 ms blocks above -50 dBFS, in dBFS: what soundcook's normalize measures.</summary>
    private static double ActiveDb(short[] samples)
    {
        double sum = 0;
        long count = 0;
        foreach (var block in samples.Chunk(2400))
        {
            var energy = block.Sum(s => (double)s * s / (32768.0 * 32768.0));
            if (Math.Sqrt(energy / block.Length) <= Math.Pow(10, -50 / 20.0)) continue;
            sum += energy;
            count += block.Length;
        }
        return count == 0 ? double.NegativeInfinity : 10 * Math.Log10(sum / count);
    }

    /// <summary>The game's own sounds a cue may name, by name: art/sound/game.json.</summary>
    private static Dictionary<string, string> OfTheGame()
    {
        using var doc = Json("art", "sound", "game.json");
        return doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    [Fact]
    public void EveryTakeOfOurOwnIsMonoAt48KhzAndBeginsAndEndsCleanly()
    {
        var files = Directory.GetFiles(Path.Combine(Root, "audio"), "*.wav");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var samples = Samples(file);
            Assert.InRange(samples.Length, 48_000 / 5, 48_000 * 4);  // its natural length, and no more
            var peak = samples.Max(s => Math.Abs((int)s)) / 32768.0;
            Assert.True(peak <= 0.892, $"{name}: peak {20 * Math.Log10(peak):F1} dBFS");        // -1 dBFS, no clipping
            Assert.True(Math.Abs((int)samples[0]) < 30, $"{name}: starts with a click");
            Assert.True(Math.Abs((int)samples[^1]) < 30, $"{name}: ends with a click");
            var level = ActiveDb(samples);
            Assert.True(level is > -21 and < -19, $"{name}: active level {level:F1} dBFS, wanted -20");
        }
    }

    /// <summary>The dragon's are finished files (out/dragon/SOUNDS.md has what was asked for): loud enough, and none of them clips.</summary>
    [Fact]
    public void TheDragonsTakesAreMonoAt48KhzAndTheTwoThatMustNotComeLateAreShort()
    {
        var files = Directory.GetFiles(Path.Combine(Root, "audio", "dragon"), "*.wav");
        Assert.Equal(94, files.Length);
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var samples = Samples(file);
            Assert.InRange(samples.Length, 48_000 / 2, 48_000 * (name == "skin.wav" ? 14 : 6));  // the skin of her wings goes round for as long as she banks
            Assert.True(samples.Max(s => Math.Abs((int)s)) <= 32767 * 0.9, $"{name} is as loud as a file can be");
            Assert.True(ActiveDb(samples) is > -23 and < -8, $"{name}: active level {ActiveDb(samples):F1} dBFS");
            // Kiln keeps up to a second ready; anything longer is read from the disk when it is first played.
            if (new[] { "fire-start", "burst", "swings", "spits", "coughs", "snarls", "flex", "booms" }.Any(once => name.StartsWith(once, StringComparison.Ordinal))) Assert.InRange(samples.Length, 1, 48_000);
        }
    }

    [Fact]
    public void TheRoostPlaysOnlyShortLocalSoundsFromItsOwnTakes()
    {
        var (sounds, cues) = Recipe();
        var home = cues.Where(c => c.Name.StartsWith("dragon-roost-", StringComparison.Ordinal)).ToArray();
        Assert.Equal(12, home.Length);
        Assert.All(home, c =>
        {
            Assert.False(c.Loops);
            Assert.Equal(5, c.MinDistance);
            Assert.Equal(27, c.MaxDistance);
            Assert.InRange(c.Volume, 0.01, 0.30);
            Assert.NotEmpty(c.Takes);
            Assert.All(c.Takes, t => Assert.StartsWith("../audio/dragon/roost-", sounds[t]));
        });
        Assert.Equal(22, home.SelectMany(c => c.Takes).Distinct().Count());
    }

    [Fact]
    public void ADragonsFlightIsDeeperAndLouderThanThePegasussAndItsBoomStandsOverHerBeats()
    {
        var cues = Recipe().Item2.ToDictionary(c => c.Name);
        var marks = OwnAirMarks.Made;
        foreach (var (hers, his) in new[] { (marks.Wind.Rush, Wind.Rush!), (marks.Wind.Roar, Wind.Roar!) })
        {
            Assert.Equal(cues[his].Takes, cues[hers].Takes);
            Assert.True(cues[hers].Volume > cues[his].Volume * 1.3 && cues[hers].Slowest < cues[his].Slowest * 0.8, hers);
        }
        var once = marks.Boom.Concat(marks.Surge).Concat(marks.Shuts).Select(name => cues[name]).ToArray();
        Assert.All(once, c => Assert.True(!c.Loops && c.Volume > cues[DragonKinds.Beat.Cue].Volume * 1.5 && c.MaxDistance >= DragonKinds.Beat.Reach, c.Name));
        Assert.All(marks.Boom, name => Assert.True(cues[name].MaxDistance >= 240 && cues[name].Volume is >= 0.6 and <= 0.75, name));
    }

    [Fact]
    public void WhatTheDragonPlaysIsCookedAndReachesAsFarAsTheCodeThinks()
    {
        var (_, cues) = Recipe();
        var listed = Listed();
        // Her feet are heard by the clips of her walk and her landing, what her rider hears in the air has its own test; the code plays the rest.
        var dragons = cues.Where(c => c.Name.StartsWith("dragon-", StringComparison.Ordinal) && listed[c.Name] != "clip event" && !HerFlight.Contains(c.Name)).ToDictionary(c => c.Name);
        Assert.Equal(dragons.Keys.Order(), DragonKinds.Cues.Select(c => c.Cue).Order());
        Assert.All(DragonKinds.Cues, c => Assert.Equal(dragons[c.Cue].MaxDistance, c.Reach));
        // One breath cut in three: as loud and as fast in all of them, or its seams are heard.
        Assert.Single(new[] { DragonKinds.Lights, DragonKinds.Breath, DragonKinds.GoesOut }.Select(c => (dragons[c.Cue].Volume, dragons[c.Cue].Slowest)).Distinct());
        // The order: the fire's lighting, its strike and the landing are the loudest of a visit, the wings are well under them.
        var loud = new[] { DragonKinds.Lights, DragonKinds.Burst, DragonKinds.Lands }.Min(c => dragons[c.Cue].Volume);
        Assert.All(dragons.Values, c => Assert.True(c.Volume <= loud, c.Name));
        Assert.True(dragons[DragonKinds.Beat.Cue].Volume <= loud / 3);
        // The only warning a hunter gets reaches ten metres beyond the furthest place she can hear one from, at its full strength.
        Assert.InRange(dragons[DragonKinds.Growl.Cue].MinDistance, HuntNumbers.RunHeard + 10, 100);
        Assert.Equal(loud, dragons[DragonKinds.Growl.Cue].Volume);
    }

    /// <summary>The harpoon throwers' own: each has its two takes, and the two chains that burst one after the other have one each, as loud as the code says and never otherwise.</summary>
    [Fact]
    public void TheHarpoonsAreHeardAsFarAsTheCodeThinks()
    {
        var cues = Recipe().Cues.Where(c => c.Name.StartsWith("harpoon-", StringComparison.Ordinal)).ToDictionary(c => c.Name);
        Assert.Equal(HarpoonShow.Cues.Select(c => c.Cue).Order(), cues.Keys.Order());
        Assert.All(HarpoonShow.Cues, c => Assert.Equal(cues[c.Cue].MaxDistance, c.Reach));
        Assert.All(cues.Values, c => Assert.False(c.Loops, c.Name));
        string[] tears = [HarpoonShow.Tears.Cue, HarpoonShow.TearsToo.Cue];
        Assert.All(cues.Values, c => Assert.Equal(tears.Contains(c.Name) ? 1 : 2, c.Takes.Length));
        Assert.Equal(2, tears.SelectMany(t => cues[t].Takes).Distinct().Count());
        // Where she jerks at a chain it is the shot and the blow that stand out, and the bursts over all of it.
        Assert.True(cues[tears[0]].Volume >= cues.Values.Max(c => c.Volume) && cues[HarpoonShow.Runs.Cue].Volume <= cues[HarpoonShow.Shoots.Cue].Volume / 2);
    }

    /// <summary>Her dive strikes with the sounds of Orbital Strike (More Spells): those with a place in the world carry as far as it is seen, the other two are heard by whoever they are played to, wherever they stand.</summary>
    [Fact]
    public void TheBlowOfHerDiveIsHeardAsFarAsItIsSeen()
    {
        var cues = Recipe().Cues.Where(c => c.Name.StartsWith("dive-", StringComparison.Ordinal)).ToDictionary(c => c.Name);
        Assert.Equal(DiveSeen.Cues.Select(c => c.Cue).Concat([DiveSeen.Blow, DiveSeen.Front]).Order(), cues.Keys.Order());
        Assert.All(DiveSeen.Cues, c => Assert.Equal(cues[c.Cue].MaxDistance, c.Reach));
        Assert.All([DiveSeen.Blow, DiveSeen.Front], name => Assert.Equal(0, cues[name].MaxDistance));
        Assert.Equal(6, cues[DiveSeen.StoneFalls.Cue].Takes.Length);
        Assert.All(cues.Values, c => Assert.False(c.Loops, c.Name));
    }

    /// <summary>Her last charge and her way up: she is heard from the top as from the ground, and how loud each is stands in the code alone.</summary>
    [Fact]
    public void HerLastChargeIsHeardFromTheTopAsFromTheGround()
    {
        var cues = Recipe().Cues.Where(c => c.Name.StartsWith("rage-", StringComparison.Ordinal)).ToDictionary(c => c.Name);
        Assert.Equal(ChargeSeen.Cues.Select(c => c.Cue).Order(), cues.Keys.Order());
        Assert.All(ChargeSeen.Cues, c => Assert.Equal(cues[c.Cue].MaxDistance, c.Reach));
        Assert.All(cues.Values, c => Assert.True(c.MinDistance >= RageCourse.High + 30 && (c.Loops ? c.Volume < 0.5 : c.Volume == 1), c.Name));
    }

    private static bool IsMusic(string cue) => cue.StartsWith("music-", StringComparison.Ordinal);

    /// <summary>The pieces come in all together or not at all (art/sound/music.py). None loops by itself: the code begins it anew on its bar. How loud each is stands in the music's own table alone, and the
    /// player's volume for music counts for it.</summary>
    [Fact]
    public void TheMusicHasEveryFileItsTableNamesOrNone()
    {
        var cues = Recipe().Cues.Where(c => IsMusic(c.Name)).ToArray();
        var full = Score.Load().Pieces.Select(p => p.Cue(TuneLayer.Full)).ToHashSet();
        var needs = Score.Load().Pieces.SelectMany(p => p.Layers.Select(p.Cue)).ToHashSet();
        if (cues.Length > 0) Assert.Empty(needs.Except(cues.Select(c => c.Name)));
        Assert.All(cues, c => Assert.True(needs.Contains(c.Name) || full.Contains(c.Name), c.Name));
        Assert.All(cues, c => Assert.Equal((false, 1, 1), (c.Loops, c.Volume, c.Slowest)));
        using var doc = Json("assets", "cook.json");
        Assert.All(doc.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "cue" && IsMusic(s.GetProperty("name").GetString()!)),
            s => Assert.Equal(("Music", "Music", 0), (s.GetProperty("scene").GetString(), s.GetProperty("playScene").GetString(), s.GetProperty("volumeRandomness").GetDouble())));
        Assert.All(doc.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "sound" && s.GetProperty("name").GetString()!.StartsWith("music.", StringComparison.Ordinal)),
            s => Assert.Equal("stereo", s.GetProperty("channels").GetString()));
    }

    [Fact]
    public void ACuePlaysOurOwnTakesOrTheGamesAndNothingIsLeftOver()
    {
        var (sounds, cues) = Recipe();
        var files = Directory.GetFiles(Path.Combine(Root, "audio"), "*.*", SearchOption.AllDirectories).Select(f => "../audio/" + Path.GetRelativePath(Path.Combine(Root, "audio"), f).Replace('\\', '/')).Order();
        Assert.Equal(files, sounds.Values.Order());
        var game = OfTheGame();
        Assert.All(game.Values, guid => Assert.True(Guid.TryParseExact(guid, "D", out _), guid));
        Assert.All(cues, c => Assert.True(c.Takes.All(sounds.ContainsKey) || c.Takes.All(game.ContainsValue), $"{c.Name}: a take is neither ours nor in game.json"));
        var played = cues.SelectMany(c => c.Takes).ToHashSet();
        Assert.Equal(sounds.Keys.Concat(game.Values).Order(), played.Order());
        using var doc = Json("assets", "cook.json");
        // uuid5 of "kiln-warhorse:sounds": every cue GUID the clips and the code use comes from it.
        Assert.Equal("708fcb13-886f-5dac-899b-604966a7c2ee", doc.RootElement.GetProperty("guidNamespace").GetString());
    }

    /// <summary>The code lets a horse finish one call before the next, so it has to know how long each lasts.</summary>
    [Fact]
    public void TheCallsLastAsLongAsTheCodeThinks()
    {
        var (sounds, cues) = Recipe();
        double Longest(string cue)
        {
            var c = cues.Single(x => x.Name == cue);
            return c.Takes.Max(t => Samples(Path.Combine(Root, "assets", sounds[t])).Length) / 48_000.0 / c.Slowest;
        }
        Assert.All(Mounts.Default.Voice.Lasts, l => Assert.InRange(l.Value, Longest(l.Key), Longest(l.Key) + 0.1));

        // The clip in which it gets up has a snort of its own near the end.
        using var recipe = Json("assets", "cook.json");
        var snort = recipe.RootElement.GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("op").GetString() == "clips" && s.GetProperty("skeleton").GetString() == "warhorse" && s.GetProperty("clips").TryGetProperty("warhorse.walk", out _)).GetProperty("clips")
            .GetProperty("warhorse.rise.once").GetProperty("events").EnumerateArray().Single(e => e.GetProperty("comment").GetString() == "snort");
        Assert.InRange(HorseSoundDirector.StandsAgainAfter, snort.GetProperty("at").GetDouble() + Longest("snort"), 4);
    }

    /// <summary>What an animal's file calls a cue is one, and one that can dive is heard as it goes under and as it comes up.</summary>
    [Fact]
    public void EveryAnimalSaysOnlyWhatThereIs()
    {
        var cues = Recipe().Cues.Select(c => c.Name).ToHashSet();
        foreach (var mount in Mounts.All)
        {
            var says = Enum.GetValues<Call>().Select(mount.Voice.CueOf).OfType<string>().ToArray();
            Assert.All(says.Concat(mount.Voice.Thickets.Values.SelectMany(t => new[] { t.Dives, t.Stirs, t.ComesOut })), cue => Assert.True(cues.Contains(cue), $"{mount.Key}: {cue}"));
            var dives = mount.Reins.Swimmer?.Dive is not null;
            Assert.Equal((dives, dives), (mount.Voice.CueOf(Call.Dives) is not null, mount.Voice.CueOf(Call.Surfaces) is not null));
        }
    }

    /// <summary>None of them is silent on its feet, and none has the horse's hooves or plates under it.</summary>
    [Theory]
    [InlineData("croc"), InlineData("fox"), InlineData("leopard"), InlineData("scorpion"), InlineData("turtle")]
    public void EachAnimalHasFeetAndAVoiceOfItsOwn(string key)
    {
        using var recipe = Json("assets", "cook.json");
        // A wild one's own clips are a file and a step of their own.
        var clips = recipe.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "clips" && s.GetProperty("skeleton").GetString() == key).SelectMany(s => s.GetProperty("clips").EnumerateObject())
            .ToDictionary(c => c.Name, c => c.Value.TryGetProperty("events", out var events)
                ? events.EnumerateArray().Where(e => e.TryGetProperty("sound", out _)).Select(e => (Cue: e.GetProperty("comment").GetString()!, Slot: e.GetProperty("slot").GetString()!)).ToArray() : []);
        var feet = key == "scorpion" ? 8 : 4;
        // One that plays once is no gait: a single picture of the walk that a blow over it is measured from.
        Assert.All(clips.Where(c => c.Key.StartsWith($"{key}.walk", StringComparison.Ordinal) && !c.Key.EndsWith(".once", StringComparison.Ordinal)), c =>
            Assert.Equal(feet, c.Value.Select(e => e.Slot).Where(slot => slot.StartsWith("Foot", StringComparison.Ordinal) || slot.StartsWith("Generic", StringComparison.Ordinal)).Distinct().Count()));
        foreach (var name in new[] { "hit", "death" }) Assert.Contains(clips[$"{key}.{name}.once"], e => e.Slot == "Head");
        Assert.NotEmpty(clips[$"{key}.swim"]);
        var horses = clips.Values.SelectMany(c => c).Select(e => e.Cue).Distinct().Where(cue => HorseSteps.Hooves.ContainsKey(cue) || cue.StartsWith("tack-", StringComparison.Ordinal));
        Assert.Empty(horses);
    }

    /// <summary>The net and the posts of a trap are heard as they go off (art/sound/animals.py, TRAP): from joints they have, in the second in which it is seen, and no bar that drives into the ground sounds like the one before it.</summary>
    [Fact]
    public void TheTrapIsHeardAsItFallsHoldsHerAndBursts()
    {
        using var recipe = Json("assets", "cook.json");
        using var bodies = Json("blocks", "trap-moves.bodies.json");
        (string Cue, double At, string Slot)[] Heard(string skeleton, string clip) => [.. recipe.RootElement.GetProperty("steps").EnumerateArray()
            .Single(s => s.GetProperty("op").GetString() == "clips" && s.GetProperty("skeleton").GetString() == skeleton && s.GetProperty("clips").TryGetProperty($"{skeleton}.{clip}.once", out _))
            .GetProperty("clips").GetProperty($"{skeleton}.{clip}.once").GetProperty("events").EnumerateArray().Where(e => e.TryGetProperty("sound", out _))
            .Select(e => (e.GetProperty("comment").GetString()!, e.GetProperty("at").GetDouble(), e.GetProperty("slot").GetString()!))];
        string[] net = ["falls", "alone", "gives", "bursts", "beaten", "beaten_half"];
        foreach (var (skeleton, clip) in net.Select(c => ("trap_net", c)).Concat([("trap_post_a", "whips"), ("trap_post_b", "whips")]))
        {
            var slots = bodies.RootElement.GetProperty("bodies").GetProperty(skeleton.Replace('_', '-') + "-body").GetProperty("slots");
            Assert.All(Heard(skeleton, clip), e => Assert.True(e.Cue.StartsWith("trap-", StringComparison.Ordinal) && e.At is > 0 and < 5 && slots.TryGetProperty(e.Slot, out _), $"{clip}: {e}"));
            Assert.NotEmpty(Heard(skeleton, clip));
        }
        foreach (var clip in net[..2])
        {
            var bars = Heard("trap_net", clip).Where(e => e.Cue is "trap-bar" or "trap-bar-ring" or "trap-scrap").ToArray();
            Assert.Equal(6, bars.Select(b => b.Slot).Distinct().Count());
            // In the order in which they strike: what is started first isn't always what is heard first.
            var struck = bars.OrderBy(b => Array.IndexOf(["HandL", "HandR", "FootL", "FootR", "FootRL", "FootRR"], b.Slot)).Select(b => b.Cue).ToArray();
            Assert.All(struck.Zip(struck.Skip(1)), two => Assert.NotEqual(two.First, two.Second));
        }
        // A blow begins to be heard some hundredths of a second into its recording: it is started so much sooner.
        Assert.InRange(HuntClips.NetStrikes - Heard("trap_net", "falls").Single(e => e.Cue == "trap-net").At, 0.1, 0.2);
        Assert.InRange(HuntClips.RopesBurst - Heard("trap_net", "bursts").Single(e => e.Cue == "trap-bursts").At, 0.1, 0.25);
        Assert.Equal(2, Heard("dragon", "struggle").Count(e => e.Cue == "trap-creak-deep"));
    }

    /// <summary>Cooked files don't travel: Kiln cooks a mod's assets again on each player's PC, from assets/cook.json, which names these.</summary>
    [Fact]
    public void TheTakesAndTheirRecipeStayInThePackage()
    {
        var left = Regex.Match(Text("WarHorse.csproj"), "<KilnPackExclude>([^<]*)</KilnPackExclude>").Groups[1].Value;
        Assert.Contains("art/**", left);  // the scripts and the long recordings' list do stay out
        Assert.DoesNotContain("audio", left);
        Assert.DoesNotContain("assets", left);
    }

    [Fact]
    public void HoofbeatsVaryAndStayUnderTheGamesOwnAndTheHornCarriesFarthest()
    {
        var (_, cues) = Recipe();
        var hoofs = cues.Where(c => c.Name.StartsWith("hoof-", StringComparison.Ordinal) && c.Name != "hoof-hit").ToArray();
        Assert.Equal(9, hoofs.Length);  // walk, trot, canter, gallop, each for hind and fore, and the grass of the walk
        Assert.All(hoofs, c => Assert.True(c.Takes.Length >= 5, $"{c.Name}: {c.Takes.Length} takes"));
        Assert.All(hoofs, c => Assert.True(c.Volume <= 0.25, $"{c.Name}: {c.Volume}; the game's yak steps at 0.25 at most"));
        var horn = Assert.Single(cues, c => c.Name.StartsWith("war-horn-", StringComparison.Ordinal));
        // But for a dragon that falls out of the sky.
        Assert.All(cues.Where(c => c != horn && !OfHerDive.Contains(c.Name)), c => Assert.True(horn.MaxDistance > c.MaxDistance, c.Name));
    }

    private static readonly string[] OfHerDive = [.. DiveSeen.Cues.Concat(ChargeSeen.Cues).Select(c => c.Cue), DiveSeen.Blow, DiveSeen.Front];
    private static readonly WindMarks Wind = Mounts.Find("pegasus")!.Air!.Marks.Wind!;
    private static readonly string[] HerFlight = [.. OwnAirMarks.Made.Cues];

    /// <summary>A loop ends only where the code ends it, and only the wind, what the ground gives back of it, the dragon's fire (the last between her teeth too), the red sky and the meteors have code for that. The wind and the sky have no place in the world, nor has what goes over the player as she strikes the ground; everything else has one.</summary>
    [Fact]
    public void OnlyTheWindsTheTonesOfArmoursTheStormAndTheDragonsFireLoopAndOnlyTheFireHasAPlace()
    {
        var (_, cues) = Recipe();
        string[] fires = [DragonKinds.Breath.Cue, DragonKinds.Grass.Cue, DragonKinds.Crackle.Cue, DragonKinds.LowGround.Cue, DragonKinds.LowWater.Cue, DragonKinds.MeteorRoars.Cue, FinishSeen.Fire.Cue, ChargeSeen.Fire.Cue], hers = [OwnAirMarks.Made.Wind.Rush, OwnAirMarks.Made.Wind.Roar, OwnAirMarks.Made.Skin!, DragonKinds.StormWind, DragonKinds.StormHowl, DragonKinds.StormFire, DragonKinds.SkyHums.Cue];
        Assert.Equal(ArmorRows.Loops.Select(l => l.Cue).Concat([Wind.Roar!, Wind.Rush!, .. hers, .. fires]).Order(), cues.Where(c => c.Loops).Select(c => c.Name).Order());
        Assert.All(cues, c => Assert.Equal(c.Loops && !fires.Contains(c.Name) || c.Name is DiveSeen.Blow or DiveSeen.Front || IsMusic(c.Name), c.MaxDistance == 0));
        // The game's own cue of the glider's wind is at 0.22. A calm glide is about as loud.
        Assert.InRange(cues.Single(c => c.Name == Wind.Rush).Volume * Wind.Of(14, 14).Rush, 0.12, 0.25);
    }

    /// <summary>A recording strikes about 0.05 s after it starts: art/sound/events.py starts it that much before the hoof lands.</summary>
    [Theory]
    [InlineData("walk")]
    [InlineData("trot")]
    [InlineData("canter")]
    [InlineData("gallop")]
    public void EveryHoofOfAGaitIsHeardAsItLands(string gait)
    {
        using var feet = Json("models", "footfalls.json");
        using var recipe = Json("assets", "cook.json");
        var clip = feet.RootElement.GetProperty("clips").GetProperty(gait);
        var length = clip.GetProperty("seconds").GetDouble();
        var events = recipe.RootElement.GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("op").GetString() == "clips" && s.GetProperty("skeleton").GetString() == "warhorse" && s.GetProperty("clips").TryGetProperty("warhorse.walk", out _))
            .GetProperty("clips").GetProperty("warhorse." + gait).GetProperty("events").EnumerateArray().Where(e => e.TryGetProperty("sound", out _)).ToArray();
        foreach (var (leg, slot) in new[] { ("lf", "FootL"), ("rf", "FootR"), ("lh", "FootRL"), ("rh", "FootRR") })
        {
            var cue = Uuid5($"cue:hoof-{gait}" + (leg[1] == 'f' ? "-heavy" : ""));
            var starts = events.Where(e => e.GetProperty("sound").GetString() == cue && e.GetProperty("slot").GetString() == slot).Select(e => e.GetProperty("at").GetDouble()).ToArray();
            var lands = clip.GetProperty(leg).EnumerateArray().Select(s => s.GetProperty("at").GetDouble()).ToArray();
            Assert.Equal(lands.Length, starts.Length);
            Assert.All(lands, at => Assert.Contains(starts, s => (at - s + length) % length is > 0.03 and < 0.08));
        }
    }

    /// <summary>A clip that is new, longer or renamed must not come without its hooves (art/sound/test_events.py has the rule itself).</summary>
    [Fact]
    public void NoHoofLandsInSilenceInAnyClip()
    {
        using var feet = Json("models", "footfalls.json");
        using var recipe = Json("assets", "cook.json");
        var falls = 0;
        foreach (var clip in recipe.RootElement.GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("op").GetString() == "clips" && s.GetProperty("skeleton").GetString() == "warhorse" && s.GetProperty("clips").TryGetProperty("warhorse.walk", out _)).GetProperty("clips").EnumerateObject())
        {
            var name = clip.Value.GetProperty("animation").GetString()!;
            var foot = feet.RootElement.GetProperty("clips").GetProperty(name);
            var length = foot.GetProperty("seconds").GetDouble();
            var sounds = !clip.Value.TryGetProperty("events", out var all) ? [] : all.EnumerateArray().Where(e => e.TryGetProperty("sound", out _))
                .Select(e => (Cue: e.GetProperty("comment").GetString()!, Slot: e.GetProperty("slot").GetString(), At: e.GetProperty("at").GetDouble())).ToArray();
            foreach (var (leg, slot) in new[] { ("lf", "FootL"), ("rf", "FootR"), ("lh", "FootRL"), ("rh", "FootRR") })
                foreach (var step in foot.GetProperty(leg).EnumerateArray())
                {
                    var at = step.GetProperty("at").GetDouble();
                    falls++;
                    // The fore hooves of a rearing horse come down as one blow.
                    Assert.True(sounds.Any(s => (s.Slot == slot && s.Cue.StartsWith("hoof-", StringComparison.Ordinal) || s.Cue == "rear-stomp" && leg[1] == 'f') &&
                        (at - s.At + 0.01 + length) % length < 0.09), $"{name}: {leg} lands at {at} and is not heard");
                }
        }
        Assert.True(falls > 300, $"{falls} footfalls");
    }

    [Fact]
    public void EveryListedCueIsCookedAndEveryCookedCueIsListedAndUsed()
    {
        var (_, cues) = Recipe();
        var listed = Listed();
        Assert.Equal(cues.Select(c => c.Name).Order(), listed.Keys.Order());

        var code = Text("src", "Sounds", "HorseSounds.cs") + Text("src", "Sounds", "ArmorSounds.cs") + Text("src", "AirRush.cs") + Text("src", "AirBursts.cs") + Text("src", "Effects", "ArmorRows.Made.cs")
            + Text("src", "Dragon", "DragonKinds.cs") + Text("src", "Dragon", "Show", "DiveSeen.cs") + Text("src", "Dragon", "Show", "ChargeSeen.cs") + Text("src", "Dragon", "Show", "FinishSeen.cs") + Text("src", "Dragon", "Show", "HarpoonShow.cs") + string.Concat(Mounts.Files().Values) + Text("mounts", "own", "dragon.json");
        foreach (var (cue, who) in listed.Where(l => l.Value.Contains("C#", StringComparison.Ordinal)))
            Assert.True(IsMusic(cue) || code.Contains($"\"{cue}\"", StringComparison.Ordinal), $"{cue} is listed as played by {who}, but the code never names it");
        foreach (Match named in Regex.Matches(code, @"(?:play\(|After\([^,]+, )""([\w-]+)"""))
            Assert.Contains(named.Groups[1].Value, listed.Keys);
    }

    /// <summary>
    /// The clips' sounds stand in the clips step of the same recipe (art/sound/events.py): every clip cue must sound on some clip, and
    /// every event must name a cue of ours.
    /// </summary>
    [Fact]
    public void ClipEventsNameOurCuesAndUseEveryClipCue()
    {
        using var doc = Json("assets", "cook.json");
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Collect(doc.RootElement.GetProperty("steps"), used);

        var ours = Recipe().Cues.ToDictionary(c => Uuid5("cue:" + c.Name), c => c.Name, StringComparer.OrdinalIgnoreCase);
        Assert.All(used, guid => Assert.True(ours.ContainsKey(guid), $"a clip plays {guid}, which is no cue of this mod"));
        var onClips = used.Select(g => ours.GetValueOrDefault(g)).ToHashSet();
        Assert.All(Listed().Where(l => l.Value.Contains("clip", StringComparison.Ordinal)),
            l => Assert.True(onClips.Contains(l.Key), $"{l.Key} is listed as a clip event, but no clip plays it"));

        static void Collect(JsonElement at, HashSet<string> into)
        {
            if (at.ValueKind == JsonValueKind.Array)
                foreach (var item in at.EnumerateArray()) Collect(item, into);
            if (at.ValueKind != JsonValueKind.Object) return;
            foreach (var property in at.EnumerateObject())
            {
                if (property.Name == "sound" && property.Value.ValueKind == JsonValueKind.String &&
                    Guid.TryParse(property.Value.GetString(), out var guid))
                    into.Add(guid.ToString());
                else Collect(property.Value, into);
            }
        }
    }

    private static string Uuid5(string name)
    {
        var space = new Guid("708fcb13-886f-5dac-899b-604966a7c2ee").ToByteArray(bigEndian: true);
        var hash = System.Security.Cryptography.SHA1.HashData([.. space, .. System.Text.Encoding.UTF8.GetBytes(name)]);
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16), bigEndian: true).ToString();
    }

    [Fact]
    public void EveryRecordingIsFreeToUseAndCredited()
    {
        using var sources = Json("art", "sound", "sources.json");
        var credits = Text("CREDITS.md");
        var script = Text("art", "sound", "voice.py");
        string[] free = ["https://creativecommons.org/licenses/by/4.0/", "https://creativecommons.org/publicdomain/mark/1.0/", "https://creativecommons.org/publicdomain/zero/1.0/"];
        foreach (var source in sources.RootElement.EnumerateObject())
        {
            Assert.Contains($"(\"{source.Name}\", ", script);  // a recording nothing is cut from has no place here
            foreach (var said in new[] { "title", "author", "page" }) Assert.Contains(source.Value.GetProperty(said).GetString()!, credits);
            var licence = source.Value.GetProperty("licence").GetProperty("url").GetString()!;
            Assert.Contains(licence, free);
            Assert.Contains($"({licence})", credits);
        }
        // Every file of audio/ is a cut of the script, or a stroke of the bell's.
        Assert.Equal(Regex.Matches(script + Text("art", "sound", "bell.py"), @"^    ""([a-z]+\.\d)"": \(", RegexOptions.Multiline).Select(m => m.Groups[1].Value + ".wav").Order(),
            Directory.GetFiles(Path.Combine(Root, "audio"), "*.wav").Select(Path.GetFileName).Order());
    }
}
