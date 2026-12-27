// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Whole flights without the game: what the rider asks for goes in, the way it flew comes out. Ground at a height the test says.</summary>
internal sealed class Air
{
    internal readonly record struct Row(double T, double Y, double Speed, double Path, double Up, double Turn, double Roll, double Share, Vector3 Velocity, Vector3 At, bool Beat, bool Powers, bool Boosts, bool Began, bool Spent);

    /// <summary>The pegasus's numbers, as its file has them.</summary>
    internal static Wings Its => Mounts.Of("pegasus").Air!.Wings;

    internal Flying Wings { get; }
    internal HorseWind Wind { get; } = new(Mounts.Default.Gaits);
    internal WindRules Rules { get; set; } = WindRules.Of(new HorseRules());
    internal AirToll Toll { set => Wings.Toll = value; }
    internal List<Row> Rows { get; } = [];
    internal Vector3 At;
    internal double Dt { get; init; } = 1 / 60.0;
    internal double T { get; private set; }
    internal double Yaw, Pitch = WarHorse.Wings.LevelLook;
    private int _step;

    /// <param name="own">The gifts of the pegasus; null for an average one.</param>
    internal Air(double speed = 14, double height = 500, HorseGifts? own = null)
    {
        var numbers = HorseNumbers.Of(own, Mounts.Of("pegasus"));
        (Wings, Rules) = (new(Its, numbers), WindRules.Of(new HorseRules(), numbers));
        At = new(0, (float)height, 0);
        Wings.Take(0, speed, 0, 0);
    }

    internal Row Last => Rows[^1];

    internal Air Fly(double seconds, double forward = 0, double side = 0, bool sprint = false, bool beat = false, bool beating = false, int roll = 0, bool lands = false)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++) One(forward, side, sprint, beat && i == 0, beating, i == 0 ? roll : 0, lands);
        return this;
    }

    internal double Until(Func<Row, bool> done, double most, double forward = 0, double side = 0, bool sprint = false, bool beating = false)
    {
        var from = T;
        do One(forward, side, sprint, false, beating, 0, false);
        while (!done(Last) && T - from < most);
        return T - from;
    }

    private void One(double forward, double side, bool sprint, bool beat, bool beating, int roll, bool lands)
    {
        var effort = Wings.Step(new AirStep(Dt, new AirWish(forward, side, sprint, beat, beating, roll, Yaw, Pitch), !Wind.Spent, lands, Wind.Share));
        Wind.Fly(Dt, effort, Rules, Wings.Toll.Back);
        At += Wings.Velocity * (float)Dt;
        T += Dt;
        _step++;
        Rows.Add(new(T, At.Y, Wings.Speed, Wings.Path, Wings.Up, Wings.Turn, Wings.Roll, Wind.Share, Wings.Velocity, At, Wings.Beat, Wings.Powers, Wings.Boosts, Wings.BoostBegan, Wind.Spent));
    }

    /// <summary>Metres per second by which the velocity changed from one step to the next, at most, for each second.</summary>
    internal double Hardest => Rows.Zip(Rows.Skip(1), (a, b) => (b.Velocity - a.Velocity).Length() / Dt).DefaultIfEmpty().Max();

    internal string Table(double every) => string.Join("\n", Rows.Where((_, i) => i % (int)Math.Round(every / Dt) == 0)
        .Select(r => $"| {r.T,5:0.0} | {r.Y - 500,7:0.0} | {r.Speed,5:0.0} | {r.Path,5:0} | {r.Up,6:0.0} | {r.Share * 100,4:0} |"));
}

/// <summary>The feel of the flight: what a dive builds, what a climb costs, how long it lasts, and that nothing of it comes in steps.</summary>
public sealed class FlyingTests
{
    private const double Level = Wings.LevelLook;
    // The pegasus is what these flights are flown by.
    private static Wings Wings => Air.Its;
    private static AirLooks AirLooks => Mounts.Of("pegasus").Air!.Looks;

    private static Air Emptied(Air air)
    {
        air.Wind.Fly(1, new AirEffort(air.Rules.Lasts, 0, true), air.Rules);
        Assert.True(air.Wind.Spent);
        return air;
    }

    // ------------------------------------------------------------------------------------------------- the dive and the speed

    [Theory]
    [InlineData(-30)]
    [InlineData(-50)]
    [InlineData(-85)]
    public void ADiveOfFortyMetresIsFastAndTheSpeedLasts(double steep)
    {
        var air = new Air { Pitch = steep };
        air.Until(r => r.Y <= 460, 20);
        Assert.InRange(air.Last.Speed, 30, Wings.Fastest);
        air.Pitch = Level;
        air.Fly(3);
        Assert.True(air.Last.Speed > 25, $"{air.Last.Speed:0.0} m/s after three seconds");
        air.Fly(7);
        // Still a third faster than a glide ten seconds later, and not a metre lower than where it pulled out.
        Assert.True(air.Last.Speed > 18, $"{air.Last.Speed:0.0} m/s after ten seconds");
        Assert.InRange(air.Last.Y - air.Rows.Min(r => r.Y), -0.1, 2);
    }

    [Fact]
    public void ADiveEndsAtItsTopSpeed()
    {
        var air = new Air { Pitch = -85 };
        air.Fly(12);
        Assert.InRange(air.Last.Speed, 44, Wings.Fastest);
        air = new Air(45);
        Assert.InRange(air.Until(r => r.Speed <= 24, 30), 7.5, 8.5);
        Assert.Equal(500, air.Last.Y, 0.5);
    }

