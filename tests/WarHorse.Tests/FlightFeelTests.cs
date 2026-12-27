// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a player wants to feel of a flight, on its way from their own game to the server.</summary>
public sealed class FlightFeelTests
{
    private FlightFeel _mine = FlightFeel.Full;
    private bool _hears = true;
    private readonly List<FlightFeel> _told = [];

    private FeelTeller Teller() => new(() => _mine, feel =>
    {
        _told.Add(feel);
        return _hears;
    });

    [Fact]
    public void ItIsToldOnceARideAndAgainWhenItIsChanged()
    {
        var teller = Teller();
        teller.Hears(HorseHudMode.None);
        teller.Hears(HorseHudMode.Near);
        Assert.Empty(_told);
        for (var i = 0; i < 5; i++) teller.Hears(HorseHudMode.Riding);
        Assert.Equal([FlightFeel.Full], _told);
        _mine = FlightFeel.Calm;
        for (var i = 0; i < 5; i++) teller.Hears(HorseHudMode.Riding);
        Assert.Equal([FlightFeel.Full, FlightFeel.Calm], _told);
    }

    /// <summary>It may be another server by then, or another body of theirs after they died: neither knows anything.</summary>
    [Fact]
    public void EachRideTellsItAnew()
    {
        _mine = FlightFeel.Off;
        var teller = Teller();
        foreach (var mode in new[] { HorseHudMode.Riding, HorseHudMode.Riding, HorseHudMode.Near, HorseHudMode.Riding, HorseHudMode.None, HorseHudMode.Riding }) teller.Hears(mode);
        Assert.Equal([FlightFeel.Off, FlightFeel.Off, FlightFeel.Off], _told);
    }

    [Fact]
    public void WhatDidNotGoOutIsToldAgain()
    {
        _hears = false;
        var teller = Teller();
        teller.Hears(HorseHudMode.Riding);
        teller.Hears(HorseHudMode.Riding);
        _hears = true;
        teller.Hears(HorseHudMode.Riding);
        teller.Hears(HorseHudMode.Riding);
        Assert.Equal(3, _told.Count);
    }

    [Fact]
    public void TheServerKeepsItForEachPlayerAndTakesNothingElse()
    {
        var (one, other) = (new EntityId(910_001), new EntityId(910_002));
        try
        {
            Assert.Equal(FlightFeel.Full, FlightFeels.Of(one));
            FlightFeels.Hear(one, nameof(FlightFeel.Calm));
            foreach (var nonsense in new[] { "", "7", "-1", "calm down", "Full, Off, 9" }) FlightFeels.Hear(one, nonsense);
            Assert.Equal((FlightFeel.Calm, FlightFeel.Full), (FlightFeels.Of(one), FlightFeels.Of(other)));
            FlightFeels.Forget(one);
            Assert.Equal(FlightFeel.Full, FlightFeels.Of(one));
        }
        finally { FlightFeels.Forget(one); }
    }

    [Fact]
    public void EveryChoiceComesThroughAsItWasSent()
    {
        var player = new EntityId(910_003);
        try
        {
            foreach (var feel in Enum.GetValues<FlightFeel>())
            {
                FlightFeels.Hear(player, feel.ToString());
                Assert.Equal(feel, FlightFeels.Of(player));
            }
        }
        finally { FlightFeels.Forget(player); }
    }
}
