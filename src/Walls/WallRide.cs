// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Steering for the first descent, on a wild one. X goes to the rider's right looking into the rock,
/// Y towards the sky. Turning happens about the rock normal, including a full half-turn to go down.</summary>
internal sealed class WallRide(Clings how)
{
    internal bool On { get; private set; }
    internal Vector3 Normal { get; private set; }
    internal Vector3 Facing { get; private set; }

    /// <summary>Within so many degrees of where it is to go it walks on in an arc. From the second on it turns on the spot.</summary>
    private const float Arcs = 30, Pivots = 75;

    /// <summary>How fast it turns, in degrees a second, to the right of its rider.</summary>
    internal float Turn { get; private set; }
    /// <summary>Metres a second along the rock.</summary>
    internal float Pace { get; private set; }
    /// <summary>The graph's numbers for its climb: -1 to 1 as it walks round to the right, and 0 to 1 from its climb to its fastest.</summary>
    internal float Bend => Math.Clamp(Turn / how.Arc, -1, 1);
    internal float Quick => Math.Clamp((Pace - how.Speed) / (how.Sprint - how.Speed), 0, 1);
    /// <summary>How its tail lies (<see cref="Clings.TailAlong"/>), with its place so many metres above the ground: that is so far back along the rock, the way its tail goes.</summary>
    /// <param name="rises">Metres a second up; null: as it walks.</param>
    internal double Along(double height, double? rises = null) =>
        Facing.Y > 0.05f ? how.TailAlong((height + (rises ?? Facing.Y * Pace) * how.TailAhead) / Facing.Y) : 0;
    /// <summary>How far the rock under it leans back, for the poses of its tail.</summary>
    internal double Slope => how.Slope(Normal);

    internal void Enter(Vector3 normal, Vector3 facing)
    {
        Normal = Vector3.Normalize(normal);
        Facing = Tangent(facing, Normal);
        if (!On) Pace = 0;
        On = true;
        Turn = 0;
    }

    internal void Halt() => (Turn, Pace) = (0, 0);

    internal void Leave() => (On, Turn, Pace) = (false, 0, 0);

    /// <param name="speed">Metres a second; null: its own on a wall.</param>
    internal Vector3 Steer(Vector2 move, double seconds, double? speed = null)
    {
        if (!On || !(seconds > 0) || !float.IsFinite(move.LengthSquared()))
        {
            Halt();
            return default;
        }
        var pace = Math.Min(move.Length(), 1);
        var (to, angle) = (Facing, 0f);
        if (pace <= Reins.DeadZone) pace = 0;
        else
        {
            var up = Tangent(Vector3.UnitY, Normal);
            to = Vector3.Normalize(up * move.Y + Vector3.Cross(Normal, up) * move.X);
            var (sin, cos) = (Vector3.Dot(Normal, Vector3.Cross(Facing, to)), Vector3.Dot(Facing, to));
            // At an exact reversal choose one side consistently, even with roundoff on a sloping face.
            angle = Math.Abs(sin) < 1e-5f && cos < 0 ? 180 : MathF.Atan2(sin, cos) * 180 / MathF.PI;
        }
        var walks = pace * Math.Clamp((Pivots - Math.Abs(angle)) / (Pivots - Arcs), 0, 1);
        // No faster than its feet can step round, and eased at both ends, so that it comes to rest on its line.
        var (dt, gains) = ((float)seconds, how.Turn / how.Ease);
        var slows = 0.8f * gains;
        var most = Math.Min(how.Turn + (how.Arc - how.Turn) * walks, MathF.Sqrt(slows * slows * dt * dt + 2 * slows * Math.Abs(angle)) - slows * dt);
        Turn = (float)Handling.Toward(Turn, MathF.CopySign(most, angle), gains * dt);
        if (pace > 0 && Math.Abs(angle) <= Math.Max(0.05f, Math.Abs(Turn) * dt)) (Turn, Facing) = (0, to);
        else Facing = Vector3.Normalize(Vector3.Transform(Facing, Quaternion.CreateFromAxisAngle(Normal, Turn * dt * MathF.PI / 180)));
        // It never slides sideways: it goes where it looks, and in an arc at its walk.
        Pace = (float)Handling.Toward(Pace, (speed ?? how.Speed) * walks, how.Sprint / how.Ease * dt);
        return Facing * Pace;
    }

    /// <summary>What its feet do: they step round on the spot, walk (on in an arc as well, and faster: the graph mixes that), or stand.</summary>
    /// <param name="speed">Metres a second along the rock.</param>
    internal string Steps(double speed) =>
        speed < how.Speed / 2 && Math.Abs(Turn) > how.Turn / 6 ? Turn > 0 ? "climb_turn_right" : "climb_turn_left" : speed > 0 ? "climb" : "climb_idle";

    internal static Vector3 Tangent(Vector3 along, Vector3 n)
    {
        var axis = along - Vector3.Dot(along, n) * n;
        if (axis.LengthSquared() > 1e-6f) return Vector3.Normalize(axis);
        return Vector3.Normalize(Vector3.Cross(n, Math.Abs(n.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ));
    }

    internal static Quaternion Rotation(Vector3 up, Vector3 forward)
    {
        var right = Vector3.Cross(up, forward);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, forward.X, forward.Y, forward.Z, 0, 0, 0, 0, 1)));
    }
}
