// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// What a flying animal does to the air, as each player's own game shows it (blocks/vfx.json; shaders/air.hlsl, shaders/rush.hlsl): the part that is the same
/// for all. Which effects an animal has, and from which speeds and how far, is in its file (<see cref="AirMarks"/>).
/// </summary>
internal static class AirBurst
{
    /// <summary>The shaders take the flight's speed in the number "speed", which Kiln lets through up to 16.</summary>
    internal const double SpeedScale = 4;

    /// <summary>How much of <see cref="BoostEdge"/> shows while the boost lasts. A look of the boost, and the player's own ride.</summary>
    internal static double Edges(AirLook? look, bool own, EffectsAmount amount, FlightFeel feel) => own && AirLooks.Boosts(look) ? Share(amount) * Felt(AirRole.Gust, feel) : 0;

    /// <summary>What Calm leaves of the air that rushes past: enough to see that it is fast.</summary>
    internal const double CalmRush = 0.4;

    /// <summary>How much of an effect a player's own <see cref="FlightFeel"/> leaves, on top of the server's amount. Calm is for whoever gets sick of speed: nothing flashes and little rushes past the eye; what is slow stays.</summary>
    internal static double Felt(AirRole role, FlightFeel feel) => (feel, role) switch
    {
        (FlightFeel.Off, _) => 0,
        (FlightFeel.Calm, AirRole.Rush) => CalmRush,
        (FlightFeel.Calm, AirRole.Vapour or AirRole.Flash or AirRole.Gust) => 0,
        _ => 1,
    };

    /// <summary>What is left of an effect by the server's amount.</summary>
    internal static double Share(EffectsAmount amount) => amount switch { EffectsAmount.Off => 0, EffectsAmount.Reduced => AirTrail.Reduced, _ => 1 };