    [Fact]
    public void ALevelGlideSettlesAndSinksOneMetreInTwelve()
    {
        foreach (var from in new[] { 9.0, 14, 22 })
        {
            var air = new Air(from);
            air.Fly(25);
            Assert.InRange(air.Last.Speed, 13.5, 14.9);
            var y = air.Last.Y;
            air.Fly(1);
            Assert.InRange((y - air.Last.Y) / air.Last.Speed, 0.05, 0.095);
        }
    }

    [Fact]
    public void AClimbTradesSpeedForHeight()
    {
        double Up(double speed)
        {
            var air = new Air(speed) { Pitch = 50 };
            air.Fly(8);
            return air.Rows.Max(r => r.Y) - 500;
        }
        var (slow, fast, fastest) = (Up(20), Up(30), Up(45));
        Assert.True(slow < 6 && slow < fast && fast < fastest, $"{slow:0} {fast:0} {fastest:0}");
        Assert.InRange(fast, 16, 24);
        Assert.InRange(fastest, 42, 65);
    }

    /// <summary>Down and up again gives back most of the height, never more than there was.</summary>
    [Fact]
    public void NoHeightComesFromNothing()
    {
        var air = new Air();
        for (var i = 0; i < 6; i++)
        {
            air.Pitch = -60;
            air.Fly(3);
            air.Pitch = 60;
            air.Fly(4);
        }
        Assert.True(air.Rows.Skip(420).Max(r => r.Y) < 500, $"{air.Rows.Skip(420).Max(r => r.Y):0}");
        Assert.True(air.Last.Y < 470);
    }

    // ------------------------------------------------------------------------------------------------------- its own power

    /// <summary>Sprint and forward: a clear push in the first half second, all of it in under two out of a glide, and then as steady as the way it flies.</summary>
    [Theory]
    [InlineData(14, 1)]
    [InlineData(20, 1)]
    [InlineData(14, 4)]
    public void SprintAndForwardIsABoost(double from, int every)
    {
        var (air, glides) = (new Air(from) { Dt = every / 60.0 }, new Air(from) { Dt = every / 60.0 });
        air.Fly(25, 1, sprint: true);
        glides.Fly(1);
        double At(double t) => air.Rows[(int)Math.Round(t / air.Dt) - 1].Speed;
        Assert.True(At(0.6) > glides.Rows[(int)Math.Round(0.6 / air.Dt) - 1].Speed + 2, $"{At(0.6):0.0} m/s");
        Assert.InRange(At(2), 30, 31.6);
        Assert.All(air.Rows.Where(r => r.T > 3), r => Assert.InRange(r.Speed, 30.6, 31.6));
        Assert.Equal(500, air.Last.Y, 0.5);
        Assert.All(air.Rows.Where(r => r.T > 0.2), r => Assert.True(r.Boosts));
    }

    [Theory]
    [InlineData(1, 1.15)]
    [InlineData(0, 0.85)]
    public void ABetterTurnerTurnsTighterUpThereToo(double gift, double times)
    {
        // With the keys, and after the camera. The pace is kept the same: it alone decides how tight a turn can be.
        double Keys(double turning) => new Air(24, own: HorseGifts.Average with { Turning = turning }).Fly(0.5, side: 1).Last.Turn;
        double Look(double turning) => new Air(24, own: HorseGifts.Average with { Turning = turning }) { Yaw = 170 }.Fly(0.5).Last.Turn;
        Assert.Equal(times, Keys(gift) / Keys(0.5), 0.03);
        Assert.Equal(times, Look(gift) / Look(0.5), 0.03);
    }

    /// <summary>A bar is about 35 seconds of it on the level, or about 130 m up. Climbing costs more than twice as much a second.</summary>
    [Fact]
    public void ABoostLastsAndClimbs()
    {
        var level = new Air(31);
        Assert.InRange(level.Until(_ => level.Wind.Spent, 60, 1, sprint: true), 35, 40);
        Assert.InRange(level.Last.Y, 499, 501);
        foreach (var look in new[] { 18.0, 25, 37 })
        {
            var up = new Air(20) { Pitch = look };
            Assert.InRange(up.Until(_ => up.Wind.Spent, 60, 1, sprint: true), 13, 18);
            Assert.InRange(up.Last.Y - 500, 130, 175);
        }
        // Steeper than it could: as steep as it can, and it doesn't get slow.
        var air = new Air(24) { Pitch = 60 };
        air.Fly(6, 1, sprint: true);
        Assert.InRange(air.Last.Up, 11, 13);
        Assert.InRange(air.Last.Speed, 15.5, 18);
        air.Until(_ => air.Wind.Spent, 20, 1, sprint: true);
        air.Fly(1, 1, sprint: true);
        // Out of breath it glides on, and doesn't drop.
        Assert.False(air.Last.Powers);
        Assert.InRange(air.Last.Up, -4, 1);
    }

