// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One place to hide in.</summary>
/// <param name="Yaw">The way whoever hides there looks, in degrees: the thing that stands there has its opening for the tail behind.</param>
/// <param name="Turn">How the thing stands: that way round, and leaning as the ground does.</param>
internal readonly record struct Hideout(WorldPosition At, double Yaw, Quaternion Turn);

/// <summary>
/// The hiding places around one animal's home, over it and under it too. They are looked for one after the other, a few questions to the ground in each step, and stand there for as long as it does
/// (<see cref="Clears"/>). The search goes over the land from its home to the place: whatever is found one can walk to. Where that ends before a cliff, the place is a pace before it.
/// </summary>
internal sealed class ThiefDen(ThiefLife life, IPlayHost host, ThiefThicket made, WorldPosition home, ulong seed)
{
    /// <summary>So many spots are tried for each place, and so many while there are fewer than its whole game needs. Those are looked for nearer and farther than the others by so much, and may lie
    /// so much closer together.</summary>
    private const int Tries = 6, TriesInNeed = 16;
    private const double Wider = 1.3;
    /// <summary>The way there is felt in steps of so many metres, of which none goes up or down farther than this: 40 degrees. So many of them in one step of the server.</summary>
    private const double Paces = 3, Climbs = 2.5;
    private const int PacesAtOnce = 6;
    /// <summary>The ways round it that are looked at, and how far the ground may lean there to the side, in degrees. The way it looks goes along the slope, and is nearly level.</summary>
    private const int Ways = 8;
    private const double Leans = 25;
    /// <summary>Steps after which a spot nobody can say anything about is given up.</summary>
    private const int Asks = 60;
    /// <summary>Nobody sees one go who is nearer than this.</summary>
    private const double Lingers = 60;

    private readonly List<Hideout> _places = [];
    private readonly List<IDisposable> _things = [];
    private WildDice _dice = new(WildDice.Mix(seed, WildDice.Of("den")));
    private readonly Dictionary<string, int> _wrong = [];
    private Flat _spot;
    private double _yaw, _gone, _height, _before;
    private int _tried, _asked;

    internal IReadOnlyList<Hideout> Places => _places;
    /// <summary>It has looked everywhere, or has all it wants.</summary>
    internal bool Done => _places.Count >= life.Places || _tried >= life.Places * (_places.Count < life.Fewest ? TriesInNeed : Tries);
    private bool InNeed => _tried >= life.Places * Tries;
    private (double Least, double Most) Ring => InNeed ? (life.Ring.Least / Wider, life.Ring.Most * Wider) : life.Ring;
    /// <summary>How many spots were looked at, and how many of them were nothing, by what was wrong there.</summary>
    internal string Seen => $"{_places.Count} of {_tried}; {string.Join(", ", _wrong.OrderByDescending(one => one.Value).Select(one => $"{one.Key} {one.Value}"))}";

    /// <summary>One step of the search.</summary>
    internal void Looks()
    {
        if (Done) return;
        if (_asked == 0 && _gone <= 0)
        {
            // Each place in its own part of the ring, so that they lie all around.
            var part = 360.0 / life.Places;
            var (least, most) = Ring;
            _spot = Flat.Of(home).Along(_tried % life.Places * part + _dice.Between(0, part * 0.7), _dice.Between(least, most));
            _yaw = _dice.Between(0, 360);
            _height = home.Y;
        }
        var (found, place, wrong) = Fits();
        if (found == Probe.Later && (wrong.Length == 0 || ++_asked < Asks)) return;
        (_tried, _asked, _gone) = (_tried + 1, 0, 0);
        if (found != Probe.Yes)
        {
            _wrong[wrong] = _wrong.GetValueOrDefault(wrong) + 1;
            return;
        }
        _places.Add(place);
        if (host.Stands(made.Thing, place.At, place.Turn, Lingers) is { } thing) _things.Add(thing);
    }

