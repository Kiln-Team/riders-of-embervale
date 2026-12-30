// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using Kiln;
using Xunit;
using Stance = WarHorse.HorseSprings.Stance;

namespace WarHorse.Tests;

#pragma warning disable KILNX039
public sealed class StandingGroundTests
{
    private const double Degree = Math.PI / 180;
    private static readonly EntityId Id = new(8406);

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern FootLanding Foot(FootPlanState state, WorldPosition? point, Vector3? normal,
        float blendWeight, float swingPhase, LegPlanBlock? settings);

    private static FootLanding Plant(double x, double y, double z) =>
        Foot(FootPlanState.Stance, new WorldPosition(x, y, z), Vector3.UnitY, 1, 0, null);

    private static HorseSprings.Slotted Slots(Footing footing, Stance drawn, ReadOnlySpan<Hoof> hooves)
    {
        var slots = new HorseSprings.Slotted { Ready = ulong.MaxValue, X = drawn.X, Y = drawn.Y, Z = drawn.Z };
        for (var i = 0; i < hooves.Length; i++)
        {
            var h = hooves[i];
            var sole = Vector3.Transform(new Vector3((float)h.Aside, (float)h.Lifted, (float)h.Ahead), drawn.Turn);
            slots.All[footing.SoleSlot(i)].At = sole;
            slots.All[HorseSprings.FootSlot(i)].At = sole + Vector3.UnitY * (float)h.Higher;
        }
        return slots;
    }

    // A pegasus on a slope. Hold the bad sample through the old averaging window, then give
    // the solver its recovered landings but only the few cm the legs actually moved.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecoveredLandingsUndoTheFalseStopEvenAfterASecond(bool uphill)
    {
        var mount = Mounts.Find("pegasus")!;
        var body = new HorseSprings.Body { Shows = HorseClips.WalkId };
        body.Is(mount);
        var sent = new Stance { Y = 791L << 32, Turn = new HorseSprings.Lie(Quaternion.Identity)
            .With((uphill ? 20.6 : -3.9) * Degree, (uphill ? 4.5 : -0.7) * Degree) };
        // The log gives world heights but only approximate longitudinal spacing (1.96 m).
        double[] ground = uphill ? [0.470, 0.465, -0.506, -0.398] : [-0.070, -0.052, 0.131, 0.092];
        Hoof[] wrong = uphill
            ? [new(.87, -.23, -.021, .111), new(.77, .20, .022, .111), new(-1.05, -.25, .534, .106), new(-.92, .25, .508, .106)]
            : [new(.93, -.21, .312, .111), new(.83, .22, .478, .111), new(-1.06, -.25, .058, .106), new(-.92, .25, .041, .106)];
        Hoof[] late = uphill
            ? [new(.93, -.23, .087, .111), new(.83, .20, .070, .111), new(-1.06, -.26, -.036, .106), new(-.92, .25, -.051, .106)]
            : [new(.93, -.21, -.021, .111), new(.83, .22, -.021, .111), new(-1.06, -.25, .035, .106), new(-.92, .25, -.001, .106)];
        double t = -0.5;
        Stance drawn = default, quiet = default;
        int Reports(EntityId _, Span<FootLanding> plans)
        {
            for (var i = 0; i < 4; i++)
            {
                var high = t < 1.2 && (i >= 2) == uphill;
                var y = high ? (i % 2 == 0 ? 3.30 : uphill ? 3.14 : 3.41) : ground[i];
                plans[i] = Plant(late[i].Aside, 791 + y, i < 2 ? .98 : -.98);
            }
            return 4;
        }
        for (; t < 395; t += t < 6 ? 1.0 / 72 : 1.0 / 60)
        {
            sent.Z = (long)(Math.Min(t, 0) * -1.6 * Stance.One);
            body.Shows = t < 0 ? HorseClips.WalkId : HorseClips.IdleId;
            drawn = body.Draw(sent, 1 + t, support: body.Support(Id, Reports));
            body.Feel(drawn, Slots(mount.Footing, drawn, t < 1.2 ? wrong : late));
            if (t < 6) quiet = drawn;
        }
        var pitch = new HorseSprings.Lie(drawn.Turn).Along / Degree;
        Assert.InRange(pitch, uphill ? 23 : -6, uphill ? 27 : -3);
        Assert.InRange((drawn.Y - sent.Y) / Stance.One, -.09, .06);
        Assert.InRange(Math.Abs((drawn.Y - quiet.Y) / Stance.One), 0, .0001);
        Assert.InRange(Quaternion.Subtract(quiet.Turn, drawn.Turn).Length(), 0, .0001f);
    }

