// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The running game, for <see cref="DiveShow"/>. The camera is that of <see cref="LiveBreaths"/>: a mod has one at a time.</summary>
internal sealed class LiveDiveScreen(LiveBreaths eyes, Logger log, Action<string, float, SoundScene>? play = null) : IDiveScreen
{
    private static readonly (PlayerStateId Is, string Says)[] s_needs =
    [
        (PlayerStateId.Dead, "they are dead"), (PlayerStateId.ReviveGettingRevived, "they are down"), (PlayerStateId.ActionHitReaction, "something struck them"), (PlayerStateId.Airborne, "they are in the air"),
        (PlayerStateId.LocomotionFalling, "they fall"), (PlayerStateId.Gliding, "they glide"), (PlayerStateId.HangGliding, "they glide"), (PlayerStateId.LocomotionHangGliding, "they glide"),
        (PlayerStateId.LocomotionFlying, "they fly"), (PlayerStateId.LocomotionBuildingFlying, "they fly"), (PlayerStateId.Climbing, "they climb"), (PlayerStateId.AttachedToHook, "they hang on a hook"),
        (PlayerStateId.LocomotionSwimming, "they swim"), (PlayerStateId.LocomotionDiving, "they dive"), (PlayerStateId.FloatingOnWater, "they swim"), (PlayerStateId.UnderWater, "they dive"),
        (PlayerStateId.Sitting, "they sit"), (PlayerStateId.Sleeping, "they sleep"), (PlayerStateId.InFullScreenUi, "a window is open"),
        (PlayerStateId.InputRangedCombatArm, "they aim"), (PlayerStateId.RangedAim, "they aim"), (PlayerStateId.RangedAimAndCharge, "they aim"), (PlayerStateId.RangedFire, "they shoot"),
    ];

    private readonly HashSet<string> _said = [];
    private static int s_presses;
    private static volatile bool s_saddled;

    /// <summary>Jump or dodge has been pressed. Any thread.</summary>
    internal static void Pressed() => Interlocked.Increment(ref s_presses);
    /// <summary>Whether they sit on something they ride. Said at every step.</summary>
    internal static void Rides(bool saddled) => s_saddled = saddled;

    public WorldPosition? Here() => eyes.Here();
    public bool Missing(EntityId body)
    {
        Vfx.ScreenSlotOf(body, Slot.Root, out var state);
        return state == ScreenSlotState.NotOnScreen;
    }
    public CinemaShots Shots => Settings.Player.DragonFightCamera ? Settings.Player.DragonCinemaShots : CinemaShots.None;
    public bool Flashes => Settings.Player.BrightFlashes;
    public int Presses => Volatile.Read(ref s_presses);

    public string? NeedsOwnView()
    {
        if (!Client.HasLocalPlayer) return "there is no player";
        if (s_saddled) return "they ride";
        if (HarpoonsSeen.Own is not null) return "they stand at a harpoon";
        if (Ui.Screens.Current.Kind is not (ScreenKind.None or ScreenKind.InGame)) return "a window is open";
        if (!PlayerStates.Available || PlayerStates.Read(Client.LocalPlayer) is not { } now) return null;
        foreach (var (state, says) in s_needs)
            if (now.Is(state)) return says;
        return null;
    }

    public void Film(CameraOverride view) => eyes.Film(view);
    public void FilmEnds() => eyes.FilmEnds();
    public bool Films => eyes.Films;
    public void Kicks(double now, Vector3 metres, double rises, double falls)
    {
        if (eyes.Films) eyes.FilmKicks(metres, rises, falls);
        else if (metres != Vector3.Zero) eyes.Knock(now, Vector3.Normalize(metres), metres.Length(), false);
    }
    public void Bars(bool there) => FilmBars.Shows(there);
    public void OffersSkip(bool there) => FilmBars.Skips = there;

    public ChargeShot.Own? Own() => LiveBreaths.Picture() is { } picture ? new(picture.Pose.Position, picture.Pose.Rotation, picture.FieldOfViewDegrees) : null;
    public double? Ground(WorldPosition at) => eyes.Ground(at, 12, 24);
    public (WorldPosition At, Quaternion Turn)? Drawn(EntityId body) => eyes.Flying(body, Slot.Root) is { } goes && eyes.Turned(body, Slot.Root) is { } turn ? (goes.At, turn) : null;
    public void Watch(IReadOnlyList<EntityId> players)
    {
        if (Client.HasLocalPlayer) eyes.Drawn(Client.LocalPlayer, Slot.Root);
        for (var i = 0; i < players.Count; i++) eyes.Drawn(players[i], Slot.Root);
    }
    public IReadOnlyList<(WorldPosition Feet, bool Own)> Stand(IReadOnlyList<EntityId> players)
    {
        List<(WorldPosition, bool)> found = [];
        var own = Client.HasLocalPlayer ? Client.LocalPlayer : EntityId.None;
        if (!own.IsNone && eyes.Drawn(own, Slot.Root) is { } me) found.Add((me.At, true));
        foreach (var player in players)
            if (player != own && eyes.Drawn(player, Slot.Root) is { } one) found.Add((one.At, false));
        return found;
    }

    public ScreenHandle Screen(ScreenEffect effect)
    {
        try { return ScreenEffects.Available ? ScreenEffects.Play(effect) : ScreenHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Once("screen", $"Her dive strikes without its light on this screen: {e.Message}");
            return ScreenHandle.None;
        }
    }

    public void Stop(ScreenHandle effect, bool atOnce)
    {
        try { ScreenEffects.Stop(effect, atOnce); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Once("screen", $"Her dive strikes without its light on this screen: {e.Message}"); }
    }

    public void Hear(string cue, double volume)
    {
        var loud = (float)(Math.Clamp(volume, 0, 1) * Math.Clamp(HorseSounds.Volume(), 0f, 1f));
        if (!(loud > 0)) return;
        try
        {
            if (play is not null) play(cue, loud, SoundScene.Ambience);
            else if (Sound.Available) Sound.Play2D(SoundId.Named(HorseKinds.ModId, cue), loud, SoundScene.Ambience);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Once(cue, $"The sound '{cue}' of her dive is not played: {e.Message}"); }
    }

    public void Says(string line) => log.Info(line);

    private void Once(string of, string line)
    {
        if (_said.Add(of)) log.Info(line);
    }
}
