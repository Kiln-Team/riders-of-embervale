// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What goes through the view of whoever finishes a dragon: one knock as the spear strikes home, and a small one as her breast and her wings strike the ground. With a film it is the film's picture that is knocked, without one their own. What is heard of the scene has a place on her
/// (<see cref="FinishSeen"/>).</summary>
internal sealed class FinishFelt(IDiveScreen screen)
{
    /// <summary>In the axes of the picture, metres: x to the right, y up, z ahead; there in so many seconds, and back in so many more.</summary>
    private static readonly (double At, Vector3 Metres, double Rises, double Falls)[] s_knocks =
        [(FinishSeen.Blow, new(0.025f, -0.085f, 0.03f), 0.05, 0.4), (FinishSeen.Blow + 0.12, new(-0.02f, 0.03f, 0), 0.07, 0.3), (FinishSeen.Sinks + 0.03, new(0, -0.04f, 0), 0.06, 0.45)];
    /// <summary>One that is so long ago isn't made up for.</summary>
    private const double Old = 0.15;

    private double _zero = double.NaN;
    private int _next;

    /// <param name="at">The second of the scene it is; below 0: it begins in so many.</param>
    internal void Begins(EntityId her, float size, double at, double now) => (_zero, _next) = (now - at, 0);

    /// <param name="feels">How much of what goes through their view they want to feel, 0 to 1.</param>
    internal void Step(double now, double feels)
    {
        for (; !double.IsNaN(_zero) && _next < s_knocks.Length && now - _zero >= s_knocks[_next].At; _next++)
        {
            var (at, metres, rises, falls) = s_knocks[_next];
            if (feels > 0 && now - _zero < at + Old) screen.Kicks(now, metres * (float)feels, rises, falls);
        }
    }

    internal void End() => _zero = double.NaN;
}
