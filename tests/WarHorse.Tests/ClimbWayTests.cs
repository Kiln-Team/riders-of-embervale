// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where the player's own place goes while they get on and off: from where they stand, round the horse, and nowhere in a jump.</summary>
public sealed class ClimbWayTests
{
    private const double Step = 1 / 120.0;

    /// <summary>Every quarter metre in reach of the saddle that a player can stand on, looking four ways.</summary>
    public static TheoryData<string> Starts()
    {
        var all = new TheoryData<string>();
        for (var x = -4.0; x <= 4; x += 0.5)
            for (var z = -4.0; z <= 4; z += 0.5)
                if (x * x + z * z <= 16 && Mounts.Default.Times.Outline.Depth(new((float)x, (float)z)) < 0) all.Add(FormattableString.Invariant($"{x} {z}"));
        return all;
    }

    private static ClimbWay Plan(string at, double yaw, MountSide? side = null, float startY = 0, float standY = 0)
    {
        var xz = at.Split(' ').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var start = new Vector3(xz[0], startY, xz[1]);
        var way = ClimbWay.Plan(Mounts.Default, side ?? Sides.Of(start), start, ClimbWay.Turn(yaw), standY);
        Assert.NotNull(way);
        return way;
    }

    private static double Turned(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(a, b)), 0, 1)) * 180 / Math.PI;

    private static Quaternion OnAHill(double yaw, double nose, double side) =>
        Quaternion.CreateFromYawPitchRoll((float)(yaw * Math.PI / 180), (float)(nose * Math.PI / 180), (float)(side * Math.PI / 180));

    /// <summary>Degrees between a body's own up and the world's.</summary>
    private static double Leans(Quaternion body) => Math.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, body).Y, -1, 1)) * 180 / Math.PI;

    [Theory]
    [InlineData(20, 0), InlineData(-20, 0), InlineData(0, 6), InlineData(-30, -5), InlineData(30, 5)]
    public void OnAHillAPersonOnFootStandsUprightAndOneInTheSaddleSitsAsTheHorseStands(double nose, double side)
    {
        var horse = OnAHill(70, nose, side);
        var slope = Slope.Of(horse);
        var player = ClimbWay.Turn(70 + 130);
        var up = ClimbWay.Plan(Mounts.Default, MountSide.Left, new(-1.9f, 0, 1.4f), Quaternion.Inverse(horse) * player, 0, slope)!;
        // As they stood, without a jump, and upright all the way to the stirrup.
        Assert.True(Turned(horse * up.At(0).Orientation, player) < 0.1);
        for (var t = 0.0; t < up.Walk.Seconds + Mounts.Default.Times.RiseFrom; t += Step) Assert.True(Leans(horse * up.At(t).Orientation) < 0.1, $"on at {t:0.00}: leans by {Leans(horse * up.At(t).Orientation):0.0}");
        Assert.Equal(SaddlePolicy.SaddleOffset, up.At(up.Seconds));

        foreach (var down in new IWayDown[] { new DownWay(Mounts.Default, MountSide.Left, 0, 0, Mounts.Default.Times.StandsAfter(MountSide.Left), slope), new DownWay(Mounts.Default, MountSide.Right, 0, 0, Mounts.Default.Times.StandsAfter(MountSide.Right), slope), new BehindWay(Mounts.Default, 0, (float)Mounts.Default.Times.BehindZ, slope) })
        {
            Assert.True(Turned(down.At(0).Orientation, Quaternion.Identity) < 0.1);
            for (var t = down is BehindWay ? Mounts.Default.Times.BehindTo : Mounts.Default.Times.DropTo; t < down.Seconds + 0.2; t += Step)
                Assert.True(Leans(horse * down.At(t).Orientation) < 0.1, $"{down.Clip} at {t:0.00}: leans by {Leans(horse * down.At(t).Orientation):0.0}");
        }
        foreach (var way in new IPlaceWay[] { up, new DownWay(Mounts.Default, MountSide.Left, 0, 0, Mounts.Default.Times.StandsAfter(MountSide.Left), slope), new BehindWay(Mounts.Default, 0, (float)Mounts.Default.Times.BehindZ, slope) })
            for (var t = Step; t < way.Seconds + 0.1; t += Step)
                Assert.True(Turned(way.At(t).Orientation, way.At(t - Step).Orientation) / Step < 1000, $"at {t:0.00} it turns at {Turned(way.At(t).Orientation, way.At(t - Step).Orientation) / Step:0} degrees a second");
    }

    [Fact]
    public void OnLevelGroundAHillChangesNothing()
    {
        for (var yaw = -180.0; yaw < 180; yaw += 7) Assert.Equal(default, Slope.Of(ClimbWay.Turn(yaw)));
        Assert.Equal(default, Slope.Of(OnAHill(40, 0.05, 0)));
        Assert.NotEqual(default, Slope.Of(OnAHill(40, 1, 0)));
    }

    [Theory]
    [MemberData(nameof(Starts))]
    public void ItBeginsWhereThePlayerStandsAndEndsInTheSaddleWithoutAJump(string at)
    {
        foreach (var yaw in (double[])[0, 90, 180, -90])
        {
            var way = Plan(at, yaw, startY: 0.1f, standY: -0.2f);
            var first = way.At(0);
            var xz = at.Split(' ').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.True((first.Position - new Vector3(xz[0], 0.1f, xz[1])).Length() < 1e-3, $"{at}: begins at {first.Position}");
            Assert.True(Turned(first.Orientation, ClimbWay.Turn(yaw)) < 0.1);
            Assert.Equal(SaddlePolicy.SaddleOffset, way.At(way.Seconds));

            var before = first;
            var speed = Vector3.Zero;
            for (var t = Step; t < way.Seconds + 0.1; t += Step)
            {
                var now = way.At(t);
                Assert.InRange(now.Orientation.Length(), 0.9995f, 1.0005f);
                var going = (now.Position - before.Position) / (float)Step;
                Assert.True(going.Length() < 7, $"{at} at {t:0.00}: {going.Length():0.0} m/s");
                Assert.True((going - speed).Length() < 0.75, $"{at} at {t:0.00}: the speed jumps by {(going - speed).Length():0.00} m/s");
                Assert.True(Turned(now.Orientation, before.Orientation) / Step < 1000, $"{at} at {t:0.00}: turns at {Turned(now.Orientation, before.Orientation) / Step:0} degrees a second");
                (before, speed) = (now, going);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Starts))]
    public void NobodyWalksThroughTheHorse(string at)
    {
        var way = Plan(at, 0);
        for (var t = 0.0; t < way.Walk.Seconds; t += Step)
        {
            var p = way.At(t).Position;
            // Bends cut the corners of the outline a little: it is half a person wider than the horse.
            Assert.True(Mounts.Default.Times.Outline.Depth(new(p.X, p.Z)) < 0.12, $"{at} at {t:0.00}: {Mounts.Default.Times.Outline.Depth(new(p.X, p.Z)):0.00} m inside");
        }
    }

    [Fact]
    public void EachPlayerGoesToTheirOwnSideAndTheFarOneIsReachedRoundTheHorse()
    {
        Assert.Equal(MountSide.Left, Sides.Of(new(-1.5f, 0, 0)));
        Assert.Equal(MountSide.Right, Sides.Of(new(1.5f, 0, 0)));
        Assert.Equal(MountSide.Left, Sides.Of(new(0, 0, 3)));
        var round = Mounts.Default.Times.Outline.Around(new(1.4f, 0.5f), Mounts.Default.Times.Stand(MountSide.Left));
        Assert.True(round.Count > 3);
        Assert.True(MountOutline.Length(round) > 4);
        Assert.Equal(2, Mounts.Default.Times.Outline.Around(new(-3, 1), Mounts.Default.Times.Stand(MountSide.Left)).Count);
    }

    [Fact]
    public void ThePlayerWalksAheadNotSideways()
    {
        var way = Plan("0 -3.5", 0);
        var most = 0.0;
        for (var t = 0.4; t < way.Walk.Seconds - 0.4; t += Step)
        {
            var go = way.At(t + Step).Position - way.At(t).Position;
            most = Math.Max(most, Turned(way.At(t).Orientation, ClimbWay.Turn(Math.Atan2(go.X, go.Z) * 180 / Math.PI)));
        }
        Assert.InRange(most, 0, 25);
    }

    /// <summary>A client draws every update as it comes, 30 a second: a longer step would be seen as a jump.</summary>
    [Theory]
    [MemberData(nameof(Starts))]
    public void NoUpdateMovesThePlayerMoreThanFifteenCentimetres(string at)
    {
        var way = Plan(at, 90);
        if (way.Metres > 3.9) return;                        // right behind the horse at arm's length and more: the longest run there is
        for (var t = 0.0; t < way.Seconds; t += 1 / 30.0)
            Assert.InRange(Vector3.Distance(way.At(t).Position, way.At(t + 1 / 30.0).Position), 0, 0.15);
    }

    [Fact]
    public void ItTakesAsLongAsAPersonWould()
    {
        Assert.InRange(Plan("-1 0", 60).Seconds, 1.2, 1.5);
        Assert.InRange(Plan("0 3.5", 180).Seconds, 1.8, 2.4);
        Assert.InRange(Plan("0 -4", 0).Seconds, 1.8, 2.4);
    }

    [Fact]
    public void TheRightSideMirrorsTheLeft()
    {
        var left = Plan("-2 1.5", 140);
        var right = Plan("2 1.5", -140);
        for (var t = 0.0; t < left.Seconds; t += 0.05)
        {
            var (a, b) = (left.At(t), right.At(t));
            Assert.True((a.Position - b.Position with { X = -b.Position.X }).Length() < 1e-3);
            Assert.True(Turned(a.Orientation, b.Orientation with { Y = -b.Orientation.Y, Z = -b.Orientation.Z }) < 0.2);
        }
    }

    [Fact]
    public void AStartInsideTheHorsesRoomGoesStraightOutFirst()
    {
        var way = Mounts.Default.Times.Outline.Around(new(0.5f, 0.3f), Mounts.Default.Times.Stand(MountSide.Right));
        Assert.True(way[1].X > 0.8f);
        Assert.Equal(0.3f, way[1].Y, 2);
    }

    [Theory]
    [InlineData(nameof(MountSide.Left)), InlineData(nameof(MountSide.Right))]
    public void TheWayDownEndsOnTheGroundOutsideTheHorse(string name)
    {
        var side = Enum.Parse<MountSide>(name);
        var way = new DownWay(Mounts.Default, side, -0.3f, -0.4f, Mounts.Default.Times.StandsAfter(side));
        Assert.Equal(SaddlePolicy.SaddleOffset, way.At(0));
        var last = way.At(way.Seconds);
        Assert.Equal(-0.4f, last.Position.Y, 4);
        // The horse's widest ball is 0.9 m round its middle, a player 0.35 m.
        Assert.True(new Vector2(last.Position.X, last.Position.Z).Length() >= 1.25, $"{last.Position}");
        Assert.Equal(Sides.Out(side), Math.Sign(last.Position.X));
        Assert.Equal(-0.3f, way.At(Mounts.Default.Times.FeetDownAt).Position.Y, 2);

        var (before, speed) = (way.At(0), Vector3.Zero);
        for (var t = Step; t < way.Seconds + 0.1; t += Step)
        {
            var now = way.At(t);
            var going = (now.Position - before.Position) / (float)Step;
            Assert.True((going - speed).Length() < 0.4, $"at {t:0.00}: the speed jumps by {(going - speed).Length():0.00} m/s");
            Assert.True(now.Position.Y <= before.Position.Y + 1e-4 || t > Mounts.Default.Times.FeetDownAt);
            (before, speed) = (now, going);
        }
    }

    [Fact]
    public void AHurriedRiderIsStillMovedSmoothly()
    {
        var from = new AttachmentOffset(new(-1, 0, 0.2f), ClimbWay.Turn(60));
        var way = new HurryWay(Mounts.Default, from);
        Assert.True((way.At(0).Position - from.Position).Length() < 1e-4);
        Assert.Equal(SaddlePolicy.SaddleOffset, way.At(MountTimes.HurrySeconds));
        for (var t = Step; t < way.Seconds; t += Step) Assert.True((way.At(t).Position - way.At(t - Step).Position).Length() < 0.11);
    }

    /// <summary>The clips are made on the place art/anim/ways.py computes: it has to be the place the server moves the player to.</summary>
    [Fact]
    public void TheClipsHangOnTheSamePlaceAsThePlayer()
    {
        using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "ways.json")));
        foreach (var one in file.RootElement.EnumerateArray())
        {
            var standY = one.GetProperty("standY").GetSingle();
            var clip = one.GetProperty("clip").GetString()!;
            IPlaceWay way;
            if (one.TryGetProperty("falls", out _))
            {
                var side = clip.EndsWith('l') ? MountSide.Left : MountSide.Right;
                way = new FallWay(Mounts.Default, side, standY, Mounts.Default.Times.FallsTo(side));
                Assert.Equal(clip, ((FallWay)way).Clip);
            }
            else
            {
                var start = one.GetProperty("start").EnumerateArray().Select(v => v.GetSingle()).ToArray();
                var at = new Vector3(start[0], start[1], start[2]);
                way = ClimbWay.Plan(Mounts.Default, Sides.Of(at), at, ClimbWay.Turn(one.GetProperty("yaw").GetDouble()), standY)!;
                Assert.Equal(clip, ((ClimbWay)way).Clip);
            }
            foreach (var row in one.GetProperty("way").EnumerateArray())
            {
                var v = row.EnumerateArray().Select(x => x.GetDouble()).ToArray();
                var now = way.At(v[0]);
                Assert.True((now.Position - new Vector3((float)v[1], (float)v[2], (float)v[3])).Length() < 0.002, $"{clip} at {v[0]}: {now.Position}, not {v[1]} {v[2]} {v[3]}");
                Assert.True(Turned(now.Orientation, ClimbWay.Turn(v[4])) < 0.3, $"{clip} at {v[0]}: looks elsewhere");
            }
        }
    }

    [Theory]
    [InlineData("-1.1 0.8", 120, "s"), InlineData("-1.1 1.2", 60, "b"), InlineData("-1.1 -0.6", 60, "h"), InlineData("-1.7 -0.2", 60, "")]
    public void WhoStandsAlongTheFlankStepsAcrossInsteadOfTurningIntoTheWay(string at, double yaw, string how)
    {
        var from = at.Split(' ').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        foreach (var right in new[] { false, true })
        {
            var start = new Vector3(right ? -from[0] : from[0], 0, from[1]);
            var way = ClimbWay.Plan(Mounts.Default, Sides.Of(start), start, ClimbWay.Turn(right ? -yaw : yaw), 0)!;
            Assert.True(way.Metres is > 0.2 and < 1.2, $"{way.Metres} m");
            Assert.EndsWith(how, way.Walk.Name);
            Assert.Equal(how.Length == 0, way.Walk.Lead == 0);
        }
    }

    [Fact]
    public void OneClipForEachWayAndSide()
    {
        var names = Enum.GetValues<MountSide>().SelectMany(s => Mounts.Default.Times.WalkUps.Select(w => MountTimes.UpClip(s, w)).Append(MountTimes.DownClip(s))).Append(MountTimes.BehindClip).ToArray();
        Assert.Equal(names.Order(StringComparer.Ordinal), RiderPose.Clips.Select(c => c.Name).Where(n => n.StartsWith("saddle_up_", StringComparison.Ordinal) || n.StartsWith("saddle_down_", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        foreach (var way in Mounts.Default.Times.WalkUps) Assert.All(way.Steps, s => Assert.InRange(s, 0.05, way.Seconds));
    }
}
