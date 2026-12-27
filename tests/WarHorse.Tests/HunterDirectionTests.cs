// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Which way the snow leopard's tracks lie (src/Wild/Hunter/HunterWay.cs): where one can walk along them, and by dice among the ways that are as good.</summary>
public sealed class HunterDirectionTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    /// <summary>Questions in one step.</summary>
    private const int Most = 8;
    private static readonly WorldPosition Home = new(1000, 50, 2000);

    private readonly IDisposable _lives = Mounts.With(WildCat.Key, WildCat.Text());
    private readonly FakeWild _wild = new();
    private double _took;

    public void Dispose() => _lives.Dispose();

    private static WildLife Cat => HerdPlan.Of(5, new(2, 2, "leopard")).Life;
    private static HunterLife Life => Cat.Hunts!;
    private static IReadOnlyList<Print> Dice(ulong seed) => HunterTracks.Line(Life, Flat.Of(Home), seed, 1);

    /// <summary>A land so high, over the home, so many metres east and north of it.</summary>
    private void Land(Func<double, double, double> height)
    {
        double Y(double x, double z) => Home.Y + height(x - Home.X, z - Home.Z);
        _wild.World.GroundAt = above => Y(above.X, above.Z) is var y && y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        _wild.Land = at => (Probe.Yes, new(at.X, Y(at.X, at.Z), at.Z), true);
    }

    private (IReadOnlyList<Print> Line, HunterWay Way) Chosen(ulong seed, Action<double>? each = null)
    {
        var way = new HunterWay(Life, Cat, Home, seed, 1);
        for (_took = Dt; ; _took += Dt)
        {
            each?.Invoke(_took);
            var looks = _wild.Looks;
            var line = way.Looks(_wild, Most, Dt);
            // One of them may be asked twice, and a third time from the sky.
            Assert.InRange(_wild.Looks - looks, 0, 2 * Most);
            if (line is not null) return (line, way);
            Assert.True(_took < 7, "it never makes up its mind");
        }
    }

    private static (double East, double North) Of(Flat at) => (at.X - Home.X, at.Z - Home.Z);

    [Fact]
    public void OnOpenGroundItIsTheLineOfTheDice()
    {
        Land((x, z) => 0.2 * x + Math.Sin(z / 7));
        for (ulong seed = 0; seed < 20; seed++)
        {
            Assert.Equal(Dice(seed), Chosen(seed).Line);
            Assert.InRange(_took, 0, 0.5);
        }
    }

    /// <summary>A wall of 15 m 20 m to the east, as a step up and as a step down. The line keeps to this side of it, with its end too, and not always the same way.</summary>
    [Theory]
    [InlineData(15), InlineData(-15)]
    public void ItGoesOverNoWallAndEndsBesideNone(double there)
    {
        Land((x, _) => x < 20 ? 0 : there);
        List<double> ways = [];
        var turned = 0;
        for (ulong seed = 0; seed < 40; seed++)
        {
            var (line, way) = Chosen(seed);
            Assert.All(line, print => Assert.True(Of(print.At).East < 20, $"{seed}: {way.Says}"));
            Assert.True(Of(line[^1].At).East < 20 - 4, $"{seed}: {way.Says}");
            Assert.Contains("0 walls or drops", way.Says, StringComparison.Ordinal);
            ways.Add(Flat.Of(Home).Toward(line[^1].At));
            if (!line.SequenceEqual(Dice(seed))) turned++;
        }
        // Where the dice's own line was good it is that one: about half the land is.
        Assert.InRange(turned, 8, 32);
        Assert.InRange(ways.Select(yaw => Math.Round(yaw / 10)).Distinct().Count(), 12, 40);
    }

    /// <summary>Everywhere it is steeper than a hunt can be, and up and down the slope nobody walks. There are tracks all the same: along the slope, where the least is in the way.</summary>
    [Fact]
    public void WhereNoWayIsGoodItIsTheLeastBadOne()
    {
        Land((x, _) => 1.3 * x);
        for (ulong seed = 0; seed < 20; seed++)
        {
            var (line, way) = Chosen(seed);
            Assert.Equal(Dice(seed).Count, line.Count);
            double Climbs(IReadOnlyList<Print> prints) => Math.Abs(Of(prints[0].At).East - Of(prints[^1].At).East);
            Assert.True(Climbs(line) < 25, $"{seed}: {Climbs(line):0} m, {way.Says}");
        }
    }

    /// <summary>The land is still loading as somebody comes near. It waits for that; what never loads doesn't keep anybody from the hunt.</summary>
    [Fact]
    public void ItWaitsForLandThatLoadsAndNotForEver()
    {
        Land((x, _) => x < 20 ? 0 : 15);
        var seed = Enumerable.Range(0, 100).Select(i => (ulong)i).First(i => Of(Dice(i)[^1].At).East > 22);
        _wild.Unloaded = _ => true;
        _wild.Loads = _ => true;
        var (line, way) = Chosen(seed);
        Assert.Equal(Dice(seed), line);
        Assert.InRange(_took, 3, 6.1);
        Assert.Contains("isn't loaded", way.Says, StringComparison.Ordinal);
        // Half a second later it is there.
        var loads = true;
        _wild.Unloaded = _ => loads;
        _wild.Loads = _ => loads;
        (line, _) = Chosen(seed, t => loads = t < 0.5);
        Assert.InRange(_took, 0.5, 2);
        Assert.All(line, print => Assert.True(Of(print.At).East < 20));
        // Only the west is there: a way that is known to be good is taken before one nobody knows.
        _wild.Unloaded = at => at.X > Home.X + 15;
        _wild.Loads = at => at.X > Home.X + 15;
        (line, _) = Chosen(seed);
        Assert.All(line, print => Assert.True(Of(print.At).East < 15));
    }

    /// <summary>A valley full of shroud beside its home: nobody is led into it, neither halfway nor at the end. Where the dice's own line keeps out of it, it is that one.</summary>
    [Fact]
    public void ItLeadsNobodyIntoTheShroud()
    {
        Land((_, _) => 0);
        _wild.Fog = at => Of(at).East > 5 ? Probe.Yes : Probe.No;
        bool Leads(IReadOnlyList<Print> line) => Of(line[^1].At).East > 5 || Of(line[line.Count / 2].At).East > 5;
        var turned = 0;
        for (ulong seed = 0; seed < 40; seed++)
        {
            var (line, way) = Chosen(seed);
            Assert.False(Leads(line), $"{seed}: {way.Says}");
            Assert.DoesNotContain("shroud", way.Says, StringComparison.Ordinal);
            Assert.Equal(Leads(Dice(seed)), !line.SequenceEqual(Dice(seed)));
            if (Leads(Dice(seed))) turned++;
        }
        Assert.InRange(turned, 10, 35);
    }

    /// <summary>Shroud all round: the line is the one it would be without, and the log says so. Shroud that nobody can say anything about holds nobody up for long.</summary>
    [Fact]
    public void WhereAllIsShroudItIsTheBestLineAllTheSame()
    {
        Land((x, _) => x < 20 ? 0 : 15);
        for (ulong seed = 0; seed < 20; seed++)
        {
            _wild.Fog = _ => Probe.No;
            var without = Chosen(seed).Line;
            _wild.Fog = _ => Probe.Yes;
            var (line, way) = Chosen(seed);
            Assert.Equal(without, line);
            Assert.Contains("in the shroud", way.Says, StringComparison.Ordinal);
        }
        _wild.Fog = _ => Probe.Later;
        Assert.NotEmpty(Chosen(1).Line);
        Assert.InRange(_took, 3, 6.1);
        // A moment later it is known.
        _wild.Fog = at => _took < 0.5 ? Probe.Later : Of(at).East > 0 ? Probe.Yes : Probe.No;
        Assert.All(Enumerable.Range(0, 10), seed => Assert.True(Of(Chosen((ulong)seed).Line[^1].At).East <= 0));
    }

    /// <summary>A lake on one side: no line ends in it.</summary>
    [Fact]
    public void ItNeverEndsInTheWater()
    {
        _wild.World.Water = at => at.Z > Home.Z + 5;
        Land((_, _) => 0);
        for (ulong seed = 0; seed < 20; seed++) Assert.True(Of(Chosen(seed).Line[^1].At).North < 5);
    }
}
