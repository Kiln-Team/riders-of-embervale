// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

public sealed class WallSenseTests
{
    [Fact]
    public void ThroughKilnsRay()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        ushort voxel = 0x670d;
        kiln.Queries.Voxels = ray => FakeVoxelAnswer.Hit(ray.From with { Z = 5 }, 0x2f2607aa, voxel);
        var sense = new WallSense();
        WallHit Face()
        {
            kiln.Step();
            sense.Begin();
            return kiln.As(mod, () => sense.Face(new(1, 3, 2), Vector3.UnitZ, 4, out var face) == Probe.Yes ? face.Hit : default);
        }
        Assert.Equal(13, Face().Cell);
        voxel = 0x6781;
        Assert.True(Face().Built);
    }

    [Fact]
    public void LooksBelowTheLipThenOverAndDownWithinOneBudget()
    {
        var sense = new WallSense((start, to) =>
        {
            if (to.Y < start.Y) return new(true, null, new(start with { Y = 8 }, start.Y - 8, 999, 0x104));
            if (start.Y > 8) return new(true, null, null);
            return new(true, null, new(start with { Z = 5 }, 5 - start.Z, 999, 0x104));
        });
        Assert.Equal(Probe.Yes, sense.Face(new(1, 7, 3), Vector3.UnitZ, 3, out var face));
        Assert.Equal(-Vector3.UnitZ, face.Normal);
        Assert.Equal(4, face.Hit.Cell);
        Assert.Equal(Probe.Yes, sense.Lip(face, 2, 1, out var lip));
        Assert.Equal(new WorldPosition(1, 8, 5), lip);
        Assert.Equal(5, sense.Rays);
        Assert.Equal(Probe.No, sense.Lip(face, 0.8f, 1, out _));
        Assert.Equal(Probe.Later, sense.Ray(default, default, out _));
        Assert.Equal(6, sense.Rays);
        sense.Begin();
        Assert.Equal(0, sense.Rays);
    }

    /// <summary>Rock, earth, a vein of ore, sand, snow, ice; then nothing, lava, tar; then what somebody built.</summary>
    [Theory]
    [InlineData(2, true, true)]
    [InlineData(1, true, true)]
    [InlineData(6, true, true)]
    [InlineData(46, true, true)]
    [InlineData(56, true, true)]
    [InlineData(57, true, true)]
    [InlineData(0, false, false)]
    [InlineData(34, false, false)]
    [InlineData(51, false, false)]
    [InlineData(128, false, true)]
    [InlineData(189, false, true)]
    public void WhatItHasHoldOn(int cell, bool natural, bool allowed)
    {
        var sense = new WallSense((start, to) => new(true, null, new(to, 1, 2, (ushort)(cell | 0xff00))));
        Assert.Equal(Probe.Yes, sense.Ray(default, new(0, 0, 1), out var hit));
        var how = WallRideTests.Read();
        Assert.Equal((natural, allowed), (how.Grips(hit, false), how.Grips(hit, true)));
    }

    [Fact]
    public void AnUnloadedFaceOrLedgeSaysNothing()
    {
        var sense = new WallSense((start, to) => new(false, "NotLoaded", null));
        Assert.Equal(Probe.Later, sense.Face(default, Vector3.UnitX, 2, out _));
        Assert.Equal(Probe.Later, sense.Lip(new(default, -Vector3.UnitX), 2, 1, out _));
    }
}
