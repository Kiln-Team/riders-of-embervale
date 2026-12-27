// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A dragon's way through the air as the game flies it: an order given in one step acts in the next, and a step is a 20th to a 60th of a second.</summary>
public sealed class DragonFlightTests
{
    private sealed record Flown(float Away, float Lowest, float Highest, float Fastest, List<DragonPart> Parts, Vector3 At);

    private static Flown Fly(DragonWay way, Vector3 at, float seconds, float step, float? ground = null, Action<float, Vector3, DragonOrder>? each = null)
    {
        var attitude = Quaternion.Identity;
        float? Air() => ground is { } g ? at.Y - Vector3.Transform(DragonNumbers.Turns, attitude).Y - g : null;
        var order = way.Step(step, at, Air());
        attitude = order.Attitude;
        var parts = new List<DragonPart> { way.Part };
        float away = 0, low = 9999, high = -9999, fast = 0;
        for (var t = step; t < seconds; t += step)
        {
            at += order.Velocity * step;
            order = way.Step(step, at, Air());
            attitude = order.Attitude;
            each?.Invoke(t, at, order);
            Assert.True(float.IsFinite(at.X + at.Y + at.Z + order.Attitude.W), $"lost its way after {t} s");
            Assert.InRange(order.Attitude.Length(), 0.999f, 1.001f);
            Assert.InRange(Math.Abs(order.Pitch), 0, DragonFlight.Steepest + 0.1f);
            Assert.InRange(Math.Abs(order.Bank), 0, DragonFlight.MostRoll + 0.1f);
            // No wing tip in the ground: how far the tip hangs under its middle.
            if (ground is { } floor && way.Part is not (DragonPart.Fall or DragonPart.Crash or DragonPart.Lie))
                Assert.True(at.Y - Math.Abs(Vector3.Transform(Vector3.UnitX, order.Attitude).Y) * DragonNumbers.Wing > floor, $"a wing in the ground after {t:0.0} s, {way.Part}");
            (away, low, high, fast) = (MathF.Max(away, (float)DragonPrey.Flat(at - way.Middle)), MathF.Min(low, at.Y), MathF.Max(high, at.Y), MathF.Max(fast, order.Velocity.Length()));
            if (parts[^1] != way.Part) parts.Add(way.Part);
        }
        return new(away, low, high, fast, parts, at);
    }

    [Fact]
    public void TheCircleStaysAtItsHeightAndWithinSight()
    {
        const double high = DragonNumbers.Height, wide = DragonNumbers.Radius;
        var way = new DragonWay(high, wide);
        var flown = Fly(way, way.Start(1, wide, high), 120, 1 / 30f);
        Assert.InRange(flown.Away, wide - 5, wide + 12);
        Assert.InRange(flown.Lowest, high - 3, high + 3);
        Assert.InRange(flown.Highest, high - 3, high + 3);
        Assert.Equal([DragonPart.Circle], flown.Parts);
    }

