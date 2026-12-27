// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The place of whoever finishes her (<see cref="FinishWay"/>): from wherever the prompt is to where their clip begins, and along with that, without a jump and never through anything.</summary>
public sealed class FinishWayTests(ITestOutputHelper output)
{
    private sealed class Land : IClimbLand
    {
        internal Func<Vector2, float?> High = static _ => 0;
        internal Func<Vector3, bool> Tar = static _ => false;
        internal Func<Vector3, Vector3, Probe> Goes = static (_, _) => Probe.Yes;
        public float? Ground(Vector2 at) => High(at);
        public bool Wet(Vector3 ground) => Tar(ground);
        public Probe Clear(Vector3 from, Vector3 to) => Goes(from, to);
    }

    /// <summary>Wherever the game shows "Finish it" and somebody can stand, by their feet on her, a hand's breadth apart.</summary>
    private static List<Vector3> Asked(Func<Vector2, float?> ground)
    {
        var her = new EntityTransform(new WorldPosition(3000, 80, -1200), Quaternion.Identity, Vector3.One);
        var head = SaddleRoom.InWorld(her, new(-0.89f, 0.79f, 5.41f));
        WorldPosition[] places = [head, .. FinishPlaces.Of(her, 1, head, p => ground(new((float)(p.X - her.Position.X), (float)(p.Z - her.Position.Z))) is { } y ? her.Position.Y + y : null)];
        List<Vector3> all = [];
        for (var x = -5f; x <= 4; x += 0.1f)
            for (var z = 2f; z <= 10; z += 0.1f)
                if (ground(new(x, z)) is { } y && places.Any(p => p.DistanceTo(SaddleRoom.InWorld(her, new(x, y, z))) <= FinishPlaces.Shows)) all.Add(new(x, y, z));
        return all;
    }

    private static Vector2 Flat(AttachmentOffset at) => new(at.Position.X, at.Position.Z);

#pragma warning disable KILNX038
    [Fact]
    public void TheLetGoDependsOnTheGroundNowEvenWhenTheySkip()
    {
        WorldPosition feet = new(30, 100, 10);
        Assert.Equal(RideExit.LetGo, LiveFinish.ExitAt(feet, (above, down) => above.Y > 100 && above.Y - down < 100 ? 100.01 : null, out _));
        Assert.Equal(RideExit.SafeFall, LiveFinish.ExitAt(feet, (_, _) => 98.7, out var down));
        Assert.Equal(feet with { Y = 98.7 }, down);
        Assert.Equal(RideExit.SafeFall, LiveFinish.ExitAt(feet, (_, _) => 100.5, out var up));
        Assert.Equal(feet with { Y = 100.5 }, up);
        Assert.Equal(RideExit.SafeFall, LiveFinish.ExitAt(feet, (_, _) => null, out var unknown));
        Assert.Null(unknown);
        Assert.Equal(RideExit.SafeFall, LiveFinish.ExitAt(null, (_, _) => throw new InvalidOperationException(), out _));
        Assert.Equal(RideExit.SafeFall, LiveFinish.ExitAt(feet, (_, _) => throw new InvalidOperationException(), out _));
    }

    [Fact]
    public void EvenAnImmediateStepOffHerHeadIsCheckedAgainBeforeLettingGo()
    {
        var her = new EntityTransform(new WorldPosition(30, 100, 10), Quaternion.Identity, Vector3.One);
        var feet = her.Position with { Y = 101.3 };
        Assert.Equal(RideExit.SafeFall, LiveFinish.ExitAt(feet, (_, _) => 100, out var step));
        Assert.True(LiveFinish.StepToGround(default, default, her, step!.Value, (_, seat) => new(RideMoveStatus.There, RideReason.None, seat)));
        Assert.Equal(RideExit.LetGo, LiveFinish.ExitAt(step, (_, _) => 100, out _));
        Assert.False(LiveFinish.StepToGround(default, default, her, step.Value, (_, seat) => new(RideMoveStatus.Refused, RideReason.Unavailable, seat)));
    }

