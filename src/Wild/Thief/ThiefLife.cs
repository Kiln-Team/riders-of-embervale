// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What its hiding places are made of: the thing that stands there, the effect that flies out of it, and which of its sounds (<see cref="Voice.Thickets"/>).</summary>
internal sealed record ThiefThicket(string Kind, string Thing, string Effect);

/// <summary>
/// How a wild animal lives that steals from whoever comes to it (parts.herds.steals): it pulls something out of their pack that is its own, shows it, runs ahead of them and hides, three times where the land has room for that, with only its tail in
/// sight. Then it brings the thing back and lets them on. What it does when: <c>ThiefMind</c>. Metres are from the middle of its body, seconds from the beginning of a part.
/// </summary>
internal sealed class ThiefLife : IPlayLife
{
    public bool Leaps => true;
    public bool Eats => false;
    public double OffersWithin => Math.Max(Tugs, Takes);
    public IEnumerable<string> Things => [Boot, .. Thickets.Values.Select(made => made.Thing)];

    public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new ThiefMind(this, mind, walk, host);

    // ---- its den
    /// <summary>So many places to hide in, in a ring around where it lives, no nearer to each other than the last; with fewer than the second there is no game.</summary>
    internal int Places { get; }
    internal int Fewest { get; }
    internal (double Least, double Most) Ring { get; }
    internal double Apart { get; }
    /// <summary>The thing that stands there needs so much level ground around its middle, and it may be so much higher or lower there.</summary>
    internal double Room { get; }
    internal double Level { get; }
    /// <summary>For each coat what it hides in; the coat "" is for any other.</summary>
    internal IReadOnlyDictionary<string, ThiefThicket> Thickets { get; }

    // ---- it comes
    /// <summary>It looks at whoever is so near, and goes back to its day when they are farther than the second.</summary>
    internal double Watches { get; }
    internal double Loses { get; }
    /// <summary>Whoever stands still or sneaks for so long, all together, has its interest.</summary>
    internal double Interest { get; }
    /// <summary>It comes in bits: seconds it goes, and seconds it stands and looks away.</summary>
    internal (double Least, double Most) Goes { get; }
    internal (double Least, double Most) Stops { get; }
    /// <summary>It stands so far behind them as it reaches into their pack. As long as they look at it, within so many degrees of the middle of their picture, it waits; after so many seconds it doesn't mind any more.</summary>
    internal double Stands { get; }
    internal double Sight { get; }
    internal double Bold { get; }

    // ---- what it takes
    /// <summary>The thing it carries, as it lies on the ground (a thing of ours) and as it hangs in its mouth (a look of ours).</summary>
    internal string Boot { get; }
    public PlayHold Held { get; }
    /// <summary>Seconds into the snatch at which it has it, and into the laying down at which it lets go of it and at which it lies.</summary>
    internal double Frees { get; }
    internal double LetsGo { get; }
    internal double Lies { get; }
    /// <summary>Where it lies then: to its right, up and ahead of it, and how it is turned.</summary>
    internal Vector3 LiesAt { get; }
    internal Quaternion LiesTurned { get; }

    // ---- it runs ahead
    /// <summary>After so many metres it stops and looks back; whoever comes so near sends it on.</summary>
    internal double LooksAfter { get; }
    internal double GoesOn { get; }
    /// <summary>It waits for so long, then comes back to so near; after the last nobody is coming any more.</summary>
    internal double Waits { get; }
    internal double ComesBack { get; }
    internal double GivesUp { get; }
    /// <summary>Whoever is farther than this isn't following.</summary>
    internal double Follows { get; }

    // ---- it hides
    /// <summary>The leap into its hiding place: how far before it, how high, how long.</summary>
    internal double LeapsFrom { get; }
    internal double High { get; }
    internal double Air { get; }
    /// <summary>It hears anybody so near, and lies dead still. Whoever sprints so near sends it out on the other side, and nearer whoever only jogs: the last steps are for sneaking.</summary>
    internal double Hears { get; }
    internal double Startles { get; }
    internal double StartlesJogging { get; }
    /// <summary>They reach its tail from there.</summary>
    internal double Tugs { get; }
    /// <summary>So often it has to be found. The last time it comes out by itself when somebody has stood there for so long.</summary>
    internal int Finds { get; }
    internal double Itself { get; }
    /// <summary>When nobody has found it: seconds until it chuckles, and until the whole tail comes up.</summary>
    internal double Chuckles { get; }
    internal double Shows { get; }
    /// <summary>Seconds of its hiding at which its tail twitches, and into the coming out at which it leaves the leaves.</summary>
    internal IReadOnlyList<double> Twitches { get; }
    internal double Leaves { get; }

    // ---- it brings it back
    /// <summary>It stands so far before them as it lays it down, and it has to be so near to be taken.</summary>
    internal double Brings { get; }
    internal double Takes { get; }

    // ---- what it shows
    internal WildAct Alert { get; }
    internal WildAct LooksAway { get; }
    internal WildAct Snatches { get; }
    internal WildAct Whirls { get; }
    internal WildAct WhirlsLeft { get; }
    internal WildAct WhirlsRight { get; }
    internal WildAct LooksBack { get; }
    internal double Hops { get; }
    internal WildAct Springs { get; }
    internal WildAct Flies { get; }
    internal WildAct DivesIn { get; }
    /// <summary>Hidden and heard, for each time it hides: every time less of it is to be seen.</summary>
    internal IReadOnlyList<(WildAct Hides, WildAct Hushes)> Hidden { get; }
    internal WildAct Found { get; }
    /// <summary>The same without somebody's hand on its tail: only the end of it.</summary>
    internal WildAct FoundItself { get; }
    internal WildAct LaysDown { get; }
    internal WildAct Sits { get; }

