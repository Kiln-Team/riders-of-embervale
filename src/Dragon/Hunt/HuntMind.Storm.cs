// SPDX-License-Identifier: MIT
// Her storm (out/dragon/fight2/STORM.md): a ring of fire lights up outside of them all and runs in, and the wind of her wings drives them towards it, without taking anybody's controls.
// Where the ring is and how it blows says StormCourse, and nothing else does; what the wind does to a body is done in the game's own step (StormWinds).
using System.Numerics;
using Kiln;

namespace WarHorse;

internal partial interface IHuntHost
{
    /// <summary>The game's own clock in this step, in nanoseconds: by it a wind is told.</summary>
    long Clock => 0;
    /// <summary>What blows at one of them from now on. Null: nothing any more.</summary>
    void Blows(EntityId who, StormBlown? blown) { }
    /// <summary>How fast a player is by what they are and wear.</summary>
    StormPace Pace(EntityId player) => StormPace.Player;
}

internal sealed partial class HuntMind
{
    private StormCourse _course;
    /// <summary>When she hangs over the middle: second 0 of the course. Until she does it is what she reckons.</summary>
    private double _hangsAt;
    /// <summary>Her wings have begun; so many of their gusts have been said; and from where her wind comes, for whoever stands behind something.</summary>
    private bool _stormBlows;
    private int _gusts;
    private Vector3 _windFrom;
    /// <summary>How high over the ground under her it still blows.</summary>
    private float _windHigh;
    private StormWind? _wind;
    /// <summary>What each of them has been told of it.</summary>
    private readonly Dictionary<EntityId, StormBlown> _blown = [];
    private double _looksBehind;

    internal StormCourse Course => _course;
    /// <summary>The second of her storm.</summary>
    internal double InTheStorm => _clock - _hangsAt;

    /// <summary>One sees it coming: she gathers herself, and out there, outside of them all, the ground lights up.</summary>
    private void StormComes(double left)
    {
        var far = Reached.Where(h => May(h.Now)).Select(h => (float)DragonPrey.Flat(h.Now.At - _under)).Where(f => f <= StormCourse.Most).DefaultIfEmpty(0).Max();
        _course = new(Math.Clamp(far + StormCourse.Beyond, StormCourse.Least, StormCourse.Most));
        (_stormSaid, _stormBlows, _gusts, _hangsAt) = (true, false, 0, _clock + left);
        MeansTheStorm();
        Flattens();
        _host.Does(new(DragonDoes.Storm, DragonPhase.Sign, _under, Ahead, _course.From, Seconds: (float)left));
    }

    /// <summary>She hangs there, and it begins.</summary>
    private void Storm(double since, Vector3 at)
    {
        (_stormBlows, _hangsAt) = (true, _clock - since);
        foreach (var hunter in _hunters.Values) hunter.Pace = null;
        (_windFrom, _windHigh, _looksBehind) = (_under + Vector3.UnitY * HuntNumbers.StormFrom, Math.Max(at.Y - _under.Y, 8), 0);
        _wind = new(new(_bait.X + _under.X, _bait.Y + _under.Y, _bait.Z + _under.Z), _course, _host.Clock - (long)(since * 1e9));
        _tosses = (HuntNumbers.TossStorm, HuntAct.Storm);
        _host.Does(new(DragonDoes.Storm, DragonPhase.Now, _under, Ahead, _course.From, Seconds: (float)StormCourse.Over));
        _host.Say(FormattableString.Invariant($"up there: her storm, over {_under.X:0} {_under.Z:0}, its ring from {_course.From:0} m in"));
    }

    private void MeansTheStorm()
    {
        foreach (var hunter in _hunters.Values)
            if (DragonPrey.Flat(hunter.Now.At - _under) <= _course.From) Means(hunter);
    }

