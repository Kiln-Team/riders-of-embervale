// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>What her flight has to know of one clip in the air.</summary>
/// <param name="Name">Its name in the animator's file.</param>
/// <param name="Look">What it is of the looks under a rider's hand; null: another one, a start or a landing.</param>
/// <param name="Opens">Seconds into it at which her wings press, or take her weight as they open.</param>
/// <param name="Hard">How hard her strokes are in it, 0 to 1.</param>
/// <param name="Fire">Under a rider she holds her fire back in it, or burns. Not for one without: nobody aims there, and nothing has to be out of their eyes.</param>
internal sealed record OwnAirClip(string Name, OwnLook? Look, double Seconds, bool Loops, IReadOnlyList<double> Pushes, double Opens, double Hard, bool Fire)
{
    /// <summary>Seconds into it from which her wings are drawn in, and at which they shut altogether. Null: they don't.</summary>
    internal double? Draws { get; init; } = Look switch { OwnLook.Dive or OwnLook.Fold or OwnLook.Plunge => 0, OwnLook.Tuck => OwnNumbers.TuckedFrom, _ => null };
    internal double? Folds { get; init; } = Look == OwnLook.Fold ? 0 : null;
    /// <summary>One nobody rides flies in it, or one that is being tamed.</summary>
    internal bool Wild { get; init; }

    /// <summary>Her wings are drawn in, so long after it began.</summary>
    internal bool Closed(double at) => at >= Draws;

    /// <summary>One of its strokes is at its hardest in a step of so many seconds that ends <paramref name="at"/> seconds after it began.</summary>
    internal bool Strokes(double at, double seconds)
    {
        // By number: this is asked at every picture, and a list behind an interface makes something new each time one goes through it.
        for (var i = 0; i < Pushes.Count; i++)
            if (Passed(Pushes[i], at, seconds)) return true;
        return false;
    }

    internal bool Passed(double moment, double at, double seconds) => (Loops ? (at - moment) % Seconds : at - moment) is var since && since >= 0 && since < seconds;
}

/// <summary>Her clips in the air, by their names, and by the states of her graph that show them.</summary>
internal static class OwnAirClips
{
    private const string Ride = "ride_", Burn = "burn_", Hold = "hold_";
    /// <summary>What the graph calls the same clip when it is come to in another way; those of the second row go on in it where the clip before was (art/dragon/game.py).</summary>
    private static readonly string[] s_ways = ["_high", "_again", "_hard"], s_on = ["_on", "_go", "_off", "_full"];

    /// <summary>
    /// The clips of one without a rider of her own (art/dragon/CLIPS.md), and what each is of the looks above, as far as the air goes. On her way into a dive she is open until her wings come in, and out of it they catch her so many
    /// seconds after the clip began: both measured on the clips, from tip to tip.
    /// </summary>
    private static readonly (string Name, OwnLook? Look, double? Draws, double? Folds, double? Opens)[] s_wild =
    [
        .. Like(OwnLook.Glide, "glide", "roar_air", "hit_air", "fire", "fire_in", "fire_out"), .. Like(OwnLook.Beat, "beat", "beat_in", "beat_out", "easier", "roar_short"),
        .. Like(OwnLook.Drive, "launch", "harder", "rise", "roll_left", "roll_right"), .. Like(OwnLook.Race, "surge"), .. Like(OwnLook.Brake, "stop"),
        .. Like(OwnLook.Hover, "hover", "hover_in", "hover_out", "hover_fire", "hover_fire_in", "hover_fire_out"),
        .. Like(OwnLook.Dive, "dive", "dive_fire", "dive_fire_in", "dive_fire_out", "strike"), .. Like(OwnLook.Plunge, "plunge", "plunge_fire", "plunge_fire_in", "plunge_fire_out"),
        ("dive_in_right", null, 2.8, null, null), ("plunge_in_right", null, 2.6, 3.9, null),
        ("pull_out", null, null, null, 1.3), ("pull_out_fire", null, null, null, 1.3), ("plunge_out", null, null, null, 1.15), ("plunge_out_fire", null, null, null, 1.15),
    ];
    private static IEnumerable<(string, OwnLook?, double?, double?, double?)> Like(OwnLook look, params string[] names) => names.Select(name => (name, (OwnLook?)look, (double?)null, (double?)null, (double?)null));

