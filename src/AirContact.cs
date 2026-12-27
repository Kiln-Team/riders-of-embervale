// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Something solid that a flying body has met: ground, a wall or a roof, in the open or in a cave.</summary>
/// <param name="Normal">Straight away from it.</param>
/// <param name="Hits">Metres per second it had straight into it.</param>
/// <param name="Alive">A creature or a player: it only slides along them, and never stands on one.</param>
/// <param name="Named">What the game calls it; null where it was only felt.</param>
/// <param name="Step">The server step it happened in, from a game that tells; else 0.</param>
/// <param name="At">Where they touched, from a game that tells. The game carries a body with one ray under its middle, and what that ray meets has this at the
/// body's feet; everything else it meets with its shape, and that begins half a metre higher.</param>
/// <param name="Carries">It is under its feet, and not only at its body: the game lets it stand there.</param>
internal readonly record struct AirMet(Vector3 Normal, double Hits, bool Alive = false, string? Named = null, ulong Step = 0, WorldPosition? At = null, bool Carries = true)
{
    /// <summary>No steeper than 45 degrees.</summary>
    internal bool Flat => !Alive && Normal.Y > 0.7f;
    /// <summary>It can be stood on.</summary>
    internal bool Ground => Flat && Carries;
    internal bool Roof => !Alive && Normal.Y < -0.5f;
    internal string What => (Alive ? "something alive" : Ground ? "the ground" : Flat ? "a top" : Roof ? "a roof" : "a wall") + (Named is null ? "" : $" ({Named})");

    /// <summary>Degrees it goes up along this heading.</summary>
    internal double Slope(double heading)
    {
        var (sin, cos) = Math.SinCos(Flying.Radians(heading));
        return Math.Atan2(-(Normal.X * sin + Normal.Z * cos), Math.Max(0.05, Normal.Y)) * 180 / Math.PI;
    }
}

/// <summary>
/// Feels what a flying body has met, from the one thing that is sure in the open and in a cave alike: the game takes every velocity as it is told, and
/// something solid takes the part that goes into it. So what is missing points straight at it. Nothing is asked of the world. Only for a game that doesn't tell.
/// </summary>
/// <remarks>A wall cuts the body's velocity (flown: 20 m/s gone at one). Flat ground holds the body up with a ray under it, and whether that cuts the
/// velocity too nobody has seen; but there the body doesn't get as far as it was told. So both are looked at.</remarks>
internal sealed class AirContact
{
    /// <summary>Less than this isn't felt, m/s.</summary>
    internal const double Least = 0.8;

    // What the game has done by the time of a reading can be the order before, or the one before that.
    private readonly Vector3[] _told = new Vector3[3];
    private int _known;
    private AirMet? _last;

    internal void Reset() => (_known, _last) = (0, null);

    /// <summary>One reading. An answer only when the one before said the same: a step that got lost is no wall.</summary>
    /// <param name="told">The velocity it was given last.</param>
    /// <param name="real">The velocity it has.</param>
    /// <param name="moved">The velocity its way since the last reading comes to; null when that isn't known.</param>
    internal AirMet? Feel(Vector3 told, Vector3 real, Vector3? moved = null)
    {
        (_told[2], _told[1], _told[0]) = (_told[1], _told[0], told);
        _known = Math.Min(_known + 1, _told.Length);
        var before = _last;
        _last = _known < _told.Length ? null : Cut(real) ?? (moved is { } way ? Cut(way) : null);
        return _last is { } now && before is { } was && Vector3.Dot(now.Normal, was.Normal) > 0.7f ? now : null;
    }

    private AirMet? Cut(Vector3 real)
    {
        var order = _told[0];
        foreach (var told in _told)
            if ((told - real).LengthSquared() < (order - real).LengthSquared()) order = told;
        // Orders that change fast can stand for a part of what is missing.
        var changes = Math.Max((_told[0] - _told[1]).Length(), (_told[1] - _told[2]).Length());
        var gone = order - real;
        var missing = gone.Length();
        if (!(missing > Least + 0.5 * changes)) return null;
        var into = gone / missing;
        // Something solid leaves nothing that goes into it (it may push out what was in it already), and it can't take more than was there.
        var (had, left) = (Vector3.Dot(order, into), Math.Max(0, Vector3.Dot(real, into)));
        return !(had > Least + 0.5 * changes) || left > 0.35 * had + 0.3 ? null : new AirMet(-into, had - left);
    }
}
