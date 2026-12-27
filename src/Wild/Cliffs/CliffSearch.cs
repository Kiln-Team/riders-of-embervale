// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// Looks for a <see cref="CliffRound"/> through the place where an animal sits, a few questions to the game in each step: while somebody feeds it there is time for that. First the ground of a whole round, then whether its
/// cliffs can be leapt, and at last whether anything solid stands in the way. Nobody waits for it: <see cref="Found"/> is the best one so far.
/// </summary>
/// <param name="from">Where it sits.</param>
/// <param name="yaw">The way it faces, in degrees: the rounds that begin there come first, for it has to turn least for them.</param>
internal sealed class CliffSearch(RunLife run, CliffLife cliffs, WildLife life, WorldPosition from, double yaw)
{
    private int _tries, _waited;
    // The round it looks at: how high the ground is at each piece, and what has been found free so far.
    private double[]? _heights;
    private int _known, _free;
    private CliffLeap[]? _leaps;
    // What it has cost so far, and why each round it looked at was none for it.
    private int _steps, _places, _rays, _looked;
    private double _seconds;
    private readonly Dictionary<string, int> _why = [];

    internal WorldPosition From => from;
    internal CliffRound? Found { get; private set; }
    /// <summary>It has looked at all of them, or found one that is good enough.</summary>
    internal bool Over { get; private set; }

    private double Length => cliffs.Rounds[_tries / CliffNumbers.Ways];
    /// <summary>Straight on, then to one side and the other by turns, and farther and farther round.</summary>
    private double Yaw => _tries % CliffNumbers.Ways is var way ? yaw + (way % 2 == 0 ? way / 2 : -(way + 1) / 2) * 360.0 / CliffNumbers.Ways : yaw;
    private CliffRound Round => new(Flat.Of(from), Yaw, Length, _leaps ?? []);

    /// <summary>For the log: what it looked at, how long that took, and the round it has found or why there is none.</summary>
    internal string Told
    {
        get
        {
            var cost = $"{_places} places and {_rays} rays in {_steps} steps, {_seconds:0.0} s; {_looked} of {cliffs.Rounds.Length * CliffNumbers.Ways} rounds{(Over ? "" : ", not done yet")}";
            var why = string.Join(", ", _why.OrderByDescending(one => one.Value).Select(one => $"{one.Value} {one.Key}"));
            if (Found is not { } round) return $"{cost}; none found: {(why.Length > 0 ? why : "no round looked at to its end")}";
            var leaps = string.Join(", ", round.Leaps.Select(leap => $"{leap.ToY - leap.FromY:+0.0;-0.0} m after {leap.From:0} m, {leap.Far:0} m far"));
            return $"{cost}; takes one of {round.Length:0} m, first toward {Handling.Off(round.Yaw(0), 0):0} degrees: {leaps}{(why.Length > 0 ? $"; not {why}" : "")}";
        }
    }

    /// <param name="seconds">Since the step before.</param>
    internal void Step(IWildHost host, double seconds)
    {
        (_steps, _seconds) = (_steps + 1, _seconds + seconds);
        var round = Round;
        for (var asks = 0; asks < CliffNumbers.Asks && !Over; asks++)
        {
            var tries = _tries;
            if (Asks(host, round) == Probe.Later)
            {
                if (++_waited > CliffNumbers.Waits) No("where the ground never came");
                return;
            }
            _waited = 0;
            if (_tries != tries && !Over) round = Round;
        }
    }

    /// <summary>One question about the round it looks at. A no ends it.</summary>
    private Probe Asks(IWildHost host, CliffRound round)
    {
        var pieces = (int)Math.Round(Length / CliffNumbers.Piece);
        if (_heights is null) (_heights, _known) = (new double[pieces], 1);
        if (_known == 1) _heights[0] = from.Y;
        var piece = Length / pieces;
        if (_known < pieces)
        {
            var (at, last) = (round.At(_known * piece), _heights[_known - 1]);
            var (found, ground, earth) = host.Top(at, last + cliffs.Up.Most + 1, cliffs.Up.Most + cliffs.Down.Most + 2, life);
            if (found == Probe.Later)
            {
                // Where nobody was yet the ground comes only once it is asked for: so the places after this one come along.
                for (var on = 1; on < CliffNumbers.Asks && _known + on < pieces; on++) host.Top(round.At((_known + on) * piece), last + cliffs.Up.Most + 1, cliffs.Up.Most + cliffs.Down.Most + 2, life);
                return found;
            }
            _places++;
            if (found == Probe.No) return No("with a drop or a wall too high");
            // Never over what somebody has built.
            if (!earth) return No("not on natural ground");
            if (host.Water(ground)) return No("through water");
            _heights[_known++] = ground.Y;
            return Probe.Yes;
        }
        if (_leaps is null)
        {
            _leaps = Leaps(_heights, piece, run, cliffs);
            if (_leaps is null) return No("too steep to run or leap");
            if (_leaps.Length == 0) return No("without a cliff");
            if (_leaps.Length <= (Found?.Leaps.Count ?? 0)) return No("no better than the one found");
        }
        if (_free < pieces + _leaps.Length)
        {
            var free = _free < _leaps.Length ? IsOpen(host, round, _leaps[_free]) : IsOpen(host, round, _free - _leaps.Length, piece);
            if (free == Probe.Later) return free;
            _rays++;
            if (free == Probe.No) return No("with something in the way");
            _free++;
            return Probe.Yes;
        }
        Found = new CliffRound(Flat.Of(from), Yaw, Length, _leaps);
        if (_leaps.Length >= CliffNumbers.Enough) Over = true;
        return Next();
    }

