// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>When a blow falls in its clip, and from when on something else may come: seconds.</summary>
internal sealed record HuntTiming(DragonClip Clip, double From, double To, double Leaves);

/// <summary>What she shows on the ground. For a clip that isn't in the animator's file yet one of those of the air stands, so that everything can be tried before.</summary>
internal static partial class HuntClips
{
    internal static readonly DragonClip
        Falls = Of("strike", DragonClips.Dive, true), Flares = Of("strike_land", DragonClips.Glide),
        // Out of the hover her wings still beat as she comes down: the landing doesn't wait for the end of that.
        FlaresAtOnce = Of("strike_land", DragonClips.Glide, true),
        Stands = Of("stand", DragonClips.Glide), Eats = Of("eat", DragonClips.Glide), Listens = Of("listen", DragonClips.Glide),
        // The net comes down on her, and she throws herself against it to one side and the other. What she does under it after that: Held.
        NetFalls = Of("net_falls", DragonClips.Beat, true), Struggles = Of("struggle", DragonClips.Beat, true), Tears = Of("tear_loose", DragonClips.Glide, true),
        DazedIn = Of("dazed_in", DragonClips.Glide, true), Dazed = Of("dazed", DragonClips.Glide), DazedOut = Of("dazed_out", DragonClips.Glide),
        Crouches = Of("take_off", DragonClips.Glide, true), Rises = Of("rise_up", DragonClips.Launch);

    /// <summary>The second at which the net is on her; and one of its ropes gives, on her left or on her right: from when on she may do something else.</summary>
    internal static readonly double NetStrikes = DragonTables.Moment("net_falls", "netStrikes"), RopeGiven = DragonTables.Moment("rope_gives_left", "canLeave");
    internal static readonly (DragonClip Left, DragonClip Right) RopeGives = (Of("rope_gives_left", DragonClips.Glide, true), Of("rope_gives_right", DragonClips.Glide, true));

    // ---- the fight that moves
    internal static readonly DragonClip
        // The rules say when each of them begins and ends, for her feet go with it.
        WalksIn = Of("walk_in", DragonClips.Glide, true), Walks = Of("walk", DragonClips.Glide, true), WalksOut = Of("walk_out", DragonClips.Glide, true),
        // To her left, when the hit came from her right.
        StaggersLeft = Of("stagger_left", DragonClips.Glide, true), StaggersRight = Of("stagger_right", DragonClips.Glide, true),
        RoarsThere = Of("roar_ground", DragonClips.Glide, true), LeapLand = Of("leap_land", DragonClips.Glide, true),
        // From above onto the clearing; and struck there.
        HoverIn = Of("hover_in", DragonClips.Glide, true), Hover = Of("hover", DragonClips.Glide), HoverOut = Of("hover_out", DragonClips.Glide, true),
        StormIn = Of("storm_in", DragonClips.Glide, true), Storm = Of("storm", DragonClips.Glide, true), StormOut = Of("storm_out", DragonClips.Glide, true),
        // It can follow itself: the graph has a state of it by another name for that.
        SpitAir = Of("spit_air", DragonClips.Glide, true), SpitAirAgain = SpitAir with { Shown = QuickName("spit_air", 1) },
        Bomb = Of("bomb", DragonClips.Glide, true), BombTips = Of("bomb_tips", DragonClips.Glide, true), BombLand = Of("bomb_land", DragonClips.Glide, true), BombStuck = Of("bomb_stuck", DragonClips.Glide, true), BombOut = Of("bomb_out", DragonClips.Glide, true),
        FireIn = Of("fire_in", DragonClips.Glide, true), Fire = Of("fire", DragonClips.Glide, true), FireOut = Of("fire_out", DragonClips.Glide, true), Struck = Of("hit_air", DragonClips.Glide, true);

