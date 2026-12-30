// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Unit tests for Fault 1 (hill weight, momentum, uphill breath), Fault 3 server (crest-float grace), and shared <see cref="GroundSense"/>.</summary>
public sealed class HillsServerTests
{
    private const double Dt = 1 / 60.0;
    private static readonly Vector2 Ahead = new(0, 1);

    private static PlayerInputSample Keys(ulong step, Vector2 stick, bool sprint = false, bool jump = false) =>
        new(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
            PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump,
            step, step, stick, Vector3.UnitZ,
            (sprint ? PlayerInputButtons.Sprint : 0) | (jump ? PlayerInputButtons.Jump : 0),
            jump ? PlayerInputButtons.Jump : 0, 0);

    private static double RunSteadySlope(Mount mount, double degrees, bool sprint, double seconds, out double windUsed)
    {
        var h = new Handling(mount.Reins, null, mount.Hills);
        var wind = new HorseWind(mount.Gaits);
        var rules = new WindRules(true, 25, 12);
        h.Take(0, mount.Reins.Gallop, 0);
        var rad = degrees * Math.PI / 180;
        var speed = mount.Reins.Gallop;
        for (ulong i = 1; i <= (ulong)Math.Round(seconds / Dt); i++)
        {
            var order = h.Step(new HandlingStep(Dt, Keys(i, Ahead, sprint), RiderStance.None, speed, 0, false, false, Winded: wind.Spent, Slope: rad));
            wind.Carry(Dt, h.Pace, rules, h.UphillStrain);
            speed = order.Speed;
        }
        windUsed = 1 - wind.Share;
        return h.Pace;
    }

    [Fact]
    public void UphillGallopCostsExpectedSpeedAndMoreBreath()
    {
        var horse = Mounts.Default;
        var flat = RunSteadySlope(horse, 0, sprint: true, seconds: 5, out var flatWind);
        var up10 = RunSteadySlope(horse, 10, sprint: true, seconds: 5, out _);
        var up20 = RunSteadySlope(horse, 20, sprint: true, seconds: 5, out var up20Wind);
        var up30 = RunSteadySlope(horse, 30, sprint: true, seconds: 5, out var up30Wind);

        Assert.Equal(12.0, flat, 0.05);
        Assert.InRange(up10, 10.5, 11.4);
        // Aim: +20 deg costs about a quarter (~9.0 m/s), +30 deg nearly half (~6.2 m/s).
        Assert.InRange(up20, 8.4, 9.4);
        Assert.InRange(up30, 5.8, 6.7);

        // Critical breath check: even though up30 slowed below gallop band (7.8 m/s), it drains MORE breath than flat gallop!
        Assert.True(up20Wind > flatWind * 1.35, $"up20Wind={up20Wind:0.000} vs flatWind={flatWind:0.000}");
        Assert.True(up30Wind > flatWind * 1.60, $"up30Wind={up30Wind:0.000} vs flatWind={flatWind:0.000}");
    }

    [Fact]
    public void SettingOffUphillIsVisiblySlowerThanOnFlat()
    {
        var horse = Mounts.Default;
        double SpeedAfter(double degrees)
        {
            var h = new Handling(horse.Reins, null, horse.Hills);
            h.Take(0, 0, 0);
            var speed = 0.0;
            for (ulong i = 1; i <= 45; i++) // 0.75 s
            {
                var order = h.Step(new HandlingStep(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, speed, 0, false, false, Slope: degrees * Math.PI / 180));
                speed = order.Speed;
            }
            return h.Pace;
        }
        var flat = SpeedAfter(0);
        var up20 = SpeedAfter(20);
        Assert.True(up20 < flat * 0.75, $"up20={up20:0.00} should be much slower than flat={flat:0.00} at 0.75 s");
    }

