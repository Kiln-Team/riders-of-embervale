// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The horse's sounds that no animation clip can know: the horn, its answer to a call, getting on and off, a blow landing, the breathing after a gallop.
/// Hoofbeats, tack, breath and the rest of its voice are events on the clips (docs/SOUNDS.md). Played through Kiln.Audio from the
/// server, so everyone near hears them.
/// </summary>
internal static class HorseSounds
{
    /// <summary>How loud these are, 0 to 1, read at every sound (the server's <see cref="HorseRules.SoundVolume"/>).</summary>
    internal static Func<float> Volume { get; set; } = static () => 1f;
    /// <summary>Which animal a body is (<see cref="HorseKeeper.MountOf"/>): each has cues of its own (<see cref="Voice"/>).</summary>
    internal static Func<EntityId, Mount?> MountOf { get; set; } = static _ => null;
    /// <summary>The breath of a horse (<see cref="Herd.Winds"/>).</summary>
    internal static Func<EntityId, HorseWind?> WindOf { get; set; } = static _ => null;
    /// <summary>What sounds in place of a cue on this horse, by the armour it wears (<see cref="ArmorMoments.InsteadOf"/>); null: the cue itself.</summary>
    internal static Func<string, EntityId, string[]?> InsteadOf { get; set; } = static (_, _) => null;

    /// <summary>The plates' cues in the clips' events, and what a horse in plain tack has in their place: it wears no plates (<see cref="TackSounds"/>). As loud, and heard as far (art/sound/cues.py).</summary>
    internal static readonly IReadOnlyDictionary<string, string> InPlainTack = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["tack-trot"] = "leather-trot", ["tack-canter"] = "leather-canter", ["tack-gallop"] = "leather-gallop",
    };

    /// <summary>All that saddle and bridle, or the plates, make a sound with: nothing of it is heard of an animal that wears nothing.</summary>
    internal static readonly string[] OfTack = ["tack-walk", "tack-trot", "tack-canter", "tack-gallop", "tack-shift"];
    /// <summary>Whether somebody's own one wears nothing (<see cref="HorseKeeper.IsBare"/>).</summary>
    internal static Func<EntityId, bool> IsBare { get; set; } = static _ => false;

    private static HorseSoundDirector? _director;
    private static ModContext? _context;
    private static readonly Dictionary<string, SoundId> _calls = new(StringComparer.Ordinal);

    /// <summary>Starts listening. Call from <see cref="Mod.OnLoad"/>.</summary>
    internal static void Attach(Mod mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        Detach();
        var context = mod.Context;
        var ids = new Dictionary<string, SoundId>(StringComparer.Ordinal);
        var director = new HorseSoundDirector((cue, on, horse) =>
        {
            if (InsteadOf(cue, horse) is not { } others) Play(context, ids, cue, on, horse);
            else
                foreach (var other in others) Play(context, ids, other, horse, horse);
        }, Metres) { WindOf = static horse => WindOf(horse), VoiceOf = static horse => (MountOf(horse) ?? Mounts.Default).Voice, IsBare = static horse => IsBare(horse) };
        director.Listen();
        context.Tick.Pre += OnTick;
        Events.On<ServerStoppingEvent>(_ => director.Forget());
        _director = director;
        _context = context;
    }

    /// <summary>Stops listening. The game event above goes with the mod.</summary>
    internal static void Detach()
    {
        _director?.Stop();
        if (_context is { } context) context.Tick.Pre -= OnTick;
        _director = null;
        _context = null;
        _calls.Clear();
    }

    /// <summary>A player blew the War Horn (src/Kit/Horn.cs, tick thread).</summary>
    internal static void Blown(EntityId player) => _director?.Blown(player);

    /// <summary>What isn't heard from an animal, but from a place: a vent, a print that burns, water on hot stone.</summary>
    internal static void At(string cue, WorldPosition at, float volume = 1)
    {
        if (_context is { } context) Play(context, _calls, cue, EntityId.None, EntityId.None, at, volume);
    }

    /// <summary>A horse in the wild calls: one of <see cref="Voice.Lasts"/>. Or an armour is heard (<see cref="ArmorMoments"/>).</summary>
    internal static void Say(EntityId horse, string cue)
    {
        if (_context is { } context) Play(context, _calls, cue, horse, EntityId.None);
    }

    /// <summary>What only its ride knows of its body, when it happens: a pegasus touches down at a run, one that dives goes under or comes up.</summary>
    internal static void Heard(Call call, EntityId horse) => _director?.Heard(call, horse);

    private static readonly Alone s_plays = new("The sounds of the animals", static () => _context?.Log) { Side = Side.World };
    private static double _seconds;

    private static void OnTick(in TickInfo tick)
    {
        _seconds = tick.ClockDeltaTime.TotalSeconds;
        s_plays.Does(static () => _director?.Advance(_seconds));
    }

    private static double? Metres(EntityId one, EntityId other)
    {
        try { return World.Position(one) is { } a && World.Position(other) is { } b ? a.DistanceTo(b) : null; }
        catch (KilnUnavailableException) { return null; }
    }

    private static void Play(ModContext context, Dictionary<string, SoundId> ids, string cue, EntityId on, EntityId fallback, WorldPosition? at = null, float gain = 1)
    {
        var volume = Math.Clamp(Volume() * gain, 0f, 1f);
        if (volume <= 0f) return;
        try
        {
            // What was struck may be gone by now (a killed creature): then it sounds where the horse is.
            var source = !on.IsNone && World.Position(on) is not null ? on : fallback;
            if (at is null && (source.IsNone || World.Position(source) is null)) return;
            if (!ids.TryGetValue(cue, out var id)) ids[cue] = id = SoundId.Named(Mounts.SoundOwner(cue), cue);
            if (at is { } place) Sound.PlayAt(id, place, volume);
            else Sound.PlayOn(id, source, volume);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            // No sounds in this game, or not cooked: the ride goes on without them.
            context.Log.Debug($"War Horse sound '{cue}' not played: {e.Message}");
        }
    }
}