    /// <summary>Before her dive (<see cref="RageCourse"/>): she charges herself up on the ground, springs, and tips over at the top. As long as one of them isn't made there is what comes nearest to it.</summary>
    private static readonly DragonClip s_charges = Of("rage_charge", Stands, true), s_crouches = Of("rage_crouch", Crouches), s_springs = Of("rage_launch", Of("rise_up", DragonClips.Launch, true), true), s_tips = Of("rage_top", BombTips, true);
    private static readonly bool s_charged = s_charges.Name == "rage_charge";
    private const double RoarsInstead = 5;
    /// <summary>The second of her charge at which she roars, and all the heat goes out.</summary>
    internal static readonly double ChargeRoars = s_charged ? DragonTables.Moment("rage_charge", "screams") : RoarsInstead + DragonTables.Moment("roar_ground", "screams");
    /// <summary>The same charge out of the picture in which she lies bound (HuntClips.Chains.cs), by the same clock: as she rears up it has become the other one, picture by picture.</summary>
    private static readonly (DragonClip Left, DragonClip Right) s_chargesBound = (Of(BoundLeft, s_charges, true), Of("rage_charge_bound_right", s_charges, true));
    private const string BoundLeft = "rage_charge_bound_left";
    /// <summary>Down onto her feet for it, along a slope; and the charge out of the picture in which her first foot strikes. By the same clock too: its first four seconds are its own.</summary>
    internal static readonly DragonClip Slopes = Of("rage_land", DragonClips.Glide, true);
    private static readonly DragonClip s_chargesOn = Of("rage_charge_land", s_charges, true);
    /// <summary>The second of that charge at which she heaves against the chains, and those at which they burst: the one on her wing as that flies open, the other one with her roar.</summary>
    internal static readonly double ChargeHeaves = s_chargesBound.Left.Name == BoundLeft ? DragonTables.Moment(BoundLeft, "heaves") : 0.98;
    internal static readonly IReadOnlyList<double> ChainsBurst = s_chargesBound.Left.Name == BoundLeft ? DragonTables.Moments(BoundLeft, "chainsBurst") : [ChargeRoars - 0.26, ChargeRoars];
    /// <param name="at">Less than 0: she still gets up.</param>
    /// <param name="bound">It began as she lay bound: on her left side, or on her right.</param>
    /// <param name="slopes">She has come down for it along her slope (<see cref="Slopes"/>), whose movement it goes on with.</param>
    internal static DragonClip Charging(double at, bool? bound = null, bool slopes = false) => at < 0 ? Stands : s_charged ? at < s_charges.Seconds ? bound switch { null => slopes ? s_chargesOn : s_charges, true => s_chargesBound.Left, _ => s_chargesBound.Right } : s_crouches : at < RoarsInstead ? Stands : at < RoarsInstead + DragonTables.Moment("roar_ground", "canLeave") ? RoarsThere : Crouches;
    /// <summary>Her blow, how she lies in the crater after it, and how she bursts out of it: braced, with both hands on its edge.</summary>
    private static readonly (DragonClip Blow, DragonClip Lies, DragonClip Out) s_braced = (Of("rage_blow", BombLand, true), Of("rage_braced", BombStuck, true), Of("rage_out", BombOut, true));
    /// <param name="edge">A crater has opened under her. Where none does there is no edge for her hands either, and she only lies there.</param>
    internal static (DragonClip Blow, DragonClip Lies, DragonClip Out) InTheCrater(bool edge) => edge ? s_braced : (BombLand, BombStuck, BombOut);
    /// <summary>From the moment she springs until she is as high as the clip of her blow begins.</summary>
    internal static DragonClip Soaring(double at) => at < Math.Min(s_springs.Seconds, s_opens) ? s_springs : at < s_opens ? DragonClips.Launch : at < s_opens + s_tips.Seconds ? s_tips : Bomb;
    /// <summary>The second of it at which the clip of the top begins: all of the way out of the straight climb is in it. What stands in for it only knows how she tips over, which is 1.2 s into it.</summary>
    private static readonly double s_opens = RageCourse.Springs - (s_tips.Name == "rage_top" ? RageCourse.Opens : RageCourse.Tips + 1.2);

    /// <summary>In her rage: she sinks and stalks one of them, a bite out of either half of a double step, and before all of it one roar with a step in it.</summary>
    internal static readonly DragonClip
        StalksIn = Of("stalk_in", DragonClips.Glide, true), Stalks = Of("stalk", DragonClips.Glide, true), RoarsHard = Of("roar_hard", DragonClips.Glide, true);
    internal static readonly double RoarsHardAt = DragonTables.Moment("roar_hard", "screams"), RoarHardEnds = DragonTables.Moment("roar_hard", "canLeave");

    /// <summary>Killed while she lies dazed: a last breath in, and as it leaves her the strength goes out of her and her head falls (art/dragon/CLIPS.md, "Killed in the trap"). Her body lies already; only the head strikes the ground.</summary>
    internal static readonly DragonDeath Killed = new(Of("die_dazed", DragonClips.Crash, true), Of("dead_ground", DragonClips.Dead), 1.3, [DragonTables.Moment("die_dazed", "headFalls")]);

