// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The legendary armours' effects and sounds: art/armour/l*.effects.json against <see cref="ArmorRows"/>, blocks/legend-l*.vfx.json and the cues of assets/cook.json.</summary>
public sealed class ArmorLegendRowsTests
{
    private static readonly string Root = AssetAndProjectTests.RepoRoot;
    private static readonly JsonDocumentOptions Lines = new() { CommentHandling = JsonCommentHandling.Skip };
    private static readonly JsonElement[] Files = [.. Directory.GetFiles(Path.Combine(Root, "art", "armour"), "l*.effects.json").Order().Select(Read)];
    private static readonly Dictionary<string, JsonElement> Blocks = Directory.GetFiles(Path.Combine(Root, "blocks"), "legend-*.vfx.json").Order()
        .SelectMany(f => Read(f).GetProperty("vfx").EnumerateObject()).ToDictionary(p => p.Name, p => p.Value);
    private static readonly string[] Runs = ["worn", "breath", "gait", "speed", "flying"], Heard = ["step", "beat", "kick", "rear"];
    private static readonly Dictionary<string, ArmorMoment> Moments = new()
    {
        ["step"] = ArmorMoment.Step, ["beat"] = ArmorMoment.Beat, ["kick"] = ArmorMoment.Kick, ["rear"] = ArmorMoment.Rear, ["arrive"] = ArmorMoment.Arrive, ["leave"] = ArmorMoment.Leave,
        ["mount"] = ArmorMoment.Mount, ["land"] = ArmorMoment.Land, ["stop"] = ArmorMoment.Stop, ["downed"] = ArmorMoment.Down, ["revived"] = ArmorMoment.Up,
    };
    /// <summary>blocks/bodies.json and blocks/pegasus.bodies.json.</summary>
    private static readonly Dictionary<Slot, string> Joints = new()
    {
        [Slot.Head] = "skull", [Slot.Chest] = "chest", [Slot.Pelvis] = "spine_002",
        [Slot.Generic02] = "wing_hand_L", [Slot.Generic03] = "wing_hand_R", [Slot.Generic04] = "wing_primary08_tip_L", [Slot.Generic05] = "wing_primary08_tip_R",
    };

    private static JsonElement Read(string path) => JsonDocument.Parse(File.ReadAllText(path), Lines).RootElement;
    private static string Text(JsonElement of, string name) => of.GetProperty(name).GetString()!;
    private static double Number(JsonElement of, string name, double otherwise = 0) => of.TryGetProperty(name, out var value) ? value.GetDouble() : otherwise;
    private static JsonElement[] Parts(string look) => Blocks[look].TryGetProperty("particles", out var parts) ? [.. parts.EnumerateArray()] : [];

    private static Quaternion InTheGame(string model, string joint)
    {
        var glb = new ModelFilesTests.Glb(model);
        Assert.True(Matrix4x4.Decompose(glb.Bind(Array.IndexOf(glb.Joints, joint)), out _, out var turn, out _));
        return new(turn.X, -turn.Y, -turn.Z, turn.W);
    }

    private static Slot?[] Places(string at) => at switch
    {
        "ground" or "feet" => [null],
        "wing_hands" => [Slot.Generic02, Slot.Generic03],
        "wing_tips" => [Slot.Generic04, Slot.Generic05],
        _ => [Enum.Parse<Slot>(at)],
    };

    [Fact]
    public void TheSlotsOfTheWingsAreTheWings()
    {
        var bodies = File.ReadAllText(Path.Combine(Root, "blocks", "pegasus.bodies.json"));
        foreach (var (slot, joint) in Joints.Where(j => j.Key >= Slot.Generic02)) Assert.Matches($"\"{slot}\"\\s*:\\s*(\\{{[^}}]*)?\"{joint}\"", bodies);
    }

