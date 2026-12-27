// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a rider holds up to aim with, as far as their body goes: a bow, a staff. A wand is no such thing: the game never aims it, it swings it, and they turn with the swing. The rest strikes:
/// one hand with a shield on the other arm, one hand alone, both hands on one shaft, a blade in each.</summary>
internal enum AimArms : byte { None, Bow, Staff, Wand, Shield, Blade, Long, Pair }

internal static class Weapons
{
    /// <summary>They are swung, not aimed.</summary>
    internal static bool Swing(this AimArms arms) => arms >= AimArms.Wand;
}

/// <summary>One step of a rider who sits.</summary>
/// <param name="Pose">The riding clip of this moment.</param>
/// <param name="Arms">The weapon that is up, or one in hand that is swung, or none.</param>
/// <param name="Aside">Degrees from the horse's nose to where the player looks, to the right; -180 to 180.</param>
/// <param name="Up">Degrees above level.</param>
internal readonly record struct AimStep(double Seconds, string Pose, AimArms Arms, double Aside, double Up);

/// <summary>
/// The body of one rider who aims: which seat they sit in and which way they hold the weapon, by the names of our clips (art/anim/aiming.py).
/// A seat is the riding clip of the moment with a straight back and quiet arms, and the hold lies over it. The horse carries the rider up and down with every
/// stride, so the body goes from the riding clip into the seat only where that seat begins in the stride: a third of a stride away at most. It goes back
/// where the next stride begins, because a riding clip always starts there; the weapon comes down at once.
/// The rider turns at the waist, up to a right angle to either side. Behind that the weapon stays where it is, on the side it is on:
/// nobody turns round in the saddle, and the shot goes where the player looks all the same.
/// </summary>
internal sealed class AimSeat
{
    internal const int Thirds = 3;
    internal const string Root = "saddle", Seats = "saddle_aims", Holds = "saddle_aim_";
    internal static readonly int[] AsideSteps = [-90, -60, -30, 0, 30, 60, 90], UpSteps = [-30, 0, 35];
    /// <summary>Degrees past the middle between two holds before the weapon goes over to the next: a hand that trembles moves nothing.</summary>
    internal const double Clings = 5;
    /// <summary>Degrees off the horse's nose from which on the weapon stays on its side, whichever way round the player looks.</summary>
    internal const double Behind = 140;