/// <summary>Plays one cue on an entity, or on <c>fallback</c> when that entity is gone.</summary>
internal delegate void PlayCue(string cue, EntityId on, EntityId fallback);

/// <summary>
/// Which cue sounds when. It knows nothing of the game but the moments it is told and the seconds that pass, so the tests drive it.
/// Everything runs on the server's tick thread.
/// </summary>
/// <param name="play">Plays a cue.</param>
/// <param name="metres">How far two bodies are apart, null when one is gone.</param>
internal sealed class HorseSoundDirector(PlayCue play, Func<EntityId, EntityId, double?> metres)
{
    /// <summary>The horn is one blast of 3.3 s. A horse that is called meanwhile answers as it dies away.</summary>
    internal const double AnswerAfterHorn = 2.9;
    /// <summary>A call is answered this soon.</summary>
    internal const double AnswerAfterCall = 0.4;
    /// <summary>A horse that arrives within this many seconds of a call is answering it.</summary>
    internal const double CallLasts = 30;
    /// <summary>A called horse that came from farther off nickers when it has been this near to its owner for a second (it follows at 4 m).</summary>
    internal const double Beside = 6, BesideFor = 1;
    /// <summary>One that is helped up has risen, and snorted, by now.</summary>
    internal const double StandsAgainAfter = 3.4;
    /// <summary>For a horse without a <see cref="HorseWind"/>: seconds of gallop that leave it out of breath, and seconds after which it has
    /// it back, as it shows it.</summary>
    internal const double WindedAfter = HorseManners.WindedAfter, RestedAfter = HorseManners.RestedAfter;
    /// <summary>A horse that is nearly out of breath blows this often while it still gallops, and a pegasus while its wings work: its rider hears it coming.</summary>
    internal const double LabouredEvery = 2.2;

    /// <summary>The breath of a horse, or null for one that has none to lose.</summary>
    internal Func<EntityId, HorseWind?> WindOf { get; init; } = static _ => null;
    /// <summary>What the animal sounds like.</summary>
    internal Func<EntityId, Voice> VoiceOf { get; init; } = static _ => Mounts.Default.Voice;

    /// <summary>It wears nothing that could creak as its rider shifts their weight.</summary>
    internal Func<EntityId, bool> IsBare { get; init; } = static _ => false;

    /// <summary>An animal that has no cue for this says nothing.</summary>
    private void Play(Call call, EntityId on, EntityId horse)
    {
        if (VoiceOf(horse).CueOf(call) is { } cue && (call != Call.Shifts || !IsBare(horse))) play(cue, on, horse);
    }

