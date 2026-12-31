// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One pass at the enemy picked on the press. Only the rider can open the claws. After that the line is theirs.</summary>
internal sealed class StrikePass(DivingStrike how, ISaddleHost world, HorseBlows blows, EntityId rider, EntityId mark, WorldPosition from)
{
    private enum Part { Folded, Open, Hit, Climb, Brake }
    private Part _part;
    private readonly StrikeRoom _room = new(world, from, how.Reach, how.Half, how.Below);
    private double _since, _age, _hitTime, _brakes;
    private WorldPosition? _last;
    private Vector2 _runs;
    private bool _lost;
    internal bool Hits { get; private set; }
    internal bool PullOut { get; private set; }
    internal double Nose { get; private set; }
    internal bool Over => _part == Part.Brake && _since >= how.Brake || _part == Part.Climb && _since >= how.Climb;

    internal (AirLook Look, LeapClip? Clip) Shows(AirLooks looks) => _part switch
    {
        Part.Brake => (AirLook.Brake, null),
        Part.Open or Part.Hit => (AirLook.Unfurl, how.Hit),
        Part.Climb when how.Hit is { } hit && _hitTime > 0 && _since + _hitTime + how.Hold < hit.Seconds => (AirLook.Flap, hit),
        Part.Climb => (AirLook.Flap, how.Out),
        _ when _age < (how.Fold?.Seconds ?? looks.Of(looks.Shows(AirLook.Tuck)).Seconds) => (AirLook.Tuck, how.Fold),
        _ => (AirLook.Stoop, how.Dive),
    };

    private void Begin(Part next)
    {
        if (_part is Part.Folded or Part.Open && next is Part.Climb or Part.Brake)
        {
            // It hit nothing: the breath is spent, but the next dive comes sooner.
            blows.Waits.Shortens(how.Move, how.AfterMiss);
            world.TellWait(rider, how.Move.Slot, blows.Waits.Left(how.Move));
        }
        (_part, _since, PullOut) = (next, 0, false);
    }

    internal Vector3 Step(Flying wings, AirWish wish, WorldPosition feet, Vector3 previous, bool held, bool touched, double? height, double dt)
    {
        var moved = SaddleTick.Moved(dt);
        var at = StrikeRoom.After(feet, previous, moved);
        _room.Look();
        Hits = PullOut = false;
        _since += _part is Part.Folded or Part.Open ? moved : dt;
        if (touched)
        {
            if (_part != Part.Brake) Begin(Part.Brake);
            _brakes = 0;
        }
        if (_part == Part.Hit && _since >= how.Hold) Begin(Part.Climb);
        if (_part == Part.Folded)
        {
            if (_age >= how.Lasts) Begin(Part.Climb);
            else if (!held && _age > 0 || wish.ReinsIn || wish.Hovers)
                Begin(mark.IsNone || _lost || !PullOutInReach(wings, at) ? Part.Climb : Part.Open);
        }
        _age += moved;
        if (_part == Part.Open)
        {
            if (_since > how.Move.Blow.HitAt + how.Window) Begin(Part.Climb);
            else if (_since >= how.Move.Blow.HitAt && blows.Rake(how, _room, mark, at, wings.Heading, wings.Speed))
            {
                _hitTime = _since;
                Begin(Part.Hit);
                Hits = true;
                if (world is IStrikeWorld sky && world.Blows.PositionOf(mark) is { } there)
                    sky.Burst(how.Burst, there with { Y = there.Y + 1 }, wings.Heading);
            }
        }
        if (_part == Part.Hit)
        {
            Nose = 0;
            return default;
        }

        var (yaw, path) = (wings.Heading, wings.Path);
        if (_part == Part.Folded) Guide(wings, wish, at, moved, ref yaw, ref path);
        if (_part == Part.Climb)
        {
            // A hit has caught the fall. On an empty pass give the wings time to open before they climb.
            path = Handling.Toward(_hitTime > 0 ? Math.Max(0, path) : path, how.Up, how.Pitch * moved);
        }
        if (_part != Part.Brake)
        {
            wings.Sweep(yaw, path, moved);
            // Folded it looks twice as far down: that is the height the wings need to level out if nobody pulls.
            var ahead = wings.Velocity;
            if (_part == Part.Folded) ahead.Y += Math.Min(0, ahead.Y);
            var clear = Clear(ahead);
            // Once the rider pulls, round out the dive as the slope rises under the talons.
            if (!clear && _part is Part.Open or Part.Climb && path < 0)
            {
                path /= 2;
                wings.Sweep(yaw, path, 0);
                clear = Clear(wings.Velocity);
                if (!clear)
                {
                    path = 0;
                    wings.Sweep(yaw, path, 0);
                    clear = Clear(wings.Velocity);
                }
            }
            if (clear)
            {
                Nose = Math.Clamp(path, -how.Up, how.Up);
                return wings.Velocity;
            }
            Begin(Part.Brake);
            _brakes = wings.Level;
        }
        // It throws its wings open: level, and slower from step to step. Without room for that it stops above the last safe place.
        var left = Math.Max(0, 1 - _since / how.Brake);
        var speed = _brakes * left * left;
        wings.Sweep(yaw, path / 2, moved, speed);
        if (!Clear(wings.Velocity)) wings.Sweep(yaw, 0, 0, speed);
        if (!Clear(wings.Velocity)) wings.Sweep(yaw, 0, 0, _brakes = 0);
        Nose = 0;
        return wings.Velocity;

        bool Clear(Vector3 order)
        {
            var way = order + world.Blown(blows.Body, order);
            if (height is { } up && up + Math.Min(0, previous.Y * moved + way.Y * SaddleTick.MovesFor) <= how.Below) return false;
            return _room.Free(feet, way, yaw, previous, moved) == Probe.Yes;
        }
    }

