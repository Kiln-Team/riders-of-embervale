// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Snapshot of one out mount or waiting dragon checked by <see cref="HomeReturn"/>.</summary>
internal readonly record struct OutMountRef(
    EntityId Body,
    Guid MountId,
    bool IsDragon,
    Mount? Mount,
    string? Name,
    WorldPosition Position,
    bool IsRidden,
    bool IsDowned)
{
    internal object DisplayName => TextKey.MountName(Name, IsDragon, Mount);
}

/// <summary>What <see cref="HomeReturn"/> needs from the running game. Tests implement this without a server.</summary>
internal interface IHomeReturnHost
{
    bool Ready { get; }
    HorseRules Rules { get; }
    IEnumerable<EntityId> InGamePlayers { get; }
    WorldPosition? PositionOf(EntityId entity);
    IReadOnlyList<OutMountRef> OutMountsOf(EntityId player);
    Task<bool> SendMountHomeAsync(EntityId player, OutMountRef mount);
    void Tell(EntityId player, StableReply reply);
}

/// <summary>
/// "Mounts always go home when they are not with you" (on by default, configurable distance):
/// whenever an out mount or waiting dragon is neither ridden nor within <see cref="HorseRules.CareLeaveHomeMeters"/> (default 150 m)
/// for <see cref="CareNumbers.LeaveHomeDelaySeconds"/> (60 s) — because the owner walked/rode off, teleported via altar, died and woke
/// up elsewhere, or a following mount couldn't reach them — it goes home by itself and tells its owner in one line.
/// Needs do not sink while it is away heading home (<see cref="IsReturning"/>).
/// </summary>
internal sealed class HomeReturn(IHomeReturnHost host)
{
    internal const double CheckEvery = 1.0;

    private readonly Dictionary<EntityId, (EntityId Player, Guid Mount, double Seconds)> _awaySeconds = [];
    private readonly HashSet<EntityId> _sending = [];
    private double _accum;
    private int _epoch;

    /// <summary>True while this out body is beyond the leave-home distance and counting down to go home (pauses need drain).</summary>
    internal bool IsReturning(EntityId body) => !body.IsNone && (_awaySeconds.ContainsKey(body) || _sending.Contains(body));

    internal void Reset()
    {
        _epoch++;
        _awaySeconds.Clear();
        _sending.Clear();
        _accum = 0;
    }

    internal void Tick(double seconds)
    {
        if (!host.Ready || !double.IsFinite(seconds) || seconds <= 0) return;
        if (!host.Rules.MountsGoHomeByThemselves)
        {
            if (_awaySeconds.Count > 0) _awaySeconds.Clear();
            return;
        }
        _accum += seconds;
        if (_accum < CheckEvery) return;
        var dt = _accum;
        _accum = 0;

        var limit = Math.Clamp(host.Rules.CareLeaveHomeMeters, 50.0, 500.0);
        HashSet<EntityId> seen = [];

        foreach (var player in host.InGamePlayers.ToArray())
        {
            if (host.PositionOf(player) is not { } ownerPos) continue;
            foreach (var mount in host.OutMountsOf(player).ToArray())
            {
                if (mount.Body.IsNone || mount.IsDowned) continue;
                seen.Add(mount.Body);

                if (mount.IsRidden || _sending.Contains(mount.Body))
                {
                    _awaySeconds.Remove(mount.Body);
                    continue;
                }

                var dist = ownerPos.DistanceTo(mount.Position);
                if (dist <= limit)
                {
                    _awaySeconds.Remove(mount.Body);
                    continue;
                }

                // A new animal may reuse the previous one's entity between two scans.
                var previous = _awaySeconds.GetValueOrDefault(mount.Body);
                var away = (previous.Player == player && previous.Mount == mount.MountId ? previous.Seconds : 0) + dt;
                _awaySeconds[mount.Body] = (player, mount.MountId, away);
                if (away >= host.Rules.ReturnDelaySeconds)
                {
                    _awaySeconds.Remove(mount.Body);
                    _sending.Add(mount.Body);
                    _ = SendHomeAsync(player, mount, _epoch);
                }
            }
        }

        foreach (var body in _awaySeconds.Keys.Where(b => !seen.Contains(b)).ToArray())
            _awaySeconds.Remove(body);
    }

    private async Task SendHomeAsync(EntityId player, OutMountRef mount, int epoch)
    {
        try
        {
            if (await host.SendMountHomeAsync(player, mount) && epoch == _epoch)
                host.Tell(player, StableReply.Done("care/went-home", mount.DisplayName).On(mount.Mount));
        }
        finally
        {
            if (epoch == _epoch) _sending.Remove(mount.Body);
        }
    }
}
