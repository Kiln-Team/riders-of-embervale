// SPDX-License-Identifier: MIT
using System.Globalization;
using Kiln;

namespace WarHorse;

/// <summary>
/// Which way a line of tracks lies. By dice alone it went over walls and ended beside cliffs: whoever had followed it stood fifteen metres over the animal, which never got up to them. So the ground is felt under the same line in
/// some directions, the one of the dice first, a few questions in each step; the first that can be walked is taken. Where none can, it is the one with the least in its way: there always is a line.
/// </summary>
internal sealed class HunterWay(HunterLife life, WildLife wild, WorldPosition home, ulong seed, int day)
{
    private const int Ways = 16;
    /// <summary>So many spots are looked at round its end at each of these distances. They lie no steeper from it than that, rise over run: 35 degrees. On more there is no hunt, and beside a cliff none either.</summary>
    private const int Around = 6;
    private static readonly double[] s_rings = [4, 12];
    private const double Steepest = 0.7;
    /// <summary>What a wall or a drop between two strides weighs against one such spot; a way of which the game can't say how it goes on; and one that ends in the water or nowhere.</summary>
    private const int Wall = 3, Unknown = 6, Nowhere = 20;
    /// <summary>What it weighs that whoever follows it comes into the shroud, halfway or at its end: more than all else together. By a valley full of it four lines of five ended in deadly shroud.</summary>
    private const int Shrouded = 1000;
    /// <summary>Steps after which a spot nobody can say anything about is given up, and seconds after which the best way so far has to do.</summary>
    private const int Asks = 30;
    private const double AtMost = 6;

    private IReadOnlyList<Print> _line = HunterTracks.Line(life, Flat.Of(home), seed, day), _best = [];
    private (int Way, int Walls, int Steep, string Then) _is, _was;
    private double _height, _end, _for;
    private int _least = int.MaxValue, _bad, _at, _asked;

    internal int Day => day;
    /// <summary>What it has found, for the log.</summary>
    internal string Says => string.Create(CultureInfo.InvariantCulture, $"the {_was.Way + 1}. of {Ways} directions, {_was.Walls} walls or drops along it, {_was.Steep} of {Around * s_rings.Length} spots round its end too steep{_was.Then}");

    /// <summary>Asks about the ground so many times at the most. The line as soon as it is known which one it is.</summary>
    internal IReadOnlyList<Print>? Looks(IWildHost host, int questions, double seconds)
    {
        _for += seconds;
        for (; questions > 0 && _least > 0 && _is.Way < Ways && _for < AtMost; questions--)
        {
            var bad = Feels(host);
            if (bad is null && ++_asked < Asks) return null;
            if (bad is null) _is.Then = ", and the land there isn't loaded";
            (_bad, _asked) = (_bad + (bad ?? Unknown), 0);
            // The end, the spots round it, and the other strides.
            if (bad is not null and not Nowhere && _bad < _least && ++_at < Around * s_rings.Length + _line.Count) continue;
            if (_bad < _least) (_best, _least, _was) = (_line, _bad, _is);
            Next();
        }
        if (_least > 0 && _is.Way < Ways && _for < AtMost) return null;
        if (_best.Count == 0) (_best, _was) = (_line, _is);
        return _best;
    }

    private void Next()
    {
        (_is, _bad, _at, _asked) = ((_is.Way + 1, 0, 0, ""), 0, 0, 0);
        // All round first, and then between those.
        _line = HunterTracks.Line(life, Flat.Of(home), seed, day, (_is.Way * 2 + (_is.Way >= Ways / 2 ? 1 : 0)) * 360.0 / Ways);
    }

    /// <summary>The end of the line, then the spots round it, then stride by stride outwards: how much is wrong there. Null: the game can't say yet.</summary>
    private int? Feels(IWildHost host)
    {
        var end = _line[^1].At;
        if (_at == 0)
        {
            var found = Lies(host, end, home.Y);
            if (found == Probe.No) _is.Then = ", and it ends in the water or nowhere";
            _end = _height;
            return found switch { Probe.Yes => Fog(host, end, "ends"), Probe.No => Nowhere, _ => null };
        }
        if (_at <= Around * s_rings.Length)
        {
            var (ring, spot) = Math.DivRem(_at - 1, Around);
            var far = s_rings[ring];
            var fits = Fits(host, end.Along(spot * 360.0 / Around, far), _end, far * Steepest, out _);
            if (fits == Probe.No) _is.Steep++;
            return fits switch { Probe.Yes => 0, Probe.No => 1, _ => null };
        }
        var at = _line[_line.Count - 1 - (_at - Around * s_rings.Length)].At;
        var goes = Fits(host, at, _height, WildNumbers.StepUp, out var next);
        if (goes == Probe.Yes)
        {
            _height = next;
            return _bad < Shrouded && at == _line[_line.Count / 2].At ? Fog(host, at, "goes") : 0;
        }
        // Behind a wall it goes on, at another height.
        if (goes == Probe.Later || Lies(host, at, _height) == Probe.Later) return null;
        _is.Walls++;
        return Wall;
    }

    /// <summary>The question a home is asked too (<see cref="WildHerds"/>).</summary>
    private int? Fog(IWildHost host, Flat at, string does)
    {
        var shroud = host.Shroud(new(at.X, _height, at.Z));
        if (shroud == Probe.Yes) _is.Then = $", and it {does} in the shroud";
        return shroud switch { Probe.Yes => Shrouded, Probe.No => 0, _ => null };
    }

    /// <summary>The dry ground there, also over a cliff: its height is known from here on.</summary>
    private Probe Lies(IWildHost host, Flat at, double height)
    {
        var found = Fits(host, at, height, 4 * WildNumbers.StepUp, out var y);
        if (found == Probe.No)
        {
            (found, var top, _) = Prowler.Top(host, at, height, Prowler.Highest, wild);
            if (found == Probe.Yes && host.Water(top)) found = Probe.No;
            y = top.Y;
        }
        if (found == Probe.Yes) _height = y;
        return found;
    }

    /// <summary>Whether there is dry ground no more than so much higher or lower.</summary>
    private static Probe Fits(IWildHost host, Flat at, double height, double most, out double y)
    {
        var (found, ground) = host.Awaits(new(at.X, height + most, at.Z), 2 * most);
        y = ground.Y;
        return found == Probe.Yes && host.Water(ground) ? Probe.No : found;
    }
}
