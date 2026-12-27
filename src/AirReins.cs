// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Which keys begin a barrel roll.</summary>
[Flags]
internal enum RollKey { None = 0, DoubleTap = 1, DodgeRoll = 2, Both = DoubleTap | DodgeRoll }

/// <summary>
/// Knows from the keys that a rider wants a barrel roll, and to which side. Two ways in: the same side tapped twice, or the game's Dodge Roll with a
/// side held. Steering fast from side to side is neither. It counts in the server's own time.
/// </summary>
internal sealed class RollKeys
{
    /// <summary>From one press to the next, and how short the first one is.</summary>
    internal const double Between = 0.3, Short = 0.2;
    internal const double Pushed = 0.5;

    private double _now, _pressed = double.NegativeInfinity;
    private int _side, _tapped;
    private bool _dodge, _armed;

    /// <summary>One step. -1 or 1 when a roll is asked for in it.</summary>
    internal int Step(double seconds, double side, bool dodge, RollKey keys)
    {
        _now += Math.Max(0, seconds);
        var now = side <= -Pushed ? -1 : side >= Pushed ? 1 : 0;
        var rolls = 0;
        if (now != 0 && now != _side)
        {
            // The other side in between, or a first press that was held, makes it steering.
            if (now == _tapped && _now - _pressed <= Between + 1e-6) (rolls, _tapped) = (now, 0);
            else (_tapped, _pressed) = (now, _now);
        }
        else if (now == 0 && _side != 0 && _now - _pressed > Short + 1e-6) _tapped = 0;
        else if (now != 0 && _now - _pressed > Short + 1e-6) _tapped = 0;
        _side = now;
        if ((keys & RollKey.DoubleTap) == 0) rolls = 0;

        // One roll for each press of Dodge Roll, as soon as a side is there as well.
        if (dodge && !_dodge) _armed = true;
        _dodge = dodge;
        if (!dodge) _armed = false;
        if (!_armed || now == 0) return rolls;
        _armed = false;
        return (keys & RollKey.DodgeRoll) != 0 ? now : rolls;
    }

    /// <summary>What is held already asks for nothing.</summary>
    internal void Reset(bool dodge) => (_pressed, _side, _tapped, _dodge, _armed) = (double.NegativeInfinity, 0, 0, dodge, false);
}

/// <summary>What the rider's keys say in one step of a flight.</summary>
/// <param name="Lands">Sneak was tapped.</param>
/// <param name="LetsGo">Jump came with Sneak held: they get off up here.</param>
/// <param name="First">Names of keys that did something for the first time in this flight, for the log.</param>
internal readonly record struct AirKeys(AirWish Wish, bool Lands, bool LetsGo, string? First);

/// <summary>
/// Reads the rider's keys in the air. Sneak comes here as the key is held, whether the player has the game make a toggle of it or not (Kiln's docs, client-game-input.md): every tap of it is a press,
/// and letting go of it asks for nothing.
/// </summary>
internal sealed class AirReins
{
    /// <summary>Jump this soon after Sneak, with Sneak still down, is getting off.</summary>
    private const double Together = 0.6;
    /// <summary>
    /// A tap on Sneak counts so many seconds later, unless Dodge Roll goes down with a side just before or meanwhile: then it was the roll. Both may be on one key.
    /// </summary>
    private const double Unless = 0.08;
    /// <summary>Seconds without anything from them after which a held key counts as let go.</summary>
    internal const double SilentFor = 2;
    private const PlayerInputButtons Watched = PlayerInputButtons.Jump | PlayerInputButtons.Sneak | PlayerInputButtons.Sprint;

    private readonly RollKeys _rolls = new();
    private readonly HashSet<string> _seen = [];
    private ulong _last;
    private double _late, _sneaks = double.PositiveInfinity, _pitch, _tapped = double.NaN, _dodges = double.PositiveInfinity;
    private bool _dodge;
    private Vector2 _stick;
    private PlayerInputButtons _held;
    private double? _yaw;

    /// <summary>Nothing has come from them for a while: what they hold isn't known, and none of it was let go.</summary>
    internal bool IsLate => _late > Reins.LateFor;
    /// <summary>For so long that nobody can go by what they held last: a word of theirs may be lost, or never come.</summary>
    internal bool IsSilent => _late > SilentFor;

    /// <summary>A flight begins. What is held from before is no press.</summary>
    internal void Take(in PlayerInputSample now, bool dodge)
    {
        _last = now.SampleStep;
        (_late, _sneaks, _stick, _yaw, _pitch) = (0, double.PositiveInfinity, default, null, Wings.LevelLook);
        (_tapped, _dodges, _dodge) = (double.NaN, double.PositiveInfinity, dodge);
        _held = now.Held & Watched;
        _rolls.Reset(dodge);
        _seen.Clear();
    }

