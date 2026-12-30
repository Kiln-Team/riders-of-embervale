// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A horse's body on its four feet, as a player's screen draws it: <see cref="BodySprings"/>.</summary>
public sealed class SpringsTests
{
    private const double Frame = 1 / 60.0;
    private static readonly (double Ahead, double Aside)[] Stands = [(0.75, -0.2), (0.75, 0.2), (-0.7, -0.2), (-0.7, 0.2)];

    /// <summary>A ride over a piece of ground, frame by frame: what the server has, what the solver finds, what is drawn.</summary>
    private sealed class Outing(Func<double, double> ground, double pace)
    {
        internal readonly BodySprings Springs = new();
        internal readonly List<(double Server, double Drawn, double Tilt)> Drawn = [];
        internal double Z;
        private double _leans;

        internal void Run(double seconds, Func<double, double>? air = null, bool feels = true)
        {
            for (var t = 0.0; t < seconds; t += Frame)
            {
                Z += pace * Frame;
                var server = ground(Z) + (air?.Invoke(t) ?? 0);
                var slope = Math.Atan((ground(Z + 0.05) - ground(Z - 0.05)) / 0.1);
                // The game's own SlopeAlignment is that quick.
                _leans = Drawn.Count == 0 ? slope : slope + (_leans - slope) * Math.Exp(-17 * Frame);
                Springs.Step(Frame, server, _leans * Mounts.Default.Footing.Along, Drawn.Count == 0 ? 0 : pace * Frame, air is not null, pace == 0 && Drawn.Count > 0);
                if (feels)
                {
                    var hooves = new Hoof[4];
                    for (var i = 0; i < 4; i++)
                    {
                        var (ahead, aside) = Stands[i];
                        hooves[i] = new(ahead, aside, air is null ? ground(Z + ahead) - Springs.Height - ahead * Math.Tan(Springs.Tilt) : 0);
                    }
                    Springs.Feel(hooves, 0);
                }
                Drawn.Add((server, Springs.Height, Springs.Tilt));
            }
        }

        internal double Hardest => Drawn.Zip(Drawn.Skip(1), (a, b) => b.Drawn - a.Drawn).ToArray() is var v ? v.Zip(v.Skip(1), (a, b) => Math.Abs(b - a)).Max() / Frame / Frame : 0;
    }

    private static double Degrees(double radians) => radians * 180 / Math.PI;

    [Theory]
    [InlineData(0)]
    [InlineData(2.4)]
    [InlineData(12)]
    public void OnLevelGroundNothingChanges(double pace)
    {
        var ride = new Outing(_ => 41.25, pace);
        ride.Run(3);
        Assert.All(ride.Drawn, d => Assert.True(Math.Abs(d.Drawn - d.Server) < 1e-9 && Math.Abs(d.Tilt) < 1e-9));
    }

