// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The rows of the armours' effects (art/armour/*.effects.json, src/Effects/ArmorRows.Made.cs) and their blocks (blocks/armor.vfx.json).</summary>
public sealed class ArmorRowsTests
{
    private static readonly string Root = AssetAndProjectTests.RepoRoot;
    private static readonly JsonDocumentOptions Lines = new() { CommentHandling = JsonCommentHandling.Skip };
    private static readonly Dictionary<string, JsonElement> Blocks =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "armor.vfx.json")), Lines).RootElement.GetProperty("vfx").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
    private static readonly string[] Files = [.. Directory.GetFiles(Path.Combine(Root, "art", "armour"), "t*.effects.json").Order()];

    /// <summary>Which joint each place is (blocks/bodies.json).</summary>
    private static readonly Dictionary<Slot, string> Joints = new() { [Slot.Head] = "skull", [Slot.Chest] = "chest", [Slot.Pelvis] = "spine_002" };

    private static JsonElement[] Parts(string look) => Blocks[look].TryGetProperty("particles", out var parts) ? [.. parts.EnumerateArray()] : [];
    private static double Most(JsonElement of, string name) =>
        of.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Max(v => v.GetDouble()) : value.GetDouble() : 0;
    internal static double RateOf(string look) => Parts(look).Sum(p => Most(p, "rate"));

    /// <summary>How a joint stands in the game while the horse stands: right, up and ahead. A model has left where the game has right.</summary>
    private static Quaternion InTheGame(string model, string joint)
    {
        var glb = new ModelFilesTests.Glb(model);
        Assert.True(Matrix4x4.Decompose(glb.Bind(Array.IndexOf(glb.Joints, joint)), out _, out var turn, out _));
        return new(turn.X, -turn.Y, -turn.Z, turn.W);
    }

    /// <summary>
    /// The turns above against what the game itself said of its first horse (a player's log of December 22, build 10): where the up of each place
    /// points. The feet tell left from right.
    /// </summary>
    [Theory]
    [InlineData("skull", -0.01, -0.62, 0.78)]
    [InlineData("chest", 0.00, -1.00, 0.05)]
    [InlineData("spine_002", 0.00, -0.32, 0.95)]
    [InlineData("f_hoof_L", -0.43, -0.62, 0.65)]
    [InlineData("r_hoof_R", 0.19, -0.65, 0.73)]
    [InlineData("nose_L", -0.67, 0.09, 0.73)]
    public void TheJointsStandInTheGameAsTheModelSays(string joint, float right, float up, float ahead)
    {
        var told = Vector3.Transform(Vector3.UnitY, InTheGame("warhorse.glb", joint));
        Assert.InRange(Vector3.Distance(told, new(right, up, ahead)), 0, 0.04f);
    }

    /// <summary>The way back from the table: each row is where its file says, on the horse and on the one with wings, and left is left.</summary>
    [Fact]
    public void EveryRowIsWhereItsFileSays()
    {
        // The legendary ones have tests of their own (ArmorLegendRowsTests).
        var made = ArmorRows.Made.Where(r => r.Armor[0] == 't').ToList();
        foreach (var file in Files)
        {
            var doc = JsonDocument.Parse(File.ReadAllText(file), Lines).RootElement;
            foreach (var one in doc.GetProperty("effects").EnumerateArray())
            {
                var row = made[0];
                made.RemoveAt(0);
                Assert.Equal((doc.GetProperty("armour").GetString(), one.GetProperty("vfx").GetString(), one.GetProperty("at").GetString()), (row.Armor, row.Look, row.At.ToString()));
                bool? wings = one.TryGetProperty("only", out var only) ? only.GetString() == "pegasus" : null;
                Assert.Equal(wings, row.Wings);
                var offset = one.GetProperty("offset").EnumerateArray().Select(v => (float)v.GetDouble()).ToArray();
                double Degrees(string name) => one.TryGetProperty(name, out var by) ? by.GetDouble() * Math.PI / 180 : 0;
                // Yaw turns ahead to the right, then pitch lifts it.
                var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)Degrees("yaw")) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-Degrees("pitch"));
                foreach (var model in wings switch { true => ["pegasus.glb"], false => ["warhorse.glb"], _ => new[] { "warhorse.glb", "pegasus.glb" } })
                {
                    var joint = InTheGame(model, Joints[row.At]);
                    Assert.InRange(Vector3.Distance(Vector3.Transform(row.Place, joint), new(-offset[0], offset[1], offset[2])), 0, 0.001f);
                    Assert.Equal(1, Math.Abs(Quaternion.Dot(joint * row.Turn, turned)), 1e-4);
                }
            }
        }
        Assert.Empty(made);
    }

    /// <summary>The mist comes out of the horse's left shoulder to the left and a little ahead, and the light lies outside of its coat.</summary>
    [Theory]
    [InlineData("warhorse.glb", false, 0.52f)]
    [InlineData("pegasus.glb", true, 0.50f)]
    public void TheColdOfTheFifthComesOutOfItsLeftShoulder(string model, bool wings, float left)
    {
        var chest = InTheGame(model, "chest");
        var mist = ArmorRows.Made.Single(r => r.Look == "armor-mist" && r.Wings == wings);
        var way = Vector3.Transform(Vector3.UnitY, chest * mist.Turn);          // a cone opens along an effect's own up
        Assert.InRange(way.X, -0.95f, -0.85f);
        Assert.InRange(way.Y, -0.01f, 0.01f);
        Assert.InRange(way.Z, 0.35f, 0.5f);
        Assert.InRange(Vector3.Transform(ArmorRows.Made.Single(r => r.Look == "armor-glow-near" && r.Wings == wings).Place, chest).X, -left - 0.01f, -left + 0.01f);
    }

    /// <summary>
    /// What an armour gives off comes out of it on both animals: no effect begins farther than a hand's breadth from the armour as it lies on that
    /// one. The claw and the flames of the pegasus lie elsewhere, so the horse's places would be beside them there.
    /// </summary>
    [Fact]
    public void WhatAnArmourGivesOffComesOutOfIt()
    {
        const float hand = 0.06f;
        var beside = new List<string>();
        foreach (var row in ArmorRows.Made.Where(r => r.Armor[0] == 't'))
            foreach (var wings in new[] { false, true })
            {
                var far = FromItsArmour(row, wings);
                if ((row.Wings ?? wings) == wings && far > hand) beside.Add($"{row.Look} of {row.Armor} {(wings ? "on the pegasus" : "on the horse")}: {far:0.000} m");
            }
        Assert.True(beside.Count == 0, string.Join("; ", beside));
        Assert.All(ArmorRows.Made.Where(r => r is { Look: "armor-embers" or "armor-glow-near", Wings: false }), r => Assert.True(FromItsArmour(r, wings: true) > hand));
    }

    /// <summary>Metres from where an effect begins to the nearest point of its armour, as that is made for this animal.</summary>
    private static float FromItsArmour(ArmorRow row, bool wings)
    {
        var model = $"armour/{row.Armor}{(wings ? "_pegasus" : "")}.glb";
        var glb = new ModelFilesTests.Glb(model);
        // The tables have right where a model has left.
        var place = Vector3.Transform(row.Place, InTheGame(model, Joints[row.At])) * new Vector3(-1, 1, 1) + glb.Bind(Array.IndexOf(glb.Joints, Joints[row.At])).Translation;
        // Out of a box particles come to both sides of the horse, as far out as the shader's first constant says.
        var boxes = Parts(row.Look).Where(p => p.GetProperty("shape").TryGetProperty("box", out _)).Select(p => (Out: (float)p.GetProperty("shader").GetProperty("constants")[0].GetDouble(),
            Half: p.GetProperty("shape").GetProperty("box").EnumerateArray().Select(v => (float)v.GetDouble() / 2).ToArray())).Distinct().DefaultIfEmpty((0, [0, 0, 0])).ToArray();
        return glb.Primitives().Where(p => p.Material.StartsWith("AR_", StringComparison.Ordinal)).SelectMany(p => p.Positions).Min(v => boxes.Min(b =>
        {
            var off = Vector3.Abs(v - place);
            return Vector3.Max(Vector3.Zero, new Vector3(Math.Abs(off.X - b.Out), off.Y, off.Z) - new Vector3(b.Half[0], b.Half[1], b.Half[2])).Length();
        }));
    }

    /// <summary>Particles that start inside the horse stay there while it stands: a burst at a kick on the spot would never be seen.</summary>
    [Fact]
    public void WhatFliesOffAHorseStartsOutsideOfIt()
    {
        var inside = new List<string>();
        foreach (var row in ArmorRows.Made.Where(r => r.Armor[0] == 't'))
            foreach (var model in row.Wings switch { true => ["pegasus.glb"], false => ["warhorse.glb"], _ => new[] { "warhorse.glb", "pegasus.glb" } })
            {
                var glb = new ModelFilesTests.Glb(model);
                // A pegasus holds its wings anywhere but where the model has them.
                var skin = glb.Primitives().Where(p => p.Material != "WH_Feather").SelectMany(p => p.Positions).ToArray();
                var place = Vector3.Transform(row.Place, InTheGame(model, Joints[row.At])) + glb.Bind(Array.IndexOf(glb.Joints, Joints[row.At])).Translation;
                foreach (var part in Parts(row.Look).Where(p => p.GetProperty("shape").TryGetProperty("box", out _)))
                {
                    var box = part.GetProperty("shape").GetProperty("box").EnumerateArray().Select(v => v.GetDouble()).ToArray();
                    var nearest = part.GetProperty("shader").GetProperty("constants")[0].GetDouble() - box[0] / 2;
                    var wide = skin.Where(v => Math.Abs(v.Y - place.Y) <= box[1] / 2 && Math.Abs(v.Z - place.Z) <= box[2] / 2).Select(v => Math.Abs(v.X)).DefaultIfEmpty(-9).Max();
                    if (nearest < wide) inside.Add($"{row.Look} on {model}: from {nearest:0.00} m out, the horse is {wide:0.00} m wide there");
                }
            }
        Assert.True(inside.Count == 0, string.Join("; ", inside.Distinct()));
    }

    [Fact]
    public void CodeRowsAndBlocksKnowTheSameEffects()
    {
        Assert.Equal(Blocks.Keys.Order(), HorseLooks.OnArmors.Order());
        Assert.Equal(Blocks.Keys.Order(), ArmorRows.Made.Where(r => r.Armor[0] == 't').Select(r => r.Look).Distinct().Order());
        Assert.All(ArmorRows.Made, r => Assert.NotNull(HorseArmors.Find(r.Armor)));
        Assert.Empty(HorseLooks.OnArmors.Intersect([.. HorseLooks.OnClips, .. HorseLooks.FromMoments, .. HorseLooks.OnScreens]));
    }

    [Fact]
    public void TexturesAndShadersAreInTheRepository()
    {
        foreach (var part in Blocks.Keys.SelectMany(Parts))
        {
            Assert.True(File.Exists(Path.Combine(Root, part.GetProperty("texture").GetString()!)), part.GetProperty("texture").GetString());
            if (part.TryGetProperty("shader", out var shader)) Assert.True(File.Exists(Path.Combine(Root, shader.GetProperty("file").GetString()!)), "shaders/build");
        }
    }

    /// <summary>As for the horse's other effects (VfxBlockTests): lit, or glowing alike by day and by night, and no stronger than those.</summary>
    [Fact]
    public void EverythingTakesTheLightOfTheWorldOrGlowsAlikeByDayAndNight()
    {
        foreach (var part in Blocks.Keys.SelectMany(Parts))
        {
            var lit = part.TryGetProperty("lit", out var takes) && takes.GetBoolean();
            Assert.True(lit != (Most(part, "emissive") == 1));
            if (!lit) Assert.InRange(Most(part, "intensity"), 0.5, 4);
        }
    }

    /// <summary>What the legendary armours keep to as well: 60 particles alive on a horse that stands, 200 at a gallop, two lights, none of them far.</summary>
    [Fact]
    public void AHorseInArmourCostsLittle()
    {
        foreach (var armor in ArmorRows.Made.Select(r => r.Armor).Distinct().Where(a => a[0] == 't'))
            foreach (var wings in new[] { false, true })
            {
                var rows = ArmorRows.Made.Where(r => r.Armor == armor && (r.Wings ?? wings) == wings).ToArray();
                double Alive(int gait) => rows.Sum(r => Parts(r.Look).Sum(p => Most(p, "rate") * Most(p, "lifetime")) * (r.Gaits?[gait] ?? 1));
                Assert.InRange(Alive(0), 0, 60);
                Assert.InRange(Alive(4), 0, 200);
                Assert.InRange(rows.Count(r => Blocks[r.Look].TryGetProperty("light", out _)), 0, 2);
            }
        foreach (var light in Blocks.Values.Where(b => b.TryGetProperty("light", out _)).Select(b => b.GetProperty("light")))
        {
            Assert.InRange(light.GetProperty("radius").GetDouble(), 0.5, 5);
            Assert.InRange(light.GetProperty("fog").GetDouble(), 0, 0.3);
            Assert.False(light.TryGetProperty("lifetime", out _), "it shines until it is ended");
            Assert.Equal(2, light.GetProperty("fadeOut").GetDouble());
        }
        foreach (var block in Blocks.Values)
        {
            var far = block.GetProperty("cullDistance").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            Assert.True(far[0] < far[1] && far[1] <= 60);
        }
    }

    /// <summary>Kiln keeps the room a block asks for, and leaves out what doesn't fit: so there is room for the longest lives, and for a burst.</summary>
    [Fact]
    public void ThereIsRoomForAllThatIsThrown()
    {
        foreach (var look in Blocks.Keys)
        {
            var burst = ArmorRows.Made.Where(r => r.Look == look).Max(r => r.Burst?.Count ?? 0);
            Assert.InRange(burst, 0, 16);
            foreach (var part in Parts(look))
            {
                var needs = Most(part, "rate") * (Most(part, "lifetime") + 2 * burst * ArmorShow.BurstSeconds);
                Assert.InRange(Most(part, "maxCount"), needs, needs + 5);
            }
        }
    }

    [Fact]
    public void OfTwentyFeathersOneIsPlainWhite()
    {
        var of = Parts("armor-feathers").ToDictionary(p => Path.GetFileNameWithoutExtension(p.GetProperty("texture").GetString()!), p => Most(p, "rate") / RateOf("armor-feathers"));
        Assert.Equal((0.40, 0.35, 0.20, 0.05), (of["feather-green"], of["feather-turquoise"], of["feather-coral"], of["feather-white"]), new Near());
    }

    private sealed class Near : IEqualityComparer<(double, double, double, double)>
    {
        public bool Equals((double, double, double, double) a, (double, double, double, double) b) =>
            Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) + Math.Abs(a.Item3 - b.Item3) + Math.Abs(a.Item4 - b.Item4) < 0.001;
        public int GetHashCode((double, double, double, double) of) => 0;
    }
}