    [Theory]
    [InlineData("horse")]
    [InlineData("pegasus")]
    [InlineData("fox")]
    [InlineData("leopard")]
    [InlineData("croc")]
    [InlineData("turtle")]
    [InlineData("scorpion")]
    public void EveryDirectionWithOneMissingOrFalseFootOrOnlyTerrain(string key)
    {
        var mount = Mounts.Find(key)!;
        var f = mount.Footing;
        foreach (var degrees in new[] { 0, 10, 20, 28, 35 })
        foreach (var direction in new[] { 0, 45, 90, 135, 180, 225, 270, 315 })
        foreach (var source in new[] { "missing", "rider", "terrain" })
        {
            // Arrival with a level server transform. The rock under the feet is well
            // above the voxel field except when testing the terrain fallback itself.
            var body = new HorseSprings.Body { Shows = HorseClips.IdleId };
            body.Is(mount);
            var sent = new Stance { X = 2010L << 32, Y = 40L << 32, Z = -918L << 32, Turn = Quaternion.Identity };
            var (sx, sz) = Math.SinCos(direction * Degree);
            var grade = Math.Tan(degrees * Degree);
            double Floor(double x, double z) => 40 + grade * (sx * (x - 2010) + sz * (z + 918));
            GroundHeightReading? Cell(WorldPosition p, double _) => new(true, null, true, Floor(p.X, p.Z) - (source == "terrain" ? 0 : 2));
            int Reports(EntityId _, Span<FootLanding> plans)
            {
                if (source == "terrain") return 0;
                for (var i = 0; i < f.Feet; ++i)
                {
                    var (ahead, aside) = f.Footprint.Length != 0 ? f.Footprint[i / 2] : (i < 2 ? f.ForeRow : f.HindRow, .23);
                    double x = 2010 + (i % 2 == 0 ? -aside : aside), z = -918 + ahead;
                    plans[i] = i != direction / 45 % f.Feet ? Plant(x, Floor(x, z), z)
                        : source == "missing" ? Foot(FootPlanState.Fallback, null, null, 0, 0, null) : Plant(x, 41.96, z);
                }
                return f.Feet;
            }
            Stance drawn = default;
            for (var i = 0; i < 390; i++)
            {
                var on = i is > 60 and < 215;
                drawn = body.Draw(i == 0 ? sent : drawn, i / 60.0, Cell, on ? null : Id, body.Support(Id, Reports));
            }
            var up = Vector3.Transform(Vector3.UnitY, drawn.Turn);
            var roll = new HorseSprings.Lie(drawn.Turn).Across;
            var riding = Math.Atan(sx * grade) * f.Across;
            var drop = (sent.Y - drawn.Y) / Stance.One;
            var label = $"{key} {degrees}° toward {direction}° {source}, roll {roll / Degree:F2}, drop {drop:F4}";
            Assert.True(Math.Abs(-up.Z / up.Y - sz * grade) < .002, label);
            var (fore, hind, reachF, reachH, fold) = key switch
            {
                "croc" => (.94, .98, .23, .32, .23),
                "turtle" => (.78, .86, .09, .26, .21),
                "scorpion" => (1.721, 1.721, .67, .67, .74),
                "leopard" => (.23, .235, .21, .34, .38),
                "fox" => (.15, .18, .06, .27, .68),
                _ => (.215, .252, .03, .06, .50)
            };
            // Compare the ground under each row to the sole on the tilted body.
            var gradeLeft = Math.Abs(sx * grade + up.X / up.Y) * Math.Cos(roll);
            var low = Math.Max(gradeLeft * fore - reachF, gradeLeft * hind - reachH);
            var high = gradeLeft * Math.Max(fore, hind) + drop;
            Assert.True(drop >= Math.Max(low, 0) - .002 && drop <= Math.Max(low, 0) + .025, label);
            Assert.True(Math.Abs(roll) <= 25.001 * Degree, label);
            Assert.True(high <= fold + .003 || key == "turtle" && Math.Abs(roll) >= 24.99 * Degree && high < fold + .06, label);
            Assert.True(Math.Abs(roll - riding) <= .002 ||
                key is "turtle" or "croc" && high >= fold - .025 && Math.Sign(roll) == Math.Sign(riding), label);
        }
    }