    internal ThiefLife(MountPart part, MountPart seconds)
    {
        var den = part["den"];
        (Places, Fewest, Ring, Apart, Room, Level) = (den.Whole("places"), den.Whole("fewest"), den.Two("ring"), den.Number("apart"), den.Number("room"), den.Number("level"));
        var made = den["made_of"];
        Dictionary<string, ThiefThicket> thickets = new(StringComparer.Ordinal);
        foreach (var coat in made.Names.Where(made.Has)) thickets[coat == "any" ? "" : coat] = new(made[coat].Text("sounds"), made[coat].Text("thing"), made[coat].Text("effect"));
        if (!thickets.ContainsKey("")) throw made.Wrong("any", "is missing: what a coat without a word of its own hides in");
        Thickets = thickets;
        if (!(Fewest >= 2 && Places >= Fewest && Ring.Most >= Ring.Least && Ring.Least > 0)) throw den.Wrong("places", "have to be two at least, and no fewer than fewest");

        var comes = part["comes"];
        (Watches, Loses, Interest) = (comes.Number("watches"), comes.Number("loses"), comes.Number("interest"));
        (Goes, Stops, Stands, Sight, Bold) = (comes.Two("goes"), comes.Two("stops"), comes.Number("stands"), comes.Number("sight"), comes.Number("bold"));
        if (!(Loses > Watches && Watches > Stands)) throw comes.Wrong("loses", "has to be farther than watches, and that farther than stands");

        var boot = part["boot"];
        (Boot, Frees, LetsGo, Lies) = (boot.Text("thing"), boot.Number("frees"), boot.Number("lets_go"), boot.Number("lies"));
        (LiesAt, LiesTurned, Held) = (PlayHold.Place(boot, "lies_at"), PlayHold.Turn(boot, "lies_turned"), PlayHold.Read(boot, "held"));

        var runs = part["runs"];
        (LooksAfter, GoesOn, Waits, ComesBack, GivesUp, Follows) = (runs.Number("looks_after"), runs.Number("goes_on"), runs.Number("waits"), runs.Number("comes_back"), runs.Number("gives_up"), runs.Number("follows"));
        if (!(ComesBack > GoesOn && Follows > ComesBack)) throw runs.Wrong("comes_back", "has to be farther than goes_on, and nearer than follows: else it runs off as soon as it is there");

        var hides = part["hides"];
        (LeapsFrom, High, Air) = (hides.Number("leaps_from"), hides.Number("high"), hides.Number("air"));
        (Hears, Startles, StartlesJogging) = (hides.Number("hears"), hides.Number("startles"), hides.Number("startles_jogging"));
        (Tugs, Finds, Itself) = (hides.Number("tugs"), hides.Whole("finds"), hides.Number("itself"));
        (Chuckles, Shows, Leaves) = (hides.Number("chuckles"), hides.Number("shows"), hides.Number("leaves"));
        Twitches = hides.Numbers("twitches");
        if (!(Startles >= StartlesJogging && Hears > StartlesJogging)) throw hides.Wrong("startles_jogging", "has to be nearer than hears, or nobody has its tail for a warning, and no farther than startles");
        if (!(Hears > Tugs && Air > 0 && LeapsFrom > 0)) throw hides.Wrong("hears", "has to be farther than tugs");

        var brings = part["brings"];
        (Brings, Takes) = (brings.Number("stands"), brings.Number("takes"));

        var clips = part["clips"];
        (Alert, LooksAway, Snatches) = (Read("watches", loops: true), Read("looks_away"), Read("snatches"));
        (Whirls, WhirlsLeft, WhirlsRight) = (Read("whirls"), Read("whirls_left"), Read("whirls_right"));
        (LooksBack, Hops) = (Read("looks_back", loops: true), clips.Number("hops"));
        (Springs, Flies, DivesIn) = (Read("springs"), Read("flies", loops: true), Read("dives_in"));
        var (hidden, heard) = (clips.Words("hides").ToArray(), clips.Words("hushes").ToArray());
        if (hidden.Length != Finds || heard.Length != Finds) throw clips.Wrong("hides", $"and hushes need one name for each of the {Finds} times it hides");
        Hidden = [.. hidden.Zip(heard, (h, s) => (Named(h, true), Named(s, true)))];
        (Found, FoundItself, LaysDown, Sits) = (Read("found"), Read("found_itself"), Read("lays_down"), Read("sits", loops: true));
        if (FoundItself.Seconds > Found.Seconds) throw clips.Wrong("found_itself", "is the end of found, and no longer than that");
        if (Frees >= Snatches.Seconds || LetsGo >= LaysDown.Seconds || Lies >= LaysDown.Seconds) throw boot.Wrong("frees", "and the others have to be within their clips");

        WildAct Read(string name, bool loops = false) => Named(clips.Text(name), loops);
        // One that is only a mix of two clips is as long as they are.
        WildAct Named(string clip, bool loops) => seconds.Has(clip) ? WildAct.Read(clip, seconds, loops) : new(clip, BlockIds.Derive(SaddlePolicy.ModId, "state", clip), seconds.Number(clips.Text(clip + "_is")), loops);
    }

    internal ThiefThicket ThicketOf(string coat) => Thickets.TryGetValue(coat, out var own) ? own : Thickets[""];
}
