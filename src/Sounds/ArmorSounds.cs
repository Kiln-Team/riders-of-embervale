// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>
/// What an armour lets one hear while its horse moves, on each player's own game: the cracked bell of tier 2, and the scales and swords of tier 4's
/// dragon, and the legendary ones' at a kick or as they rear. It goes by what this screen draws (<see cref="DrawnLooks"/>) and by what the horse's clips say
/// (<see cref="HorseSteps"/>).
/// All of it runs on the tick thread.
/// </summary>
/// <param name="play">Plays a cue on a horse, so loud.</param>
/// <param name="dice">0 up to 1.</param>
/// <param name="rows">What the legendary ones sound like; null: <see cref="ArmorRows.HeardSounds"/>.</param>
internal sealed class ArmorSounds(Action<string, EntityId, float> play, Func<double> dice, IReadOnlyList<ArmorSound>? rows = null)
{
    internal const string Bell = "bell-cracked", Scales = "armor-scales", AllScales = "armor-scales-long", Swords = "armor-swords";
    internal static readonly string[] All = [Bell, Scales, AllScales, Swords, .. ArmorRows.HeardSounds.Select(s => s.Cue)];
    /// <summary>These two have sounds. The colours of tier 4 are no dragons.</summary>
    internal const string Bellwether = "t2", Dragon = "t4";

    /// <summary>How loud a stroke is: a hard one, one of the gallop, one of the canter and the trot, and one of a horse that blows where it stands.</summary>
    internal const float Hard = 1, Beat = 0.7f, Half = 0.35f, Soft = 0.25f;
    /// <summary>The bell isn't on the stride but near it: so many seconds early or late at most.</summary>
    internal const double Loose = 0.06;
    /// <summary>A clip lets the plates rattle this many seconds before the hoof lands (LEAD in art/sound/events.py).</summary>
    internal const double Lead = 0.04;
    /// <summary>One in five strokes fails, and one in eight is a double, the second so many seconds later and half as loud.</summary>
    internal const double Fails = 0.2, Doubles = 0.125, SecondAfter = 0.12;
    /// <summary>One in four strides of a gallop shakes a sword in its scale.</summary>
    internal const double SwordShakes = 0.25;
    /// <summary>It has stood for this long if no stride was heard.</summary>
    internal const double Stands = 1.5;

    private sealed class Horse(string armor)
    {
        internal readonly string Armor = armor;
        internal int Strides;
        internal double SteppedAt = double.NegativeInfinity;
        internal bool Lies;
    }

    private readonly ConcurrentDictionary<EntityId, Horse> _horses = new();
    private readonly List<(double Due, string Cue, EntityId Horse, float Loud)> _strokes = [];
    private readonly IReadOnlyList<ArmorSound> _rows = rows ?? ArmorRows.HeardSounds;
    private double _now;

    /// <summary>The armour this screen draws a horse in, from now on; null: none, or the horse isn't drawn any more.</summary>
    internal void Wears(EntityId horse, string? armor)
    {
        _horses.TryRemove(horse, out _);
        _strokes.RemoveAll(s => s.Horse == horse);
        if (armor is Bellwether or Dragon || _rows.Any(r => r.Armor == armor)) _horses[horse] = new(armor!);
    }

    internal void Happens(EntityId horse, ArmorMoment moment)
    {
        if (!_horses.TryGetValue(horse, out var on)) return;
        if (moment is ArmorMoment.Fell or ArmorMoment.Rose)
        {
            (on.Lies, on.Strides) = (moment == ArmorMoment.Fell, 0);
            _strokes.RemoveAll(s => s.Horse == horse);
        }
        if (on.Lies) return;
        if (on.Armor == Bellwether) Rings(horse, on, moment);
        else if (on.Armor == Dragon) Slides(horse, on, moment);
        else
            foreach (var row in _rows)
                if (row.Armor == on.Armor && row.When == moment) _strokes.Add((_now + ArmorShow.After(moment), row.Cue, horse, 1));
        if (moment <= ArmorMoment.Gallop) on.SteppedAt = _now;
    }

    internal void Tick(double seconds)
    {
        _now += seconds;
        for (var i = _strokes.Count - 1; i >= 0; i--)
        {
            if (_strokes[i].Due > _now) continue;
            var (_, cue, horse, loud) = _strokes[i];
            _strokes.RemoveAt(i);
            play(cue, horse, loud);
        }
    }

    private void Rings(EntityId horse, Horse on, ArmorMoment moment)
    {
        switch (moment)
        {
            case ArmorMoment.Gallop or ArmorMoment.Canter or ArmorMoment.Trot:
                // Every second stride of a gallop, every fourth of the others.
                on.Strides += moment == ArmorMoment.Gallop ? 2 : 1;
                if (on.Strides < 4) return;
                on.Strides = 0;
                var luck = dice();
                if (luck < Fails) return;
                var loud = moment == ArmorMoment.Gallop ? Beat : Half;
                var due = _now + Math.Max(0, Lead + (dice() * 2 - 1) * Loose);
                _strokes.Add((due, Bell, horse, loud));
                if (luck < Fails + Doubles) _strokes.Add((due + SecondAfter, Bell, horse, loud / 2));
                return;
            case ArmorMoment.Land or ArmorMoment.Stomp or ArmorMoment.Kick:
                _strokes.RemoveAll(s => s.Horse == horse);
                play(Bell, horse, Hard);
                return;
            case ArmorMoment.Snort when _now - on.SteppedAt > Stands:
                play(Bell, horse, Soft);
                return;
        }
    }

