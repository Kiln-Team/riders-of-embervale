// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A den owns its vent even when another den shares a shelf. Positions and distances are in three dimensions.</summary>
internal sealed class Vents
{
    private readonly Dictionary<int, WorldPosition> _places = [];
    private int _last;

    internal int Add(WorldPosition at)
    {
        _places.Add(++_last, at);
        return _last;
    }

    internal void Remove(int id) => _places.Remove(id);

    internal bool Near(WorldPosition at, double metres)
    {
        foreach (var place in _places.Values)
            if (place.DistanceTo(at) <= metres) return true;
        return false;
    }

    // Loaded half-metre cells only. Once per look under the body and on four sides of it,
    // so standing on the safe bank works. No loading rays or scan of the world.
    internal static bool ByLava(WorldPosition at, int lava, double bank, Func<WorldPosition, double, GroundHeightReading?> under)
    {
        var above = at with { Y = at.Y + bank };
        return Hot(above) || Hot(above with { X = at.X + bank }) || Hot(above with { X = at.X - bank })
            || Hot(above with { Z = at.Z + bank }) || Hot(above with { Z = at.Z - bank });

        bool Hot(WorldPosition p) => under(p, bank * 2) is { Ok: true, Found: true, Inside: false } floor && (floor.Voxel & 0xff) == lava;
    }
}
