// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Clip footfalls in local metres. Find every landing crossed by a server step, even both feet of a diagonal pair.</summary>
internal sealed class EmberSteps(ISaddleHost host, HorseBody horse, EntityId rider, EmberTrail trail)
{
    private Heat.Loop? _loop;
    private double _time;
    private WorldPosition _from;
    private Quaternion _turn;
    private int _prints;

    internal void Pause() => _loop = null;

    internal void Step(Heat.Loop? loop, double since, double seconds, WorldPosition at, Quaternion turn, bool onWall)
    {
        var heat = horse.Mount.Heat!;
        var store = horse.Heat!;
        if (!store.Trail || loop is null || !double.IsFinite(since))
        {
            Pause();
            return;
        }
        // A new gait may start midway through a stride. Never replay its earlier landings.
        var starts = _loop != loop || since < _time;
        var before = starts ? Math.Max(-1e-6, since - seconds) : _time;
        var span = since - before;
        if (span > 0)
        {
            // At most the most recent loop after a stall. Keep the order over the seam, too.
            var end = Math.Floor(since / loop.Seconds) * loop.Seconds;
            if (before < end) Land(end - loop.Seconds);
            Land(end);
        }
        (_loop, _time, _from, _turn) = (loop, since, at, turn);

        void Land(double start)
        {
            foreach (var foot in loop.Feet)
            {
                var when = start + foot.At;
                if (when <= before || when > since || when <= since - loop.Seconds) continue;
                var t = starts ? 1 : (when - before) / span;
                var facing = starts ? turn : Quaternion.Slerp(_turn, turn, (float)t);
                var offset = Vector3.Transform(new Vector3((float)foot.Right, 0, (float)foot.Ahead), facing);
                WorldPosition place = new(double.Lerp(_from.X, at.X, t) + offset.X, double.Lerp(_from.Y, at.Y, t) + offset.Y, double.Lerp(_from.Z, at.Z, t) + offset.Z);
                if (!onWall && host.CanSenseGround)
                {
                    // No mark floating over the lip or on a patch which has not loaded.
                    if (host.GroundUnder(place with { Y = place.Y + 1 }, 2) is not { Ok: true, Found: true, Inside: false } floor) continue;
                    place = place with { Y = floor.Height };
                }
                if (!store.Print(heat.Trail)) return;
                // One foot of the four is heard: at a gallop eight land in a second.
                trail.Lay(heat.Trail, horse.Horse, rider, place, facing, horse.Numbers.Strength, heard: _prints++ % 4 == 0);
            }
        }
    }
}
