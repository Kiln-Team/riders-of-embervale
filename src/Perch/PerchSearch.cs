// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using static WarHorse.WallSense;

namespace WarHorse;

/// <summary>All points are in the world. Feet is the flight origin, not the toes. In points into the cliff, level.</summary>
internal readonly record struct PerchGrip(WorldPosition Lip, Vector3 In, WorldPosition Feet, double Pitch)
{
    internal double Heading => Math.Atan2(In.X, In.Z) * 180 / Math.PI;
    internal WorldPosition HindAt(Perches how)
    {
        var hind = Vector3.Transform(how.Hind, AirShow.Of((Pitch, 0)));
        return Add(Feet, Vector3.UnitY * hind.Y + In * hind.Z);
    }

    internal Vector3 Side => Vector3.Cross(Vector3.UnitY, In);
    internal WorldPosition At(float ahead, float up = 0, float side = 0) => Add(Lip, In * ahead + Vector3.UnitY * up + Side * side);
}

/// <summary>Three steps: a wall with a top, both pairs of feet, then space for the rider. Also used to choose a nest.</summary>
/// <remarks>To the sides the game's rock answers in whole cells of half a metre, however smooth it looks. So left and right may differ by about one of them (<see cref="Perches.Rough"/>),
/// and each pair of feet takes the middle. How high the ground is comes exact.</remarks>
internal sealed class PerchSearch(Perches how, WallSense sense)
{
    private enum Look { Face, Lip, Feet, Room }
    private Look _next;
    private PerchGrip _grip;
    private double _age;
    private int _try, _ups;
    private float _down, _depth;
    private WorldPosition _wall;
    /// <summary>Where each foot found the rock, and by which ray: left and right in front, then behind.</summary>
    private readonly (WorldPosition From, WorldPosition To, WorldPosition At)[] _feet = new (WorldPosition, WorldPosition, WorldPosition)[4];
    private static readonly Vector3 Up = Vector3.UnitY;

    /// <summary>The last look met rock in front of it, whether it can hold on there or not.</summary>
    internal bool Sees { get; private set; }

    internal void Reset() => (_next, _age, _try) = (Look.Face, 0, 0);

    internal Probe Find(WorldPosition feet, Vector3 ahead, double dt, out PerchGrip grip)
    {
        sense.Begin();
        grip = default;
        if ((_age += dt) > 1 || _next > Look.Lip && !Near(feet, ahead)) Reset();
        var found = _next switch
        {
            Look.Face => Face(feet, ahead),
            Look.Lip => Lip(feet, ahead),
            Look.Feet => Feet(),
            _ => Room(feet, ahead)
        };
        if (found == Probe.Later) return found;
        if (found == Probe.No)
        {
            _next = Look.Face;
            _try++;
            return found;
        }
        if (_next == Look.Room)
        {
            grip = _grip;
            Reset();
            return Probe.Yes;
        }
        _next++;
        return Probe.Later;
    }

    private bool Near(WorldPosition feet, Vector3 ahead)
    {
        var way = Delta(_grip.Lip, feet);
        return Vector3.Dot(_grip.In, ahead) > 0.65f && Vector3.Dot(way, ahead) > -how.Shelf / 2 && way.Y >= -how.Below - how.Rough && way.Y <= how.Above
            && Math.Abs(Vector3.Dot(way, Vector3.Cross(Up, ahead))) < how.Shelf && (way with { Y = 0 }).Length() <= how.Reach;
    }

