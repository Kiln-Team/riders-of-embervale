// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>The way of a wild animal's round with somebody on its back (src/Wild/RunWay.cs), on ground made up for each test.</summary>
public sealed class RunWayTests : IDisposable
{
    private const double Step = 1.0 / 30;

    private readonly IDisposable _lives = WildCat.Lives();
    /// <summary>What can't be walked on, and how high the ground is.</summary>
    private Func<Flat, bool> _blocked = _ => false;
    private Func<Flat, double> _height = _ => 0;
    /// <summary>The game has no time for questions.</summary>
    private bool _later;

    public void Dispose() => _lives.Dispose();

    private static RunLife Run => WildCat.Life.Runs!;
    private static Reins Reins => Mounts.Find(WildCat.Key)!.Reins;

    private RunWay Way(double yaw = 0) => new(Run, Reins, yaw, Ground);

    private Probe Ground(Flat from, double y, Flat to, out double there)
    {
        there = _height(to);
        if (_later) return Probe.Later;
        return _blocked(to) || Math.Abs(there - y) > 1.5 ? Probe.No : Probe.Yes;
    }

    private record struct Point(Flat At, RunStep Now, double Gone, double Turned);

    /// <summary>It goes by what it is told for so many seconds; the body does exactly that.</summary>
    private List<Point> Goes(RunWay way, double seconds, Flat start = default, double? brakes = null)
    {
        var all = new List<Point>();
        var (at, gone, turned) = (start, 0.0, 0.0);
        for (var t = 0.0; t < seconds; t += Step)
        {
            var now = way.Step(Step, at, _height(at), brakes);
            at = at.Along(now.Yaw - now.Turn * Step / 2, now.Speed * Step);
            (gone, turned) = (gone + now.Speed * Step, turned + now.Turn * Step);
            all.Add(new(at, now, gone, turned));
        }
        return all;
    }

    [Fact]
    public void ItsRoundClosesAfterItsMetresAndGoesToTheLeft()
    {
        var all = Goes(Way(), 14);
        var round = all.First(point => point.Gone >= Run.Round);
        Assert.InRange(round.At.To(default), 0, 1);
        Assert.InRange(round.Turned, -362, -358);
        Assert.All(all, point => Assert.InRange(point.Now.Turn, -Reins.TurnRate(0), 0));
        // It begins the way it faced, and its first metres take it to its left.
        Assert.True(all[30].At.Z > 0 && all[30].At.X < 0, $"{all[30].At}");
        // And the graph is told that it is in a turn.
        Assert.Equal(-360 / Run.Round * Run.Speed / Reins.TurnRate(Run.Speed), all[^1].Now.Bend, 0.02);
        Assert.InRange(all[^1].Now.Bend, -0.9, -0.4);
    }

    [Fact]
    public void ItSpeedsUpSoftlyAndNeverGoesFasterThanSheIsTold()
    {
        var all = Goes(Way(), 14);
        Assert.InRange(all.Max(point => point.Now.Speed), Run.Speed - 0.01, Run.Speed);
        Soft(all, Run.Push);
    }

    private static void Soft(List<Point> all, double most)
    {
        for (var i = 1; i < all.Count; i++)
        {
            Assert.InRange(all[i].Now.Speed - all[i - 1].Now.Speed, -most * Step - 1e-9, most * Step + 1e-9);
            Assert.InRange(Math.Abs(Handling.Off(all[i].Now.Yaw, all[i - 1].Now.Yaw)), 0, Reins.TurnRate(0) * Step + 1e-9);
        }
    }

    /// <summary>A wall across the far side of its round: it stays on this side of it, and goes on.</summary>
    [Fact]
    public void ItGoesRoundAWall()
    {
        _blocked = to => to.X < -12;
        var all = Goes(Way(), 20);
        Assert.All(all, point => Assert.True(point.At.X > -12, $"into the wall at {point.At}"));
        Assert.True(all[^1].Gone > 80, $"only {all[^1].Gone} m");
        Assert.All(all, point => Assert.InRange(point.Now.Turn, -Reins.TurnRate(0), 0));
        Soft(all, WildNumbers.BrakesAtOnce);
    }

