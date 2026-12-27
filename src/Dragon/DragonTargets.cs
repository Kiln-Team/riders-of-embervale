// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>An invisible target that hangs on one of her joints: a shot that touches her there hits her.</summary>
/// <param name="Slot">The slot of her body that is on that joint (blocks/dragon.bodies.json).</param>
/// <param name="Template">Its entity's template (content/dragon-targets.json).</param>
/// <param name="Counts">A hit there counts so many times.</param>
/// <param name="Boxes">Middle and half size of each of its boxes, in the joint's own axes.</param>
internal sealed record LimbTarget(string Slot, string Joint, Guid Template, DragonLimb Part, double Counts, (Vector3 Middle, Vector3 Half)[] Boxes)
{
    /// <summary>Metres from a place to the nearest of its boxes. 0: inside.</summary>
    /// <param name="off">From the joint, in the joint's own axes.</param>
    internal float Off(Vector3 off) => Boxes.Min(b => Vector3.Max(Vector3.Abs(off - b.Middle) - b.Half, Vector3.Zero).Length());
}

/// <summary>Where one can hit her. The game gives a creature two upright capsules, and those only ever catch her trunk.</summary>
internal static partial class DragonTargets
{
    /// <summary>A hit further than this from every target struck the capsules in her trunk.</summary>
    internal const float Near = 0.6f;

    /// <summary>What a hit struck: the target it is nearest to. Where two of them overlap, the middle that is nearer.</summary>
    /// <param name="there">Where each target of <see cref="All"/> is and how it is turned, measured from the hit. Null: it isn't there.</param>
    internal static LimbTarget? Struck(IReadOnlyList<(Vector3 At, Quaternion Turn)?> there)
    {
        LimbTarget? best = null;
        var (off, middle) = (Near, float.MaxValue);
        for (var i = 0; i < All.Length && i < there.Count; i++)
        {
            if (there[i] is not { } t) continue;
            var place = Vector3.Transform(-t.At, Quaternion.Conjugate(t.Turn));
            var (now, far) = (All[i].Off(place), All[i].Boxes.Min(b => Vector3.Distance(place, b.Middle)));
            if (now > off || now == off && far >= middle) continue;
            (best, off, middle) = (All[i], now, far);
        }
        return best;
    }
}
