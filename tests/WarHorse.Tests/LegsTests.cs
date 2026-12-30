// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Clips mix as places in the body, and only then the joints hang on each other as legs, as declared in each graph's feet block.</summary>
public sealed class LegsTests
{
    private const string Again = "run art/anim/turn_graph.py after the cook";
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    private static readonly string[][] Legs =
    [
        ["upper_arm_L", "forearm_L", "forefoot_L", "f_toe_L", "f_hoof_L"], ["upper_arm_R", "forearm_R", "forefoot_R", "f_toe_R", "f_hoof_R"],
        ["thigh_L", "lower_leg_L", "hind_foot_L", "r_toe_L", "r_hoof_L"], ["thigh_R", "lower_leg_R", "hind_foot_R", "r_toe_R", "r_hoof_R"],
    ];

    private sealed record Joint(string Name, int? Parent, Vector3 At, Quaternion Turn);

    private static Joint[] Cooked(string animal = "warhorse") =>
        [.. JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", animal == "warhorse" ? "graphs" : "cooked", $"{animal}.skeleton.json"))).RootElement.GetProperty("joints").EnumerateArray()
            .Select(j => new Joint(j.GetProperty("name").GetString()!, j.GetProperty("parent").ValueKind == JsonValueKind.Null ? null : j.GetProperty("parent").GetInt32(),
                Three(j.GetProperty("translation")), Four(j.GetProperty("rotation"))))];

