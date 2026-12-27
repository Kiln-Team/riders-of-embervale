// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Straight up out of the ground, to where she falls from (<see cref="RageCourse"/>).</summary>
internal sealed partial class HuntWay
{
    /// <summary>What the place she falls from is aside of where she springs, and higher or lower than over even ground.</summary>
    private Vector3 _soars;
    /// <summary>At the top she tips over and falls; otherwise she only hangs there.</summary>
    private bool _falling;

    /// <summary>She springs.</summary>
    /// <param name="top">The place she turns about is there at the top.</param>
    /// <param name="ends">And she looks that way then.</param>
    /// <param name="falls">And falls from there.</param>
    internal void Soars(Vector3 top, float ends, bool falls, Vector3 at, double over = 0)
    {
        if (Part is not (HuntPart.Stands or HuntPart.Goes)) return;
        (_falling, Wanted) = (falls, null);
        _soars = top - at - Vector3.UnitY * RageCourse.High;
        (_tip, _ends, _turnsBy, _began) = ((at, Yaw), ends, Off(Yaw, ends), (Yaw, _bank, _nose));
        Go(HuntPart.Soars);
        _in = over;
    }

    private Vector3 Soaring(double t) => _tip.From + Vector3.UnitY * RageCourse.Up((float)t) + _soars * Aside((float)t);
    private static float Aside(float t) => DragonFlight.Soft((t - RageCourse.Aside) / ((float)RageCourse.Rises - RageCourse.Aside));

    private DragonOrder Soars(float seconds, Vector3 at)
    {
        var t = (float)_in;
        Yaw = _tip.Yaw + _turnsBy * Aside(t);
        _velocity = Keeps(Soaring, _in, seconds, at, 1);
        var level = 1 - DragonFlight.Soft((t - (float)RageCourse.Leaves) / RageCourse.Noses[0].In);
        var nose = _began.Nose * level + RageCourse.Nose(t);
        // She begins to tip over a moment before she is at the top.
        if (_falling && _in - RageCourse.Rises is var since and > TipsOver) nose = TipsNose(since);
        _attitude = Level(Yaw) * Tipped(nose, _began.Bank * level);
        (_bank, _nose) = (_began.Bank * level, nose);
        return new(_velocity, _attitude, _bank, _nose);
    }
}