    /// <summary>It begins with one stroke, however often the key is pressed; the next one waits for three seconds, and for a boost that really ended.</summary>
    [Fact]
    public void ABoostBeginsWithOneStroke()
    {
        double Hardest(Air air, int from) => air.Rows.Skip(from).Zip(air.Rows.Skip(from + 1), (a, b) => (b.Speed - a.Speed) / air.Dt).Max();
        var air = new Air(31.5);
        air.Fly(1, 1, sprint: true);
        Assert.Equal(1, air.Rows.Count(r => r.Began));
        Assert.InRange(Hardest(air, 0), 5, 10);
        var from = air.Rows.Count;
        for (var i = 0; i < 4; i++) air.Fly(0.2, 1).Fly(0.3, 1, sprint: true);
        Assert.DoesNotContain(air.Rows.Skip(from), r => r.Began);
        Assert.InRange(Hardest(air, from), 0, 4);
        air.Fly(3).Fly(1, 1, sprint: true);
        Assert.Equal(2, air.Rows.Count(r => r.Began));
    }

    /// <summary>Faster than its own pace, out of a dive, it holds the speed for a good while. The very fastest is the dive's own, and there the wings rest.</summary>
    [Fact]
    public void ItHoldsTheSpeedOfADive()
    {
        var (air, glides) = (new Air(36), new Air(36));
        air.Fly(5, 1, sprint: true);
        glides.Fly(5);
        Assert.InRange(air.Last.Speed, 34, 37);
        Assert.InRange(glides.Last.Speed, 20, 26);
        Assert.True(air.Rows.Max(r => r.Speed) < 38);
        var fast = new Air(45) { Toll = Wings.Relaxed };
        fast.Wind.Fly(1, new AirEffort(12.5, 0, true), fast.Rules);
        fast.Until(r => r.Speed <= Wings.BoostEnds, 10, 1, sprint: true);
        Assert.DoesNotContain(fast.Rows.SkipLast(1), r => r.Powers);
        Assert.True(fast.Wind.Share > 0.55, $"{fast.Wind.Share:0.00}");
        // And a dive is as it is without it.
        double Dive(bool sprint)
        {
            var down = new Air(28) { Pitch = -50 };
            return down.Fly(3, 1, sprint: sprint).Last.Speed;
        }
        Assert.Equal(Dive(false), Dive(true), 1.5);
    }


    [Fact]
    public void UnderPowerItBanksAndTurnsForAsLongAsTheKeyIsHeld()
    {
        var air = new Air(20);
        air.Fly(1.2, 1, 1, sprint: true);
        Assert.True(air.Last.Turn > 90, $"{air.Last.Turn:0} degrees a second");
        var from = air.Wings.Heading;
        air.Fly(1, 1, 1, sprint: true);
        Assert.InRange(Handling.Off(air.Wings.Heading, from), 85, 105);
        Assert.True(air.Last.Speed > 20);
        // Let go it comes back to where the rider looks.
        air.Fly(4, 1, sprint: true);
        Assert.Equal(0, air.Wings.Heading, 1.0);
    }

    [Fact]
    public void ItTurnsAfterTheCameraWithoutSwingingPast()
    {
        var air = new Air(24) { Yaw = 90 };
        air.Fly(4);
        Assert.Equal(90, air.Wings.Heading, 1.0);
        var past = air.Rows.Max(r => Math.Atan2(r.Velocity.X, r.Velocity.Z) * 180 / Math.PI);
        Assert.True(past < 94, $"{past:0.0}");
        // The shorter way round.
        air.Yaw = -170;
        air.Fly(0.5);
        Assert.True(air.Last.Turn > 0);
    }

    // -------------------------------------------------------------------------------------------------------- beats, hover

    /// <summary>The rise begins softly, is strongest as the wings are down, and ends softly.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void ABeatLiftsItWithTheStrokeOfItsWings(int every)
    {
        var (air, still) = (new Air(20) { Dt = every / 60.0 }, new Air(20) { Dt = every / 60.0 });
        air.Fly(0.2, beat: true).Fly(3.6);
        still.Fly(3.8);
        Assert.InRange(air.Last.Y - still.Last.Y, Wings.BeatMetres - 0.5, Wings.BeatMetres + 0.3);
        Assert.Equal(1 - Wings.Normal.Beat / 25, air.Rows[0].Share, 0.001);
        Assert.Equal(still.Last.Speed, air.Last.Speed, 0.5);
        double Rise(double t) => air.Rows[(int)Math.Round(t / air.Dt) - 1].Up - still.Rows[(int)Math.Round(t / air.Dt) - 1].Up;
        // The wings go up first; the push is the one of the stroke.
        Assert.InRange(Rise(0.2), 0, 0.5);
        Assert.True(Rise(0.4) > 2, $"{Rise(0.4):0.0} m/s after .4 s");
        var ups = air.Rows.Zip(still.Rows, (a, b) => a.Up - b.Up).ToArray();
        Assert.InRange(ups.Max(), 8, 11);
        Assert.InRange(Array.IndexOf(ups, ups.Max()) * air.Dt, 0.55, 0.9);
        // Softly: half as hard as the kick it was (90 m/s²).
        Assert.True(ups.Zip(ups.Skip(1), (a, b) => Math.Abs(b - a) / air.Dt).Max() < 45, $"{ups.Zip(ups.Skip(1), (a, b) => Math.Abs(b - a) / air.Dt).Max():0} m/s²");
    }

    /// <summary>Held Jump is one long way up: it swells with each stroke, and never stops in between.</summary>
    [Fact]
    public void BeatsJoinIntoOneRise()
    {
        var air = new Air(20);
        air.Fly(6, 1, beating: true);
        var ups = air.Rows.Where(r => r.T > 1.8).Select(r => r.Up).ToArray();
        Assert.InRange(ups.Min(), 5, 10);
        Assert.InRange(ups.Max(), 10, 14);
        Assert.InRange(ups.Average(), 8.5, 11);
    }