    private static readonly Dictionary<string, OwnAirClip> s_clips = [];
    private static readonly FrozenDictionary<uint, (OwnAirClip Clip, bool GoesOn)> s_states;

    static OwnAirClips()
    {
        foreach (var look in Enum.GetValues<OwnLook>())
        {
            var name = OwnClipSet.NameOf(look);
            Add(name, look);
            Add(name + "_low", look);
            Add(Burn + name[Ride.Length..], look);
        }
        foreach (var name in new[] { "ride_soar_left", "ride_soar_right" }) Add(name, OwnLook.Glide);
        foreach (var name in new[] { "ride_rise_up", "rise_up", "land", "land_beat" }) Add(name, null);
        foreach (var (name, look, draws, folds, opens) in s_wild)
        {
            Add(name, look);
            var clip = s_clips[name];
            s_clips[name] = clip with { Wild = true, Draws = draws ?? clip.Draws, Folds = folds ?? clip.Folds, Opens = opens ?? clip.Opens };
        }

        var states = new Dictionary<uint, (OwnAirClip, bool)>();
        foreach (var (name, clip) in s_clips)
        {
            State(name, clip, false);
            foreach (var way in s_ways) State(name + way, clip, false);
            foreach (var way in s_on) State(name + way, clip, true);
            if (!clip.Fire) continue;
            var held = Hold + name[Burn.Length..];
            State(held, clip, true);
            foreach (var way in s_on) State(held + way, clip, true);
        }
        s_states = states.ToFrozenDictionary();

        void State(string name, OwnAirClip clip, bool goesOn) => states.TryAdd(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, name)), (clip, goesOn));
        static void Add(string name, OwnLook? look)
        {
            if (DragonTables.Of(name) is { } row) s_clips[name] = new(name, look, row.Seconds, row.Loops, row.Pushes, row.Presses?.From ?? (row.Pushes.Count > 0 ? row.Pushes[0] : 0.3), HardOf(look), name.StartsWith(Burn, StringComparison.Ordinal));
        }
    }

    private static double HardOf(OwnLook? look) => look switch
    {
        OwnLook.Beat => 0.55, OwnLook.Hover => 0.75, OwnLook.Drive => 0.8, OwnLook.Brake => 0.85, OwnLook.Flap => 0.9, OwnLook.Race or OwnLook.Surge or OwnLook.Tip => 1, OwnLook.Bump => 0.4, _ => 0.8,
    };

    /// <summary>By its name; null: she doesn't fly in it.</summary>
    internal static OwnAirClip? Of(string name) => s_clips.GetValueOrDefault(name);
    /// <summary>By what her graph shows; and whether that goes on where the clip before was.</summary>
    internal static (OwnAirClip Clip, bool GoesOn)? Shown(uint state) => s_states.TryGetValue(state, out var it) ? it : null;
    internal static IEnumerable<OwnAirClip> All => s_clips.Values;
}

/// <summary>
/// What a dragon's flight is in one moment: the only numbers that anything one sees, hears or feels of it goes by. The server takes them from her way (<see cref="OwnWay"/>), a player's screen from what it draws.
/// </summary>
/// <param name="Clip">Null: she isn't in the air.</param>
/// <param name="At">Seconds since it began.</param>
/// <param name="Speed">Metres a second along her way.</param>
/// <param name="Path">Degrees her way goes up.</param>
/// <param name="Bank">Degrees she leans to the right.</param>
/// <param name="Load">What her wings hold, in g: 1 as she glides straight on.</param>
/// <param name="Height">Metres over the ground, or the water; a screen doesn't know it.</param>
internal readonly record struct OwnFlown(OwnAirClip? Clip, double At, double Speed, double Path, double Bank, double Load, double Height = double.PositiveInfinity);

