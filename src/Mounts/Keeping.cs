// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What an animal is called where the game and the saves speak of it. None of these names may ever change: worlds have them.</summary>
internal sealed class Kinds
{
    private readonly string _first, _tame, _wild;

    /// <summary>Every kind of pet of it begins with this ("horse-bay").</summary>
    internal string PetPrefix { get; }
    /// <summary>What Kiln.Pets calls it. No player reads this.</summary>
    internal string Title { get; }
    /// <summary>One that follows stands this far from its owner, and runs from so far on: metres, from the middle of its body.</summary>
    internal double Follows { get; }
    internal double Runs { get; }

    internal Kinds(MountPart mount, string firstCoat)
    {
        var creature = mount["creature"];
        (_first, _tame, _wild) = (firstCoat, creature.Text("tame"), creature.Text("wild"));
        (PetPrefix, Title) = (creature.Text("pet"), creature.Text("title"));
        (Follows, Runs) = (creature.Number("follows"), creature.Number("runs"));
    }

    /// <summary>The creature block (blocks/creatures.json) of a coat: that of its first coat has the animal's own name.</summary>
    internal string Tame(string coat) => coat == _first ? _tame : $"{_tame}-{coat}";
    /// <summary>The same for the wild one (blocks/wild.json).</summary>
    internal string Wild(string coat) => coat == _first ? _wild : $"{_wild}-{coat}";
}

/// <summary>What an animal does with armour. Which there is of what: <see cref="HorseArmors"/>.</summary>
/// <param name="Needed">With nothing on it is weaker than others are. Never one that has a list of its own.</param>
/// <param name="Made">What there is a model of on every one of its coats ("models/looks/COAT-ARMOR"): only that fits it. Empty for horse and pegasus, whose list art/tools/join_armours.py makes
/// (<see cref="HorseModels"/>).</param>
/// <param name="Shallow">Armour sets shallow enough that the animal can lie down in them without deep clipping into the ground (ART-HANDOVER.md).</param>
/// <param name="DeepLowDrink">Armour sets that clip deeply into the ground during ground-level <c>drink_low*</c> clips (ART-HANDOVER.md).</param>
internal sealed record Armour(bool Needed, IReadOnlyList<string> Made, IReadOnlyList<string> Shallow, IReadOnlyList<string> DeepLowDrink)
{
    internal bool IsShallow(string? armor) => string.IsNullOrEmpty(armor) || Shallow.Contains(armor);
    internal bool BlocksLowDrink(string? armor) => !string.IsNullOrEmpty(armor) && DeepLowDrink.Contains(armor);

    /// <summary>Whether <paramref name="mount"/> can lie down while visually wearing <paramref name="armor"/> (bare or a shallow set).</summary>
    internal static bool CanLieDownIn(Mount? mount, string? armor) =>
        string.IsNullOrEmpty(armor) || mount?.Armour?.IsShallow(armor) == true;

    /// <summary>Whether <paramref name="mount"/> can play <c>drink_low*</c> in <paramref name="armor"/> without clipping deeply into the ground.</summary>
    internal static bool CanDrinkLowIn(Mount? mount, string? armor) =>
        string.IsNullOrEmpty(armor) || mount?.Armour?.BlocksLowDrink(armor) != true;

    internal static Armour Of(MountPart part)
    {
        var made = part.Has("made") ? part.Words("made") : [];
        if (made.FirstOrDefault(key => HorseArmors.Find(key) is null) is { } unknown) throw part.Wrong("made", $"names no armor: {unknown}");
        if (made.Distinct().Count() != made.Length) throw part.Wrong("made", "names one twice");
        var shallow = part.Has("shallow") ? part.Words("shallow") : [];
        if (shallow.FirstOrDefault(key => HorseArmors.Find(key) is null) is { } unknownShallow) throw part.Wrong("shallow", $"names no armor: {unknownShallow}");
        if (shallow.Distinct().Count() != shallow.Length) throw part.Wrong("shallow", "names one twice");
        var deepLowDrink = part.Has("deep_low_drink") ? part.Words("deep_low_drink") : [];
        if (deepLowDrink.FirstOrDefault(key => HorseArmors.Find(key) is null) is { } unknownLow) throw part.Wrong("deep_low_drink", $"names no armor: {unknownLow}");
        if (deepLowDrink.Distinct().Count() != deepLowDrink.Length) throw part.Wrong("deep_low_drink", "names one twice");
        // Most of an animal's file is the horse's, and a horse without armour is weaker. One that says what is made for it wears that and is as strong as ever without.
        return new(part.Flag("needed", false) && !part.Has("made"), made, shallow, deepLowDrink);
    }
}

