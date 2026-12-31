// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A file in the package that nothing reads is a download for nothing. So every file has to be named by something the game or a cook reads: a block, the recipe, the list of assets, the code. One that
/// only our own scripts and tests read belongs into KilnPackExclude (WarHorse.csproj), and stays in the repository.</summary>
public sealed class PackageFilesTests
{
    private static readonly string Root = FindRoot();

    /// <summary>What Kiln.Sdk packs by itself (KilnModFolders in its Kiln.Mod.targets), and the folders WarHorse.csproj adds.</summary>
    private static readonly string[] Folders = ["content", "assets", "skills", "quests", "blocks", "icons", "impact", "audio", "vfx", "models", "registries", "pets", "shaders/build"];

    /// <summary>Kiln reads these by their place and their kind, no file names them.</summary>
    private static readonly Regex ByPlace = new(@"^(blocks|content|quests)/[^/]+\.json$|^pets/clearance\.json$|^assets/(assets|cook)\.json$|^assets/cooked/((clips|audio)|[^/]+\.(graph|model|skeleton))\.json$");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks"))) return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    private static string[] LeftOut(bool light) => [.. XDocument.Load(Path.Combine(Root, "WarHorse.csproj")).Descendants("KilnPackExclude")
        .Where(e => e.Attribute("Condition") is not { } only || light == only.Value.Contains("== 'light'"))
        .SelectMany(e => e.Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Where(p => !p.StartsWith("$(", StringComparison.Ordinal)).Distinct()];

    /// <summary>MSBuild's own reading of a pattern: ** is any number of folders, * anything within one.</summary>
    private static Regex Pattern(string glob) =>
        new("^" + Regex.Escape(glob).Replace(@"\*\*/", "(.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*") + "$");

