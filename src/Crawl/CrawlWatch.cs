// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// When it goes on its feet, as every animal does, and when it crawls. It takes hold while it is still on ground it could walk on, a good piece before what it couldn't, and goes back to its feet only after it has been on
/// such ground for a while: in both moments its body lies the same way, and nobody sees that anything changed. Pure.
/// </summary>
internal sealed class CrawlWatch(CrawlNumbers how, IRollingLand land)
{
    private readonly RollingBall _ball = new(land, how.Ball);
    private int _steps;
    private float _yaw;
    private double _ordinary;

    /// <summary>On its feet: does it come to something that needs it to crawl, or stand on it?</summary>
    /// <param name="speed">Metres a second it goes ahead; below zero back.</param>
    /// <param name="way">What is known of its way ahead already: where that is level it needs no look of its own.</param>
    internal bool Begins(WorldPosition feet, float yaw, double speed, CrawlAhead? way = null)
    {
        // Three looks in ten steps are enough at any pace: it sees farther the faster it goes. And two in a second where it stands.
        var stands = Math.Abs(speed) < 0.05 && Math.Abs(MathF.IEEERemainder(yaw - _yaw, 360)) < 1;
        if (_steps++ % (stands ? 15 : 3) != 0) return false;
        _yaw = yaw;
        if (speed >= 0 && way?.Level(Ahead(yaw), Reach(how, speed) + 0.5f) == true) return false;
        return Comes(feet, yaw, speed, 0);
    }

    /// <summary>In the air: does it come to rock in a moment that it takes hold of, with something steep to it?</summary>
    /// <param name="velocity">Metres a second.</param>
    internal bool Catches(WorldPosition feet, float yaw, Vector3 velocity)
    {
        var ahead = Ahead(yaw);
        var way = velocity * 0.15f + ahead * how.Body.Fore;
        var (low, high) = (Hits(0.5f), Hits(1));
        return low is { } near && high is { } far && far - near < 0.5f;

        float? Hits(float over)
        {
            var on = land.Roll(WallSense.Add(feet, Vector3.UnitY * (over + how.Ball)), way, how.Ball);
            return on is { Known: true, Hit: true } ? on.Inside ? 0 : on.Metres : null;
        }
    }

    private static Vector3 Ahead(float yaw)
    {
        var (sin, cos) = MathF.SinCos(yaw * MathF.PI / 180);
        return new(sin, 0, cos);
    }

    /// <summary>Metres from its middle to where it looks for something that needs it to crawl.</summary>
    internal static float Reach(CrawlNumbers how, double speed) => (float)(how.Body.Fore + how.Sees.From + how.Sees.Seconds * Math.Abs(speed));

    /// <param name="more">Metres it looks farther than it has to.</param>
    private bool Comes(WorldPosition feet, float yaw, double speed, float more)
    {
        var ahead = Ahead(yaw);
        var reach = Reach(how, speed) + more;
        // As the game has it a foot may be in the ground.
        var middle = WallSense.Add(feet, Vector3.UnitY * how.Ball);
        _ball.Starts(Crawl.Stands(land, how.Ball, middle, Vector3.UnitY, ahead) ?? WallSense.Add(middle, Vector3.UnitY * 0.15f));
        var behind = speed < -0.05;
        _ball.Feel(ahead, Vector3.UnitY, 0, behind ? reach + 1.5f : reach, behind);
        _ball.Seen(ahead, Vector3.UnitY, 0);
        return Crawl.Rough(_ball, ahead, Vector3.UnitY, behind ? -reach - 1.5f : 0, behind ? 0 : reach, how.Starts);
    }

    /// <summary>It crawls: may it go back to its feet?</summary>
    internal bool Ends(Crawl crawl, double seconds)
    {
        var bends = Math.Abs(crawl.Neck) + Math.Abs(crawl.Chest) + Math.Abs(crawl.Loins);
        _ordinary = crawl is { Airborne: false, Ordinary: true } && bends < 12 ? _ordinary + seconds : 0;
        if (_ordinary < how.Rests) return false;
        // Not when it would take hold again in a moment.
        if (Comes(crawl.Place, MathF.Atan2(crawl.Ahead.X, crawl.Ahead.Z) * 180 / MathF.PI, crawl.Speed, (float)(1 + 0.6 * Math.Abs(crawl.Speed))))
        {
            _ordinary = how.Rests - 0.25;
            return false;
        }
        (_ordinary, _steps) = (0, 0);
        return true;
    }
}
