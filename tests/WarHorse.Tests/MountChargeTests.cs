// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>The bar that fills while an animal gathers itself for its leap (src/Kit/MountCharge.cs).</summary>
public sealed class MountChargeTests
{
    private const double Frame = 1 / 100.0;
    private const byte Whole = HorseHudMessage.Full;

    /// <summary>A rider's screen, and what is on it after so many seconds.</summary>
    private sealed class Screen
    {
        internal ChargeModel Model { get; } = new();
        private double _now = 5;
        internal bool Rides = true;

        internal void Says(double share, double most, double seconds) => Model.Hears(new(HorseHudMessage.Pack(share), HorseHudMessage.Pack(most), (float)seconds), (long)(_now * 1000));
        internal void Goes(double seconds, Action? each = null)
        {
            for (var t = 0.0; t < seconds - 1e-9; t += Frame)
            {
                _now += Frame;
                Model.Step(Frame, (long)(_now * 1000), Rides);
                each?.Invoke();
            }
        }
    }

    [Fact]
    public void ItFillsAsSmoothlyAsTheFramesComeAndSaysWhenItIsFull()
    {
        var screen = new Screen();
        screen.Goes(0.5);
        Assert.Equal(0, screen.Model.Alpha);
        screen.Says(0, 1, 0.72);
        var last = 0.0;
        screen.Goes(0.36, () =>
        {
            Assert.InRange(screen.Model.Share - last, 0, 2.5 * Frame / 0.72);
            last = screen.Model.Share;
        });
        Assert.InRange(screen.Model.Share, 0.46, 0.54);
        Assert.Equal((1, 0), (screen.Model.Alpha, screen.Model.Glow));
        // Held for longer it stays full.
        screen.Goes(5);
        Assert.Equal((1, 1, 1), (screen.Model.Alpha, screen.Model.Share, screen.Model.Glow));
    }

    /// <summary>It stands still for a moment with what the leap went off with, and is gone.</summary>
    [Fact]
    public void AfterTheLeapItGoes()
    {
        var screen = new Screen();
        screen.Says(0, 1, 0.72);
        screen.Goes(0.4);
        screen.Says(0.6, 1, 0);
        screen.Goes(0.2);
        Assert.Equal(1, screen.Model.Alpha);
        Assert.Equal(0.6, screen.Model.Share, 2);
        screen.Goes(ChargeModel.Stays + ChargeModel.FadeOut);
        Assert.Equal(0, screen.Model.Alpha);
        screen.Goes(5);
        Assert.Equal(0, screen.Model.Alpha);
    }

    [Fact]
    public void WhatCameToNothingGoesAtOnce()
    {
        var screen = new Screen();
        screen.Says(0, 1, 0.72);
        screen.Goes(0.4);
        screen.Says(0, 1, 0);
        screen.Goes(ChargeModel.FadeOut + 2 * Frame);
        Assert.Equal(0, screen.Model.Alpha);
    }

    /// <summary>Somebody who got off with the key down doesn't find the bar there on their next ride.</summary>
    [Fact]
    public void ItGoesWithTheSaddleAndDoesntComeBackWithTheNext()
    {
        var screen = new Screen();
        screen.Says(0, 1, 0.72);
        screen.Goes(0.4);
        screen.Rides = false;
        screen.Goes(Frame);
        Assert.Equal(0, screen.Model.Alpha);
        screen.Rides = true;
        screen.Goes(2);
        Assert.Equal(0, screen.Model.Alpha);
        screen.Says(0, 1, 0.72);
        screen.Goes(0.3);
        Assert.Equal(1, screen.Model.Alpha);
    }

    /// <summary>With little breath it fills as far as it gets, and says that this is all.</summary>
    [Fact]
    public void WithLittleBreathItStopsWhereTheLeapDoes()
    {
        var screen = new Screen();
        screen.Says(0, 0.5, 0.72);
        screen.Goes(1);
        Assert.Equal(0.5, screen.Model.Share, 2);
        Assert.Equal(1, screen.Model.Glow);
    }

    [Fact]
    public void ItIsDrawnWithinItsPanelAndAsFullAsItIs()
    {
        double Filled(double after)
        {
            var screen = new Screen();
            screen.Says(0, 1, 1);
            screen.Goes(after);
            var pen = new WildHudTests.Pen();
            ChargeMark.Paint(pen, screen.Model);
            Assert.All(pen.All, d => Assert.True(d.At.X >= 0 && d.At.Y >= 0 && d.At.Right <= ChargeMark.Width && d.At.Bottom <= ChargeMark.Height, $"{d}"));
            // The last of it is the edge it has got to.
            return pen.All[^1].At.Right;
        }
        var (third, half, full, longer) = (Filled(0.33), Filled(0.5), Filled(1.2), Filled(3));
        Assert.True(third < half && half < full, $"{third} {half} {full}");
        Assert.Equal(full, longer, 3);
    }

    [Fact]
    public void EveryAnimalWithALeapHasIt() => Assert.Equal(["fox", "leopard"], Mounts.All.Where(mount => mount.Leaps is not null).Select(mount => mount.Key).Order());

    [Fact]
    public void AWordThatMakesNoSenseShowsNothing()
    {
        foreach (var seconds in (float[])[float.NaN, float.PositiveInfinity, -1])
        {
            var model = new ChargeModel();
            model.Hears(new(0, Whole, seconds), 0);
            for (var i = 0; i < 50; i++) model.Step(Frame, i * 10, true);
            Assert.Equal(0, model.Alpha);
        }
    }
}
