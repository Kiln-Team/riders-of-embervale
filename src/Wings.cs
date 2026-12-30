// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// Every number of how one animal flies (parts.flies.wings in its file), in one place, as <see cref="Reins"/> has the horse's. Metres, seconds, degrees.
/// Speed is earned: a dive builds it, a climb trades it for height, and it lasts.
/// </summary>
internal sealed class Wings
{
    // ---- the player's and the game's: the same for every animal
    /// <summary>The camera looks a little down at a rider who wants to fly level: this is level, and so much to both sides of it still is.</summary>
    internal const double LevelLook = -6, LevelSlack = 3;
    /// <summary>Jump held so long is a take-off; let go sooner it is a jump.</summary>
    internal const double HoldFor = 0.2;
    /// <summary>No touchdown is asked for again so soon after the ground was no place for one.</summary>
    internal const double TouchDownAgain = 1.5;
    /// <summary>Held on the ground with so many m/s while it runs or slides there.</summary>
    internal const double Press = 2;

    private readonly AirLooks _looks;

    // ---- what it can do: what it has no clips for, it can't (the picture has its own stand-ins, AirLooks.Shows)
    /// <summary>It stands in the air, and comes down on the spot.</summary>
    internal bool CanHover => _looks.Has(AirLook.Hover);
    internal bool CanBoost => _looks.Has(AirLook.FlapHard);
    /// <summary>Jump in the air is one strong beat upward.</summary>
    internal bool CanBeat => _looks.Surges;
    internal bool CanRoll => _looks.Has(AirLook.RollLeft) && _looks.Has(AirLook.RollRight);
    internal bool CanStartFromWater => _looks.Has(AirLook.WaterOff);

    // ---- speed along the way it flies
    /// <summary>The slowest glide, the one a level glide settles at, the most under its own power as it climbs out after a take-off and downhill, and the most in a dive.</summary>
    internal double Slowest { get; }
    internal double Settles { get; }
    internal double Powered { get; private set; }
    internal double Fastest { get; private set; }
    /// <summary>What it pays for the air's part, as a share of <see cref="AirToll.Air"/>. The air takes more from a faster one: at its own top speed each pays the same, or a good gift
    /// for speed would cost it the breath that a good stamina gives.</summary>
    internal double AirPays { get; private set; } = 1;
    /// <summary>The share of what it has over <see cref="Settles"/> that the air takes each second.</summary>
    internal double Drag { get; }
    /// <summary>The same below it: how soon a slow one gathers speed again.</summary>
    internal double Gathers { get; }
    /// <summary>What a dive straight down adds and a climb straight up costs, in m/s².</summary>
    internal double Pull { get; }
    /// <summary>From the first of these speeds on the air holds a dive back, at the second in full.</summary>
    internal double HoldsFrom { get; private set; }
    internal double HoldsAt { get; private set; }
    /// <summary>Seconds in which a push or a pull comes on.</summary>
    internal double PushEase { get; }
    /// <summary>Slower than this it stands.</summary>
    internal double Stands { get; }

    // ---- on its own power as it climbs out, and downhill
    internal double Thrust { get; }
    internal double ThrustEase { get; }
    /// <summary>The steepest way up on its own power, and what that takes off <see cref="Powered"/>.</summary>
    internal double ClimbsAt { get; }
    internal double ClimbCosts { get; private set; }
    /// <summary>How soon its own wings carry it and let go again, seconds: the push swells and fades, and so does the steeper way up that only they can fly.</summary>
    internal double PowerEase { get; }

    // ---- up and down
    internal double Steepest { get; }
    /// <summary>The steepest way up its speed carries.</summary>
    internal (double Speed, double Degrees)[] Carries { get; private set; }
    /// <summary>Degrees each second the way goes up or down at most, by speed.</summary>
    internal (double Speed, double Rate)[] Noses { get; }
    /// <summary>How hard the way goes after the look, each second, and how long that takes to build up.</summary>
    internal double NoseFollows { get; }
    internal double NoseEase { get; }
    /// <summary>What it sinks at a stand, in m/s: less the faster it goes, nothing at <see cref="Slowest"/>. And how soon that comes.</summary>
    internal double Falls { get; }
    internal double FallEase { get; }