    internal static double Smooth(double at, double from, double to)
    {
        var t = Math.Clamp((at - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}

/// <summary>What <see cref="AirBursts"/> needs of the game's effects. Tests put their own in its place.</summary>
internal interface IBurstPlayer
{
    void Burst(AirEffect effect, EntityId animal, double speed, double count);
    /// <summary>The first stroke of a boost is heard above the beats that follow. Those are in the clips, which can't tell the first from the next.</summary>
    void Stroke(EntityId animal, IReadOnlyList<string> cues);
}

/// <summary>The bursts of one flyer on this screen: each comes once, as the look it belongs to gets there.</summary>
internal sealed class AirBursts(IBurstPlayer player, EntityId animal, AirMarks marks)
{
    private AirLook? _look;
    private double _since, _beat, _boosts = double.PositiveInfinity, _boosted = double.NegativeInfinity, _gust = double.NegativeInfinity, _strong = double.NegativeInfinity;
    private bool _pressed, _opens;

    /// <summary>When the first stroke of the last boost came. Any thread.</summary>
    internal double GustAt => Volatile.Read(ref _gust);

    /// <summary>A strong beat has just begun: it is heard alone. Any thread.</summary>
    internal bool Alone(double now) => now - Volatile.Read(ref _strong) < marks.Alone;

    /// <summary>The game's main thread, every step.</summary>
    /// <param name="look">What this screen draws; null on the ground.</param>
    /// <param name="speed">Metres per second, as it is drawn.</param>
    /// <param name="amount">The server's.</param>
    /// <param name="feel">Of the player at this screen.</param>
    internal void Step(double now, AirLook? look, double speed, double metres, EffectsAmount amount, FlightFeel feel)
    {
        if (look != _look)
        {
            var closed = _look is AirLook.Tuck or AirLook.Stoop && look is not (null or AirLook.Tuck or AirLook.Stoop);
            var was = _look;
            (_look, _since, _pressed, _beat) = (look, now, false, 1);
            _opens = look is not (null or AirLook.Tuck or AirLook.Stoop) && (_opens || closed && speed >= marks.FlashFrom);
            if (look is AirLook.SurgeUp or AirLook.SurgeAgain) Volatile.Write(ref _strong, now);
            if (!AirLooks.Boosts(look)) _boosts = double.PositiveInfinity;                      // let go before the wings came down
            else if (!AirLooks.Boosts(was) && now - _boosted >= marks.BoostAgain) _boosts = now + marks.Looks.BoostPressesAt(look!.Value) - marks.Ahead;
        }
        if (now >= _boosts)
        {
            // The strong beat's air and what tears off the wings, at one time; and the lines for who sits on it. The next beats have none of it.
            (_boosts, _boosted) = (double.PositiveInfinity, now);
            Volatile.Write(ref _gust, now);
            Burst(marks.Press, AirRole.Press);
            Burst(marks.Flash, AirRole.Flash);
            if (marks.Stroke.Count > 0) player.Stroke(animal, marks.Stroke);                   // not an effect: whoever wants to see none hears it
        }
        if (_opens && now - _since >= marks.FlashAt)
        {
            _opens = false;
            Burst(marks.Flash, AirRole.Flash);
        }
        if (look == AirLook.Hover && metres <= marks.Halves)
        {
            var (before, beat) = (_beat, marks.Looks.Of(AirLook.Hover).Beat(now - _since));
            _beat = beat;
            if (AirDust.Passed(before, beat, marks.PressesAt)) Burst(marks.Breath, AirRole.Breath);
        }
        var at = look switch { AirLook.SurgeUp or AirLook.SurgeAgain => marks.PressedAt, AirLook.LeapFly => marks.PressedInALeap, AirLook.WaterOff => marks.PressedInWater, AirLook.Crash or AirLook.CrashDown => marks.Looks.CrashHits, _ => double.PositiveInfinity };
        if (_pressed || now - _since < at) return;
        _pressed = true;
        if (look is AirLook.Crash or AirLook.CrashDown) Burst(marks.Loose, AirRole.Loose);
        else Burst(marks.Press, AirRole.Press);

        void Burst(AirEffect? what, AirRole role)
        {
            if (what is not null && marks.Count(metres, amount) * AirBurst.Felt(role, feel) is > 0 and var count) player.Burst(what, animal, speed, count);
        }
    }
}

/// <summary>What <see cref="BoostEdge"/> needs of Kiln's screen effects. Tests put their own in its place.</summary>
internal interface IScreenEdge
{
    /// <summary>Darkens the edges of this screen by so much, 0 to 1 of what there is; none, if it can't be done now.</summary>
    ScreenHandle Begin(double strength);
    /// <summary>The same edges, from now on so dark.</summary>
    void Turn(ScreenHandle edge, double strength);
    void End(ScreenHandle edge);
}

/// <summary>
/// While the player's own flyer boosts, the edges of the picture are a little darker and the middle a little clearer. It fades in and out by itself.
/// On the dragon it gets stronger and weaker with every step. Kiln plays eight effects at most over a picture, so that is always the same one, turned up and down: one begun
/// anew at every step leaves no room for any other.
/// </summary>
internal sealed class BoostEdge(IScreenEdge screen)
{
    /// <summary>Seconds after which Kiln ends it by itself: a world may end in the middle of a boost, and then nobody here is asked any more. A longer boost begins it anew.</summary>
    internal const double Longest = 60;
    private const double Again = 2;
    private ScreenHandle _edge;
    private double _strength, _began, _tryAt = double.NegativeInfinity;

    /// <summary>The game's main thread, every step.</summary>
    internal void Step(double now, double strength)
    {
        if (strength <= 0)
        {
            End();
            return;
        }
        if (!_edge.IsNone && now - _began < Longest - 1)
        {
            if (strength == _strength) return;
            _strength = strength;
            screen.Turn(_edge, strength);
            return;
        }
        if (_edge.IsNone && now < _tryAt) return;
        End();
        (_strength, _began) = (strength, now);
        _edge = screen.Begin(strength);
        if (_edge.IsNone) _tryAt = now + Again;
    }

    internal void End()
    {
        if (!_edge.IsNone) screen.End(_edge);
        (_edge, _strength) = (ScreenHandle.None, 0);
    }
}

/// <summary>Through Kiln's screen effects. They lie over the game's own HUD, so there is only a breath of it.</summary>
internal sealed class LiveEdge(Logger log) : IScreenEdge
{
    internal static readonly ScreenEffect Look = new()
    {
        Vignette = new ScreenVignette { Amount = 0.26f, Color = "#0c1420", Radius = 0.55f, Softness = 0.6f }, Contrast = 1.04f, FadeIn = 0.25f, FadeOut = 0.6f, Seconds = (float)BoostEdge.Longest,
    };
    private bool _said;

    public ScreenHandle Begin(double strength)
    {
        try { return ScreenEffects.Available ? ScreenEffects.PlayFor(Client.LocalPlayer, Look with { Strength = (float)Math.Clamp(strength, 0, 1) }) : ScreenHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (!_said) log.Info($"The edges of the picture stay as they are in a boost: {e.Message}");
            _said = true;
            return ScreenHandle.None;
        }
    }

    public void Turn(ScreenHandle edge, double strength) => ScreenEffects.SetStrength(edge, (float)Math.Clamp(strength, 0, 1));
    public void End(ScreenHandle edge) => ScreenEffects.Stop(edge);
}

/// <summary>
/// Takes the last beat of a look away from in front of a strong one (<see cref="AirMarks.Alone"/>). Two clips that the graph blends never sound together: only the one
/// that is at least half there is heard. But at a change of look the old one may still beat right before that point and the new one right after it.
/// </summary>
internal static class LiveBeats
{
    /// <param name="silent">Whether this creature's sound is one of its beats that a strong one has just begun in front of. Asked from inside the game's own call.</param>
    /// <returns>Null where this Kiln can't say which sounds the game starts: then all are heard.</returns>
    internal static IDisposable? Listen(Logger log, Func<EntityId, SoundId, bool> silent)
    {
        try { return Begin(silent); }
        catch (Exception e) when (e is MissingMemberException or TypeLoadException or KilnUnavailableException or InvalidOperationException)
        {
            log.Debug($"Now and then two beats of the wings will sound like one that is doubled: {e.Message}");
            return null;
        }
    }

    // An older Kiln doesn't know these words, and says so when this is called.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IDisposable? Begin(Func<EntityId, SoundId, bool> silent)
    {
        if (!Audio.GameSoundsAvailable) return null;
        return Audio.OnGameSound(e =>
        {
            if (e.FromAnimation && silent(e.Entity, e.Sound)) e.Volume = 0;
        });
    }
}

/// <summary>Plays the bursts through Kiln.Vfx, on this screen alone.</summary>
internal sealed class LiveBursts(Logger log) : IBurstPlayer, IOwnBursts
{
    private bool _mute;

    public void Stroke(EntityId animal, IReadOnlyList<string> cues) => Heard(cues, animal, 1);

    public void Heard(IReadOnlyList<string> cues, EntityId animal, double loud)
    {
        var volume = (float)loud * Math.Clamp(HorseSounds.Volume(), 0f, 1f);
        if (volume <= 0) return;
        try
        {
            if (!Sound.Available) return;
            foreach (var cue in cues) _ = Sound.PlayOn(SoundId.Named(Mounts.SoundOwner(cue), cue), animal, volume);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (!_mute) log.Info($"The first stroke of a boost is no louder than the next: {e.Message}");
            _mute = true;
        }
    }

    private bool _said;

    public void Burst(AirEffect effect, EntityId animal, double speed, double count) => Burst(effect, animal, new VfxParams().Set("speed", (float)Math.Clamp(speed / AirBurst.SpeedScale, 0, 16)).Set("count", (float)count));

    public void Burst(AirEffect effect, EntityId dragon, double count, in AirNumbers numbers)
    {
        var said = new VfxParams().Set("count", (float)count);
        for (var i = 0; i < AirNumbers.Count; i++) said.Set(AirNumbers.Name(i), numbers[i]);
        Burst(effect, dragon, said);
    }

    private void Burst(AirEffect effect, EntityId animal, VfxParams numbers)
    {
        try
        {
            if (!Vfx.Available) return;
            _ = Vfx.PlayOn(HorseLooks.Id(effect.Look), animal, parameters: numbers, lifetime: TimeSpan.FromSeconds(effect.Lasts));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (!_said) log.Info($"The air a flyer moves is not drawn: {e.Message}");
            _said = true;
        }
    }
}
