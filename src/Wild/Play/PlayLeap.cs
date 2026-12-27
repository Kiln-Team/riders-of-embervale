// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One leap of an animal at a game of its own, from where it stands to a place: a parabola along the ground's straight line, told to its body step by step (<see cref="IPlayHost.Leap"/>).</summary>
/// <param name="high">Metres it rises over the straight way.</param>
internal sealed class PlayLeap(IPlayHost host, double high)
{
    /// <summary>A take-off the game doesn't allow for so long it gives up; and so long after its time it is down in any case.</summary>
    private const double AsksFor = 1, Late = 1.5;

    private double _lasts, _higher, _along, _asks;
    private bool _off;

    /// <summary>The way it goes, in degrees.</summary>
    internal double Way { get; private set; }
    /// <summary>Seconds it has been in the air.</summary>
    internal double Air { get; private set; }
    internal bool Refused { get; private set; }
    /// <summary>Its feet are on the ground again.</summary>
    internal bool Down { get; private set; }

    /// <param name="yaw">The way it faces, for a place right under it.</param>
    internal void Begins(WorldPosition at, WorldPosition to, double lasts, double yaw)
    {
        var (from, goal) = (Flat.Of(at), Flat.Of(to));
        var far = from.To(goal);
        (_lasts, _higher, _along, Way) = (lasts, to.Y - at.Y, far / lasts, far > 0.1 ? from.Toward(goal) : yaw);
        (Air, _asks, _off, Refused, Down) = (0, 0, false, false, false);
    }

    /// <param name="shows">The state of its graph in this step.</param>
    internal void Step(double seconds, uint shows)
    {
        // It is in the air for as long as its body really went: by the clock, one step that hung ended the leap where it had begun, high over the ground.
        seconds = SaddleTick.Moved(seconds);
        var rise = _higher / _lasts + 4 * high / _lasts * (1 - 2 * Math.Clamp(Air / _lasts, 0, 1));
        var (sin, cos) = Math.SinCos(Way * Math.PI / 180);
        // It goes on along the ground until its time is over, and from there on straight down.
        var along = Air < _lasts ? _along : 0;
        var nose = Math.Atan2(rise, Math.Max(_along, 1)) * 180 / Math.PI / 2 * Math.Clamp(Air / 0.1, 0, 1) * Math.Clamp((_lasts - 0.1 - Air) / 0.1, 0, 1);
        var answer = host.Leap(new(new((float)(sin * along), (float)rise, (float)(cos * along)), Way, nose, Air >= _lasts / 2, shows));
        if (_off || answer != LeapAnswer.Refused) (_off, Air) = (true, Air + seconds);
        else _asks += seconds;
        Refused = _asks >= AsksFor;
        Down = _off && (Air > 0.2 && answer == LeapAnswer.Grounded || Air >= _lasts + Late);
    }
}
