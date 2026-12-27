// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Most trenches came from her breathing right out of the crater she had just made. Out of a hole of her own she breathes no line and no jet at its
/// wall. What she does instead leaves nobody alone.
/// </summary>
public sealed class HuntWallTests
{
    /// <summary>So much higher the ground is there than under her feet by what was dug alone: the most of it on the first metres of her fire's way.</summary>
    private static float Wall(FakeHunt hunt, float yaw)
    {
        var (floor, feet, most) = (hunt.Floor!, hunt.Mind.Way!.Feet, 0f);
        if (floor.Height(feet) is not { } here || floor.First(feet) is not { } was) return 0;
        for (var far = 3f; far <= 12; far += 0.5f)
            if (feet + Vector3.Transform(Vector3.UnitZ * far, HuntWay.Level(yaw)) is var at && floor.Height(at) is { } high && floor.First(at) is { } old) most = Math.Max(most, high - old - (here - was));
        return most;
    }

    /// <summary>Whole fights: with four who keep off her, and with four at her. Before this every third or fourth went at one.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SheBreathesNoFireAtTheWallOfHerOwnHole(bool off)
    {
        ConcurrentBag<(ulong Seed, double At, HuntBlow Blow, float Wall)> all = [];
        Parallel.For(1, 7, new ParallelOptions { MaxDegreeOfParallelism = 3 }, seed =>
        {
            var last = HuntBlow.None;
            HuntReviewTests.Fights((ulong)seed, 240, 1 / 30.0, new(), () => off
                ? [HuntReviewTests.Keeps(11, 3, 18), HuntReviewTests.Keeps(12, 12, 20), HuntReviewTests.Keeps(13, 0, 15), HuntReviewTests.Keeps(14, -8, -11)]
                : [HuntReviewTests.Keeps(11, 0.4f, 7), HuntReviewTests.Circles(12, 6), HuntReviewTests.Keeps(13, 1, -6), HuntReviewTests.Stays(14, 14, 16)], each: hunt =>
            {
                var blow = hunt.Mind.Blow;
                if (blow != last && HuntStroke.IsFire(blow) && hunt.Mind.Stage == HuntStage.Loose)
                {
                    var yaw = hunt.Mind.Way!.Yaw;
                    if (blow == HuntBlow.Line && hunt.Hunters.TryGetValue(hunt.Mind.Meant, out var meant)) yaw += HuntStroke.Turn(blow, Vector3.Transform(meant.At - hunt.Mind.Way.Feet, Quaternion.Conjugate(HuntWay.Level(yaw))));
                    all.Add(((ulong)seed, hunt.Clock, blow, Wall(hunt, yaw)));
                }
                last = blow;
            });
        });
        var walled = all.Where(a => a.Wall >= 1.3f).ToList();
        // One in a while begins beside a corner of it. And she hasn't given up her fire.
        Assert.True(all.Count >= 15 && walled.Count <= 0.08 * all.Count, $"{walled.Count} of {all.Count}: {string.Join(", ", walled.Take(8))}");
    }

    /// <summary>Whoever stays behind the rim of her great crater, or in it with her, has something of hers coming all the same, and soon.</summary>
    [Theory]
    [InlineData(0, 13)]
    [InlineData(12, 9)]
    [InlineData(-14, -6)]
    [InlineData(2, 3)]
    public void NobodyIsSafeBehindTheRimOrInTheCraterWithHer(float right, float ahead)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2);
            hunt.Dry = true;
            hunt.Until(HuntStage.Loose, 150);
            if (earth.Cut.Count == 0) continue;
            // She lies in it: from its middle, as she looks.
            var spot = hunt.Mind.Way!.Feet + Vector3.Transform(new Vector3(right, 0, ahead), HuntWay.Level(hunt.Mind.Way.Yaw));
            hunt.Hunters.Clear();
            var (since, last, longest) = (hunt.Clock, HuntBlow.None, 0.0);
            for (var end = hunt.Clock + 45; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
            {
                hunt.Put(FakeHunt.Ada, spot with { Y = earth.High(spot.X, spot.Z) });
                var harmed = hunt.Harmed.Count;
                hunt.Step();
                if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None && hunt.Mind.Meant == FakeHunt.Ada || hunt.Harmed.Count > harmed) since = hunt.Clock;
                last = hunt.Mind.Blow;
                longest = Math.Max(longest, hunt.Clock - since);
            }
            Assert.True(longest <= 9, $"seed {seed}: {longest:0.0} s without anything");
        }
    }
}
