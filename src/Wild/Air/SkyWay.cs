// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What one that flies by itself knows of itself in a step.</summary>
/// <param name="At">Where its feet are.</param>
/// <param name="Heading">The way it flies, in degrees.</param>
/// <param name="Speed">Metres a second along it.</param>
/// <param name="Wings">What flies it: how it really turns from here on.</param>
internal readonly record struct SkySight(WorldPosition At, double Heading, double Speed, Flying? Wings = null);

/// <summary>Where it wants to in a step.</summary>
/// <param name="Yaw">The way, in degrees.</param>
/// <param name="Y">How high, in the world.</param>
/// <param name="Least">Metres of air it keeps under it, whatever comes.</param>
/// <param name="Fast">It is in a hurry: its wings work all the time.</param>
/// <param name="Sinks">It beats once it is so much lower than it wants to be.</param>
/// <param name="Far">Metres to where it wants to come down: what lies behind that is no matter of its. 0: it flies on and on.</param>
internal readonly record struct SkyAim(double Yaw, double Y, double Least, bool Fast = false, double Sinks = 3, double Far = 0);

/// <summary>How high the ground, or a roof on it, lies at a place, looked for from a height down. No: nothing is known to be there, or it doesn't go there.</summary>
internal delegate Probe SkyGround(Flat at, double from, out double y);

/// <summary>
/// The way of an animal that flies where it wants to: wishes come out of it, as a rider's keys would, and <see cref="Flying"/> makes a flight of them. It looks ahead along its way: over what is high it goes higher in
/// time, and where that isn't enough, or something solid stands there, it goes round. What nobody knows in this step it takes as it was. Nothing here knows the game.
/// </summary>
internal sealed class SkyWay(SkyGround ground, Func<WorldPosition, WorldPosition, Probe> clear)
{
    private double _since = double.PositiveInfinity, _bend, _over = double.NegativeInfinity;
    private bool _beats, _fell;

    /// <summary>How high the ground right under it lies; null as long as nobody has said.</summary>
    internal double? Ground { get; private set; }
    /// <summary>No way ahead of it is free: it has taken the one with the most room.</summary>
    internal bool Tight { get; private set; }
    /// <summary>So high it has to be for the highest ground it has seen on its way.</summary>
    internal double Over => _over;
    /// <summary>Degrees it goes round something by.</summary>
    internal double Bend => _bend;

    /// <summary>One step on its way.</summary>
    internal AirWish Step(double seconds, in SkySight now, in SkyAim aim)
    {
        if ((_since += seconds) >= (now.Wings is not null && now.Speed > SkyNumbers.FliesFrom ? SkyNumbers.LooksFastEvery : SkyNumbers.LooksEvery)) Look(now, aim);
        var up = Math.Max(aim.Y, _over) - now.At.Y;
        if (aim.Fast)
        {
            _beats = false;
            return new(1, 0, true, false, up > SkyNumbers.FarBelow, 0, aim.Yaw + _bend, Wings.LevelLook + Math.Clamp(up * SkyNumbers.UpEach, -SkyNumbers.DownMost, SkyNumbers.UpMost));
        }
        // Far too low it beats until it is there; else once, and glides on.
        var held = _beats ? up > 0 : up > SkyNumbers.FarBelow;
        var beats = held && !_beats || !held && up > aim.Sinks && !_fell;
        _beats = held;
        _fell = up > aim.Sinks;
        var down = Math.Min(0, up + SkyNumbers.FarAbove) * SkyNumbers.DownEach;
        return new(0, 0, false, beats, held, 0, aim.Yaw + _bend, Wings.LevelLook + Math.Max(down, -SkyNumbers.DownMost));
    }

    /// <summary>The way round a middle, so wide; a side of 1 is with the clock. Too far off it comes in, too near it goes out.</summary>
    internal static double Round(Flat at, Flat middle, double wide, int side)
    {
        var out_ = middle.Toward(at);
        return out_ + side * (90 + 70 * Math.Clamp((middle.To(at) - wide) / (0.6 * wide), -1, 1));
    }

    /// <summary>It looks anew in the next step: something has turned it, or it wants somewhere else.</summary>
    internal void Anew() => _since = double.PositiveInfinity;

    /// <summary>Whether nothing solid stands in its way from here to there, for all of its body.</summary>
    internal static Probe Free(Func<WorldPosition, WorldPosition, Probe> clear, WorldPosition from, WorldPosition to)
    {
        var (x, z) = (to.X - from.X, to.Z - from.Z);
        var wide = SkyNumbers.Wide / Math.Max(Math.Sqrt(x * x + z * z), 1);
        var one = clear(new(from.X + z * wide, from.Y, from.Z - x * wide), new(to.X + z * wide, to.Y, to.Z - x * wide));
        return one != Probe.Yes ? one : clear(new(from.X - z * wide, from.Y, from.Z + x * wide), new(to.X - z * wide, to.Y, to.Z + x * wide));
    }

