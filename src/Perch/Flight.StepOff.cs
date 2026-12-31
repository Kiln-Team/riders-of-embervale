// SPDX-License-Identifier: MIT
using Kiln;
using System.Numerics;
using static WarHorse.WallSense;

namespace WarHorse;

internal sealed partial class Flight
{
    /// <summary>On a narrow shelf the mount stays braced. Carry the boots over the rim before letting go of the seat.</summary>
    internal bool StepOntoShelf(RideSnapshot ride, ref AttachmentOffset place)
    {
        if (_perch is not { Stage: GripStage.StepOff } p || _was is not { } feet) return false;
        var how = horse.Mount.Perches!;
        if (p.Seat is null)
        {
            // The decision to try used this step's rays for the mount.
            if (p.Since <= SaddleTick.MovesFor) return true;
            var found = Footing(p, out p.Stand);
            if (found == Probe.Later && p.Since < Agrees) return true;
            if (found != Probe.Yes) return Stay(ride);
            (p.Seat, p.Since) = (place, 0);
        }

        var seat = p.Seat.Value;
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)Flying.Radians(p.Grip.Heading));
        var lean = AirShow.Of((p.Grip.Pitch, 0));
        var rotation = yaw * lean;
        var t = (float)WarHorse.Wings.Smooth(p.Since / how.StepOff);
        var offset = Vector3.Lerp(Vector3.Transform(seat.Position, rotation), Delta(p.Stand, p.Grip.Feet), t);
        offset += Vector3.UnitY * (4 * t * (1 - t) * how.StepUp);
        var to = new AttachmentOffset(Vector3.Transform(offset, Quaternion.Conjugate(rotation)), Quaternion.Slerp(seat.Orientation, Quaternion.Conjugate(lean), t));
        var moved = world.MoveRider(ride, to);
        if (moved is MoveAnswer.There or MoveAnswer.Sent) place = to;
        if (moved == MoveAnswer.Never || p.Since > how.StepOff + Agrees) return Stay(ride);
        if (t < 1 || moved != MoveAnswer.There) return true;
        // Until both the final attachment and the rock under it are confirmed, even Sneak + Jump cannot drop the rider.
        var floor = Footing(p, out var stand);
        if (floor == Probe.Later) return true;
        if (floor != Probe.Yes || Add(feet, Vector3.Transform(place.Position, rotation)).DistanceTo(stand) > 0.06) return Stay(ride);
        OffOnShelf = true;
        return true;

        Probe Footing(Perching perch, out WorldPosition stand)
        {
            var found = perch.Search.CanStand(out stand, riderOnly: true);
            if (found != Probe.Yes) return found;
            if (host.WaterOver(stand) > 0 || world.InTar(stand)) return Probe.No;
            return world.NothingStands(stand, stand, horse.Horse, ride.Rider);
        }

        bool Stay(RideSnapshot seatRide)
        {
            Refuses(seatRide, "air/no-room", "no safe step onto the shelf");
            BackInSeat();
            return false;
        }
    }

    private void BackInSeat()
    {
        OffOnShelf = false;
        if (_perch is not { Stage: GripStage.StepOff } p) return;
        p.Off = false;
        p.Start(GripStage.Rest);
    }
}