    // ---- turning: degrees each second by speed, after the camera and with A or D held
    internal (double Speed, double Rate)[] Turns { get; private set; }
    internal (double Speed, double Rate)[] TightTurns { get; private set; }
    internal double TurnFollows { get; }
    internal double TurnEase { get; }
    /// <summary>What a turn as tight as it can costs, in m/s², in full so many m/s over the slowest glide.</summary>
    internal double TurnCosts { get; }
    internal double TurnCostsOver { get; }

    // ---- the boost: Sprint and forward
    internal double Boosted { get; private set; }
    internal double BoostThrust { get; private set; }
    internal double BoostEase { get; }
    internal double BoostClimbCosts { get; private set; }
    /// <summary>
    /// Faster than that, out of a dive, it holds the speed for a while: up to so many m/s² against the air or a climb, and it still loses this share of what it
    /// has too much each second. From the third number on that fades, at the last its wings rest: the fastest is the dive's.
    /// </summary>
    internal double BoostHolds { get; }
    internal double BoostSlows { get; }
    internal double BoostFades { get; }
    internal double BoostEnds { get; }
    /// <summary>Its share by the way it goes, in degrees: a dive is as it is without it.</summary>
    internal (double Path, double Share)[] BoostDownhill { get; }
    /// <summary>It begins with one strong stroke, worth so many m/s; the next one not sooner than after so many seconds. A boost that only stopped for less than the last one goes on.</summary>
    internal double Stroke { get; private set; }
    internal double StrokeWait { get; }
    internal double BoostPauses { get; }
    /// <summary>Seconds over which that stroke comes, before and after it presses hardest.</summary>
    internal double StrokeHalf => _looks.SurgePressesAt - _looks.SurgePressesFrom;
    /// <summary>Seconds into the clip that begins a boost at which its first stroke presses hardest, until it is known which clip that is.</summary>
    internal double FirstStrokeIn => _looks.BoostPressesInFlapHard;

    // ---- a beat of the wings: the body rises with the very stroke that is seen
    /// <summary>What one is worth, and how softly the body answers it.</summary>
    internal double BeatMetres { get; private set; }
    /// <summary>What a beat takes, as a share of <see cref="AirToll.Beat"/>: whoever gets more height out of one pays for it, or the best would climb for nothing.</summary>
    internal double BeatTakes { get; private set; } = 1;
    internal double BeatEase { get; }
    /// <summary>From one to the next: there the wings are up again, so that held Jump is one long way up.</summary>
    internal double BeatWait => _looks.SurgeAgainAfter;
    /// <summary>The wings press from the first second after a beat began and for so long, hardest in the middle.</summary>
    internal double PressesFrom => _looks.SurgePressesFrom;
    internal double PressesFor => _looks.SurgePressesTo - _looks.SurgePressesFrom;

    /// <summary>The share of its push a beat has given the body so many seconds after it began, 0 to 1.</summary>
    internal double Pressed(double since) => _looks.Pressed(AirLook.SurgeUp, since);

    // ---- slower
    /// <summary>Back alone: down to the slowest glide. Sprint and back: to a stand in the air.</summary>
    internal double Brake { get; }
    internal double BrakeEase { get; }
    internal double HoverBrake { get; }
    internal double HoverEase { get; }
    /// <summary>Slower than this it comes down on the spot.</summary>
    internal double SettleFrom { get; }

    // ---- the barrel roll
    /// <summary>From this speed on, all the way round in so many seconds, a jink of so many metres, and so long from one to the next.</summary>
    internal double RollFrom { get; }
    internal double RollSeconds { get; }
    internal double RollAside { get; }
    internal double RollWait { get; private set; }

