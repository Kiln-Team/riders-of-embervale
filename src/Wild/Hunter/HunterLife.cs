// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How a wild animal lives that hunts whoever comes for it (parts.herds.hunts): it is alone, it leaves tracks, comes from behind, and leaps at them. Whoever steps aside often enough without hurting it has won, and it
/// sits down and takes meat from their hand like the others (<see cref="WildBond"/>). What it does when: <c>HunterMind</c>. Metres are from the middle of its body, seconds from the beginning of a part.
/// </summary>
internal sealed class HunterLife : IPlayLife
{
    public bool Lurks => true;
    public bool Leaps => true;

    public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with)
    {
        var hunts = new HunterMind(this, mind, walk, host);
        hunts.Begins(with);
        return hunts;
    }

    // ---- its tracks
    /// <summary>The effect of one stride, seen from above, its way up; null: it leaves none.</summary>
    internal string? Prints { get; }
    /// <summary>What hangs over one stride here and there: breath and glints; null: nothing does.</summary>
    internal string? Cold { get; }
    /// <summary>Metres from one stride to the next, how long the line is, and how near a player has to be to a stride to see it.</summary>
    internal double Stride { get; }
    internal (double Least, double Most) Line { get; }
    internal double SeenWithin { get; }
    /// <summary>The hunt begins when somebody is so near to where the line ends. It isn't there itself.</summary>
    internal double BeginsWithin { get; }
    /// <summary>The line ends so far from its spot.</summary>
    internal double Stops { get; }

    // ---- it creeps up
    /// <summary>It comes so far behind them, out of their sight.</summary>
    internal (double Least, double Most) Behind { get; }
    /// <summary>Metres a second it creeps.</summary>
    internal double Creeps { get; }
    /// <summary>They look at it while it is within so many degrees of the middle of their picture and nothing solid is between. Then it lies still.</summary>
    internal double Sight { get; }
    /// <summary>It gathers for the leap when it is so near, or when they have looked at it for so long, all together, and it is within the third.</summary>
    internal double LeapsWithin { get; }
    internal double SeenFor { get; }
    internal double Farthest { get; }
    /// <summary>It gives the word once, when it is so near.</summary>
    internal double WarnsWithin { get; }
    /// <summary>Who runs from it at least so fast has it on their back without the sign.</summary>
    internal double Flees { get; }
    /// <summary>After them it goes so fast where its way is straight: the most its gallop is made for. And who runs already as the hunt begins has it so far behind them, for it comes at a run and not on its belly.</summary>
    internal double Rushes { get; }
    internal (double Least, double Most) BehindRunner { get; }
    /// <summary>It gives up when nobody has been this near for so many seconds.</summary>
    internal double LosesBeyond { get; }
    internal double LosesAfter { get; }
    /// <summary>After somebody who walks faster than it creeps it goes upright, until it is so near: then it is low again.</summary>
    internal double LowWithin { get; }
    /// <summary>It comes into the world only where it is so many degrees off the middle of everybody's picture, or behind something.</summary>
    internal double Unseen { get; }
    /// <summary>How high the middle of it is, low on the ground: what a player has to see.</summary>
    internal double Height { get; }

    // ---- the leap
    /// <summary>Seconds in the air, more the farther it is; metres it rises, and the most it goes, metres a second.</summary>
    internal (double Least, double Most) Air { get; }
    internal double High { get; }
    internal double Fastest { get; }
    /// <summary>Seconds into its gathering at which that goes over into the spring, and seconds of the spring until its feet are off the ground: the push belongs to the sign, and not on top of it.</summary>
    internal (double From, double Lifts) Pushes { get; }
    /// <summary>Out of a run it leaps as soon as that takes it no more than so many metres a second above its pace, with the one of these springs whose moment in its stride comes first.</summary>
    internal (double Gains, IReadOnlyList<RunningLeap.Spring> Springs) FromRun { get; }
    /// <summary>Degrees a second it turns at the most in its spring. In the air it goes where it leapt to.</summary>
    internal double Turns { get; }
    /// <summary>Whether it hits is decided so many seconds before its paws are there: just enough for its clip to begin in time.</summary>
    internal double Decides { get; }
    /// <summary>It hits whoever is no more aside of its way than this as the paws come, metres, and no farther beyond where they reach.</summary>
    internal double Hits { get; }
    /// <summary>Whoever it would meet while it is still higher up than this, metres, it goes past: they have stopped, or come at it.</summary>
    internal double HitsBelow { get; }
    /// <summary>It goes past them at such a distance, metres, and moves aside for that no faster than so much a second.</summary>
    internal (double Beside, double Fastest) Passes { get; }
    /// <summary>The harm comes so many seconds after that, to whoever is still there: a share of their full health, and it never leaves them less than the second.</summary>
    internal double HarmAfter { get; }
    internal double Harm { get; }
    internal double Leaves { get; }
    /// <summary>It never leaps where there is an edge so near to them; and for so many seconds after a hit no fall hurts them.</summary>
    internal double Edge { get; }
    internal double FallsFree { get; }
    /// <summary>An edge is a drop of more than this.</summary>
    internal double Drop { get; }
    /// <summary>Seconds into its gathering from which on it turns no more.</summary>
    internal double Still { get; }
    /// <summary>Whoever it hits goes down on their back under it; null: they stagger. It comes down so far short of them that both are in their places.</summary>
    internal KnockDown? Knocks { get; }
    /// <summary>Where they have no room to fall it comes down so many metres before them, and not where they stand.</summary>
    internal double StopsShort { get; }
    /// <summary>Its nose in the air: this share of the slope of its way, from level in so many seconds, and level again so many seconds before it is down.</summary>
    internal (double Share, double In, double Level) Nose { get; }
    /// <summary>Seconds into the end of a leap by which it stands: after a miss, and after a hit.</summary>
    internal (double Missed, double Struck) Skids { get; }
    /// <summary>After a miss it goes on so long as fast as it flew, and only then slides to its stand.</summary>
    internal double RunsOn { get; }

    // ---- how it ends
    /// <summary>So many misses and it has had enough; so many hits and it goes.</summary>
    internal int Misses { get; }
    internal int Strikes { get; }
    /// <summary>It sits down so far from them. From one blow of theirs it hisses and begins its leaps anew; so many blows and it is gone until the next day.</summary>
    internal double Sits { get; }
    internal int Blows { get; }
    /// <summary>After a hit it trots off so far, and creeps up again.</summary>
    internal double GoesOff { get; }
    /// <summary>Sitting with whoever fed it, it purrs so many seconds after it has eaten, and from then on every so many.</summary>
    internal (double First, double Every) Purrs { get; }

    // ---- what it shows
    internal WildAct Creep { get; }
    internal WildAct Lies { get; }
    internal WildAct Gathers { get; }
    internal WildAct Springs { get; }
    internal WildAct Flies { get; }
    internal WildAct Missed { get; }
    internal WildAct Struck { get; }
    internal WildAct WhirlLeft { get; }
    internal WildAct WhirlRight { get; }
    internal WildAct Hisses { get; }
    /// <summary>Off the one it has hit; null: it just goes. It begins so many seconds into <see cref="Struck"/>, while it stands on them.</summary>
    internal WildAct? StepsOff { get; }
    internal double StepsOffAt { get; }
    /// <summary>Round and away; null: it gallops off at once.</summary>
    internal WildAct? Startles { get; }
    internal WildAct SitsDown { get; }
    internal WildAct Sitting { get; }
    internal WildAct SitsUp { get; }

    internal HunterLife(MountPart part, MountPart mount)
    {
        var seconds = mount["made"]["seconds"];
        var tracks = part["tracks"];
        (Prints, Stride, Line, SeenWithin, BeginsWithin) = (tracks.Text("effect", null), tracks.Number("stride"), tracks.Two("line"), tracks.Number("seen_within"), tracks.Number("begins_within"));
        (Stops, Cold) = (tracks.Number("stops"), tracks.Text("cold", null));
        if (!(Stride > 0 && Line.Least > Stops && Line.Most >= Line.Least)) throw tracks.Wrong("line", "has to be longer than stops, and stride more than 0");
        var creeps = part["creeps"];
        (Behind, Creeps, Sight, LeapsWithin, SeenFor, Farthest) = (creeps.Two("behind"), creeps.Number("speed"), creeps.Number("sight"), creeps.Number("leaps_within"), creeps.Number("seen_for"), creeps.Number("farthest"));
        (WarnsWithin, Flees, LosesBeyond, LosesAfter) = (creeps.Number("warns_within"), creeps.Number("flees"), creeps.Number("loses_beyond"), creeps.Number("loses_after"));
        (LowWithin, Unseen, Height) = (creeps.Number("low_within"), creeps.Number("unseen"), creeps.Number("height"));
        var after = part["after_runners"];
        (Rushes, BehindRunner) = (after.Number("speed"), after.Two("behind"));
        if (!(Rushes > Flees)) throw after.Wrong("speed", "has to be more than flees, or nobody who runs is ever caught");
        if (!(BehindRunner.Least > LeapsWithin)) throw after.Wrong("behind", "has to be farther than leaps_within, or it is on their back before they can hear it");
        var leap = part["leap"];
        (Air, High, Fastest, Decides, Hits) = (leap.Two("seconds"), leap.Number("high"), leap.Number("fastest"), leap.Number("decides"), leap.Number("hits_within"));
        (HarmAfter, Harm, Leaves, Edge, FallsFree) = (leap.Number("harm_after"), leap.Number("harm"), leap.Number("leaves"), leap.Number("edge"), leap.Number("falls_free"));
        (Drop, Still) = (leap.Number("drop"), leap.Number("still"));
        (Pushes, Passes) = (leap.Two("pushes"), leap.Two("passes"));
        var runs = leap["from_run"];
        FromRun = (runs.Number("gains"), RunningLeap.Read(runs, mount));
        if (!(FromRun.Gains >= 0 && FromRun.Springs.Count > 0)) throw runs.Wrong("springs", "has to be one clip at least, and gains no less than 0");
        (Turns, HitsBelow, RunsOn) = (leap.Number("turns"), leap.Number("hits_below"), leap.Number("runs_on"));
        var nose = leap.Numbers("nose", 3);
        Nose = (nose[0], nose[1], nose[2]);
        if (!(Nose.In > 0)) throw leap.Wrong("nose", "needs a time to come up in");
        var (afterMiss, afterHit) = leap.Two("stops");
        Skids = (afterMiss, afterHit);
        if (!(RunsOn >= 0 && Skids.Missed > RunsOn)) throw leap.Wrong("runs_on", "has to be before it stands");
        if (!(Air.Least > Decides && Air.Most >= Air.Least && Decides >= 0)) throw leap.Wrong("decides", "has to be before it is down, and after it took off");
        Knocks = leap.Find("knocks") is { } knocks ? new(knocks) : null;
        StopsShort = leap.Number("stops_short");
        if (Knocks is not null && !(StopsShort > Knocks.Away.Over && StopsShort <= Knocks.Away.Blow)) throw leap.Wrong("stops_short", "has to be between where it stands over them and where it strikes them");
        // It gets to its speed evenly while it pushes, and whom it throws down is that far before it.
        var reaches = Fastest * (Air.Most + Pushes.Lifts / 2) + (Knocks?.Away.Blow ?? 0);
        if (Farthest > reaches || LeapsWithin > Farthest) throw creeps.Wrong("farthest", $"has to be from leaps_within to {reaches}, the farthest it can leap");
        if (Knocks is not null && !(Skids.Struck > HarmAfter && Knocks.UpAfter > HarmAfter)) throw leap.Wrong("harm_after", "has to be before it stands over them, and before they get up");
        if (!(Harm is >= 0 and < 1 && Leaves is > 0 and < 1)) throw leap.Wrong("harm", "and leaves have to be shares of their health: it never kills");
        (Misses, Strikes, Sits, Blows, GoesOff) = (part.Whole("misses"), part.Whole("strikes"), part.Number("sits"), part.Whole("blows"), part.Number("goes_off"));
        var purrs = part.Numbers("purrs", 2);
        Purrs = (purrs[0], purrs[1]);

        var clips = part["clips"];
        (Creep, Lies, Gathers) = (Read("creeps", loops: true), Read("lies", loops: true), Read("gathers"));
        (Springs, Flies, Missed, Struck) = (Read("springs"), Read("flies", loops: true), Read("misses"), Read("hits"));
        (WhirlLeft, WhirlRight, Hisses) = (Read("whirls_left"), Read("whirls_right"), Read("hisses"));
        (StepsOff, Startles) = (clips.Has("steps_off") ? Read("steps_off") : null, clips.Has("startles") ? Read("startles") : null);
        (SitsDown, Sitting, SitsUp) = (Read("sits_down"), Read("sits", loops: true), Read("sits_up"));
        StepsOffAt = StepsOff is null ? 0 : leap.Number("steps_off_after");
        if (StepsOff is not null && !(StepsOffAt > HarmAfter && StepsOffAt <= Struck.Seconds)) throw leap.Wrong("steps_off_after", "has to be after the harm, and within the clip of the hit");

        if (!(Pushes.From >= Still && Pushes.Lifts > 0 && Pushes.Lifts < Springs.Seconds)) throw leap.Wrong("pushes", "has to be after it lies still, and shorter than the clip it springs with");

        WildAct Read(string name, bool loops = false) => WildAct.Read(clips.Text(name), seconds, loops);
    }
}