    private bool PullOutInReach(Flying wings, WorldPosition at) =>
        _last is { } target && at.DistanceTo(target) <= wings.Speed * (how.Move.Blow.HitAt + how.Window) + how.Move.Blow.Ahead + how.Move.Height;

    private void Guide(Flying wings, AirWish wish, WorldPosition at, double dt, ref double yaw, ref double path)
    {
        var off = Handling.Off(wish.Yaw ?? yaw, yaw);
        var down = Math.Clamp(-wish.Pitch, how.Up, how.Down);
        if (!_lost && !mark.IsNone && world.Blows.PositionOf(mark) is { } foe)
        {
            var far = Pouncing.Flat(at, foe);
            var lead = Math.Min(how.Lead, far / Math.Max(1, wings.Level));
            if (_last is { } last && dt > 0)
            {
                var runs = new Vector2((float)((foe.X - last.X) / dt), (float)((foe.Z - last.Z) / dt));
                if (runs.Length() <= Pouncing.Quickest)
                    _runs = Vector2.Lerp(_runs, runs, (float)(1 - Math.Exp(-dt / how.Lead * 3)));
            }
            _last = foe;
            var dx = foe.X + _runs.X * lead - at.X;
            var dz = foe.Z + _runs.Y * lead - at.Z;
            off = Handling.Off(Math.Atan2(dx, dz) * 180 / Math.PI, yaw);
            var ahead = how.Move.Blow.Ahead;
            if (Math.Abs(off) >= 90 || far > how.Reach) _lost = true;
            else
            {
                var drop = at.Y - foe.Y - how.Below;
                var left = Math.Max(0, Math.Sqrt(dx * dx + dz * dz) - ahead);
                var until = Math.Sqrt(left * left + drop * drop) - how.Move.Blow.Radius;
                PullOut = until <= wings.Speed * how.Cue;
                down = left > how.Move.Blow.Radius
                    ? Math.Clamp(Math.Atan2(drop, left) * 180 / Math.PI, 0, how.Down) : -path;
            }
        }
        else _lost = true;
        var turn = how.Turn * dt;
        yaw += Math.Abs(wish.Side) > 0 ? wish.Side * turn : Math.Clamp(off, -turn, turn);
        path = Handling.Toward(path, -down, how.Pitch * dt);
    }
}
