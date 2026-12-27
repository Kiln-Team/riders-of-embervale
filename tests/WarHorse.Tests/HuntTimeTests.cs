// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// On a player's screen her clips, her signs and her fire run by the clock of the wall, however slowly the server steps. A server with 12 steps a second counted two thirds of the time for her (lab 93): all of her blows came
/// half as long again after their signs as they were drawn.
/// </summary>
public sealed class HuntTimeTests
{
    private static readonly EntityId s_dee = new(14);
    private static string M(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed class Seen { internal int Times; internal double Least = 99, Most = -99, Off; }

    [Theory]
    [InlineData(0.02)]
    [InlineData(0.05)]
    [InlineData(0.08)]
    [InlineData(0.15)]
    public void ABlowComesWhenItsClipShowsItAndWhereHerBodyIs(double step)
    {
        Dictionary<HuntBlow, Seen> all = [];
        List<double> bursts = [];
        var odd = "";
        for (ulong seed = 1; seed <= 3; seed++)
            foreach (var health in (double[])[0.95, 0.7, 0.38])
            {
                (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, 0.5f, 7), (FakeHunt.Bo, -4, -1), (FakeHunt.Cy, 1, -6), (s_dee, 10, 20)];
                if (seed % 2 == 0) stand = [.. stand.Select(s => (s.Who, -s.Right, s.Ahead))];
                var hunt = HuntLooseTests.Loose(step, seed, null, true, stand);
                HuntRotationTests.IsAt(hunt, health);
                var (harmed, signs, last, moved) = (hunt.Harmed.Count, hunt.Signs.Count, HuntBlow.None, hunt.Clock);
                // Somebody who stands still gets one after the other on the same place.
                List<(Vector3 To, double At, double Seconds)> flies = [];
                for (var end = hunt.Clock + 90; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
                {
                    // Each stays where they are for five seconds: whoever is thrown isn't there any more.
                    if (hunt.Clock - moved > 5)
                    {
                        moved = hunt.Clock;
                        foreach (var (who, right, ahead) in stand) hunt.Put(who, hunt.Beside(right, ahead) with { Y = 0 });
                    }
                    hunt.Step();
                    for (; harmed < hunt.Harmed.Count; harmed++)
                    {
                        var (at, hit) = hunt.Harmed[harmed];
                        // What burns on the ground, what is under her feet, waves and the legs she leaps off with have times of their own.
                        if (hit.Lingers || hit.Blow != hunt.Mind.Blow || hit.Blow is HuntBlow.Belly or HuntBlow.Rains or HuntBlow.Spit or HuntBlow.Line || HuntStroke.IsSlam(hit.Blow) || hit.Blow == HuntBlow.Leap && hunt.Mind.Way!.In < hunt.Mind.Way.Spring.ComesDown && hunt.Mind.Way.Part == HuntPart.Leaps) continue;
                        var stroke = HuntStroke.Of(hit.Blow, hunt.Mind.Hastes);
                        var clip = hit.Blow == HuntBlow.Leap ? hunt.Mind.Way!.Spring.Off : HuntClips.Of(hit.Blow, hunt.Mind.Hastes);
                        var shown = at - hunt.Played.Last(p => p.Clip == clip).At;
                        var seen = all.TryGetValue(hit.Blow, out var old) ? old : all[hit.Blow] = new();
                        (seen.Times, seen.Least, seen.Most, seen.Off) = (seen.Times + 1, Math.Min(seen.Least, shown - stroke.Sign), Math.Max(seen.Most, shown - stroke.Sign - stroke.Falls), Math.Max(seen.Off, (hunt.Feet - hunt.Mind.Way!.Feet).Length()));
                    }
                    for (; signs < hunt.Signs.Count; signs++)
                    {
                        var (at, sign) = hunt.Signs[signs];
                        if (sign.What is not (DragonDoes.Spit or DragonDoes.Erupts)) continue;
                        if (sign.Phase == DragonPhase.Sign) flies.Add((sign.At, at, sign.Seconds));
                        else if (sign.Phase == DragonPhase.Now && flies.Where(f => f.To == sign.At).ToList() is { Count: > 0 } those && those.MinBy(f => Math.Abs(at - f.At - f.Seconds)) is var began && flies.Remove(began)) {
                            bursts.Add(at - began.At - began.Seconds);
                            if (bursts[^1] < -0.011) odd += $"\n{sign} after {M(at - began.At)} of {M(began.Seconds)}";
                        }
                    }
                }
            }
        var told = $"steps of {M(step)}: " + string.Join("; ", all.OrderBy(a => a.Key).Select(a => $"{a.Key} {a.Value.Times} times {M(a.Value.Least)} to {M(a.Value.Most)}, {M(a.Value.Off)} m")) + $"; {bursts.Count} bursts {M(bursts.Min())} to {M(bursts.Max())}{odd}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.Count >= 14, told);
        // Never before one sees it, and never later than the two steps her body needs to be there.
        Assert.True(all.Values.All(a => a.Least > -0.011 && a.Most < 3 * step + 0.011), told);
        // In a lunge she runs.
        Assert.True(all.All(a => a.Value.Off < (a.Key == HuntBlow.Lunge ? 1.2 : 0.1)), told);
        Assert.True(bursts.Count > 10 && bursts.All(b => b > -0.011 && b < step + 0.011), told);
    }
}