/// <summary>
/// The moments of her flight, in one place for the air, the sounds, the view, her body and her rider (the list is the end of out/dragon/OWN-FEEL.md). Twenty tons: what goes on builds up slowly and fades slowly, and nothing is
/// switched; and what comes once comes seldom. Nothing of the game.
/// </summary>
internal sealed class OwnMoments
{
    // ---- from which number each begins, and at which there is all of it
    /// <summary>Metres a second: the deep wind, the roar on top of it, and what rushes past.</summary>
    internal static readonly (double From, double Full) Winds = (6, 50), Roars = (42, 68), Rushes = (28, 58);
    /// <summary>g, and metres a second below which the air has no part in it: vapour off her wings in a hard turn or a pull-out; and the skin of her wings, which strains.</summary>
    internal static readonly (double From, double Full) Pours = (1.9, 4.2), Strained = (2, 5.5), Thick = (16, 30);
    /// <summary>Metres a second with her wings drawn in: the cone round her shoulders.</summary>
    internal static readonly (double From, double Full) Cones = (46, 66);
    /// <summary>The fastest she was in a dive, and the metres it went down: from both comes how hard she opens out of it. The speed counts for so much of it. Less than <see cref="OpensLeast"/> of it is no pull-out.</summary>
    internal static readonly (double From, double Full) OpensFast = (36, 64), OpensDeep = (20, 120);
    internal const double OpensBySpeed = 0.6, OpensLeast = 0.15;
    /// <summary>Degrees her way goes up in a climb, and those under which it is over: its top. How hard that is comes in halves from the metres she gained and from the steepest it was; less than <see cref="TopsLeast"/> of it is none,
    /// and none if it takes her longer than so many seconds from the first number down to the second.</summary>
    internal const double TopsFrom = 25, TopsUnder = 10, TopsWithin = 4, TopsLeast = 0.15;
    internal static readonly (double From, double Full) TopsHigh = (15, 80), TopsSteep = (30, 65), Climbing = (18, 50);
    /// <summary>Metres over the ground, from where on the ground feels her and where all of it does; and from which speed.</summary>
    internal static readonly (double From, double Full) Lows = (26, 9), LowFast = (10, 24);
    /// <summary>What her fire leaves of all that is between her rider's eye and what they aim at.</summary>
    internal const double AimLeaves = 1 / 3.0;

    // ---- what goes on, 0 to 1
    /// <summary>The deep wind and the roar; how far the air is sucked away before the first stroke of a boost.</summary>
    internal double Wind { get; private set; }
    internal double Roar { get; private set; }
    internal double Gasp { get; private set; }
    /// <summary>What rushes past her rider.</summary>
    internal double Rush { get; private set; }
    /// <summary>Vapour off the upper side of her wings, and thick lines off their tips.</summary>
    internal double Pour { get; private set; }
    /// <summary>The cone of a dive.</summary>
    internal double Cone { get; private set; }
    /// <summary>The skin of her wings strains.</summary>
    internal double Strain { get; private set; }
    /// <summary>She works her way up.</summary>
    internal double Climbs { get; private set; }
    /// <summary>She goes low over the ground, or the water.</summary>
    internal double Low { get; private set; }
    /// <summary>What her fire leaves of <see cref="Rush"/>, <see cref="Pour"/> and <see cref="Cone"/>; it is in them already.</summary>
    internal double Clear { get; private set; } = 1;

    // ---- what comes once: not 0 in the step in which it does
    /// <summary>A stroke of her wings is at its hardest: how hard, 0 to 1.</summary>
    internal double Stroke { get; private set; }
    /// <summary>The first stroke of a boost begins to press.</summary>
    internal bool Boost { get; private set; }
    /// <summary>She tips over and draws her wings in; and she shuts them altogether.</summary>
    internal bool Tucks { get; private set; }
    internal bool Shuts { get; private set; }
    /// <summary>Her wings slam open out of a dive: how hard, from how fast and how deep it was, 0 to 1.</summary>
    internal double Opens { get; private set; }
    /// <summary>The top of a climb: how hard, from how high and how steep it was, 0 to 1. She levels out there, or tips over into a dive.</summary>
    internal double Tops { get; private set; }

    private OwnAirClip? _clip;
    private bool _closed;
    private double _deep, _fastest;
    private double? _due;
    // The climb she is in, or has just come out of: its metres and its steepest, and the seconds since it was steep.
    private bool _climbed;
    private double _gained, _steepest, _levels;

