// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// <c>parts.swims.dive</c>: it goes under. Crouch held, afloat, takes it down, under water it swims where its rider looks, and Jump brings it up
/// (<see cref="Diving"/>). Such an animal's graph has flight roles: it is Kiln's controlled flight that moves it under water (<see cref="Dives"/>).
/// </summary>
internal sealed class Dive
{
    /// <summary>Metres per second under water, without and with Sprint.</summary>
    internal double Speed { get; }
    internal double Sprint { get; }
    /// <summary>Metres per second straight up with Jump and straight down with Crouch.</summary>
    internal double Climb { get; }
    /// <summary>Metres under the height it floats at, at most.</summary>
    internal double Deep { get; }
    /// <summary>Seconds its rider stays under, and seconds afloat until they have all of that back.</summary>
    internal double Air { get; }
    internal double AirBack { get; }
    /// <summary>The state of its clip under water; null where it has none, and <c>swim</c> shows.</summary>
    internal uint? Clip { get; }

    internal Dive(MountPart part, uint? clip)
    {
        (Speed, Sprint, Climb) = (Positive(part, "speed"), Positive(part, "sprint"), Positive(part, "climb"));
        (Deep, Air, AirBack) = (Positive(part, "depth"), Positive(part, "air"), Positive(part, "air_back"));
        if (Sprint < Speed) throw part.Wrong("sprint", "is slower than speed");
        Clip = clip;
    }

    private static double Positive(MountPart part, string name) => part.Number(name) is > 0 and var number ? number : throw part.Wrong(name, "has to be more than 0");
}
