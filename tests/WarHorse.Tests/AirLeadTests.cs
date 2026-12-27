// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

// /horse lean: the rider's own game draws the lean before the server's comes.
public sealed partial class ToldFlightTests
{
    private const PlayerInputButtons Boost = PlayerInputButtons.Sprint;
    private AirLead Now => _sky.Leads.Count == 0 ? AirLead.Off : _sky.Leads[^1].Lead;
    private static AirLeadLimits Most => AirLooksTests.Pegasus.LeadLimits;

    /// <summary>Turns, a boost, a roll, a stand in the air and a landing.</summary>
    private void About()
    {
        Go(1, 1, 1);
        Go(1, 1, -1, Boost);
        Go(2, 1);
        Rolls();
        Go(1.5, 1);
        Go(3, -1, 1, Boost);
        Go(0.1, hold: PlayerInputButtons.Sneak);
        Go(25, until: () => !Ride.Up);
    }
    private void Rolls()
    {
        Go(0.1, 1, 1);
        Go(0.05, 1);
        Go(0.1, 1, 1);
    }

    /// <summary>How it feels without is what was accepted: nobody's game is told anything until somebody asks for it.</summary>
    [Fact]
    public void ItLeansAheadForNobodyWhoDidntAsk()
    {
        Up(40);
        About();
        Assert.False(Ride.Up);
        Assert.Contains(_sky.Pictures, p => p.Look == AirLook.RollRight);
        Assert.Empty(_sky.Leads);
        Assert.False(Ride.Flight!.Leads);
    }

    /// <summary>It is a picture on one screen: every order of the flight is the same with it.</summary>
    [Fact]
    public void ItChangesNothingInTheFlight()
    {
        using var other = new ToldFlightTests();
        foreach (var flight in new[] { this, other })
        {
            flight.Up(40);
            if (flight == other) Assert.True(flight.Lean().Ok);
            flight.About();
        }
        Assert.NotEmpty(other._sky.Leads);
        Assert.Equal(_sky.Orders, other._sky.Orders);
        Assert.Equal(_sky.Pictures, other._sky.Pictures);
    }

    [Fact]
    public void TheCommandSwitchesItInFlightAndSaysSo()
    {
        Up(60);
        var (first, look) = (Lean(), _sky.Pictures[^1].Look);
        Assert.Equal((true, "admin/lean-on"), (first.Ok, first.Key));
        Go(_dt, 1);
        Assert.Equal(new AirLead(15, 8, AirLooksTests.Pegasus.Of(look).Bank, Most), Now);
        Go(1, 1);
        Assert.Equal("admin/lean-off", Lean().Key);
        Assert.Equal(AirLead.Off, Now);
        var told = _sky.Leads.Count;
        Go(1, 1, 1);
        Assert.Equal(told, _sky.Leads.Count);
        Assert.Equal("admin/lean-on", Lean().Key);
        Assert.Equal((1, 2), (Said("it leans as the server says"), Said("it leans ahead on its rider's screen")));
    }

    /// <summary>What its rider steers is led, as far as the look goes; what it does by itself never is, and it is off before the first order of a roll.</summary>
    [Fact]
    public void OnlyWhatIsSteeredIsLed()
    {
        Up(60);
        Lean();
        Go(1.5, 1);
        Assert.Equal(new AirLead(15, 8, 44, Most), Now);
        Go(3, 1, hold: Boost);
        Assert.Equal(new AirLead(15, 8, 28, Most), Now);
        Go(2, 1);
        var from = _sky.Pictures.Count;
        Rolls();
        Assert.Equal(AirLead.Off, Now);
        var rolls = from + _sky.Pictures.Skip(from).TakeWhile(p => p.Look != AirLook.RollRight).Count();
        Assert.True(_sky.Leads[^1].Orders <= rolls, $"told before order {_sky.Leads[^1].Orders}, rolls from {rolls}");
        Go(2, 1);
        Assert.Equal(new AirLead(15, 8, 44, Most), Now);
        // It stands with its nose up, wherever its rider looks.
        Go(4, -1, hold: Boost);
        Assert.Equal(new AirLead(15, 0, 9, Most), Now);
        Go(0.1, hold: PlayerInputButtons.Sneak);
        Go(30, until: () => Ride.Flight!.Part == FlightPart.SetsDown);
        Go(_dt);
        Assert.Equal(AirLead.Off, Now);
        Go(5, until: () => !Ride.Up);
        Assert.False(Ride.Up);
        // It stays switched on for the next flight of this ride, and the take-off is its own.
        var told = _sky.Leads.Count;
        Go(1, hold: PlayerInputButtons.Jump);
        Assert.True(Ride.Up);
        Assert.Equal(told, _sky.Leads.Count);
        Go(3, 1);
        Assert.False(Now.IsOff);
        // Told when it changes, not in every step.
        Assert.InRange(_sky.Leads.Count, 8, 60);
    }

