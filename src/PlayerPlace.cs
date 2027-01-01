// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Where the player at this screen stands. Only the tick thread may ask for that (World.Position): so it does once a step, and everybody else goes by its last answer.</summary>
internal sealed class PlayerPlace
{
    private sealed record Place(WorldPosition At);
    private volatile Place? _last;

    /// <summary>Null: there is no player here, or nobody has looked yet. Any thread.</summary>
    internal WorldPosition? At => _last?.At;

    /// <summary>The tick thread, every step.</summary>
    internal void Reads()
    {
        try { _last = Client.HasLocalPlayer && World.Position(Client.LocalPlayer) is { } at ? new(at) : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { _last = null; }
    }
}
