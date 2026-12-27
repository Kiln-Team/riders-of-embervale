// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Tar where one that waits for bait would have deep water (<see cref="BaitRider"/>). Nobody flies in a ground, and nobody would see anything in it: it stays afloat, goes along by the driver as on land,
/// and rolls at the top of the tar, so that its rider goes under and comes up again with every roll. How deep it lies is <see cref="TarDepth"/>'s, whatever it is told of up and down.
/// </summary>
internal sealed class TarDepths(ISaddleHost host, HorseBody horse, EntityId rider, TarBath bath) : IDiveHost
{
    private readonly TarDepth _tar = new(bath, horse.Mount.Reins.FloatsFrom);
    /// <summary>Seconds between two tries to keep the tar's effects off its rider: the server can't always do it at once.</summary>
    private const double AsksEvery = 0.5;
    private IDisposable? _clean;
    private double _asks = AsksEvery;

    /// <summary>It has no bed: one asks for the height over it in vain.</summary>
    public AirNow Read(RideSnapshot ride) => default;

    public string? TakeOff(RideSnapshot ride, out bool later)
    {
        later = false;
        _clean ??= host.KeepsTarOff(rider, bath, TarDepth.Spares);
        return null;
    }

    public void Passes(double seconds)
    {
        _tar.Keeps(host, horse.Horse, seconds);
        if (_clean is null && (_asks -= seconds) <= 0) (_asks, _clean) = (AsksEvery, host.KeepsTarOff(rider, bath, TarDepth.Spares));
        // Its rider goes under with every roll, but for the game they would stand in it all the while, deeper and deeper.
        if (host.OnTar(rider, bath)) host.LiesIn(rider, 0);
    }

    public bool Fly(RideSnapshot ride, in AirOrder order)
    {
        var (way, look) = (new Vector2(order.Velocity.X, order.Velocity.Z), new Vector2(order.Look.X, order.Look.Z));
        var speed = way.Length();
        return host.Drive(horse, new HandlingOrder(speed > 0.01f ? way / speed : Vector2.Zero, look, speed, false));
    }

    public bool Drop(RideSnapshot ride)
    {
        if (_clean is { } clean) SaddleCoordinator.Quietly(clean.Dispose);
        _clean = null;
        return true;
    }

    public void Landed(RideSnapshot ride) { }
    public bool Aground => !host.OnTar(horse.Horse, bath);
    /// <summary>Its top is the ground that the looks meet.</summary>
    public double WaterOver(WorldPosition ground) => 0;
    public void Breathe(EntityId horse) { }
}