    private void StormEnds()
    {
        if (!_stormSaid) return;
        (_stormSaid, _tosses) = (false, (HuntNumbers.TossStormOver, HuntAct.Storm));
        _host.Does(new(DragonDoes.Storm, DragonPhase.Over, _under, Ahead, _course.From));
        // Her wings stop: no wave of the ground begins any more either.
        if (InTheStorm < StormCourse.Over - 0.5) _flat?.Stops(InTheStorm);
        // Struck down in the middle of it. By itself her last front is still on its way then, and gets to whom it gets.
        if (_wind is { } wind && InTheStorm < StormCourse.Over - 0.5) _wind = wind with { Ends = InTheStorm + StormShare.Ahead };
    }

    /// <summary>In every step, whatever she does meanwhile.</summary>
    private void Storms(double seconds)
    {
        var t = InTheStorm;
        Lays(t);
        if (_stormSaid)
        {
            // After a pause of the server the storm still goes on for her, and on every screen it is over.
            if (t >= _course.Starts && t < StormCourse.Over) RingBurns(t);
            if (_stormBlows)
            {
                // Each beat of her wings is one gust, and a front that goes out from under her.
                for (; _gusts < StormCourse.Pushes.Count && t >= StormCourse.Pushes[_gusts]; _gusts++)
                {
                    _host.Does(new(DragonDoes.Gust, DragonPhase.Now, _under, Ahead, StormCourse.FrontTo));
                    MeansTheStorm();
                    if (_gusts == 0) Douses();
                }
                InTheEye(t, seconds);
                // Whoever stands outside of it all.
                if (_tosses is null && t < StormCourse.Over - HuntNumbers.TossFalls) _tosses = (HuntNumbers.TossStormAgain, HuntAct.Storm);
            }
        }
        if (_wind is { } wind) Winds(wind, t);
    }

    /// <summary>Her first gust blows out every pool of fire on the ground she lays anew: what burns there, and on every screen its flames. The ring's own fire is none of them.</summary>
    private void Douses()
    {
        _pools.RemoveAll(p => DragonPrey.Flat(p.At - _under) <= HuntFlat.Far);
        _host.Does(new(DragonDoes.Douses, DragonPhase.Now, _under, Reach: HuntFlat.Far));
    }

    /// <summary>From where the ring stands now out to where it lit up the ground burns, as any burning ground of hers does. One can run through it.</summary>
    private void RingBurns(double t)
    {
        var ring = _course.RingAt(t);
        foreach (var hunter in Reached)
        {
            var off = (hunter.Now.At - _under) with { Y = 0 };
            var far = off.Length();
            if (far < ring - HuntNumbers.RingWide || far > _course.From + HuntNumbers.RingWide || !May(hunter.Now)) continue;
            // Out where nobody has looked at the ground, whoever flies is over it.
            if (GroundAt(hunter.Now.At) is { } ground ? Math.Abs(hunter.Now.At.Y - ground) > HuntNumbers.PoolHigh : hunter.Now.Flies) continue;
            Scalds(hunter.Now.Entity, HuntBlow.Storm, OnGround(_under + off * ((ring - 2 * HuntNumbers.RingWide) / far)));
        }
    }

    /// <summary>Right under her it hardly blows, and before an edge and at whoever holds on to something not at all: whoever stays there gets something else. One can hang over the ring's fire too, so that goes for all of the ground it runs over.</summary>
    private void InTheEye(double t, double seconds)
    {
        var blows = t >= StormCourse.Pushes[0] && t < StormCourse.Over - HuntNumbers.TossFalls;
        foreach (var hunter in _hunters.Values)
        {
            var far = DragonPrey.Flat(hunter.Now.At - _under);
            var calm = far <= HuntNumbers.StormEye || far <= _course.From && (hunter.Now.Holds || At(hunter.Now.Entity) is not null) && IsAsHigh(hunter.Now.At) || far <= StormCourse.Ring && !hunter.Now.Flies && IsAtAnEdge(hunter.Now.At);
            hunter.InTheEye = blows && May(hunter.Now) && !Lies(hunter.Now.Entity) && calm ? hunter.InTheEye + seconds : 0;
            if (hunter.InTheEye <= HuntNumbers.EyeFor) continue;
            hunter.InTheEye = 0;
            var (what, from, to, takes) = Tossed(hunter, HuntAct.Storm);
            Throws(what, from, to, takes);
            Means(hunter);
        }
    }

