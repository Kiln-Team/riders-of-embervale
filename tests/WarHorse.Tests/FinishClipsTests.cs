// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The scene in which she is finished and what was made for it (art/dragon/slain.py, finisher.py, spear.py) go by the same names and the same seconds.</summary>
public sealed class FinishClipsTests
{
    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path]))).RootElement;

    [Fact]
    public void TheSceneGoesByTheSecondsOfTheClips()
    {
        Assert.NotNull(HuntClips.Slain);
        Assert.Equal((4.43, 7.6, 8.6), (FinishTimes.Blow, FinishTimes.Still, FinishTimes.Ends));
        // On her head well before the blow, and off it before the end.
        Assert.True(FinishWay.Stands < FinishWay.OnHer && FinishWay.OnHer < FinishTimes.Blow && FinishTimes.Blow < FinishWay.OffHer && FinishWay.Down < FinishTimes.Ends);
        // After it she lies there in a picture of its own, and nothing of her death is told a second time.
        var death = HuntClips.SlainAt(FinishTimes.Blow);
        Assert.Equal(("slain", "slain_lies"), (death.Clip.Name, death.Dead.Name));
        Assert.Equal(FinishTimes.Blow, death.From);
        // Where their clip has them the walk ends, and nothing jumps on the way.
        Assert.Equal(0, Vector2.Distance(FinishWay.From.At, new(-3.619f, 5.081f)), 3);
        Assert.Equal(0, Vector2.Distance(FinishWay.To.At, new(-2.130f, 5.890f)), 3);
    }

    [Fact]
    public void TheSpearAndItsStatesAreMade()
    {
        var states = Read("blocks", "finish-spear.animations.json").GetProperty("animations").GetProperty("finish-spear-moves").GetProperty("states");
        // Each begins in the picture in which it is asked for: the point waits under the skin and must be full size at the blow.
        foreach (var (name, loops) in new[] { (LiveSpear.Waits, true), (LiveSpear.Acts, false), (LiveSpear.Sticks, true) })
        {
            var state = states.GetProperty(name);
            Assert.Equal((loops, 0.0), (state.GetProperty("loop").GetBoolean(), state.GetProperty("blendIn").GetDouble()));
        }
        Assert.True(Read("blocks", "finish-spear.creatures.json").GetProperty("creatures").TryGetProperty(LiveSpear.Kind, out _));
        Assert.Contains(DragonPoses.Clips, c => c.Name == LiveFinish.Clip);
    }
}
