// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the mark in the middle of the rider's picture has in it.</summary>
internal enum OwnMark : byte
{
    /// <summary>They don't aim.</summary>
    None,
    /// <summary>Nothing her fire can reach.</summary>
    Far,
    Ground, Wall, Creature,
    /// <summary>Her fire doesn't get there now: something stands before it, or her neck can't turn so far.</summary>
    Hidden,
}

/// <summary>
/// How a rider aims the fire of their dragon. As long as they hold the key their look belongs to the fire and not to her way: she keeps her course, and what is in the middle of their picture is
/// what burns. Her neck follows as a neck does. One rule for level flight, for a dive and for standing in the air. Nothing of the game; all places are metres from the same point.
/// </summary>
internal sealed class OwnAiming(IOwnFireWorld world)
{
    private const double Most = 1 / 60.0;

    private bool _begun;
    private double _lingers, _lets, _held, _beyond;
    /// <summary>How fast her neck turns, how that changes, and how fast what they aim at goes by as far as she goes along with it: axes, in radians a second.</summary>
    private Vector3 _spin, _push, _goesBy;
    /// <summary>How fast her neck is carried along by what lies still while she flies past it: that is no turn of theirs, and she makes it at once.</summary>
    private Vector3 _carried;
    /// <summary>Where her neck is on its way to.</summary>
    private Vector3 _goes = Vector3.UnitZ;
    /// <summary>Her neck can't turn as far as they look.</summary>
    private bool _short;
    /// <summary>Whom they have in the mark.</summary>
    internal EntityId Marked { get; private set; }
    /// <summary>She stands in the air: then she turns all of herself to what her neck alone doesn't reach.</summary>
    private bool _stands;
    /// <summary>Metres beside the middle of the picture whom they have in the mark stays in it.</summary>
    private double _holds = OwnNumbers.AimHolds;
    /// <summary>What their look added to that in the last moment, each with how long it took: somebody they follow runs, and her neck goes along with them, not after them.</summary>
    private readonly List<(double Took, Vector3 Turn)> _wanted = [];

    /// <summary>Their look is for the fire, and for a moment after it: short breaths one after the other are one aim.</summary>
    internal bool On { get; private set; }
    /// <summary>The way the fire leaves her mouth, one metre long.</summary>
    internal Vector3 Way { get; private set; } = Vector3.UnitZ;
    /// <summary>The same as her neck has it: degrees to the right of where she heads, and up from the horizon. What her nose does counts for how far that may be (<see cref="Limits"/>), not from where:
    /// standing in the air she holds it high, and has to reach what is below her all the same.</summary>
    internal double Side { get; private set; }
    internal double Up { get; private set; }
    /// <summary>And in her own axes, for the poses of her neck (<see cref="OwnHead"/>).</summary>
    internal (double Side, double Height) Poses { get; private set; }
    /// <summary>Metres her fire gets from her mouth, as much of it as there is now.</summary>
    internal double Reaches { get; set; } = OwnNumbers.ReachLeast;
    /// <summary>What they aim at.</summary>
    internal Vector3 Target { get; private set; }
    internal OwnMark Mark { get; private set; }

    /// <summary>What she does with her rider's keys while they aim: everything but the look is as always.</summary>
    /// <param name="aims">Their look is for the fire (<see cref="OwnCharge.Aims"/>).</param>
    internal AirWish Flies(double seconds, in AirWish wish, bool aims, OwnWay way)
    {
        if (aims)
        {
            if (_lets <= 0) _held = way.Path;
            if (!On) _beyond = 0;
            (On, _lingers, _lets) = (true, OwnNumbers.AimLingers, 1);
        }
        else
        {
            if (On && (_lingers -= seconds) <= 0) Ends();
            _lets = Math.Max(0, _lets - seconds / OwnNumbers.AimLetsGo);
            if (_lets <= 0) return wish;
        }
        (_stands, _holds) = (way.Hovers, Math.Max(OwnNumbers.AimHolds, way.Speed * OwnNumbers.AimHoldsFor));
        // Out of a dive she comes level by herself: a look down is a look at what burns, and no way to go.
        _held = way.Hovers ? 0 : Handling.Toward(_held, 0, OwnNumbers.AimLevels * seconds);
        var keeps = Wings.Smooth(_lets);
        var turns = aims ? Math.Clamp(_beyond, -1, 1) * OwnNumbers.AimTurns / OwnNumbers.TurnFollows : 0;
        return wish with
        {
            Yaw = wish.Yaw is { } yaw ? way.Heading + turns + (1 - keeps) * Handling.Off(yaw, way.Heading) : null,
            Pitch = double.Lerp(wish.Pitch, Look(_held), keeps),
        };
    }