    // ---- the ground, rock and roofs: it goes where its rider steers, and only what it really touches changes anything (Flight.Meets)
    /// <summary>Metres per second straight into the ground: from here on it crashes, slower it runs on.</summary>
    internal double CrashFrom { get; }
    /// <summary>The same for a wall and a roof.</summary>
    internal double CrashIntoRock { get; }
    /// <summary>A crash costs this share of its health for each m/s above the first number.</summary>
    internal double CrashHurtsOver { get; }
    internal double CrashHurts { get; }
    /// <summary>Its rider looks along the ground, to within so many degrees: its feet brush over it, and it flies on.</summary>
    internal double GrazeWithin { get; }
    /// <summary>Slower than this, and with nothing asked of its wings, it stays down when it touches, wherever its rider looks.</summary>
    internal double TouchDownFrom { get; }
    /// <summary>Faster than a gallop (the first) it runs the rest off first, so many m/s each second.</summary>
    internal double TouchDownTo { get; }
    internal double TouchDownBrake { get; }
    /// <summary>So long in the air before it can touch down at all.</summary>
    internal double TouchesAfter { get; }
    /// <summary>
    /// Off a wall it falls back at first so fast (less in about so many seconds), and down as much faster each second. Its wings begin to catch it at the first of
    /// these times and hold it at the second (one deep beat), and from the last one on it obeys again, so fast.
    /// </summary>
    internal double FallsBack { get; }
    internal double FallsBackFor { get; }
    internal double FallsFaster { get; }
    internal double CaughtFrom { get; }
    internal double CaughtAt { get; }
    internal double CaughtSeconds { get; }
    internal double CaughtSpeed { get; }
    /// <summary>A crash into rock ends a barrel roll: upright the shorter way in so many seconds.</summary>
    internal double UprightInTheAir { get; }
    /// <summary>Its body turns to a way it was thrown on in about so many seconds; the way itself changes at once.</summary>
    internal double TurnsAlong { get; }
    /// <summary>Held by its body, on something that doesn't carry it: after so many seconds in which it got no farther than <see cref="HangsWithin"/> it slides off, so fast to the side
    /// and down. If that hasn't freed it after so many more, it beats itself free.</summary>
    internal double HangsFor { get; }
    internal double SlipsWith { get; }
    internal double SlipsDown { get; }
    internal double SlipsFor { get; }
    /// <summary>To beat itself free of anything: so many m/s up, and so long on its own power.</summary>
    internal double FreesUp { get; }
    internal double FreesFor { get; }

    // ---- its size (the body that flies: from its belly to over its rider's head, and it turns with them)
    internal System.Numerics.Vector3 BodyLow { get; }
    internal System.Numerics.Vector3 BodyHigh { get; }
    internal float BodyRadius { get; }
    /// <summary>What it touches no farther than this over or below its feet, and no farther than that beside them, is under them. Its body turns about its feet, away from
    /// them: nose down or in a roll it reaches lower than they do.</summary>
    internal double UnderFeet { get; }
    internal double BesideFeet { get; }
    /// <summary>Feet no lower than this over what the game's look down sees stand on that. Higher up they are on something it doesn't see: a tree, a rock.</summary>
    internal double SeenWithin { get; }
    /// <summary>Metres its feet can be above the ground and still tread on it.</summary>
    internal double Treads { get; }
    /// <summary>Metres that it has to get on in <see cref="HangsFor"/> seconds, or it hangs.</summary>
    internal double HangsWithin { get; }

    // ---- a rider who gets off up there
    /// <summary>It comes upright first, in so many seconds: they would keep its lean as they fall.</summary>
    internal double LevelsIn { get; }

    // ---- taking off
    /// <summary>The first seconds in the air it climbs on its own power for nothing: the take-off has paid for them. And how steep.</summary>
    internal double ClimbOut { get; }
    internal double ClimbOutAt { get; private set; }
    /// <summary>Out of a leap the wings press so much later than in a beat, and that is worth so many metres (<see cref="AirLook.LeapFly"/>).</summary>
    internal double LeapPresses => _looks.LeapPressesLater;
    internal double LeapMetres { get; private set; }
    /// <summary>Metres a second up with which its feet leave the ground out of a stand.</summary>
    internal double LeavesWith { get; }
    /// <summary>Seconds into a take-off from a stand by which it has left the ground, or it didn't.</summary>
    internal double LeftBy { get; }
    /// <summary>In seconds of a gallop. With less than the second share of the bar it stays down. A take-off never takes more than half of what there is.</summary>
    internal double TakeOffTakes { get; }
    internal double TakeOffFrom { get; }

