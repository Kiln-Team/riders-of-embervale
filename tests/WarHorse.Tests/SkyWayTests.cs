// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The way of one that flies by itself (src/Wild/Air/SkyWay.cs, SkyDown.cs): over what is high, round what is solid, never where it may not go, and down to a place that takes it. Flown as a pegasus flies.</summary>
public sealed class SkyWayTests
{
    private const double Dt = 1.0 / 30;

    private static readonly Wings s_how = Mounts.Find(WildWings.Key)!.Air!.Wings;
    private readonly Flying _flying = new(s_how, HorseNumbers.Average);
    private readonly SkyWay _way;
    private readonly SkyDown _down;
    private WorldPosition _at;
    private Func<Flat, double?> _floor = static _ => 0;
    private Func<WorldPosition, WorldPosition, Probe> _clear = static (_, _) => Probe.Yes;
    private Func<WorldPosition, Probe> _stands = static _ => Probe.Yes;
    private bool _later;
    private double _highest;
    private readonly List<string> _trace = [];

    public SkyWayTests()
    {
        _way = new(Ground, Clear);
        _down = new(s_how, _way, Ground, Clear, at => _stands(at), new SkyThings((_, _) => new Look(this)));
    }

    /// <summary>What is solid there and no ray sees.</summary>
    private readonly List<HuntSolid> _solids = [];
    private sealed class Look(SkyWayTests of) : IHuntLook { public IReadOnlyList<HuntSolid>? Next() => of._solids; }

    private Probe Ground(Flat at, double from, out double y)
    {
        y = 0;
        if (_later) return Probe.Later;
        if (_floor(at) is not { } floor) return Probe.No;
        y = floor;
        return Probe.Yes;
    }

    private Probe Clear(WorldPosition from, WorldPosition to) => _later ? Probe.Later : _clear(from, to);

    private SkySight Now => new(_at, _flying.Heading, _flying.Speed);

    private void Starts(double heading, double high, double speed = 18)
    {
        _at = new(0, high, 0);
        _flying.Take(heading, speed, 0, 0);
    }

    private void Flies(AirWish wish)
    {
        _flying.Step(new AirStep(Dt, wish, true));
        _at = new(_at.X + _flying.Velocity.X * Dt, _at.Y + _flying.Velocity.Y * Dt, _at.Z + _flying.Velocity.Z * Dt);
    }

