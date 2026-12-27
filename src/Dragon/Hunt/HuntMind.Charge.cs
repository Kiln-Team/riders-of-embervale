// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What comes before her dive (<see cref="RageCourse"/>): she comes down on her feet before them, charges herself up there, and springs. She never leaves it out and never breaks it off: where there is no room for it before them
/// she does it where she comes down, and where they shoot her out of the air, where she lies, as soon as she is up again.
/// </summary>
internal sealed partial class HuntMind
{
    /// <summary>Her time in the air ends with it, this time. From then on until she has struck she can't be beaten.</summary>
    private bool _toCharge;
    /// <summary>The second of her charge; less than 0: she gets up first. And the seconds until it is said again, and whether it has been.</summary>
    private double _charged, _chargeAgain;
    private bool _chargeSaid;
    /// <summary>Where she will fall, and how she will look then. Null: no place has been found yet.</summary>
    private (Vector3 Middle, float Ends)? _aims;
    /// <summary>Where she sprang.</summary>
    private Vector3 _sprang;
    private bool _leftGround, _tipped;
    private readonly HashSet<EntityId> _sheltered = [];

    private bool OnCourse => Stage == HuntStage.Up && (_up is HuntUp.Charges or HuntUp.Soars or HuntUp.Dives || _up == HuntUp.Stuck && !_hasStruck);

    // Asleep, or the whole game stood still: only the time her body actually moves counts down to the blow.
    private void WaitsForBody(double seconds)
    {
        if (!OnCourse && !_standsFor) return;
        _strikesAt += seconds;
        if (SparesTill <= _clock - seconds) return;
        if (_sparesFrom > _clock - seconds) _sparesFrom += seconds;
        SparesTill += seconds;
        _sheltered.Clear();
    }

    /// <summary>The second of her charge; null: she isn't at it.</summary>
    internal double? Charged => Stage == HuntStage.Up && _up == HuntUp.Charges ? _charged : null;

