// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where the player's own place goes while they climb down from a dragon that lies there: as in the accepted clip until their hands slide, and then onto the ground as it really is.</summary>
public sealed class ClimbsOffWayTests(ITestOutputHelper output)
{
    private const double Step = 1 / 120.0;

    /// <summary>How high the lower one of their soles is over the level ground in the clip (seconds, metres; the lower one of the two clips).</summary>
    private static readonly (double At, double High)[] s_soles = [(0.92, 1.55), (1.0, 1.27), (1.1, 0.91), (1.2, 0.61), (1.3, 0.37), (1.4, 0.199), (1.5, 0.056)];

    private static double Turned(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(a, b)), 0, 1)) * 180 / Math.PI;

    /// <summary>The numbers the clips are laid on (art/dragon/climbway.py), on level ground along her neck, or where it is 0.8 m lower there: seconds, place, turn.</summary>
    private static (double At, AttachmentOffset Place)[] Laid(MountSide side, bool lower = false)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "dragon-climb-off.json")));
        var neck = ClimbWay.Turn(ClimbsOnWay.Neck);
        return [.. file.RootElement.GetProperty((lower ? "lower " : "") + (side == MountSide.Left ? "left" : "right")).EnumerateArray().Select(row =>
        {
            var n = row.EnumerateArray().Select(v => v.GetSingle()).ToArray();
            var flat = ClimbsOnWay.OnHer(new(n[1], n[3]));
            return ((double)n[0], new AttachmentOffset(new Vector3(flat.X, n[2], flat.Y), Quaternion.Normalize(neck * new Quaternion(n[4], n[5], n[6], n[7]))));
        })];
    }

    private static AttachmentOffset Seat => Laid(MountSide.Left)[0].Place;
    /// <summary>She breathes.</summary>
    private static AttachmentOffset Breathes(double t) => new(Seat.Position + new Vector3(0, 0.03f * MathF.Sin((float)t * 2.4f), 0.01f * MathF.Cos((float)t * 2.4f)), Seat.Orientation);

    private static ClimbsOffWay Plan(Func<Vector3, float?>? ground = null, Func<Vector3, Vector3, bool>? free = null, Func<Vector3, bool>? wet = null, Slope slope = default, float size = 1) =>
        Asks(ground, free, wet, slope, size) ?? throw new InvalidOperationException("there is no way down");

    private static ClimbsOffWay? Asks(Func<Vector3, float?>? ground = null, Func<Vector3, Vector3, bool>? free = null, Func<Vector3, bool>? wet = null, Slope slope = default, float size = 1,
        Func<Vector3, bool>? stands = null, MountSide? on = null) =>
        ClimbsOffWay.Plan(new(Seat.Position * size, Seat.Orientation), ground ?? (_ => 0), free ?? ((_, _) => true), wet, slope, size, stands, on);

    private static bool IsLeft(Vector3 at) => Vector3.Distance(at with { Y = 0 }, ClimbsOffWay.Level(MountSide.Left)) < Vector3.Distance(at with { Y = 0 }, ClimbsOffWay.Level(MountSide.Right));

    [Theory]
    [InlineData(true, false), InlineData(false, false), InlineData(true, true), InlineData(false, true)]
    public void TheirPlaceGoesAsTheClipsAreLaid(bool left, bool lower)
    {
        var side = left ? MountSide.Left : MountSide.Right;
        var higher = lower ? -0.8f : 0;
        var way = Plan(at => left || at == default || !IsLeft(at) ? higher : null);
        Assert.Equal((side, higher), (way.Side, way.Higher));
        var laid = Laid(side, lower);
        Assert.True(laid.Length > 25);
        foreach (var (at, place) in laid)
        {
            var now = way.At(at, Seat);
            Assert.True((now.Position - place.Position).Length() < 0.002 && Turned(now.Orientation, place.Orientation) < 0.2, $"{at:0.00}: {now.Position} for {place.Position}, {Turned(now.Orientation, place.Orientation):0.00} degrees off");
        }
        Assert.Contains(DragonPoses.Clips, c => c.Name == way.Clip(0));
        Assert.Equal(way.Clip(0), way.Clip(ClimbsOffWay.ClipLasts + 1));
    }

    /// <summary>Higher and lower ground: the same as ever until their hands slide, on the ground when their feet are, never with a foot in it, and from then on they stand still though she breathes.</summary>
    [Theory]
    [InlineData(0.8f), InlineData(0.4f), InlineData(0f), InlineData(-0.4f), InlineData(-0.8f), InlineData(-1.9f)]
    public void TheyComeDownOnTheGroundAsItIs(float higher)
    {
        var (way, level) = (Plan(_ => higher), Plan());
        Assert.Equal((MountSide.Left, higher), (way.Side, way.Higher));
        for (var t = 0.0; t <= ClimbsOffWay.LandsFrom; t += Step) Assert.Equal(level.At(t, Breathes(t)), way.At(t, Breathes(t)));
        var stands = way.Foot;
        Assert.Equal(ClimbsOffWay.Level(MountSide.Left) with { Y = higher }, stands.At);
        for (var t = ClimbsOffWay.StandsAt; t < ClimbsOffWay.ClipLasts + 0.5; t += Step)
        {
            var now = way.At(t, Breathes(t));
            Assert.True(Vector3.Distance(now.Position, stands.At) < 0.0005 && Turned(now.Orientation, ClimbWay.Turn(stands.Yaw)) < 0.1, $"{t:0.00}: {now.Position}, and they stand at {stands.At}");
        }
        foreach (var (at, high) in s_soles)
        {
            var sole = high + way.At(at, Seat).Position.Y - level.At(at, Seat).Position.Y;
            Assert.True(sole > higher, $"{at:0.00}: a foot is {higher - sole:0.000} m in the ground");
        }
        var (fastest, hardest, last, pace) = (0.0, 0.0, way.At(0, Breathes(0)).Position, Vector3.Zero);
        for (var t = Step; t < ClimbsOffWay.ClipLasts; t += Step)
        {
            var now = way.At(t, Breathes(t)).Position;
            var goes = (now - last) / (float)Step;
            if (t > 2 * Step) hardest = Math.Max(hardest, (goes - pace).Length() / Step);
            (fastest, last, pace) = (Math.Max(fastest, goes.Length()), now, goes);
        }
        output.WriteLine($"{higher:+0.0;-0.0;0.0} m: at most {fastest:0.0} m/s and {hardest:0} m/s²");
        // A jump would be a whole one of these steps: 0.8 m in it are 96 m/s.
        Assert.True(fastest < 6.5 && hardest < 45, $"{fastest:0.0} m/s, {hardest:0} m/s²");
    }

    /// <summary>On a slope she lies along it; they lean with her as long as they hold her, and stand upright on it, whichever way it goes.</summary>
    [Theory]
    [InlineData(18, 0), InlineData(-15, 8), InlineData(0, -20), InlineData(0, 20)]
    public void OnASlopeTheyStandUprightOnIt(double nose, double side)
    {
        var her = Quaternion.CreateFromYawPitchRoll(0.7f, (float)(nose * Math.PI / 180), (float)(side * Math.PI / 180));
        // The ground is the plane she lies on, and 30 cm lower where they come down.
        foreach (var lower in (float[])[0, 0.3f])
        {
            var (way, level) = (Plan(_ => -lower, slope: Slope.Of(her)), Plan());
            Assert.Equal(MountSide.Left, way.Side);
            for (var t = 0.0; t <= ClimbsOffWay.LandsFrom; t += 0.02)
                Assert.True(Vector3.Distance(level.At(t, Seat).Position, way.At(t, Seat).Position) < 0.0005 && Turned(level.At(t, Seat).Orientation, way.At(t, Seat).Orientation) < 0.1, $"{t:0.00}: it goes another way than on level ground");
            var stands = way.At(ClimbsOffWay.StandsAt, Seat);
            var up = Vector3.Transform(Vector3.UnitY, her * stands.Orientation);
            Assert.True(up.Y > 0.99999, $"they stand at {Math.Acos(up.Y) * 180 / Math.PI:0.0} degrees");
            // Straight under the place on her, in the world.
            var off = Vector3.Transform(stands.Position - ClimbsOffWay.Level(MountSide.Left), her);
            Assert.True(new Vector2(off.X, off.Z).Length() < 0.001 && Math.Abs(off.Y + lower) < 0.001, $"{off}");
            Assert.True(Vector3.Distance(stands.Position, way.Foot.At) < 0.001);
            var last = way.At(0, Seat);
            for (var t = Step; t < ClimbsOffWay.ClipLasts; t += Step)
            {
                var now = way.At(t, Seat);
                Assert.True(Vector3.Distance(now.Position, last.Position) / Step < 4 && Turned(now.Orientation, last.Orientation) / Step < 260, $"{t:0.00}: {Vector3.Distance(now.Position, last.Position) / Step:0.0} m/s, {Turned(now.Orientation, last.Orientation) / Step:0} degrees a second");
                last = now;
            }
        }
    }

    /// <summary>Beside a crater: whoever would stand on its edge or fall into it gets off on her other side. Where both are like that they go down to the ground there is.</summary>
    [Theory]
    [InlineData(-1.5f, 0.2f, 'r')]     // its edge right beside where they would stand
    [InlineData(-3f, -0.3f, 'r')]      // it goes down under them, too far
    [InlineData(-1.5f, -1f, 'l')]      // they stand in it with room, and it isn't deep
    [InlineData(-1.5f, 0.8f, 'l')]     // its edge is far enough away
    public void AtTheEdgeOfACraterTheyGetOffOnTheOtherSide(float deep, float edge, char side)
    {
        var left = ClimbsOffWay.Level(MountSide.Left);
        var middle = ClimbsOnWay.Under;
        var away = Vector3.Normalize(new Vector3(left.X - middle.X, 0, left.Z - middle.Y));
        float? Ground(Vector3 at) => Vector3.Dot(at - left, away) > edge ? deep : 0;
        var way = Plan(Ground);
        Assert.Equal(side == 'l' ? MountSide.Left : MountSide.Right, way.Side);
        Assert.Equal(side == 'l' && edge < 0 ? deep : 0, way.Higher);
        // The crater goes on under her right side too.
        var both = Plan(at => IsLeft(at) ? Ground(at) : deep);
        if (side == 'r') Assert.Equal((edge > 0 ? MountSide.Right : MountSide.Left, Math.Max(deep, -ClimbsOffWay.LowestGround)), (both.Side, both.Higher));
    }

    [Fact]
    public void WhereTheresNoRoomOnOneSideTheyTakeTheOther()
    {
        var left = ClimbsOffWay.Level(MountSide.Left);
        Assert.Equal(MountSide.Left, Plan().Side);
        // A drop, a ledge, nothing at all, a wall, deep water: each on her left.
        Assert.Equal(MountSide.Right, Plan(at => IsLeft(at) ? -2.4f : 0).Side);
        Assert.Equal(MountSide.Right, Plan(at => IsLeft(at) ? 1.2f : 0).Side);
        Assert.Equal(MountSide.Right, Plan(at => at == default ? 0 : IsLeft(at) ? null : 0.3f).Side);
        Assert.Equal(MountSide.Right, Plan(free: (_, to) => Vector3.Distance(to with { Y = 0 }, left) > 0.5f).Side);
        Assert.Equal(MountSide.Right, Plan(wet: IsLeft).Side);
        Assert.Equal("dragon_get_off_right", Plan(wet: IsLeft).Clip(0));
        // On her right it is no better: the one that isn't a wall.
        Assert.Equal(MountSide.Right, Plan(at => IsLeft(at) ? 0 : -2.5f, (_, to) => Vector3.Distance(to with { Y = 0 }, left) > 0.5f).Side);
        // Nobody knows the ground, not even under her: as high as she lies.
        Assert.Equal((MountSide.Left, 0f), (Plan(_ => null).Side, Plan(_ => null).Higher));
    }

    /// <summary>What there can be on one side that nobody can be put into: they would stand in the rock, and the game sends them home for it; the tar would have them; or they would fall for good.</summary>
    private static ClimbsOffWay? Between(string left, string right, MountSide? on = null)
    {
        string At(Vector3 at) => at == default ? "" : IsLeft(at) ? left : right;
        return Asks(at => At(at) switch { "rock" or "abyss" => null, "step" => at.X * (IsLeft(at) ? -1 : 1) > MathF.Abs(ClimbsOffWay.Level(IsLeft(at) ? MountSide.Left : MountSide.Right).X) + 0.1f ? -0.8f : 0, "drop" => -2.4f, "ledge" => 1, "bank" => 0.8f, _ => 0 },
            (_, to) => At(to) is not "wall" && !(At(to) is "roof" or "bank" && to.Y > 1.7f), at => At(at) == "tar", stands: at => At(at) == "chest", on: on);
    }

    [Theory]
    [InlineData("rock", "rock"), InlineData("abyss", "abyss"), InlineData("wall", "wall"), InlineData("tar", "tar"), InlineData("wall", "abyss"), InlineData("abyss", "tar"), InlineData("rock", "wall"), InlineData("ledge", "ledge"),
        InlineData("roof", "wall")]
    public void WhereNobodyCanStandOnEitherSideThereIsNoWay(string left, string right)
    {
        Assert.Null(Between(left, right));
        Assert.Null(Between(right, left));
    }

    /// <summary>Of two sides that are both no good it is the one that harms them less, whichever that is.</summary>
    [Theory]
    [InlineData("step", "tar"), InlineData("step", "rock"), InlineData("step", "abyss"), InlineData("step", "drop"), InlineData("drop", "wall"), InlineData("drop", "tar"), InlineData("drop", "rock"), InlineData("chest", "drop"),
        InlineData("chest", "tar"), InlineData("", "chest"), InlineData("", "step"), InlineData("", "roof"), InlineData("", "bank")]
    public void OfTwoBadSidesTheyTakeTheBetterOne(string better, string worse)
    {
        Assert.Equal(MountSide.Left, Between(better, worse)?.Side);
        Assert.Equal(MountSide.Right, Between(worse, better)?.Side);
    }

    /// <summary>Whoever is on the way down goes over to her other side only if nobody can stand on this one any more: they would jump through her.</summary>
    [Fact]
    public void OnTheWayTheyChangeOverOnlyWhereTheyMust()
    {
        foreach (var fair in (string[])["", "step", "chest", "drop"])
        {
            Assert.Equal(MountSide.Right, Between("", fair, MountSide.Right)?.Side);
            Assert.Equal(MountSide.Left, Between(fair, "", MountSide.Left)?.Side);
        }
        foreach (var bad in (string[])["rock", "abyss", "wall", "tar"])
        {
            Assert.Equal(MountSide.Left, Between("step", bad, MountSide.Right)?.Side);
            Assert.Equal(MountSide.Right, Between(bad, "step", MountSide.Left)?.Side);
            Assert.Null(Between(bad, bad, MountSide.Right));
        }
    }

    /// <summary>The game takes hold of whoever touches its tar: not a step beside it either, if there is another place.</summary>
    [Theory]
    [InlineData(0.3f, 'r'), InlineData(0.7f, 'r'), InlineData(1.2f, 'l')]
    public void NobodyIsPutAStepFromTar(float off, char side)
    {
        var left = ClimbsOffWay.Level(MountSide.Left);
        Assert.Equal(side == 'l' ? MountSide.Left : MountSide.Right, Plan(wet: at => IsLeft(at) && at.X < left.X - off).Side);
    }

    /// <summary>A bigger one is climbed down in a bigger movement, and her rider is as much bigger.</summary>
    [Fact]
    public void OnABiggerOneItIsBigger()
    {
        var (way, level) = (Plan(_ => -0.5f, size: 1.5f), Plan());
        AttachmentOffset seat = new(Seat.Position * 1.5f, Seat.Orientation);
        for (var t = 0.0; t < ClimbsOffWay.LandsFrom; t += 0.05) Assert.True(Vector3.Distance(way.At(t, seat).Position, level.At(t, Seat).Position * 1.5f) < 0.001);
        Assert.True(Vector3.Distance(way.At(2, seat).Position, ClimbsOffWay.Level(MountSide.Left) * 1.5f - Vector3.UnitY * 0.5f) < 0.001);
    }

    /// <summary>Whoever is let go on the way is put where they would have come to, and nobody is taken for sitting.</summary>
    [Fact]
    public void OnTheWayTheyHangAndNeverSit()
    {
        IWayOnHer way = Plan(_ => 0.4f);
        Assert.True(way.Hangs(0) && way.Hangs(1.2) && way.Hangs(ClimbsOffWay.ClipLasts + 1));
        Assert.False(way.Sits(0) || way.Sits(5));
        Assert.Equal(0.4f, way.Foot.At.Y, 3);
    }
}
