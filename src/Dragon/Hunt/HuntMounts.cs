// SPDX-License-Identifier: MIT
// Her blows on what the players ride. Whoever sits up there and what carries them are one body to her: what reaches the one reaches the other, and each of the two is hurt once by it.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One of the players' mounts near her, with somebody on it or without. The dragons that somebody rides are none of these.</summary>
/// <param name="At">Its feet, metres from the bait.</param>
internal readonly record struct HuntMount(EntityId Entity, Vector3 At)
{
    /// <summary>Whose it is, and who sits on it.</summary>
    internal EntityId Owner { get; init; }
    internal EntityId Rider { get; init; }
    internal bool Up { get; init; } = true;
    internal bool AtBase { get; init; }
    /// <summary>In the air on a flight.</summary>
    internal bool Flies { get; init; }
    /// <summary>Behind its claws or in its shell.</summary>
    internal bool Guards { get; init; }
    /// <summary>How fast it is: as it canters, and as it gallops.</summary>
    internal StormPace Pace { get; init; } = StormPace.Player;
}

/// <summary>One of her blows on a mount.</summary>
/// <param name="Share">Of its full health what shall be gone, for somebody in the best armor there is: as in <see cref="HuntHit"/>. What a mount gets of that says <see cref="HuntHarm.OnMount"/>.</param>
internal readonly record struct HuntKnock(EntityId Mount, HuntBlow Blow, double Share)
{
    /// <summary>The way it is shoved, level and one metre long; nothing: it stays where it is.</summary>
    internal Vector3 Way { get; init; }
    /// <summary>It goes on for a while, bit by bit: burning ground.</summary>
    internal bool Lingers { get; init; }
    internal bool Burns { get; init; }
}

internal partial interface IHuntHost
{
    /// <summary>The players' mounts near her, their places in metres from the bait.</summary>
    IReadOnlyList<HuntMount> Mounts() => [];
    /// <summary>A blow of hers lands on one of them.</summary>
    void Lands(in HuntKnock knock) { }
}

internal static partial class HuntHarm
{
    /// <summary>What a mount gets of a blow: as much of its health as somebody in weaker armor would lose of theirs.</summary>
    internal const double Mounts = 1.5;
    /// <summary>And so much of that where the ground burns on or a meteor strikes, if nobody sits on it: whoever could lead it out of there may just have been thrown off it. Her blows themselves take all of theirs.</summary>
    internal const double Alone = 0.25;

    /// <summary>The share of a mount's full health that shall be gone after a blow.</summary>
    /// <param name="hurts">The server's setting for her damage.</param>
    /// <param name="through">What its own armor, the server's setting for it and its claws or shell let through, as of any other foe's blow; 1: an average horse in the armor of tier 4.</param>
    internal static double OnMount(double share, double hurts, double through) =>
        share <= 0 || through <= 0 ? 0 : share * Mounts * hurts * through is var takes && share >= Deadly ? Math.Min(takes, 1) : Math.Min(takes, Most);
}

/// <summary>How a blow shoves something as heavy as a horse: a step or two aside, on its feet.</summary>
internal static class HuntShoves
{
    /// <summary>Metres a second along the way, and up: with what the jump itself has lifted it in its first step and falling at 25 m/s² it is off the ground for a third of a second, a hand or two high, and comes down a metre and a half from there.</summary>
    internal const float Fast = 5, Up = 2.5f;
    /// <summary>So far on there has to be ground that bears it, no more than so much higher or lower.</summary>
    internal const float Room = 3, Even = 1.2f;
}

internal sealed partial class HuntMind
{
    /// <summary>The mounts, seen as she sees anybody. She never means one of them: they are only in the way.</summary>
    private readonly Dictionary<EntityId, Hunter> _mounts = [];
    /// <summary>Who sits on which.</summary>
    private readonly Dictionary<EntityId, EntityId> _riders = [];

    /// <summary>Whomever a blow can reach, and what they ride. Whom she goes for, whom she counts and whom she waits for are the hunters alone. The mounts first: what throws somebody off one ends the ride, and with it what its shell keeps from it.</summary>
    private IEnumerable<Hunter> Reached => _mounts.Count == 0 ? _hunters.Values : _mounts.Values.Concat(_hunters.Values);

    /// <summary>Whose body that is: a mount goes with whoever sits on it.</summary>
    private EntityId Whose(EntityId who) => _riders.GetValueOrDefault(who, who);

    /// <summary>A mount that nobody sits on.</summary>
    private bool IsAlone(EntityId who) => _mounts.ContainsKey(who) && !_riders.ContainsKey(who);

    /// <summary>What somebody sits on.</summary>
    private EntityId Under(EntityId rider)
    {
        foreach (var (mount, who) in _riders)
            if (who == rider) return mount;
        return EntityId.None;
    }

