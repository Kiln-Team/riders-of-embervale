// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class FinishSpearTests
{
    private static readonly string Root = AssetAndProjectTests.RepoRoot;
    private static JsonElement Read(string file) => JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, file))).RootElement;
    private readonly DragonFilesTests.Skeleton _clips = new(Path.Combine(Root, "models/finish/spear-clips.glb"));

    private (Vector3 Tip, Vector3 End) Shaft(double t, string clip = "acts")
    {
        var at = _clips.Places(clip, t + 0.00001);
        return (at["spear"] with { X = -at["spear"].X }, at["end"] with { X = -at["end"].X });
    }

    [Fact]
    public void KilnMakesTheSameRightHandTemplateAsForTheHorn()
    {
        var horn = Read("blocks/items.json").GetProperty("abilities").GetProperty("war-horn").GetProperty("item");
        var item = Read("blocks/finish-spear.items.json").GetProperty("items").GetProperty(LiveSpear.Hand);
        Assert.Equal(horn.GetProperty("visual").GetProperty("vfx").GetString(), item.GetProperty("visual").GetProperty("vfx").GetString());
        Assert.True(JsonElement.DeepEquals(horn.GetProperty("tweak"), item.GetProperty("tweak")));
        Assert.False(item.TryGetProperty("recipe", out _));
        const string name = "models/finish/spear_hand";
        var model = item.GetProperty("visual").GetProperty("model").GetGuid();
        Assert.Equal(HorseModels.IdOf(name), model);
        var step = Read("assets/cook.json").GetProperty("steps").EnumerateArray().Single(s => s.TryGetProperty("name", out var n) && n.GetString() == name);
        Assert.False(step.TryGetProperty("skeleton", out _));
        Assert.Equal(3, step.GetProperty("lods").GetArrayLength());
        var assets = Read("assets/assets.json").GetProperty("entries").EnumerateArray().ToArray();
        var served = assets.Single(e => e.GetProperty("file").GetString() == "cooked/models_finish_spear_hand.bin");
        Assert.Equal(model, served.GetProperty("guid").GetGuid());
        Assert.Contains(assets, e => e.GetProperty("file").GetString() == served.GetProperty("patch")[0].GetProperty("blob").GetString());
    }

    // HandR (joint 94) in the player's clip at frame 266, in the seat's axes, before any terrain correction.
    internal static (Vector3 Tip, Vector3 End) HeldAtBlow(AttachmentOffset seat)
    {
        Vector3 slot = new(0.975598f, 1.773879f, 0.796030f);
        Vector3 right = new(0.335648f, -0.020888f, -0.941756f), up = new(-0.316974f, 0.938949f, -0.133798f), ahead = new(0.887056f, 0.343421f, 0.308535f);
        var fist = slot + right * SpearSeen.Grip.X + up * SpearSeen.Grip.Y + ahead * SpearSeen.Grip.Z;
        Vector3 At(float y) => seat.Position + Vector3.Transform(fist + y * up, seat.Orientation);
        return (At(-1.05f), At(1.05f));
    }

    [Theory, InlineData(""), InlineData("_lod1"), InlineData("_lod2"), InlineData("_lod3")]
    public void TheRigidModelIsCentredOnTheClosedFist(string lod)
    {
        var hand = new ModelFilesTests.Glb($"finish/spear_hand{lod}.glb");
        var neck = new ModelFilesTests.Glb($"finish/spear{lod}.glb");
        var held = Assert.Single(hand.Primitives());
        var stuck = Assert.Single(neck.Primitives());
        Assert.Equal(held.Indices, stuck.Indices);
        Assert.Equal(held.Material, stuck.Material);
        Assert.Equal(["root", "spear", "end"], neck.Joints);
        var bind = neck.Bind(1);
        var rest = Shaft(0, "sticks");
        Assert.InRange(Vector3.Distance(bind.Translation, rest.Tip with { X = -rest.Tip.X }), 0, 0.001f);
        Assert.InRange(Vector3.Distance(neck.Bind(2).Translation, rest.End with { X = -rest.End.X }), 0, 0.001f);

        // Undo the neck bind and turn the blade into HandR. Every vertex must be on the same shaft in the same grip.
        Assert.True(Matrix4x4.Invert(bind, out var local));
        var turn = Matrix4x4.CreateRotationY(159 * MathF.PI / 180);
        var centre = SpearSeen.Grip with { X = -SpearSeen.Grip.X };
        Assert.Equal(held.Positions.Length, stuck.Positions.Length);
        var worst = held.Positions.Zip(stuck.Positions, (h, n) =>
            Vector3.Distance(h, Vector3.Transform(n, local * turn) + centre - Vector3.UnitY * 1.05f)).Max();
        Assert.InRange(worst, 0, 0.00005f);
        Assert.InRange(held.Positions.Min(v => v.Y), centre.Y - 1.0501f, centre.Y - 1.0499f);
        Assert.InRange(held.Positions.Max(v => v.Y), centre.Y + 1.0499f, centre.Y + 1.0501f);
    }

    [Fact]
    public void TheNeckWaitsAtTheHitAndTakesTheShaftAtFullSize()
    {
        Assert.Equal(new AttachmentOffset(Vector3.Zero, Quaternion.Identity), LiveSpear.Root);
        var (tip, end) = Shaft(0);
        var (x, looks) = FinishWay.To;
        var held = HeldAtBlow(new(new(x.X, 0, x.Y), ClimbWay.Turn(looks)));
        Assert.InRange(Vector3.Distance(held.Tip, tip), 0, 0.002f);
        Assert.InRange(Vector3.Distance(held.End, end), 0, 0.002f);
        foreach (var t in new[] { 0d, 1d })
        {
            var waiting = Shaft(t, "waits");
            Assert.InRange(Vector3.Distance(waiting.Tip, tip), 0, 0.001f);
            Assert.InRange(Vector3.Distance(waiting.End, tip), 0.002f, 0.003f);
        }
    }

    [Fact]
    public void TheNeckFollowsTheChainsAndStaysWithTheBody()
    {
        JsonElement Tune(string kind) => Read($"blocks/{kind}.creatures.json").GetProperty("creatures").GetProperty(kind).GetProperty("ai").GetProperty("tune");
        Assert.True(JsonElement.DeepEquals(Tune(HarpoonBonds.Kind), Tune(LiveSpear.Kind)));
        var box = Read("blocks/finish-spear.bodies.json").GetProperty("bodies").GetProperty("finish-spear-body").GetProperty("visualBounds");
        var model = Read("assets/cook.json").GetProperty("steps").EnumerateArray().Single(s => s.TryGetProperty("name", out var n) && n.GetString() == "models/finish/spear");
        Assert.True(JsonElement.DeepEquals(box, model.GetProperty("bounds")));
        Vector3 Corner(JsonElement p) => new(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
        var (lo, hi) = (Corner(box.GetProperty("min")) + new Vector3(0.15f), Corner(box.GetProperty("max")) - new Vector3(0.15f));
        for (var i = 0; i <= 280; i++)
        {
            var (tip, end) = Shaft(i / 60.0);
            Assert.Equal(tip, Vector3.Clamp(tip, lo, hi));
            Assert.Equal(end, Vector3.Clamp(end, lo, hi));
            Assert.InRange(Vector3.Distance(tip, end), 2.099f, 2.101f);
        }
        var last = Shaft(FinishTimes.Ends - FinishTimes.Blow);
        Assert.InRange(Vector3.Distance(last.Tip, new(-1.095f, 0.716f, 4.657f)), 0, 0.002f);
        foreach (var t in new[] { 0d, 1d })
        {
            var stays = Shaft(t, "sticks");
            Assert.InRange(Vector3.Distance(last.Tip, stays.Tip), 0, 0.001f);
            Assert.InRange(Vector3.Distance(last.End, stays.End), 0, 0.001f);
        }
    }
}
