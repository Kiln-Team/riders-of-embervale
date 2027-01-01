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

    /// <summary>Kiln reads the map and the list of the grounds at the first question. In the step in which the first player comes in both are there already, read on another thread.</summary>
    [Fact]
    public void BothListsAreReadBesideTheStepBeforeAnybodyAsks()
    {
        var thread = 0;
        Map();
        var inner = (Func<byte[]?>)Read.GetValue(null)!;
        using ManualResetEventSlim may = new();
        Read.SetValue(null, (Func<byte[]?>)(() => { may.Wait(10_000); thread = Environment.CurrentManagedThreadId; return inner(); }));
        _kiln.VoxelMaterials.Add(5, "TerrainDirtGrassland");
        Beside beside = new("test");
        LandLists lists = new(beside, () => null);
        _kiln.As(_mod, () => { beside.Begins(_mod.Context); lists.Begins(); });
        // The step has gone on. Until it is read nobody gets an answer, and least of all a wrong one.
        Assert.False(_kiln.As(_mod, () => lists.Grounds)!.IsCompleted);
        may.Set();
        Assert.True(SpinWait.SpinUntil(() => _kiln.As(_mod, () => lists.Grounds) is { IsCompletedSuccessfully: true }, 10_000), _kiln.DumpLogs());
        Assert.NotNull(_kiln.As(_mod, () => lists.Grounds)!.Result.Get(5));
        Assert.Equal(1, _reads);
        Assert.NotEqual(Environment.CurrentManagedThreadId, thread);
        _kiln.As(_mod, () => { lists.Begins(); Assert.True(LiveWild.KnowsTheMap); });
        Assert.Equal(1, _reads);
        beside.Ends();
    }

    /// <summary>Right after the start the game may not have its lists yet. That isn't the last word on them.</summary>
    [Fact]
    public void WhatWasAskedTooEarlyIsAskedOnceMore()
    {
        Map(there: false);
        LandLists lists = new(new("test"), () => null);
        _kiln.Capabilities.Override(Content.VoxelMaterialsCapability, false, "not yet");
        _kiln.As(_mod, lists.Begins);
        Assert.Equal(1, _reads);
        _kiln.Capabilities.Override(Content.VoxelMaterialsCapability, true, "");
        _kiln.VoxelMaterials.Add(5, "TerrainDirtGrassland");
        Assert.True(SpinWait.SpinUntil(() => _kiln.As(_mod, () => lists.Grounds) is { IsCompletedSuccessfully: true, Result.Available: true }, 10_000), _kiln.DumpLogs());
    }
}