    private static List<string> Packed(bool light = false)
    {
        Regex[] left = [.. LeftOut(light).Select(Pattern)];
        return [.. Folders.Select(f => Path.Combine(Root, f)).Where(Directory.Exists).SelectMany(f => Directory.EnumerateFiles(f, "*", SearchOption.AllDirectories))
            .Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/')).Where(f => !f.StartsWith("shaders/", StringComparison.Ordinal) || f.EndsWith(".spv", StringComparison.Ordinal))
            .Where(f => !left.Any(p => p.IsMatch(f))).Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> Words(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => [e.GetString()!],
        JsonValueKind.Array => e.EnumerateArray().SelectMany(Words),
        JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Words(p.Value)),
        _ => [],
    };

    private static IEnumerable<string> Words(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return [.. Words(doc.RootElement)];
    }

    private static HashSet<string> Named()
    {
        HashSet<string> named = new(StringComparer.Ordinal);
        // A pack's effect block can only name textures in that pack.
        foreach (var file in Packed().Where(f => Regex.IsMatch(f, @"^(blocks|content|quests)/[^/]+\.json$")))
            named.UnionWith(Words(Path.Combine(Root, file)));
        foreach (var file in (string[])["assets.json", "cook.json"])  // these name their files from where they lie
            named.UnionWith(Words(Path.Combine(Root, "assets", file)).Where(w => w.Contains('.') && !w.Contains(' '))
                .Select(w => Path.GetRelativePath(Root, Path.GetFullPath(Path.Combine(Root, "assets", w))).Replace('\\', '/')));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
            named.UnionWith(Regex.Matches(File.ReadAllText(file), "\"([a-z0-9/_-]+\\.png)\"").Select(m => m.Groups[1].Value));
        foreach (var gift in Enum.GetValues<HorseGift>()) named.Add(StablePainter.IconOf(gift, small: false));
        foreach (var need in Enum.GetValues<CareNeedKind>()) named.Add(StablePainter.IconOf(need, small: false));
        foreach (var livery in Liveries.All)
        {
            named.UnionWith([$"icons/hud/{livery.Key}.png", $"icons/portraits/{livery.Key}.png"]);
            if (livery.InHerds) named.Add($"icons/portraits/{livery.Key}-bare.png");
            if (HorseModels.Made.IsBare(livery.Key, null)) named.UnionWith([$"icons/portraits/{livery.Key}-bare.png", $"icons/hud/{livery.Key}-bare.png"]);
        }
        foreach (var color in DragonBook.Names) named.UnionWith([$"icons/portraits/dragon-{color}.png", $"icons/portraits/dragon-{color}-{DragonArmor.Key}.png"]);  // she, and she in her armor
        // The windows take the small one of any picture where it is drawn small (StableWindow, WildHudPanel).
        named.UnionWith(named.Where(n => n.StartsWith("icons/", StringComparison.Ordinal)).Select(n => n[..^4] + "-small.png").ToArray());
        return named;
    }

    [Theory, InlineData(false), InlineData(true)]
    public void HeightsArtEffectsAndRecordingsStayInThePack(bool light)
    {
        var packed = Packed(light);
        Assert.DoesNotContain("vfx/hot-track.png", packed);
        foreach (var key in new[] { "salamander", "gryphon" })
            Assert.DoesNotContain(packed, f => f == $"blocks/{key}.vfx.json" || f == $"shaders/build/{key}.spv" || f.StartsWith($"vfx/{key}/")
                || f == $"blocks/{key}.materials.json" || f.StartsWith($"audio/mounts/{key}/")
                || f.StartsWith($"models/mounts/{key}/") || f.StartsWith($"models/textures/{key}/")
                || f.StartsWith($"icons/hud/{key}-") || f.StartsWith($"icons/portraits/{key}-"));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void SomethingReadsEveryFileInThePackage(bool light)
    {
        var (packed, named) = (Packed(light), Named());
        Assert.InRange(packed.Count, 300, 10_000);
        Assert.Empty(packed.Where(f => !named.Contains(f) && !ByPlace.IsMatch(f)));
    }

    /// <summary>And the other way round: what is left out is nothing the game or a cook on a player's PC asks for. The cooked files are left out because that PC makes them. Of the dragon's model only the name
    /// is asked for, in her body's block; what is cooked under it is the one in models/sized.</summary>
    [Fact]
    public void NothingThatIsReadStaysOut()
    {
        var packed = Packed().Append("models/dragon.glb").ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(Words(Path.Combine(Root, "assets", "cook.json")), w => w is "../models/dragon.glb");
        var stands = XDocument.Load(Path.Combine(Root, "WarHorse.csproj")).Descendants("Target").Single(t => t.Attribute("Name")!.Value == "DragonStandsIn");
        Assert.Contains(stands.Descendants("_KilnModFile"), f => f.Attribute("Include")?.Value == "art/pack/light/**/dragon.glb");
        Assert.Empty(Named().Where(n => File.Exists(Path.Combine(Root, n)) && !packed.Contains(n) && !n.StartsWith("assets/cooked/", StringComparison.Ordinal)));
    }

    /// <summary>Kiln cooks a package on the player's PC only if it brings no cooked file at all. So what that cook doesn't make, or makes otherwise, has to be somewhere else, and in the list after the
    /// cook's own: the later one of two with the same id is served. Those are the graphs with what art/anim/turn_graph.py adds to them, the horse's skeleton and the
    /// events without the sounds of tack (bare_graph.py). The graphs of the dragon and of every animal that came after the pegasus need
    /// nothing more than the cook makes (turn_graph.py: GRAPHS), so that PC's own are the right ones.</summary>
    [Fact]
    public void WhatThePlayersCookDoesNotMakeIsInThePackage()
    {
        var packed = Packed();
        Assert.DoesNotContain(packed, f => f.StartsWith("assets/cooked/", StringComparison.Ordinal));
        Assert.SkipUnless(Directory.Exists(Path.Combine(Root, "assets", "graphs")), "assets/graphs comes with the branch release-cook");
        using var list = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "assets.json")));
        var served = list.RootElement.GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("guid", out _))
            .GroupBy(e => (e.GetProperty("guid").GetString(), e.GetProperty("type").GetString(), e.GetProperty("part").GetInt32())).Select(g => g.Last().GetProperty("file").GetString()!).ToList();
        Regex ours = new(@"/(graph_(warhorse|pegasus)-.+|warhorse\.skeleton|clip_(warhorse|pegasus)-bare\..+\.(events|notify))\.bin$");
        var (made, by) = (served.Where(f => ours.IsMatch(f)).ToList(), packed.ToHashSet(StringComparer.Ordinal));
        Assert.Equal(8, made.Count(f => f.Contains("/graph_", StringComparison.Ordinal)));
        Assert.All(served.Where(f => f.Contains("/graph_", StringComparison.Ordinal) && !ours.IsMatch(f)), f => Assert.StartsWith("cooked/", f));
        Assert.InRange(made.Count, 100, 1_000);
        Assert.All(made, f => Assert.Contains("assets/" + f, by));
    }

    /// <summary>The finished graphs and the skeleton (art/anim/turn_graph.py) stand behind all that a cook makes: of two files with one id Kiln
    /// serves the later one. A cook with new looks in it puts those at the end, and then the finished files have to go there again.</summary>
    [Fact]
    public void TheFinishedGraphsAreTheLastInTheListOfAssets()
    {
        var files = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "assets.json"))).RootElement.GetProperty("entries").EnumerateArray()
            .Select(e => e.GetProperty("file").GetString()!).ToArray();
        var finished = files.Where(f => f.StartsWith("graphs/", StringComparison.Ordinal) && !f.StartsWith("graphs/clip_", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(finished);
        Assert.Equal(finished, files.TakeLast(finished.Length));
    }

    /// <summary>The package for testers (-p:HorsePack=light) isn't cooked again, so it goes without what only a cook reads. Kiln still refuses a block whose model or clips aren't there: an empty
    /// file stands in for each, and for nothing else.</summary>
    [Fact]
    public void TheLightPackageHasAStandInForEachModelTheBlocksName()
    {
        var (whole, light) = (Packed(), Packed(light: true));
        Assert.All(whole.Except(light), f => Assert.Matches(@"^(models/.+\.glb|audio/.+)$", f));
        Assert.All(light.Except(whole), f => Assert.StartsWith("assets/cooked/", f, StringComparison.Ordinal));
        var asked = Directory.EnumerateFiles(Path.Combine(Root, "blocks"), "*.json").SelectMany(Words).Where(w => w.EndsWith(".glb", StringComparison.Ordinal)).Distinct().Order(StringComparer.Ordinal);
        var stands = Path.Combine(Root, "art", "pack", "light");
        var there = Directory.EnumerateFiles(stands, "*", SearchOption.AllDirectories).ToList();
        Assert.Equal(asked, there.Select(f => Path.GetRelativePath(stands, f).Replace('\\', '/')).Order(StringComparer.Ordinal));
        Assert.All(there, f => Assert.InRange(new FileInfo(f).Length, 1, 1_000));
    }
}