    private void Goes(double seconds, Func<SkyAim> aim, Action each)
    {
        for (var t = 0.0; t < seconds; t += Dt)
        {
            Flies(_way.Step(Dt, Now, aim()));
            each();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OverARidgeItGoesHigherInTime(bool fast)
    {
        _floor = static at => 45 * Math.Exp(-(at.Z - 190) * (at.Z - 190) / (2 * 35.0 * 35));
        Starts(0, 34);
        var least = double.PositiveInfinity;
        Goes(24, () => new(0, 34, 14, fast), () => least = Math.Min(least, _at.Y - _floor(Flat.Of(_at))!.Value));
        Assert.True(_at.Z > 260, $"it got to {_at.Z:0} m");
        Assert.True(least > 8, $"only {least:0.0} m over the ridge");
    }

    [Theory]
    [InlineData(-6)]
    [InlineData(0)]
    [InlineData(6)]
    public void RoundSomethingSolidItGoes(double beside)
    {
        // A tower as high as the sky, 20 m through.
        var tower = new Flat(beside, 130);
        _clear = (from, to) => Enumerable.Range(0, 21).Any(i => new Flat(from.X + (to.X - from.X) * i / 20, from.Z + (to.Z - from.Z) * i / 20).To(tower) < 10 + SkyNumbers.Wide) ? Probe.No : Probe.Yes;
        Starts(0, 40);
        var least = double.PositiveInfinity;
        Goes(18, () => new(0, 40, 14), () => least = Math.Min(least, Flat.Of(_at).To(tower)));
        Assert.True(_at.Z > 190, $"it got to {_at.Z:0} m");
        Assert.True(least > 11, $"{least:0.0} m from its middle");
    }

    /// <summary>At full speed it turns back to its way as soon as that looks free. What stands on the outer side of such a turn it has to see too (lab wood-15: into a tower of rock at 25 m/s).</summary>
    [Fact]
    public void AtFullSpeedItSeesWhatStandsBesideItsTurn()
    {
        var (hits, most) = (new List<string>(), 0.0);
        for (var seed = 1; seed <= 40; seed++)
        {
            var (way, flying, at) = (new SkyWay(Ground, Clear), new Flying(s_how, HorseNumbers.Average), new WorldPosition(0, 40, 0));
            var dice = new WildDice((ulong)seed);
            var towers = (from x in Enumerable.Range(-4, 9) from z in Enumerable.Range(-4, 9) where x != 0 || z != 0 select new Flat(x * 70 + dice.Between(-20, 20), z * 70 + dice.Between(-20, 20))).ToArray();
            _clear = (from, to) =>
            {
                var (one, other) = (Flat.Of(from), Flat.Of(to));
                var parts = (int)Math.Ceiling(one.To(other)) + 1;
                return Enumerable.Range(0, parts + 1).Any(i => towers.Any(t => t.To(new Flat(one.X + (other.X - one.X) * i / parts, one.Z + (other.Z - one.Z) * i / parts)) < 5)) ? Probe.No : Probe.Yes;
            };
            flying.Take(dice.Between(0, 360), 28, 0, 0);
            var (inside, last) = (false, new Queue<string>());
            for (var t = 0.0; t < 40; t += Dt)
            {
                flying.Step(new AirStep(Dt, way.Step(Dt, new(at, flying.Heading, flying.Speed, flying), new(SkyWay.Round(Flat.Of(at), default, 60, seed % 2 * 2 - 1), 40, 14, Fast: true)), true));
                at = new(at.X + flying.Velocity.X * Dt, at.Y + flying.Velocity.Y * Dt, at.Z + flying.Velocity.Z * Dt);
                most = Math.Max(most, flying.Speed);
                var hit = towers.Any(tower => tower.To(Flat.Of(at)) < 5);
                if (Math.Round(t / Dt) % 3 == 0)
                {
                    var near = towers.MinBy(tower => tower.To(Flat.Of(at)));
                    last.Enqueue($"{flying.Heading:0}/{SkyWay.Round(Flat.Of(at), default, 60, seed % 2 * 2 - 1):0}{way.Bend:+0;-0}{(way.Tight ? "!" : "")} tower {near.To(Flat.Of(at)):0} m at {Handling.Off(Flat.Of(at).Toward(near), flying.Heading):0}");
                    if (last.Count > 18) last.Dequeue();
                }
                if (hit && !inside) hits.Add($"{seed}: {t:0.0} s, {flying.Speed:0} m/s, heading/way+bend: {string.Join(", ", last)}\n");
                inside = hit;
            }
        }
        Assert.True(most > 28, $"only {most:0.0} m/s");
        Assert.True(hits.Count == 0, $"{hits.Count} hits: {string.Join("; ", hits.Take(12))}");
    }

    [Fact]
    public void WhereItMayNotGoItTurnsAway()
    {
        _floor = static at => at.X > 90 ? null : 0;
        Starts(90, 40);
        var most = 0.0;
        Goes(25, () => new(90, 40, 14), () => most = Math.Max(most, _at.X));
        Assert.InRange(most, 30, 90);
    }

    [Fact]
    public void WhatNobodyKnowsYetChangesNothing()
    {
        _later = true;
        Starts(0, 40);
        for (var i = 0; i < 60; i++) Assert.Equal(20, _way.Step(Dt, Now, new(20, 40, 14)).Yaw);
        Assert.Null(_way.Ground);
        Assert.False(_way.Tight);
        _later = false;
        _way.Step(Dt, Now, new(20, 40, 14));
        Assert.Equal(0, _way.Ground);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, 110)]
    [InlineData(-1, 110)]
    public void RoundAPlaceItKeepsItsCircle(int side, double off)
    {
        Starts(0, 34);
        var middle = new Flat(off, 0);
        var (t, wrong, turned, last) = (0.0, 0.0, 0.0, middle.Toward(Flat.Of(_at)));
        Goes(60, () => new(SkyWay.Round(Flat.Of(_at), middle, 45, side), 34, 14), () =>
        {
            var toward = middle.Toward(Flat.Of(_at));
            if ((t += Dt) > 20) (wrong, turned) = (Math.Max(wrong, Math.Abs(middle.To(Flat.Of(_at)) - 45)), turned + Handling.Off(toward, last));
            last = toward;
        });
        Assert.True(wrong < 14, $"{wrong:0.0} m off its circle");
        Assert.True(turned * side > 360, $"it went round {turned:0} degrees");
    }

    // ------------------------------------------------------------------------------------------------------ and down

    /// <summary>It flies until it calls for its landing.</summary>
    private double Lands(double seconds, bool hurries = false)
    {
        for (var t = 0.0; t < seconds; t += Dt)
        {
            var keys = _down.Step(Dt, Now, FlightPart.Flies, hurries);
            _highest = Math.Max(_highest, _at.Y);
            if (_down.Place is { } to && (keys.Lands || Math.Round(t / Dt) % 15 == 0))
                _trace.Add($"{t:0.0} s: {Flat.Of(_at).To(Flat.Of(to)):0} m off, {_at.Y:0.0} high, {_flying.Speed:0.0} m/s, way {_flying.Path:0}, to {keys.Wish.Yaw - _flying.Heading:0}, nose {keys.Wish.Pitch:0}{(keys.Wish.Forward < 0 ? ", reins in" : "")}{(keys.Lands ? ", lands" : "")}");
            if (keys.Lands) return t;
            Flies(keys.Wish);
        }
        Assert.Fail($"it never called for its landing; at {_at}, to {_down.Place}");
        return 0;
    }

    public static TheoryData<bool, double, double> FromAllSides
    {
        get
        {
            var all = new TheoryData<bool, double, double>();
            foreach (var hurries in (bool[])[false, true])
                foreach (var high in (double[])[22, 45, 80])
                    for (var heading = 0.0; heading < 360; heading += 45) all.Add(hurries, high, heading);
            return all;
        }
    }

    /// <summary>From any side and any height it comes in low, and never climbs to come down.</summary>
    [Theory]
    [MemberData(nameof(FromAllSides))]
    public void ToAPlaceItKnowsItComesInLowAndStopsThere(bool hurries, double high, double heading)
    {
        WorldPosition place = new(60, 0, 170);
        Starts(heading, high);
        _down.To(place);
        var took = Lands(40, hurries);
        var far = Flat.Of(_at).To(Flat.Of(place));
        var way = string.Join('\n', _trace);
        Assert.True(took < (hurries ? 15 : 24), $"{took:0.0} s\n{way}");
        Assert.True(_highest < high + 4, $"it went up to {_highest:0} m\n{way}");
        Assert.True(_at.Y is > 1 and < 14, $"{_at.Y:0.0} m high at its end\n{way}");
        Assert.True(far < Math.Max((SkyNumbers.StopsEach + SkyNumbers.StopsEachMore * _flying.Speed) * _flying.Speed - SkyNumbers.StopsLess, SkyNumbers.StopsLeast) + 0.01, $"{far:0.0} m before it");
        Assert.Equal(place, _down.Place);
    }

    /// <summary>Off to another height it goes up first, as far as the way there is long enough for that, and comes in as low as ever.</summary>
    [Theory]
    [InlineData(90, 18)]
    [InlineData(180, 30)]
    public void OnALongWayItRisesFirst(double far, double least)
    {
        Starts(0, 6);
        _down.To(new(0, 0, far), 34);
        Lands(30);
        Assert.True(_highest > least, $"{_highest:0} m\n{string.Join('\n', _trace)}");
        Assert.True(_highest < 40, $"{_highest:0} m");
        Assert.True(_at.Y < 14, $"{_at.Y:0.0} m high at its end\n{string.Join('\n', _trace)}");
    }

    [Fact]
    public void WhereItIsRefusedItLooksForAnotherPlace()
    {
        Starts(0, 40);
        _down.Near(null);
        Lands(25);
        var first = _down.Place!.Value;
        _down.Step(Dt, Now, FlightPart.ComesDown, false);
        Assert.Equal(0, _down.Refused);
        Lands(25);
        Assert.Equal(1, _down.Refused);
        Assert.True(Flat.Of(first).To(Flat.Of(_down.Place!.Value)) >= 2 * SkyNumbers.StandsWide);
    }

    private static HuntSolid Trunk(double x, double z, double high) => new("trunk", new(x - 0.5, -1, z - 0.5), new(x + 0.5, high, z + 0.5));

    /// <summary>No ray sees a trunk, and the game says only once it is right over it that nobody may land there. So it asks what stands there while it is on its way, and comes down right beside it, at the first call.</summary>
    [Fact]
    public void WhereATrunkStandsOnItsPlaceItComesDownRightBesideIt()
    {
        WorldPosition place = new(0, 0, 150);
        _solids.Add(Trunk(0.4, 150, 3));
        Starts(0, 40);
        _down.To(place);
        Lands(25);
        Assert.Equal(0, _down.Refused);
        Assert.InRange(Flat.Of(_down.Place!.Value).To(Flat.Of(place)), SkyNumbers.StandsWide, SkyNumbers.BesideAt[^1] + 0.01);
    }

    /// <summary>Over what stands before its place it comes in higher, and not through it.</summary>
    [Fact]
    public void OverTheTreesBeforeItsPlaceItComesInHigher()
    {
        for (var x = -24; x <= 24; x += 4) _solids.Add(Trunk(x, 138, 14));
        Starts(0, 40);
        _down.To(new(0, 0, 150));
        var over = double.PositiveInfinity;
        for (var t = 0.0; t < 25 && _down.Step(Dt, Now, FlightPart.Flies, false) is { Lands: false } keys; t += Dt)
        {
            Flies(keys.Wish);
            if (Math.Abs(_at.Z - 138) < 1) over = Math.Min(over, _at.Y - 14);
        }
        Assert.InRange(over, 0.5, 14);
        Assert.Equal(0, _down.Refused);
    }

    /// <summary>Refused right over its place it doesn't hang about there: it goes up and away over it with all it has, and comes round to another one.</summary>
    [Fact]
    public void RefusedRightOverItsPlaceItGoesAwayAndComesRound()
    {
        Starts(0, 40);
        _down.To(new(0, 0, 150));
        Lands(25);
        var (from, high) = (_at, _at.Y);
        _down.Step(Dt, Now, FlightPart.ComesDown, false);
        for (var t = 0.0; t < SkyNumbers.GetsAwayFor - 0.1; t += Dt)
        {
            var wish = _down.Step(Dt, Now, FlightPart.Flies, false).Wish;
            Assert.True(wish.Forward >= 0, $"it reins itself in after {t:0.0} s");
            Flies(wish);
        }
        Assert.True(Flat.Of(_at).To(Flat.Of(from)) > 20 && _at.Y > high, $"from {from} to {_at}");
        Lands(25);
        Assert.Equal(1, _down.Refused);
    }

    /// <summary>Refused among trees it doesn't fly into the one right ahead: it leaves by the side where none stands.</summary>
    [Fact]
    public void RefusedAmongTreesItLeavesByTheFreeSide()
    {
        for (var x = -30; x <= 10; x += 4) _solids.Add(Trunk(x, 168, 16));
        Starts(0, 40);
        _down.To(new(0, 0, 150));
        Lands(25);
        _at = _at with { Y = 1.5 };
        _flying.Take(0, 0, 0, 0);
        _down.Step(Dt, Now, FlightPart.ComesDown, false);
        for (var t = 0.0; t < SkyNumbers.GetsAwayFor; t += Dt)
        {
            Flies(_down.Step(Dt, Now, FlightPart.Flies, false).Wish);
            Assert.DoesNotContain(_solids, one => _at.Y < one.Max.Y && _at.X > one.Min.X - 1.5 && _at.X < one.Max.X + 1.5 && _at.Z > one.Min.Z - 1.5 && _at.Z < one.Max.Z + 1.5);
        }
        Assert.True(_at.X > 8, $"{_at}");
    }

    /// <summary>What lies behind the place is no matter of its: a sheer wall, or the end of what is known.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 90)]
    [InlineData(false, 180)]
    [InlineData(true, 0)]
    [InlineData(true, 90)]
    [InlineData(true, 180)]
    public void ItComesDownRightBeforeAWallOrTheEdge(bool wall, double heading)
    {
        if (wall) _clear = static (from, to) => Math.Max(from.X, to.X) > 72 ? Probe.No : Probe.Yes;
        else _floor = static at => at.X > 72 ? null : 0;
        WorldPosition place = new(62, 0, 40);
        Starts(heading, 45);
        _down.To(place);
        var took = Lands(25, hurries: true);
        Assert.Equal(place, _down.Place);
        Assert.True(took < 20, $"{took:0.0} s\n{string.Join('\n', _trace)}");
    }

    /// <summary>A place it never gets to, however often it goes round, is none: it looks for another one, long before it would have to let anybody go up there.</summary>
    [Fact]
    public void APlaceItOnlyGoesRoundIsNone()
    {
        // Rock stands on that place and far about it, and the ground doesn't say so.
        _clear = static (from, to) => Math.Min(new Flat(from.X, from.Z).To(new(0, 90)), new Flat(to.X, to.Z).To(new(0, 90))) < 45 ? Probe.No : Probe.Yes;
        Starts(0, 40);
        WorldPosition place = new(0, 0, 90);
        _down.To(place);
        var took = Lands(SkyNumbers.ComesDownMost - 5);
        Assert.NotEqual(place, _down.Place);
        Assert.Equal(1, _down.Refused);
        Assert.True(took > SkyNumbers.AboutMost, $"{took:0.0} s");
    }

    /// <summary>It stops a little before its place. Right behind the rim of a cliff that is over the valley, so no such place is one.</summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(7, true)]
    public void RightBehindARimIsNoPlace(double behind, bool fits)
    {
        _floor = at => at.X > 20 ? -100 : 0;
        Assert.Equal(fits ? Probe.Yes : Probe.No, _down.Fits(new(20 - behind, 0), 60, out _));
    }

    /// <summary>The place it knows lies on a rim all the same, and it goes down before it: it breaks that off, gets away from the wall and looks for another place.</summary>
    [Fact]
    public void WhereItGoesDownBesideItsPlaceItBreaksOff()
    {
        _floor = static at => at.X > 20 ? -100 : 0;
        WorldPosition rim = new(18, 0, 0);
        _at = new(23, 6, 0);
        _flying.Take(270, 0, 0, 0);
        _down.To(rim);
        AirKeys Falls(double y)
        {
            _at = _at with { Y = y };
            return _down.Step(Dt, Now, FlightPart.ComesDown, true);
        }
        Assert.False(Falls(4).Wish.Beats);
        Assert.False(Falls(-2).Wish.Beats);
        Assert.True(Falls(-3.2).Wish.Beats);
        // Away from the wall and up, and not to that place again.
        var keys = _down.Step(Dt, Now, FlightPart.Flies, true);
        Assert.Equal(90, keys.Wish.Yaw!.Value, 0.5);
        Assert.Equal(1, _down.Refused);
        Assert.NotEqual(rim, _down.Place);
        for (var t = 0.0; t < 3; t += Dt) Flies(_down.Step(Dt, Now, FlightPart.Flies, true).Wish);
        Assert.True(_at.X > 30 && _at.Y > 0, $"{_at}");
    }

    /// <summary>In a lab it came down on a stub of a ruined wall in a wood, a metre high and right beside its middle, and never stood.</summary>
    [Theory]
    [InlineData(0.6, 1, false)]
    [InlineData(1.7, 1, false)]
    [InlineData(0.6, 0.4, true)]
    [InlineData(5, 1, true)]
    public void AStubOfAWallUnderItIsNoPlace(double beside, double high, bool fits)
    {
        _floor = at => at.X >= 10 + beside && at.X < 11 + beside && Math.Abs(at.Z) < 1.5 ? high : 0;
        Assert.Equal(fits ? Probe.Yes : Probe.No, _down.Fits(new(10, 0), 60, out _));
    }

    [Fact]
    public void ItStandsOnlyWhereItMay()
    {
        // Water all about but on one side.
        _stands = static at => at.X > 25 ? Probe.Yes : Probe.No;
        Starts(0, 40);
        _down.Near(null);
        Lands(30);
        Assert.True(_down.Place!.Value.X > 25);
    }

    [Theory]
    [InlineData(1.2, false)]
    [InlineData(0.25, true)]
    public void ASlopeTakesItOnlyWhenItIsGentle(double each, bool fits)
    {
        _floor = at => at.X * each;
        Assert.Equal(fits ? Probe.Yes : Probe.No, _down.Fits(new(10, 0), 60, out _));
    }

    [Fact]
    public void WhereNothingTakesItItGoesToThePlaceItKnows()
    {
        _stands = static _ => Probe.No;
        WorldPosition known = new(-120, 0, 40);
        Starts(0, 40);
        _down.Near(known);
        Lands(40);
        Assert.True(_down.Nowhere);
        Assert.Equal(known, _down.Place);
    }
}