    /// <summary>Seconds of one stride in each riding clip.</summary>
    internal static readonly IReadOnlyDictionary<string, double> Strides = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        [RiderPose.Walk] = 1, [RiderPose.Walk + RiderPose.ToTheLeft] = 1, [RiderPose.Walk + RiderPose.ToTheRight] = 1,
        [RiderPose.Trot] = 44 / 60.0, [RiderPose.Trot + RiderPose.ToTheLeft] = 44 / 60.0, [RiderPose.Trot + RiderPose.ToTheRight] = 44 / 60.0,
        [RiderPose.Canter] = 40 / 60.0, [RiderPose.CanterOff] = 40 / 60.0, [RiderPose.Canter + RiderPose.ToTheLeft] = 40 / 60.0, [RiderPose.Canter + RiderPose.ToTheRight] = 40 / 60.0,
        [RiderPose.Gallop] = 32 / 60.0, [RiderPose.GallopOff] = 32 / 60.0, [RiderPose.Gallop + RiderPose.ToTheLeft] = 32 / 60.0, [RiderPose.Gallop + RiderPose.ToTheRight] = 32 / 60.0,
    };
    /// <summary>The same for every clip that has strides; a swimming horse's are strokes, and no seat goes with them.</summary>
    internal static double? StrideOf(string pose) => Strides.TryGetValue(pose, out var stride) ? stride : pose != RiderPose.Tread && RiderPose.Floats(pose) ? HorseClips.StrideOf(Legs.Swim) : null;
    /// <summary>The moves that play once, and sitting still.</summary>
    internal static readonly IReadOnlyList<string> Once =
        [RiderPose.Sit, RiderPose.Jump, RiderPose.Leap, RiderPose.Land, RiderPose.LandRunning, RiderPose.LandRunningOff, RiderPose.Brake, RiderPose.BrakeShort];

    internal static IEnumerable<string> AllSeats => Strides.Keys.SelectMany(p => Enumerable.Range(0, Thirds).Select(k => Seat(p, k))).Concat(Once.Select(p => Seat(p, 0)));
    internal static IEnumerable<string> AllHolds(AimArms arms) => AsideSteps.SelectMany(a => UpSteps.Select(u => Hold(arms, a, u)));
    /// <summary>Every way to hold the staff while a spell lasts: thrust at the mark (it goes up and down with the look), and raised (it does not).</summary>
    internal static IEnumerable<string> AllBeams => AsideSteps.SelectMany(a => UpSteps.Select(u => Beam(a, u)));
    internal static IEnumerable<string> AllRaised => AsideSteps.Select(Raised);
    /// <summary>Every way to turn at the waist in a swing. Straight ahead is no turn at all.</summary>
    internal static IEnumerable<string> AllTurns => AsideSteps.Where(a => a != 0).Select(Turn);

    internal static string Seat(string pose, int third) => Seats + pose[Root.Length..] + (Strides.ContainsKey(pose) ? $"_{third}" : "");
    /// <summary>The seat for a pose that has none of its own strides: in the air and in the water the saddle lies as on a horse that stands, so they aim from the seat of sitting still.</summary>
    private static string? Still(string pose) => Once.Contains(pose) ? Seat(pose, 0) : Rests(pose) ? Seat(RiderPose.Sit, 0) : null;
    private static bool Rests(string pose) => pose == RiderPose.Sit || AirLooks.IsSeat(pose) || RiderPose.Floats(pose);
    internal static string Hold(AimArms arms, int aside, int up) => Holds + (arms == AimArms.Bow ? "bow" : "staff") + Side(aside) + Height(up);
    internal static string Beam(int aside, int up) => Holds + "beam" + Side(aside) + Height(up);
    internal static string Raised(int aside) => Holds + "high" + Side(aside);
    internal static string Turn(int aside) => aside == 0 ? SaddleAim.Lower : Holds + "turn" + Side(aside);
    private static string Side(int aside) => aside == 0 ? "_0" : $"_{(aside < 0 ? 'l' : 'r')}{Math.Abs(aside)}";
    private static string Height(int up) => up == 0 ? "_0" : $"_{(up > 0 ? 'u' : 'd')}{Math.Abs(up)}";

    private string _pose = "";
    private double _since;                                    // since the riding clip began, or the stride that the seat goes on with
    private int _aside = -1, _up = -1, _turn = -1;

    /// <summary>The seat the rider is in, or null while the riding clip itself is theirs.</summary>
    internal string? Body { get; private set; }
    /// <summary>The way they hold the weapon; null: it is down.</summary>
    internal string? Held { get; private set; }
    /// <summary>The way they turn as they swing the weapon in their hand; null: they have none. It is known before the swing begins, as their own game has it from the server.</summary>
    internal string? Turned { get; private set; }

    internal void Step(in AimStep step)
    {
        var before = _since;
        _since += Math.Max(0, step.Seconds);
        var changed = step.Pose != _pose;
        if (changed) (_pose, _since, before) = (step.Pose, 0, 0);
        var strides = Strides.TryGetValue(_pose, out var stride);
        var up = step.Arms is AimArms.Bow or AimArms.Staff;

        if (changed)
        {
            // Every riding clip begins with its move and every gait with its stride, and so does the seat that goes with it.
            if (Body is not null || up) Body = strides ? Seat(_pose, 0) : Still(_pose);
        }
        else if (up && Body is null)
        {
            if (Rests(_pose)) Body = Still(_pose);
            else if (strides && (_since == 0 ? 0 : Begins(before, _since, stride / Thirds)) is { } third) Body = Seat(_pose, third % Thirds);
        }
        else if (!up && Body is not null)
        {
            if (Rests(_pose)) Body = null;
            else if (strides && Begins(before, _since, stride) is not null) (Body, _since) = (null, 0);
        }
        Held = up && Body is not null ? Look(step) : null;
        if (Held is null) (_aside, _up) = (-1, -1);
        _turn = step.Arms.Swing() ? Sideways(step.Aside, _turn) : -1;
        Turned = _turn < 0 ? null : Turn(AsideSteps[_turn]);
    }

    /// <summary>The number of the part that began between these two moments, or null.</summary>
    internal static int? Begins(double before, double now, double part) => (int)Math.Floor(now / part + 1e-6) is var n && n != (int)Math.Floor(before / part + 1e-6) ? n : null;

    private string Look(in AimStep step)
    {
        _aside = Sideways(step.Aside, _aside);
        _up = Nearest(UpSteps, _up, step.Up);
        return Hold(step.Arms, AsideSteps[_aside], UpSteps[_up]);
    }

    // Over the horse's tail they stay on the side they are on.
    private static int Sideways(double aside, int now) =>
        Nearest(AsideSteps, now, now >= 0 && Math.Abs(aside) > Behind && AsideSteps[now] != 0 ? Math.CopySign(180, AsideSteps[now]) : aside);

    private static int Nearest(int[] steps, int now, double wanted)
    {
        var best = 0;
        for (var i = 1; i < steps.Length; i++)
            if (Math.Abs(wanted - steps[i]) < Math.Abs(wanted - steps[best])) best = i;
        return now >= 0 && Math.Abs(wanted - steps[now]) - Math.Abs(wanted - steps[best]) < 2 * Clings ? now : best;
    }
}
