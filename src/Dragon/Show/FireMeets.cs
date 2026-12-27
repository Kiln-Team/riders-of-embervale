// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What the fire of one dragon with a rider meets where it comes down, for everybody who sees it (<see cref="DragonAimWord"/>): what it strikes, and whether that gives way.</summary>
internal sealed class FireMeets
{
    /// <summary>Metres from where the fire is within which a blast is its own, and within which it still burns in the hole it has dug.</summary>
    internal const double Own = 9, InHole = 3;
    /// <summary>Seconds for which something that gave way is still giving way: blasts come one by one.</summary>
    internal const double Lasts = 0.4;

    private FireEnds _strikes = FireEnds.Ground;
    private WorldPosition? _at;
    private (WorldPosition At, OwnStruck What, double When)? _gave;

    /// <summary>It comes down here, on something that stands as long as nobody says otherwise.</summary>
    internal void Strikes(WorldPosition at, FireEnds on) => (_at, _strikes) = (at, on);

    /// <summary>Metres from a blast to where this fire comes down; endless when the blast can't be its own.</summary>
    internal double Off(WorldPosition blast) => _at is { } at && at.DistanceTo(blast) is <= Own and var off ? off : double.PositiveInfinity;

    internal void GivesWay(in OwnBlast blast, double now) => _gave = (blast.At, blast.What, now);

    internal FireEnds Ends(double now)
    {
        if (_strikes == FireEnds.Water || _gave is not { } gave || _at is not { } at) return _strikes;
        var fresh = now - gave.When < Lasts;
        if (gave.What == OwnStruck.Wall) return fresh ? FireEnds.Breaks : _strikes;
        return fresh || Math.Sqrt(Math.Pow(gave.At.X - at.X, 2) + Math.Pow(gave.At.Z - at.Z, 2)) < InHole ? FireEnds.Digs : _strikes;
    }

    /// <summary>Metres from the ground as it was down to where the fire is now, in the hole it has dug; 0 where it digs none.</summary>
    internal float Deep(double now) =>
        Ends(now) == FireEnds.Digs && _gave is { } gave && _at is { } at ? (float)Math.Clamp(gave.At.Y - (OwnNumbers.BlastLow + OwnNumbers.BlastHigh) / 2 - at.Y, 0, OwnNumbers.DigsAtMost) : 0;

    /// <summary>A new breath: whatever the last one did is over.</summary>
    internal void Begins() => (_strikes, _at, _gave) = (FireEnds.Ground, null, null);
}