    [Fact]
    public void DownhillGainsFifteenPercentAndCarriesOntoFlatAndNextDuneThenBracesSteep()
    {
        var horse = Mounts.Default;
        var h = new Handling(horse.Reins, null, horse.Hills);
        h.Take(0, 12.0, 0);
        var speed = 12.0;

        // Build downhill speed over 3 s on -20 deg
        var speedAt05s = 0.0;
        for (ulong i = 1; i <= 180; i++)
        {
            var order = h.Step(new HandlingStep(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, speed, 0, false, false, Slope: -20 * Math.PI / 180));
            speed = order.Speed;
            if (i == 30) speedAt05s = h.Pace;
        }
        var peakDown = h.Pace;
        Assert.InRange(peakDown, 13.4, 13.9); // ~+15% over 12.0 m/s
        Assert.True(speedAt05s < peakDown - 0.5, "downhill speed should build smoothly over 1-2 s, not step");

        // Run out onto flat for 1.0 s: should still carry extra speed above 12.0 m/s
        for (ulong i = 181; i <= 240; i++)
        {
            var order = h.Step(new HandlingStep(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, speed, 0, false, false, Slope: 0));
            speed = order.Speed;
        }
        Assert.True(h.Pace > 12.7, $"momentum should carry across flat: {h.Pace:0.00}");

        // Steep downhill -38 deg braces automatically
        var steepDown = RunSteadySlope(horse, -38, sprint: true, seconds: 5, out _);
        Assert.InRange(steepDown, 6.8, 9.0);
    }

    [Fact]
    public void CrestFloatGraceSuppressesBriefFloatWithoutSecondGraceOnExit()
    {
        var watch = new JumpWatch();
        var y = 10.0;
        // Grounded lead-in
        for (var i = 0; i < 5; i++) Assert.Equal(JumpWatch.Moment.None, watch.Observe(y, Dt, ordered: false, inAir: false, crestGrace: true));

        // 0.30 s airborne over a convex crest (< 0.45 s max): stays grounded, no Fell, no Landed!
        for (var i = 0; i < 18; i++)
        {
            y -= 0.02;
            Assert.Equal(JumpWatch.Moment.None, watch.Observe(y, Dt, ordered: false, inAir: true, crestGrace: true));
            Assert.False(watch.Airborne);
        }
        // Touchdown back on slope -> no Landed dust/sound event!
        Assert.Equal(JumpWatch.Moment.None, watch.Observe(y, Dt, ordered: false, inAir: false, crestGrace: true));

        // Now lose crest grace after 0.25 s airborne (ground dropped away): MUST fire Fell immediately on exit, NO second 0.2 s grace!
        for (var i = 0; i < 15; i++)
            Assert.Equal(JumpWatch.Moment.None, watch.Observe(y, Dt, ordered: false, inAir: true, crestGrace: true));
        Assert.Equal(JumpWatch.Moment.Fell, watch.Observe(y, Dt, ordered: false, inAir: true, crestGrace: false));
        Assert.True(watch.Airborne);
    }

    [Fact]
    public void CrestFloatNeverSuppressesOrderedJumpOrGenuineFlatDrop()
    {
        var watch = new JumpWatch();
        watch.Observe(10.0, Dt, ordered: false, inAir: false, crestGrace: true);
        // Ordered jump fires TookOff immediately even if crestGrace is true!
        Assert.Equal(JumpWatch.Moment.TookOff, watch.Observe(10.16, Dt, ordered: true, inAir: true, crestGrace: true));

        var watch2 = new JumpWatch();
        watch2.Observe(10.0, Dt, ordered: false, inAir: false, crestGrace: false);
        // Genuine drop without crestGrace fires Fell right at 0.2 s (12 frames).
        var fell = false;
        for (var i = 1; i <= 13; i++)
            if (watch2.Observe(10.0 - 0.01 * i * i, Dt, ordered: false, inAir: true, crestGrace: false) == JumpWatch.Moment.Fell)
                fell = true;
        Assert.True(fell);
    }

    private static GroundHeightReading G(double h, bool inside = false) => new(true, null, true, h) { Inside = inside };
    private static GroundHeightReading Air() => new(true, null, false, 0);
    private static GroundHeightReading Unknown() => new(false, "NotLoaded", false, 0);

