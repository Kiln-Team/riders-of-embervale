// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What a flying animal can show in the air, and for leaving and meeting the ground. These are roles: its file says which state of its graph shows each one
/// (parts.flies.looks), and one it doesn't name is never shown (<see cref="AirLooks.Shows"/>).
/// </summary>
internal enum AirLook
{
    Glide, Flap, FlapHard, Hover, Brake,
    /// <summary>The fast dive, wings half closed.</summary>
    Stoop,
    /// <summary>Played once, from one way of beating the wings into another.</summary>
    HoverOff, Harder, Easier, ReinIn,
    /// <summary>Played once: out of the glide into the fast dive, and back.</summary>
    Tuck, Unfurl,
    /// <summary>One strong beat upward, for a key, out of any look in the air. Two names for the same clips, because a look that is already shown can't begin again: <see cref="AirLooks.Surge"/>.</summary>
    SurgeUp, SurgeAgain,
    /// <summary>Played once: into the air out of its own leap, a moment after that began.</summary>
    LeapFly,
    /// <summary>Played once: round the long axis, out of the glide and into it. The turning itself has to be ordered: <see cref="AirLooks.Turned"/>.</summary>
    RollLeft, RollRight,
    TakeOff, Landing, TakeOffRun, TouchDownRun,
    /// <summary>Played once: a blow taken in the air, out of any look with open wings; they beat on. Two names, as for the strong beat: <see cref="AirLooks.Hit"/>.</summary>
    HitAir, HitAirAgain,
    /// <summary>Played once: into the ground, as the feet reach it, out of any look. At speed along it, or straight down: <see cref="AirLooks.CrashOf"/>. It stands again at the end.</summary>
    Crash, CrashDown,
    /// <summary>Played once: out of deep water with the first strong beat, and into it with the feet first, as they touch it. After that one the animal swims.</summary>
    WaterOff, WaterIn,
    /// <summary>Round and round in rising air, the wings as wide as they go: a glide of its own.</summary>
    Soar,
}

/// <summary>One look: what is in its clips, in seconds and degrees.</summary>
/// <param name="Name">Its state in the animal's graph.</param>
/// <param name="Seconds">The clip's length.</param>
/// <param name="Loops">Whether it goes round. One that doesn't holds its last frame.</param>
/// <param name="BlendIn">In how many seconds the graph fades it in, evenly.</param>
internal sealed record AirState(string Name, double Seconds, bool Loops, double BlendIn)
{
    /// <summary>What the graph calls it: for ActorAnimations.SetLocomotionStates.</summary>
    internal uint Id { get; } = PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, Name));
    /// <summary>It stays at least so long, or the animal flutters between two looks.</summary>
    internal double Hold { get; init; }
    /// <summary>One beat of the wings; 0: it has none.</summary>
    internal double BeatSeconds { get; init; }
    /// <summary>Where in a beat the clip begins, 0 to 1.</summary>
    internal double BeatAtStart { get; init; }
    /// <summary>The part of a beat in which it may be left, except to brake.</summary>
    internal double LeaveFrom { get; init; }
    internal double LeaveTo { get; init; } = 1;
    /// <summary>For what plays once: seconds after which the next look is shown. Later does no harm.</summary>
    internal double GoOverAt { get; init; }
    /// <summary>For a link: the look it leaves and the look it leads to.</summary>
    internal AirLook? From { get; init; }
    internal AirLook? Into { get; init; }
    /// <summary>For a link that may also lead into another one, and when it goes over into that.</summary>
    internal (AirLook Link, double At)? Sooner { get; init; }
    /// <summary>In how many seconds the ordered lean goes over into this look's. As long as the picture, but for a look that comes quicker than a body can turn.</summary>
    internal double LeanIn { get => field > 0 ? field : BlendIn; init; }
    /// <summary>Degrees it leans to the side at turn 1.</summary>
    internal double Bank { get; init; }
    /// <summary>Degrees its nose is up, by the climb.</summary>
    internal (double Climb, double Degrees)[] Nose { get; init; } = [];
    /// <summary>For a link: how much of the lean is the next look's, by the seconds since it began.</summary>
    internal (double Seconds, double Share)[] LeanAt { get; init; } = [];
    /// <summary>For a move on the spot: metres a second the body has to go up, by the seconds since it began. The feet count on it.</summary>
    internal (double Seconds, double Up)[] BodyUp { get; init; } = [];

    /// <summary>For a roll: to which side, 1 is right.</summary>
    internal int Side { get; init; }

    /// <summary>Where in a beat the wings are, 0 to 1, <paramref name="since"/> seconds after the look began; 0 for one that has none.</summary>
    internal double Beat(double since) => BeatSeconds > 0 ? (BeatAtStart + since / BeatSeconds) % 1 : 0;

    /// <summary>May the wings stop beating now? <paramref name="since"/>: seconds since the look began.</summary>
    internal bool MayLeave(double since)
    {
        if (BeatSeconds <= 0) return true;
        var beat = Beat(since);
        return beat >= LeaveFrom && beat <= LeaveTo;
    }
}

