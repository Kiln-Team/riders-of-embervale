// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// How it comes down by itself: to a place it knows, or to the nearest good one along its way. It comes in low, reins itself in, calls for its landing as its rider would, and <see cref="Flight"/> sets it on its feet. Where
/// the ground takes nobody after all it looks for another place.
/// </summary>
/// <param name="things">What stands about there and no ray sees.</param>
/// <param name="stands">Whether it may stand there, by all that isn't the shape of the ground: water, the shroud, somebody's base.</param>
/// <param name="how">The numbers it flies with.</param>
internal sealed class SkyDown(Wings how, SkyWay way, SkyGround ground, Func<WorldPosition, WorldPosition, Probe> clear, Func<WorldPosition, Probe> stands, SkyThings things)
{
    private static readonly double[] s_aside = [0, 25, -25, 55, -55, 90, -90, 135, -135], s_farther = [0, 16, 34, 55];

    private readonly List<WorldPosition> _bad = [];
    private WorldPosition? _known;
    /// <summary>The best so far of those it can't come in to as low as it wants, or not straight; and how bad that is.</summary>
    private (WorldPosition Place, double Over, double Bad)? _second;
    /// <summary>It looks for a place right beside this one.</summary>
    private WorldPosition? _beside;
    private bool _calls, _near, _reins, _sinks;
    private int _tried, _waits;
    private double _over, _about, _away, _off, _high, _in = SkyNumbers.ComesInOver, _checks, _was = double.NegativeInfinity;

    /// <summary>Where it wants to stand; null as long as it looks for that.</summary>
    internal WorldPosition? Place { get; private set; }
    /// <summary>Places that didn't take it.</summary>
    internal int Refused => _bad.Count;
    /// <summary>Places it had called for its landing at and flew on from.</summary>
    internal int GaveUp { get; private set; }
    /// <summary>Seconds it is close over its place and doesn't stand on it. Something may stand there that neither a ray nor a list tells, and nor does the game's physics (lab rooms-14).</summary>
    internal double Hangs { get; private set; }
    /// <summary>It has looked everywhere about it once and found nothing.</summary>
    internal bool Nowhere { get; private set; }

    /// <summary>To this place, and to no other as long as that one takes it.</summary>
    /// <param name="over">So high over it it goes on the way there, where that is long enough; 0: no higher than it is.</param>
    internal void To(WorldPosition place, double over = 0)
    {
        Anew(place, near: false);
        (Place, _over) = (place, over);
    }

    /// <summary>To the nearest good place on its way; where there is none, to the one it knows.</summary>
    internal void Near(WorldPosition? known) => Anew(known, near: true);

    private void Anew(WorldPosition? known, bool near) =>
        (Place, _known, _near, _calls, _tried, Nowhere, _over, _about, _second, _beside, _in, _checks, _sinks) = (null, known, near, false, 0, false, 0, 0, null, null, SkyNumbers.ComesInOver, 0, false);