/// <summary>One clip played in order before lying down on a bed at home (e.g. circling and kneading).</summary>
/// <param name="NoCut">True when cutting out of the middle would twist the bones (e.g. an in-place 360° turn); must finish before leaving in view.</param>
internal readonly record struct PreLieStep(string Clip, int MinLoops, int MaxLoops, bool NoCut = false);

/// <summary>One small optional clip played occasionally while awake in <c>bed_rest</c>.</summary>
internal readonly record struct RestActStep(string Clip, double MinEvery, double MaxEvery);

/// <summary>
/// Per-animal geometry and clip table for life at home and ground-level drinking (<c>parts.home</c> in <c>mounts/*.json</c>, from ART-HANDOVER.md).
/// Animals without certain clips (such as <c>nap*</c> or <c>bed_flat*</c>) simply omit them from <see cref="Clips"/>.
/// </summary>
internal sealed class HomeSpecs
{
    private readonly Dictionary<string, double> _clips;
    private readonly Dictionary<string, string> _aliases;
    private readonly Dictionary<string, uint> _wired;

    /// <summary>Metres behind a Straw Bed's middle along its axis where the animal's origin stands/lies so its sleeping muzzle stays on the bed.</summary>
    internal double BedBack { get; }
    /// <summary>Folded wings or a long tail can also need the space of the wide bed.</summary>
    internal bool WideBed { get; }
    /// <summary>Metres from a Water Trough's middle when drinking.</summary>
    internal double DrinkStand { get; }
    /// <summary>Metres from a Feed Trough's middle when eating.</summary>
    internal double EatStand { get; }
    /// <summary>Metres from ground-level water when playing <c>drink_low*</c>.</summary>
    internal double DrinkLowStand { get; }
    /// <summary>Optional existing clip name (e.g. <c>sit_watch</c>) used when armor is too deep to lie down and this animal has no <c>nap</c>.</summary>
    internal string? DeepRestFallback { get; }
    internal IReadOnlyDictionary<string, double> Clips => _clips;
    /// <summary>Care clip names wired to existing animation graph states rather than cooked twice (e.g. bed_down -> lie_down).</summary>
    internal IReadOnlyDictionary<string, string> Aliases => _aliases;
    /// <summary>Optional ordered clips played before lying down at home (empty for animals without a pre-lie ritual).</summary>
    internal IReadOnlyList<PreLieStep> BeforeLie { get; }
    /// <summary>Optional lie-down clip played after <see cref="BeforeLie"/> instead of <c>bed_down</c> (which starts from <c>idle</c>).</summary>
    internal string? BeforeLieDown { get; }
    /// <summary>Optional small clips played occasionally while awake in <c>bed_rest</c> (empty when none).</summary>
    internal IReadOnlyList<RestActStep> WhileResting { get; }