/// <summary>
/// What the flight has to know of one animal's clips: which looks it has and their moments (parts.flies.looks in its file). The numbers are made with the clips.
/// What is the same for every animal, the graph's numbers and the player's own, is static.
/// </summary>
internal sealed class AirLooks
{
    /// <summary>The number in the graph for how steeply it flies, -1 to 1: kiln-warhorse:input/climb. It belongs beside <see cref="HorseTurns.Turn"/>.</summary>
    internal static readonly uint Climb = PlayerAnimStates.IdOf(new Guid("ac528341-bf29-583e-b79b-68b301561917"));

    // --------------------------------------------------------------------------------------------- what a flyer has

    /// <summary>
    /// What a flyer has to have, what it may leave out, and what is shown then, one line for each <see cref="AirLook"/> in its order: the name in the file, and
    /// what stands in (null: it is no flyer without it). What that costs it beside the picture, a boost, a roll, a start from the water, is for the flight to see (<see cref="Has"/>).
    /// </summary>
    private static readonly (string Name, AirLook? Instead)[] Roles =
    [
        ("glide", null), ("flap", null),
        ("flap_hard", AirLook.Flap),        // no boost
        ("hover", AirLook.Brake),           // it can't stand in the air
        ("brake", AirLook.Glide),
        ("stoop", AirLook.Glide),           // it dives in the glide
        ("hover_off", AirLook.Flap), ("harder", AirLook.FlapHard), ("easier", AirLook.Flap), ("rein_in", AirLook.Brake), ("tuck", AirLook.Stoop), ("unfurl", AirLook.Glide),
        ("surge_up", AirLook.Flap), ("surge_again", AirLook.Flap),
        ("leap_fly", AirLook.Flap),
        ("roll_left", AirLook.Glide), ("roll_right", AirLook.Glide),
        ("takeoff", null), ("landing", null), ("takeoff_run", null), ("touchdown_run", null),
        ("hit_air", AirLook.Flap), ("hit_air_again", AirLook.Flap),
        ("crash", null), ("crash_down", null),
        ("water_off", AirLook.LeapFly),     // it can't start from deep water
        ("water_in", AirLook.Brake),        // into the water as into the swim
        ("soar", AirLook.Glide),
    ];

    /// <summary>Two names for one movement: where one is missing, the other one does.</summary>
    private static AirLook? Twin(AirLook look) => look switch
    {
        AirLook.SurgeUp => AirLook.SurgeAgain, AirLook.SurgeAgain => AirLook.SurgeUp,
        AirLook.HitAir => AirLook.HitAirAgain, AirLook.HitAirAgain => AirLook.HitAir,
        _ => null,
    };

    private readonly AirState?[] _states = new AirState?[Roles.Length];
    private readonly Dictionary<uint, AirLook> _shown = [];

    /// <summary>Whether its clips are there. A look that isn't may not be shown: the graph would stay in the one before.</summary>
    internal bool Has(AirLook look) => _states[(int)look] is not null;
    internal AirState Of(AirLook look) => _states[(int)look] ?? throw new ArgumentOutOfRangeException(nameof(look), look, "this look has no clips");
    internal IEnumerable<AirLook> All => Enum.GetValues<AirLook>().Where(Has);
    /// <summary>The states of its graph for them.</summary>
    internal IEnumerable<uint> Ids => All.Select(look => Of(look).Id);
    /// <summary>The look that a state of its graph is, or null on the ground.</summary>
    internal AirLook? Shown(uint state) => _shown.TryGetValue(state, out var look) ? look : null;

    /// <summary>What is shown when this look is wished: itself, or what stands in for it. Nothing else may be handed to the graph.</summary>
    internal AirLook Shows(AirLook wished)
    {
        while (!Has(wished)) wished = Twin(wished) is { } twin && Has(twin) ? twin : Roles[(int)wished].Instead!.Value;
        return wished;
    }