    private Probe No(string why)
    {
        _why[why] = _why.GetValueOrDefault(why) + 1;
        return Next();
    }

    private Probe Next()
    {
        (_heights, _leaps, _known, _free, _waited, _looked) = (null, null, 0, 0, 0, _looked + 1);
        if (++_tries >= cliffs.Rounds.Length * CliffNumbers.Ways) (Over, _tries) = (true, 0);
        return Probe.No;
    }

    private Probe IsOpen(IWildHost host, CliffRound round, int nth, double piece)
    {
        // Inside a leap nothing runs.
        if (_leaps!.Any(leap => nth * piece > leap.From - piece / 2 && nth * piece < leap.To - piece / 2)) return Probe.Yes;
        WorldPosition Chest(int n)
        {
            var at = round.At(n * piece);
            return new(at.X, _heights![n % _heights.Length] + RunNumbers.Chest, at.Z);
        }
        return host.Clear(Chest(nth), Chest(nth + 1));
    }

    /// <summary>From where it takes off to the highest point of its way, and from there to where it lands.</summary>
    private static Probe IsOpen(IWildHost host, CliffRound round, CliffLeap leap)
    {
        var top = leap.Speed * Math.Sqrt(2 * leap.High / Leaping.Gravity);
        WorldPosition Chest(double metres)
        {
            var at = round.At(leap.From + metres);
            return new(at.X, leap.HeightAt(metres) + RunNumbers.Chest, at.Z);
        }
        var up = host.Clear(Chest(0), Chest(top));
        return up == Probe.Yes ? host.Clear(Chest(top), Chest(leap.Far)) : up;
    }

    /// <summary>The leaps on a round with this ground, each piece as long as the others and the last one before the first: none where it can run all the way. Null: it can neither run nor leap there.</summary>
    internal static CliffLeap[]? Leaps(double[] heights, double piece, RunLife run, CliffLife cliffs)
    {
        double At(int n) => heights[n % heights.Length];
        bool Runs(int n) => Math.Abs(At(n + 1) - At(n)) <= CliffNumbers.Bump * piece / CliffNumbers.Piece;
        var leaps = new List<CliffLeap>();
        for (int n = 0, runs = 0; n < heights.Length;)
        {
            if (Runs(n))
            {
                (n, runs) = (n + 1, runs + 1);
                continue;
            }
            if (Over(n, runs) is not var (leap, lands)) return null;
            leaps.Add(leap);
            (n, runs) = (lands, 0);
        }
        return leaps.Count <= cliffs.Most ? [.. leaps] : null;

        // Over the edge behind this piece: the shortest leap that does it.
        (CliffLeap Leap, int Lands)? Over(int edge, int runs)
        {
            for (var pieces = (int)Math.Ceiling(cliffs.Far.Least / piece); pieces * piece <= cliffs.Far.Most; pieces++)
                for (var before = 1; before <= CliffNumbers.Before; before++)
                {
                    var (takes, lands) = (edge - before, edge - before + pieces);
                    // The place where it all begins stays ground to run on.
                    if (runs - before < CliffNumbers.RunUp || lands <= edge || lands + CliffNumbers.Lands > heights.Length) continue;
                    var rises = At(lands) - At(takes);
                    var (least, most) = rises > 0 ? cliffs.Up : cliffs.Down;
                    if (Math.Abs(rises) < least || Math.Abs(rises) > most) continue;
                    if (!Enumerable.Range(lands - 1, CliffNumbers.Lands + 1).All(Runs)) continue;
                    var leap = new CliffLeap(takes * piece, At(takes), lands * piece, At(lands), Math.Max(run.High, rises + CliffNumbers.Over));
                    if (leap.Speed < run.Speed * CliffNumbers.Slowest || leap.Speed > run.Speed * CliffNumbers.Fastest) continue;
                    // The edge may be anywhere in a piece: at its beginning its feet have to be over what is at its end already, and at its end over what was at its beginning.
                    if (Enumerable.Range(1, pieces - 1).All(k => leap.HeightAt((k - 1) * piece) >= At(takes + k) + (k == 1 && At(takes + 1) <= At(takes) + 0.5 ? -0.5 : CliffNumbers.Clears)
                        && leap.HeightAt(k * piece) >= At(takes + k - 1) + CliffNumbers.Clears)) return (leap, lands);
                }
            return null;
        }
    }
}
