// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// A ridden horse that stands while somebody gets on or off, whatever the rider's keys say. Kiln's seat steers the horse on a lease of ours
/// and in the same step, before the mods; the last order of a step wins. So an order to stand, given each step, holds it.
/// </summary>
internal sealed class HorseHold(Logger log)
{
    private static readonly GroundDriveCommand Stand = new(Vector2.Zero, Vector2.Zero, GroundGait.Walk);
    private readonly Dictionary<EntityId, ControlLeaseId> _leases = [];
    private IDisposable? _changes;
    private bool _saidNo;

    internal void Listen() => _changes ??= Events.On<ControlChangedEvent>(e =>
    {
        var body = e.After.Body.Entity;
        if (e.After.EffectiveRole == ControlRole.Ridden && e.After.State == ControlLeaseState.Active) _leases[body] = e.Lease;
        else if (_leases.TryGetValue(body, out var held) && held == e.Lease && e.After.IsTerminal) _leases.Remove(body);
    });

    /// <summary>The seat's right to steer this horse, or null when nobody rides it.</summary>
    internal ControlLeaseSnapshot? Authority(EntityId horse)
    {
        if (!CreatureControl.Available || !_leases.TryGetValue(horse, out var lease)) return null;
        try { return CreatureControl.Inspect(lease) is { CanDrive: true } authority ? authority : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    /// <summary>Stands for this step. False when the horse goes where its rider steers it.</summary>
    internal bool Hold(EntityId horse)
    {
        if (Authority(horse) is not { } authority) return false;
        try
        {
            var answer = CreatureControl.DriveGround(authority, Stand);
            if (answer == GroundDriveResult.Queued) return true;
            Say(answer.ToString());
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Say(e.Message); }
        return false;
    }

    private void Say(string? why)
    {
        if (!_saidNo) log.Info($"A horse can't be held still while its rider gets on: {why}");
        _saidNo = true;
    }
}
