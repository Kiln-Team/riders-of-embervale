// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How fast a player is turned while they are led to a dragon's neck: from everywhere around her, whichever way they look. Nobody flings round.</summary>
public sealed class ClimbsOnTurnsTests(ITestOutputHelper output)
{
    private const double Step = 1 / 120.0;
    private const int Quarter = 30;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NobodyIsFlungRound(bool lies)
    {
        AttachmentOffset seat = new(DragonMeasures.Rider, DragonMeasures.RiderTurn);
        List<(double Quarter, double Speed, double At, double Metres, double Walk, Vector2 From, int Looks, double Leaves)> all = [];
        for (var z = 9.5f; z >= -8; z -= 0.5f)
            for (var x = -9f; x <= 9; x += 0.5f)
                for (var looks = 0; looks < 360; looks += 30)
                {
                    if (ClimbsOnWay.Plan(lies, new(x, 0.1f, z), ClimbWay.Turn(looks), _ => 0) is not { } way) break;
                    List<double> yaws = [looks];
                    for (var t = Step; t < way.Walk.Seconds + 0.4; t += Step)
                    {
                        var yaw = ClimbWay.Yaw(way.At(t, seat).Orientation);
                        yaws.Add(yaw - 360 * Math.Round((yaw - yaws[^1]) / 360));
                    }
                    var (most, at) = (0.0, 0);
                    for (var i = 1; i < yaws.Count; i++)
                        if (Math.Abs(yaws[i] - yaws[Math.Max(0, i - Quarter)]) is var turned && turned > most) (most, at) = (turned, i);
                    var speed = Enumerable.Range(1, yaws.Count - 1).Max(i => Math.Abs(yaws[i] - yaws[i - 1]) / Step);
                    var late = yaws[^1] - yaws[(int)((way.Walk.Seconds + 0.16) / Step)];
                    all.Add((most, speed, at * Step, way.Metres, way.Walk.Seconds, new(x, z), looks, late));
                }
        foreach (var part in all.GroupBy(one => one.Walk).OrderBy(one => one.Key))
            output.WriteLine(FormattableString.Invariant($"walk of {part.Key:0.00} s: {part.Count()} ways, {part.Count(one => one.Quarter > 120)} turn by more than 120 degrees in a quarter second, at most {part.Max(one => one.Quarter):0}; fastest {part.Max(one => one.Speed):0} a second; still to turn 0.16 s after it {part.Max(one => Math.Abs(one.Leaves)):0}"));
        foreach (var one in all.OrderByDescending(one => one.Quarter).Take(25))
            output.WriteLine(FormattableString.Invariant($"{one.Quarter:0} degrees until {one.At:0.00} s, {one.Speed:0} a second, from {one.From.X:0.0} {one.From.Y:0.0} looking {one.Looks}, {one.Metres:0.00} m in {one.Walk:0.00} s"));
        Assert.All(all, one => Assert.True(one.Quarter <= 121, $"{one}"));
    }
}