    /// <summary>Its own power comes and goes without a step, on the level and out of a climb.</summary>
    [Fact]
    public void ThePowerSwellsAndFades()
    {
        var air = new Air(16);
        air.Fly(2, 1, sprint: true).Fly(2, 1);
        air.Pitch = 40;
        air.Fly(2, 1, sprint: true).Fly(2, 1);
        var pushes = air.Rows.Zip(air.Rows.Skip(1), (a, b) => (b.Speed - a.Speed) / air.Dt).ToArray();
        Assert.True(pushes.Max() < 20, $"{pushes.Max():0.0} m/s²");
        var jerks = pushes.Zip(pushes.Skip(1), (a, b) => Math.Abs(b - a) / air.Dt).ToArray();
        Assert.True(jerks.Max() < 75, $"{jerks.Max():0} m/s³ after {Array.IndexOf(jerks, jerks.Max()) * air.Dt:0.00} s");
        // And its way bends down softly when the wings let go.
        var bends = air.Rows.Zip(air.Rows.Skip(1), (a, b) => (b.Path - a.Path) / air.Dt).ToArray();
        Assert.True(bends.Zip(bends.Skip(1), (a, b) => Math.Abs(b - a) / air.Dt).Max() < 900, $"{bends.Zip(bends.Skip(1), (a, b) => Math.Abs(b - a) / air.Dt).Max():0} degrees/s²");
    }

    [Fact]
    public void HeldItBeatsUntilTheBarIsEmpty()
    {
        var air = new Air();
        var seconds = air.Until(_ => air.Wind.Spent, 30, beating: true);
        var beats = air.Rows.Count(r => r.Beat);
        Assert.InRange(beats, 16, 18);
        Assert.InRange(seconds, 13, 16);
        Assert.InRange(air.Last.Y - 500, 120, 150);
        air.Fly(3, beating: true);
        Assert.Equal(beats, air.Rows.Count(r => r.Beat));
        Assert.InRange(air.Last.Up, -2, 0);
    }

    /// <summary>Two presses close together are two beats, the second as soon as the wings can.</summary>
    [Fact]
    public void NoPressIsLost()
    {
        var air = new Air();
        air.Fly(0.2, beat: true).Fly(1.5, beat: true);
        Assert.Equal([0, 51], air.Rows.Select((r, i) => (r, i)).Where(x => x.r.Beat).Select(x => x.i));
    }

    [Fact]
    public void SprintAndBackStandsInTheAirUntilTheBarIsEmpty()
    {
        var air = new Air(24);
        air.Fly(3, -1, sprint: true);
        Assert.Equal(0, air.Last.Velocity.Length(), 0.01);
        Assert.True((air.Last.At - new Vector3(0, 500, 0)).Length() < 32);
        var seconds = air.Until(_ => air.Wind.Spent, 60, -1, sprint: true);
        Assert.InRange(3 + seconds, 29, 31);
        // It turns into a slow glide down, and gathers its speed again.
        air.Fly(1, -1, sprint: true);
        Assert.InRange(air.Last.Up, -3.5, -0.3);
        air.Fly(4, -1, sprint: true);
        Assert.InRange(air.Last.Speed, Wings.Slowest, Wings.Settles);
        Assert.True(air.Rows.Min(r => r.Up) > -4);
        Assert.True(air.Hardest < 40);
    }

    [Fact]
    public void BackAloneSlowsItToTheSlowestGlide()
    {
        var air = new Air(24);
        air.Fly(6, -1);
        Assert.InRange(air.Last.Speed, 7.8, 9);
        Assert.InRange(air.Last.Up, -2, -0.5);
        Assert.False(air.Wind.Share < 1);
    }

    // ------------------------------------------------------------------------------------------------------------- the bar

    /// <summary>As the first ones flew it, and still to be had: Relaxed.</summary>
    [Fact]
    public void RelaxedADiveFillsTheBarAndSpeedDoesToo()
    {
        var air = Emptied(new Air { Pitch = -85, Toll = Wings.Relaxed });
        air.Until(r => r.Speed > 44, 12);
        Assert.InRange(air.Wind.Share, 0.95, 1);
        var glides = Emptied(new Air { Toll = Wings.Relaxed });
        glides.Fly(20);
        Assert.InRange(glides.Wind.Share, 0.2, 0.4);
        // Only staying fast, about a full bar in fifteen seconds.
        var fast = Emptied(new Air(45) { Toll = Wings.Relaxed });
        fast.Fly(5);
        Assert.InRange(fast.Wind.Share, 0.34, 0.46);
    }

    /// <summary>With Demanding, which was the first Normal, only height it has really given up at speed gives something back.</summary>
    [Fact]
    public void DemandingOnlyADiveGivesItsBreathBack()
    {
        double Gets(Air air, double seconds, double forward = 0, bool sprint = false)
        {
            air.Toll = Wings.Demanding;
            air.Wind.Fly(1, new AirEffort(12.5, 0, true), air.Rules);
            var from = air.Wind.Share;
            air.Fly(seconds, forward, sprint: sprint);
            return air.Wind.Share - from;
        }
        Assert.Equal(0, Gets(new Air(45), 10), 0.002);                                    // level, however fast
        Assert.Equal(0, Gets(new Air(14), 20), 0.002);                                    // a slow sink
        Assert.InRange(Gets(new Air { Pitch = -14 }, 10), 0, 0.02);
        Assert.InRange(Gets(new Air(20) { Pitch = -12 }, 4, 1, true), -0.3, 0);           // nothing while its wings work
        foreach (var steep in new[] { -30.0, -50, -85 })
        {
            var air = Emptied(new Air { Pitch = steep, Toll = Wings.Demanding });
            air.Until(r => r.Y <= 460, 20);
            Assert.InRange(air.Wind.Share, 0.09, 0.14);                                   // out of breath as well
        }
        var level = new Air(31) { Toll = Wings.Demanding };
        Assert.InRange(level.Until(_ => level.Wind.Spent, 40, 1, sprint: true), 22, 26);
    }