    /// <summary>What it presses in this step.</summary>
    /// <param name="part">What its flight is doing.</param>
    /// <param name="hurries">It has no time to lose.</param>
    internal AirKeys Step(double seconds, in SkySight now, FlightPart part, bool hurries)
    {
        things.Step(seconds);
        var sinks = Math.Min(0, (now.At.Y - _was) / Math.Max(seconds, 1e-3));
        _was = now.At.Y;
        if (part is not FlightPart.Flies)
        {
            _calls |= part == FlightPart.ComesDown;
            Hangs = _calls && Place is { } close && now.At.Y - close.Y is > -SkyNumbers.UnderIt and < SkyNumbers.StandsUnder ? Hangs + SaddleTick.Moved(seconds) : 0;
            // It has stopped before the rim of what its place lies on, and would go down along that as far as it goes.
            var under = _calls && Place is { } rim && now.At.Y < rim.Y - SkyNumbers.UnderIt;
            return Keys(new(0, 0, false, under, under, 0, now.Heading, Wings.LevelLook));
        }
        Hangs = 0;
        if (_calls) GaveUp++;
        if (Place is { } sought && Flat.Of(now.At).To(Flat.Of(sought)) < SkyNumbers.About) _about += seconds;
        // It flies again, or it goes round and round and doesn't get to it: that place was none.
        if (_calls || _about > SkyNumbers.AboutMost)
        {
            if (Place is { } bad)
            {
                _bad.Add(bad);
                // Told so late that it stands in the air there already, it goes up and on with all it has, and comes round: no hanging about there. Below its place it has to get away from the wall under it.
                if (_calls) (_away, _off, _high) = (SkyNumbers.GetsAwayFor, now.At.Y < bad.Y - SkyNumbers.UnderIt / 2 ? Flat.Of(bad).Toward(Flat.Of(now.At)) : FreeWay(now), bad.Y + SkyNumbers.RoundOver);
            }
            Near(_known is { } known && !Bad(known) ? known : null);
        }
        if ((_away -= seconds) > 0) return Keys(way.Step(seconds, now, new(_off, _high, SkyNumbers.ComesInOver, Fast: true)));
        if (Place is { } wanted) Checks(seconds, now, wanted);
        if (Place is null || _beside is not null) Looks(now);
        if (Place is not { } to) return Keys(way.Step(seconds, now, new(now.Heading + 25, (way.Ground ?? now.At.Y - 20) + 16, SkyNumbers.ComesInOver)));
        var far = Flat.Of(now.At).To(Flat.Of(to));
        var stops = Math.Max(SkyNumbers.StopsEach * now.Speed + SkyNumbers.StopsEachMore * now.Speed * now.Speed - SkyNumbers.StopsLess, SkyNumbers.StopsLeast);
        var yaw = Flat.Of(now.At).Toward(Flat.Of(to));
        var off = Math.Abs(Handling.Off(yaw, now.Heading));
        if (far <= stops && (off < 40 || far < SkyNumbers.StandsWide)) return new(new(0, 0, false, false, false, 0, yaw, Wings.LevelLook), true, false, null);
        // Too near to turn to it: it goes on a little first.
        if (far < SkyNumbers.Misses && off > 60) yaw = now.Heading;
        var left = Math.Max(0, far - stops);
        // The slope it comes in on is as high as it may be, and nothing to climb to.
        var (low, high) = (to.Y + _in, now.At.Y);
        var y = Math.Clamp(Math.Max(high, to.Y + _over), low, low + left * SkyNumbers.ComesInAt);
        var wish = way.Step(seconds, now, new(yaw, y, Math.Min(SkyNumbers.ComesInOver, 4), hurries && left > SkyNumbers.SlowsWithin, Far: far));
        // Above it, its nose goes straight for where it wants to be when it calls, but over the ridge that lies before it; and near that, or once a dive has made it too fast, it reins itself in.
        var over = Math.Max(low, way.Over);
        var falls = Math.Atan2(Math.Max(0, high + sinks * SkyNumbers.FollowsAfter - over), Math.Max(left - SkyNumbers.LowFor, SkyNumbers.LowFor)) * 180 / Math.PI;
        var steepest = SkyNumbers.FlatAtLast + (SkyNumbers.ComesInMost - SkyNumbers.FlatAtLast) * Math.Min(1, left / SkyNumbers.FlatterFrom);
        // Once it sinks it goes on with it until it is down there, and doesn't level out and dip again on the edge of that slope.
        _sinks = high > over + 1 && (_sinks || high > y + 1);
        if (_sinks && way.Bend == 0) wish = wish with { Beats = false, Beating = false, Pitch = Math.Min(wish.Pitch, how.LookFor(-Math.Min(falls * SkyNumbers.SteeperBy, steepest))) };
        var most = Math.Min(Math.Sqrt(SkyNumbers.ReinsFrom * SkyNumbers.ReinsFrom + 2 * SkyNumbers.ReinsBy * left), SkyNumbers.TooFast);
        _reins = now.Speed > (_reins ? Math.Max(most - SkyNumbers.ReinsOn, SkyNumbers.ReinsTo) : most) && !(hurries && left > SkyNumbers.SlowsWithin);
        if (_reins) wish = wish with { Forward = -1, Sprint = false };
        return Keys(wish);
    }

    private static AirKeys Keys(in AirWish wish) => new(wish, false, false, null);

    private bool Bad(WorldPosition place) => _bad.Any(bad => Flat.Of(bad).To(Flat.Of(place)) < 2 * SkyNumbers.StandsWide);

    /// <summary>What stands about the place it is on its way to: is that free, and how high does it have to come in?</summary>
    private void Checks(double seconds, in SkySight now, WorldPosition place)
    {
        var far = Flat.Of(now.At).To(Flat.Of(place));
        if (far > SkyNumbers.ThingsWithin) return;
        things.Wants(place, SkyNumbers.ThingsAbout, SkyNumbers.BesideAt[^1]);
        if (things.Looks || (_checks -= seconds) > 0) return;
        _checks = SkyNumbers.LooksEvery;
        if (_beside is null && !things.Free(place)) (_beside, _tried, _second) = (place, 0, null);
        // As long as it still turns to it, it comes in over other trees than those between it and the place now. Near it it has settled that: it doesn't climb once more.
        if (far < SkyNumbers.SettledWithin) return;
        _in = 0;
        foreach (var later in SkyNumbers.TurnsInFor) _in = Math.Max(_in, things.Over(Flat.Of(now.At).Along(now.Heading, Math.Min(now.Speed * later, far / 2)), place));
    }

    /// <summary>As straight on as nothing stands in its way there.</summary>
    private double FreeWay(in SkySight now)
    {
        var (best, least) = (now.Heading, double.PositiveInfinity);
        foreach (var bend in SkyNumbers.Bends)
            foreach (var yaw in (double[])[now.Heading + bend, now.Heading - bend])
            {
                var steep = things.Steep(now.At, yaw);
                if (steep <= SkyNumbers.AwaySteep) return yaw;
                if (steep < least) (best, least) = (yaw, steep);
            }
        return best;
    }

