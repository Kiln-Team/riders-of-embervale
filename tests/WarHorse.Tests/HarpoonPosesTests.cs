// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The two states of whoever stands at a harpoon thrower.</summary>
public sealed class HarpoonPosesTests
{
    internal static string Root { get; } = Up();

    private static string Up()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj"))) return dir.FullName;
        throw new DirectoryNotFoundException("WarHorse.csproj");
    }

    private static IEnumerable<PlayerAnimBlend> Blends(PlayerAnimBlend blend) => blend.Nested.Values.SelectMany(Blends).Prepend(blend);
    private static IEnumerable<string> Clips(PlayerAnimBlend blend) => Blends(blend).SelectMany(static b => b.Clips.Values);

    /// <summary>A state whose clip isn't in the package, and Kiln leaves out the whole change to the player's graph: so each has to be cooked.</summary>
    [Fact]
    public void EveryClipOfTheTwoStatesIsCooked()
    {
        using var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "assets", "cook.json")));
        var made = recipe.RootElement.GetProperty("steps").EnumerateArray().Where(static s => s.TryGetProperty("gltf", out var file) && file.GetString() == "../models/rider-clips-harpoon.glb")
            .SelectMany(static s => s.GetProperty("clips").EnumerateObject()).ToDictionary(static c => c.Value.GetProperty("guid").GetString()!, static c => c.Name["rider_".Length..], StringComparer.OrdinalIgnoreCase);
        var asked = HarpoonPoses.All.SelectMany(static name => Clips(HarpoonPoses.Pose(name).Blend!)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(made.Keys.Order(StringComparer.OrdinalIgnoreCase), asked.Order(StringComparer.OrdinalIgnoreCase));
        // Each at its own height.
        foreach (var steep in HarpoonPoses.All.SelectMany(static name => Blends(HarpoonPoses.Pose(name).Blend!)).Where(static b => b.Input == HarpoonPlay.Tilt))
            Assert.All(steep.Clips, c => Assert.EndsWith(c.Key == "-15" ? "_low15" : "_" + c.Key, made[c.Value]));
    }

    [Fact]
    public void KilnTakesThemAsTheyAre()
    {
        Assert.Equal([HarpoonPlay.Cranks, HarpoonPlay.Aims], HarpoonPoses.All);
        Assert.Equal([HarpoonPlay.Tilt, HarpoonPoses.Which], HarpoonPoses.All.SelectMany(static name => Blends(HarpoonPoses.Pose(name).Blend!)).Select(static b => b.Input).Distinct().Order(StringComparer.Ordinal).Reverse());
        foreach (var name in HarpoonPoses.All)
        {
            var pose = HarpoonPoses.Pose(name);
            Assert.Equal((RiderClips.StateFor(name), HarpoonPoses.IsTimed(name), !HarpoonPoses.IsTimed(name)), (pose.Name, pose.Timed, pose.Loop));
            Assert.All(Blends(pose.Blend!), static b => Assert.True(b.Clips.Count + b.Nested.Count > 1));
            // The thrower goes no steeper than that.
            Assert.All(Blends(pose.Blend!).Where(static b => b.Input == HarpoonPlay.Tilt).SelectMany(static b => b.Clips.Keys).Select(static k => int.Parse(k, CultureInfo.InvariantCulture)).Distinct().Order(), static k => Assert.Equal(0, k % 15));
        }
        Assert.True(HarpoonPoses.Heights[0] <= ChainNumbers.TiltsLeast && HarpoonPoses.Heights[^1] >= ChainNumbers.TiltsMost);
    }

    /// <summary>What fades out reads the numbers of what comes in, and 0 once they have let go: it has to stay the clip it was.</summary>
    [Fact]
    public void WhatGoesOutStaysWhatItWas()
    {
        Assert.Equal(0, HarpoonPoses.Number(HarpoonerDoes.Kicks, HarpoonerDoes.Aims));
        Assert.Equal(1, HarpoonPoses.Number(HarpoonerDoes.Cranks, null));
        Assert.Equal(HarpoonPoses.Number(HarpoonerDoes.Cranks, null), HarpoonPoses.Number(HarpoonerDoes.Aims, HarpoonerDoes.Cranks));
        Assert.Equal(HarpoonPoses.Number(HarpoonerDoes.Kicks, null), HarpoonPoses.Number(HarpoonerDoes.Aims, HarpoonerDoes.Kicks));
        // Aiming is the same at both.
        var aims = HarpoonPoses.Pose(HarpoonPlay.Aims).Blend!.Nested;
        Assert.Equal(aims["0"].Clips, aims["1"].Clips);
    }

    [Fact]
    public void TheyCrankAimKickAndCrankAgain()
    {
        var thrower = new HuntThrower(0);
        thrower.Goes(ThrowerDoes.Winds);
        thrower.In = 0.4;
        Assert.Equal((HarpoonerDoes.Cranks, 0.4), HarpoonPoses.At(thrower, 99));
        thrower.Goes(ThrowerDoes.Loaded);
        Assert.Equal(HarpoonerDoes.Aims, HarpoonPoses.At(thrower, 99).Does);
        thrower.Shoots(ChainBolt.Shot(default, Vector3.UnitZ), 0);
        Assert.Equal((HarpoonerDoes.Kicks, 0.1), HarpoonPoses.At(thrower, 0.1));
        // Also when it is home before the kick is over.
        thrower.Hits(2);
        Assert.Equal((HarpoonerDoes.Kicks, 0.4), HarpoonPoses.At(thrower, 0.4));
        Assert.Equal(HarpoonerDoes.Aims, HarpoonPoses.At(thrower, HarpoonPoses.KicksFor).Does);
        thrower.Goes(ThrowerDoes.Rewinds);
        // The kick is over, and then they wind it.
        thrower.In = HarpoonPlay.WoundIn / 2;
        Assert.True(ChainNumbers.Shoots >= HarpoonPoses.KicksFor);
        Assert.Equal(HarpoonerDoes.Aims, HarpoonPoses.At(thrower, ChainNumbers.Shoots + thrower.In).Does);
        thrower.In = HarpoonPlay.WoundIn + 0.3;
        Assert.Equal(HarpoonerDoes.Cranks, HarpoonPoses.At(thrower, 3).Does);
        Assert.Equal(0.3, HarpoonPoses.At(thrower, 3).For, 3);
    }
}