    /// <summary>It has a strong beat for a key.</summary>
    internal bool Surges => Has(AirLook.SurgeUp) || Has(AirLook.SurgeAgain);

    // ----------------------------------------------------------------------------------------------- its numbers

    /// <summary>What the body turns about when it leans, in its own axes: x right, y up, z forward, metres.</summary>
    internal Vector3 Pivot { get; }
    /// <summary>Per second: how fast the reins give way to a new wish, before the springs.</summary>
    internal double Rein { get; }
    internal double TurnSpring { get; }
    internal double ClimbSpring { get; }
    /// <summary>The graph's numbers are this far behind what is wanted, in seconds; so it is asked for as much sooner.</summary>
    internal double SpringLead { get; }
    /// <summary>Degrees of the nose at climb 1.</summary>
    internal double NoseUp { get; }
    /// <summary>Degrees of the nose below level at climb -1.</summary>
    internal double NoseDown { get; }
    /// <summary>The nose follows the way beyond the steepest clip, so much of it, and so far.</summary>
    internal double Beyond { get; }
    internal double SteepestDown { get; }
    internal double SteepestUp { get; }
    /// <summary>Degrees its nose goes up for each metre a second that a push lifts it, and at the most.</summary>
    internal double LiftNose { get; }
    internal double LiftNoseMost { get; }
    /// <summary>Degrees a second at turn 1 in the hover.</summary>
    internal double HoverTurnRate { get; }
    /// <summary>Metres a second at climb 1 in the hover.</summary>
    internal double HoverRise { get; }
    /// <summary>Metres a second at climb -1 in the hover.</summary>
    internal double HoverSink { get; }
    /// <summary>Seconds in which the rider goes from one of its poses in the air into the next. Kiln's own .15 throws their head about.</summary>
    internal double RiderBlendIn { get; }
    /// <summary>Seconds into the take-off from a stand at which the feet leave the ground.</summary>
    internal double HoovesLeave { get; }
    /// <summary>Metres a second over the ground of the legs in takeoff_run.</summary>
    internal double TakeOffSpeed { get; }
    /// <summary>Metres over the ground at which the landing on the spot begins.</summary>
    internal double LandingFrom { get; }
    /// <summary>As high it may begin; what is more than <see cref="LandingFrom"/> goes in its first .6 seconds.</summary>
    internal double LandingUpTo { get; }
    /// <summary>Metres a second over the ground of the legs in touchdown_run.</summary>
    internal double TouchDownSpeed { get; }
    /// <summary>Metres over the ground below which those legs begin to run.</summary>
    internal double TouchDownBelow { get; }
    /// <summary>Metres a second down for each metre of height, on the way to a touchdown at a run.</summary>
    internal double SinkPerMetre { get; }
    internal double SinkAtLeast { get; }

    /// <summary>Seconds after which the next strong beat may follow: its first picture is where this one is then, so many of them are one long movement. And after which the wings may stay open instead.</summary>
    internal double SurgeAgainAfter { get; }
    internal double SurgeGlidesFrom { get; }
    /// <summary>Seconds into it at which the wings press hardest, and between which they press at all.</summary>
    internal double SurgePressesAt { get; }
    internal double SurgePressesFrom { get; }
    internal double SurgePressesTo { get; }
    /// <summary>The same beat comes so much later in <see cref="AirLook.LeapFly"/>.</summary>
    internal double LeapPressesLater { get; }
    /// <summary>And so much later in <see cref="AirLook.WaterOff"/>: the wings come up out of the wet first.</summary>
    internal double WaterPressesLater { get; }
    /// <summary>Seconds into a look that begins the boost at which its first stroke presses hardest.</summary>
    internal double BoostPressesInHarder { get; }
    internal double BoostPressesInFlapHard { get; }
    /// <summary>Seconds after which the wings have caught a blow: from here on it may go over into the glide or into anything that is not flapping.</summary>
    internal double HitCaughtAt { get; }
    /// <summary>Not sooner than this after a blow another one shows: before that the wings have not caught it yet, and it would only twitch.</summary>
    internal double HitAgainAfter { get; }
    /// <summary>Slower over the ground than this it doesn't skid.</summary>
    internal double CrashAlong { get; }
    /// <summary>Seconds into both crashes at which the breast hits the ground, and at which it stands again and may do anything else.</summary>
    internal double CrashHits { get; }
    internal double CrashStands { get; }
    /// <summary>Metres that it skids at the most: about its own length. And for how many seconds.</summary>
    internal double SlideMost { get; }
    internal double SlideSeconds { get; }