    private sealed class Horse
    {
        public double Galloped, GallopSince = double.NaN, GallopEnded, NickeredAt = double.NegativeInfinity;
        /// <summary>Its voice is busy until then.</summary>
        public double Sounds;
        /// <summary>Off the ground: in a jump, where nothing strains it, or flying.</summary>
        public bool Airborne;
        /// <summary>When it last blew at a gallop, or in the air.</summary>
        public double Blew = double.NegativeInfinity;
        /// <summary>Whom it comes to, called, and until when that counts; since when it is beside them, NaN before it was anywhere else.</summary>
        public EntityId ComesTo;
        public double ComesUntil, BesideSince;
    }

    /// <param name="Apart">A nicker: not within this many seconds of the last one.</param>
    private readonly record struct Later(double Due, Call Call, EntityId On, EntityId Horse, EntityId Owner, double Apart);

    private readonly Dictionary<EntityId, Horse> _horses = [];
    private readonly Dictionary<EntityId, double> _struck = [];  // what was hit -> when
    private readonly Dictionary<EntityId, double> _called = [];  // owner -> when; gone once answered
    private readonly Dictionary<EntityId, double> _blown = [];   // player -> the last horn
    private readonly List<Later> _later = [];
    private double _now;

    internal void Listen()
    {
        HorseEvents.Called += Called;
        HorseEvents.Arrived += Arrived;
        HorseEvents.Leaving += Gone;
        HorseEvents.Climbing += Climbing;
        HorseEvents.Stepped += Stepped;
        HorseEvents.InStirrup += InStirrup;
        HorseEvents.Mounted += Mounted;
        HorseEvents.LeavingSeat += LeavingSeat;
        HorseEvents.FeetDown += FeetDown;
        HorseEvents.Thrown += Thrown;
        HorseEvents.Dismounted += Dismounted;
        HorseEvents.GaitChanged += GaitChanged;
        HorseEvents.BlowLanded += BlowLanded;
        HorseEvents.Crashed += Crashed;
        HorseEvents.Downed += Gone;
        HorseEvents.Revived += Revived;
    }

    internal void Stop()
    {
        HorseEvents.Called -= Called;
        HorseEvents.Arrived -= Arrived;
        HorseEvents.Leaving -= Gone;
        HorseEvents.Climbing -= Climbing;
        HorseEvents.Stepped -= Stepped;
        HorseEvents.InStirrup -= InStirrup;
        HorseEvents.Mounted -= Mounted;
        HorseEvents.LeavingSeat -= LeavingSeat;
        HorseEvents.FeetDown -= FeetDown;
        HorseEvents.Thrown -= Thrown;
        HorseEvents.Dismounted -= Dismounted;
        HorseEvents.GaitChanged -= GaitChanged;
        HorseEvents.BlowLanded -= BlowLanded;
        HorseEvents.Crashed -= Crashed;
        HorseEvents.Downed -= Gone;
        HorseEvents.Revived -= Revived;
        Forget();
    }

    /// <summary>A world ended: entity ids mean nothing in the next one.</summary>
    internal void Forget()
    {
        _horses.Clear();
        _struck.Clear();
        _called.Clear();
        _blown.Clear();
        _later.Clear();
    }

    /// <summary>Lets <paramref name="seconds"/> pass and plays what is due.</summary>
    internal void Advance(double seconds)
    {
        _now += seconds;
        foreach (var (id, horse) in _horses)
        {
            if (!horse.ComesTo.IsNone) Comes(id, horse);
            if ((horse.Airborne || !double.IsNaN(horse.GallopSince)) && WindOf(id) is { Laboured: true }) Labours(id, horse);
        }
        for (var i = 0; i < _later.Count;)
        {
            var next = _later[i];
            // An answer waits until its horse has finished what it says.
            if (next.Due > _now || next.Call == Call.Answers && Of(next.Horse).Sounds > _now)
            {
                i++;
                continue;
            }
            _later.RemoveAt(i);
            if (next.Call == Call.Answers) _called.Remove(next.Owner);  // answered
            if (VoiceOf(next.Horse).SecondsOf(next.Call) is > 0 and var lasts)
            {
                var horse = Of(next.Horse);
                if (next.Call == Call.Greets)
                {
                    if (_now - horse.NickeredAt < next.Apart || !HasVoice(next.Horse, horse)) continue;
                    horse.NickeredAt = _now;
                }
                horse.Sounds = _now + lasts;
            }
            Play(next.Call, next.On, next.Horse);
        }
    }

    /// <summary>It is neither calling nor blowing, nor about to.</summary>
    private bool HasVoice(EntityId id, Horse horse) =>
        horse.Sounds <= _now && !_later.Exists(l => l.Horse == id && l.Call != Call.Greets && VoiceOf(id).SecondsOf(l.Call) > 0);

