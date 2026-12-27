// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The creature the wild dragons are made from, so that the server sends them up to 200 m (blocks/dragon-far.json). What the game itself makes of it is shown by the lab in out/dragon/rage/passes/lab.</summary>
public sealed class DragonFarTests
{
    private const string Vukah = "d5d05217-52dc-467a-9192-26b4f661d8d9", Base = "4ad84c63-6323-4791-a0af-9bf91c97e1f3";

    private static JsonObject Blocks(string file) => (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", file)))!;
    private static JsonObject Patch(string file) => (JsonObject)Assert.Single((JsonObject)Blocks(file)["resourcePatches"]!).Value!;
    private static string[] Words(JsonNode? list) => [.. ((JsonArray)list!).Select(static w => (string)w!)];

    [Fact]
    public void OnlyTheWildDragonsAreMadeFromTheCreatureThatIsSentFar()
    {
        Assert.All((JsonObject)Blocks("dragon.json")["creatures"]!, static c =>
        {
            Assert.Equal("Base_Enemy_Vukah_Melee", (string)c.Value!["ai"]!["template"]!);
            Assert.Null(c.Value["ai"]!["like"]);
            // On her own template it comes too late, and what is read there at the start would say nothing any more.
            Assert.Null(c.Value["tweak"]);
        });
        foreach (var file in Directory.GetFiles(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks"), "*.json").Select(Path.GetFileName).Where(static f => f is not ("dragon.json" or "dragon-far.json")))
            Assert.DoesNotContain("Base_Enemy_Vukah_Melee", File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", file!)));
    }

    /// <summary>
    /// The server goes by what it noted when it took a template in, and that is what the creature she is made from said then. Said by us on her own template it changes only what is read there: LiveDragons.IsSentFar would say yes, and
    /// nothing would be behind it. So one place alone says it.
    /// </summary>
    [Fact]
    public void NothingButThePatchSaysThatSheIsSentFar()
    {
        var root = AssetAndProjectTests.RepoRoot;
        string[] says = [.. new[] { "blocks", "content", "src" }.Select(folder => Path.Combine(root, folder)).Where(Directory.Exists)
            .SelectMany(static folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)).Where(static f => Path.GetExtension(f) is ".json" or ".jsonc" or ".cs")
            .Where(static f => File.ReadAllText(f).Contains("farCulling", StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetRelativePath(root, f).Replace('\\', '/')).Order(StringComparer.Ordinal)];
        Assert.Equal(["blocks/dragon-far.json", "src/Dragon/LiveDragons.cs"], says);
        var code = File.ReadAllText(Path.Combine(root, "src", "Dragon", "LiveDragons.cs"));
        // There it is read, once, and never written.
        Assert.Equal(1, code.Split("farCulling").Length - 1);
        Assert.Contains("made.Get(\"farCulling\").Bool", code);
    }

    /// <summary>
    /// She is the same dragon as when she was made from the Vukah. The two creatures of the game have the same components; the values differ in six of them (out/dragon/rage/passes/BASE.md): five are taken over whole, and the sixth, what
    /// a Vukah carries on it, goes, as Kiln leaves it out of a creature made from the Vukah. Kiln knows that by itself only for that one, and in a player's game for no other.
    /// </summary>
    [Fact]
    public void ItIsTheVukahButForHowFarItIsSent()
    {
        var (far, slopes) = (Patch("dragon-far.json"), Patch("slopes.json"));
        Assert.Equal(["addComponents", "copyComponents", "format", "removeComponents", "resource", "set", "type"], far.Select(static p => p.Key).Order());
        Assert.Equal((Base, "keen::ecs::TemplateResource"), ((string)far["resource"]!, (string)far["type"]!));
        Assert.Equal(Vukah, (string)slopes["resource"]!);
        Assert.Equal(["Enemy01BehaviorState", "EnemyArsenalReference", "EnemyScaling", "HitReactionBehavior", "UiOffsets"], ((JsonObject)far["copyComponents"]!).Select(static p => p.Key).Order());
        Assert.All((JsonObject)far["copyComponents"]!, static c => Assert.Equal(Vukah, (string)c.Value!));
        Assert.Equal(["SubEntities", "HookShotAnchorSubEntity"], Words(far["removeComponents"]));
        // What every animal's creature gets, hers gets too.
        Assert.Equal(Words(slopes["addComponents"]), Words(far["addComponents"]));
        Assert.Equal("""{"farCulling":true}""", far["set"]!.ToJsonString());
    }

    [Fact]
    public void HerSwingsAreMeantForAsFarAsTheServerSendsHer()
    {
        // The server draws its line at 98 and 102 m, and for her at 198 and 202 m.
        Assert.InRange(HuntReach.For(sent: true).Metres, 150, 190);
        Assert.InRange(HuntReach.For(sent: false).Metres, 80, 94);
        Assert.All(HuntReach.Near.Circles.SelectMany(static c => c).Concat(HuntReach.Near.Hangs), static c => Assert.InRange(c.Wide, 30, 40));
    }
}
