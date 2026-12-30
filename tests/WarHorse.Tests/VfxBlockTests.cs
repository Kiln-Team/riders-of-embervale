// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The effects in blocks/vfx.json, the names the code and the clips use for them, and what they cost.</summary>
public sealed class VfxBlockTests
{
    /// <summary>Kiln's names for effects (docs: a block's GUID comes from its name).</summary>
    private static readonly Guid Kiln = new("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77");
    private static readonly string Root = FindRoot();
    private static readonly AirMarks Marks = Mounts.Find("pegasus")!.Air!.Marks;
    private static readonly Dictionary<string, JsonElement> Effects =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "vfx.json"))).RootElement.GetProperty("vfx").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value);

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("repository root not found");
    }

    private static Guid Named(string look)
    {
        byte[] space = Kiln.ToByteArray(bigEndian: true), hash = SHA1.HashData([.. space, .. Encoding.UTF8.GetBytes($"kiln-warhorse:vfx:{look}")]);
        hash[6] = (byte)(hash[6] & 0x0F | 0x50);
        hash[8] = (byte)(hash[8] & 0x3F | 0x80);
        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }

    private static double Number(JsonElement of, string name, double without = 0) =>
        of.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Max(v => v.GetDouble()) : value.GetDouble() : without;

    private sealed record Part(double Burst, double Rate, double Starts, double Pours, double Lives)
    {
        /// <summary>At most this many of its particles are there, <paramref name="t"/> seconds after the effect began.</summary>
        internal double Alive(double t) =>
            (t >= Starts && t <= Starts + Lives ? Burst : 0) + Rate * Math.Max(0, Math.Min(t, Starts + Pours) - Math.Max(Starts, t - Lives));
    }

    private static Part[] Parts(string look) => Effects[look].GetProperty("particles").EnumerateArray().Select(p => new Part(Number(p, "burst"),
        Number(p, "rate"), Number(p, "delay"), Number(p, "duration", double.PositiveInfinity), Number(p, "lifetime"))).ToArray();

    private static double Ends(string look) => Parts(look).Max(p => p.Rate > 0 ? p.Starts + p.Pours + p.Lives : p.Starts + p.Lives);

    private sealed record Event(string Clip, double At, Guid Look, string Slot, bool Attach);

    private static (Event[] Events, Dictionary<string, bool> Loops) Clips()
    {
        using var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "cook.json")));
        // Its clips for the stable are a step of their own, without effects.
        var step = recipe.RootElement.GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("op").GetString() == "clips" && s.GetProperty("skeleton").GetString() == "warhorse" && s.GetProperty("clips").TryGetProperty("warhorse.walk", out _));
        var events = new List<Event>();
        var loops = new Dictionary<string, bool>();
        foreach (var clip in step.GetProperty("clips").EnumerateObject())
        {
            loops[clip.Name] = clip.Value.TryGetProperty("loop", out var loop) && loop.GetBoolean();
            if (!clip.Value.TryGetProperty("events", out var on)) continue;
            foreach (var e in on.EnumerateArray())
                if (e.TryGetProperty("vfx", out var look))
                    events.Add(new(clip.Name, e.GetProperty("at").GetDouble(), look.GetGuid(), e.GetProperty("slot").GetString()!,
                        !e.TryGetProperty("attach", out var attach) || attach.GetBoolean()));
        }
        return ([.. events], loops);
    }

    [Fact]
    public void CodeAndBlocksKnowTheSameEffects()
    {
        Assert.Equal(Effects.Keys.Order(), HorseLooks.OnClips.Concat(HorseLooks.FromMoments).Concat(HorseLooks.OnScreens).Concat(HorseLooks.OverGround).Order());
        Assert.All(Effects.Keys, look => Assert.Equal(Named(look), HorseLooks.Id(look).Guid));
    }

    [Fact]
    public void TheClipsUseEveryEffectMadeForThemAndNoOther()
    {
        var used = Clips().Events.Select(e => e.Look).Distinct().Order();
        Assert.Equal(HorseLooks.OnClips.Select(Named).Order(), used);
    }

    [Fact]
    public void DustStaysWhereTheHoofFellAndBreathGoesWithTheHead()
    {
        string[] follow = ["hoof-skid", "kick-swing", "breath", "breath-hard"];
        var following = follow.Select(Named).ToHashSet();
        Assert.All(Clips().Events, e => Assert.True(e.Attach == following.Contains(e.Look), $"{e.Clip} {e.At}"));
        Assert.All(Clips().Events.Where(e => e.Look == Named("breath") || e.Look == Named("breath-hard")), e => Assert.Equal("Generic01", e.Slot));
    }

    [Fact]
    public void TexturesAndShadersAreInTheRepository()
    {
        foreach (var (look, effect) in Effects)
            foreach (var part in effect.GetProperty("particles").EnumerateArray())
            {
                Assert.True(File.Exists(Path.Combine(Root, part.GetProperty("texture").GetString()!)), look);
                if (part.TryGetProperty("shader", out var shader)) Assert.True(File.Exists(Path.Combine(Root, shader.GetProperty("file").GetString()!)), look);
            }
    }

    [Fact]
    public void OnlyArrivingAndGettingUpGiveLight()
    {
        Assert.Equal(["arrive-burst", "arrive-gather", "revive-rise"], Effects.Where(e => e.Value.TryGetProperty("light", out _)).Select(e => e.Key).Order());
        Assert.All(Effects.Values.Where(e => e.TryGetProperty("light", out _)), e => Assert.InRange(e.GetProperty("light").GetProperty("lifetime").GetDouble(), 0.5, 2));
    }

    /// <summary>
    /// Dust that isn't lit glows at night. Embers and sparks that don't take the camera's exposure out ("emissive") drown at noon and dazzle at
    /// midnight. So each particle has one of the two, and what glows keeps to the strength that More Spells' effects have in the game.
    /// </summary>
    [Fact]
    public void EverythingTakesTheLightOfTheWorldOrGlowsAlikeByDayAndNight()
    {
        foreach (var (look, effect) in Effects)
            foreach (var part in effect.GetProperty("particles").EnumerateArray())
            {
                var lit = part.TryGetProperty("lit", out var takes) && takes.GetBoolean();
                var glows = Number(part, "emissive") == 1;
                Assert.True(lit != glows, look);
                if (part.GetProperty("texture").GetString() == "vfx/clod.png") Assert.True(lit, look);
                if (glows) Assert.InRange(Number(part, "intensity", 1), 0.5, 4);
            }
    }

    /// <summary>Left to itself Kiln keeps room for sixteen times the particles, in every running effect.</summary>
    [Fact]
    public void RoomIsKeptForTheParticlesThereAreAndNoMore()
    {
        foreach (var look in Effects.Keys.Except([Marks.Streak!.Look]))
            foreach (var (part, room) in Parts(look).Zip(Effects[look].GetProperty("particles").EnumerateArray(), (p, e) => (p, Number(e, "maxCount"))))
            {
                var most = part.Burst + part.Rate * Math.Min(part.Lives, part.Pours);
                Assert.InRange(room, Math.Ceiling(most), most + 3);
            }
    }

    /// <summary>
    /// The line behind a wing's tip is one piece for every picture, whatever the frame rate: a burst of one in a loop that no picture is short enough
    /// for. Without room for a piece the line would have holes; without the shader the pieces must not be seen at all.
    /// </summary>
    [Fact]
    public void ALineIsOnePieceForEveryPicture()
    {
        var parts = Effects[Marks.Streak!.Look].GetProperty("particles").EnumerateArray().ToArray();
        Assert.Equal(3, parts.Length);
        for (var third = 0; third < 3; third++)
        {
            var part = parts[third];
            Assert.True(part.GetProperty("loop").GetBoolean());
            Assert.Equal((1.0, 0.0, 0.0), (Number(part, "burst"), Number(part, "rate"), Number(part, "alpha")));
            Assert.InRange(Number(part, "duration"), 0.0001, 0.002);
            var constants = part.GetProperty("shader").GetProperty("constants").EnumerateArray().Select(c => c.GetDouble()).ToArray();
            Assert.Equal((third, Number(part, "lifetime")), (constants[6], constants[3]));
            Assert.InRange(Number(part, "maxCount"), 240 * constants[3], 300 * constants[3]);
        }
    }

    /// <summary>What the shader reads out of the four numbers of a running effect is what the code puts in, and the texture's ends fade as far as it lets a piece reach.</summary>
    [Fact]
    public void TheLinesShaderTheCodeAndTheTextureSayTheSame()
    {
        var shader = File.ReadAllText(Path.Combine(Root, "shaders", "trail.hlsl"));
        Assert.Contains("(float3(c.play.size, c.play.speed, c.play.brightness) - 4.0f) * 2048.0f", shader, StringComparison.Ordinal);
        Assert.Contains("c.play.tint * 2.0f - 1.0f", shader, StringComparison.Ordinal);
        Assert.Contains("strong > 0.02f", shader, StringComparison.Ordinal);
        Assert.Equal(0.02, AirTrail.Seen);
        Assert.Contains("REACH = 0.12f", shader, StringComparison.Ordinal);
        Assert.Contains("JOINT = 0.12 ", File.ReadAllText(Path.Combine(Root, "art", "vfx", "make_textures.py")), StringComparison.Ordinal);
        using var bodies = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", "pegasus.bodies.json")));
        var text = bodies.RootElement.GetRawText();
        Assert.Matches("\"Generic04\":\\s*\"wing_primary08_tip_L\"", text);
        Assert.Matches("\"Generic05\":\\s*\"wing_primary08_tip_R\"", text);
    }

    /// <summary>The numbers of a running effect mean something else to these shaders than their names say; code and shader have to agree on what.</summary>
    [Fact]
    public void TheShadersOfTheAirReadWhatTheCodeSays()
    {
        string Shader(string name) => File.ReadAllText(Path.Combine(Root, "shaders", name));
        var (rush, air) = (Shader("rush.hlsl"), Shader("air.hlsl"));
        Assert.Contains("(float3(c.play.size, c.play.speed, c.play.brightness) - 4.0f) * 2048.0f", rush, StringComparison.Ordinal);
        Assert.Contains("c.play.tint * 2.0f - 1.0f", rush, StringComparison.Ordinal);
        Assert.Contains($"SLOWEST = {Marks.RushFrom:0.0}f", rush, StringComparison.Ordinal);
        Assert.Contains($"min(c.play.speed, 16.0f) * {AirBurst.SpeedScale:0.0}f", air, StringComparison.Ordinal);
        foreach (var look in new[] { Marks.Rush!.Look, Marks.Gust!.Look, Marks.Vapour!.Look })
            foreach (var part in Effects[look].GetProperty("particles").EnumerateArray())
            {
                Assert.Equal(0, Number(part, "alpha", 1));                                       // without the shader nothing is seen
                Assert.Equal(Marks.RushFull, part.GetProperty("shader").GetProperty("constants")[7].GetDouble());
            }
    }

    [Fact]
    public void AnEffectIsStoppedNoSoonerThanItsLastParticleGoes()
    {
        foreach (var look in HorseLooks.FromMoments.Append(HorseLooks.CrashDust).Except([HorseLooks.DownedEmbers]))
            Assert.InRange(HorseEffectDirector.Lasts[look], Ends(look), Ends(look) + 0.6);
        Assert.Equal(double.PositiveInfinity, Ends(HorseLooks.DownedEmbers));
        AirEffect?[] air = [Marks.Press, Marks.Flash, Marks.Loose, Marks.Breath, .. Marks.Ground!.Effects];
        foreach (var effect in air) Assert.InRange(effect!.Lasts, Ends(effect.Look), Ends(effect.Look) + 0.6);
        Assert.Equal(HorseLooks.OverGround.Order(), Marks.Ground.Effects.Select(e => e.Look).Order());
        Assert.All(new[] { Marks.Rush!.Look, Marks.Gust!.Look, Marks.Vapour!.Look }, look => Assert.Equal(double.PositiveInfinity, Ends(look)));     // these run while the flight is worth it
        Assert.All(HorseLooks.OnClips, look => Assert.InRange(Ends(look), 0.1, 3.5));  // nobody stops these: they end by themselves
    }

    /// <summary>Few and short: what comes once in a long while may be rich, what every hoof and every blow starts may not.</summary>
    [Fact]
    public void NoEffectIsBeyondWhatItsMomentIsWorth()
    {
        string[] rare = [HorseLooks.ArriveGather, HorseLooks.ArriveBurst, HorseLooks.ArriveTrail, HorseLooks.LeaveScatter, HorseLooks.DownedEmbers, HorseLooks.ReviveRise];
        foreach (var look in Effects.Keys)
        {
            var most = Enumerable.Range(0, 300).Max(i => Parts(look).Sum(p => p.Alive(i * 0.05)));
            Assert.InRange(Parts(look).Length, 1, rare.Contains(look) ? 7 : 5);
            // What rushes past is there once on a screen, for who sits on it.
            Assert.InRange(most, 1, rare.Contains(look) ? 430 : look == Marks.Rush!.Look ? 170 : look == Marks.Vapour!.Look ? 65 : 50);
        }
        Assert.InRange(Effects.Count, 1, 36);  // all mods together have some 470 effects
    }

    /// <summary>The gaits are what runs all the time: at most this many particles and running effects for one horse, every one living its longest.</summary>
    [Theory]
    [InlineData("walk", 20, 5)]
    [InlineData("trot", 45, 8)]
    [InlineData("canter", 80, 11)]
    [InlineData("gallop", 180, 13)]
    public void AHorseAtAGaitStaysWithinItsBudget(string gait, int particles, int effects)
    {
        var (events, loops) = Clips();
        var clip = loops.Keys.Single(c => c.EndsWith($".{gait}", StringComparison.Ordinal));
        Assert.True(loops[clip]);
        var looks = HorseLooks.OnClips.ToDictionary(Named);
        var beats = events.Where(e => e.Clip == clip).OrderBy(e => e.At).ToArray();
        // A round of the clip, from the way its first beats repeat.
        var first = beats.Where(b => b.Slot == beats[0].Slot).Select(b => b.At).ToArray();
        var stride = first[2] - first[1];
        var strides = first.Length;
        double most = 0, running = 0;
        for (var t = 0.0; t < stride; t += 0.01)
        {
            double alive = 0, open = 0;
            foreach (var beat in beats)
                for (var round = 0; round < 8; round++)
                {
                    var age = t + round * stride * strides - beat.At;
                    if (age < 0 || age > Ends(looks[beat.Look])) continue;
                    open++;
                    alive += Parts(looks[beat.Look]).Sum(p => p.Alive(age));
                }
            most = Math.Max(most, alive);
            running = Math.Max(running, open);
        }
        Assert.InRange(most, 1, particles);
        Assert.InRange(running, 1, effects);
    }
}
