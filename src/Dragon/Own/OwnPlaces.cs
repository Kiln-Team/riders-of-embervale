// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Where she has just been. A player looks at a picture that is as old as their connection is slow, and what their look says arrives as late: at 32 m/s the line of a look that came 0.12 s later met the
/// ground 8 m beyond the place in the middle of their screen, along her flight, and not 2.5 (lab harm-16). So the line begins where she was when they saw it (<see cref="OwnNumbers.AimLate"/>).
/// </summary>
internal sealed class OwnPlaces
{
    private readonly record struct Place(double Clock, Vector3 At, Vector3 Pivot);
    /// <summary>Metres a place may be off without her having flown there: a body is put right by that much now and then.</summary>
    private const double Leaps = 4;
    /// <summary>The oldest first, and one step more than is asked for: the time asked for lies between two.</summary>
    private readonly List<Place> _all = [];

    /// <summary>One step.</summary>
    /// <param name="pivot">The point their view goes round there (<see cref="OwnCamera.AimsRound"/>).</param>
    internal void Goes(double clock, Vector3 at, Vector3 pivot)
    {
        // Further than she can fly in that time she was put there: between the two places she never was, and nobody has seen her there.
        if (_all.Count > 0 && _all[^1] is var last && (at - last.At).Length() > OwnNumbers.Fastest * 1.5 * Math.Max(0, clock - last.Clock) + Leaps) _all.Clear();
        _all.Add(new(clock, at, pivot));
        while (_all.Count > 2 && _all[1].Clock <= clock - OwnNumbers.AimLate) _all.RemoveAt(0);
    }

    /// <summary>So many seconds before the last step; the first place there is, if she hasn't been here for so long.</summary>
    internal (Vector3 At, Vector3 Pivot) Ago(double seconds)
    {
        var i = _all.Count - 1;
        // Also when it isn't a number.
        if (!(seconds > 0)) return (_all[i].At, _all[i].Pivot);
        var clock = _all[i].Clock - Math.Min(seconds, OwnNumbers.AimLate);
        while (i > 0 && _all[i].Clock > clock) i--;
        var (one, next) = (_all[i], _all[Math.Min(i + 1, _all.Count - 1)]);
        var share = next.Clock > one.Clock ? (float)Math.Clamp((clock - one.Clock) / (next.Clock - one.Clock), 0, 1) : 0;
        return (Vector3.Lerp(one.At, next.At, share), Vector3.Lerp(one.Pivot, next.Pivot, share));
    }
}