    /// <summary>A called horse is on its way: once it stands by its owner it nickers.</summary>
    private void Comes(EntityId id, Horse horse)
    {
        if (_now > horse.ComesUntil) horse.ComesTo = EntityId.None;
        else if (metres(id, horse.ComesTo) is not { } far) return;
        else if (far > Beside) horse.BesideSince = _now;
        else if (_now - horse.BesideSince >= BesideFor && HasVoice(id, horse))
        {
            horse.ComesTo = EntityId.None;
            Nicker(id, after: 0, apart: 4);
        }
    }

    /// <summary>A player blew the War Horn. That calls nobody, so nobody answers it.</summary>
    internal void Blown(EntityId player)
    {
        if (player.IsNone) return;
        if (_blown.TryGetValue(player, out var last) && _now - last < AnswerAfterHorn) return;  // one horn at a time
        _blown[player] = _now;
        play("war-horn-a", player, EntityId.None);
    }

    /// <summary>At once, whatever its voice is doing: this is its body.</summary>
    internal void Heard(Call call, EntityId horse)
    {
        if (!horse.IsNone) Play(call, horse, horse);
    }

    private void Called(HorseMoment m)
    {
        if (m.Owner.IsNone) return;
        Answered(m.Owner);
        if (!m.Rider.IsNone) return;  // it carries somebody, so it isn't coming
        _called[m.Owner] = _now;
        if (!m.Horse.IsNone) Answers(m, after: 0);  // else when it appears
    }

    /// <summary>The horse answers its owner's last call, not into their horn if that still sounds, and comes.</summary>
    private void Answers(HorseMoment m, double after)
    {
        var due = Math.Max(_now + after, _called[m.Owner] + AnswerAfterCall);
        if (_blown.TryGetValue(m.Owner, out var horn)) due = Math.Max(due, horn + AnswerAfterHorn);
        After(due - _now, Call.Answers, m.Horse, m.Horse, m.Owner);
        var horse = Of(m.Horse);
        (horse.ComesTo, horse.ComesUntil, horse.BesideSince) = (m.Owner, _now + CallLasts, double.NaN);
    }

    /// <summary>Nothing more is due for the owner's last call.</summary>
    private void Answered(EntityId owner)
    {
        _called.Remove(owner);
        _later.RemoveAll(l => l.Owner == owner && l.Call == Call.Answers);
    }

    private void Arrived(HorseMoment m)
    {
        if (m.Horse.IsNone) return;
        if (_called.TryGetValue(m.Owner, out var at) && _now - at <= CallLasts)
        {
            // Not in the very step its body appears: the other players' games do not have it yet.
            _later.RemoveAll(l => l.Owner == m.Owner && l.Call == Call.Answers);
            Answers(m, after: 0.3);
            return;
        }
        Nicker(m.Horse, after: 0.3, apart: 20);  // a catch-up beside its owner
    }

    // Getting on and off, moment by moment. Any of them may be missing (a climb cut short), so none waits for another.
    private void Climbing(HorseMoment m, MountSide side, double secondsToStirrup) => ComesNoMore(m);

    /// <summary>Its owner is at its side already: the nicker when somebody sits is its answer.</summary>
    private void ComesNoMore(HorseMoment m)
    {
        Answered(m.Owner);
        Of(m.Horse).ComesTo = EntityId.None;
    }

    /// <summary>A step of the walk to the stirrup: the rider's pose is silent, the game's own footsteps do not play in it.</summary>
    private void Stepped(HorseMoment m) => play("boots", m.Rider, m.Horse);

    private void InStirrup(HorseMoment m, MountSide side)
    {
        Play(Call.Stirrup, m.Horse, m.Horse);
        Play(Call.Shifts, m.Horse, m.Horse);
    }

    private void LeavingSeat(HorseMoment m, MountSide side) => Play(Call.Shifts, m.Horse, m.Horse);

    private void FeetDown(HorseMoment m)
    {
        Play(Call.Dismounted, m.Rider, m.Horse);
        Nicker(m.Horse, after: 1.4, apart: 4);  // unless it blows
    }

    /// <summary>Everybody near hears them land; the horse has said all it wants to.</summary>
    private void Thrown(HorseMoment m) => play("rider-thud", m.Rider, m.Horse);

    private void Mounted(HorseMoment m)
    {
        if (m.Horse.IsNone) return;
        ComesNoMore(m);
        Play(Call.Mounted, m.Horse, m.Horse);
        Nicker(m.Horse, after: 0.7, apart: 4);
    }