    [Fact]
    public void WhoeverGetsOffStartsWithoutIt()
    {
        Up(40);
        Lean();
        Assert.True(Ride.Flight!.Leads);
        Go(0.1, hold: PlayerInputButtons.Sneak);
        Go(30, until: () => !Ride.Up);
        Go(1);
        Go(0.1, hold: PlayerInputButtons.Sneak);
        Go(0.5);
        Assert.Equal((false, "admin/lean-none"), (Lean().Ok, Lean().Key));
    }

    /// <summary>A Kiln that doesn't have it says so, and the flight goes on as it was.</summary>
    [Fact]
    public void WithoutItInKilnNothingBreaks()
    {
        Up(40);
        _sky.LeadsNot = "Could not load type 'Kiln.FlightLead'";
        var answer = Lean();
        Assert.Equal((false, "admin/lean-cant"), (answer.Ok, answer.Key));
        Assert.False(Ride.Flight!.Leads);
        Go(2, 1, 1);
        Assert.True(Ride.Up);
        Assert.Equal(1, Said("it can't lean ahead"));
    }

    [Fact]
    public void EveryLookHasItsLead()
    {
        var looks = AirLooksTests.Pegasus;
        foreach (var look in looks.All)
        {
            var lead = AirLead.Of(looks, look);
            Assert.True(lead.IsOff ? lead == AirLead.Off : lead.MostBank is > 5 and <= 45 && lead.Bank is > 0 and <= 90, $"{look}: {lead}");
        }
        Assert.InRange(looks.LeadLimits.MostClimb, 30, 45);
        Assert.InRange(looks.LeadLimits.MostDive, 60, 80);
        foreach (var own in new[] { AirLook.TakeOff, AirLook.LeapFly, AirLook.RollLeft, AirLook.RollRight, AirLook.Landing, AirLook.TouchDownRun, AirLook.Crash, AirLook.WaterIn, AirLook.WaterOff })
            Assert.True(AirLead.Of(looks, own).IsOff, $"{own}");
    }
}

/// <summary>The same numbers for Kiln itself.</summary>
public sealed class LiveAirLeadTests
{
    /// <summary>Kiln refuses a lead with a number it can't draw, before it looks whose ride it is.</summary>
    [Fact]
    public void KilnTakesTheLeadOfEveryLook()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var looks = AirLooksTests.Pegasus;
        foreach (var look in looks.All)
        {
            var ours = AirLead.Of(looks, look);
            var lead = LiveAirLead.Of(ours);
            Assert.Equal(ours.IsOff, lead.IsOff);
            Assert.Equal(((float)ours.Bank, (float)ours.Nose, 0f), (lead.Bank, lead.Nose, lead.Turn));
            kiln.As(mod, () => LiveAirLead.Set(default, ours));
            if (lead.IsOff) continue;
            Assert.Equal(((float)ours.MostBank, looks.Pivot), (lead.MostBank, lead.Pivot));
            Assert.Throws<ArgumentOutOfRangeException>(() => kiln.As(mod, () => { _ = RideSeats.SetFlightLead(default, lead with { MostDive = 91 }); }));
        }
    }
}
