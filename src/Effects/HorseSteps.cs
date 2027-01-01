// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// The strides and the moments of the horses on this screen, out of the sounds of their own clips: a clip rattles the saddle once a stride and calls
/// where it lands, kicks or falls (art/sound/events.py), and Kiln says of every sound the game starts whose it is. So nothing is measured, and what
/// is told is just when it is heard. Kiln has this from 0.2.0-dev.33.28 on; where it doesn't, no horse says anything.
/// </summary>
/// <param name="cue">The id of a cue of ours.</param>
/// <param name="tell">Gets each one, in the round of this screen.</param>
/// <param name="moves">Gets each hoof that comes down, with its gait and its place, and each beat of the wings, at once and on the game's own thread.</param>
internal sealed class HorseSteps(Func<string, SoundId> cue, Action<EntityId, ArmorMoment> tell, Action<EntityId, ArmorMoment, HorseGait, WorldPosition?>? moves = null)
{
    /// <summary>Each hoof has a sound of its own, where it comes down. Here and below: of all animals (<see cref="Voice"/>), for a cue says the same whoever it is heard from.</summary>
    internal static IReadOnlyDictionary<string, HorseGait> Hooves => Of(voice => voice.Steps);
    /// <summary>A beat of the wings.</summary>
    internal static IReadOnlyList<string> Beats => [.. Mounts.All.SelectMany(mount => mount.Voice.Beats).Distinct(StringComparer.Ordinal)];
    /// <summary>What a cue on a clip says of the horse.</summary>
    internal static IReadOnlyDictionary<string, ArmorMoment> Cues => Of(voice => voice.Tells);

    private static Dictionary<string, T> Of<T>(Func<Voice, IReadOnlyDictionary<string, T>> what) =>
        Mounts.All.SelectMany(mount => what(mount.Voice)).DistinctBy(one => one.Key, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);
    /// <summary>The plates rattle too when a horse lands, rears, or falls: within this many seconds after such a moment that is no stride.</summary>
    internal const double Settles = 0.25;
    /// <summary>The fall itself takes this long, and what is heard in it is no horse that stands again.</summary>
    internal const double FallsFor = 4;

    private sealed class Horse
    {
        internal double SettledAt = double.NegativeInfinity, FellAt = double.NaN, HeardAt;
    }

    private Dictionary<SoundId, ArmorMoment> _known = [];
    private Dictionary<SoundId, (ArmorMoment What, HorseGait Gait)> _moving = [];
    private readonly ConcurrentQueue<(EntityId Horse, ArmorMoment What, WorldPosition? At)> _heard = new();
    private readonly Dictionary<EntityId, Horse> _horses = [];
    private double _now;

    /// <summary>How far off, in metres, the farthest stride was that the game let us hear.</summary>
    internal double Farthest { get; private set; }

    /// <summary>Looks our cues up. Before that nothing is known, and nothing told.</summary>
    /// <exception cref="InvalidOperationException">They aren't in this mod's cooked files.</exception>
    internal void Learn()
    {
        _moving = Hooves.Select(h => (h.Key, (ArmorMoment.Step, h.Value))).Concat(Beats.Select(b => (b, (ArmorMoment.Beat, HorseGait.Airborne)))).ToDictionary(m => cue(m.Item1), m => m.Item2);
        _known = Cues.ToDictionary(c => cue(c.Key), c => c.Value);
    }

    /// <summary>The game starts a sound. On its own thread, inside its call: only looked up and noted.</summary>
    internal void Heard(SoundId sound, EntityId whose, WorldPosition? at)
    {
        if (whose.IsNone) return;
        if (_known.TryGetValue(sound, out var what)) _heard.Enqueue((whose, what, at));
        else if (_moving.TryGetValue(sound, out var one)) moves?.Invoke(whose, one.What, one.Gait, at);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): tells what was heard since the last one.</summary>
    /// <param name="here">Where this screen's player is.</param>
    internal void Tick(double seconds, WorldPosition? here)
    {
        _now += seconds;
        while (_heard.TryDequeue(out var one))
        {
            if (!_horses.TryGetValue(one.Horse, out var horse)) _horses[one.Horse] = horse = new();
            horse.HeardAt = _now;
            if (one.What <= ArmorMoment.Gallop && here is { } ear && one.At is { } from) Farthest = Math.Max(Farthest, ear.DistanceTo(from));
            if (Counts(one.Horse, horse, one.What)) tell(one.Horse, one.What);
        }
        if (_horses.Count > 32)
            foreach (var gone in _horses.Where(h => _now - h.Value.HeardAt > 60 && double.IsNaN(h.Value.FellAt)).Select(h => h.Key).ToArray()) _horses.Remove(gone);
    }

    private bool Counts(EntityId id, Horse horse, ArmorMoment what)
    {
        if (!double.IsNaN(horse.FellAt))
        {
            if (what != ArmorMoment.Rose && _now - horse.FellAt < FallsFor) return false;
            // It is on its legs: its rising says so, or, if that wasn't heard, the first thing after the fall.
            horse.FellAt = double.NaN;
            if (what != ArmorMoment.Rose) tell(id, ArmorMoment.Rose);
            return true;
        }
        switch (what)
        {
            case ArmorMoment.Rose:
                return false;                                   // a horse that stands only shifts its weight
            case ArmorMoment.Fell:
                horse.FellAt = _now;
                return true;
            case ArmorMoment.Land or ArmorMoment.Stomp or ArmorMoment.Kick or ArmorMoment.Rear:
                horse.SettledAt = _now + Settles;
                return true;
            case ArmorMoment.Snort:
                return true;
            default:
                return _now >= horse.SettledAt;
        }
    }
}
