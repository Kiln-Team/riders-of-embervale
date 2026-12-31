// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class RisingAir
{
    private readonly Dictionary<EntityId, WorldPosition> _flyers = [];
    private readonly Queue<EntityId> _near = [];
    private double _lookIn, _probeIn;

    /// <summary>Only an animal that soars looks for ridges, and only it is lifted there: gliding along a cliff stays as it is in the game.</summary>
    internal void Near(EntityId flyer, WorldPosition at) => _flyers[flyer] = at;

    /// <summary>Ask twice a second. Even a scattered party shares four pairs of probes a second.</summary>
    internal void Step(ISaddleHost world, double seconds, Ridge? ridge, LiveWorld? live)
    {
        var enabled = world.Rules.RisingAirEnabled;
        var server = live is not null && Lifecycle.IsServerRunning;
        Tick(seconds, enabled, server);
        if (!enabled)
        {
            _near.Clear();
            _flyers.Clear();
            return;
        }
        if (ridge is null) return;
        _lookIn -= seconds;
        _probeIn -= seconds;
        try
        {
            if (_lookIn <= 0)
            {
                _lookIn = 0.5;
                if (_near.Count == 0)
                    foreach (var flyer in _flyers.Keys) _near.Enqueue(flyer);
            }
            // Use the latest position, even when several others were ahead in the queue.
            if (_probeIn <= 0 && _near.TryDequeue(out var next) && _flyers.Remove(next, out var here))
                Look(world, ridge, here);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            // The land can go away between reads. Try the next look and keep driving the rides.
        }
    }

    private void Look(ISaddleHost world, Ridge ridge, WorldPosition at)
    {
        // The prevailing wind is from the west (+X). A fixed grid keeps a face in the same place
        // from one day to the next, regardless of the weather or the course a flyer takes.
        var x = Math.Round(at.X / ridge.Span) * ridge.Span;
        var z = Math.Round(at.Z / ridge.Span) * ridge.Span;
        Current? known = null;
        foreach (var current in _currents)
        {
            Mark(world, ridge, current, at);
            var air = current.Air;
            if (current.Ridge && air.Foot.X == x && air.Foot.Z == z && at.Y >= air.Foot.Y && at.Y <= air.Top.Y)
                known = current;
        }
        if (known is not null && known.Left > ridge.Seconds / 3) return;

        // A high lip downwind and a whole height of open air just west of it. Loaded terrain
        // answers directly. Otherwise these are two voxel rays. An unknown answer waits for another pass.
        _probeIn = 0.25;
        var high = new WorldPosition(x + ridge.Span, at.Y + ridge.Rise, z);
        var (found, lip) = world.FromAbove(high, ridge.Rise + ridge.Above);
        if (found != Probe.Yes || lip.Y >= high.Y || lip.Y <= at.Y - ridge.Above) return;
        var foot = new WorldPosition(x, lip.Y - ridge.Rise, z);
        var top = foot with { Y = lip.Y + ridge.Above };
        if (world.ClearAbove(top, foot) != Probe.Yes) return;
        if (known is not null && Math.Abs(known.Air.Top.Y - top.Y) < 0.1)
        {
            // Renew early. A pilot can keep circling without a gap at the end.
            known.Left = ridge.Seconds;
            return;
        }
        if (Add(new(foot, top, ridge.Radius, ridge.Strength, ridge.Seconds, default)) != 0)
        {
            var current = _currents[^1];
            current.Ridge = true;
            Mark(world, ridge, current, at);
        }
    }

    // Draw one rising handful for the whole party, close to eye level, with room to lift under the cap.
    private static void Mark(ISaddleHost world, Ridge ridge, Current current, WorldPosition at)
    {
        var air = current.Air;
        if (current.MarkIn > 0 || at.Y < air.Foot.Y || at.Y > air.Top.Y) return;
        var (x, z) = (at.X - air.Foot.X, at.Z - air.Foot.Z);
        if (x * x + z * z > 4 * air.Radius * air.Radius) return;
        var count = AirBurst.Share(world.Rules.EffectsAmount);
        if (count <= 0) return;
        current.MarkIn = ridge.Every;
        var height = Math.Clamp(at.Y - air.Bottom, air.Foot.Y, air.Top.Y - air.Ceiling);
        world.Spray(ridge.Mark, air.Foot with { Y = height }, 0, 1, count);
    }
}
