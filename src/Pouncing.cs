// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// A leap at an enemy under way (<see cref="Spring"/>). From the press until its rider has the reins again it says itself where the body goes: off, along an arc that comes down just short of the enemy wherever that
/// has gone to meanwhile, and after the blow the way its clip was drawn for. Who is hit and what of it says <see cref="HorseBlows"/>. Nothing here knows the game.
/// </summary>
internal sealed class Pouncing(Spring how)
{
    /// <summary>A jump that hasn't left the ground after so many seconds doesn't come.</summary>
    private const double Waits = Reins.HopWaits + JumpWatch.TakeOffSeconds;
    /// <summary>So much longer than it meant to be in the air: it went over an edge, and falls as any animal does.</summary>
    private const double Late = 0.4;
    /// <summary>Degrees a second it turns to its enemy.</summary>
    private const double Turns = 300;
    /// <summary>For the last of the way it keeps the speed it has.</summary>
    private const double Settled = 0.08;
    /// <summary>Metres a second that no enemy runs.</summary>
    internal const double Quickest = 15;
    /// <summary>Metres an enemy may stand above or below it.</summary>
    internal const double Steepest = 2.5;
    /// <summary>The game says some steps after the blow what became of the enemy. Until then it stands still: both ends have the same pictures for so long.</summary>
    internal const double Answers = 0.08;

    private enum Part { None, Off, Air, End }
    private Part _part;
    private double _since, _takes, _up, _speed, _yaw;
    /// <summary>As <see cref="_since"/>, but only as long as the game really moved its body meanwhile (<see cref="SaddleTick.Moved"/>): its way through the air goes by that. By the clock a slow server's leap would
    /// be half as high and come down short of the enemy.</summary>
    private double _went;
    private PounceEnd? _end;
    private bool _open, _on;
    /// <summary>Where the enemy was in the last step and how it moves, metres a second; with nobody there the place it leaps to.</summary>
    private WorldPosition _spot;
    private Vector2 _runs;

    internal bool Busy => _part != Part.None;
    /// <summary>What its body shows; 0: nothing of this.</summary>
    internal uint Look => _part switch { Part.None => 0, Part.End => _end!.Clip.State, Part.Air when _since >= how.Up.Seconds => how.Flies.State, _ => how.Up.State };
    /// <summary>What its rider sits through: one clip for all of the way there.</summary>
    internal uint Seat => _part switch { Part.None => 0, Part.End => _end!.Clip.State, _ => how.Up.State };
    /// <summary>Metres per second it goes; below 0: back.</summary>
    internal double Speed => _part == Part.End ? _open ? 0 : _end!.SpeedAt(_since, _speed, _on) : _speed;
    /// <summary>The blow has fallen, and what became of the enemy isn't said yet.</summary>
    internal bool Open => _part == Part.End && _open;
    /// <summary>Seconds since the blow.</summary>
    internal double Since => _since;

    /// <summary>What the body is told in this step.</summary>
    internal HandlingOrder Order { get; private set; }

    /// <param name="target">Whom it leaps at; null: nobody is there, and it leaps as it stands.</param>
    internal void Begin(in RideStep step, WorldPosition? target)
    {
        (_part, _since, _went, _yaw, _end, _open, _on, _runs) = (Part.Off, 0, 0, step.YawDegrees, null, false, false, default);
        var (sin, cos) = Math.SinCos(_yaw * Math.PI / 180);
        _spot = target ?? new(step.At.X + sin * (how.Alone + how.Near), step.At.Y, step.At.Z + cos * (how.Alone + how.Near));
        Aims(step);
        Tells(jump: true);
    }

