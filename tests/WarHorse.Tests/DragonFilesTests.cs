// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the dragon's code and its files have to agree on, and the small things between it and the game.</summary>
public sealed class DragonFilesTests
{
    private static JsonElement Section(string file, string section) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", file)), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement.GetProperty(section);

    private static readonly Dictionary<string, JsonElement> Effects = Section("dragon.vfx.json", "vfx").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

    private static double Number(JsonElement of, string name, double without = 0) =>
        of.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Max(v => v.GetDouble()) : value.GetDouble() : without;

    private static double Least(JsonElement of, string name) => of.GetProperty(name) is { ValueKind: JsonValueKind.Array } both ? both[0].GetDouble() : of.GetProperty(name).GetDouble();

    [Fact]
    public void CodeAndFilesKnowTheSameEffectsAndTheSameLoot()
    {
        // The stars of her armour are in a file of their own, which NightStarsTests looks at.
        Assert.Equal(DragonKinds.Effects.Order(), Effects.Keys.Concat(NightStars.Effects).Order());
        Assert.Equal([DragonKinds.Loot], Section("dragon.json", "lootTables").EnumerateObject().Select(p => p.Name));
    }

    /// <summary>A light alone has none.</summary>
    private static IEnumerable<JsonElement> Parts(JsonElement effect) => effect.TryGetProperty("particles", out var parts) ? parts.EnumerateArray() : [];

    /// <summary>The looks with a part that would stay for half a minute or longer after a stop, which only ends what is still to come.</summary>
    internal static IEnumerable<string> Lasting() => Effects.Where(e => Parts(e.Value).Any(part => Number(part, "lifetime") >= 30)).Select(e => e.Key);

