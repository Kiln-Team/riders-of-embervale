// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What her dive asks the running game.</summary>
internal partial interface IHuntHost
{
    /// <summary>For so many seconds nothing hurts them, whoever or whatever it is.</summary>
    void Shelters(IReadOnlyList<EntityId> who, double seconds, double after) { }
    /// <summary>Tell this player the warnings they missed. False if their connection is still starting.</summary>
    bool CatchUp(EntityId who, double left) => true;
}

/// <summary>All of her on one of them, out of the sky into the ground; and the hard landing on her feet where there is no dive.</summary>
internal sealed partial class HuntMind
{
    /// <summary>The middle of the place she falls on.</summary>
    private Vector3 _dive;
    private bool _diveSaid;
    /// <summary>A crater opens under her as she strikes; and she comes down on her feet instead, as hard as she can.</summary>
    private bool _digs, _hard;
    /// <summary>One did as she struck: her hands are on its edge, however deep it is afterwards.</summary>
    private bool _edge;
    /// <summary>From when she springs for her dive until she is out of her crater. And: the hard landing she is on stands for the dive, for there is no place for one.</summary>
    private bool _plunges, _standsFor;

    internal Vector3 Dives => _dive;

    /// <summary>She lies stuck in her crater, her head low over its edge: what hits her now hurts her more.</summary>
    internal bool IsStuck => _up == HuntUp.Stuck && _way is { Part: HuntPart.Bombs } way && way.In >= HuntNumbers.OpenFrom;

    /// <summary>For the line under her name. She has struck when the blow is there for everybody, and lies on the ground until she stands.</summary>
    internal HuntHigh High => Stage != HuntStage.Up || _way is not { } way ? HuntHigh.OnHerFeet : way.Part switch
    {
        HuntPart.Bombs => _hasStruck ? HuntHigh.Struck : HuntHigh.InTheAir,
        HuntPart.Stands or HuntPart.Goes or HuntPart.Crouches => HuntHigh.OnHerFeet,
        HuntPart.Bound => HuntHigh.Struck,
        _ => HuntHigh.InTheAir,
    };
    private bool _hasStruck;

    /// <summary>Until then (<see cref="_clock"/>) nothing of hers hurts anybody: some of them look at her through a camera that isn't theirs, or have only just got their own view back.</summary>
    internal double SparesTill { get; private set; } = double.MinValue;
    private double _sparesFrom;
    private bool Sheltered => _clock >= _sparesFrom && _clock < SparesTill;

    /// <summary>The last act of the fight comes (<c>HuntMind.Finale</c>): she turns up for her dive, or into the hard landing that stands for it; so many seconds until she strikes. And she strikes.</summary>
    partial void FinaleNears(double seconds);
    partial void FinaleStrikes(Vector3 at, bool dug);

    /// <summary>Where there is room for her crater (from the second time she goes up on).</summary>
    private HuntHoles? _holes;
    /// <summary>How often she has looked for a way to one of them in vain: each look goes on with the next ones.</summary>
    private int _divesTried;
    /// <summary>How she will look as she strikes.</summary>
    private float _diveEnds;
    /// <summary>It has been said that she climbs for a dive, or is at the top of it.</summary>
    private bool _tops;
    private bool _dugSaid;

    /// <summary>All the time she is up there with a dive ahead of her: when she needs a place she knows them all.</summary>
    private void LooksForHoles(double seconds)
    {
        if (_ups < 2 && !_toCharge || _scars is not { } scars || _floor is not { Known: true } floor || _up is HuntUp.Stuck or HuntUp.BreaksOut || _hard) return;
        if (_holes is null) _divesTried = 0;
        (_holes ??= new(scars, floor)).Step(seconds, [.. Counted().Select(static h => h.Now.At)]);
    }