    private void Dismounted(HorseMoment m)
    {
        if (m.Horse.IsNone) return;
        // The ride is over whatever the gait was: no change of gait tells of it.
        var horse = Of(m.Horse);
        EndGallop(horse);
        CatchBreath(m.Horse, horse);
    }

    private void Revived(HorseMoment m)
    {
        if (m.Horse.IsNone) return;
        // It stands up in a new body, so it has just "arrived": this nicker takes the place of that greeting.
        ComesNoMore(m);
        _later.RemoveAll(l => l.Horse == m.Horse && l.Call == Call.Greets);
        Nicker(m.Horse, after: StandsAgainAfter, apart: 0);
    }

    private void Gone(HorseMoment m)
    {
        if (m.Horse.IsNone) return;
        _horses.Remove(m.Horse);
        _later.RemoveAll(l => l.Horse == m.Horse);  // the horn is the player's, and goes on
    }

    private void GaitChanged(HorseMoment m, HorseGait from, HorseGait to)
    {
        if (m.Horse.IsNone) return;
        var horse = Of(m.Horse);
        horse.Airborne = to == HorseGait.Airborne;
        if (from == HorseGait.Gallop) EndGallop(horse);
        if (to == HorseGait.Gallop)
        {
            if (_now - horse.GallopEnded > RestedAfter) horse.Galloped = 0;
            horse.GallopSince = _now;
            _later.RemoveAll(l => l.Horse == m.Horse && l.Call is Call.Blows or Call.Snorts);  // off again before it got its breath
        }
        if (to is HorseGait.Standing or HorseGait.Walk or HorseGait.Backing) CatchBreath(m.Horse, horse);
    }

    /// <summary>At a gallop, or on its wings, with little breath left.</summary>
    private void Labours(EntityId id, Horse horse)
    {
        if (_now - horse.Blew < LabouredEvery || horse.Sounds > _now) return;
        horse.Blew = _now;
        horse.Sounds = _now + VoiceOf(id).SecondsOf(Call.Blows);
        Play(Call.Blows, id, id);
    }

    private void EndGallop(Horse horse)
    {
        if (double.IsNaN(horse.GallopSince)) return;
        horse.Galloped += _now - horse.GallopSince;
        horse.GallopSince = double.NaN;
        horse.GallopEnded = _now;
    }

    /// <summary>It has pulled up: after a long gallop it blows, twice, and snorts.</summary>
    private void CatchBreath(EntityId id, Horse horse)
    {
        if (WindOf(id) is { } wind ? horse.Galloped > 0 && wind.Winded : horse.Galloped >= WindedAfter && _now - horse.GallopEnded <= RestedAfter)
        {
            After(0.2, Call.Blows, id, id);
            After(1.25, Call.Blows, id, id);
            After(2.5, Call.Snorts, id, id);
        }
        horse.Galloped = 0;
    }

    /// <summary>A pegasus flew into something: the thud and its hooves, and once it has its breath back it blows.</summary>
    private void Crashed(HorseMoment m, float speed, bool shows)
    {
        if (shows || m.Horse.IsNone) return;
        Play(Call.Tramples, m.Horse, m.Horse);
        Play(Call.Lands, m.Horse, m.Horse);
        After(0.8, Call.Snorts, m.Horse, m.Horse);
    }

    private void BlowLanded(HorseMoment m, HorseBlow blow, EntityId target, float speed)
    {
        var struck = target.IsNone ? m.Horse : target;
        if (struck.IsNone) return;
        if (_struck.TryGetValue(struck, out var last) && _now - last < 0.25) return;  // one body, one thud
        if (_struck.Count >= 64) _struck.Clear();
        _struck[struck] = _now;
        Play(blow == HorseBlow.Trample ? Call.Tramples : Call.Hits, struck, m.Horse);
    }

    /// <summary>A nicker, if its last one is long enough ago by then and it says nothing else.</summary>
    private void Nicker(EntityId horse, double after, double apart)
    {
        if (!horse.IsNone) _later.Add(new Later(_now + after, Call.Greets, horse, horse, EntityId.None, apart));
    }

    private Horse Of(EntityId id)
    {
        if (!_horses.TryGetValue(id, out var horse)) _horses[id] = horse = new Horse();
        return horse;
    }

    private void After(double seconds, Call call, EntityId on, EntityId horse, EntityId owner = default) =>
        _later.Add(new Later(_now + seconds, call, on, horse, owner, 0));
}
