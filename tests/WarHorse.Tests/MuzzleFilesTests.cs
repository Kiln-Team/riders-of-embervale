// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>"Feed" is drawn at the animal's mouth, as it holds it while somebody may feed it: the horse stands, the fox sits, the crocodile lies and the turtle dozes. Needs the files of the clips.</summary>
public sealed class MuzzleFilesTests
{
    [Theory]
    [InlineData("horse", "warhorse-clips.glb", "idle", "nose_L")]
    [InlineData("leopard", "mounts/leopard/leopard-clips.glb", "idle", "jaw")]
    [InlineData("fox", "mounts/fox/fox-wild-clips.glb", "sit_watch", "jaw")]
    [InlineData("croc", "mounts/croc/croc-clips.glb", "lie", "jaw")]
    [InlineData("turtle", "mounts/turtle/turtle-clips.glb", "doze", "jaw")]
    [InlineData("scorpion", "mounts/scorpion/scorpion-clips.glb", "idle", "head")]
    public void ItIsFedAtItsMouth(string animal, string file, string clip, string joint)
    {
        var spot = PromptSpots.Of(Mounts.All.Single(one => one.Key == animal), PromptPart.Muzzle).Right;
        var mouth = new DragonFilesTests.Skeleton(Path.Combine([AssetAndProjectTests.RepoRoot, "models", .. file.Split('/')])).Places(clip, 0)[joint];
        Assert.InRange(spot.Y - mouth.Y, -0.4f, 0.4f);
        // The joint is where the jaw hangs on the head, so the mouth is ahead of it.
        Assert.InRange(spot.Z - mouth.Z, -0.1f, 1);
        Assert.InRange(spot.X, 0.15f, 0.5f);
    }
}
