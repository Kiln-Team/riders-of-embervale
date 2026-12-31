// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal readonly record struct WallHit(WorldPosition At, int Cell)
{
    internal bool Built => Cell >= 128;
}

internal readonly record struct WallFace(WallHit Hit, Vector3 Normal)
{
    internal WorldPosition At => Hit.At;
}

/// <summary>One rider's short voxel rays, shared by climbing and perching. Begin once a step. A refusal never proves a gap.</summary>
internal sealed class WallSense(Func<WorldPosition, WorldPosition, VoxelRayResult>? cast = null)
{
    internal int Rays { get; private set; }
    internal void Begin() => Rays = 0;

    internal static WorldPosition Add(WorldPosition at, Vector3 by) => new(at.X + by.X, at.Y + by.Y, at.Z + by.Z);
    internal static Vector3 Delta(WorldPosition to, WorldPosition from) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));

    internal Probe Ray(WorldPosition from, WorldPosition to, out WallHit hit)
    {
        hit = default;
        if (Rays >= 6) return Probe.Later;
        Rays++;
        try
        {
            if (cast is null && !Capabilities.Is("queries.voxel_ray")) return Probe.Later;
            var answer = cast is null ? Queries.RaycastVoxels(from, to) : cast(from, to);
            if (!answer.Ok) return Probe.Later;
            if (answer.Hit is not { } voxel) return Probe.No;
            // The ray's Material is not the index into the catalog. The low byte is.
            hit = new(voxel.Position, voxel.Voxel & 0xff);
            return Probe.Yes;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return Probe.Later; }
    }

    /// <summary>Three points below the rim. The normal points out of the wall, even when approached obliquely.</summary>
    internal Probe Face(WorldPosition from, Vector3 into, float reach, out WallFace face, float span = 0.65f)
    {
        face = default;
        var side = Vector3.Cross(Vector3.UnitY, into);
        if (!(side.LengthSquared() > 0.001f && reach > 0 && span > 0)) return Probe.No;
        var ray = Vector3.Normalize(into) * reach;
        var found = Ray(from, Add(from, ray), out var middle);
        if (found != Probe.Yes) return found;
        if (Delta(middle.At, from).LengthSquared() < 0.0001f) return Probe.No;
        found = Beside(-span * Vector3.UnitY, out var below);
        if (found != Probe.Yes) return found;
        side = Vector3.Normalize(side) * span;
        found = Beside(side, out var across);
        if (found == Probe.No) found = Beside(-side, out across);
        if (found != Probe.Yes) return found;
        var normal = Vector3.Cross(Delta(middle.At, below.At), Delta(across.At, middle.At));
        if (!(normal.LengthSquared() > 1e-6f)) return Probe.No;
        face = new(middle, Vector3.Normalize(Vector3.Dot(normal, ray) > 0 ? -normal : normal));
        return Probe.Yes;

        Probe Beside(Vector3 by, out WallHit hit)
        {
            var start = Add(from, by);
            var result = Ray(start, Add(start, ray), out hit);
            return result == Probe.Yes && Delta(hit.At, start).LengthSquared() < 0.0001f ? Probe.No : result;
        }
    }

    /// <summary>A free way over the rim and a shelf behind it. Neither an unbroken face nor a hole in it suffices.</summary>
    internal Probe Lip(WallFace face, float above, float depth, out WorldPosition lip)
    {
        lip = default;
        var outwards = face.Normal with { Y = 0 };
        if (!(outwards.LengthSquared() > 0.01f && above > 0 && depth > 0)) return Probe.No;
        outwards = Vector3.Normalize(outwards);
        var over = Add(face.At, Vector3.UnitY * above);
        var inside = Add(over, -outwards * depth);
        var clear = Ray(Add(over, outwards * depth), inside, out _);
        if (clear != Probe.No) return clear == Probe.Later ? Probe.Later : Probe.No;
        var floor = Ray(inside, inside with { Y = face.At.Y }, out var top);
        if (floor != Probe.Yes) return floor;
        if (top.At.Y <= face.At.Y || top.At.Y >= inside.Y - 0.01) return Probe.No;
        lip = face.At with { Y = top.At.Y };
        return Probe.Yes;
    }
}