    /// <summary>In the scene in which somebody finishes her (<see cref="FinishScene"/>): out of the picture in which she lies dazed, whenever that is, through the blow to the last smoke. Null: it isn't made yet. Then she lies there
    /// until the blow, and <see cref="Killed"/> begins with it.</summary>
    internal static readonly DragonClip? Slain = DragonTables.Of(SlainName) is null ? null : Of(SlainName, DragonClips.Crash, true);
    internal const string SlainName = "slain";
    /// <summary>And how she lies there afterwards, her tongue between her teeth.</summary>
    private static readonly DragonClip SlainLies = DragonTables.Of("slain_lies") is null ? Killed.Dead : Of("slain_lies", DragonClips.Dead);
    /// <summary>How she dies of that blow, so many seconds into the scene. Her last call, and dust and thud of her breast and wings, belong to the scene (<see cref="FinishSeen"/>), on every screen near her: nothing of that comes from here.</summary>
    internal static DragonDeath SlainAt(double at) => Slain is { } clip ? new(clip, SlainLies, double.PositiveInfinity, []) { From = at } : Killed;
    /// <summary>The scene is called off in the middle of that clip, and she lies there again: that can't wait for its end.</summary>
    internal static readonly DragonClip DazedAgain = Dazed with { Now = true };

    /// <summary>Seconds after which the ropes go; and in the net's last clip, in a stagger and in the roar, from when on something else may come.</summary>
    internal static readonly double RopesBurst = DragonTables.Moment("tear_loose", "ropesBurst"), IsLoose = DragonTables.Moment("tear_loose", "canLeave"),
        Caught = DragonTables.Moment("stagger_left", "canLeave"), Roars = DragonTables.Moment("roar_ground", "screams"), RoarEnds = DragonTables.Moment("roar_ground", "canLeave");

    /// <summary>Of her storm: so long she hangs there before she gathers herself, a whole beat of her wings; so long its middle goes on, all of it, and the seconds at which her wings push.</summary>
    internal const double StormBegins = 1.95, StormRounds = 6.5;
    private static readonly double s_stormBlows = StormBegins + StormIn.Seconds;
    internal static readonly double StormOver = s_stormBlows + StormRounds + StormOut.Seconds;
    internal static readonly IReadOnlyList<double> StormPushes = [.. DragonTables.Moments("storm_in", "pushes").Select(p => p + StormBegins),
        .. DragonTables.Moments("storm", "pushes").Concat(DragonTables.Moments("storm", "pushes").Select(p => p + Storm.Seconds)).Where(p => p < StormRounds).Select(p => p + s_stormBlows),
        .. DragonTables.Moments("storm_out", "pushes").Select(p => p + s_stormBlows + StormRounds)];
    /// <summary>What she does so many seconds after she hangs there for it.</summary>
    internal static DragonClip InTheStorm(double seconds) => seconds < StormBegins ? Hover : seconds < s_stormBlows ? StormIn : seconds < s_stormBlows + StormRounds ? Storm : StormOut;
    /// <summary>In the air, the second at which a gob leaves her mouth; when she strikes out of her dive; and as she bursts out of her crater, when its edge goes and when her hands come down.</summary>
    internal static readonly double LetsGoAt = DragonTables.Moment("spit_air", "spits"), BombStrikes = DragonTables.Moment("bomb_land", "blow"),
        OutBreaks = DragonTables.Moment("bomb_out", "edgeBreaks"), OutStrikes = DragonTables.Moment("bomb_out", "blow");

    /// <summary>In the clip in which she comes down out of the air, the second at which her hind feet strike the ground.</summary>
    internal static readonly double FeetFall = DragonTables.Moment("leap_land", "feetStrike");
    /// <summary>Her leaps: with a long crouch before them, and in her rage with one a fifth shorter. From when she is off the ground it is the same leap, so one sees for as long where she comes down.</summary>
    internal static readonly HuntSpring Leap = Springs("leap_off"), Pounce = Springs("pounce_off");
    internal static HuntSpring Spring(bool raging) => raging ? Pounce : Leap;
    private static HuntSpring Springs(string name) => Of(name, DragonClips.Glide, true) is var off ? new(off, DragonTables.Moment(name, "feetLeave"), off.Seconds + FeetFall, off.Seconds + DragonTables.Moment("leap_land", "rightHandStrikes"),
        off.Seconds + DragonTables.Moment("leap_land", "canLeave"), [.. Row(name).Leap, .. Row("leap_land").Leap.Skip(1).Select(h => h with { At = h.At + (float)off.Seconds })]) : throw new InvalidOperationException();

