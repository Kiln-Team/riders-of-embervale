// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;
using Xunit;

namespace WarHorse.Tests;

public sealed class TypedDamageTests
{
    // Kiln checks the options before queuing a typed hit. A refused option cancels the entire hit.
    [Fact]
    public void EveryTypedHitUsesOnlyOptionsTheGameTakes()
    {
        var src = Path.Combine(AssetAndProjectTests.RepoRoot, "src");
        var checkedHits = 0;
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            foreach (Match hit in Regex.Matches(File.ReadAllText(file), @"\bDamageOfKind\s*\([^;]*"))
            {
                checkedHits++;
                foreach (Match option in Regex.Matches(hit.Value, @"\b(\w+)\s*=(?![=>])"))
                    Assert.True(option.Groups[1].Value is "Reaction" or "PushBack" or "Blockable" or "BlockFrom",
                        $"{Path.GetFileName(file)} passes {option.Groups[1].Value} to {hit.Value}");
            }
        }
        Assert.True(checkedHits > 0);
    }
}