    internal HomeSpecs(MountPart part)
    {
        WideBed = part.Flag("wide_bed", false);
        BedBack = part.Number("bed_back", 0);
        if (BedBack < 0) throw part.Wrong("bed_back", "cannot be negative");
        DrinkStand = part.Number("drink_stand", HomeLife.TroughStandDistance);
        if (DrinkStand <= 0) throw part.Wrong("drink_stand", "must be positive");
        EatStand = part.Number("eat_stand", HomeLife.TroughStandDistance);
        if (EatStand <= 0) throw part.Wrong("eat_stand", "must be positive");
        DrinkLowStand = part.Number("drink_low_stand", 1.28);
        if (DrinkLowStand <= 0) throw part.Wrong("drink_low_stand", "must be positive");
        DeepRestFallback = part.Has("deep_rest_fallback") ? part.Text("deep_rest_fallback") : null;

        _clips = new(StringComparer.Ordinal);
        if (part.Find("clips") is { } clips)
        {
            foreach (var name in clips.Names.Where(clips.Has))
            {
                if (string.IsNullOrWhiteSpace(name)) throw part.Wrong("clips", "has an empty clip name");
                var sec = clips.Number(name);
                if (sec <= 0) throw clips.Wrong(name, "must be positive");
                _clips[name] = sec;
            }
        }

        _aliases = new(StringComparer.Ordinal);
        if (part.Find("aliases") is { } aliases)
        {
            foreach (var name in aliases.Names.Where(aliases.Has))
            {
                if (!_clips.ContainsKey(name)) throw aliases.Wrong(name, $"aliases clip '{name}' not listed in clips");
                _aliases[name] = aliases.Text(name);
                if (string.IsNullOrWhiteSpace(_aliases[name])) throw aliases.Wrong(name, "needs a state name");
            }
        }

        _wired = new(StringComparer.Ordinal);
        if (part.Has("wired"))
        {
            foreach (var name in part.Words("wired"))
            {
                if (!_clips.ContainsKey(name)) throw part.Wrong("wired", $"names clip '{name}' not listed in clips");
                if (_wired.ContainsKey(name)) throw part.Wrong("wired", $"names '{name}' twice");
                var stateName = _aliases.TryGetValue(name, out var alias) ? alias : name;
                _wired[name] = Kiln.PlayerAnimStates.IdOf(Kiln.BlockIds.Derive(SaddlePolicy.ModId, "state", stateName));
            }
        }

        List<PreLieStep> beforeLie = [];
        if (part.Has("before_lie"))
        {
            foreach (var step in part.Each("before_lie"))
            {
                var clip = step.Text("clip");
                if (!_clips.ContainsKey(clip)) throw step.Wrong("clip", $"names clip '{clip}' not listed in clips");
                var (min, max) = step.Has("loops") ? step.Two("loops") : (1.0, 1.0);
                var lo = (int)Math.Round(min);
                var hi = (int)Math.Round(max);
                if (lo != min || hi != max || lo < 1 || hi < lo) throw step.Wrong("loops", "must be two whole numbers with 1 <= min <= max");
                // Each repetition occupies a queue slot. A call may have to wait for one whole turn.
                if (hi > 64) throw step.Wrong("loops", "cannot queue more than 64 repetitions");
                var noCut = step.Flag("no_cut", false);
                if (noCut && _clips[clip] > 4.8) throw step.Wrong("no_cut", "would block a call for more than 4.8 seconds");
                beforeLie.Add(new(clip, lo, hi, noCut));
            }
        }
        BeforeLie = beforeLie;

        BeforeLieDown = part.Has("before_lie_down") ? part.Text("before_lie_down") : null;
        if (BeforeLieDown is not null && BeforeLie.Count == 0) throw part.Wrong("before_lie_down", "requires before_lie");
        if (BeforeLieDown is { } beforeLieDown && !_clips.ContainsKey(beforeLieDown))
            throw part.Wrong("before_lie_down", $"names clip '{beforeLieDown}' not listed in clips");

        List<RestActStep> whileResting = [];
        if (part.Has("while_resting"))
        {
            foreach (var step in part.Each("while_resting"))
            {
                var clip = step.Text("clip");
                if (!_clips.ContainsKey(clip)) throw step.Wrong("clip", $"names clip '{clip}' not listed in clips");
                var (min, max) = step.Two("every");
                if (min <= 0 || max < min) throw step.Wrong("every", "must be positive seconds with min <= max");
                whileResting.Add(new(clip, min, max));
            }
        }
        WhileResting = whileResting;
    }

    internal bool HasClip(string name) => _clips.ContainsKey(name);
    internal double DurationOf(string name) => _clips.TryGetValue(name, out var sec) ? sec : 0;
    internal uint? WiredClipId(string name) => _wired.TryGetValue(name, out var id) ? id : null;
}

/// <summary>One optional solo yard clip played occasionally while strolling outdoors (e.g. rolling, shaking, scratching, stretching, basking).</summary>
internal sealed record YardSoloSpec(
    string Clip,
    string? AfterClip,
    bool BareOnly,
    IReadOnlyList<string> ExcludeArmor,
    double ClearBehind,
    double ClearAhead,
    double ClearSide,
    double LoopSeconds,
    double Weight);

/// <summary>One data-driven daytime yard meeting rule between two wandering mounts (ART-HANDOVER.md "Yard").</summary>
internal sealed record YardMeetingSpec(
    string Kind,
    IReadOnlyList<string> WithTags,
    double Ahead,
    double Side,
    double Angle,
    double SecondDelay,
    string? Clip,
    string? PartnerClip,
    string? InClip,
    string? LoopClip,
    string? OutClip,
    double LoopSeconds,
    double TrotSeconds,
    double KeepDistance,
    bool BareOnly,
    bool PartnerBareOnly,
    IReadOnlyList<string> ExcludeArmor,
    double ClearBehind,
    double ClearAhead,
    double Weight)
{
    internal bool IsLoopChain => !string.IsNullOrEmpty(LoopClip);
    internal string FirstClipName => Clip ?? InClip ?? LoopClip ?? "";
    internal string SecondClipName => PartnerClip ?? FirstClipName;
}

