// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// What she has spat, as one player hears it burst. Several come down close after one another, one for each of the players, and each as loud as the other would be one long rumble: the one that comes down
/// nearest to this player leads, with a deep blow under it, and the others are softer. Where each comes down is known as it leaves her.
/// One that comes down far off is quieter by more than the game makes it, and dull, or it would seem to have struck right here.
/// </summary>
internal sealed class SpitHeard(IFeltScreen screen)
{
    /// <summary>What comes down within so many seconds of one another is one volley.</summary>
    internal const double Volley = 0.9;
    /// <summary>How loud the others are.</summary>
    internal const double Follows = 0.42;
    /// <summary>One that burst in the air: there is no ground under it.</summary>
    internal const double Aloft = 0.7;
    /// <summary>Metres: up to here a burst is as loud and as bright as it can be, and beyond <see cref="FarOff"/> only what is dull in it is heard.</summary>
    internal const double CloseBy = 9, FarOff = 18;
    /// <summary>How fast it sinks from there on: what is bright in it faster than the deep blow under it.</summary>
    private const double BrightSinks = 1.1, DeepSinks = 0.55;
    /// <summary>It is the same one if it comes down within so many metres of where it was to.</summary>
    private const double SamePlace = 0.5;
    private readonly List<(WorldPosition At, double When)> _all = [];

    internal void Comes(WorldPosition at, double now, double takes)
    {
        _all.RemoveAll(s => s.When < now - 2 * Volley);
        if (takes is > 0 and < 10 && _all.Count < 32) _all.Add((at, now + takes));
    }

    internal void Bursts(WorldPosition at, double now, bool aloft)
    {
        var metres = screen.Here() is { } here ? here.DistanceTo(at) : 0;
        var leads = !aloft && Leads(at, now);
        var loud = aloft ? Aloft : leads ? 1 : Follows;
        if (metres > FarOff) screen.Sounds(DragonKinds.SpatFar, at, loud * Sinks(metres, DeepSinks));
        else screen.Sounds(DragonKinds.SpatBursts, at, loud * Sinks(metres, BrightSinks));
        if (leads) screen.Sounds(DragonKinds.Burst, at, Sinks(metres, DeepSinks));
    }

    private static double Sinks(double metres, double by) => metres <= CloseBy ? 1 : Math.Pow(CloseBy / metres, by);

    private bool Leads(WorldPosition at, double now)
    {
        if (screen.Here() is not { } here) return true;
        var away = here.DistanceTo(at);
        return !_all.Any(s => Math.Abs(s.When - now) < Volley && s.At.DistanceTo(at) > SamePlace && here.DistanceTo(s.At) < away);
    }
}
