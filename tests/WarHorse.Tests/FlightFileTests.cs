// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How an animal flies comes from its file (parts.flies.wings): a number that would break the flight leaves it out and says where, and what it has no clips for, it can't.</summary>
public sealed class FlightFileTests
{
    /// <summary>The pegasus's file with something under parts.flies changed, and under rider.</summary>
    private static string Changed(Action<JsonObject> change, Action<JsonObject>? rider = null)
    {
        var file = JsonNode.Parse(Mounts.Files()["pegasus"])!;
        change(file["parts"]!["flies"]!.AsObject());
        rider?.Invoke(file["rider"]!.AsObject());
        return file.ToJsonString();
    }

    /// <summary>A pegasus that hasn't got the clips for these looks, until the answer is disposed of.</summary>
    internal static IDisposable Without(params string[] looks)
    {
        var lives = Mounts.With("pegasus", Changed(flies =>
        {
            foreach (var look in looks) flies["looks"]!["roles"]![look] = false;
        }, rider => rider.Remove("bare_air"))); // the leans of seats it hasn't
        if (Mounts.Faults.Count == 0) return lives;
        var faults = string.Join("; ", Mounts.Faults);
        lives.Dispose();
        throw new InvalidOperationException(faults);
    }

    private static void Refused(Action<JsonNode> change, string place)
    {
        using var broken = Mounts.With("pegasus", Changed(flies => change(flies["wings"]!)));
        Assert.Contains(place, Assert.Single(Mounts.Faults));
        Assert.Null(Mounts.Find("pegasus"));
    }

    [Theory]
    [InlineData("speed", "glide", "5")]
    [InlineData("speed", "fastest", "10")]
    [InlineData("speed", "dive_held", "[49.5, 36]")]
    [InlineData("up", "carries", "[[0, -10], [0, 5]]")]
    [InlineData("turn", "rates", "[]")]
    [InlineData("turn", "held_rates", "[[0, 0]]")]
    [InlineData("boost", "speed", "60")]
    [InlineData("water", "takes_at", "0")]
    [InlineData("toll", "normal", "false")]
    public void ANumberThatWouldBreakTheFlightIsRefused(string part, string name, string says) =>
        Refused(wings => wings[part]![name] = JsonNode.Parse(says), $"flies.wings.{part}.{name}");

    [Fact]
    public void WhatIsMissingOrMisspeltIsNamed()
    {
        Refused(wings => wings["roll"]!.AsObject().Remove("seconds"), "flies.wings.roll.seconds is missing");
        Refused(wings => wings["toll"]!["normal"]!["beet"] = 1, "flies.wings.toll.normal.beet");
    }

    // ------------------------------------------------------------------------------------------------ what it has no clips for

    [Fact]
    public void OneThatCantStandInTheAirBrakesToItsSlowestGlide()
    {
        using var heavy = Without("hover", "hover_off", "rein_in", "brake");
        var air = new Air(30).Fly(8, -1, sprint: true);
        Assert.InRange(air.Last.Speed, Air.Its.Slowest - 0.5, Air.Its.Slowest + 1.5);
        air.Fly(3, -1, sprint: true, lands: true);
        Assert.True(air.Last.Speed > Air.Its.Slowest - 0.5, $"{air.Last.Speed:0.0} m/s");
    }

    [Fact]
    public void OneWithoutABoostGetsNothingFromSprint()
    {
        var pegasus = new Air(14).Fly(3, 1, sprint: true);
        using var slow = Without("flap_hard", "harder", "easier");
        var (asks, glides) = (new Air(14).Fly(3, 1, sprint: true), new Air(14).Fly(3, 1));
        Assert.True(pegasus.Last.Speed > asks.Last.Speed + 5, $"{pegasus.Last.Speed:0.0} {asks.Last.Speed:0.0}");
        Assert.Equal(glides.Last.Speed, asks.Last.Speed, 0.01);
        Assert.DoesNotContain(asks.Rows, r => r.Powers || r.Boosts);
    }

    [Fact]
    public void OneWithoutAStrongBeatOrARollHasNothingOnThoseKeys()
    {
        using var stiff = Without("surge_up", "surge_again", "roll_left", "roll_right");
        var (asks, glides) = (new Air(30).Fly(2, beat: true, beating: true, roll: 1), new Air(30).Fly(2));
        Assert.DoesNotContain(asks.Rows, r => r.Beat || r.Roll != 0);
        Assert.Null(asks.Wings.NoRoll);
        Assert.Equal(glides.Last.Y, asks.Last.Y, 0.01);
        Assert.Equal(glides.Wind.Share, asks.Wind.Share, 0.001);
    }
}
