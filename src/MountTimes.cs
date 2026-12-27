// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The side of the horse a rider gets on or off. Left is its near side.</summary>
internal enum MountSide { Left, Right }

/// <summary>One way up to the stirrup: how far a rider walks, in how many seconds, and when a foot comes down (seconds from the start).
/// <paramref name="Lead"/>: a step or two that don't go straight at the saddle, by the degrees they are off it; more than 0 is towards the
/// horse's tail. <paramref name="Round"/>: a long one, made for the way round the animal from one spot beside it (x out on the side they get on, y ahead): only for whoever is too far for
/// all the others.</summary>
internal sealed record WalkUp(string Name, double Metres, double Seconds, double[] Steps, double Lead = 0, Vector2? Round = null);

/// <summary>
/// Where a rider sits on an animal, and when and where everything happens while they get on or off it: the sections "seat" and "mounting" of its file. art/ makes the
/// clips from the same numbers, so that the body in the clip and the player's place under it (<see cref="ClimbWay"/>) are one movement: after a change there the clips
/// have to be made anew. Places are metres on the animal (x right, y up, z forward) for the left side; the right side mirrors them.
/// </summary>
internal sealed class MountTimes
{
    internal MountTimes(MountPart file)
    {
        Seat = new(file["seat"].Place("place"), Quaternion.Identity);
        Bare = file["seat"].Has("bare") ? file["seat"].Place("bare") : null;
        if (Bare is { } back && Math.Abs(back.Z - Seat.Position.Z) < 0.01) throw file["seat"].Wrong("bare", "has to be a little ahead of the place, or behind it: a player's game tells the two apart by that");
        var mounting = file["mounting"];
        Outline = new(mounting.Rows("outline", 2));
        if (!Outline.Sound) throw mounting.Wrong("outline", "has to go round the animal's middle, clockwise as seen from above, and without a dent");

        Reach = mounting.Number("reach", Reach);
        if (Reach < Prompts.Reach) throw mounting.Wrong("reach", $"has to be {Prompts.Reach} m or more");
        LongestWalk = mounting.Number("longest_walk", LongestWalk);

        if (mounting.Find("gate") is { } gate)
        {
            var (x, z) = gate.Two("place");
            _gate = (x, z, gate.Number("half"));
            if (Outline.Depth(Gate(MountSide.Left)) >= 0) throw gate.Wrong("place", "has to be outside the outline");
        }

        var walk = mounting["walk"];
        (WalkUpRamp, FastestWalkUp) = (walk.Number("ramp"), walk.Number("fastest"));
        WalkUps = [.. walk.Each("ups").Select(way => new WalkUp(way.Text("name"), way.Number("metres"), way.Number("seconds"), way.Numbers("steps"), way.Number("lead", 0),
            way.Has("round") ? Spot(way.Two("round")) : null))];
        if (!WalkUps.Any(way => way is { Lead: 0, Round: null })) throw walk.Wrong("ups", "has to have one that goes straight");

        var up = mounting["up"];
        ((StandX, StandZ), StandYaw) = (up.Two("stand"), up.Number("yaw"));
        (StirrupAt, SeatedAt) = (up.Number("stirrup"), up.Number("seated"));
        ((RiseFrom, RiseTo), (CrossFrom, CrossTo), (TurnFrom, TurnTo), ClimbRamp) = (up.Two("rise"), up.Two("cross"), up.Two("turn"), up.Number("ramp"));

        var down = mounting["down"];
        ((DropFrom, DropTo), (AsideFrom, AsideTo), (DownTurnFrom, DownTurnTo), DownRamp) = (down.Two("drop"), down.Two("aside"), down.Two("turn"), down.Number("ramp"));
        (FeetDownAt, (LandX, LandZ), LandYaw) = (down.Number("feet_down"), down.Two("land"), down.Number("yaw"));
        ((BackFrom, BackTo), BackRamp, BackMetres) = (down.Two("back"), down.Number("back_ramp"), down.Number("back_metres"));
        (ClearOfHorse, StandsAt) = (down.Number("clear"), down.Number("stands"));

        if (mounting.Find("behind") is { } behind)
        {
            ((BehindFrom, BehindTo), BehindRamp) = (behind.Two("move"), behind.Number("ramp"));
            (BehindFeetDownAt, BehindZ, BehindStandsAt) = (behind.Number("feet_down"), behind.Number("z"), behind.Number("stands"));
            HasBehind = true;
        }
        if (mounting.Find("fall") is not { } fall) return;
        Fall = fall.Rows("way", 5);
        if (Fall.Length < 2) throw fall.Wrong("way", "has to have two rows or more");
        FallCourses = [.. Enumerable.Range(1, 4).Select(number => new Course(Fall, number))];
        (FallLandsAt, FallStandsAt) = (fall.Number("lands"), fall.Number("stands"));
    }