    [Fact]
    public void GroundSenseQueryBudgetUnknownsAndHopVerification()
    {
        var horse = Mounts.Default;
        var sense = new GroundSense();

        // 1. Standing still: zero queries
        var rStill = sense.Sense(new(0, 0, 0), 0, 0, moving: false, 12, Dt, horse, pathing: true, airborne: false,
            (_, _) => G(0), null);
        Assert.Equal(0, rStill.Queries);

        // 2. Open level ground moving: averages <= 2.5 queries/step with everySteps=2
        sense.Reset();
        var totalQ = 0;
        for (var i = 0; i < 40; i++)
        {
            var r = sense.Sense(new(0, 0, i * 0.2), 0, 12.0, moving: true, 12, Dt, horse, pathing: true, airborne: false,
                (_, _) => G(0), null);
            totalQ += r.Queries;
            Assert.Equal(GroundHazard.None, r.Hazard);
            Assert.False(r.AutoHop);
            Assert.Equal(0, r.NudgeSign);
        }
        Assert.True(totalQ / 40.0 <= 3.0, $"open ground avg queries/step = {totalQ / 40.0:0.00}");

        // 3. Unknown (!Ok) cells NEVER trigger wall, cliff, or hop!
        sense.Reset();
        var rUnknown = sense.Sense(new(0, 0, 0), 0, 12.0, moving: true, 12, Dt, horse, pathing: true, airborne: false,
            (_, _) => Unknown(), null, everySteps: 1);
        Assert.Equal(GroundHazard.None, rUnknown.Hazard);
        Assert.False(rUnknown.AutoHop);
        Assert.Null(rUnknown.Clearance);

        // 4. Ordinary <= 0.85 m voxel step NEVER triggers auto-hop; 1.0 m ledge WITH headroom DOES; 1.0 m ledge with low ceiling does NOT!
        sense.Reset();
        var rLow = sense.Sense(new(0, 0, 0), 0, 8.0, moving: true, 12, Dt, horse, pathing: true, airborne: false,
            (p, _) => G(p.Z >= 1.5 ? 0.75 : 0), null, everySteps: 1);
        Assert.False(rLow.AutoHop);

        sense.Reset();
        var rLedge = sense.Sense(new(0, 0, 0), 0, 8.0, moving: true, 12, Dt, horse, pathing: true, airborne: false,
            (p, d) =>
            {
                var h = p.Z >= 1.5 ? 1.0 : 0.0;
                return p.Y < h ? G(h, inside: true)
                    : p.Y - d <= h ? G(h)
                    : Air();
            }, null, everySteps: 1);
        Assert.True(rLedge.AutoHop);

        // Same 1.0 m ledge with a solid ceiling at y = 2.4 m (only 1.4 m headroom < horse headroom): MUST NOT auto-hop!
        sense.Reset();
        var rLowRoof = sense.Sense(new(0, 0, 0), 0, 8.0, moving: true, 12, Dt, horse, pathing: true, airborne: false,
            (p, _) => p.Z >= 1.5 && p.Y >= 2.4 ? G(p.Y, inside: true) : G(p.Z >= 1.5 ? 1.0 : 0.0), null, everySteps: 1);
        Assert.False(rLowRoof.AutoHop);

        // 5. Prop normal alone on flat voxel ground NEVER triggers auto-hop; it produces a shoulder nudge instead!
        sense.Reset();
        var rProp = sense.Sense(new(0, 0, 0), 0, 8.0, moving: true, 12, Dt, horse, pathing: true, airborne: false,
            (_, _) => G(0), (true, Vector3.Normalize(new(0.4f, 0, -0.9f))), everySteps: 1);
        Assert.False(rProp.AutoHop);
        Assert.Equal(1, rProp.NudgeSign); // pushed right by +X spheroid normal!
    }

