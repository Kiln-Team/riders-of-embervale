// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a rider does with a ranged weapon in this step.</summary>
/// <param name="Wants">They hold a key that aims.</param>
/// <param name="Aims">The weapon is up: aiming, drawing, shooting.</param>
/// <param name="Aside">Degrees from the horse's nose to where they look, to the right.</param>
/// <param name="Up">Degrees above level.</param>
/// <param name="Hand">The item in hand, by number.</param>
internal readonly record struct AimNow(bool Wants, bool Aims, AimArms Arms, double Aside, double Up, uint Hand, int Health);

/// <summary>Notes an aim that ends, or never begins, while the player still holds its key: one line each, with the reason.</summary>
internal sealed class AimWatch
{
    /// <summary>Seconds a key is down before an aim that didn't begin is one that won't, and after a wound in which it was the wound.</summary>
    internal const double Waits = 0.6, Smarts = 0.3;
    private AimNow _last;
    private double _wanted, _hurt = double.PositiveInfinity;
    private bool _said, _wasUp;

    /// <summary>What to write down, or null. <paramref name="room"/>: the game lets this player stand up here; it is asked only when it matters.</summary>
    internal string? Step(double seconds, in AimNow now, Func<bool> room)
    {
        var last = _last;
        _last = now;
        _hurt = now.Health < last.Health ? 0 : _hurt + seconds;
        if (!now.Wants)
        {
            (_wanted, _said, _wasUp) = (0, false, false);
            return null;
        }
        _wanted += seconds;
        _wasUp |= now.Aims;
        if (now.Aims || _said || now.Arms.Swing() || now.Arms == AimArms.None && !last.Aims) return null;
        if (last.Aims)
        {
            _said = true;
            return "ended early: " + (now.Health <= 0 ? "they died" : now.Hand != last.Hand ? "they took something else in hand" : _hurt <= Smarts ? "they were hurt" : room() ? "the game ended it" : "no room to stand up here");
        }
        if (_wasUp || _wanted < Waits) return null;
        _said = true;
        return "didn't begin: " + (room() ? "the game gives no reason" : "no room to stand up here");
    }

    /// <summary>The seat is over for them, by getting off or by the end of the ride.</summary>
    internal string? Ends(string why)
    {
        var aimed = _last is { Wants: true, Aims: true };
        (_last, _wanted, _said, _wasUp) = (default, 0, false, false);
        return aimed ? "ended early: " + why : null;
    }
}
