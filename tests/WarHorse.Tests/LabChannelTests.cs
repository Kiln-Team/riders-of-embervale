// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A lab's bot introduces itself with the versions of the mod's channels and knows their messages by number. When a version had moved on and the scripts under lab/ hadn't, the lab stopped at its first
/// step, or the bot heard nothing (12-26).</summary>
public sealed partial class LabChannelTests
{
    [GeneratedRegex("ChannelName = \"(kiln-warhorse:[a-z-]+)\"")]
    private static partial Regex Name();

    [GeneratedRegex("Network\\.Channel\\(ChannelName, version: \"([0-9]+)\"")]
    private static partial Regex Version();

    [GeneratedRegex("\\.Register<([A-Za-z]+)>")]
    private static partial Regex Message();

    /// <summary>In a script: a channel with its version, as a pair or in a table.</summary>
    [GeneratedRegex("\"(kiln-warhorse:[a-z-]+)\" *[,:] *\"([0-9]+)\"")]
    private static partial Regex Known();

    private static string Lab => Path.Combine(AssetAndProjectTests.RepoRoot, "lab");

    /// <summary>Each channel of the mod: its version, and its messages in the order they are registered, which is their number.</summary>
    private static Dictionary<string, (string Version, string[] Messages)> Channels()
    {
        Dictionary<string, (string, string[])> all = new(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AssetAndProjectTests.RepoRoot, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            if (Name().Match(text) is { Success: true } name && Version().Match(text) is { Success: true } version)
                all.Add(name.Groups[1].Value, (version.Groups[1].Value, [.. Message().Matches(text).Select(m => m.Groups[1].Value)]));
        }
        return all;
    }

    [Fact]
    public void TheBotsKnowTheVersionsOfTheChannels()
    {
        var channels = Channels();
        Assert.InRange(channels.Count, 7, 30);
        var said = Directory.EnumerateFiles(Lab, "*.py").SelectMany(f => Known().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Channel: m.Groups[1].Value, Version: m.Groups[2].Value))).ToList();
        Assert.InRange(said.Count, 4, 100);
        Assert.Equal([], said.Where(s => channels[s.Channel].Version != s.Version).Select(s => $"lab/{s.File} says {s.Channel} {s.Version}, the mod has {channels[s.Channel].Version}"));
    }

    [Theory]
    [InlineData("dragon_ride_lab.py", "VIEW", "kiln-warhorse:kit", "DragonRideView"), InlineData("dragon_ride_lab.py", "WORD", "kiln-warhorse:kit", "DragonRideWord")]
    [InlineData("dragon_ride_lab.py", "BREATH", "kiln-warhorse:dragon-show", "DragonBreathWord"), InlineData("dragon_ride_lab.py", "FELT", "kiln-warhorse:dragon-show", "DragonFeltWord")]
    [InlineData("dragon_ride_lab.py", "STRUCK", "kiln-warhorse:dragon-show", "DragonStruckWord"), InlineData("dragon_ride_lab.py", "FELLS", "kiln-warhorse:dragon-show", "DragonFellsWord")]
    [InlineData("own_dragon_lab.py", "VIEW", "kiln-warhorse:kit", "OwnDragonView"), InlineData("own_dragon_lab.py", "WORD", "kiln-warhorse:kit", "OwnDragonWord")]
    [InlineData("sting_lab.py", "HUD", "kiln-warhorse:kit", "WildHudMessage"), InlineData("sting_lab.py", "SAW", "kiln-warhorse:kit", "WildHudSeen")]
    [InlineData("whole_lab.py", "HUD", "kiln-warhorse:kit", "WildHudMessage"), InlineData("whole_lab.py", "SAW", "kiln-warhorse:kit", "WildHudSeen")]
    public void TheBotsKnowTheMessagesByTheirNumber(string script, string name, string channel, string message)
    {
        // "KIT, HUD, SAW = (..., ...), 4, 16": the numbers stand at the end, in the order of their names.
        var line = File.ReadLines(Path.Combine(Lab, script)).First(l => Regex.IsMatch(l, $"^([A-Z_]+, )*{name}(, [A-Z_]+)* = "));
        var (names, values) = (line.Split(" = ")[0].Split(", "), line.Split(" = ")[1].Split('#')[0].Trim().Split(", "));
        var number = int.Parse(values[values.Length - (names.Length - Array.IndexOf(names, name))], CultureInfo.InvariantCulture);
        Assert.Equal(message, Channels()[channel].Messages[number]);
    }
}