    // What it wants to show by how it flies (AirShow). Metres a second unless it says otherwise.
    /// <summary>Hovering, it brakes until it is slower than this.</summary>
    internal double HoverBrakesOver { get; }
    /// <summary>Its wings brake above this speed.</summary>
    internal double BrakesOver { get; }
    /// <summary>Flying with its own strength it beats hard above this speed.</summary>
    internal double HardOver { get; }
    /// <summary>A strong beat ends in a glide, but below this speed in the flap.</summary>
    internal double BeatEndsBelow { get; }
    /// <summary>It flaps while a push lifts it by more than this, or less while the rider asks for beats.</summary>
    internal double LiftFlaps { get; }
    internal double HeldLiftFlaps { get; }
    /// <summary>Slower than this it flaps rather than glides, while it doesn't sink.</summary>
    internal double FlapsBelow { get; }
    /// <summary>The wings close in a dive from this speed on and this steep (degrees), and open again below that one, or as it comes level.</summary>
    internal double StoopsAt { get; }
    internal double StoopsStill { get; }
    internal double StoopsDown { get; }
    internal double StoopsDownStill { get; }
    /// <summary>So far into closing them they have to be opened again; before that they are as good as open.</summary>
    internal double Tucked { get; }

    /// <summary>How far it may be drawn ahead of the server on its rider's screen.</summary>
    internal AirLeadLimits LeadLimits { get; }
    /// <summary>How its hind legs hang behind the body in the air; null: they don't.</summary>
    internal HindHang? Hind { get; }

    /// <summary>parts.flies.looks of its file. What belongs to a look it hasn't got needn't be said there, and is 0.</summary>
    internal AirLooks(MountPart looks)
    {
        Read(looks["roles"]);       // first: which numbers it has to say depends on them
        // Said without its look (a file that is like another one's), a number is read all the same.
        double When(bool has, string name) => has || looks.Has(name) ? looks.Number(name) : 0;
        var (hovers, stoops, boosts) = (Has(AirLook.Hover), Has(AirLook.Stoop), Has(AirLook.FlapHard));
        var hit = Has(AirLook.HitAir) || Has(AirLook.HitAirAgain);
        Pivot = looks.Place("pivot");
        (Rein, TurnSpring, ClimbSpring, SpringLead) = (looks.Number("rein"), looks.Number("turn_spring"), looks.Number("climb_spring"), looks.Number("spring_lead"));
        (NoseUp, NoseDown, Beyond) = (looks.Number("nose_up"), looks.Number("nose_down"), looks.Number("beyond"));
        (SteepestDown, SteepestUp, LiftNose, LiftNoseMost) = (looks.Number("steepest_down"), looks.Number("steepest_up"), looks.Number("lift_nose"), looks.Number("lift_nose_most"));
        (HoverTurnRate, HoverRise, HoverSink, RiderBlendIn) = (When(hovers, "hover_turn_rate"), When(hovers, "hover_rise"), When(hovers, "hover_sink"), looks.Number("rider_blend_in"));
        (HoovesLeave, TakeOffSpeed, LandingFrom, LandingUpTo) = (looks.Number("hooves_leave"), looks.Number("take_off_speed"), looks.Number("landing_from"), looks.Number("landing_up_to"));
        (TouchDownSpeed, TouchDownBelow, SinkPerMetre, SinkAtLeast) = (looks.Number("touch_down_speed"), looks.Number("touch_down_below"), looks.Number("sink_per_metre"), looks.Number("sink_at_least"));
        // The first stroke of a boost is spread as the strong beat presses (Wings.StrokeHalf): with a boost these two are needed too.
        (SurgePressesFrom, SurgePressesAt, SurgePressesTo) = (When(Surges || boosts, "surge_presses_from"), When(Surges || boosts, "surge_presses_at"), When(Surges, "surge_presses_to"));
        if ((Surges || boosts) && !(SurgePressesAt > SurgePressesFrom)) throw looks.Wrong("surge_presses_at", "has to come after surge_presses_from");
        if (Surges && !(SurgePressesTo > SurgePressesFrom)) throw looks.Wrong("surge_presses_to", "has to come after surge_presses_from");
        (SurgeAgainAfter, SurgeGlidesFrom, LeapPressesLater, WaterPressesLater) = (When(Surges, "surge_again_after"), When(Surges, "surge_glides_from"), When(Surges, "leap_presses_later"), When(Surges, "water_presses_later"));
        (BoostPressesInHarder, BoostPressesInFlapHard) = (When(Has(AirLook.Harder), "boost_presses_in_harder"), When(boosts, "boost_presses_in_flap_hard"));
        (HitCaughtAt, HitAgainAfter) = (When(hit, "hit_caught_at"), When(hit, "hit_again_after"));
        (CrashAlong, CrashHits, CrashStands, SlideMost, SlideSeconds) = (looks.Number("crash_along"), looks.Number("crash_hits"), looks.Number("crash_stands"), looks.Number("slide_most"), looks.Number("slide_seconds"));
        (HoverBrakesOver, BrakesOver, HardOver, BeatEndsBelow) = (When(hovers, "hover_brakes_over"), looks.Number("brakes_over"), looks.Number("hard_over"), When(Surges, "beat_ends_below"));
        (LiftFlaps, HeldLiftFlaps, FlapsBelow, Tucked) = (looks.Number("lift_flaps"), looks.Number("held_lift_flaps"), looks.Number("flaps_below"), When(stoops, "tucked"));
        (StoopsAt, StoopsStill, StoopsDown, StoopsDownStill) = (When(stoops, "stoops_at"), When(stoops, "stoops_still"), When(stoops, "stoops_down"), When(stoops, "stoops_down_still"));
        var lead = looks["lead"];
        LeadLimits = new(lead.Number("bank"), lead.Number("nose"), lead.Number("view_for_all"), lead.Number("answers"), NoseUp + Beyond * SteepestUp, NoseDown + Beyond * SteepestDown, Pivot);
        Hind = looks.Find("hind_legs") is { } hind ? HindHang.Read(hind) with { Lent = hind.Flag("lent", false) ? All.Where(Hanging).Select(look => Of(look).Id).ToHashSet() : null } : null;
    }

