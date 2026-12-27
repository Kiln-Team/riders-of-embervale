// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// Every number of how an animal answers its rider, in one place. Speeds in metres per second, turns in degrees per second. What is the same for all of
/// them stands here: it is about hands and keys. The rest is in each one's file (mounts/KEY.json), most of it under "handling"; its speeds and turns are
/// also what its clips are made for.
/// </summary>
internal sealed class Reins
{
    // ---------------------------------------------------------------------------------------------- the same for all
    /// <summary>How far the stick has to be pushed for a trot and for a canter; a hand that shakes there doesn't change the gait.</summary>
    internal const double TrotPush = 0.45, CanterPush = 0.78, PushSlack = 0.05;
    internal const double DeadZone = 0.05;
    /// <summary>"Back" on the stick or key, further than this, pulls the reins.</summary>
    internal const double BackPull = 0.3;
    /// <summary>A rider behind the shield or with the bow drawn goes sideways with no more push forward than this. Ridden on, the animal is steered.</summary>
    internal const double AsidePush = 0.25;
    /// <summary>Seconds in which its way turns from ahead to the side and back.</summary>
    internal const double AsideEase = 0.09;
    /// <summary>The body may lag this many degrees behind the reins. One that is pressed against a wall doesn't wind them up.</summary>
    internal const double Lag = 40;
    /// <summary>A jump that hasn't left the ground after so many seconds doesn't come.</summary>
    internal const double HopWaits = 0.4;
    /// <summary>Seconds the last keys still count when the player's next ones are late. Then they have let go.</summary>
    internal const double LateFor = 0.35;
    /// <summary>It gets no farther than this share of its speed for so many seconds: something is in its way, and it keeps no run for later.</summary>
    internal const double StuckShare = 0.25, StuckAfter = 0.3;
    internal const double StuckSpeed = 1.5, StuckLoses = 30;
    /// <summary>One that is at home in the water and touches ground there swims on for so many seconds: over a bed that goes up and down nobody feels it.</summary>
    internal const double AshoreAfter = 1;

    // ---------------------------------------------------------------------------------------------- the gaits a rider can ask for
    internal double Walk { get; }
    internal double Trot { get; }
    internal double Canter { get; }
    internal double Gallop { get; }
    internal double Back { get; }

    // ---- setting off: it answers in the first step, and then works its way up through the gaits
    internal double SetOff { get; }
    internal double Push { get; }
    internal double SprintPush { get; }
    internal double SprintPushAtGallop { get; }
    /// <summary>How soft it comes up to the speed it is asked for: a share of what is missing, each second.</summary>
    internal double EaseIn { get; }
    /// <summary>How fast a push or a pull builds up, in m/s² each second. No push begins with a kick.</summary>
    internal double Build { get; }

    // ---- let go: it runs out through its gaits. The faster it goes, the more it slows
    internal double RunOut { get; }
    internal double RunOutPerSpeed { get; }
    /// <summary>From its fastest gait back to the one before, still ridden on.</summary>
    internal double Settle { get; }
    /// <summary>Slower than this it puts its last foot down and stands.</summary>
    internal double Stand { get; }

    // ---- the reins pulled: a hard stop from a run, one or two steps from a trot
    internal double Pull { get; }
    internal double PullAtGallop { get; }
    internal double PullBuild { get; }
    /// <summary>A stop from this speed on puts it on its haunches; from the second on for the whole length of its longest stop.</summary>
    internal double HardStopFrom { get; }
    internal double LongStopFrom { get; }
    /// <summary>Seconds it stands after a stop until it steps back.</summary>
    internal double BackAfter { get; }
    internal double BackPush { get; }

    // ---- turning: by its speed, degrees each second at full rein, and how long the turn takes to build up and to fade
    internal (double Speed, double Rate, double Ease)[] Turns { get; }
    /// <summary>A rein that was just taken up turns it less: a tap is a small correction. Then the seconds until it turns fully.</summary>
    internal double LightRein { get; }
    internal double FullReinAfter { get; }
    /// <summary>What a full turn takes off its speed at its fastest; less when slower.</summary>
    internal double TurnCosts { get; }
    /// <summary>In the air it can hardly turn.</summary>
    internal double TurnInAir { get; }
    /// <summary>The body leans and bends for the turn it will have after so many seconds, never after the turn; and how long that takes to build up.</summary>
    internal double BendAhead { get; }
    internal double BendEase { get; }
    /// <summary>In the air nothing pushes it upright: it lands nearly as it leaned.</summary>
    internal double BendEaseInAir { get; }

