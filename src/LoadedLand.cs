// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The ground and the walls as the server has them loaded round its players, read directly. A ray (<see cref="Queries.RaycastVoxels"/>) loads the air on its way in pieces
/// of 8 m, one with every question, and says "NotLoaded" until it is through: 240 m take thirty questions, and a dragon that asks once never gets an answer. This one knows at once,
/// takes nothing of the rays all mods share, and sees the same: terrain and buildings.</summary>
internal class LoadedLand
{
    /// <summary>The ground under a place, at most <see cref="Queries.MaxRayLength"/> down. Null: this Kiln can't tell.</summary>
    public virtual GroundHeightReading? Under(WorldPosition from, double down) =>
        Capabilities.Is("queries.cells") && Queries.CellsAvailable ? Queries.GroundHeight(WorldKind.Server, from, down) : null;

    /// <summary>What is on the line between two places, at most <see cref="Queries.MaxCastLength"/> apart. Null: this Kiln can't tell.</summary>
    public virtual ShapeCastReading? Between(WorldPosition from, WorldPosition to) =>
        Capabilities.Is("queries.cells") && Queries.CellsAvailable ? Queries.ShapeCast(WorldKind.Server, from, to, CastShape.Ball(0)) : null;

    /// <summary>The ground under a place, however far down. Null: not all of the way is loaded, or this Kiln can't tell.</summary>
    public (bool Found, double Height)? Ground(WorldPosition from, double down)
    {
        var bottom = Math.Max(from.Y - down, 0.25);
        for (var y = from.Y; y > bottom; y -= Queries.MaxRayLength)
        {
            if (Under(new(from.X, y, from.Z), Math.Min(y - bottom, Queries.MaxRayLength)) is not { Ok: true } said) return null;
            // A place in the rock has no ground under it. Further down it is what the last look just didn't reach.
            if (said.Found) return said.Inside && y >= from.Y ? (false, 0) : (true, said.Height);
        }
        return (false, 0);
    }

    /// <summary>The first thing on the line between two places, however far they are apart; no place when it is free. Null: not all of the way is loaded, or this Kiln can't tell.</summary>
    public (bool Free, WorldPosition At)? Line(WorldPosition from, WorldPosition to)
    {
        var (x, y, z) = (to.X - from.X, to.Y - from.Y, to.Z - from.Z);
        var parts = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(x * x + y * y + z * z) / (Queries.MaxCastLength - 1)));
        var a = from;
        for (var i = 1; i <= parts; i++)
        {
            var share = (double)i / parts;
            var b = i == parts ? to : new WorldPosition(from.X + x * share, from.Y + y * share, from.Z + z * share);
            if (Between(a, b) is not { Ok: true } said) return null;
            if (said.Hit) return (false, said.Stop);
            a = b;
        }
        return (true, default);
    }
}