    private void InTheDive(double seconds, Vector3 at)
    {
        var way = _way!;
        if (_up is HuntUp.Soars or HuntUp.Dives) Soars();
        switch (_up)
        {
            case HuntUp.Soars when way.Part == HuntPart.Hovers:
                IsAtTheTop(at);
                break;
            case HuntUp.Dives when way.Part == HuntPart.Tips:
                if (_diveSaid || way.In < HuntNumbers.DiveFixed) break;
                AimsDive();
                DiveIs(DragonPhase.Sign, _strikesAt - _clock);
                break;
            case HuntUp.Dives when way.Part == HuntPart.Bombs:
                // Asked before she strikes: afterwards it would be too late to lie on the ground instead.
                // Can nobody tell just now, then what was said of it before holds; and if it isn't dug after all, she lies as high as the ground is.
                var into = _scars is { } scars ? scars.DivesTo(_dive, Facing(_diveEnds)) ?? HuntGround.DiveDeep : 0;
                _digs = _edge = into > 0;
                way.LiesIn(into);
                _moments.Add(DragonMoment.Roars);
                _up = HuntUp.Stuck;
                goto case HuntUp.Stuck;
            case HuntUp.Stuck:
                LiesStuck(seconds);
                break;
            case HuntUp.BreaksOut:
                BreaksOut();
                break;
        }
    }

    /// <summary>From here on nothing turns her back. So if somebody has built there meanwhile, or water has come, she takes another place now; and where there is none she comes down on her feet, before anybody has seen anything of a dive.</summary>
    private void IsAtTheTop(Vector3 at)
    {
        var way = _way!;
        if (!_plunges)
        {
            LandsInstead(at);
            return;
        }
        // Where nobody can tell now and nobody could before, there may be no crater at all: a dive that ends in nothing is worse than none.
        if (_scars!.DivesTo(_dive, out var why, way: Facing(_diveEnds)) is var there && (there is 0 || there is null && _holes?.WasGood(_dive) != true))
        {
            if (there is null) why = "nobody can tell what lies there";
            else _holes?.No(_dive, why);
            if (Instead(way.Yaw, at) is not { } other)
            {
                _host.Say($"up there: no dive after all: at {Told(_dive)} she can't dig any more ({why}), and nowhere near it either; she is at {Told(at)} and comes down on her feet");
                LandsInstead(at);
                return;
            }
            _host.Say($"up there: at {Told(_dive)} she can't dig any more ({why}): she falls on {Told(other.Middle)} instead");
            (_dive, _diveEnds) = other;
        }
        way.Tips(_dive, _diveEnds, at);
        // The clip of her blow is chosen in the step before the crater is asked for once more: it begins as the one with an edge.
        (_up, _digs, _edge, _diveSaid, _tops, _dugSaid, _hasStruck) = (HuntUp.Dives, true, true, false, true, false, false);
        TopsIs(DragonPhase.Now, _strikesAt - _clock);
    }

    /// <summary>There is nowhere to fall on anybody: from up there she comes down on her feet, as hard as she can.</summary>
    private void LandsInstead(Vector3 at)
    {
        DiveEnds();
        (_plunges, _standsFor) = (false, true);
        ComesHard(at);
    }

    /// <param name="looks">How she will look at the top, for the film. Not given: how she strikes.</param>
    private void TopsIs(DragonPhase phase, double seconds = 0, float? looks = null) => _host.Does(new(DragonDoes.Tops, phase, OnGround(_floor?.Middle ?? _dive), Vector3.Transform(Vector3.UnitZ, HuntWay.Level(looks ?? _diveEnds)), HuntFloor.Around, Seconds: (float)seconds));

    /// <summary>The hunt ends while she climbs, hangs there or falls, she is beaten as she climbs, or there is no dive after all: whatever has been said of it is taken back.</summary>
    private void DiveEnds()
    {
        if (_chargeSaid) ChargeIs(DragonPhase.Over);
        if (_tops) TopsIs(DragonPhase.Over);
        if (_tops && _diveSaid) DiveIs(DragonPhase.Over);
        _tops = false;
    }

    /// <summary>On her feet, but with all of her weight.</summary>
    private void ComesHard(Vector3 at)
    {
        (_whole, _called, _hard, _diveSaid, _seeks) = (_steed.Health, false, true, false, null);
        ComesDown(at);
    }

