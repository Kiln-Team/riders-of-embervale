// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the rider is looking at on the press. A combat lock gets first choice, never an exemption from reach or hostility.</summary>
internal readonly record struct StrikeSight(WorldPosition Eye, Vector3 Look, EntityId Locked = default)
{
    internal EntityId Pick(IBlowHost host, HorseMoment who, WorldPosition from, double reach, double angle)
    {
        if (Eligible(Locked) is not null && host.IsFoe(Locked)) return Locked;
        if (!(Look.LengthSquared() > 0)) return default;
        var looks = Vector3.Normalize(Look);
        var best = Math.Cos(Flying.Radians(angle));
        var found = EntityId.None;
        foreach (var foe in host.FoesNear(from, reach))
        {
            if (Eligible(foe) is not { } at) continue;
            var to = new Vector3((float)(at.X - Eye.X), (float)(at.Y + 1 - Eye.Y), (float)(at.Z - Eye.Z));
            var facing = Vector3.Dot(to, looks) / to.Length();
            if (facing > best) (best, found) = (facing, foe);
        }
        return found;

        WorldPosition? Eligible(EntityId foe) =>
            !foe.IsNone && foe != who.Rider && foe != who.Horse && host.PositionOf(foe) is { } p &&
            p.Y < from.Y && from.DistanceTo(p) <= reach ? p : null;
    }
}
