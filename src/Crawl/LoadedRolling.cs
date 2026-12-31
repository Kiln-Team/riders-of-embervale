// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The ground and the buildings as the server has them loaded, felt with a ball (<see cref="Queries.ShapeCast"/>). It costs nothing of the rays all mods share.</summary>
internal sealed class LoadedRolling : IRollingLand
{
    internal static readonly LoadedRolling Here = new();

    public Rolled Roll(WorldPosition from, Vector3 way, float radius)
    {
        try
        {
            if (!Capabilities.Is("queries.cells") || !Queries.CellsAvailable) return default;
            var said = Queries.ShapeCast(WorldKind.Server, from, WallSense.Add(from, way), CastShape.Ball(radius));
            return !said.Ok ? default : new(true, said.StartedInside, said.Hit, (float)said.Distance);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return default; }
    }
}
