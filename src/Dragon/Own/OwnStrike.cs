// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the fire of a tamed dragon comes down on.</summary>
internal enum OwnStruck : byte
{
    /// <summary>Ground one could stand on: it catches fire.</summary>
    Ground,
    /// <summary>Whatever else the world is made of: a wall, a roof from below, a rock face.</summary>
    Wall,
}

/// <summary>Where the fire of a tamed dragon strikes in one step (<see cref="IOwnRideHost.Strikes"/>).</summary>
/// <param name="At">The place, on the surface: the first thing on the way of the jet, ground or building. The game says neither what it is made of nor how it is inclined.</param>
/// <param name="Way">The way the jet goes there, one metre long.</param>
/// <param name="Far">Metres from her mouth.</param>
/// <param name="What">What it strikes.</param>
/// <param name="Seconds">Seconds since the step before.</param>
internal readonly record struct OwnStrike(WorldPosition At, Vector3 Way, float Far, OwnStruck What, double Seconds)
{
    /// <summary>The ground under her own feet: it burns there, and nothing is dug.</summary>
    internal bool Spares { get; init; }
}