    // ---- deep water: it flies out of it, and never on in it
    /// <summary>Nothing is there to spring from, so its first beat has to be worth so many metres, and it starts up with so many m/s.</summary>
    internal double WaterUp { get; }
    internal double WaterMetres { get; }
    /// <summary>What hasn't got out of it by then, because something is over it, swims again.</summary>
    internal double SurfacesIn { get; }
    /// <summary>So long it also only presses against a bank in front of it, with so many m/s.</summary>
    internal double BankPresses { get; }
    /// <summary>A low pass may dip its feet in so deep. Deeper the water has it.</summary>
    internal double HoovesIn { get; }
    /// <summary>In a low pass the water bears them up again: m/s for each metre under, and at most.</summary>
    internal double BearsUp { get; }
    internal double BearsUpMost { get; }
    /// <summary>It goes under as deep as it floats, and when it hits the water harder than the first number so many metres more for each m/s, up to the last.</summary>
    internal double PlungesOver { get; }
    internal double Plunges { get; }
    internal double PlungesMost { get; }
    /// <summary>On its way under the water slows it down to so many m/s; a soft one begins with the first. It goes on so long at the most.</summary>
    internal double SinksFrom { get; }
    internal double SinksIn { get; }
    internal double DivesFor { get; }
    /// <summary>What it has along the water goes in about 1/x seconds; a hit of so many m/s takes such a share of it at once.</summary>
    internal double WaterSlows { get; }
    internal double WaterTakes { get; }
    internal double WaterTakesAt { get; }
    /// <summary>Shallow water is ground with something soft on it: just before it would float, a hit costs so much less.</summary>
    internal double WaterSoftens { get; }

    // ---- landing on the spot
    /// <summary>How fast it comes down from how high, in m/s; and when nobody knows how high.</summary>
    internal (double Height, double Sinks)[] ComesDown { get; }
    internal double ComesDownUnseen { get; }
    /// <summary>Near the ground it still sinks at least so fast: from that height over its feet down.</summary>
    internal double SinksAtLeast { get; }
    internal double SinksAtLeastFrom { get; }
    /// <summary>Seconds in which the sinking comes on.</summary>
    internal double SinkEase { get; }
    /// <summary>From this high on a place that is no good is taken at its word.</summary>
    internal double JudgedFrom { get; }
    /// <summary>Slower than this, and low enough, it sets down.</summary>
    internal double SetsBelow { get; }
    /// <summary>Its rider can still call it off so long into the landing clip, and it flies on: so many m/s up, so long on its own power.</summary>
    internal double BreaksOffFor { get; }
    internal double BreaksOffUp { get; }
    internal double BreaksOffClimbs { get; }
    /// <summary>A landing that never stood is given up: the same two for it.</summary>
    internal double GivesUpUp { get; }
    internal double GivesUpClimbs { get; }
    /// <summary>Seconds into the landing's clip at which the feet carry it.</summary>
    internal double FeetAt { get; }
    /// <summary>Until then it is pulled to the height the clip counts on: m/s for each metre off, at the least and the most.</summary>
    internal double Corrects { get; }
    internal (double Down, double Up) CorrectsWithin { get; }
    /// <summary>After that it goes on down so many m/s until it stands.</summary>
    internal double LastSink { get; }
    /// <summary>Seconds one stride of the touchdown at a run lasts, before its gaits take over.</summary>
    internal double Stride { get; }
    /// <summary>Faster than this over the ground it is no spot landing where the game sees the ground.</summary>
    internal double SpotSpeed { get; }

    // ---- what it costs (seconds of a gallop and of rest: the horse's own bar with the horse's own gifts and the server's settings)
    internal AirToll Relaxed { get; }
    internal AirToll Normal { get; }
    internal AirToll Demanding { get; }
    /// <summary>A dive gives nothing at the first speed, a little faster than a glide, and all of it from the second on.</summary>
    internal double DivesFrom { get; }
    internal double DivesAt { get; }
    /// <summary>Seconds after its wings worked until a dive gives something back, as on the ground (<see cref="HorseWind.WaitsFor"/>).</summary>
    internal double Waits { get; }
    /// <summary>What a metre of a long dive still gives, after so many more metres; and the seconds.</summary>
    internal double Least { get; }
    internal double Longer { get; }
    internal double Forgets { get; }
    /// <summary>Below the first share of the bar a glide gives twice as much, from the second on as much as it says.</summary>
    internal (double From, double To) Low { get; }
    /// <summary>It glides if its way is no steeper than the first number, in degrees up or down; at the second one it dives or climbs, and that gives nothing for the time it takes.</summary>
    internal (double From, double To) Flat { get; }
    /// <summary>For <see cref="AirToll.Fast"/>: it begins at the first speed and is whole at the second.</summary>
    internal double FastFrom { get; }
    internal double FastAt { get; }

