// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What her feet do between two blows.</summary>
internal enum HuntMove : byte { None, WalksIn, Walks, WalksOut, WheelsLeft, WheelsRight }

/// <summary>And what she does in the air over the clearing.</summary>
/// <remarks>She takes off; burns a strip and turns for the next; nears the place where she hangs, and hangs there; charges herself up on the ground, soars up, dives, lies stuck in her crater and breaks out of it; lands on her feet, or falls.</remarks>
internal enum HuntUp : byte { None, Roars, Charges, Rises, ComesRound, Burns, Turns, Nears, Hangs, Soars, Dives, Stuck, BreaksOut, Lands, Falls,
    /// <summary>Chains of the players hold her, in the air or on the ground (HuntMind.Chains.cs).</summary>
    Tied }

/// <summary>How she is while <see cref="HuntStage.Up"/> goes on: that begins with her roar on the ground, and ends as she stands there on her feet again.</summary>
internal enum HuntHigh : byte { OnHerFeet, InTheAir, Struck }

/// <summary>The fight once the net has burst: over the whole clearing, on her feet, in leaps, and twice from above.</summary>
internal sealed partial class HuntMind
{
    private readonly Queue<(double At, double Share)> _lately = [];
    /// <summary>Ground that will burn, and in how many seconds of hers.</summary>
    private readonly List<(double In, Vector3 Place, Vector3 Way)> _pieces = [];
    private DragonFire? _fire;
    private HuntMove _move;
    private HuntUp _up;
    /// <summary>Seconds since her feet began what they do, since the net burst, that she still reels, and until when nothing makes her stagger again.</summary>
    private double _on, _loose, _reels, _steady;
    /// <summary>What she does while she reels.</summary>
    private DragonClip _reel = HuntClips.StaggersLeft;
    private bool _beaten;
    /// <summary>Double steps she walks before she strikes out of them, that she has walked, how often she has been up for it, and ways down that led nowhere.</summary>
    private int _walked, _ups, _tries;
    private double _whole;
    private float _rounds, _far = 1;
    private (Vector3 From, Vector3 To, Vector3 Way) _strip;
    /// <summary>So many legs of the way there lie before it: one, or two if she has to climb first.</summary>
    private int _runIn;
    private (Vector3 Feet, Vector3 Looks, bool Slopes) _landing;
    private Vector3 _leapAt;

    internal HuntMove Moving => _move;
    internal HuntUp InTheAir => _up;

    // ----------------------------------------------------------------------------------------------- out of the net

    private void Tears(double seconds)
    {
        var before = _in - seconds;
        if (before < HuntClips.RopesBurst && _in >= HuntClips.RopesBurst)
        {
            Net(HuntNet.Burst);
            // The stake goes down with it: from now on she walks over that place.
            _host.BaitIsEaten();
            _host.Tell(HuntNews.TornLoose, default);
            _moments.Add(DragonMoment.Roars);
        }
        if (_in < HuntClips.IsLoose) return;
        _rest = 0.2;
        _way!.Free = true;
        Go(HuntStage.Loose);
    }

    /// <summary>Seconds since a rope began to give; less than 0: none does.</summary>
    private double _ropeIn = -1;

    /// <summary>One sees how much of the net is gone: a rope gives on her one side, and later on the other. Only out of standing: right out of a blow it would jerk her round.</summary>
    /// <remarks>What bursts as she tears loose is a net without its left side (art/trap/fall.py). Where nothing has given by then, for she never came to stand or an admin wants to see it at once, that side goes first.</remarks>
    /// <returns>Whether it does, or she has to come to stand for it: she begins nothing else.</returns>
    private bool RopeGives()
    {
        if (_tornSaid >= HuntNumbers.RopesGiveAt.Length || Hold > HuntNumbers.RopesGiveAt[_tornSaid] || Hold <= 0 && _tornSaid > 0) return false;
        var stands = Under(HuntClips.Stands);
        if (_looks.Clip != stands || _looks.At < DragonTables.Of(stands.Name)?.Fades) return true;
        var left = _tornSaid % 2 == 0;
        var aside = Vector3.Transform(left ? -Vector3.UnitX : Vector3.UnitX, HuntWay.Level(_way!.Yaw));
        _host.Does(new(DragonDoes.NetTears, DragonPhase.Now, _way.Feet, aside, 8, Hard: (float)(1 - HuntNumbers.RopesGiveAt[_tornSaid++])));
        (_reel, _reels, _ropeIn) = (left ? HuntClips.RopeGives.Left : HuntClips.RopeGives.Right, HuntClips.RopeGiven, 0);
        // All of that side goes with it. When the other one gives the net stays as it is, for then she tears loose soon.
        if (left) Net(HuntNet.Half);
        return true;
    }

    private readonly HashSet<EntityId> _heaved = [];

    /// <summary>She throws her weight against the ropes: whoever leans against that shoulder or wing is shoved away from her.</summary>
    /// <param name="now">So far in the clip she is, and was <paramref name="seconds"/> before.</param>
    private void Heaves(DragonClip clip, double now, double seconds)
    {
        foreach (var heave in DragonTables.Of(clip.Name)?.Heaves ?? [])
        {
            if (now < heave.From || now - seconds >= heave.To) continue;
            if (now - seconds < heave.From) _heaved.Clear();
            var at = _way!.Feet + Vector3.Transform(heave.At, HuntWay.Level(_way.Yaw));
            foreach (var hunter in _hunters.Values)
            {
                var off = Undug(hunter.Now.At) - at;
                if (!May(hunter.Now) || Through(hunter) || hunter.Now.Flies || Math.Abs(off.Y) > 2 || DragonPrey.Flat(off) > heave.Reach || !_heaved.Add(hunter.Now.Entity)) continue;
                var away = (hunter.Now.At - _way.Feet) with { Y = 0 };
                Lands(new(hunter.Now.Entity, HuntBlow.Treads, HuntNumbers.HeaveTakes) { Throws = HuntThrow.Shoves, Way = away.Length() < 0.1f ? Ahead : Vector3.Normalize(away), From = at });
            }
        }
    }

    // ----------------------------------------------------------------------------------------------------- on her feet

    private void Loose(double seconds)
    {
        _loose += seconds;
        Angers();
        RoarsOn(seconds);
        if (Strikes(seconds) || Reels(seconds) || Prowls(seconds) || Ordered()) return;
        if (_loose > HuntNumbers.LooseFor && _clock - _hurtAt > HuntNumbers.LeftAlone && _clock - _leftAt > HuntNumbers.AloneFor)
        {
            Leaves(HuntEnd.TorLoose);
            return;
        }
        if (Goes(seconds)) return;
        _rest -= seconds;
        if (GoesUp() || GoesWild()) return;
        Acts(seconds, _rest <= 0);
    }

