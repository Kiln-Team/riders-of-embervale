// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One of her figures as the animator made it: a clip, and how all of her leans and flies in it on top of her way.</summary>
/// <param name="Hard">The same clip, faded into more slowly: for when she beats hard before it.</param>
/// <param name="Acts">The second at which the movement itself can be seen to begin. All before it is the sign of what comes.</param>
internal sealed record DragonFigure(DragonClip Clip, DragonClip Hard, double Acts, IReadOnlyList<DragonLean> Added, IReadOnlyList<(float At, float Share)> Speed)
{
    internal DragonLean Lean(double seconds)
    {
        if (Added.Count == 0) return default;
        var i = Row(Added.Count, n => Added[n].At, seconds);
        var (a, b) = (Added[i - 1], Added[i]);
        var share = Share(a.At, b.At, seconds);
        return new((float)seconds, float.Lerp(a.Nose, b.Nose, share), float.Lerp(a.Inwards, b.Inwards, share), float.Lerp(a.Up, b.Up, share));
    }

    /// <summary>What is left of the speed she came with, or what it grows to. At the end it is what it was, or her way would jump.</summary>
    internal float Goes(double seconds)
    {
        if (Speed.Count < 2) return 1;
        var i = Row(Speed.Count, n => Speed[n].At, seconds);
        var made = float.Lerp(Speed[i - 1].Share, Speed[i].Share, Share(Speed[i - 1].At, Speed[i].At, seconds));
        return float.Lerp(made, 1, DragonFlight.Soft((float)(seconds - Clip.Seconds + DragonRideNumbers.FigureEases) / (float)DragonRideNumbers.FigureEases));
    }

    private static int Row(int count, Func<int, float> at, double seconds)
    {
        var i = 1;
        while (i < count - 1 && at(i) < seconds) i++;
        return i;
    }

    private static float Share(float from, float to, double seconds) => (float)Math.Clamp((seconds - from) / Math.Max(to - from, 1e-6), 0, 1);
}

/// <summary>
/// The clips of the ride by the names of art/dragon/CLIPS.md. How long a figure lasts, when its key is shown, how she leans and how fast she is in it: all of that comes with the clip, out of the
/// animator's file. A figure whose clip isn't made yet is flown by <see cref="DragonRideWay"/>'s own sums, under the wings of her circle.
/// </summary>
internal sealed class DragonRideClips
{
    private static readonly IReadOnlyDictionary<RideFigure, string> s_names = new Dictionary<RideFigure, string>
    {
        [RideFigure.RollLeft] = "roll_left", [RideFigure.RollRight] = "roll_right", [RideFigure.Stop] = "stop", [RideFigure.Surge] = "surge", [RideFigure.Rise] = "rise",
    };

    /// <summary>What there is today.</summary>
    internal static readonly DragonRideClips Made = new(DragonTables.Of);

    private readonly Dictionary<RideFigure, DragonFigure> _figures = [];

    /// <param name="table">The rows of the animator's file; null for a clip that isn't made yet.</param>
    internal DragonRideClips(Func<string, DragonClipRow?> table)
    {
        foreach (var (figure, name) in s_names)
            if (Figure(name) is { } made) _figures[figure] = made;
        Roar = Figure("roar_short");

        DragonFigure? Figure(string name)
        {
            if (table(name) is not { } row) return null;
            var ends = DragonClips.All.FirstOrDefault(c => c.Name == row.To);
            var clip = new DragonClip(name, row.Seconds) { Pushes = row.Pushes, Ends = ends };
            return new(clip, row.Hard is { } hard ? clip with { Shown = hard } : clip, row.Acts ?? DragonRideNumbers.Sign, row.Added, row.Speed);
        }
    }

    /// <summary>She has felt somebody on her neck, and roars.</summary>
    internal DragonFigure? Roar { get; }
    internal IEnumerable<DragonFigure> All => Roar is { } roar ? _figures.Values.Append(roar) : _figures.Values;

    internal DragonFigure? Of(RideFigure figure) => _figures.GetValueOrDefault(figure);

    /// <summary>Seconds from the sign to the end; 0 for a dive, whose length is known only when it is over.</summary>
    internal double Lasts(RideFigure figure) => Of(figure)?.Clip.Seconds ?? figure switch
    {
        RideFigure.RollLeft or RideFigure.RollRight => DragonRideNumbers.Sign + DragonRideNumbers.RollLasts,
        RideFigure.Stop => DragonRideNumbers.Sign + DragonRideNumbers.StopLasts,
        RideFigure.Surge => DragonRideNumbers.Sign + DragonRideNumbers.SurgeLasts,
        RideFigure.Climb => DragonRideNumbers.Sign + DragonRideNumbers.ClimbLasts,
        RideFigure.Rise => DragonRideNumbers.Sign + DragonRideNumbers.RiseLasts,
        _ => 0,
    };

    /// <summary>Seconds of a roll until she has turned over so far, in degrees.</summary>
    internal double Turned(RideFigure roll, float degrees)
    {
        if (Of(roll) is not { } made) return DragonRideNumbers.Sign + DragonRideNumbers.RollLasts * 0.3;
        var at = 0.0;
        while (at < made.Clip.Seconds && made.Lean(at).Inwards < degrees) at += 0.02;
        return at;
    }

    /// <summary>Seconds until the movement itself can be seen: then the key is shown.</summary>
    internal double Acts(RideFigure figure) => figure == RideFigure.Dive ? DragonRideNumbers.HoldAfter : Of(figure)?.Acts ?? DragonRideNumbers.Sign;
}
