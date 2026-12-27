// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// One number of a heavy head on its way to where it is wanted: it sets off gently, swings, and comes to rest gently, without going past. A spring alone sets off with a jerk, and a steady speed begins and ends with one.
/// </summary>
/// <param name="quick">Half of the way is done after 2.7 / this, nine tenths after 5.3 / this many seconds, however far it is.</param>
internal sealed class OwnNeck(double quick)
{
    private const double Most = 1 / 120.0;
    private double _fast, _push;

    internal double At { get; private set; }
    /// <summary>How much more of it there is in a second, as it goes now.</summary>
    internal double Fast => _fast;

    /// <summary>It is there, and rests.</summary>
    internal void Is(double at) => (At, _fast, _push) = (at, 0, 0);

    internal double Step(double seconds, double to)
    {
        var parts = Math.Max(1, (int)Math.Ceiling(seconds / Most - 1e-6));
        var dt = seconds / parts;
        for (var i = 0; i < parts; i++)
        {
            _push += dt * quick * (quick * (quick * (to - At) - 3 * _fast) - 3 * _push);
            _fast += dt * _push;
            At += dt * _fast;
        }
        return At;
    }
}
