// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The hind legs of a flyer that hang from its croup in the air: they go into a turn or a climb a moment after the body and swing a little past it. The graph lays clips of their own over the looks
/// (art/pegasus/anim/hind.py) and picks them by two numbers of their own, which are the body's, but late. How late is the animal's own (<see cref="HindHang"/>).
/// </summary>
internal sealed class HindLegs(HindHang own)
{
    /// <summary>The numbers' names in the graph: kiln-warhorse:input/legs_turn and legs_climb.</summary>
    internal static readonly uint TurnName = PlayerAnimStates.IdOf(new Guid("a240f9af-3061-523f-b892-4e184f702955")), ClimbName = PlayerAnimStates.IdOf(new Guid("bc646146-fb93-585b-8e90-7d0b788b34a4"));

    /// <summary>A spring from the body's number to the legs': its stiffness and damping, and how many seconds of the body's going over they stay behind at first.</summary>
    internal readonly record struct Hang(double Spring, double Damping, double Behind);
    /// <summary>
    /// Out of a dive they are let down: while their climb is below level and on its way up, a slower spring that doesn't swing past, from <c>Over</c> below level gently back into the one above.
    /// A short dive or a small correction so hardly moves them.
    /// </summary>
    internal readonly record struct LetDown(double Spring, double Damping, double Over);
    /// <summary>After a pause this long they begin where the body is.</summary>
    internal const double Pause = 0.25;

    private Late _turn, _climb;
    private bool _hangs;

    internal float Turn => (float)_turn.At;
    internal float Climb => (float)_climb.At;

    /// <param name="turn">The body's, -1 to 1.</param>
    /// <param name="climb">The body's, -1 to 1.</param>
    /// <param name="dt">Seconds since the last step.</param>
    internal void Step(double turn, double climb, double dt)
    {
        if (!_hangs || dt is not (>= 0 and <= Pause))
        {
            (_turn, _climb, _hangs) = (new(turn), new(climb), true);
            return;
        }
        if (dt < 1e-4) return;
        _turn.Step(turn, own.OnTurn, null, own.Far, dt);
        _climb.Step(climb, own.OnClimb, own.Up, own.Far, dt);
    }

    private struct Late(double at)
    {
        private double _was = at, _speed;
        internal double At { get; private set; } = at;

        internal void Step(double now, in Hang hang, LetDown? up, double far, double dt)
        {
            var goal = now - hang.Behind * (now - _was) / dt;
            _was = now;
            var steps = Math.Max(1, (int)Math.Ceiling(dt * 240 - 1e-6));
            var h = dt / steps;
            for (var i = 0; i < steps; i++)
            {
                var (w, z) = (hang.Spring, hang.Damping);
                if (up is { } slow && goal > At)
                {
                    var most = Math.Clamp(-At / slow.Over, 0, 1);
                    (w, z) = (w + most * (slow.Spring - w), z + most * (slow.Damping - z));
                }
                _speed = (_speed + h * w * w * (goal - At)) / (1 + 2 * z * w * h + w * w * h * h);
                At += h * _speed;
            }
            At = Math.Clamp(At, -far, far);
        }
    }
}

/// <summary>
/// How one animal's hind legs hang (parts.flies.looks.hind_legs of its file, made with its clips: models/pegasus-hind.json is the pegasus's): after a turn, after a climb,
/// how they are let down out of a dive, and how far the clips reach on either number.
/// </summary>
internal sealed record HindHang(HindLegs.Hang OnTurn, HindLegs.Hang OnClimb, HindLegs.LetDown Up, double Far)
{
    internal static HindHang Read(MountPart part)
    {
        var up = part["up"];
        var (over, far) = (up.Number("over"), part.Number("far"));
        if (over <= 0) throw up.Wrong("over", "has to be more than 0");
        if (far <= 0) throw part.Wrong("far", "has to be more than 0");
        return new(Late(part["turn"]), Late(part["climb"]), new(up.Number("spring"), up.Number("damping"), over), far);

        static HindLegs.Hang Late(MountPart one) => new(one.Number("spring"), one.Number("damping"), one.Number("behind"));
    }
}