    /// <summary>The same on her feet. She keeps a course only as she walks.</summary>
    /// <returns>To which side she has to turn, because her neck doesn't reach what they look at: -1 to her left, 1 to her right; 0: it does.</returns>
    internal int Stands(double seconds, bool aims, bool walks)
    {
        if (aims)
        {
            if (!On) _beyond = 0;
            (On, _lingers) = (true, OwnNumbers.AimLingers);
        }
        else if (On && (_lingers -= seconds) <= 0) Ends();
        (_stands, _holds, _lets) = (!walks, OwnNumbers.AimHolds, 0);
        return aims && Math.Abs(_beyond) > OwnNumbers.AimSteps ? Math.Sign(_beyond) : 0;
    }

    /// <summary>At once, and nothing of it goes on: she comes down to the ground, or nobody sits on her any more.</summary>
    internal void Ends()
    {
        _wanted.Clear();
        Marked = EntityId.None;
        (On, _begun, _lingers, _lets, _beyond, Mark) = (false, false, 0, On ? _lets : 0, 0, OwnMark.None);
    }

    /// <summary>One step of her head.</summary>
    /// <param name="look">Where they look, one metre long.</param>
    /// <param name="pivot">The point their view goes round (<see cref="OwnCamera.Aims"/>): the middle of their picture is on the line from there.</param>
    /// <param name="mouth">Where the fire leaves her mouth.</param>
    /// <param name="poses">Where her head points as it is now, in her own axes.</param>
    /// <param name="free">Her head isn't at the fire: she is in a roll, or shuts her jaws after it. Then it goes on from wherever that takes it.</param>
    internal void Step(double seconds, Vector3 look, Vector3 pivot, Vector3 mouth, Quaternion attitude, (double Side, double Height) poses, IReadOnlyList<OwnFoe> foes, bool free)
    {
        if (!On) return;
        var goesOn = _begun && !free;
        if (!goesOn) (_begun, _spin, _push, _goesBy, _carried, Way) = (true, Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.Normalize(Vector3.Transform(OwnHead.Way(poses.Side, poses.Height), attitude)));
        var back = Quaternion.Inverse(attitude);
        var last = (Target, Mark);
        Sees(look, pivot, mouth, foes);
        var ahead = Vector3.Transform(Vector3.UnitZ, attitude);
        var heads = Math.Atan2(ahead.X, ahead.Z) * 180 / Math.PI;
        var (least, most) = Limits(Math.Asin(Math.Clamp(ahead.Y, -1, 1)) * 180 / Math.PI);
        // The way to the place of the step before, from where she is now. In the sky there is no place: there it is the way that stays.
        var stays = goesOn ? Within(last.Mark is OwnMark.None or OwnMark.Far ? _goes : Wants(last.Target, last.Mark)) : Vector3.Zero;
        var (was, wants) = (_goes, Wants(Target, Mark));
        var goes = _goes = Within(wants);
        _short = Vector3.Dot(goes, wants) < 0.995f;
        Beyond(wants, goes, heads);
        if (!free)
        {
            if (goesOn) Carries(seconds, was, stays);
            Turns(seconds, goes, goesOn ? Along(seconds, stays, goes) : Vector3.Zero);
        }
        else _wanted.Clear();
        Way = Within(Way);
        Poses = OwnHead.Of(Vector3.Transform(Way, back));
        var (side, up) = Angles(Way);
        (Side, Up) = (Handling.Off(side, heads), up);

        Vector3 Wants(Vector3 target, OwnMark mark)
        {
            var way = target - mouth;
            // A wall right before her mouth, or nearer than her neck is long: the way there from her mouth is to the side or back, and she would look round for what is in front of her.
            if (mark != OwnMark.Creature && OwnNumbers.AimNearest - Vector3.Dot(way, look) is > 0 and var near) way += look * near;
            return way.LengthSquared() > 0.01f ? Vector3.Normalize(way) : look;
        }

        Vector3 Within(Vector3 way)
        {
            var (to, high) = Angles(way);
            var off = Handling.Off(to, heads);
            var (near, level) = (Math.Clamp(off, -OwnNumbers.NeckSide, OwnNumbers.NeckSide), Math.Clamp(high, least, most));
            if (near != off || level != high) way = Of(heads + near, level);
            // Leaning over she has no pose for all of that.
            var is_ = OwnHead.Of(Vector3.Transform(way, back));
            var pose = OwnHead.Within(is_.Side, is_.Height);
            return pose == is_ ? way : Vector3.Normalize(Vector3.Transform(OwnHead.Way(pose.Side, pose.Height), attitude));
        }
    }

