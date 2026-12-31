// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class LiveSaddle : IStrikeWorld
{
    StrikeSight IStrikeWorld.SightOf(EntityId rider, StrikeSight otherwise)
    {
        try
        {
            if (!PlayerStates.Available) return otherwise;
            if (PlayerStates.AimOf(rider) is { } aim && aim.Direction.LengthSquared() > 0.5f)
                otherwise = new(aim.Origin, aim.Direction);
            // SelectedTargets[Combat = 0], on the same server component as the interaction prompt.
            // A soft selection beside the reticle is no lock.
            if (PlayerStates.Check(rider, PlayerStateId.InTargetLockCombatMode) == true && World.Available &&
                World.TryRead<LivePromptReach.Targets>(rider, "SelectedTargets", out var targets))
                return otherwise with { Locked = new(targets.CombatRoot != 0 ? targets.CombatRoot : targets.CombatEntity) };
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { }
        return otherwise;
    }

    void IStrikeWorld.Burst(AirEffect effect, WorldPosition at, double yaw)
    {
        var amount = HorseEffects.Amount();
        if (amount == EffectsAmount.Off || Blocks.Find(effect.Look, Mounts.EffectOwner(effect.Look)) is null) return;
        (_spray ??= new(log)).Blow(effect, at, yaw, new(255, 255, 255, 255), 1, amount == EffectsAmount.Reduced ? 0.5 : 1);
    }

    Probe IStrikeWorld.Room(in StrikeSweep sweep)
    {
        if (!Capabilities.Is("queries.cells") || !Queries.CellsAvailable) return Probe.Later;
        var half = sweep.Half;
        if (half.X > 4 || half.Y > 4 || half.Z > 4) return Probe.No;
        var way = Queries.ShapeCast(WorldKind.Server, sweep.From, sweep.To, CastShape.Box(half.X, half.Y, half.Z, sweep.Heading));
        return !way.Ok ? Probe.Later : way.Hit || way.StartedInside ? Probe.No : Probe.Yes;
    }
}