    /// <summary>Down onto a place before them, her nose at them: with room to spring straight up from it. False: there is no way there from here (<see cref="_shut"/>).</summary>
    private bool ComesBefore(Vector3 at)
    {
        if (_floor is not { Known: true } floor) return false;
        if (Counted() is not { Count: > 0 } all)
        {
            _shut.Nobody = true;
            return false;
        }
        var middle = all.Aggregate(Vector3.Zero, (sum, h) => sum + h.Now.At) / all.Count;
        _diveSaid = false;
        // Out of her storm, over the middle of them: straight down onto what it has laid flat, and on the way round to the one of them she has to turn least for.
        if (_way!.Part == HuntPart.Hovers && floor.Footing(at, RageCourse.DropsBeside, SpringsFree) is { } under)
        {
            var turns = all.Select(h => HuntWay.Off(_way.Yaw, HuntWay.YawOf(h.Now.At - under))).MinBy(MathF.Abs);
            var round = Math.Clamp(turns, -RageCourse.DropsRound, RageCourse.DropsRound);
            var looks = Facing(_way.Yaw + round);
            if (floor.Clears(HuntWay.Down(under, looks, at, _way.Velocity), 0, HuntNumbers.LandsIn * 0.6f))
            {
                _landing = (under, looks, false);
                (_up, _tosses) = (HuntUp.Lands, null);
                _way.Lands(under, looks, at);
                _host.Say($"up there: out of where she hangs she drops to {Told(under)}, to charge herself up");
                return true;
            }
        }
        var (goes, yaw) = (_way!.Velocity, HuntWay.YawOf(middle - at));
        // Where it should be first; and then wherever there is room near there. Of the ways to them the one that asks least of her.
        foreach (var within in (float[])[RageCourse.BeforeOff, RageCourse.Beside])
        {
            var places = s_before.Select(turn => floor.Footing(middle - Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw + turn)) * RageCourse.Before, within, SpringsFree)).ToArray();
            // Along the slope that goes over into her charge; and where something stands in the way of that, for it is long and low, straight down over it.
            foreach (var slopes in (bool[])[true, false])
            {
                (Vector3 Feet, Vector3 Looks, HuntLeg Leg)? best = null;
                var least = float.MaxValue;
                foreach (var place in places)
                {
                    _shut.Ways++;
                    if (place is not { } feet || DragonPrey.Flat(middle - feet) < RageCourse.Before / 2)
                    {
                        _shut.Ground++;
                        continue;
                    }
                    var looks = Vector3.Normalize((middle - feet) with { Y = 0 });
                    var (gate, comes) = slopes ? HuntWay.SlopeFrom(feet, looks)
                        : (feet - looks * (HuntNumbers.PostsBehind - HuntNumbers.GateAhead) + Vector3.UnitY * HuntNumbers.GateHigh, looks * HuntNumbers.GateOn - Vector3.UnitY * HuntNumbers.GateDown);
                    HuntLeg? there = _way.IsOnHerWay ? Into(at, gate, comes, 4, 9) : HuntCurve.Gentlest(at, goes, gate, comes, 4, 9, HuntNumbers.RoundFastest);
                    if (there is not { } leg)
                    {
                        _shut.Hard++;
                        continue;
                    }
                    var asks = leg.From(at, goes).Pulls();
                    if (asks >= least) continue;
                    if (!IsClear(at, goes, [leg], sure: true) || !(slopes ? ClearsSlope(feet, looks) : floor.Clears(HuntWay.Down(feet, looks, leg.To, leg.Comes), 0, HuntNumbers.LandsIn * 0.6f)))
                    {
                        _shut.Stands++;
                        continue;
                    }
                    (best, least) = ((feet, looks, leg), asks);
                }
                if (best is not { } takes) continue;
                _landing = (takes.Feet, takes.Looks, slopes);
                (_up, _tosses) = (HuntUp.Lands, null);
                _way.Flies([takes.Leg], at);
                _host.Say(FormattableString.Invariant($"up there: she comes down at {Told(takes.Feet)}, {DragonPrey.Flat(middle - takes.Feet):0} m before them, to charge herself up{(slopes ? "" : ", straight down: no room for her slope")}"));
                return true;
            }
        }
        return false;
    }

    /// <summary>From the side she comes from, and then farther and farther round them.</summary>
    private static readonly int[] s_before = [0, 40, -40, 80, -80, 120, -120, 160, -160];

    /// <summary>Nothing stands in the way of her slope down to that place: with room for her wings as long as she is high, and then with ground that stays under her feet.</summary>
    private bool ClearsSlope(Vector3 feet, Vector3 looks)
    {
        for (var t = 0f; t < HuntWay.SlopesIn - 0.2f; t += 0.2f)
        {
            var there = HuntWay.OnTheSlope(feet, looks, t) - Vector3.UnitY * DragonNumbers.Turns.Y;
            if (there.Y > feet.Y + HuntNumbers.SlopesHigh ? !_floor!.IsAir(there) : _floor!.Height(there) is { } ground && there.Y < ground - HuntNumbers.SlopesOver) return false;
        }
        return true;
    }

    /// <summary>Nothing hangs over that place that she would hit as she springs.</summary>
    private bool SpringsFree(Vector3 feet)
    {
        for (var up = 4f; up <= RageCourse.Free; up += 4)
            if (!_floor!.IsAir(feet + Vector3.UnitY * up, HuntNumbers.BodyWide)) return false;
        return true;
    }

    /// <param name="after">So many seconds she needs to get up.</param>
    private void Charges(double after)
    {
        (_up, _charged, _chargeSaid, _chargeAgain, _aims, _tosses, _takes, _divesTried) = (HuntUp.Charges, -after, false, 0, null, null, 0, 0);
        _chargesBound = _tied == HuntTied.Burns ? TiedLeft : null;
        _way!.Wanted = null;
        Halts();
        _strikesAt = _clock + after + RageCourse.Begins + Late;
        foreach (var hunter in _hunters.Values) hunter.HeardCharge = false;
    }

    private void ChargeIs(DragonPhase phase, double seconds = 0)
    {
        (_chargeSaid, _chargeAgain) = (phase == DragonPhase.Sign, RageCourse.SaidAgain);
        _host.Does(new(DragonDoes.Charges, phase, _sprang, Ahead, phase == DragonPhase.Now ? RageCourse.Crater / 2 : RageCourse.Scorches, Seconds: (float)seconds));
    }

    /// <summary>One step of it, on the ground.</summary>
    private void Charge(double seconds, Vector3 at)
    {
        var (way, before) = (_way!, _charged);
        _charged += seconds;
        if (_charged < 0) return;
        _sprang = OnGround(way.Feet);
        if (!_chargeSaid || (_chargeAgain -= seconds) <= 0) ChargeIs(DragonPhase.Sign, _strikesAt - _clock);
        if (before < Second(RageCourse.Reddens) && _charged >= Second(RageCourse.Reddens)) Reddens();
        // A hit may come between two ticks. Arm the filter before the tick that spans the first frame.
        if (SparesTill <= _clock && _strikesAt - _clock <= RageCourse.Films + RageCourse.Step) Spares();
        if (_charged >= Second(RageCourse.Glows) && _charged < Second(RageCourse.Films))
            foreach (var hunter in Reached)
                if (IsAtHer(hunter, RageCourse.Scorches)) Scalds(hunter.Now.Entity, HuntBlow.Belly, _sprang);
        if (before < HuntClips.ChargeRoars && _charged >= HuntClips.ChargeRoars) Blasts();
        if (_charged >= RageCourse.Looks && _aims is null) _aims = Aims(at);
        if (_charged >= RageCourse.Charges - 1e-6) Springs(at);

        static double Second(double left) => RageCourse.Begins - left;
    }

    private bool IsAtHer(Hunter who, float within) => May(who.Now) && Math.Abs(who.Now.At.Y - _sprang.Y) <= HuntNumbers.PoolHigh + 1 && DragonPrey.Flat(who.Now.At - _sprang) <= within;

    /// <summary>All that heat goes out with her roar, and takes everybody near off their feet, away from her.</summary>
    private void Blasts()
    {
        _moments.Add(DragonMoment.Roars);
        foreach (var hunter in Reached)
        {
            if (!IsAtHer(hunter, RageCourse.Blast) || Through(hunter)) continue;
            var (how, goes) = Flies(hunter.Now.At, HuntThrow.Near, From(_sprang, hunter.Now.At - _sprang));
            Lands(new(hunter.Now.Entity, HuntBlow.Gust, RageCourse.BlastTakes) { Burns = true, Throws = how, Way = goes, Blocks = true, From = _sprang });
        }
    }

    /// <summary>The place nearest to one of them that may be dug, and from which side she comes: with room for her fall, and for her hands as she climbs out. Null: not among those this look has tried.</summary>
    /// <param name="at">The point she turns about, where she stands: straight over it she will tip over, if she can.</param>
    private (Vector3 Middle, float Ends)? Aims(Vector3 at)
    {
        if (_floor is not { Known: true } || _scars is not { } scars || _holes is not { } holes) return null;
        var way = _way!;
        // Whoever counts most, unless she would have to go far aside for them and not for somebody else.
        var near = OnTheGround().MinBy(h => (int)(Sides().Min(turn => Asks(h.Now.At, turn)) / AsideSteps))?.Now.At ?? way.Feet;
        var all = holes.Near(near, HuntNumbers.DiveFar);
        if (all.Count == 0)
        {
            (_shut.Ways, _shut.Digs) = (holes.All, holes.All);
            return null;
        }
        // Rather where all of them can see her.
        if (all.Where(m => Farthest(m) <= RageCourse.Seen).ToList() is { Count: > 0 } seen) all = seen;
        // For a moment only with the whole bowl; then without it; and in the last second whatever there is. Each time the nearest first again.
        var takes = _charged >= RageCourse.AnySide ? 2 : _charged >= RageCourse.AnyBowl ? 1 : _takes;
        if (takes == 0)
        {
            var most = all.Min(m => DragonPrey.Flat(m - near)) + RageCourse.BowlWithin;
            var close = all.Where(m => DragonPrey.Flat(m - near) <= most).ToList();
            if (_divesTried * HuntNumbers.DivePlaces < close.Count) all = close;
            else takes = 1;
        }
        if (takes != _takes) (_takes, _divesTried) = (takes, 0);
        var from = _divesTried++ * HuntNumbers.DivePlaces % all.Count;
        // Trying out a hole takes longer than all else here: so many may be refused in one look and no more, however many sides there are.
        var refused = 0;
        foreach (var middle in all.Skip(from).Take(HuntNumbers.DivePlaces))
        {
            // The less she has to go aside and to turn for it the better. But as long as that is little, rather a turn than a crater without its bowl.
            float? only = null;
            // Her crater's middle lies behind the place, so from one side it may be dug and from another not. From nearly the same side it is nearly the same hole.
            var (no, sides, left) = ("", new List<float>(), false);
            foreach (var turn in Sides().OrderBy(t => Asks(middle, t)))
            {
                if (sides.Exists(had => Math.Abs(HuntWay.Off(had, turn)) < HuntNumbers.DiveOther)) continue;
                if (refused == HuntNumbers.DivePlaces) break;
                var ends = way.Yaw + turn;
                var much = Aside(middle, ends) > RageCourse.AsideMost || Math.Abs(turn) > HuntWay.TurnsTo + 0.5f;
                if (takes < 2 && (much || Farthest(TopOver(at, middle, ends)) > RageCourse.Seen))
                {
                    left = true;
                    continue;
                }
                var whole = scars.BowlMay(middle, Facing(ends));
                if (takes == 0 && !whole)
                {
                    left = true;
                    continue;
                }
                if ((!whole || much) && only is not null) continue;
                _shut.Ways++;
                if (!ComesOut(middle, ends)) _shut.Ground++;
                else if (!ClearsFall(middle, ends, TopOver(at, middle, ends))) _shut.Falls++;
                else if (scars.DivesTo(middle, out var why, way: Facing(ends)) is 0)
                {
                    _shut.Digs++;
                    refused++;
                    no = why;
                    sides.Add(turn);
                }
                else
                {
                    only = ends;
                    if (whole) break;
                }
            }
            if (only is { } goes) return (middle, goes);
            if (refused == HuntNumbers.DivePlaces) return null;
            if (no.Length > 0 && !left) holes.No(middle, no);
        }
        return null;

        // Metres she has to go aside on her way up, and what she has to turn.
        float Asks(Vector3 middle, float turn) => Aside(middle, way.Yaw + turn) + Math.Abs(turn) / RageCourse.AsideTurns;
        float Aside(Vector3 middle, float ends) => (float)DragonPrey.Flat(TopOver(at, middle, ends) - at);
    }

    /// <summary>Of two who ask nearly the same of her the one who counts more.</summary>
    private const float AsideSteps = 3;
    /// <summary>What she takes by now: 0 only a place with the whole bowl, 1 one without it, too, 2 whatever there is.</summary>
    private int _takes;

    /// <summary>Where she tips over to fall on that place: straight over where she stands, or no farther aside than it takes to be led there in her fall.</summary>
    private static Vector3 TopOver(Vector3 at, Vector3 middle, float ends)
    {
        var top = HuntWay.TopFor(middle, ends);
        var off = (top - at) with { Y = 0 };
        return top - off * Math.Min(1, HuntNumbers.DiveAims / Math.Max(off.Length(), 0.1f));
    }

    /// <summary>So far along the ground it is from there to the farthest of those who fight her here.</summary>
    private double Farthest(Vector3 at)
    {
        var middle = _floor?.Middle ?? _sprang;
        // Called for every candidate on the same tick. Avoid a new query per square.
        var far = 0.0;
        foreach (var hunter in _hunters.Values)
            if (DragonPrey.Flat(hunter.Now.At - middle) <= RageCourse.SeenFrom)
                far = Math.Max(far, DragonPrey.Flat(hunter.Now.At - at));
        return far;
    }

    /// <summary>Straight up, with all that fire under her. Where there is no place to fall on she springs all the same, and comes down on her feet.</summary>
    private void Springs(Vector3 at)
    {
        var way = _way!;
        if (_aims is null) GivesUp(HuntAct.Dive);
        (_dive, _diveEnds) = _aims ?? (_sprang, way.Yaw);
        (_plunges, _whole, _called, _diveSaid, _digs) = (_aims is not null, _steed.Health, false, false, false);
        (_leftGround, _tipped) = (false, false);
        ChargeIs(DragonPhase.Now, _strikesAt - _clock);
        // What she has to turn she turns in her fall, too, unless it is more than she can there.
        var looks = Math.Abs(HuntWay.Off(way.Yaw, _diveEnds)) <= HuntWay.TurnsTo + 0.5f ? way.Yaw : _diveEnds;
        way.Soars(_plunges ? TopOver(at, _dive, _diveEnds) : at + Vector3.UnitY * RageCourse.High, looks, _plunges, at, Math.Max(0, _charged - RageCourse.Charges));
        (_up, _tops) = (HuntUp.Soars, true);
        TopsIs(DragonPhase.Sign, _strikesAt - _clock - RageCourse.Top, looks);
    }

    /// <summary>On her way up: the ground bursts as her feet leave it.</summary>
    private void Soars()
    {
        var left = _strikesAt - _clock;
        if (!_leftGround && left <= RageCourse.Springs - RageCourse.Leaves)
        {
            _leftGround = true;
            Scars(HuntScar.Pounce, _sprang, Ahead, size: RageCourse.Crater);
        }
        // A long step can cross both the tip and the top.
        if (_plunges && !_tipped && left <= RageCourse.Tips)
        {
            _tipped = true;
            _moments.Add(DragonMoment.TipsOver);
        }
    }

    /// <summary>From here on nothing hurts anybody until their own view is back. Not by her alone: a wolf that has got into the fight bites whoever can't see it, too. For all who may have the film, whether they are in the fight or
    /// only look on.</summary>
    private void Spares()
    {
        _sparesFrom = _strikesAt - RageCourse.Films;
        SparesTill = _strikesAt - RageCourse.Back + RageCourse.Spares;
        _sheltered.Clear();
        Shelters();
    }

    // The game can give a returning player a new body. Change the filter only when its membership changes.
    private void Shelters()
    {
        var middle = _red ? _skyOver : _floor?.Middle ?? _sprang;
        var changed = _sheltered.RemoveWhere(who => !_hunters.ContainsKey(who)) != 0;
        foreach (var (who, hunter) in _hunters)
            if ((hunter.Now.At - middle).Length() <= DiveShow.Far + HuntNumbers.DiveSheltersBeyond)
                changed |= _sheltered.Add(who);
        if (!changed) return;
        var from = Math.Max(_clock, _sparesFrom);
        _host.Shelters([.. _sheltered], SparesTill - from, from - _clock);
    }
}
