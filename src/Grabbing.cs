// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>An enemy that hangs on the animal and goes where it is told. Disposed it is let go, where it is.</summary>
internal interface ICarried : IDisposable
{
    /// <summary>Where it was, seen from the animal, as it was taken.</summary>
    AttachmentOffset From { get; }
    void To(in AttachmentOffset place);
}

/// <summary>What became of the snap, known as it begins.</summary>
internal enum GrabEnd { Rolls, Slips, Misses }

/// <summary>What happens in a step of it.</summary>
internal enum GrabMoment { Bites, Hits, LetsGo }

/// <summary>One snap of the jaws and what follows (<see cref="Grab"/>): where the body looks and what it shows, when the jaws shut, hurt and let go, and where whoever is held has to be. Whom it strikes and who carries
/// them says <see cref="HorseBlows"/>. Nothing here knows the game.</summary>
internal sealed class Grabbing(Grab how, GrabWay way, GrabEnd end)
{
    /// <summary>Whoever is caught is pulled between the jaws within so many seconds, and stands upright again so long before they are let go.</summary>
    private const double Pulls = 0.12, Rights = 0.15;
    /// <summary>The last pictures lead back to the first one and aren't shown.</summary>
    private const double Tail = 0.06;

    private double _since, _yaw, _came;
    private int _next;

    private LeapClip Clip => end switch { GrabEnd.Rolls => way.Rolls, GrabEnd.Slips => way.Slips, _ => way.Misses };
    private double Goes => end == GrabEnd.Rolls ? way.LetsGo : way.SlipsAt;

    internal GrabEnd End => end;
    /// <summary>It turns over and over in the water with somebody between its jaws: whoever rides it goes under with it.</summary>
    internal bool Dunks => way == how.Water && end == GrabEnd.Rolls;
    /// <summary>What its body shows, and what its rider sits through.</summary>
    internal uint Look => Clip.State;
    internal bool Over => _since >= Clip.Seconds - Tail;
    /// <summary>Metres ahead of its place at which the jaws shut.</summary>
    internal double Ahead => way.Jaws(how.Bites).At.Z;
    /// <summary>Seconds from the bite until they are let go.</summary>
    internal double Lasts => Goes - how.Bites;
    /// <summary>What the body is told in this step.</summary>
    internal HandlingOrder Order { get; private set; }

    internal void Begin(in RideStep step, WorldPosition? prey)
    {
        (_since, _yaw, _came, _next) = (0, step.YawDegrees, step.Gait == HorseGait.Backing ? 0 : step.Speed, 0);
        Tells(step, prey);
    }

    internal void Tick(in RideStep step, WorldPosition? prey)
    {
        _since += step.Seconds;
        Tells(step, prey);
    }

    /// <summary>What happens next, if its time has come; ask until there is nothing.</summary>
    internal GrabMoment? Happens()
    {
        if (end == GrabEnd.Misses) return null;
        var hits = end == GrabEnd.Rolls ? way.Hits.Length : 0;
        var (when, what) = _next == 0 ? (how.Bites, GrabMoment.Bites) : _next <= hits ? (way.Hits[_next - 1], GrabMoment.Hits) : _next == hits + 1 ? (Goes, GrabMoment.LetsGo) : (double.PositiveInfinity, default);
        if (_since < when) return null;
        _next++;
        return what;
    }

    /// <summary>Where whoever is held has to be now, seen from the animal.</summary>
    /// <param name="from">Where they were as the jaws shut.</param>
    internal AttachmentOffset Place(in AttachmentOffset from)
    {
        var (at, rolled) = way.Jaws(_since);
        // The left side up is a roll to the right (Lean.Of). In the last moment they come upright: they are to stand on their feet when they land.
        var hangs = Math.Clamp((way.LetsGo - _since) / Rights, 0, 1);
        var roll = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(-Math.IEEERemainder(rolled, 360) * hangs * Math.PI / 180));
        var place = at - Vector3.Transform(new((float)0, (float)how.Holds, 0), roll);
        var share = (float)Math.Clamp((_since - how.Bites) / Pulls, 0, 1);
        return new(Vector3.Lerp(from.Position, place, share), Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, roll, share) * from.Orientation));
    }

    private void Tells(in RideStep step, WorldPosition? prey)
    {
        // It turns to them until the jaws shut, and not after that.
        if (_since < how.Bites && prey is { } at && Pouncing.Flat(step.At, at) > 0.3)
        {
            var off = Math.IEEERemainder(Math.Atan2(at.X - step.At.X, at.Z - step.At.Z) * 180 / Math.PI - _yaw, 360);
            _yaw += Math.Clamp(off, -how.Turns * step.Seconds, how.Turns * step.Seconds);
        }
        var yaw = _yaw * Math.PI / 180;
        Vector2 ahead = new((float)Math.Sin(yaw), (float)Math.Cos(yaw));
        var speed = _came * Math.Clamp(1 - _since / how.Stops, 0, 1);
        Order = new HandlingOrder(speed > 0 ? ahead : default, ahead, speed, Jump: false);
    }
}
