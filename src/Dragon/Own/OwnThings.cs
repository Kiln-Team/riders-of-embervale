// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// What stands about on the land she flies over. One look at that goes over everything the server has loaded, a little in each step, and may take a second or two: a dragon has flown past the place by
/// then. So a wide piece of land is looked at as soon as she might want to land, and each search for a place takes what it needs out of that.
/// </summary>
/// <param name="looks">Begins a look at everything between two corners.</param>
internal sealed class OwnThings(Func<Vector3, Vector3, IHuntLook> looks)
{
    /// <summary>Metres to each side of a place ahead of her, and how far ahead that is.</summary>
    internal const float Wide = 440, Ahead = 140;
    /// <summary>Another look begins once she is so far from the middle of the last one, or that is so many seconds old: just after a fast travel the land is still coming in. Until it is there the last
    /// one is still good, but never for longer than the second number.</summary>
    internal const float Moves = 140;
    internal const double Renews = 10, Good = 30;

    private sealed record Piece(Vector3 Min, Vector3 Max, IReadOnlyList<HuntSolid> All, double At);
    private Piece? _known;
    private (Vector3 Min, Vector3 Max, IHuntLook Look)? _looks;
    private double _now;

    /// <summary>This land is known: a search that begins now has its answer before she has flown past.</summary>
    internal bool Knows { get; private set; }

    /// <summary>One step of a look, if one is needed here.</summary>
    internal void Step(double now, Vector3 at, float heading)
    {
        _now = now;
        var middle = at + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(heading)) * Ahead;
        var off = _known is { } known && now - known.At < Good ? DragonPrey.Flat((known.Min + known.Max) / 2 - middle) : float.PositiveInfinity;
        // While she looks at the next piece the last one still does.
        Knows = off < 2 * Moves;
        if (_looks is null && (off >= Moves || now - _known!.At >= Renews))
        {
            var (min, max) = (middle - new Vector3(Wide, OwnRoom.Deep, Wide), middle + new Vector3(Wide, 50, Wide));
            _looks = (min, max, looks(min, max));
            return;
        }
        if (_looks is not { } look || look.Look.Next() is not { } all) return;
        (_known, _looks) = (new(look.Min, look.Max, all, now), null);
    }

    /// <summary>What stands between two corners: at once if that land is known, else in a look of its own.</summary>
    /// <param name="off">Where a place of the world is in the metres of her flight.</param>
    internal IHuntLook Around(Vector3 min, Vector3 max, Func<Kiln.WorldPosition, Vector3> off)
    {
        if (_known is not { } known || _now - known.At > Good || min.X < known.Min.X || max.X > known.Max.X || min.Z < known.Min.Z || max.Z > known.Max.Z) return looks(min, max);
        return new Taken([.. known.All.Where(solid => off(solid.Min) is var from && off(solid.Max) is var to && to.X >= min.X && from.X <= max.X && to.Z >= min.Z && from.Z <= max.Z)]);
    }

    private sealed class Taken(IReadOnlyList<HuntSolid> all) : IHuntLook
    {
        public IReadOnlyList<HuntSolid>? Next() => all;
    }
}
