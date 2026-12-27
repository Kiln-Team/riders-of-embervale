// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What is seen and heard of a flyer comes from its file (parts.flies.marks): it names things that are there, and what it hasn't got it goes without.</summary>
public sealed class AirMarksTests
{
    private static AirMarks Marks => Mounts.Find("pegasus")!.Air!.Marks;

    private static JsonDocument Read(string folder, string file) => JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, folder, file)));

    /// <summary>For every animal in mounts/ that flies: the loader can't know these names, so a slip in one is caught here.</summary>
    [Fact]
    public void EveryEffectAndCueAFlyerNamesIsOneOfTheMods()
    {
        using var vfx = Read("blocks", "vfx.json");
        var effects = vfx.RootElement.GetProperty("vfx").EnumerateObject().Select(e => e.Name).ToHashSet();
        using var recipe = Read("assets", "cook.json");
        var cues = recipe.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "cue").Select(s => s.GetProperty("name").GetString()!).ToHashSet();

        Assert.Empty(Mounts.Faults);                        // one that was left out would pass unseen
        var flyers = Mounts.All.Where(mount => mount.Air is not null).ToArray();
        Assert.NotEmpty(flyers);
        foreach (var mount in flyers)
        {
            var marks = mount.Air!.Marks;
            foreach (var effect in marks.Once.Concat(marks.Running).Concat(marks.Ground?.Effects ?? []))
                Assert.True(effects.Contains(effect.Look), $"{mount.Key}: {effect.Look} is no effect of blocks/vfx.json");
            string?[] heard = [marks.Wind?.Rush, marks.Wind?.Roar, .. marks.Stroke, .. marks.Hushed];
            Assert.All(heard.OfType<string>(), cue => Assert.True(cues.Contains(cue), $"{mount.Key}: {cue} is no cue that is cooked"));
        }
    }

    /// <summary>The pegasus's file with something in its marks changed.</summary>
    private static string Changed(Action<JsonObject> change)
    {
        var file = JsonNode.Parse(Mounts.Files()["pegasus"])!;
        change(file["parts"]!["flies"]!["marks"]!.AsObject());
        return file.ToJsonString();
    }

    private sealed class Stage : IBurstPlayer, IAirDustStage
    {
        internal int Asked;
        public void Burst(AirEffect effect, EntityId animal, double speed, double count) => Asked++;
        public void Stroke(EntityId animal, IReadOnlyList<string> cues) => Asked++;
        public (GroundKind Kind, double? Y) Below(WorldPosition from, double down) => (GroundKind.Grass, 50);
        public void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count) => Asked++;
    }

    [Fact]
    public void AFlyerWithoutAnyOfThemFliesPastInSilence()
    {
        using var mute = Mounts.With("pegasus", Changed(marks =>
        {
            foreach (var name in new[] { "tips", "eye", "press", "flash", "loose", "breath", "rush", "vapour", "gust", "streak", "wind", "beats", "ground", "camera" }) marks[name] = false;
        }));
        Assert.Empty(Mounts.Faults);
        var marks = Marks;
        Assert.Empty(marks.Once);
        Assert.Empty(marks.Running);
        Assert.Empty(marks.Tips);
        Assert.Empty(marks.Stroke);
        Assert.Empty(marks.Hushed);
        Assert.Null(marks.Wind);
        Assert.Null(marks.Ground);
        Assert.All(Enum.GetValues<FlightFeel>(), feel => Assert.Null(marks.Camera(feel)));
        Assert.Equal((0, 0, 0, 0), (marks.Streaks(AirLook.Stoop, 45, 40, EffectsAmount.Full), marks.Rushes(AirLook.Glide, 45, 8, EffectsAmount.Full),
            marks.Vapours(AirLook.Stoop, 45, 8, EffectsAmount.Full), marks.Gusts(0.2, EffectsAmount.Full)));

        var stage = new Stage();
        var (bursts, dust, now) = (new AirBursts(stage, new EntityId(77), marks), new AirDust(stage, marks, () => EffectsAmount.Full), 100.0);
        foreach (var look in Enum.GetValues<AirLook>())
            for (var i = 0; i < 90; i++)
            {
                bursts.Step(now += 1 / 30.0, look, 45, 8, EffectsAmount.Full, FlightFeel.Full);
                dust.Step(new(1 / 30.0, new EntityTransform(new(100, 51, 200), Quaternion.Identity, Vector3.One), 1, i < 45 ? 0 : 3, 20, look, i / 30.0, marks));
            }
        Assert.Equal(0, stage.Asked);
    }

    /// <summary>A name with a slip in it leaves the animal out and says where: it doesn't fly in silence by mistake.</summary>
    [Theory]
    [InlineData("tips", """["Generic04", "Wingtip"]""")]
    [InlineData("tips", """["Generic04"]""")]
    [InlineData("rush", """{"effect": "air-rush", "on": "Nowhere", "from": 22, "full": 45, "soon": 0.65}""")]
    [InlineData("press", """{"efect": "wing-press", "lasts": 3.2}""")]
    [InlineData("prss", """{"effect": "wing-press", "lasts": 3.2}""")]
    [InlineData("eye", "false")]
    public void AWrongNameInItIsRefused(string name, string says)
    {
        using var broken = Mounts.With("pegasus", Changed(marks => marks[name] = JsonNode.Parse(says)));
        Assert.Contains($"flies.marks.{name}", Assert.Single(Mounts.Faults));
        Assert.Null(Mounts.Find("pegasus"));
    }
}
