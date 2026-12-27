// SPDX-License-Identifier: MIT
using System.Numerics;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her swing from one strip to the next, as it is reckoned (<see cref="HuntSwing"/>).</summary>
public sealed class HuntSwingTests
{
    /// <summary>Whatever way she flies and leans already, and wherever she has to go: each way that is found leads there and nowhere else, never narrower than its circle, and nothing of it begins or ends suddenly.</summary>
    [Fact]
    public void EveryWayOfHerSwingLeadsThereAndIsAsWideAsItsCircle()
    {
        WildDice dice = new(3);
        var (ways, bad) = (0, new List<string>());
        for (var i = 0; i < 300; i++)
        {
            Vector3 Level(float yaw, float goes) => Vector3.Transform(Vector3.UnitZ * goes, HuntWay.Level(yaw));
            var (at, heads) = (new Vector3((float)dice.Between(-40, 40), (float)dice.Between(15, 40), (float)dice.Between(-40, 40)), (float)dice.Between(0, 360));
            var goes = i % 5 == 0 ? Vector3.Zero : Level(heads, 24) + Vector3.UnitY * (float)dice.Between(0, 6);
            var (to, yaw) = (new Vector3((float)dice.Between(-60, 60), 20, (float)dice.Between(-60, 60)), (float)dice.Between(0, 360));
            HuntSwing.Circle[] all = [.. HuntNumbers.SwingWide, .. HuntNumbers.SwingLess];
            var circle = all[i % all.Length];
            var leans = i % 5 == 0 || i % 3 > 0 ? 0 : (float)dice.Between(-35, 35);
            var swing = new HuntSwing(at, goes, heads, leans, circle);
            foreach (var way in swing.To(to - Level(yaw, 24), yaw, 24))
            {
                if (way.Long / swing.Speed > HuntNumbers.SwingMost) continue;
                ways++;
                if (swing.Flown(way, to, Level(yaw, 24), 1, 48, static _ => 0, 40, out _) is not { } round)
                {
                    bad.Add($"{i}: no round");
                    continue;
                }
                var (least, pulls, last) = (999f, 0f, round.Pull(0));
                for (var t = 0.1f; t < round.Lasts; t += 0.1f)
                {
                    var (one, pull) = ((round.At(t) - round.At(t - 0.1f)) / 0.1f, round.Pull(t));
                    pulls = Math.Max(pulls, (pull - last).Length() / 0.1f);
                    last = pull;
                    var flat = one with { Y = 0 };
                    if (flat.Length() < 8) continue;
                    var side = MathF.Abs(pull.X * flat.Z - pull.Z * flat.X) / flat.Length();
                    if (side > 1) least = Math.Min(least, flat.LengthSquared() / side);
                }
                var ends = (round.At(round.Lasts) - round.At(round.Lasts - 0.05f)) / 0.05f;
                if ((round.At(0) - at).Length() > 0.01f || (round.To - to).Length() > 0.05f || MathF.Abs(HuntWay.Off(HuntWay.YawOf(ends), yaw)) > 1 || MathF.Abs(ends.Y) > 0.1f || MathF.Abs(ends.Length() - 24) > 0.3f || least < circle.Wide * 0.95f || pulls > 16)
                    bad.Add($"{i}: {circle.Wide} m, leans {leans:0}, {round.Lasts:0.0} s: begins {(round.At(0) - at).Length():0.00} m off, ends {(round.To - to).Length():0.00} m and {HuntWay.Off(HuntWay.YawOf(ends), yaw):0.0} degrees off, {ends:0.0}, narrowest {least:0}, its pull changes by {pulls:0.0} m/s2 a second");
            }
        }
        Assert.True(bad.Count == 0 && ways > 140, $"{ways} ways, {bad.Count} bad\n{string.Join('\n', bad.Take(12))}");
    }
}
