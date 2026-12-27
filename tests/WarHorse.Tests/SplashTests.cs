// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Xunit;

namespace WarHorse.Tests;

/// <summary>When it splashes under a horse and its rider on a player's screen: <see cref="HorseSplash"/>.</summary>
public sealed class SplashTests
{
    private const double Frame = 1 / 60.0;

    /// <summary>What the game's program water_fx does with one creature in a frame:
    /// true when it splashes. Only near the surface does it look at all.</summary>
    private static bool Game(ref HorseSplash.Splashes own, byte state, float height, bool near)
    {
        var (last, before, splashes) = (own.Moved, own.Height, false);
        (own.Moved, own.Height) = (state, height);
        if (!near) return false;
        if ((own.Flags & HorseSplash.Splashes.Comes) != 0)
        {
            splashes = true;
            own.Flags &= 0xf3;
        }
        var landed = (own.Flags & HorseSplash.Splashes.Landed) != 0;
        own.Flags &= 0xfe;
        if (state != HorseSplash.Falls) return splashes;
        if (last != HorseSplash.Falls) own.Flags |= HorseSplash.Splashes.Comes;
        else if (height < before) own.Flags |= (byte)(landed ? HorseSplash.Splashes.Landed : HorseSplash.Splashes.Landed | HorseSplash.Splashes.Comes | HorseSplash.Splashes.GoesIn);
        return splashes;
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 0)]
    public void ARiderSplashesWithNoStepOfTheHorse(bool ours, int splashes)
    {
        var own = new HorseSplash.Splashes { Moved = HorseSplash.Falls };
        var count = 0;
        for (var t = 0.0; t < 10; t += Frame)
        {
            if (ours) own.Seat();
            if (Game(ref own, HorseSplash.Falls, (float)(0.02 * Math.Sin(t * 2 * Math.PI * 2)), true)) count++;
        }
        Assert.InRange(count, splashes - 1, splashes + 1);
        Assert.True(!ours || count == 0);
    }

    [Fact]
    public void WhoGetsOffInDeepWaterSplashesOnce()
    {
        var own = new HorseSplash.Splashes();
        var (count, y) = (0, 0f);
        for (var i = 0; i < 60; i++)
        {
            own.Seat();
            if (Game(ref own, HorseSplash.Falls, y, true)) count++;
        }
        Assert.Equal(0, count);
        for (var i = 0; i < 20; i++) if (Game(ref own, HorseSplash.Falls, y -= 0.03f, true)) count++;
        for (var i = 0; i < 60; i++) if (Game(ref own, HorseSplash.Swims, y, true)) count++;
        Assert.Equal(1, count);
    }

    /// <summary>A horse goes into the water: over so many seconds from so fast to so slow, by itself or in a fall, and swims.</summary>
    [Theory]
    [InlineData(2.4, 2.4, false, 0)]          // at a walk
    [InlineData(4.6, 2.0, false, 0)]          // at a trot
    [InlineData(7.3, 2.0, false, 1)]          // at a canter, as the lab has it: 7.3 m/s at 0.3 m of water, 4.1 at 1.2 m
    [InlineData(12, 4, false, 1)]             // at a gallop
    [InlineData(12, 9, true, 1)]              // a jump: the game's own splash is enough
    [InlineData(2.4, 6, true, 1)]
    public void AHorseSplashesOnceWhenItRunsOrFallsIn(double first, double then, bool falls, int splashes)
    {
        var own = new HorseSplash.Splashes();
        var horse = new HorseSplash.Bather();
        var (count, now) = (0, 100.0);
        void Go(double seconds, byte state, Func<double, double> speed, Func<double, double> height)
        {
            for (var t = 0.0; t < seconds; t += Frame, now += Frame)
            {
                if (horse.GoesIn(state, speed(t), own.Flags, now)) own.Splash();
                if (Game(ref own, state, (float)height(t), Math.Abs(height(t) - 0.4) < 1)) count++;
            }
        }
        Go(3, 0, _ => first, _ => 2);
        if (falls) Go(0.6, HorseSplash.Falls, t => then + t, t => 2 - 3 * t);
        else Go(0.6, 0, t => first + (then - first) * t / 0.6, t => 2 - 2 * t);
        // It swims, bobs, and now and then has the ground under its feet for a moment.
        for (var i = 0; i < 5; i++)
        {
            Go(3, HorseSplash.Swims, _ => 7.5, t => 0.5 + 0.03 * Math.Sin(9 * t));
            Go(0.4, 0, _ => 7.5, _ => 0.5);
        }
        Assert.Equal(splashes, count);
    }

    /// <summary>With wings it can come straight down, and that is no fall for the game: its hips tell how fast.</summary>
    [Theory]
    [InlineData(1.4, 0)]
    [InlineData(12, 1)]
    public void OneThatDivesStraightDownSplashes(double down, int splashes)
    {
        var horse = new HorseSplash.Bather();
        var (count, now, high) = (0, 100.0, 20.0);
        void Go(double seconds, byte state, double sinks)
        {
            for (var t = 0.0; t < seconds; t += Frame, now += Frame) if (horse.GoesIn(state, horse.Sinks(high -= sinks * Frame, now), 0, now)) count++;
        }
        Go(1, 3, down);
        Go(0.5, 3, 1);
        Go(2, HorseSplash.Swims, 0);
        Assert.Equal(splashes, count);
    }

    /// <summary>It was swimming already when it came into sight.</summary>
    [Fact]
    public void AHorseThatIsFirstSeenInTheWaterMakesNoSplash()
    {
        var horse = new HorseSplash.Bather();
        for (var now = 5.0; now < 8; now += Frame) Assert.False(horse.GoesIn(HorseSplash.Swims, 7.5, 0, now));
    }

    /// <summary>The bytes as the game has them (keen::ecs::ClientWaterFx, 12 bytes; the state at 0x24 of DynamicNetworkLocomotion).</summary>
    [Fact]
    public void TheGamesOwnBytesAreWhereTheyBelong()
    {
        Assert.Equal(12, Unsafe.SizeOf<HorseSplash.Splashes>());
        Assert.Equal((0, 8, 9), ((int)Marshal.OffsetOf<HorseSplash.Splashes>("Height"), (int)Marshal.OffsetOf<HorseSplash.Splashes>("Moved"), (int)Marshal.OffsetOf<HorseSplash.Splashes>("Flags")));
        Assert.Equal((36, 37), ((int)Marshal.OffsetOf<HorseSplash.Way>("State"), Unsafe.SizeOf<HorseSplash.Way>()));
    }
}
