// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A trap in a player's hand, in their own game: where it would stand, what the server is asked and when, and what is shown. No drawing and no game in here.</summary>
internal sealed class TrapHand(Action<TrapAsk> asks)
{
    /// <summary>Milliseconds: the next question at the earliest, again without anything having moved (while it fits, and while it doesn't: they may be cutting down what is in the way), and how long an answer counts.</summary>
    internal const long AsksEvery = 150, AsksAgain = 4000, AsksAgainBad = 1000, Counts = 6000;
    /// <summary>So much has to change before it is asked about again, and as long as it is that near to what was answered the answer still counts.</summary>
    private const double Moves = 0.2, Turns = 1.5, StillNear = 3, StillTurned = 20;

    private int _turned;
    private uint _number;
    private TrapPose? _askedFor;
    private long _askedAt, _saidAt;
    private bool _set, _turn, _held;

    /// <summary>What is shown: where it would stand, and what the server said about that place. Null: they hold no trap.</summary>
    internal sealed record View(TrapPose Pose, TrapSays? Says);

    internal View? Shown { get; private set; }
    /// <summary>The server's last word.</summary>
    internal TrapSays? Said { get; private set; }

    /// <summary>The camera looks at about the character's head: so far below it are the feet.</summary>
    private const double HeadAbove = 1.6;

    /// <summary>Where the player of this camera stands and which way they look, level. Null without a camera, or with one that looks straight up or down.</summary>
    internal static (WorldPosition Feet, Vector3 Looks)? Stands(RenderCamera camera)
    {
        if (!camera.Valid) return null;
        var looks = camera.Forward with { Y = 0 };
        var head = camera.Pivot;
        return looks.Length() < 0.01f ? null : (head with { Y = head.Y - HeadAbove }, Vector3.Normalize(looks));
    }

    /// <summary>Where it would stand: the bait where they look, the posts and the net behind it, square to their view, and turned by the block key from there.</summary>
    /// <param name="hit">What the crosshair is on, if it is on anything.</param>
    internal TrapPose Aim(WorldPosition feet, Vector3 looks, WorldPosition? hit)
    {
        var way = looks with { Y = 0 };
        way = way.Length() < 0.01f ? Vector3.UnitZ : Vector3.Normalize(way);
        var (far, high) = (TrapNumbers.Usual, feet.Y);
        if (hit is { } on)
        {
            far = Math.Clamp(Math.Sqrt((on.X - feet.X) * (on.X - feet.X) + (on.Z - feet.Z) * (on.Z - feet.Z)), TrapNumbers.Nearest, TrapNumbers.Farthest);
            // A look at a tree top isn't a place on the ground.
            if (Math.Abs(on.Y - feet.Y) < 4) high = on.Y;
        }
        // She looks at whoever lays it when nothing is turned.
        var yaw = MathF.Atan2(-way.X, -way.Z) * 180 / MathF.PI + _turned * TrapNumbers.TurnsBy;
        return new(new(feet.X + way.X * far, high, feet.Z + way.Z * far), MathF.IEEERemainder(yaw, 360));
    }

    /// <summary>One step of their game.</summary>
    /// <param name="pose">Null: they hold no trap, or have a menu open.</param>
    internal void Step(TrapPose? pose, bool sets, bool turns, long now)
    {
        // The key that was down when they took it into their hand isn't meant for it.
        var fresh = !_held && pose is not null;
        _held = pose is not null;
        var (set, turn) = (sets && !_set && !fresh, turns && !_turn && !fresh);
        (_set, _turn) = (sets, turns);
        if (pose is not { } at)
        {
            (Shown, Said, _askedFor, _turned) = (null, null, null, 0);
            return;
        }
        if (turn)
        {
            _turned = (_turned + 1) % (int)(360 / TrapNumbers.TurnsBy);
            at = at with { Yaw = MathF.IEEERemainder(at.Yaw + TrapNumbers.TurnsBy, 360) };
        }
        if (set) Asks(at, true, now);
        else if (now - _askedAt >= AsksEvery && (_askedFor is not { } last || !last.IsNear(at, Moves, Turns) || now - _askedAt >= (Said is { No: TrapNo.None } ? AsksAgain : AsksAgainBad))) Asks(at, false, now);
        Shown = new(at, Said is { } said && now - _saidAt < Counts && said.Pose.IsNear(at, StillNear, StillTurned) ? said : null);
    }

    private void Asks(TrapPose pose, bool sets, long now)
    {
        (_askedFor, _askedAt) = (pose, now);
        asks(new(++_number, pose, sets));
    }