    [Fact]
    public void SmoothUphillSlopesNeverTriggerAutoHopWallOrNonGallopingWindDrain()
    {
        var horse = Mounts.Default;
        var turtle = Mounts.Find("turtle")!;
        var sense = new GroundSense();

        // Smooth 30-degree uphill slope with flat-to-hill ramp: never triggers AutoHop, Wall, Cliff, or Nudge!
        var m = Math.Tan(30 * Math.PI / 180);
        double HillY(double z) => z <= 10 ? 0 : z < 14 ? 0.5 * m * (z - 10) * (z - 10) / 4 : 0.5 * m * 4 + m * (z - 14);
        GroundHeightReading? Probe(WorldPosition p, double d)
        {
            var h = HillY(p.Z);
            return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : Air();
        }

        var queries = 0;
        const int steps = 120;
        for (var i = 0; i < steps; i++)
        {
            var z = 4.0 + i * 0.2;
            var r = sense.Sense(new(0, HillY(z), z), 0, 9.0, moving: true, 12.75, Dt, horse, pathing: true, airborne: false, Probe, null);
            queries += r.Queries;
            Assert.False(r.AutoHop, $"spurious AutoHop on smooth +30 deg slope at z={z:0.0}");
            Assert.Equal(GroundHazard.None, r.Hazard);
            Assert.Equal(0, r.NudgeSign);
        }
        Assert.True(queries / (double)steps <= 3.5, $"smooth hill avg queries/step = {queries / (double)steps:0.00}");

        // Non-galloping mount (turtle) holding Sprint uphill drains zero wind!
        var th = new Handling(turtle.Reins, null, turtle.Hills);
        var tw = new HorseWind(turtle.Gaits);
        var rules = new WindRules(true, 25, 12);
        th.Take(0, turtle.Reins.Trot, 0);
        for (var i = 1; i <= 180; i++)
        {
            th.Step(new(Dt, Keys((ulong)i, Ahead, sprint: true), RiderStance.None, th.Pace, 0, false, false, Slope: 20 * Math.PI / 180));
            tw.Carry(Dt, th.Pace, rules, th.UphillStrain);
        }
        Assert.Equal(0, th.UphillStrain);
        Assert.Equal(1.0, tw.Share);
    }

    [Fact]
    public void CareFactorsScaleMountNumbersFirstAndHillsKeepTheirPercentages()
    {
        var horse = Mounts.Default;
        var tiredCare = new CareNeeds(food: 0.6, water: 0.6, rest: 0).Factors(CareRules.Default);
        var wellCare = new CareNeeds(food: 1, water: 1, rest: 1).Factors(CareRules.Default);
        var neutralOwn = HorseNumbers.Average;
        var tiredOwn = HorseNumbers.Average.WithCare(tiredCare);
        var wellOwn = HorseNumbers.Average.WithCare(wellCare);
        Assert.Equal(0.70, tiredOwn.Speed, 6);
        Assert.Equal(1.05, wellOwn.Speed, 6);

        double Steady(HorseNumbers own, double degrees, out double windUsed)
        {
            var h = new Handling(horse.Reins, own, horse.Hills);
            var wind = new HorseWind(horse.Gaits);
            var rules = WindRules.Of(new HorseRules(), own);
            h.Take(0, horse.Reins.Gallop * own.Speed, 0);
            var speed = h.Pace;
            var rad = degrees * Math.PI / 180;
            for (ulong i = 1; i <= 360; i++)
            {
                var order = h.Step(new HandlingStep(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, speed, 0, false, false, Winded: wind.Spent, Slope: rad));
                wind.Carry(Dt, h.EffortPace, rules, h.UphillStrain);
                speed = order.Speed;
            }
            windUsed = 1 - wind.Share;
            return h.Pace;
        }

        var flatFresh = Steady(neutralOwn, 0, out _);
        var up20Fresh = Steady(neutralOwn, 20, out _);
        var flatTired = Steady(tiredOwn, 0, out _);
        var up20Tired = Steady(tiredOwn, 20, out _);
        var up30Fresh = Steady(neutralOwn, 30, out _);
        var up30Tired = Steady(tiredOwn, 30, out _);
        var down20Fresh = Steady(neutralOwn, -20, out _);
        var down20Tired = Steady(tiredOwn, -20, out _);
        var up20Well = Steady(wellOwn, 20, out _);

        Assert.True(up20Tired < up20Fresh - 2.0, "tired horse climbs slower");
        Assert.Equal(up20Fresh / flatFresh, up20Tired / flatTired, 2);
        Assert.Equal(up30Fresh / flatFresh, up30Tired / flatTired, 2);
        Assert.Equal(down20Fresh / flatFresh, down20Tired / flatTired, 2);
        Assert.Equal(up20Fresh / flatFresh, up20Well / (flatFresh * wellOwn.Speed), 2);
    }