    private bool Leads(float far) => _floor is { Known: true } floor && floor.Leads(_way!.Feet, _way.Feet + Ahead * far);
    private bool CanWalk(float far) => _floor is { Known: true } floor && floor.CanWalk(_way!.Feet, Ahead, far);
    /// <summary>By how much a lunge has to be longer than it was drawn, to end where they are.</summary>
    private static float Longer(Vector3 off) => Math.Clamp((off.Z - HuntNumbers.LungeJaws) / HuntNumbers.LungeGoes, HuntNumbers.LungeLeast, HuntNumbers.LungeMost);

    // ---- leaps

    /// <summary>Where a leap at somebody comes down, and how she looks then. Null: there is no such place.</summary>
    private (Vector3 To, float Yaw)? LeapFor(Vector3 at)
    {
        if (!_springsFor.IsNone) return _hunters.GetValueOrDefault(_springsFor) is { } prey ? StalkPlace(prey) : null;
        if (_floor is not { Known: true } floor || _way is not { } way) return null;
        var off = (at - way.Feet) with { Y = 0 };
        var far = off.Length();
        var to = far < 0.5f ? Ahead : off / far;
        // At them; from whoever is too near away from them, straight back or aside.
        var wanted = far >= HuntNumbers.LeapLeast + HuntNumbers.LeapBefore ? [way.Feet + to * Math.Min(far - HuntNumbers.LeapBefore, HuntNumbers.LeapMost)]
            : new[] { 0f, 50, -50, 85, -85 }.Select(turn => at - Vector3.Transform(to, HuntWay.Level(turn)) * HuntNumbers.LeapsAway).ToArray();
        foreach (var there in wanted)
            if (floor.Footing(there, 5, Fits) is { } lands) return (lands, HuntWay.YawOf(at - lands));
        return null;

        bool Fits(Vector3 feet) => DragonPrey.Flat(feet - way.Feet) is >= HuntNumbers.LeapLeast and <= HuntNumbers.LeapMost && DragonPrey.Flat(at - feet) >= 1.5
            && Math.Abs(HuntWay.Off(way.Yaw, HuntWay.YawOf(at - feet))) <= HuntNumbers.LeapTurns && floor.Jumps(way.Feet, feet);
    }

    /// <summary>Until her feet leave the ground she goes on aiming.</summary>
    private void AimsLeap()
    {
        if (!_hunters.TryGetValue(_aim, out var meant) || (_springsFor.IsNone ? DragonPrey.Flat(meant.Now.At - _leapAt) < 1 : _clock < _aimsFrom) || LeapFor(meant.Now.At) is not { } better) return;
        (_leapAt, _aimsFrom) = (meant.Now.At, _clock + 0.2);
        _way!.Leaps(better.To, better.Yaw);
    }

    // ---- steps

    /// <summary>She has turned on the spot since her last blow.</summary>
    private bool _wheeled;

    private void Moves(HuntMove move)
    {
        (_move, _on, _walked, _rounds, _wheelsTo) = (move, 0, 0, 0, EntityId.None);
        if (move is HuntMove.WheelsLeft or HuntMove.WheelsRight) _wheeled = true;
        _way!.Goes(move switch { HuntMove.WalksIn => HuntClips.WalkInWay, HuntMove.WalksOut => HuntClips.WalkOutWay, HuntMove.WheelsLeft => HuntClips.WheelWay(true), _ => HuntClips.WheelWay(false) });
    }

    /// <summary>Her feet stop where they are.</summary>
    private void Halts()
    {
        (_move, _wheelsTo) = (HuntMove.None, EntityId.None);
        BreaksOffStalk();
        _way?.Halts();
    }

    /// <returns>Whether her feet are at it, or she has begun a blow out of it.</returns>
    private bool Goes(double seconds)
    {
        if (_move == HuntMove.None) return false;
        Treads(_on, _on += seconds);
        _ready += seconds;
        // Whoever uses the time in which her feet are busy gets their answer all the same; but not while she turns to somebody who has waited for long, or she would never get round to them.
        if (SeesToHelper(false) || _helpTurns <= 0 && SeesToStarved(false, 0) || _wheelsTo.IsNone && Answers()) return true;
        switch (_move)
        {
            case HuntMove.WheelsLeft or HuntMove.WheelsRight when _on >= HuntClips.Wheels.Leaves:
            case HuntMove.WalksOut when _on >= HuntClips.WalksOut.Seconds:
                Halts();
                return false;
            case HuntMove.WalksOut when _on >= HuntNumbers.WalksFirst && Whoever():
                return true;
            // On her way to somebody she strikes at whoever is there; away from a spot only once she has left it.
            case HuntMove.WalksIn or HuntMove.Walks when (_setsOff > 0 ? HasLeft : _move == HuntMove.WalksIn && _on >= HuntNumbers.WalksFirst && _on < HuntClips.WalksIn.Seconds) && (Plans(out _) || Whoever()):
                return true;
            case HuntMove.WalksIn when _on >= HuntClips.WalksIn.Seconds:
                (_move, _on) = (HuntMove.Walks, 0);
                return WalksOn(seconds);
            case HuntMove.Walks:
                return WalksOn(seconds);
        }
        return true;
    }

    private bool HasLeft => DragonPrey.Flat(_way!.Feet - _spot) > HuntNumbers.SpotWide;

    /// <summary>Her feet come down where they come down.</summary>
    private void Treads(double from, double to)
    {
        var way = _way!;
        foreach (var place in DragonFootfalls.Between(InAFight(), from, to))
        {
            var at = way.Feet + Vector3.Transform(place * DragonNumbers.MadeAt, HuntWay.Level(way.Yaw));
            foreach (var hunter in Reached)
            {
                var off = Undug(hunter.Now.At) - at;
                if (!May(hunter.Now) || Through(hunter) || hunter.Now.Flies || Math.Abs(off.Y) > 2 || DragonPrey.Flat(off) > HuntNumbers.TreadWide) continue;
                Lands(new(hunter.Now.Entity, HuntBlow.Treads, HuntNumbers.TreadTakes) { Throws = HuntThrow.Nudges, Way = Ahead, From = at });
            }
        }
    }

    /// <summary>On and on, round after whoever she means; at each second step she may do something else.</summary>
    private bool WalksOn(double seconds)
    {
        var aim = _setsOff > 0 && _hunters.TryGetValue(_goesTo, out var after) && May(after.Now) ? after : Aim();
        var side = aim is null ? 0 : HuntStroke.Side(Local(aim.Now.At));
        if (_on % HuntClips.Walks.Seam < seconds)
        {
            if (aim is null)
            {
                Moves(HuntMove.WalksOut);
                return true;
            }
            var off = Local(aim.Now.At);
            if (Plans(out _)) return true;
            if (Anything(aim) is var any && any != HuntBlow.None)
            {
                Halts();
                Begins(any, aim.Now.Entity);
                return true;
            }
            if (_walked++ >= HuntNumbers.WalksMost || Math.Abs(side) > 70 || DragonPrey.Flat(off) < HuntNumbers.WalksUpTo || !CanWalk(HuntClips.Pace.Speed * (float)HuntClips.Walks.Seam + HuntNumbers.WalkOut))
            {
                Moves(HuntMove.WalksOut);
                return true;
            }
        }
        var most = HuntClips.Pace.Turns;
        _rounds += Math.Clamp(Math.Clamp(side, -most, most) - _rounds, -20 * (float)seconds, 20 * (float)seconds);
        _way!.Walks(HuntClips.Pace.Speed, _rounds);
        return true;
    }