    // Which way the wall runs is the line through four points of it, two in front of the feet and one further out on either side.
    private Probe Face(WorldPosition feet, Vector3 ahead)
    {
        (_age, _ups, Sees) = (0, 0, false);
        var side = Vector3.Cross(Up, ahead);
        // How far down the rock starts to be a wall nobody knows, and a short overhang can end above our first, low ray. And beside a notch it may hold well.
        var from = feet;
        var far = 0f;
        for (var tries = 0; !Sees; tries++)
        {
            if (tries == 3) return Probe.No;
            if (tries > 0) _try++;
            _down = how.Below + how.Tolerance * 2 - _try % 3 * (how.Above + how.Below) / 3;
            from = Add(feet, -Up * _down + side * (_try / 3 % 3 switch { 0 => 0, 1 => 0.4f, _ => -0.4f }));
            var found = Ahead(-0.3f, out far);
            if (found == Probe.Later) return found;
            Sees = found == Probe.Yes;
        }
        Span<Vector2> wall = stackalloc Vector2[4];
        wall[0] = new(-0.3f, far);
        var points = 1;
        foreach (var across in (ReadOnlySpan<float>)[0.3f, -0.9f, 0.9f])
        {
            var found = Ahead(across, out far);
            if (found == Probe.Later || found == Probe.No && points == 1) return found;
            // Past a corner, or a pillar in front of it: that says nothing about the wall between them.
            if (found == Probe.Yes && (points == 1 || Math.Abs(far - (wall[0].Y + wall[1].Y) / 2) < 2 * how.Rough)) wall[points++] = new(across, far);
        }
        var middle = Vector2.Zero;
        foreach (var point in wall[..points]) middle += point / points;
        var (runs, width) = (0f, 0f);
        foreach (var point in wall[..points]) (runs, width) = (runs + (point.X - middle.X) * (point.Y - middle.Y), width + (point.X - middle.X) * (point.X - middle.X));
        // It turns to the wall by 42 degrees at the most. Where that isn't enough its feet say so.
        runs = Math.Clamp(runs / width, -0.9f, 0.9f);
        _wall = Add(from, ahead * (middle.Y - runs * middle.X));
        _grip = new(_wall, Vector3.Normalize(ahead - side * runs), default, 0);
        // Its top in the same step, unless it took too many rays to find the wall.
        if (sense.Rays > 4) return Probe.Yes;
        _next = Look.Lip;
        return Lip(feet, ahead);

        Probe Ahead(float across, out float far)
        {
            // From a little behind it: who hangs right at the wall has the rock under the lip already round its feet.
            var start = Add(from, side * across - ahead * how.Shelf);
            var found = sense.Ray(start, Add(start, ahead * (how.Shelf + how.Reach)), out var hit);
            far = found == Probe.Yes ? Vector3.Dot(Delta(hit.At, start), ahead) - how.Shelf : 0;
            return found == Probe.Yes && (far < 0.01f - how.Shelf || !Holds(hit)) ? Probe.No : found;
        }
    }

    /// <summary>Any ground but what somebody built, and what nothing holds on to.</summary>
    private bool Holds(WallHit hit) => !hit.Built && Array.IndexOf(how.Slips, hit.Cell) < 0;

    // Where each side of the rock actually starts. A top ray on its own could be the ceiling of a cave.
    private Probe Pair(float below, float halfWidth, int foot, out float depth, out float deeper)
    {
        (depth, deeper) = (0, 0);
        var left = 0f;
        for (var sign = -1; sign <= 1; sign += 2)
        {
            var side = sign * halfWidth;
            var (from, to) = (_grip.At(-how.Stand, -below, side), _grip.At(how.Stand, -below, side));
            var found = sense.Ray(from, to, out var hit);
            if (found != Probe.Yes) return found;
            var at = Vector3.Dot(Delta(hit.At, _grip.Lip), _grip.In);
            if (!Holds(hit) || at <= -how.Stand + how.Tolerance) return Probe.No;
            if (sign < 0) left = at;
            else if (Math.Abs(at - left) > how.Rough) return Probe.No;
            _feet[foot++] = (from, to, hit.At);
            depth += at / 2;
            deeper = sign < 0 ? at : Math.Max(at, deeper);
        }
        return Probe.Yes;
    }

    private Probe Lip(WorldPosition feet, Vector3 ahead)
    {
        var found = sense.Lip(new(new(_wall, 0), -_grip.In), _down + how.Above + how.Tolerance, how.Shelf, out var lip);
        if (found != Probe.Yes) return found;
        _grip = _grip with { Lip = lip };
        return Near(feet, ahead) ? Probe.Yes : Probe.No;
    }

    private Probe Feet()
    {
        var found = Pair(how.Rough, how.Fore.X, 0, out var rim, out var deeper);
        if (found != Probe.Yes) return found;
        // Both talons on top of it, also where one side starts a step further in.
        var fore = Math.Max(rim + how.Inset, deeper + 0.05f);
        var (height, left) = (0f, 0f);
        for (var sign = -1; sign <= 1; sign += 2)
        {
            var talon = _grip.At(fore, 0, sign * how.Fore.X);
            var (from, to) = (Add(talon, Up * how.Room), Add(talon, -Up * (2 * how.Rough)));
            found = sense.Ray(from, to, out var hit);
            if (found != Probe.Yes) return found;
            var y = (float)(hit.At.Y - talon.Y);
            if (!Holds(hit) || sign > 0 && Math.Abs(y - left) > how.Rough) return Probe.No;
            _feet[(sign + 1) / 2] = (from, to, hit.At);
            left = y;
            height += y / 2;
        }
        _grip = _grip with { Lip = _grip.At(fore - how.Inset, height) };
        // About how high the hind feet come to rest the wall says that was seen first.
        _depth = Vector3.Dot(Delta(_wall, _grip.Lip), _grip.In);
        Leans();
        return Hangs();
    }

