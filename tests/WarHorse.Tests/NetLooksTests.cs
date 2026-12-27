// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the net of the Dragon Trap throws up: blocks/dragon-net.vfx.json, and its places in shaders/net_places.hlsli as shaders/net.hlsl reads them.</summary>
public sealed class NetLooksTests
{
    private static readonly string Root = AssetAndProjectTests.RepoRoot;
    private static readonly Dictionary<string, JsonElement> Blocks = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "dragon-net.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip })
        .RootElement.GetProperty("vfx").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
    private static readonly string Written = File.ReadAllText(Path.Combine(Root, "shaders", "net_places.hlsli"));

    private sealed record Place(double X, double Y, double Z, double Second, double Hard, double Fast);
    private static readonly Place[] Places = [.. Regex.Matches(Written, @"uint2\(0x([0-9a-f]{8})u, 0x([0-9a-f]{8})u\)").Select(m =>
    {
        var (a, b) = (uint.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture), uint.Parse(m.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        return new Place((a & 2047) / 51.0 - 20, (a >> 22) * .01, (a >> 11 & 2047) / 51.0 - 24, (b & 4095) * .002, (b >> 28) * .1, (b >> 18 & 31) * .5);
    })];
    private static readonly Dictionary<string, (int First, int Many)> Groups = Regex.Matches(Written, @"^//   (\w+) +(\d+) +(\d+)", RegexOptions.Multiline)
        .ToDictionary(m => m.Groups[1].Value, m => (int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)));

    private static double Number(JsonElement of, string name, double without = 0) =>
        of.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Max(v => v.GetDouble()) : value.GetDouble() : without;
    private static double[] Told(JsonElement part) => [.. part.GetProperty("shader").GetProperty("constants").EnumerateArray().Select(v => v.GetDouble())];
    private static IEnumerable<(string Look, JsonElement Part)> Parts => Blocks.SelectMany(b => b.Value.GetProperty("particles").EnumerateArray().Select(p => (b.Key, p)));

    /// <summary>The groups a part takes its places from: one, or one for each number0 its effect knows.</summary>
    private static (int First, int Many)[] From(string look, JsonElement part)
    {
        var said = Told(part)[1];
        var (first, many) = ((int)(Math.Abs(said) + .001), (int)Math.Round(Math.Abs(said) * 100 % 100));
        return [.. Enumerable.Range(0, said > 0 ? 1 : look == NetLooks.Falls ? 2 : 3).Select(k => (first + k * many, many))];
    }

    private static Place[] Group(string name) => Places[Groups[name].First..(Groups[name].First + Groups[name].Many)];
    /// <summary>Some parts are there for number0 = 0 alone, some for all others (shaders/net.hlsl, user0.x).</summary>
    private static bool Plays(JsonElement part, int number0) => ((int)Told(part)[0] / 64 % 4) switch { 2 => number0 == 0, 3 => number0 != 0, _ => true };

    [Fact]
    public void CodeAndBlocksKnowTheSameEffects() => Assert.Equal(NetLooks.Effects.Order(), Blocks.Keys.Order());

    [Fact]
    public void EveryPartHasItsPlaces()
    {
        Assert.Equal(Places.Length, Groups.Values.Sum(g => g.Many));
        Assert.Contains($"Last = {Places.Length - 1}u;", Written, StringComparison.Ordinal);
        Assert.All(Parts, p => Assert.All(From(p.Look, p.Part), g => Assert.Contains(g, Groups.Values)));
        Assert.Equal(Groups.Values.Order(), Parts.SelectMany(p => From(p.Look, p.Part)).Distinct().Order());
    }

