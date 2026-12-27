// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Takes what <see cref="HorseLegs"/> chose to the ridden body: both while the game thinks it stands and while it thinks it goes.</summary>
/// <param name="who">For the log: whose body it is.</param>
internal sealed class HorseShow(Logger log, string who = "A horse")
{
    /// <summary>Over Kiln's own gait driver, which stays below as long as this can't be done.</summary>
    private const int Over = 5;
    private readonly Dictionary<EntityId, (AnimationLease Lease, uint State)> _shown = [];
    private bool _saidNo;

    /// <summary>False when this game can't, or can't yet: the body goes on with the gaits of Kiln's driver.</summary>
    internal bool Show(EntityId horse, Legs legs) => Show(horse, HorseClips.IdOf(legs));

    /// <summary>The same by the state's own id: a look in the air (<see cref="AirLooks"/>) goes over the same lease.</summary>
    internal bool Show(EntityId horse, uint state)
    {
        if (!Capabilities.Is("anim.nonplayer_identity")) return false;
        if (_shown.TryGetValue(horse, out var now))
        {
            if (now.State == state && now.Lease.Status is AnimationPlaybackStatus.Playing or AnimationPlaybackStatus.Waiting) return true;
            if (now.State != state && ActorAnimations.SetLocomotionStates(now.Lease, state, state))
            {
                _shown[horse] = (now.Lease, state);
                return true;
            }
            Free(horse);
        }
        var asked = ActorAnimations.OverrideLocomotionStates(horse, state, state, Over);
        if (asked.Lease is { } lease)
        {
            _shown[horse] = (lease, state);
            return true;
        }
        if (!_saidNo) log.Info($"{who} keeps to its plain gaits here: {asked.Reason}");
        _saidNo = true;
        return false;
    }

    /// <summary>The ride is over: the body shows what the game wants again.</summary>
    internal void Free(EntityId horse)
    {
        if (_shown.Remove(horse, out var now)) ActorAnimations.Release(now.Lease);
    }
}
