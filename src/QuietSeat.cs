// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// The body of a rider who aims on an animal with a back of its own: beside a clip they ride with lies one with the same hips on the same back, and a quiet back and arms (<see cref="RiderClips.QuietOf"/>).
/// Both lie in one state (<see cref="RiderClips.Place"/>), so they go into it at any moment and out of it again: in a gait, while the animal stands, and in the middle of a leap.
/// </summary>
internal sealed class QuietSeat(RiderClips clips)
{
    private string? _seat;

    /// <summary>What their body shows in place of the riding clip, by its whole name; null: that clip itself. Once in every step.</summary>
    /// <param name="pose">The riding clip of this moment (<see cref="RiderPose.Current"/>).</param>
    /// <param name="aims">They hold a weapon up.</param>
    internal string? Step(string pose, bool aims)
    {
        _seat = aims ? clips.QuietOf(pose) : null;
        return _seat is null ? null : clips.Full(_seat);
    }

    /// <summary>It is one that lies beside the riding clip in the same state.</summary>
    internal bool Beside => _seat is not null;

    /// <summary>They don't sit any more.</summary>
    internal void Leaves() => _seat = null;
}
