// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a fox finds to hide in around its home (src/Wild/Thief/ThiefDen.cs), on good ground and on bad.</summary>
public sealed class ThiefDenTests : IDisposable
{
    private readonly IDisposable _lives = Mounts.With("fox", Mounts.Files()["fox"]!);
    private static readonly WorldPosition Home = new(1000, 0, 1000);

    public void Dispose() => _lives.Dispose();

    private static ThiefLife Life => HerdPlan.Of(5, new(2, 2, "fox")).Life.Steals!;

    private static ThiefDen Looks(Func<WorldPosition, (Probe, WorldPosition)> ground, ulong seed, out int steps)
    {
        var den = new ThiefDen(Life, new FakeSand { GroundAt = ground }, Life.ThicketOf("fox-red"), Home, seed);
        for (steps = 0; !den.Done && steps < 10_000; steps++) den.Looks();
        return den;
    }

    [Fact]
    public void OnGoodGroundItHasAllOfThemAtOnce()
    {
        var den = Looks(above => (Probe.Yes, above with { Y = 0 }), 7, out var steps);
        Assert.Equal(Life.Places, den.Places.Count);
        // The way there takes three steps or so.
        Assert.InRange(steps, Life.Places, Life.Places * 15);
        Assert.All(den.Places, place => Assert.True(Vector3.Transform(Vector3.UnitY, place.Turn).Y > 0.9999f));
        Assert.All(den.Places, place => Assert.InRange(Flat.Of(place.At).To(Flat.Of(Home)), Life.Ring.Least - 0.1, Life.Ring.Most + 0.1));
    }

    /// <summary>After thirty spots it went away, though there was room at the next ones.</summary>
    [Fact]
    public void OnBadGroundItLooksOnUntilItHasEnoughForTheGame()
    {
        var asked = 0;
        var den = Looks(above => ++asked <= 40 ? (Probe.No, default) : (Probe.Yes, above with { Y = 0 }), 7, out _);
        Assert.Equal(Life.Fewest, den.Places.Count);
        Assert.Contains("no way there 40", den.Seen);
    }

    /// <summary>The land around its home is still loading as it begins to look. That was taken for land without a way, and with it the square had no fox for as long as the server ran.</summary>
    [Fact]
    public void WhatIsStillLoadingIsWaitedFor()
    {
        var loading = true;
        // Asked without waiting, the game says that there is no ground.
        var game = new FakeSand { Loads = _ => loading };
        game.GroundAt = above => loading ? (Probe.No, default) : (Probe.Yes, above with { Y = 0 });
        var den = new ThiefDen(Life, game, Life.ThicketOf("fox-red"), Home, 7);
        for (var i = 0; i < 40; i++) den.Looks();
        loading = false;
        for (var i = 0; i < 1000 && !den.Done; i++) den.Looks();
        Assert.Equal(Life.Places, den.Places.Count);
        Assert.DoesNotContain("no way there", den.Seen);
    }

    [Fact]
    public void WhereThereIsNothingItSaysWhy()
    {
        var den = Looks(_ => (Probe.No, default), 7, out var steps);
        Assert.Empty(den.Places);
        Assert.InRange(steps, 1, 100);
        Assert.Equal("0 of 80; no way there 80", den.Seen);
    }

    /// <summary>A land as high everywhere as the test says.</summary>
    private static ThiefDen On(Func<double, double, double> height, ulong seed) =>
        Looks(above => (Probe.Yes, above with { Y = height(above.X - Home.X, above.Z - Home.Z) }), seed, out _);

