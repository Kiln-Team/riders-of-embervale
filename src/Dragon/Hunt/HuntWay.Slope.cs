// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Down into her charge (<see cref="RageCourse"/>): along a slope, until her first foot tears the ground, and out of that very picture the charge goes on. The clip has all of that way itself (`rage_land`).</summary>
internal sealed partial class HuntWay
{
    private static readonly IReadOnlyList<DragonCarry> s_slope = DragonTables.Of("rage_land")!.Carried;
    /// <summary>So many seconds it takes.</summary>
    internal static readonly float SlopesIn = s_slope[^1].At;
    /// <summary>In so many of them what is left of how she flew before goes over into it.</summary>
    private const float SlopesOver = 0.35f;

    /// <summary>She is on that way, or has come down on it and still stands there.</summary>
    internal bool Slopes { get; private set; }

    /// <summary>Where the point she turns about has to be as it begins, and how fast she has to be there, to stand on that place afterwards and look that way.</summary>
    internal static (Vector3 At, Vector3 Comes) SlopeFrom(Vector3 feet, Vector3 looks)
    {
        var (first, next) = (s_slope[0], s_slope[1]);
        return (OnTheSlope(feet, looks, 0), (looks * (next.Ahead - first.Ahead) + Vector3.UnitY * (next.Up - first.Up)) / (next.At - first.At));
    }

    /// <summary>And where it is so many seconds later.</summary>
    internal static Vector3 OnTheSlope(Vector3 feet, Vector3 looks, double t) => Carried(feet, YawOf(looks), At(s_slope, Math.Min(t, SlopesIn)));

    private DragonOrder DownTheSlope(float seconds, Vector3 at)
    {
        var over = DragonFlight.Soft((float)_in / SlopesOver);
        // No step sooner still, as in her dive: as this clip begins, this clock already stands at the end of that step.
        _velocity = Keeps(t => OnTheSlope(_feet, _lands, t), _in, seconds, at, 0);
        Yaw = _began.Yaw + Off(_began.Yaw, YawOf(_lands)) * over;
        return Hangs(seconds, _began.Bank * (1 - over), float.Lerp(_began.Nose, At(s_slope, Math.Min(_in + seconds, SlopesIn)).Nose, over));
    }
}
