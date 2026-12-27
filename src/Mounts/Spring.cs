// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// A move on a key that is a leap at an enemy (parts.moves, "springs"): off the ground at once, at whoever is ahead, and down on them with the blow. How it goes on hangs on the blow: the enemy falls, stays
/// standing, or wasn't there. What happens in a ride: <see cref="Pouncing"/>.
/// </summary>
internal sealed class Spring
{
    /// <summary>It leaps at an enemy so many metres away at most, and so many degrees to either side of its nose.</summary>
    internal double Reach { get; }
    internal double Angle { get; }
    /// <summary>The blow falls when the enemy is so many metres ahead of its place: there it wants to come down.</summary>
    internal double Near { get; }
    /// <summary>Metres per second along the ground. A longer way takes longer; it goes faster only for the last of it.</summary>
    internal double Goes { get; }
    internal double Fastest { get; }
    /// <summary>Seconds in the air, at least and at most.</summary>
    internal double Shortest { get; }
    internal double Longest { get; }
    /// <summary>Metres that it leaps with nobody there.</summary>
    internal double Alone { get; }

    /// <summary>What it shows as it goes up, and after that until it is down.</summary>
    internal LeapClip Up { get; }
    internal LeapClip Flies { get; }
    /// <summary>The enemy falls.</summary>
    internal PounceEnd Fells { get; }
    /// <summary>It stays standing.</summary>
    internal PounceEnd Meets { get; }
    /// <summary>Nobody was there.</summary>
    internal PounceEnd Misses { get; }

    private Spring(MountPart part, MountPart mount)
    {
        (Reach, Angle, Near, Alone) = (Positive(part, "reach"), Positive(part, "angle"), Positive(part, "near"), Positive(part, "alone"));
        (Goes, Fastest) = (Positive(part, "goes"), part.Number("fastest"));
        if (!(Fastest >= Goes)) throw part.Wrong("fastest", "can't be below goes");
        var air = part.Numbers("air", 2);
        (Shortest, Longest) = (air[0], air[1]);
        if (!(Shortest > 0 && Longest >= Shortest)) throw part.Wrong("air", "has to be two times above 0, the second no shorter");
        var clips = part["clips"];
        (Up, Flies) = (LeapClip.Read(clips, "up", mount), LeapClip.Read(clips, "flies", mount));
        (Fells, Meets, Misses) = (new(part["fells"], mount), new(part["meets"], mount), new(part["misses"], mount));
    }

    internal static Spring? Read(MountPart? part, MountPart mount) => part is null ? null : new(part, mount);

    internal static double Positive(MountPart part, string name) => part.Number(name) is > 0 and var number ? number : throw part.Wrong(name, "has to be more than 0");
}

/// <summary>How a pounce ends once the blow has fallen. All times are seconds since then, and the way it still goes is the one its clip was drawn for: at another one the paws slide.</summary>
internal sealed class PounceEnd
{
    internal LeapClip Clip { get; }
    /// <summary>It goes on as fast as it came until then, and stands after so many seconds; 0: it stands at once.</summary>
    internal double Runs { get; }
    internal double Stops { get; }
    /// <summary>From then on it goes where its rider wants, if they want to go anywhere.</summary>
    internal double Free { get; }
    /// <summary>It pushes itself off: so many metres back, from one time to another.</summary>
    internal double Back { get; }
    internal double BackFrom { get; }
    internal double BackUntil { get; }
    /// <summary>The last pictures lead back to the first one and aren't shown.</summary>
    internal double Lasts => Clip.Seconds - 0.06;

    internal PounceEnd(MountPart part, MountPart mount)
    {
        Clip = LeapClip.Read(part, "clip", mount);
        (Runs, Stops, Free) = (part.Number("runs", 0), part.Number("stops", 0), part.Number("free"));
        if (!(Runs >= 0 && Stops >= Runs)) throw part.Wrong("stops", "can't be before runs, nor below 0");
        if (!(Free >= 0 && Free <= Lasts)) throw part.Wrong("free", $"has to be 0 to {Lasts}");
        if (!part.Has("back")) return;
        var back = part.Numbers("back", 3);
        (Back, BackFrom, BackUntil) = (back[0], back[1], back[2]);
        if (!(Back > 0 && BackFrom >= Stops && BackUntil > BackFrom)) throw part.Wrong("back", "has to be meters, from when and until when, after it stands");
    }

    /// <summary>How fast it goes so long after the blow, if it came at this speed; below 0: back.</summary>
    /// <param name="on">Its rider wants to go on, and it doesn't slow down for a stop that it won't make.</param>
    internal double SpeedAt(double seconds, double came, bool on)
    {
        if (seconds < Runs || on && Stops > Free) return came;
        if (seconds < Stops) return came * (Stops - seconds) / (Stops - Runs);
        if (Back <= 0 || seconds < BackFrom || seconds >= BackUntil) return 0;
        var (took, share) = (BackUntil - BackFrom, (seconds - BackFrom) / (BackUntil - BackFrom));
        return -Back / took * 6 * share * (1 - share);
    }
}
