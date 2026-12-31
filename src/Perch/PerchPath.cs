// SPDX-License-Identifier: MIT
using Kiln;
using System.Numerics;
using static WarHorse.WallSense;

namespace WarHorse;

/// <summary>A path of the flight origin, from the velocity already ordered to rest at the fitted pose.</summary>
internal readonly record struct PerchPath(WorldPosition Start, Vector3 Velocity, Vector3 Way, double Seconds)
{
    internal static PerchPath? Brake(Perches how, PerchGrip grip, WorldPosition start, Vector3 velocity)
    {
        var way = Delta(grip.Feet, start);
        var left = Vector3.Dot(way, grip.In);
        var into = Math.Max(0, Vector3.Dot(velocity, grip.In));
        // Who bumped into the wall and hangs there with the brake held is nearer to it than its grip: then it goes back that little way.
        if (left < -how.Shelf || into * into > 2 * how.Brake * Math.Max(how.Tolerance, left)) return null;
        // Almost twice distance/speed brings it to a stop with nearly constant braking. From a hover it gathers speed first.
        var seconds = Math.Max(how.Touch, 1.9 * way.Length() / Math.Max(how.Speed, velocity.Length()));
        // The cubic starts by slowing down if v*t >= 1.5*d. Only a near standstill needs a push.
        seconds = Math.Max(seconds, 1.5 * left / Math.Max(how.Speed / 2, into));
        if (into * seconds > 2.7 * Math.Max(how.Tolerance, left)) return null;
        return new(start, velocity, way, seconds);
    }

    internal WorldPosition At(double time)
    {
        var t = (float)Math.Clamp(time / Seconds, 0, 1);
        return Add(Start, Way * (t * t * (3 - 2 * t)) + Velocity * ((float)Seconds * t * (1 - t) * (1 - t)));
    }

    /// <summary>Fly the next small arc. If the last step ran short or long, ease the difference out over several more.</summary>
    internal static Vector3 Follow(WorldPosition at, WorldPosition here, WorldPosition next, double dt)
    {
        var drift = Delta(here, at);
        return Delta(next, here) / (float)dt + drift * (9 / Math.Max(1, drift.Length() * 3));
    }

    internal static WorldPosition Spring(Perches how, PerchGrip grip, double time)
    {
        var goes = Math.Max(0, time - how.Release);
        var t = goes / (how.Flap - how.Release);
        // Ease out of the crouch. The backward push runs out just as the wings take over the climb.
        return Add(grip.Feet, -grip.In * (float)(how.Back * Wings.Smooth(t)) + Vector3.UnitY * (float)(how.Up * goes * t * (1 - t / 3)));
    }

    internal static WorldPosition Over(Perches how, PerchGrip grip, WorldPosition stand, double t)
    {
        var way = Delta(stand, grip.Feet);
        // Lift clear of the rim before carrying the belly over it. Only then put weight on the shelf.
        var up = (way.Y + how.Clearance) * Wings.Smooth(t / how.RiseBy) - how.Clearance * Wings.Smooth((t - how.SettleFrom) / (1 - how.SettleFrom));
        var across = Wings.Smooth((t - how.AcrossFrom) / (how.AcrossBy - how.AcrossFrom));
        return Add(grip.Feet, (way with { Y = 0 }) * (float)across + Vector3.UnitY * (float)up);
    }
}