    [Theory]
    [InlineData("horse", 25)]
    [InlineData("pegasus", 35)]
    [InlineData("croc", 25)]
    [InlineData("croc", 35)]
    [InlineData("turtle", 35)]
    public void StoppingAcrossAHillKeepsTheRidingLeanWithinLegReach(string key, int degrees)
    {
        var mount = Mounts.Find(key)!;
        var body = new HorseSprings.Body();
        body.Is(mount);
        var ride = degrees * mount.Footing.Across;
        var grade = Math.Tan(degrees * Degree);
        var sent = new Stance { Turn = new HorseSprings.Lie(Quaternion.Identity).With(0, ride * Degree) };
        var previous = ride;
        var travel = 0d;
        for (var i = -180; i < 360; ++i)
        {
            body.Shows = i is >= 0 and < 180 ? HorseClips.IdleId : HorseClips.WalkId;
            sent.Z = (long)(2.4 * (Math.Min(i, 0) + Math.Max(i - 180, 0)) / 60 * Stance.One);
            var drawn = body.Draw(sent, 5 + i / 60d, (p, _) => new GroundHeightReading(true, null, true, grade * p.X));
            var roll = new HorseSprings.Lie(drawn.Turn).Across / Degree;
            travel += Math.Abs(roll - previous);
            Assert.InRange(Math.Abs(roll - previous), 0, .29);
            previous = roll;
            if (i == 179 && mount.Footing.Hooves)
                Assert.InRange(-drawn.Y / Stance.One, degrees == 25 ? .05 : .09, degrees == 25 ? .065 : .11);
        }
        Assert.InRange(Math.Abs(previous - ride), 0, .02);
        Assert.InRange(travel, 0, degrees == 35 && key is "croc" or "turtle" ? 16 : 1);
    }

    [Fact]
    public void FreshPlantsAfterTheStopMoveTheSeatOnceEvenWhenFramesAreMissing()
    {
        // A bridge on which the server has sent a level body. No useful cell readings.
        // At first there are no points, then only every other frame. Once planted
        // the old prop moves up once. A lone contrary frame must not move the seat.
        var body = new HorseSprings.Body { Shows = HorseClips.IdleId };
        body.Is(Mounts.Find("leopard")!);
        var sent = new Stance { Turn = Quaternion.Identity };
        var t = 0d;
        var i = 0;
        int Reports(EntityId _, Span<FootLanding> plans)
        {
            if (t < 1.2 || i % 2 != 0) return 0;
            var y = i == 320 ? -.15 : t >= 6 ? .19 : .10;
            for (var k = 0; k < 4; k++)
            {
                var z = k < 2 ? .86 : -.92;
                var x = k % 2 == 0 ? -.23 : .23;
                plans[k] = Plant(x, y + .36 * z + .41 * x, z);
            }
            return 4;
        }
        double lastHeight = 0, lastPitch = 0, lastRoll = 0;
        double travel = 0, pitchTravel = 0, rollTravel = 0, pitchSpeed = 0, rollSpeed = 0;
        for (; i < 720; ++i)
        {
            var dt = i % 2 == 0 ? 1.0 / 62 : 1.0 / 82;
            t += dt;
            var drawn = body.Draw(sent, t, (_, _) => new GroundHeightReading(true, null, true, -3), support: body.Support(Id, Reports));
            var lie = new HorseSprings.Lie(drawn.Turn);
            var y = drawn.Y / Stance.One;
            travel += Math.Abs(y - lastHeight);
            pitchTravel += Math.Abs(lie.Along - lastPitch);
            rollTravel += Math.Abs(lie.Across - lastRoll);
            Assert.InRange(Math.Abs(y - lastHeight) / dt, 0, .35);
            pitchSpeed = Math.Max(pitchSpeed, Math.Abs(lie.Along - lastPitch) / dt / Degree);
            rollSpeed = Math.Max(rollSpeed, Math.Abs(lie.Across - lastRoll) / dt / Degree);
            (lastHeight, lastPitch, lastRoll) = (y, lie.Along, lie.Across);
            if (t is > 4.5 and < 6) Assert.InRange(y, .099, .101);
        }
        Assert.InRange(lastHeight, .189, .191);
        Assert.InRange(travel - lastHeight, 0, .001);
        var pitchBack = (pitchTravel - lastPitch) / Degree;
        var rollBack = (rollTravel - lastRoll) / Degree;
        Assert.True(pitchBack < .10 && rollBack < .10 && pitchSpeed <= Mounts.Default.Footing.MaxPitchRate + .01 && rollSpeed <= Mounts.Default.Footing.MaxRollRate + .01,
            $"Excess travel {pitchBack:F3}° pitch, {rollBack:F3}° roll. Peak speed {pitchSpeed:F3} and {rollSpeed:F3}°/s.");
    }