    /// <summary>Round on her feet, step by step: 20 degrees a second as it was made, under the net; without one the quicker state of it that a tamed one has.</summary>
    internal static DragonClip Turning(bool left, bool free) => (left ? s_turnsLeft : s_turnsRight)[free ? 1 : 0];
    private static readonly DragonClip[] s_turnsLeft = Turns("turn_left"), s_turnsRight = Turns("turn_right");
    private static DragonClip[] Turns(string name) => [Of(name, DragonClips.Glide, true), Of(name, DragonClips.Glide, true) is var clip && clip.Name == name ? clip with { Seconds = clip.Seconds / TurnsQuicker, Fast = TurnsQuicker, Shown = name + "_ridden" } : clip];
    private const float TurnsQuicker = 1.8f;
    /// <summary>A quarter of a circle in four heavy steps.</summary>
    internal static readonly (DragonClip Left, DragonClip Right, double Leaves) Wheels = (Of("turn_step_left", DragonClips.Glide, true), Of("turn_step_right", DragonClips.Glide, true), DragonTables.Moment("turn_step_left", "canLeave"));

    /// <summary>The ways of her own feet.</summary>
    internal static readonly IReadOnlyList<DragonStride> LungeWay = Row("lunge").Walked, WalkInWay = Row("walk_in").Walked, WalkOutWay = Row("walk_out").Walked,
        StalkInWay = Row("stalk_in").Walked, RageWay = Row("rage_bite_left").Walked, RoarHardWay = Row("roar_hard").Walked;
    internal static IReadOnlyList<DragonStride> WheelWay(bool left) => Row(left ? "turn_step_left" : "turn_step_right").Walked;
    /// <summary>The second of a clip at which her feet begin to carry her round.</summary>
    internal static double StepsFrom(IReadOnlyList<DragonStride> walked) => walked.TakeWhile(static w => Math.Abs(w.Turned) < 0.05f).Last().At;
    /// <summary>Metres a second as she walks, and degrees a second she can walk round.</summary>
    internal static readonly (float Speed, float Turns) Pace = (Row("walk").Pace, 14), StalkPace = (Row("stalk").Pace, Row("stalk").Walks.Turns);

    /// <summary>Of the fire under her: from when to when it leaves her mouth, and when all of her comes down on it.</summary>
    internal static readonly (double From, double To) BellyBurns = DragonTables.Span("belly_fire", "blow") ?? throw new InvalidOperationException($"{DragonTables.File} doesn't say when belly_fire burns");
    internal static readonly double BellyFalls = DragonTables.Moment("belly_fire", "breastFalls");
    /// <summary>Of her fire rain, the seconds at which she spits.</summary>
    internal static readonly IReadOnlyList<double> Spits = DragonTables.Moments("spit_up", "spits");
    /// <summary>Struck in the throat her fire bursts in it; and after the last slam she is spent. In both her head hangs where swords reach it, and she does nothing else until then.</summary>
    internal static readonly DragonClip Chokes = Of("chokes", DragonClips.Glide, true), Tired = Of("slam_tired", DragonClips.Glide, true);
    internal static readonly double Choked = DragonTables.Moment("chokes", "canLeave"), Rested = DragonTables.Moment("slam_tired", "canLeave");

    /// <summary>The way her feet take her in a blow that turns her: the wing that sweeps. Empty: she stands in it.</summary>
    internal static IReadOnlyList<DragonStride> WayOf(HuntBlow blow) => HuntStroke.IsSwipe(blow) ? Row(Of(blow).Name).Walked : [];