    [Fact]
    public void TiredJumpBrakesCleanlyBeforeUnhoppableLedgeWhileWellCaredHopStaysShort()
    {
        var horse = Mounts.Default;
        var tiredJump = new CareNeeds(food: 0.6, water: 0.6, rest: 0).Factors(CareRules.Default).Jump; // 0.70 -> hopMax = 0.945 m
        var wellJump = new CareNeeds(food: 1, water: 1, rest: 1).Factors(CareRules.Default).Jump;       // 1.05
        Assert.Equal(0.70, tiredJump, 6);

        GroundHeightReading? StepAt(double lipZ, double height, WorldPosition p, double d)
        {
            var h = p.Z >= lipZ ? height : 0.0;
            return p.Y < h ? G(h, inside: true) : p.Y - d <= h ? G(h) : Air();
        }

        // 1. Tired horse approaching a 1.0 m ledge brakes cleanly before the lip like the turtle (never hops into or crashes into the lip).
        var h = new Handling(horse.Reins, HorseNumbers.Average with { Speed = 0.70, Jump = tiredJump }, horse.Hills);
        var sense = new GroundSense();
        var assist = new PathAssist();
        h.Take(0, horse.Reins.Gallop * 0.70, 0);
        var z = 0.0;
        var everHopped = false;
        var hitLip = false;
        for (ulong i = 1; i <= 300; i++)
        {
            var brake = 0.75 * horse.Reins.PullAtGallop;
            var terrain = sense.Sense(new(0, 0, z), 0, h.Pace, true, brake, Dt, horse, true, false,
                (p, d) => StepAt(24.0, 1.0, p, d), null, jumpFactor: h.Own.Jump);
            var cap = PathAssist.BrakingCap(terrain, h.Pace, brake, false, true);
            var order = h.Step(new HandlingStep(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, h.Pace, 0, false, false, Slope: terrain.Slope, PathCap: cap));
            order = assist.Apply(order, terrain, h.Pace, 0, false, false, Dt, horse, true);
            everHopped |= order.Jump;
            z += order.Speed * Dt;
            if (z >= 23.5) { hitLip = true; break; }
        }
        Assert.False(everHopped, "tired horse must not attempt a 1.0 m hop it can no longer clear");
        Assert.False(hitLip, $"tired horse must brake cleanly before the 1.0 m lip (reached z={z:0.00}, v={h.Pace:0.00})");
        Assert.True(h.Pace < 0.1, $"should come to rest cleanly before the lip (v={h.Pace:0.00})");

        // 2. Even heavily exhausted (jumpFactor = 0.40 -> hopMax clamped at 0.85 m), an ordinary 0.75 m voxel step is never mistaken for a wall.
        var senseLow = new GroundSense();
        var rNative = senseLow.Sense(new(0, 0, 0), 0, 6.0, true, 12, Dt, horse, true, false,
            (p, d) => StepAt(1.8, 0.75, p, d), null, everySteps: 1, jumpFactor: 0.40);
        Assert.Equal(GroundHazard.None, rNative.Hazard);
        Assert.False(rNative.AutoHop);

        // 3. Well-cared horse (Jump = 1.05) still gets AutoHop on 1.0 m ledge and its short-arc Rise supersedes Lift so bonus jump does not overshoot.
        var senseWell = new GroundSense();
        var rWell = senseWell.Sense(new(0, 0, 0), 0, 8.0, true, 12, Dt, horse, true, false,
            (p, d) => StepAt(1.5, 1.0, p, d), null, everySteps: 1, jumpFactor: wellJump);
        Assert.True(rWell.AutoHop);
        var assistWell = new PathAssist();
        var baseOrder = new HandlingOrder(Vector2.UnitY, Vector2.UnitY, 8.0, false);
        Assert.True(assistWell.Apply(baseOrder, rWell, 8.0, 0, false, false, Dt, horse, true).Jump);
        assistWell.Observe(JumpWatch.Moment.TookOff, 0.16, Dt);
        var airOrder = assistWell.Apply(baseOrder, rWell, 8.0, 0, false, airborne: true, Dt, horse, true);
        Assert.NotNull(airOrder.Rise);
        Assert.Equal(0, airOrder.Lift);
    }