    /// <summary>The same three rules the horse's effects have (<see cref="VfxBlockTests"/>): pictures that are there, light by day and night, room for the particles there are.</summary>
    [Fact]
    public void EachPartHasItsPictureItsLightAndRoom()
    {
        foreach (var (look, effect) in Effects)
            foreach (var part in Parts(effect))
            {
                // A solid piece has its thing's own stone (RockFlightTests).
                if (part.TryGetProperty("model", out _)) continue;
                Assert.True(File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, part.GetProperty("texture").GetString()!)), look);
                var glows = Number(part, "emissive") == 1;
                // The stones out of her crater still glow a little.
                Assert.True(glows != (part.TryGetProperty("lit", out var lit) && lit.GetBoolean()) || look == DragonKinds.DiveStones && Number(part, "emissive") is > 0.3 and < 0.5, look);
                // The blow of her dive is out of our own More Spells, as bright as it is there: it lasts a moment. And so does the comet she comes as.
                if (glows) Assert.InRange(Number(part, "intensity", 1), 0.5, look.StartsWith("dragon-dive-", StringComparison.Ordinal) || look is DragonKinds.RageBall or DragonKinds.RageWhite or DragonKinds.RageComet ? 12 : 4);
                var most = Number(part, "burst") + Number(part, "rate") * Math.Min(Number(part, "lifetime"), Number(part, "duration", double.PositiveInfinity));
                Assert.InRange(Number(part, "maxCount"), Math.Ceiling(most), most + 3);
            }
    }

    /// <summary>What is seen to burn is what burns: as far, as wide, as long.</summary>
    [Fact]
    public void TheFlamesLieOnTheGroundThatHurts()
    {
        double[] Told(JsonElement part) => [.. part.GetProperty("shader").GetProperty("constants").EnumerateArray().Select(n => n.GetDouble())];
        // How far its flames stand from the middle, how long they burn, and what still glows when they are gone. The pieces of a strip lie so near to each other that no gap is wider than one flame.
        foreach (var (look, far, burns) in new[] { (DragonKinds.Flames, DragonNumbers.StripWide, DragonNumbers.StripBurns), (DragonKinds.Burns, 3, 8), (DragonKinds.RockBurns, 2.5, 4) })
        {
            var parts = Effects[look].GetProperty("particles").EnumerateArray().Select(Told).ToArray();
            Assert.All(parts, p => Assert.Equal(burns, p[5]));
            Assert.All(parts.Where(p => p[0] == 0), p => Assert.InRange(p[2], far * 0.85, far));
            Assert.Equal([2, 3], parts.Where(p => p[0] == 0).Select(p => p[7]));
            // Its light is one of the few that all burning ground shares (GroundLights).
            Assert.False(Effects[look].TryGetProperty("light", out _));
        }
        var wide = Effects[DragonKinds.Flames].GetProperty("particles").EnumerateArray().Select(Told).Where(p => p[0] == 0).Max(p => p[4]);
        Assert.True(DragonNumbers.StripLong / DragonKinds.Pieces < 2 * Told(Effects[DragonKinds.Flames].GetProperty("particles")[0])[2] + wide / 2);
    }

    /// <summary>Seen from the ground when she circles nobody sees the end of it, and nobody burns whose game doesn't draw it. Splinters and torn ropes are small and are there only when somebody fights her.</summary>
    [Fact]
    public void NoEffectOfHersEndsNearerThanSheCircles() =>
        Assert.All(DragonKinds.Effects.Except([DragonKinds.Hit, DragonKinds.Glances, DragonKinds.Ropes, DragonKinds.StormTorn, DragonKinds.StormBlows, DragonKinds.StormRush, DragonKinds.BurntEdge, .. NightStars.Effects]), look => Assert.True(Effects[look].GetProperty("cullDistance")[0].GetDouble() > DragonNumbers.Height, look));

    /// <summary>By day only the picture of the flames is another one: the same pieces, the same numbers, the same seconds.</summary>
    [Fact]
    public void FireOnTheGroundIsTheSameByDayButForItsPicture()
    {
        foreach (var look in DragonKinds.ByDay)
        {
            var night = Effects[look].GetRawText();
            Assert.Contains("vfx/ground-fire.png", night, StringComparison.Ordinal);
            Assert.Equal(night.Replace("vfx/ground-fire.png", "vfx/ground-fire-day.png", StringComparison.Ordinal), Effects[DragonKinds.Day(look)].GetRawText());
        }
        // And none is forgotten. Her storm sees to its own ring, and the signs on the ground are there for two seconds under a sky that is no day's any more.
        Assert.Equal(DragonKinds.ByDay.Order(), Effects.Where(e => !e.Key.StartsWith("dragon-storm", StringComparison.Ordinal) && e.Key is not (DragonKinds.DiveSign or DragonKinds.MeteorSign) && e.Value.GetRawText().Contains("vfx/ground-fire.png", StringComparison.Ordinal)).Select(e => e.Key).Order());
    }

    /// <summary>The light of burning ground is told how bright it is from moment to moment, and what lies on burnt ground is there as long as the code wants it (<see cref="BurntSeen"/>).</summary>
    [Fact]
    public void TheLightOfTheGroundAndWhatLiesOnBurntGroundStayUntilTheyAreEnded()
    {
        var light = Effects[DragonKinds.GroundLight].GetProperty("light");
        Assert.False(light.TryGetProperty("lifetime", out _));
        Assert.Equal((10, 0), (Number(light, "radius"), Number(light, "fog", 1)));
        Assert.True(Effects[DragonKinds.GroundLight].GetProperty("cullDistance")[0].GetDouble() >= GroundLights.Far);
        var lies = Effects[DragonKinds.BurntEdge];
        Assert.True(lies.GetProperty("cullDistance")[0].GetDouble() > BurntSeen.EdgeFar && lies.GetProperty("cullDistance")[1].GetDouble() > BurntSeen.EdgeLeaves);
        foreach (var part in lies.GetProperty("particles").EnumerateArray())
        {
            // How many there can be stands in the shader's own numbers too.
            Assert.Equal(Number(part, "burst"), part.GetProperty("shader").GetProperty("constants")[1].GetDouble());
            Assert.False(part.TryGetProperty("rate", out _));
        }
    }

    /// <summary>What goes on until the code ends it, and what ends by itself (<see cref="DragonBreaths"/>).</summary>
    [Fact]
    public void WhatIsAtHerJawsGoesOnUntilItIsEndedAndTheRestEnds()
    {
        foreach (var look in new[] { DragonKinds.Draws, DragonKinds.Maw, DragonKinds.Strike, DragonKinds.Steam, DragonKinds.Trail, DragonKinds.Trench, DragonKinds.Scar, DragonKinds.Charge, DragonKinds.Neck })
            Assert.All(Effects[look].GetProperty("particles").EnumerateArray(), p => Assert.True(p.TryGetProperty("rate", out _) ? !p.TryGetProperty("duration", out _) : Number(p, "lifetime") > 30, look));
        foreach (var look in new[] { DragonKinds.Bursts, DragonKinds.Blast, DragonKinds.Breaks, DragonKinds.Flames, DragonKinds.Fells, DragonKinds.Torch })
            Assert.All(Effects[look].GetProperty("particles").EnumerateArray(), p => Assert.True(!p.TryGetProperty("rate", out _) || p.TryGetProperty("duration", out _), look));
        Assert.All(Effects[DragonKinds.Coughs].GetProperty("particles").EnumerateArray(), p => Assert.InRange(Number(p, "duration"), 0.5, DragonBreaths.CoughsFor));
    }

    /// <summary>The slot the fire hangs on is the place in her mouth, and the way it goes is seen from the joint of her head.</summary>
    [Fact]
    public void HerBodyHasThePlaceInHerMouth()
    {
        var slots = Section("dragon.bodies.json", "bodies").GetProperty("dragon-a-body").GetProperty("slots");
        Assert.Equal("mouth_fire", slots.GetProperty(DragonKinds.MouthSlot.ToString()).GetString());
        Assert.Equal("head", slots.GetProperty(nameof(Slot.Head)).GetString());
    }

    [Fact]
    public void EveryReasonAndEveryClipHasItsWord()
    {
        var words = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "i18n", "en.json"))).RootElement;
        Assert.All(WildDragons.WhyKeys.Values, key => Assert.True(words.TryGetProperty(key, out _), key));
        Assert.Equal(Enum.GetValues<DragonSpares>().Where(s => s != DragonSpares.No).Order(), WildDragons.WhyKeys.Keys.Order());
    }

    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path]))).RootElement;

    /// <summary>art/anim/write_recipe.py knows nothing of the dragon and takes its steps out of the recipe whenever it runs.</summary>
    [Fact]
    public void TheRecipeAndTheGraphAreWhatTheAnimatorMade()
    {
        const string again = "run python3 art/dragon/game.py install . (art/anim/write_recipe.py takes the dragon's steps out of assets/cook.json, so it has to run after that)";
        var asked = Read("art", "dragon", "game", "cook.steps.json").EnumerateArray().ToArray();
        var steps = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("tool").GetString() == "animcook"
            && (s.TryGetProperty("skeleton", out var of) && of.ToString() == "dragon" || s.TryGetProperty("name", out var name) && name.ToString() == "dragon")).ToArray();
        // Her skeleton, and a step for each file of clips the tables name: flight, ground, rider, fire, fight, feel, home care, and yard.
        var filesCount = Read("models", "dragon-flight.json").GetProperty("files").EnumerateObject().Count()
            + Read("models", "dragon-care.json").GetProperty("files").EnumerateObject().Count()
            + Read("models", "dragon-yard.json").GetProperty("files").EnumerateObject().Count();
        Assert.Equal(1 + filesCount, asked.Length);
        Assert.True(steps.Length == asked.Length && steps.Zip(asked).All(s => JsonElement.DeepEquals(s.First, s.Second)), $"{steps.Length} steps: {again}");
        Assert.True(JsonElement.DeepEquals(Read("blocks", "dragon.animations.json"), Read("art", "dragon", "game", "dragon.animations.json")), again);
    }

    /// <summary>One state with a name of the game's own, and Kiln takes neither the graph nor a body that uses it: then there are no dragons at all.</summary>
    [Fact]
    public void NoStateIsCalledLikeOneOfTheGame()
    {
        AnimState[] games = [AnimState.Idle, AnimState.Walk, AnimState.Run, AnimState.Sprint, AnimState.IdleCombat, AnimState.Fall, AnimState.IdleSneak, AnimState.Sneak, AnimState.Dead, AnimState.Stun, "Stagger"];
        Assert.Equal(AnimState.Fall, new AnimState("fall"));
        var states = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states").EnumerateObject().Select(s => s.Name).ToList();
        Assert.DoesNotContain(states, s => games.Contains(new AnimState(s)) || s.Equals("stagger", StringComparison.OrdinalIgnoreCase));
        // Those still to come too.
        Assert.DoesNotContain(DragonClips.All.Where(c => c.Made), c => games.Contains(new AnimState(c.Shown)));
    }

    /// <summary>What isn't made yet shows the glide. When the animator's next clips come, this list gets shorter and nothing else changes.</summary>
    [Fact]
    public void EveryClipIsAStateOfTheGraphOrKnownToBeMissing()
    {
        var states = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        Assert.All(DragonClips.All.Where(c => c.Made), c => Assert.Equal(c.Loops, states.GetProperty(c.Shown).GetProperty("loop").GetBoolean()));
        Assert.DoesNotContain(DragonClips.All, c => !c.Made);
        Assert.All(DragonClips.All, c => Assert.True(states.TryGetProperty(c.Shown, out _), c.Name));
        // It roars to the end before it dives, and its crash fits the second in which it strikes.
        Assert.InRange(DragonClips.Roar.Seconds, 0, DragonNumbers.WarnsLeast);
        Assert.All(new[] { DragonFlight.Steep, DragonFlight.Low }, crash => Assert.InRange(DragonFlight.FlatIn, crash.Begins.Seconds, crash.Clip.Seconds));
    }

    /// <summary>Asked for one the graph doesn't have, a tamed one would stand and lie there as if she glided.</summary>
    [Fact]
    public void EveryClipOfATamedOneOnTheGroundIsAStateOfTheGraph()
    {
        var states = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        Assert.All(OwnGround.All, c => Assert.True(states.TryGetProperty(c.Shown, out var state) && state.GetProperty("loop").GetBoolean() == c.Loops, c.Name));
        Assert.All(DragonHome.Clips.Values, c => Assert.True(states.TryGetProperty(c.Name, out var state) && state.GetProperty("loop").GetBoolean() == c.Loops, c.Name));
    }

    /// <summary>DragonHome.Clips, DragonHome.Wired, models/dragon-care.json, models/sized/dragon-care-clips.glb, assets/cook.json, blocks/dragon.animations.json, and the cooked package all agree on every clip, length and moment.</summary>
    [Fact]
    public void DragonCareClipsMatchGlbTableRecipeGraphAndPackage()
    {
        Assert.Equal(16, DragonHome.Clips.Count);
        Assert.Equal(DragonHome.Clips.Keys.Order(StringComparer.Ordinal), DragonHome.Wired.Order(StringComparer.Ordinal));

        var careTable = Read("models", "dragon-care.json");
        Assert.Equal(careTable.GetProperty("trough").GetDouble() * DragonNumbers.MadeAt, DragonHome.TroughStand, 4);
        Assert.Equal(careTable.GetProperty("water").GetDouble() * DragonNumbers.MadeAt, DragonHome.DrinkLowStand, 4);

        var glbBytes = File.ReadAllBytes(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", "dragon-care-clips.glb"));
        using var glbDoc = JsonDocument.Parse(glbBytes.AsMemory(20, BinaryPrimitives.ReadInt32LittleEndian(glbBytes.AsSpan(12))));
        var accessors = glbDoc.RootElement.GetProperty("accessors");
        var glbSeconds = glbDoc.RootElement.GetProperty("animations").EnumerateArray().ToDictionary(
            a => a.GetProperty("name").GetString()!,
            a => a.GetProperty("samplers").EnumerateArray().Max(s => accessors[s.GetProperty("input").GetInt32()].GetProperty("max")[0].GetDouble()),
            StringComparer.Ordinal);
        Assert.Equal(DragonHome.Clips.Keys.Order(StringComparer.Ordinal), glbSeconds.Keys.Order(StringComparer.Ordinal));

        var careStates = careTable.GetProperty("states");
        var careLinks = careTable.GetProperty("links");
        var graphStates = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        var recipeClips = Read("assets", "cook.json").GetProperty("steps").EnumerateArray()
            .Single(s => s.TryGetProperty("gltf", out var gltf) && gltf.GetString() == "../models/sized/dragon-care-clips.glb")
            .GetProperty("clips");
        var cookedClips = Read("assets", "cooked", "clips.json").GetProperty("clips");
        var assets = Read("assets", "assets.json").GetProperty("entries").EnumerateArray()
            .Where(e => e.TryGetProperty("type", out var t) && t.GetString() == "keen::JointAnimation")
            .GroupBy(e => e.GetProperty("file").GetString()!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last().GetProperty("guid").GetString()!, StringComparer.Ordinal);

        foreach (var (name, spec) in DragonHome.Clips)
        {
            // Loops play for their full GLB length; links run 0.5 s past goOverAt so late transitions never freeze.
            var expectedGlb = spec.Loops ? spec.Seconds : spec.Seconds + 0.5;
            Assert.Equal(expectedGlb, glbSeconds[name], 3);

            var entry = spec.Loops ? careStates.GetProperty(name) : careLinks.GetProperty(name);
            Assert.Equal(expectedGlb, entry.GetProperty("seconds").GetDouble(), 3);
            if (!spec.Loops) Assert.Equal(spec.Seconds, entry.GetProperty("goOverAt").GetDouble(), 3);
            Assert.Equal(DragonHome.BlendIn, entry.GetProperty("blendIn").GetSingle(), 4);

            var graphState = graphStates.GetProperty(name);
            Assert.Equal(name, graphState.GetProperty("clip").GetString());
            Assert.Equal(spec.Loops, graphState.GetProperty("loop").GetBoolean());
            Assert.Equal(DragonHome.BlendIn, graphState.GetProperty("blendIn").GetSingle(), 4);
            Assert.Equal("SmoothStep", graphState.GetProperty("blendCurve").GetString());

            var key = spec.Loops ? $"dragon.{name}" : $"dragon.{name}.once";
            var rec = recipeClips.GetProperty(key);
            Assert.Equal(name, rec.GetProperty("animation").GetString());
            Assert.Equal(spec.Loops, rec.GetProperty("loop").GetBoolean());

            var cooked = cookedClips.GetProperty(key);
            Assert.Equal(spec.Loops, cooked.GetProperty("loop").GetBoolean());
            Assert.Equal(expectedGlb, cooked.GetProperty("duration").GetDouble(), 2);
            Assert.True(cooked.GetProperty("frames").GetInt32() > 0 && cooked.GetProperty("bytes").GetInt32() > 1000, key);

            var relFile = $"cooked/clip_{key}.bin";
            Assert.True(assets.TryGetValue(relFile, out var guid), $"missing assets.json entry {relFile}");
            Assert.Equal(cooked.GetProperty("guid").GetString(), guid, ignoreCase: true);
            Assert.True(File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", relFile)), $"missing file assets/{relFile}");
        }

        // Heavy moments in DragonHome.Moments agree with models/dragon-care.json.
        var careMoments = careTable.GetProperty("moments");
        Assert.Equal([careMoments.GetProperty("bed_down").GetProperty("breastSinks")[0].GetDouble(), careMoments.GetProperty("bed_down").GetProperty("rightHandStrikes")[0].GetDouble(), careMoments.GetProperty("bed_down").GetProperty("leftHandStrikes")[0].GetDouble()],
            DragonHome.Moments["bed_down"].Select(m => m.At).ToArray());
        Assert.Equal([careMoments.GetProperty("bed_up").GetProperty("rightHandStrikes")[0].GetDouble(), careMoments.GetProperty("bed_up").GetProperty("leftHandStrikes")[0].GetDouble(), careMoments.GetProperty("bed_up").GetProperty("heavesUp")[0].GetDouble()],
            DragonHome.Moments["bed_up"].Select(m => m.At).ToArray());
        Assert.Equal([careMoments.GetProperty("bed_up_quick").GetProperty("rightHandStrikes")[0].GetDouble(), careMoments.GetProperty("bed_up_quick").GetProperty("leftHandStrikes")[0].GetDouble(), careMoments.GetProperty("bed_up_quick").GetProperty("heavesUp")[0].GetDouble()],
            DragonHome.Moments["bed_up_quick"].Select(m => m.At).ToArray());

        // Empty wired set keeps the unwired fallback onto OwnGround.Lie / OwnGround.Stand.
        var empty = new HashSet<string>(StringComparer.Ordinal);
        Assert.Equal(OwnGround.Lie, DragonHome.ResolveClip("bed_sleep", HomePosture.BedSleep, empty));
        Assert.Equal(OwnGround.Stand, DragonHome.ResolveClip("drink_low", HomePosture.Drinking, empty));
        Assert.Equal("bed_sleep", DragonHome.ResolveClip("bed_sleep", HomePosture.BedSleep).Name);
    }

    /// <summary>models/dragon-yard.json, models/sized/dragon-yard-clips.glb, assets/cook.json, and blocks/dragon.animations.json agree on every dragon yard clip.</summary>
    [Fact]
    public void DragonYardClipsMatchTableRecipeGraphAndGlb()
    {
        var yardTable = Read("models", "dragon-yard.json");
        var links = yardTable.GetProperty("links").EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        Assert.Equal(["scratch", "sniff_low", "stretch"], links.Keys.Order(StringComparer.Ordinal));

        var graphStates = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        var recipeClips = Read("assets", "cook.json").GetProperty("steps").EnumerateArray()
            .Single(s => s.TryGetProperty("gltf", out var gltf) && gltf.GetString() == "../models/sized/dragon-yard-clips.glb")
            .GetProperty("clips");
        Assert.Equal(links.Count, recipeClips.EnumerateObject().Count());

        Dictionary<string, double>? glbSeconds = null;
        var glbPath = Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", "dragon-yard-clips.glb");
        if (File.Exists(glbPath) && new FileInfo(glbPath).Length > 10_000)
        {
            var glbBytes = File.ReadAllBytes(glbPath);
            using var glbDoc = JsonDocument.Parse(glbBytes.AsMemory(20, BinaryPrimitives.ReadInt32LittleEndian(glbBytes.AsSpan(12))));
            var accessors = glbDoc.RootElement.GetProperty("accessors");
            glbSeconds = glbDoc.RootElement.GetProperty("animations").EnumerateArray().ToDictionary(
                a => a.GetProperty("name").GetString()!,
                a => a.GetProperty("samplers").EnumerateArray().Max(s => accessors[s.GetProperty("input").GetInt32()].GetProperty("max")[0].GetDouble()),
                StringComparer.Ordinal);
            Assert.Equal(links.Keys.Order(StringComparer.Ordinal), glbSeconds.Keys.Order(StringComparer.Ordinal));
        }

        foreach (var (name, entry) in links)
        {
            var seconds = entry.GetProperty("seconds").GetDouble();
            var goOverAt = entry.GetProperty("goOverAt").GetDouble();
            Assert.InRange(seconds - goOverAt, 0.45, 0.55);
            if (glbSeconds is not null)
                Assert.Equal(seconds, glbSeconds[name], 3);

            var graphState = graphStates.GetProperty(name);
            Assert.Equal(name, graphState.GetProperty("clip").GetString());
            Assert.False(graphState.GetProperty("loop").GetBoolean());
            Assert.Equal(entry.GetProperty("blendIn").GetDouble(), graphState.GetProperty("blendIn").GetDouble(), 4);
            Assert.Equal("SmoothStep", graphState.GetProperty("blendCurve").GetString());

            var rec = recipeClips.GetProperty($"dragon.{name}.once");
            Assert.Equal(name, rec.GetProperty("animation").GetString());
            Assert.False(rec.GetProperty("loop").GetBoolean());
        }
    }

    /// <summary>With a rider she moves as fast as her clips play, and as softly from one to the other as they fade: what the code reckons with is what the graph has. Else her feet slide.</summary>
    [Fact]
    public void OnTheGroundTheGraphPlaysAsFastAsSheMoves()
    {
        var states = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        Assert.Equal(20, OwnGround.Ridden.All.Select(c => c.Shown).Distinct().Count());
        // One row of pictures for all that goes on in the stride: with "sync" both clips of a fade stand still until it is over, so she goes over by the number, and the graph fades nothing. Its ends are the turns on the spot.
        var row = states.GetProperty("walk_ridden_on").GetProperty("blend");
        Assert.Equal("turn", row.GetProperty("input").GetString());
        Assert.Equal([("-2", "turn_left"), ("-1", "walk_left"), ("0", "walk"), ("1", "walk_right"), ("2", "turn_right")], row.GetProperty("clips").EnumerateObject().Select(c => (c.Name, c.Value.GetString()!)));
        Assert.Equal((false, -1, 2f), (row.GetProperty("circular").GetBoolean(), row.GetProperty("smoothing").GetInt32(), OwnGround.OnTheSpot));
        foreach (var clip in OwnGround.Calm.All.Concat(OwnGround.Ridden.All))
        {
            var (state, made) = (states.GetProperty(clip.Shown), states.GetProperty(DragonClips.Listed(clip.Name)));
            Assert.Equal((clip.Shown, clip.Fast), (clip.Shown, state.TryGetProperty("speed", out var fast) ? fast.GetSingle() : 1));
            Assert.Equal((clip.Shown, clip.Joins ?? clip.Fades, "SmoothStep"), (clip.Shown, state.GetProperty("blendIn").GetSingle(), state.GetProperty("blendCurve").GetString()));
            Assert.Equal((clip.Shown, clip.Joins is not null), (clip.Shown, state.TryGetProperty("sync", out var sync) && sync.GetBoolean()));
            var plays = state.TryGetProperty("blend", out _) ? "blend" : "clip";
            Assert.Equal((clip.Joins is null ? made.GetProperty(plays) : row).GetRawText(), state.GetProperty(plays).GetRawText());
        }
    }

    /// <summary>The hunt has no list of what it shows, so a clip that is missing in the files would show as a glide and nobody would know.</summary>
    [Fact]
    public void EveryClipOfTheHuntIsAStateOfTheGraph()
    {
        var states = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        var shown = typeof(HuntClips).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Select(f => f.GetValue(null)).OfType<DragonClip>()
            .Concat(Enum.GetValues<HuntBlow>().Where(HuntStroke.IsGiven).SelectMany(b => new[] { HuntClips.Of(b), HuntClips.Of(b, true) }).Distinct()).Append(HuntClips.Killed.Clip).Append(HuntClips.Killed.Dead).ToList();
        Assert.InRange(shown.Count, 18, 110);
        Assert.All(shown, c => Assert.Equal((c.Name, c.Loops), (c.Name, states.GetProperty(c.Shown).GetProperty("loop").GetBoolean())));
        Assert.DoesNotContain(shown, DragonClips.All.Contains);
        // What strikes the ground as she dies, and her last call with the breath that leaves her.
        var moments = Read("models", "dragon-flight.json").GetProperty("moments").GetProperty(HuntClips.Killed.Clip.Name);
        Assert.Equal(moments.GetProperty("headFalls")[0].GetDouble(), Assert.Single(HuntClips.Killed.Strikes), 2);
        Assert.InRange(HuntClips.Killed.Calls, moments.GetProperty("breathesIn")[0][1].GetDouble(), moments.GetProperty("breathesOut")[0][0].GetDouble());
        Assert.True(moments.GetProperty("still")[0].GetDouble() < HuntClips.Killed.Clip.Seconds);
    }

    /// <summary>The dust comes as her limbs come down: with a new clip these have to be new too.</summary>
    [Fact]
    public void AsSheSinksTheDustComesWithHerLimbs()
    {
        var moments = Read("models", "dragon-flight.json").GetProperty("moments").GetProperty(HuntClips.DazedIn.Name);
        double[] file = [.. new[] { "leftHandStrikes", "breastFalls", "headFalls" }.Select(m => moments.GetProperty(m)[0].GetDouble())];
        double[] ours = [DragonFeel.HandFalls, DragonFeel.BreastFalls, DragonFeel.HeadFalls];
        Assert.Equal(file, ours);
        double[] wing = moments.TryGetProperty("wingFalls", out var falls) ? [falls[0].GetDouble()] : [];
        double[] slaps = [.. DragonFeel.Of(DragonDoes.Dazed, DragonPhase.Sign)!.Looks.Where(l => l.Look == DragonKinds.Slap).Select(l => l.After)];
        Assert.Equal(wing, slaps);
    }

    /// <summary>The net strikes her, and then her breast the ground: the view goes down with her as hard as when she is beaten, and as hard once more as she tears loose.</summary>
    [Fact]
    public void UnderTheNetTheGroundShakesAsHerBreastComesDownAndAsSheTearsLoose()
    {
        var falls = Read("models", "dragon-flight.json").GetProperty("moments").GetProperty(HuntClips.NetFalls.Name);
        Assert.Equal(falls.GetProperty("breastFalls")[0].GetDouble(), HuntClips.NetStrikes + DragonFeel.NetFells, 6);
        var beaten = DragonFeel.Of(DragonDoes.Dazed, DragonPhase.Sign)!.Shakes.MaxBy(s => s.Metres);
        Assert.Equal(beaten with { After = DragonFeel.NetFells }, DragonFeel.Of(DragonDoes.NetOnHer, DragonPhase.Now)!.Shakes[^1]);
        Assert.Equal(beaten with { After = 0 }, Assert.Single(DragonFeel.Of(DragonDoes.NetBursts, DragonPhase.Now)!.Shakes));
    }

    /// <summary>What it shows and how it slides are mixed of the same clips in the same shares, on whatever ground; and only how it slides differs from one to the other.</summary>
    [Theory]
    [InlineData("crash", "links", "crash")]
    [InlineData("crash", "states", "dead")]
    [InlineData("crash_low", "links", "crash_low")]
    [InlineData("crash_low", "states", "dead_low")]
    public void ItsCrashIsMixedAsTheGraphMixesIt(string crash, string part, string shown)
    {
        var made = Read("models", "dragon-flight.json").GetProperty(part).GetProperty(shown).GetProperty("clips");
        var states = Section("dragon.animations.json", "animations").GetProperty("dragon-moves").GetProperty("states");
        foreach (var (turn, climb) in new[] { (0f, 0f), (1, 0), (-1, 0), (0, 1), (0, -1), (0.3f, 0.6f), (-0.8f, -0.5f), (1, 1) })
        {
            Dictionary<(float, float), float> graph = [];
            void Add(JsonElement node, float share)
            {
                if (node.ValueKind == JsonValueKind.String)
                {
                    var place = made.GetProperty(node.GetString()!);
                    var at = (place.GetProperty("turn").GetSingle(), place.GetProperty("climb").GetSingle());
                    graph[at] = graph.GetValueOrDefault(at) + share;
                    return;
                }
                var blend = node.GetProperty("blend");
                var value = blend.GetProperty("input").GetString() == "turn" ? turn : climb;
                foreach (var one in blend.GetProperty("clips").EnumerateObject())
                    if (1 - MathF.Abs(value - float.Parse(one.Name, System.Globalization.CultureInfo.InvariantCulture)) is var part && part > 0) Add(one.Value, share * part);
            }
            Add(states.GetProperty(DragonClips.All.Single(c => c.Name == shown).Shown), 1);
            var mine = DragonTables.Mix(crash, turn, climb);
            Assert.Equal(1, mine.Sum(m => m.Share), 5);
            Assert.All(mine, m => Assert.Equal(graph.GetValueOrDefault((m.Clip.Turn, m.Clip.Climb)), m.Share, 5));
        }
        var kind = new[] { DragonFlight.Steep, DragonFlight.Low }.Single(k => k.Clip.Name == crash);
        foreach (var (clip, _) in DragonTables.Mix(crash, 0, 0))
        {
            Assert.All(clip.Way.Zip(kind.Way), two => Assert.Equal((two.Second.Nose, two.Second.Bank, two.Second.Turn), (two.First.Nose, two.First.Bank, two.First.Turn)));
            Assert.InRange(clip.Strikes["breast"], 0.15, 0.65);
            Assert.All(new[] { "breast", "hips", "tail", "wings" }, part => Assert.InRange(clip.Strikes[part], 0.15, kind.Clip.Seconds - 0.1));
        }
    }

    /// <summary>The animator's file and the code mean the same body: the point it turns about, the numbers the clips are mixed by, and wing beats where the sound is.</summary>
    [Fact]
    public void TheNumbersOfTheClipsFitTheCode()
    {
        Assert.Equal([DragonNumbers.Turns.X, DragonNumbers.Turns.Y, DragonNumbers.Turns.Z], DragonTables.Pivot);
        HashSet<string> inputs = [];
        void Look(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array) foreach (var one in e.EnumerateArray()) Look(one);
            if (e.ValueKind != JsonValueKind.Object) return;
            foreach (var part in e.EnumerateObject())
                if (part.Name == "input") inputs.Add(part.Value.GetString()!);
                else Look(part.Value);
        }
        Look(Read("blocks", "dragon.animations.json"));
        Assert.Equal(DragonKinds.Numbers.Order(), inputs.Order());
        Assert.InRange(DragonKinds.Numbers.Count, 1, 4);   // what one creature's graph has room for
        Assert.Equal((3, 4, 2, 2), (DragonClips.Beat.Pushes.Count, DragonClips.Launch.Pushes.Count, DragonClips.Harder.Pushes.Count, DragonClips.PullOut.Pushes.Count));
        Assert.All(DragonClips.All, c => Assert.All(c.Pushes, push => Assert.InRange(push, 0, c.Seconds)));
    }

    /// <summary>The jet begins at her mouth, and no wing tip is where the code doesn't know of it: both as the clips have them, whichever body they were made on.</summary>
    [Fact]
    public void HerMouthAndHerWingTipsAreWhereTheClipsHaveThem()
    {
        var file = new Skeleton(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", "dragon-clips.glb"));
        List<Vector3> mouths = [];
        foreach (var (clip, until) in new[] { ("plunge_fire", 2.6), ("plunge_out_fire", 2.35), ("dive_fire", 2.6), ("pull_out_fire", 2.35) })
            for (var t = 0.0; t <= until; t += until / 6) mouths.Add(file.Places(clip, t)["mouth_fire"] - DragonNumbers.Turns);
        var mean = mouths.Aggregate(Vector3.Zero, (sum, p) => sum + p) / mouths.Count;
        Assert.True(Vector3.Distance(mean, DragonNumbers.Mouth) < 0.5, $"her mouth is at {mean}, from {mouths.MinBy(p => p.Y)} to {mouths.MaxBy(p => p.Y)}, the code has {DragonNumbers.Mouth}");
        double widest = 0;
        foreach (var clip in new[] { DragonClips.Glide, DragonClips.Beat, DragonClips.Launch, DragonClips.PullOut })
            for (var t = 0.0; t < clip.Seconds; t += clip.Seconds / 30) widest = Math.Max(widest, file.Places(clip.Name, t).Values.Max(p => Math.Abs(p.X)));
        // The skin goes on behind the last joint, and the code has the whole wing, stretched out.
        Assert.True(DragonNumbers.Wing - widest is > -0.1 and < 3.5, $"her last joint is {widest:0.0} m out, the code has {DragonNumbers.Wing}");
        var bounds = Section("dragon.bodies.json", "bodies").GetProperty("dragon-a-body").GetProperty("visualBounds").GetProperty("max");
        Assert.True(bounds[0].GetDouble() >= DragonNumbers.Wing, "the game would stop drawing her while a wing tip is still in the picture");
        var models = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("tool").GetString() == "modelcook" && s.GetProperty("name").GetString()!.StartsWith("models/dragon", StringComparison.Ordinal)).ToArray();
        // In both colours: calm, raging, with the net on her and with half of it.
        Assert.Equal(8, models.Length);
        Assert.All(models, m => Assert.True(m.GetProperty("bounds").GetProperty("max")[0].GetDouble() >= DragonNumbers.Wing));
    }

    /// <summary>Everybody models and moves her at one size, and the game has her at <see cref="DragonNumbers.MadeAt"/> times that: art/dragon/size.py makes those files, the last step before a cook. This fails when
    /// the artist's file or the number is newer than what was made of it.</summary>
    [Fact]
    public void TheCookGetsHerInTheSizeTheCodeSays()
    {
        var models = Path.Combine(AssetAndProjectTests.RepoRoot, "models");
        string[] all = [.. new[] { "dragon", "dragon_b", "dragon_night", "dragon_night_b" }.SelectMany(b => new[] { b, b + "_lod1", b + "_lod2", b + "_lod3" }), "dragon-clips", "dragon-ground-clips", "dragon-ride-clips", "dragon-aim-clips", "dragon-stand-fire-clips", "dragon-fight-clips", "dragon-storm-clips", "dragon-stalk-clips", "dragon-net-clips", "dragon-finish-clips", "dragon-rage-clips", "dragon-chain-clips", "dragon-tug-clips", "dragon-feel-clips", "dragon-care-clips", "dragon-yard-clips"];
        // Her own two with the net of a trap on them (art/trap/carried.py): each made from the finished file it has the body of. The net is a wild one's, so there is none in the armour (art/dragon/armour/join.py).
        var netted = all.Where(n => !n.EndsWith("-clips", StringComparison.Ordinal) && !n.StartsWith("dragon_night", StringComparison.Ordinal)).SelectMany(n => new[] { "_net", "_net_half" }, (n, net) => (Of: n, Name: n.Contains("_lod", StringComparison.Ordinal) ? n.Insert(n.IndexOf("_lod", StringComparison.Ordinal), net) : n + net)).ToArray();
        Assert.Equal(all.Concat(netted.Select(n => n.Name)).Order(StringComparer.Ordinal), Directory.EnumerateFiles(Path.Combine(models, "sized")).Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal));
        string Made(string name)
        {
            var bytes = File.ReadAllBytes(Path.Combine(models, "sized", name + ".glb"));
            return JsonDocument.Parse(bytes.AsMemory(20, BitConverter.ToInt32(bytes, 12))).RootElement.GetProperty("asset").GetProperty("extras").GetRawText();
        }
        Assert.All(netted, n => Assert.Equal((n.Name, Made(n.Of)), (n.Name, Made(n.Name))));
        foreach (var name in all)
        {
            var bytes = File.ReadAllBytes(Path.Combine(models, "sized", name + ".glb"));
            var says = JsonDocument.Parse(bytes.AsMemory(20, BitConverter.ToInt32(bytes, 12))).RootElement.GetProperty("asset").GetProperty("extras");
            Assert.Equal((name, DragonNumbers.MadeAt), (name, says.GetProperty("dragonSize").GetSingle()));
            Assert.Equal((name, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(models, name.Replace("dragon_night", "mounts/dragon/armour/night", StringComparison.Ordinal) + ".glb"))))), (name, says.GetProperty("dragonOf").GetString()));
        }
        // Only those are cooked: her skeleton, her clips, both her bodies, and both in their armor (art/dragon/armour/join.py).
        var steps = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.TryGetProperty("skeleton", out var k) && k.GetString() == "dragon" && s.TryGetProperty("gltf", out _)
            || s.GetProperty("op").GetString() == "skeleton" && s.GetProperty("name").GetString() == "dragon").ToList();
        var cooked = steps.SelectMany(s => s.TryGetProperty("lods", out var lods) ? lods.EnumerateArray().Append(s.GetProperty("gltf")) : [s.GetProperty("gltf")]).Select(f => f.GetString()!).Distinct();
        Assert.Equal(all.Concat(netted.Select(n => n.Name)).Select(n => $"../models/sized/{n}.glb").Order(StringComparer.Ordinal), cooked.Order(StringComparer.Ordinal));

        // And her lengths that are in no model.
        var made = Read("art", "dragon", "size.json");
        var body = Section("dragon.bodies.json", "bodies").GetProperty("dragon-a-body");
        foreach (var part in made.GetProperty("body").EnumerateObject()) Same(part.Value, body.GetProperty(part.Name));
        Assert.All(steps.Where(s => s.GetProperty("op").GetString() == "model"), s => Same(made.GetProperty("box"), s.GetProperty("bounds")));

        static void Same(JsonElement big, JsonElement small)
        {
            var (a, b) = (Numbers(big).ToList(), Numbers(small).ToList());
            Assert.Equal(a.Count, b.Count);
            Assert.All(a.Zip(b), n => Assert.Equal(n.First * DragonNumbers.MadeAt, n.Second, 0.001));
        }
        static IEnumerable<double> Numbers(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.Number => [e.GetDouble()],
            JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Numbers(p.Value)),
            JsonValueKind.Array => e.EnumerateArray().SelectMany(Numbers),
            _ => [],
        };
    }

    /// <summary>The same of what came out of the cook, and that is what the game loads: her neck is where the code puts a rider, and she stands as high as the code lets her down.</summary>
    [Fact]
    public void TheCookedOneIsAsBigAsTheCodeSays()
    {
        var joints = Read("assets", "cooked", "dragon.skeleton.json").GetProperty("joints").EnumerateArray().ToArray();
        var (place, turn) = (Vector3.Zero, Quaternion.Identity);
        for (var at = Array.FindIndex(joints, j => j.GetProperty("name").GetString() == DragonMeasures.SeatJoint); at >= 0; at = joints[at].GetProperty("parent") is { ValueKind: JsonValueKind.Number } up ? up.GetInt32() : -1)
        {
            var (t, r) = (joints[at].GetProperty("translation"), joints[at].GetProperty("rotation"));
            var own = new Quaternion(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle());
            (place, turn) = (Vector3.Transform(place, own) + new Vector3(t[0].GetSingle(), t[1].GetSingle(), t[2].GetSingle()), own * turn);
        }
        Assert.True((place - DragonMeasures.Joint).Length() < 0.005f, $"{DragonMeasures.SeatJoint} is cooked at {place}, the code has it at {DragonMeasures.Joint}");
    }

    /// <summary>The game mirrors x: her fire goes along -x of its joint there, along +x in the animator's file. So below that joint is still below, and deeper in her throat would be +x.</summary>
    [Fact]
    public void HerFireGoesAlongMinusXOfItsJoint()
    {
        var fire = Read("assets", "cooked", "dragon.skeleton.json").GetProperty("joints").EnumerateArray().Single(j => j.GetProperty("name").GetString() == "mouth_fire");
        float[] t = [.. fire.GetProperty("translation").EnumerateArray().Select(n => n.GetSingle())], r = [.. fire.GetProperty("rotation").EnumerateArray().Select(n => n.GetSingle())];
        var fromHead = Vector3.Normalize(Vector3.Transform(new(t[0], t[1], t[2]), Quaternion.Conjugate(new(r[0], r[1], r[2], r[3]))));
        Assert.True(fromHead.X < -0.99, $"from her head to where her fire begins it goes {fromHead}");
        Assert.True(DragonKinds.Throat is { X: >= 0, Y: < -0.1f and > -0.25f, Z: 0 }, $"the middle between her jaws is at {DragonKinds.Throat}");
    }

    /// <summary>The mod shows her pictures at half their size, and those are made from the painter's big ones: whoever changes one of these has to make them again.</summary>
    [Fact]
    public void TheHalfPicturesAreMadeFromTheBigOnes()
    {
        var big = Path.Combine(AssetAndProjectTests.RepoRoot, "models", "textures", "dragon");
        var made = File.ReadAllLines(Path.Combine(AssetAndProjectTests.RepoRoot, "art", "dragon", "half.txt")).Select(l => l.Split(' ')).ToDictionary(l => l[1], l => l[0]);
        var now = Directory.GetFiles(big, "*.png").Where(f => !f.EndsWith("head_fire.png", StringComparison.Ordinal)).ToDictionary(f => Path.GetFileName(f), f => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(f))));
        Assert.Equal(now.Keys.Order(), made.Keys.Order());
        Assert.All(now, f => Assert.True(made[f.Key] == f.Value && File.Exists(Path.Combine(big, "half", f.Key)), $"{f.Key} has changed: run python3 art/dragon/half.py"));
    }

    /// <summary>What a picture of an adding layer has no channel for, the game takes as she was built and not as the layer's reference has it: that craned her neck by 25 degrees under every rider. So with somebody on her,
    /// and nothing else going on, her neck and her head are where the clip has them; and a look to the side takes them round, not up.</summary>
    [Fact]
    public void ARiderAloneDoesNotLiftHerNeck()
    {
        var file = new Skeleton(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", "dragon-clips.glb"));
        // From the root of her neck: the layer has nothing to do with the body behind it.
        Dictionary<string, Vector3> Neck(string picture)
        {
            var at = file.Places(picture, 0);
            return Enumerable.Range(1, 12).Select(i => $"neck_{i:000}").Append("head").ToDictionary(j => j, j => at[j] - at["neck_001"]);
        }
        var (ahead, ridden, left, right) = (Neck("look_ahead"), Neck("ridden"), Neck("follow_left"), Neck("follow_right"));
        foreach (var joint in ahead.Keys)
        {
            Assert.InRange(Vector3.Distance(ahead[joint], ridden[joint]), 0, 0.002f);
            Assert.InRange(left[joint].Y - ahead[joint].Y, -0.2f, 0.2f);
            Assert.InRange(right[joint].Y - ahead[joint].Y, -0.2f, 0.2f);
        }
        Assert.True((left["head"].X - ahead["head"].X) * (right["head"].X - ahead["head"].X) < -0.4f);
    }

    /// <summary>In the game's X, which is the file's the other way round.</summary>
    [Fact]
    public void HerHeadIsWhereThePromptsTakeItToBeWhileSheLiesDazed()
    {
        var head = new Skeleton(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", "dragon-ground-clips.glb")).Places("dazed", 0)["head"];
        Assert.InRange(Vector3.Distance(head with { X = -head.X }, PromptPlacesTests.DazedHead), 0, 0.02f);
    }

    /// <summary>A glTF file of clips, and where each joint is in one of them.</summary>
    internal sealed class Skeleton
    {
        private readonly byte[] _bytes;
        private readonly int _data;
        private readonly JsonElement _doc;
        private readonly JsonElement[] _nodes;
        private readonly Dictionary<int, int> _parents = [];

        internal Skeleton(string file)
        {
            _bytes = File.ReadAllBytes(file);
            var json = (int)BinaryPrimitives.ReadUInt32LittleEndian(_bytes.AsSpan(12));
            (_doc, _data) = (JsonDocument.Parse(_bytes.AsMemory(20, json)).RootElement, 28 + json);
            _nodes = [.. _doc.GetProperty("nodes").EnumerateArray()];
            for (var i = 0; i < _nodes.Length; i++)
                if (_nodes[i].TryGetProperty("children", out var children))
                    foreach (var child in children.EnumerateArray()) _parents[child.GetInt32()] = i;
        }

        private readonly Dictionary<int, float[]> _numbers = [];
        private float[] Numbers(int accessor)
        {
            if (_numbers.TryGetValue(accessor, out var known)) return known;
            var a = _doc.GetProperty("accessors")[accessor];
            var view = _doc.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            var wide = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC3" => 3, _ => 4 };
            var from = _data + (view.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0) + (a.TryGetProperty("byteOffset", out var p) ? p.GetInt32() : 0);
            var small = a.GetProperty("componentType").GetInt32() == 5122;
            return _numbers[accessor] = [.. Enumerable.Range(0, a.GetProperty("count").GetInt32() * wide).Select(i => small ? BinaryPrimitives.ReadInt16LittleEndian(_bytes.AsSpan(from + i * 2)) / 32767f : BinaryPrimitives.ReadSingleLittleEndian(_bytes.AsSpan(from + i * 4)))];
        }

        internal Dictionary<string, Vector3> Places(string clip, double second)
        {
            var one = _doc.GetProperty("animations").EnumerateArray().First(a => a.GetProperty("name").GetString() == clip);
            Dictionary<(int, string), float[]> moved = [];
            foreach (var channel in one.GetProperty("channels").EnumerateArray())
            {
                var (target, sampler) = (channel.GetProperty("target"), one.GetProperty("samplers")[channel.GetProperty("sampler").GetInt32()]);
                var (times, rows) = (Numbers(sampler.GetProperty("input").GetInt32()), Numbers(sampler.GetProperty("output").GetInt32()));
                var wide = rows.Length / times.Length;
                var i = Math.Max(0, Array.FindLastIndex(times, t => t <= second));
                moved[(target.GetProperty("node").GetInt32(), target.GetProperty("path").GetString()!)] = rows[(i * wide)..((i + 1) * wide)];
            }
            float[] Of(int node, string path, float[] nothing) => moved.TryGetValue((node, path), out var row) ? row : _nodes[node].TryGetProperty(path, out var rest) ? [.. rest.EnumerateArray().Select(x => x.GetSingle())] : nothing;
            Dictionary<int, Matrix4x4> done = [];
            Matrix4x4 In(int node)
            {
                if (done.TryGetValue(node, out var known)) return known;
                var (at, turn, size) = (Of(node, "translation", [0, 0, 0]), Of(node, "rotation", [0, 0, 0, 1]), Of(node, "scale", [1, 1, 1]));
                var own = Matrix4x4.CreateScale(size[0], size[1], size[2]) * Matrix4x4.CreateFromQuaternion(new(turn[0], turn[1], turn[2], turn[3])) * Matrix4x4.CreateTranslation(at[0], at[1], at[2]);
                return done[node] = _parents.TryGetValue(node, out var parent) ? own * In(parent) : own;
            }
            return Enumerable.Range(0, _nodes.Length).Where(i => _nodes[i].TryGetProperty("name", out _)).ToDictionary(i => _nodes[i].GetProperty("name").GetString()!, i => In(i).Translation);
        }
    }

    /// <summary>In a loop that goes round and round every push is heard, and none twice.</summary>
    [Theory]
    [InlineData(1 / 20.0)]
    [InlineData(1 / 60.0)]
    public void EachWingBeatIsHeardOnce(double step)
    {
        var looks = new DragonLooks();
        while (looks.Clip != DragonClips.Launch) looks.Step(step, DragonClips.Launch);
        var beats = 0;
        for (var t = 0.0; t < 3 * DragonClips.Launch.Seconds - step / 2; t += step)
        {
            looks.Step(step, DragonClips.Launch);
            if (looks.Pushes) beats++;
        }
        Assert.Equal(3 * DragonClips.Launch.Pushes.Count, beats);
    }

    [Fact]
    public void BothColoursHaveTheirBodyTheirModelAndTheirPictures()
    {
        var root = AssetAndProjectTests.RepoRoot;
        var creatures = Section("dragon.json", "creatures");
        Assert.Equal(DragonBook.Names.Select(DragonKinds.CreatureOf), creatures.EnumerateObject().Select(c => c.Name));
        var models = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "model").ToDictionary(s => s.GetProperty("name").GetString()!);
        var materials = Section("dragon.materials.json", "materials");
        foreach (var (creature, model) in creatures.EnumerateObject().Select(c => c.Value).Zip((string[])["models/dragon", "models/dragon_b"]))
        {
            Assert.Equal("models/dragon.glb", Section("dragon.bodies.json", "bodies").GetProperty(creature.GetProperty("body").GetString()!).GetProperty("model").GetString());
            Assert.True(Section("dragon.animations.json", "animations").TryGetProperty(creature.GetProperty("animation").GetString()!, out _));
            // One body for both: the brown one is told its model by the id the cook gives it.
            var tune = creature.GetProperty("ai").GetProperty("tune");
            var tuned = tune.TryGetProperty("ModelResource.model", out var own) ? own.GetString() : null;
            // Tab locks on her parts (DragonTargetsTests): her trunk would be one more stop in the middle of her.
            Assert.Equal("false", tune.GetProperty("ServerTarget.hardLockTarget").GetString());
            Assert.Equal(model == "models/dragon" ? null : BlockIds.Derive(HorseKinds.ModId, "model", model).ToString(), tuned);
            var step = models[model];
            Assert.All(step.GetProperty("lods").EnumerateArray().Append(step.GetProperty("gltf")), f => Assert.True(File.Exists(Path.Combine(root, "assets", f.GetString()!)), f.ToString()));
            foreach (var material in step.GetProperty("materialMap").EnumerateObject())
                Assert.All(Pictures(materials.GetProperty(material.Value.GetString()!)), p => Assert.True(File.Exists(Path.Combine(root, p)), p));
        }
        static IEnumerable<string> Pictures(JsonElement e) => e.ValueKind == JsonValueKind.Object ? e.EnumerateObject().SelectMany(p => Pictures(p.Value))
            : e.ValueKind == JsonValueKind.String && e.GetString()!.EndsWith(".png", StringComparison.Ordinal) ? [e.GetString()!] : [];
    }

    [Fact]
    public void ASoundFromHighUpIsPlayedWhereItCanStillBeHeard()
    {
        WorldPosition ear = new(1000, 500, -2000), high = new(1000 + 74, 700, -2000), near = new(1000, 520, -1990);
        var heard = DragonKinds.HeardAt(ear, high, DragonKinds.Roar);
        Assert.Equal(DragonKinds.Roar.Reach * 0.6, ear.DistanceTo(heard), 1);
        // From the same side.
        Assert.Equal(74.0 / 200, (heard.X - ear.X) / (heard.Y - ear.Y), 3);
        Assert.Equal(near, DragonKinds.HeardAt(ear, near, DragonKinds.Roar));
        Assert.Equal(ear, DragonKinds.HeardAt(ear, ear, DragonKinds.Roar));
    }

    // -------------------------------------------------------------------------------------------- what is known of the land

    [Fact]
    public void ShroudThatWasFoundCountsAsLongAsItIsNearEnough()
    {
        DragonAround around = new();
        Flat here = new(4000, 100);
        Assert.False(around.NearShroud(here));
        List<double> away = [];
        for (var i = 0; i < 17; i++) away.Add(here.To(around.Next(here)));
        Assert.Equal(0, away[0], 6);
        Assert.All(away, metres => Assert.True(metres <= DragonNumbers.ShroudWithin));
        Assert.Equal(17, Enumerable.Range(0, 17).Select(_ => around.Next(here)).Distinct().Count());
        var found = here.Along(90, 115);
        around.Found(found);
        Assert.True(around.NearShroud(here));
        Assert.True(around.NearShroud(found.Along(90, 119)));
        Assert.False(around.NearShroud(here.Along(270, 10)));
    }

    [Fact]
    public void UnderWhatIsStraightAboveNoSkyIsOpen()
    {
        DragonAround around = new();
        Assert.Equal(0, around.Open);
        Assert.Equal(Vector3.UnitY, around.NextSky);
        around.Sky(true);
        Assert.Equal(0.2, around.Open, 6);
        for (var i = 0; i < 4; i++)
        {
            Assert.InRange(around.NextSky.Y, 0.7f, 0.95f);
            around.Sky(i % 2 == 0);
        }
        Assert.Equal(0.6, around.Open, 6);
        around.Sky(false);
        Assert.Equal(0, around.Open);
    }

    [Fact]
    public void OneThatLiesOnTheGroundSaysSoInItsOrders()
    {
        DragonWay way = new(200, 74);
        var at = way.Start(0, 80, 60);
        Assert.False(way.Step(1 / 30f, at, 60).Lies);
        way.Drop();
        var falls = way.Step(1 / 30f, at, 60);
        for (var i = 0; i < 15; i++) falls = way.Step(1 / 30f, at, 60);
        Assert.False(falls.Lies);
        Assert.True(falls.Velocity.Y < 0);
        way.Land();
        DragonOrder lies = default;
        for (var t = 0.0; t < DragonClips.Crash.Seconds + 0.1; t += 1 / 30.0)
        {
            lies = way.Step(1 / 30f, at with { Y = DragonNumbers.Turns.Y }, 0);
            // It slides first: its flight goes on until it stands.
            Assert.Equal(way.Part == DragonPart.Lie, lies.Lies);
        }
        Assert.True(lies.Lies);
        Assert.Equal(0, lies.Velocity.Y);
    }
}
