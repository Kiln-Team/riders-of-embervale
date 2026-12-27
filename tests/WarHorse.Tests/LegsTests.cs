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

/// <summary>Clips mix as places in the body, and only then the joints hang on each other as legs (art/anim/hooves.py). Every cook makes the files anew, so that step is easily forgotten.</summary>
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

    /// <summary>The solver has one name in the graphs and on the creatures: with another one there the game finds none, and says nothing.</summary>
    [Fact]
    public void TheHoovesStandOnTheGroundByTheGamesOwnSolver()
    {
        const string solver = "kiln-warhorse.warhorse-moves.feet";
        foreach (var file in Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "graph_warhorse-*.bin"))
        {
            var prefix = NodesIn(file) + ".";
            Assert.All((string[])[solver, .. Legs.Select(l => $"{solver}.{l[3]}"), prefix + "feet.in", prefix + "feet.air", prefix + "feet.out"], n => Assert.True(Has(file, n), $"{Path.GetFileName(file)} has no {n}: {Again}"));
        }
        var creatures = Creatures().Where(c => c.Value.GetProperty("animation").GetString() == "warhorse-moves").ToArray();
        Assert.Equal(5, creatures.Length);
        Assert.Equal(Name(solver), WarHorse.Mounts.Default.Footing.Solver);
        Assert.All(creatures, c => Assert.Equal(Name(solver).ToString(), c.Value.GetProperty("ai").GetProperty("tune").GetProperty("GenericFeetIKComponent.genericAnimationNodeId.value").GetString()));
        // Its numbers are a file of ours: the graphs name it, and the pack brings it.
        var feet = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "assets.json"))).RootElement.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("file").GetString() == "graphs/feet_warhorse.bin");
        Assert.Equal(92, new FileInfo(Path.Combine(Root, "assets", "graphs", "feet_warhorse.bin")).Length);
        Assert.Equal("keen::anim_graph::tool_graph::FeetIKSettings", feet.GetProperty("type").GetString());
        var id = new Guid(feet.GetProperty("guid").GetString()!).ToByteArray();
        Assert.All(Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "graph_warhorse-*.bin"), f => Assert.True(File.ReadAllBytes(f).AsSpan().IndexOf(id) >= 0, $"{Path.GetFileName(f)} doesn't name {feet}"));
    }

    /// <summary>A wild horse may have a graph of its own, without the sounds of tack. The solver it asks for has to be in that one.</summary>
    [Fact]
    public void EveryCreaturesOwnGraphHasTheSolverItAsksFor()
    {
        var asked = 0;
        foreach (var block in (string[])["creatures.json", "wild.json"])
            foreach (var creature in JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", block)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }).RootElement.GetProperty("creatures").EnumerateObject())
            {
                if (!creature.Value.GetProperty("ai").GetProperty("tune").TryGetProperty("GenericFeetIKComponent.genericAnimationNodeId.value", out var id)) continue;
                asked++;
                Assert.Equal(WarHorse.Mounts.Default.Footing.Solver.ToString(), id.GetString());
                var files = Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), $"graph_{creature.Value.GetProperty("animation").GetString()}*.bin");
                Assert.NotEmpty(files);
                Assert.All(files, f => Assert.True(Has(f, "kiln-warhorse.warhorse-moves.feet"), $"{creature.Name}: {Path.GetFileName(f)} has no solver by that name"));
            }
        Assert.Equal(2 * WarHorse.Mounts.Default.WildCoats.Count, asked);
    }

    private static JsonProperty[] Creatures() => [.. JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "creatures.json"))).RootElement.GetProperty("creatures").EnumerateObject()];

    /// <summary>The solver's number on this creature, as the game reads it there; 0 where the block says nothing: the patch in blocks/slopes.json puts it on empty.</summary>
    private static uint SolverOf(string creature) => Creatures().Single(c => c.Name == creature).Value.GetProperty("ai").GetProperty("tune").TryGetProperty("GenericFeetIKComponent.genericAnimationNodeId.value", out var id) ? uint.Parse(id.GetString()!) : 0;

    /// <summary>The pegasus goes as the horse did before: its legs hang flat on the body and its graph has no solver. So its creature must not name one either: the game would look for it in
    /// vain, and the mod would take the tips of its wings, which lie in the slots of the horse's soles, for the ground.</summary>
    [Fact]
    public void ThePegasusHasNoSolverInAnyOfItsFiles()
    {
        var joints = Cooked("pegasus");
        Assert.All(joints.Where(j => Legs.Any(l => l.Contains(j.Name))), j => Assert.Equal("root", joints[j.Parent!.Value].Name));
        Assert.DoesNotContain(joints, j => j.Name.Contains("_sole_", StringComparison.Ordinal));
        var files = Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "graph_pegasus-moves*.bin");
        Assert.Equal(2, files.Length);
        foreach (var file in files)
        {
            var prefix = $"kiln-warhorse.{Path.GetFileNameWithoutExtension(file)["graph_".Length..]}.";
            Assert.All((string[])["kiln-warhorse.warhorse-moves.feet", "kiln-warhorse.pegasus-moves.feet", prefix + "feet", prefix + "feet.in", prefix + "legs.local"], n => Assert.False(Has(file, n), $"{Path.GetFileName(file)} has {n}"));
        }
        var tune = Creatures().Single(c => c.Name == "war-horse-pegasus").Value.GetProperty("ai").GetProperty("tune");
        Assert.DoesNotContain(tune.EnumerateObject(), t => t.Name.Contains("GenericFeetIK", StringComparison.Ordinal) || t.Name.Contains("hasPostProcessGraph", StringComparison.Ordinal));
    }

    /// <summary>One screen with a horse and a pegasus on a slope, by the very code that runs there each frame: the horse is taken over, the pegasus stays to the byte as the game has it.</summary>
    [Fact]
    public void APlayersScreenTakesTheHorseOverAndPassesThePegasusBy()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        string[] parts = [HorseSprings.Mark, RiderLeans.Input, HorseSprings.Drawn, HorseSprings.Joints];
        var place = new HorseSprings.Stance { X = 7L << 32, Y = 40L << 32, Z = -3L << 32, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -10 * MathF.PI / 180) };
        // All slots ready, as on both animals, and in those of the soles something far away from the hooves: a wing's tip.
        var slots = new HorseSprings.Slotted { Ready = 0xFFFFFFFFF, X = place.X, Y = place.Y, Z = place.Z };
        for (var i = 0; i < 4; i++) slots.All[HorseSprings.Soles + i].At = new(i % 2 == 0 ? -3 : 3, 2, 0);
        EntityId Put(string creature)
        {
            var mark = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(mark, SolverOf(creature));
            var it = kiln.Entities.Create(new WorldPosition(7, 40, -3));
            kiln.Entities.SetBytes(it, parts[0], mark).SetBytes(it, parts[1], new byte[Unsafe.SizeOf<GraphState>()]).SetBytes(it, parts[2], MemoryMarshal.AsBytes([place])).SetBytes(it, parts[3], MemoryMarshal.AsBytes([slots]));
            return it;
        }
        var (horse, pegasus) = (Put("war-horse"), Put("war-horse-pegasus"));
        byte[][] All(EntityId it) => [.. parts.Select(p => kiln.Entities.GetBytes(it, p)!)];
        var before = All(pegasus);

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

        Assert.All((string[])["Draw", "See", "Feel"], h => Assert.True(seen.Contains((h, horse)) && seen.Contains((h, pegasus)), $"{h} didn't get both"));
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.Equal(10 / HorseSprings.Steep, MemoryMarshal.Read<GraphNumbers>(kiln.Entities.GetBytes(horse, RiderLeans.Input)!).Get(HorseSprings.Slope)!.Value, 3);
        Assert.NotNull(springs.Undone(horse));
        Assert.Equal(before, All(pegasus));
        Assert.Null(springs.Undone(pegasus));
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