    [Fact]
    public void NobodyIsLetGoByWhereTheyWereBeforeTheyWerePutDown()
    {
        // Lab 36: 0.68 m over the ground on her jaw, put down, and read as still up there in the next step. SafeFall then had Kiln move them 3.45 m away.
        WorldPosition jaw = new(30, 100.68, 10), stands = new(30, 100, 10);
        double? Ground(WorldPosition above, double down) => 100;
        Assert.Equal((null, stands), LiveFinish.OffNow(jaw, Ground, stepped: false, late: false));
        Assert.Equal((null, null), LiveFinish.OffNow(jaw, Ground, stepped: true, late: false));
        Assert.Equal((RideExit.LetGo, null), LiveFinish.OffNow(stands, Ground, stepped: true, late: false));
        // It takes too long: they drop the rest. Out of the ground nobody drops, and over a hole they are caught.
        Assert.Equal((RideExit.LetGo, null), LiveFinish.OffNow(jaw, Ground, stepped: true, late: true));
        Assert.Equal((RideExit.SafeFall, null), LiveFinish.OffNow(stands with { Y = 99.5 }, Ground, stepped: true, late: true));
        Assert.Equal((RideExit.SafeFall, null), LiveFinish.OffNow(jaw, (_, _) => null, stepped: false, late: false));
        // Whoever stands on it, as at the end of the whole scene, is let go in the first step.
        Assert.Equal((RideExit.LetGo, null), LiveFinish.OffNow(stands, Ground, stepped: false, late: false));
    }

    [Fact]
    public void ASeatThatCannotLetGoInPlaceStillEndsWithProtection()
    {
        List<RideExit> asked = [];
        RideSnapshot End(RideSessionId ride, RideExit how)
        {
            asked.Add(how);
            return how == RideExit.LetGo
                ? new(ride, new(11), SaddlePolicy.ModId, RideStatus.Active, RideReason.Unavailable)
                : new(ride, new(11), SaddlePolicy.ModId, RideStatus.Ended, RideReason.Voluntary);
        }
        Assert.Equal(RideStatus.Ended, LiveFinish.EndSeat(default, RideExit.LetGo, End));
        Assert.Equal([RideExit.LetGo, RideExit.SafeFall], asked);
        asked.Clear();
        Assert.Equal(RideStatus.Active, LiveFinish.EndSeat(default, RideExit.SafeFall, (ride, how) =>
        {
            asked.Add(how);
            return new(ride, new(11), SaddlePolicy.ModId, RideStatus.Active, RideReason.Unavailable);
        }));
        Assert.Equal([RideExit.SafeFall, RideExit.Normal], asked);
    }
#pragma warning restore KILNX038

