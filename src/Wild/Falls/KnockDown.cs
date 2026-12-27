// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How an animal throws somebody down (a part "knocks"), on their back if they face it, and on their face if it comes from behind them (a part "behind" in that): two clips of theirs, one after the other, both among <see cref="RiderClips.OnFoot"/>. They go down and lie, and they get up. The clips are
/// told from the place they stood in at the blow, and the animal's own clip goes with them: so both have to be in their places (<see cref="Away"/>). How it goes on: <see cref="Fallen"/>.
/// </summary>
internal sealed class KnockDown
{
    /// <summary>The clip in which they go down, and the one in which they get up.</summary>
    internal string Down { get; }
    internal string Up { get; }
    /// <summary>So many seconds after the blow they begin to get up, and it takes them so long.</summary>
    internal double UpAfter { get; }
    internal double UpFor { get; }
    /// <summary>From so many seconds of that on their feet carry them: whoever walks then is up.</summary>
    internal double WalksAfter { get; }
    /// <summary>Metres from the animal's place to theirs: at the blow, and once it stands over them.</summary>
    internal (double Blow, double Over) Away { get; }
    /// <summary>Metres of even ground they need to lie on, the way they fall.</summary>
    internal double Room { get; }
    /// <summary>They fall the way they face.</summary>
    internal bool Ahead { get; }
    /// <summary>Whoever is struck from behind runs on before its paws for so many seconds. Stopped in the step of the blow they had the paws in their back, and put ahead in one step they hopped out from under them.</summary>
    internal const double RunsOn = 0.07;
    /// <summary>Their feet are stopped so many seconds after the blow.</summary>
    internal double StopsAfter => Ahead ? RunsOn : 0;
    /// <summary>For whoever has their back to it; null: they are turned round to it.</summary>
    internal KnockDown? Behind { get; }

    /// <summary>Degrees the way they fall may be off the way it strikes them: up to that they aren't turned at all.</summary>
    private const double Off = 20;

    /// <param name="faces">The way they face, in degrees; null: nobody knows.</param>
    /// <param name="way">The way it goes.</param>
    internal KnockDown For(double? faces, double way) => Behind is { } behind && faces is { } theirs && Math.Abs(Handling.Off(theirs, way)) < 90 ? behind : this;

    /// <summary>The way they face as they go down: as they stood, as far as that goes with the way the blow pushes them. In degrees, 0 to 360.</summary>
    internal double Yaw(double? faces, double way)
    {
        var falls = Ahead ? way : way + 180;
        return ((falls + Math.Clamp(Handling.Off(faces ?? falls, falls), -Off, Off)) % 360 + 360) % 360;
    }

    internal KnockDown(MountPart part) : this(part, null) { }

    private KnockDown(MountPart part, KnockDown? front)
    {
        Ahead = front is not null;
        if (part.Words("clips") is not [var down, var up]) throw part.Wrong("clips", "has to be two: they go down, and they get up");
        (Down, Up) = (down, up);
        (UpAfter, UpFor) = part.Two("gets_up");
        (WalksAfter, Room) = (part.Number("walks_after"), part.Number("room"));
        Away = part.Two("away");
        if (!(UpAfter > 0 && WalksAfter > 0 && UpFor >= WalksAfter)) throw part.Wrong("gets_up", "has to be after the blow, and to last at least until walks_after");
        if (!(Away.Over > 0 && Away.Blow > Away.Over)) throw part.Wrong("away", "has to be more at the blow than once it stands over them");
        if (!(Room > 0)) throw part.Wrong("room", "has to be more than 0");
        // From behind it stands over them as before: only how they lie is another matter.
        if (front is null && part.Find("behind") is { } behind) Behind = new(behind, this);
    }
}