    private void LandsHard(DragonPhase phase, double seconds = 0)
    {
        _diveSaid = phase == DragonPhase.Now;
        _host.Does(new(DragonDoes.Leap, phase, _dive, Ahead, HuntNumbers.DiveWide, Seconds: (float)seconds));
    }

    /// <summary>Where her nose points, so turned.</summary>
    private static Vector3 Facing(float yaw) => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));

    /// <summary>First straight on, and then farther and farther to both sides.</summary>
    private static IEnumerable<float> Sides()
    {
        for (var i = 0; i < HuntNumbers.DiveSides; i++) yield return (i + 1) / 2 * (360f / HuntNumbers.DiveSides) * ((i & 1) == 0 ? 1 : -1);
    }

    /// <summary>For what she does to the ground: rather somebody who is on it than one who flies.</summary>
    private Hunter? Below() => OnTheGround() is [var first, ..] ? first : null;
    private List<Hunter> OnTheGround()
    {
        var all = Counted();
        return all.FindAll(static h => !h.Now.Flies) is { Count: > 0 } low ? low : all;
    }
    /// <summary>And of those whoever is nearest to where she comes down.</summary>
    private Hunter? NearestToIt() => OnTheGround().MinBy(h => DragonPrey.Flat(h.Now.At - _dive));

    /// <summary>Another place near the one she has climbed for, on a way she can still take from the top.</summary>
    private (Vector3 Middle, float Ends)? Instead(float yaw, Vector3 at)
    {
        var turns = Sides().Where(static t => Math.Abs(t) <= HuntWay.TurnsTo).ToArray();
        foreach (var middle in (_holes?.Near(_dive, HuntNumbers.DiveElse) ?? []).OrderBy(m => Farthest(m) > RageCourse.Seen))
            foreach (var turn in turns)
                if (ComesOut(middle, yaw + turn) && ClearsFall(middle, yaw + turn, at))
                {
                    // All of them in one step: so each only once.
                    var depth = _scars!.DivesTo(middle, out var why, way: Facing(yaw + turn));
                    if (depth > 0) return (middle, yaw + turn);
                    if (depth is 0) _holes!.No(middle, why);
                    break;
                }
        return null;
    }

    /// <summary>Nothing stands in the way of her fall: over the clearing with her wings still open, and then with room for all of her.</summary>
    /// <param name="from">Where she is at the top: what that is aside she is led on the way.</param>
    private bool ClearsFall(Vector3 middle, float ends, Vector3 from)
    {
        var off = (from - HuntWay.TopFor(middle, ends)) with { Y = 0 };
        // More than three seconds before that nothing is as high as she.
        for (var before = 3.05; before >= 0; before -= before > 1.5 ? 0.35 : 0.2)
            if (HuntWay.OnTheWayDown(middle, ends, before) + off * HuntWay.StillAside(before) - Vector3.UnitY * DragonNumbers.Turns.Y is var feet && (!_floor!.IsAir(feet, HuntNumbers.DiveNeeds) || _floor.IsOverLand(feet) is false)) return false;
        return true;
    }

    /// <summary>Ahead of her there is ground on which her hands come down as she climbs out, and her feet after them. Late in a fight it may be torn, but not more than the rest.</summary>
    private bool ComesOut(Vector3 middle, float ends)
    {
        var (floor, ahead) = (_floor!, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(ends)));
        var torn = Math.Max(floor.Dug(middle), 0.2f) + 0.5f;
        return Bears(middle + ahead * 5.5f) && Bears(middle + ahead * 8.5f);

        bool Bears(Vector3 there) => floor.Bears(there) && floor.Dug(there) < torn;
    }

    /// <summary>One sees now where she comes down: at whoever is below her, if there is a place nearer to them than the one she tipped over for. It stays there, wherever they run.</summary>
    private void AimsDive()
    {
        var way = _way!;
        if (NearestToIt() is not { } aim || _holes is null) return;
        var had = DragonPrey.Flat(_dive - aim.Now.At);
        foreach (var there in _holes.Near(aim.Now.At, HuntNumbers.DiveFar))
        {
            if (DragonPrey.Flat(there - aim.Now.At) >= had - 1) return;
            if (DragonPrey.Flat(HuntWay.TopFor(there, way.Ends) - way.FallsFrom) > HuntNumbers.DiveAims || Farthest(there) > Math.Max(RageCourse.Seen, Farthest(_dive)) || !ComesOut(there, way.Ends) || !ClearsFall(there, way.Ends, way.FallsFrom) || _scars!.DivesTo(there, Ends()) is not > 0 || !_scars.BowlMay(there, Ends()) && _scars.BowlMay(_dive, Ends())) continue;
            _dive = there;
            way.Aims(there);
            return;
        }

        Vector3 Ends() => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(way.Ends));
    }

    /// <summary>How large her crater is, for whoever makes it seen: the whole bowl, or the hole alone, which is two thirds as wide.</summary>
    internal const float HoleAlone = HuntGround.DiveWide / HuntGround.BowlWide;

    private void DiveIs(DragonPhase phase, double seconds = 0)
    {
        _diveSaid = phase == DragonPhase.Sign;
        _host.Does(new(DragonDoes.Bomb, phase, _dive, Ahead, HuntNumbers.DiveWide, phase == DragonPhase.Now && _scars?.BowlComes(_dive, Ahead) != true ? HoleAlone : 1, (float)seconds));
    }

    /// <summary>All of her comes down on that place: whoever is under her has little hope, and whoever is near is thrown far.</summary>
    private void DiveStrikes()
    {
        _moments.Add(DragonMoment.HitsGround);
        (_tops, _hasStruck) = (false, true);
        if (_hard) LandsHard(DragonPhase.Over);
        else DiveIs(DragonPhase.Now);
        if (_digs) _host.Say(FormattableString.Invariant($"her dive: she strikes at {Told(_dive)}, {(NearestToIt() is { } aim ? DragonPrey.Flat(aim.Now.At - _dive) : 0):0} m from whoever was nearest to it"));
        if (_digs) Scars(HuntScar.Dive, _dive, Ahead);
        else LandsFlat(_dive);
        var harm = _plunges ? HuntNumbers.DiveTakes : HuntNumbers.DownTakes;
        foreach (var hunter in Reached)
        {
            var off = Undug(hunter.Now.At) - _dive;
            if (!May(hunter.Now) || Through(hunter) || Math.Abs(off.Y) > 6) continue;
            var (takes, throws) = DragonPrey.Flat(off) switch
            {
                <= HuntNumbers.DiveKills => (harm.Under, HuntThrow.Far),
                <= HuntNumbers.DiveWide => (harm.Near, HuntThrow.Far),
                <= HuntNumbers.DiveShakes => (harm.Far, HuntThrow.Down),
                _ => (0, HuntThrow.None),
            };
            if (takes <= 0) continue;
            var (how, goes) = Flies(hunter.Now.At, throws, From(_dive, off));
            Lands(new(hunter.Now.Entity, HuntBlow.Bombs, takes) { Throws = how, Way = goes, From = _dive });
        }
        RocksFly();
        if (_plunges || _standsFor) FinaleStrikes(_dive, _digs);
        (_standsFor, _toCharge) = (false, false);
    }

    /// <summary>In her crater: she strikes, lies there, and tears at its edge.</summary>
    private void LiesStuck(double seconds)
    {
        var way = _way!;
        // Reconstructing a previous step from today's length and lag can miss her blow or give her two.
        if (!_hasStruck)
        {
            if (_clock < _strikesAt - 1e-6) return;
            DiveStrikes();
        }
        var (blow, lies, _) = HuntClips.InTheCrater(_edge);
        // The game has taken less than it was asked for: she lies as deep as there is a hole, where she lies. The first look may still have seen the ground as it was, or half of the hole: every later one counts again, and whether there is
        // a hole at all is settled only as the clip of her blow ends (a server that digs it 0.9 s late left her lying 1.1 m deep in a hole of 3 m).
        if (_digs && way.In >= HuntClips.BombStrikes + HuntNumbers.HoleOpens && _floor is { Waiting: 0 } floor)
        {
            var deep = floor.Dug(_dive - Ahead * HuntWay.LiesBehind);
            way.LiesIn(deep < HuntWay.Lies - 0.1f ? deep : HuntWay.Lies);
            if (deep < 1 && way.In >= blow.Seconds) _digs = false;
        }
        // What one wants to read off the log: whether it dug, and how deep.
        if (_digs && !_dugSaid && way.In >= HuntClips.BombStrikes + 1.5 && _floor is { Waiting: 0 } known)
        {
            _dugSaid = true;
            // Her floor ends thirty metres from the clearing's middle, and beside a hole at its edge nobody would know how high the ground was: the land round the trap is known much farther out.
            string Deep(Vector3 at) => (_scars?.First(at) ?? known.First(at)) is { } was && known.Height(at) is { } now ? FormattableString.Invariant($"{Math.Max(was - now, 0):0.0} m") : "(not known)";
            var whole = -HuntGround.BowlFloor(0, -Ahead * 6, -Ahead * HuntGround.BowlBehind, HuntGround.BowlWide / 2, HuntGround.BowlDeep, Ahead * HuntGround.BowlBehind) ?? 0;
            _host.Say(FormattableString.Invariant($"her dive: the hole at {Told(_dive)} is {Deep(_dive)} deep, the bowl {Deep(_dive - Ahead * 6)} at 6 m behind her ({whole:0.0} where all of it is there), and she lies {way.LiesUnder:0.0} m under the old ground"));
        }
        // Only at the end of a whole round of it do her arms lie where the next clip begins; beaten before that she doesn't begin one.
        if (way.In < blow.Seconds + (_digs && !(_beaten && way.In - seconds < blow.Seconds) ? HuntNumbers.StuckRounds * lies.Seconds : 0) || way.In < HuntClips.BombStrikes + Late + 0.1) return;
        var old = _dive.Y;
        var stands = _dive + Ahead * (HuntWay.OutAhead - HuntWay.LiesBehind);
        way.Bursts((_floor?.Height(stands) ?? old) - old);
        (_up, _edgeBroken, _handsAt) = (HuntUp.BreaksOut, false, HuntClips.OutStrikes + Late);
        _host.Does(new(DragonDoes.Climbs, DragonPhase.Sign, _dive, Ahead, HuntNumbers.OutWide, Seconds: (float)_handsAt));
    }

    private bool _edgeBroken;
    private double _handsAt;

    /// <summary>And out of it: her hands slam down ahead of it, whoever is near is thrown, and small rocks fly flat over the ground.</summary>
    private void BreaksOut()
    {
        var way = _way!;
        if (way.Part == HuntPart.Stands)
        {
            IsDown(HuntNumbers.OutRests);
            return;
        }
        if (!_edgeBroken && way.Bursting >= HuntClips.OutBreaks)
        {
            _edgeBroken = true;
            _moments.Add(DragonMoment.Roars);
            if (_digs) Scars(HuntScar.Edge, _dive, Ahead);
        }
        if (way.Bursting < _handsAt) return;
        _handsAt = double.PositiveInfinity;
        var hands = _dive + Ahead * (HuntNumbers.OutHands - HuntWay.LiesBehind);
        _host.Does(new(DragonDoes.Climbs, DragonPhase.Now, OnGround(hands), Ahead, HuntNumbers.OutWide));
        foreach (var hunter in Reached)
        {
            var off = Undug(hunter.Now.At) - _dive;
            if (!May(hunter.Now) || Through(hunter) || Math.Abs(off.Y) > 5 || DragonPrey.Flat(off) > HuntNumbers.OutWide && DragonPrey.Flat(hunter.Now.At - hands) > HuntNumbers.OutHandsWide) continue;
            var (how, goes) = Flies(hunter.Now.At, HuntThrow.Far, From(_dive, off));
            Lands(new(hunter.Now.Entity, HuntBlow.Climbs, HuntNumbers.OutTakes) { Throws = how, Way = goes, From = _dive });
        }
        ChipsFly();
    }
}
