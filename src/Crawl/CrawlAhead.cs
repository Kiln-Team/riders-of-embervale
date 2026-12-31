// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The way of a crawling animal farther ahead than its feet need it, in long steps: where it will be in a second or two and how it will lie there. Its rider's view goes by that, and it slows down before a deep drop. Pure.
/// </summary>
internal sealed class CrawlAhead(CrawlNumbers how, IRollingLand land)
{
    private readonly RollingBall _ball = new(land, how.Ball, how.View.Stride);
    private Vector3 _ahead = Vector3.UnitZ, _up = Vector3.UnitY;
    // Looks every so many steps, and half as often while it goes straight on and no drop is near. No nearer and no farther than so many metres. In between it goes on along what it saw: so far.
    private const int Every = 5, Straight = 10;
    private const float Nearest = 4, Farthest = 22;
    private int _steps;
    private Vector3 _side;
    private float _reach, _gone, _drop = float.MaxValue, _shut = float.MaxValue;
    internal IRollingLand Land => land;

    /// <summary>Metres from its middle to where it falls away steeply and deeply; nothing of the kind: endless.</summary>
    internal float Drop => _drop == float.MaxValue ? _drop : _drop - _gone;
    internal bool Knows { get; private set; }

    internal void Forget() => (Knows, _drop, _shut, _gone, _steps) = (false, float.MaxValue, float.MaxValue, 0, 0);

    /// <summary>One step of it.</summary>
    /// <param name="crawl">Null while it goes on its feet, or on a wall some other way.</param>
    /// <param name="pace">Metres a second its reins give it ahead.</param>
    internal void Step(double seconds, Crawl? crawl, WorldPosition feet, Quaternion attitude, double pace)
    {
        _gone += (float)((crawl?.Speed ?? pace) * seconds);
        if (--_steps > Straight - Every) return;
        var speed = crawl is null ? Math.Abs(pace) : Math.Max(crawl.Speed, 0.8 * pace);
        var reach = (float)Math.Clamp(1.5 + how.View.Sees * speed, Nearest, Farthest);
        var side = Vector3.Transform(Vector3.UnitX, attitude);
        if (_steps > 0 && Knows && _drop == float.MaxValue && crawl is not { Airborne: true } && Math.Abs(reach - _reach) < 1.5f && Vector3.Dot(side, _side) > 0.996f) return;
        if (crawl is null) Looks(feet, attitude, reach);
        else if (crawl.Airborne) Forget();
        else Looks(crawl, reach);
        (_steps, _gone, _reach, _side) = (Straight, 0, reach, side);
    }

    /// <summary>Metres a second it may have here, so that it comes slowly enough to a deep drop.</summary>
    internal double Slows => Knows ? Most(0) : double.MaxValue;

    /// <summary>Crawling: its body has felt the first metres already, and those behind it.</summary>
    private void Looks(Crawl crawl, float reach)
    {
        var (ahead, up, angle) = (crawl.PlaneAhead, crawl.PlaneUp, crawl.Ball.At(0.05f).Angle);
        _ball.Takes(crawl.Ball);
        _ball.FeelsOn(ahead, up, reach);
        Knew(ahead, up, angle, true);
    }

    /// <summary>On its feet.</summary>
    private void Looks(WorldPosition feet, Quaternion attitude, float reach)
    {
        var up = Vector3.Transform(Vector3.UnitY, attitude);
        var from = WallSense.Add(feet, up * (how.Ball + 0.9f));
        if (land.Roll(from, up * -1.6f, how.Ball) is not { Known: true, Hit: true, Inside: false } down)
        {
            Forget();
            return;
        }
        var ahead = Vector3.Transform(Vector3.UnitZ, attitude);
        _ball.Starts(WallSense.Add(from, up * (0.004f - down.Metres)));
        _ball.Feel(ahead, up, 0, reach, false);
        _ball.Feel(ahead, up, 0, how.LooksBehind, true);
        Knew(ahead, up, 0, false);
    }

