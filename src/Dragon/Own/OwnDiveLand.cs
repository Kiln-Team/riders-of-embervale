// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One map of the bowls dug in this world, including the half second in which a rider has claimed a spot.
/// The terrain of the wilderness resets on restart. Old depressions in saved land are checked separately.</summary>
internal sealed class OwnDiveSites
{
    private readonly Dictionary<EntityId, WorldPosition> _pending = [];
    private readonly Dictionary<(int X, int Z), List<WorldPosition>> _dug = [];

    private static (int X, int Z) Cell(WorldPosition at) =>
        ((int)Math.Floor(at.X / HuntGround.BowlWide), (int)Math.Floor(at.Z / HuntGround.BowlWide));

    internal bool Reserve(EntityId dragon, WorldPosition spot, Vector3 way)
    {
        var center = spot with { X = spot.X - way.X * HuntGround.BowlBehind, Z = spot.Z - way.Z * HuntGround.BowlBehind };
        bool Overlaps(WorldPosition other) =>
            Math.Pow(center.X - other.X, 2) + Math.Pow(center.Z - other.Z, 2) < HuntGround.BowlWide * HuntGround.BowlWide;
        var (x, z) = Cell(center);
        for (var i = x - 1; i <= x + 1; i++)
            for (var j = z - 1; j <= z + 1; j++)
                if (_dug.TryGetValue((i, j), out var bowls) && bowls.Exists(Overlaps)) return false;
        if (_pending.Values.Any(Overlaps)) return false;
        return _pending.TryAdd(dragon, center);
    }

    internal bool Strike(EntityId dragon)
    {
        if (!_pending.Remove(dragon, out var center)) return false;
        var cell = Cell(center);
        if (!_dug.TryGetValue(cell, out var bowls)) _dug[cell] = bowls = [];
        bowls.Add(center);
        return true;
    }

    internal void Cancel(EntityId dragon) => _pending.Remove(dragon);
    internal void Reset() { _dug.Clear(); _pending.Clear(); }
}

/// <summary>Build jobs don't check the user group's EditWorld right. The same connection must still have it on each slice.</summary>
internal sealed class OwnDiveLand(Player? owner)
{
    internal static bool MayEdit(Player? player, Player? original, EntityId host) =>
        player is { InGame: true, Entity.IsNone: false } && original is not null && player.Entity == original.Entity &&
        player.Handle == original.Handle && player.JoinedStep == original.JoinedStep &&
        (player.Entity == host || player.PermissionsKnown && player.Can(PlayerPermissions.EditWorld));

    internal bool Allowed(WorldPosition at, float radius, bool wildOnly)
    {
        if (owner is null || !Capabilities.Is("build.zones") || !Build.Available || !Build.PlacementAvailable || !Gameplay.Available || !Bases.Available) return false;
        var host = Client.Available && Client.IsHosting && Client.HasLocalPlayer ? Client.LocalPlayer : default;
        var current = Players.Find(owner.Entity);
        if (current is null || !MayEdit(current, owner, host)) return false;
        var zones = Build.Bases;
        var bases = Bases.All;
        if (zones.Count >= 64 || zones.Count < bases.Count) return false;
        foreach (var zone in zones)
        {
            var (c, h) = (zone.Center, zone.Half);
            if (!(h.X > 0 && h.Z > 0) || !double.IsFinite(c.X + c.Z + h.X + h.Z)) return false;
            if (Math.Abs(at.X - c.X) > radius + h.X || Math.Abs(at.Z - c.Z) > radius + h.Z) continue;
            if (wildOnly || !Bases.MayBuildAvailable || Bases.At(new(c.X, c.Y, c.Z)) is not { } info || !Bases.MayBuild(current, info).Allowed) return false;
        }
        for (var index = 0; index < bases.Count; ++index)
        {
            var one = bases[index];
            if (one.Index != index || !(one.Min.X < one.Max.X && one.Min.Z < one.Max.Z)) return false;
            if (one.Min.X > at.X + radius || one.Max.X < at.X - radius || one.Min.Z > at.Z + radius || one.Max.Z < at.Z - radius) continue;
            if (wildOnly || !Bases.MayBuildAvailable || !Bases.MayBuild(current, one).Allowed) return false;
        }
        WorldPosition min = new(at.X - radius, at.Y - radius, at.Z - radius), max = new(at.X + radius, at.Y + radius, at.Z + radius);
        // The strict item-placement bubble around enemies is not a terrain exclusion.
        return (Build.CheckPlacementZones(min, max, min, max) & ~PlacementZones.NoBuildStrict) == PlacementZones.None
            && !Gameplay.IsDeniedInSphere(owner.Entity, at, radius, GameplayActions.Build, out _)
            && !Gameplay.IsDeniedInSphere(owner.Entity, at, radius, GameplayActions.Terraform, out _)
            && !Gameplay.IsDeniedInSphere(owner.Entity, at, radius, GameplayActions.Break, out _);
    }
}
