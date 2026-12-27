// SPDX-License-Identifier: MIT
using System.Reflection;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Kiln reads the map of regions at the first question about it and says "pending" till then. Whoever waits for its word before asking waits
/// for ever: no herd ever came to a server where no other mod asked (lab, 12-23).</summary>
public sealed class WildMapTests : IDisposable
{
    public sealed class MapMod : Mod;

    private const BindingFlags Inner = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly FieldInfo Read = typeof(Biomes).GetField("Read", Inner)!, NameOf = typeof(Biomes).GetField("NameOf", Inner)!;
    private readonly object _read = Read.GetValue(null)!, _nameOf = NameOf.GetValue(null)!;
    private readonly KilnHarness _kiln = new();
    private readonly ModHandle _mod;
    private int _reads;

    public WildMapTests()
    {
        _mod = _kiln.Load<MapMod>(new ModManifest(HorseKinds.ModId));
        _kiln.Boot();
        Call("Forget");
        Call("ReportRow");
    }

    public void Dispose()
    {
        Read.SetValue(null, _read);
        NameOf.SetValue(null, _nameOf);
        Call("Forget");
        _kiln.Dispose();
    }

    private static void Call(string what) => typeof(Biomes).GetMethod(what, Inner)!.Invoke(null, null);

    /// <summary>The game's map: two cells of 8 m, grassland and one the game has no name for.</summary>
    private void Map(bool there = true)
    {
        byte[] map = [.. new[] { 0, 0, 2, 1, 8, 8, 2 }.SelectMany(BitConverter.GetBytes), (byte)Biome.Grassland, 200];
        Read.SetValue(null, (Func<byte[]?>)(() => { _reads++; return there ? map : null; }));
        NameOf.SetValue(null, (Func<byte, (Biome?, string)>)(raw => raw < 9 ? ((Biome)raw, "") : (null, "no such region")));
    }

    [Fact]
    public void TheMapIsAskedForWithoutWaitingForItsCapability()
    {
        Map();
        _kiln.As(_mod, () =>
        {
            Assert.Equal(CapabilityState.Pending, Capabilities.Get(Biomes.Capability).State);
            Assert.True(LiveWild.KnowsTheMap);
            Assert.Equal((CapabilityState.Available, 1), (Capabilities.Get(Biomes.Capability).State, _reads));
        });
    }

    [Fact]
    public void ARegionCountsFromTheFirstQuestionOnAndOneWithoutANameIsNoCountryForHorses()
    {
        Map();
        _kiln.As(_mod, () =>
        {
            Assert.Equal(TheWild.Likes(Biome.Grassland), LiveWild.LikesOf(new(4, 4), TheWild));
            Assert.True(LiveWild.LikesOf(new(4, 4), TheWild) > 0);
            Assert.Equal((0, 0), (LiveWild.LikesOf(new(12, 4), TheWild), LiveWild.LikesOf(new(-50, 4), TheWild)));
        });
    }

    [Fact]
    public void WithoutAMapThereIsNoCountryForHorses()
    {
        Map(there: false);
        _kiln.As(_mod, () =>
        {
            Assert.False(LiveWild.KnowsTheMap);
            Assert.Equal(0, LiveWild.LikesOf(new(4, 4), TheWild));
        });
    }
}