    /// <summary>What there is to know about the way it has felt.</summary>
    /// <param name="fits">Whether its rider fits in there is looked at too.</param>
    private void Knew(Vector3 ahead, Vector3 up, float angle, bool fits)
    {
        (_ahead, _up) = (ahead, up);
        _ball.Seen(ahead, up, angle);
        (Knows, _drop, _shut, _gone) = (true, float.MaxValue, float.MaxValue, 0);
        // On its feet that is the game's.
        for (var s = 0.8f; fits && s < _ball.Way[^1].S - how.Body.Fore && _shut == float.MaxValue; s += 0.8f)
            if (CrawlBody.Room(how.Body, _ball, land, ahead, up, s, how.Fits) < how.Fits) _shut = s - 0.8f;
        float deep = 0, from = 0;
        for (var i = 1; i < _ball.Way.Count; i++)
        {
            var (a, b) = (_ball.Way[i - 1], _ball.Way[i]);
            if (b.S <= 0) continue;
            var (sin, cos) = MathF.SinCos(b.Angle);
            var climbs = ahead.Y * cos + up.Y * sin;
            if (climbs > -how.Drops.Steep) deep = 0;
            else
            {
                if (deep == 0) from = Math.Max(0, a.S);
                if ((deep -= climbs * (b.S - a.S)) < how.Drops.Deep) continue;
                _drop = from;
                return;
            }
        }
        // It may end over nothing.
        if (_ball.AheadEnds == WayEnd.Air) _drop = _ball.Way[^1].S;
    }

    /// <summary>It goes that way, and nothing on the next metres of it is steep, neither up nor down.</summary>
    internal bool Level(Vector3 ahead, float reach)
    {
        if (!Knows || _ball.AheadEnds != WayEnd.None && _ball.Way[^1].S < reach + _gone || Vector3.Dot(WallRide.Tangent(_ahead, Vector3.UnitY), ahead) < 0.995f) return false;
        for (var i = 1; i < _ball.Way.Count && _ball.Way[i - 1].S < reach + _gone; i++)
        {
            if (_ball.Way[i].S < 0) continue;
            var (sin, cos) = MathF.SinCos(_ball.Way[i].Angle);
            if (Math.Abs(_ahead.Y * cos + _up.Y * sin) > 0.35f) return false;
        }
        return true;
    }

    /// <summary>So far it knows the way: not much farther than it fits in with its rider.</summary>
    internal float Far => (_shut == float.MaxValue ? _ball.Way[^1].S : Math.Min(_ball.Way[^1].S, _shut + how.Body.Fore + 1.2f)) - _gone;

    /// <summary>Metres a second it may have so many metres on, as a deep drop comes near.</summary>
    internal double Most(float s) => Drop == float.MaxValue ? double.MaxValue : Math.Sqrt(how.Drops.Speed * how.Drops.Speed + 2 * how.Drops.Slows * Math.Max(0, Drop - s - how.Body.Fore));

    /// <summary>How steeply it goes down headfirst there, 0 to 1.</summary>
    internal float Falls(float s) => CrawlBody.Falls(how.Body, _ball, _ahead.Y, _up.Y, s + _gone);

    /// <summary>Where its feet's middle will be so many metres on, and how it will lie.</summary>
    internal (WorldPosition Place, Vector3 Ahead, Vector3 Up) At(float s)
    {
        s += _gone;
        var (fore, hind) = (how.Body.Fore, how.Body.Hind);
        var (front, back) = (Ground(s + fore), Ground(s + hind));
        var chord = front - back;
        var mean = _ball.Mean(s + hind, s + fore);
        var pitch = mean + (chord.LengthSquared() < 0.04f ? 0 : MathF.IEEERemainder(MathF.Atan2(chord.Y, chord.X) - mean, 2 * MathF.PI));
        var (sin, cos) = MathF.SinCos(pitch);
        var at = back + chord * (-hind / (fore - hind));
        // Over a lip the ground stands up between its feet.
        if (_ball.Off(at) is < 0 and var under) at += new Vector2(-sin, cos) * -under;
        return (WallSense.Add(_ball.Middle, _ahead * at.X + _up * at.Y), _ahead * cos + _up * sin, _up * cos - _ahead * sin);
    }

    /// <summary>The ground so many metres on, and which way is up from it.</summary>
    internal (WorldPosition Place, Vector3 Up) On(float s)
    {
        s += _gone;
        var at = Ground(s);
        var (sin, cos) = MathF.SinCos(_ball.Mean(s - 0.3f, s + 0.3f));
        return (WallSense.Add(_ball.Middle, _ahead * at.X + _up * at.Y), _up * cos - _ahead * sin);
    }

    private Vector2 Ground(float s)
    {
        var p = _ball.At(s);
        var (sin, cos) = MathF.SinCos(_ball.Mean(s - 0.2f, s + 0.2f));
        return p.At + new Vector2(cos, sin) * (s - p.S) + new Vector2(sin, -cos) * how.Ball;
    }
}