    // Rotate the fixed distance between the two contact points until its horizontal projection fits the rock.
    private bool Leans()
    {
        var span = (how.Fore - how.Hind) with { X = 0 };
        var length = span.Length();
        var radians = Math.Acos(Math.Clamp((how.Inset - _depth) / length, -1, 1)) - Math.Atan2(span.Y, span.Z);
        var pitch = radians * 180 / Math.PI;
        var offset = Vector3.Transform(how.Fore, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -(float)radians));
        _grip = _grip with { Feet = _grip.At(how.Inset - offset.Z, -offset.Y), Pitch = pitch };
        return pitch >= how.MinPitch && pitch <= how.MaxPitch;
    }

    /// <param name="again">On a ledge of the wall they would go up and down between two places for ever: half of the way then.</param>
    private Probe Hangs(bool again = false)
    {
        var found = Pair((float)(_grip.Lip.Y - _grip.HindAt(how).Y), how.Hind.X, 2, out var wall, out _);
        if (found != Probe.Yes) return found;
        _depth = again ? (_depth + wall) / 2 : wall;
        return Leans() ? Probe.Yes : Probe.No;
    }

    private Probe Room(WorldPosition feet, Vector3 ahead)
    {
        var shelf = _grip.At(how.Shelf);
        var found = Top(shelf, 2 * how.Rough, out var rise);
        if (found != Probe.Yes) return found;
        if (rise > how.Rough)
        {
            // Only a step in the slope. The rim is further up.
            if (++_ups > 2) return Probe.No;
            _grip = _grip with { Lip = Add(shelf, Up * rise) };
            _next = Look.Feet;
            return Probe.Later;
        }
        found = Hangs(again: true);
        if (found != Probe.Yes) return found;
        found = Clear(feet, _grip.Feet);
        if (found != Probe.Yes) return found;
        found = Clear(_grip.Feet, Add(_grip.Feet, Up * how.Room));
        if (found != Probe.Yes) return found;
        var seat = _grip.At(-how.Stand);
        return Clear(seat, Add(seat, Up * how.Room));
    }

    private Probe Clear(WorldPosition start, WorldPosition end) =>
        sense.Ray(start, end, out _) switch { Probe.Yes => Probe.No, Probe.No => Probe.Yes, _ => Probe.Later };

    // A short fall onto the same shelf. Start high enough that a low roof or a step up won't pass as clear.
    private Probe Top(WorldPosition at, float falls, out float rise)
    {
        var found = sense.Ray(Add(at, Up * how.Room), Add(at, -Up * falls), out var hit);
        rise = (float)(hit.At.Y - at.Y);
        return found == Probe.Yes && !Holds(hit) ? Probe.No : found;
    }

    /// <summary>Whether the rock under all four feet is still what it was when it took hold: the same rays again.</summary>
    internal Probe StillThere()
    {
        sense.Begin();
        foreach (var (from, to, at) in _feet)
        {
            var found = sense.Ray(from, to, out var hit);
            if (found != Probe.Yes) return found;
            if (!Holds(hit) || hit.At.DistanceTo(at) > how.Tolerance) return Probe.No;
        }
        return Probe.Yes;
    }

    /// <summary>Room for a whole animal and its rider on the shelf. The game still gets the final say on landing.</summary>
    internal Probe CanStand(out WorldPosition stand, bool riderOnly = false)
    {
        sense.Begin();
        var radius = riderOnly ? how.Boots : how.Shelf;
        stand = _grip.At(riderOnly ? how.Inset + radius : how.Stand);
        var found = Top(stand, how.Rough, out var height);
        if (found != Probe.Yes) return found;
        if (height > 2 * how.Rough) return Probe.No;
        stand = Add(stand, Up * height);
        foreach (var by in (ReadOnlySpan<Vector3>)[_grip.Side, -_grip.Side, _grip.In, -_grip.In])
        {
            found = Top(Add(stand, by * radius), how.Rough, out var rise);
            if (found != Probe.Yes) return found;
            if (rise > how.Rough) return Probe.No;
        }
        return Clear(_grip.At(0, how.Rough + how.Tolerance), Add(stand, Up * (how.Rough + how.Tolerance)));
    }
}