    /// <summary>The roles: each look it has, by its name. One that isn't there, or says <c>false</c>, it hasn't got.</summary>
    private void Read(MountPart roles)
    {
        foreach (var name in roles.Names)
            if (!name.EndsWith("comment", StringComparison.Ordinal) && !Array.Exists(Roles, role => role.Name == name)) throw roles.Wrong(name, "is no look");
        for (var i = 0; i < Roles.Length; i++)
        {
            if (roles.Find(Roles[i].Name) is not { } role) continue;
            var loops = role.Flag("loops", false);
            var (from, to) = role.Has("leave") ? role.Two("leave") : (0, 1);
            var state = new AirState(role.Text("clip"), role.Number("seconds"), loops, role.Number("blend_in"))
            {
                Hold = role.Number("hold", 0),
                BeatSeconds = role.Number("beat_seconds", 0),
                BeatAtStart = role.Number("beat_at_start", 0),
                LeaveFrom = from,
                LeaveTo = to,
                // What plays once has to say when it is over.
                GoOverAt = loops ? role.Number("go_over_at", 0) : role.Number("go_over_at"),
                From = role.Has("from") ? Named(role, "from") : null,
                Into = role.Has("into") ? Named(role, "into") : null,
                Sooner = role.Find("sooner") is { } sooner ? (Named(sooner, "link"), sooner.Number("at")) : null,
                LeanIn = role.Number("lean_in", 0),
                Bank = role.Number("bank", 0),
                Nose = role.Has("nose") ? Table(role, "nose") : [],
                LeanAt = role.Has("lean_at") ? Table(role, "lean_at") : [],
                BodyUp = role.Has("body_up") ? Table(role, "body_up") : [],
                Side = role.Has("side") ? role.Whole("side") : 0,
            };
            _states[i] = state;
            _shown.TryAdd(state.Id, (AirLook)i);
        }

        var missing = Enumerable.Range(0, Roles.Length).Where(i => Roles[i].Instead is null && _states[i] is null).Select(i => Roles[i].Name).ToArray();
        if (missing.Length > 0) throw roles.Wrong(missing[0], $"is missing, and nothing can stand in for it (without one of these it is no flyer: {string.Join(", ", missing)})");
        foreach (var look in All) Check(roles, look, Of(look));
    }