    // ---- hit hard

    /// <summary>What reached her: much of it at once makes her reel.</summary>
    private void Feels(EntityId by, double share, WorldPosition? at)
    {
        if (Stage is HuntStage.Fights or HuntStage.Loose && _reels <= 0 && !_beaten && Chokes(share, at)) return;
        _lately.Enqueue((_clock, share));
        while (_lately.TryPeek(out var old) && old.At < _clock - HuntNumbers.StaggersIn) _lately.Dequeue();
        if (Stage is not (HuntStage.Fights or HuntStage.Loose) || _clock < _steady || _reels > 0 || _beaten || _way is not { IsOnHerFeet: true } way || _lately.Sum(l => l.Share) < HuntNumbers.StaggersAt * AsMuch) return;
        // A blow that has begun to fall isn't stopped any more.
        if (_blow != HuntBlow.None && _blowIn >= Math.Min(Stroke(_blow).Sign, Stroke(_blow).Comes)) return;
        var side = at is { } there ? Local(Off(there)).X : _hunters.TryGetValue(by, out var who) ? Local(who.Now.At).X : 0;
        StopsBlow();
        Halts();
        var left = side >= 0;
        Reels(left ? HuntClips.StaggersLeft : HuntClips.StaggersRight, HuntClips.Caught);
        _steady = _clock + HuntNumbers.SteadyFor;
        _lately.Clear();
        _moments.Add(DragonMoment.BreaksOff);
        _host.Does(new(DragonDoes.Staggers, DragonPhase.Now, way.Feet, Vector3.Transform(left ? -Vector3.UnitX : Vector3.UnitX, HuntWay.Level(way.Yaw)), 6));
    }

    private bool Reels(double seconds)
    {
        if (_reels <= 0) return false;
        _way!.Wanted = null;
        if ((_reels -= seconds) > 0) return true;
        _rest = Math.Max(_rest, 0.4);
        return false;
    }

    // ------------------------------------------------------------------------------------------------------- up twice

    /// <summary>With a good fifth of her health gone, and once more with little more than half of it left (<see cref="HuntNumbers.UpAt"/>) she takes to the air: if there is room for it, and for coming down again.</summary>
    private bool GoesUp()
    {
        var due = HuntNumbers.UpAt.Count(at => _steed.Health <= at);
        if (_ups >= due || _floor is not { Known: true } floor || Aim() is null || floor.Near(floor.Middle, HuntFloor.Around) is null) return false;
        (_ups, _up, _whole, _hard, _plunges, _standsFor, _lastStrip, _tries) = (due, HuntUp.Roars, _steed.Health, false, false, false, default, 0);
        SeeksNothing();
        _acts.Clear();
        foreach (var act in HuntNumbers.Acts(due)) _acts.Enqueue(act);
        _toCharge = _acts.Contains(HuntAct.Dive);
        _way!.Wanted = null;
        Go(HuntStage.Up);
        return true;
    }

    private void Up(double seconds, Vector3 at)
    {
        _loose += seconds;
        var way = _way!;
        LooksForHoles(seconds);
        KeepsTossing(way);
        Tosses(seconds);
        Watches(way, seconds);
        if (Tied(seconds, at)) return;
        if (!Sheltered && _up is >= HuntUp.Rises and not (HuntUp.Stuck or HuntUp.BreaksOut)) Rams();
        // Once she climbs for her dive only her end stops her: it comes once in a fight.
        if (_up >= HuntUp.Rises && _up < HuntUp.Lands && way.Part is HuntPart.Flies or HuntPart.Away or HuntPart.Rises or HuntPart.Hovers && (_beaten || !_tops && !_standsFor && _whole - _steed.Health >= (way.Part == HuntPart.Hovers ? HuntNumbers.ShotHanging : HuntNumbers.ShotDown) * AsMuch) && FallsFrom(at)) return;
        switch (_up)
        {
            case HuntUp.Roars:
                if (_in - seconds < HuntClips.Roars && _in >= HuntClips.Roars) _moments.Add(DragonMoment.Roars);
                if (_in < HuntClips.RoarEnds) break;
                // The ropes are gone, and nothing keeps her here but her anger.
                way.TakeOff();
                (_up, _wide, _tossedAt) = (HuntUp.Rises, new(), _in);
                break;
            case HuntUp.Charges:
                Charge(seconds, at);
                break;
            case HuntUp.Rises when way.Part == HuntPart.Away:
                NextAct(at);
                break;
            case HuntUp.ComesRound when way.Leg == _runIn - 1:
                if (way.Left <= HuntNumbers.StripSign && _cracks.Count == 0) Cracks(way.Left);
                if (_fireSaid != DragonPhase.Over) break;
                if (way.Left <= HuntNumbers.StripCalls) Calls();
                if (way.Left <= Lights) FireIs(DragonPhase.Sign, way.Left);
                break;
            case HuntUp.ComesRound when way.Leg >= _runIn:
                Burns();
                break;
            case HuntUp.Burns when way.Leg > _runIn:
                FireIs(DragonPhase.Over);
                _up = HuntUp.Turns;
                break;
            case HuntUp.Turns when way.IsThere || LooksNow:
                NextAct(at);
                break;
            case HuntUp.Lands when (_hard || _toCharge) && !_diveSaid && ToTheGround(way) <= HuntNumbers.DownSign:
                (_dive, _digs) = (_landing.Feet, false);
                LandsHard(DragonPhase.Now, ToTheGround(way) + Late);
                goto case HuntUp.Lands;
            case HuntUp.Lands:
                if (way.IsThere) way.Lands(_landing.Feet, _landing.Looks, at, _landing.Slopes);
                if (way.Part != HuntPart.Stands || way.In < Late) break;
                if (_hard) DiveStrikes();
                else if (_toCharge)
                {
                    // No hole here: she will tear one as she springs.
                    _moments.Add(DragonMoment.HitsGround);
                    if (_diveSaid) LandsHard(DragonPhase.Over);
                    Shocks();
                    Charges(0);
                    break;
                }
                else
                {
                    _moments.Add(DragonMoment.HitsGround);
                    Shocks();
                    LandsFlat(way.Feet + Ahead * HuntNumbers.ShockAhead);
                }
                IsDown(Math.Max(HuntNumbers.Once(HuntClips.Flares) - HuntNumbers.LandsIn, 0.8));
                break;
            case HuntUp.Falls when way.Part == HuntPart.Stands && way.In >= Late:
                _host.Sounds(DragonKinds.Lands);
                _host.Does(new(DragonDoes.Crashes, DragonPhase.Now, way.Feet, Ahead, 12));
                Scars(HuntScar.Fall, way.Feet);
                if (_toCharge) Charges(HuntNumbers.Gasps);
                else IsDown(HuntNumbers.Gasps);
                break;
            default:
                InTheAct(seconds, at);
                break;
        }
    }