    private static readonly IReadOnlyDictionary<HuntBlow, HuntTiming> s_blows = new Dictionary<HuntBlow, HuntTiming>
    {
        // The seconds of the old ones as they were measured in the clips: the jaws shut at 1.12, the wing is on the ground from 1.22 to 1.5, her breast is on the ground at 1.27,
        // and between her own hands her jaws go over the ground from 1.0 to 1.4. Jaws and wings are light, and play quicker now than they were made; what moves all of her doesn't.
        [HuntBlow.Bite] = Quick("bite", 1.3f, 1.0, 1.2),
        [HuntBlow.Snaps] = Quick("snap", 1.25f, 1.0, 1.4),
        [HuntBlow.WingLeft] = Quick("wing_left", 1.3f, 1.15, 1.4), [HuntBlow.WingRight] = Quick("wing_right", 1.3f, 1.15, 1.4),
        [HuntBlow.LashLeft] = Made("tail_lash_left"), [HuntBlow.LashRight] = Made("tail_lash_right"), [HuntBlow.LashLeftAgain] = Made("tail_lash_left_back"), [HuntBlow.LashRightAgain] = Made("tail_lash_right_back"),
        [HuntBlow.BiteLeft] = Made("bite_left"), [HuntBlow.BiteRight] = Made("bite_right"), [HuntBlow.ClawLeft] = Made("claw_left"), [HuntBlow.ClawRight] = Made("claw_right"),
        // The second of them can follow itself: the graph has a state of it by another name for that.
        [HuntBlow.Slam] = Made("slam"), [HuntBlow.SlamAgain] = Made("slam_again"), [HuntBlow.SlamLast] = Quick("slam_again", 1, DragonTables.Span("slam_again", "blow")!.Value.From, DragonTables.Span("slam_again", "blow")!.Value.To),
        [HuntBlow.Belly] = Made("belly_fire"),
        [HuntBlow.Rains] = Made("spit_up"), [HuntBlow.Line] = Made("line_breath"), [HuntBlow.SwipeBoth] = Made("swipe_both"), [HuntBlow.Gust] = Made("gust"), [HuntBlow.SnapUp] = Made("snap_up"),
        [HuntBlow.Drops] = new(Blow("drop"), 1.15, 1.35, DragonTables.Moment("drop", "canLeave")),
        [HuntBlow.SwipeLeft] = Made("swipe_left"), [HuntBlow.SwipeRight] = Made("swipe_right"),
        [HuntBlow.KickLeft] = Made("kick_left"), [HuntBlow.KickRight] = Made("kick_right"),
        [HuntBlow.Spit] = DragonTables.Of("spit") is null ? Quick("bite", 1.3f, 1.0, 1.05) : Made("spit"),
        [HuntBlow.Fire] = new(Blow("sweep_fire"), 0, 0, 0), [HuntBlow.FireBack] = new(Blow("sweep_fire_back"), 0, 0, 0),
        [HuntBlow.Lunge] = new(Blow("lunge"), 0, 0, 0), [HuntBlow.Leap] = new(Leap.Off, 0, 0, 0),
        [HuntBlow.RageLeft] = Made("rage_bite_left"), [HuntBlow.RageRight] = Made("rage_bite_right"),
        [HuntBlow.TailSlap] = Made("net_tail_slap"),
    };
    /// <summary>Jaws and claws in her rage: each comes a fifth sooner than it does before (art/dragon/game.py, RAGE).</summary>
    private static readonly IReadOnlyDictionary<HuntBlow, HuntTiming> s_raging = new Dictionary<HuntBlow, HuntTiming>
    {
        [HuntBlow.Bite] = Quick("bite", 1.62f, 1.0, 1.2), [HuntBlow.Snaps] = Quick("snap", 1.56f, 1.0, 1.4),
        [HuntBlow.BiteLeft] = Quicker("bite_left"), [HuntBlow.BiteRight] = Quicker("bite_right"), [HuntBlow.ClawLeft] = Quicker("claw_left"), [HuntBlow.ClawRight] = Quicker("claw_right"),
    };

    internal static DragonClip Of(HuntBlow blow, bool raging = false) => Timing(blow, raging).Clip;
    /// <param name="raging">As she gives it in her rage: only the light ones are quicker then.</param>
    internal static HuntTiming Timing(HuntBlow blow, bool raging = false) => raging && s_raging.TryGetValue(blow, out var quick) ? quick : s_blows[blow];
    /// <summary>One of those that are quicker in her rage.</summary>
    internal static bool IsLight(HuntBlow blow) => s_raging.ContainsKey(blow);
    /// <summary>In a lash the second at which her tail can come back the way it went, and how long after its end it takes until the tail lies behind her again: only an answer comes before that.</summary>
    internal static readonly double LashesBack = DragonTables.Moment("tail_lash_left", "lashesBack");
    /// <summary>Under the net her tail only goes up and down again: how long after it begins to hurt it is on the ground, where one sees and hears it, and where it lies then.</summary>
    internal static readonly double TailFalls = DragonTables.Moment("net_tail_slap", "tailStrikes") - Timing(HuntBlow.TailSlap).From;
    internal static readonly (float From, float To, float Aside) TailLies = Row("net_tail_slap").FallsOn ?? throw new InvalidOperationException($"{DragonTables.File} doesn't say where her tail falls");
    internal static double TailIsHome(HuntBlow blow) => HuntStroke.IsLash(blow) ? Math.Max(DragonTables.Moment(Of(blow).Name, "tailIsHome") - Timing(blow).Leaves, 0) : 0;

