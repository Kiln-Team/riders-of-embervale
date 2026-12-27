// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The stars of the dragon's armor: blocks/dragon-night.vfx.json, shaders/night.hlsl with its tables, and <see cref="NightStars"/> that tells them how her wings lie.</summary>
public sealed class NightStarsTests
{
    private static readonly string Root = AssetAndProjectTests.RepoRoot;
    private static readonly Dictionary<string, JsonElement> Blocks = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "dragon-night.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip })
        .RootElement.GetProperty("vfx").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
    private static readonly string Shader = File.ReadAllText(Path.Combine(Root, "shaders", "night.hlsl")), Tables = File.ReadAllText(Path.Combine(Root, "shaders", "night_stars.hlsli"));

    private static double Number(JsonElement of, string name, double without = 0) =>
        of.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Max(v => v.GetDouble()) : value.GetDouble() : without;

    /// <summary>A table of the shader: the numbers between its braces.</summary>
    private static double[] Table(string name) =>
        [.. Regex.Matches(Regex.Match(Tables, $@" {name}\[\d+\] = \{{(.*?)\}};", RegexOptions.Singleline).Groups[1].Value, @"-?\d+(\.\d+)?(?=[uf])").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))];

    private static readonly double[] Of = Table("Of"), Middle = Table("Middle"), A = Table("StarA"), B = Table("StarB");

    private static Vector3 Unpack(double packed)
    {
        var v = (uint)packed;
        return new Vector3((v & 1023) - 512f, (v >> 10 & 1023) - 512f, (v >> 20 & 1023) - 512f) / 511f;
    }

    /// <summary>What star() of the shader does.</summary>
    private static Vector3 Star(NightFigure figure, int star, ReadOnlySpan<float> six, float size)
    {
        var (n, f) = (4 * ((int)Of[4 * figure.Index] + star), 4 * figure.Index);
        var p = new Vector3((float)Middle[f], (float)Middle[f + 1], (float)Middle[f + 2]) + Unpack(A[n]) * (float)Middle[f + 3];
        for (var i = 0; i < 6; i++) p += Unpack(i < 3 ? A[n + 1 + i] : B[n + i - 3]) * six[i];
        return p * size;
    }

    private static IEnumerable<(string Clip, float Size, Dictionary<Slot, (WorldPosition At, Quaternion Turn)> Slots, JsonElement Stars)> Poses()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "tests", "WarHorse.Tests", "NightStars.poses.json")));
        foreach (var pose in file.RootElement.GetProperty("poses").EnumerateArray())
            yield return (pose.GetProperty("clip").GetString()!, pose.GetProperty("size").GetSingle(), pose.GetProperty("slots").EnumerateObject().ToDictionary(s => Enum.Parse<Slot>(s.Name), s =>
            {
                var v = s.Value.EnumerateArray().Select(x => x.GetDouble()).ToArray();
                return (new WorldPosition(v[0], v[1], v[2]), new Quaternion((float)v[3], (float)v[4], (float)v[5], (float)v[6]));
            }), pose.GetProperty("stars").Clone());
    }

    /// <summary>In poses out of her clips, somewhere in the world, whatever way she looks and however big she is: what the code tells the shader puts the light on the painted stars.</summary>
    [Fact]
    public void EveryStarLightsUpWhereItIsPainted()
    {
        var off = new List<double>();
        Span<float> six = stackalloc float[NightFigure.Numbers];
        foreach (var (clip, size, slots, stars) in Poses())
            foreach (var figure in NightStars.Figures)
            {
                Assert.True(figure.Lies(slots, size, six));
                var (at, turn) = slots[figure.On];
                var i = 0;
                foreach (var painted in stars.GetProperty(figure.Name).EnumerateArray())
                {
                    var v = painted.EnumerateArray().Select(x => x.GetDouble()).ToArray();
                    var p = Vector3.Transform(Star(figure, i++, six, size), turn);
                    off.Add(new Vector3((float)(at.X + p.X - v[0]), (float)(at.Y + p.Y - v[1]), (float)(at.Z + p.Z - v[2])).Length() / size);
                    Assert.True(off[^1] < 0.5, $"{clip} {figure.Name} {i - 1}: {off[^1]:0.00} m");
                }
                Assert.Equal((int)Of[4 * figure.Index + 1], i);
            }
        Assert.InRange(off.Average(), 0, 0.06);
    }

    [Fact]
    public void WithoutOneOfHerSlotsNothingIsTold()
    {
        var (_, size, slots, _) = Poses().First();
        Span<float> six = stackalloc float[NightFigure.Numbers];
        Assert.Equal(11, NightStars.Slots.Count);
        Assert.Equal(NightStars.Slots.Order(), slots.Keys.Order());
        foreach (var slot in NightStars.Slots)
        {
            var less = slots.Where(s => s.Key != slot).ToDictionary();
            foreach (var figure in NightStars.Figures.Concat(NightStars.Ways)) Assert.Equal(!figure.Slots.Contains(slot), figure.Lies(less, size, six));
        }
        Assert.False(NightStars.Figures[0].Lies(slots, 0, six));
    }

    /// <summary>A pose no clip has, or a slot that is nowhere: the numbers stay within what they ever were.</summary>
    [Fact]
    public void NoPoseThrowsAStarAcrossTheSky()
    {
        var (_, _, slots, _) = Poses().First();
        Span<float> six = stackalloc float[NightFigure.Numbers];
        foreach (var where in new[] { 1e6, -1e6, double.NaN })
        {
            var wild = slots.ToDictionary(s => s.Key, s => s.Key == Slot.Chest ? (new WorldPosition(where, 0, 0), s.Value.Turn) : s.Value);
            foreach (var figure in NightStars.Figures)
            {
                Assert.True(figure.Lies(wild, 1, six));
                foreach (var number in six) Assert.InRange(number, -12, 12);
            }
        }
    }

    [Fact]
    public void ShaderTablesAndCodeCountAlike()
    {
        Assert.Equal(10, NightStars.Figures.Count + NightStars.Ways.Count);
        Assert.Contains($"Figures = {NightStars.Figures.Count + NightStars.Ways.Count}u, Numbers = {NightFigure.Numbers}u, WayPoints = 9u", Tables, StringComparison.Ordinal);
        Assert.Equal(Enumerable.Range(0, 10), NightStars.Figures.Concat(NightStars.Ways).Select(f => f.Index));
        Assert.Equal((A.Length, 4 * (Of[36] + Of[37])), (B.Length, A.Length));
        Assert.Equal("dragon", NightStars.Unfinished.Name);
        var lost = int.Parse(Regex.Match(Tables, @"Lost = (\d+)u").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.All(Enumerable.Range(0, A.Length / 4), i => Assert.Equal(i == (int)Of[4 * NightStars.Unfinished.Index] + lost, B[4 * i + 3] >= 1 << 24));
        // Which star twinkles is a star the figure has, and never the one that is missing.
        foreach (var figure in NightStars.Figures)
        {
            Assert.Equal(6, figure.Bright.Distinct().Count());
            Assert.All(figure.Bright, b => Assert.InRange(b, 0, (int)Of[4 * figure.Index + 1] - 1));
            // number0 carries both: which figure, and how far or which star. A float has room for it.
            Assert.Equal((figure.Index, 3f), ((int)(figure.First(3) / 32), figure.First(3) % 32));
            Assert.Equal(1.37f, figure.First(1.37) % 32, 0.0001f);
        }
        Assert.DoesNotContain((byte)lost, NightStars.Unfinished.Bright);
        Assert.Contains($"Ready = {DragonCharge.Ready:0.0}f, Full = {DragonCharge.Full:0.0}f", Shader, StringComparison.Ordinal);
    }

    /// <summary>The shader's own seconds: the last figure burns just before all of her fire is there, and the dark after it is over before the code ends it.</summary>
    [Fact]
    public void TheLastFigureBurnsWhenTheFireIsReadyAndTheDarkEndsBeforeItIsEnded()
    {
        double Said(string name) => double.Parse(Regex.Match(Shader, $@"{name} = ([\d.]+)f").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.InRange(0.04 + Said("Between") * 7 + Said("Runs") + 0.08, DragonCharge.Full - 0.1, DragonCharge.Full);
        Assert.Contains("back = 0.7f + 1.8f *", Shader, StringComparison.Ordinal);
        Assert.InRange(NightStars.Dark, 0.7 + 1.8 + 0.5, 3.2);
        Assert.Contains("late = 0.35f *", Shader, StringComparison.Ordinal);
        Assert.InRange(NightStars.LetGo, 0.35 + 0.15, 0.7);
        Assert.Equal((2f, 0f), NightStars.Told(DragonCharge.Full, null, false));
        Assert.Equal((3f, 1f), NightStars.Told(5, 1, true));
        Assert.Equal((1f, -0.2f), NightStars.Told(DragonCharge.Ready, 0.2, false));
        Assert.True(NightStars.Told(1, 0, true)!.Value.Ended > 0);                    // it did end, also in the same moment
        Assert.Null(NightStars.Told(2, NightStars.Dark, true));
        Assert.Null(NightStars.Told(2, NightStars.LetGo, false));
    }

    [Fact]
    public void NoTwoNeighboursTwinkleTogether()
    {
        var by = new Random(4);
        var last = (Figure: -1, Before: -1);
        double time = 0;
        for (var i = 0; i < 2000; i++)
        {
            var next = NightStars.NextGlint(last, by);
            Assert.True(next.Figure != last.Figure && next.Figure != last.Before);
            Assert.Contains((byte)next.Star, NightStars.Figures[next.Figure].Bright);
            last = (next.Figure, last.Figure);
            time += next.After;
        }
        Assert.InRange(2000 / time, 2, 3);
        Assert.True(Number(Blocks[NightStars.Glint].GetProperty("particles")[0], "lifetime") < 2 * NightStars.GlintLeast);
    }

    [Fact]
    public void TheFasterTheDiveTheThickerTheTrail()
    {
        Assert.Equal((0f, 0f, 1f), (NightStars.Thick(0), NightStars.Thick(NightStars.WakeFrom), NightStars.Thick(90)));
        Assert.InRange(NightStars.Thick(60), 0.5f, 0.8f);
        Assert.Equal(3, NightStars.WakeAt.Count);
        Assert.Equal(NightStars.WakeAt[0].At, NightStars.WakeAt[1].At);              // the game mirrors her: a tip lies the same way in the slot of either hand
    }

    /// <summary>One of these moments is for its rider to find: what goes into the package or is read in the game says nothing of it.</summary>
    [Fact]
    public void NoTextTellsWhatIsForItsRiderToFind()
    {
        string[] texts = [.. new[] { "blocks/dragon-night.vfx.json", "blocks/dragon-armour.items.json", "content/dragon-armor.json" }.Select(file => File.ReadAllText(Path.Combine(Root, file))),
            .. new[] { "en", "fr", "de" }.SelectMany(language => new[] { DragonArmor.NameKey, DragonArmor.PowerKey }.Select(key => Texts.Get(language, key)))];
        foreach (var tells in new[] { "empty", "unfinished", "nobody is told", "gold ring", "missing star", "first night" })
            Assert.All(texts, text => Assert.DoesNotContain(tells, text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>What it costs and what it needs. No picture of its own; what glows glows alike by day and night, what hides takes the light of the world.</summary>
    [Fact]
    public void TheLooksKeepToTheirBudget()
    {
        Assert.Equal(NightStars.Effects.Order(), Blocks.Keys.Order());
        foreach (var (look, effect) in Blocks)
            foreach (var part in effect.GetProperty("particles").EnumerateArray())
            {
                var texture = part.GetProperty("texture").GetString()!;
                Assert.Contains(texture, new[] { "vfx/legend-l2/dot.png", "vfx/legend-l4/glow.png", "vfx/line.png", "vfx/streak.png" });
                Assert.True(File.Exists(Path.Combine(Root, texture)), look);
                Assert.Equal("shaders/build/night.spv", part.GetProperty("shader").GetProperty("file").GetString());
                var lit = part.TryGetProperty("lit", out var takes) && takes.GetBoolean();
                Assert.True(lit != (Number(part, "emissive") == 1), look);
                Assert.Equal(lit ? "alpha" : "additive", part.GetProperty("blend").GetString());
                if (!lit) Assert.InRange(Number(part, "intensity"), 0.5, 4);
                var most = Number(part, "burst") + Number(part, "rate") * Number(part, "lifetime");
                Assert.InRange(Number(part, "maxCount"), Math.Ceiling(most), most + 3);
            }
        double Most(string look) => Blocks[look].GetProperty("particles").EnumerateArray().Sum(p => Number(p, "maxCount"));
        Assert.InRange(Most(NightStars.Figure), 1, 130);
        Assert.InRange(NightStars.WakeAt.Count * Most(NightStars.Wake), 1, 215);
        Assert.All(new[] { NightStars.Glint, NightStars.Shoots, NightStars.Missing, NightStars.Moon }, look => Assert.InRange(Most(look), 1, 25));
        // Room for the most stars and lines a figure has, and with half of them ("Reduced") still for every star.
        var parts = Blocks[NightStars.Figure].GetProperty("particles");
        Assert.InRange(Enumerable.Range(0, 8).Max(f => Of[4 * f + 1]), 1, Number(parts[0], "burst") / 2);
        Assert.Equal(Enumerable.Range(0, 8).Max(f => Of[4 * f + 3]), Number(parts[1], "burst"));
    }
}