    /// <summary>Seconds until she stands where she comes down.</summary>
    private double ToTheGround(HuntWay way) => way.Left + (way.Part != HuntPart.Flies ? 0 : _landing.Slopes ? HuntWay.SlopesIn : HuntNumbers.LandsIn);

    /// <summary>Seconds of the clip in which she draws breath before the jet comes.</summary>
    private static double Lights => HuntClips.FireIn.Flame!.Value.From;

    /// <summary>On her feet again.</summary>
    private void IsDown(double rest)
    {
        SaysHow();
        // So long nobody gets an answer either.
        (_rest, _ready, _up, _blowsHere, _tosses, _plunges, _standsFor, _toCharge) = (rest, -rest, HuntUp.None, 0, null, false, false, false);
        Go(HuntStage.Loose);
    }

    /// <summary>The next strip of fire, if there is somebody and room for it: at one of them after the other.</summary>
    private bool NextStrip(Vector3 at)
    {
        // Whoever has had nothing for longest; who counts most first. Whoever stands at a harpoon comes after them: for those she has GoesFor.
        var all = Counted().OrderBy(h => At(h.Now.Entity) is not null).ThenByDescending(h => h.Waits).Take(HuntNumbers.StripsFor).ToList();
        if (all.Count == 0)
        {
            _shut.Nobody = true;
            return false;
        }
        var burns = GoesFor(Counted());
        var next = burns ?? all[_stripTries % all.Count];
        if (Plan(next.Now.At, at, HuntNumbers.StripsThrough[_stripTries / (burns is null ? all.Count : 1) % HuntNumbers.StripsThrough.Length], anyhow: _stripTries + 1 >= InARow) is not { } legs) return false;
        Means(next);
        _goesFor.Who = default;
        _up = HuntUp.ComesRound;
        _way!.Flies(legs, at);
        (_lastStrip, _runIn) = (_strip.Way, legs.Count - 2);
        return true;
    }

    /// <summary>A way that burns a strip through somebody: out and round to it in one wide swing, in, along it, and out again. As low as what stands there lets her, and as wide.</summary>
    /// <param name="through">How far along the strip they stand, of all of it.</param>
    /// <param name="anyhow">Where no way stays near enough to everybody, the one that goes the least too far is still better than no strip.</param>
    private IReadOnlyList<HuntLeg>? Plan(Vector3 prey, Vector3 at, float through, bool anyhow)
    {
        var (floor, way) = (_floor!, _way!);
        var middle = prey with { Y = floor.Height(prey) ?? _ground };
        var speed = HuntNumbers.StripSpeed;
        // Straight at them for a while if it is the first they see of her up there, and level only at the end of it.
        var straight = _acts.Count == HuntNumbers.Acts(_ups).Count() ? _reach.Seen : HuntNumbers.StripIn;
        var watch = Watchers();
        // Along it and out, as low as it goes in that direction: that doesn't change with the way there.
        var strips = new (float High, HuntLeg[] Legs, float Worth, float Far)?[HuntNumbers.SwingSides];
        for (var side = 0; side < strips.Length; side++)
            foreach (var high in HuntNumbers.StripHigh)
                if (Strip(side, high) is { } legs)
                {
                    strips[side] = (high, legs, NearThePosts(side, high) * HuntNumbers.NearWorth - (high - HuntNumbers.StripHigh[0]) * 0.1f, Farthest(side, legs[^1]));
                    break;
                }
        List<(float Costs, int Side, HuntSwing Swing, HuntSwing.Way Way)> ways = [];
        // Later in the fight each strip rather crosses the one before. A narrow circle only where no wide one goes at all, not even from farther out; and one on which she is too far from somebody only if nothing else is left.
        foreach (var (circles, beyond) in _reach.Circles.Select(static c => (c, false)).Concat(anyhow ? [(_reach.Circles.SelectMany(static c => c).ToArray(), true)] : []))
        {
            ways.Clear();
            foreach (var circle in circles)
            {
                var swing = new HuntSwing(at, way.Velocity, way.Yaw, way.LeansBy, circle);
                for (var side = 0; side < strips.Length; side++)
                {
                    if (strips[side] is not { } strip || !beyond && strip.Far > _reach.Metres) continue;
                    var costs = circle.Costs - strip.Worth + (_ups > 1 && _lastStrip != default && Math.Abs(Vector3.Dot(Heads(side), _lastStrip)) > HuntNumbers.StripsCross ? HuntNumbers.CrossWorth : 0);
                    foreach (var (goes, comes) in _reach.Farther)
                    foreach (var one in swing.To(Over(side, strip.High) - Heads(side) * (straight + comes), side * 360f / strips.Length, straight + comes, goes))
                        if (one.Long / swing.Speed is var lasts && lasts <= HuntNumbers.SwingMost) ways.Add((lasts + costs, side, swing, one));
                }
            }
            foreach (var (_, side, swing, one) in Best(beyond))
            {
                var (high, burns, _, _) = strips[side]!.Value;
                _shut.Ways++;
                if (Flown(swing, one, Over(side, high), Heads(side) * speed, HuntNumbers.StripIn / speed, HuntNumbers.SwingHigh) is not { } round)
                {
                    _shut.Stands++;
                    continue;
                }
                var from = Over(side, high) with { Y = middle.Y } + Heads(side) * Before(high);
                _strip = (from, from + Heads(side) * HuntNumbers.StripLong, Heads(side));
                if (beyond) SaysTooFar(Math.Max(strips[side]!.Value.Far, swing.Farthest(one, watch)));
                return [new(round.To, round.Goes, round.Lasts, Round: round), .. burns];
            }
        }
        return null;

        // In one turn it is the same way however far out she would go for it, and for each heading on each circle a few are enough.
        IEnumerable<(float Costs, int Side, HuntSwing Swing, HuntSwing.Way Way)> Best(bool beyond)
        {
            var each = new Dictionary<(int, HuntSwing), int>();
            var all = ways.OrderBy(static w => w.Costs).DistinctBy(static w => (w.Side, w.Swing, MathF.Round(w.Way.Long)));
            if (beyond) all = all.OrderBy(w => w.Costs + 2 * Math.Max(strips[w.Side]!.Value.Far, w.Swing.Farthest(w.Way, watch)));
            var looks = 0;
            foreach (var way in all)
            {
                ref var had = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(each, (way.Side, way.Swing), out _);
                if (had >= HuntNumbers.SwingEach || !beyond && way.Swing.Farthest(way.Way, watch, _reach.Metres) > _reach.Metres) continue;
                had++;
                yield return way;
                if (++looks == HuntNumbers.SwingLooks) yield break;
            }
        }

        // How far from somebody she is on that strip, and until she has turned back behind it: to one side at least there has to be room for that.
        float Farthest(int side, in HuntLeg leaves)
        {
            var back = new HuntSwing(leaves.To, leaves.Comes, side * 360f / HuntNumbers.SwingSides, 0, _reach.Circles[0][^1]);
            var begins = leaves.To - Heads(side) * (HuntNumbers.StripIn + HuntNumbers.StripLong + _reach.Out);
            return Math.Max(watch.Max(w => Vector2.Distance(w, new(begins.X, begins.Z))), Math.Min(back.Farthest(back.Back(1), watch), back.Farthest(back.Back(-1), watch)));
        }

        static Vector3 Heads(int side) => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(side * 360f / HuntNumbers.SwingSides));
        // Where her feet are when the jet meets the ground at the beginning of the strip: so far before it.
        static float Before(float high) => HuntNumbers.FireAhead + (high + HuntNumbers.FireOver) / MathF.Tan(HuntNumbers.FireDown * MathF.PI / 180);
        Vector3 Over(int side, float high) => middle - Heads(side) * (HuntNumbers.StripLong * through + Before(high)) + Vector3.UnitY * (high + DragonNumbers.Turns.Y);