    /// <summary>Where and when its bars go into the ground and come out again, as the net's own clips have it. Metres from her root; her left is below 0 in the game.</summary>
    [Fact]
    public void TheEarthFliesWhereTheBarsAre()
    {
        (double X, double Z)[] left = [(-7.5, -.9), (-7.8, -3.5), (-7.9, -5.9), (-7.9, -8)], right = [(7.6, -2.5), (7.8, -4.5), (7.9, -6.3), (7.9, -8.1)], behind = [(-4.9, -8.9), (4.9, -8.9)];
        void Same(string group, (double X, double Z)[] at, double[] seconds, int from = 0)
        {
            foreach (var ((x, z), k) in at.Select((p, k) => (p, k)))
            {
                var place = Places[Groups[group].First + from + k];
                Assert.Equal(0, place.Y);
                Assert.InRange(Math.Abs(place.X - x) + Math.Abs(place.Z - z), 0, .03);
                Assert.InRange(Math.Abs(place.Second - seconds[k]), 0, .002);
            }
        }
        Same("Digs", [.. left, .. right, .. behind], [1.02, 1.02, 1.04, 1.07, 1.02, 1.03, 1.05, 1.07, 1.12, 1.12]);
        Same("Gives", left, [.06, .11, .16, .21]);
        foreach (var group in (string[])["Out", "OutHalf", "OutWhole"]) Same(group, [.. right, .. behind], [2.95, 2.95, 2.96, 3, 3, 3]);
        Same("OutWhole", left, [2.95, 2.96, 2.97, 2.98], 6);
        Assert.All(Places[(Groups["Out"].First + 6)..(Groups["Out"].First + 10)].Concat(Places[(Groups["OutHalf"].First + 6)..(Groups["OutHalf"].First + 10)]), p => Assert.Equal(0, p.Hard));     // her left side of it lies there already
    }

    /// <summary>With the effects at Reduced (0.6 of the pieces) every bar still has its clod: piece 0 belongs to the first place, piece 1 to the second, and so on round.</summary>
    [Fact]
    public void ReducedLeavesNoPlaceEmpty() => Assert.All(Parts, p => Assert.True(Math.Floor(Number(p.Part, "burst") * .6) >= From(p.Look, p.Part)[0].Many || Number(p.Part, "burst") == 1, $"{p.Look} {p.Part}"));

    /// <summary>Kiln ends an effect after its duration and its longest life, so the duration has to reach to the last place's second.</summary>
    [Fact]
    public void TheLastPieceIsNotCutOff() => Assert.All(Parts, p =>
        Assert.True(Number(p.Part, "duration") >= From(p.Look, p.Part).Max(g => Places[g.First..(g.First + g.Many)].Where(x => x.Hard > 0).Max(x => x.Second)) + Told(p.Part)[7], $"{p.Look} {p.Part}"));

    /// <summary>Beaten under the net, second 0 of the clip is <see cref="NetLooks.Beaten"/>: everything of that is still to come, and at once.</summary>
    [Fact]
    public void BeatenItBurstsAtOnce()
    {
        foreach (var group in (string[])["OutHalf", "OutWhole", "BurstsHalf", "BurstsWhole", "RagsHalf", "RagsWhole"])
            Assert.All(Places[Groups[group].First..(Groups[group].First + Groups[group].Many)].Where(p => p.Hard > 0), p => Assert.InRange(p.Second - NetLooks.Beaten, .03, group.StartsWith("Rags", StringComparison.Ordinal) ? 1.8 : .1));
        Assert.All(Places[Groups["Rips"].First..(Groups["Rips"].First + Groups["Rips"].Many)], p => Assert.True(p.Second < NetLooks.Beaten - .03));
    }

    [Fact]
    public void ItLooksAndCostsAsTheOthersDo()
    {
        foreach (var (look, part) in Parts)
        {
            Assert.True((part.TryGetProperty("lit", out var lit) && lit.GetBoolean()) != (Number(part, "emissive") == 1), look);
            Assert.Equal(Number(part, "burst"), Number(part, "maxCount"));
            Assert.True(File.Exists(Path.Combine(Root, part.GetProperty("texture").GetString()!)), look);
            Assert.Equal("shaders/build/net.spv", part.GetProperty("shader").GetProperty("file").GetString());
        }
        Assert.True(File.Exists(Path.Combine(Root, "shaders", "build", "net.spv")));
        Assert.All(Blocks, b => Assert.True(b.Value.TryGetProperty("cullDistance", out _), b.Key));
    }

