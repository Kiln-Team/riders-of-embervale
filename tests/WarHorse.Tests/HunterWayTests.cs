// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The hunting animal's way to somebody where that isn't free: a rock or a wall between, things that hold it and that it can't see, and hillsides. It never walks on the spot: it gets round, or breaks off
/// and comes from another side.</summary>
public sealed class HunterWayTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private readonly IDisposable _lives = WildCat.Lives();
    private readonly FakeProwl _game = new();
    private readonly HunterMind _cat;
    private WildVisitor _who = new(new EntityId(500), 5, default, Looks: Vector3.UnitZ, Faces: 0);
    private readonly List<Prowl> _phases = [];
    /// <summary>Where nothing gets in; seen by its look ahead (rock), or not (a tree).</summary>
    private Func<Flat, bool> _rock = static _ => false, _tree = static _ => false;
    private WildStep? _last;
    private double _clock, _spot, _longest;
    private Flat _spotAt;

    public HunterWayTests()
    {
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, HorseGifts.Average, WildCat.Coat));
        var walk = new WildWalk(mind.Mount);
        _cat = new HunterMind(Life, mind, () => walk, _game);
        _game.GroundAt = above => _rock(Flat.Of(above)) ? (Probe.No, default) : (Probe.Yes, above with { Y = _game.Height(Flat.Of(above)) });
        _game.Between = (from, to) =>
        {
            var (here, there) = (Flat.Of(from), Flat.Of(to));
            for (var far = 0.0; far < here.To(there); far += 0.1)
                if (_rock(here.Along(here.Toward(there), far)))
                    return Probe.No;
            return Probe.Yes;
        };
    }

    public void Dispose() => _lives.Dispose();

    private static HunterLife Life => WildCat.Life.Hunts!;

    private double Far => Flat.Of(_game.At).To(Flat.Of(_who.At));

    private WorldPosition On(double x, double z) => new(x, _game.Height(new(x, z)), z);

    private void Begins(double behind)
    {
        (_game.At, _who) = (On(0, -behind), _who with { At = On(0, 0) });
        _cat.Begins(5);
    }

    private void Step()
    {
        _game.Moves = SaddleTick.Moved(Dt);
        _last = _cat.Step(Dt, _game.At, _game.Yaw, [_who]);
        _clock += Dt;
        if (_last is { } step)
        {
            var to = Flat.Of(_game.At).Along(step.Way, step.Speed * _game.Moves);
            if (_rock(to) || _tree(to)) to = Flat.Of(_game.At);
            (_game.At, _game.Yaw) = (On(to.X, to.Z), step.Yaw);
            // How long its legs go while it stays where it is.
            if (step.Speed == 0 || _spotAt.To(to) > 0.5) (_spot, _spotAt) = (0, to);
            else _longest = Math.Max(_longest, _spot += Dt);
        }
        if (_phases.Count == 0 || _cat.Does != _phases[^1]) _phases.Add(_cat.Does);
    }

    private void Until(Func<bool> done, double within)
    {
        for (var i = 0; i < within / Dt && !done(); i++) Step();
        Assert.True(done(), $"not within {within} s: {string.Join(" ", _phases)}, {Far:0.0} m off at {_game.At.X:0.0} {_game.At.Z:0.0}, {_longest:0.0} s on the spot; {string.Join(" | ", _game.Noted.TakeLast(3))}");
    }

    private void Hunts(double within) => Until(() => _game.Harmed.Count > 0, within);

    /// <summary>A rock right between them, one it sees and one it only feels: it goes round that and leaps, without breaking off.</summary>
    [Theory]
    [InlineData(1.0, true, 0), InlineData(3.0, true, 0), InlineData(3.0, true, 0.7), InlineData(0.4, false, 0), InlineData(0.4, false, -0.3), InlineData(1.0, false, 0)]
    public void ItGetsRoundARock(double wide, bool seen, double aside)
    {
        var rock = new Flat(aside, -17);
        bool Is(Flat at) => rock.To(at) < wide;
        if (seen) _rock = Is;
        else _tree = Is;
        Begins(25);
        Hunts(45);
        Assert.InRange(_longest, 0, 1.3);
        Assert.DoesNotContain(Prowl.Rounds, _phases);
    }

    /// <summary>A long wall between them. It goes along that, or it breaks off in a bow; and it comes at them all the same.</summary>
    [Theory]
    [InlineData(5), InlineData(12), InlineData(25)]
    public void ItGetsRoundAWall(double half)
    {
        _rock = at => Math.Abs(at.X) < half && at.Z is > -17 and < -16;
        Begins(25);
        Hunts(120);
        Assert.InRange(_longest, 0, 1.3);
    }

    /// <summary>It came into the world in the middle of something it can't see, and only a run gets it out.</summary>
    [Fact]
    public void WhatHoldsItIsGivenUpAndItComesFromAnotherSide()
    {
        var held = new Flat(0, -29);
        _tree = at => at.To(held) is > 0.2 and < 3 && _cat.Does == Prowl.Creeps;
        Begins(29);
        Until(() => _cat.Does == Prowl.Rounds, 10);
        var (from, growls) = (Flat.Of(_who.At).Toward(Flat.Of(_game.At)), _game.Calls.Count);
        Assert.Single(_game.Noted);
        // Upright and in a bow round them, and never through them.
        List<double> fast = [];
        for (var i = 0; i < 20 / Dt && _cat.Does == Prowl.Rounds; i++)
        {
            Step();
            fast.Add(_last!.Value.Speed);
            Assert.InRange(Far, 12, 32);
        }
        Assert.InRange(fast.Max(), 3, 7);
        Assert.InRange(Math.Abs(Handling.Off(Flat.Of(_who.At).Toward(Flat.Of(_game.At)), from)), 80, 110);
        Hunts(60);
        Assert.Equal(growls + 1, _game.Calls.Count(call => call == Call.Warns));
    }

    /// <summary>It came into the world on a ledge without a way off. It doesn't stand there for good: it goes, and not for the day, so that whoever stays by its tracks is hunted anew. Where it is open to one side, even the far one, it gets off and strikes.</summary>
    [Theory]
    [InlineData(0.9, true), InlineData(0.9, false)]
    public void FromALedgeWithoutAWayOffItComesAnew(double wide, bool shut)
    {
        var ledge = new Flat(0, -20);
        // Open to one side in the second case, and that is the far one.
        _rock = at => ledge.To(at) is var off && off > wide && off < wide + 3 && (shut || Math.Abs(Handling.Off(ledge.Toward(at), 180)) > 40);
        Begins(20);
        if (!shut)
        {
            Hunts(120);
            Assert.DoesNotContain(Prowl.Lost, _phases);
            return;
        }
        Until(() => _cat.Does == Prowl.Lost, 30);
        Until(() => _cat.Gone, 1);
        Assert.False(_cat.GoneToday);
        Assert.Empty(_game.Orders);
    }

    /// <summary>Nowhere a way: they stand on a rock. It comes again and again, each time from another side, and is never at a loss for long.</summary>
    [Fact]
    public void WhoCantBeReachedIsComeAtFromAllSides()
    {
        _rock = static at => at.To(default) < 11;
        Begins(25);
        for (var i = 0; i < 240 / Dt; i++) Step();
        Assert.Empty(_game.Orders);
        Assert.InRange(_longest, 0, 1.3);
        Assert.InRange(_phases.Count(phase => phase == Prowl.Rounds), 3, 20);
        Assert.DoesNotContain(Prowl.Lost, _phases);
    }

    /// <summary>On the one side of them the mountain goes down, and a hole beside them keeps it from leaping. Its bow doesn't lead it down there, from where it wouldn't always get up to them again.</summary>
    [Theory]
    [InlineData(1), InlineData(-1)]
    public void ItsBowStaysOnTheirLevel(int side)
    {
        _game.Height = at => at.Z is > 2.5 and < 3.5 && Math.Abs(at.X) < 0.4 ? -20 : Math.Min(0, -0.6 * side * at.X);
        Begins(20);
        var (low, near) = (0.0, 0);
        for (var i = 0; i < 240 / Dt; i++)
        {
            var was = Far;
            Step();
            if (_game.At.Y > -19) low = Math.Min(low, _game.At.Y);
            if (was >= 3 && Far < 3) near++;
        }
        Assert.InRange(low, -3, 0);
        Assert.InRange(near, 3, 20);
        Assert.InRange(_longest, 0, 1.3);
        Assert.Empty(_game.Orders);
    }

    /// <summary>On a ridge with no level way round, it must turn back before the sides take it too far down.</summary>
    [Fact]
    public void BothSidesOfTheBowGoDownhill()
    {
        _game.Height = static at => -0.4 * Math.Abs(at.X) + Math.Min(0, at.Z) * 0.25;
        _tree = _ => _cat.Does == Prowl.Creeps;
        Begins(29);
        Until(() => _cat.Does == Prowl.Rounds, 10);
        var low = 0.0;
        for (var i = 0; i < 20 / Dt && _cat.Does == Prowl.Rounds; i++)
        {
            Step();
            low = Math.Min(low, _game.At.Y);
        }
        Assert.InRange(low, -10, 0);
        Assert.Equal(Prowl.Creeps, _cat.Does);
    }

    /// <summary>They look at it from where it may not leap at them. It doesn't lie there for good.</summary>
    [Fact]
    public void WhoWatchesItFromTheBrinkSeesItGoRound()
    {
        _game.Height = static at => at.X > 5 ? -10 : 0;
        _who = _who with { Looks = -Vector3.UnitZ };
        Begins(10);
        Until(() => _cat.Does == Prowl.Rounds, 14);
        Assert.InRange(_clock, 8, 14);
        Assert.Empty(_game.Orders);
    }

    /// <summary>Who only looks at it from farther off holds it as before: that is no way that is shut.</summary>
    [Fact]
    public void WhoLooksAtItFromAfarHoldsItAsBefore()
    {
        _who = _who with { Looks = -Vector3.UnitZ };
        Begins(18);
        for (var i = 0; i < 40 / Dt; i++) Step();
        Assert.Equal([Prowl.Creeps], _phases);
        Assert.Equal((Life.Lies.Id, 18.0), (_last!.Value.Shows, Math.Round(Far, 3)));
    }

    /// <summary>On a hillside it comes at them, up and down and across, and strikes.</summary>
    [Theory]
    [InlineData(17, 0), InlineData(-17, 0), InlineData(25, 0), InlineData(-25, 0), InlineData(17, 90), InlineData(25, 90), InlineData(30, 0), InlineData(-30, 0), InlineData(30, 90), InlineData(34, 0), InlineData(-34, 0), InlineData(34, 90)]
    public void OnAHillsideItComesAtThem(double steep, double across)
    {
        var rise = Math.Tan(steep * Math.PI / 180);
        _game.Height = at => rise * (across == 0 ? at.Z : at.X);
        Begins(25);
        Hunts(40);
        Assert.InRange(_longest, 0, 1);
        Assert.DoesNotContain(Prowl.Rounds, _phases);
    }

    /// <summary>Already near enough to leap straight down the hill. Her landing is above their feet. At the limit the ground falls a little more than 4.2 m in 6 m.</summary>
    [Theory]
    [InlineData(-34, 0), InlineData(35, 0), InlineData(-35, 0), InlineData(35, 90)]
    public void SheStrikesStraightAlongTheSteepestHillside(double steep, double across)
    {
        var rise = Math.Tan(steep * Math.PI / 180);
        _game.Height = at => rise * (across == 0 ? at.Z : at.X);
        Begins(9);
        Hunts(8);
        Assert.Equal(0, _cat.Misses);
        Assert.DoesNotContain(Prowl.Rounds, _phases);
    }

    /// <summary>Up a steep hillside the place she lands can be higher than the whole rise of the leap. She must come down all the same, even if her feet haven't found it at the blow.</summary>
    [Theory]
    [InlineData(30), InlineData(34)]
    public void UpTheHillSheComesDownOnHerFeet(double steep)
    {
        _game.Height = at => at.Z * Math.Tan(steep * Math.PI / 180);
        _game.Room = Probe.No;
        Begins(25);
        Hunts(40);
        Until(() => _cat.Does == Prowl.StepsOff, 1);
        Assert.True(_game.Orders[^1].Velocity.Y <= 0);
    }

    /// <summary>All ways held for four seconds, then the tree is gone. When she tries the other side she can try a direction that was closed to her.</summary>
    [Fact]
    public void WhatHeldHerOnEverySideDoesntCloseEveryWayForGood()
    {
        _tree = static _ => true;
        Begins(25);
        Until(() => _clock >= 4, 5);
        _tree = static _ => false;
        Until(() => Far < 24, 3);
        Assert.DoesNotContain(Prowl.Rounds, _phases);
    }

    /// <summary>Steeper than any hillside is an edge.</summary>
    [Theory]
    [InlineData(37, 0), InlineData(-37, 0), InlineData(37, 90)]
    public void WhereItIsSteeperStillItDoesntLeap(double steep, double across)
    {
        var rise = Math.Tan(steep * Math.PI / 180);
        _game.Height = at => rise * (across == 0 ? at.Z : at.X);
        Begins(25);
        Until(() => _cat.Does == Prowl.Rounds, 60);
        Assert.Empty(_game.Orders);
    }
}
