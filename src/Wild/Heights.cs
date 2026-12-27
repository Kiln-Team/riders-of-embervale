// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// <c>parts.herds.heights</c>: an animal that lives on the heights and not on the first meadow that will do. Of all spots of its square it takes the highest that is open enough for it, and only one that
/// lies clearly over the land around: over the middle one of all those spots, by height (<see cref="HeightLook"/>). What the ground of a spot itself has to be like is as for every herd, with numbers of
/// its own, for a hill has less level ground than a valley.
/// </summary>
internal sealed class Heights
{
    /// <summary>So many spots a square is looked through for.</summary>
    internal int Spots { get; }
    /// <summary>Metres the spot lies at least over the land around it.</summary>
    internal double Over { get; }
    /// <summary>As <see cref="WildNumbers.LooksAcross"/>, <see cref="WildNumbers.Slope"/> and <see cref="WildNumbers.MaySlope"/>.</summary>
    internal int Across { get; }
    internal double Slope { get; }
    internal double MaySlope { get; }
    /// <summary>The ground right about the spot, so many metres off, may lie so much higher or lower: it has to stand there and come down there, and a peak that is open from afar can be too steep for that.</summary>
    internal double About { get; }
    internal double Even { get; }

    internal Heights(MountPart part)
    {
        (Spots, Over, Across, Slope, MaySlope) = (part.Whole("spots"), part.Number("over"), part.Whole("across"), part.Number("slope"), part.Number("may_slope"));
        (About, Even) = (part.Number("about"), part.Number("even"));
        if (Spots is < 2 or > 64) throw part.Wrong("spots", "has to be 2 to 64");
        if (Across is not (3 or 5)) throw part.Wrong("across", "has to be 3 or 5");
        if (Over < 0) throw part.Wrong("over", "can't be less than 0");
        if (Slope is <= 0 or > WildNumbers.Wall) throw part.Wrong("slope", $"has to be over 0 and {WildNumbers.Wall} at the most, which is a wall");
        if (MaySlope is < 0 or > 1) throw part.Wrong("may_slope", "has to be 0 to 1");
        if (About is <= 0 or >= WildNumbers.LookApart) throw part.Wrong("about", $"has to be over 0 and under {WildNumbers.LookApart}, where the next looks at the ground are");
        if (Even <= 0) throw part.Wrong("even", "has to be over 0");
    }
}

/// <summary>How high the ground is at each of a square's spots, all of them asked side by side. Each is looked for as <see cref="SpotSearch"/> looks for that of its one spot, from the top of the world down
/// and once more from higher up where that is inside a mountain, but one piece after the other: there are many of them, and what lies under the highest ground nobody has to know.</summary>
internal sealed class HeightLook(IReadOnlyList<Flat> spots)
{
    private sealed class Sky(Flat at)
    {
        internal readonly Flat At = at;
        internal double Top = WildNumbers.SkyTop;
        internal int Piece;
        internal double? Ground;
        /// <summary>There was no ground all the way down. The first time it may only not be there yet.</summary>
        internal bool WasBare;
        internal bool Done;

        internal void From(double top) => (Top, Piece) = (top, 0);
    }

    private readonly Sky[] _skies = [.. spots.Select(at => new Sky(at))];
    private int _next, _rounds;
    private bool _heard;

    internal bool Over { get; private set; } = spots.Count == 0;
    /// <summary>Nothing has come for a long time: whoever asks waits a little.</summary>
    internal bool InVain { get; private set; }

    /// <summary>Goes on asking, each open spot once in a step at the most. Returns how many looks at the ground it took.</summary>
    internal int Step(ISpotHost host, WildLife life, int looks)
    {
        var taken = 0;
        InVain = false;
        for (; taken < looks && _next < _skies.Length; _next++)
        {
            var sky = _skies[_next];
            if (sky.Done) continue;
            taken++;
            var (found, at, _) = host.Top(sky.At, sky.Top - sky.Piece * WildNumbers.SkyPiece, WildNumbers.SkyPiece + 1, life);
            if (found == Probe.Later) continue;
            _heard = true;
            if (found == Probe.Yes) (sky.Ground, sky.Done) = (at.Y, true);
            // It is a mountain, and higher than that.
            else if (sky.Piece == 0 && sky.Top < WildNumbers.SkyHighest && at != default) sky.From(WildNumbers.SkyHighest);
            else if (++sky.Piece == WildNumbers.SkyPieces)
            {
                sky.Done = sky.WasBare;
                sky.WasBare = true;
                sky.From(WildNumbers.SkyTop);
            }
        }
        Over = Array.TrueForAll(_skies, static sky => sky.Done);
        if (_next < _skies.Length) return taken;
        _next = 0;
        if (_heard) _rounds = 0;
        else if (++_rounds >= WildNumbers.AsksInVain)
        {
            (InVain, _rounds) = (true, 0);
            // A few that never answer keep nobody from the others; where hardly one does, the land isn't there yet.
            if (_skies.Count(static sky => sky.Done) * 2 > _skies.Length) (InVain, Over) = (false, true);
        }
        _heard = false;
        return taken;
    }

    /// <summary>The spots that lie so many metres over the land around, the highest first. The land around is the middle one of all spots with ground, by height.</summary>
    internal IReadOnlyList<Flat> Highest(double over)
    {
        double[] all = [.. _skies.Select(sky => sky.Ground).OfType<double>().Order()];
        return all.Length == 0 ? [] : [.. _skies.Where(sky => sky.Ground >= all[all.Length / 2] + over).OrderByDescending(sky => sky.Ground).Select(sky => sky.At)];
    }
}