    /// <summary>One step of it.</summary>
    /// <returns>It came down in this step: now the blow falls, and <see cref="Ends"/> has to be told how it ends.</returns>
    internal bool Tick(in RideStep step, WorldPosition? target)
    {
        var moves = SaddleTick.Moved(step.Seconds);
        (_since, _went) = (_since + step.Seconds, _went + moves);
        Sees(moves, target);
        var airborne = step.Gait == HorseGait.Airborne;
        if (step.Gait == HorseGait.Swimming) return Drop();
        switch (_part)
        {
            case Part.Off when airborne:
                (_part, _since, _went) = (Part.Air, 0, 0);
                Aims(step);
                break;
            case Part.Off when _went > Waits:
                return Drop();
            case Part.Off:
                break;
            case Part.Air when !airborne:
                return true;
            case Part.Air when _went > _takes + Late:
                return Drop();
            case Part.Air:
                Chases(step);
                break;
            case Part.End:
                _on = step.Moves;
                if (airborne || _since >= _end!.Lasts || !_open && _since >= _end.Free && step.Moves) return Drop();
                break;
        }
        Tells(jump: false, moves, airborne);
        return false;
    }

    /// <summary>How it ends. Said again, once the game has answered, with another end: then that one begins.</summary>
    /// <param name="open">The answer isn't there yet.</param>
    internal void Ends(PounceEnd end, bool open)
    {
        if (_part != Part.End) (_part, _since) = (Part.End, 0);
        (_end, _open) = (end, open);
        Tells(jump: false);
    }

    /// <summary>Nothing is left of it.</summary>
    /// <returns>Always false.</returns>
    internal bool Drop()
    {
        (_part, _end, Order) = (Part.None, null, default);
        return false;
    }

    /// <summary>The enemy doesn't wait for it. One that is gone stays for it where it was last.</summary>
    /// <param name="seconds">For which the game moved everybody in this step.</param>
    private void Sees(double seconds, WorldPosition? target)
    {
        if (target is not { } at || seconds <= 0) return;
        Vector2 went = new((float)((at.X - _spot.X) / seconds), (float)((at.Z - _spot.Z) / seconds));
        // Somebody who was carried off didn't run.
        (_runs, _spot) = (went.Length() <= Quickest ? went : default, at);
    }

    /// <summary>Where the enemy will be in so many seconds.</summary>
    private WorldPosition In(double seconds) => _spot with { X = _spot.X + _runs.X * seconds, Z = _spot.Z + _runs.Y * seconds };

    /// <summary>How long it will be in the air, how fast and how high.</summary>
    private void Aims(in RideStep step)
    {
        _takes = Takes(step.At, _spot);
        // Once more, with the way they go meanwhile.
        _takes = Takes(step.At, In(_takes));
        _speed = Math.Min(Way(step.At, In(_takes)) / _takes, how.Fastest);
        _up = Math.Max(0, Leaping.Gravity * _takes / 2 + Math.Clamp(_spot.Y - step.At.Y, -Steepest, Steepest) / _takes);
        Faces(step, In(_takes));
    }

    private double Takes(WorldPosition from, WorldPosition to) => Math.Clamp(Way(from, to) / how.Goes, how.Shortest, how.Longest);
    private double Way(WorldPosition from, WorldPosition to) => Math.Max(0, Flat(from, to) - how.Near);

    private void Chases(in RideStep step)
    {
        var left = _takes - _went;
        var there = In(Math.Max(0, left));
        Faces(step, there);
        if (left > Settled) _speed = Math.Min(Way(step.At, there) / left, how.Fastest);
    }

    private void Faces(in RideStep step, WorldPosition at)
    {
        if (Flat(step.At, at) < 0.3) return;
        var off = Math.IEEERemainder(Math.Atan2(at.X - step.At.X, at.Z - step.At.Z) * 180 / Math.PI - _yaw, 360);
        _yaw += Math.Clamp(off, -Turns * step.Seconds, Turns * step.Seconds);
    }

    private void Tells(bool jump, double seconds = 0, bool airborne = false)
    {
        var (yaw, speed) = (_yaw * Math.PI / 180, Speed);
        Vector2 ahead = new((float)Math.Sin(yaw), (float)Math.Cos(yaw));
        // Up as far as the arc says, in the middle of this step; the game takes its own share off again, and coming down is all the game's.
        var up = _up - Leaping.Gravity * _went + Leaping.Gravity * seconds / 2;
        Order = new HandlingOrder(speed == 0 ? default : speed < 0 ? -ahead : ahead, ahead, Math.Abs(speed), jump, airborne, Rise: airborne && _part == Part.Air && up > 0 ? up : null);
    }

    internal static double Flat(WorldPosition from, WorldPosition to) => Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Z - from.Z, 2));
}
