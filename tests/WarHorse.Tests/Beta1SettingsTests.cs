// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The settings files War Horse 1.0.0-beta.1 has written with a tester's own choices in them (beta1/, by that build's own DLL), under today's mod.</summary>
public sealed class Beta1SettingsTests(BuiltMod built) : IClassFixture<BuiltMod>
{
    private static readonly JsonDocumentOptions s_lax = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static string Written(string name) => File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "beta1", name));

    /// <summary>Path and value of every setting in such a file.</summary>
    private static IEnumerable<(string Path, string Value)> In(JsonElement of, string under = "")
    {
        foreach (var one in of.EnumerateObject().Where(p => !p.Name.StartsWith('$')))
            if (one.Value.ValueKind == JsonValueKind.Object) foreach (var inner in In(one.Value, one.Name + ".")) yield return inner;
            else yield return (under + one.Name, Said(one.Value.ToString()));
    }

    private static string Said(object? value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture)!;
        return double.TryParse(text, CultureInfo.InvariantCulture, out var number) ? number.ToString("0.###", CultureInfo.InvariantCulture) : text;
    }

    [Fact]
    public void EveryChoiceMadeInBeta1CountsAndASettingThatIsGoneHarmsNothing()
    {
        using var kiln = new KilnHarness();
        Dictionary<ConfigKind, (string Path, string Value)[]> chosen = [];
        foreach (var kind in (ConfigKind[])[ConfigKind.Server, ConfigKind.Client])
        {
            var name = kind == ConfigKind.Server ? "kiln-warhorse-server.json" : "kiln-warhorse-client.json";
            var text = Written(name);
            using var file = JsonDocument.Parse(text, s_lax);
            chosen[kind] = [.. In(file.RootElement)];
            // As if today's mod no longer had two of its settings.
            var begins = text.IndexOf('{', StringComparison.Ordinal) + 1;
            Directory.CreateDirectory(kiln.ConfigDirectory);
            File.WriteAllText(Path.Combine(kiln.ConfigDirectory, name), text.Insert(begins, "\n  \"gone\": true,\n  \"alsoGone\": { \"deeper\": [1, 2] },"));
        }
        Assert.Equal((16, 2), (chosen[ConfigKind.Server].Length, chosen[ConfigKind.Client].Length));

        var boot = kiln.BootPhase.Run(built.Folder);
        Assert.True(boot.Reason is null, boot.Reason);
        var mod = kiln.LoadFolder(built.Folder);
        kiln.Step(5);
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.DoesNotContain(kiln.LogsOf(mod), line => line.Level == LogLevel.Error);

        foreach (var (kind, all) in chosen)
        {
            var now = kiln.As(mod, () => Config.All.Single(f => f.ModId == "kiln-warhorse" && f.Kind == kind));
            Assert.Null(now.LastError);
            var fresh = kiln.As(mod, () => now.Entries.ToDictionary(e => e.Path, StringComparer.OrdinalIgnoreCase));
            // None of them is what the mod comes with, or this would say nothing.
            foreach (var (path, value) in all)
            {
                Assert.True(fresh.ContainsKey(path), $"{path} is no setting any more");
                Assert.Equal((path, value.ToLowerInvariant()), (path, Said(kiln.As(mod, () => now.Get(path))).ToLowerInvariant()));
                Assert.NotEqual((path, value.ToLowerInvariant()), (path, Said(fresh[path].Default).ToLowerInvariant()));
            }
        }
    }
}