    [Fact]
    public void ALeopardLiftingOnePawOnADuneDoesNotRockFromSideToSide()
    {
        var body = new HorseSprings.Body { Shows = HorseClips.IdleId };
        body.Is(Mounts.Find("leopard")!);
        var sent = new Stance { Turn = Quaternion.Identity };
        FootLanding[] plants = [Plant(-.24, -.038, .70), Plant(.21, -.016, .54), Plant(-.245, -.114, -1.19), Plant(.22, -.004, -1.01)];
        var i = 0;
        int Reports(EntityId _, Span<FootLanding> plans)
        {
            plants.CopyTo(plans);
            var swing = Foot(FootPlanState.Swing, new WorldPosition(.11, .009, -.33), Vector3.UnitY, 1, .5f, null);
            if (i % 240 is >= 0 and < 24) plans[3] = swing;
            if (i % 240 is >= 132 and < 156) plans[0] = swing;
            return 4;
        }
        var min = double.PositiveInfinity;
        var max = double.NegativeInfinity;
        for (i = 0; i < 900; i++)
        {
            var drawn = body.Draw(sent, i / 60.0, support: body.Support(Id, Reports));
            if (i < 220) continue;
            var roll = new HorseSprings.Lie(drawn.Turn).Across / Degree;
            (min, max) = (Math.Min(min, roll), Math.Max(max, roll));
        }
        Assert.InRange(min, 1.75, 2.25);
        Assert.InRange(max - min, 0, .01);
    }

    [Theory]
    [InlineData((int)Legs.Stand)]
    [InlineData((int)Legs.Stop)]
    [InlineData((int)Legs.StopShort)]
    public void AStopOnTheHillDoesNotDipBetweenPreviewAndRest(int clip)
    {
        var body = new HorseSprings.Body();
        body.Is(Mounts.Winged);
        var grade = Math.Tan(25 * Degree);
        var sent = new Stance { Turn = new HorseSprings.Lie(Quaternion.Identity).With(20 * Degree) };
        var min = double.PositiveInfinity;
        for (var i = -240; i < 180; ++i)
        {
            var t = i / 72d;
            body.Shows = HorseClips.IdOf(t < 0 ? Legs.Walk : (Legs)clip);
            var z = 2.4 * Math.Min(t, 0);
            sent.Z = (long)(z * Stance.One);
            sent.Y = (long)(grade * z * Stance.One);
            var drawn = body.Draw(sent, t + 5, (p, _) => new GroundHeightReading(true, null, true, grade * p.Z));
            if (i >= 0) min = Math.Min(min, new HorseSprings.Lie(drawn.Turn).Along / Degree);
        }
        Assert.InRange(min, 24, 26);
    }