    /// <summary>Normal: a dive of forty metres gives a fifth to a fourth of the bar, one after the other less, and it never lies at nothing while one just glides.</summary>
    [Fact]
    public void ADiveAndAGlideGiveBreathBack()
    {
        foreach (var steep in new[] { -30.0, -50, -85 })
        {
            var air = new Air { Pitch = steep };
            air.Wind.Fly(1, new AirEffort(12.5, 0, true), air.Rules, Wings.Normal.Back);
            air.Until(r => r.Y <= 460, 20);
            air.Pitch = Level;
            air.Fly(1);
            Assert.InRange(air.Wind.Share - 0.5, 0.18, 0.31);
        }
        var nod = new Air { Pitch = -40 };
        nod.Wind.Fly(1, new AirEffort(12.5, 0, true), nod.Rules, Wings.Normal.Back);
        nod.Until(r => r.Y <= 490, 20);
        Assert.InRange(nod.Wind.Share - 0.5, 0, 0.05);                                    // a nod is no dive
        var glides = Emptied(new Air());
        Assert.InRange(glides.Until(_ => !glides.Wind.Spent, 60), 5, 9);                  // the wings work again
        Assert.InRange(glides.Until(r => r.Share >= 0.3, 60), 10, 25);
        Assert.InRange(glides.Until(r => r.Share >= 1, 200), 55, 90);
        // Hanging in the air or working its wings it gets nothing.
        var hovers = new Air(0);
        hovers.Fly(5, -1, sprint: true);
        Assert.Equal(1 - 5 * Wings.Normal.Hover / 25, hovers.Wind.Share, 0.02);
    }

    /// <summary>Somebody without a plan stays up for five minutes and more, and mostly has something to spend: neither at nothing nor always full.</summary>
    [Fact]
    public void AnOrdinaryRiderStaysUp()
    {
        var riders = Enumerable.Range(0, 16).AsParallel().Select(seed => OrdinaryRider.Fly(seed, Wings.Normal)).ToArray();
        var says = string.Join("; ", riders.Select(r => $"{r.Seconds:0} s, {r.Middle:0.00} in the middle, {r.Low:0.00} low"));
        Assert.True(riders.Count(r => r.Seconds >= 300) >= 15, says);
        Assert.True(riders.Average(r => r.Middle) > 0.6, says);
        Assert.True(riders.Average(r => r.Low) < 0.1, says);
        // It is a trade all the same: they climb, dive and boost for it.
        Assert.True(riders.Average(r => r.Boosts) > 0.05 && riders.Average(r => r.Dives) > 5, says);
        Assert.True(Enumerable.Range(0, 8).AsParallel().Average(seed => OrdinaryRider.Fly(seed, Wings.Demanding).Seconds) < 240);
    }

    /// <summary>One round of keys, flown again and again: metres of height (speed counted as the height it is worth) and hundredths of the bar that each round leaves.</summary>
    private static (double Metres, double Bar, double Seconds) Round((double Seconds, double Look, int Does)[] keys, AirToll toll, double share = 1, HorseNumbers? own = null)
    {
        var (wings, dt, breath) = (new Flying(Wings, own) { Toll = toll }, 1 / 60.0, own ?? HorseNumbers.Average);
        wings.Take(0, 18, 0, 0);
        var (y, bar, from, took) = (0.0, 0.0, (Y: 0.0, Bar: 0.0), 0.0);
        const int Warm = 2, Counts = 3;
        double Worth() => y + wings.Speed * wings.Speed / (2 * Wings.Pull) + wings.Lift * Wings.BeatEase;
        for (var round = 0; round < Warm + Counts; round++)
        {
            if (round == Warm) from = (Worth(), bar);
            foreach (var (seconds, look, does) in keys)
                for (var i = 0; i < Math.Max(1, (int)Math.Round(seconds / dt)); i++)
                {
                    var effort = wings.Step(new AirStep(dt, new AirWish(does is 1 or 5 ? 1 : does == 3 ? -1 : 0, does == 4 ? 1 : 0, does is 1 or 3 or 5, false, does is 2 or 5, does == 6 ? 1 : 0, null, look), true, Bar: share));
                    y += wings.Velocity.Y * dt;
                    bar += 100 * (effort.Rests / 12 * breath.Recovery - effort.Strains / 25 / breath.Stamina);
                    if (round >= Warm) took += dt;
                }
        }
        return ((Worth() - from.Y) / Counts, (bar - from.Bar) / Counts, took / Counts);
    }

