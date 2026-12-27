// SPDX-License-Identifier: MIT
// Something great shoves a mount that nobody rides: a dragon's blow (src/SaddleStruck.cs).
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A body that takes orders for as long as it is shoved. Thrown away it is let go again.</summary>
internal interface IShovedBody : IDisposable
{
    /// <summary>Whether it takes them already. Null: it won't, or no more.</summary>
    bool? Obeys { get; }
    /// <summary>Whether nothing carries it right now. Null: the game doesn't say.</summary>
    bool? InAir { get; }
    /// <summary>For this step: that way, with its nose where it is. False: it can't jump, and does nothing.</summary>
    bool Goes(Vector2 way, bool jumps);
    /// <summary>So many metres a second over the ground, and up; null: as it does by itself.</summary>
    void Flies(Vector2 to, double? up);
}

/// <summary>
/// One shove. On the ground a body goes the way it is told to and no other: a speed that is written to it there is gone again in the same step. So it is told to jump, as under a rider, and as soon as
/// nothing carries it, it gets the speed of the shove, until it stands again. What can't jump goes a step that way.
/// </summary>
internal sealed class Shoving(IShovedBody body, Vector2 to, double up) : IDisposable
{
    /// <summary>Seconds until it has to take orders, until it has to be off the ground, for a step of one that can't jump, and for all of it.</summary>
    internal const double Waits = 0.5, Springs = 0.5, Steps = 0.35, Most = 1.6;
    private readonly Vector2 _way = to == Vector2.Zero ? to : Vector2.Normalize(to);
    private double _for, _since;
    private bool _told, _jumps, _off;

    /// <returns>Whether it goes on.</returns>
    internal bool Step(double seconds)
    {
        _for += seconds;
        if (_for > Most || body.Obeys is not { } obeys) return false;
        if (!obeys) return _for <= Waits;
        if (!_told)
        {
            (_told, _jumps) = (true, body.Goes(_way, true));
            return _jumps || body.Goes(_way, false);
        }
        _since += seconds;
        if (_jumps && body.InAir == true)
        {
            body.Flies(to, _off ? null : up);
            _off = true;
        }
        // Down again.
        else if (_off || _since > (_jumps ? Springs : Steps)) return false;
        return body.Goes(_way, false);
    }

    public void Dispose() => body.Dispose();
}

/// <summary>An animal of the players that Kiln's own orders for pets leave to the mod for a moment: by the right of a rider, which goes before those. Whoever gets on takes it over.</summary>
internal sealed class LiveShoved(EntityId horse, HorseReins reins, HorseFeet feet, Logger log) : IShovedBody
{
    private ControlLeaseId? _lease;
    private ControlLeaseSnapshot? _now;

    public bool? Obeys
    {
        get
        {
            if (!CreatureControl.Available || !Capabilities.Is("creature_control")) return null;
            if (_lease is not { } lease)
            {
                var asked = CreatureControl.Acquire(EntityRef.Of(horse), ControlRole.Ridden, CreatureControl.NewRequestId());
                if (asked.Ok) _lease = asked.Lease;
                else log.Info($"{horse} isn't shoved: {asked.Reason}");
                return asked.Ok ? false : null;
            }
            _now = CreatureControl.Inspect(lease);
            return _now is not { IsTerminal: false } ? null : _now.CanDrive;
        }
    }

    public bool? InAir => feet.InAir(horse);

    public bool Goes(Vector2 way, bool jumps)
    {
        if (_now is not { CanDrive: true } authority || World.Transform(horse) is not { } stands) return false;
        var (sin, cos) = Math.SinCos(stands.YawDegrees * Math.PI / 180);
        return CreatureControl.DriveGround(authority, new(way, new((float)sin, (float)cos), jumps ? GroundGait.Run : GroundGait.Walk, jumps)) == GroundDriveResult.Queued;
    }

    public void Flies(Vector2 to, double? up) => reins.Shove(horse, to, up);

    public void Dispose()
    {
        if (_lease is not { } lease || _now is { IsTerminal: true }) return;
        _lease = null;
        try { _ = CreatureControl.Release(lease); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Info($"{horse} isn't let go after a shove: {e.Message}"); }
    }
}