    internal void Receive(TrapSays says, long now)
    {
        // An answer to a question from before they put the last one away.
        if (_askedFor is null || Said is { } last && says.Number < last.Number) return;
        (Said, _saidAt) = (says, now);
    }

    internal void Forget() => Step(null, false, false, 0);
}

/// <summary>What is said below the ghost, in words.</summary>
internal static class TrapWords
{
    /// <param name="says">Null: nobody has looked yet.</param>
    /// <param name="text">A line of the mod's texts with what goes into it.</param>
    internal static string Of(TrapSays? says, WorldPosition feet, Vector3 looks, Func<string, object?[], string> text)
    {
        string Metres(double m) => Math.Max(1, Math.Round(Math.Abs(m))).ToString(System.Globalization.CultureInfo.InvariantCulture);
        string There(WorldPosition at) => text(Side(at, feet, looks), [Metres(Along(at, feet))]);
        switch (says?.No)
        {
            case null or TrapNo.NotReady: return text("trap/looks", []);
            case TrapNo.None: return text("trap/fits", []);
            case TrapNo.TooFar: return text("trap/too-far", []);
            case TrapNo.AtBase: return text("dragon-hunt/at-base", [HuntNumbers.FromBase]);
            case TrapNo.NoSky: return text("trap/no-sky", []);
            case TrapNo.Uneven when says.Where is { } where: return text(says.Much > 0 ? "trap/too-high" : "trap/too-low", [Metres(says.Much), There(where)]);
            case TrapNo.Uneven: return text("dragon-hunt/uneven", [HuntNumbers.Around * 2]);
            case TrapNo.InTheWay when says.Marks is [var first, ..]:
                var line = text("trap/in-the-way", [text(Names[first.Is], []), There(first.Middle)]);
                return says.Marks.Count == 1 ? line : line + " " + text("trap/and-more", [says.Marks.Count - 1]);
            case TrapNo.InTheWay: return text("dragon-hunt/blocked", [HuntNumbers.Clearing]);
            case TrapNo.Land: return says.Where is { } wall ? text("trap/land", [There(wall)]) : text("dragon-hunt/blocked", [HuntNumbers.Clearing]);
            case TrapNo.Shroud: return says.Where is { } deadly ? text("trap/deadly-shroud", [There(deadly)]) : text("dragon-hunt/deadly-shroud", []);
            case TrapNo.NearTrap: return text("trap/near-trap", [Metres(says.Much), TrapNumbers.Apart]);
            case TrapNo.YoursStands: return says.Where is { } yours ? text("trap/yours-stands", [Metres(Along(yours, feet)), text(Compass(yours, feet), [])]) : text("trap/one-each", []);
            case TrapNo.Sits: return text("horse/get-down-first", []);
            default: return text("dragon-hunt/cant-build", []);
        }
    }

    internal static readonly IReadOnlyDictionary<TrapThing, string> Names = new Dictionary<TrapThing, string>
    {
        [TrapThing.Something] = "trap/thing", [TrapThing.Tree] = "trap/thing-tree", [TrapThing.Bush] = "trap/thing-bush", [TrapThing.Rock] = "trap/thing-rock", [TrapThing.Ruin] = "trap/thing-ruin",
    };

    /// <summary>"... m ahead of you", "to your left", as they look now.</summary>
    internal static string Side(WorldPosition at, WorldPosition feet, Vector3 looks)
    {
        var (x, z) = ((float)(at.X - feet.X), (float)(at.Z - feet.Z));
        var (ahead, right) = (x * looks.X + z * looks.Z, x * looks.Z - z * looks.X);
        return MathF.Abs(right) <= MathF.Abs(ahead) * 0.6f ? ahead >= 0 ? "trap/ahead" : "trap/behind" : ahead < 0 && MathF.Abs(right) < MathF.Abs(ahead) ? "trap/behind" : right > 0 ? "trap/right" : "trap/left";
    }

    private static readonly string[] s_compass = ["trap/north", "trap/north-east", "trap/east", "trap/south-east", "trap/south", "trap/south-west", "trap/west", "trap/north-west"];

    /// <summary>North is ahead on the map: as Kiln's camera has it, and the game's compass.</summary>
    internal static string Compass(WorldPosition at, WorldPosition from)
    {
        var heading = Math.Atan2(at.X - from.X, at.Z - from.Z) * 180 / Math.PI;
        return s_compass[(int)Math.Round((heading + 360) / 45) % 8];
    }

    private static double Along(WorldPosition a, WorldPosition b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}
