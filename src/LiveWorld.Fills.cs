// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed partial class LiveWorld
{
    // The cells can rise before the player collider follows them. A runner can still enter the
    // old hole, and even someone already put on top can sink back into it (earth8, 12-27).
    private readonly Queue<(IHuntCells Cells, WorldPosition Bait, WorldPosition At, float Reach, double Until)> _fills = [];
    private readonly HashSet<EntityId> _lifting = [];
    private double _elapsed;

    internal void Raised(IHuntCells cells, WorldPosition bait, Vector3 at, float radius) =>
        _fills.Enqueue((cells, bait, new(bait.X + at.X, bait.Y + at.Y, bait.Z + at.Z), radius + 0.5f, _elapsed + 1.5));

    internal void WatchFills(double seconds, Func<EntityId, bool> held)
    {
        _elapsed += seconds;
        while (_fills.TryPeek(out var old) && old.Until < _elapsed) _fills.Dequeue();
        if (_fills.Count == 0 || !CanPut) return;
        foreach (var who in InGame)
        {
            if (_lifting.Contains(who) || PositionOf(who) is not { } feet) continue;
            foreach (var (cells, bait, at, reach, _) in _fills)
            {
                if (Math.Abs(at.X - feet.X) > reach || Math.Abs(at.Z - feet.Z) > reach || Math.Abs(at.Y - feet.Y) > reach + HuntFlat.Most) continue;
                if (!held(who) && FreshTop(cells, bait, feet) is { } high) _ = Lift(who, feet with { Y = high + 0.08 });
                break;
            }
        }
    }

    private async Task Lift(EntityId who, WorldPosition to)
    {
        _lifting.Add(who);
        try
        {
            if (await PutPlayer(who, to) is { Ok: true }) log.Info($"{who} sank into freshly raised earth and was put on top");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or OperationCanceledException or ArgumentException)
        {
            log.Debug($"Could not lift {who} clear of fresh earth: {e.Message}");
        }
        finally { _lifting.Remove(who); }
    }

    // Read the cells directly. GroundHeight can still be cached from before this wave.
    // Only the continuous layer containing their feet counts. Never climb out through a roof.
    private static double? FreshTop(IHuntCells cells, WorldPosition bait, WorldPosition feet)
    {
        const int height = 14; // seven metres, including headroom
        var corner = cells.Corner;
        var x = (feet.X - bait.X - corner.X) * 2;
        var z = (feet.Z - bait.Z - corner.Z) * 2;
        var bottom = (int)Math.Floor((feet.Y - bait.Y - corner.Y) * 2);
        var box = new CellBox((int)Math.Floor(x) - 1, bottom, (int)Math.Floor(z) - 1, 3, height, 3);
        Span<Voxel> block = stackalloc Voxel[9 * height];
        if (!cells.Read(box, block)) return null;
        Span<double> top = stackalloc double[9];
        for (var i = 0; i < 9; i++)
        {
            var air = false;
            top[i] = bait.Y + corner.Y + bottom * 0.5;
            for (var y = 0; y < height; y++)
            {
                var cell = block[i % 3 + 3 * (y + height * (i / 3))];
                if (cell.IsAir) { air = true; continue; }
                if (air || cell.IsBuilding || y >= height - 4) return null;
                top[i] = bait.Y + corner.Y + (bottom + y + cell.Fill / 255.0) * 0.5;
            }
        }
        if (top[4] <= feet.Y) return null;
        // Interpolate from cell middles, not the highest cell beside somebody on a slope.
        var u = x - box.X - 0.5;
        var v = z - box.Z - 0.5;
        var k = (int)u + 3 * (int)v;
        var high = double.Lerp(double.Lerp(top[k], top[k + 1], u % 1), double.Lerp(top[k + 3], top[k + 4], u % 1), v % 1);
        return high - feet.Y is > 0.42 and <= HuntGround.Deepest ? high : null;
    }
}
