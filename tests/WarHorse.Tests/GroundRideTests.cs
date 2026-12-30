// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

public sealed class GroundRideTests
{
    private const double Dt = 1d / 60;
    private static readonly uint Sprint = HorseClips.IdOf(Legs.Gallop);

    private static void Gather(ref GroundRide ride, Mount mount, double reach)
    {
        var hind = new Hoof(mount.Footing.HindRow + reach, 0, 0);
        ride.Feet([default, default, hind, hind], mount.Footing);
    }

    [Fact]
    public void SpringFollowsTheHindFeetAndLetsGoOutsideAGroundGait()
    {
        GroundRide ride = default;
        var horse = Mounts.Default;
        for (int i = 0; i < 120; i++)
        {
            Gather(ref ride, horse, 0.75 * Math.Sin(2 * Math.PI * i / 32));
            ride.Step(horse, Sprint, 12, 0, 1, null, Dt);
            Assert.InRange(Math.Abs(ride.Lift), 0, 0.055);
            if (i == 76) Assert.True(ride.Lift > 0.012);
            if (i == 92) Assert.True(ride.Lift < -0.012);
        }
        ride.Step(horse, HorseClips.IdOf(Legs.Swim), 12, 0, 1, null, Dt);
        Assert.Equal(0, ride.Lift);
        Assert.Equal(0, ride.Yaw);
    }

    [Fact]
    public void AShortCrestGivesOneFreeArcThenOneDip()
    {
        GroundRide ride = default;
        var horse = Mounts.Default;
        GroundPreview.StationValues ys = default;
        for (int i = 0; i < GroundPreview.Stations; i++) ys[i] = -0.06 * (i - 3) * (i - 3);
        var preview = new GroundPreview(0, 0, 0, 0, 0.2, 1, -3, 1, ys);
        var high = 0d;
        var low = 0d;
        var free = new List<double>();
        for (int i = 0; i < 120; i++)
        {
            var t = i * Dt - 0.5;
            var y = -5 * t * t;
            Gather(ref ride, horse, 0);
            ride.Step(horse, Sprint, 7.5, 0, y, preview, Dt);
            high = Math.Max(high, ride.Lift);
            low = Math.Min(low, ride.Lift);
            if (ride.Airborne)
            {
                Assert.Equal(0, low);
                free.Add(y + ride.Lift);
            }
        }
        Assert.InRange(high, 0.004, 0.1);
        Assert.InRange(low, -0.06, -0.002);
        Assert.True(free.Count >= 3);
        for (int i = 2; i < free.Count; i++)
            Assert.Equal(-Leaping.Gravity, (free[i] - 2 * free[i - 1] + free[i - 2]) / (Dt * Dt), 6);
        Assert.Equal(0, ride.Lift, 6);
    }

    [Fact]
    public void AGatheredStrideHasMorePushLeftOnTheSameFastCrest()
    {
        static double Launch(double reach)
        {
            var runner = Mounts.Find("fox")!;
            GroundRide ride = default;
            GroundPreview.StationValues ys = default;
            for (int i = 0; i < GroundPreview.Stations; i++) ys[i] = -0.07 * (i - 3) * (i - 3);
            var preview = new GroundPreview(0, 0, 0, 0, 0.2, 1, -3, 1, ys);
            double lip = 0, next = 0;
            for (int i = -60; i <= 1; i++)
            {
                // The last twelve frames before the lip are a low or
                // high part of the stride. The ground is identical.
                Gather(ref ride, runner, i < -12 ? 0 : reach);
                var t = i * Dt;
                var floor = 0.8 * t - 10 * t * t;
                ride.Step(runner, Goes.StateId, 12, 0, floor, preview, Dt);
                if (i >= 0) Assert.True(ride.Airborne);
                if (i == 0) lip = floor + ride.Lift;
                if (i == 1) next = floor + ride.Lift;
            }
            return (next - lip) / Dt;
        }
        Assert.InRange(Launch(-1) - Launch(1), 0.25, 0.7);
    }

    [Fact]
    public void StoppingFromAWalkSettlesMoreGentlyThanPullingUpFromAGallop()
    {
        static double Depth(Legs gait, double speed)
        {
            GroundRide ride = default;
            var horse = Mounts.Default;
            var low = 0d;
            for (int i = 0; i < 150; i++)
            {
                Gather(ref ride, horse, 0);
                ride.Step(horse, HorseClips.IdOf(i < 20 ? gait : Legs.Stand),
                    i < 20 ? speed : 0, 0, 0, null, Dt);
                Assert.InRange(ride.Lift, -0.06, 0);
                low = Math.Min(low, ride.Lift);
            }
            Assert.Equal(0, ride.Lift, 6);
            return -low;
        }
        var reins = Mounts.Default.Reins;
        Assert.InRange(Depth(Legs.Walk, reins.Walk), 0, 0.01);
        Assert.InRange(Depth(Legs.Gallop, reins.Gallop), 0.015, 0.06);
    }

    [Fact]
    public void AHeadingCrossingNorthNeverSpinsTheHindquarters()
    {
        GroundRide ride = default;
        var horse = Mounts.Default;
        for (int i = 0; i < 90; i++)
        {
            Gather(ref ride, horse, 0);
            var heading = i == 0 ? Math.PI - 0.01 : -Math.PI + 0.01;
            ride.Step(horse, Sprint, 9, heading, 0, null, Dt);
            if (i == 1) Assert.InRange(ride.Yaw, 0.001, 0.02);
        }
        Assert.Equal(0, ride.Yaw, 5);
        ride.Step(horse, Sprint, 9, 0, 50, null, 1);
        Assert.Equal(0, ride.Lift);
        Assert.Equal(0, ride.Yaw);
    }
}
