// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The ground of a meadow, through Kiln's own ray and its own table of materials. The ray's Material is the number the game's server gave for plain ground (0x2f2607aa): that is
/// no place in the table. Asked by it no ground was earth, so every square of a world was struck off (labs 24 and 25).</summary>
public sealed class WildGroundTests : IDisposable
{
    public sealed class GroundMod : Mod;

    private readonly KilnHarness _kiln = new();
    private readonly ModHandle _mod;
    private readonly LiveWild _wild;

    public WildGroundTests()
    {
        _mod = _kiln.Load<GroundMod>(new ModManifest(HorseKinds.ModId));
        _kiln.Boot();
        _wild = new LiveWild(new LiveWorld(null!, _mod.Context.Log), null!, _mod.Context.Log);          // the ground needs neither the mod nor its saddles
        // As in the game: several kinds of ground give the same earth (terrain 1, 15, 37 and 73 of the Springlands).
        foreach (var cell in new[] { 1, 15, 37, 73 }) _kiln.VoxelMaterials.Add(cell, $"Cell{cell}", new ItemId(1558115984));
        _kiln.VoxelMaterials.Add(70, "TerrainSteppesFertileHighgrass", new ItemId(3787344002)).Add(2, "TerrainStone", new ItemId(77)).Add(5, "Cell5").Add(129, "WoodRough", new ItemId(78));
    }

    public void Dispose() => _kiln.Dispose();

    private (Probe Found, WorldPosition At, bool Earth) Top(FakeVoxelAnswer answer, WildLife? life = null, MakesDo? makesDo = null)
    {
        _kiln.Queries.Voxels = _ => answer;
        (Probe Found, WorldPosition At, bool Earth) top = default;
        // Kiln reads its materials on a thread of its own: until then the answer is "later".
        Assert.True(SpinWait.SpinUntil(() =>
        {
            _kiln.Step();
            top = _kiln.As(_mod, () => _wild.Top(new(3, 5), 900, 100, life ?? TheWild, makesDo));
            return top.Found != Probe.Later;
        }, 10_000), _kiln.DumpLogs());
        return top;
    }

    [Theory]
    [InlineData(0x6c01, true)]
    [InlineData(0xff0f, true)]
    [InlineData(0xff25, true)]
    [InlineData(0x1849, true)]
    [InlineData(0xff46, true)]
    [InlineData(0xff02, false)]      // rock
    [InlineData(0xff05, false)]      // what nobody can dig
    [InlineData(0xff81, false)]      // somebody's floor
    [InlineData(0xff5c, false)]      // Kiln has no such material
    [InlineData(0x0000, false)]
    public void EarthIsKnownByTheLowByteOfItsVoxel(int voxel, bool earth) =>
        Assert.Equal((Probe.Yes, new WorldPosition(3, 850, 5), earth), Top(FakeVoxelAnswer.Hit(new(3, 850, 5), 0x2f2607aa, (ushort)voxel)));

    /// <summary>Granite is no meadow, not even the leopard's; it is what she makes do with, and the scorpion with fine sand. Ice is neither.</summary>
    [Theory]
    [InlineData("leopard", 13, 46)]
    [InlineData("scorpion", 46, 13)]
    public void HardGroundIsGroundOnlyForOneThatMakesDo(string animal, int its, int another)
    {
        var life = Mounts.Find(animal)!.Wild!;
        _kiln.VoxelMaterials.Add(13, "TerrainGranite", new ItemId(3865976041)).Add(46, "TerrainFineSand", new ItemId(3489782185)).Add(57, "TerrainIce", new ItemId(4199799645)).Add(56, "TerrainSnow", new ItemId(2541805223));
        bool Earth(int cell, MakesDo? makesDo) => Top(FakeVoxelAnswer.Hit(new(3, 850, 5), 0x2f2607aa, (ushort)(0xff00 | cell)), life, makesDo).Earth;
        var hard = life.MakesDo!;
        Assert.Equal((false, true), (Earth(its, null), Earth(its, hard)));
        Assert.Equal((false, false), (Earth(another, null), Earth(another, hard)));
        Assert.Equal((false, false), (Earth(57, null), Earth(57, hard)));
        Assert.Equal((true, true), (Earth(56, null), Earth(56, hard)));
    }

    [Fact]
    public void AirIsNothingAndInsideAMountainSaysSo()
    {
        Assert.Equal((Probe.No, default, false), Top(FakeVoxelAnswer.Clear));
        Assert.Equal((Probe.No, new WorldPosition(3, 900, 5), false), Top(FakeVoxelAnswer.Hit(new(3, 900, 5), 0x2f2607aa, 0xff01)));
        Assert.Equal((Probe.No, default, false), Top(FakeVoxelAnswer.Refused("OutOfGrid")));
    }

    /// <summary>Where Kiln can't read its materials what no player builds with is good enough: a herd rather stands on level rock than nowhere.</summary>
    [Fact]
    public void WithoutATableNothingBuiltIsEarth()
    {
        _kiln.Capabilities.Override(Content.VoxelMaterialsCapability, false, "switched off by the test");
        Assert.True(Top(FakeVoxelAnswer.Hit(new(3, 850, 5), 0x2f2607aa, 0xff02)).Earth);
        Assert.False(Top(FakeVoxelAnswer.Hit(new(3, 850, 5), 0x2f2607aa, 0xff81)).Earth);
    }

    [Fact]
    public void WhatIsNotLoadedComesLater()
    {
        Top(FakeVoxelAnswer.Clear);
        _kiln.Queries.Voxels = _ => FakeVoxelAnswer.Refused("NotLoaded");
        _kiln.Step();
        Assert.Equal((Probe.Later, default, false), _kiln.As(_mod, () => _wild.Top(new(3, 5), 900, 100, TheWild)));
    }
}