    [Fact]
    public void ThereIsAWayFromEverywhereTheyAreAsked()
    {
        var land = new Land();
        var asked = Asked(land.High);
        Assert.True(asked.Count > 500, $"{asked.Count}");
        List<(Vector3 From, FinishWay? Way)> ways = [.. asked.Select(at => (at, FinishWay.Plan(at, Quaternion.Identity, land, default, 1, out var way) == Probe.Yes ? way : null))];
        var none = ways.Where(static w => w.Way is null).Select(static w => w.From).ToList();
        output.WriteLine($"{asked.Count} places, {none.Count} without a way: {string.Join(' ', none.Take(20).Select(static n => FormattableString.Invariant($"({n.X:0.0} {n.Z:0.0})")))}");
        var longest = ways.Where(static w => w.Way is not null).MaxBy(static w => w.Way!.Walks);
        output.WriteLine(FormattableString.Invariant($"the longest: {longest.Way!.Metres:0.0} m, {longest.Way.Walks:0.00} s from ({longest.From.X:0.0} {longest.From.Z:0.0})"));
        double Fastest(FinishWay way) => Enumerable.Range(1, (int)(way.Walks * 50)).Max(i => Vector2.Distance(Flat(way.Walk(i / 50.0)), Flat(way.Walk((i - 1) / 50.0))) * 50);
        var fast = ways.Where(static w => w.Way is not null).Select(w => Fastest(w.Way!)).Order().ToList();
        output.WriteLine(FormattableString.Invariant($"the fastest moment of each: half of them under {fast[fast.Count / 2]:0.0} m/s, nine of ten under {fast[fast.Count * 9 / 10]:0.0}, all under {fast[^1]:0.0}; {fast.Count(static f => f > 5)} of {fast.Count} over 5"));
        // The longest clip there is of a walk is made for 3.8 m (4.4 m/s): from the other side of her head they hurry, as they do on their way onto her neck.
        Assert.True(fast[^1] < 8.5 && fast[fast.Count / 2] < 4.5, $"{fast[^1]:0.0} m/s");
        // Whoever stands right on her head or neck has none, and finishes her at once.
        Assert.True(none.Count < 0.1 * asked.Count, $"{none.Count} of {asked.Count}");
        Assert.InRange(longest.Way.Walks, 1, FinishTimes.ThereWithin - 0.3);
        foreach (var (from, way) in ways)
        {
            if (way is null) continue;
            Assert.Equal(0, Vector2.Distance(new(from.X, from.Z), Flat(way.Walk(0))), 2);
            Assert.Equal(0, Vector2.Distance(FinishWay.From.At, Flat(way.Walk(way.Walks))), 2);
        }
    }

    /// <summary>From the prompt to the end, on level ground and with the ground as much higher or lower at her head as it may be: they never jump, and they end on the ground.</summary>
    [Theory, InlineData(0f), InlineData(0.55f), InlineData(-0.95f)]
    public void TheirPlaceNeverJumps(float higher)
    {
        // A slope across the way: as high as she lies far out to her left, and so much higher at her head.
        var land = new Land { High = at => higher * Math.Clamp((at.X + 5) / 2.5f, 0, 1) };
        foreach (var start in (Vector3[])[new(-3.9f, 0, 6), new(-2, 0, 7.6f), new(0.8f, 0, 6.4f)])
        {
            var from = start with { Y = land.High(new(start.X, start.Z))!.Value };
            Assert.Equal(Probe.Yes, FinishWay.Plan(from, Quaternion.Identity, land, default, 1, out var found));
            var way = found!;
            const double dt = 0.02;
            var (last, fastest, steepest) = (way.Walk(0).Position, 0f, 0f);
            for (var t = dt; t <= way.Walks + FinishTimes.Ends; t += dt)
            {
                var now = (t < way.Walks ? way.Walk(t) : way.Acts(t - way.Walks)).Position;
                fastest = Math.Max(fastest, Vector2.Distance(new(last.X, last.Z), new(now.X, now.Z)) / (float)dt);
                steepest = Math.Max(steepest, MathF.Abs(now.Y - last.Y) / (float)dt);
                last = now;
            }
            output.WriteLine(FormattableString.Invariant($"{higher:0.0} from ({start.X} {start.Z}): {fastest:0.0} m/s at the most, {steepest:0.0} m/s up or down"));
            // From the other side of her head they run, and never faster than a player sprints.
            Assert.InRange(fastest, 0.5, 8);
            Assert.InRange(steepest, 0, 4.5);
            Assert.Equal(land.High(FinishWay.To.At)!.Value, last.Y, 2);
            Assert.Equal(0, Vector2.Distance(FinishWay.To.At, new(last.X, last.Z)), 3);
            Assert.Equal(last.Y, way.Uneven, 2);
            // While their feet are on her it is she who carries them.
            Assert.Equal(0, way.Acts(5).Position.Y, 3);
        }
    }

