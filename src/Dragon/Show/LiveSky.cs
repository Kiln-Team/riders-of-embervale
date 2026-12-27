// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The red sky through Kiln's effects, screen effects and sounds, on this screen alone.</summary>
internal sealed class LiveSky(Logger log, LiveBreaths drawn) : ISkyScreen
{
    private readonly HashSet<string> _said = [];

    public (WorldPosition At, Vector3 Ahead)? Eye()
    {
        if (!Client.HasLocalPlayer) return null;
        if (Capabilities.Is("camera.rendered_snapshot") && Camera.GetVisual() is { Ok: true, Snapshot: { } picture })
            return (picture.Pose.Position, Vector3.Transform(Vector3.UnitZ, picture.Pose.Rotation));
        // Then the sky hangs round the player's head; that is a few metres off, of two hundred and forty.
        return Vfx.ScreenSlotOf(Client.LocalPlayer, Slot.Head, out _) is { } head ? (head.Position, Vector3.Transform(Vector3.UnitZ, head.Rotation)) : null;
    }

    public WorldPosition? Body(EntityId body) => body.IsNone ? null : drawn.Drawn(body, Slot.Root)?.At;

    public float Daylight() => ClientTime.TryGetState(out var now) ? RedSky.Daylight(now.Hours, now.DayStart, now.NightStart) : 0.5f;

    public bool Flashes => Settings.Player.BrightFlashes;

    public VfxHandle Hangs(string look, WorldPosition at, in SkyTold told, float bright, float count)
    {
        var first = new VfxParams().Set("number0", told.Red).Set("number1", told.Seconds).Set("number2", told.Back.X).Set("number3", told.Back.Y).Set("number4", told.Flashes).Set("number5", told.Day).Set("number6", told.Above).Set("brightness", bright);
        if (count < 1) first.Set("count", count);
        return Try(look, () => Vfx.Available ? Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), at, null, 1, first, Vfx.UntilStopped) : VfxHandle.None);
    }

    public void Tell(VfxHandle look, WorldPosition at, in SkyTold told, float bright)
    {
        Vfx.Move(look, at);
        Vfx.Set(look, "number0", told.Red);
        Vfx.Set(look, "number1", told.Seconds);
        Vfx.Set(look, "number2", told.Back.X);
        Vfx.Set(look, "number3", told.Back.Y);
        Vfx.Set(look, "number4", told.Flashes);
        Vfx.Set(look, "number5", told.Day);
        Vfx.Set(look, "number6", told.Above);
        Vfx.Set(look, "brightness", bright);
    }

    public void End(VfxHandle look) => Vfx.Stop(look, true);

    public VfxHandle Throws(string look, WorldPosition from, in RockFlight flight, double lasts)
    {
        var (leaves, turn) = (flight.Leaves, flight.Turn);
        var numbers = new VfxParams().Set("number0", flight.Seconds).Set("number1", leaves.X).Set("number2", leaves.Y).Set("number3", leaves.Z);
        return Try(look, () => Vfx.Available ? Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), from, turn, 1, numbers, TimeSpan.FromSeconds(lasts)) : VfxHandle.None);
    }

    // Less than 0 is called off, and what it has left behind itself still goes by those seconds (shaders/finale.hlsl).
    public void CallsOff(VfxHandle look, in RockFlight flight) => Vfx.Set(look, "number0", -flight.Seconds);

    public void Once(string look, WorldPosition at) => Try(look, () => Vfx.Available ? Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), at) : VfxHandle.None);

    public ScreenHandle Dims(ScreenEffect look) => Try("the picture's colors", () => ScreenEffects.Available ? ScreenEffects.Play(look) : ScreenHandle.None);
    public void Dims(ScreenHandle look, float strength) => ScreenEffects.SetStrength(look, Math.Clamp(strength, 0, 1));
    public void Clears(ScreenHandle look, bool atOnce) => ScreenEffects.Stop(look, atOnce);

    public SoundHandle Sounds(DragonCue cue, WorldPosition? at, float loud)
    {
        var volume = Math.Clamp(loud * HorseSounds.Volume(), 0, 1);
        if (volume <= 0) return SoundHandle.None;
        return Try(cue.Cue, () => !Sound.Available ? SoundHandle.None : at is { } from ? Sound.PlayAt(cue.Id, Heard(from, cue), volume, (float)cue.Reach) : Sound.Play2D(cue.Id, volume));
    }

    public void Sounds(SoundHandle sound, WorldPosition? at, float loud)
    {
        if (sound.IsNone) return;
        if (at is { } from) Sound.SetPosition(sound, from);
        Sound.SetVolume(sound, Math.Clamp(loud * HorseSounds.Volume(), 0, 1));
    }

    public void Silences(SoundHandle sound, double fades) => Sound.Stop(sound, TimeSpan.FromSeconds(fades));

    /// <summary>Thunder comes from farther off than any sound reaches: it is played nearer, on the way to there.</summary>
    private WorldPosition Heard(WorldPosition from, DragonCue cue) => cue == DragonKinds.Thunder && Eye() is { } eye ? DragonKinds.HeardAt(eye.At, from, cue) : from;

    private T Try<T>(string what, Func<T> does) where T : struct
    {
        try { return does(); }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            if (_said.Add(what)) log.Warn($"Something of the red sky ({what}) isn't there on this screen: {e.Message}");
            return default;
        }
    }
}
