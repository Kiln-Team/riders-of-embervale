// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class RisingAir
{
    private const double Fade = 0.5;

    // Kiln announces a volume to both ends before it blows, then adds vertical travel before collision.
    // Never move a player ourselves. Kiln checks that they are really gliding and their game confirmed it.
    private static void Share(Current current)
    {
        current.ShareIn = 1;
        var left = current.Left - AirCurrents.Notice;
        if (left <= 0 || !Capabilities.Is(AirCurrents.Capability)) return;
        var air = current.Air;
        // Keep long-lived columns on one handle. Replace while still blowing, without another ramp.
        var order = new Kiln.AirColumn(air.Foot, air.Top.Y, air.Radius, air.Strength, Math.Min(left, 60))
        {
            SoftEdge = air.Edge, SoftTop = air.Ceiling, SoftBottom = air.Bottom,
            RampIn = current.Gliders is { Active: true } ? 0 : 0.35, RampOut = left > 60 ? 0 : Fade,
        };
        try
        {
            if (current.Gliders?.Update(order) != true) current.Gliders = AirCurrents.Create(order);
            if (current.Gliders.Active) current.ShareIn = left > 60 ? 55 : double.PositiveInfinity;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            // No stage in this world yet. The mount can still use the column.
        }
    }
}