    /// <summary>About 500 at once is what the fight can spare for it, and she tears loose harder than she was pulled down.</summary>
    [Fact]
    public void NeverMoreThanFiveHundredAtOnce()
    {
        double Most(string look, int number0) => Enumerable.Range(0, 160).Max(step => Parts.Where(p => p.Look == look && Plays(p.Part, number0)).Sum(p =>
        {
            var (group, told, lives) = (From(look, p.Part), Told(p.Part), p.Part.GetProperty("lifetime").EnumerateArray().Average(v => v.GetDouble()));
            var (first, many) = group[group.Length > 1 ? number0 : 0];
            var over = number0 > 0 && look == NetLooks.Tears ? NetLooks.Beaten : 0;
            return Enumerable.Range(0, (int)Number(p.Part, "burst")).Select(i => Places[first + i % many])
                .Count(x => x.Hard > 0 && x.Second >= over && step * .05 - (x.Second + told[7] / 2) is >= 0 and var age && age < lives);
        }));
        foreach (var look in NetLooks.Effects)
            foreach (var number0 in Enumerable.Range(0, look == NetLooks.Tears ? 3 : look == NetLooks.Falls ? 2 : 1))
                Assert.InRange(Most(look, number0), 1, 500);
        Assert.True(Most(NetLooks.Tears, 0) > 1.3 * Most(NetLooks.Falls, 0));
    }

    /// <summary>Tons of her strike the ground at 1.33 to 1.40 of net_falls: a wall of dust runs out from under her, 10 to 12 m from her root on both sides, less of it before her head. As she tears loose the wings throw it farther.</summary>
    [Fact]
    public void DustRunsOutFromUnderHer()
    {
        double Reaches(Place p, double share) => Math.Sqrt(p.X * p.X + p.Z * p.Z) + p.Fast * share / 2.3;
        double Share(string look, string group) => Parts.Where(p => p.Look == look && (int)Told(p.Part)[1] == Groups[group].First && (int)Told(p.Part)[0] % 32 == 6).Select(p => Told(p.Part)[4]).Single();
        var (under, opens) = (Group("Under"), Group("Opens"));
        Assert.All(under.Concat(Group("Flanks")), p => Assert.InRange(p.Second, 1.33, 1.42));
        Assert.All(opens, p => Assert.InRange(p.Second, 2.95, 3.1));
        Assert.All(under.Where(p => p.Z < 2), p => Assert.InRange(Reaches(p, Share(NetLooks.Falls, "Under")), 10, 12.5));
        Assert.All(under.Where(p => p.Z > 3.2), p => Assert.InRange(p.Hard, .5, .75));
        Assert.True(opens.Average(p => Reaches(p, Share(NetLooks.Tears, "Opens"))) > under.Average(p => Reaches(p, Share(NetLooks.Falls, "Under"))));
        // Both leave a haze that hangs three seconds and more.
        foreach (var (look, group) in (ReadOnlySpan<(string, string)>)[(NetLooks.Falls, "Hangs"), (NetLooks.Tears, "HangsLoose")])
            Assert.Contains(Parts, p => p.Look == look && (int)Told(p.Part)[1] == Groups[group].First && p.Part.GetProperty("lifetime").EnumerateArray().Min(v => v.GetDouble()) > 3);
    }

    /// <summary>The slope is laid through the three spots the code looks at: the shader has to reckon with the same ones.</summary>
    [Fact]
    public void TheGroundIsLookedAtWhereTheShaderThinks()
    {
        var shader = File.ReadAllText(Path.Combine(Root, "shaders", "net.hlsl"));
        var (ahead, left, right) = (NetLooks.Ground[0], NetLooks.Ground[1], NetLooks.Ground[2]);
        Assert.Equal((0, -right.Right, left.Ahead), (ahead.Right, left.Right, right.Ahead));
        string Written(double number) => number.ToString("0.0###", CultureInfo.InvariantCulture) + "f";
        Assert.Contains($"p.x * (right - left) / {Written(right.Right - left.Right)} + (p.y > 0.0f ? p.y * ahead / {Written(ahead.Ahead)} : -p.y * (left + right) / {Written(-2 * (double)left.Ahead)})", shader, StringComparison.Ordinal);
        Assert.Equal((1.5f, -4, 0), (NetLooks.Rises(101.5f, 100), NetLooks.Rises(50, 100), NetLooks.Rises(float.NaN, 100)));
    }
}