        // If nothing stands there, from where she comes in level until she is over all of it. In a wood that is where most of them fail.
        HuntLeg[]? Strip(int side, float high)
        {
            var (over, heads) = (Over(side, high), Heads(side));
            var climbs = heads * HuntNumbers.StripLeaves + Vector3.UnitY * HuntNumbers.StripClimbs;
            const float along = HuntNumbers.StripLong / HuntNumbers.StripSpeed;
            var outs = 2 * _reach.Out / (HuntNumbers.StripSpeed + HuntNumbers.StripLeaves);
            HuntLeg burns = new(over + heads * HuntNumbers.StripLong, heads * speed, along), leaves = new(burns.To + heads * _reach.Out + Vector3.UnitY * (HuntNumbers.StripClimbs * outs / 2), climbs, outs, Pulls: Vector3.Zero);
            _shut.Ways++;
            if (IsClear(over - heads * HuntNumbers.StripIn, heads * speed, [new(over, heads * speed, HuntNumbers.StripIn / speed), burns, leaves, new(leaves.To + climbs * outs, climbs, outs)], sure: true)) return [burns, leaves];
            _shut.Stands++;
            return null;
        }

        // So many seconds whoever stands at one of the trap's posts has her near on that strip.
        float NearThePosts(int side, float high)
        {
            var near = 0f;
            for (var on = -HuntNumbers.StripIn; on <= HuntNumbers.StripLong + _reach.Out; on += 4)
                if (floor.ToAPost(Over(side, high) + Heads(side) * on) <= HuntNumbers.NearPosts) near += 4 / speed;
            return near;
        }
    }

    /// <summary>Where everybody stands who watches her, seen from above; whoever is far away from the clearing doesn't count. Nobody: its middle.</summary>
    private Vector2[] Watchers()
    {
        var middle = _floor!.Middle;
        Vector2[] all = [.. _hunters.Values.Where(h => DragonPrey.Flat(h.Now.At - middle) <= HuntNumbers.SeesWithin).Select(static h => new Vector2(h.Now.At.X, h.Now.At.Z))];
        return all.Length > 0 ? all : [new(middle.X, middle.Z)];
    }

    private bool _saysTooFar;
    /// <summary>Once in a hunt: where she isn't sent far, it is so on every way.</summary>
    private void SaysTooFar(float metres)
    {
        if (_saysTooFar) return;
        _saysTooFar = true;
        _host.Say(FormattableString.Invariant($"up there: nothing goes within {_reach.Metres:0} m of everybody, so she is {metres:0} m from somebody on her way"));
    }

    /// <summary>That swing, if nothing is near her on it: as high over the land out there as she likes to fly, or else lower.</summary>
    /// <param name="high">Over the ground of the clearing.</param>
    private HuntRound? Flown(HuntSwing swing, in HuntSwing.Way way, Vector3 to, Vector3 comes, float level, float high)
    {
        var track = swing.Goes(way, comes);
        foreach (var spare in HuntNumbers.SwingOver)
        {
            if (swing.Flown(track, to, comes, level, _ground + high + DragonNumbers.Turns.Y, _floor!.Land, spare, out var lifted) is not { } round) return null;
            if (IsClear(round)) return round;
            // Over level land the lower one is the same.
            if (!lifted) return null;
        }
        return null;
    }

    /// <summary>Nothing stands in her swing. Where nobody has looked for trees any more she is high over the land instead, and somebody has to be able to say how high that is.</summary>
    private bool IsClear(HuntRound round)
    {
        var floor = _floor!;
        // From its end on, for that is where she is low.
        for (var t = round.Lasts; t > HuntNumbers.AsGoodAsFlown; t -= 0.25f)
            if (!floor.IsAir(round.At(t) - Vector3.UnitY * DragonNumbers.Turns.Y)) return false;
        for (var t = round.Lasts - 1; t > HuntNumbers.AsGoodAsFlown; t -= 1.25f)
        {
            var feet = round.At(t) - Vector3.UnitY * DragonNumbers.Turns.Y;
            if (floor.Land(feet) is not { } land || feet.Y < land + (DragonPrey.Flat(feet - floor.Middle) > HuntFloor.Seeks ? HuntNumbers.SwingLeast : 3)) return false;
        }
        return true;
    }

    /// <param name="sure">Not where nobody could look at the land either.</param>
    private bool IsClear(Vector3 at, Vector3 goes, IReadOnlyList<HuntLeg> legs, bool sure)
    {
        for (var i = 0; i < legs.Count; i++)
        {
            var curve = legs[i].From(i == 0 ? at : legs[i - 1].To, i == 0 ? goes : legs[i - 1].Comes);
            // Where she is she is already: whatever way she takes, the first moment of it is nearly the same.
            if (!_floor!.Clears(curve, i == 0 && at == _at ? HuntNumbers.AsGoodAsFlown : 0)) return false;
            // Beyond the clearing only the land counts, and somebody has to look: twice on each way is enough.
            foreach (var share in (float[])[0.5f, 1])
                if ((_floor.IsOverLand(curve.At(share * curve.Lasts) - Vector3.UnitY * DragonNumbers.Turns.Y) ?? !sure) is false) return false;
        }
        return true;
    }

    private void Burns()
    {
        _up = HuntUp.Burns;
        _tosses = (HuntNumbers.TossOn / HuntNumbers.StripSpeed + (_ups > 1 ? HuntNumbers.StripBursts : 0), HuntAct.Strip);
        FireIs(DragonPhase.Now, HuntNumbers.StripLong / HuntNumbers.StripSpeed);
        _jetted.Clear();
        _fire = new DragonFire(_strip.From, _strip.To, HuntNumbers.StripLong / HuntNumbers.StripSpeed, _host.Rules);
        Scars(HuntScar.Trench, _strip.From, _strip.Way, HuntNumbers.StripLong, HuntNumbers.StripLong / HuntNumbers.StripSpeed);
        var pieces = (int)MathF.Ceiling(HuntNumbers.StripLong / HuntNumbers.PieceEvery);
        for (var i = 0; i < pieces; i++)
        {
            var place = Vector3.Lerp(_strip.From, _strip.To, (i + 0.5f) / pieces);
            _pieces.Add((_fire.Lasts * i / pieces, OnGround(place), _strip.Way));
        }
        // It lies there as the ones she tears standing do.
        LeavesOpen(new(_strip.From + _strip.Way * (HuntNumbers.SeamEvery / 2), _strip.Way, (int)(HuntNumbers.StripLong / HuntNumbers.SeamEvery)));
        if (_ups <= 1) return;
        for (var on = HuntNumbers.SeamEvery / 2; on < HuntNumbers.StripLong; on += HuntNumbers.SeamEvery) _glows.Add((on / HuntNumbers.StripSpeed, OnGround(_strip.From + _strip.Way * on), _strip.Way, HuntNumbers.StripBursts));
    }

    /// <summary>Where the ground will glow, from when on, and how long after that it bursts.</summary>
    private readonly List<(double In, Vector3 At, Vector3 Way, double Bursts)> _glows = [];

    /// <summary>Where the ground cracks along the strip, and in how many seconds her fire gets there.</summary>
    private readonly List<(double In, Vector3 At, Vector3 Way)> _cracks = [];

    /// <summary>Nobody sees her draw breath over a wood, or behind their back: the ground says where her fire will run along, and when.</summary>
    /// <param name="left">Until it meets the ground at the beginning of the strip.</param>
    private void Cracks(double left)
    {
        for (var on = HuntNumbers.CracksEvery / 2; on < HuntNumbers.StripLong; on += HuntNumbers.CracksEvery)
        {
            _cracks.Add((left + on / HuntNumbers.StripSpeed, OnGround(_strip.From + _strip.Way * on), _strip.Way));
            _host.Does(new(DragonDoes.Cracks, DragonPhase.Sign, _cracks[^1].At, _strip.Way, (float)DragonNumbers.StripWide, Seconds: (float)_cracks[^1].In));
        }
    }

    /// <summary>What burns on the ground burns on, whatever becomes of her.</summary>
    private void Smoulders(double seconds)
    {
        Finale(seconds);
        RocksFall(seconds);
        Bursts(seconds);
        for (var i = _cracks.Count - 1; i >= 0; i--)
            if ((_cracks[i] = _cracks[i] with { In = _cracks[i].In - seconds }).In <= 0) _cracks.RemoveAt(i);
        for (var i = _glows.Count - 1; i >= 0; i--)
        {
            var glow = _glows[i];
            if (glow.In > 0)
            {
                _glows[i] = glow with { In = glow.In - seconds };
                continue;
            }
            _glows.RemoveAt(i);
            Glows(glow.At, glow.Way, glow.Bursts);
        }
        Erupts(seconds);
        Pools(seconds);
        Runs(seconds);
        Scorches(seconds);
        for (var i = _pieces.Count - 1; i >= 0; i--)
        {
            if (_pieces[i].In > 0)
            {
                _pieces[i] = _pieces[i] with { In = _pieces[i].In - seconds };
                continue;
            }
            _host.Does(new(DragonDoes.GroundBurns, DragonPhase.Now, _pieces[i].Place, _pieces[i].Way, (float)DragonNumbers.StripWide, Seconds: (float)DragonNumbers.StripBurns));
            _pieces.RemoveAt(i);
        }
        if (_fire is not { } fire) return;
        if (_fireSaid == DragonPhase.Now) JetPasses(fire);
        foreach (var burn in fire.Step(seconds, [.. Reached.Select(h => h.Now with { Horse = EntityId.None })], [], at => _host.Clear(AirMouth, at + Vector3.UnitY) is { } free ? !free : null))
            Lands(new(burn.Entity, HuntBlow.Fire, burn.Share * HuntNumbers.StripTakes) { Burns = true, From = AirMouth, Lingers = burn.Share < DragonNumbers.JetTakes / 3 });
        if (fire.Out) _fire = null;
    }

    /// <summary>Whom the jet of this strip has burnt on its way down.</summary>
    private readonly HashSet<EntityId> _jetted = [];

    /// <summary>On its way down to the ground the jet burns whoever it goes through up there: those who fly, and those who stand higher than its fire on the ground gets.</summary>
    private void JetPasses(DragonFire fire)
    {
        var from = AirMouth;
        var way = Vector3.Lerp(fire.From, fire.To, (float)(fire.Front / fire.Long)) - from;
        foreach (var hunter in Reached)
        {
            var off = hunter.Now.At + Vector3.UnitY - from;
            if (!May(hunter.Now) || Through(hunter) || _jetted.Contains(hunter.Now.Entity) || !hunter.Now.Flies && fire.Along(hunter.Now.At) is not null) continue;
            if ((off - way * Math.Clamp(Vector3.Dot(off, way) / way.LengthSquared(), 0, 1)).Length() > DragonNumbers.StripWide || _host.Clear(from, from + off) == false) continue;
            _jetted.Add(hunter.Now.Entity);
            Lands(new(hunter.Now.Entity, HuntBlow.Fire, DragonNumbers.JetTakes * HuntNumbers.StripTakes) { Burns = true, From = from });
        }
    }

    private DragonPhase _fireSaid = DragonPhase.Over;

    /// <summary>The jet of her strip: she draws breath, it comes, it goes out.</summary>
    private void FireIs(DragonPhase phase, double seconds = 0)
    {
        if (phase == _fireSaid || _way is not { } way) return;
        if (_fireSaid == DragonPhase.Now) _moments.Add(DragonMoment.StopsBreathing);
        if (phase == DragonPhase.Now) _moments.Add(DragonMoment.Breathes);
        _fireSaid = phase;
        var down = HuntNumbers.FireDown * MathF.PI / 180;
        _host.Does(new(DragonDoes.Breath, phase, AirMouth, Ahead * MathF.Cos(down) - Vector3.UnitY * MathF.Sin(down), HuntStroke.FanTo + 6, Seconds: (float)seconds));
    }

    /// <summary>In the middle of a strip or not: where her fire hasn't been yet nothing burns.</summary>
    private void FireBreaksOff()
    {
        FireIs(DragonPhase.Over);
        foreach (var crack in _cracks.Where(c => c.In > 0)) _host.Does(new(DragonDoes.Cracks, DragonPhase.Over, crack.At, crack.Way));
        _cracks.Clear();
        if (_up != HuntUp.Burns) return;
        _fire?.Stops();
        _pieces.Clear();
        _glows.Clear();
        // It is torn open only so far.
        if (_trenches.Count > 0) _trenches.RemoveAt(_trenches.Count - 1);
        _scars?.BreaksOff();
    }

    // ---- and down

    private void ComesDown(Vector3 at)
    {
        var way = _way!;
        if (Place(at) is { } plan)
        {
            _landing = (plan.Feet, plan.Looks, false);
            (_up, _tosses) = (HuntUp.Lands, _hard && !_standsFor ? (HuntNumbers.TossSoars, HuntAct.Dive) : null);
            if (_standsFor)
            {
                _strikesAt = _clock + plan.Leg.Lasts + HuntNumbers.LandsIn + Late;
                FinaleNears(_strikesAt - _clock);
            }
            way.Flies([plan.Leg], at);
            return;
        }
        // From here there is no way down: once more over the clearing. And in the end she has had enough.
        if (_tries++ >= 3)
        {
            Leaves(HuntEnd.TorLoose);
            return;
        }
        FliesRound(at);
    }

    private (Vector3 Feet, Vector3 Looks, HuntLeg Leg)? Place(Vector3 at)
    {
        var (floor, goes) = (_floor!, _way!.Velocity);
        var prey = Aim()?.Now.At ?? floor.Middle;
        var yaw = HuntWay.YawOf(prey - at);
        // Out of her flight in one wide swing, as into a strip. Out of a place she hangs at she only has to let herself down. Where she comes down instead of falling on somebody she is in a hurry.
        if (!_standsFor && (_way.Part == HuntPart.Hovers ? LetsHerselfDown(prey, at) : Swings(prey, at)) is { } calm) return calm;
        // From where she would have fallen on somebody it is a long way.
        var (least, fastest, pulls) = _standsFor ? (5, RageCourse.DownFastest, RageCourse.DownPulls) : (4f, HuntNumbers.RoundFastest, HuntNumbers.RoundPulls);
        // Rather with room for her wings on the last metres too; else through some branches.
        foreach (var free in (bool[])[true, false])
        foreach (var turn in (int[])[0, 40, -40, 80, -80, 120, -120, 160, -160])
        {
            var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw + turn));
            if (floor.Footing(prey - looks * HuntNumbers.LeapsAway, 14) is not { } feet) continue;
            var gate = feet - looks * (HuntNumbers.PostsBehind - HuntNumbers.GateAhead) + Vector3.UnitY * HuntNumbers.GateHigh;
            var leg = _hard ? HuntCurve.Quickest(at, goes, gate, looks * HuntNumbers.GateOn - Vector3.UnitY * HuntNumbers.GateDown, least, 9, fastest, pulls)
                : HuntCurve.Gentlest(at, goes, gate, looks * HuntNumbers.GateOn - Vector3.UnitY * HuntNumbers.GateDown, 3, 9, HuntNumbers.RoundFastest);
            if (free && !floor.Clears(HuntWay.Down(feet, looks, leg.To, leg.Comes), 0, HuntNumbers.LandsIn * 0.6f)) continue;
            if (IsClear(at, goes, [leg], sure: false)) return (feet, looks, leg);
        }
        return null;
    }

    /// <summary>Straight down in front of somebody, looking as she looks. Null: that is no place to stand, or something is in her way.</summary>
    private (Vector3 Feet, Vector3 Looks, HuntLeg Leg)? LetsHerselfDown(Vector3 prey, Vector3 at)
    {
        var (floor, way) = (_floor!, _way!);
        foreach (var turn in (float[])[0, 15, -15, 30, -30, 45, -45])
        {
            var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(way.Yaw + turn));
            // No nearer to them than when she leaps at somebody: who stands nearly under her has her come down where she hangs, a step back at most.
            var on = Math.Clamp(Vector3.Dot(prey - way.Feet, looks) - HuntNumbers.LeapsAway, 0, 14);
            if (floor.Footing(way.Feet + looks * on, 5, f => DragonPrey.Flat(f - prey) >= HuntNumbers.LeapsAway - 3 && Vector3.Dot(f - way.Feet, looks) > -2.5f) is not { } feet) continue;
            var far = feet + Vector3.Transform(DragonNumbers.Turns, HuntWay.Level(way.Yaw + turn)) - at;
            var gate = at + far with { Y = 0 } * HuntNumbers.LetsOn + Vector3.UnitY * (far.Y * HuntNumbers.LetsSink);
            var comes = (far with { Y = 0 } * (2 * HuntNumbers.LetsOn) + Vector3.UnitY * (far.Y * 3 * HuntNumbers.LetsSink)) / HuntNumbers.LetsDown;
            HuntLeg leg = new(gate, comes, HuntNumbers.LetsDown);
            // She begins so low that she is near the ground sooner than out of her flight, and where she stands there is room for her wings.
            if (floor.Clears(HuntWay.Down(feet, looks, gate, comes), 0, HuntNumbers.LandsIn * 0.35f) && IsClear(at, way.Velocity, [leg], sure: false)) return (feet, looks, leg);
        }
        return null;
    }

    /// <summary>Round in one wide swing and down in front of somebody, from whichever side that is the quickest.</summary>
    private (Vector3 Feet, Vector3 Looks, HuntLeg Leg)? Swings(Vector3 prey, Vector3 at)
    {
        var (floor, way, watch) = (_floor!, _way!, Watchers());
        // One on which she is too far from somebody only if nothing else is left.
        foreach (var beyond in (bool[])[false, true])
        foreach (var circle in _reach.Circles[0])
        {
            var swing = new HuntSwing(at, way.Velocity, way.Yaw, way.LeansBy, circle);
            List<(Vector3 Feet, Vector3 Looks, Vector3 Gate, HuntSwing.Way Way)> ways = [];
            for (var side = 0; side < HuntNumbers.SwingSides; side++)
            {
                var heads = side * 360f / HuntNumbers.SwingSides;
                var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(heads));
                if (floor.Footing(prey - looks * HuntNumbers.LeapsAway, 14) is not { } feet) continue;
                var gate = feet - looks * (HuntNumbers.PostsBehind - HuntNumbers.GateAhead) + Vector3.UnitY * HuntNumbers.GateHigh;
                foreach (var one in swing.To(gate - looks * HuntNumbers.GateOn, heads, HuntNumbers.GateOn))
                    if (one.Long / swing.Speed <= HuntNumbers.SwingMost) ways.Add((feet, looks, gate, one));
            }
            foreach (var (feet, looks, gate, one) in ways.OrderBy(static w => w.Way.Long).Where(w => swing.Farthest(w.Way, watch) > _reach.Metres == beyond).Take(HuntNumbers.SwingLooks))
            {
                var comes = looks * HuntNumbers.GateOn - Vector3.UnitY * HuntNumbers.GateDown;
                if (floor.Clears(HuntWay.Down(feet, looks, gate, comes), 0, HuntNumbers.LandsIn * 0.6f) && Flown(swing, one, gate, comes, 0, HuntNumbers.SwingHigh) is { } round)
                    return (feet, looks, new(round.To, round.Goes, round.Lasts, Round: round));
            }
        }
        return null;
    }

    /// <summary>All of her weight comes down at once: whoever is near is thrown over.</summary>
    private void Shocks()
    {
        foreach (var hunter in Reached)
            if (May(hunter.Now) && Local(hunter.Now.At) is var off && HuntStroke.Hits(HuntBlow.Leap, off, 1)) Hurts(hunter, HuntBlow.Leap, off, _way!.Yaw);
    }

    /// <summary>Hit too hard in the air: she comes down like a stone.</summary>
    private bool FallsFrom(Vector3 at)
    {
        var (way, floor) = (_way!, _floor!);
        var under = at + way.Velocity with { Y = 0 } * 1.2f;
        (Vector3 Feet, float Lasts)? falls = null;
        if (floor.Near(under, 2 * HuntFloor.Around, feet => Falls(feet) is { } lasts && lasts > 0) is { } free) falls = (free, Falls(free)!.Value);
        // Through some branches rather than not at all.
        else if (_beaten && floor.Near(under, 4 * HuntFloor.Around) is { } any) falls = (any, Math.Max(2.6f, (at.Y - any.Y) / 22));
        if (falls is not { } takes) return false;
        FireBreaksOff();
        StormEnds();
        // Beaten on her way up: she isn't climbing for anything any more, and nothing of it glows on in her as she falls.
        DiveEnds();
        _moments.Add(DragonMoment.BreaksOff);
        way.Drops(takes.Feet, takes.Lasts, at);
        (_up, _plunges, _standsFor) = (HuntUp.Falls, false, false);
        return true;

        // The time that a fall from here takes there; null: something is in its way.
        float? Falls(Vector3 feet)
        {
            var flat = way.Velocity with { Y = 0 };
            var looks = flat.Length() > 1 ? Vector3.Normalize(flat) : Ahead;
            var to = feet + Vector3.Transform(DragonNumbers.Turns, HuntWay.Level(HuntWay.YawOf(looks)));
            // From where she tips over for her dive it is a long way.
            var high = at.Y - feet.Y;
            var lasts = Math.Clamp(Math.Max(high / 12, (float)DragonPrey.Flat(to - at) / 24), 1.3f, Math.Max(3.2f, high / 22));
            HuntCurve curve = new(at, way.Velocity, to, looks * 2 - Vector3.UnitY * 9, lasts);
            return curve.Fastest() <= 45 && floor.Clears(curve, 0, lasts - 1) ? lasts : null;
        }
    }

    // ------------------------------------------------------------------------------------------------ what is seen of it

    private DragonClip InAFight()
    {
        var way = _way!;
        if (_reels > 0) return _reel;
        switch (way.Part)
        {
            case HuntPart.Leashed or HuntPart.Torn or HuntPart.Bound:
                return InChains(way);
            case HuntPart.Leaps:
                return way.In < way.Spring.Off.Seconds ? way.Spring.Off : HuntClips.LeapLand;
            case HuntPart.Drops:
                return way.Left > HuntClips.FeetFall ? HuntClips.Struck : HuntClips.LeapLand;
            case HuntPart.Soars or HuntPart.Hovers when _up == HuntUp.Soars:
                return HuntClips.Soaring(way.Part == HuntPart.Soars ? way.In : RageCourse.Rises);
            case HuntPart.Hovers:
                return _hangsFor == HuntAct.Storm ? HuntClips.InTheStorm(way.In)
                    : Math.Min((int)(way.In / HuntClips.SpitAir.Seconds), HuntNumbers.AirSpits - 1) % 2 == 0 ? HuntClips.SpitAir : HuntClips.SpitAirAgain;
            case HuntPart.Tips:
                return HuntClips.Soaring(RageCourse.Rises + way.In);
            case HuntPart.Bombs:
                var (blow, lies, bursts) = HuntClips.InTheCrater(_edge);
                return way.Bursting >= 0 ? bursts : way.In < blow.Seconds ? blow : lies;
            case HuntPart.Flies when way.LetsGo && way.In < HuntClips.HoverOut.Seconds:
                return HuntClips.HoverOut;
            case HuntPart.Flies or HuntPart.Away when _up != HuntUp.None:
                return _up switch
                {
                    HuntUp.Nears when way.LeftOfAll <= HuntClips.HoverIn.Seconds => HuntClips.HoverIn,
                    // Her legs trail and her wings are half shut before that slope: out of a glide they would have to be there in a tenth of a second.
                    HuntUp.Lands when _landing.Slopes && way.Left <= HuntNumbers.SlopesFrom => HuntClips.Falls,
                    HuntUp.ComesRound when _fireSaid == DragonPhase.Sign => HuntClips.FireIn,
                    HuntUp.Burns => _looks.Clip == HuntClips.FireIn && _looks.At < HuntClips.FireIn.Seconds ? HuntClips.FireIn : HuntClips.Fire,
                    // On her round she works in the turn, and her fire is long out.
                    HuntUp.Turns when way.IsOnARound => DragonClips.Beat,
                    HuntUp.Turns when way.In < HuntClips.FireOut.Seconds => HuntClips.FireOut,
                    // Up again she has to work for it.
                    HuntUp.Turns => DragonClips.Launch,
                    _ => way.Velocity.Y > 3 ? DragonClips.Beat : DragonClips.Glide,
                };
        }
        if (_blow == HuntBlow.Leap) return HuntClips.LeapLand;
        if (_blow != HuntBlow.None && Drawn >= 0) return HuntClips.Of(_blow, _hastes);
        if (!_prey.IsNone) return _prowled == 0 ? HuntClips.StalksIn : HuntClips.Stalks;
        return _move switch
        {
            HuntMove.WalksIn => HuntClips.WalksIn,
            HuntMove.Walks => HuntClips.Walks,
            HuntMove.WalksOut => HuntClips.WalksOut,
            HuntMove.WheelsLeft => HuntClips.Wheels.Left,
            HuntMove.WheelsRight => HuntClips.Wheels.Right,
            _ => _up == HuntUp.Roars ? HuntClips.RoarsThere : _up == HuntUp.Charges ? HuntClips.Charging(_charged, _chargesBound, way.Slopes) : Math.Abs(way.Turning) > 5 ? HuntClips.Turning(way.Turning < 0, way.Free) : HuntClips.Stands,
        };
    }

    /// <summary>Where the jet of her strip begins.</summary>
    private Vector3 AirMouth => _at - Vector3.UnitY * DragonNumbers.Turns.Y + Vector3.Transform(new Vector3(0, HuntNumbers.FireOver, HuntNumbers.FireAhead), HuntWay.Level(_way!.Yaw));
}