    /// <summary>Tells everybody in it what blows at them, whenever that changes. Whoever sits on a mount goes with it, and on their own dragon with her: that is what is pushed.</summary>
    private void Winds(StormWind wind, double t)
    {
        if (t > StormCourse.Still || t > wind.Ends + StormWind.Drops)
        {
            WindStops();
            return;
        }
        var looks = _clock >= _looksBehind;
        if (looks) _looksBehind = _clock + HuntNumbers.LooksBehind;
        HashSet<EntityId> there = [];
        foreach (var hunter in Reached)
        {
            var (who, known) = (hunter.Now.Entity, false);
            if (DragonPrey.Flat(hunter.Now.At - _under) > StormCourse.Most + StormCourse.Beyond || !Under(who).IsNone) continue;
            if (hunter.Now.OnDragon) who = hunter.Now.Dragon;
            there.Add(who);
            // What nobody can tell in this step is as it was.
            if (looks && _host.Clear(_windFrom, hunter.Now.At + Vector3.UnitY) is { } free) hunter.IsBehind = !free;
            known = _blown.TryGetValue(who, out var was);
            var reaches = WindOn(hunter);
            // Whoever is thrown goes where the blow sends them, from its first moment on: that place was looked at.
            var share = !known || Lies(who) && was!.Share is not { Was: 0, To: 0 } ? new(reaches, reaches, t) : was!.Share.To == reaches ? was.Share : was.Share.Turns(reaches, t);
            StormBlown now = new(wind, hunter.Now.OnDragon ? StormPace.Player : (hunter.Pace ??= _host.Pace(who)), share);
            if (known && now == was) continue;
            _blown[who] = now;
            _host.Blows(who, now);
        }
        foreach (var gone in _blown.Keys.Where(k => !there.Contains(k)).ToArray())
        {
            _blown.Remove(gone);
            _host.Blows(gone, null);
        }
    }

    /// <summary>How much of the wind reaches somebody where they are. Everything between her wings and the ground is in it, whoever flies there too. Whoever lies on the ground has enough of it, whoever climbs is held by the game itself, whoever stands at a harpoon holds on to that, and
    /// over an edge it drives nobody.</summary>
    private float WindOn(Hunter hunter)
    {
        if (!May(hunter.Now) || Lies(hunter.Now.Entity) || hunter.Now.Holds || At(hunter.Now.Entity) is not null || !IsAsHigh(hunter.Now.At) || !hunter.Now.Flies && IsAtAnEdge(hunter.Now.At)) return 0;
        if (hunter.Now is { OnDragon: true, Drifts: false }) return 0;
        var share = hunter.Now.OnDragon ? HuntFlyers.WindOnThem : 1f;
        foreach (var less in (ReadOnlySpan<bool>)[hunter.IsBehind, Sunk(hunter.Now.At) >= HuntNumbers.StormShelter, hunter.Now.Shield])
            if (less) share *= HuntNumbers.StormLess;
        return share;
    }

    /// <summary>Between her wings and the ground, or not far below it.</summary>
    private bool IsAsHigh(Vector3 at) => at.Y - _under.Y is var up && up >= -8 && up <= _windHigh;

    /// <summary>A few metres on the way it blows they would fall too far, or into deadly Shroud. Where nobody has looked at the ground nobody can tell.</summary>
    private bool IsAtAnEdge(Vector3 at)
    {
        var off = (at - _under) with { Y = 0 };
        if (_floor?.Height(at) is not { } here || off.LengthSquared() < 0.01f) return false;
        for (var i = 1; i <= 2; i++)
        {
            var on = at + Vector3.Normalize(off) * (HuntNumbers.StormEdge * i / 2);
            if (_floor.Height(on) is { } there && (here - there > HuntThrows.FallsFree || _floor.Lives(on) is null)) return true;
        }
        return false;
    }

    private void WindStops()
    {
        foreach (var who in _blown.Keys) _host.Blows(who, null);
        _blown.Clear();
        _wind = null;
    }
}
