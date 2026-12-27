// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The ground before a dragon as one even piece, seen from her mouth. A player's game can't look for the ground itself.</summary>
/// <param name="Down">Metres from her mouth straight down to it.</param>
/// <param name="RiseX">Metres it rises on each metre to +X, and to +Z.</param>
internal readonly record struct GroundPlane(float Down, float RiseX, float RiseZ)
{
    /// <summary>Steeper than this is a wall beside the place and not the place.</summary>
    private const double Steepest = 0.8;

    /// <summary>The piece that lies best through some places on the ground, each seen from her mouth. Null: there are none.</summary>
    internal static GroundPlane? Through(IReadOnlyCollection<Vector3> places)
    {
        if (places.Count == 0) return null;
        double x = places.Average(p => (double)p.X), y = places.Average(p => (double)p.Y), z = places.Average(p => (double)p.Z), xx = 0, xz = 0, zz = 0, xy = 0, zy = 0;
        foreach (var p in places)
        {
            var (dx, dy, dz) = (p.X - x, p.Y - y, p.Z - z);
            (xx, xz, zz, xy, zy) = (xx + dx * dx, xz + dx * dz, zz + dz * dz, xy + dx * dy, zy + dz * dy);
        }
        // In one line, or on one spot: nobody knows how it lies to the side.
        var both = xx * zz - xz * xz;
        var (a, b) = places.Count >= 3 && both > 1 ? ((xy * zz - zy * xz) / both, (zy * xx - xy * xz) / both) : (0, 0);
        (a, b) = (Math.Clamp(a, -Steepest, Steepest), Math.Clamp(b, -Steepest, Steepest));
        return new((float)-(y - a * x - b * z), (float)a, (float)b);
    }

    /// <summary>Metres from a place, seen from her mouth, straight down to the ground.</summary>
    internal float Under(Vector3 off) => off.Y + Down - RiseX * off.X - RiseZ * off.Z;

    /// <summary>Metres along a way of length 1 until it meets the ground; null if it never does.</summary>
    internal float? Meets(Vector3 off, Vector3 way)
    {
        var sinks = -(way.Y - RiseX * way.X - RiseZ * way.Z);
        var over = Under(off);
        return over <= 0 ? 0 : sinks > 0.02f ? over / sinks : null;
    }

    /// <summary>Straight away from it.</summary>
    internal Vector3 Normal => Vector3.Normalize(new(-RiseX, 1, -RiseZ));
}

/// <summary>What a dragon's fire meets where it ends.</summary>
internal enum FireEnds : byte
{
    Air,
    /// <summary>Ground that stays whole: it is scorched and burns for a while.</summary>
    Ground,
    /// <summary>Ground that the fire digs up. What burns lies in the trench, and nothing flat may lie over it.</summary>
    Digs,
    /// <summary>A wall, a roof or a rock face that stands, and ground on which nothing may burn: it strikes there and leaves nothing.</summary>
    Stands,
    /// <summary>A wall that gives way.</summary>
    Breaks,
    /// <summary>It makes steam and burns nothing.</summary>
    Water,
}

/// <summary>The server to everybody near, in every step in which somebody aims a dragon's fire: where it goes, seen from her mouth. A game puts it to the mouth it draws itself.</summary>
/// <param name="Off">From her mouth to where the fire ends, in the axes of the world.</param>
/// <param name="Ends">What it meets there.</param>
/// <param name="Deep">Metres this place lies below the ground as it was, in a hole her fire has dug: to a twentieth, 12 at most.</param>
internal sealed record DragonAimWord(EntityId Body, Vector3 Off, FireEnds Ends, float Deep = 0) : INetMessage<DragonAimWord>
{
    public void Encode(NetWriter w) => w.Entity(Body).Single(Off.X).Single(Off.Y).Single(Off.Z).Byte((byte)Ends).Byte((byte)Math.Clamp(MathF.Round(Deep * 20), 0, 240));
    public static DragonAimWord Decode(ref NetReader r) => new(r.Entity(), new(r.Single(), r.Single(), r.Single()), (FireEnds)r.Byte(), r.Byte() / 20f);

    internal bool Strikes => Ends != FireEnds.Air;
    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => !Body.IsNone && Ends <= FireEnds.Water && Off.Length() is > 0.01f and < DragonBreathWord.Farthest;
}

/// <summary>The server to everybody near: so it is with a dragon's breath from now on. Where her jaws are and where they point each game sees for itself; what is said of that here is for a game that can't.</summary>
/// <param name="Seconds">In the sign: until it bursts out; 0: nobody knows. Now: how long it burns.</param>
/// <param name="Reach">Metres from her mouth.</param>
/// <param name="Size">How big she is, 1 as she is modelled: everything at her jaws is shown so big.</param>
internal sealed record DragonBreathWord(EntityId Body, DragonPhase Phase, float Seconds, float Reach, WorldPosition Mouth, Vector3 Way, GroundPlane? Ground, float Size = 1) : INetMessage<DragonBreathWord>
{
    public void Encode(NetWriter w)
    {
        w.Entity(Body).Byte((byte)Phase).Single(Seconds).Single(Reach).Position(Mouth).Single(Way.X).Single(Way.Y).Single(Way.Z).Single(Size).Bool(Ground is not null);
        if (Ground is { } ground) w.Single(ground.Down).Single(ground.RiseX).Single(ground.RiseZ);
    }

    public static DragonBreathWord Decode(ref NetReader r)
    {
        var (body, phase, seconds, reach, mouth) = (r.Entity(), (DragonPhase)r.Byte(), r.Single(), r.Single(), r.Position3());
        var (way, size) = (new Vector3(r.Single(), r.Single(), r.Single()), r.Single());
        return new(body, phase, seconds, reach, mouth, way, r.Bool() ? new GroundPlane(r.Single(), r.Single(), r.Single()) : null, size);
    }

    /// <summary>Metres: no fire gets farther.</summary>
    internal const float Farthest = 400;

    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => !Body.IsNone && Phase <= DragonPhase.Over && Seconds is >= 0 and < 120 && Reach is >= 0 and < Farthest
        && double.IsFinite(Mouth.X) && double.IsFinite(Mouth.Y) && double.IsFinite(Mouth.Z) && Math.Abs(Way.Length() - 1) < 0.01f && DragonFeel.CanBe(Size)
        && (Ground is not { } g || float.IsFinite(g.Down) && Math.Abs(g.RiseX) < 2 && Math.Abs(g.RiseZ) < 2);
}

/// <summary>The server to everybody near: a rider holds their dragon's fire back. Each game counts on from there by itself, and draws it at the jaws it shows.</summary>
/// <param name="Phase">Sign: it gathers. Now: it is lit, and comes. Over: it was broken off.</param>
/// <param name="Held">Seconds for which it has been held.</param>
/// <param name="Size">How big she is, 1 as she is modelled.</param>
internal sealed record DragonChargeWord(EntityId Body, DragonPhase Phase, float Held, float Size = 1) : INetMessage<DragonChargeWord>
{
    public void Encode(NetWriter w) => w.Entity(Body).Byte((byte)Phase).Single(Held).Single(Size);
    public static DragonChargeWord Decode(ref NetReader r) => new(r.Entity(), (DragonPhase)r.Byte(), r.Single(), r.Single());

    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => !Body.IsNone && Phase <= DragonPhase.Over && float.IsFinite(Held) && Held >= 0 && DragonFeel.CanBe(Size);
}