    // ---- the jump
    /// <summary>From a stand or a slow walk it goes this fast while it is in the air: up, and a little forward.</summary>
    internal double HopSpeed { get; }
    /// <summary>From here on it leaps out of its stride and lands in it. Slower it goes up and comes down on the spot.</summary>
    internal double LeapFrom { get; }

    /// <summary>Metres its nostrils are over its feet as it stands: in tar that is as deep as it can be and breathe.</summary>
    internal double BreathesAt { get; }
    /// <summary>Seconds until that is under in tar, for one that turns too slowly to get out of it again in the time of a player on foot; null: that time (<see cref="TarHold.Under"/>).</summary>
    internal double? SinksFor { get; }

    // ---- in the water
    /// <summary>Metres of water that slow none, and from which on it only walks: up to its belly. Between them it goes slower evenly.</summary>
    internal double WetFrom { get; }
    internal double WadesFrom { get; }
    /// <summary>Below this it walks as on land again.</summary>
    internal double WadesUntil { get; }
    /// <summary>Metres of water under which one that floated is on its feet again. It begins to float a good deal deeper (minSwimWaterDepth in blocks/creatures.json).</summary>
    internal double SwimsUntil { get; }
    /// <summary>And where it begins to float.</summary>
    internal double FloatsFrom { get; }
    /// <summary>Swimming it goes as fast as this, and with a stick pushed half, the walk key or no breath left as fast as it walks.</summary>
    internal double Swim { get; }
    internal double SwimPush { get; }
    /// <summary>What the water takes off one that comes into it too fast; what it takes off one that swims and is let go, and at least off one that is pulled up.</summary>
    internal double Drag { get; }
    internal WaterBrakes Brakes { get; }
    internal double SwimPull { get; }
    /// <summary>Seconds that its way comes round behind its nose in a turn afloat. At 0 it goes where it looks.</summary>
    internal double Drift { get; }
    /// <summary>It goes on in strokes; null for one that goes evenly.</summary>
    internal Strokes? Strokes { get; }
    /// <summary>Where the water touches it, for what the water does around it; null for one that leaves it still.</summary>
    internal SwimShape? Wake { get; }
    /// <summary>It turns wide, and as wide at any speed: degrees each second, and how long the turn takes to build up.</summary>
    internal double SwimTurn { get; }
    internal double SwimEase { get; }
    /// <summary>For one that is at home in the water; null for one that only wades and swims across.</summary>
    internal Swimmer? Swimmer { get; }

