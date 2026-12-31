// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class AssetAndProjectTests
{
    internal static readonly string RepoRoot = FindRepoRoot();

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) &&
                Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
            dir = dir.Parent;
        }
        if (Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") is { Length: > 0 } env &&
            File.Exists(Path.Combine(env, "WarHorse.csproj")))
            return env;
        throw new InvalidOperationException("Could not locate WarHorse repository root.");
    }

    internal static JsonDocument Blocks(string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "blocks", file + ".json")));

    /// <summary>Kiln.Sdk packs a fixed list of folders and what the project file adds. A file the blocks name that isn't built beside
    /// WarHorse.dll is missing for every player: Kiln then draws its own plain particle, or nothing.</summary>
    [Fact]
    public void EveryFileTheBlocksNameIsBuiltIntoTheMod()
    {
        static IEnumerable<string> Texts(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Texts(p.Value)),
            JsonValueKind.Array => e.EnumerateArray().SelectMany(Texts),
            JsonValueKind.String => [e.GetString()!],
            _ => [],
        };
        var named = Directory.EnumerateFiles(Path.Combine(RepoRoot, "blocks"), "*.json", SearchOption.AllDirectories).SelectMany(file =>
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });    // as Kiln reads them
            return Texts(doc.RootElement).Where(t => t.Contains('/') && File.Exists(Path.Combine(RepoRoot, t))).ToArray();
        }).Distinct().ToArray();
        Assert.Contains("shaders/build/embers.spv", named);
        Assert.Contains("shaders/build/held.spv", named);
        // The test project refers to the mod's, so what the mod's build puts beside its DLL lies here too.
        Assert.Empty(named.Where(f => !File.Exists(Path.Combine(AppContext.BaseDirectory, f))));
    }

    [Fact]
    public void ProjectFile_RequiresBothSidesAndModClients_WithNoHardwiredSdkPath()
    {
        var path = Path.Combine(RepoRoot, "WarHorse.csproj");
        var text = File.ReadAllText(path);
        var doc = XDocument.Parse(text);

        string? Prop(string name) => doc.Descendants(name).Select(e => e.Value.Trim()).FirstOrDefault(v => v.Length > 0);

        Assert.Equal("kiln-warhorse", Prop("KilnModId"));
        Assert.Equal("both", Prop("KilnSide"));
        Assert.Equal("mod", Prop("KilnClients"));
        Assert.Equal("true", Prop("KilnBoot"));

        // Must never hardwire a machine-specific or dead Kiln worktree path as a default.
        Assert.DoesNotContain("/mnt/", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("KilnCandidateRoot", text, StringComparison.OrdinalIgnoreCase);
        // Local test builds use the matching local feed. The player requirement starts at the corresponding release.
        var sdk = doc.Root!.Attribute("Sdk")!.Value.Split('/')[1];
        var release = sdk.Split(".local.", StringSplitOptions.None)[0];
        var needs = KilnRange(doc).Split(' ')[0][2..];
        Assert.True(Numbers(needs).AsSpan().SequenceCompareTo(Numbers(release)) >= 0, $"built with Kiln {sdk}, but it is content with {needs}");
        var feed = XDocument.Load(Path.Combine(RepoRoot, "nuget.config")).Descendants("add").Single(e => e.Attribute("key")?.Value == "kiln").Attribute("value")!.Value;
        if (sdk == release) Assert.Contains($"/{sdk}/sdk/feed/", feed, StringComparison.Ordinal);
        else Assert.Equal("kiln-feed", feed);
        Assert.Contains($"Include=\"Kiln.TestKit\" Version=\"{sdk}\"",
            File.ReadAllText(Path.Combine(RepoRoot, "tests", "WarHorse.Tests", "WarHorse.Tests.csproj")), StringComparison.Ordinal);

        // Must exclude authoring art and regression tests from the packaged mod.
        var packExclude = Prop("KilnPackExclude") ?? "";
        Assert.Contains("art/**", packExclude, StringComparison.Ordinal);
        Assert.Contains("tests/**", packExclude, StringComparison.Ordinal);
    }

    private static int[] Numbers(string version) => [.. Regex.Matches(version, "[0-9]+").Select(m => int.Parse(m.Value, CultureInfo.InvariantCulture))];

    private static string KilnRange(XDocument project) =>
        project.Descendants("KilnDependency").Single(e => e.Attribute("Include")?.Value == "kiln").Attribute("Version")!.Value;

    [Fact]
    public void RidersAndHeightsRequireKilnWithDependentsOnBothReleaseLines()
    {
        const string supported = ">=0.2.0-dev.33.46 <1.0.0-beta.1 || >=1.0.3-beta.1";
        Assert.Equal(supported, KilnRange(XDocument.Load(Path.Combine(RepoRoot, "WarHorse.csproj"))));
        using var pack = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "packs", "heights", "kiln.mod.json")));
        Assert.Equal(supported, pack.RootElement.GetProperty("dependencies").GetProperty("kiln").GetString());
    }

    /// <summary>Whoever had an older one was never told of a newer: nothing said where Kiln would find it. What is asked is what the build wrote, not the project.</summary>
    [Fact]
    public void TheLauncherIsToldWhereNewerVersionsAre()
    {
        Updates(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WarHorse.kiln.mod.json")), "v1.0.0-beta.7", "kiln-warhorse-{version}.kiln");
        Updates(File.ReadAllText(Path.Combine(RepoRoot, "packs", "heights", "kiln.mod.json")), "heights-v1.0.0", "kiln-warhorse-heights-{version}.kiln");

        static void Updates(string manifest, string tag, string asset)
        {
            using var mod = JsonDocument.Parse(manifest);
            var updates = mod.RootElement.GetProperty("updates");
            string? Of(string name) => updates.TryGetProperty(name, out var value) ? value.GetString() : null;
            Assert.Equal("github", Of("provider"));
            Assert.Equal("Kiln-Team/riders-of-embervale", Of("repository"));
            // Ours are all marked pre-release on GitHub, and those don't count on the usual channel.
            Assert.Equal("prerelease", Of("channel"));
            Assert.Equal(asset, Of("asset"));
            // Two mods in one repository: neither may take the other's releases for its own.
            var pattern = (Of("tagPattern") ?? "v{version}").Split("{version}");
            Assert.True(tag.StartsWith(pattern[0], StringComparison.Ordinal) && char.IsAsciiDigit(tag[pattern[0].Length]));
        }
    }

    /// <summary>The changelog still named a Kiln from two releases before.</summary>
    [Theory]
    [InlineData("README.md"), InlineData("CHANGELOG.md")]
    public void WhatPlayersReadNamesTheKilnTheModAsksFor(string file)
    {
        var needs = KilnRange(XDocument.Load(Path.Combine(RepoRoot, "WarHorse.csproj"))).Split(" || ")
            .Select(range => range.Split(' ')[0][2..]).ToArray();
        var line = File.ReadLines(Path.Combine(RepoRoot, file)).First(l => l.Contains("needs **Kiln ") || l.StartsWith("Requires Kiln ", StringComparison.Ordinal));
        var named = Regex.Matches(line, "Kiln ([0-9][0-9a-z.-]*[0-9])").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(needs, named);
    }

    [Fact]
    public void SaddlePolicy_RootSeatTransformAndScaleContract_MatchBakedBody()
    {
        var seat = SaddlePolicy.CreateSeat(default, SaddlePolicy.SaddleOffset);
        Assert.Equal(AttachmentTarget.Root, seat.Target);
        Assert.True(seat.InheritScale, "Root RideSeat requires InheritScale=true; 1.27x scale stays baked in the GLB at unit entity scale.");
        Assert.Equal(SaddlePolicy.BoardingRangeMetres, seat.BoardingRange);
        Assert.Equal(new Vector3(0f, 1.56f, 0.23f), seat.Offset.Position);
        Assert.Equal(Quaternion.Identity, seat.Offset.Orientation);

        // Scale resolution defaults safely to 1.0 and adapts if a runtime instance is scaled.
        Assert.Equal(1f, SaddlePolicy.ResolveBodyScale(null));
        Assert.Equal(1f, SaddlePolicy.ResolveBodyScale(new EntityTransform(default, Quaternion.Identity, Vector3.One)));
        Assert.Equal(1.35f, SaddlePolicy.ResolveBodyScale(new EntityTransform(default, Quaternion.Identity, new Vector3(1.35f, 1.35f, 1.35f))), 4);
        Assert.Equal(1f, SaddlePolicy.ResolveBodyScale(new EntityTransform(default, Quaternion.Identity, Vector3.Zero)));
        Assert.Equal(1f, SaddlePolicy.ResolveBodyScale(new EntityTransform(default, Quaternion.Identity, new Vector3(float.NaN, 1f, 1f))));

        // The camera's view takes in the rider's head and gives a usable orbit.
        var profile = BodyFraming.Orbit(new EntityId(2048), Mounts.Default.CameraBounds, 1f, viewAngleDegrees: 55);
        Assert.Equal(new EntityId(2048), profile.Follow);
        Assert.True(float.IsFinite(profile.Distance) && profile.Distance > 4f);
        Assert.Equal(CameraRotationMode.FreeOrbit, profile.RotationMode);

        // On a slope the body tilts, and the view's middle stays over its feet. On level ground it is the same view.
        var steady = SaddlePolicy.Steady(profile);
        Assert.Equal(Vector3.Zero, steady.OffsetLocal);
        Assert.Equal(profile.OffsetLocal.Y, steady.OffsetWorldY);
        Assert.Equal(profile, steady with { OffsetLocal = profile.OffsetLocal, OffsetWorldY = 0 });
    }

    [Fact]
    public void BlocksAndMeasurements_ClearRiderSaddleFromScaledBodyColliders()
    {
        using var blocksDoc = Blocks("bodies");
        using var creaturesDoc = Blocks("creatures");
        using var measureDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "models", "warhorse.measurements.json")));
        using var modelDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "cooked", "models_warhorse.model.json")));

        // Baked 1.27x geometry must stay unit-scale at runtime so root-attached riders are never scaled up.
        Assert.Equal(1.27, measureDoc.RootElement.GetProperty("modelScale").GetDouble(), 3);
        Assert.Equal(1.0, modelDoc.RootElement.GetProperty("globalScale").GetDouble(), 4);

        var body = blocksDoc.RootElement.GetProperty("bodies").GetProperty("warhorse-body");
        Assert.False(body.TryGetProperty("scale", out _), "warhorse-body must keep unit runtime scale (1.27x is baked into the GLB).");

        // Rider saddle origin must clear movement spheroid and Solid capsule to prevent idle twitch/backward jolts.
        double saddleY = SaddlePolicy.SaddleOffset.Position.Y;
        double saddleZ = SaddlePolicy.SaddleOffset.Position.Z;

        var sizeHeight = body.GetProperty("size").GetProperty("height").GetDouble();
        var sizeRadius = body.GetProperty("size").GetProperty("radius").GetDouble();
        Assert.True(sizeRadius > 0 && sizeHeight > 0);
        Assert.True(saddleY - sizeHeight >= 0.15, $"Saddle Y ({saddleY}) must clear movement collider height ({sizeHeight}) by >= 0.15 m.");

        var colliders = body.GetProperty("colliders");
        Assert.Equal(2, colliders.GetArrayLength());

        var hitbox = colliders[0];
        var solid = colliders[1];
        Assert.Equal("capsule", hitbox.GetProperty("shape").GetString());
        Assert.Equal("capsule", solid.GetProperty("shape").GetString());

        var hitboxHeight = hitbox.GetProperty("height").GetDouble();
        var solidHeight = solid.GetProperty("height").GetDouble();
        var solidRadius = solid.GetProperty("radius").GetDouble();
        Assert.True(hitboxHeight >= 2.1, "Combat hitbox capsule should cover the horse body up to withers/saddle.");
        Assert.True(solidHeight >= solidRadius * 2, "Solid capsule height must be at least 2 * radius.");
        Assert.True(saddleY - solidHeight >= 0.10, $"Saddle Y ({saddleY}) must clear Solid capsule top ({solidHeight}) by >= 0.10 m.");

        // Seated hip sits ~0.50 m above ChairLoop boot origin and must match the 1.27x saddle leather dip.
        var dims = measureDoc.RootElement.GetProperty("dimensionsMeters");
        var dipY = dims.GetProperty("saddleSeatDipY").GetDouble();
        var dipZ = dims.GetProperty("saddleSeatDipZ").GetDouble();
        Assert.InRange(saddleY + 0.50 - dipY, -0.02, 0.02);
        Assert.InRange(saddleZ - dipZ, -0.02, 0.02);

        // AI tuning must disable push-back and use a decimal enabledFeatures integer (parsed as long by NpcCompiler).
        var tune = creaturesDoc.RootElement.GetProperty("creatures").GetProperty("war-horse").GetProperty("ai").GetProperty("tune");
        Assert.Equal("0", tune.GetProperty("pushBackScale").GetString());
        Assert.True(long.TryParse(tune.GetProperty("enabledFeatures").GetString(), out var features));
        Assert.Equal(0x1102aL, features);
    }

    /// <summary>Kiln takes no capsule that is wider than it is high, and one of them keeps the whole mod from loading: the scorpion, the turtle and the crocodile are flat.</summary>
    [Fact]
    public void EveryBodysCapsulesAreAsHighAsTheyAreWide()
    {
        var wrong = new List<string>();
        var count = 0;
        foreach (var file in Directory.GetFiles(Path.Combine(RepoRoot, "blocks"), "*bodies.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var body in doc.RootElement.GetProperty("bodies").EnumerateObject().Where(b => b.Value.TryGetProperty("colliders", out _)))
            {
                var all = body.Value.GetProperty("colliders").EnumerateArray().ToArray();
                Assert.InRange(all.Length, 1, 2);
                count++;
                wrong.AddRange(all.Where(c => c.GetProperty("shape").GetString() == "capsule" && c.GetProperty("height").GetDouble() < 2 * c.GetProperty("radius").GetDouble()).Select(c => $"{body.Name} {c.GetRawText()}"));
            }
        }
        Assert.True(count >= 8, $"only {count} bodies");
        Assert.Equal([], wrong);
    }

    [Fact]
    public void GaitsGraphAndAssetsManifest_AreConsistentWithCookedFiles()
    {
        using var blocksDoc = Blocks("animations");
        using var graphDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "cooked", "warhorse-moves.warhorse-body.graph.json")));
        using var assetsDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "assets.json")));
        using var reportDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "cooked", "cook-report.animcook.json")));

        Assert.True(reportDoc.RootElement.GetProperty("ok").GetBoolean());
        Assert.Empty(reportDoc.RootElement.GetProperty("manifest").GetProperty("missing").EnumerateArray());
        Assert.Empty(reportDoc.RootElement.GetProperty("manifest").GetProperty("mismatched").EnumerateArray());

        // Verify all declared gaits and turn states exist in the cooked graph and rise from gait to gait.
        var states = graphDoc.RootElement.GetProperty("states");
        Assert.True(states.TryGetProperty("Idle", out _));
        Assert.True(states.TryGetProperty("turn_left", out _));
        Assert.True(states.TryGetProperty("turn_right", out _));

        var gaits = blocksDoc.RootElement.GetProperty("animations").GetProperty("warhorse-moves").GetProperty("gaits");
        double prevEnter = 0, prevLeave = 0;
        foreach (var gait in gaits.EnumerateArray())
        {
            var state = gait.GetProperty("state").GetString()!;
            var enter = gait.GetProperty("enterAt").GetDouble();
            var leave = gait.GetProperty("leaveBelow").GetDouble();
            Assert.True(states.TryGetProperty(state, out _), $"Gait state '{state}' missing from cooked graph.");
            Assert.True(enter > prevEnter && leave > prevLeave && leave < enter);
            (prevEnter, prevLeave) = (enter, leave);
        }

        // Verify every assets.json entry exists on disk and the rider's poses have the clips RiderPose names.
        var poseGuids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in assetsDoc.RootElement.GetProperty("entries").EnumerateArray())
        {
            var rel = entry.GetProperty("file").GetString()!;
            var full = Path.Combine(RepoRoot, "assets", rel);
            Assert.True(File.Exists(full), $"Asset missing: assets/{rel}");
            Assert.True(new FileInfo(full).Length > 0, $"Asset empty: assets/{rel}");
            if (Path.GetFileName(rel).StartsWith("clip_rider_", StringComparison.Ordinal))
                poseGuids.Add(Path.GetFileName(rel), entry.GetProperty("guid").GetString()!);
        }

        foreach (var (name, clip) in RiderPose.Clips)
            if (poseGuids.TryGetValue($"clip_rider_{name}.bin", out var guid)) Assert.Equal(clip, guid, ignoreCase: true);
        Assert.True(poseGuids.Count >= 3);
    }

    /// <summary>The game gets what assets.json names and nothing else. Several scripts write parts of that list, and one of them once took out all the blows from the saddle.</summary>
    [Fact]
    public void EveryCookedFileIsOnThePackagesList()
    {
        using var list = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "assets.json")));
        var named = list.RootElement.GetProperty("entries").EnumerateArray().Select(e => e.GetProperty("file").GetString()!).ToHashSet(StringComparer.Ordinal);
        var lost = Directory.EnumerateFiles(Path.Combine(RepoRoot, "assets"), "*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) != ".json")
            .Select(f => Path.GetRelativePath(Path.Combine(RepoRoot, "assets"), f).Replace('\\', '/')).Where(f => !named.Contains(f)).Order(StringComparer.Ordinal).ToArray();
        Assert.True(lost.Length == 0, $"{lost.Length} files are cooked and not in assets.json, so the game never sees them: {string.Join(", ", lost.Take(20))}");
    }

    /// <summary>What the recipe and the blocks have cooked is on the list of assets.json, before anybody cooks: one line too few, and Kiln refuses the cook of the whole mod on every player's PC. The dragons were missing from it as
    /// they came in, 242 lines, and no server lab could show it (12-24).</summary>
    [Fact]
    public void WhateverIsCookedHasItsLineOnTheList()
    {
        using var list = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "assets.json")));
        var entries = list.RootElement.GetProperty("entries").EnumerateArray().ToArray();
        var named = entries.Select(e => e.GetProperty("file").GetString()!).ToHashSet(StringComparer.Ordinal);
        HashSet<string> wanted = new(StringComparer.Ordinal);
        void Wants(params string[] files) => wanted.UnionWith(files.Select(f => "cooked/" + f));

        using var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "cook.json")));
        foreach (var step in recipe.RootElement.GetProperty("steps").EnumerateArray())
        {
            string Its(string what) => step.GetProperty(what).GetString()!;
            switch (Its("op"))
            {
                case "model": Wants($"{Its("stem")}.bin"); break;
                case "skeleton": Wants($"{Its("name")}.skeleton.bin"); break;
                case "sound": Wants($"sound/{Its("name")}.sound.bin"); break;
                case "cue": Wants($"sound/{Its("name")}.cue.bin"); break;
                case "clips":
                    foreach (var clip in step.GetProperty("clips").EnumerateObject())
                    {
                        Wants($"clip_{clip.Name}.bin");
                        if (clip.Value.TryGetProperty("events", out _)) Wants($"clip_{clip.Name}.events.bin", $"clip_{clip.Name}.notify.bin");
                    }
                    break;
                default: Assert.Fail($"a kind of step this test doesn't know: {step}"); break;
            }
        }

        // The graphs aren't in the recipe: Kiln cooks them out of the blocks, each once by itself and once for every body that moves by it.
        Dictionary<string, HashSet<string>> graphs = new(StringComparer.Ordinal);
        List<(string Moves, string Body)> creatures = [];
        foreach (var file in Directory.EnumerateFiles(Path.Combine(RepoRoot, "blocks"), "*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.TryGetProperty("animations", out var animations))
                foreach (var a in animations.EnumerateObject())
                    graphs[a.Name] = a.Value.TryGetProperty("layers", out var layers) ? layers.EnumerateArray().Where(l => l.TryGetProperty("bones", out _)).Select(l => l.GetProperty("name").GetString()!).ToHashSet(StringComparer.Ordinal) : [];
            if (doc.RootElement.TryGetProperty("creatures", out var all))
                foreach (var c in all.EnumerateObject())
                    if (c.Value.TryGetProperty("animation", out var moves) && moves.ValueKind == JsonValueKind.String) creatures.Add((moves.GetString()!, c.Value.GetProperty("body").GetString()!));
        }
        foreach (var graph in graphs.Keys.Concat(creatures.Where(c => graphs.ContainsKey(c.Moves)).Select(c => $"{c.Moves}.{c.Body}")).Distinct())
        {
            Wants($"graph_{graph}.bin");
            foreach (var layer in graphs[graph.Split('.')[0]]) Wants($"mask_{graph}.{layer}.bin");
        }

        // What a line fills in from another file, a mesh or a long sound, has a line of its own.
        wanted.UnionWith(entries.Where(e => e.TryGetProperty("patch", out _)).SelectMany(e => e.GetProperty("patch").EnumerateArray()).Select(p => p.GetProperty("blob").GetString()!));

        Assert.Contains("cooked/models_warhorse.blob", wanted);
        Assert.Contains("cooked/graph_dragon-moves.dragon-a-body.bin", wanted);
        var lost = wanted.Except(named).Order(StringComparer.Ordinal).ToArray();
        Assert.True(lost.Length == 0, $"{lost.Length} files are cooked and have no line in assets.json, so Kiln refuses the cook of the whole mod: {string.Join(", ", lost.Take(20))}");
    }

    /// <summary>`kiln cook` cooks the looks of blocks/*.json by itself, after the recipe, unless the recipe's own tool is modelcook (Kiln 33.28). It doesn't see that the recipe has them already: a server refuses the package for the
    /// material blocks this writes, and on a player's PC both horses would get the glTF's plain materials (12-23).</summary>
    [Fact]
    public void KilnCooksNoLooksBesideTheRecipe()
    {
        using var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "cook.json")));
        Assert.Equal("modelcook", recipe.RootElement.GetProperty("tool").GetString());
        // So that this word decides nothing else.
        Assert.All(recipe.RootElement.GetProperty("steps").EnumerateArray(), s => Assert.True(s.TryGetProperty("tool", out _), $"a step without its tool: {s}"));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(RepoRoot, "blocks"), "models_*.materials.json"));
    }

    // Red after any change to a block file, a model or a clip until the integrator cooks assets/cooked again.
    [Theory]
    [InlineData("cook-report.json")]            // the models'
    [InlineData("cook-report.animcook.json")]   // the clips' and the graphs'
    public void CookedFilesWereMadeFromTheseSources(string reportName)
    {
        using var reportDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot, "assets", "cooked", reportName)));
        foreach (var src in reportDoc.RootElement.GetProperty("sources").EnumerateObject())
        {
            var full = Path.GetFullPath(Path.Combine(RepoRoot, "assets", src.Name));
            Assert.True(File.Exists(full), $"Cook source missing: {src.Name}");
            var actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(full))).ToLowerInvariant();
            Assert.Equal(src.Value.GetString(), actualHash);
        }
    }

    // The cook writes them; art/tools/clean_reports.py takes them out again.
    [Fact]
    public void NoShippedFileNamesAFolderOfTheComputerThatMadeIt()
    {
        foreach (var file in new[] { "assets", "blocks", "i18n", "pets" }.SelectMany(d => Directory.EnumerateFiles(Path.Combine(RepoRoot, d), "*.json", SearchOption.AllDirectories)))
        {
            var text = File.ReadAllText(file);
            foreach (var folder in (string[])["/home/", "/mnt/", "/Users/", ":\\\\"])
                Assert.False(text.Contains(folder, StringComparison.Ordinal), $"{Path.GetRelativePath(RepoRoot, file)} holds {folder}");
        }
    }

    [Theory]
    [InlineData("cook-report.json")]
    [InlineData("cook-report.animcook.json")]
    [InlineData("cook-report.soundcook.json")]
    public void PackageInputsMatchReportedOutputBytes(string reportName)
    {
        var assets = Path.Combine(RepoRoot, "assets");
        using var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(assets, "cooked", reportName)));
        var outputs = report.RootElement.GetProperty("outputs").EnumerateArray();
        Assert.NotEmpty(outputs);
        foreach (var output in outputs)
        {
            var file = output.GetProperty("file").GetString()!;
            var bytes = File.ReadAllBytes(Path.Combine(assets, file));
            Assert.Equal(output.GetProperty("size").GetInt32(), bytes.Length);
            var hash = Convert.ToHexString(SHA256.HashData(bytes));
            Assert.True(string.Equals(output.GetProperty("sha256").GetString(), hash, StringComparison.OrdinalIgnoreCase),
                $"Cooked output differs from {reportName}: {file}");
        }
    }
}