    /// <summary>What a look of the camera means, in degrees of the way: a little down is level.</summary>
    internal double Asked(double pitch)
    {
        var off = pitch - LevelLook;
        var past = Math.Abs(off) - LevelSlack;
        return past <= 0 ? 0 : Math.Clamp(Math.CopySign(past, off) * (Steepest / 76), -Steepest, Steepest);
    }

    /// <summary>The look that asks for a way so many degrees up: the other way round.</summary>
    internal double LookFor(double path) => path == 0 ? LevelLook : LevelLook + Math.CopySign(Math.Abs(path) * 76 / Steepest + LevelSlack, path);

    internal Wings(MountPart wings, AirLooks looks)
    {
        _looks = looks;

        var speed = wings["speed"];
        (Slowest, Settles, Powered, Fastest) = (Positive(speed, "slowest"), speed.Number("glide"), speed.Number("climbing_out"), speed.Number("fastest"));
        if (Settles < Slowest) throw speed.Wrong("glide", "can't be below the slowest");
        if (Powered < Settles) throw speed.Wrong("climbing_out", "can't be below the glide");
        if (Fastest < Powered) throw speed.Wrong("fastest", "can't be below the climbing_out speed");
        (Drag, Gathers, Pull) = (speed.Number("air_takes"), speed.Number("gathers"), Positive(speed, "dive_pull"));
        (HoldsFrom, HoldsAt) = Range(speed, "dive_held");
        (PushEase, Stands) = (Positive(speed, "push_ease"), speed.Number("stands_below"));
        (Thrust, ThrustEase, PowerEase) = (speed.Number("thrust"), speed.Number("thrust_ease"), Positive(speed, "power_ease"));
        (ClimbsAt, ClimbCosts) = (Positive(speed, "steepest_under_power"), speed.Number("climb_costs"));

        var up = wings["up"];
        Steepest = Positive(up, "steepest");
        if (Steepest > 90) throw up.Wrong("steepest", "can't be more than 90 degrees");
        (Carries, Noses) = (Table(up, "carries"), Table(up, "rates"));
        (NoseFollows, NoseEase) = (up.Number("follows"), Positive(up, "ease"));
        (Falls, FallEase) = (up.Number("sinks_at_a_stand"), Positive(up, "sink_ease"));

        var turn = wings["turn"];
        (Turns, TightTurns) = (Table(turn, "rates"), Table(turn, "held_rates"));
        // What a turn costs is measured against the tightest one, so that one can't be nothing.
        if (TightTurns.Any(row => row.Rate <= 0)) throw turn.Wrong("held_rates", "has to turn at every speed");
        (TurnFollows, TurnEase) = (turn.Number("follows"), Positive(turn, "ease"));
        (TurnCosts, TurnCostsOver) = (turn.Number("costs"), Positive(turn, "costs_in_full_over"));

        var boost = wings["boost"];
        (Boosted, BoostThrust, BoostEase, BoostClimbCosts) = (boost.Number("speed"), boost.Number("thrust"), boost.Number("ease"), boost.Number("climb_costs"));
        if (Boosted > Fastest) throw boost.Wrong("speed", "can't be above the fastest");
        (BoostHolds, BoostSlows) = (boost.Number("holds"), boost.Number("loses"));
        (BoostFades, BoostEnds) = Range(boost, "fades");
        BoostDownhill = Table(boost, "downhill");
        (Stroke, StrokeWait, BoostPauses) = (boost.Number("stroke"), boost.Number("stroke_wait"), boost.Number("pauses"));

        var beat = wings["beat"];
        (BeatMetres, BeatEase) = (beat.Number("metres"), Positive(beat, "ease"));

        var brake = wings["brake"];
        (Brake, BrakeEase) = (brake.Number("pull"), brake.Number("ease"));
        (HoverBrake, HoverEase) = (brake.Number("to_a_stand"), brake.Number("to_a_stand_ease"));
        SettleFrom = Positive(brake, "comes_down_below");

        var roll = wings["roll"];
        (RollFrom, RollSeconds, RollAside, RollWait) = (roll.Number("from"), Positive(roll, "seconds"), roll.Number("aside"), roll.Number("wait"));

        var ground = wings["ground"];
        (CrashFrom, CrashIntoRock) = (ground.Number("crashes_from"), ground.Number("crashes_into_rock_from"));
        (CrashHurtsOver, CrashHurts) = ground.Two("hurts");
        (GrazeWithin, TouchDownFrom) = (ground.Number("grazes_within"), ground.Number("stays_below"));
        (TouchDownTo, TouchDownBrake, TouchesAfter) = (ground.Number("runs_off_above"), Positive(ground, "runs_off_brake"), ground.Number("touches_after"));
        if ((Fastest - TouchDownTo) / TouchDownBrake is > Flight.SetsDownFor - 1 and var takes) throw ground.Wrong("runs_off_brake", $"is too weak: out of its fastest a touch-down takes {takes:0.0} s, and after {Flight.SetsDownFor:0} it flies on");
        (FallsBack, FallsBackFor, FallsFaster) = (ground.Number("falls_back"), Positive(ground, "falls_back_for"), ground.Number("falls_faster"));
        (CaughtFrom, CaughtAt) = Range(ground, "caught");
        (CaughtSeconds, CaughtSpeed) = (ground.Number("obeys_after"), ground.Number("caught_speed"));
        (UprightInTheAir, TurnsAlong) = (Positive(ground, "upright_in"), Positive(ground, "turns_along"));
        var slips = ground["slides_off"];
        (HangsFor, SlipsWith, SlipsDown, SlipsFor) = (slips.Number("after"), slips.Number("aside"), slips.Number("down"), slips.Number("for"));
        (FreesUp, FreesFor) = ground.Two("frees");

        var body = wings["body"];
        var shape = body["flying"];
        (BodyLow, BodyHigh, BodyRadius) = (shape.Place("low"), shape.Place("high"), (float)Positive(shape, "radius"));
        (UnderFeet, BesideFeet) = (Positive(body, "under_feet"), Positive(body, "beside_feet"));
        (SeenWithin, Treads, HangsWithin) = (body.Number("seen_within"), body.Number("treads"), body.Number("hangs_within"));

        var off = wings["off"];
        (ClimbOut, ClimbOutAt, LeapMetres) = (off.Number("climbs_for"), off.Number("climbs_at"), off.Number("leap_metres"));
        (LeavesWith, LeftBy) = (off.Number("leaves_with"), off.Number("left_by"));
        (TakeOffTakes, TakeOffFrom) = (off.Number("takes"), off.Number("needs"));
        LevelsIn = Positive(off, "rider_off_level_in");

        var water = wings["water"];
        (WaterUp, WaterMetres) = (water.Number("first_up"), water.Number("first_beat_metres"));
        (SurfacesIn, BankPresses, HoovesIn) = (water.Number("surfaces_in"), water.Number("bank_presses"), water.Number("dips"));
        (BearsUp, BearsUpMost) = water.Two("bears_up");
        (PlungesOver, Plunges, PlungesMost) = (water.Number("plunges_over"), water.Number("plunges"), water.Number("plunges_most"));
        (SinksFrom, SinksIn) = Range(water, "sinks");
        (DivesFor, WaterSlows, WaterTakes, WaterTakesAt) = (water.Number("dives_for"), water.Number("slows"), water.Number("takes"), Positive(water, "takes_at"));
        WaterSoftens = water.Number("softens");

        var land = wings["land"];
        ComesDown = Table(land, "comes_down");
        (ComesDownUnseen, SinksAtLeast, SinksAtLeastFrom) = (land.Number("unseen"), land.Number("sinks_at_least"), land.Number("sinks_at_least_from"));
        (SinkEase, JudgedFrom, SetsBelow, SpotSpeed) = (Positive(land, "sink_ease"), land.Number("judged_from"), Positive(land, "sets_down_below"), land.Number("spot_speed"));
        (BreaksOffFor, FeetAt, Corrects) = (land.Number("breaks_off_for"), Positive(land, "feet_at"), land.Number("corrects"));
        (BreaksOffUp, BreaksOffClimbs) = land.Two("breaks_off");
        (GivesUpUp, GivesUpClimbs) = land.Two("gives_up");
        CorrectsWithin = Range(land, "corrects_within");
        (LastSink, Stride) = (land.Number("last_sink"), Positive(land, "stride"));

        var toll = wings["toll"];
        (Relaxed, Normal, Demanding) = (AirToll.From(toll["relaxed"]), AirToll.From(toll["normal"]), AirToll.From(toll["demanding"]));
        (DivesFrom, DivesAt) = Range(toll, "dives");
        (Waits, Least, Longer, Forgets) = (toll.Number("waits"), toll.Number("least"), Positive(toll, "longer"), Positive(toll, "forgets"));
        (Low, Flat) = (Range(toll, "low_bar"), Range(toll, "flat"));
        (FastFrom, FastAt) = Range(toll, "fast");
    }