    internal Reins(MountPart mount, Gaits gaits)
    {
        (Walk, Trot, Canter, Gallop) = (gaits.SpeedOf(HorseGait.Walk), gaits.SpeedOf(HorseGait.Trot), gaits.SpeedOf(HorseGait.Canter), gaits.SpeedOf(HorseGait.Gallop));
        var hand = mount["handling"];
        Back = hand.Number("back");
        (SetOff, Push, SprintPush, SprintPushAtGallop) = (hand.Number("set_off"), hand.Number("push"), hand.Number("sprint_push"), hand.Number("sprint_push_at_gallop"));
        (EaseIn, Build) = (hand.Number("ease_in"), hand.Number("build"));
        (RunOut, RunOutPerSpeed, Settle, Stand) = (hand.Number("run_out"), hand.Number("run_out_per_speed"), hand.Number("settle"), hand.Number("stand"));
        (HardStopFrom, LongStopFrom, BackAfter, BackPush) = (hand.Number("hard_stop_from"), hand.Number("long_stop_from"), hand.Number("back_after"), hand.Number("back_push"));
        (LightRein, FullReinAfter, TurnCosts, TurnInAir) = (hand.Number("light_rein"), hand.Number("full_rein_after"), hand.Number("turn_costs"), hand.Number("turn_in_air"));
        (BendAhead, BendEase, BendEaseInAir) = (hand.Number("bend_ahead"), hand.Number("bend_ease"), hand.Number("bend_ease_in_air"));
        (HopSpeed, LeapFrom, BreathesAt) = (hand.Number("hop"), hand.Number("leap_from"), hand.Number("breathes_at"));
        SinksFor = hand.Number("sinks_for", 0) is var seconds and not 0 ? seconds : null;
        if (SinksFor < 0) throw hand.Wrong("sinks_for", "has to be some seconds, or left out");

        var stop = mount["stop"];
        (Pull, PullAtGallop, PullBuild) = (stop.Number("pull"), stop.Number("pull_at_gallop"), stop.Number("build"));

        var rates = mount["turns"].Rows("rate", 2);
        var eases = hand.Numbers("rate_ease", rates.Length);
        for (var i = 1; i < rates.Length; i++)
            if (rates[i][0] <= rates[i - 1][0]) throw mount["turns"].Wrong("rate", "has to go up from one speed to the next");
        Turns = [.. rates.Zip(eases, (row, ease) => (row[0], row[1], ease))];

        var (water, wet) = (mount["water"], hand["water"]);
        (FloatsFrom, Swim, SwimTurn) = (water.Number("floats"), water.Number("speed"), water.Number("rate"));
        (WetFrom, WadesFrom, WadesUntil, SwimsUntil) = (wet.Number("wet_from"), wet.Number("wades_from"), wet.Number("wades_until"), wet.Number("swims_until"));
        (SwimPush, Drag, Brakes, SwimPull, SwimEase) = (wet.Number("push"), wet.Number("drag"), WaterBrakes.Read(wet), wet.Number("pull"), wet.Number("ease"));
        (Drift, Strokes) = (wet.Number("drift", 0), Strokes.Read(wet, mount["made"]["seconds"]));
        if (Drift < 0) throw wet.Wrong("drift", "can't be below 0");
        Wake = SwimShape.Read(wet);
        Swimmer = mount.Find("parts")?.Find("swims") is { } swims ? new(swims, Swim) : null;
        if (!(WetFrom < WadesFrom && WadesUntil < WadesFrom && WadesFrom < SwimsUntil && SwimsUntil < FloatsFrom)) throw hand.Wrong("water", "doesn't go up from wet to afloat");
    }

    /// <summary>The fastest it goes with so much water over the ground, for one with this gallop.</summary>
    internal double Wading(double water, double gallop) => gallop + (Walk - gallop) * Math.Clamp((water - WetFrom) / (WadesFrom - WetFrom), 0, 1);

    /// <summary>How far a speed is from one to another, 0 to 1. The two are the same for an animal that has only one gait there.</summary>
    internal static double Share(double speed, double from, double to) => to > from ? Math.Clamp((speed - from) / (to - from), 0, 1) : speed >= to ? 1 : 0;

    internal double TurnRate(double speed) => Between(Turns, speed).Rate;
    /// <summary>The same for one that turns better or worse than others of its kind. On the spot and at a walk all turn alike: there the feet stand so
    /// long that another turn than their clip's would slide.</summary>
    internal double TurnRate(double speed, double turning) => TurnRate(speed) * (1 + (turning - 1) * Share(speed, Walk, Canter));
    internal double TurnEase(double speed) => Between(Turns, speed).Ease;

    /// <summary>Degrees each second and seconds to build up, at a speed, from rows that go up by speed.</summary>
    internal static (double Rate, double Ease) Between((double Speed, double Rate, double Ease)[] rows, double speed)
    {
        for (var i = 1; i < rows.Length; i++)
        {
            var (from, to) = (rows[i - 1], rows[i]);
            if (speed >= to.Speed) continue;
            var t = Math.Clamp((speed - from.Speed) / (to.Speed - from.Speed), 0, 1);
            return (from.Rate + (to.Rate - from.Rate) * t, from.Ease + (to.Ease - from.Ease) * t);
        }
        return (rows[^1].Rate, rows[^1].Ease);
    }
}
