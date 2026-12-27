// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the animals' moves stir up: blocks/animals.vfx.json, and the clips that start it (art/kit/stirs.py).</summary>
public sealed class AnimalEffectsTests
{
    private static readonly string[] Animals = ["croc", "fox", "leopard", "scorpion", "turtle"];
    private static readonly JsonSerializerOptions Loose = new() { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly string Root = FindRoot();
    private static readonly Dictionary<string, JsonElement> Own = Effects("animals.vfx.json");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("repository root not found");
    }

    private static Dictionary<string, JsonElement> Effects(string file) =>
        JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(Root, "blocks", file)), Loose).GetProperty("vfx").EnumerateObject().ToDictionary(p => p.Name, p => p.Value);

    private static Guid Named(string look)
    {
        byte[] space = new Guid("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77").ToByteArray(bigEndian: true), hash = SHA1.HashData([.. space, .. Encoding.UTF8.GetBytes($"kiln-warhorse:vfx:{look}")]);
        hash[6] = (byte)(hash[6] & 0x0F | 0x50);
        hash[8] = (byte)(hash[8] & 0x3F | 0x80);
        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }

    private static IEnumerable<(string Animal, string Clip, JsonElement Event)> Events()
    {
        using var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "cook.json")));
        foreach (var step in recipe.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "clips"))
            if (Animals.Contains(step.GetProperty("skeleton").GetString()))
                foreach (var clip in step.GetProperty("clips").EnumerateObject())
                    if (clip.Value.TryGetProperty("events", out var on))
                        foreach (var e in on.EnumerateArray())
                            yield return (step.GetProperty("skeleton").GetString()!, clip.Name, e.Clone());
    }

    /// <summary>From a slot its body doesn't set a clip plays nothing, and nobody is told: the scorpion's third and fourth legs were silent that way.</summary>
    [Fact]
    public void EveryEventOfAClipStartsAtASlotItsBodyHas()
    {
        var slots = Animals.ToDictionary(a => a, a => JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "blocks", $"{a}.bodies.json"))).RootElement.GetProperty("bodies").EnumerateObject()
            .Single().Value.GetProperty("slots").EnumerateObject().Select(s => s.Name).ToHashSet());
        Assert.Empty(Events().Where(e => e.Event.TryGetProperty("slot", out var slot) && !slots[e.Animal].Contains(slot.GetString()!)).Select(e => $"{e.Clip}: {e.Event.GetProperty("slot")}").Distinct());
    }

    [Fact]
    public void EveryEffectOnAClipIsOneOfOurs()
    {
        var known = Own.Keys.Concat(Effects("vfx.json").Keys).ToDictionary(Named);
        Assert.Empty(Events().Where(e => e.Event.TryGetProperty("vfx", out var look) && !known.ContainsKey(look.GetGuid())).Select(e => $"{e.Clip}: {e.Event.GetProperty("comment")}").Distinct());
    }

    [Fact]
    public void WhatTheEffectsNeedIsThereAndTheyEnd()
    {
        foreach (var (look, effect) in Own)
            foreach (var part in effect.GetProperty("particles").EnumerateArray())
            {
                double Number(string name) => !part.TryGetProperty(name, out var n) ? 0 : n.ValueKind == JsonValueKind.Array ? n.EnumerateArray().Max(v => v.GetDouble()) : n.GetDouble();
                Assert.True(File.Exists(Path.Combine(Root, part.GetProperty("texture").GetString()!)), look);
                if (part.TryGetProperty("shader", out var shader)) Assert.True(File.Exists(Path.Combine(Root, shader.GetProperty("file").GetString()!)), look);
                // Lit by the world, or glowing alike by day and night.
                Assert.True((part.TryGetProperty("lit", out var lit) && lit.GetBoolean()) != (Number("emissive") == 1), look);
                Assert.True(Number("maxCount") >= Number("burst") + Number("rate") * Math.Min(Number("duration"), Number("lifetime")), look);
                // Only what a status starts and ends itself goes round and round.
                Assert.True(look == "held-fast" == (part.TryGetProperty("loop", out var loop) && loop.GetBoolean()), look);
                Assert.True(look == "held-fast" || Number("rate") == 0 || Number("duration") > 0, look);
            }
    }

    /// <summary>Out of a great leap it comes down with dust at each paw, most of it under the fore paws, and that stays where it was made: without it the gallop's dust ended at the push-off.</summary>
    [Fact]
    public void AGreatLeapLandsInDustAtEveryPaw()
    {
        var landings = Events().Where(e => e.Clip.Split('.')[1].StartsWith("leap_land", StringComparison.Ordinal) && e.Event.TryGetProperty("vfx", out _)).GroupBy(e => e.Clip).ToList();
        Assert.Contains(landings, l => l.Key.StartsWith("leopard.", StringComparison.Ordinal));
        Assert.Contains(landings, l => l.Key.StartsWith("fox.", StringComparison.Ordinal));
        foreach (var landing in landings)
        {
            var dust = landing.OrderBy(e => e.Event.GetProperty("at").GetDouble()).ToList();
            Assert.Equal(["FootL", "FootR", "FootRL", "FootRR"], dust.Select(e => e.Event.GetProperty("slot").GetString()).Distinct().Order());
            Assert.All(dust, e => Assert.False(e.Event.GetProperty("attach").GetBoolean()));
            var first = landing.Key.StartsWith("leopard.", StringComparison.Ordinal) ? "leap-land" : "land-dust";
            Assert.All(dust.Take(2), e => Assert.Equal((first, true), (e.Event.GetProperty("comment").GetString(), e.Event.GetProperty("slot").GetString() is "FootL" or "FootR")));
        }
    }
}