    /// <summary>The rider's own place in the saddle. Their origin is at the boots, 0.50 m below the hips.</summary>
    internal AttachmentOffset Seat { get; }
    /// <summary>Their place where there is no saddle under them and their body is in a clip made for one: the back is lower, and they sit farther ahead on it. Null for an animal that nobody
    /// rides without a saddle. In the clips of a bare back itself (<see cref="WildPoses"/>) the body is that much lower already, and the place is that of the saddle.</summary>
    internal Vector3? Bare { get; }
    /// <summary>The place between those two: 0 in the saddle, 1 on the bare back.</summary>
    internal AttachmentOffset SeatOn(double bare) =>
        bare <= 0 || Bare is not { } back ? Seat : Seat with { Position = Vector3.Lerp(Seat.Position, back, (float)Math.Min(1, bare)) };
    /// <summary>The one of them that is so far ahead on the animal.</summary>
    internal AttachmentOffset SeatAt(double ahead) => Bare is not { } back ? Seat : SeatOn((ahead - Seat.Position.Z) / (back.Z - Seat.Position.Z));
    /// <summary>The room it takes from somebody who walks round it.</summary>
    internal MountOutline Outline { get; }

    /// <summary>From how far, along the ground, somebody gets on. On one with a long tail it is more, so that the prompt does something wherever they stand beside it.</summary>
    internal readonly double Reach = Prompts.Reach;
    /// <summary>A walk longer than this would be a race: that player gets straight into the saddle. An animal with clips for longer ones says so.</summary>
    internal readonly double LongestWalk = ClimbWay.LongestWalk;

    // ------------------------------------------------------------------------------------------------------- the walk up
    /// <summary>Beside the stirrup, where the walk ends and the climb begins.</summary>
    internal readonly double StandX, StandZ;
    /// <summary>Degrees to the right of the horse's own heading: the rider faces the saddle, a little to the front.</summary>
    internal readonly double StandYaw;
    /// <summary>Getting under way and coming to a stop.</summary>
    internal readonly double WalkUpRamp;
    /// <summary>Metres per second. The player's place moves 30 times a second: faster than this it would be seen to jump, so the next longer clip goes.</summary>
    internal readonly double FastestWalkUp;
    /// <summary>One clip for each of these and each side. A rider takes the one nearest to the way they have; the last step is always the
    /// far foot, which jumps. The longest straight one is the last of the straight ones. Those with a lead are for somebody who stands along the horse's flank
    /// already: up towards its head, across towards its tail, and back.</summary>
    internal readonly WalkUp[] WalkUps;

    /// <summary>A place beside the animal, the same for both sides.</summary>
    private static Vector2 Spot((double X, double Z) at) => new((float)Math.Abs(at.X), (float)at.Z);

    // ------------------------------------------------------------------------------------- the climb, seconds after the walk
    internal readonly double StirrupAt, SeatedAt;
    // The player's own place: it leaves the ground with the far foot, and is in the saddle a moment before the body has settled.
    internal readonly double RiseFrom, RiseTo, CrossFrom, CrossTo, TurnFrom, TurnTo, ClimbRamp;
    /// <summary>Metres one move of the rider may be long, as long as the server keeps up (<see cref="Ride"/>).</summary>
    internal const double LongestMove = 0.145;

    // ---------------------------------------------------------------------------------- the way down, seconds after its start
    internal readonly double DropFrom, DropTo, AsideFrom, AsideTo, DownTurnFrom, DownTurnTo, DownRamp, FeetDownAt;
    /// <summary>Where the feet come down, and which way the rider looks.</summary>
    internal readonly double LandX, LandZ, LandYaw;
    /// <summary>Then two steps back, out of the horse's own room: the game lets nobody stand inside it.</summary>
    internal readonly double BackFrom, BackTo, BackRamp, BackMetres;
    /// <summary>Metres from the horse's middle the rider has to stand at least: its collider and half a person. Nearer than that the game
    /// doesn't see them standing, and holds them where they are for seconds.</summary>
    internal readonly double ClearOfHorse;
    /// <summary>The rider stands on their own feet: the ride ends here.</summary>
    internal readonly double StandsAt;

    // Off over the croup, between two walls: seconds after its start, and where the rider comes down behind the horse.
    /// <summary>Not over every animal's back end is there a way.</summary>
    internal readonly bool HasBehind;
    internal readonly double BehindFrom, BehindTo, BehindRamp, BehindFeetDownAt, BehindZ, BehindStandsAt;