    /// <summary>And not by a bit in what the game reads.</summary>
    [Fact]
    public void OnLevelGroundTheHorseIsDrawnExactlyWhereTheServerHasIt()
    {
        var body = new HorseSprings.Body();
        for (var i = 0; i < 200; i++)
        {
            var place = new HorseSprings.Stance { X = i * 400_000_000L, Y = 123_456_789_012, Z = -i * 700_000_000L, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, i * 0.02f) };
            var drawn = body.Draw(place, i * Frame);
            Assert.True(drawn.X == place.X && drawn.Y == place.Y && drawn.Z == place.Z && drawn.Turn == place.Turn);
            body.Feel(drawn, Standing(drawn, _ => 0));
        }
        Assert.Equal(200, body.Felt);
    }

    /// <summary>The solver lifts and lowers a hoof. Legs that stand off to the side come from joints it can't work with, and only a player would see them: then the log says so.</summary>
    [Theory]
    [InlineData(0, 0, false, false)]
    [InlineData(0.08, 25, false, false)]
    [InlineData(1.2, 0, false, true)]
    [InlineData(0, 90, false, true)]
    [InlineData(1.28, 101, true, false)] // in the air the hind legs hang by clips of their own, which don't move the soles
    public void LegsThatComeOutWrongAreNoticed(double aside, double turned, bool flies, bool wrong)
    {
        var body = new HorseSprings.Body { Flies = flies };
        for (var i = 0; i < HorseSprings.Settled; i++)
        {
            var place = new HorseSprings.Stance { X = 1L << 40, Y = 41L << 32, Z = i * 100_000_000L, Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1) };
            var drawn = body.Draw(place, i * Frame);
            var slots = Standing(drawn, _ => 0.05);
            for (var k = 0; k < 4; k++)
            {
                slots.All[HorseSprings.Soles + k].Up = Vector3.UnitY;
                slots.All[HorseSprings.Feet + k].Up = Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(turned * Math.PI / 180)));
                slots.All[HorseSprings.Feet + k].At += new Vector3((float)aside, 0, 0);
            }
            body.Feel(drawn, slots);
        }
        Assert.Equal(wrong ? HorseSprings.Settled : 0, body.Wrong);
        Assert.InRange(body.Astray, wrong ? (HorseSprings.Settled - 1) * Frame - 1e-6 : 0, wrong ? (HorseSprings.Settled - 1) * Frame + 1e-6 : 0);
        Assert.Equal(body.Astray, body.Longest);
        Assert.InRange(body.Strayed, flies ? 0 : aside - 1e-3, flies ? 0 : aside + 1e-3);
        Assert.InRange(body.Turned, flies ? 0 : turned - 0.1, flies ? 0 : turned + 0.1);
        // What the log says of the first horse: each hoof, and where the clip has it, seen from the horse.
        Assert.Contains($"{HorseSprings.Soles}: {Stands[0].Aside:0.00} 0.05 {Stands[0].Ahead:0.00} up 0.00 1.00 0.00", body.Told, StringComparison.Ordinal);
    }

    /// <summary>The slots as the game writes them, for hooves that stand <paramref name="higher"/> than the body's own plane.</summary>
    private static HorseSprings.Slotted Standing(in HorseSprings.Stance at, Func<double, double> higher)
    {
        var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue, X = at.X, Y = at.Y, Z = at.Z };
        for (var i = 0; i < 4; i++)
        {
            var sole = Vector3.Transform(new Vector3((float)Stands[i].Aside, 0.05f, (float)Stands[i].Ahead), at.Turn);
            slots.All[HorseSprings.Soles + i].At = sole;
            slots.All[HorseSprings.Feet + i].At = sole + new Vector3(0, (float)higher(Stands[i].Ahead), 0);
        }
        return slots;
    }

    [Theory]
    [InlineData(20, 2.4, 16)]
    [InlineData(-20, 2.4, -16)]
    [InlineData(20, 12, 16)]
    [InlineData(-20, 12, -16)]
    [InlineData(10, 4.6, 8)]
    [InlineData(30, 7.5, 26)]
    public void OnASteadySlopeTheBodyTakesMostOfItAndStaysOnTheGround(double slope, double pace, double tilts)
    {
        var rise = Math.Tan(slope * Math.PI / 180);
        var ride = new Outing(z => z * rise, pace);
        ride.Run(3);
        Assert.All(ride.Drawn.Skip(90), d =>
        {
            // A little more where a leg would have to stretch.
            Assert.InRange(Degrees(d.Tilt), tilts - 0.6, tilts + 0.6);
            // It may sink a little for the hooves on the lower side, never rise.
            Assert.InRange(d.Drawn - d.Server, -0.121, 0.002);
        });
        // Nothing trembles.
        Assert.True(ride.Drawn.Skip(90).Zip(ride.Drawn.Skip(91), (a, b) => Math.Abs(b.Drawn - a.Drawn - pace * Frame * rise)).Max() < 1e-4);
    }

    /// <summary>A horse that stands, with a solver like the game's: it follows the body a moment later, and the legs reach only a few centimetres further down than the clip has
    /// them. (An ideal one, as above, never showed that the two kept each other moving: owner, build 10. The game's own is asked by art/anim/solver_check/stands.py.)</summary>
    private sealed class Stand(double lag, double reach, double frame)
    {
        internal readonly BodySprings Springs = new();
        internal readonly double[] Ground = new double[4];
        internal readonly List<(double Height, double Tilt)> Drawn = [];
        internal double Server, Leans;
        /// <summary>How far ahead of its place the clip has the first hoof.</summary>
        internal double Steps;
        private readonly double[] _higher = new double[4];

        /// <summary>The server has it on the ground under its middle, tilted with it.</summary>
        internal void Put()
        {
            Server = Ground.Average();
            Leans = Math.Atan((Ground[0] + Ground[1] - Ground[2] - Ground[3]) / 2 / (Stands[0].Ahead - Stands[2].Ahead)) * Mounts.Default.Footing.Along;
        }

        internal void Run(double seconds)
        {
            var hooves = new Hoof[4];
            for (var t = 0.0; t < seconds; t += frame)
            {
                Springs.Step(frame, Server, Leans, 0, false, Drawn.Count > 0);
                for (var i = 0; i < 4; i++)
                {
                    var wants = Math.Clamp(Ground[i] - Springs.Height - (Stands[i].Ahead + (i == 0 ? Steps : 0)) * Math.Tan(Springs.Tilt), -reach, 0.45);
                    _higher[i] += (wants - _higher[i]) * (1 - Math.Exp(-frame / lag));
                    hooves[i] = new(Stands[i].Ahead + (i == 0 ? Steps : 0), Stands[i].Aside, _higher[i], 0.11);
                }
                Springs.Feel(hooves, 0);
                Drawn.Add((Springs.Height, Springs.Tilt));
            }
        }

        /// <summary>How far it still moved from then on: metres, and degrees.</summary>
        internal (double Height, double Tilt) Moves(double from)
        {
            var late = Drawn.Skip((int)(from / frame)).ToList();
            return (late.Max(d => d.Height) - late.Min(d => d.Height), Degrees(late.Max(d => d.Tilt) - late.Min(d => d.Tilt)));
        }
    }

    public static TheoryData<double, double, double, double[]> Uneven()
    {
        var data = new TheoryData<double, double, double, double[]>();
        double[][] grounds = [[-0.035, 0.035, -0.035, 0.035], [0.2, 0.2, -0.19, -0.19], [-0.2, -0.2, 0.19, 0.19], [0.12, 0.27, -0.26, -0.11], [0.25, 0.25, 0, 0], [0.25, 0, 0, 0], [-0.03, -0.14, 0.11, 0.06], [0.18, -0.09, -0.15, 0.2]];
        foreach (var ground in grounds)
            foreach (var (lag, reach) in new[] { (0.05, 0.03), (0.05, 0.06), (0.1, 0.03), (0.1, 0.06) })
                data.Add(lag, reach, lag == 0.05 ? 1 / 60.0 : 1 / 117.0, ground);
        return data;
    }

    [Theory]
    [MemberData(nameof(Uneven))]
    public void AHorseThatStandsComesToRest(double lag, double reach, double frame, double[] ground)
    {
        var horse = new Stand(lag, reach, frame);
        ground.CopyTo(horse.Ground, 0);
        horse.Put();
        horse.Run(20);
        var (soon, tilts) = horse.Moves(1.5);
        Assert.True(soon < 0.002 && tilts < 0.1, $"after a second and a half it still moves by {soon * 1000:0.0} mm and {tilts:0.00} degrees");
        var (later, turns) = horse.Moves(2.2);
        Assert.True(later < 1e-4 && turns < 0.01, $"it never comes to rest: {later * 1000:0.00} mm, {turns:0.000} degrees");
        // And it stands on the ground, not over it: no hoof hangs higher than the legs would leave it on the way.
        var (height, tilt) = horse.Drawn[^1];
        for (var i = 0; i < 4; i++) Assert.InRange(ground[i] - height - Stands[i].Ahead * Math.Tan(tilt), -reach - 0.16, 0.3);
    }

    /// <summary>Somebody digs under one of its hooves, or builds there: the server has the horse where it was, and it gives way all the same, and rests again.</summary>
    [Theory]
    [InlineData(-0.12)]
    [InlineData(0.15)]
    public void ItGivesWayWhenTheGroundUnderAHoofChanges(double by)
    {
        var horse = new Stand(0.05, 0.06, 1 / 60.0);
        new[] { 0.1, 0.12, -0.05, -0.02 }.CopyTo(horse.Ground, 0);
        horse.Put();
        horse.Run(5);
        var before = horse.Drawn[^1];
        horse.Ground[1] += by;
        horse.Run(5);
        var after = horse.Drawn[^1];
        Assert.True(Math.Abs(after.Height - before.Height) > 0.01 || Math.Abs(after.Tilt - before.Tilt) > 0.01);
        Assert.Equal(Math.Sign(by), Math.Sign(after.Height + 0.75 * Math.Tan(after.Tilt) - before.Height - 0.75 * Math.Tan(before.Tilt)));
        Assert.True(horse.Moves(8) is { Height: < 1e-4, Tilt: < 0.01 });
    }

    /// <summary>A horse that looks round puts a hoof down elsewhere, on a slope higher or lower. That is no new ground, and the body stays.</summary>
    [Fact]
    public void AStepInPlaceDoesNotStirIt()
    {
        var horse = new Stand(0.05, 0.06, 1 / 60.0);
        new[] { 0.2, 0.2, -0.19, -0.19 }.CopyTo(horse.Ground, 0);
        horse.Put();
        horse.Run(5);
        (horse.Steps, horse.Ground[0]) = (0.25, 0.27);
        horse.Run(3);
        (horse.Steps, horse.Ground[0]) = (0, 0.2);
        horse.Run(3);
        Assert.True(horse.Moves(3) is { Height: < 1e-4, Tilt: < 0.01 });
    }

    /// <summary>On the way nothing of that is at work: not at the slowest gait, not when it turns on the spot, not when the places from the server come late in the middle of a gallop.</summary>
    [Theory]
    [InlineData(2.4, 0, 0)]
    [InlineData(-1.2, 0, 0)]
    [InlineData(0, 45, 0)]
    [InlineData(12, 0, 0.27)]
    public void AHorseThatGoesIsNeverTakenForOneThatStands(double pace, double turns, double late)
    {
        var body = new HorseSprings.Body();
        var (z, yaw) = (0d, 0d);
        for (var i = 0; i < 600; i++)
        {
            var t = i * Frame;
            if (late == 0 || t % 1 > late) (z, yaw) = (pace * t, turns * t);
            body.Draw(new() { Y = 5L << 32, Z = (long)(z * HorseSprings.Stance.One), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180)) }, t);
            Assert.False(body.Settling, $"after {t:0.00} s");
        }
        // And one that stops is.
        for (var i = 600; i < 625; i++) body.Draw(new() { Y = 5L << 32, Z = (long)(z * HorseSprings.Stance.One), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180)) }, i * Frame);
        Assert.True(body.Settling);
    }

    /// <summary>What the horse's graph is told: nothing on level ground, up is above zero, and no more than the steepest clip has.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 0.4)]
    [InlineData(-10, -0.4)]
    [InlineData(20, 0.8)]
    [InlineData(-20, -0.8)]
    [InlineData(40, 1)]
    [InlineData(-40, -1)]
    public void TheGraphIsToldHowSteepItGoes(double slope, double told)
    {
        const double pace = 2.4;
        var body = new HorseSprings.Body();
        Assert.Equal(0, body.Slope);
        var (rise, leans, last) = (Math.Tan(slope * Math.PI / 180), 0d, 0f);
        for (var i = 0; i < 240; i++)
        {
            // Out of the level onto the slope: the game tilts it at its own quick pace.
            var z = i * Frame * pace;
            leans += ((z > 1 ? slope * Math.PI / 180 : 0) - leans) * (1 - Math.Exp(-17 * Frame));
            var at = new HorseSprings.Stance
            {
                Y = (long)(Math.Max(0, z - 1) * rise * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One),
                Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-leans * Mounts.Default.Footing.Along)),
            };
            var drawn = body.Draw(at, i * Frame);
            var (y, tilt) = (drawn.Y / HorseSprings.Stance.One, new HorseSprings.Lie(drawn.Turn).Along);
            body.Feel(drawn, Standing(drawn, ahead => Math.Max(0, z + ahead - 1) * rise - y - ahead * Math.Tan(tilt)));
            // Never in a jump: the whole way takes a third of a second and more.
            Assert.InRange(Math.Abs(body.Slope - last), 0, 0.12);
            last = body.Slope;
        }
        Assert.InRange(last, told - 0.05, told + 0.05);
        if (slope == 0) Assert.Equal(0, last);
    }

    [Theory]
    [InlineData(0.5, 2.4)]
    [InlineData(-0.5, 2.4)]
    [InlineData(0.5, 7.5)]
    [InlineData(0.25, 4.6)]
    public void AStepIsNoJolt(double high, double pace)
    {
        var ride = new Outing(z => z > 2 ? high : 0, pace);
        ride.Run(4);
        var server = Math.Abs(high) / Frame / Frame;
        Assert.True(ride.Hardest < server / 6, $"{ride.Hardest} m/s2, the server's own {server}");
        Assert.InRange(ride.Drawn.Min(d => d.Drawn), Math.Min(0, high) - 0.13, 0);
        Assert.InRange(ride.Drawn.Max(d => d.Drawn), 0, Math.Max(0, high) + 0.05);
        Assert.InRange(ride.Drawn[^1].Drawn - high, -0.001, 0.001);
        Assert.All(ride.Drawn, d => Assert.InRange(d.Drawn - d.Server, -0.5, 0.5));
    }

    /// <summary>A landing is one soft dip, and no bouncing after it.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(7.5)]
    public void ALandingIsOneSoftDip(double pace)
    {
        var ride = new Outing(_ => 0, pace);
        ride.Run(1);
        ride.Run(0.8, t => Math.Max(0, 4 * t - 5 * t * t));
        Assert.All(ride.Drawn.Skip(60), d => Assert.Equal(d.Server, d.Drawn, 6));
        var landed = ride.Drawn.Count;
        ride.Run(2);
        var after = ride.Drawn.Skip(landed).Select(d => d.Drawn).ToList();
        Assert.InRange(after.Min(), -0.07, -0.02);
        Assert.True(after.Max() < 0.001);
        var deepest = after.IndexOf(after.Min());
        Assert.All(after.Skip(deepest).Zip(after.Skip(deepest + 1)), p => Assert.True(p.Second >= p.First - 1e-6));
    }

    [Fact]
    public void WithoutHoovesItStillFollowsTheGroundSoftly()
    {
        var ride = new Outing(z => z > 2 ? 0.5 : 0, 2.4);
        ride.Run(4, feels: false);
        Assert.True(ride.Hardest < 0.5 / Frame / Frame / 4, $"{ride.Hardest} m/s2");
        Assert.Equal(0.5, ride.Drawn[^1].Drawn, 3);
    }

    [Fact]
    public void WhoIsPutElsewhereStandsThereAtOnce()
    {
        var body = new HorseSprings.Body();
        HorseSprings.Stance At(double x, double y) => new() { X = (long)(x * HorseSprings.Stance.One), Y = (long)(y * HorseSprings.Stance.One), Turn = Quaternion.Identity };
        for (var i = 0; i < 30; i++) body.Draw(At(0, 10), i * Frame);
        // One edge is taken softly, a journey isn't.
        Assert.NotEqual(At(0, 10.4).Y, body.Draw(At(0, 10.4), 30 * Frame).Y);
        Assert.Equal(At(50, 30).Y, body.Draw(At(50, 30), 31 * Frame).Y);
        Assert.Equal(At(50, 30.2).Y, body.Draw(At(50, 30.2), 2).Y);
    }

    /// <summary>The game leaves a creature alone that stands still. What is drawn then is ours, and must not be taken for the server's.</summary>
    [Fact]
    public void ItsOwnPlaceIsNeverTakenForTheServers()
    {
        var body = new HorseSprings.Body();
        var tilt = new HorseSprings.Lie(Quaternion.Identity).With(0.28);
        var place = new HorseSprings.Stance { Y = 10L << 32, Turn = tilt };
        var drawn = body.Draw(place, 0);
        for (var i = 1; i < 300; i++)
        {
            var on = drawn;
            body.Feel(drawn, Standing(drawn, ahead => 10 + ahead * Math.Tan(0.35) - on.Y / HorseSprings.Stance.One - ahead * Math.Tan(new HorseSprings.Lie(on.Turn).Along)));
            drawn = body.Draw(drawn, i * Frame);
        }
        Assert.InRange((drawn.Y - place.Y) / HorseSprings.Stance.One, -0.12, 0.001);
        // Undone, it is where the server has it.
        var undone = body.Undone()!.Value;
        var at = Vector3.Transform(undone.Position, drawn.Turn);
        Assert.Equal((place.Y - drawn.Y) / HorseSprings.Stance.One, at.Y, 4);
        Assert.True(Math.Abs(Quaternion.Dot(drawn.Turn * undone.Orientation, place.Turn)) > 0.99999f);
    }

    /// <summary>In the air nothing of the ground counts: a dive at 45 m/s, a bank and a roll are drawn as they are flown, not as a horse on a hill.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void APegasusInTheAirIsDrawnExactlyWhereItFlies(int frames)
    {
        var body = new HorseSprings.Body { Flies = true };
        for (var i = 0; i < 4 * frames; i++)
        {
            var t = i / (double)frames;
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)t) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(1.4 * Math.Sin(t))) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(-t * 2 * Math.PI / 0.8));
            var place = new HorseSprings.Stance { X = 5L << 32, Y = (long)((400 - 40 * t) * HorseSprings.Stance.One), Z = (long)(20 * t * HorseSprings.Stance.One), Turn = Quaternion.Normalize(turn) };
            var drawn = body.Draw(place, t);
            Assert.True(drawn.X == place.X && drawn.Y == place.Y && drawn.Z == place.Z && drawn.Turn == place.Turn, $"after {t:0.00} s");
            // Hooves that hang below it are no ground.
            body.Feel(drawn, Standing(drawn, _ => -0.3));
            Assert.Equal(0, body.Slope);
        }
    }

    /// <summary>Off a slope into the air and down again: what the ground had done to the body goes away softly, and nothing jumps.</summary>
    [Fact]
    public void FromTheGroundIntoTheAirAndBackNothingJumps()
    {
        const double rise = 0.35, pace = 9;
        var body = new HorseSprings.Body();
        var (last, lastTilt, lastSlope) = (0d, 0d, 0f);
        for (var i = 0; i < 360; i++)
        {
            var t = i * Frame;
            body.Flies = t is >= 2 and < 4;
            // Up the slope, off it for two seconds, and down onto the level.
            var (y, z) = (Math.Min(t, 4) * pace * rise, t * pace);
            var leans = t < 2 ? Math.Atan(rise) * Mounts.Default.Footing.Along : 0.28 * Math.Clamp(1 - (t - 2) / 1.5, 0, 1);
            var at = new HorseSprings.Stance { Y = (long)(y * HorseSprings.Stance.One), Z = (long)(z * HorseSprings.Stance.One), Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-leans) };
            var drawn = body.Draw(at, t);
            var (off, tilt) = ((drawn.Y - at.Y) / HorseSprings.Stance.One, new HorseSprings.Lie(drawn.Turn).Along);
            body.Feel(drawn, Standing(drawn, ahead => t < 2 ? ahead * (rise - Math.Tan(tilt)) - off : 0));
            if (i > 60)
            {
                Assert.True(Math.Abs(off - last) < 0.02, $"height after {t:0.00} s: {last:0.000} to {off:0.000}");
                Assert.True(Math.Abs(tilt - lastTilt) < 0.03, $"tilt after {t:0.00} s: {lastTilt:0.000} to {tilt:0.000}");
                Assert.True(Math.Abs(body.Slope - lastSlope) < 0.15, $"slope after {t:0.00} s: {lastSlope:0.000} to {body.Slope:0.000}");
            }
            (last, lastTilt, lastSlope) = (off, tilt, body.Slope);
            if (t is > 3 and < 4) Assert.True(drawn.Y == at.Y && drawn.Turn == at.Turn, $"after {t:0.00} s it is still {off} m and {drawn.Turn - at.Turn} off");
        }
    }

    /// <summary>Every look of a flight, and no other, takes the body off the ground.</summary>
    [Fact]
    public void AFlightIsKnownByItsLooks()
    {
        Assert.All(AirLooksTests.Pegasus.All, l => Assert.True(HorseSprings.InFlight(AirLooksTests.Pegasus.Of(l).Id) && !HorseSprings.InTheAir(AirLooksTests.Pegasus.Of(l).Id)));
        Assert.All(Enum.GetValues<Legs>(), l => Assert.False(HorseSprings.InFlight(HorseClips.IdOf(l))));
    }

    [Fact]
    public void ATurnTakenApartAndPutTogetherIsTheSame()
    {
        for (var i = 0; i < 200; i++)
        {
            var (yaw, along, across) = (i * 0.37 - 30, Math.Sin(i) * 0.7, Math.Cos(i * 1.7) * 0.4);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3((float)along, 0, (float)across)), (float)Math.Sqrt(along * along + across * across)) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)yaw);
            var lie = new HorseSprings.Lie(turn);
            Assert.True(Math.Abs(Quaternion.Dot(lie.With(lie.Along), Quaternion.Normalize(turn))) > 0.99999f);
            var other = new HorseSprings.Lie(lie.With(0.2));
            Assert.Equal(0.2, other.Along, 4);
            Assert.Equal(lie.Across, other.Across, 4);
            Assert.Equal(0, Math.IEEERemainder(lie.Heading - other.Heading, 2 * Math.PI), 4);
        }
        // Nose up is uphill, and what is higher on the +x side is positive too.
        Assert.True(new HorseSprings.Lie(Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.3f)).Along > 0.29);
        Assert.True(new HorseSprings.Lie(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.3f)).Across > 0.29);
    }

    [Fact]
    public void TheStructuresLieAsTheGameHasThem()
    {
        Assert.Equal(40, Unsafe.SizeOf<HorseSprings.Stance>());
        Assert.Equal(1760, Unsafe.SizeOf<HorseSprings.Slotted>());
        Assert.Equal(48, Unsafe.SizeOf<HorseSprings.Slotted.Slot>());
    }

    /// <summary>Whoever gets on or off stands on the ground, not on the horse: their feet stay where they are though the horse is drawn lower.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoStandsBesideTheHorseStaysOnTheGround(bool down)
    {
        var way = down ? (IPlaceWay)new DownWay(Mounts.Default, MountSide.Left, 0, 0, Mounts.Default.Times.StandsAfter(MountSide.Left)) : ClimbWay.Plan(Mounts.Default, MountSide.Left, new(-2, 0, 0.5f), Quaternion.Identity, 0)!;
        var undone = new AttachmentOffset(new(0, 0.08f, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.03f));
        var rider = new RiderGlides.Rider(new Glide(way), down ? WayKind.Down : WayKind.Up, 0);
        RiderPlace place = default;
        for (var t = 0.0; t < way.Seconds + 0.5; t += Frame)
        {
            var sent = way.At(Math.Min(t, way.Seconds));
            place = new() { Horse = 7, At = sent.Position, Turn = sent.Orientation };
            RiderGlides.Draw(rider, ref place, t, undone);
            var on = Math.Min(t, way.Seconds);
            if (way.OnFoot(on) == 1)
                Assert.True(Vector3.Distance(place.At, Vector3.Transform(sent.Position, undone.Orientation) + undone.Position) < 0.03f, $"after {t:0.00} s");
            else if (way.OnFoot(on) == 0)
                Assert.True(Vector3.Distance(place.At, sent.Position) < 0.03f, $"after {t:0.00} s");
            RiderGlides.PutBack(rider, ref place);
        }
        Assert.Equal(down ? 0 : 1, way.OnFoot(0));
        Assert.Equal(down ? 1 : 0, way.OnFoot(way.Seconds));
        Assert.Equal(!down, rider.Ended);
    }
}
