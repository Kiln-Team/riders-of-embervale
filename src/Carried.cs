// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>An enemy that hangs on an animal's root by Kiln's attachments (docs/kiln/services/attachments.md). Its own mind is held by a status meanwhile (<see cref="IBlowHost.Hold"/>).</summary>
internal sealed class Carried : ICarried
{
    private readonly AttachmentHandle _handle;
    private readonly Logger _log;
    private bool _over;

    public AttachmentOffset From { get; }

    private Carried(AttachmentHandle handle, AttachmentOffset from, Logger log) => (_handle, From, _log) = (handle, from, log);

    /// <returns>null: this game can't do it, or not with these two. The enemy stays where it stands then, and everything else happens all the same.</returns>
    internal static Carried? Take(EntityId foe, EntityId by, LiveWorld world, Logger log)
    {
        try
        {
            if (!Attachments.RootAvailable || world.TransformOf(foe) is not { } it || world.TransformOf(by) is not { } body) return null;
            // Whoever hangs on a root takes over its size. Two of different sizes would be seen to grow or shrink.
            if (Math.Abs(Creatures.Of(foe).Scale - Creatures.Of(by).Scale) > 0.01) return null;
            if (Attachments.Capture(EntityRef.Of(by)) is not { } parent || Attachments.Capture(EntityRef.Of(foe)) is not { } child) return null;
            var back = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(-body.YawDegrees * Math.PI / 180));
            var way = Vector3.Transform(new((float)(it.Position.X - body.Position.X), (float)(it.Position.Y - body.Position.Y), (float)(it.Position.Z - body.Position.Z)), back);
            AttachmentOffset from = new(way, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)((it.YawDegrees - body.YawDegrees) * Math.PI / 180)));
            var start = Attachments.Attach(new AttachmentRelation(parent, child, AttachmentTarget.Root, from, InheritScale: true));
            if (start.Handle is { } handle) return new(handle, from, log);
            log.Info($"{foe} can't be carried by {by}: {start.Reason}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or NotSupportedException or KeyNotFoundException) { log.Info($"{foe} can't be carried by {by}: {e.Message}"); }
        return null;
    }

    public void To(in AttachmentOffset place)
    {
        if (_over) return;
        // One that isn't through yet is followed by the next.
        try { _handle.Update(place); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { _over = true; }
    }

    public void Dispose()
    {
        if (_over) return;
        _over = true;
        try { _handle.End(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { _log.Info($"An enemy wasn't let go: {e.Message}"); }
    }
}
