// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One sweep of the folded body, saddle and rider. The box travels from one centre to the other.</summary>
internal readonly record struct StrikeSweep(WorldPosition From, WorldPosition To, Vector3 Half, double Heading)
{
    internal bool Blocked(IReadOnlyList<HuntSolid> things)
    {
        // Include both ends and everything in between. For props use the outer box, so a glancing pass is a miss.
        var (sin, cos) = Math.SinCos(Flying.Radians(Heading));
        var x = Math.Abs(cos) * Half.X + Math.Abs(sin) * Half.Z;
        var z = Math.Abs(sin) * Half.X + Math.Abs(cos) * Half.Z;
        var min = new WorldPosition(Math.Min(From.X, To.X) - x, Math.Min(From.Y, To.Y) - Half.Y, Math.Min(From.Z, To.Z) - z);
        var max = new WorldPosition(Math.Max(From.X, To.X) + x, Math.Max(From.Y, To.Y) + Half.Y, Math.Max(From.Z, To.Z) + z);
        for (var i = 0; i < things.Count; ++i)
        {
            var solid = things[i];
            if (min.X <= solid.Max.X && max.X >= solid.Min.X && min.Z <= solid.Max.Z && max.Z >= solid.Min.Z &&
                min.Y <= solid.Max.Y && max.Y >= solid.Min.Y) return true;
        }
        return false;
    }
}

internal interface IStrikeWorld
{
    StrikeSight SightOf(EntityId rider, StrikeSight otherwise);
    Probe Room(in StrikeSweep sweep);
    void Burst(AirEffect effect, WorldPosition at, double yaw) { }
}

/// <summary>One survey of trees and other props per pass, in slices. Terrain and buildings are checked on every order.</summary>
internal sealed class StrikeRoom(ISaddleHost world, WorldPosition from, double reach, Vector3 half, double below)
{
    private readonly IHuntLook _look = world.Around(new(from.X - reach, from.Y - reach, from.Z - reach),
        new(from.X + reach, from.Y + reach, from.Z + reach));
    private IReadOnlyList<HuntSolid>? _props;

    internal void Look() => _props ??= _look.Next();

    internal Probe Free(WorldPosition feet, Vector3 velocity, double yaw, Vector3 previous = default, double moved = SaddleTick.MovesFor)
    {
        var centre = feet with { Y = feet.Y + half.Y - below };
        // We read the body one step late. Include that step and allow the longest possible step for the new order.
        // At the bend the real path is this far off the straight line between the two ends.
        var to = After(After(centre, previous, moved), velocity, SaddleTick.MovesFor);
        var bend = Vector3.Abs(previous - velocity) * (float)(moved * SaddleTick.MovesFor / (moved + SaddleTick.MovesFor));
        var across = new Vector2(bend.X, bend.Z).Length();
        var sweep = new StrikeSweep(centre, to, half + new Vector3(across, bend.Y, across), yaw);
        if (_props is not null && sweep.Blocked(_props)) return Probe.No;
        return world is IStrikeWorld sky ? sky.Room(sweep) : Probe.Later;
    }

    internal bool Reaches(WorldPosition at, WorldPosition foe)
    {
        var chest = foe with { Y = foe.Y + 1 };
        if (_props is null || world.ClearAbove(at, chest) != Probe.Yes) return false;
        StrikeSweep line = new(at, chest, default, 0);
        return !line.Blocked(_props);
    }

    internal static WorldPosition After(WorldPosition at, Vector3 velocity, double dt) =>
        new(at.X + velocity.X * dt, at.Y + velocity.Y * dt, at.Z + velocity.Z * dt);
}
