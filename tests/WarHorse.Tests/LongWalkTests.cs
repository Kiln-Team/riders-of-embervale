// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Whoever takes the prompt far off, at a tail's tip or before the claws, walks to the saddle: nobody jumps into it from there.</summary>
public sealed class LongWalkTests
{
    [Theory]
    [InlineData("croc")]
    [InlineData("turtle")]
    [InlineData("leopard")]
    [InlineData("scorpion")]
    public void EveryPlaceThePromptReachesHasAWalkInTime(string key)
    {
        var mount = Mounts.All.Single(m => m.Key == key);
        var times = mount.Times;
        var reach = times.Reach + 0.25;
        var wrong = new List<string>();
        for (var far = 1.5; far <= reach; far += 0.25)
            for (var round = 0; round < 360; round += 5)
            {
                var at = new Vector2((float)(far * Math.Sin(round * Math.PI / 180)), (float)(far * Math.Cos(round * Math.PI / 180)));
                if (times.Outline.Depth(at) > 0) continue;
                var side = Sides.Of(new(at.X, 0, at.Y));
                var way = ClimbWay.Plan(mount, side, new(at.X, 0, at.Y), Quaternion.Identity, 0);
                if (way is null)
                {
                    wrong.Add($"{far} m at {round}: straight into the saddle, {MountOutline.Length(times.WayTo(side, at)):0.00} m");
                    continue;
                }
                var most = times.FastestWalkUp * (way.Walk.Seconds - times.WalkUpRamp);
                // Straight from the side it may hurry a little: 4.8 m/s, as the horse's longest walk does.
                if (way.Metres > most * (way.Walk.Round is null ? 1.1 : 1.04)) wrong.Add($"{far} m at {round}: {way.Clip} is a race, {way.Metres:0.00} m, it carries {most:0.00}");
                // A straight clip can't go round anything: its feet know no bend.
                if (way.Walk.Round is null && way.Metres > most && way.Corners.Count > 2) wrong.Add($"{far} m at {round}: {way.Clip} goes round {way.Corners.Count - 1} corners in a hurry, {way.Metres:0.00} m");
            }
        Assert.True(wrong.Count == 0, $"{key}: {wrong.Count}\n" + string.Join('\n', wrong.Take(25)));
    }

    /// <summary>The horse, the pegasus and the fox are short enough for the clips they have.</summary>
    [Fact]
    public void OnlyTheFourLongOnesHaveClipsThatGoRound() =>
        Assert.Equal(["croc", "leopard", "scorpion", "turtle"], Mounts.All.Where(m => m.Times.WalkUps.Any(w => w.Round is not null)).Select(m => m.Key).Order(StringComparer.Ordinal));
}
