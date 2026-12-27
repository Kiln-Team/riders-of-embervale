// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A player's own game draws a rider who gets on or off along the way, frame by frame, however unevenly the server's places come:
/// here with the steps a real server took (steps.txt), at 60 and at 144 frames a second.</summary>
public sealed class RiderGlideTests(ITestOutputHelper output)
{
    private static Slope Hill => Slope.Of(Quaternion.CreateFromYawPitchRoll(0.8f, 0.35f, 0.08f));
    private static readonly Dictionary<string, IPlaceWay> Ways = new()
    {
        ["on: left, back to the horse"] = ClimbWay.Plan(Mounts.Default, MountSide.Left, new(-1.6f, 0.03f, 0.35f), ClimbWay.Turn(-90), -0.02f)!,
        ["on: right, a step behind"] = ClimbWay.Plan(Mounts.Default, MountSide.Right, new(1.35f, 0, -1.0f), ClimbWay.Turn(-30), 0.05f)!,
        ["on: right, a step behind/far"] = ClimbWay.Plan(Mounts.Default, MountSide.Right, new(0.4f, 0, 3.6f), ClimbWay.Turn(180), 0.05f)!,
        ["off: left, back to the horse"] = new DownWay(Mounts.Default, MountSide.Left, -0.03f, 0.01f, Mounts.Default.Times.StandsAfter(MountSide.Left)),
        ["off: left, back to the horse/thrown to the right, on a hill"] = new FallWay(Mounts.Default, MountSide.Right, -0.12f, Mounts.Default.Times.FallsTo(MountSide.Right) + new Vector2(0.1f, 0), Hill),
        ["off: left, back to the horse/behind"] = new BehindWay(Mounts.Default, 0.02f, (float)Mounts.Default.Times.BehindZ),
        ["on: left, back to the horse/on a hill"] = ClimbWay.Plan(Mounts.Default, MountSide.Left, new(-1.6f, 0.03f, 0.35f), ClimbWay.Turn(-90), -0.02f, Hill)!,
        ["off: left, back to the horse/from a bare back"] = new DownWay(Mounts.Of("pegasus"), MountSide.Left, -0.03f, 0.01f, Mounts.Of("pegasus").Times.StandsAfter(MountSide.Left), default, Mounts.Of("pegasus").Times.SeatOn(1).Position),
        ["off: left, back to the horse/behind from a bare back"] = new BehindWay(Mounts.Of("pegasus"), 0.02f, (float)Mounts.Of("pegasus").Times.BehindZ, default, Mounts.Of("pegasus").Times.SeatOn(1).Position),
        ["off: left, back to the horse/on a hill"] = new DownWay(Mounts.Default, MountSide.Left, -0.03f, 0.01f, Mounts.Default.Times.StandsAfter(MountSide.Left), Hill),
        ["off: left, back to the horse/behind on a hill"] = new BehindWay(Mounts.Default, 0.02f, (float)Mounts.Default.Times.BehindZ, Hill),
    };

    public static TheoryData<string, int, string> Screens()
    {
        var all = new TheoryData<string, int, string>();
        foreach (var way in Ways.Keys)
            foreach (var fps in (int[])[60, 144])
                foreach (var how in (string[])["even", "uneven", "in pairs", "a gap"]) all.Add(way, fps, how);
        return all;
    }