    /// <summary>Both copies meet on her neck even when the height and tilt of the approach change.</summary>
    [Theory, InlineData(0f, 0), InlineData(0.5f, 0), InlineData(-0.9f, 0), InlineData(-0.3f, 15), InlineData(0.4f, -12)]
    public void WhatIsInTheirHandGoesWithThem(float higher, double tilts)
    {
        var slope = new Slope(Quaternion.CreateFromAxisAngle(Vector3.Normalize(new(1, 0, 0.4f)), (float)(tilts * Math.PI / 180)));
        Assert.Equal(Probe.Yes, FinishWay.Plan(new(-3.9f, higher, 6), Quaternion.Identity, new Land { High = _ => higher }, slope, 1, out var way));
        Assert.Equal(0.75f, DragonNumbers.MadeAt);
        Assert.Equal(higher, way!.Acts(0).Position.Y, 3);
        // The 75% size is baked into both clips. The running body has scale 1.
        var seat = way.Acts(FinishTimes.Blow);
        Assert.Equal(0, seat.Position.Y, 3);
        var (tip, end) = FinishSpearTests.HeldAtBlow(seat);
        Assert.InRange(Vector3.Distance(tip, new(-1.13241f, 0.81164f, 4.66053f)), 0, 0.002f);
        Assert.InRange(Vector3.Distance((tip + end) / 2, new(-1.29012f, 1.7974f, 4.98596f)), 0, 0.002f);
    }

    /// <summary>A bigger one is farther round.</summary>
    [Fact]
    public void ItGrowsWithHer()
    {
        Assert.Equal(Probe.Yes, FinishWay.Plan(new Vector3(-3.9f, 0, 6) * 1.2f, Quaternion.Identity, new Land(), default, 1.2f, out var way));
        Assert.Equal(0, Vector2.Distance(FinishWay.To.At * 1.2f, Flat(way!.Acts(4))), 3);
    }

    /// <summary>No way through a rock, into tar or over an edge, and none where nobody knows the ground: she dies at once then, as without a scene. What isn't known yet is asked again.</summary>
    [Fact]
    public void NobodyIsLedWhereTheyCantStand()
    {
        Vector3 start = new(-3.9f, 0, 7);
        Probe Found(Land land) => FinishWay.Plan(start, Quaternion.Identity, land, default, 1, out _);
        Assert.Equal(Probe.Yes, Found(new()));
        Assert.Equal(Probe.No, Found(new() { High = static _ => null }));
        Assert.Equal(Probe.No, Found(new() { High = static at => at.X > -2.5f ? -1.5f : 0 }));
        Assert.Equal(Probe.No, Found(new() { High = static at => at.X > -2.5f ? 0.7f : 0 }));
        Assert.Equal(Probe.No, Found(new() { Tar = static _ => true }));
        Assert.Equal(Probe.No, Found(new() { Goes = static (_, _) => Probe.No }));
        Assert.Equal(Probe.Later, Found(new() { Goes = static (_, _) => Probe.Later }));
        static bool Across(Vector2 at) => at is { X: < -2.9f, Y: > 5.7f and < 6.4f };
        // A hole in the middle of the way, and a rim behind the place where they stand: nobody is carried through the air. The dents of a fight they walk through.
        Assert.Equal(Probe.No, Found(new() { High = static at => Across(at) ? -2 : 0 }));
        Assert.Equal(Probe.No, Found(new() { High = static at => at.X > -1.9f ? -2 : 0 }));
        Assert.Equal(Probe.No, Found(new() { High = static at => Across(at) ? null : 0 }));
        Assert.Equal(Probe.Yes, FinishWay.Plan(start, Quaternion.Identity, new Land { High = static at => Across(at) ? -0.6f : 0 }, default, 1, out var dented));
        Assert.InRange(Enumerable.Range(0, 40).Min(i => dented!.Walk(dented.Walks * i / 40).Position.Y), -0.61, -0.4);
        // From behind her there is none that is short enough.
        Assert.Equal(Probe.No, FinishWay.Plan(new(3, 0, -9), Quaternion.Identity, new Land(), default, 1, out _));
    }
}