    /// <summary>How far down and up her neck points it, in degrees from the horizon, with her nose so high: always as far down as in level flight, and in a dive a little below her own way and not up
    /// through her own back.</summary>
    internal static (double Least, double Most) Limits(double nose) => (Math.Min(-OwnNumbers.NeckDown, nose - OwnNumbers.NeckUp), Math.Min(nose, OwnNumbers.NeckUp) + OwnNumbers.NeckUp);

    /// <summary>What became of it: how far the fire comes before it meets something, or nothing (null).</summary>
    internal OwnMark Shows(Vector3 mouth, float? meets)
    {
        if (!On || Mark is OwnMark.None or OwnMark.Far) return Mark;
        var off = Target - mouth;
        var on = Vector3.Dot(off, _goes);
        // Somebody burns beside the jet too (OwnFire): what is shown is what happens. Only her neck's way there doesn't count: her head is heavy, and the mark would go out at every move of the mouse.
        // A little beside it the fire meets flat ground a good deal sooner.
        var creature = Mark == OwnMark.Creature;
        var beside = Turn(_goes, Way).Length();
        return _short && !creature || beside < s_there && meets is { } first && first < on * (1 - 6 * beside) - 2 || (off - _goes * on).Length() > 2.5f + (creature ? (float)OwnNumbers.MarkedMore : 0) + 0.03f * on ? OwnMark.Hidden : Mark;
    }

    /// <summary>The first thing in the middle of their picture.</summary>
    private void Sees(Vector3 look, Vector3 pivot, Vector3 mouth, IReadOnlyList<OwnFoe> foes)
    {
        var far = (float)Reaches + (pivot - mouth).Length();
        var met = world.Meets(pivot, pivot + look * far);
        (Target, Mark) = (met.At ?? pivot + look * far, OwnMark.Far);
        if (met.At is { } at)
        {
            far = (at - pivot).Length();
            // Flat enough to stand on, or not.
            Mark = world.Ground(at + Vector3.UnitY * 0.6f) is { } ground && Math.Abs(ground - at.Y) < 1 ? OwnMark.Ground : OwnMark.Wall;
        }
        // Whom they have in the mark stays in it for a little: flying, their look is always a moment old, and a moment is five metres. Standing it isn't, and whoever they look at now is the one.
        var last = Marked;
        Marked = EntityId.None;
        if (_stands) Marks(OwnNumbers.AimWide, 1, null);
        if (Marked == EntityId.None && last != EntityId.None) Marks(_holds, _holds, last);
        if (Marked == EntityId.None && !_stands) Marks(OwnNumbers.AimWide, 1, null);
        if ((Target - mouth).Length() > Reaches) Mark = OwnMark.Far;

        void Marks(double wide, double behind, EntityId? only)
        {
            foreach (var foe in foes)
            {
                if (only is { } one && foe.Entity != one) continue;
                var middle = foe.At + Vector3.UnitY * (float)OwnNumbers.FoeHigh;
                var on = Vector3.Dot(middle - pivot, look);
                if (on < 1 || on > far + behind || (middle - pivot - look * on).Length() > wide + OwnNumbers.AimWider * on) continue;
                (Target, Mark, far, Marked) = (middle, OwnMark.Creature, on, foe.Entity);
            }
        }
    }

    /// <summary>-1 to 1: they look so far round that she has to turn herself, and to which side.</summary>
    private void Beyond(Vector3 wants, Vector3 goes, double heads)
    {
        var flat = Math.Sqrt(wants.X * wants.X + wants.Z * wants.Z);
        var off = Handling.Off(Math.Atan2(wants.X, wants.Z) * 180 / Math.PI, heads);
        // Right behind her both sides are as near: she goes on round the way she goes.
        if (Math.Abs(off) > 150 && _beyond != 0) off = Math.CopySign(off, _beyond);
        // Steeply down and to the side at once is further than either alone. In flight she keeps her course for all that; standing she has none to keep.
        var misses = _stands ? Math.Abs(Handling.Off(Angles(wants).Side, Angles(goes).Side)) : 0;
        // Right below her there is no side.
        _beyond = Math.CopySign(Math.Max(Wings.Smooth((Math.Abs(off) - OwnNumbers.NeckSide) / 15), Math.Min(1, misses / 10)), off) * Wings.Smooth(flat / 0.4);
    }