    // --------------------------------------------------------------------------------------------- thrown off a wild horse
    /// <summary>The player's own place while they fall, along a smooth line through these: seconds after they leave the horse's back, metres out to the side,
    /// up over the ground they land on (over the horse's feet as long as they sit) and ahead on the horse, and the degrees they have turned back to it. art/anim/bareback.py makes the
    /// clip on it. Empty for one that throws nobody.</summary>
    internal readonly double[][] Fall = [];
    /// <summary>Each of these numbers over the time: out, up, ahead and turned.</summary>
    internal readonly Course[] FallCourses = [];
    internal bool HasFall => Fall.Length > 0;
    /// <summary>The body hits the ground, and it stands on its feet again.</summary>
    internal readonly double FallLandsAt, FallStandsAt;

    // ------------------------------------------------------------------------------------------------- the places beside it
    internal Vector2 Stand(MountSide side) => new((float)(-Sides.Out(side) * StandX), (float)StandZ);
    internal Vector2 Land(MountSide side) => new((float)(-Sides.Out(side) * LandX), (float)LandZ);

    /// <summary>For one whose legs stand far out: people get on and off close to its middle, and between two legs is the way there. Its place outside the outline, and how far to each side of
    /// the straight line from there to <see cref="Stand"/> there is room.</summary>
    private readonly (double X, double Z, double Half)? _gate;
    private Vector2 Gate(MountSide side) => new((float)(-Sides.Out(side) * _gate!.Value.X), (float)_gate.Value.Z);

    /// <summary>Between those two legs.</summary>
    internal bool InGate(MountSide side, Vector2 at)
    {
        if (_gate is not { } gate) return false;
        var (door, stand) = (Gate(side), Stand(side));
        var (inward, off) = (Vector2.Normalize(stand - door), at - door);
        return Vector2.Dot(off, inward) >= 0 && Math.Abs(off.X * inward.Y - off.Y * inward.X) <= gate.Half;
    }

    /// <summary>The way to where they get on: round the animal, and in between its legs where it has them far out.</summary>
    internal List<Vector2> WayTo(MountSide side, Vector2 from)
    {
        if (_gate is null) return Outline.Around(from, Stand(side));
        if (InGate(side, from)) return [from, Stand(side)];
        return [.. Outline.Around(from, Gate(side)), Stand(side)];
    }

    /// <summary>Where the rider stands in the end: back from the landing, still facing the saddle.</summary>
    internal Vector2 StandsAfter(MountSide side)
    {
        var yaw = -Sides.Out(side) * LandYaw * Math.PI / 180;
        return Land(side) - new Vector2((float)Math.Sin(yaw), (float)Math.Cos(yaw)) * (float)BackMetres;
    }

    /// <summary>Where somebody who fell stands on level ground.</summary>
    internal Vector2 FallsTo(MountSide side) => new((float)(Sides.Out(side) * Fall[^1][1]), (float)Fall[^1][3]);

    // -------------------------------------------------------------------------------------------------------- short ways
    /// <summary>From wherever the rider is into the saddle, when the horse is already going.</summary>
    internal const double HurrySeconds = 0.3;
    /// <summary>At a gallop the horse stops first. After this long the rider gets off, whatever it still does.</summary>
    internal const double LongestStop = 1.3;

    internal static string UpClip(MountSide side, WalkUp way) => $"saddle_up_{Letter(side)}{way.Name}";
    internal static string DownClip(MountSide side) => $"saddle_down_{Letter(side)}";
    internal const string BehindClip = "saddle_down_b";
    internal static string FallClip(MountSide side) => $"bare_off_{Letter(side)}";
    private static char Letter(MountSide side) => side == MountSide.Left ? 'l' : 'r';

    /// <summary>0 .. 1 between two moments, speeding up over the first <paramref name="up"/> seconds and slowing down over the last
    /// <paramref name="down"/>: the speed never jumps.</summary>
    internal static double Run(double t, double from, double to, double up, double down)
    {
        var length = to - from;
        t -= from;
        if (t <= 0) return 0;
        if (t >= length) return 1;
        var most = Math.Min(1, length / (up + down));
        (up, down) = (up * most, down * most);
        var speed = 1 / (length - (up + down) / 2);
        if (t < up) return speed * t * t / (2 * up);
        if (t <= length - down) return speed * (t - up / 2);
        var left = length - t;
        return 1 - speed * left * left / (2 * down);
    }
}
