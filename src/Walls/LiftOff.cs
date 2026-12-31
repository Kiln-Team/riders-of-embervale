// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Rock that no ray has seen holds up the whole thickness of its body, and over an edge the game keeps its feet on what lies up to a quarter of its width beside them. It lifts itself off until it gets past,
/// its way waits for it, and then it settles again.
/// </summary>
/// <param name="told">Where its feet are as it begins.</param>
internal struct LiftOff(WorldPosition told)
{
    /// <summary>Its way waits while it is further behind than this.</summary>
    private const double Lags = 0.3;
    private WorldPosition _told = told, _before = told, _first = told;
    /// <summary>How far it is off the rock now.</summary>
    internal float By { get; private set; }

    /// <summary>Once a step, with where its feet really are. Position orders run one step after the reading, and up to two and a half on a server that takes long and short steps in turn:
    /// feet that nothing holds are somewhere on the way through the last three.</summary>
    /// <returns>Whether it is held up, so that its way has to wait.</returns>
    internal bool Behind(WorldPosition feet, Clings how, double seconds)
    {
        var lags = Math.Min(Beside(feet, _before, _told), Beside(feet, _first, _before));
        By = Math.Clamp(By + (float)((lags > 0.05 ? how.Speed : -how.Speed / 5) * seconds), 0, how.Length);
        return lags > Lags;
    }

    /// <summary>Where to send its feet for this place on its way.</summary>
    internal WorldPosition Off(WorldPosition place, Vector3 outward)
    {
        (_first, _before) = (_before, _told);
        return _told = WallSense.Add(place, outward * By);
    }

    private static double Beside(WorldPosition feet, WorldPosition from, WorldPosition to)
    {
        var (way, at) = (WallSense.Delta(to, from), WallSense.Delta(feet, from));
        var share = way.LengthSquared() > 1e-8f ? Math.Clamp(Vector3.Dot(at, way) / way.LengthSquared(), 0, 1) : 0;
        return (at - way * share).Length();
    }
}
