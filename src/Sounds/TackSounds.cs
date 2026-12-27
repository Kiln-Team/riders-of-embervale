// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// A horse in saddle and bridle alone has no plates that rattle. The rattle is on the clips, and those belong to the body, which stays the same when an
/// armour is put on or taken off. So each player's own game does it: for a horse this screen draws in tack it lets the plates start without a sound, and
/// leather creaks in their place (<see cref="HorseSounds.InPlainTack"/>). One that wears nothing at all, not even a saddle, is without either. Where Kiln has no ear for the game's sounds the plates go on rattling.
/// </summary>
/// <param name="cue">The id of a cue of ours.</param>
/// <param name="inTack">Whether this screen draws a horse so. Asked on the game's own thread.</param>
/// <param name="bare">Whether it draws one with nothing on. The same.</param>
/// <param name="can">Whether this Kiln has the report at all.</param>
/// <param name="listen">Begins to listen; null: not yet.</param>
/// <param name="play">Plays a cue on a horse, for this screen alone.</param>
/// <param name="warn">Gets a line for this player's log.</param>
internal sealed class TackSounds(Func<string, SoundId> cue, Func<EntityId, bool> inTack, Func<EntityId, bool> bare, Func<bool> can, Func<Func<SoundId, EntityId, WorldPosition?, float>, IDisposable?> listen,
    Action<SoundId, EntityId> play, Action<string> warn)
{
    /// <summary>Seconds between two tries to listen.</summary>
    internal const double TriesEvery = 5;

    private readonly ConcurrentQueue<(SoundId Sound, EntityId Horse)> _due = new();
    private Dictionary<SoundId, SoundId> _leather = [];
    private HashSet<SoundId> _tack = [];
    private IDisposable? _listening;
    private double _tryIn;
    private bool _deaf;

    /// <summary>The tick thread, every step.</summary>
    /// <param name="any">Whether this screen draws a horse without an armour at all: before the first one nobody listens.</param>
    internal void Tick(double seconds, bool any)
    {
        if (_listening is null) Begin(seconds, any);
        while (_due.TryDequeue(out var one)) play(one.Sound, one.Horse);
    }

    internal void End()
    {
        _listening?.Dispose();
        _listening = null;
    }

    private void Begin(double seconds, bool any)
    {
        if (!any || _deaf || (_tryIn -= seconds) > 0) return;
        _tryIn = TriesEvery;
        if (!can()) return;
        try
        {
            _leather = HorseSounds.InPlainTack.ToDictionary(one => cue(one.Key), one => cue(one.Value));
            _tack = [.. HorseSounds.OfTack.Select(cue)];
            _listening = listen(Heard);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            _deaf = true;
            warn($"A horse without armor rattles as if it had plates: {e.Message}");
        }
    }

    /// <summary>The game starts a sound, on its own thread.</summary>
    private float Heard(SoundId sound, EntityId whose, WorldPosition? at)
    {
        if (_tack.Contains(sound) && bare(whose)) return 0;
        if (!_leather.TryGetValue(sound, out var leather) || !inTack(whose)) return 1;
        _due.Enqueue((leather, whose));
        return 0;
    }

    /// <summary>On the game's main thread a sound is for this screen alone.</summary>
    internal static void PlayHere(SoundId sound, EntityId horse, Logger log)
    {
        var volume = Math.Clamp(HorseSounds.Volume(), 0f, 1f);
        if (volume <= 0f) return;
        Client.Post(() =>
        {
            try { Sound.PlayOn(sound, horse, volume); }
            catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { log.Debug($"No leather heard: {e.Message}"); }
        });
    }
}