    /// <summary>How fast their look goes on by itself, over the last tenth of a second: it comes in steps. Thrown over to something else it goes nowhere.</summary>
    private Vector3 Along(double seconds, Vector3 stays, Vector3 goes)
    {
        var turn = Turn(stays, goes);
        if (turn.Length() > s_thrown)
        {
            _wanted.Clear();
            return Vector3.Zero;
        }
        _wanted.Add((seconds, turn));
        var (took, all) = (0.0, Vector3.Zero);
        foreach (var one in _wanted) (took, all) = (took + one.Took, all + one.Turn);
        while (_wanted.Count > 1 && took - _wanted[0].Took >= OwnNumbers.AimAlong)
        {
            (took, all) = (took - _wanted[0].Took, all - _wanted[0].Turn);
            _wanted.RemoveAt(0);
        }
        return took > 0 ? Shorter(all / (float)took, OwnNumbers.NeckFastest * Degree) : Vector3.Zero;
    }

    private const float Degree = MathF.PI / 180;
    private static readonly float s_thrown = 10 * Degree, s_there = 3 * Degree;

    /// <summary>The turn from one way to the other: its axis, as long as the angle.</summary>
    private static Vector3 Turn(Vector3 from, Vector3 to)
    {
        var axis = Vector3.Cross(from, to);
        var sin = axis.Length();
        return sin > 1e-6f ? axis / sin * MathF.Atan2(sin, Vector3.Dot(from, to)) : Vector3.Zero;
    }

    private static Vector3 Shorter(Vector3 one, float most) => one.Length() is var much && much > most ? one * (most / much) : one;

    private void Turns(Vector3 by)
    {
        if (by.Length() is > 1e-7f and var angle) Way = Vector3.Normalize(Vector3.Transform(Way, Quaternion.CreateFromAxisAngle(by / angle, angle)));
    }

    /// <summary>Along with what lies still, as she flies past it.</summary>
    private void Carries(double seconds, Vector3 was, Vector3 stays)
    {
        if (seconds <= 0) return;
        // A throw of the mouse from far to near makes what goes by faster at once; her neck takes a moment for that too.
        var more = Shorter(Turn(was, stays) / (float)seconds, OwnNumbers.NeckCarried * Degree) - _carried;
        _carried += Shorter(more, OwnNumbers.NeckCarries * Degree * (float)seconds);
        Turns(_carried * (float)seconds);
    }

    /// <summary>A heavy head (<see cref="OwnNeck"/>, on every side at once): it sets off gently, comes to rest gently, never swings past, and is never faster than a neck.</summary>
    /// <param name="along">How fast their look goes on by itself, as an axis and radians a second.</param>
    private void Turns(double seconds, Vector3 to, Vector3 along)
    {
        var parts = Math.Max(1, (int)Math.Ceiling(seconds / Most - 1e-6));
        var (dt, quick, most) = ((float)(seconds / parts), OwnNumbers.NeckQuick, OwnNumbers.NeckFastest * Degree);
        for (var i = 0; i < parts; i++)
        {
            // Along with somebody who runs, but not with a throw of the mouse: that would be a push at the start and a swing past at the end.
            _goesBy += Shorter(along - _goesBy, OwnNumbers.NeckGathers * Degree * dt * (along.LengthSquared() < _goesBy.LengthSquared() ? OwnNumbers.NeckLetsBy : 1));
            _push += dt * quick * (quick * (quick * Turn(Way, to) - 3 * (_spin - _goesBy)) - 3 * _push);
            _spin += dt * _push;
            if (_spin.Length() is var fast && fast > most)
            {
                var way = _spin / fast;
                (_spin, _push) = (way * most, _push - way * MathF.Max(0, Vector3.Dot(_push, way)));
            }
            Turns(_spin * dt);
        }
    }

    /// <summary>Degrees to the right of north and up from the horizon, of a way; and back.</summary>
    internal static (double Side, double Up) Angles(Vector3 way) => (Math.Atan2(way.X, way.Z) * 180 / Math.PI, Math.Asin(Math.Clamp(way.Y, -1, 1)) * 180 / Math.PI);
    internal static Vector3 Of(double side, double up)
    {
        var (s, u) = (side * Math.PI / 180, up * Math.PI / 180);
        return new((float)(Math.Sin(s) * Math.Cos(u)), (float)Math.Sin(u), (float)(Math.Cos(s) * Math.Cos(u)));
    }

    /// <summary>The look that means so many degrees of her way (<see cref="Wings.Asked"/>).</summary>
    private static double Look(double path) => OwnNumbers.Air.LookFor(path);
}