    /// <summary>Apply gifts and care to a flight's private copy. For an average one this very object is shared.</summary>
    internal Wings Of(HorseNumbers? own, Wings? previous = null)
    {
        if (own?.Air is not { } its) return this;
        // Rest can change on every step. Reuse only this flight's copy and its three private tables.
        var mine = previous;
        if (mine is null || ReferenceEquals(mine, this))
        {
            mine = (Wings)MemberwiseClone();
            mine.Turns = new (double, double)[Turns.Length];
            mine.TightTurns = new (double, double)[TightTurns.Length];
            mine.Carries = new (double, double)[Carries.Length];
        }
        (mine.Powered, mine.Boosted) = (Powered * its.Speed, Boosted * its.Speed);
        mine.AirPays = Boosted * (Boosted - Settles) / (mine.Boosted * Math.Max(1, mine.Boosted - Settles));
        (mine.Fastest, mine.HoldsFrom, mine.HoldsAt) = (Fastest * its.Dive, HoldsFrom * its.Dive, HoldsAt * its.Dive);
        Times(Turns, mine.Turns, its.Turning);
        Times(TightTurns, mine.TightTurns, its.Turning);
        mine.RollWait = RollWait / its.Turning;
        (mine.LeapMetres, mine.ClimbOutAt, mine.BeatMetres, mine.BeatTakes) = (LeapMetres * its.Jump, ClimbOutAt * its.Jump, BeatMetres * its.Jump, its.Jump);
        (mine.BoostThrust, mine.Stroke) = (BoostThrust * its.Push, Stroke * its.Push);
        (mine.ClimbCosts, mine.BoostClimbCosts) = (ClimbCosts / its.Climbs, BoostClimbCosts / its.Climbs);
        // What a slow one sinks. The way up that its speed carries is the same for all.
        for (var i = 0; i < Carries.Length; i++)
        {
            var row = Carries[i];
            mine.Carries[i] = (row.Speed, row.Degrees < 0 ? row.Degrees / its.Glides : row.Degrees);
        }
        return mine;

        static void Times((double At, double Rate)[] rows, (double, double)[] result, double share)
        {
            for (var i = 0; i < rows.Length; i++) result[i] = (rows[i].At, rows[i].Rate * share);
        }
    }

