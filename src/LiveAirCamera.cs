// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary><see cref="AirCamera"/> in Kiln's words. An older Kiln doesn't know them: nobody may come here before they have asked whether this one does.</summary>
internal static class LiveAirCamera
{
    internal static bool Follows => Enum.IsDefined(CameraCapability.LocalMotion) && Enum.IsDefined(CameraCapability.LocalTilt);
    internal static bool Pushes => Enum.IsDefined(CameraCapability.LocalKick);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static CameraProfile Of(CameraProfile air, AirCamera view) => air with
    {
        BySpeed = Rows.Of(view),
        SpeedEase = Time(view.Eases),
        Lead = new CameraLead { Seconds = (float)view.Leads.Seconds, MostMetres = (float)view.Leads.Most, Ease = Time(view.Leads.Ease) },
        Tilt = view.Tilts.Most <= 0 ? null : new CameraTilt { DegreesPerTurnRate = (float)(view.Tilts.Degrees / 90), MostDegrees = (float)view.Tilts.Most, Ease = Time(view.Tilts.Ease) },
    };

    /// <summary>The same view without what <see cref="Of"/> puts in; null if there is nothing of it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static CameraOverride? Plain(CameraOverride view) =>
        view.Profile is { } air && (air.BySpeed is not null || air.Lead is not null || air.Tilt is not null) ? view with { Profile = air with { BySpeed = null, Lead = null, Tilt = null } } : null;

    /// <summary>Made once: Kiln takes equal rows in another list for another view. In a class of its own, for an older Kiln stumbles over the type of these fields.</summary>
    private static class Rows
    {
        private static readonly ConditionalWeakTable<AirCamera, IReadOnlyList<CameraSpeedRow>> s_made = [];

        internal static IReadOnlyList<CameraSpeedRow> Of(AirCamera view) => s_made.GetValue(view, static v => Make(v));

        private static IReadOnlyList<CameraSpeedRow> Make(AirCamera view) =>
            [.. view.BySpeed.Select(v => new CameraSpeedRow((float)v.Speed, (float)v.Back, (float)v.Opens) { TrembleMetres = (float)v.Trembles })];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static CameraResult Push(CameraLease lease, in AirKick kick) => Kiln.Camera.Kick(lease, Way(kick), Time(kick.Rises), Time(kick.Falls));

    /// <summary>In the camera's own axes, where ahead is towards the animal.</summary>
    internal static Vector3 Way(in AirKick kick) => new((float)kick.Side, (float)kick.Up, -(float)kick.Back);

    // Kiln takes whole milliseconds.
    private static TimeSpan Time(double seconds) => TimeSpan.FromMilliseconds(Math.Round(1000 * seconds));
}
