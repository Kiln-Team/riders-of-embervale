// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// What stands about where it wants to come down: trunks, rocks, the game's own houses. No look from one place to another sees those, and the game says so only once a body is right over them. So it goes over all of them
/// once, over some steps, and knows them from then on. Nothing here knows the game.
/// </summary>
/// <param name="around">What reaches into a box and is solid (<see cref="ISaddleHost.Around"/>).</param>
internal sealed class SkyThings(Func<WorldPosition, WorldPosition, IHuntLook> around)
{
    private IHuntLook? _look;
    private IReadOnlyList<HuntSolid> _all = [];
    private Flat _middle;
    private double _half, _age = double.PositiveInfinity;

    /// <summary>It is still going over them.</summary>
    internal bool Looks => _look is not null;

    /// <summary>It knows what stands so far about there, or has begun to find out.</summary>
    internal bool Covers(Flat at, double beside = 0) => _age < SkyNumbers.ThingsFor && Math.Max(Math.Abs(at.X - _middle.X), Math.Abs(at.Z - _middle.Z)) + beside <= _half;

    /// <summary>From now on it wants to know what stands so far about there. What it knows already is enough when it goes at least so far about that place.</summary>
    internal void Wants(WorldPosition middle, double half, double least)
    {
        if (Covers(Flat.Of(middle), least)) return;
        (_middle, _half, _age, _all) = (Flat.Of(middle), half, 0, []);
        _look = around(new(middle.X - half, middle.Y - SkyNumbers.LooksDown, middle.Z - half), new(middle.X + half, middle.Y + SkyNumbers.ComesDownFrom, middle.Z + half));
    }

    /// <summary>What it knows is old.</summary>
    internal void Forgets() => (_look, _all, _age) = (null, [], double.PositiveInfinity);

    internal void Step(double seconds)
    {
        _age += seconds;
        if (_look is null) return;
        if (_look.Next() is { } all) (_all, _look) = (all, null);
        // It has no time to wait for that for ever.
        else if (_age > SkyNumbers.AnswersMost) _look = null;
    }

    /// <summary>Whether it has the place to itself, with all the air over it: it comes down through that.</summary>
    internal bool Free(WorldPosition place)
    {
        foreach (var one in _all)
            if (one.Max.Y > place.Y + SkyNumbers.StepsOver && Off(one, Flat.Of(place)) < SkyNumbers.StandsWide) return false;
        return true;
    }

    /// <summary>So high over the place it has to come in from there, to go over all that stands on its way.</summary>
    internal double Over(Flat from, WorldPosition place)
    {
        var (to, over) = (Flat.Of(place), SkyNumbers.ComesInOver);
        var (far, way) = (Math.Min(from.To(to), SkyNumbers.ThingsAhead), to.Toward(from));
        foreach (var one in _all)
        {
            if (one.Max.Y <= place.Y + SkyNumbers.StepsOver || Off(one, to) > far + SkyNumbers.LaneWide) continue;
            for (var off = 0.0; off <= far; off += SkyNumbers.Wide)
            {
                if (Off(one, to.Along(way, off)) >= SkyNumbers.LaneWide) continue;
                // While it slows down it sinks a little; and before that it is still higher.
                over = Math.Max(over, one.Max.Y - place.Y + SkyNumbers.OverThings + SkyNumbers.SlowsBy * Math.Clamp(1 - off / SkyNumbers.SlowsOver, 0, 1) - SkyNumbers.ComesInAt * Math.Max(0, off - SkyNumbers.SlowsOver));
            }
        }
        return over;
    }

    /// <summary>How steeply it has to rise from there, on the first metres that way, to come over all that stands ahead: metres up for each metre on.</summary>
    internal double Steep(WorldPosition from, double yaw)
    {
        var steep = 0.0;
        foreach (var one in _all)
        {
            if (one.Max.Y + SkyNumbers.OverThings <= from.Y || Off(one, Flat.Of(from)) > SkyNumbers.AwayFar + SkyNumbers.LaneWide) continue;
            // What stands right beside it isn't ahead of it.
            for (var off = SkyNumbers.LaneWide + SkyNumbers.Wide; off <= SkyNumbers.AwayFar; off += SkyNumbers.Wide)
                if (Off(one, Flat.Of(from).Along(yaw, off)) < SkyNumbers.LaneWide)
                {
                    steep = Math.Max(steep, (one.Max.Y + SkyNumbers.OverThings - from.Y) / off);
                    break;
                }
        }
        return steep;
    }

    /// <summary>Metres from the box around it, on the flat.</summary>
    private static double Off(in HuntSolid one, Flat at)
    {
        var (x, z) = (Math.Max(0, Math.Max(one.Min.X - at.X, at.X - one.Max.X)), Math.Max(0, Math.Max(one.Min.Z - at.Z, at.Z - one.Max.Z)));
        return Math.Sqrt(x * x + z * z);
    }
}