    /// <summary>
    /// A steep dive, out of it, the speed up again and a beat at the top: that holds the height and the bar, and there is no more to be had. A second beat
    /// buys more height, and the bar pays for it.
    /// </summary>
    [Theory]
    [InlineData(-60, 1.6, 60, 1.8, 1, 2.5)]
    [InlineData(-90, 1.6, 60, 2.2, 2, 7)]
    [InlineData(-60, 2, 45, 2.2, 2, 7)]
    public void AGoodRiderStaysUp(double dive, double seconds, double up, double rides, int beats, double costs)
    {
        var (metres, bar, _) = Round([(seconds, dive, 0), (rides, up, 0), (beats * Wings.BeatWait - 0.3, 20, 2), (0.4, Level, 0)], Wings.Demanding);
        // What a hundredth of the bar is worth in metres, as a beat sells them.
        var all = metres + bar * Wings.BeatMetres / (Wings.Demanding.Beat * 4);
        var says = $"{metres:+0.0;-0.0} m, {bar:+0.0;-0.0} % of the bar, together {all:+0.0;-0.0} m";
        Assert.True(metres is > -2.5 and < 2.5 && bar > -costs && bar < 2, says);
        Assert.True(all is > -4.5 and < 1.5 && Math.Min(metres, bar) < 0.8, says);
    }

    /// <summary>
    /// A search flies patterns of keys, keeps the best and changes them: dives, climbs, power, beats, hover, tight turns, rolls, short bursts of all of them. With Demanding
    /// none gains height, speed and bar together, but for the hundredths that make it possible to fly for ever at all. With Normal the very best gains a little, less than a
    /// metre and a hundredth of the bar a second, every key hit to the tenth of one. As it was flown first there is plenty to find.
    /// </summary>
    [Theory]
    [InlineData(1, 2.5, 5)]
    [InlineData(2, 9, 7)]
    [InlineData(3, 16, 7)]
    public void NothingIsHadForNothing(int seed, double longest, int looks)
    {
        (double Best, string How) Search(AirToll toll, int rounds) => FlyingTests.Search(seed, longest, looks, toll, rounds);
        var demanding = Search(Wings.Demanding, 22);
        Assert.True(demanding.Best < 1.8, demanding.How);
        // Gliding alone gives a bar in a minute and a half, and loses 100 m for it.
        var normal = Search(Wings.Normal, 22);
        Assert.True(normal.Best < 9, normal.How);
        if (longest > 4) Assert.True(Search(Wings.Relaxed, 6).Best > 20);
    }

    /// <param name="own">Whose wings; null: an average one's.</param>
    internal static (double Best, string How) Search(int seed, double longest, int looks, AirToll toll, int rounds, double share = 1, HorseNumbers? own = null)
    {
        var random = new Random(seed);
        (double, double, int) New() => (0.1 + random.NextDouble() * longest / 3, random.Next(-90, 76), random.Next(looks));
        var all = Enumerable.Range(0, 320).Select(_ => (Keys: Enumerable.Range(0, 5).Select(_ => New()).ToArray(), Is: (Metres: 0.0, Bar: 0.0, Seconds: 0.0), Gains: double.NaN)).ToArray();
        for (var round = 0; round < rounds; round++)
        {
            all = [.. all.AsParallel().AsOrdered().Select(p =>
            {
                if (!double.IsNaN(p.Gains)) return p;
                var flown = Round(p.Keys, toll, share, own);
                // So much of both in ten seconds.
                return (p.Keys, Is: flown, Gains: flown.Seconds < 2 ? -99 : Math.Min(flown.Metres, flown.Bar) * 10 / flown.Seconds);
            }).OrderByDescending(p => p.Gains)];
            if (round == rounds - 1) break;
            for (var i = 50; i < all.Length; i++)
            {
                if (i >= all.Length - 30) { all[i] = (Enumerable.Range(0, 5).Select(_ => New()).ToArray(), default, double.NaN); continue; }
                var keys = all[random.Next(50)].Keys.ToArray();
                for (var k = 0; k < keys.Length; k++)
                {
                    var (s, look, does) = random.Next(4) == 0 ? all[random.Next(50)].Keys[k] : keys[k];
                    if (random.Next(2) == 0) s = Math.Clamp(s + (random.NextDouble() - 0.5) * 0.8, 0.05, longest);
                    if (random.Next(2) == 0) look = Math.Clamp(look + random.Next(-20, 21), -90, 75);
                    keys[k] = (s, look, random.Next(12) == 0 ? random.Next(looks) : does);
                }
                all[i] = (keys, default, double.NaN);
            }
        }
        var best = all[0];
        return (best.Gains, $"{best.Is.Metres:+0.0;-0.0} m, {best.Is.Bar:+0.0;-0.0} % in {best.Is.Seconds:0.0} s: " + string.Join(", ", best.Keys.Select(k => $"{k.Item1:0.0} s at {k.Item2:0} {new[] { "glide", "power", "beat", "hover", "turn", "both", "roll" }[k.Item3]}")));
    }

    [Fact]
    public void WithoutTiringNothingCostsAnything()
    {
        var air = new Air { Rules = WindRules.Of(new HorseRules { HorsesTire = false }) };
        air.Fly(40, 1, sprint: true, beating: true);
        Assert.Equal(1, air.Wind.Share);
        Assert.True(air.Last.Powers);
    }

