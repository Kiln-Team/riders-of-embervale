// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One leap up or down a cliff on a <see cref="CliffRound"/>, from the metre of it where it is off the ground to the one where it lands.</summary>
/// <param name="From">Metres along the round, and how high the ground is there.</param>
/// <param name="High">Metres it rises over where it took off.</param>
internal readonly record struct CliffLeap(double From, double FromY, double To, double ToY, double High)
{
    internal double Far => To - From;
    private double Up => Math.Sqrt(2 * Leaping.Gravity * High);
    /// <summary>Seconds in the air.</summary>
    internal double Seconds => Up / Leaping.Gravity + Math.Sqrt(2 * Math.Max(0, High - (ToY - FromY)) / Leaping.Gravity);
    /// <summary>Metres a second along the ground.</summary>
    internal double Speed => Far / Seconds;
    /// <summary>How high its feet are, so many metres on from where it took off.</summary>
    internal double HeightAt(double metres)
    {
        var after = metres / Speed;
        return FromY + Up * after - Leaping.Gravity * after * after / 2;
    }
}

/// <summary>
/// A round for one that runs with its rider (<see cref="RunLife"/>) that leads over cliffs and has been looked at beforehand (<see cref="CliffSearch"/>): a circle, always to its left like the one it runs otherwise, through the
/// place where it sat. All of it is ground it can run on, but for the leaps.
/// </summary>
/// <param name="start">Where the round begins, and the way it goes there, in degrees.</param>
/// <param name="length">Metres once round.</param>
internal sealed class CliffRound(Flat start, double yaw, double length, IReadOnlyList<CliffLeap> leaps)
{
    private readonly double _radius = length / (2 * Math.PI);
    private readonly Flat _middle = start.Along(yaw - 90, length / (2 * Math.PI));

    internal double Length => length;
    /// <summary>In the order they come.</summary>
    internal IReadOnlyList<CliffLeap> Leaps => leaps;

    private double Degrees(double metres) => metres * 360 / length;

    /// <summary>The place so many metres along it, and the way it goes there.</summary>
    internal Flat At(double metres) => _middle.Along(yaw + 90 - Degrees(metres), _radius);
    internal double Yaw(double metres) => yaw - Degrees(metres);
    /// <summary>How far along it somebody is who is somewhere near it: from 0 to its length.</summary>
    internal double Of(Flat at) => On(-Handling.Off(_middle.Toward(at), yaw + 90) * length / 360);
    /// <summary>Metres somebody is outside of it; less than 0: inside.</summary>
    internal double Outside(Flat at) => _middle.To(at) - _radius;
    /// <summary>Metres on from one place on it to another.</summary>
    internal double On(double metres) => (metres % length + length) % length;

    /// <summary>The leap that comes next, and how far it still is to where it takes off.</summary>
    internal (double Metres, CliffLeap Leap)? Next(double from)
    {
        (double Metres, CliffLeap Leap)? next = null;
        foreach (var leap in leaps)
            if (On(leap.From - from) is var metres && (next is not { } nearer || metres < nearer.Metres))
                next = (metres, leap);
        return next;
    }
}