    /// <summary>Whether it can stand there: dry ground one can walk to, that leans no more than a thing can, with room for it, and for the leap into it from behind. If not, what is wrong there.</summary>
    /// <returns><see cref="Probe.Later"/> with nothing wrong: it is still on its way there.</returns>
    private (Probe Found, Hideout Place, string Wrong) Fits()
    {
        foreach (var other in _places)
            if (Flat.Of(other.At).To(_spot) < life.Apart / (InNeed ? Wider : 1)) return (Probe.No, default, "too near to another");
        var (from, all) = (Flat.Of(home), Flat.Of(home).To(_spot));
        var way = from.Toward(_spot);
        for (var paces = 0; _gone < all; paces++)
        {
            if (paces == PacesAtOnce) return (Probe.Later, default, "");
            var on = Math.Min(all, _gone + Paces);
            var next = from.Along(way, on);
            var (felt, step) = host.Awaits(new(next.X, _height + Climbs, next.Z), 2 * Climbs);
            if (felt == Probe.No && _gone - Paces >= Ring.Least)
            {
                (_spot, _gone, _height) = (from.Along(way, _gone - Paces), _gone - Paces, _before);
                return (Probe.Later, default, "");
            }
            if (felt != Probe.Yes) return (felt, default, "no way there");
            if (host.Water(step)) return (Probe.No, default, "water");
            (_gone, _height, _before) = (on, step.Y, _height);
        }
        WorldPosition at = new(_spot.X, _height, _spot.Z);
        var ring = new WorldPosition[Ways];
        for (var i = 0; i < Ways; i++)
        {
            var (found, ground, why) = Beside(at, _yaw + i * 360.0 / Ways, life.Room, life.Room * Math.Tan(Leans * Math.PI / 180));
            if (found != Probe.Yes) return (found, default, why);
            ring[i] = ground;
        }
        // The slope through all of them: what stands there leans with it, and so none of them may lie far over or under it.
        var (east, north) = (0.0, 0.0);
        foreach (var one in ring) (east, north) = (east + (one.Y - at.Y) * (one.X - at.X), north + (one.Y - at.Y) * (one.Z - at.Z));
        (east, north) = (east / (Ways / 2.0 * life.Room * life.Room), north / (Ways / 2.0 * life.Room * life.Room));
        foreach (var one in ring)
            if (Math.Abs(one.Y - at.Y - east * (one.X - at.X) - north * (one.Z - at.Z)) > life.Level * 0.75) return (Probe.No, default, "uneven");
        var (later, last) = (false, "too steep");
        double Pitch(int i) => Math.Max(Math.Abs(ring[i].Y - at.Y), Math.Abs(ring[(i + Ways / 2) % Ways].Y - at.Y));
        // Along the slope rather than up or down it; where it is level any way round is as good, and the first one is by chance.
        foreach (var i in Enumerable.Range(0, Ways).OrderBy(i => (int)(Pitch(i) / life.Level * 4)))
        {
            if (Pitch(i) > life.Level) break;
            var yaw = (_yaw + i * 360.0 / Ways) % 360;
            var (found, why) = Room(at, ring, i, yaw);
            if (found == Probe.Yes) return (found, new(at, yaw, Stands(yaw, east, north)), "");
            (later, last) = (later || found == Probe.Later, why);
        }
        return (later ? Probe.Later : Probe.No, default, last);
    }

    /// <summary>Whether nothing is in the way there, all around and for the leap from behind.</summary>
    private (Probe Found, string Wrong) Room(WorldPosition at, WorldPosition[] ring, int way, double yaw)
    {
        for (var i = 0; i < Ways; i += Ways / 4)
            if (Clear(at, ring[(way + i) % Ways]) is not Probe.Yes and var no) return (no, "something in the way");
        var (found, behind, why) = Beside(at, yaw + 180, life.LeapsFrom, life.Level * 2);
        return found != Probe.Yes ? (found, why == "too steep" ? "no room for the leap" : why) : (Clear(at, behind), "something in the way");
    }

    private Probe Clear(WorldPosition at, WorldPosition to) => host.AwaitsClear(at with { Y = at.Y + 1.2 }, to with { Y = to.Y + 1.2 });

    /// <summary>The ground beside it, no more than so much higher or lower.</summary>
    private (Probe Found, WorldPosition At, string Wrong) Beside(WorldPosition at, double way, double far, double higher)
    {
        var to = Flat.Of(at).Along(way, far);
        var (found, ground) = host.Awaits(new(to.X, at.Y + higher, to.Z), 2 * higher);
        return found != Probe.Yes ? (found, default, "too steep") : host.Water(ground) ? (Probe.No, default, "water") : (found, ground, "");
    }

    /// <summary>That way round, and then leaning as the ground does.</summary>
    private static Quaternion Stands(double yaw, double east, double north)
    {
        var up = Vector3.Normalize(new((float)-east, 1, (float)-north));
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180));
        var axis = Vector3.Cross(Vector3.UnitY, up);
        return axis.Length() < 1e-4f ? turn : Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(up.Y, -1, 1))) * turn);
    }

    /// <summary>Nothing of it stands there any more, once nobody is near.</summary>
    internal void Clears()
    {
        foreach (var thing in _things) thing.Dispose();
        _things.Clear();
    }
}