    [Fact]
    public void AScorpionOnACrestDoesNotSwitchToLevelAtTheHeightLimit()
    {
        // Eight plants at 0.337 and 1.009 s on the same crest. The centre of
        // the fitted plane lies just outside, then just inside the 30 cm leash.
        FootLanding[] low = [
            Plant(-1.59663, -.60835, 1.84286), Plant(1.603, -1.29408, 1.73195),
            Plant(-1.71725, -.19888, 1.02428), Plant(1.72276, -.81794, 1.09032),
            Plant(-1.71955, .06963, -1.20507), Plant(1.72033, .37927, -1.31595),
            Plant(-1.59914, -.16895, -2.20319), Plant(1.59994, .43489, -2.13426)];
        FootLanding[] high = [
            Plant(-1.60419, -.57972, 1.7903), Plant(1.59293, -1.24237, 1.66879),
            Plant(-1.72141, -.18937, 1.00241), Plant(1.71509, -.78475, 1.04835),
            Plant(-1.71146, .0798, -1.14778), Plant(1.72695, .3717, -1.27284),
            Plant(-1.58644, -.13763, -2.11026), Plant(1.61047, .436, -2.06151)];
        var body = new HorseSprings.Body { Shows = HorseClips.IdleId };
        body.Is(Mounts.Find("scorpion")!);
        var i = 0;
        int Reports(EntityId _, Span<FootLanding> plans)
        {
            (i % 96 < 48 ? low : high).CopyTo(plans);
            return 8;
        }
        for (; i < 720; i++)
        {
            var drawn = body.Draw(new Stance { Turn = Quaternion.Identity }, i / 60d, support: body.Support(Id, Reports));
            if (i > 240) Assert.InRange(drawn.Y / Stance.One, -.30001, -.29);
        }
    }

    [Fact]
    public void TwoHighCornersOfASaddleAreRealGround()
    {
        // Eight plants 2.5 m further along the dune. Two opposite feet stand
        // 24 cm above the plane and two are 23 cm below it.
        var footing = Mounts.Find("scorpion")!.Footing;
        var fit = footing.Fit([
            new(1.89944, -1.51258, .22484), new(1.68473, 1.51369, -.82935),
            new(1.19177, -1.62114, .28716), new(1.03666, 1.63258, -.79724),
            new(-1.15487, -1.60512, .6937), new(-1.49776, 1.64976, .21556),
            new(-2.15981, -1.48533, .79753), new(-2.19571, 1.53953, .53214)], 0);
        Assert.NotNull(fit);
        Assert.InRange(fit.Value.Height, .10, .11);
        Assert.InRange(fit.Value.Tilt / Degree, -15, -14);
    }

    [Fact]
    public void AScorpionPuttingAFootBackDoesNotNudgeTheRiderFiveSecondsLater()
    {
        // Fitted planes either side of the idle step on the 25° dune.
        var springs = new BodySprings(Mounts.Find("scorpion")!.Footing);
        var first = new Footing.Plane(-.13185, -17.106 * Degree, -6.986 * Degree);
        var later = new Footing.Plane(-.11761, -17.604 * Degree, -7.210 * Degree);
        for (var i = 0; i < 600; ++i)
        {
            springs.StandingGround = i < 285 ? first : later;
            springs.Step(1d / 60, 0, 0, 0, false, true, preview: null, smoothMotion: true);
            if (i > 270) Assert.InRange(Math.Abs(springs.Height - first.Height), 0, .0001);
        }
    }

    [Fact]
    public void TurningAndBeingCalledForgetThePreviousFootprint()
    {
        var body = new HorseSprings.Body { Shows = HorseClips.IdleId };
        body.Is(Mounts.Default);
        var sent = new Stance { Turn = Quaternion.Identity };
        for (var i = 0; i < 850; i++)
        {
            var angle = Math.Clamp((i - 240) / 60.0, 0, 1) * Math.PI / 2;
            sent.Turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)angle);
            if (i >= 600) sent.X = 24L << 32;
            var drawn = body.Draw(sent, i / 60.0, (p, _) => new(true, null, true, p.X < 12 ? p.Z * .4 : 0), Id);
            if (i == 239) Assert.InRange(new HorseSprings.Lie(drawn.Turn).Along, .37, .39);
            if (i == 599) Assert.InRange(new HorseSprings.Lie(drawn.Turn).Across, -.097, -.093);
            if (i >= 600) Assert.Equal(sent, drawn);
        }
    }
}
#pragma warning restore KILNX039