/// <summary>
/// Per-animal daytime yard clip, solo act, and pair meeting table (<c>parts.yard</c> in <c>mounts/*.json</c>).
/// Everything about who meets whom, distances, angles, delays, and armor exclusions lives here as data so no code
/// asks for an animal by name and any unwired clip simply never plays.
/// </summary>
internal sealed class YardSpecs
{
    private readonly HashSet<string> _tags;
    private readonly Dictionary<string, double> _clips;
    private readonly Dictionary<string, uint> _wired;

    internal IReadOnlySet<string> Tags => _tags;
    internal IReadOnlyDictionary<string, double> Clips => _clips;
    internal IReadOnlyCollection<string> Wired => _wired.Keys;
    internal IReadOnlyList<YardSoloSpec> Solo { get; }
    internal IReadOnlyList<YardMeetingSpec> Meetings { get; }
    internal bool CanGreetRoost { get; }
    internal string? NestGreetClip { get; }
    internal double NestGreetDistance { get; }
    internal IReadOnlyList<(double Size, double Metres)> NestGreetDistances { get; }
    internal double NestGreetMinSize { get; }
    internal double NestGreetDelay { get; }
    internal bool NestGreetBareOnly { get; }
    internal IReadOnlyList<string> NestGreetExcludeArmor { get; }

