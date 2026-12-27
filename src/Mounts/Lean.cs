// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// How far an animal leans into a turn, and where that puts its rider. The clips of its turning gaits lean by the same numbers ("turns" in its file):
/// a rider sits where the saddle is only as long as both agree, so a test compares them.
/// </summary>
internal sealed class Lean
{
    /// <summary>Degrees in the sharpest turn (<see cref="Reins.Turns"/>), by speed. A body that goes round has to lean by tan = v·w/g, and a game's
    /// animal turns far too sharp for that: this is what a heavy one does at most.</summary>
    internal (double Speed, double Degrees)[] Most { get; }
    /// <summary>Metres the back goes down in the sharpest turn, so that the outer legs reach the ground.</summary>
    internal (double Speed, double Metres)[] Sinks { get; }
    internal double SinksMost { get; }
    /// <summary>A jump and a landing have one lean each, whatever the speed: that of these speeds.</summary>
    internal double LeapLike { get; }
    internal double LandLike { get; }

    private readonly Gaits _gaits;
    private readonly double _swim;
    private readonly Swimmer? _swimmer;

    internal Lean(MountPart mount, Gaits gaits, Reins reins)
    {
        var turns = mount["turns"];
        (Most, Sinks) = (Table(turns, "lean"), Table(turns, "sink"));
        SinksMost = Sinks.Max(row => row.Metres);
        (LeapLike, LandLike) = mount["made"].Two("leap_and_land_lean_like");
        (_gaits, _swim, _swimmer) = (gaits, reins.Swim, reins.Swimmer);
    }

    private static (double, double)[] Table(MountPart turns, string name)
    {
        var rows = turns.Rows(name, 2);
        if (rows.Length == 0) throw turns.Wrong(name, "is empty");
        for (var i = 1; i < rows.Length; i++)
            if (rows[i][0] <= rows[i - 1][0]) throw turns.Wrong(name, "has to go up from one speed to the next");
        return [.. rows.Select(row => (row[0], row[1]))];
    }

    internal static double At((double Speed, double Value)[] table, double speed)
    {
        for (var i = 1; i < table.Length; i++)
        {
            var (from, to) = (table[i - 1], table[i]);
            if (speed < to.Speed) return from.Value + (to.Value - from.Value) * Math.Max(0, speed - from.Speed) / (to.Speed - from.Speed);
        }
        return table[^1].Value;
    }

    /// <summary>The place on the animal that <paramref name="upright"/> becomes when it leans: <paramref name="bend"/> -1 to 1, to the right.</summary>
    internal AttachmentOffset Of(in AttachmentOffset upright, double bend, double speed)
    {
        if (bend == 0) return upright;
        var angle = bend * At(Most, speed) * Math.PI / 180;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)-angle);
        // About the ground it stands on, not about its middle.
        var at = Vector3.Transform(upright.Position, turn);
        at.Y -= (float)(Math.Abs(bend) * At(Sinks, speed));
        return new(at, Quaternion.Normalize(turn * upright.Orientation));
    }

    /// <summary>The speed whose lean a state of the graph has.</summary>
    internal double SpeedOf(uint state, double speed) => HorseClips.LegsOf(state) switch
    {
        Legs.Leap => LeapLike,
        Legs.LandRunning or Legs.LandRunningOff => LandLike,
        Legs.Walk or Legs.Wade => _gaits.SpeedOf(HorseGait.Walk),
        Legs.Swim => _swim,
        Legs.Trot => Within(HorseGait.Trot, speed),
        Legs.Canter or Legs.CanterOff => Within(HorseGait.Canter, speed),
        Legs.Gallop or Legs.GallopOff => Within(HorseGait.Gallop, speed),
        _ => _swimmer?.Owns(state) == true ? _swim : 0,
    };

    private double Within(HorseGait gait, double speed)
    {
        var (least, most) = _gaits.TurnsOf(gait);
        return Math.Clamp(speed, least, most);
    }
}
