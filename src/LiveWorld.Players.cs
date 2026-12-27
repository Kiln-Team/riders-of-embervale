// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class LiveWorld
{
    // Kiln applies a teleport several steps later. Keep both ends free of new earth until it answers.
    internal List<WorldPosition> Arrivals { get; } = [];
    internal Func<EntityId, WorldPosition, TeleportOptions, Task<TeleportResult>>? SendPlayer { get; init; }
    internal bool CanPut => SendPlayer is not null || Teleport.Available;

    /// <summary>Keep their X/Z and any air under them. Start low so a cave roof doesn't become their floor.
    /// An origin in rock is a reason to look higher, never a miss. Unknown land is no place to send them.</summary>
    internal WorldPosition? PlayerAt(WorldPosition at)
    {
        try
        {
            for (var up = 0.4; up <= 2 * HuntGround.Deepest + 1; up++)
            {
                var from = at with { Y = at.Y + up };
                double? floor;
                if (Land.Under(from, up + 0.1) is { Ok: true } cells)
                {
                    if (cells.Inside) continue;
                    floor = cells.Found ? cells.Height : null;
                }
                else
                {
                    if (!Capabilities.Is("queries.ground")) return null;
                    var ray = Queries.GroundBelow(from, up + 0.1);
                    if (!ray.Ok) return null;
                    if (ray.Hit is { Distance: <= 0.01 }) continue;
                    floor = ray.Hit?.Position.Y;
                }
                if (floor is { } y && y > at.Y) return at with { Y = y + 0.05 };
                return up < 1 ? at : null;
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { }
        return null;
    }

    internal async Task<TeleportResult?> PutPlayer(EntityId player, WorldPosition at)
    {
        if (!CanPut || PlayerAt(at) is not { } safe) return null;
        var moved = await Put(safe);
        // Another edit can still arrive while the move is in flight. Only correct their actual feet.
        if (moved.Ok && PositionOf(player) is { } feet && feet.DistanceTo(moved.Position) < 0.5
            && PlayerAt(feet) is { } now && now.Y > feet.Y + 0.1) await Put(now);
        return moved;

        async Task<TeleportResult> Put(WorldPosition to)
        {
            Arrivals.Add(to);
            try { return await (SendPlayer ?? Teleport.To)(player, to, new TeleportOptions()); }
            finally { Arrivals.Remove(to); }
        }
    }
}
