// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal interface IWallHost : IDiveHost
{
    WallSense WallSense() => new();
    string? TakeWall(RideSnapshot ride, Clings how, double height, out bool later);
    /// <summary>The land as one that crawls feels it.</summary>
    IRollingLand Land => LoadedRolling.Here;
    /// <summary>The same as <see cref="TakeWall"/> for one that is ridden over rock.</summary>
    string? TakesHold(RideSnapshot ride, Clings how, double height, out bool later) => TakeWall(ride, how, height, out later);
    bool Grip(RideSnapshot ride, in FlightVelocity order);
}

internal sealed partial class LiveFlight : IWallHost
{
    /// <summary>Half the thickness of the body on a wall.</summary>
    internal static float Radius(Clings how) => Math.Min(how.Width, how.Chest * 0.75f);

    /// <summary>The usual upright collider would hold the feet away from the wall. Turn the rider's capsule with them.</summary>
    public string? TakeWall(RideSnapshot ride, Clings how, double height, out bool later) => Takes(ride, how, height, null, out later);

    /// <summary>The crawl puts its feet where they belong. The game must not lift them over whatever it takes for a step on top of that.</summary>
    public string? TakesHold(RideSnapshot ride, Clings how, double height, out bool later) =>
        Takes(ride, how, height, Capabilities.Is("creature_control.flight.step_height") ? StepsOver : null, out later);

    private const float StepsOver = 0.3f;

    private string? Takes(RideSnapshot ride, Clings how, double height, float? step, out bool later)
    {
        later = false;
        try
        {
            if (!Capabilities.Is(Shaped)) return Capabilities.Why(Shaped) ?? "No turning flight body";
            var radius = Radius(how);
            var flight = new FlightTakeOff
            {
                Mode = FlightMode.Hover, Style = TakeOffStyle.Running,
                Body = new FlightBody(Vector3.UnitY * how.Chest, Vector3.UnitY * ((float)height - radius), radius) { StepHeight = step },
            };
            return Goes(ride, flight, out later);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return e.Message; }
    }

    public bool Grip(RideSnapshot ride, in FlightVelocity order) => Drive(ride, order);
}