    [Fact]
    public void ItNeverGoesIntoALake()
    {
        var lake = new Flat(-22, 6);
        _blocked = to => to.To(lake) < 8;
        var all = Goes(Way(), 20);
        Assert.All(all, point => Assert.True(point.At.To(lake) > 7.5, $"in the water at {point.At}"));
        Assert.True(all[^1].Gone > 80, $"only {all[^1].Gone} m");
        Soft(all, WildNumbers.BrakesAtOnce);
    }

    /// <summary>A yard with no room for its round: it turns as sharp as it has to, and stays in it.</summary>
    [Fact]
    public void InASmallPlaceItBendsMoreSharply()
    {
        _blocked = to => Math.Abs(to.X) > 9 || Math.Abs(to.Z) > 9;
        var all = Goes(Way(), 20);
        Assert.All(all, point => Assert.True(Math.Abs(point.At.X) < 9 && Math.Abs(point.At.Z) < 9, $"out of the yard at {point.At}"));
        Assert.True(all[^1].Gone > 40, $"only {all[^1].Gone} m");
    }

    [Fact]
    public void WhereThereIsNoWayItStandsAndSaysSo()
    {
        _blocked = to => to.To(default) > 0.5;
        var way = Way();
        var all = Goes(way, 6);
        Assert.True(way.Lost);
        Assert.All(all, point => Assert.True(point.Now.Speed == 0 && point.At == default));
    }

    /// <summary>A moment without an answer about the ground: it goes on as far as it has seen. A long one: it comes to a stand within that.</summary>
    [Fact]
    public void WithoutAnAnswerItGoesOnOnlyAsFarAsItHasSeen()
    {
        var way = Way();
        var at = Goes(way, 4)[^1].At;
        _later = true;
        var meanwhile = Goes(way, 0.5, at);
        Assert.Equal(Run.Speed, meanwhile[^1].Now.Speed, 0.01);
        var after = Goes(way, 5, meanwhile[^1].At);
        Assert.Equal(0, way.Speed);
        Assert.False(way.Lost);
        var seen = Run.Speed * Run.Speed / (2 * Run.Brakes) + RunNumbers.LooksOn * Run.Speed + RunNumbers.Margin + 2 * RunNumbers.LookEvery;
        Assert.True(meanwhile[^1].Gone + after[^1].Gone < seen, $"{meanwhile[^1].Gone + after[^1].Gone:0.0} m blind, and saw {seen:0.0}");
    }

    [Fact]
    public void ItBrakesToAStandAlongItsRound()
    {
        var way = Way();
        var running = Goes(way, 4);
        var braking = Goes(way, 4, running[^1].At, Run.Brakes);
        Assert.Equal(0, way.Speed);
        Soft(braking, Run.Brakes);
        Assert.InRange(braking[^1].Gone, 8, 12);
        Assert.All(braking, point => Assert.True(point.Now.Turn <= 0));
    }

    [Fact]
    public void ItLeapsOnlyWhereItComesDownAsHighAsItTookOff()
    {
        var way = Way();
        var at = Goes(way, 4)[^1].At;
        var far = at.Along(way.Yaw, 12);
        Assert.True(way.Leaps(at, 0, 3, Run.Far));
        // A step down, deeper than a leap comes down on.
        _height = to => to.To(far) < 6 ? -1.2 : 0;
        Assert.False(way.Leaps(at, 0, 3, Run.Far));
        // Water on the way.
        _height = _ => 0;
        var water = at.Along(way.Yaw - 10, 6);
        _blocked = to => to.To(water) < 2.5;
        Assert.False(way.Leaps(at, 0, 3, Run.Far));
    }
}