    /// <summary>A server's settings, and a horse's gifts, which come in by the same rules, count in the air as well.</summary>
    [Fact]
    public void AnEnduringOneFliesLonger()
    {
        var air = new Air { Rules = new WindRules(true, 50, 6) };
        air.Fly(0.1, beat: true);
        Assert.Equal(1 - Wings.Normal.Beat / 50, air.Wind.Share, 0.001);
        Assert.InRange(air.Until(_ => air.Wind.Spent, 90, -1, sprint: true), 56, 59);
        air.Toll = Wings.Demanding;
        // And the breath of a dive comes back twice as fast.
        air.Pitch = -85;
        air.Fly(4);
        var other = Emptied(new Air(0) { Pitch = -85, Toll = Wings.Demanding }).Fly(4);
        Assert.InRange(air.Wind.Share / other.Wind.Share, 1.9, 2.1);
    }

    // ------------------------------------------------------------------------------------------------------------ the roll

    [Theory]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 5)]
    public void ABarrelRollGoesAllTheWayRoundAndJinks(int side, int every)
    {
        var air = new Air(30) { Dt = every / 60.0 };
        air.Fly(0.1, roll: side).Fly(1.4);
        var began = air.Rows.FindIndex(r => r.Roll != 0);
        Assert.Equal(0, began);
        Assert.InRange(air.Rows.Max(r => Math.Abs(r.Roll)), 320, 360);
        Assert.All(air.Rows, r => Assert.True(r.Roll * side >= 0));
        Assert.InRange(air.Rows.Count(r => r.Roll != 0) * air.Dt, 0.65, 0.85);
        Assert.Equal(4 * side, air.At.X, 0.05);
        Assert.Equal(500, air.At.Y, 0.05);
        Assert.Equal(0, air.Wings.Heading, 0.01);
        Assert.InRange(air.Last.Speed, 26.5, 30);
        Assert.Contains(air.Rows, r => r.Share is > 0.94 and < 0.97);          // a little breath, which the speed gives back
    }

    /// <summary>The wings in the clip throw and catch it to this very curve.</summary>
    [Fact]
    public void TheRollTurnsAsItsClipCountsOn()
    {
        foreach (var side in new[] { -1, 1 })
        {
            var air = new Air(30).Fly(0.75, roll: side);
            for (var i = 0; i < air.Rows.Count; i++) Assert.Equal(AirLooks.Turned(AirLooks.Roll(side), (i + 1) * air.Dt), air.Rows[i].Roll, 0.01);
            Assert.Equal(Wings.RollSeconds, AirLooks.Of(AirLooks.Roll(side)).GoOverAt);
        }
    }

    /// <summary>Nothing stops one half-way: neither the reins nor a landing nor an empty bar, and a beat waits for its end.</summary>
    [Theory]
    [InlineData(-1, true, false)]
    [InlineData(-1, false, false)]
    [InlineData(0, false, true)]
    public void ARollGoesOnToItsEnd(double forward, bool sprint, bool lands)
    {
        var air = new Air(20).Fly(0.1, roll: 1);
        air.Fly(0.3, forward, 1, sprint, beat: true, lands: lands).Fly(0.3, forward, 1, sprint, lands: lands);
        Assert.DoesNotContain(air.Rows, r => r.Beat);
        air.Fly(0.3, forward, 1, sprint, lands: lands);
        for (var i = 1; i < 46; i++) Assert.True(air.Rows[i].Roll > air.Rows[i - 1].Roll);
        Assert.Equal(0, air.Last.Roll);
        Assert.Equal(!lands, air.Rows.Any(r => r.Beat));
    }

    [Fact]
    public void TheSideThatIsHeldForARollIsNoSteering()
    {
        var air = new Air(30).Fly(0.75, side: 1, roll: 1);
        Assert.Equal(0, air.Wings.Heading, 0.01);
        air.Fly(1, side: 1);
        Assert.True(air.Wings.Heading > 40);
    }

    [Fact]
    public void ARollNeedsSpeedAndAMoment()
    {
        void Refused(Air air, string why, double forward = 0, bool sprint = false, bool lands = false)
        {
            air.Fly(air.Dt, forward, 0, sprint, roll: 1, lands: lands);
            Assert.StartsWith(why, air.Wings.NoRoll);
            Assert.Equal(0, air.Fly(1, forward, 0, sprint, lands: lands).Rows.Max(r => r.Roll));
        }
        Refused(new Air(15), "too slow");
        Refused(new Air(30).Fly(0.1, -1), "it hovers or brakes", -1);
        Refused(new Air(30).Fly(0.1, -1, 0, true), "it hovers or brakes", -1, true);
        Refused(new Air(30), "it comes down", lands: true);
        Refused(Emptied(new Air(30)), "no breath");
        var air = new Air(40);
        air.Fly(0.9, roll: 1).Fly(1, roll: 1);
        Assert.Equal(0, air.Rows.Skip(54).Max(r => r.Roll));
        air.Fly(0.2, roll: -1);
        Assert.True(air.Rows.Min(r => r.Roll) < 0);
    }

    // ---------------------------------------------------------------------------------------------------------- the ground

    /// <summary>A rider who has called for a landing gets one out of a dive too: it pulls out as hard as it can and brakes.</summary>
    [Theory]
    [InlineData(-60, 60, 1)]
    [InlineData(-40, 40, 1)]
    [InlineData(-85, 70, 3)]
    public void ToldToLandItPullsOutOfItsDive(double steep, double left, int every)
    {
        var air = new Air(14, 640) { Pitch = steep, Dt = every / 60.0 };
        air.Until(r => r.Y < 500 + left, 9);
        air.Fly(5, lands: true);
        Assert.InRange(air.Rows.Min(r => r.Y) - 500, 0.5, left);
        Assert.True(air.Last.Speed < 1, $"{air.Last.Speed:0.0} m/s");
        Assert.True(air.Hardest < 90, $"{air.Hardest:0} m/s²");
    }

    /// <summary>And nobody else: the ground says nothing to a dive.</summary>
    [Fact]
    public void ADiveIsItsRidersToTheVeryGround()
    {
        var air = new Air(14, 640) { Pitch = -85 };
        air.Until(r => r.Y < 500, 9);
        Assert.InRange(air.Last.Path, -85, -83);
        Assert.InRange(air.Last.Speed, 42, 45);
    }

    /// <summary>What it has into a thing is gone, the rest goes along it: told again of the same it loses nothing more.</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(45)]
    [InlineData(65)]
    public void WhatItMeetsTakesWhatGoesIntoIt(double angle)
    {
        var air = new Air(30).Fly(0.5);
        var speed = air.Wings.Speed;
        var wall = new Vector3((float)Math.Cos(Flying.Radians(angle)), 0, -(float)Math.Sin(Flying.Radians(angle)));
        air.Wings.Meets(wall);
        Assert.Equal(speed * Math.Cos(Flying.Radians(angle)), air.Wings.Speed, 0.6);
        Assert.Equal(0, Vector3.Dot(air.Wings.Velocity, wall), 0.01);
        Assert.Equal(angle, Math.Abs(air.Wings.Heading), 1);
        var left = air.Wings.Speed;
        for (var i = 0; i < 5; i++) air.Wings.Meets(wall);
        Assert.Equal(left, air.Wings.Speed, 0.01);
    }

    [Fact]
    public void HeadOnNothingIsLeftAndUnderARoofNoRise()
    {
        var air = new Air(20).Fly(0.2);
        air.Wings.Meets(-Vector3.UnitZ);
        Assert.True(air.Wings.Speed < 2);
        Assert.Equal(0, air.Wings.Heading, 0.01);
        air = new Air(20).Fly(0.6, beat: true);
        Assert.True(air.Wings.Up > 5);
        air.Wings.Meets(-Vector3.UnitY);
        Assert.True(air.Wings.Up <= 0.01 && air.Wings.Speed > 18.5, $"{air.Wings.Up:0.00} {air.Wings.Speed:0.0}");
        // What was still to come of that beat is gone too.
        Assert.True(air.Fly(0.5).Rows.TakeLast(30).Max(r => r.Up) < 0.1);
    }

    // ------------------------------------------------------------------------------------------------------ nothing in steps

    /// <summary>The game gives the body every velocity in the same step: so none of them may be a jump. A tight turn at full speed is the most.</summary>
    [Fact]
    public void NoVelocityIsAJump()
    {
        var air = new Air(12);
        var random = new Random(4);
        for (var i = 0; i < 400; i++)
        {
            (air.Yaw, air.Pitch) = (random.Next(-180, 180), random.Next(-85, 85));
            air.Fly(random.NextDouble() * 0.8, random.Next(-1, 2), random.Next(-1, 2), random.Next(2) == 0, random.Next(4) == 0, random.Next(6) == 0, random.Next(-1, 2));
        }
        Assert.True(air.Hardest < 260, $"{air.Hardest:0} m/s²");
        Assert.All(air.Rows, r => Assert.True(float.IsFinite(r.Velocity.Length()) && r.Speed <= Wings.Fastest));
    }

    [Fact]
    public void ASlowServerFliesTheSameWay()
    {
        Air Flight(int every)
        {
            var air = new Air { Dt = every / 60.0, Pitch = -50 };
            air.Fly(2.5);
            air.Pitch = Level;
            air.Fly(2.5, side: 1);
            air.Fly(2.5, 1, sprint: true, beat: true);
            return air;
        }
        var (quick, slow) = (Flight(1), Flight(5));
        Assert.True((quick.At - slow.At).Length() < 6, $"{quick.At} {slow.At}");
        Assert.Equal(quick.Last.Speed, slow.Last.Speed, 0.5);
        Assert.Equal(quick.Wind.Share, slow.Wind.Share, 0.03);
    }

    /// <summary>The tables of FLIGHT.md, written where FLIGHT_TABLES says; without it nothing is written.</summary>
    [Fact]
    public void Tables()
    {
        var text = new System.Text.StringBuilder();
        void Table(string name, Air air, double every) => text.Append($"\n{name}\n\n| s | m | m/s | way ° | up m/s | bar % |\n|---|---|---|---|---|---|\n{air.Table(every)}\n");
        foreach (var steep in new[] { -30.0, -50, -85 })
        {
            var air = Emptied(new Air { Pitch = steep });
            var down = air.Until(r => r.Y <= 460, 20);
            var speed = air.Last.Speed;
            air.Pitch = Level;
            air.Fly(10);
            Table($"Dive, looking {-steep:0} degrees down, 40 m in {down:0.0} s ({speed:0.0} m/s), then level", air, 0.5);
        }
        foreach (var from in new[] { 20.0, 30, 45 }) Table($"Climb at 45 degrees out of {from:0} m/s", new Air(from) { Pitch = 37.2 }.Fly(6), 0.5);
        Table("Sprint and forward, looking 25 degrees up, from 14 m/s", new Air { Pitch = 25 }.Fly(8, 1, sprint: true), 1);
        if (Environment.GetEnvironmentVariable("FLIGHT_TABLES") is { Length: > 0 } path) File.WriteAllText(path, text.ToString());
        Assert.DoesNotContain("NaN", text.ToString());
    }
}