    /// <summary>In the hills: over it as well as under it, along the slope, and the thicket leans with the ground.</summary>
    [Theory]
    [InlineData(8)]
    [InlineData(15)]
    [InlineData(22)]
    public void OnASlopeItHidesOverItAndUnderIt(double degrees)
    {
        var rises = Math.Tan(degrees * Math.PI / 180);
        List<Hideout> all = [];
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var den = On((x, _) => x * rises, seed);
            Assert.True(den.Places.Count >= Life.Fewest, den.Seen);
            all.AddRange(den.Places);
        }
        Assert.Contains(all, place => place.At.Y > 20 * rises);
        Assert.Contains(all, place => place.At.Y < -20 * rises);
        Assert.All(all, place =>
        {
            Assert.Equal((place.At.X - Home.X) * rises, place.At.Y, 3);
            // The slope goes up to the east: the thing's own up leans to the west by as much, and the way it looks is nearly level.
            var up = Vector3.Transform(Vector3.UnitY, place.Turn);
            Assert.InRange(Math.Abs(Vector3.Dot(up, Vector3.Normalize(new((float)-rises, 1, 0)))), 0.999f, 1.001f);
            var looks = Vector3.Transform(Vector3.UnitZ, place.Turn);
            Assert.InRange(Math.Abs(looks.Y), 0, Life.Level / Life.Room + 0.01);
            // And it is that way round from above.
            Assert.InRange(Math.Abs(Handling.Off(Math.Atan2(looks.X, looks.Z) * 180 / Math.PI, place.Yaw)), 0, 6);
        });
    }

    [Fact]
    public void WhereNothingCouldStandThereIsNone()
    {
        Assert.Empty(On((x, _) => x * Math.Tan(33 * Math.PI / 180), 7).Places);
        // Steps like a staircase, each a metre and a half high and four metres long: one can walk up there, and no thicket stands on them.
        Assert.Empty(On((x, _) => Math.Floor(x / 4) * 1.5, 7).Places);
    }

    /// <summary>A ledge all round with a drop of 12 m before it, and a table high over it: level ground, and nobody gets there on foot.</summary>
    [Theory]
    [InlineData(-12)]
    [InlineData(12)]
    public void BehindACliffItNeverHides(double there)
    {
        var den = On((x, z) => Math.Sqrt(x * x + z * z) < 14 ? 0 : there, 7);
        Assert.Empty(den.Places);
        Assert.Equal("0 of 80; no way there 80", den.Seen);
        // Only on one side: it hides on the other.
        den = On((x, _) => x < 10 ? 0 : there, 7);
        Assert.InRange(den.Places.Count, Life.Fewest, Life.Places);
        Assert.All(den.Places, place => Assert.True(place.At.X < Home.X + 10));
    }

    /// <summary>On the granite of the summits nearly every way of 25 to 40 m ends before a cliff, and of six homes of a white fox one had no hiding place and two had one (end lab of 12-25, all-18): what lies before the cliff
    /// is as good.</summary>
    [Fact]
    public void OnATableWithACliffAllRoundItHidesOnTheTable()
    {
        const double edge = 25;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var den = On((x, z) => Math.Sqrt(x * x + z * z) < edge ? 0 : -12, seed);
            Assert.True(den.Places.Count >= Life.Fewest, $"{seed}: {den.Seen}");
            // On the table with all of the thicket, and with room for the leap.
            Assert.All(den.Places, place => Assert.True(place.At.Y == 0 && Flat.Of(place.At).To(Flat.Of(Home)) <= edge - Life.Room, $"{seed}: {place.At}"));
        }
    }

    /// <summary>A lake on one side, and an island in it: one would have to swim there.</summary>
    [Fact]
    public void OverDeepWaterItNeverHides()
    {
        var den = new ThiefDen(Life, new FakeSand { WaterAt = at => at.X - Home.X is > 8 and < 20 }, Life.ThicketOf("fox-red"), Home, 7);
        while (!den.Done) den.Looks();
        Assert.InRange(den.Places.Count, Life.Fewest, Life.Places);
        Assert.All(den.Places, place => Assert.True(place.At.X < Home.X + 8));
    }

    [Fact]
    public void WhereTheGroundIsNotThereYetItWaitsForIt()
    {
        // Each piece of it is there the second time it is asked for.
        HashSet<(double, double)> there = [];
        var den = Looks(above => there.Add((above.X, above.Z)) ? (Probe.Later, default) : (Probe.Yes, above with { Y = 0 }), 7, out _);
        Assert.Equal(Life.Places, den.Places.Count);
    }
}