    internal YardSpecs(MountPart part)
    {
        _tags = new(StringComparer.Ordinal);
        if (part.Has("tags"))
        {
            foreach (var tag in part.Words("tags"))
            {
                if (string.IsNullOrWhiteSpace(tag)) throw part.Wrong("tags", "has an empty tag");
                _tags.Add(tag);
            }
        }

        _clips = new(StringComparer.Ordinal);
        if (part.Find("clips") is { } clips)
        {
            foreach (var name in clips.Names.Where(clips.Has))
            {
                if (string.IsNullOrWhiteSpace(name)) throw part.Wrong("clips", "has an empty clip name");
                var sec = clips.Number(name);
                if (sec <= 0) throw clips.Wrong(name, "must be positive");
                _clips[name] = sec;
            }
        }

        _wired = new(StringComparer.Ordinal);
        if (part.Has("wired"))
        {
            foreach (var name in part.Words("wired"))
            {
                if (!_clips.ContainsKey(name)) throw part.Wrong("wired", $"names clip '{name}' not listed in clips");
                if (_wired.ContainsKey(name)) throw part.Wrong("wired", $"names '{name}' twice");
                _wired[name] = Kiln.PlayerAnimStates.IdOf(Kiln.BlockIds.Derive(SaddlePolicy.ModId, "state", name));
            }
        }

        List<YardSoloSpec> solo = [];
        if (part.Has("solo"))
        {
            foreach (var step in part.Each("solo"))
            {
                var clip = step.Text("clip");
                if (!_clips.ContainsKey(clip)) throw step.Wrong("clip", $"names clip '{clip}' not listed in clips");
                var after = step.Has("after_clip") ? step.Text("after_clip") : null;
                if (after is not null && !_clips.ContainsKey(after)) throw step.Wrong("after_clip", $"names clip '{after}' not listed in clips");
                var bareOnly = step.Flag("bare_only", false);
                var exclude = ReadArmorList(step, "exclude_armor");
                var clearBehind = step.Number("clear_behind", 0);
                var clearAhead = step.Number("clear_ahead", 0);
                var clearSide = step.Number("clear_side", 0);
                var loopSeconds = step.Number("loop_seconds", 0);
                var weight = step.Number("weight", 1.0);
                if (clearBehind < 0) throw step.Wrong("clear_behind", "cannot be negative");
                if (clearAhead < 0) throw step.Wrong("clear_ahead", "cannot be negative");
                if (clearSide < 0) throw step.Wrong("clear_side", "cannot be negative");
                if (loopSeconds < 0) throw step.Wrong("loop_seconds", "cannot be negative");
                if (weight <= 0) throw step.Wrong("weight", "must be positive");
                solo.Add(new(clip, after, bareOnly, exclude, clearBehind, clearAhead, clearSide, loopSeconds, weight));
            }
        }
        Solo = solo;

        List<YardMeetingSpec> meetings = [];
        if (part.Has("meetings"))
        {
            foreach (var m in part.Each("meetings"))
            {
                var kind = m.Text("kind");
                if (string.IsNullOrWhiteSpace(kind)) throw m.Wrong("kind", "cannot be empty");
                var withTags = m.Words("with");
                if (withTags.Length == 0 || withTags.Any(string.IsNullOrWhiteSpace)) throw m.Wrong("with", "must list at least one partner tag");
                var ahead = m.Number("ahead", 0);
                var side = m.Number("side", 0);
                var angle = m.Number("angle", 180);
                var secondDelay = m.Number("second_delay", 0);
                var clip = m.Has("clip") ? m.Text("clip") : null;
                var partnerClip = m.Has("partner_clip") ? m.Text("partner_clip") : null;
                var inClip = m.Has("in_clip") ? m.Text("in_clip") : null;
                var loopClip = m.Has("loop_clip") ? m.Text("loop_clip") : null;
                var outClip = m.Has("out_clip") ? m.Text("out_clip") : null;
                var loopSeconds = m.Number("loop_seconds", 0);
                var trotSeconds = m.Number("trot_seconds", 0);
                var keepDistance = m.Number("keep_distance", 0);
                var bareOnly = m.Flag("bare_only", false);
                var partnerBareOnly = m.Flag("partner_bare_only", false);
                var exclude = ReadArmorList(m, "exclude_armor");
                var clearBehind = m.Number("clear_behind", 0);
                var clearAhead = m.Number("clear_ahead", 0);
                var weight = m.Number("weight", 1.0);

                if (ahead < 0) throw m.Wrong("ahead", "cannot be negative");
                if (secondDelay < 0) throw m.Wrong("second_delay", "cannot be negative");
                if (loopSeconds < 0) throw m.Wrong("loop_seconds", "cannot be negative");
                if (trotSeconds < 0) throw m.Wrong("trot_seconds", "cannot be negative");
                if (keepDistance < 0) throw m.Wrong("keep_distance", "cannot be negative");
                if (clearBehind < 0) throw m.Wrong("clear_behind", "cannot be negative");
                if (clearAhead < 0) throw m.Wrong("clear_ahead", "cannot be negative");
                if (weight <= 0) throw m.Wrong("weight", "must be positive");
                if (clip is null && loopClip is null) throw m.Wrong("clip", "needs clip or loop_clip");
                if (clip is not null && !_clips.ContainsKey(clip)) throw m.Wrong("clip", $"names clip '{clip}' not listed in clips");
                if (inClip is not null && !_clips.ContainsKey(inClip)) throw m.Wrong("in_clip", $"names clip '{inClip}' not listed in clips");
                if (loopClip is not null && !_clips.ContainsKey(loopClip)) throw m.Wrong("loop_clip", $"names clip '{loopClip}' not listed in clips");
                if (outClip is not null && !_clips.ContainsKey(outClip)) throw m.Wrong("out_clip", $"names clip '{outClip}' not listed in clips");

                meetings.Add(new(kind, withTags, ahead, side, angle, secondDelay, clip, partnerClip, inClip, loopClip, outClip,
                    loopSeconds, trotSeconds, keepDistance, bareOnly, partnerBareOnly, exclude, clearBehind, clearAhead, weight));
            }
        }
        Meetings = meetings;

        CanGreetRoost = part.Flag("can_greet_roost", false);
        NestGreetClip = part.Has("nest_greet_clip") ? part.Text("nest_greet_clip") : null;
        if (NestGreetClip is not null && !_clips.ContainsKey(NestGreetClip))
            throw part.Wrong("nest_greet_clip", $"names clip '{NestGreetClip}' not listed in clips");
        NestGreetDistance = part.Number("nest_greet_distance", 6.8);
        if (NestGreetDistance <= 0) throw part.Wrong("nest_greet_distance", "must be positive");

        List<(double Size, double Metres)> nestDistances = [];
        if (part.Has("nest_greet_distances"))
        {
            var prevSize = 0.0;
            foreach (var row in part.Rows("nest_greet_distances", 2))
            {
                if (row[0] <= prevSize) throw part.Wrong("nest_greet_distances", "sizes must be positive and strictly rising");
                if (row[1] <= 0) throw part.Wrong("nest_greet_distances", "metres must be positive");
                nestDistances.Add((row[0], row[1]));
                prevSize = row[0];
            }
            if (nestDistances.Count == 0) throw part.Wrong("nest_greet_distances", "cannot be empty");
        }
        NestGreetDistances = nestDistances;

        NestGreetMinSize = part.Number("nest_greet_min_size", 0.0);
        if (NestGreetMinSize < 0) throw part.Wrong("nest_greet_min_size", "cannot be negative");
        NestGreetDelay = part.Number("nest_greet_delay", 1.2);
        if (NestGreetDelay < 0) throw part.Wrong("nest_greet_delay", "cannot be negative");
        NestGreetBareOnly = part.Flag("nest_greet_bare_only", false);
        NestGreetExcludeArmor = ReadArmorList(part, "nest_greet_exclude_armor");
    }

