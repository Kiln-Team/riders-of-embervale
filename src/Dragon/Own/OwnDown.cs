// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a rider reads about landing while they fly.</summary>
internal enum OwnLanding : byte
{
    None,
    /// <summary>Low enough to think of it: the key for it.</summary>
    Can,
    /// <summary>She goes down with them, and they can still fly on.</summary>
    Lands,
    /// <summary>They fly her down without the key, and she looks for a place there.</summary>
    Looks,
    /// <summary>She dives straight into the ground: they can still pull out.</summary>
    Dives,
}

/// <summary>
/// Her rider wants down to the ground. With Sneak she goes there by herself, from any height: steeply, with her wings half shut, then she brakes and glides low over the land, the way they look, until
/// she has a place. Without it they fly her down themselves, and she only looks for one.
/// </summary>
/// <param name="asked">With Sneak.</param>
/// <param name="keys">What they hold already is no key pressed to fly on.</param>
/// <param name="over">Metres over the ground, when known.</param>
internal sealed class OwnDown(bool asked, in AirWish keys, double? over, double speed, bool stands)
{
    private bool _boosts = keys.Surges;
    private int _again;
    private bool _brakes;

    internal bool Asked => asked;
    /// <summary>She stands in the air and looks right below her first.</summary>
    internal bool Stands { get; private set; } = stands && over < OwnNumbers.LandsBelow;
    /// <summary>Seconds since they wanted it, and those in which she was low enough and looked.</summary>
    internal double Since { get; private set; }
    internal double Looked { get; private set; }
    private int _looks, _places, _even, _things, _deadly, _unknown, _onlyDeadly;

    private double _there;

    /// <param name="there">She is on the ground already, or skips over it.</param>
    internal void Passes(double seconds, bool looks, bool there) => (Since, Looked, _there) = (Since + seconds, Looked + (looks ? seconds : 0), _there + (there ? seconds : 0));

    /// <summary>They have pushed her onto the ground and hold her there: they mean it, so a poor place is better than none.</summary>
    internal bool Squeezes => !asked && _there >= OwnNumbers.FlownSqueezes;
    /// <summary>And still: the least bad place there is. Never one in Shroud that kills, and never in a rock.</summary>
    internal bool TakesAny => !asked && _there >= OwnNumbers.FlownTakesAny;

    /// <summary>They pressed something to fly on; null: they didn't. Sneak is none of that, however often they press it. The other keys to fly with are no word against it: a side steers her, forward and back do nothing.</summary>
    internal string? TakesBack(in AirWish now)
    {
        // One that they held already when they asked for this counts only once they have let go of it.
        var anew = now.Surges && !_boosts;
        _boosts = now.Surges;
        return now.Beats ? "Jump" : anew ? "Shift+W" : null;
    }

    /// <summary>They steer her somewhere else.</summary>
    internal static bool Steers(in AirWish now) => Math.Abs(now.Side) >= RollKeys.Pushed;

    /// <summary>They have steered her off her way to a place: on, to the next one.</summary>
    internal void GoesOn() => Stands = false;

    /// <summary>They fly her down, and then up again: forward held, and a look well over the sky's edge. Forward alone is held by everybody who flew her there, and a rider who is being carried
    /// down looks about: neither is a word against it.</summary>
    internal static bool PullsOut(in AirWish now) => OwnNumbers.Air.Asked(now.Pitch) > OwnNumbers.PullsUp && now.Forward > Reins.BackPull;

    /// <summary>How she goes there by herself: their look and a side only say which way.</summary>
    internal AirWish Goes(in AirWish now, double? high, double fast)
    {
        if (Stands) return new(-1, now.Side, true, false, false, 0, now.Yaw, Wings.LevelLook);
        // As steep as that height is worth: from far up all of it, and flatter and flatter near where she looks for a place.
        var sinks = high is { } air ? Math.Max(0, air - OwnNumbers.LooksLow) / OwnNumbers.DownEases : double.PositiveInfinity;
        var down = Math.Min(OwnNumbers.DownSteep, Math.Asin(Math.Clamp(sinks / Math.Max(fast, 10), 0, 1)) * 180 / Math.PI);
        // Too low her wings work.
        var works = high < OwnNumbers.LooksLow * 0.7;
        _brakes = high < OwnNumbers.BrakesFrom && fast > (_brakes ? OwnNumbers.LooksFast : works ? OwnNumbers.NearFastest : OwnNumbers.LooksFast + 4);
        return new(_brakes ? -1 : works ? 1 : 0, now.Side, false, false, false, 0, now.Yaw, OwnNumbers.Air.LookFor(-down));
    }

    /// <summary>The next places to look at from here: ahead first, then farther and farther round.</summary>
    internal IReadOnlyList<OwnPlace> Places(System.Numerics.Vector3 at, System.Numerics.Vector3 velocity, float heading, float high, float size) =>
        [.. (asked ? OwnRoom.Before(at, velocity, heading, high, _again) : OwnRoom.Under(at, velocity, heading, size)).Where(p => !_spoilt.Any(s => Flat(p.At - s) < OwnNumbers.SpoiltWide))];

    private static float Flat(System.Numerics.Vector3 way) => MathF.Sqrt(way.X * way.X + way.Z * way.Z);
    private readonly List<System.Numerics.Vector3> _spoilt = [];

    /// <summary>The Shroud on the way to that place kills: on, to one that isn't near it.</summary>
    internal void Spoils(System.Numerics.Vector3 place)
    {
        _spoilt.Add(place);
        GoesOn();
    }

    /// <summary>One look is over.</summary>
    internal void Saw(OwnRoom room) =>
        (_looks, _places, _even, _things, _deadly, _unknown, _onlyDeadly) = (_looks + 1, _places + room.LookedAt, _even + room.WereEven, room.Solids?.Count ?? 0, _deadly + room.Deadly, _unknown + room.Unknown, room.Deadly > 0 && room.WereEven == 0 ? _onlyDeadly + 1 : 0);

    /// <summary>All even ground about there lies in Shroud that kills. Flown down by hand they have to hear it at the first look, or it is too late.</summary>
    internal bool Deadly => _onlyDeadly >= (asked ? OwnNumbers.DeadlyLooks : 1);

    /// <summary>How uneven the ground may be in this look.</summary>
    internal float Rough => TakesAny ? OwnNumbers.AnyRough : Squeezes ? 2 : Math.Min(OwnNumbers.RiddenRough + OwnNumbers.RiddenRougher * _again, 2);

    /// <summary>Nothing there for her: on, and another look.</summary>
    internal void Again() => (_again, Stands) = (_again + 1, false);

    /// <summary>The whole of it in one line for the log.</summary>
    internal string Tells(string came) =>
        $"landing {(asked ? "with Sneak" : "by flying down")} from {(over is { } high ? $"{high:0} m" : "an unknown height")} at {speed:0} m/s: {came} after {Since:0.0} s; {_looks} looks at {_places} places, {_even} of them even{(_deadly > 0 ? $" and {_deadly} more in deadly Shroud" : "")}{(_unknown > 0 ? $" and {_unknown} more where nobody knows the Shroud" : "")}, {_things} things stand there";
}