    /// <summary>A number that something is divided by, or that is a size.</summary>
    private static double Positive(MountPart part, string name)
    {
        var number = part.Number(name);
        return number > 0 ? number : throw part.Wrong(name, "has to be more than 0");
    }

    /// <summary>Two numbers, the first below the second: something grows or fades between them.</summary>
    private static (double From, double To) Range(MountPart part, string name)
    {
        var (from, to) = part.Two(name);
        return from < to ? (from, to) : throw part.Wrong(name, "has to go up from its first number to its second");
    }

    /// <summary>Rows of [speed or height, value], the first numbers rising: what is read between two of them would be nonsense else.</summary>
    private static (double At, double Value)[] Table(MountPart part, string name)
    {
        var rows = part.Rows(name, 2);
        if (rows.Length == 0) throw part.Wrong(name, "has no rows");
        for (var i = 1; i < rows.Length; i++)
            if (rows[i][0] <= rows[i - 1][0]) throw part.Wrong(name, "has to be rows whose first numbers go up");
        return [.. rows.Select(row => (row[0], row[1]))];
    }

    /// <summary>Metres per second it falls so long after it crashed into rock.</summary>
    internal double FallsOff(double since) => FallsFaster * Math.Min(since, CaughtFrom) * (1 - Smooth((since - CaughtFrom) / (CaughtAt - CaughtFrom)));

