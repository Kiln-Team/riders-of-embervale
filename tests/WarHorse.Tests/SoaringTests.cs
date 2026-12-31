// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

public sealed class SoaringTests
{
    [Fact]
    public void SlowAndTightOrFastAndFar()
    {
        using var mounts = TwoMounts.Load();
        var next = Mounts.Of("gryphon-gold").Air!;
        var first = Mounts.Of("pegasus").Air!;
        Assert.Null(first.Soaring);
        Assert.NotNull(next.Soaring);
        Assert.NotNull(next.Looks.Hind?.Lent);
        var (a, b) = (next.Wings, first.Wings);
        Assert.True(a.Slowest < b.Slowest && a.Settles < b.Settles);
        Assert.True(a.Boosted < b.Boosted && a.Powered < b.Powered && a.Fastest < b.Fastest);
        Assert.True(Wings.At(a.Carries, 8) > Wings.At(b.Carries, 8));
        Assert.True(Wings.At(a.Turns, 14) > Wings.At(b.Turns, 14));
        Assert.True(Wings.At(a.TightTurns, 24) > Wings.At(b.TightTurns, 24));
        Assert.Equal((b.Relaxed, b.Normal, b.Demanding), (a.Relaxed, a.Normal, a.Demanding));
        Assert.Equal((b.CanBeat, b.CanBoost, b.CanHover, b.CanRoll), (a.CanBeat, a.CanBoost, a.CanHover, a.CanRoll));
        Assert.True(next.Marks.Wind!.Of(10, 10, 4).Rush > next.Marks.Wind.Of(10, 10).Rush);
        Assert.Equal(first.Marks.Wind!.Of(10, 10), first.Marks.Wind.Of(10, 10, 4));
        var opening = next.Marks.Camera(FlightFeel.Full)!.Of(AirPush.Opens);
        Assert.InRange(opening.Up, 0.05, 0.15);
        Assert.InRange(opening.Far, 0.1, 0.2);
        Assert.True(opening.Rises > 0 && opening.Falls >= opening.Rises);
        Assert.Equal(default, first.Marks.Camera(FlightFeel.Full)!.Of(AirPush.Opens));
        Assert.Equal(default, next.Marks.Camera(FlightFeel.Calm)!.Of(AirPush.Opens));
    }

    [Fact]
    public void TheSameGiftsGoFurtherThanAnAverageBird()
    {
        using var mounts = TwoMounts.Load();
        var mount = Mounts.Of("gryphon-gold");
        var gifts = new HorseGifts(1, 1, 1, 1, 1, 1, 1);
        var own = HorseNumbers.Of(gifts, mount);
        var original = mount.Air!.Wings;
        var fly = new Flying(original, own);
        var best = fly.How;
        Assert.Equal(HorseNumbers.Of(gifts, Mounts.Of("pegasus")).Air, own.Air);
        Assert.True(own.Stamina > 1 && own.Recovery > 1);
        Assert.True(best.Powered > original.Powered && best.Fastest > original.Fastest && best.Boosted > original.Boosted);
        Assert.True(best.BeatMetres > original.BeatMetres && best.BoostThrust > original.BoostThrust);
        Assert.True(best.ClimbCosts < original.ClimbCosts && best.RollWait < original.RollWait);
        Assert.True(Wings.At(best.Carries, 8) > Wings.At(original.Carries, 8));
        Assert.True(Wings.At(best.TightTurns, 14) > Wings.At(original.TightTurns, 14));
        fly.Refresh(HorseNumbers.Average);
        Assert.Same(original, fly.How);
    }
}
