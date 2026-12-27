// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where one can hit a dragon: the code's table, the file the game reads and the slots of her body are made of the same numbers (art/dragon/targets.py).</summary>
public sealed class DragonTargetsTests
{
    private static JsonElement Read(params string[] at) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. at])), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement;

    /// <summary>What a player's own game cooks and what the package holds hang things on her by the graph: a slot it doesn't know, and a target stays behind on the ground.</summary>
    [Fact]
    public void TheCookedGraphKnowsEverySlot()
    {
        var slots = Read("blocks", "dragon.bodies.json").GetProperty("bodies").GetProperty("dragon-a-body").GetProperty("slots");
        var graph = Read("assets", "cooked", "dragon-moves.dragon-a-body.graph.json");
        Assert.True(JsonElement.DeepEquals(slots, graph.GetProperty("slotJoints")), "cook the dragon again: its slots are others now");
        // Kiln goes by the joints' numbers: with one of them missing it makes no dragon at all.
        Assert.Equal(slots.EnumerateObject().Select(s => s.Name).Order(), graph.GetProperty("slots").EnumerateObject().Select(s => s.Name).Order());
        Assert.Distinct(graph.GetProperty("slots").EnumerateObject().Select(s => s.Value.GetInt32()));
    }

    [Fact]
    public void EachTargetHasASlotOfItsOwnOnItsJoint()
    {
        var slots = Read("blocks", "dragon.bodies.json").GetProperty("bodies").EnumerateObject().Single().Value.GetProperty("slots");
        Assert.All(DragonTargets.All, t => Assert.Equal(t.Joint, slots.GetProperty(t.Slot).GetString()));
        Assert.Equal(DragonTargets.All.Length, DragonTargets.All.Select(t => t.Slot).Distinct().Count());
        Assert.Equal(DragonTargets.All.Length, DragonTargets.All.Select(t => t.Template).Distinct().Count());
        // The seat of who rides her and the mouth her fire comes from.
        Assert.Equal(("neck_005", "mouth_fire"), (slots.GetProperty("Generic00").GetString(), slots.GetProperty("Generic01").GetString()));
    }

    [Fact]
    public void TheGameReadsTheSameBoxes()
    {
        var made = Read("content", "dragon-targets.json").GetProperty("templates").GetProperty("add").EnumerateArray().ToDictionary(t => t.GetProperty("guid").GetGuid());
        Assert.Equal(DragonTargets.All.Length, made.Count);
        Assert.Equal(made.Count, made.Values.Select(t => t.GetProperty("fields").GetProperty("ColliderResourceComponent.colliders[0].joltObjects[0].hash.value").GetUInt32()).Distinct().Count());
        foreach (var target in DragonTargets.All)
        {
            var template = made[target.Template];
            Assert.Equal("kiln-warhorse.dragon-target." + target.Joint, template.GetProperty("name").GetString());
            var fields = template.GetProperty("fields");
            Vector3 Three(string of) => new([.. new[] { "x", "y", "z" }.Select(a => fields.GetProperty($"{of}.{a}").GetSingle())]);
            // The first of them is the capsule the game's own has.
            Assert.Equal(target.Boxes.Length + 1, template.GetProperty("growArrays").GetProperty("ColliderResourceComponent.colliders[0].dataArray").GetProperty("count").GetInt32());
            for (var i = 0; i < target.Boxes.Length; i++)
            {
                var one = $"ColliderResourceComponent.colliders[0].dataArray[{i + 1}]";
                Assert.True(Vector3.Distance(target.Boxes[i].Middle, Three(one + ".offset")) < .001f, target.Joint);
                Assert.True(Vector3.Distance(target.Boxes[i].Half, Three(one + ".shape.halfSize")) < .001f, target.Joint);
            }
        }
    }

    /// <summary>Tab goes from one part of her to the next: the game's own lockable part of a boss, with the marker and the aim in the middle of the part and not on its joint.</summary>
    [Fact]
    public void TabLocksOnHeadThroatBreastWingsThighsAndTail()
    {
        string[] locks = ["head", "neck_011", "spine_004", "wing_forearm_L", "wing_forearm_R", "thigh_L", "thigh_R", "tail_008"];
        var made = Read("content", "dragon-targets.json").GetProperty("templates").GetProperty("add").EnumerateArray().ToDictionary(t => t.GetProperty("guid").GetGuid());
        foreach (var target in DragonTargets.All)
        {
            var template = made[target.Template];
            var (copies, fields) = (template.GetProperty("copyComponents"), template.GetProperty("fields"));
            var locked = locks.Contains(target.Joint);
            Assert.Equal(locked, copies.TryGetProperty("HardLockTarget", out _));
            Assert.Equal(locked, fields.TryGetProperty("ServerTarget.hardLockTarget", out var hard) && hard.GetBoolean());
            if (!locked) continue;
            // Without the first two the game doesn't look at it, without the third the marker and the aim are the joint.
            Assert.All(new[] { "PlayerCombatTarget", "TargetingTransform", "UiOffsets" }, c => Assert.True(copies.TryGetProperty(c, out _), c));
            Assert.Equal("VeryHigh", fields.GetProperty("ServerTarget.targetImportance").GetString());
            Assert.True(fields.GetProperty("ServerTarget.iterateHierarchyForLoS").GetBoolean());
            foreach (var of in new[] { "TargetingTransform.offset.localOffset", "UiOffsets.healthBarOffset.localOffset" })
                Assert.True(Vector3.Distance(target.Boxes[0].Middle, new([.. new[] { "x", "y", "z" }.Select(a => fields.GetProperty($"{of}.{a}").GetSingle())])) < .001f, target.Joint);
        }
        Assert.Equal(locks.Length, DragonTargets.All.Count(t => locks.Contains(t.Joint)));
    }

    private static (Vector3, Quaternion)?[] Only(params (string Joint, Vector3 At, Quaternion Turn)[] there) =>
        [.. DragonTargets.All.Select(t => there.Where(o => o.Joint == t.Joint).Select(o => ((Vector3, Quaternion)?)(o.At, o.Turn)).FirstOrDefault())];

    /// <summary>One arrow is a third of a stroke with a sword: aiming has to be worth something.</summary>
    [Fact]
    public void HerHeadAndHerThroatAreWorthAimingAt()
    {
        double Counts(string joint) => DragonTargets.All.Single(t => t.Joint == joint).Counts;
        Assert.Equal((2.5, 2), (Counts("head"), Counts("neck_011")));
        Assert.All(DragonTargets.All.Where(t => t.Joint is not ("head" or "neck_011")), t => Assert.InRange(t.Counts, .5, 1));
    }

    [Fact]
    public void AHitStruckTheTargetItIsNearestTo()
    {
        var quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        var tail = DragonTargets.All.Single(t => t.Joint == "tail_015").Boxes[0];
        // Just inside the tip of the tail, along the box's long side; turned by a quarter that place is beside it.
        var tip = tail.Middle with { X = tail.Middle.X - tail.Half.X + .05f };
        Assert.Equal("tail_015", DragonTargets.Struck(Only(("tail_015", -tip, Quaternion.Identity)))?.Joint);
        Assert.Equal("tail_015", DragonTargets.Struck(Only(("tail_015", -Vector3.Transform(tip, quarter), quarter)))?.Joint);
        Assert.Null(DragonTargets.Struck(Only(("tail_015", -tip, quarter))));
        // Within reach of both: the nearer one. Neither there: her trunk.
        Assert.Equal("head", DragonTargets.Struck(Only(("tail_015", -tip with { Y = -.7f }, Quaternion.Identity), ("head", Vector3.Zero, Quaternion.Identity)))?.Joint);
        Assert.Null(DragonTargets.Struck(Only()));
    }
}
