// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>On the players' chains (out/dragon/chains/CHAINS.md): she beats against one of them; two tear her down onto her side, and she ploughs through the ground towards the posts and lies there, bound.</summary>
internal sealed partial class HuntWay
{
    private HuntLeash? _leash;
    /// <summary>Where she strikes the ground on her side and where she comes to rest, with her feet, the way she goes there; and how she looked as it began.</summary>
    private (Vector3 Strikes, Vector3 Goes, float Yaw, float Turns) _torn;
    /// <summary>Degrees a second she comes round at most as a chain takes her.</summary>
    private const float LeashTurns = 110;
    /// <summary>So fast she strikes the ground: down.</summary>
    private const float TornDown = 13;

    internal HuntLeash? Leash => Part == HuntPart.Leashed ? _leash : null;
    /// <summary>Seconds since she struck the ground, torn down; less than nothing: she falls.</summary>
    internal double Struck => Part == HuntPart.Torn ? _in - ChainNumbers.FallsFor : Part == HuntPart.Bound ? ChainNumbers.SlidesFor + _in : -1;

    /// <summary>The way she is torn along over the ground, one metre long.</summary>
    internal Vector3 TornGoes => _torn.Goes;

    /// <summary>A chain holds her from now on.</summary>
    internal void Leashes(HuntLeash leash)
    {
        if (Part is not (HuntPart.Rises or HuntPart.Flies or HuntPart.Away or HuntPart.Hovers)) return;
        (_leash, _hung, Wanted) = (leash, false, null);
        Go(HuntPart.Leashed);
    }

    /// <summary>Two of them draw her down, on her side.</summary>
    /// <param name="strikes">Where her feet are as she strikes the ground; from there she slides on to <paramref name="rests"/>.</param>
    internal void Torn(Vector3 strikes, Vector3 rests, Vector3 at)
    {
        var goes = Vector3.Normalize((rests - strikes) with { Y = 0 });
        _torn = (strikes, goes, Yaw, Off(Yaw, YawOf(goes)));
        _feet = strikes;
        _curve = new HuntCurve(at, _velocity, strikes + Vector3.Transform(DragonNumbers.Turns, Level(YawOf(goes))), goes * (float)(ChainNumbers.Slides * 2.2 / ChainNumbers.SlidesFor) - Vector3.UnitY * TornDown, (float)ChainNumbers.FallsFor);
        (_leash, _hung, Wanted) = (null, false, null);
        Go(HuntPart.Torn);
    }

    /// <summary>She has torn herself free and stands.</summary>
    internal void Rights()
    {
        if (Part == HuntPart.Bound) Go(HuntPart.Stands);
    }

    private DragonOrder Leashed(float seconds, Vector3 at)
    {
        var leash = _leash!;
        // What is on its way already is done as this step begins.
        _velocity = leash.Step(seconds, at + OnItsWay(seconds) * seconds, _velocity);
        // Away from the thrower, whatever it does; and round to it as the second one takes her.
        var off = Off(Yaw, YawOf((leash.Holds ? leash.Pivot - at : at - leash.Pivot) with { Y = 0 }));
        var want = Math.Clamp(3 * off, -LeashTurns, LeashTurns);
        _turns += Math.Clamp(want - _turns, -4 * LeashTurns * seconds, 4 * LeashTurns * seconds);
        Yaw += _turns * seconds;
        return Hangs(seconds, 0, 0);
    }

    private DragonOrder Falls(float seconds, Vector3 at)
    {
        var fell = _in - ChainNumbers.FallsFor;
        Yaw = _torn.Yaw + _torn.Turns * DragonFlight.Soft((float)(_in / ChainNumbers.FallsFor));
        if (fell < 0)
        {
            _holds.Ends();
            _velocity = Keeps(t => _curve.At((float)Math.Min(t, _curve.Lasts)), _in, seconds, at, 0);
            return Hangs(seconds, 0, 0);
        }
        _feet = (_torn.Strikes + _torn.Goes * ChainNumbers.Slid(fell)) with { Y = _feet.Y };
        Sinks(seconds);
        Leans(seconds);
        if (fell >= ChainNumbers.SlidesFor) Go(HuntPart.Bound);
        return To(seconds, at);
    }

    private DragonOrder LiesBound(float seconds, Vector3 at)
    {
        Sinks(seconds);
        Leans(seconds);
        _velocity = _holds.Step(Stand, at, OnItsWay(seconds), seconds, 6);
        return Hangs(seconds, _rolls, _tips);
    }
}