    private static string[] ReadArmorList(MountPart part, string name)
    {
        if (!part.Has(name)) return [];
        var list = part.Words(name);
        if (list.FirstOrDefault(key => HorseArmors.Find(key) is null) is { } unknown)
            throw part.Wrong(name, $"names no armor: {unknown}");
        if (list.Distinct().Count() != list.Length)
            throw part.Wrong(name, "names one twice");
        return list;
    }

    internal bool HasTag(string tag) => _tags.Contains(tag);
    internal bool MatchesAnyTag(IReadOnlyList<string> wanted) => wanted.Any(_tags.Contains);
    internal bool HasClip(string name) => _clips.ContainsKey(name);
    internal double DurationOf(string name) => _clips.TryGetValue(name, out var sec) ? sec : 0;
    internal uint? WiredClipId(string name) => _wired.TryGetValue(name, out var id) ? id : null;

    internal bool CanGreetRoostAt(double roostSize, string? shownArmor) =>
        CanGreetRoost && roostSize >= NestGreetMinSize && ArmorAllows(shownArmor, NestGreetBareOnly, NestGreetExcludeArmor);

    internal double NestGreetDistanceAt(double roostSize)
    {
        if (NestGreetDistances.Count == 0) return NestGreetDistance * Math.Max(roostSize, 0.1);
        if (roostSize <= NestGreetDistances[0].Size) return NestGreetDistances[0].Metres;
        for (var i = 1; i < NestGreetDistances.Count; i++)
        {
            var (s0, d0) = NestGreetDistances[i - 1];
            var (s1, d1) = NestGreetDistances[i];
            if (roostSize <= s1)
                return d0 + (d1 - d0) * ((roostSize - s0) / (s1 - s0));
        }
        return NestGreetDistances[^1].Metres;
    }

    internal static bool ArmorAllows(string? shownArmor, bool bareOnly, IReadOnlyList<string> excludeArmor) =>
        string.IsNullOrEmpty(shownArmor) || (!bareOnly && !excludeArmor.Contains(shownArmor));
}

/// <summary>How much the best and the poorest of a kind differ from the average one, which is 1. The clips set the first and the fifth: a gait can't be faster than its clip allows, and in a
/// sharper turn than theirs the feet slide.</summary>
internal sealed class GiftRanges
{
    /// <summary>Of its canter, its gallop and how fast it swims.</summary>
    internal (double Least, double Most) Speed { get; }
    /// <summary>How long it runs, and how fast its breath comes back.</summary>
    internal (double Least, double Most) Stamina { get; }
    internal (double Least, double Most) Recovery { get; }
    internal (double Least, double Most) Jump { get; }
    internal (double Least, double Most) Turning { get; }
    internal (double Least, double Most) Health { get; }
    internal (double Least, double Most) Strength { get; }
    /// <summary>The same for one with wings in the air. Null: its gifts change nothing up there.</summary>
    internal AirRanges? Air { get; }

    internal GiftRanges(MountPart mount)
    {
        var gifts = mount["gifts"];
        (Speed, Stamina, Recovery, Jump) = (Range("speed"), Range("stamina"), Range("recovery"), Range("jump"));
        (Turning, Health, Strength) = (Range("turning"), Range("health"), Range("strength"));
        Air = gifts.Find("air") is { } air ? new(air) : null;

        (double, double) Range(string name) => Of(gifts, name);
    }

    internal static (double Least, double Most) Of(MountPart gifts, string name)
    {
        var (least, most) = gifts.Two(name);
        return least is > 0 and <= 1 && most >= 1 ? (least, most) : throw gifts.Wrong(name, "has to go from something up to 1 to something from 1 on");
    }
}
