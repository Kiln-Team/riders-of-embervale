// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class MomentumTests
{
    private const double Dt = 1.0 / 30;

    private static Handling Start(Mount mount, double speed = 0)
    {
        var h = new Handling(mount.Reins, null, mount.Hills);
        h.Take(0, speed, 0);
        return h;
    }

    private static HandlingOrder Step(Handling h, float push = 1, bool sprint = true, double dt = Dt,
        float rein = 0, double slope = 0, bool spent = false)
    {
        var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic,
            PlayerInputFields.Move | PlayerInputFields.Sprint, 1, 1, new(rein, push), Vector3.UnitZ,
            sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
        return h.Step(new(dt, keys, RiderStance.None, h.Pace, h.Heading, false, false,
            Winded: spent, Slope: slope * Math.PI / 180));
    }

    [Theory]
    [InlineData(1.0 / 60)]
    [InlineData(Dt)]
    [InlineData(0.1)]
    [InlineData(0.5)]
    public void EachGaitAnswersAtOnceAndStopsWithoutRebounding(double dt)
    {
        foreach (var m in Mounts.All)
        foreach (var (push, sprint, target) in new[] { (0.3f, false, m.Reins.Walk), (0.6f, false, m.Reins.Trot),
            (1f, false, m.Reins.Canter), (1f, true, m.Reins.Gallop) })
        {
            var h = Start(m);
            for (var i = 0; i < 5 / Math.Min(dt, 0.25); ++i)
            {
                var previous = h.Pace;
                var order = Step(h, push, sprint, dt);
                Assert.InRange(order.Speed, Math.Max(previous, m.Gaits.From(HorseGait.Walk)), target);
                Assert.Equal(Vector2.UnitY, order.Move);
            }
            Assert.Equal(target, h.Pace);
            for (var i = 0; i < 3 / Math.Min(dt, 0.25); ++i)
            {
                var previous = h.Pace;
                Assert.InRange(Step(h, 0, false, dt).Speed, 0, previous);
                Assert.Equal(0, h.HardStop);
            }
            Assert.Equal(0, h.Pace);
            h = Start(m, m.Reins.Walk);
            Assert.True(Step(h, -1, false, dt).Speed < m.Reins.Walk);
            Assert.Equal(0, h.HardStop);
        }
    }

    [Theory]
    [InlineData("horse", 3.9, 4.6, 8.8, 9.6)]
    [InlineData("pegasus", 4.5, 4.9, 8.7, 9.2)]
    [InlineData("fox", 6.0, 6.7, 7.8, 8.3)]
    [InlineData("leopard", 5.2, 5.8, 8.3, 8.6)]
    [InlineData("scorpion", 3.1, 3.6, 5.2, 5.9)]
    [InlineData("croc", 2.6, 3.0, 5.2, 5.8)]
    [InlineData("turtle", 1.3, 1.7, 1.2, 1.6)]
    public void TheFirstHalfSecondAndTheRoomToStopBelongToTheAnimal(string key, double low, double high, double near, double far)
    {
        var m = Mounts.Find(key)!;
        var h = Start(m);
        for (var i = 0; i < 15; ++i) Step(h);
        Assert.InRange(h.Pace, low, high);
        double Stop(float push)
        {
            h.Take(0, m.Reins.Gallop, 0);
            var distance = 0d;
            for (var i = 0; i < 90 && h.Pace > 0; ++i) distance += Step(h, push, false).Speed * Dt;
            Assert.Equal(0, h.Pace);
            return distance;
        }
        var runOut = Stop(0);
        Assert.InRange(runOut, near, far);
        Assert.True(Stop(-1) < runOut);
    }

    [Fact]
    public void AskingForAnotherGaitChangesThePushInThisStep()
    {
        foreach (var m in Mounts.All)
        {
            var h = Start(m, m.Reins.Canter);
            if (m.Reins.Canter == m.Reins.Gallop)
            {
                Assert.Equal(m.Reins.Trot, Step(h).Speed);
                continue;
            }
            for (var i = 0; i < 6; ++i) Assert.True(Step(h).Speed > m.Reins.Canter);
            var faster = h.Pace;
            Assert.True(Step(h, sprint: false).Speed < faster);
            var slower = h.Pace;
            Assert.True(Step(h).Speed > slower);
        }
    }

    [Fact]
    public void AShortGradeCountsButCannotKeepAnExhaustedMountGalloping()
    {
        var m = Mounts.Default;
        var h = Start(m, m.Reins.Gallop);
        for (var i = 0; i < 30; ++i) Step(h, slope: 10);
        Assert.InRange(h.Pace, 10.5, 10.9);
        h.Take(0, m.Reins.Gallop, 0);
        for (var i = 0; i < 30; ++i) Step(h, slope: -20);
        Assert.InRange(h.Pace, 12.8, 13.2);
        var wind = new HorseWind(m.Gaits);
        var rules = new WindRules(true, 25, 12);
        wind.Spend(1, rules);
        for (var i = 0; i < 120; ++i)
        {
            Step(h, slope: -20, spent: wind.Spent);
            wind.Carry(Dt, h.Pace, rules, h.UphillStrain);
        }
        Assert.Equal(m.Reins.Canter, h.Pace);
        Assert.True(wind.Share > 0);
    }

    [Fact]
    public void OnlyTheEntryToASharpGallopTurnWidensAndTheReinsStillLead()
    {
        foreach (var m in Mounts.All)
        foreach (var side in new[] { -1, 1 })
        {
            var h = Start(m, m.Reins.Gallop);
            var ground = new GroundReading { Clearance = 0 };
            double outside = 0;
            for (var i = 0; i < 60; ++i)
            {
                var order = Step(h, rein: side);
                var wider = Ride.CarryTurn(order, h.TurnCarry, Dt, ground, default, (_, _) => new(true, null, true, 0));
                Assert.Equal(order with { Move = wider.Move }, wider);
                var slip = side * (wider.Look.X * wider.Move.Y - wider.Look.Y * wider.Move.X);
                Assert.InRange(slip, 0, 0.07);
                outside += slip * Dt * wider.Speed;
                if (i < 3 || i >= 45) Assert.Equal(order, wider);
            }
            if (m.Gaits.Has(HorseGait.Gallop)) Assert.InRange(outside, 0.03, 0.30);
            else Assert.Equal(0, outside);
            h.Take(0, m.Reins.Gallop, 0);
            for (var i = 0; i < 10; ++i) Step(h, rein: side);
            Step(h, rein: -side);
            Assert.Equal(0, h.TurnCarry);
        }
    }

    [Fact]
    public void TheOutsideStepRequiresTwoClearFootholdsAndNoConflictingOrder()
    {
        var ground = new GroundReading { Clearance = 0 };
        var straight = new HandlingOrder(Vector2.UnitY, Vector2.UnitY, 12, false);
        foreach (var bad in new GroundHeightReading?[] { null, new(false, "NotLoaded", false, 0), new(true, null, false, 0),
            new(true, null, true, -4), new(true, null, true, 1), new(true, null, true, 0) { Inside = true } })
        {
            Assert.Equal(straight, Ride.CarryTurn(straight, 3, Dt, ground, default, (_, _) => bad));
            Assert.Equal(straight, Ride.CarryTurn(straight, 3, Dt, ground, default,
                (p, _) => p.X < -0.5 ? bad : new(true, null, true, 0)));
        }
        GroundHeightReading? NoProbe(WorldPosition _, double down) => throw new InvalidOperationException();
        foreach (var risk in new[] { default, ground with { Hazard = GroundHazard.Cliff }, ground with { Hazard = GroundHazard.Wall },
            ground with { AutoHop = true }, ground with { CrestGrace = true }, ground with { NudgeSign = 1 } })
            Assert.Equal(straight, Ride.CarryTurn(straight, 3, Dt, risk, default, NoProbe));
        foreach (var order in new[] { straight with { Jump = true }, straight with { Flies = true }, straight with { Move = Vector2.UnitX } })
            Assert.Equal(order, Ride.CarryTurn(order, 3, Dt, ground, default, NoProbe));
        Assert.Equal(straight, Ride.CarryTurn(straight, 3, 0.25, ground, default, NoProbe));
    }

    [Fact]
    public void AFileWithoutMomentumKeepsTheOriginalRide()
    {
        var files = Mounts.Files();
        var root = JsonNode.Parse(files["horse"])!;
        root["handling"]!.AsObject().Remove("momentum");
        root["handling"]!["hills"]!["boost_build"] = 1.6; // the original file's downhill time
        files["horse"] = root.ToJsonString();
        var old = Mount.Read("horse", files.GetValueOrDefault);
        Assert.Null(old.Reins.Momentum);
        var h = Start(old);
        for (var i = 0; i < 15; ++i) Step(h);
        Assert.Equal(4.91, h.Pace, 2);
        h.Take(0, 12, 0);
        for (var i = 0; i < 30; ++i) Step(h, slope: -20);
        Assert.Equal(12.67, h.Pace, 2);
    }
}