    /// <summary>A blow whose clip says itself when it falls.</summary>
    private static HuntTiming Made(string name) => DragonTables.Span(name, "blow") is var (from, to) ? new(Blow(name), from, to, DragonTables.Moment(name, "canLeave"))
        : throw new InvalidOperationException($"{DragonTables.File} doesn't say when {name} strikes");

    /// <summary>One that was made slower than she is now: the graph has a state of it that plays so many times faster (art/dragon/game.py, QUICK).</summary>
    private static HuntTiming Quick(string name, float fast, double from, double to)
    {
        var clip = Blow(name);
        return new(clip with { Seconds = clip.Seconds / fast, Fast = fast, Shown = QuickName(name, fast), Pushes = [.. clip.Pushes.Select(p => p / fast)] }, from / fast, to / fast, DragonTables.Moment(name, "canLeave") / fast);
    }

    private static HuntTiming Quicker(string name) => Quick(name, 1.25f, DragonTables.Span(name, "blow")!.Value.From, DragonTables.Span(name, "blow")!.Value.To);

    internal static string QuickName(string name, float fast) => FormattableString.Invariant($"{name}_x{(int)MathF.Round(fast * 100)}");

    /// <summary>The net is staked to the ground on both sides of her: while it holds, whatever she does has a clip of its own in which nothing of her rises through it (its name with net_ before it), with the same seconds.</summary>
    internal static DragonClip Held(DragonClip clip) => s_held.GetOrAdd(clip, static clip => DragonTables.Of("net_" + clip.Name) is null ? clip
        : clip.Fast == 1 ? Of("net_" + clip.Name, clip, clip.Now) : clip with { Name = "net_" + clip.Name, Shown = "net_" + clip.Shown });
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<DragonClip, DragonClip> s_held = new(ReferenceEqualityComparer.Instance);

    // The rules count the seconds of a blow from now on, whatever she did before it: walking, or shaking off the ropes.
    private static DragonClip Blow(string name) => Of(name, DragonClips.Glide, true);
    private static DragonClipRow Row(string name) => DragonTables.Of(name) ?? throw new InvalidOperationException($"{DragonTables.File} has no clip {name}");

    /// <param name="now">Her body does it already, whatever clip is on.</param>
    private static DragonClip Of(string name, DragonClip until, bool now = false) =>
        DragonTables.Of(name) is { } row ? new(name, row.Seconds, row.Loops, row.Seam) { Pushes = row.Pushes, Flame = row.Flame, Shown = DragonClips.Listed(name), Ends = DragonClips.All.FirstOrDefault(c => c.Name == row.To), Now = now } : until;
}

/// <summary>A leap of hers, in seconds after she begins to crouch for it.</summary>
/// <param name="Off">How she crouches and goes up; from its end on she comes down (<see cref="HuntClips.LeapLand"/>).</param>
/// <param name="LeavesGround">Her feet leave the ground.</param>
/// <param name="ComesDown">Her hind feet are on it again.</param>
/// <param name="AllOfHer">All of her weight comes down with her hands.</param>
/// <param name="Over">From then on she may do something else.</param>
internal sealed record HuntSpring(DragonClip Off, double LeavesGround, double ComesDown, double AllOfHer, double Over, IReadOnlyList<DragonHop> Hops)
{
    /// <summary>Where she is in it: the share of its way she has behind her, and metres up.</summary>
    internal (float Share, float Up) Hop(double seconds)
    {
        var (a, b, share) = DragonTables.Between(Hops, static h => h.At, seconds);
        return (float.Lerp(a.Share, b.Share, share), float.Lerp(a.Up, b.Up, share));
    }
}
