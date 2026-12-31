// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal interface IHeatHost
{
    bool Hostile(EntityId foe);
    bool Colors(EntityId body, byte? bright);
    void Scorch(EntityId foe, int harm, EntityId rider);
    VfxHandle Print(Heat.Prints trail, WorldPosition at, Quaternion turn);
    void Sizzle(string cue, WorldPosition at);
    VfxHandle Shield(EntityId body, Heat.Protection shield);
    void Column(WorldPosition at, Heat.Column draft);
    /// <summary>A look on its way out: <paramref name="left"/> of it still shows, 1 to 0.</summary>
    void Dim(VfxHandle look, double left);
    void End(VfxHandle look);
}

/// <summary>Everything runs on the server tick. The effects relay and the model colours go to the players through Kiln.</summary>
internal sealed class LiveHeat(LiveWorld world, Logger log) : IHeatHost
{
    public bool Hostile(EntityId foe) => world.TargetOf(foe) == GuardTarget.Hostile;

    public void Scorch(EntityId foe, int harm, EntityId rider)
    {
        // Direct fire on a living enemy only. Never touch terrain, scenery, plants, drops or buildings.
        if (!world.CombatReady || !Combat.HitsAvailable) return;
        try
        {
            _ = Combat.DamageOfKind(foe, harm, DamageType.Fire, world.PositionOf(rider) is null ? default : rider, new DamageOptions { Reaction = HitReaction.None });
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            log.Debug($"A burning print missed {foe}: {e.Message}");
        }
    }

    public bool Colors(EntityId body, byte? bright) => Glow(body, bright);

    internal static bool Glow(EntityId body, byte? bright)
    {
        try
        {
            if (!Visuals.ModelColorsAvailable) return false;
            if (bright is { } b) Visuals.SetModelColors(body, new() { Glow = new(b, b, b), FadeSeconds = 0.25f });
            else Visuals.ClearModelColors(body);
            return true;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { return false; }
    }

    public VfxHandle Print(Heat.Prints trail, WorldPosition at, Quaternion turn) => Show(() =>
    {
        if (HorseEffects.Amount() == EffectsAmount.Full && Has(trail.Embers))
            _ = Vfx.PlayAt(HorseLooks.Id(trail.Embers), at, turn);
        var own = Has(trail.Mark);
        return Vfx.PlayAt(HorseLooks.Id(own ? trail.Mark : DragonKinds.Maw), at, turn, own ? 1 : 0.08f, lifetime: TimeSpan.FromSeconds(trail.Seconds));
    });

    public void Sizzle(string cue, WorldPosition at) => HorseSounds.At(cue, at);

    public VfxHandle Shield(EntityId body, Heat.Protection shield) => Show(() =>
        Vfx.PlayOn(HorseLooks.Id(Has(shield.Effect) ? shield.Effect : HorseLooks.DownedEmbers), body, lifetime: TimeSpan.FromSeconds(shield.Seconds)));

    public void Column(WorldPosition at, Heat.Column draft) => Show(() =>
        Vfx.PlayAt(HorseLooks.Id(Has(draft.Effect) ? draft.Effect : DragonKinds.Steam), at, lifetime: TimeSpan.FromSeconds(draft.Seconds)));

    public void Dim(VfxHandle look, double left)
    {
        if (!look.IsNone && Vfx.Available) SaddleCoordinator.Quietly(() => Vfx.Set(look, "color", Color.White.WithAlpha((byte)Math.Round(255 * Math.Clamp(left, 0, 1)))));
    }

    public void End(VfxHandle look)
    {
        if (!look.IsNone && Vfx.Available) SaddleCoordinator.Quietly(() => Vfx.Stop(look, true));
    }

    private static bool Has(string effect) => Blocks.Find(effect, Mounts.EffectOwner(effect)) is not null;

    private VfxHandle Show(Func<VfxHandle> play)
    {
        try { return HorseEffects.Amount() != EffectsAmount.Off && Vfx.Available ? play() : default; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            log.Debug($"A heat effect could not play: {e.Message}");
            return default;
        }
    }
}
