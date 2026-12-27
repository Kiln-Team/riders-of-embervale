// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where the player's own place goes while they get onto a dragon that lies there: from where they stand round her to her neck, up over it, and never through her or in a jump.</summary>
public sealed class ClimbsOnWayTests(ITestOutputHelper output)
{
    private const double Step = 1 / 120.0;

    private static double Turned(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(a, b)), 0, 1)) * 180 / Math.PI;

    /// <summary>The numbers the clips are laid on (art/dragon/climbway.py), on level ground along her neck: seconds after the last step, place, turn.</summary>
    private static (double At, AttachmentOffset Place)[] Laid(MountSide side)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "dragon-climb.json")));
        var neck = ClimbWay.Turn(ClimbsOnWay.Neck);
        return [.. file.RootElement.GetProperty(side == MountSide.Left ? "left" : "right").EnumerateArray().Select(row =>
        {
            var n = row.EnumerateArray().Select(v => v.GetSingle()).ToArray();
            var flat = ClimbsOnWay.OnHer(new(n[1], n[3]));
            return ((double)n[0], new AttachmentOffset(new Vector3(flat.X, n[2], flat.Y), Quaternion.Normalize(neck * new Quaternion(n[4], n[5], n[6], n[7]))));
        })];
    }

    private static AttachmentOffset Seat => Laid(MountSide.Left)[^1].Place;

    private static ClimbsOnWay? Plan(bool lies, Vector3 start, double yaw = 0, Func<Vector2, float?>? ground = null, Slope slope = default, float size = 1) =>
        ClimbsOnWay.Plan(lies, start, ClimbWay.Turn(yaw), ground ?? (_ => 0), slope, size);

    private static Vector3 Beside(MountSide side) => ClimbsOnWay.Stand(side) is var at ? new(at.X, 0, at.Y) : default;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheirPlaceGoesAsTheClipsAreLaid(bool left)
    {
        var side = left ? MountSide.Left : MountSide.Right;
        var way = Plan(false, Beside(side), ClimbsOnWay.Neck + (left ? 86 : -86))!;
        Assert.Equal(side, way.Side);
        var laid = Laid(side);
        Assert.True(laid.Length > 25);
        foreach (var (at, place) in laid)
        {
            var is_ = way.At(way.Walk.Seconds + at, Seat);
            Assert.True((is_.Position - place.Position).Length() < 0.002 && Turned(is_.Orientation, place.Orientation) < 0.2, $"{at:0.00}: {is_.Position} for {place.Position}, {Turned(is_.Orientation, place.Orientation):0.00} degrees off");
        }
    }

    /// <summary>Every place around her that somebody can press the prompt from.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FromWhereverThereIsAWayItGoesRoundHerAndEndsInTheSeat(bool lies)
    {
        var (ways, none, longest, fastest, slowest, map, turns) = (0, 0, 0.0, 0.0, 0.0, new List<string>(), new List<(double Most, Vector3 From, double At, double Metres)>());
        for (var z = 9.5f; z >= -8; z -= 0.5f)
        {
            var row = "";
            for (var x = -9f; x <= 9; x += 0.5f)
            {
                Vector3 start = new(x, 0.1f, z);
                if (Plan(lies, start, (x * 40 + z * 70) % 360) is not { } way)
                {
                    Assert.False(ClimbsOnWay.Reaches(lies, start));
                    (none, row) = (none + 1, row + " .");
                    continue;
                }
                (ways, row) = (ways + 1, row + (way.Side == MountSide.Left ? " l" : " r"));
                (longest, slowest) = (Math.Max(longest, way.Metres), Math.Max(slowest, way.Sits));
                Assert.InRange(way.Metres, 0, ClimbsOnWay.LongestWalk + 0.01);
                Assert.True((way.At(0, Seat).Position - start).Length() < 0.01, $"{start}: begins at {way.At(0, Seat).Position}");
                Assert.True(Turned(way.At(0, Seat).Orientation, ClimbWay.Turn((x * 40 + z * 70) % 360)) < 0.5, $"{start}: turned as it begins");
                var last = way.At(0, Seat);
                var most = (0.0, start, 0.0, way.Metres);
                for (var t = Step; t < way.Ends + 0.1; t += Step)
                {
                    var now = way.At(t, Seat);
                    var pace = (now.Position - last.Position).Length() / Step;
                    fastest = Math.Max(fastest, pace);
                    Assert.True(pace < 7, $"{start} at {t:0.00}: {pace:0.0} m/s");
                    if (Turned(now.Orientation, last.Orientation) / Step is var turned && turned > most.Item1) most = (turned, start, t, way.Metres);
                    // On foot nobody goes through her neck: the line along it from her shoulders to her jaw.
                    // Whoever she has fallen on comes out of it by the nearest way.
                    if (t < way.Walk.Seconds && t > 0.4) Assert.True(OffHerNeck(now.Position) > Math.Min(0.55, OffHerNeck(start) - 0.05), $"{start} at {t:0.00}: {now.Position} is in her neck");
                    last = now;
                }
                turns.Add(most);
                Assert.Equal(Seat, way.At(way.Arrives, Seat));
                Assert.Equal(Seat, way.At(way.Ends, Seat));
            }
            map.Add(row);
        }
        output.WriteLine($"{ways} ways, {none} places without one; the longest {longest:0.0} m, the fastest {fastest:0.0} m/s, the slowest sits after {slowest:0.00} s\n{string.Join('\n', map)}");
        output.WriteLine(string.Join('\n', turns.OrderByDescending(one => one.Most).Take(12).Select(one => $"turns by {one.Most:0} degrees a second from {one.From:0.0} at {one.At:0.00} s of {one.Metres:0.0} m")));
        Assert.True(ways > 240, $"{ways}");
        // Whoever stands with their back to her turns round on the first steps, as beside a horse.
        Assert.All(turns, one => Assert.True(one.Most < 1000, $"{one}"));
    }

    private static float OffHerNeck(Vector3 at)
    {
        Vector2 from = new(-0.35f, 3.1f), to = new(-1.0f, 6.6f), p = new(at.X, at.Z);
        var share = Math.Clamp(Vector2.Dot(p - from, to - from) / (to - from).LengthSquared(), 0, 1);
        return Vector2.Distance(p, Vector2.Lerp(from, to, share));
    }

    [Theory]
    [InlineData(false, -2.5f, 4.5f, "l")]     // beside her neck
    [InlineData(false, 1.8f, 5.5f, "r")]
    [InlineData(false, -1.5f, 7.9f, "lr")]    // before her head
    [InlineData(false, -5.4f, 2.8f, "l")]     // by the shoulder
    [InlineData(false, 0f, 2.5f, "lr")]       // she has fallen on them: under her neck, where it comes out of her shoulders
    [InlineData(false, -0.48f, 3.34f, "lr")]
    [InlineData(true, 0f, 2.5f, "lr")]
    [InlineData(false, 9f, 0f, "")]           // in the middle of the wing she has spread out
    [InlineData(false, 0f, -7f, "")]          // behind her
    [InlineData(true, -3f, 5.2f, "l")]
    [InlineData(true, 2.2f, 4.5f, "r")]
    [InlineData(true, 0f, 0f, "")]            // inside her
    [InlineData(true, 1f, -7.5f, "")]
    public void TheyClimbOnTheSideTheyStandOnAndNotFromBehind(bool lies, float x, float z, string sides)
    {
        var way = Plan(lies, new(x, 0, z));
        output.WriteLine(way is null ? "no way" : $"{way.Side}: {way.Metres:0.0} m, sits after {way.Sits:0.00} s, round {string.Join(' ', way.Corners.Select(c => FormattableString.Invariant($"({c.X:0.0} {c.Y:0.0})")))}");
        if (sides.Length == 0) Assert.Null(way);
        else Assert.Contains(way!.Side == MountSide.Left ? 'l' : 'r', sides);
    }

    /// <summary>The land beside her, by the places on her. Level and free, but for what a test puts there.</summary>
    private sealed class Land : IClimbLand
    {
        internal Func<Vector2, float?> High = _ => 0;
        internal Func<Vector3, bool> Tar = _ => false;
        internal Func<Vector3, Vector3, Probe> Goes = (_, _) => Probe.Yes;
        internal int Looks;
        public float? Ground(Vector2 at) => High(at);
        public bool Wet(Vector3 ground) => Tar(ground);
        public Probe Clear(Vector3 from, Vector3 to)
        {
            Looks++;
            return Goes(from, to);
        }

        /// <summary>A rock as wide as that about a place.</summary>
        internal static Func<Vector3, Vector3, Probe> Rock(float x, float z, float wide) => (from, to) =>
        {
            Vector2 a = new(from.X, from.Z), way = new(to.X - from.X, to.Z - from.Z), at = new(x, z);
            var share = Math.Clamp(Vector2.Dot(at - a, way) / Math.Max(way.LengthSquared(), 1e-6f), 0, 1);
            return Vector2.Distance(a + way * share, at) < wide ? Probe.No : Probe.Yes;
        };
    }

    private static (Probe Found, ClimbsOnWay? Way) In(Land land, Vector3 start, bool lies = true) => (ClimbsOnWay.Plan(lies, start, ClimbWay.Turn(0), land, default, 1, out var way), way);

    /// <summary>Nobody is led through a rock, over the edge of a cliff or into tar: they get on from the other side of her neck, or read that it doesn't go from here.</summary>
    [Fact]
    public void WhereSomethingIsInTheWayTheyGoToTheOtherSide()
    {
        // Before her head, to her left: to the left of her neck it is shorter, and to the right not much longer.
        Vector3 start = new(-2, 0, 7.5f);
        var (found, way) = In(new(), start);
        Assert.Equal((Probe.Yes, MountSide.Left), (found, way!.Side));
        var (left, right) = (ClimbsOnWay.Stand(MountSide.Left), ClimbsOnWay.Stand(MountSide.Right));
        Func<Vector2, bool> onLeft = at => Vector2.Distance(at, left) < 1.5f;
        foreach (var land in (Land[])
        [
            new() { Goes = Land.Rock(-2.3f, 5.5f, 0.6f) },
            new() { High = at => onLeft(at) ? -3 : 0 },
            new() { High = at => onLeft(at) ? null : 0 },
            new() { Tar = at => onLeft(new(at.X, at.Z)) },
        ])
        {
            (found, way) = In(land, start);
            Assert.Equal((Probe.Yes, MountSide.Right), (found, way?.Side));
        }
        // Rock on both sides: there is no way, and no other one is made up.
        (found, way) = In(new() { Goes = (_, _) => Probe.No }, start);
        Assert.Equal((Probe.No, null), (found, way));
        // Nobody knows yet: it is asked again, and nobody goes the wrong way round meanwhile.
        (found, way) = In(new() { Goes = (_, _) => Probe.Later }, start);
        Assert.Equal((Probe.Later, null), (found, way));
        // Whoever stands beside her neck already gets on there whatever is about them: there is no better place.
        Land shut = new() { Goes = (_, _) => Probe.No, Tar = _ => true, High = _ => null };
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
            Assert.Equal((Probe.Yes, side), In(shut, Beside(side) + new Vector3(side == MountSide.Left ? -0.5f : 0.5f, 0, 0)) is var near ? (near.Found, near.Way!.Side) : default);
        Assert.Equal(0, shut.Looks);
        // Tar on both sides is better than none.
        Assert.Equal(MountSide.Left, In(new() { Tar = _ => true }, start).Way!.Side);
    }

    /// <summary>Right before her nose and under her head, too: from there it is three or four steps along her neck.</summary>
    [Fact]
    public void FromBeforeHerHeadThereIsAWay()
    {
        foreach (var lies in (bool[])[true, false])
            for (var x = -1.5f; x <= 1.5f; x += 0.25f)
                for (var z = 5.5f; z <= 8.5f; z += 0.25f)
                    // At the edge of it, to her left, it is too far to either side.
                    if (z < 8 || x > -1) Assert.True(Plan(lies, new(x, 0, z)) is { Metres: <= ClimbsOnWay.LongestWalk }, $"{lies}: none from {x} {z}");
    }

    /// <summary>The prompt reaches up to whoever glides or flies over her, and down a cliff. From there they would be drawn to her through the air.</summary>
    [Theory]
    [InlineData(0, true), InlineData(1.3f, true), InlineData(-1.3f, true), InlineData(2.3f, true), InlineData(3, false), InlineData(-3, false), InlineData(float.NaN, false)]
    public void NobodyIsDrawnToHerThroughTheAir(float up, bool goes)
    {
        var at = Beside(MountSide.Left) + new Vector3(-1, up, 0);
        foreach (var lies in (bool[])[true, false])
        {
            Assert.Equal(goes, ClimbsOnWay.Reaches(lies, at));
            Assert.Equal(goes ? Probe.Yes : Probe.No, In(new(), at, lies).Found);
            Assert.Equal(goes, Plan(lies, at) is not null);
        }
    }

    /// <summary>How long it takes: from beside her about as long as it should, and from the farthest places not more than a second more.</summary>
    [Fact]
    public void ItTakesNoLongerThanItShould()
    {
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
        {
            var at = Beside(side);
            var near = Plan(false, at)!;
            var out_ = Vector3.Normalize(new Vector3(at.X, 0, at.Z) - new Vector3(-0.482f, 0, 3.343f));
            var off = Plan(false, at + out_ * 2.4f)!;
            output.WriteLine($"{side}: {near.Sits:0.00} s from beside her neck, {off.Sits:0.00} s from 2.4 m farther off");
            Assert.InRange(near.Sits, 1.8, 2.4);
            Assert.InRange(off.Sits, 2.0, 2.75);
        }
        Assert.Equal(DragonClimb.Beside with { Side = MountSide.Right }, Plan(false, Beside(MountSide.Right), ClimbsOnWay.Neck - 86)!.Climb);
    }

    [Fact]
    public void TheirBodyWalksThenClimbsAndHangsOnlyInBetween()
    {
        foreach (var (x, side, clip) in ((float, MountSide, string)[])[(-3.4f, MountSide.Left, "dragon_climb"), (2.6f, MountSide.Right, "dragon_climb_right")])
        {
            var way = Plan(false, new(x, 0, 5))!;
            Assert.Equal(MountTimes.UpClip(side, way.Walk), way.Clip(0));
            Assert.Equal(clip, way.Clip(way.Walk.Seconds));
            Assert.Equal(clip, way.Clip(way.Ends - 0.01));
            Assert.Null(way.Clip(way.Ends));
            Assert.Contains(DragonPoses.Clips, c => c.Name == clip);
            Assert.False(way.Hangs(0) || way.Hangs(way.Walk.Seconds) || way.Hangs(way.Sits));
            Assert.True(way.Hangs(way.Walk.Seconds + 1));
            Assert.Equal(new Vector2(way.Foot.At.X, way.Foot.At.Z), ClimbsOnWay.Stand(side));
        }
    }

    [Theory]
    [InlineData(14, 0), InlineData(-12, 6), InlineData(0, -15)]
    public void OnAHillTheyWalkUprightAndOnTheGround(double nose, double side)
    {
        var her = Quaternion.CreateFromYawPitchRoll(1.1f, (float)(nose * Math.PI / 180), (float)(side * Math.PI / 180));
        var facing = Quaternion.Inverse(her) * ClimbWay.Turn(200);
        // The ground is a plane she lies on, 10 cm higher at one place than that.
        var way = ClimbsOnWay.Plan(true, new(-3.6f, 0, 5.4f), facing, at => at.X > -3 && at.X < -2.4f ? 0.1f : 0, Slope.Of(her))!;
        Assert.True(Turned(her * way.At(0, Seat).Orientation, ClimbWay.Turn(200)) < 0.2);
        for (var t = 0.0; t < way.Walk.Seconds + ClimbsOnWay.TurnFrom; t += Step)
        {
            var now = way.At(t, Seat);
            Assert.True(Vector3.Transform(Vector3.UnitY, her * now.Orientation).Y > 0.9999f, $"at {t:0.00} they lean");
            if (t < way.Walk.Seconds) Assert.InRange(now.Position.Y, -0.001f, 0.101f);
        }
        Assert.Equal(Seat, way.At(way.Ends, Seat));
    }

    /// <summary>A ledge beside her doesn't take them up or down in a jump, and where nobody knows the ground they stay as high as they are.</summary>
    [Fact]
    public void ALedgeOrAnUnknownGroundIsNoJump()
    {
        foreach (var ground in (Func<Vector2, float?>[])[at => at.X < -2.2f ? 3 : 0, at => at.X < -2.2f ? -5 : 0, _ => null])
        {
            var way = Plan(true, new(-3.4f, 0, 5.4f), ground: ground)!;
            var last = way.At(0, Seat).Position;
            for (var t = Step; t < way.Walk.Seconds; t += Step)
            {
                var now = way.At(t, Seat).Position;
                Assert.True(Math.Abs(now.Y - last.Y) / Step < 5, $"{now}");
                Assert.InRange(now.Y, -0.7f, 0.7f);
                last = now;
            }
        }
    }

    [Theory]
    [InlineData(0.6f)]
    [InlineData(1.3f)]
    public void OnOneOfAnotherSizeTheyStandBesideHerAndNotInHer(float size)
    {
        var way = Plan(true, new Vector3(-3.4f, 0, 5.4f) * size, size: size)!;
        Assert.True((ClimbsOnWay.Stand(MountSide.Left, size) - ClimbsOnWay.Stand(MountSide.Left) * size).Length() < 0.001);
        for (var t = 0.4; t < way.Walk.Seconds; t += Step) Assert.True(OffHerNeck(way.At(t, Seat).Position / size) > 0.4, $"at {t:0.00}");
        Assert.Null(Plan(true, new Vector3(0, 0, -7.5f) * size, size: Math.Max(1, size)));
    }

    /// <summary>What is given to Kiln, it carries with her: whatever her neck does, they are where the way wants them.</summary>
    [Fact]
    public void AWayOnHerIsOneOnWhateverCarriesThem()
    {
        AttachmentOffset rest = new(DragonMeasures.Joint, DragonMeasures.JointTurn), slot = new(new(-0.4f, 1.3f, 3.1f), Quaternion.Normalize(new(0.3f, 0.5f, -0.2f, 0.8f)));
        AttachmentOffset at = new(new(-1.7f, 0.2f, 4.4f), ClimbWay.Turn(70));
        var given = ClimbsOnWay.AtRest(at, rest, slot);
        // Kiln: the slot now, after the slot at rest undone, after the place.
        var undone = Vector3.Transform(given.Position - rest.Position, Quaternion.Conjugate(rest.Orientation));
        var comes = slot.Position + Vector3.Transform(undone, slot.Orientation);
        var turned = slot.Orientation * Quaternion.Conjugate(rest.Orientation) * given.Orientation;
        Assert.True((comes - at.Position).Length() < 0.0001 && Turned(turned, at.Orientation) < 0.1);
        AttachmentOffset seat = new(DragonMeasures.Rider, DragonMeasures.RiderTurn);
        var rests = ClimbsOnWay.Carried(seat, rest, rest);
        Assert.True((rests.Position - seat.Position).Length() < 0.0001 && Turned(rests.Orientation, seat.Orientation) < 0.1);
        var back = ClimbsOnWay.AtRest(ClimbsOnWay.Carried(seat, rest, slot), rest, slot);
        Assert.True((back.Position - seat.Position).Length() < 0.0001 && Turned(back.Orientation, seat.Orientation) < 0.1);
    }
}