    private void Slides(EntityId horse, Horse on, ArmorMoment moment)
    {
        switch (moment)
        {
            case ArmorMoment.Gallop:
                play(Scales, horse, 1);
                if (dice() < SwordShakes) play(Swords, horse, 0.6f);
                return;
            case ArmorMoment.Canter:
                play(Scales, horse, 0.8f);
                return;
            case ArmorMoment.Trot:
                if (++on.Strides % 2 == 0) play(Scales, horse, 0.35f);
                return;
            case ArmorMoment.Land or ArmorMoment.Kick:
                play(Swords, horse, 1);
                return;
            case ArmorMoment.Rear:
                play(AllScales, horse, 1);
                return;
        }
    }
}

/// <summary>
/// Hears the horses on this screen and gives the armours their moments: the effects (<see cref="ArmorShow"/>) and the sounds (<see cref="ArmorSounds"/>).
/// It begins to listen with the first armour this screen draws. And the one whose hooves are wrapped in cloth it makes quieter.
/// </summary>
internal sealed class ArmorEars
{
    /// <summary>The Hushblade, and how much of its horse's hooves and plates is heard: a horse that comes is still heard, but late.</summary>
    internal const string Hushed = "l3";
    internal const float Hush = 0.3f;
    internal static readonly string[] Hushes = [.. HorseSteps.Hooves.Keys, "hoof-grass", "tack-walk", "tack-trot", "tack-canter", "tack-gallop"];

    /// <summary>Seconds after which one line in this player's log says how far off strides were heard.</summary>
    private const double SaysAfter = 600;

    private readonly Logger _log;
    private readonly Func<string, SoundId> _cue;
    private readonly Func<bool> _can;
    private readonly Func<Func<SoundId, EntityId, WorldPosition?, float>, IDisposable?> _listen;
    private readonly HorseSteps _steps;
    private readonly ArmorSounds _sounds;
    private readonly Dictionary<string, SoundId> _ids = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<EntityId, bool> _hushed = new();
    private HashSet<SoundId> _hushes = [];
    private IDisposable? _listening;
    private double _heardFor, _tryAt;
    private bool _said, _needed, _deaf;

    /// <param name="cue">The id of a cue of ours.</param>
    /// <param name="can">Whether this Kiln has the report at all.</param>
    /// <param name="listen">Begins to listen; null: not yet.</param>
    internal ArmorEars(Logger log, Func<string, SoundId> cue, ArmorShow show, Func<bool> can, Func<Func<SoundId, EntityId, WorldPosition?, float>, IDisposable?> listen)
    {
        (_log, _cue, _can, _listen) = (log, cue, can, listen);
        var dice = new Random();
        _sounds = new ArmorSounds(Play, dice.NextDouble);
        _steps = new HorseSteps(Id, (horse, moment) =>
        {
            show.Happens(horse, moment);
            _sounds.Happens(horse, moment);
        }, show.Moves);
    }

    internal void Wears(EntityId horse, string? armor)
    {
        _needed |= armor is not null;
        if (armor == Hushed) _hushed[horse] = true;
        else _hushed.TryRemove(horse, out _);
        _sounds.Wears(horse, armor);
    }

    /// <summary>The tick thread, every step.</summary>
    internal void Tick(double seconds)
    {
        if (_listening is null)
        {
            if (!_needed || _deaf || (_tryAt -= seconds) > 0) return;
            _tryAt = 5;
            if (!_can()) return;
            try
            {
                _steps.Learn();
                foreach (var cue in ArmorSounds.All) Id(cue);
                _hushes = [.. Hushes.Select(Id)];
                _listening = _listen(Heard);
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
            {
                _deaf = true;
                _log.Warn($"No bell, no scales and no burst of feathers here: {e.Message}");
            }
            if (_listening is null) return;
        }
        _steps.Tick(seconds, Here());
        _sounds.Tick(seconds);
        if (_said || _steps.Farthest <= 0 || (_heardFor += seconds) < SaysAfter) return;
        _said = true;
        _log.Info($"Horses' strides were heard up to {_steps.Farthest:0} m away.");
    }

    internal void End()
    {
        _listening?.Dispose();
        _listening = null;
    }

    /// <summary>The game starts a sound, on its own thread.</summary>
    private float Heard(SoundId sound, EntityId whose, WorldPosition? at)
    {
        _steps.Heard(sound, whose, at);
        return _hushed.ContainsKey(whose) && _hushes.Contains(sound) ? Hush : 1;
    }

    private static WorldPosition? Here()
    {
        try { return Client.HasLocalPlayer ? World.Position(Client.LocalPlayer) : null; }
        catch (KilnUnavailableException) { return null; }
    }

    private SoundId Id(string cue)
    {
        if (!_ids.TryGetValue(cue, out var id)) _ids[cue] = id = _cue(cue);
        return id;
    }

    private void Play(string cue, EntityId horse, float loud)
    {
        var volume = Math.Clamp(HorseSounds.Volume(), 0f, 1f) * loud;
        if (volume <= 0f) return;
        var id = Id(cue);
        // On the game's main thread a sound is for this screen alone, as an effect is.
        Client.Post(() =>
        {
            try { Sound.PlayOn(id, horse, volume); }
            catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
            {
                _log.Debug($"The armor's sound '{cue}' not played: {e.Message}");
            }
        });
    }
}
