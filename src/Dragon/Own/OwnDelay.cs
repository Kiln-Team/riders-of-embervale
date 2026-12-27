// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How old the look of her rider is, for <see cref="OwnPlaces"/>. The game's delay is measured only every ten seconds, and one measurement that happens to fall into a hitch would put the beginning
/// of their look metres back for as long. So the least of the last measurements counts: a connection that gets slower is believed at the second one, one that gets better at once. And while they
/// aim it changes gently: what is in the mark doesn't leap because a number does.
/// </summary>
internal sealed class OwnDelay
{
    private readonly double[] _told = Unknown(new double[OwnNumbers.LateTold]);
    private int _next;
    private double _asksAt = double.NegativeInfinity;

    /// <summary>Seconds; 0 as long as nobody knows, and for whoever plays on their own server.</summary>
    internal double Seconds { get; private set; }

    /// <summary>It is time to ask again (<see cref="Told"/>): not in every step.</summary>
    internal bool Asks(double clock)
    {
        if (clock < _asksAt) return false;
        _asksAt = clock + OwnNumbers.LateAsks;
        return true;
    }

    /// <param name="seconds">The last measurement; null: there is none.</param>
    internal void Told(double? seconds)
    {
        // Also when it isn't a number. What was known before is of a connection that is gone.
        if (seconds is not >= 0) Unknown(_told);
        else _told[_next = (_next + 1) % _told.Length] = Math.Min(seconds.Value, OwnNumbers.AimLate);
    }

    /// <param name="aims">Their look is for the fire: only then a leap would be seen.</param>
    internal void Step(double seconds, bool aims)
    {
        var least = double.PositiveInfinity;
        foreach (var one in _told) least = Math.Min(least, one);
        if (double.IsInfinity(least)) least = 0;
        Seconds = aims ? Handling.Toward(Seconds, least, OwnNumbers.LateGoes * seconds) : least;
    }

    private static double[] Unknown(double[] told)
    {
        Array.Fill(told, double.PositiveInfinity);
        return told;
    }
}