    /// <summary>One more place each step.</summary>
    private void Looks(in SkySight now)
    {
        if (_beside is null && !_near) return;
        var height = Math.Clamp(now.At.Y - (way.Ground ?? now.At.Y - 20), 0, SkyNumbers.ComesDownFrom);
        var near = SkyNumbers.NearLeast + SkyNumbers.NearEach * height;
        if (_beside is null && _tried == 0) things.Wants(now.At, Math.Min(near + s_farther[^1] + 40, SkyNumbers.ThingsMost), Math.Min(near + s_farther[^1], SkyNumbers.ThingsMost - 20));
        if (things.Looks) return;
        if (_tried >= (_beside is null ? s_aside.Length * s_farther.Length : SkyNumbers.BesideAt.Length * SkyNumbers.BesideWays) || _second is not null && _tried >= SkyNumbers.PlacesMost)
        {
            if (_second is { } second) Takes(second.Place, second.Over);
            else if (_beside is { } taken)
            {
                _bad.Add(taken);
                Near(_known is { } other && !Bad(other) ? other : null);
            }
            else
            {
                (_tried, Nowhere) = (0, true);
                if (_known is { } known && !Bad(known)) Place = known;
            }
            return;
        }
        Flat at;
        if (_beside is { } beside)
        {
            var ways = SkyNumbers.BesideWays;
            at = Flat.Of(beside).Along(Flat.Of(beside).Toward(Flat.Of(now.At)) + 360.0 / ways * (_tried % ways), SkyNumbers.BesideAt[_tried / ways]);
        }
        else
        {
            // So far off that it can come down on the way there.
            var (aside, farther) = (s_aside[_tried % s_aside.Length], s_farther[_tried / s_aside.Length]);
            at = Flat.Of(now.At).Along(now.Heading + aside, near + Math.Abs(aside) / 8 + farther);
        }
        var fits = Fits(at, now.At.Y + SkyNumbers.LooksFrom, out var place);
        if (fits == Probe.Later && ++_waits < SkyNumbers.AnswerSteps) return;
        _waits = 0;
        _tried++;
        if (fits != Probe.Yes || Bad(place)) return;
        var over = things.Over(Flat.Of(now.At), place);
        // A hill between it and that place is worse than any tree: it goes down there with its nose first.
        var straight = SkyWay.Free(clear, now.At with { Y = now.At.Y + 1.5 }, place with { Y = place.Y + over }) != Probe.No;
        var bad = straight ? over : over + SkyNumbers.ComesDownFrom;
        if (bad <= SkyNumbers.OverEasy) Takes(place, over);
        else if (!(_second?.Bad <= bad)) _second = (place, over, bad);
    }

    private void Takes(WorldPosition place, double over) => (Place, _in, _beside, _second, _tried, _about) = (place, over, null, null, 0, 0);

    /// <summary>Whether it could stand there: even ground all about, nothing over it or on it, as far as it knows that, and nobody has anything against it.</summary>
    internal Probe Fits(Flat at, double from, out WorldPosition place)
    {
        place = default;
        var found = ground(at, from, out var y);
        if (found != Probe.Yes) return found;
        if (from - y > SkyNumbers.LooksFrom + SkyNumbers.ComesDownFrom) return Probe.No;
        place = new(at.X, y, at.Z);
        for (var i = 0; i < 4; i++)
        {
            found = ground(at.Along(90 * i + 45, SkyNumbers.StandsWide), y + 6, out var beside);
            if (found != Probe.Yes) return found;
            if (Math.Abs(beside - y) > SkyNumbers.StandsEven) return Probe.No;
        }
        // Not right behind a rim: it stops a few metres before its place.
        for (var i = 0; i < 4; i++)
        {
            found = ground(at.Along(90 * i, SkyNumbers.StopsShort), y + 6, out var beside);
            if (found != Probe.Yes) return found;
            if (beside < y - SkyNumbers.UnderIt) return Probe.No;
        }
        // Nor on a stub of a wall, or over the edge of a floor: that lies between those looks, and it would come down on it and never stand.
        foreach (var (off, even) in SkyNumbers.StandsOn)
            for (var i = 0; i < 8; i++)
                if (ground(at.Along(45 * i, off), y + 6, out var beside) is var under && (under == Probe.No || under == Probe.Yes && Math.Abs(beside - y) > even)) return Probe.No;
        if (!things.Looks && things.Covers(at) && !things.Free(place)) return Probe.No;
        var goes = clear(place with { Y = y + SkyNumbers.ComesInOver + 3 }, place with { Y = y + 1 });
        return goes != Probe.Yes ? goes : stands(place);
    }
}
