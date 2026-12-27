// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The view and the pose of everybody who rides a dragon of their own: one of each, from the moment they come onto her back, in the air or on the ground, until they are off it again, however often she
/// lands and flies up between. The view comes back to them after that, and until it is there it is still ours.
/// </summary>
internal sealed class OwnViews(ISaddlePresentationHost shows)
{
    /// <summary>Seconds a camera has to give the view back.</summary>
    internal const double GoesIn = 4;

    internal sealed class One(DragonRideCamera camera, RiderPose pose, bool climbs)
    {
        /// <summary>They are about to climb onto her from the ground: until their way there begins they stand as they are. Every pose they could be given before it is one of somebody who sits on her.</summary>
        internal bool Stands { get; set; } = climbs;
        internal DragonRideCamera Camera => camera;
        internal RiderPose Pose => pose;
    }

    private readonly Dictionary<EntityId, One> _riders = [];
    /// <summary>Views that are on their way back.</summary>
    private readonly List<(EntityId Rider, DragonRideCamera Camera, double Since)> _leaving = [];
    private double _clock;

    internal bool TryGetValue(EntityId rider, out One one) => _riders.TryGetValue(rider, out one!);
    internal bool ContainsKey(EntityId rider) => _riders.ContainsKey(rider);

    /// <summary>This player's view is ours, or about to be.</summary>
    internal bool Holds(EntityId rider) => _riders.TryGetValue(rider, out var one) && one.Camera.ActiveOrPending || _leaving.Any(l => l.Rider == rider && l.Camera.ActiveOrPending);

    /// <summary>They come onto her back. Nothing of it is a film.</summary>
    /// <param name="size">Hers.</param>
    /// <param name="climb">How they get onto her from the ground: until they sit the view is their own.</param>
    internal void Begins(EntityId rider, EntityId dragon, float size = 1, DragonClimb climb = default) =>
        Takes(rider, new DragonRideCamera(shows, rider, dragon, CinemaShots.None) { Size = size }, new RiderPose(shows, rider) { Air = DragonPoses.Of(climb == default ? RidePose.Sits : RidePose.Lies) }, climb);

    /// <summary>They sit on her already, with this view and pose; or are about to.</summary>
    internal void Takes(EntityId rider, DragonRideCamera camera, RiderPose pose, DragonClimb climb = default)
    {
        _riders[rider] = new(camera, pose, climb != default);
        camera.Shoot(RideShot.Steers, climb);
    }

    /// <summary>The clip of their body on the way up; null: they have come to its end, or there is no such way for them.</summary>
    internal void Moves(EntityId rider, string? clip)
    {
        if (_riders.TryGetValue(rider, out var one)) (one.Stands, one.Pose.Moving) = (false, clip);
    }

    /// <summary>How they sit on her from now on. What they do on the way up is led with their place (<see cref="DragonSeats"/>), and goes over into this one.</summary>
    internal void Poses(EntityId rider, RidePose pose, bool again)
    {
        if (!_riders.TryGetValue(rider, out var one)) return;
        one.Stands &= pose == RidePose.ClimbsOn;
        one.Pose.Air = DragonPoses.Of(pose == RidePose.ClimbsOn ? RidePose.Lies : pose, again);
    }

    /// <summary>She is so big from now on.</summary>
    internal void Sizes(EntityId dragon, float size)
    {
        foreach (var one in _riders.Values)
            if (one.Camera.Dragon == dragon) one.Camera.Size = size;
    }

    internal void Ended(EntityId rider)
    {
        if (!_riders.Remove(rider, out var one)) return;
        one.Pose.Release();
        one.Camera.Stop();
        if (!one.Camera.Drained) _leaving.Add((rider, one.Camera, _clock));
    }

    internal void Tick(double seconds)
    {
        _clock += seconds;
        foreach (var one in _riders.Values)
        {
            one.Camera.Tick();
            if (!one.Stands) one.Pose.Update(seconds, HorseGait.Standing, RiderAct.None);
        }
        _leaving.RemoveAll(l =>
        {
            l.Camera.Tick();
            return l.Camera.Drained || _clock - l.Since > GoesIn;
        });
    }

    internal void Forget()
    {
        foreach (var one in _riders.Values)
        {
            one.Pose.Release();
            one.Camera.Stop();
        }
        _riders.Clear();
        _leaving.Clear();
    }
}
