// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The graph states of the two mounts, which art/kit/game.py builds out of "moves" in their code drafts. A body that is told a state its graph doesn't have stays in the one before, so all that code
/// shows has to be one.
/// </summary>
public sealed class TwoMountGraphsTests
{
    private static JsonObject Read(params string[] path) => JsonNode.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])))!.AsObject();
    private static JsonObject Draft(string key) => Read("packs", "heights", "mounts", "drafts", key + ".code.json");
    private static Dictionary<string, JsonObject> StatesOf(JsonObject draft) =>
        draft["moves"]!.AsObject().SelectMany(move => move.Value!["states"]!.AsObject()).ToDictionary(state => state.Key, state => state.Value!.AsObject());

    /// <summary>What any animal of the kit has: the horse's own.</summary>
    private static HashSet<string> Common()
    {
        var horse = Read("blocks", "animations.json")["animations"]!["warhorse-moves"]!.AsObject();
        return [.. horse["states"]!.AsObject().Select(state => state.Key), "goes", "fall", "dead"];
    }

    /// <summary>Every "clip" and "clips" of its parts. The meal's is the player's own.</summary>
    private static IEnumerable<string> Named(JsonNode? node, string under = "") => node switch
    {
        JsonObject o when under != "meal" => o.SelectMany(p => p.Key is "clip" or "clips" ? Texts(p.Value) : Named(p.Value, p.Key)),
        JsonArray a => a.SelectMany(x => Named(x, under)),
        _ => [],
    };
    private static IEnumerable<string> Texts(JsonNode? node) => node switch
    {
        JsonObject o => o.SelectMany(p => Texts(p.Value)),
        JsonArray a => a.SelectMany(Texts),
        JsonValue v when v.TryGetValue<string>(out var text) => [text],
        _ => [],
    };

    private static IEnumerable<string> ClipsOf(JsonNode? item) => item switch
    {
        JsonValue v => [v.GetValue<string>()],
        JsonObject o when o["clip"] is { } clip => [clip.GetValue<string>()],
        JsonObject o when o["blend"] is { } blend => blend["clips"]!.AsObject().SelectMany(p => ClipsOf(p.Value)),
        _ => [],
    };
    private static IEnumerable<string> InputsOf(JsonNode? item) => item?["blend"] is { } blend
        ? blend["clips"]!.AsObject().SelectMany(p => p.Value is JsonObject ? InputsOf(p.Value) : []).Append(blend["input"]!.GetValue<string>()) : [];

    [Theory]
    [InlineData("salamander")]
    [InlineData("gryphon")]
    public void AllThatCodeShowsIsAStateOfItsGraph(string key)
    {
        var draft = Draft(key);
        var (states, common) = (StatesOf(draft), Common());
        // game.py adds the home and yard states from their clip files, outside the special moves.
        foreach (var (part, file) in new[] { ("home", "care"), ("yard", "yard") })
        {
            if (draft["parts"]![part] is not JsonObject own || own["wired"] is not JsonArray wired) continue;
            var clips = Read("packs", "heights", "models", "mounts", key, $"{key}-{file}.footfalls.json")["clips"]!.AsObject();
            Assert.Equal(Texts(wired).Order(), clips.Select(c => c.Key).Order());
            common.UnionWith(clips.Select(c => c.Key));
        }
        HashSet<string> shown = [.. Named(draft["parts"])];
        if (key == "salamander")
        {
            shown.UnionWith(Clings.Clips);
            shown.UnionWith(Clings.Crawling);
            shown.Add("goes_on");
            shown.UnionWith(HeatPoses.Clips);
        }
        else shown.UnionWith(draft["parts"]!["flies"]!["looks"]!["roles"]!.AsObject().Select(role => role.Key));
        Assert.True(shown.Count > 15);
        Assert.Empty(shown.Where(name => !states.ContainsKey(name) && !common.Contains(name)));
        // And nothing lies in it that nobody asks for.
        Assert.Empty(states.Keys.Except(shown));
        Assert.Empty(states.Keys.Intersect(common));

        // The foot solver leaves its feet alone in all of them, and names none that isn't there.
        var off = draft["feet"]!["off"]!.AsArray().Select(x => x!.GetValue<string>()).ToArray();
        // But for the gait that goes on in its stride after rock: that is the ground's own.
        Assert.Equal(key == "salamander" ? ["goes_on"] : [], states.Keys.Except(off));
        Assert.Empty(off.Where(name => !states.ContainsKey(name) && !common.Contains(name)));
    }

    [Fact]
    public void AFlightLookFadesInTheGraphAsTheCodeCountsOnIt()
    {
        var draft = Draft("gryphon");
        var (states, legs) = (StatesOf(draft), Read("blocks", "pegasus.animations.json")["animations"]!["pegasus-moves"]!["states"]!);
        foreach (var (name, role) in draft["parts"]!["flies"]!["looks"]!["roles"]!.AsObject())
        {
            var state = states[name];
            Assert.Equal((name, role!["blend_in"]!.GetValue<double>(), role["loops"]!.GetValue<bool>()), (name, state["blendIn"]!.GetValue<double>(), state["loop"]!.GetValue<bool>()));
            // It soars in clips of its own. All other looks are the pegasus's.
            if (name == "soar") Assert.Equal(["soar_left", "soar_right"], ClipsOf(state));
            else Assert.True(JsonNode.DeepEquals(legs[name], state), name);
        }
    }

    /// <summary>What a clip of a blend by one number is at.</summary>
    private static (double At, JsonNode Item)[] RowOf(JsonNode state, string input)
    {
        Assert.Equal(input, state["blend"]!["input"]!.GetValue<string>());
        return [.. state["blend"]!["clips"]!.AsObject().Select(p => (double.Parse(p.Key, System.Globalization.CultureInfo.InvariantCulture), p.Value!))];
    }
    /// <summary>One clip for an upright rock, and one for each of two that lean.</summary>
    private static (double, string)[] Leans(string clip) => [(0, clip), (0.5, clip + "_half"), (1, clip + "_lean")];
    private static double AtOf((double At, JsonNode Item)[] row, string clip) => Assert.Single(row, r => r.Item is JsonValue v && v.GetValue<string>() == clip).At;

    [Fact]
    public void ThePosesThatLieOverTheSalamanderGoByTheNumbersCodeTells()
    {
        var draft = Draft("salamander");
        var move = draft["moves"]!["on a wall, and what lies over it"]!;
        var layers = move["layers"]!.AsArray().ToDictionary(layer => layer!["name"]!.GetValue<string>(), layer => layer!);
        Assert.Equal(["calms", "lies"], layers.Keys.Order());
        foreach (var layer in layers.Values) Assert.Equal(("additive", "still"), (layer["mode"]!.GetValue<string>(), layer["reference"]!.GetValue<string>()));
        var over = layers["lies"]["states"]!.AsObject().ToDictionary(p => p.Key, p => p.Value!);
        Assert.Equal(["climb", "climb_idle", "climb_in", "climb_in_air", "climb_off", "climb_over", "climb_slip", "climb_turn_left", "climb_turn_right", "goes", "idle"], over.Keys.Order());
        // Free, lying round the bend, and trailing its embers, which waits until it is free.
        Assert.Equal((0, 1, 1), (HeatPoses.OverClimb(0, false), HeatPoses.OverClimb(1, false), HeatPoses.OverClimb(1, true)));
        var clings = draft["parts"]!["clings"]!;
        var told = clings["tail_along"]!.AsArray().Select(row => row![1]!.GetValue<double>()).ToArray();
        Assert.Equal((1, 0), (told[0], told[^1]));
        foreach (var (name, state) in over.Where(p => p.Key != "climb_in"))
        {
            var row = RowOf(state, "lands");
            Assert.Equal((name, 0), (name, AtOf(row, "still")));
            // The value for a hop over a ledge must be none of those.
            if (name != "idle") Assert.Equal((name, HeatPoses.OverClimb(0, true), true), (name, AtOf(row, "trail"), AtOf(row, "trail") > HorseTurns.ShortHop));
            var poses = row.Where(r => r.At > 0).OrderByDescending(r => r.At).ToArray();
            Assert.Equal((name, 1), (name, poses[0].At));
            Assert.True(poses.Length > 5, name);
            for (int i = 0; i < poses.Length; i++)
            {
                var end = i == 0 ? "" : $"_{i}";
                // On the rock there is a row for each way it leans; on the ground the rock is behind it.
                if (name is "goes" or "idle") Assert.Equal((name, "tail_down" + end), (name, poses[i].Item.GetValue<string>()));
                else Assert.Equal(Leans("tail_along" + end), RowOf(poses[i].Item, "slope").Select(r => (r.At, r.Item.GetValue<string>())).ToArray());
            }
        }
        // Into the wall its tail has a clip of its own, as long as that of its body.
        Assert.False(over["climb_in"]["loop"]!.GetValue<bool>());
        Assert.Equal(Leans("tail_in"), RowOf(over["climb_in"], "slope").Select(r => (r.At, r.Item.GetValue<string>())).ToArray());
        // What still lies does not sway with the climb: the clip against that begins with it and is as long.
        var (calm, made) = (Assert.Single(layers["calms"]["states"]!.AsObject()), Read("packs", "heights", "models", "mounts", "salamander", "salamander.made.json")["seconds"]!);
        Assert.Equal("climb", calm.Key);
        foreach (var (gait, item) in RowOf(calm.Value!, "gait"))
            Assert.All(ClipsOf(item), clip => Assert.Equal((clip, made[gait == 0 ? "climb" : "climb_fast"]!.GetValue<double>()), (clip, made[clip]!.GetValue<double>())));
        foreach (var clip in ClipsOf(over["climb_in"])) Assert.Equal((clip, made["climb_in"]!.GetValue<double>()), (clip, made[clip]!.GetValue<double>()));
        // The engine keeps sixteen numbers for a creature and fills twelve.
        var inputs = StatesOf(draft).Values.Concat(over.Values).Append(calm.Value!).SelectMany(InputsOf).Concat(["turn", "slope", "gait"]).ToHashSet();
        Assert.Equal(["gait", "lands", "slope", "turn"], inputs.Order());
    }

    /// <summary>One that is ridden over rock lies between a clip of the ground and one for rock, and bends by numbers of the engine's that nothing else of its graph asks for, a thousand up.</summary>
    [Fact]
    public void ARiddenSalamanderBendsByTheNumbersCodeTells()
    {
        using var both = TwoMounts.Load();
        var draft = Draft("salamander");
        var move = draft["moves"]!["over rock, ridden"]!;
        var states = move["states"]!.AsObject().ToDictionary(p => p.Key, p => p.Value!);
        Assert.Equal(Clings.Crawling.Append("goes_on").Order(), states.Keys.Order());
        foreach (var name in Clings.Crawling) Assert.Equal([0.0, 1.0], RowOf(states[name], "slope").Select(r => r.At).Order());
        // In the picture it is in it goes on from the ground onto rock and back.
        Assert.All(new[] { "crawl", "goes_on" }, name => Assert.True(states[name]["sync"]!.GetValue<bool>()));

        GraphNumbers numbers = default;
        new CrawlBends(1, 2, 3, 4, 5, 6, 7, 8).Write(ref numbers);
        var layers = move["layers"]!.AsArray().Where(layer => layer!["name"]!.GetValue<string>() != "lies").Select(layer => layer!).ToArray();
        string[] parts = ["neck", "chest", "loins", "tail_1", "tail_2", "tail_3", "tail_4", "tail_side"];
        Assert.Equal(parts.Select(part => "bend_" + part), layers.Select(layer => layer["name"]!.GetValue<string>()));
        HashSet<string> joints = [];
        var most = Mounts.Find("salamander")!.Clings!.Crawl!.Body;
        for (var i = 0; i < parts.Length; i++)
        {
            var (layer, name) = (layers[i], CrawlBends.Names[i]);
            Assert.Equal(CrawlBends.Up + i + 1, numbers.Get(name));
            // Not eased by the graph: from the engine's own number to one of ours it would glide through the bends below.
            Assert.Equal(-1, layer["blend"]!["smoothing"]!.GetValue<double>());
            var row = RowOf(layer, $"0x{name:X8}");
            var (down, up) = parts[i] == "tail_side" ? ("left", "right") : ("down", "up");
            Assert.Equal(["still", "still", $"bend_{parts[i]}_{down}", "still", $"bend_{parts[i]}_{up}"], row.OrderBy(r => r.At).Select(r => r.Item.GetValue<string>()));
            Assert.Equal([0, 900, CrawlBends.Up], row.Where(r => r.Item.GetValue<string>() == "still").Select(r => r.At).Order());
            var (least, last) = (CrawlBends.Up - AtOf(row, $"bend_{parts[i]}_{down}"), AtOf(row, $"bend_{parts[i]}_{up}") - CrawlBends.Up);
            Assert.True(last >= (parts[i] == "tail_side" ? most.Swings.Most : 45) - 1e-3 && least >= 45, $"{parts[i]}: {least} and {last}");
            // Which of two turns of one joint comes first nobody knows: so none has two.
            Assert.All(layer["bones"]!.AsArray(), bone => Assert.True(joints.Add(bone!.GetValue<string>()), $"{bone} bends twice"));
        }
    }

    /// <summary>On a body that moves the engine has filled twelve of the sixteen places, and four more are ours before the bends come: every bend still gets there, and nothing a salamander's graph asks for is lost to it.</summary>
    [Fact]
    public void EveryBendFindsAPlaceBesideWhatTheEngineAndTheStrideTell()
    {
        // As a live server had them on December 31, in its order.
        uint[] engine = [0x28BB2FF6, 0xE9046158, 0x31E304E7, 0x3C857884, 0xE8AAD2A8, 0x8A0FF150, 0x198E319E, 0x85218118, 0x251EA4F4, 0x399D81A5, 0xA6A829B0, 0xAC322F74];
        GraphNumbers numbers = default;
        foreach (var name in engine) Assert.True(numbers.Set(name, 0.5f));
        HorseTurns.Write(ref numbers, new(0.25f, null, Lands: 1, Gait: 2, Slope: 0.75f, Bends: new CrawlBends(1, 2, 3, 4, 5, 6, 7, 8)));
        for (var i = 0; i < CrawlBends.Names.Length; i++) Assert.Equal(CrawlBends.Up + i + 1, numbers.Get(CrawlBends.Names[i]));
        Assert.Equal<float?>([0.25f, 1, 2, 0.75f], [numbers.Get(HorseTurns.Turn), numbers.Get(HorseTurns.Lands), numbers.Get(Goes.GaitId), numbers.Get(HorseSprings.Slope)]);
        // Only what no part of its graph asks for made room.
        var asked = Read("packs", "heights", "blocks", "salamander.animations.json").ToJsonString();
        Assert.Equal([CrawlBends.Spare], engine.Where(name => numbers.Get(name) is null));
        Assert.DoesNotContain($"0x{CrawlBends.Spare:X8}", asked, StringComparison.OrdinalIgnoreCase);
        // Off the rock the engine's own is back with its next step.
        numbers = default;
        foreach (var name in engine) numbers.Set(name, 0.5f);
        HorseTurns.Write(ref numbers, new(0, null, Lands: 0, Gait: 2));
        Assert.All(engine, name => Assert.Equal(0.5f, numbers.Get(name)));
    }

    /// <summary>Clips that are still to be made. As soon as one is, the kit takes it; take it out of "stand_ins" and out of here then.</summary>
    [Theory]
    [InlineData("salamander")]
    [InlineData("gryphon")]
    public void TheseClipsStandOnAnother(string key, params string[] waiting)
    {
        var moves = Draft(key)["moves"]!.AsObject().Select(move => move.Value!.AsObject()).ToArray();
        var lent = moves.Where(move => move["stand_ins"] is not null).SelectMany(move => move["stand_ins"]!.AsObject()).ToDictionary(p => p.Key, p => p.Value!.GetValue<string>());
        Assert.Equal(waiting, lent.Keys.Order(StringComparer.Ordinal));
        var clips = moves.SelectMany(move => move["states"]!.AsObject()).SelectMany(state => ClipsOf(state.Value)).ToHashSet();
        Assert.Empty(lent.Keys.Except(clips));
        Assert.Empty(lent.Values.Intersect(lent.Keys));
        var made = Path.Combine(TwoMounts.Root, "models", "mounts", key, key + ".made.json");
        if (!File.Exists(made)) return;
        var there = JsonNode.Parse(File.ReadAllText(made))!["seconds"]!.AsObject().Select(p => p.Key).ToHashSet();
        Assert.Empty(lent.Keys.Intersect(there));
        Assert.Empty(lent.Values.Except(there));
        Assert.Empty(clips.Except(there).Except(lent.Keys));
    }

    /// <summary>Its wings close once in that clip, and the look around comes when it is over: round, it would open them again for a moment.</summary>
    [Fact]
    public void AGryphonOnALedgeFoldsItsWingsOnce()
    {
        var states = StatesOf(Draft("gryphon"));
        Assert.False(states["perch"]["loop"]!.GetValue<bool>());
        Assert.True(states["perch_look"]["loop"]!.GetValue<bool>());
    }

    /// <summary>The engine fills twelve of the sixteen numbers of a graph. One that flies, walks and hops over ledges has to leave the last one to the screen, which tells its gaits the slope.</summary>
    [Fact]
    public void AfterAFlightAndAHopTheSlopeOfTheGroundStillHasItsPlace()
    {
        var numbers = new GraphNumbers();
        for (uint i = 1; i <= 12; i++) Assert.True(numbers.Set(1000 + i, i));
        HorseTurns.Write(ref numbers, new(0.2f, null, Gait: 1));
        HorseTurns.Write(ref numbers, new(0.2f, -1));
        Assert.False(HorseTurns.Hops(numbers));
        HorseTurns.Write(ref numbers, new(0, null, Lands: HorseTurns.FlyersHop, Gait: 2));
        Assert.True(HorseTurns.Hops(numbers));
        HorseTurns.Write(ref numbers, new(0, null, Gait: 2));
        Assert.False(HorseTurns.Hops(numbers));
        Assert.True(numbers.Set(HorseSprings.Slope, 0.3f));
    }

    [Theory]
    [InlineData("gryphon", HorseTurns.FlyersHop)]
    [InlineData("scorpion", HorseTurns.ShortHop)]
    public void AHopOverALedgeIsToldInANumberItHasRoomFor(string key, float tells)
    {
        // As the kit writes it: the gaits of the pegasus, whose body it borrows here, have two leads and lie in states of their own.
        var made = JsonNode.Parse(TwoMounts.Text("gryphon"))!;
        made["made"]!["in_step"] = new JsonObject { ["strides"] = 4 };
        made["gaits"] = new JsonObject { ["canter"] = new JsonObject { ["other_lead"] = false }, ["gallop"] = new JsonObject { ["other_lead"] = false } };
        using var both = Mounts.With([("gryphon", made.ToJsonString())]);
        Assert.Empty(Mounts.Faults);
        var mount = Mounts.Find(key)!;
        Assert.True(mount.Clips.GoInStep || key != "gryphon");
        var (body, rider, owner) = (new EntityId(700), new EntityId(701), new CharacterKey(5, Guid.NewGuid()));
        var world = new FakeWorld { SeatBody = body, CanDrive = true, CanMoveRiders = true, KnowsFeet = true, JumpAvailable = true };
        static double Ground(WorldPosition at) => at.Z < 14 ? 0 : 1;
        world.Floor = Ground;
        world.FloorUnder = (from, down) => from.Y - down <= Ground(from) ? new(true, null, true, Ground(from)) { Inside = from.Y < Ground(from) } : new(true, null, false, 0);
        (world.Places[body], world.Characters[rider]) = (default, owner);
        world.SetHealth(body, 500, 500);
        var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!);
        saddle.Offer(new HorseBody(body, owner, default, mount.Coats[0].Key));
        world.Press(rider, body);
        List<double?> told = [];
        for (var step = 1UL; step <= 200; step++)
        {
            world.SeatAll();
            world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Jump | PlayerInputFields.Sprint | PlayerInputFields.Look,
                step, step, System.Numerics.Vector2.UnitY, System.Numerics.Vector3.UnitZ, 0, 0, 0);
            saddle.Tick(new(step, 0.05));
            world.Obey(body, 0.05);
            told.Add(world.Brakes);
        }
        Assert.Contains(world.Driven, order => order.Jump);
        Assert.Equal(1, world.Places[body].Y);
        Assert.Contains((double)tells, told);
        Assert.Null(told[^1]);
    }
}