    internal static RollKey KeysFor(BarrelRoll wanted) => wanted switch { BarrelRoll.Both => RollKey.Both, BarrelRoll.DoubleTap => RollKey.DoubleTap, BarrelRoll.DodgeRoll => RollKey.DodgeRoll, _ => RollKey.None };

    internal AirKeys Read(in PlayerInputSample keys, double seconds, bool dodge, RollKey rolls)
    {
        _sneaks += seconds;
        _dodges = dodge && !_dodge ? 0 : _dodges + seconds;
        _dodge = dodge;
        var (jumps, sneaks, first) = (false, false, default(string));
        if (keys.Status != PlayerInputStatus.Fresh || (keys.Fields & PlayerInputFields.Move) == 0)
        {
            _late += seconds;
            if (_late > Reins.LateFor) (_stick, _held) = (default, _held & PlayerInputButtons.Sneak);
        }
        else
        {
            _late = 0;
            _stick = float.IsFinite(keys.Move.X) && float.IsFinite(keys.Move.Y) ? keys.Move : default;
            if ((keys.Fields & PlayerInputFields.Look) != 0 && keys.Look.LengthSquared() > 0.5f)
            {
                _yaw = Math.Atan2(keys.Look.X, keys.Look.Z) * 180 / Math.PI;
                _pitch = Math.Asin(Math.Clamp(keys.Look.Y / keys.Look.Length(), -1, 1)) * 180 / Math.PI;
            }
            var known = ((keys.Fields & PlayerInputFields.Jump) != 0 ? PlayerInputButtons.Jump : 0) | ((keys.Fields & PlayerInputFields.Sneak) != 0 ? PlayerInputButtons.Sneak : 0) |
                ((keys.Fields & PlayerInputFields.Sprint) != 0 ? PlayerInputButtons.Sprint : 0);
            var held = keys.Held & known;
            var fresh = keys.SampleStep > _last;
            _last = Math.Max(_last, keys.SampleStep);
            var pressed = fresh ? keys.Pressed & known : 0;
            jumps = (pressed & PlayerInputButtons.Jump) != 0;
            if ((pressed & PlayerInputButtons.Sneak) != 0) (sneaks, _sneaks) = (true, 0);
            first = Note(pressed, _held & ~held, keys);
            _held = held;
        }
        double side = Past(_stick.X), forward = Past(_stick.Y);
        var off = jumps && (_held & PlayerInputButtons.Sneak) != 0 && _sneaks <= Together;
        var roll = _rolls.Step(seconds, side, dodge, rolls);
        if (sneaks) _tapped = 0;
        else _tapped += seconds;
        if (off || !double.IsNaN(_tapped) && dodge && Math.Abs(side) >= RollKeys.Pushed && _dodges <= 0.25)
        {
            // The press belongs to that, and is over with it.
            if (!off) _sneaks = double.PositiveInfinity;
            _tapped = double.NaN;
        }
        sneaks = _tapped >= Unless;
        if (sneaks) _tapped = double.NaN;
        return new(new AirWish(forward, side, (_held & PlayerInputButtons.Sprint) != 0, jumps && !off, (_held & PlayerInputButtons.Jump) != 0 && _sneaks > Together, roll, _yaw, _pitch),
            sneaks, off, first);

        static double Past(double v) => Math.Abs(v) <= Reins.DeadZone ? 0 : Math.Clamp(v, -1, 1);
    }

    private string? Note(PlayerInputButtons pressed, PlayerInputButtons released, in PlayerInputSample keys)
    {
        string? line = null;
        foreach (var key in (ReadOnlySpan<PlayerInputButtons>)[PlayerInputButtons.Jump, PlayerInputButtons.Sneak, PlayerInputButtons.Sprint])
        {
            if ((pressed & key) != 0 && _seen.Add($"{key} pressed")) line = Add(line, $"{key} pressed");
            if ((released & key) != 0 && _seen.Add($"{key} released")) line = Add(line, $"{key} released");
        }
        if (keys.Move.LengthSquared() > 0.02f && _seen.Add("Move")) line = Add(line, $"Move {keys.Move.X:0.0},{keys.Move.Y:0.0}");
        if (_yaw is not null && _seen.Add("Look")) line = Add(line, $"Look {_yaw:0}°, up {_pitch:0}°");
        return line;

        static string Add(string? line, string more) => line is null ? more : $"{line}, {more}";
    }
}
