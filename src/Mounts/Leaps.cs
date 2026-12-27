// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>A look that the body shows while a part of its leap goes on.</summary>
/// <param name="Clip">Its name in the animal's graph.</param>
/// <param name="Seconds">How long it is.</param>
internal sealed record LeapClip(string Clip, double Seconds)
{
    internal uint State { get; } = PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", Clip));
    /// <summary>Two clips that go on in each other's place are this close in length: a third of a picture.</summary>
    internal const double Same = 0.012;

    /// <param name="mount">The whole file: how long each clip is stands there.</param>
    internal static LeapClip Read(MountPart part, string name, MountPart mount) => Read(part, part.Text(name), name, mount);

    /// <param name="name">Where <paramref name="clip"/> stands.</param>
    internal static LeapClip Read(MountPart part, string clip, string name, MountPart mount)
    {
        var seconds = mount["made"]["seconds"];
        if (!seconds.Has(clip)) throw part.Wrong(name, $"is {clip}, and made.seconds has no such clip");
        var lasts = seconds.Number(clip);
        return lasts > 0 ? new(clip, lasts) : throw part.Wrong(name, $"is {clip}, which lasts no time");
    }
}

/// <summary>
/// How it brakes out of a great leap (parts.leaps.lands.brakes): its pace goes just as its clips were made, whatever its rider asks, and no paw slides. There are two clips of the same length, for a slow
/// and a fast one, and its graph mixes them by the pace it came down with (<see cref="HorseTurns.Lands"/>).
/// </summary>
/// <param name="From">Metres per second from which on it brakes. Any slower it just stands where it lands.</param>
/// <param name="Fastest">What the faster clip was made for. Coming down faster than this it runs on.</param>
/// <param name="Holds">Seconds after its first paw is down for which it keeps its pace.</param>
/// <param name="Stands">Seconds after which it stands; it gets slower evenly in between.</param>
internal sealed record LeapBrake(LeapClip Look, double From, double Fastest, double Holds, double Stands)
{
    /// <param name="mount">The whole file: how long each clip is stands there.</param>
    internal static LeapBrake Read(MountPart part, MountPart mount)
    {
        var (clips, speeds, holds) = (part.Words("clips"), part.Numbers("speeds", 2), part.Numbers("stops", 2));
        if (clips.Length != 2) throw part.Wrong("clips", "has to be two clips, the slower one first");
        if (!(speeds[0] > 0 && speeds[1] > speeds[0])) throw part.Wrong("speeds", "has to be two speeds above 0, the second faster");
        if (!(holds[0] >= 0 && holds[1] > holds[0])) throw part.Wrong("stops", "has to be two moments, the second later");
        var seconds = mount["made"]["seconds"];
        foreach (var clip in clips)
            if (!seconds.Has(clip)) throw part.Wrong("clips", $"has {clip}, and made.seconds has no such clip");
        var lasts = seconds.Number(clips[0]);
        if (Math.Abs(seconds.Number(clips[1]) - lasts) > LeapClip.Same) throw part.Wrong("clips", "are mixed, and they aren't of the same length");
        if (lasts < holds[1]) throw part.Wrong("stops", "ends after the clips do");
        var from = part.Number("from");
        return from > 0 && from <= speeds[1] ? new(new(part.Text("state"), lasts), from, speeds[1], holds[0], holds[1]) : throw part.Wrong("from", "has to be above 0 and no faster than its clips");
    }
}

/// <summary>
/// The leap of one that gathers itself as it runs and springs right out of its stride (parts.leaps.running): each gait has a look for that, with the same steps in it, and the clip it springs with begins where the
/// feet are at some moment of the stride.
/// </summary>
internal sealed class RunningLeap
{
    /// <summary>A clip it leaves the ground with.</summary>
    /// <param name="Lifts">Seconds after which its last foot is off the ground.</param>
    /// <param name="Begins">The share of a gait's stride at which its first picture fits.</param>
    internal sealed record Spring(LeapClip Look, double Lifts, FrozenDictionary<HorseGait, double> Begins);

    /// <summary>So many seconds past its moment one still begins.</summary>
    internal const double Late = 0.04;
    /// <summary>It doesn't look for the moment longer than this: its rider let go of the key, and wants to be off.</summary>
    internal const double Waits = 0.2;

    private readonly FrozenDictionary<Legs, Cover.Way> _ways = FrozenDictionary<Legs, Cover.Way>.Empty;
    internal IReadOnlyList<Spring> Springs { get; }

    /// <summary>Its rider leans into the spring so many seconds before its last foot is off the ground ("rider_sooner"; 0 without it): the neck of one that throws itself up is where their hands were in the gait.</summary>
    internal double RiderSooner { get; }