    /// <summary>Whether its feet have nothing to do in it but hang: not as it leaves the ground, comes down or is in the water.</summary>
    internal static bool Hanging(AirLook look) => look is AirLook.Glide or AirLook.Soar or AirLook.Flap or AirLook.FlapHard or AirLook.Hover or AirLook.Brake or AirLook.Stoop
        or AirLook.HoverOff or AirLook.Harder or AirLook.Easier or AirLook.ReinIn or AirLook.Tuck or AirLook.Unfurl or AirLook.SurgeUp or AirLook.SurgeAgain
        or AirLook.RollLeft or AirLook.RollRight or AirLook.HitAir or AirLook.HitAirAgain;

    /// <summary>What one of them needs of the others.</summary>
    private void Check(MountPart roles, AirLook look, AirState state)
    {
        var name = Roles[(int)look].Name;
        if (look is AirLook.HoverOff or AirLook.Harder or AirLook.Easier or AirLook.ReinIn or AirLook.Tuck or AirLook.Unfurl && (state.From is null || state.Into is null))
            throw roles.Wrong(name, "is a link: it needs from and into");
        foreach (var (end, to) in new[] { ("from", state.From), ("into", state.Into) })
            if (to is { } other && !Has(other)) throw roles.Wrong(name, $"is a link without its {end}: there is no {Roles[(int)other].Name}");
        if (state.From is not null && (state.Into is null || state.LeanAt.Length == 0)) throw roles.Wrong(name, "is a link: it needs into and lean_at");
        if (look is AirLook.TakeOff or AirLook.Landing && state.BodyUp.Length == 0) throw roles.Wrong(name, "needs body_up");
        if (look is AirLook.RollLeft or AirLook.RollRight && state.Side is not (-1 or 1)) throw roles.Wrong(name, "needs a side, -1 or 1");
    }

    private static AirLook Named(MountPart part, string name)
    {
        var word = part.Text(name);
        var at = Array.FindIndex(Roles, role => role.Name == word);
        return at >= 0 ? (AirLook)at : throw part.Wrong(name, $"names {word}, which is no look");
    }

    private static (double, double)[] Table(MountPart part, string name) => [.. part.Rows(name, 2).Select(row => (row[0], row[1]))];

    // --------------------------------------------------------------------------------------------- what follows

    /// <summary>Degrees the body leans in this look: the nose up, and over to the right. No link and no move: <see cref="Lean(AirLook, double, double, double)"/>.</summary>
    internal (double Nose, double Roll) Lean(AirLook look, double turn, double climb)
    {
        var state = Of(look);
        return (state.Nose.Length == 0 ? 0 : At(state.Nose, climb), state.Nose.Length == 0 ? 0 : Math.Clamp(turn, -1, 1) * state.Bank);
    }

    /// <summary>The same for any look, <paramref name="since"/> seconds after it began. Those from and to the ground carry their lean themselves.</summary>
    internal (double Nose, double Roll) Lean(AirLook look, double turn, double climb, double since)
    {
        if (Of(look) is not { From: { } from, Into: { } into }) return Lean(look, turn, climb);
        var (a, b, share) = (Lean(from, turn, climb), Lean(into, turn, climb), LeanShare(look, since));
        return (a.Nose + (b.Nose - a.Nose) * share, a.Roll + (b.Roll - a.Roll) * share);
    }

    /// <summary>How much of the lean is already that of the look a link leads to, 0 to 1.</summary>
    internal double LeanShare(AirLook link, double seconds) => At(Of(link).LeanAt, seconds);

    /// <summary>Metres a second the body goes up in a take-off or landing on the spot, <paramref name="seconds"/> after the clip began.</summary>
    internal double BodyUp(AirLook move, double seconds) => At(Of(move).BodyUp, seconds);