    /// <summary>For as long as she spares whoever was thrown she spares what they sat on: it stands where the next blow comes down, and nobody is there to ride it away. And if they weren't thrown she spares neither.</summary>
    private void SparesToo(EntityId mount, EntityId rider)
    {
        if (mount.IsNone) return;
        if (_stands.TryGetValue(rider, out var until)) _stands[mount] = until;
        else _stands.Remove(mount);
    }

    /// <summary>Takes the mounts in. Whoever sits on one has their feet where it has its own: high up there they would be out of reach of what runs over the ground, and it throws the horse from under them. In the air each of the two is where it is.</summary>
    private IReadOnlyList<DragonVisitor> Mounted(IReadOnlyList<DragonVisitor> players)
    {
        _riders.Clear();
        var mounts = _host.Mounts();
        _groundMounts = mounts;
        foreach (var gone in _mounts.Keys.Where(k => !mounts.Any(m => m.Entity == k)).ToArray()) _mounts.Remove(gone);
        if (mounts.Count == 0) return players;
        var all = players.ToArray();
        foreach (var mount in mounts)
        {
            var rider = mount.Rider.IsNone ? -1 : Array.FindIndex(all, p => p.Entity == mount.Rider);
            if (rider >= 0)
            {
                if (!mount.Flies) all[rider] = all[rider] with { At = mount.At };
                _riders[mount.Entity] = mount.Rider;
            }
            // What she never hurts of a player she doesn't hurt of their horse. Whose it is nobody can tell: it is spared as they would be.
            var whose = rider >= 0 ? rider : Array.FindIndex(all, p => p.Entity == mount.Owner);
            if (whose < 0)
            {
                _mounts.Remove(mount.Entity);
                continue;
            }
            var its = all[whose];
            // The same one as before: she has to know whom she has already flown through.
            if (!_mounts.TryGetValue(mount.Entity, out var seen)) _mounts[mount.Entity] = seen = new();
            seen.Now = its with { Entity = mount.Entity, At = mount.At, Up = mount.Up, AtBase = mount.AtBase || rider >= 0 && its.AtBase, Flies = mount.Flies, Shield = mount.Guards, Rolls = false, Holds = false, Dragon = EntityId.None, Drifts = false, Horse = EntityId.None };
            seen.Pace = mount.Pace;
        }
        return all;
    }

    /// <summary>A blow has reached one of them, and takes what it would take of anybody; only of burning ground and of meteors less, if it is alone. Nobody throws it over: it is shoved aside, where there is ground for it.</summary>
    /// <returns>Whether it was one.</returns>
    private bool Knocks(in HuntHit hit)
    {
        if (!_mounts.TryGetValue(hit.Who, out var mount)) return false;
        var way = hit.Throws >= HuntThrow.Down && !mount.Now.Flies && hit.Way != default && Stands(mount.Now.At, hit.Way) ? hit.Way : default;
        _host.Lands(new HuntKnock(hit.Who, hit.Blow, hit.Share * ((hit.Lingers || hit.Blow == HuntBlow.Meteors) && IsAlone(hit.Who) ? HuntHarm.Alone : 1)) { Way = way, Lingers = hit.Lingers, Burns = hit.Burns });
        // One blow at a time, as for anybody: until they would stand on their feet again. If somebody sits on it they say so for both.
        if (HuntThrows.Up(hit.Throws) is > 0 and var up) _stands[hit.Who] = _clock + up;
        return true;

        bool Stands(Vector3 at, Vector3 to) => _floor is not { } floor || floor.Known && floor.Lives(at + to * HuntShoves.Room) is { } ground && Math.Abs(ground - at.Y) <= HuntShoves.Even;
    }
}

/// <summary>Riders whom a blow takes out of the saddle. The seat lets go a step or two later, and only then can they be thrown: until then the blow waits for them.</summary>
internal static class HuntUnseats
{
    /// <summary>Seconds it waits. Whoever still sits there then (another mod can refuse it) gets the blow in the saddle.</summary>
    internal const double Most = 0.6;

    /// <summary>Whether a blow takes them out of the saddle before it lands: those that throw do, but for one that a guard may still hold. Whoever holds it is thrown afterwards, if the game says it didn't.</summary>
    internal static bool First(in HuntHit hit, bool guards) => hit.Throws >= HuntThrow.Down && !(hit.Blocks && guards);

    /// <summary>Whether it takes them out once the game has said so. A guard that held keeps them in the saddle: on foot a whole swipe still throws them a few metres then, up there the mount takes that.</summary>
    internal static bool After(HuntThrow throws, bool held) => !held && throws >= HuntThrow.Down;
}
