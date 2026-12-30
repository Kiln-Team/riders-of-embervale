// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The horse's clips, the graph, the events in the cook recipe and the rider's poses name each other and agree on times.</summary>
public sealed class AnimationFilesTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([Root, .. path]))).RootElement;
    private static JsonElement Graph => GraphOf("warhorse");
    private static JsonElement GraphOf(string animal) => animal == "warhorse"
        ? Read("blocks", "animations.json").GetProperty("animations").GetProperty("warhorse-moves")
        : Read("blocks", $"{animal}.animations.json").GetProperty("animations").GetProperty($"{animal}-moves");
    private static JsonElement Body(string animal) => Read("blocks", animal == "warhorse" ? "bodies.json" : $"{animal}.bodies.json").GetProperty("bodies").GetProperty($"{animal}-body");
    private static JsonElement Footfalls => Read("models", "footfalls.json").GetProperty("clips");
    private static JsonElement RecipeOf(string animal) => Read("assets", "cook.json").GetProperty("steps").EnumerateArray()
        .Single(s => s.TryGetProperty("op", out var op) && op.GetString() == "clips" && s.GetProperty("skeleton").GetString() == animal && !InTheSky(s.GetProperty("gltf").GetString()!) && !InTheWild(s.GetProperty("gltf").GetString()!) && !InCare(s.GetProperty("gltf").GetString()!) && !InYard(s.GetProperty("gltf").GetString()!)).GetProperty("clips");
    private static JsonElement CareRecipeOf(string animal) => Read("assets", "cook.json").GetProperty("steps").EnumerateArray()
        .Single(s => s.TryGetProperty("op", out var op) && op.GetString() == "clips" && s.GetProperty("skeleton").GetString() == animal && InCare(s.GetProperty("gltf").GetString()!)).GetProperty("clips");
    private static JsonElement YardRecipeOf(string animal) => Read("assets", "cook.json").GetProperty("steps").EnumerateArray()
        .Single(s => s.TryGetProperty("op", out var op) && op.GetString() == "clips" && s.GetProperty("skeleton").GetString() == animal && InYard(s.GetProperty("gltf").GetString()!)).GetProperty("clips");
    /// <summary>What only a wild pegasus does has a file of its own (art/pegasus/anim/unbroken.py); a horse's wild clips lie with its others.</summary>
    private static JsonElement WildRecipe => Read("assets", "cook.json").GetProperty("steps").EnumerateArray()
        .Single(s => s.TryGetProperty("op", out var op) && op.GetString() == "clips" && InTheWild(s.GetProperty("gltf").GetString()!)).GetProperty("clips");
    /// <summary>And what it alone does in the air, between two throws (art/pegasus/anim/fling.py): the horse has nothing like it, and the tame pegasus must not know it.</summary>
    private static JsonElement Alone => Read("models", "pegasus-wild.json");
    private static bool InTheWild(string clips) => clips.EndsWith("/pegasus-wild-clips.glb", StringComparison.Ordinal);
    /// <summary>The files of its flight: AirLooksTests and HindLegsTests.</summary>
    private static bool InTheSky(string clips) => clips.EndsWith("-air-clips.glb", StringComparison.Ordinal) || clips.EndsWith("-hind-clips.glb", StringComparison.Ordinal);
    /// <summary>The files of its life at home (sleeping on a bed, napping, drinking and eating at a trough): EveryCareClipIsCookedAndWired.</summary>
    private static bool InCare(string clips) => clips.EndsWith("-care-clips.glb", StringComparison.Ordinal);
    /// <summary>The files of its daytime yard behavior (greeting, grooming, playing, rolling, shaking): EveryYardClipIsInTheRecipeAndGraph.</summary>
    private static bool InYard(string clips) => clips.EndsWith("-yard-clips.glb", StringComparison.Ordinal);
    /// <summary>The states the pegasus flies with are its own: AirLooksTests.</summary>
    private static bool InTheAir(string state) => AirLooksTests.Pegasus.All.Any(look => AirLooksTests.Pegasus.Of(look).Name == state);
    private static bool AtHome(string state) => state.StartsWith("bed_", StringComparison.Ordinal)
        || state is "nap" or "nap_in" or "nap_out"
        || state.StartsWith("drink", StringComparison.Ordinal)
        || state.StartsWith("eat_trough", StringComparison.Ordinal);
    private static bool InYardState(string state) => state is "greet" or "groom_in" or "groom" or "groom_out" or "play" or "roll" or "yard_shake"
        or "play_bow" or "play_pounce" or "scratch" or "stretch" or "play_swat"
        or "bask_in" or "bask" or "bask_out" or "clean";
    private static bool InYardState(string animal, string state) => InYardState(state) && !(animal == "croc" && state == "roll");
    private static bool HorseOnlyYard(string state) => state == "roll";

    private static IEnumerable<string> ClipsOf(JsonElement c) =>
        c.ValueKind == JsonValueKind.String ? [c.GetString()!]
        : c.TryGetProperty("blend", out var blend) ? blend.GetProperty("clips").EnumerateObject().SelectMany(p => ClipsOf(p.Value))
        : [c.GetProperty("clip").GetString()!];

    /// <summary>What a gait, or an item of its blend, shows straight on and on level ground: art/anim/write_blends.py puts the turns and the hills around it.</summary>
    private static JsonElement Level(JsonElement item)
    {
        while (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("blend", out var blend) && blend.GetProperty("input").GetString() is "turn" or "slope")
            item = blend.GetProperty("clips").GetProperty("0");
        return item;
    }

    /// <summary>The same without the hills: every blend by the slope is what it shows on level ground.</summary>
    private static JsonNode? Flat(JsonNode? node)
    {
        if (node is JsonObject o)
            return o["blend"] is JsonObject blend && blend["input"]?.ToString() == "slope" ? Flat(blend["clips"]!["0"]) : new JsonObject(o.Select(p => KeyValuePair.Create(p.Key, Flat(p.Value))));
        return node is JsonArray a ? new JsonArray([.. a.Select(Flat)]) : node?.DeepClone();
    }

    [Theory]
    [InlineData("warhorse"), InlineData("pegasus")]
    public void EveryClipOfTheGraphIsCookedWithItsEvents(string animal)
    {
        var graph = GraphOf(animal);
        string[] fields = ["idle", "idleCombat", "walk", "run", "sprint", "fall", "dead", "hit", "stagger"];
        var wanted = fields.Select(f => graph.GetProperty(f)).Concat(graph.GetProperty("states").EnumerateObject().Where(s => !InTheAir(s.Name) && !AtHome(s.Name) && !InYardState(s.Name)).Select(s => s.Value))
            .SelectMany(ClipsOf).Distinct().Order(StringComparer.Ordinal).ToArray();
        var cooked = RecipeOf(animal).EnumerateObject().Select(c => c.Value.GetProperty("animation").GetString()!).Distinct().Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(cooked, wanted);
        // Whatever turns or climbs does it both ways. (buck_up is a leap, not a hill.)
        var ways = wanted.Where(c => !Bucks(c)).ToArray();
        foreach (var (way, other) in new[] { ("_left", "_right"), ("_up", "_down") })
            Assert.Equal(ways.Where(c => c.EndsWith(way, StringComparison.Ordinal)).Select(c => c.Replace(way, other, StringComparison.Ordinal)).Order(StringComparer.Ordinal),
                ways.Where(c => c.EndsWith(other, StringComparison.Ordinal)));
        var guids = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("file", out _) && e.TryGetProperty("guid", out _))
            .GroupBy(e => e.GetProperty("file").GetString()!).ToDictionary(f => f.Key, f => f.Last().GetProperty("guid").GetString()!); // a clip's own id is the last (BareGraphTests)
        var graphs = Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), $"graph_{animal}-moves*.bin");
        Assert.NotEmpty(graphs);
        foreach (var file in graphs)
        {
            var bytes = File.ReadAllBytes(file);
            foreach (var clip in wanted)
                Assert.True(new[] { "", ".once" }.Any(once => guids.TryGetValue($"cooked/clip_{animal}.{clip}{once}.bin", out var guid) && bytes.AsSpan().IndexOf(new Guid(guid).ToByteArray()) >= 0), $"{Path.GetFileName(file)} has no {clip}: cook again");
        }
        Assert.Equal(cooked, Footfalls.EnumerateObject().Select(c => c.Name).Where(c => animal == "warhorse" || !ForHills(c) && !Wild(c)).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("warhorse", "horse", "models/warhorse-care.footfalls.json", 22)]
    [InlineData("pegasus", "pegasus", "models/pegasus-care.footfalls.json", 22)]
    [InlineData("leopard", "leopard", "models/mounts/leopard/leopard-care.footfalls.json", 20)]
    [InlineData("fox", "fox", "models/mounts/fox/fox-care.footfalls.json", 16)]
    [InlineData("croc", "croc", "models/mounts/croc/croc-care.footfalls.json", 16)]
    [InlineData("turtle", "turtle", "models/mounts/turtle/turtle-care.footfalls.json", 16)]
    [InlineData("scorpion", "scorpion", "models/mounts/scorpion/scorpion-care.footfalls.json", 10)]
    public void EveryCareClipIsCookedAndWired(string animal, string mountKey, string footfallsPath, int expectedCount)
    {
        var graph = GraphOf(animal);
        Assert.True(graph.GetProperty("idle").GetProperty("blendIn").GetDouble() >= 0.3, $"{animal}: idle blendIn must cover bed_up_quick tail (>= 0.3 s)");
        Assert.True(graph.GetProperty("walk").GetProperty("blendIn").GetDouble() >= 0.3, $"{animal}: walk blendIn must cover bed_up_quick tail (>= 0.3 s)");

        var careStates = graph.GetProperty("states").EnumerateObject().Where(s => AtHome(s.Name)).ToDictionary(s => s.Name, s => s.Value, StringComparer.Ordinal);
        Assert.Equal(expectedCount, careStates.Count);

        var recipe = CareRecipeOf(animal).EnumerateObject().ToDictionary(c => c.Name, c => c.Value, StringComparer.Ordinal);
        Assert.Equal(expectedCount, recipe.Count);

        var ffDoc = Read(footfallsPath.Split('/'));
        var footfalls = ffDoc.TryGetProperty("clips", out var clipsObj) ? clipsObj : ffDoc;
        var cookedClips = Read("assets", "cooked", "clips.json").GetProperty("clips");
        var assets = Read("assets", "assets.json").GetProperty("entries").EnumerateArray()
            .Where(e => e.TryGetProperty("type", out var t) && t.GetString() == "keen::JointAnimation")
            .GroupBy(e => e.GetProperty("file").GetString()!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last().GetProperty("guid").GetString()!, StringComparer.Ordinal);

        var mount = Mounts.Find(mountKey)!;
        Assert.NotNull(mount.Home);

        foreach (var (name, state) in careStates)
        {
            var loop = state.GetProperty("loop").GetBoolean();
            Assert.Equal(name, state.GetProperty("clip").GetString());
            var key = loop ? $"{animal}.{name}" : $"{animal}.{name}.once";
            Assert.True(recipe.TryGetValue(key, out var rec), $"{animal}: missing cook recipe clip {key}");
            Assert.Equal(name, rec.GetProperty("animation").GetString());
            Assert.Equal(loop, rec.GetProperty("loop").GetBoolean());

            var ff = footfalls.GetProperty(name);
            Assert.Equal(loop, ff.GetProperty("loop").GetBoolean());
            var ffSeconds = ff.GetProperty("seconds").GetDouble();
            Assert.Equal(ffSeconds, mount.Home!.DurationOf(name), 2);
            Assert.NotNull(LiveCare.StateIdOf(mount, name));

            Assert.True(cookedClips.TryGetProperty(key, out var cooked), $"{animal}: missing cooked clips.json entry {key}");
            Assert.Equal(loop, cooked.GetProperty("loop").GetBoolean());
            Assert.Equal(ffSeconds, cooked.GetProperty("duration").GetDouble(), 2);
            Assert.True(cooked.GetProperty("frames").GetInt32() > 0 && cooked.GetProperty("bytes").GetInt32() > 1000, key);

            var relFile = $"cooked/clip_{key}.bin";
            Assert.True(assets.TryGetValue(relFile, out var guid), $"{animal}: missing assets.json entry {relFile}");
            Assert.Equal(cooked.GetProperty("guid").GetString(), guid, ignoreCase: true);
            Assert.True(File.Exists(Path.Combine(Root, "assets", relFile)), $"missing file assets/{relFile}");
        }

        // Every clip listed in parts.home.wired must either be an alias of an existing state or a cooked care clip above.
        var allStates = graph.GetProperty("states");
        foreach (var wiredName in mount.Home!.Clips.Keys.Where(name => mount.Home.WiredClipId(name) is not null))
            Assert.True(careStates.ContainsKey(wiredName) || mount.Home.Aliases.ContainsKey(wiredName), $"{animal}: wired clip '{wiredName}' has no cooked care clip or alias");

        // Aliased lying names (e.g. scorpion bed_rest/bed_sleep -> lie, bed_up* -> get_up) reuse existing states without cooking twice.
        foreach (var (name, target) in mount.Home!.Aliases)
        {
            Assert.True(allStates.TryGetProperty(target, out _), $"{animal}: alias {name} -> missing graph state {target}");
            var existing = allStates.GetProperty(target);
            var key = $"{animal}.{existing.GetProperty("clip").GetString()}" + (existing.GetProperty("loop").GetBoolean() ? "" : ".once");
            Assert.Equal(mount.Home.DurationOf(name), cookedClips.GetProperty(key).GetProperty("duration").GetDouble(), 2);
            Assert.False(careStates.ContainsKey(name), $"{animal}: alias {name} should reuse existing state {target}");
            Assert.False(recipe.ContainsKey($"{animal}.{name}") || recipe.ContainsKey($"{animal}.{name}.once"), $"{animal}: alias {name} must not be double-cooked");
            Assert.Equal(PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", target)), LiveCare.StateIdOf(mount, name));
        }
    }

    [Theory]
    [InlineData("warhorse", "models/warhorse-yard.footfalls.json", 7)]
    [InlineData("pegasus", "models/pegasus-yard.footfalls.json", 6)]
    [InlineData("fox", "models/mounts/fox/fox-yard.footfalls.json", 5)]
    [InlineData("leopard", "models/mounts/leopard/leopard-yard.footfalls.json", 4)]
    [InlineData("croc", "models/mounts/croc/croc-yard.footfalls.json", 4)]
    [InlineData("turtle", "models/mounts/turtle/turtle-yard.footfalls.json", 4)]
    [InlineData("scorpion", "models/mounts/scorpion/scorpion-yard.footfalls.json", 2)]
    public void EveryYardClipIsInTheRecipeAndGraph(string animal, string footfallsPath, int expectedCount)
    {
        var graph = GraphOf(animal);
        var yardStates = graph.GetProperty("states").EnumerateObject().Where(s => InYardState(animal, s.Name)).ToDictionary(s => s.Name, s => s.Value, StringComparer.Ordinal);
        Assert.Equal(expectedCount, yardStates.Count);

        var recipe = YardRecipeOf(animal).EnumerateObject().ToDictionary(c => c.Name, c => c.Value, StringComparer.Ordinal);
        Assert.Equal(expectedCount, recipe.Count);

        var ffDoc = Read(footfallsPath.Split('/'));
        var footfalls = ffDoc.TryGetProperty("clips", out var clipsObj) ? clipsObj : ffDoc;
        Assert.Equal(expectedCount, footfalls.EnumerateObject().Count());

        var off = graph.TryGetProperty("feet", out var feet)
            ? feet.GetProperty("off").EnumerateArray().Select(e => e.GetString()!).ToHashSet(StringComparer.Ordinal)
            : null;

        foreach (var (name, state) in yardStates)
        {
            var loop = state.GetProperty("loop").GetBoolean();
            Assert.Equal(name, state.GetProperty("clip").GetString());
            var key = loop ? $"{animal}.{name}" : $"{animal}.{name}.once";
            Assert.True(recipe.TryGetValue(key, out var rec), $"{animal}: missing yard cook recipe clip {key}");
            Assert.Equal(loop, rec.GetProperty("loop").GetBoolean());

            var animName = rec.GetProperty("animation").GetString()!;
            Assert.True(footfalls.TryGetProperty(animName, out var ff), $"{animal}: missing footfalls entry for {animName}");
            Assert.Equal(loop, ff.GetProperty("loop").GetBoolean());
            Assert.True(ff.GetProperty("seconds").GetDouble() > 0.5, $"{animal}: {animName} duration");
            if (off is not null)
                Assert.Contains(name, off);
        }
    }

    /// <summary>A wild horse under its first rider.</summary>
    private static bool Bucks(string clip) => HorseClips.Timed.Any(c => c.Name == clip);
    /// <summary>The rest of a wild horse's day, clips and states: nobody sits on it.</summary>
    private static readonly string[] Day = ["graze_wide", "graze_lift", "walk_low", "rest", "uneasy", "uneasy_left", "uneasy_right", "startle", "startle_left", "startle_right", "startle_low", "shake", "eat_hand"];
    /// <summary>What the tame pegasus has not: a wild one goes by a graph of its own (AWildPegasusHasTheWildHorsesDayAndNoLayerForItsHindLegs).</summary>
    private static bool Wild(string clip) => Bucks(clip) || Day.Contains(clip);
    private static bool ForHills(string clip) => !Wild(clip) && (clip.EndsWith("_up", StringComparison.Ordinal) || clip.EndsWith("_down", StringComparison.Ordinal));

    /// <summary>Horse and rider begin each part of the bucking together, and so they go over into it together too.</summary>
    [Fact]
    public void TheBuckingStatesAreOnTheClockAndFadeAsTheirRiderDoes()
    {
        var states = Graph.GetProperty("states");
        Assert.Equal(HorseClips.Timed.Select(c => c.Name).Order(StringComparer.Ordinal), states.EnumerateObject().Where(s => s.Value.TryGetProperty("timed", out var timed) && timed.GetBoolean()).Select(s => s.Name).Order(StringComparer.Ordinal));
        foreach (var (name, _, seconds) in HorseClips.Timed)
        {
            var (state, pose) = (states.GetProperty(name), WildPoses.Pose(WildPoses.Of(name)));
            Assert.Equal((name, pose.Loop, pose.BlendIn), (state.GetProperty("clip").GetString(), state.GetProperty("loop").GetBoolean(), state.GetProperty("blendIn").GetSingle()));
            Assert.Equal(seconds, Footfalls.GetProperty(name).GetProperty("seconds").GetDouble(), 0.001);
        }
        // No other state goes by itself to one of them, or from one: they wait for their start.
        Assert.DoesNotContain(states.EnumerateObject(), s => s.Value.TryGetProperty("then", out var then) && Bucks(then.GetString()!));
    }

    /// <summary>A creature holds 16 numbers for its graph and the game fills 12. Of the 4 left two go to the timed states, one for the state that comes and one for the one that fades.
    /// Kiln's cook counts them before art/anim/turn_graph.py puts in the hills, so nobody else would notice one too many.</summary>
    [Theory]
    [InlineData("warhorse", 4), InlineData("pegasus", 4), InlineData("pegasus-bare", 4)]
    public void TheGraphsNumbersFitOnACreature(string animal, int places)
    {
        var graph = animal == "pegasus-bare" ? Read("blocks", "pegasus-bare.animations.json").GetProperty("animations").GetProperty(animal) : GraphOf(animal);
        var own = new[] { "walk", "run", "sprint" }.Select(n => graph.GetProperty(n)).Concat(graph.GetProperty("states").EnumerateObject().Select(s => s.Value))
            .Where(s => s.ValueKind == JsonValueKind.Object && s.TryGetProperty("blend", out _)).Select(s => s.GetProperty("blend").GetProperty("input").GetString()!)
            .Where(input => input != "moveDirection" && !input.StartsWith("0x", StringComparison.Ordinal)).ToHashSet();
        own.UnionWith(animal switch { "warhorse" => ["slope"], "pegasus" => ["climb", "legs_turn", "legs_climb"], _ => (string[])["climb"] });
        var timed = graph.GetProperty("states").EnumerateObject().Count(s => s.Value.TryGetProperty("timed", out var on) && on.GetBoolean());
        Assert.Equal(places, own.Count + Math.Min(timed, 2));
        Assert.InRange(places, 0, 4);
    }

    /// <summary>Every gait goes by the turn, on the horse by the slope inside that, and by the speed inside that; our two numbers come smooth from the code, so no blend smooths them again.</summary>
    [Theory]
    [InlineData("warhorse"), InlineData("pegasus")]
    public void EveryGaitTurnsAndTheHorsesGoOverHills(string animal)
    {
        var graph = GraphOf(animal);
        var ahead = graph.GetProperty("walk").GetProperty("blend").GetProperty("clips");
        var gaits = new[] { "run", "sprint" }.Select(n => (Name: n, Gait: graph.GetProperty(n)))
            .Concat(new[] { "trot", "canter_off", "gallop_off", "land_run", "land_run_off" }.Select(n => (n, graph.GetProperty("states").GetProperty(n)))).Append(("walk", ahead.GetProperty("-22"))).Append(("walk", ahead.GetProperty("22")));
        foreach (var (name, gait) in gaits)
        {
            var turn = Ours(gait, "turn");
            var straight = turn.GetProperty("0");
            if (animal == "warhorse" && !name.StartsWith("land_run", StringComparison.Ordinal))
            {
                var slope = Ours(straight, "slope");
                straight = slope.GetProperty("0");
                Both(slope.GetProperty("-1"), slope.GetProperty("1"), "_down", "_up");
            }
            Both(turn.GetProperty("-1"), turn.GetProperty("1"), "_left", "_right");
            Assert.DoesNotContain(ClipsOf(straight), c => c.EndsWith("_left", StringComparison.Ordinal) || c.EndsWith("_right", StringComparison.Ordinal) || ForHills(c));
            if (straight.ValueKind == JsonValueKind.Object) Assert.Equal(("0x251ea4f4", -1), (straight.GetProperty("blend").GetProperty("input").GetString(), straight.GetProperty("blend").GetProperty("smoothing").GetInt32()));

            void Both(JsonElement one, JsonElement other, string way, string back)
            {
                Assert.Equal(ClipsOf(one).Select(c => c.Replace(way, back, StringComparison.Ordinal)), ClipsOf(other));
                Assert.All(ClipsOf(one), c => Assert.EndsWith(way, c));
                Assert.All(ClipsOf(one), c => Assert.Contains(c[..^way.Length], ClipsOf(straight)));
            }
        }

        static JsonElement Ours(JsonElement item, string number)
        {
            var blend = item.GetProperty("blend");
            Assert.Equal((number, false, -1), (blend.GetProperty("input").GetString(), blend.GetProperty("circular").GetBoolean(), blend.GetProperty("smoothing").GetInt32()));
            Assert.Equal(["-1", "0", "1"], blend.GetProperty("clips").EnumerateObject().Select(c => c.Name));
            return blend.GetProperty("clips");
        }
    }

    /// <summary>Everything the code does with the horse goes by the names of states, clips, slots and numbers (HorseClips, HorseLegs, HorseTurns, HorseShow, the events on
    /// the clips). The pegasus has all of them under the same names and on the same joints; only what its clips do with the wings is its own. What it has not is what the
    /// horse's hooves do with the ground under them (LegsTests): the soles, the gaits for hills and the number they go by. What it has besides are its looks in the air.</summary>
    [Fact]
    public void ThePegasusMovesByTheHorsesOwnGraph()
    {
        Assert.Equal(Without(JsonSerializer.SerializeToElement(Flat(JsonNode.Parse(GraphOf("warhorse").GetRawText())))), Without(GraphOf("pegasus")));         // but for the wild
        var its = Body("pegasus").GetProperty("slots");
        var slots = Body("warhorse").GetProperty("slots").EnumerateObject().ToLookup(s => s.Value.GetString()!.Contains("_sole_", StringComparison.Ordinal));
        Assert.Equal(["Generic02", "Generic03", "Generic04", "Generic05"], slots[true].Select(s => s.Name));
        Assert.All(slots[true], s => Assert.StartsWith("wing_", its.GetProperty(s.Name).GetString()));
        Assert.All(slots[false], s => Assert.Equal(s.Value.GetString(), its.GetProperty(s.Name).GetString()));
        Assert.Equal(["f_sole_L", "f_sole_R", "r_sole_L", "r_sole_R"], ((string[])["Generic06", "Generic07", "Generic08", "Generic09"]).Select(s => its.GetProperty(s).GetString()));

        var horse = RecipeOf("warhorse").EnumerateObject().ToLookup(c => ForHills(c.Name));
        Assert.Equal(22, horse[true].Count());
        Assert.Equal(horse[false].Where(c => !Wild(c.Value.GetProperty("animation").GetString()!)).ToDictionary(c => c.Name.Replace("warhorse.", "pegasus.", StringComparison.Ordinal), c => c.Value.GetRawText()),
            RecipeOf("pegasus").EnumerateObject().ToDictionary(c => c.Name, c => c.Value.GetRawText()));

        JsonElement Cooked(string animal) => Read("assets", "graphs", $"{animal}-moves.{animal}-body.graph.json");
        static string[] OnTheGround(JsonElement graph) => [.. graph.GetProperty("states").EnumerateObject().Where(s => !InTheAir(s.Name) && !Wild(s.Name) && !HorseOnlyYard(s.Name)).Select(s => s.Name + s.Value.GetRawText())];
        Assert.Equal(OnTheGround(Cooked("warhorse")), OnTheGround(Cooked("pegasus")));
        Assert.Equal(Cooked("warhorse").GetProperty("states").EnumerateObject().Count(s => !Wild(s.Name) && !HorseOnlyYard(s.Name)), OnTheGround(Cooked("warhorse")).Length);
        string[] Numbers(string animal) => [.. Cooked(animal).GetProperty("floatInputs").EnumerateArray().Select(n => n.GetString()!)];
        var both = Numbers("warhorse").Intersect(Numbers("pegasus")).ToArray();
        Assert.Contains($"0x{HorseTurns.Turn:x8}", both);
        Assert.Equal([$"0x{HorseSprings.Slope:x8}"], Numbers("warhorse").Except(both));
        Assert.Equal(3, Numbers("pegasus").Except(both).Count());                       // for its flight: HindLegsTests

        static string Without(JsonElement graph) => string.Join("\n", graph.EnumerateObject().Where(p => p.Name is not ("skeleton" or "clips" or "comment" or "flightRoles" or "layers" or "feet"))
            .Select(p => $"{p.Name}: {(p.Name == "states" ? string.Join(", ", p.Value.EnumerateObject().Where(s => !InTheAir(s.Name) && !Wild(s.Name) && !HorseOnlyYard(s.Name)).Select(s => s.Name + JsonSerializer.Serialize(s.Value))) : JsonSerializer.Serialize(p.Value))}"));
    }

    /// <summary>A wild one moves as the tame one does and has the wild horse's day and its bucking besides, and what it alone does in the air. Those of the horse are on the clock, and that takes the two numbers by which a tame one's hind legs hang.</summary>
    [Fact]
    public void AWildPegasusHasTheWildHorsesDayAndNoLayerForItsHindLegs()
    {
        JsonNode Of(string file, string graph) => JsonNode.Parse(Read("blocks", file).GetProperty("animations").GetProperty(graph).GetRawText())!;
        JsonNode wild = Of("pegasus-bare.animations.json", "pegasus-bare"), tame = Of("pegasus.animations.json", "pegasus-moves"), horse = Of("animations.json", "warhorse-moves");
        var states = (JsonObject)wild["states"]!;
        Assert.Equal(((JsonObject)horse["states"]!).Select(s => s.Key).Where(Wild).Order(StringComparer.Ordinal), states.Select(s => s.Key).Where(Wild).Order(StringComparer.Ordinal));
        // Their clips are as long as the horse's, for the code that times a throw or a bite is the same.
        var horses = RecipeOf("warhorse");
        var clips = states.Where(s => Wild(s.Key)).SelectMany(s => ClipsOf(JsonSerializer.SerializeToElement(s.Value))).Distinct().Except(RecipeOf("pegasus").EnumerateObject().Select(c => c.Value.GetProperty("animation").GetString()!));
        string[] alone = [.. Alone.GetProperty("states").EnumerateObject().Select(s => s.Name)];
        Assert.Equal(["flings"], alone);
        Assert.Equal(clips.Concat(alone).Order(StringComparer.Ordinal), WildRecipe.EnumerateObject().Select(c => c.Value.GetProperty("animation").GetString()!).Order(StringComparer.Ordinal));
        Assert.All(WildRecipe.EnumerateObject().Where(c => !alone.Contains(c.Value.GetProperty("animation").GetString())), c => Assert.Equal(horses.GetProperty(c.Name.Replace("pegasus.", "warhorse.", StringComparison.Ordinal)).GetProperty("loop").GetRawText(), c.Value.GetProperty("loop").GetRawText()));
        foreach (var name in states.Select(s => s.Key).Where(Wild).ToArray())
        {
            Assert.Equal(horse["states"]![name]!.ToJsonString(), states[name]!.ToJsonString());
            states.Remove(name);
        }
        foreach (var state in Alone.GetProperty("states").EnumerateObject())
        {
            var shown = states[state.Name]!;
            Assert.Equal((state.Name, false, state.Value.GetProperty("blendIn").GetDouble()), (shown["clip"]!.GetValue<string>(), shown["loop"]!.GetValue<bool>(), shown["blendIn"]!.GetValue<double>()));
            Assert.InRange(state.Value.GetProperty("goOverAt").GetDouble(), .5, 1.1);        // the shortest rest between two throws is 1.15 s
            Assert.InRange(state.Value.GetProperty("hardest").GetDouble(), 0, state.Value.GetProperty("goOverAt").GetDouble());
            states.Remove(state.Name);
        }
        Assert.Null(wild["layers"]);
        Assert.True(((JsonObject)tame).Remove("layers"));
        var tameOff = tame["feet"]!["off"]!.AsArray().Select(x => (string)x!).ToArray();
        var wildOff = wild["feet"]!["off"]!.AsArray().Select(x => (string)x!).ToArray();
        Assert.Equal(tameOff.Concat(["rest", "buck_hop", "flings"]), wildOff);
        ((JsonObject)wild["feet"]!)["off"] = tame["feet"]!["off"]!.DeepClone();
        Assert.Equal(tame.ToJsonString(), wild.ToJsonString());
    }

    [Theory]
    [InlineData("warhorse"), InlineData("pegasus")]
    public void EventsLieInsideTheirClipAndUseSlotsOfTheBody(string animal)
    {
        var slots = Body(animal).GetProperty("slots").EnumerateObject().Select(s => s.Name).ToHashSet();
        foreach (var clip in RecipeOf(animal).EnumerateObject().Concat(animal == "pegasus" ? WildRecipe.EnumerateObject() : []))
        {
            if (!clip.Value.TryGetProperty("events", out var events)) continue;
            var name = clip.Value.GetProperty("animation").GetString()!;
            var seconds = (Alone.GetProperty("footfalls").TryGetProperty(name, out var own) ? own : Footfalls.GetProperty(name)).GetProperty("seconds").GetDouble();
            foreach (var e in events.EnumerateArray())
            {
                Assert.InRange(e.GetProperty("at").GetDouble(), 0.001, seconds - 0.001);
                Assert.Contains(e.GetProperty("slot").GetString()!, slots);
                Assert.True(e.TryGetProperty("sound", out _) ^ e.TryGetProperty("vfx", out _), clip.Name);
            }
        }
    }

    /// <summary>The speeds Kiln's ride really moves the horse at: 2.4 m/s backwards and sideways too, 118 degrees a second on the spot, and the ends of every gait's band.</summary>
    [Theory]
    [InlineData("walk", 2.4), InlineData("trot", 4.6), InlineData("canter", 7.5), InlineData("gallop", 12.0)]
    [InlineData("trot_slow", 2.8), InlineData("trot_fast", 6.0), InlineData("canter_slow", 5.4), InlineData("canter_fast", 9.0), InlineData("gallop_slow", 7.8)]
    [InlineData("walk_back", -2.4), InlineData("strafe_left", 0, -2.4), InlineData("strafe_right", 0, 2.4)]
    [InlineData("strafe_fore_left", 1.697, -1.697), InlineData("strafe_fore_right", 1.697, 1.697), InlineData("strafe_back_left", -1.697, -1.697), InlineData("strafe_back_right", -1.697, 1.697)]
    [InlineData("turn_left", 0, 0, 118), InlineData("turn_right", 0, 0, -118)]
    public void HoovesStayWhereTheyLand(string gait, double forward, double right = 0, double turnLeft = 0)
    {
        var clip = Read("models", "warhorse.measurements.json").GetProperty(gait);
        foreach (var speed in new[] { clip.GetProperty("groundSpeed"), Footfalls.GetProperty(gait).GetProperty("groundSpeed") })
        {
            Assert.Equal(forward, Number(speed, "forward"), 3);
            Assert.Equal(right, Number(speed, "right"), 3);
            Assert.Equal(turnLeft, Number(speed, "turnLeftDegrees"), 3);
        }
        foreach (var hoof in clip.GetProperty("footSlideCm").EnumerateObject())
            Assert.True(hoof.Value.GetDouble() < 1.0, $"{gait}: {hoof.Name} slides {hoof.Value} cm in a stance");
        Assert.True(clip.GetProperty("loopSeamMm").GetDouble() < 0.1);
    }

    private static double Number(JsonElement o, string key) => o.TryGetProperty(key, out var v) ? v.GetDouble() : 0;

    /// <summary>A blend steps cleanly only if its clips are equally long and each sits at the speed or direction its hooves stand still at.</summary>
    [Fact]
    public void EveryClipOfABlendSitsWhereItsHoovesStandStill()
    {
        var graph = Graph;
        var states = new[] { "walk", "run", "sprint" }.Select(n => (Name: n, State: graph.GetProperty(n))).Append(("trot", graph.GetProperty("states").GetProperty("trot")));
        foreach (var (name, state) in states)
        {
            var blend = Level(state).GetProperty("blend");
            var clips = blend.GetProperty("clips").EnumerateObject().Select(c => (At: double.Parse(c.Name, System.Globalization.CultureInfo.InvariantCulture), Clip: Level(c.Value).GetString()!)).ToArray();
            Assert.Single(clips.Select(c => Footfalls.GetProperty(c.Clip).GetProperty("seconds").GetDouble()).Distinct());
            var byDirection = blend.GetProperty("input").GetString() == "moveDirection";
            Assert.Equal(byDirection, blend.GetProperty("circular").GetBoolean());
            foreach (var (at, clip) in clips)
            {
                var speed = Footfalls.GetProperty(clip).GetProperty("groundSpeed");
                double forward = Number(speed, "forward"), left = -Number(speed, "right");
                if (!byDirection)
                    Assert.Equal(forward, at, 3);
                else if (clip == "walk")
                    Assert.InRange(Math.Abs(at), 0, 22);                    // a small lead to the side stays a plain walk
                else
                    Assert.Equal(Math.Abs(at) == 180 ? 180 : at, Math.Abs(at) == 180 ? Math.Abs(Math.Atan2(left, forward) * 180 / Math.PI) : Math.Atan2(left, forward) * 180 / Math.PI, 1);
            }
            if (byDirection) continue;
            var bands = graph.GetProperty("gaits").EnumerateArray().ToArray();
            var band = Array.FindIndex(bands, b => string.Equals(b.GetProperty("state").GetString(), name, StringComparison.OrdinalIgnoreCase));
            Assert.InRange(clips[0].At, 0, bands[band].GetProperty("leaveBelow").GetDouble() + 1e-9);
            if (band + 1 < bands.Length)
                Assert.InRange(clips[^1].At, bands[band + 1].GetProperty("enterAt").GetDouble() - 0.25, 20);
        }
    }

    /// <summary>A gait on a hill mixes with the same gait on level ground, and its rider sits by the level one: so it has the same beat, the same speed and the same saddle.</summary>
    [Fact]
    public void AGaitOnAHillKeepsTheBeatTheSpeedAndTheSaddleOfTheLevelOne()
    {
        var hills = Footfalls.EnumerateObject().Where(c => ForHills(c.Name)).ToArray();
        Assert.Equal(22, hills.Length);
        var measured = Read("models", "warhorse.measurements.json");
        foreach (var hill in hills)
        {
            var name = hill.Name[..hill.Name.LastIndexOf('_')];
            var level = Footfalls.GetProperty(name);
            foreach (var key in new[] { "seconds", "loop", "stride", "groundSpeed" }) Assert.True(JsonElement.DeepEquals(level.GetProperty(key), hill.Value.GetProperty(key)), $"{hill.Name}: {key}");
            foreach (var hoof in new[] { "lf", "rf", "lh", "rh" })
                Assert.Equal(level.GetProperty(hoof).EnumerateArray().Select(s => s.GetProperty("at").GetDouble()), hill.Value.GetProperty(hoof).EnumerateArray().Select(s => s.GetProperty("at").GetDouble()));
            foreach (var key in new[] { "seatMean", "seatTravelMm" }) Assert.True(JsonElement.DeepEquals(measured.GetProperty(name).GetProperty(key), measured.GetProperty(hill.Name).GetProperty(key)), $"{hill.Name}: {key}");
        }
    }

    /// <summary>The tail's lower half against its upper half over a stride: a stiff arc that only goes up and down with the croup has no wave.</summary>
    [Theory]
    [InlineData("canter", 35), InlineData("canter_slow", 35), InlineData("canter_fast", 35), InlineData("gallop", 45), InlineData("gallop_slow", 45)]
    public void AWaveRunsDownTheTail(string gait, double degrees) =>
        Assert.True(Read("models", "warhorse.measurements.json").GetProperty(gait).GetProperty("tailWaveDegrees").GetDouble() > degrees, $"{gait}: the tail is carried like a stick");

    /// <summary>Neither folded at a joint nor whipping about: that is what it does when the ground, the legs and its own stiffness pull against each other.</summary>
    [Fact]
    public void TheTailNeitherFoldsNorCracks()
    {
        foreach (var clip in Read("models", "warhorse.measurements.json").EnumerateObject().Where(c => c.Value.ValueKind == JsonValueKind.Object && c.Value.TryGetProperty("tailSharpestBendDegrees", out _)))
        {
            Assert.True(clip.Value.GetProperty("tailSharpestBendDegrees").GetDouble() < (clip.Name is "death" or "rise" ? 85 : 62), $"{clip.Name}: the tail folds");   // on a horse that lies down it goes along the ground
            Assert.True(clip.Value.GetProperty("tailTipFastest").GetDouble() < 12, $"{clip.Name}: the tail cracks like a whip");
        }
    }

    [Fact]
    public void EveryRiderPoseIsPackedUnderItsOwnGuid()
    {
        var packed = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_", StringComparison.Ordinal))
            .Where(e => !Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_saddle_aim", StringComparison.Ordinal))         // SaddleAimTests
            .Where(e => !Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_saddle_air_", StringComparison.Ordinal))        // AirLooksTests
            .Where(e => !Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_saddle_hit", StringComparison.Ordinal))         // SaddleFightTests
            .Where(e => !Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_harpoon_", StringComparison.Ordinal))           // ThePlayerAtTheThrowerHasEveryHeight
            .ToDictionary(e => Path.GetFileNameWithoutExtension(e.GetProperty("file").GetString()!)["clip_".Length..], e => e.GetProperty("guid").GetString()!);
        string[] names = ["saddle", "saddle_walk", "saddle_trot", "saddle_canter", "saddle_gallop", "saddle_canter_off", "saddle_gallop_off", "saddle_land_run_off",
            .. new[] { "walk", "trot", "canter", "gallop" }.SelectMany(gait => new[] { $"saddle_{gait}_left", $"saddle_{gait}_right" }), "saddle_rear", "saddle_kick", "saddle_jump", "saddle_leap", "saddle_land", "saddle_land_run", "saddle_stop", "saddle_stop_short",
            .. "lr".SelectMany(side => Mounts.Default.Times.WalkUps.Select(w => $"saddle_up_{side}{w.Name}")), "saddle_down_l", "saddle_down_r", "saddle_down_b", "saddle_swim", "saddle_swim_left", "saddle_swim_right", "saddle_tread",
            .. WildPoses.All.SelectMany(WildPoses.ClipsOf).Where(n => !n.Contains('/'))];
        Assert.Equal(names.Select(n => "rider_" + n).Order(StringComparer.Ordinal), packed.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(names.Length, packed.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(packed.Keys, n => Assert.True(new FileInfo(Path.Combine(Root, "assets", "cooked", $"clip_{n}.bin")).Length > 1000));
    }

    /// <summary>A player's PC cooks the rider's poses for the skeleton of its own game: under the GUIDs the code names, from art/poses as they are. Those that lie over another clip ship as they are, once.</summary>
    [Fact]
    public void TheRecipeMakesEveryPoseOfTheWholeRider()
    {
        var recipe = Read("assets", "cook.json");
        JsonElement[] steps = [.. Of("rider-clips.glb"), .. Of(BareInTheAir), .. Of(AtTheThrower)];
        IEnumerable<JsonElement> Of(string file) => [Assert.Single(Riders(recipe), s => s.GetProperty("gltf").GetString() == "../models/" + file)];
        Assert.Equal("keen::ModelHierarchyResource", recipe.GetProperty("inputs").GetProperty("player_skeleton").GetProperty("type").GetString());
        var made = steps.SelectMany(s => s.GetProperty("clips").EnumerateObject()).ToDictionary(c => $"cooked/clip_{c.Name}.bin", c => c.Value.GetProperty("guid").GetString()!);
        var laid = Directory.GetFiles(Path.Combine(Root, "assets", "poses"), "*.bin").Select(f => "poses/" + Path.GetFileName(f)).ToArray();
        var packed = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_", StringComparison.Ordinal))
            .ToDictionary(e => e.GetProperty("file").GetString()!, e => e.GetProperty("guid").GetString()!);
        Assert.Equal(made.Keys.Concat(laid).Order(StringComparer.Ordinal), packed.Keys.Order(StringComparer.Ordinal));
        Assert.All(made, m => Assert.Equal(m.Value, packed[m.Key]));
        Assert.Equal(made.Keys.Select(Path.GetFileName).Order(StringComparer.Ordinal), Directory.GetFiles(Path.Combine(Root, "art", "poses"), "*.bin", SearchOption.AllDirectories).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(packed.Count, packed.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    private const string BareInTheAir = "rider-clips-bare-air.glb", AtTheThrower = "rider-clips-harpoon.glb";

    /// <summary>
    /// A wild pegasus has no saddle in the air either: every seat of its flight has a twin on its bare back (art/pegasus/anim/seat_bare.py), and what it throws them about with has two more, or four, in which they lean against
    /// it. The graph mixes those with the seat they belong to, so they are as long as that one.
    /// </summary>
    [Fact]
    public void EverySeatInTheAirHasATwinWithoutASaddle()
    {
        var clips = Assert.Single(Riders(Read("assets", "cook.json")), s => s.GetProperty("gltf").GetString() == "../models/" + BareInTheAir).GetProperty("clips").EnumerateObject().ToDictionary(c => c.Name["rider_".Length..], c => c.Value);
        Assert.All(clips, c => Assert.Equal(SaddleAim.ClipOf(c.Key), c.Value.GetProperty("guid").GetString(), ignoreCase: true));
        Assert.All(clips, c => Assert.True(c.Value.GetProperty("loop").GetBoolean(), c.Key));
        var seats = Mounts.All.Single(mount => mount.Key == "pegasus").Air!.Looks.RiderSeats.Select(seat => RunPoses.Bare(seat)).ToArray();
        string[] ways = ["_to_left", "_to_right", "_to_ahead", "_to_back"];
        bool Leans(string name) => ways.Any(way => name.EndsWith(way, StringComparison.Ordinal));
        // Its fall away from under them, and what a wild one does between two throws, have no twin under the saddle.
        Assert.Equal(seats.Append("bare_air_falls").Append("bare_air_flings").Order(StringComparer.Ordinal), clips.Keys.Where(name => !Leans(name)).Order(StringComparer.Ordinal));
        string[] Of(string seat) => [.. ways.Where(way => clips.ContainsKey(seat + way))];
        Assert.All((string[])["glide", "flap", "hard"], level => Assert.Equal(ways, Of("bare_air_" + level)));
        Assert.All((string[])["glide_left", "glide_right", "flap_left", "flap_right", "hard_left", "hard_right", "roll_left", "roll_right"], turns => Assert.Equal(ways[..2], Of("bare_air_" + turns)));
        Assert.All((string[])["surge", "again", "glide_up", "glide_down", "flap_up", "flap_down", "hard_up", "hard_down", "stoop", "falls"], rises => Assert.Equal(ways[2..], Of("bare_air_" + rises)));
        Assert.Equal((3 * 4) + ((8 + 10) * 2), clips.Keys.Count(Leans));

        var file = File.ReadAllBytes(Path.Combine(Root, "models", BareInTheAir));
        using var gltf = JsonDocument.Parse(file.AsMemory(20, BitConverter.ToInt32(file, 12)));
        var accessors = gltf.RootElement.GetProperty("accessors");
        var seconds = gltf.RootElement.GetProperty("animations").EnumerateArray().ToDictionary(a => a.GetProperty("name").GetString()!["rider_".Length..],
            a => a.GetProperty("samplers").EnumerateArray().Max(s => accessors[s.GetProperty("input").GetInt32()].GetProperty("max")[0].GetDouble()));
        Assert.Equal(clips.Keys.Order(StringComparer.Ordinal), seconds.Keys.Order(StringComparer.Ordinal));
        Assert.All(clips.Keys.Where(Leans), name => Assert.Equal(seconds[name[..name.IndexOf("_to_", StringComparison.Ordinal)]], seconds[name], 4));
    }

    private static readonly string[] s_heights = ["low15", "0", "15", "30", "45", "60", "75", "90"];

    /// <summary>
    /// Whoever stands at a bolt thrower (art/harpoon/gunner.py): the crank once, aiming and the shot at eight heights each, which the graph mixes by the number harpoonTilt. So those of one kind are equally long.
    /// </summary>
    [Fact]
    public void ThePlayerAtTheThrowerHasEveryHeight()
    {
        var clips = Assert.Single(Riders(Read("assets", "cook.json")), s => s.GetProperty("gltf").GetString() == "../models/" + AtTheThrower).GetProperty("clips").EnumerateObject().ToDictionary(c => c.Name["rider_".Length..], c => c.Value);
        Assert.Equal(s_heights.SelectMany(height => new[] { "harpoon_aims_" + height, "harpoon_kicks_" + height }).Append("harpoon_winds").Order(StringComparer.Ordinal), clips.Keys.Order(StringComparer.Ordinal));
        Assert.All(clips, c => Assert.Equal(SaddleAim.ClipOf(c.Key), c.Value.GetProperty("guid").GetString(), ignoreCase: true));
        Assert.All(clips, c => Assert.Equal(c.Key.StartsWith("harpoon_aims_", StringComparison.Ordinal), c.Value.GetProperty("loop").GetBoolean()));
    }

    [Fact]
    public void AtTheThrowerTheHeightsOfOneKindAreEquallyLong()
    {
        var file = File.ReadAllBytes(Path.Combine(Root, "models", AtTheThrower));
        using var gltf = JsonDocument.Parse(file.AsMemory(20, BitConverter.ToInt32(file, 12)));
        var accessors = gltf.RootElement.GetProperty("accessors");
        var seconds = gltf.RootElement.GetProperty("animations").EnumerateArray().ToDictionary(a => a.GetProperty("name").GetString()!["rider_".Length..],
            a => a.GetProperty("samplers").EnumerateArray().Max(s => accessors[s.GetProperty("input").GetInt32()].GetProperty("max")[0].GetDouble()));
        Assert.Equal(1.2, seconds["harpoon_winds"], 3);
        Assert.All(s_heights, height => Assert.Equal(seconds["harpoon_aims_0"], seconds["harpoon_aims_" + height], 4));
        Assert.All(s_heights, height => Assert.Equal(0.7, seconds["harpoon_kicks_" + height], 3));
    }

    private static IEnumerable<JsonElement> Riders(JsonElement recipe) => recipe.GetProperty("steps").EnumerateArray().Where(s => s.TryGetProperty("skeleton", out var k) && k.GetString() == "@player_skeleton");

    /// <summary>An animal with a back of its own has a rider of its own: every clip the code asks for is in that animal's file (art/rider_clips.py --animal). A state of the player's graph without its clip, and Kiln leaves out the whole change to it.</summary>
    [Fact]
    public void EveryAnimalWithARiderOfItsOwnHasAllItsClips()
    {
        var steps = Riders(Read("assets", "cook.json")).ToArray();
        var made = steps.SelectMany(s => s.GetProperty("clips").EnumerateObject()).Select(c => c.Value.GetProperty("guid").GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal([], RiderPose.Others.Where(one => !made.Contains(one.Clip)).Select(one => one.Name));
        Assert.Equal(steps.Sum(s => s.GetProperty("clips").EnumerateObject().Count()), made.Count);
        Assert.Equal(Mounts.All.Where(mount => !mount.Rider.Shared).Select(mount => $"../models/mounts/{mount.Key}/{mount.Key}-rider.glb").Prepend("../models/rider-clips.glb").Prepend("../models/" + BareInTheAir).Prepend("../models/" + AtTheThrower).Order(StringComparer.Ordinal),
            steps.Select(s => s.GetProperty("gltf").GetString()!).Order(StringComparer.Ordinal));
    }

    /// <summary>Nor does any pose ask for a clip that isn't in the package, those on a wild animal and on the dragon included: five animals had the numbers of a fall and no clip of one, and Kiln
    /// refused ten poses as the server started.</summary>
    [Fact]
    public void NoPoseAsksForAClipThatIsNotInThePackage()
    {
        var packed = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("type", out var type) && type.GetString() == "keen::JointAnimation")
            .Select(e => e.GetProperty("guid").GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        static string ClipOf(string full) => full.IndexOf('/') is > 0 and var end ? SaddleAim.ClipOn(full[..end], full[(end + 1)..]) : SaddleAim.ClipOf(full);
        (string Name, string Clip)[] asked =
        [
            .. RiderPose.Clips, .. RiderPose.Others,
            .. WildPoses.All.SelectMany(WildPoses.ClipsOf).Select(clip => (clip, ClipOf(clip))),
            .. DragonPoses.Clips.Select(one => (one.Name, one.Clip)),
            .. RiderRoom.States.SelectMany(state => state.Seats).Select(seat => (seat.Full, seat.Clip)),
        ];
        Assert.Equal([], asked.Where(one => !packed.Contains(one.Clip)).Select(one => one.Name));
    }

    /// <summary>The cook names a clip's file after the clip. Two of one name, and the last one is written over the first: the horse's rider sat as on the animal that was cooked last.</summary>
    [Fact]
    public void NoTwoClipsAreWrittenToTheSameFile() =>
        Assert.Equal([], Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "clips")
            .SelectMany(s => s.GetProperty("clips").EnumerateObject()).GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key));

    /// <summary>The rider hangs on the horse's root, not on its back: a move that takes the saddle more than 6 cm away needs a pose of its own, or the rider floats.</summary>
    [Fact]
    public void EveryMoveThatTakesTheSaddleAwayHasARiderPose()
    {
        // nobody rides a horse that grazes, falls dead or gets up; a hit is the engine's own reaction, over in 0.8 s, and code can't tell when it plays
        string[] alone = ["idle_graze", "death", "rise", "hit", .. Day];
        foreach (var clip in Read("models", "warhorse.measurements.json").EnumerateObject().Where(c => c.Value.ValueKind == JsonValueKind.Object && c.Value.TryGetProperty("loop", out var loop) && !loop.GetBoolean()))
        {
            var travel = clip.Value.GetProperty("seatTravelMm").EnumerateArray().Max(v => v.GetDouble());
            if (travel <= 60 || alone.Contains(clip.Name)) continue;
            // a slow or a fast take moves only the legs otherwise: the saddle goes as in the middle one; in a turn the rider's own place leans with it, and on a hill with the whole body
            var name = new[] { "_slow", "_fast", "_left", "_right", "_up", "_down" }.Aggregate(clip.Name, (n, way) => n.Replace(way, "", StringComparison.Ordinal));
            var pose = Bucks(clip.Name) ? WildPoses.Of(clip.Name) : $"saddle_{name}";
            Assert.True(File.Exists(Path.Combine(Root, "assets", "cooked", $"clip_rider_{pose}.bin")), $"{clip.Name} moves the saddle by {travel} mm and has no rider pose");
        }
    }

    /// <summary>A layer that has nothing to show rests on the pose below it, saved. On the game's empty pose a change that is broken off snaps: a horse hit once more while it came out of the first flinch
    /// moved a leg by up to 1.2 m from one picture to the next, a pegasus the tip of a wing by up to 3.2 m (art/anim/turn_graph.py, saved).</summary>
    [Fact]
    public void EveryLayerRestsOnTheSavedPose()
    {
        var graphs = Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "graph_*.bin");
        Assert.Equal(8, graphs.Length);
        Assert.All(graphs, g =>
        {
            var bytes = File.ReadAllBytes(g);
            Assert.InRange(Nodes(bytes, "LayerBlend"), 1, 2);
            Assert.Equal((0, Nodes(bytes, "LayerBlend"), Nodes(bytes, "LayerBlend")), (Nodes(bytes, "EmptyOverridePose"), Nodes(bytes, "SaveCachedPose"), Nodes(bytes, "UseCachedPose")));
        });

        // a node names its kind by a hash
        static int Nodes(ReadOnlySpan<byte> graph, string kind)
        {
            var id = BitConverter.GetBytes($"keen::anim_graph::runtime_graph::{kind}NodeDefinition".Aggregate(0x811C9DC5u, (h, c) => (h ^ c) * 0x01000193));
            var n = 0;
            for (var at = graph.IndexOf(id); at >= 0; at = graph.IndexOf(id))
            {
                graph = graph[(at + 4)..];
                n++;
            }
            return n;
        }
    }

    /// <summary>A blow out of a gait: the body's state is the gait's own blend and goes on in step, so that no foot jumps; the blow lies on top in layers without a leg in them, and once each.</summary>
    [Fact]
    public void ABlowOutOfAGaitGoesOnInTheGaitsOwnSteps()
    {
        (string Animal, Blow Blow, string Gait)[] all = [.. Mounts.All.SelectMany(mount => mount.KeyMoves.SelectMany(move => new[] { (mount.Key, move.Walking, "walk"), (mount.Key, move.Running, "sprint") }))
            .Where(one => one.Item2 is not null).Select(one => (one.Key, one.Item2!, one.Item3))];
        Assert.Equal(4, all.Count(one => one.Animal == "scorpion"));
        foreach (var (animal, blow, gait) in all)
        {
            var (graph, name) = (GraphOf(animal), blow.Move.Clip);
            var state = graph.GetProperty("states").GetProperty(name);
            Assert.True(JsonElement.DeepEquals(graph.GetProperty(gait).GetProperty("blend"), state.GetProperty("blend")), name);
            Assert.True(state.GetProperty("sync").GetBoolean() && state.GetProperty("loop").GetBoolean(), name);
            var layers = graph.GetProperty("layers").EnumerateArray().Where(layer => layer.GetProperty("states").TryGetProperty(name, out _)).ToArray();
            Assert.NotEmpty(layers);
            Assert.All(layers, layer =>
            {
                Assert.False(layer.GetProperty("states").GetProperty(name).GetProperty("loop").GetBoolean());
                Assert.DoesNotContain(layer.GetProperty("bones").EnumerateArray(), bone => bone.GetString()!.Contains("leg", StringComparison.Ordinal));
            });
            // Otherwise they sit through the tail that goes over them.
            Assert.True(Mounts.Find(animal)!.Rider.IsOwn("saddle_" + name), name);
        }
    }
}