    /// <summary>One step of the server, or one picture of a screen.</summary>
    internal void Step(double seconds, in OwnFlown now)
    {
        var (clip, was, wasClosed) = (now.Clip, _clip, _closed);
        _clip = clip;
        _closed = clip?.Closed(now.At) == true;
        Stroke = clip?.Strokes(now.At, seconds) == true ? clip.Hard : 0;
        Boost = clip?.Look == OwnLook.Surge && clip.Passed(clip.Opens, now.At, seconds);
        Tucks = _closed && !wasClosed && _due is null;
        Shuts = clip?.Look == OwnLook.Fold ? was?.Look != OwnLook.Fold : clip?.Folds is { } folds && clip.Passed(folds, now.At, seconds);
        Opening(seconds, now, wasClosed);
        Topping(seconds, now);
        if (seconds <= 0) return;

        var flies = clip is not null;
        var clear = clip?.Fire == true ? AimLeaves : 1;
        Clear = Eases(Clear, clear, seconds, 0.4, 0.25);
        Wind = Eases(Wind, flies ? Math.Pow(Share(now.Speed, Winds), 0.9) : 0, seconds, 0.5, 1.2);
        Roar = Eases(Roar, flies ? Smooth(now.Speed, Roars) : 0, seconds, 0.6, 1.5);
        Gasp = Eases(Gasp, clip?.Look == OwnLook.Surge && now.At < clip.Opens ? 1 : 0, seconds, 0.12, 0.1);
        Rush = Eases(Rush, (flies ? Share(now.Speed, Rushes) : 0) * clear, seconds, 0.5, 1.1);
        Pour = Eases(Pour, (flies && !_closed ? Smooth(now.Load, Pours) * Smooth(now.Speed, Thick) : 0) * clear, seconds, 0.35, 1.1);
        Cone = Eases(Cone, (_closed ? Smooth(now.Speed, Cones) : 0) * clear, seconds, 0.7, 0.9);
        Strain = Eases(Strain, flies && !_closed ? Smooth(now.Load, Strained) * Smooth(now.Speed, Thick) : 0, seconds, 0.25, 0.8);
        Climbs = Eases(Climbs, flies && !_closed ? Smooth(now.Path, Climbing) : 0, seconds, 1.2, 1);
        Low = Eases(Low, flies ? Smooth(now.Height, Lows) * Smooth(now.Speed, LowFast) : 0, seconds, 0.4, 0.8);
    }

    /// <summary>How deep and fast the dive is; and once her wings open, how hard that is.</summary>
    private void Opening(double seconds, in OwnFlown now, bool wasClosed)
    {
        Opens = 0;
        if (now.Clip is not { } clip)
        {
            (_due, _deep, _fastest) = (null, 0, 0);
            return;
        }
        if (_closed)
        {
            // Shut again before they had caught her: it is one dive.
            _due = null;
            _deep += Math.Max(0, -now.Speed * Math.Sin(now.Path * Math.PI / 180)) * seconds;
            _fastest = Math.Max(_fastest, now.Speed);
            return;
        }
        if (wasClosed) _due = Math.Max(0, clip.Opens - now.At);
        else if (_due is { } left) _due = left - seconds;
        if (_due is not <= 0) return;
        var hard = OpensBySpeed * Smooth(_fastest, OpensFast) + (1 - OpensBySpeed) * Smooth(_deep, OpensDeep);
        (_due, _deep, _fastest, Opens) = (null, 0, 0, hard < OpensLeast ? 0 : hard);
    }

    private void Topping(double seconds, in OwnFlown now)
    {
        Tops = 0;
        if (now.Clip is not null && !_closed && now.Path > TopsFrom)
        {
            if (!_climbed) (_climbed, _gained, _steepest) = (true, 0, 0);
            (_steepest, _levels) = (Math.Max(_steepest, now.Path), 0);
        }
        if (!_climbed) return;
        _gained += Math.Max(0, now.Speed * Math.Sin(now.Path * Math.PI / 180)) * seconds;
        if (now.Clip is null || (_levels += seconds) > TopsWithin) _climbed = false;
        else if (_closed || now.Path < TopsUnder)
        {
            _climbed = false;
            var hard = (Smooth(_gained, TopsHigh) + Smooth(_steepest, TopsSteep)) / 2;
            Tops = hard < TopsLeast ? 0 : hard;
        }
    }

    private static double Eases(double at, double to, double seconds, double rises, double falls) => at + (to - at) * (1 - Math.Exp(-seconds / (to > at ? rises : falls)));
    private static double Share(double at, (double From, double Full) of) => Math.Clamp((at - of.From) / (of.Full - of.From), 0, 1);
    private static double Smooth(double at, (double From, double Full) of) => double.IsNaN(at) ? 0 : Wings.Smooth(Share(at, of));
}
