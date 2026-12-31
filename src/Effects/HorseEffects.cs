// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>How much of the horse's effects a server shows.</summary>
public enum EffectsAmount { Full, Reduced, Off }

/// <summary>The effects code plays (blocks/vfx.json). The dust under the hooves and the breath are events on the clips instead.</summary>
internal static class HorseLooks
{
    internal const string ArriveGather = "arrive-gather", ArriveBurst = "arrive-burst", ArriveTrail = "arrive-trail",
        LeaveScatter = "leave-scatter", DownedEmbers = "downed-embers", ReviveRise = "revive-rise", TrampleHit = "trample-hit",
        BlowHit = "blow-hit", SteelSparks = "steel-sparks";

    internal static readonly string[] OnClips =
        ["hoof-walk", "hoof-trot", "hoof-canter", "hoof-gallop", "hoof-skid", "land-dust", "rear-slam", "kick-dirt", "kick-swing", "fall-dust",
            "breath", "breath-hard"];

    internal static readonly string[] FromMoments =
        [ArriveGather, ArriveBurst, ArriveTrail, LeaveScatter, DownedEmbers, ReviveRise, TrampleHit, BlowHit, SteelSparks];

    /// <summary>Made for a clip, and started by a crash too, which no clip knows of: the dust of the horse's hardest blow.</summary>
    internal const string CrashDust = "rear-slam";

    /// <summary>What each player's own game starts by what it draws (<see cref="AirRush"/>); the server knows nothing of it.</summary>
    internal static string[] OnScreens => [.. Mounts.All.SelectMany(mount => mount.Air?.Marks.Once.Concat(mount.Air.Marks.Running) ?? []).Select(effect => effect.Look).Distinct()];

    /// <summary>What the server starts under a low flight (<see cref="AirDust"/>).</summary>
    internal static string[] OverGround => [.. Mounts.All.SelectMany(mount => mount.Air?.Marks.Ground?.Effects ?? []).Select(effect => effect.Look).Distinct()];

    /// <summary>Those of the armours (blocks/armor.vfx.json), also each player's own game's: <see cref="ArmorShow"/>, by the rows in art/armour/*.effects.json.</summary>
    internal static readonly string[] OnArmors = ["armor-mist", "armor-glow-near", "armor-glow-wide", "armor-embers", "armor-embers-croup", "armor-feathers"];

    internal static VfxId Id(string look) => VfxId.Named(Mounts.EffectOwner(look), look);
}

/// <summary>
/// The horse's effects that no animation clip can know: arriving, leaving, blows that land, the fallen horse and its rising.
/// <see cref="HorseEffectDirector"/> decides, <see cref="LiveEffects"/> plays them. All of it runs on the server's tick thread; Kiln.Vfx tells
/// the players near by. (Kiln itself loads the shaders of a mod's blocks ahead in every player's game.)
/// </summary>
internal static class HorseEffects
{
    /// <summary>How much this server shows, read at every effect (the server's <see cref="HorseRules.EffectsAmount"/>).</summary>
    internal static Func<EffectsAmount> Amount { get; set; } = static () => EffectsAmount.Full;
    /// <summary>The armour a horse is seen in (<see cref="HorseKeeper.ArmorOn"/>).</summary>
    internal static Func<EntityId, string?> ArmorOn { get; set; } = static _ => null;

    private static HorseEffectDirector? _director;
    private static ArmorMoments? _moments;
    private static LiveEffects? _stage;
    private static ModContext? _context;

    /// <summary>Starts listening. Call from <see cref="Mod.OnLoad"/>.</summary>
    internal static void Attach(Mod mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        Detach();
        var context = _context = mod.Context;
        var stage = _stage = new LiveEffects(context.Log);
        var moments = _moments = new ArmorMoments(new LiveMoments(context.Log, static horse => ArmorOn(horse)), ArmorRows.Told, ArmorRows.ToldSounds, ArmorRows.Instead, () => Amount());
        var director = _director = new HorseEffectDirector(stage, () => Amount()) { Tells = moments.Happens };
        director.Listen();
        moments.Listen();
        HorseSounds.InsteadOf = moments.InsteadOf;
        context.Tick.Pre += OnTick;
        Events.On<ServerStoppingEvent>(_ =>
        {
            director.Forget();
            moments.Forget();
        });
    }

    /// <summary>Plays the usual small arrival puff at <paramref name="at"/> (used when a mount gears up right at its roost).</summary>
    internal static void BurstAt(WorldPosition at, double yawDegrees)
    {
        var amount = Amount();
        if (amount == EffectsAmount.Off || _stage is not { } stage) return;
        var count = amount == EffectsAmount.Reduced ? HorseEffectDirector.ReducedCount : 1f;
        _ = stage.PlayAt(HorseLooks.ArriveBurst, at, yawDegrees, count, TimeSpan.FromSeconds(HorseEffectDirector.Lasts[HorseLooks.ArriveBurst]));
    }

    /// <summary>Stops listening and ends every effect that still runs.</summary>
    internal static void Detach()
    {
        if (_context is { } context) context.Tick.Pre -= OnTick;
        _director?.Stop();
        _moments?.Stop();
        HorseSounds.InsteadOf = static (_, _) => null;
        ArmorOn = static _ => null;
        (_director, _moments, _stage, _context) = (null, null, null, null);
    }

    private static void OnTick(in TickInfo tick)
    {
        _moments?.Advance(tick.ClockDeltaTime.TotalSeconds);
        _director?.Advance(tick.ClockDeltaTime.TotalSeconds);
    }
}

/// <summary>Plays the director's effects through Kiln.Vfx from the server.</summary>
internal sealed class LiveEffects(Logger log) : IEffectStage
{
    private readonly HashSet<string> _said = [];

    public EntityTransform? TransformOf(EntityId entity)
    {
        try { return entity.IsNone ? null : World.Transform(entity); }
        catch (KilnUnavailableException) { return null; }
    }

    public WorldPosition? LiesAt(EntityId owner) => Stable.StateOf(owner) is { Where: HorseWhereabouts.Downed } fallen ? fallen.Position : null;

    public EntityId HorseOf(EntityId owner) => Stable.StateOf(owner).Horse;

    public bool IsArmoured(EntityId entity)
    {
        if (entity.IsNone || !Capabilities.Is("kiln.creatures") || !Creatures.Available) return false;
        try { return Creatures.Of(entity).Inspect() is { } creature && HorseEffectDirector.NamesArmour(creature.TemplateName); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    public VfxHandle PlayAt(string look, WorldPosition at, double yawDegrees, float count, TimeSpan lifetime) =>
        Play(look, id => Vfx.PlayAt(id, at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yawDegrees * Math.PI / 180)),
            parameters: Less(count), lifetime: lifetime));

    public VfxHandle PlayOn(string look, EntityId entity, float count, TimeSpan lifetime) =>
        Play(look, id => Vfx.PlayOn(id, entity, parameters: Less(count), lifetime: lifetime));

    public void Stop(VfxHandle handle)
    {
        try { Vfx.Stop(handle); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }  // it ends with its lifetime
    }

    private static VfxParams? Less(float count) => count >= 1 ? null : new VfxParams().Set("count", count);

    private VfxHandle Play(string look, Func<VfxId, VfxHandle> play)
    {
        try { return Vfx.Available ? play(HorseLooks.Id(look)) : VfxHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (_said.Add(look)) log.Info($"War Horse effect '{look}' not played: {e.Message}");
            return VfxHandle.None;
        }
    }
}