    /// <summary>It has no states for that: the one its gaits lie in has them gathered too, and a number says so. That is the number its landings go by, so much further on (art/kit/game.py, LOW): the engine keeps sixteen
    /// numbers for a creature and fills twelve, and the other three are its turn, the slope and its gait.</summary>
    internal const int Low = 1000;
    /// <summary>It gathers itself by that number.</summary>
    internal bool ByNumber { get; }

    /// <summary>What it shows while it gathers itself and its legs do this; null: it has nothing of its own for that.</summary>
    internal Cover.Way? On(Legs legs) => Cover.On(_ways, legs);
    internal IEnumerable<(Legs Legs, LeapClip Look)> Looks => Cover.LooksOf(_ways);

    /// <summary>The one it is off the ground with soonest, and in how many seconds that begins.</summary>
    /// <param name="share">How far it is through its stride, 0 to 1.</param>
    /// <param name="stride">Seconds of one.</param>
    internal (Spring Spring, double In)? Next(HorseGait gait, double share, double stride) => Next(Springs, gait, share, stride);

    /// <inheritdoc cref="Next(HorseGait, double, double)"/>
    /// <param name="springs">Out of these.</param>
    internal static (Spring Spring, double In)? Next(IReadOnlyList<Spring> springs, HorseGait gait, double share, double stride)
    {
        (Spring Spring, double In)? best = null;
        foreach (var spring in springs)
        {
            if (!spring.Begins.TryGetValue(gait, out var at)) continue;
            var comes = ((at - share) % 1 + 1) % 1 * stride;
            if (stride - comes <= Late) comes = 0;
            if (comes <= Waits && (best is not { } had || comes + spring.Lifts < had.In + had.Spring.Lifts)) best = (spring, comes);
        }
        return best;
    }

    /// <param name="mount">The whole file: when each spring begins and how long it is stands there (made.springs).</param>
    internal RunningLeap(MountPart part, MountPart mount)
    {
        RiderSooner = part.Number("rider_sooner", 0) is >= 0 and < 1 and var sooner ? sooner : throw part.Wrong("rider_sooner", "has to be seconds");
        ByNumber = part.Find("looks") is null;
        if (ByNumber && mount["made"].Find("in_step") is null) throw part.Wrong("looks", "are missing, and its gaits don't lie in one state");
        if (part.Find("looks") is { } looks)
        {
            _ways = Cover.Ways(looks, mount);
            // Without a way back into the gait its feet and its rider would go on out of step.
            foreach (var (legs, way) in _ways)
                if (way.Out is null) throw looks.Wrong(HorseClips.NameOf(legs), "has no \"out\"");
        }
        Springs = Read(part, mount);
    }

    /// <summary>The clips "springs" of a part: when each of them begins and how long it is stands in made.</summary>
    internal static IReadOnlyList<Spring> Read(MountPart part, MountPart mount)
    {
        var made = mount["made"].Find("springs");
        List<Spring> springs = [];
        foreach (var clip in part.Words("springs"))
        {
            if (made?.Find(clip) is not { } says) throw part.Wrong("springs", $"has {clip}, and made.springs has no such clip");
            var lifts = says.Number("takeoff");
            var look = LeapClip.Read(part, clip, "springs", mount);
            if (!(lifts >= 0 && lifts < look.Seconds)) throw says.Wrong("takeoff", "has to be a moment of its clip");
            var begins = says["begins"];
            springs.Add(new(look, lifts, begins.Names.Where(begins.Has).ToFrozenDictionary(name => GaitOf(begins, name), name => begins.Number(name) is >= 0 and < 1 and var at ? at : throw begins.Wrong(name, "has to be a share of its stride"))));
        }
        return springs;

        static HorseGait GaitOf(MountPart begins, string name) => Enum.TryParse<HorseGait>(name, ignoreCase: true, out var gait) && gait is HorseGait.Walk or HorseGait.Trot or HorseGait.Canter or HorseGait.Gallop
            ? gait : throw begins.Wrong(name, "is no gait");
    }
}