    /// <summary>It looks only at the ground right under it.</summary>
    internal void Under(in SkySight now)
    {
        if (ground(Flat.Of(now.At), now.At.Y + 1, out var y) == Probe.Yes) Ground = y;
    }

    private void Look(in SkySight now, in SkyAim aim)
    {
        var (best, bend, over, room) = (double.NegativeInfinity, _bend, _over, double.NegativeInfinity);
        Under(now);
        foreach (var off in SkyNumbers.Bends)
            for (var turn = 0; turn < (off == 0 ? 1 : 2); turn++)
            {
                var side = _bend < 0 == (turn == 0) ? -1 : 1;
                // Round the other side only for a good reason.
                if (_bend * side * off < 0 && Math.Abs(_bend) - off < SkyNumbers.KeepsSide && Math.Abs(_bend) > 1) continue;
                var free = Along(now, aim, off * side, out var highest, out var later);
                if (later) return;
                if (free > best) (best, bend, over, room) = (free, off * side, highest, free);
                if (free >= 0) goto found;
            }
        found:
        (_bend, _over, _since, Tight) = (bend, over, 0, room < 0);
    }

    /// <summary>How much room it has on a way so many degrees beside the one it wants: metres it could still be lower; below 0 it doesn't get over, and where something solid is in the way it counts as far from it.</summary>
    /// <param name="highest">So high it has to be for it.</param>
    private double Along(in SkySight now, in SkyAim aim, double off, out double highest, out bool later)
    {
        highest = double.NegativeInfinity;
        later = false;
        var (at, heading, before, room) = (Flat.Of(now.At), now.Heading, 0.0, double.PositiveInfinity);
        var seen = now.At;
        var pace = Math.Max(now.Speed, 8);
        var left = aim.Far > 0 ? aim.Far : double.PositiveInfinity;
        // As fast as in a hurry, a guess of the turn is wrong by more than what it passes something at: there its own wings fly it (lab wood-15: into a tower of rock at 25 m/s).
        var flies = now.Wings is { } wings && pace > SkyNumbers.FliesFrom ? wings.Copy() : null;
        var wish = new AirWish(aim.Fast ? 1 : 0, 0, aim.Fast, false, false, 0, aim.Yaw + off, Wings.LevelLook);
        var looks = flies is null ? SkyNumbers.LooksAt : SkyNumbers.LooksFastAt;
        for (var i = 0; i < looks.Length && left > 0; i++)
        {
            var until = looks[i];
            if (flies is null)
            {
                var turns = SkyNumbers.Turns * (until - before);
                var turned = Math.Clamp(Handling.Off(aim.Yaw + off, heading), -turns, turns);
                var goesOn = Math.Min(pace * (until - before), left);
                left -= goesOn;
                at = at.Along(heading + turned / 2, goesOn);
                heading += turned;
            }
            else
                for (var parts = (int)Math.Round((until - before) / SkyNumbers.FliesStep); parts > 0 && left > 0; parts--)
                {
                    flies.Step(new AirStep(SkyNumbers.FliesStep, wish, true));
                    Flat on = new(at.X + flies.Velocity.X * SkyNumbers.FliesStep, at.Z + flies.Velocity.Z * SkyNumbers.FliesStep);
                    (left, at) = (left - at.To(on), on);
                }
            before = until;
            var found = ground(at, now.At.Y + SkyNumbers.LooksFrom, out var y);
            if (found == Probe.Later)
            {
                later = true;
                return 0;
            }
            // It doesn't go there at all.
            if (found == Probe.No) return -1000 + 100 * i;
            highest = Math.Max(highest, y + aim.Least);
            var reaches = now.At.Y + SkyNumbers.Rises * until;
            room = Math.Min(room, reaches - y - aim.Least);
            // What stands there and is no ground: spires, walls, bridges. As high as it would come by then.
            WorldPosition to = new(at.X, Math.Clamp(Math.Max(aim.Y, highest), Math.Min(now.At.Y, reaches), reaches) + 1.5, at.Z);
            // The first two legs each by itself: the straight line across both lies far inside of a turn, and what stands on the outside isn't seen.
            if (flies is null && i == looks.Length - 2 && left > 0) continue;
            var goes = Free(clear, i == 0 ? seen with { Y = seen.Y + 1.5 } : seen, to);
            if (goes == Probe.Later)
            {
                later = true;
                return 0;
            }
            if (goes == Probe.No) return -500 + 100 * i;
            seen = to;
        }
        return room;
    }
}
