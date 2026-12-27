// SPDX-License-Identifier: MIT
using System.ComponentModel;
using System.Diagnostics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the block files say of the animals comes out of their descriptions (art/kit/blocks.py): nobody has changed one of them by hand, and no change to a description
/// has been left out of them.</summary>
public sealed class BlockScriptTests
{
    [Fact]
    public void TheBlockFilesSayWhatTheDescriptionsSay()
    {
        var root = AssetAndProjectTests.RepoRoot;
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var word in (string[])[Path.Combine(root, "art", "kit", "blocks.py"), "--root", root, "--check"]) start.ArgumentList.Add(word);
        try
        {
            using var python = Process.Start(start)!;
            var output = python.StandardOutput.ReadToEndAsync();
            var said = python.StandardError.ReadToEnd() + output.GetAwaiter().GetResult();
            Assert.True(python.WaitForExit(120_000), "it never ends");
            Assert.True(python.ExitCode == 0, said);
        }
        catch (Win32Exception)
        {
            Assert.Skip("There is no Python here.");
        }
    }
}