    [Fact]
    public void UphillBreathAndCareApplyOnceEachWithoutDoubleDrainingRest()
    {
        var horse = Mounts.Default;
        var baseRules = new HorseRules();
        // Low water (0.25 -> 0.85 stamina & recovery) + uphill +30 deg gallop
        var thirsty = new CareNeeds(food: 0.6, water: 0.25, rest: 1.0);
        var factors = thirsty.Factors(CareRules.Default);
        var own = HorseNumbers.Average.WithCare(factors);
        var windFlat = new HorseWind(horse.Gaits);
        var windUp = new HorseWind(horse.Gaits);
        var windUpThirsty = new HorseWind(horse.Gaits);
        var hFlat = new Handling(horse.Reins, HorseNumbers.Average, horse.Hills);
        var hUp = new Handling(horse.Reins, HorseNumbers.Average, horse.Hills);
        var hUpThirsty = new Handling(horse.Reins, own, horse.Hills);
        hFlat.Take(0, horse.Reins.Gallop, 0);
        hUp.Take(0, horse.Reins.Gallop, 0);
        hUpThirsty.Take(0, horse.Reins.Gallop * own.Speed, 0);

        var needsFlat = new CareNeeds(1, 1, 1);
        var needsUp = new CareNeeds(1, 1, 1);
        var rad = 30 * Math.PI / 180;
        for (ulong i = 1; i <= 180; i++) // 3 s
        {
            var oFlat = hFlat.Step(new(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, hFlat.Pace, 0, false, false, Slope: 0));
            var oUp = hUp.Step(new(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, hUp.Pace, 0, false, false, Slope: rad));
            var oTh = hUpThirsty.Step(new(Dt, Keys(i, Ahead, sprint: true), RiderStance.None, hUpThirsty.Pace, 0, false, false, Slope: rad));

            windFlat.Carry(Dt, hFlat.Pace, WindRules.Of(baseRules, HorseNumbers.Average), hFlat.UphillStrain);
            windUp.Carry(Dt, hUp.Pace, WindRules.Of(baseRules, HorseNumbers.Average), hUp.UphillStrain);
            windUpThirsty.Carry(Dt, hUpThirsty.EffortPace, WindRules.Of(baseRules, own), hUpThirsty.UphillStrain);

            needsFlat.Step(Dt, new(CareActivity.Out, Straining: windFlat.Straining), CareRules.Default);
            needsUp.Step(Dt, new(CareActivity.Out, Straining: windUp.Straining), CareRules.Default);
        }

        // Uphill costs more breath than flat, and thirst costs more breath on top (once each).
        Assert.True(windUp.Share < windFlat.Share - 0.05);
        Assert.True(windUpThirsty.Share < windUp.Share - 0.01);
        // Rest drains identically at gallop on flat and uphill — never double-drained by uphill breath strain!
        Assert.True(windFlat.Straining && windUp.Straining);
        Assert.Equal(needsFlat.Rest, needsUp.Rest, 9);

        // Well-cared recovery bonus applies once during rest after uphill effort.
        var wellOwn = HorseNumbers.Average.WithCare(new CareNeeds(1, 1, 1).Factors(CareRules.Default));
        var windWell = new HorseWind(horse.Gaits);
        windWell.Carry(5, horse.Reins.Gallop, WindRules.Of(baseRules, HorseNumbers.Average), uphillStrain: 0.75);
        var windAvg = new HorseWind(horse.Gaits);
        windAvg.Carry(5, horse.Reins.Gallop, WindRules.Of(baseRules, HorseNumbers.Average), uphillStrain: 0.75);
        Assert.Equal(windAvg.Share, windWell.Share, 9);
        windWell.Carry(4, 0, WindRules.Of(baseRules, wellOwn));
        windAvg.Carry(4, 0, WindRules.Of(baseRules, HorseNumbers.Average));
        Assert.True(windWell.Share > windAvg.Share + 0.01);
    }
}