    /// <summary>The share of its health that a crash costs, by the m/s straight into the ground.</summary>
    internal double CrashShare(double hits) => Math.Clamp((hits - CrashHurtsOver) * CrashHurts, 0, 1);

    /// <summary>A row of numbers by speed (or height), straight lines between them.</summary>
    internal static double At((double At, double Value)[] rows, double at)
    {
        if (at <= rows[0].At) return rows[0].Value;
        for (var i = 1; i < rows.Length; i++)
            if (at < rows[i].At) return rows[i - 1].Value + (rows[i].Value - rows[i - 1].Value) * (at - rows[i - 1].At) / (rows[i].At - rows[i - 1].At);
        return rows[^1].Value;
    }

    /// <summary>From 0 to 1 without an edge in its speed or its push.</summary>
    internal static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * t * (t * (t * 6 - 15) + 10);
}

/// <summary>
/// What flying costs and gives back, in seconds of a gallop (a bar is 25 of them) and of rest (12). Speed, height and the bar are traded for each other: an animal's
/// three rows (parts.flies.wings.toll) are found by letting a search fly every pattern of keys (FLIGHT.md). With the demanding one the best there is keeps all
/// three where they are, with the normal one a good rider gains a little.
/// </summary>
/// <param name="Power">Each second on its own power.</param>
/// <param name="Work">For each metre of height, or as much speed as one is worth, that its own power adds. So climbing on it costs more than keeping the pace.</param>
/// <param name="Air">The same for what the air takes, and its own power only makes good.</param>
/// <param name="Beat">One beat.</param>
/// <param name="Roll">One barrel roll.</param>
/// <param name="Hover">Each second it stands in the air.</param>
/// <param name="Metre">Rest for each metre it dives, at full speed.</param>
/// <param name="Glide">Rest for each second in which its wings do nothing. Twice as much while the bar is nearly empty (Wings.Low): it never stays there.</param>
/// <param name="Back">Once empty, its wings work again from this share of the bar on.</param>
/// <param name="Deep">In each dive so many metres count little: it gives all of it once it is that deep. A little down and up again is no dive.</param>
/// <param name="Whole">So many metres of diving give all of it, further ones less and less, down to Wings.Least. Old ones are forgotten in Wings.Forgets seconds.</param>
/// <param name="Faster">Rest for each m/s a dive adds.</param>
/// <param name="Fast">Rest for each second it is fast, even level.</param>
internal sealed record AirToll(double Power, double Work, double Air, double Beat, double Roll, double Hover, double Metre, double Glide = 0, double Back = HorseWind.BackAt,
    double Deep = 10, double Whole = double.PositiveInfinity, double Faster = 0, double Fast = 0)
{
    /// <summary>One row of the file. What it leaves out is nothing, or as for every animal.</summary>
    internal static AirToll From(MountPart row) => new(row.Number("power"), row.Number("work"), row.Number("air"), row.Number("beat"), row.Number("roll"), row.Number("hover"),
        row.Number("metre"), row.Number("glide", 0), row.Number("back", HorseWind.BackAt), row.Number("deep", 10), row.Number("whole", double.PositiveInfinity),
        row.Number("faster", 0), row.Number("fast", 0));

    /// <summary>The row of this animal that the server wants.</summary>
    internal static AirToll Of(Wings wings, FlightStamina wanted) => wanted switch { FlightStamina.Relaxed => wings.Relaxed, FlightStamina.Demanding => wings.Demanding, _ => wings.Normal };
}