    /// <summary>How far the body has to move, in its own axes and level, so that a lean turns the animal about its middle and not about its feet. The change of it belongs in the ordered velocity, turned by the heading.</summary>
    internal Vector3 Offset(double nose, double roll)
    {
        var lean = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-nose * Math.PI / 180)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(-roll * Math.PI / 180));
        return (Pivot - Vector3.Transform(Pivot, lean)) with { Y = 0 };
    }

    /// <summary>The next strong beat upward, whatever is shown now.</summary>
    internal static AirLook Surge(AirLook now) => now == AirLook.SurgeUp ? AirLook.SurgeAgain : AirLook.SurgeUp;
    /// <summary>Seconds that the strong beat in this look comes later than the one for a key.</summary>
    internal double Later(AirLook look) => look switch { AirLook.LeapFly => LeapPressesLater, AirLook.WaterOff => WaterPressesLater, _ => 0 };

    /// <summary>How much of its push a strong beat has given the body <paramref name="since"/> seconds after its look began, 0 to 1: it swells and dies away with the wings, without an edge. 1 for a look that has none.</summary>
    internal double Pressed(AirLook look, double since)
    {
        // Without a strong beat there are no moments to go by: a leap's push comes at once then.
        if (look is not (AirLook.SurgeUp or AirLook.SurgeAgain or AirLook.LeapFly or AirLook.WaterOff) || SurgePressesTo <= SurgePressesFrom) return 1;
        var part = Math.Clamp((since - SurgePressesFrom - Later(look)) / (SurgePressesTo - SurgePressesFrom), 0, 1);
        return part * part * part * (part * (part * 6 - 15) + 10);
    }

    /// <summary>Whether that is a look of the boost: the fast beats, for as long as the rider asks for speed.</summary>
    internal static bool Boosts(AirLook? look) => look is AirLook.Harder or AirLook.FlapHard;
    /// <summary>Seconds into a look that begins the boost at which its first stroke presses hardest.</summary>
    internal double BoostPressesAt(AirLook look) => look == AirLook.Harder ? BoostPressesInHarder : BoostPressesInFlapHard;

    /// <summary>The next blow that shows, whatever is shown now. Not sooner than <see cref="HitAgainAfter"/> after the last one.</summary>
    internal static AirLook Hit(AirLook now) => now == AirLook.HitAir ? AirLook.HitAirAgain : AirLook.HitAir;
    /// <summary>Whether a blow may show now. With closed wings, in a roll, in a strong beat and near the ground something else matters more than it.</summary>
    internal static bool ShowsHit(AirLook now) => now is AirLook.Glide or AirLook.Soar or AirLook.Flap or AirLook.FlapHard or AirLook.Hover or AirLook.Brake or AirLook.HoverOff or AirLook.Harder or AirLook.Easier or AirLook.ReinIn or AirLook.HitAir or AirLook.HitAirAgain;

    /// <summary>The crash for a body that comes down with these metres per second, over the ground and downward.</summary>
    internal AirLook CrashOf(double along, double down) => along >= CrashAlong && along >= 0.5 * down ? AirLook.Crash : AirLook.CrashDown;

    /// <summary>Metres that the body has gone on along the ground <paramref name="since"/> seconds after it hit it with the speed <paramref name="along"/>: that speed at first, then less and less, and none at the end.</summary>
    internal double Slid(AirLook crash, double along, double since)
    {
        if (crash != AirLook.Crash) return 0;
        var left = 1 - Math.Clamp(since / SlideSeconds, 0, 1);
        return Math.Min(SlideMost, along * SlideSeconds / 3) * (1 - left * left * left);
    }

    /// <summary>The roll to that side, 1 is right.</summary>
    internal static AirLook Roll(int side) => side < 0 ? AirLook.RollLeft : AirLook.RollRight;

    /// <summary>Degrees to the right that a roll has turned the body, <paramref name="seconds"/> after it began, on top of its lean: 0 to 360 or -360. The wings in the clip throw and catch it to this very curve.</summary>
    internal double Turned(AirLook roll, double seconds)
    {
        var part = Math.Clamp(seconds / Of(roll).GoOverAt, 0, 1);
        return Of(roll).Side * 360 * part * part * part * (part * (part * 6 - 15) + 10);
    }

    private static double At((double At, double Value)[] rows, double at)
    {
        for (var i = 1; i < rows.Length; i++)
            if (at < rows[i].At) return rows[i - 1].Value + (rows[i].Value - rows[i - 1].Value) * Math.Max(0, at - rows[i - 1].At) / (rows[i].At - rows[i - 1].At);
        return rows[^1].Value;
    }

    // ------------------------------------------------------------------------------------------------------------ the rider

    /// <summary>The rider's poses in the air begin with this.</summary>
    internal const string Seats = "saddle_air_";
    /// <summary>From which turn, climb and dive on they sit in the pose for it, and below which they leave it again.</summary>
    internal const double Turns = .4, TurnsStill = .25;
    private const double Climbs = .5, ClimbsStill = .35, Dives = .35, DivesStill = .2;
    /// <summary>Seconds after the beginning of a flapping loop in which the rider may go into another pose of it: both begin with the same beat.</summary>
    private const double InStep = .067;

    /// <summary>The pose of each look that has one of its own, without <see cref="Seats"/> and in the order they are made in; a link has that of where it leads, and all others that of the glide.</summary>
    private static readonly (AirLook Look, string Pose)[] Sits =
    [
        (AirLook.Glide, "glide"), (AirLook.Flap, "flap"), (AirLook.FlapHard, "hard"), (AirLook.Hover, "hover"), (AirLook.Brake, "brake"), (AirLook.Stoop, "stoop"),
        (AirLook.TakeOff, "takeoff"), (AirLook.Landing, "landing"), (AirLook.TakeOffRun, "offrun"), (AirLook.TouchDownRun, "downrun"), (AirLook.SurgeUp, "surge"), (AirLook.SurgeAgain, "again"),
        (AirLook.LeapFly, "leap"), (AirLook.HitAir, "struck"), (AirLook.HitAirAgain, "struck_again"), (AirLook.Crash, "crash"), (AirLook.CrashDown, "crash_down"),
        (AirLook.WaterOff, "wateroff"), (AirLook.WaterIn, "waterin"), (AirLook.RollLeft, "roll_left"), (AirLook.RollRight, "roll_right"),
    ];

    private static string PoseOf(AirLook look)
    {
        foreach (var (of, pose) in Sits)
            if (of == look) return Seats + pose;
        return Seats + "glide";
    }

    /// <summary>All poses its rider needs: those of the looks it has. In a flapping look and the glide they lean five ways, braking and diving three.</summary>
    internal IEnumerable<string> RiderSeats => Sits.Where(sit => Has(sit.Look)).SelectMany(sit => sit.Look switch
    {
        AirLook.Glide or AirLook.Flap or AirLook.FlapHard or AirLook.Hover => new[] { sit.Pose, sit.Pose + RiderPose.ToTheLeft, sit.Pose + RiderPose.ToTheRight, sit.Pose + Up, sit.Pose + Down },
        AirLook.Brake or AirLook.Stoop => [sit.Pose, sit.Pose + RiderPose.ToTheLeft, sit.Pose + RiderPose.ToTheRight],
        _ => [sit.Pose],
    }).Select(pose => Seats + pose);

    /// <summary>Whether a pose of the rider is one for the air.</summary>
    internal static bool IsSeat(string pose) => pose.StartsWith(Seats, StringComparison.Ordinal) || pose.StartsWith(WildPoses.InTheAir, StringComparison.Ordinal);

    /// <summary>The rider's pose. In a link they sit already as in the look it leads to.</summary>
    /// <param name="look">What the animal shows.</param>
    /// <param name="turn">The graph's number.</param>
    /// <param name="climb">The graph's number.</param>
    /// <param name="now">The pose they are in.</param>
    /// <param name="since">Seconds since the look began: in a flapping look they change only as its loop begins, or they fall out of step with the beat.</param>
    internal string Seat(AirLook look, double turn, double climb, string now, double since = 0)
    {
        if (look is AirLook.SurgeUp or AirLook.SurgeAgain or AirLook.HitAir or AirLook.HitAirAgain or AirLook.LeapFly or AirLook.WaterOff or AirLook.WaterIn
            or AirLook.Crash or AirLook.CrashDown or AirLook.RollLeft or AirLook.RollRight) return PoseOf(look);
        if (Of(look).Into is { } into) look = into;
        var root = PoseOf(look);
        if (look is AirLook.TakeOff or AirLook.Landing or AirLook.TakeOffRun or AirLook.TouchDownRun) return root;
        var state = Of(look);
        var here = now == root || now.StartsWith(root + "_", StringComparison.Ordinal);
        var (side, steep) = (Math.Abs(turn), Math.Abs(climb));
        var aside = side > (here && now.EndsWith(turn < 0 ? RiderPose.ToTheLeft : RiderPose.ToTheRight, StringComparison.Ordinal) ? TurnsStill : Turns);
        var upOrDown = look is not (AirLook.Brake or AirLook.Stoop) && (climb > 0 ? climb > (now == root + Up ? ClimbsStill : Climbs) : -climb > (now == root + Down ? DivesStill : Dives));
        var wanted = root + (aside && (!upOrDown || side >= steep) ? turn < 0 ? RiderPose.ToTheLeft : RiderPose.ToTheRight : upOrDown ? climb > 0 ? Up : Down : "");
        return here && wanted != now && state.BeatSeconds > 0 && since % state.Seconds > InStep ? now : wanted;
    }

    internal const string Up = "_up", Down = "_down";
}