    /// <summary>The way back from the tables: every effect of every file, in its order, at its moment and in its place, on the horse and on the pegasus.</summary>
    [Fact]
    public void EveryEffectIsWhenAndWhereItsFileSays()
    {
        var (runs, heard, told) = (new Queue<ArmorRow>(ArmorRows.Made.Where(r => r.Armor[0] == 'l')), new Queue<ArmorOnce>(ArmorRows.Heard), new Queue<ArmorOnce>(ArmorRows.Told));
        foreach (var file in Files)
            foreach (var one in file.GetProperty("effects").EnumerateArray())
                foreach (var at in Places(Text(one, "at")))
                {
                    var (armor, look, when) = (Text(file, "armour"), Text(one, "vfx"), Text(one, "when"));
                    Vector3 place;
                    Quaternion turn;
                    if (Runs.Contains(when))
                    {
                        var row = runs.Dequeue();
                        Assert.Equal((armor, look, at ?? Slot.Root), (row.Armor, row.Look, row.At));
                        Assert.Equal(at >= Slot.Generic02 ? true : null, row.Wings);
                        Assert.Equal(when == "flying" ? true : at is null ? false : null, row.Air);
                        if (when is "speed" or "flying") Assert.Equal((Number(one, "from"), Number(one, "full")), row.Speed);
                        if (when == "breath") Assert.Equal((Number(one, "up"), Number(one, "down"), Number(one, "from")), (row.Breath!.Up, row.Breath.Down, row.Breath.From));
                        Assert.Equal(one.TryGetProperty("drives", out var drives) ? Enum.Parse<Drives>(drives.GetString()!, true) : Drives.Brightness, row.Drives);
                        (place, turn) = (row.Place, row.Turn);
                    }
                    else
                    {
                        var row = (Heard.Contains(when) ? heard : told).Dequeue();
                        Assert.Equal((armor, look, at, Moments[when]), (row.Armor, row.Look, row.At, row.When));
                        Assert.Equal(Number(one, "size", 1), row.Size);
                        Assert.Equal(when == "step" ? Enum.Parse<HorseGait>(one.TryGetProperty("from", out var from) ? from.GetString()! : "walk", true) : default, row.From);
                        (place, turn) = (row.Place, row.Turn);
                    }
                    var offset = one.TryGetProperty("offset", out var by) ? by.EnumerateArray().Select(v => (float)v.GetDouble()).ToArray() : [0, 0, 0];
                    var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(Number(one, "yaw") * Math.PI / 180)) *
                        Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-Number(one, "pitch") * Math.PI / 180));
                    foreach (var model in at is null ? [""] : at >= Slot.Generic02 ? ["pegasus.glb"] : new[] { "warhorse.glb", "pegasus.glb" })
                    {
                        var joint = at is { } slot ? InTheGame(model, Joints[slot]) : Quaternion.Identity;
                        Assert.InRange(Vector3.Distance(Vector3.Transform(place, joint), new(-offset[0], offset[1], offset[2])), 0, 0.001f);
                        Assert.Equal(1, Math.Abs(Quaternion.Dot(joint * turn, turned)), 1e-4);
                    }
                }
        Assert.Equal((0, 0, 0), (runs.Count, heard.Count, told.Count));
    }

    [Fact]
    public void RowsAndBlocksKnowTheSameEffectsAndTheirFilesAreThere()
    {
        string[] shown = [.. ArmorRows.Made.Where(r => r.Armor[0] == 'l').Select(r => r.Look), .. ArmorRows.Heard.Concat(ArmorRows.Told).Select(r => r.Look)];
        Assert.Equal(Blocks.Keys.Order(), shown.Distinct().Order());
        Assert.All(ArmorRows.Heard.Concat(ArmorRows.Told), r => Assert.NotNull(HorseArmors.Find(r.Armor)));
        foreach (var part in Blocks.Keys.SelectMany(Parts))
        {
            if (part.TryGetProperty("texture", out _)) Assert.True(File.Exists(Path.Combine(Root, Text(part, "texture"))), Text(part, "texture"));
            if (part.TryGetProperty("shader", out var shader)) Assert.True(File.Exists(Path.Combine(Root, Text(shader, "file"))), Text(shader, "file"));
        }
    }

    /// <summary>
    /// A particle stays in the world where it was born. One that is a glow on a piece of the armour, and doesn't fly off it, would hang in the air behind
    /// a horse that goes: it has to be held (shaders/held.hlsl). And nothing else may be: prints, the circles on the ground, fog, embers and what trails
    /// from a horse stay behind. A light needs none of it, for Kiln puts it where its effect is at every step. The craftable armours count as well.
    /// </summary>
    [Fact]
    public void AGlowOnTheArmourGoesWithItAndNothingElseDoes()
    {
        var blocks = Blocks.Concat(Read(Path.Combine(Root, "blocks", "armor.vfx.json")).GetProperty("vfx").EnumerateObject().ToDictionary(p => p.Name, p => p.Value)).ToDictionary();
        string[] carried = [.. ArmorRows.Made.Where(r => r.At != Slot.Root).Select(r => r.Look), .. ArmorRows.Heard.Concat(ArmorRows.Told).Where(r => r.At is not null).Select(r => r.Look)];
        string[] ground = [.. ArmorRows.Made.Where(r => r.At == Slot.Root).Select(r => r.Look), .. ArmorRows.Heard.Concat(ArmorRows.Told).Where(r => r.At is null).Select(r => r.Look)];
        Assert.Empty(carried.Intersect(ground));
        var (still, held) = (new SortedSet<string>(), new SortedSet<string>());
        foreach (var (look, block) in blocks)
            foreach (var part in block.TryGetProperty("particles", out var parts) ? parts.EnumerateArray().ToArray() : [])
            {
                var lies = part.TryGetProperty("faceCamera", out var faces) && !faces.GetBoolean();
                var stands = part.GetProperty("speed") is { ValueKind: JsonValueKind.Number } speed && speed.GetDouble() == 0 && !part.TryGetProperty("shape", out _);
                if (carried.Contains(look) && Number(part, "burst") > 0 && stands && !lies) still.Add(look);
                if (part.TryGetProperty("shader", out var shader) && Text(shader, "file") == "shaders/build/held.spv") held.Add(look);
            }
        Assert.Equal(still, held);
        Assert.Equal(["l1-flank", "l1-flare", "l1-heart", "l4-breath", "l4-flare"], held);
        // It lives on where it was when its effect is stopped, unless somebody counted for it. What is seen once is over by itself.
        Assert.All(ArmorRows.Made, r => Assert.True(r.Held == held.Contains(r.Look), r.Look));
    }

    /// <summary>What is seen once ends, all of it, and by then the game has taken it away.</summary>
    [Fact]
    public void WhatIsSeenOnceEnds()
    {
        static double Most(JsonElement of, string name) => !of.TryGetProperty(name, out var v) ? 0 : v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Max(e => e.GetDouble()) : v.GetDouble();
        Assert.All(ArmorRows.Heard.Concat(ArmorRows.Told), row =>
        {
            Assert.InRange(row.Seconds, 0.1, 6);
            foreach (var part in Parts(row.Look))
            {
                Assert.False(part.TryGetProperty("loop", out var loops) && loops.GetBoolean(), row.Look);
                Assert.True(Most(part, "rate") == 0 || Most(part, "duration") > 0, row.Look);
                Assert.True(Most(part, "delay") + Most(part, "duration") + Most(part, "lifetime") <= row.Seconds + 1e-6, row.Look);
            }
            if (Blocks[row.Look].TryGetProperty("light", out var light)) Assert.InRange(light.GetProperty("lifetime").GetDouble(), 0, row.Seconds);
        });
    }

    /// <summary>Every sound of the files is in a table and has its cue, of the game's own recordings and with the file's numbers.</summary>
    [Fact]
    public void EverySoundHasItsCue()
    {
        var cues = Read(Path.Combine(Root, "assets", "cook.json")).GetProperty("steps").EnumerateArray()
            .Where(s => s.TryGetProperty("op", out var op) && op.GetString() == "cue").ToDictionary(s => Text(s, "name"));
        string[] tables = [.. ArmorRows.HeardSounds.Select(s => s.Cue), .. ArmorRows.ToldSounds.Select(s => s.Cue), .. ArmorRows.Instead.Select(s => s.Cue), .. ArmorRows.Loops.Select(s => s.Cue)];
        JsonElement[] sounds = [.. Files.SelectMany(f => f.GetProperty("sounds").EnumerateArray())];
        Assert.Equal(sounds.Select(s => Text(s, "cue")).Order(), tables.Order());
        foreach (var sound in sounds)
        {
            var cue = cues[Text(sound, "cue")];
            Assert.Equal(sound.GetProperty("game").EnumerateArray().Select(g => g.GetString()).Order(), cue.GetProperty("sounds").EnumerateArray().Select(g => g.GetString()).Order());
            Assert.Equal((Number(sound, "volume"), Number(sound, "pitch", 1), Number(sound, "vary")), (Number(cue, "volume"), Number(cue, "pitch"), Number(cue, "pitchRandomness")));
            var loops = sound.TryGetProperty("loop", out var goes) && goes.GetBoolean();
            Assert.Equal(loops, cue.TryGetProperty("loop", out var on) && on.GetBoolean());
            if (!loops) Assert.Equal((Number(sound, "near"), Number(sound, "far")), (Number(cue.GetProperty("positional"), "min"), Number(cue.GetProperty("positional"), "max")));
        }
    }
}