    /// <summary>When the server moved the rider (seconds), and where to.</summary>
    private static List<(double At, AttachmentOffset Place)> Moves(string name, IPlaceWay way)
    {
        var line = File.ReadLines(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "steps.txt")).Single(l => l.StartsWith(name.Split('/')[0] + "|", StringComparison.Ordinal));
        var steps = line[(line.IndexOf('|') + 1)..].Split(' ').Select(s => (Ms: double.Parse(s.TrimEnd('*'), CultureInfo.InvariantCulture), Moved: s.EndsWith('*'))).ToList();
        List<(double, AttachmentOffset)> moves = [];
        double at = 0;
        // That rider sat or stood after a while: from there on, on a longer way, it goes on as it began, every second step.
        var arrived = Enumerable.Range(1, steps.Count - 5).First(k => k + 5 >= steps.Count || !steps.Skip(k + 1).Take(4).Any(s => s.Moved));
        for (var k = 0; k / 60.0 < way.Seconds + 0.1; k++)
        {
            var (ms, moved) = k < steps.Count ? steps[k] : (16.7, false);
            at += ms / 1000;
            if (k <= arrived ? moved : k % 2 == 0) moves.Add((at, way.At(k / 60.0)));
        }
        return moves;
    }

    /// <summary>When each of them arrives. None overtakes another.</summary>
    private static List<double> Arrivals(List<(double At, AttachmentOffset Place)> moves, string how)
    {
        var random = new Random(7);
        List<double> all = [];
        double last = 0;
        for (var i = 0; i < moves.Count; i++)
        {
            var late = how switch
            {
                "uneven" => 0.025 * random.NextDouble(),
                // Every second one waits for the next: two at once, then none for 67 ms.
                "in pairs" => i % 2 == 0 && i + 1 < moves.Count ? moves[i + 1].At - moves[i].At : 0,
                "a gap" => i % 9 == 4 ? 0.05 : 0,
                _ => 0,
            };
            last = Math.Max(last, moves[i].At + 0.02 + late);
            all.Add(last);
        }
        return all;
    }

    private sealed record Drawing(double Step, double Jerk, double Turn, double TurnJerk);

    private static Drawing Measure(IReadOnlyList<AttachmentOffset> drawn, double frame)
    {
        double step = 0, jerk = 0, turn = 0, turnJerk = 0, turnedBefore = 0;
        var before = Vector3.Zero;
        for (var i = 1; i < drawn.Count; i++)
        {
            var moved = drawn[i].Position - drawn[i - 1].Position;
            var turned = Degrees(drawn[i].Orientation, drawn[i - 1].Orientation);
            step = Math.Max(step, moved.Length());
            jerk = Math.Max(jerk, (moved - before).Length() / frame);
            turn = Math.Max(turn, turned);
            turnJerk = Math.Max(turnJerk, Math.Abs(turned - turnedBefore) / frame);
            (before, turnedBefore) = (moved, turned);
        }
        return new(100 * step, jerk, turn, turnJerk);
    }

    private static double Degrees(Quaternion a, Quaternion b)
    {
        var d = Quaternion.Normalize(a * Quaternion.Inverse(b));
        return 2 * Math.Asin(Math.Min(1, new Vector3(d.X, d.Y, d.Z).Length())) * 180 / Math.PI;
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void EveryFrameGoesOnEvenlyHoweverThePlacesCome(string name, int fps, string how)
    {
        var way = Ways[name];
        var moves = Moves(name, way);
        var arrivals = Arrivals(moves, how);
        var frame = 1.0 / fps;
        var wavers = new Random(3);
        var glide = new Glide(way);
        List<AttachmentOffset> raw = [], drawn = [], ideal = [];
        double furthest = 0;
        int? doneAt = null;
        var end = way.Seconds + 0.6;
        for (var i = 0; i * frame < end; i++)
        {
            var shown = i * frame;
            var now = shown + 0.0015 * wavers.NextDouble();     // when in the frame the game gets to it
            var have = arrivals.FindLastIndex(a => a <= now);
            var sent = have < 0 ? way.At(0) : moves[have].Place;
            raw.Add(sent);
            var place = glide.Done ? sent : glide.Frame(sent, now);
            if (glide.Done) doneAt ??= i;
            drawn.Add(place);
            ideal.Add(way.At(shown - 0.02 - moves[0].At));
            furthest = Math.Max(furthest, Vector3.Distance(place.Position, ideal[^1].Position));
        }
        var (r, d, best) = (Measure(raw, frame), Measure(drawn, frame), Measure(ideal, frame));
        output.WriteLine(FormattableString.Invariant(
            $"GLIDE|{name}|{fps}|{how}|step {r.Step:0.0} > {d.Step:0.0} (way {best.Step:0.0}) cm|speed jumps {r.Jerk:0.00} > {d.Jerk:0.00} (way {best.Jerk:0.00}) m/s|turn {r.Turn:0.0} > {d.Turn:0.0} (way {best.Turn:0.0}) deg|turn speed jumps {r.TurnJerk:0} > {d.TurnJerk:0} (way {best.TurnJerk:0}) deg/s|off the server's {100 * furthest:0.0} cm|hands over {doneAt * frame - way.Seconds:0.00} s after"));

        Assert.True(d.Step <= best.Step * 1.35 + 0.1, $"{name} {fps} {how}: a frame moves the rider {d.Step:0.0} cm, the way itself {best.Step:0.0}");
        Assert.True(d.Jerk <= best.Jerk + 0.35, $"{name} {fps} {how}: the speed jumps by {d.Jerk:0.00} m/s between two frames, on the way itself {best.Jerk:0.00}");
        Assert.True(d.TurnJerk <= best.TurnJerk + 60, $"{name} {fps} {how}: the turning jumps by {d.TurnJerk:0} degrees a second, on the way itself {best.TurnJerk:0}");
        Assert.Equal(raw[0], drawn[0]);
        Assert.Equal(raw[^1], drawn[^1]);
        Assert.NotNull(doneAt);
        Assert.InRange(doneAt.Value * frame, 0, way.Seconds + 0.45);
    }

    [Fact]
    public void GettingUpAtOnceInTheMiddleGoesOnFromWhereTheRiderIsDrawn()
    {
        var up = Ways["on: right, a step behind"];
        var glide = new Glide(up);
        const double frame = 1 / 144.0;
        var last = default(AttachmentOffset);
        double t = 0;
        for (; t < 0.9; t += frame) last = glide.Frame(up.At(Math.Floor(t * 30) / 30), t);
        var from = up.At(Math.Floor(t * 30) / 30);
        IPlaceWay hurry = new HurryWay(Mounts.Default, from);
        var next = new Glide(hurry);
        next.GoesOnFrom(glide);
        var began = t;
        double longest = 0;
        var speed = 0.0;
        for (; t < began + hurry.Seconds + 0.5 && !next.Done; t += frame)
        {
            var place = next.Frame(hurry.At(Math.Floor((t - began) * 30) / 30), t);
            longest = Math.Max(longest, Vector3.Distance(place.Position, last.Position));
            last = place;
        }
        for (var s = 0.0; s < hurry.Seconds; s += frame) speed = Math.Max(speed, Vector3.Distance(hurry.At(s + frame).Position, hurry.At(s).Position));
        Assert.True(next.Done);
        Assert.Equal(SaddlePolicy.SaddleOffset, last);
        Assert.True(longest < speed * 1.4 + 0.004, $"{100 * longest:0.0} cm in a frame, the way {100 * speed:0.0}");
    }

    /// <summary>A server that steps its world 60 or 24.5 times a second, and a rider it moves in every second step: the whole of it, from the
    /// ride to the screen.</summary>
    [Theory]
    [InlineData(60, 60), InlineData(60, 144), InlineData(24.5, 60), InlineData(24.5, 144)]
    public void AServerWithFewStepsStillHasARiderWhoMovesEvenly(double stepsASecond, int fps)
    {
        EntityId rider = new(16), horse = new(2048);
        var world = new FakeWorld { SeatBody = horse, CanMoveRiders = true, MoveTakes = 2 };
        world.Characters[rider] = new(5, Guid.NewGuid());
        world.Places[horse] = new(100, 20, -40);
        world.GroundAt = above => (Probe.Yes, above with { Y = 20 });
        world.SetHealth(horse, 500, 500);
        world.Places[rider] = new(100 - 3.2, 20, -40 + 0.9);
        world.Yaws[rider] = 100;
        var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!);
        saddle.Offer(new HorseBody(horse, world.Characters[rider], default, Liveries.Default));
        // What the server did: when, where the rider was then, and how many ways it had told of.
        List<(double At, AttachmentOffset Place, int Told)> server = [];
        ulong step = 0;
        void Steps(double seconds)
        {
            for (var end = step + seconds * stepsASecond; step < end;)
            {
                saddle.Tick(new SaddleTick(++step, 1 / stepsASecond));
                world.StepMoves();
                world.SeatAll();
                if (world.Riding.TryGetValue(rider, out var at)) server.Add((step / stepsASecond, at, world.Shown.Count));
            }
        }
        world.Press(rider, horse);
        Steps(3.5);
        world.Input.Current = FakeWorld.Keys(step + 1, PlayerInputButtons.Sneak);
        Steps(3);
        Assert.Equal(0, saddle.RideCount);
        Assert.Equal([WayKind.Up, WayKind.Down], world.Shown.Select(s => s.Note.Kind));

        for (var k = 0; k < 2; k++)
        {
            var way = world.Shown[k].Note.Way()!;
            var part = server.Where(s => s.Told == k + 1).ToList();
            var glide = new Glide(way);
            List<AttachmentOffset> drawn = [], ideal = [];
            var frame = 1.0 / fps;
            for (var i = 0; i * frame < way.Seconds + 0.5; i++)
            {
                var now = part[0].At + i * frame;
                var sent = part.FindLast(s => s.At <= now + 1e-9).Place;
                drawn.Add(glide.Done ? sent : glide.Frame(sent, now));
                ideal.Add(way.At(i * frame));
            }
            var (d, best) = (Measure(drawn, frame), Measure(ideal, frame));
            var longest = part.Zip(part.Skip(1), (a, b) => 100 * Vector3.Distance(a.Place.Position, b.Place.Position)).Max();
            output.WriteLine(FormattableString.Invariant($"SERVER|{stepsASecond}|{fps}|{world.Shown[k].Note.Kind}|server's longest move {longest:0.0} cm|a frame {d.Step:0.0} (way {best.Step:0.0}) cm|speed jumps {d.Jerk:0.00} (way {best.Jerk:0.00}) m/s|done {glide.Done}"));
            Assert.True(glide.Done);
            Assert.True(d.Step <= best.Step * 1.6 + 0.1, $"a frame moves the rider {d.Step:0.0} cm, the way itself {best.Step:0.0}");
            Assert.True(d.Jerk <= best.Jerk + 0.8, $"the speed jumps by {d.Jerk:0.00} m/s between two frames, on the way itself {best.Jerk:0.00}");
        }
    }

    /// <summary>The place of somebody who got on another horse, or whom nobody has drawn for a while, says nothing of where they are now.</summary>
    [Theory]
    [InlineData(5u, 0.1, true), InlineData(6u, 0.1, false), InlineData(5u, 0.8, false)]
    public void ANewWayGoesOnFromTheLastOneOnlyOnTheSameHorseAndAtOnce(uint horse, double later, bool goesOn)
    {
        var up = Ways["on: right, a step behind/far"];
        var first = new RiderGlides.Rider(new Glide(up), WayKind.Up, 0);
        RiderPlace On(uint h, AttachmentOffset at) => new() { Horse = h, At = at.Position, Turn = at.Orientation };
        for (var i = 0; i < 40; i++)
        {
            var place = On(5, up.At(i / 60.0));
            RiderGlides.Draw(first, ref place, i / 60.0);
            RiderGlides.PutBack(first, ref place);
        }
        var down = Ways["off: left, back to the horse"];
        var next = new RiderGlides.Rider(new Glide(down), WayKind.Down, 0, first);
        var now = On(horse, down.At(0));
        RiderGlides.Draw(next, ref now, 39 / 60.0 + later);
        var apart = Vector3.Distance(now.At, down.At(0).Position);
        Assert.True(goesOn ? apart > 0.1 : apart < 0.001, $"{apart:0.00} m from where the server has them");
    }

    [Fact]
    public void AHorseThatTurnsAtOnceHasItsRiderWithoutAHop()
    {
        var way = Ways["on: right, a step behind"];
        var glide = new Glide(way);
        AttachmentOffset last = default;
        var i = 0;
        for (; !glide.Done && i < 600; i++)
        {
            var t = Math.Floor(i / 144.0 * 30) / 30;
            // It begins to lean before the rider quite sits, up to 12 degrees.
            var angle = Math.Clamp(t - way.Seconds + 0.15, 0, 0.35) * 0.6;
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)angle);
            var at = way.At(t);
            AttachmentOffset sent = angle > 0 ? new(Vector3.Transform(at.Position, turn), turn * at.Orientation) : at;
            var place = glide.Frame(sent, i / 144.0);
            if (i > 0) Assert.True(Vector3.Distance(place.Position, last.Position) < 0.03, $"{100 * Vector3.Distance(place.Position, last.Position):0.0} cm at {i / 144.0:0.00}");
            last = place;
        }
        Assert.InRange(i / 144.0, way.Seconds - 0.2, way.Seconds + 0.9);
    }

    [Fact]
    public void ARiderTheServerLeavesHalfwayStopsSoftlyThere()
    {
        var way = Ways["on: right, a step behind/far"];
        var glide = new Glide(way);
        var stays = way.At(0.8);
        AttachmentOffset last = default, place = default;
        for (var i = 0; i < 300; i++)
        {
            var t = i / 144.0;
            (last, place) = (place, glide.Frame(t < 0.8 ? way.At(Math.Floor(t * 30) / 30) : stays, t));
        }
        Assert.True(Vector3.Distance(last.Position, place.Position) < 0.0001);
        Assert.False(glide.Done);
        Assert.True(Vector3.Distance(place.Position, stays.Position) < 0.001, $"{Vector3.Distance(place.Position, stays.Position):0.00} m ahead of the server");
    }

    [Fact]
    public void APlaceThatIsNotOnTheWayIsFollowedSoftly()
    {
        var way = Ways["off: left, back to the horse"];
        var glide = new Glide(way);
        AttachmentOffset elsewhere = new(new(3, 1, 0), Quaternion.Identity);
        var last = glide.Frame(way.At(0), 0);
        for (var i = 1; i < 144; i++)
        {
            var place = glide.Frame(i < 30 ? way.At(i / 144.0) : elsewhere, i / 144.0);
            Assert.True(Vector3.Distance(place.Position, last.Position) < 0.4);
            last = place;
        }
        Assert.True(Vector3.Distance(last.Position, elsewhere.Position) < 0.001);
    }

    [Theory]
    [InlineData("on: left, back to the horse")]
    [InlineData("on: right, a step behind/far")]
    [InlineData("off: left, back to the horse")]
    [InlineData("off: left, back to the horse/behind")]
    [InlineData("off: left, back to the horse/thrown to the right, on a hill")]
    [InlineData("on: left, back to the horse/on a hill")]
    [InlineData("off: left, back to the horse/on a hill")]
    [InlineData("off: left, back to the horse/behind on a hill")]
    [InlineData("off: left, back to the horse/from a bare back")]
    [InlineData("off: left, back to the horse/behind from a bare back")]
    public void AnotherGameMakesTheSameWayOfTheMessage(string name)
    {
        var way = Ways[name];
        var writer = new NetWriter();
        new RiderWayMessage(new(77), way.Note).Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var read = RiderWayMessage.Decode(ref reader);
        Assert.Equal(new EntityId(77), read.Rider);
        Assert.True(read.Sound);
        var same = read.Way.Way();
        Assert.NotNull(same);
        Assert.Equal(way.Seconds, same.Seconds);
        for (var t = 0.0; t < way.Seconds + 0.1; t += 0.05) Assert.Equal(way.At(t), same.At(t));
    }

    [Fact]
    public void NumbersNoWayCanBeMadeOfAreLeftAlone()
    {
        var note = Ways["on: left, back to the horse"].Note;
        Assert.False(new RiderWayMessage(new(1), note with { From = new(float.NaN, 0, 0) }).Sound);
        Assert.False(new RiderWayMessage(new(1), note with { Facing = default }).Sound);
        Assert.False(new RiderWayMessage(new(1), note with { LastY = float.PositiveInfinity }).Sound);
        Assert.False(new RiderWayMessage(new(1), note with { LastY = 900 }).Sound);
        Assert.False(new RiderWayMessage(new(1), note with { FirstY = -1e30f }).Sound);
        Assert.False(new RiderWayMessage(new(1), note with { Kind = WayKind.Down, Stands = new(1e6f, 0) }).Sound);
        Assert.Null((note with { Kind = (WayKind)9 }).Way());
    }

    [Fact]
    public void ThePlaceIsSwappedForTheDrawingOnlyAndPutBack()
    {
        var way = Ways["off: left, back to the horse"];
        var rider = new RiderGlides.Rider(new Glide(way), WayKind.Down, 0);
        RiderPlace Sent(double t) => new() { Horse = 5, At = way.At(t).Position, Turn = way.At(t).Orientation };
        var place = Sent(0);
        RiderGlides.Draw(rider, ref place, 0);
        RiderGlides.PutBack(rider, ref place);
        for (var i = 1; i < 30; i++)
        {
            var sent = Sent(Math.Floor(i / 4.0) / 30);
            place = sent;
            RiderGlides.Draw(rider, ref place, i / 120.0);
            Assert.Equal(5u, place.Horse);
            Assert.Equal(rider.Glide.Drawn, place.Offset);
            RiderGlides.PutBack(rider, ref place);
            Assert.Equal(sent, place);
        }
        // Once it wasn't put back: what we wrote isn't taken for something the server said.
        RiderGlides.Draw(rider, ref place, 0.26);
        var ours = place;
        RiderGlides.Draw(rider, ref place, 0.27);
        Assert.NotEqual(ours, rider.Sent);
        // Taken off the horse in between: not our business any more.
        RiderPlace off = default;
        RiderGlides.PutBack(rider, ref off);
        Assert.Equal(default, off);
        // A component that isn't what we think stays as it is.
        RiderPlace odd = new() { Horse = 5, At = new(1, 2, 3), Turn = new(4, 4, 4, 4) };
        var asItWas = odd;
        RiderGlides.Draw(rider, ref odd, 0.28);
        Assert.Equal(asItWas, odd);
    }
}