/// <summary>
/// The great leap of an animal that has one (parts.leaps): Jump held and let go. The longer it was held, the higher and the farther it goes. A tap stays
/// the jump every animal has. It comes down softly from where its file says, and its rider with it. What happens in a ride: <see cref="Leaping"/>.
/// </summary>
internal sealed class Leaps
{
    /// <summary>A press held no longer than this is a tap; held for <see cref="Full"/> it gives the whole leap.</summary>
    internal double Tap { get; }
    internal double Full { get; }
    /// <summary>Metres up: just past a tap, and at a full hold. An average one of its kind leaps so high; its gift of jumping counts.</summary>
    internal double Low { get; }
    internal double High { get; }
    /// <summary>A whole leap goes forward with at least this speed, a lower one with less; one that already goes faster keeps its own.</summary>
    internal double Ahead { get; }
    /// <summary>Seconds after it is down until it can leap again.</summary>
    internal double Again { get; }
    /// <summary>The share of its breath that a whole leap takes; a lower one takes less.</summary>
    internal double Stamina { get; }
    /// <summary>While it gathers it goes this share of its speed.</summary>
    internal double GathersAt { get; }
    /// <summary>Metres a fall can be without harm, to it and its rider; null: any.</summary>
    internal double? Unhurt { get; }
    /// <summary>From this many metres down it lands hard.</summary>
    internal double HardFrom { get; }

    // Each may be left out: then what it shows anyway is what it shows.
    internal LeapClip? Gathers { get; }
    internal LeapClip? Springs { get; }
    internal LeapClip? Flies { get; }
    internal LeapClip? LandsSoft { get; }
    internal LeapClip? LandsHard { get; }
    /// <summary>In place of the landing in the stride (<see cref="Legs.LandRunning"/>) when it comes down from a leap and runs on: that one begins in a jump.</summary>
    internal LeapClip? LandsRunning { get; }

    /// <summary>Seconds after a hard landing on the spot until it goes where its rider wants again; until then it stands. Null: at once, and it glides until its clip is over.</summary>
    internal double? GoesOn { get; }
    /// <summary>Null: it has no clips for that.</summary>
    internal LeapBrake? Brakes { get; }
    /// <summary>Null: it gathers itself as one that stands does, whatever its legs do.</summary>
    internal RunningLeap? Running { get; }

    internal bool Spares(double metres) => Unhurt is not { } most || metres <= most;

    /// <param name="mount">The whole file: how long each clip is stands there.</param>
    internal Leaps(MountPart part, MountPart mount)
    {
        (Tap, Full) = (part.Number("tap"), part.Number("full"));
        if (!(Tap > 0)) throw part.Wrong("tap", "has to be more than 0");
        if (!(Full > Tap)) throw part.Wrong("full", "has to be after tap");
        var height = part.Numbers("height", 2);
        (Low, High) = (height[0], height[1]);
        if (!(Low > 0 && High >= Low)) throw part.Wrong("height", "has to be two heights above 0, the second no lower");
        Ahead = NotBelowZero(part, "ahead");
        Again = NotBelowZero(part, "again");
        Stamina = Share(part, "stamina");
        GathersAt = Share(part, "gathers_at");
        Unhurt = part.NumberOrAny("unhurt");
        if (Unhurt < 0) throw part.Wrong("unhurt", "has to be 0 or more, or \"any\"");
        HardFrom = NotBelowZero(part, "hard_from");
        if (part.Find("lands") is { } lands)
        {
            GoesOn = NotBelowZero(lands, "goes_on");
            if (lands.Find("brakes") is { } brakes) Brakes = LeapBrake.Read(brakes, mount);
        }
        if (part.Find("running") is { } running) Running = new(running, mount);
        if (part.Find("clips") is not { } clips) return;
        (Gathers, Springs, Flies) = (Clip(clips, "gathers", mount), Clip(clips, "springs", mount), Clip(clips, "flies", mount));
        (LandsSoft, LandsHard) = (Clip(clips, "lands_soft", mount), Clip(clips, "lands_hard", mount));
        LandsRunning = Clip(clips, "lands_running", mount);
        // The gait begins from its first picture as that one is over, and its rider's landing with it.
        if (LandsRunning is { } runs && mount["made"]["seconds"] is var seconds && seconds.Has("land_run") && seconds.Number("land_run") is var stride && Math.Abs(runs.Seconds - stride) > LeapClip.Same)
            throw clips.Wrong("lands_running", $"is {runs.Clip}, which lasts {runs.Seconds:0.###} s; it takes the place of land_run, and that lasts {stride:0.###} s");
    }

    private static double NotBelowZero(MountPart part, string name) => part.Number(name) is >= 0 and var number ? number : throw part.Wrong(name, "can't be below 0");
    private static double Share(MountPart part, string name) => part.Number(name) is >= 0 and <= 1 and var share ? share : throw part.Wrong(name, "has to be from 0 to 1");

    private static LeapClip? Clip(MountPart clips, string name, MountPart mount) => clips.Has(name) ? LeapClip.Read(clips, name, mount) : null;
}