    [Theory]
    [InlineData(75, 1 / 60f)]
    [InlineData(70, 1 / 30f)]
    [InlineData(62, 1 / 20f)]
    public void ADiveTipsOverFallsAndComesOutLowOverTheGround(float falls, float step)
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, step).At;
        way.Dive(new(20, 0, 10), falls, 45);
        var flown = Fly(way, at, 60, step, 0);
        Assert.Equal([DragonPart.Tip, DragonPart.Dive, DragonPart.PullOut, DragonPart.Climb, DragonPart.Circle], flown.Parts);
        Assert.InRange(flown.Lowest, DragonNumbers.Low - 1.5f, DragonNumbers.Low + 4);
        Assert.InRange(flown.Fastest, 30, DragonFlight.Fastest + 0.1f);
    }

    /// <summary>Our first film of her is the measure: how fast, how heavy, how low, how slowly it rolls, and how long until it climbs.</summary>
    [Theory]
    [InlineData(78, 60)]
    [InlineData(70, 42)]
    public void ADiveIsFlownAsInTheFilm(float falls, float curve)
    {
        const float step = 1 / 60f;
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, step).At;
        Vector3 prey = new(15, 0, 0);
        var dive = DragonAim.Look(way, at, prey, falls, curve);
        way.Dive(prey, falls, curve);
        Vector3? before = null;
        float heaviest = 0, rolls = 0, furthest = 0, bank = 0, pulls = 0, beats = 0;
        var flown = Fly(way, at, 30, step, 0, (t, body, order) =>
        {
            if (before is { } was)
            {
                heaviest = MathF.Max(heaviest, ((order.Velocity - was) / step + Vector3.UnitY * DragonFlight.Gravity).Length() / DragonFlight.Gravity);
                rolls = MathF.Max(rolls, MathF.Abs(order.Bank - bank) / step);
            }
            if (t >= dive!.Value.FlameUntil) way.Free();
            if (way.Part == DragonPart.PullOut && pulls == 0) pulls = t;
            if (way.Part == DragonPart.Climb && beats == 0) beats = t;
            (before, bank, furthest) = (order.Velocity, order.Bank, MathF.Max(furthest, MathF.Abs(order.Bank)));
        });
        Assert.InRange(flown.Fastest, 52.5f, 53.1f);
        Assert.InRange(heaviest, 4, 4.4f);
        Assert.InRange(flown.Lowest, 10, 12.5f);
        Assert.InRange(rolls, 60, 86.5f);
        Assert.InRange(furthest, 100, 121);
        // The first 2.3 s are the arc down to the lowest point; the first beat falls into the climb.
        Assert.InRange(beats - pulls, 1.9f, 2.9f);
    }

    /// <summary>The clip of tipping over is as long as the way it goes with.</summary>
    [Fact]
    public void ItTipsOverAsLongAsItsClipLasts()
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = way.Start(0, DragonNumbers.Radius, DragonNumbers.Height);
        way.Dive(default, 75, 45);
        var tips = 0f;
        float? steep = null;
        Fly(way, at, 6, 1 / 60f, null, (t, _, order) =>
        {
            if (way.Part == DragonPart.Tip) tips = t;
            else steep ??= order.Pitch;
        });
        Assert.InRange(tips, DragonClips.DiveIn.Seconds - 0.1, DragonClips.DiveIn.Seconds + 0.1);
        Assert.InRange(steep!.Value, -DragonFlight.Steepest, -60);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3.2)]
    [InlineData(5)]
    public void OneThatBreaksOffComesOutHigher(double after)
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, 1 / 30f).At;
        way.Dive(default, 74, 45);
        at = Fly(way, at, (float)after, 1 / 30f).At;
        way.BreakOff(at);
        var flown = Fly(way, at, 60, 1 / 30f, 0);
        Assert.Equal(DragonPart.Circle, flown.Parts[^1]);
        Assert.True(flown.Lowest > DragonNumbers.Low + 10, $"down to {flown.Lowest:0} m");
        // At once, not somewhere near the ground.
        Assert.InRange(at.Y - flown.Lowest, 0, 90);
    }

    [Fact]
    public void ItLeansIntoTheTurnAndLooksWhereItFlies()
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = way.Start(0, DragonNumbers.Radius, DragonNumbers.Height);
        DragonOrder order = default;
        for (var i = 0; i < 600; i++) at += (order = way.Step(1 / 30f, at, null)).Velocity / 30;
        var inward = Vector3.Normalize(-at with { Y = 0 });
        Assert.InRange(Vector3.Dot(Vector3.Transform(Vector3.UnitY, order.Attitude), inward), 0.25f, 0.7f);
        Assert.True(Vector3.Dot(Vector3.Transform(Vector3.UnitZ, order.Attitude), Vector3.Normalize(order.Velocity)) > 0.98f);
        // Round to the right, seen from above: the right wing is down, and the number for the clip is above 0.
        Assert.True(order.Bank > 15);
    }

    [Fact]
    public void GroundThatComesCloserSendsItUp()
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = way.Start(0, DragonNumbers.Radius, DragonNumbers.Height);
        way.Dive(default, 75, 45);
        way.Step(1 / 30f, at, DragonNumbers.AirAtLast + 0.1f);
        Assert.Equal((DragonPart.Tip, (float?)null), (way.Part, way.PulledUpAt));
        way.Step(1 / 30f, at with { Y = 90 }, DragonNumbers.AirAtLast - 0.1f);
        // And the log can say why it climbs.
        Assert.Equal((DragonPart.Climb, DragonNumbers.AirAtLast - 0.1f), (way.Part, way.PulledUpAt));
    }

    [Fact]
    public void AHillUnderItsCircleLiftsIt()
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var flown = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 60, 1 / 30f, 185);
        // Never nearer than so far to the ground below, and not much further up than it has to be.
        Assert.InRange(flown.At.Y - DragonNumbers.Turns.Y - 185, DragonFlight.OverHills - 2, DragonFlight.OverHills + 4);
    }

    [Theory]
    [InlineData(DragonNumbers.LeavesAt, 14)]
    [InlineData(DragonNumbers.FleesAt, 9)]
    public void ItLeavesUpwardsAndStaysInSight(float speed, float within)
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, 1 / 30f).At;
        way.Leave(speed);
        var flown = Fly(way, at, within, 1 / 30f);
        Assert.True(flown.At.Y >= DragonNumbers.ComesAt, $"only {flown.At.Y:0} m up");
        Assert.InRange(flown.Away, 0, DragonNumbers.Sight);
        Assert.InRange(flown.Fastest, speed - 1, speed + 0.1f);
    }

    /// <summary>As the animator's file has it: 18 m lower while it goes limp, its nose 50 degrees down and 34 over the right wing; it strikes with its feet still 4.3 m up, slides on, and is
    /// level by then, its feet just over the ground. However long a step of the server is.</summary>
    [Theory]
    [InlineData(1 / 20f)]
    [InlineData(1 / 30f)]
    [InlineData(1 / 60f)]
    public void OneThatIsBeatenGoesLimpStrikesSlidesAndLiesStill(float step)
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, step).At;
        way.Drop();
        float began = 0, limpAt = 0, struck = 0, stood = 0, fastest = 0, turned = 0, last = 0;
        Vector3 where = default;
        DragonOrder falls = default, strikes = default, before = default;
        var flown = Fly(way, at, 25, step, 0, (t, body, order) =>
        {
            var feet = body.Y - Vector3.Transform(DragonNumbers.Turns, order.Attitude).Y;
            Assert.True(feet > -0.3f, $"its feet {-feet:0.0} m in the ground after {t:0.0} s");
            if (before.Attitude.LengthSquared() > 0.5f)   // no jerk anywhere: degrees a second
                turned = MathF.Max(turned, 2 * MathF.Acos(Math.Clamp(MathF.Abs(Quaternion.Dot(before.Attitude, order.Attitude)), 0, 1)) * 180 / MathF.PI / step);
            if (limpAt == 0 && t >= DragonClips.FallIn.Seconds) (limpAt, falls) = (body.Y, order);
            if (way.Part == DragonPart.Fall) fastest = MathF.Max(fastest, -order.Velocity.Y);
            if (way.Part == DragonPart.Crash && began == 0) began = t;
            if (began > 0 && struck == 0 && t >= began + DragonFlight.Steep.Begins.Seconds) (struck, where, strikes, last) = (t, body, order, feet);
            if (struck > 0 && stood == 0 && (order.Velocity with { Y = 0 }).Length() < 0.3f) stood = t;
            before = order;
        });
        Assert.Equal([DragonPart.Fall, DragonPart.Crash, DragonPart.Lie], flown.Parts);
        Assert.InRange(at.Y - limpAt, 15, 21);
        Assert.InRange(falls.Pitch, -51, -48);
        Assert.InRange(falls.Bank, 33, 36);
        Assert.InRange(fastest, DragonFlight.FallsAt - 0.5f, DragonFlight.FallsAt + 0.1f);
        Assert.InRange(last, DragonFlight.Steep.Begins.Metres - 1.3f, DragonFlight.Steep.Begins.Metres + 0.6f);
        Assert.InRange(strikes.Pitch, -50, -44);
        Assert.InRange(stood - struck, 1.4f, 2.1f);
        Assert.InRange(DragonPrey.Flat(flown.At - where), 6.5, 10);
        Assert.InRange(flown.At.Y - DragonNumbers.Turns.Y, 0, 0.5f);
        Assert.InRange(turned, 30, 130);
        var lies = way.Step(step, flown.At, 0.3f);
        Assert.True(lies.Lies);
        Assert.Equal((0f, 0f, 0f), (lies.Velocity.Length(), lies.Bank, MathF.Round(lies.Pitch, 3)));
        Assert.InRange(flown.Away, 0, DragonNumbers.Sight);
    }

    /// <summary>On each of the grounds its clips were made for it comes to lie where the animator's table has it: so many metres ahead of where its crash began and to the right of that. On one between
    /// them it lies between, as the graph mixes the clips. And its feet stay near the ground, however steep that is.</summary>
    [Theory]
    [InlineData(false, 0, 0, 1)]
    [InlineData(false, -1, 0, 1)]
    [InlineData(false, 1, 0, 1)]
    [InlineData(false, 0, 1, 1)]
    [InlineData(false, 0, -1, 1)]
    [InlineData(false, 0.5, -0.5, 1)]
    [InlineData(false, -1, 0, 1.6)]
    [InlineData(false, 0, -1, 1.6)]
    [InlineData(true, 0, 0, 1)]
    [InlineData(true, -1, 0, 1)]
    [InlineData(true, 1, 0, 1)]
    [InlineData(true, 0, 1, 1)]
    [InlineData(true, 0, -1, 1)]
    [InlineData(true, -0.5, 0.5, 1)]
    [InlineData(true, 0, -1, 1.6)]
    public void ItSlidesAsItsClipsHaveItForThatGround(bool low, float turn, float climb, float steeper)
    {
        // Where the animator's table has it at the end: metres ahead of where the clip began, and to its right.
        var name = low ? "crash_low" : "crash";
        var crash = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "dragon-flight.json"))).RootElement;
        var columns = crash.GetProperty("wayColumns").EnumerateArray().Select(c => c.GetString()).ToList();
        var (ahead, aside) = (0.0, 0.0);
        foreach (var one in crash.GetProperty("links").GetProperty(name).GetProperty("ways").EnumerateObject())
        {
            var place = crash.GetProperty("links").GetProperty(name).GetProperty("clips").GetProperty(one.Name);
            var share = DragonTables.Mix(name, turn, climb).Single(m => m.Clip.Turn == place.GetProperty("turn").GetSingle() && m.Clip.Climb == place.GetProperty("climb").GetSingle()).Share;
            var end = one.Value[one.Value.GetArrayLength() - 1];
            (ahead, aside) = (ahead + share * end[columns.IndexOf("ahead")].GetDouble(), aside + share * end[columns.IndexOf("right")].GetDouble());
        }
        foreach (var step in new[] { 1 / 20f, 1 / 30f, 1 / 60f })
        {
            var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
            var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, step).At;
            if (low)
            {
                // As the low clip begins: flat and fast, and just over the ground.
                at = new(0, 7, 0);
                way.Takes(new(0, -10, 24), DragonWay.Attitude(0, -20, 15));
            }
            way.Drop();
            var (began, on, right, rises, slid) = (at, Vector3.UnitZ, Vector3.UnitX, Vector2.Zero, 0f);
            var order = way.Step(step, at, null);
            for (var t = 0f; t < 40 && way.Part != DragonPart.Lie; t += step)
            {
                at += order.Velocity * step;
                var feet = at.Y - Vector3.Transform(DragonNumbers.Turns, order.Attitude).Y - (rises.X * (at.X - began.X) + rises.Y * (at.Z - began.Z));
                if (way.Part == DragonPart.Crash) Assert.InRange(feet, -0.4f, (slid += step) > DragonFlight.FlatIn ? 0.8f : 10);
                var fell = way.Part == DragonPart.Fall;
                order = way.Step(step, at, feet);
                Assert.Equal(low && way.Part is (DragonPart.Crash or DragonPart.Lie), way.Crashes == DragonFlight.Low);
                if (!fell || way.Part != DragonPart.Crash) continue;
                (began, on) = (at, way.Struck);
                right = new(on.Z, 0, -on.X);
                var up = steeper * DragonFlight.GroundAt1 * (climb * on - turn * right);
                rises = new(up.X, up.Z);
                way.Meets(rises);
                Assert.InRange(Vector2.Distance(way.Ground, new(turn, climb)), 0, 0.001f);
            }
            var lies = at - began;
            // The low one is a little slower when it strikes than its clip, for its fall has braked it.
            Assert.True(Math.Abs(Vector3.Dot(lies, on) - ahead) < (low ? 0.05 * ahead + 0.8 : 0.8) && Math.Abs(Vector3.Dot(lies, right) - aside) < 0.8, $"wants {ahead:0.0} and {aside:0.0}: {Vector3.Dot(lies, on):0.0} m ahead, {Vector3.Dot(lies, right):0.0} to the right, steps of {step:0.000} s");
            var turned = Math.IEEERemainder(way.Yaw - Math.Atan2(on.X, on.Z) * 180 / Math.PI, 360);
            Assert.InRange(turned, way.Crashes.Turns - 3, way.Crashes.Turns + 3);
        }
    }

    /// <summary>Which clip it is goes by its nose when it reaches the ground, whatever it did before. Killed low it comes down in the low one, also when it hardly sinks; and it never hangs in the air first.
    /// Level and more than some 8 m up it has the time to go limp, and strikes on its head.</summary>
    [Theory]
    [InlineData(3, -3, 0, true)]
    [InlineData(9, -12, -15, true)]
    [InlineData(9, -30, -25, true)]
    [InlineData(1, 2, 10, true)]
    [InlineData(4, 2, 10, true)]
    [InlineData(0.4, -1, 0, true)]
    [InlineData(12, 2, 10, false)]
    [InlineData(9, -45, -70, false)]
    public void KilledLowItSkids(float up, float down, float nose, bool low)
    {
        foreach (var step in new[] { 1 / 20f, 1 / 60f })
        {
            var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
            var attitude = DragonWay.Attitude(0, nose, 0);
            var at = Vector3.UnitY * (up + Vector3.Transform(DragonNumbers.Turns, attitude).Y);
            way.Takes(new(0, down, 30), attitude);
            way.Drop();
            var order = way.Step(step, at, up);
            var (since, last) = (0f, order.Pitch);
            for (var t = 0f; t < 20 && way.Part != DragonPart.Lie; t += step)
            {
                at += order.Velocity * step;
                var feet = at.Y - Vector3.Transform(DragonNumbers.Turns, order.Attitude).Y;
                if (way.Part == DragonPart.Crash)
                {
                    since += step;
                    Assert.True(feet > -0.6f && (since < way.Crashes.Begins.Seconds + 0.1f || feet < (low ? 1.2f : 6)), $"its feet {feet:0.0} m over the ground {since:0.00} s after it struck");
                }
                else last = order.Pitch;
                order = way.Step(step, at, feet);
            }
            Assert.Equal((DragonPart.Lie, low), (way.Part, way.Crashes == DragonFlight.Low));
            Assert.Equal(low, last > -DragonFlight.LowUnder - 2);
            Assert.InRange(at.Y - DragonNumbers.Turns.Y, 0, 0.6f);
        }
    }

    /// <summary>A wall or an edge beside level ground looks like the steepest slope. It isn't thrown up by that.</summary>
    [Fact]
    public void AWallBesideItThrowsItNowhere()
    {
        const float step = 1 / 20f;
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, step).At;
        way.Drop();
        var order = way.Step(step, at, null);
        for (var (t, met) = (0f, 0f); t < 40 && way.Part != DragonPart.Lie; t += step)
        {
            at += order.Velocity * step;
            var feet = at.Y - Vector3.Transform(DragonNumbers.Turns, order.Attitude).Y;
            Assert.True(feet > -1.2f && (met < DragonFlight.FlatIn || feet < 2.5f), $"its feet {feet:0.0} m over the ground {met:0.0} s after it struck");
            order = way.Step(step, at, feet);
            if (way.Part != DragonPart.Crash) continue;
            if (met == 0) way.Meets(new Vector2(way.Struck.X, way.Struck.Z) * 4);
            met += step;
        }
        Assert.Equal(DragonPart.Lie, way.Part);
        Assert.InRange(at.Y - DragonNumbers.Turns.Y, -0.3f, 0.6f);
    }

    /// <summary>Ground that rises and falls under it while it slides, and nobody could look at it: it goes along, and its feet stay near it.</summary>
    [Theory]
    [InlineData(0.25f)]
    [InlineData(-0.25f)]
    public void OnASlopeItSlidesAlongTheGround(float slope)
    {
        const float step = 1 / 30f;
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = Fly(way, way.Start(0, DragonNumbers.Radius, DragonNumbers.Height), 5, step).At;
        way.Drop();
        var (began, on) = (at, Vector3.UnitZ);
        var order = way.Step(step, at, null);
        float feet = 0;
        for (var t = 0f; t < 30 && way.Part != DragonPart.Lie; t += step)
        {
            at += order.Velocity * step;
            // Uphill the way it flies when it strikes, or down.
            if (way.Part == DragonPart.Fall) (began, on) = (at, Vector3.Normalize(order.Velocity with { Y = 0 }));
            var ground = slope * Vector3.Dot(at - began, on);
            feet = at.Y - Vector3.Transform(DragonNumbers.Turns, order.Attitude).Y - ground;
            Assert.True(feet > -0.6f, $"its feet {-feet:0.0} m in the ground, {way.Part}");
            order = way.Step(step, at, feet);
        }
        Assert.Equal(DragonPart.Lie, way.Part);
        Assert.InRange(feet, 0, 0.6f);
    }

    /// <summary>What <see cref="DragonAim"/> sees is what happens: the jet of the body that flies comes down there and then, however long a step of the server is.</summary>
    [Theory]
    [InlineData(15, 0, 1 / 30f)]
    [InlineData(30, 20, 1 / 60f)]
    [InlineData(-40, 10, 1 / 20f)]
    public void TheFireComesDownWhereItWasSeen(float x, float z, float step)
    {
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        var at = way.Start(0, DragonNumbers.Radius, DragonNumbers.Height);
        Vector3 prey = new(x, 0, z);
        DragonDive? seen = null;
        for (var t = 0f; t < 40 && seen is null; t += step)
        {
            at += way.Step(step, at, null).Velocity * step;
            foreach (var falls in DragonNumbers.Falls)
                foreach (var curve in DragonNumbers.Curves)
                    if (seen is null && DragonAim.Look(way, at, prey, falls, curve) is { } one && one.Good(DragonNumbers.Sight)) seen = one;
        }
        Assert.NotNull(seen);
        var dive = seen.Value;
        Assert.Equal(DragonNumbers.StripLong, Vector3.Distance(dive.From, dive.To), 0.1);
        Vector3? first = null, last = null;
        way.Dive(prey, dive.Falls, dive.Curve);
        var flown = Fly(way, at, 25, step, 0, (t, body, order) =>
        {
            // Right after the last flame the jet may already point over the ground: then the one before counts.
            var lands = DragonAim.Lands(body, order.Attitude, default);
            if (t >= dive.FlameAt) first ??= lands;
            if (t < dive.FlameUntil + step) last = lands ?? last;
            if (t >= dive.FlameUntil) way.Free();
        });
        Assert.InRange(Vector3.Distance(first!.Value, dive.From), 0, 8);
        Assert.InRange(Vector3.Distance(last!.Value, dive.To), 0, 10);
        Assert.InRange(flown.Away, 0, DragonNumbers.Sight + 1);
    }

    /// <summary>What a dive must be like before it tips over for it: near enough to be drawn, on its prey, and with its mouth open in time.</summary>
    [Fact]
    public void ADiveIsGoodOnlyWhereItIsSeenAndItsMouthIsOpenInTime()
    {
        const double shut = 6;   // dive_in_right and dive_fire_in
        var dive = new DragonDive(70, 28, default, new(0, 0, 45), shut + DragonNumbers.FireFalls, shut + 1.3 + DragonNumbers.FireFalls, 0, 0, DragonNumbers.Sight, shut);
        Assert.True(dive.Good(DragonNumbers.Sight));
        Assert.False((dive with { Furthest = DragonNumbers.Sight + 0.5 }).Good(DragonNumbers.Sight));
        Assert.False((dive with { FlameAt = dive.FlameAt - 0.1 }).Good(DragonNumbers.Sight));
        Assert.False((dive with { PullsOutAt = shut - 0.1 }).Good(DragonNumbers.Sight));
        Assert.False((dive with { FlameUntil = shut + DragonClips.PullOutBurns + DragonNumbers.FireFalls + 0.1 }).Good(DragonNumbers.Sight));
        Assert.False((dive with { Along = -DragonNumbers.AlongAtFirst - 0.1 }).Good(DragonNumbers.Sight));
        Assert.False((dive with { Aside = DragonNumbers.Aside + 0.1 }).Good(DragonNumbers.Sight));
    }

    /// <summary>Wherever its prey stands, on its way round it comes past a place from which a dive leads there.</summary>
    [Fact]
    public void ThereIsAGoodMomentForEveryPrey()
    {
        List<string> never = [];
        for (var far = 0; far <= DragonNumbers.PreyWithin; far += 25)
            for (var yaw = 0; yaw < 360; yaw += far == 0 ? 360 : 60)
            {
                var place = new Flat(0, 0).Along(yaw, far);
                var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
                var at = way.Start(0, DragonNumbers.Radius, DragonNumbers.Height);
                double? found = null;
                for (var i = 0; i < 30 * DragonNumbers.WarnsMost && found is null; i++)
                {
                    at += way.Step(1 / 30f, at, null).Velocity / 30;
                    foreach (var curve in DragonNumbers.Curves)
                        if (DragonAim.Look(way, at, new((float)place.X, 0, (float)place.Z), DragonNumbers.Falls[i % DragonNumbers.Falls.Length], curve) is { } dive && dive.Good(DragonNumbers.Sight)) found = i / 30.0;
                }
                if (found is null) never.Add($"{far} m at {yaw}");
            }
        Assert.True(never.Count == 0, "no dive leads to: " + string.Join(", ", never));
    }

    // ------------------------------------------------------------------------------------------------------------- clips

    /// <summary>The clips one sees when it wants these, one after the other, each for so many seconds.</summary>
    private static List<string> Shows(params (DragonClip Wants, double Seconds)[] wants)
    {
        var looks = new DragonLooks();
        List<string> shows = [looks.Clip.Name];
        foreach (var (clip, seconds) in wants)
            for (var t = 0.0; t < seconds; t += 1 / 30.0)
                if (looks.Step(1 / 30.0, clip)) shows.Add(looks.Clip.Name);
        return shows;
    }

    [Fact]
    public void BetweenTwoLoopsItPlaysWhatLiesBetweenThem()
    {
        Assert.Equal(["glide", "beat_in", "beat", "beat_out", "glide"], Shows((DragonClips.Beat, 8), (DragonClips.Glide, 8)));
        Assert.Equal(["glide", "beat_in", "harder", "launch", "easier", "beat"], Shows((DragonClips.Launch, 12), (DragonClips.Beat, 8)));
        Assert.Equal(["glide", "roar_air", "glide"], Shows((DragonClips.Roar, 1), (DragonClips.Glide, 5)));
    }

    [Fact]
    public void ADiveWithFireShowsEachClipOnce() =>
        Assert.Equal(["glide", "dive_in_right", "dive", "dive_fire_in", "dive_fire", "pull_out_fire", "launch"],
            Shows((DragonClips.DiveIn, DragonClips.DiveIn.Seconds), (DragonClips.Dive, 0.5), (DragonClips.DiveFire, 2), (DragonClips.PullOutFire, 2.5), (DragonClips.Launch, DragonClips.PullOutFire.Seconds)));

    /// <summary>With shut wings she flies the same dive: as long, as fast, as steep, with fire at the same moments. So one way through the air serves both.</summary>
    [Fact]
    public void TheDiveWithShutWingsIsTheSameDive()
    {
        Assert.Equal(["glide", "plunge_in_right", "plunge", "plunge_fire_in", "plunge_fire", "plunge_out_fire", "launch"],
            Shows((DragonClips.PlungeIn, DragonClips.PlungeIn.Seconds), (DragonClips.Plunge, 0.5), (DragonClips.PlungeFire, 2), (DragonClips.PlungeOutFire, 2.5), (DragonClips.Launch, DragonClips.PlungeOutFire.Seconds)));
        (DragonClip Open, DragonClip Shut)[] pairs =
        [
            (DragonClips.DiveIn, DragonClips.PlungeIn), (DragonClips.DiveFireIn, DragonClips.PlungeFireIn), (DragonClips.DiveFire, DragonClips.PlungeFire),
            (DragonClips.DiveFireOut, DragonClips.PlungeFireOut), (DragonClips.PullOut, DragonClips.PlungeOut), (DragonClips.PullOutFire, DragonClips.PlungeOutFire),
        ];
        foreach (var (open, shut) in pairs)
        {
            Assert.Equal((open.Seconds, open.Flame, open.Pushes.Count), (shut.Seconds, shut.Flame, shut.Pushes.Count));
            Assert.All(open.Pushes.Zip(shut.Pushes), p => Assert.Equal(p.First, p.Second, 0.03));
            Assert.Equal(DragonTables.Of(open.Name)!.Way, DragonTables.Of(shut.Name)!.Way);
        }
    }

    [Fact]
    public void ABeatIsNeverCutInTheMiddle()
    {
        var looks = new DragonLooks();
        for (var i = 0; i < 200; i++) looks.Step(1 / 30.0, DragonClips.Beat);
        Assert.Equal(DragonClips.Beat, looks.Clip);
        var at = 0.0;
        while (looks.Clip == DragonClips.Beat)
        {
            at = looks.At;
            looks.Step(1 / 30.0, DragonClips.Glide);
        }
        Assert.InRange((at + 1 / 30.0) % DragonClips.Beat.Seam, 0, 0.04);
    }

    [Fact]
    public void EveryClipLeadsSomewhereAndEveryNameIsThereOnce()
    {
        Assert.Equal(DragonClips.All.Count, DragonClips.All.Select(c => c.Name).Distinct().Count());
        foreach (var clip in DragonClips.All)
        {
            Assert.True(clip.Seconds > 0);
            Assert.True(DragonClips.After(clip).Loops);
            foreach (var to in DragonClips.All.Where(c => c.Loops))
            {
                var looks = DragonClips.After(clip);
                var steps = 0;
                while (looks != to && steps++ < 5) looks = DragonClips.After(DragonClips.Next(looks, to));
                Assert.Equal(to, looks);
            }
        }
    }
}
