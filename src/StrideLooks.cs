// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// What an animal shows while it does something with its body as its legs go on (<see cref="Cover.Way"/>). Out of the middle of a gait it goes on in step, with a gait that begins it begins, and when it is over the
/// gait goes on in step as well: its rider's clip never stopped. Kiln's graph has a state for each of these, since one is either in step with whatever was there before or begins at its first picture.
/// </summary>
internal sealed class StrideLooks(Func<Legs, Cover.Way?> on)
{
    private Cover.Way? _way;
    private bool _over;

    /// <summary>What it shows now; null: what its legs do.</summary>
    internal LeapClip? Look { get; private set; }

    /// <param name="does">It is at it.</param>
    /// <param name="anew">Its legs began what they do in this step, from the first picture.</param>
    internal LeapClip? Step(bool does, Legs legs, bool anew)
    {
        if (!does && Look is null) return null;
        var way = on(legs);
        if (does)
        {
            if (way is null) Look = null;
            else if (Look is null || _over) Look = anew ? way.Begins ?? way.Stays : way.Stays;
            // A state that is there already doesn't begin again: then the other one does.
            else if (way != _way || anew) Look = anew && way.Begins is { } begins && begins != Look ? begins : way.Stays;
        }
        else if (!_over) Look = anew || way != _way ? null : way?.Out;
        else if (anew || way != _way) Look = null;
        (_way, _over) = (way, !does);
        return Look;
    }

    internal void Drop() => (Look, _way, _over) = (null, null, false);
}