    private static Vector3 Three(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
    private static Quaternion Four(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle(), e[3].GetSingle());

    private static JsonElement Model(string file)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "models", file));
        return JsonDocument.Parse(bytes.AsMemory(20, (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12)))).RootElement;
    }

    /// <summary>A file of clips. A joint that stands still for a whole clip has one key there, and none where it stands as in the skeleton; turns are 16-bit numbers (art/anim/smaller.py).</summary>
    private sealed class Clips
    {
        private readonly byte[] _bytes;
        private readonly int _data;
        private readonly JsonElement[] _accessors, _views, _nodes;

        public Clips(string file)
        {
            var doc = Model(file);
            _bytes = File.ReadAllBytes(Path.Combine(Root, "models", file));
            _data = 28 + (int)BinaryPrimitives.ReadUInt32LittleEndian(_bytes.AsSpan(12));
            JsonElement[] All(string name) => [.. doc.GetProperty(name).EnumerateArray()];
            (_accessors, _views, _nodes, Every) = (All("accessors"), All("bufferViews"), All("nodes"), All("animations"));
        }

        public JsonElement[] Every { get; }

        /// <summary>A row for every key; of a joint that stands still, one.</summary>
        public Vector3[] Places(JsonElement clip, string joint) => [.. Rows(clip, joint, "translation", [0, 0, 0]).Select(x => new Vector3(x[0], x[1], x[2]))];
        public Quaternion[] Turns(JsonElement clip, string joint) => [.. Rows(clip, joint, "rotation", [0, 0, 0, 1]).Select(x => new Quaternion(x[0], x[1], x[2], x[3]))];

        private float[][] Rows(JsonElement clip, string joint, string path, float[] nothing)
        {
            var node = Array.FindIndex(_nodes, n => n.TryGetProperty("name", out var name) && name.GetString() == joint);
            foreach (var c in clip.GetProperty("channels").EnumerateArray())
            {
                if (c.GetProperty("target").GetProperty("node").GetInt32() != node || c.GetProperty("target").GetProperty("path").GetString() != path) continue;
                var a = _accessors[clip.GetProperty("samplers")[c.GetProperty("sampler").GetInt32()].GetProperty("output").GetInt32()];
                var (wide, small) = (nothing.Length, a.GetProperty("componentType").GetInt32() == 5122);
                var from = _data + _views[a.GetProperty("bufferView").GetInt32()].GetProperty("byteOffset").GetInt32();
                float Number(int i) => small ? BinaryPrimitives.ReadInt16LittleEndian(_bytes.AsSpan(from + i * 2)) / 32767f : BinaryPrimitives.ReadSingleLittleEndian(_bytes.AsSpan(from + i * 4));
                return [.. Enumerable.Range(0, a.GetProperty("count").GetInt32()).Select(k => Enumerable.Range(k * wide, wide).Select(Number).ToArray())];
            }
            return [_nodes[node].TryGetProperty(path, out var rest) ? [.. rest.EnumerateArray().Select(x => x.GetSingle())] : nothing];
        }
    }

    [Fact]
    public void ALegHangsTogetherAndEverythingElseOnTheBody()
    {
        var joints = Cooked();
        var up = joints.ToDictionary(j => j.Name, j => j.Parent is { } p ? joints[p].Name : null);
        foreach (var leg in Legs)
            foreach (var (a, b) in leg.Zip(leg[1..]))
                Assert.True(up[b] == a, $"{b} hangs on {up[b]}, not on {a}: {Again}");
        for (var i = 0; i < joints.Length; i++)
            Assert.True(i == 0 ? joints[i].Parent is null : joints[i].Parent < i, $"{joints[i].Name} comes before the joint it hangs on");
        var parts = Legs.SelectMany(l => l[1..]).ToHashSet();
        Assert.All(joints.Skip(1).Where(j => !parts.Contains(j.Name) && !j.Name.EndsWith("_001", StringComparison.Ordinal)), j => Assert.Equal("root", up[j.Name]));
    }

    /// <summary>The game's solver builds a joint anew with its x axis towards the next one. With the bones along another axis the legs stood off sideways, and only on a player's screen.</summary>
    [Fact]
    public void TheBonesOfALegLieAlongTheXAxisOfTheirJoints()
    {
        var cooked = Cooked().ToDictionary(j => j.Name);
        foreach (var (next, leg) in Legs.SelectMany(l => l[1..4].Select(j => (j, l))))
            Assert.True(cooked[next].At.X > 0.1 && Math.Abs(cooked[next].At.Y) < 1e-3 && Math.Abs(cooked[next].At.Z) < 1e-3, $"{leg[0]}: {next} is at {cooked[next].At} of the joint above it: run art/model/leg_order.py, then cook");

        // And so in every clip, for a clip says in full how a joint stands. glTF is right-handed: there x points the other way.
        var clips = new Clips("warhorse-clips.glb");
        foreach (var clip in clips.Every)
            foreach (var leg in Legs)
            {
                var (at, turn) = (leg.Select(j => clips.Places(clip, j)).ToArray(), leg.Select(j => clips.Turns(clip, j)).ToArray());
                var frames = at.Max(x => x.Length);
                T Of<T>(T[] track, int i) => track.Length == 1 ? track[0] : track[i];
                for (var j = 0; j < 3; j++)
                    foreach (var i in (int[])[0, frames / 2])
                    {
                        var bone = Vector3.Normalize(Vector3.Transform(Of(at[j + 1], i) - Of(at[j], i), Quaternion.Conjugate(Of(turn[j], i))));
                        Assert.True(bone.X < -0.99, $"{clip.GetProperty("name").GetString()}: the bone of {leg[j]} lies along {bone}");
                    }
            }
    }

    [Fact]
    public void AtRestEveryJointStandsWhereTheModelHasIt()
    {
        var joints = Cooked();
        var model = Model("warhorse.glb").GetProperty("nodes").EnumerateArray().Where(n => n.TryGetProperty("name", out _) && n.TryGetProperty("translation", out _))
            .ToDictionary(n => n.GetProperty("name").GetString()!, n => Three(n.GetProperty("translation")));
        var at = new Vector3[joints.Length];
        var turn = new Quaternion[joints.Length];
        for (var i = 0; i < joints.Length; i++)
        {
            (at[i], turn[i]) = joints[i].Parent is { } p
                ? (at[p] + Vector3.Transform(joints[i].At, turn[p]), Quaternion.Normalize(turn[p] * joints[i].Turn))
                : (joints[i].At, joints[i].Turn);
            var want = model[joints[i].Name] * new Vector3(-1, 1, 1);
            Assert.True(Vector3.Distance(want, at[i]) < 1e-4f, $"{joints[i].Name} stands at {at[i]}, in the model at {want}");
        }
    }

    /// <summary>Whatever turns or carries the whole body has to be in every joint's own track.</summary>
    [Fact]
    public void NoClipMovesTheRoot()
    {
        var clips = new Clips("warhorse-clips.glb");
        foreach (var clip in clips.Every)
        {
            Assert.All(clips.Places(clip, "root"), at => Assert.True(at.Length() < 1e-6, $"{clip.GetProperty("name").GetString()} moves root"));
            Assert.All(clips.Turns(clip, "root"), turn => Assert.True(Math.Abs(turn.W) > 1 - 1e-6 && new Vector3(turn.X, turn.Y, turn.Z).Length() < 1e-6, $"{clip.GetProperty("name").GetString()} turns root"));
        }
    }

    /// <summary>What the names of a graph's own nodes begin with. The one without the sounds of tack is a copy, and has the names of the first (art/anim/bare_graph.py).</summary>
    private static string NodesIn(string file) => "kiln-warhorse." + Path.GetFileNameWithoutExtension(file)["graph_".Length..].Replace("warhorse-bare", "warhorse-moves", StringComparison.Ordinal);

    [Fact]
    public void TheGraphMakesLegsAfterAllMixing()
    {
        var files = Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "graph_warhorse-*.bin");
        Assert.NotEmpty(files);
        foreach (var file in files)
            Assert.True(Has(file, $"{NodesIn(file)}.legs.local"), $"{Path.GetFileName(file)}: {Again}");
    }

    /// <summary>Plain and body-specific graphs must agree with their own creature and settings resource.</summary>
    [Theory]
    [InlineData("animations.json", "warhorse-moves")]
    [InlineData("bare.animations.json", "warhorse-bare")]
    public void TheHoovesHaveTheSolverOfTheirOwnGraph(string block, string graph)
    {
        var solver = $"kiln-warhorse.{graph}.feet";
        var definition = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", block))).RootElement.GetProperty("animations").GetProperty(graph).GetProperty("feet");
        var legs = definition.GetProperty("legs").EnumerateArray().ToArray();
        Assert.Equal(Legs.Length, legs.Length);
        foreach (var (leg, chain) in Legs.Zip(legs))
        {
            Assert.Equal(leg.Take(4), chain.EnumerateArray().Select(x => x.GetString()!));
            Assert.Equal(leg[3], definition.GetProperty("along").GetProperty(leg[4]).GetString());
        }
        var off = definition.GetProperty("off").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
        foreach (var state in new[] { "fall", "dead", "jump", "jump_air", "leap", "leap_air", "swim", "tread", "bed_sleep", "rest", "buck_hop", "greet", "groom_in", "groom", "groom_out", "play", "yard_shake", "roll" })
            Assert.Contains(state, off);
        // Standing at home still uses the ground under the hooves.
        Assert.DoesNotContain(off, state => state.StartsWith("nap", StringComparison.Ordinal) || state.StartsWith("drink", StringComparison.Ordinal) || state.StartsWith("eat_trough", StringComparison.Ordinal));
        Assert.True(Mounts.Default.Footing.MatchesSolver(Name(solver)));
        if (graph == "warhorse-moves") Assert.Equal(Name(solver), Mounts.Default.Footing.Solver);
        var settings = $"cooked/feet_{graph}.bin";
        var feet = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "assets.json"))).RootElement.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("file").GetString() == settings);
        Assert.Equal(92, new FileInfo(Path.Combine(Root, "assets", settings)).Length);
        Assert.Equal("keen::anim_graph::tool_graph::FeetIKSettings", feet.GetProperty("type").GetString());
        var id = feet.GetProperty("guid").GetGuid().ToByteArray();
        foreach (var suffix in new[] { "", ".warhorse-body" })
        {
            var file = Path.Combine(Root, "assets", "graphs", $"graph_{graph}{suffix}.bin");
            var prefix = NodesIn(file) + ".";
            Assert.All((string[])[solver, .. Legs.Select(l => $"{solver}.{l[3]}"), prefix + "feet.in", prefix + "feet.air", prefix + "feet.out"], n => Assert.True(Has(file, n), $"{Path.GetFileName(file)} has no {n}: {Again}"));
            Assert.True(File.ReadAllBytes(file).AsSpan().IndexOf(id) >= 0, $"{Path.GetFileName(file)} doesn't name {settings}");
            foreach (var folder in new[] { "cooked", "graphs" })
            {
                var meta = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", folder, $"{graph}{suffix}.graph.json"))).RootElement.GetProperty("feet");
                Assert.Equal(Legs.Length, meta.GetProperty("count").GetInt32());
                Assert.Equal($"0x{Name(solver):x8}", meta.GetProperty("solver").GetString());
            }
        }
    }

    /// <summary>Tacking up changes the solver. Kiln writes the creature's component from its own graph.</summary>
    [Theory]
    [InlineData("creatures.json", "warhorse-moves")]
    [InlineData("wild.json", "warhorse-bare")]
    public void EveryCreaturesOwnGraphHasTheSolverItAsksFor(string block, string graph)
    {
        var creatures = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", block)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })
            .RootElement.GetProperty("creatures").EnumerateObject().Where(c => c.Value.GetProperty("animation").GetString() == graph).ToArray();
        Assert.Equal(Mounts.Default.WildCoats.Count, creatures.Length);
        foreach (var creature in creatures)
            Assert.DoesNotContain(creature.Value.GetProperty("ai").GetProperty("tune").EnumerateObject(), t => t.Name.Contains("GenericFeetIK", StringComparison.Ordinal) || t.Name.Contains("hasPostProcessGraph", StringComparison.Ordinal));
    }

    private static JsonProperty[] Creatures() => [.. JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "creatures.json"))).RootElement.GetProperty("creatures").EnumerateObject()];

    /// <summary>The pegasus has Kiln's foot solver in its graphs, leg bones aimed along -X and hanging on each other in its model, and sole slots in Generic06..09 beside its wing tips in Generic02..05.</summary>
    [Fact]
    public void ThePegasusHasItsFootSolverAndSolesBesideItsWingTips()
    {
        foreach (var (file, graph, extraOff) in ((string, string, string[])[])[("pegasus.animations.json", "pegasus-moves", []), ("pegasus-bare.animations.json", "pegasus-bare", ["rest", "buck_hop", "flings"])])
        {
            var anim = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", file))).RootElement.GetProperty("animations").GetProperty(graph);
            var feet = anim.GetProperty("feet");
            Assert.Equal(4, feet.GetProperty("legs").GetArrayLength());
            var along = feet.GetProperty("along").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
            Assert.All(Legs, l => Assert.Equal(l[3], along[l[4]]));
            var off = feet.GetProperty("off").EnumerateArray().Select(e => e.GetString()!).ToHashSet(StringComparer.Ordinal);
            foreach (var must in new[] { "fall", "dead", "jump", "jump_air", "leap", "leap_air", "swim", "tread", "glide", "flap", "hover", "takeoff", "landing", "takeoff_run", "touchdown_run", "bed_down", "bed_sleep", "nap", "drink", "eat_trough" }.Concat(extraOff))
                Assert.Contains(must, off);
            var cs = feet.GetProperty("settings").GetProperty("computeSettings");
            Assert.Equal(0.0, cs.GetProperty("blendOutTime").GetDouble(), 6);
            Assert.InRange(cs.GetProperty("blendPlaneVelocity").GetDouble(), 0.2, 0.9);
        }
        var slots = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "pegasus.bodies.json"))).RootElement.GetProperty("bodies").GetProperty("pegasus-body").GetProperty("slots");
        Assert.Equal(["wing_hand_L", "wing_hand_R", "wing_primary08_tip_L", "wing_primary08_tip_R"], ((string[])["Generic02", "Generic03", "Generic04", "Generic05"]).Select(s => slots.GetProperty(s).GetString()!));
        Assert.Equal(["f_sole_L", "f_sole_R", "r_sole_L", "r_sole_R"], ((string[])["Generic06", "Generic07", "Generic08", "Generic09"]).Select(s => slots.GetProperty(s).GetString()!));
        var tune = Creatures().Single(c => c.Name == "war-horse-pegasus").Value.GetProperty("ai").GetProperty("tune");
        Assert.DoesNotContain(tune.EnumerateObject(), t => t.Name.Contains("GenericFeetIK", StringComparison.Ordinal) || t.Name.Contains("hasPostProcessGraph", StringComparison.Ordinal));
        var pegasusModel = Path.Combine(Root, "models", "pegasus.glb");
        if (File.Exists(pegasusModel) && new FileInfo(pegasusModel).Length > 10_000)
        {
            var nodes = Model("pegasus.glb").GetProperty("nodes").EnumerateArray().ToArray();
            var by = nodes.Select((n, i) => (n, i)).Where(x => x.n.TryGetProperty("name", out _)).ToDictionary(x => x.n.GetProperty("name").GetString()!, x => x.i);
            var parent = new Dictionary<int, int>();
            for (var i = 0; i < nodes.Length; i++)
                if (nodes[i].TryGetProperty("children", out var ch))
                    foreach (var c in ch.EnumerateArray()) parent[c.GetInt32()] = i;
            foreach (var leg in Legs)
                for (var k = 0; k < 4; k++)
                {
                    Assert.Equal(by[leg[k]], parent[by[leg[k + 1]]]);
                    if (k < 3)
                    {
                        var t = Three(nodes[by[leg[k + 1]]].GetProperty("translation"));
                        Assert.True(t.X < -0.1f && MathF.Abs(t.Y) < 1e-3f && MathF.Abs(t.Z) < 1e-3f, $"pegasus {leg[k]}->{leg[k + 1]} local {t}");
                    }
                }
            foreach (var sole in new[] { "f_sole_L", "f_sole_R", "r_sole_L", "r_sole_R" })
                Assert.Equal(by["root"], parent[by[sole]]);
        }
    }

    [Theory]
    [InlineData("leopard", 4, "bed_spin,bed_knead,pounce_fly,leap_fly,sit_watch,crouch,throw_left", "f_toe_out_L:f_toe_L,f_toe_in_L:f_toe_L,r_toe_out_L:r_toe_L,r_toe_in_L:r_toe_L")]
    [InlineData("fox", 4, "bed_down,bed_sleep,leap_fly,dive_in,hide,hide_deep,hush,found,sit_watch,whirl_off", "")]
    [InlineData("croc", 4, "bed_down,bed_sleep,dive,swim_fast,lie,low,low_swim,roll,roll_water,buck_left", "")]
    [InlineData("turtle", 4, "bed_down,bed_sleep,swim_fast,shell,shell_water,doze,trust,wake", "")]
    [InlineData("scorpion", 8, "bed_down,lie,lie_down,get_up", "")]
    public void AKitMountWithASolverHasHungLegsFeetGraphAndSoles(string key, int legCount, string mustOffCsv, string mustAlongCsv)
    {
        var mount = Mounts.Find(key)!;
        Assert.NotEqual(0u, mount.Footing.Solver);
        Assert.True(Mounts.HasSolver(mount.Footing.Solver));

        var anim = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", $"{key}.animations.json"))).RootElement
            .GetProperty("animations").GetProperty($"{key}-moves");
        var feet = anim.GetProperty("feet");
        var legs = feet.GetProperty("legs").EnumerateArray().Select(l => l.EnumerateArray().Select(j => j.GetString()!).ToArray()).ToArray();
        Assert.Equal(legCount, legs.Length);
        var states = anim.GetProperty("states").EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        states.UnionWith(["idle", "idleCombat", "walk", "run", "sprint", "fall", "dead", "hit", "stagger"]);
        var off = feet.GetProperty("off").EnumerateArray().Select(e => e.GetString()!).ToHashSet(StringComparer.Ordinal);
        Assert.All(off, s => Assert.Contains(s, states));
        foreach (var must in new[] { "fall", "dead", "jump", "jump_air", "leap", "leap_air", "swim", "tread", "drink", "eat_trough" }.Concat(mustOffCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)))
            Assert.Contains(must, off);
        var cs = feet.GetProperty("settings").GetProperty("computeSettings");
        Assert.Equal(0.0, cs.GetProperty("blendOutTime").GetDouble(), 6);
        Assert.InRange(cs.GetProperty("blendPlaneVelocity").GetDouble(), 0.2, 0.9);

        var along = feet.TryGetProperty("along", out var al) ? al.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!) : new Dictionary<string, string>();
        foreach (var pair in mustAlongCsv.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = pair.Split(':');
            Assert.Equal(kv[1], along[kv[0]]);
        }

        var slots = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", $"{key}.bodies.json"))).RootElement
            .GetProperty("bodies").GetProperty($"{key}-body").GetProperty("slots");
        for (var i = 0; i < legCount; i++)
        {
            var slot = i < 4 ? $"Generic{2 + i:00}" : $"Generic{6 + 2 * (i - 4) + 1:00}";
            Assert.True(slots.TryGetProperty(slot, out var sole) && sole.GetString()!.Contains("sole", StringComparison.Ordinal), $"{key}: {slot}");
        }

        foreach (var suffix in new[] { "creatures.json", "wild.json" })
            foreach (var c in JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", $"{key}.{suffix}"))).RootElement.GetProperty("creatures").EnumerateObject())
            {
                var tune = c.Value.GetProperty("ai").GetProperty("tune");
                Assert.DoesNotContain(tune.EnumerateObject(), t => t.Name.Contains("GenericFeetIK", StringComparison.Ordinal) || t.Name.Contains("hasPostProcessGraph", StringComparison.Ordinal));
            }

        var modelPath = Path.Combine(Root, "models", "mounts", key, $"{key}.glb");
        if (File.Exists(modelPath) && new FileInfo(modelPath).Length > 10_000)
        {
            var nodes = Model(Path.Combine("mounts", key, $"{key}.glb")).GetProperty("nodes").EnumerateArray().ToArray();
            var by = nodes.Select((n, i) => (n, i)).Where(x => x.n.TryGetProperty("name", out _)).ToDictionary(x => x.n.GetProperty("name").GetString()!, x => x.i);
            var parent = new Dictionary<int, int>();
            for (var i = 0; i < nodes.Length; i++)
                if (nodes[i].TryGetProperty("children", out var ch))
                    foreach (var c in ch.EnumerateArray()) parent[c.GetInt32()] = i;
            foreach (var leg in legs)
                for (var k = 0; k < leg.Length - 1; k++)
                {
                    Assert.Equal(by[leg[k]], parent[by[leg[k + 1]]]);
                    var t = Three(nodes[by[leg[k + 1]]].GetProperty("translation"));
                    Assert.True(t.X < -0.02f && MathF.Abs(t.Y) < 1e-3f && MathF.Abs(t.Z) < 1e-3f, $"{key} {leg[k]}->{leg[k + 1]} local {t}");
                }
            foreach (var (child, par) in along)
                Assert.Equal(by[par], parent[by[child]]);
        }
    }

    /// <summary>One screen with a horse and a creature without a solver on a slope, by the very code that runs there each frame: the horse is taken over, the other stays to the byte as the game has it.</summary>
    [Fact]
    public void APlayersScreenTakesTheHorseOverAndPassesAnUnknownCreatureBy()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        string[] parts = [HorseSprings.Mark, RiderLeans.Input, HorseSprings.Drawn, HorseSprings.Joints];
        var place = new HorseSprings.Stance { X = 7L << 32, Y = 40L << 32, Z = -3L << 32, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -10 * MathF.PI / 180) };
        // All slots ready, and in those of the soles something far away from the hooves.
        var slots = new HorseSprings.Slotted { Ready = 0xFFFFFFFFF, X = place.X, Y = place.Y, Z = place.Z };
        for (var i = 0; i < 4; i++) slots.All[HorseSprings.Soles + i].At = new(i % 2 == 0 ? -3 : 3, 2, 0);
        EntityId Put(uint solver)
        {
            var mark = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(mark, solver);
            var it = kiln.Entities.Create(new WorldPosition(7, 40, -3));
            kiln.Entities.SetBytes(it, parts[0], mark).SetBytes(it, parts[1], new byte[Unsafe.SizeOf<GraphState>()]).SetBytes(it, parts[2], MemoryMarshal.AsBytes([place])).SetBytes(it, parts[3], MemoryMarshal.AsBytes([slots]));
            return it;
        }
        var (horse, other) = (Put(Name("kiln-warhorse.warhorse-moves.feet")), Put(0u));
        byte[][] All(EntityId it) => [.. parts.Select(p => kiln.Entities.GetBytes(it, p)!)];
        var before = All(other);

        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log));
        var seen = new List<(string, EntityId)>();
        // In the order of a frame, and at the places HorseSprings.Begin puts them. Offline there is only the server's world, so they are wrapped here.
        foreach (var (program, handler, after) in new[] { ("render_transform", "Draw", true), (HorseSprings.Graphs, "See", false), (HorseSprings.Slots, "Feel", true) })
        {
            kiln.Programs.Add(program, new() { Read = [parts[0]], Write = parts[1..] });
            var does = typeof(HorseSprings).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)!.CreateDelegate<EntityViewHandler>(springs);
            EntityViewHandler each = (ref EntityView e) => { seen.Add((handler, e.Entity)); does(ref e); };
            kiln.As(mod, () => { var wrap = Systems.Wrap(program).Wrap!; _ = after ? wrap.AfterEach(each) : wrap.BeforeEach(each); });
        }
        kiln.Step(5);

        Assert.All((string[])["Draw", "See", "Feel"], h => Assert.True(seen.Contains((h, horse)) && seen.Contains((h, other)), $"{h} didn't get both"));
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.Equal(10 / HorseSprings.Steep, MemoryMarshal.Read<GraphNumbers>(kiln.Entities.GetBytes(horse, RiderLeans.Input)!).Get(HorseSprings.Slope)!.Value, 3);
        Assert.NotNull(springs.Undone(horse));
        Assert.Equal(before, All(other));
        Assert.Null(springs.Undone(other));
    }

    /// <summary>Every mount animation block enables planned feet and declares a valid plan for every leg chain and interior hinge.</summary>
    [Theory]
    [InlineData("animations.json", "warhorse-moves", 4)]
    [InlineData("bare.animations.json", "warhorse-bare", 4)]
    [InlineData("pegasus.animations.json", "pegasus-moves", 4)]
    [InlineData("pegasus-bare.animations.json", "pegasus-bare", 4)]
    [InlineData("leopard.animations.json", "leopard-moves", 4)]
    [InlineData("fox.animations.json", "fox-moves", 4)]
    [InlineData("croc.animations.json", "croc-moves", 4)]
    [InlineData("turtle.animations.json", "turtle-moves", 4)]
    [InlineData("scorpion.animations.json", "scorpion-moves", 8)]
    public void EveryMountBlockDeclaresValidPlannedFeet(string block, string graph, int legCount)
    {
        var feet = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", block))).RootElement
            .GetProperty("animations").GetProperty(graph).GetProperty("feet");
        Assert.Equal("planned", feet.GetProperty("mode").GetString());
        var legs = feet.GetProperty("legs").EnumerateArray().Select(l => l.EnumerateArray().Select(j => j.GetString()!).ToArray()).ToArray();
        Assert.Equal(legCount, legs.Length);
        var plans = feet.GetProperty("plans");
        Assert.Equal(legs.Select(l => l[^1]).Order(StringComparer.Ordinal), plans.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        foreach (var leg in legs)
        {
            Assert.InRange(leg.Length, 2, 16);
            var plan = plans.GetProperty(leg[^1]);
            var hinges = plan.GetProperty("hinges");
            var interior = leg[1..^1];
            Assert.Equal(interior.Order(StringComparer.Ordinal), hinges.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            foreach (var joint in interior)
            {
                var h = hinges.GetProperty(joint);
                var minDeg = h.GetProperty("minDegrees").GetDouble();
                var maxDeg = h.GetProperty("maxDegrees").GetDouble();
                Assert.True(minDeg <= maxDeg && minDeg >= -360 && maxDeg <= 360, $"{graph} {leg[^1]} {joint}: [{minDeg}, {maxDeg}]");
                var axis = Three(h.GetProperty("axis"));
                Assert.True(axis.LengthSquared() is > 1e-6f and <= 1e6f, $"{graph} {leg[^1]} {joint}: zero axis");
            }
            var rMin = plan.GetProperty("minReachMetres").GetDouble();
            var rMax = plan.GetProperty("maxReachMetres").GetDouble();
            Assert.True(rMin >= 0 && rMin <= rMax && rMax <= 100, $"{graph} {leg[^1]}: reach [{rMin}, {rMax}]");
            var lift = plan.GetProperty("liftThresholdMetres").GetDouble();
            var land = plan.GetProperty("landThresholdMetres").GetDouble();
            Assert.True(land >= 0 && land <= lift, $"{graph} {leg[^1]}: land {land} > lift {lift}");
            var rayAbove = plan.GetProperty("rayStartAboveMetres").GetDouble();
            var rayDown = plan.GetProperty("rayMaxDownMetres").GetDouble();
            Assert.True(rayAbove is >= 0 and <= 2.7 && rayDown > rayAbove, $"{graph} {leg[^1]}: ray {rayAbove}/{rayDown}");
        }
    }

    /// <summary>Kiln resolves each planned leg's IK chain in the cooked graph by chain name hash and verifies joint count and exact joint indices (leg_frame.h). Reading the cooked graph binary ensures no cook can break a mount silently.</summary>
    [Theory]
    [InlineData("warhorse", "animations.json", "warhorse-moves", "warhorse-body", true)]
    [InlineData("warhorse", "bare.animations.json", "warhorse-bare", "warhorse-body", true)]
    [InlineData("pegasus", "pegasus.animations.json", "pegasus-moves", "pegasus-body", true)]
    [InlineData("pegasus", "pegasus-bare.animations.json", "pegasus-bare", "pegasus-body", true)]
    [InlineData("leopard", "leopard.animations.json", "leopard-moves", "leopard-body", false)]
    [InlineData("fox", "fox.animations.json", "fox-moves", "fox-body", false)]
    [InlineData("croc", "croc.animations.json", "croc-moves", "croc-body", false)]
    [InlineData("turtle", "turtle.animations.json", "turtle-moves", "turtle-body", false)]
    [InlineData("scorpion", "scorpion.animations.json", "scorpion-moves", "scorpion-body", false)]
    public void EveryCookedMountGraphHasMatchingIkChainsForItsPlannedLegs(string skeleton, string block, string graph, string body, bool alsoInGraphs)
    {
        var legs = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", block))).RootElement
            .GetProperty("animations").GetProperty(graph).GetProperty("feet").GetProperty("legs")
            .EnumerateArray().Select(l => l.EnumerateArray().Select(j => j.GetString()!).ToArray()).ToArray();
        var joints = Cooked(skeleton);
        var parents = joints.Select(j => j.Parent ?? -1).ToArray();
        var wantSolver = Name($"kiln-warhorse.{graph}.feet");

        string[] folders = alsoInGraphs ? ["graphs", "cooked"] : ["cooked"];
        string[] suffixes = ["", $".{body}"];
        var checkedAny = false;
        foreach (var folder in folders)
            foreach (var suffix in suffixes)
            {
                var binPath = Path.Combine(Root, "assets", folder, $"graph_{graph}{suffix}.bin");
                var metaPath = Path.Combine(Root, "assets", folder, $"{graph}{suffix}.graph.json");
                if (!File.Exists(binPath) || new FileInfo(binPath).Length <= 256 || !File.Exists(metaPath)) continue;
                checkedAny = true;

                var meta = JsonDocument.Parse(File.ReadAllText(metaPath)).RootElement;
                Assert.True(meta.TryGetProperty("feet", out var metaFeet) && metaFeet.ValueKind == JsonValueKind.Object, $"{folder}/{graph}{suffix}.graph.json has no feet metadata");
                Assert.Equal($"0x{wantSolver:x8}", metaFeet.GetProperty("solver").GetString());
                Assert.Equal(legs.Length, metaFeet.GetProperty("count").GetInt32());
                var gNames = meta.GetProperty("joints").EnumerateArray().Select(j => j.GetString()!).ToArray();
                var indexOf = gNames.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i, StringComparer.Ordinal);

                var (solverId, numFeet, entries, chains) = ReadGraphIkChains(File.ReadAllBytes(binPath));
                Assert.Equal(wantSolver, solverId);
                Assert.Equal(legs.Length, numFeet);
                Assert.NotNull(entries);
                Assert.Equal(legs.Length, entries!.Length);
                for (var i = 0; i < legs.Length; i++)
                {
                    var leg = legs[i];
                    var wantHash = Name($"kiln-warhorse.{graph}.feet.{leg[^1]}");
                    Assert.Equal(wantHash, entries[i]);
                    Assert.True(chains.TryGetValue(wantHash, out var chain), $"{folder}/graph_{graph}{suffix}.bin missing IK chain 0x{wantHash:x8} ({leg[^1]})");
                    var walked = new List<int> { chain.Effector };
                    var cur = (int)chain.Effector;
                    while (cur != chain.Start && cur >= 0 && walked.Count < 32)
                    {
                        cur = parents[cur];
                        if (cur >= 0) walked.Add(cur);
                    }
                    walked.Reverse();
                    var expected = leg.Select(n => indexOf[n]).ToArray();
                    Assert.Equal(expected, walked);
                }
            }
        Assert.SkipUnless(checkedAny, "cooked graph binaries come with a full checkout");
    }

    /// <summary>Reads GenericFeetIKSolver chain hashes and IKChainItem_Runtime entries directly from a cooked AnimationGraphResource2_0 binary.</summary>
    private static (uint SolverId, byte NumFeet, uint[]? Entries, Dictionary<uint, (byte Start, byte Effector)> Chains) ReadGraphIkChains(byte[] data)
    {
        (int Ptr, uint Count) BlobArray(int at)
        {
            var rel = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));
            var count = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at + 4));
            return (rel != 0 ? at + rel : 0, count);
        }

        var solverId = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(148));
        var numFeet = data[152];
        var (ikPtr, ikCount) = BlobArray(180);
        var chains = new Dictionary<uint, (byte Start, byte Effector)>((int)ikCount);
        for (var i = 0; i < ikCount; i++)
        {
            var at = ikPtr + i * 8;
            var hash = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at));
            chains[hash] = (data[at + 4], data[at + 5]);
        }

        uint[]? entries = null;
        if (solverId != 0)
        {
            var (ndPtr, ndCount) = BlobArray(156);
            for (var i = 0; i < ndCount; i++)
            {
                var ep = ndPtr + i * 12;
                var typeHash = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(ep));
                var rel = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(ep + 4));
                if (typeHash == 0 || rel == 0) continue;
                var nodeAt = ep + 4 + rel;
                if (BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(nodeAt)) != solverId) continue;
                var (fePtr, feCount) = BlobArray(nodeAt + 8);
                entries = new uint[feCount];
                for (var k = 0; k < feCount; k++)
                    entries[k] = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(fePtr + k * 4));
                break;
            }
        }
        return (solverId, numFeet, entries, chains);
    }

    private static uint Name(string node)
    {
        var hash = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(node)) hash = (hash ^ b) * 16777619u;
        return hash;
    }

    private static bool Has(string file, string node)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(four, Name(node));
        return File.ReadAllBytes(file).AsSpan().IndexOf(four) >= 0;
    }
}
