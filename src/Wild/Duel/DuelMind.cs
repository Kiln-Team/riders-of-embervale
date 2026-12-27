// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What a fighting animal is at.</summary>
internal enum Duel
{
    /// <summary>It lies on its spot.</summary>
    Lies,
    GetsUp,
    /// <summary>Its claws and its tail are up: whoever goes now is left alone.</summary>
    Threatens,
    /// <summary>It goes for somebody, or waits before them for its next blow.</summary>
    Closes,
    Claws,
    /// <summary>It draws its tail back.</summary>
    Draws,
    /// <summary>Its tail comes over.</summary>
    Stings,
    /// <summary>Its sting sticks in the ground.</summary>
    Stuck,
    TearsLoose,
    /// <summary>Somebody is on its back.</summary>
    Carries,
    GoesHome,
    LiesDown,
}

/// <summary>
/// The fight of one animal (<see cref="DuelLife"/>): whom it goes for, when it strikes with what, and what comes of it. Nothing here knows the game: called in every step with where it is and where the players are,
/// it says how it stands or goes. Its spot is where it is first.
/// </summary>
internal sealed class DuelMind(DuelLife life, WildMind mind, Func<WildWalk> walk, IPlayHost host) : IWildPlay
{
    /// <summary>It is at home within so many metres of its spot.</summary>
    private const double AtHome = 1.5;
    /// <summary>Seconds between two looks whether there is an edge near, and seconds it goes back from one at a time.</summary>
    private const double Looks = 0.5, BacksFor = 2.5;
    /// <summary>It leaves the one it goes for when somebody else is nearer by so much.</summary>
    private const double Nearer = 2;
    /// <summary>It goes by how fast they have moved in the last moment of its sign, seconds.</summary>
    private const double Watches = 0.1;
    /// <summary>It goes to within this share of its reach, and begins no blow while it is faster than this, metres a second above its walk.</summary>
    private const double Stops = 0.75, Slow = 0.5;

    private readonly PlayWalk _goes = new(mind, walk, host, life.Height);
    private double Pace => walk().Pace;
    private Flat? _home;
    private Flat Home => _home!.Value;
    private readonly Dictionary<uint, Flat> _were = [];
    private double _t, _pause, _away, _edgeIn, _unsure, _backs, _wereAt = -1;
    private bool _landed, _missed, _sated, _angry, _there, _told, _signed, _over;
    /// <summary>It has gone back from an edge for its next sting already.</summary>
    private bool _wentBack;
    private uint? _hurtBy;
    /// <summary>Whom it could go for in its last step: nobody else's blows do anything to it, or it would be shot down from where it can't come.</summary>
    private readonly HashSet<uint> _reached = [];
    private WorldPosition _at;
    private EntityId _foe;
    private Probe _edge = Probe.Later;
    private int _untilSting;
    private WildAct _claws = life.BothClaws;

    internal Duel Does { get; private set; }
    /// <summary>Whom it goes for (<see cref="WildVisitor.Id"/>); 0: nobody.</summary>
    internal uint Foe { get; private set; }
    /// <summary>Its blows that hit since it last lay down, or since it was anybody's again: once somebody tames it only those that hit them, before that whoever was hit. Whoever helps them ends nothing by standing there.</summary>
    internal int Landed => Keeps != 0 ? _hits.GetValueOrDefault(Keeps) : _blows;
    private readonly Dictionary<uint, int> _hits = [];
    private int _blows;
    /// <summary>Its sting sticks, it stands still, and somebody could get on.</summary>
    internal bool Open => Does == Duel.Stuck || Does == Duel.Stings && _missed && _t >= life.Sting.At + life.Opens;

    /// <summary>All the time, also while it lies there: nothing but its fight wins it.</summary>
    public bool Plays => !_over;
    /// <summary>It stays where it lives.</summary>
    public bool Gone => false;
    public bool GoneToday => false;

    public void Hurt(uint by) => _hurtBy = by;
    public double Takes(uint by) => _reached.Contains(by) ? life.Shell : 0;

    /// <summary>Seconds after which it is anybody's again when whoever tames it is no more where it could come for them.</summary>
    internal const double GoneFor = 20;
    /// <summary>What nobody's blow takes from it as long as somebody tames it: friends may help against it, and kill it for nobody.</summary>
    private const double Kept = 0.1;
    private double _gone;
    /// <summary>So many times in a row its sting may stick without that whoever tames it gets on: then it is anybody's again. Else somebody it can't hit, behind a rock, would keep it for good.</summary>
    internal const int Unused = 3;
    private int _unused;
    private EntityId _keeper;
    /// <summary>Those who let it stick that often in this fight: that they get away from its sting again doesn't make it theirs, or they had it back with the next one. Getting on does.</summary>
    private readonly HashSet<uint> _passed = [];
    /// <summary>Whom its sting is meant for: the one it turned to last as it drew it back. Not <see cref="Foe"/>, that is whoever struck it meanwhile, from however far off.</summary>
    private (uint Id, EntityId Entity) _aimed;
    public bool TamedByOne => true;
    /// <summary>Who first got away from its sting: from then on only they get on, until it goes home, has won, or they are dead or gone, or have let its sting stick too often (<see cref="Unused"/>).</summary>
    public uint Keeps { get; private set; }
    public bool Brawls => true;
    public double Spares => Keeps != 0 ? Kept : 0;

    /// <summary>Whether whoever tames it is still there.</summary>
    private void Holds(double seconds, IReadOnlyList<WildVisitor> players)
    {
        if (Keeps == 0) return;
        var up = false;
        foreach (var who in players) up |= who.Id == Keeps && who.Up;
        _gone = _reached.Contains(Keeps) ? 0 : _gone + seconds;
        if (!up || _gone >= GoneFor) Frees();
    }

    private void Belongs(uint to, EntityId whom) => (Keeps, _keeper, _gone, _unused) = (to, whom, 0, 0);

    /// <summary>It is anybody's again, as if nobody had begun: whoever gets away from its sting next hears where to get on.</summary>
    private void Frees()
    {
        Belongs(0, default);
        _told = false;
        Forgets();
    }

    private void Forgets()
    {
        _blows = 0;
        _hits.Clear();
    }

    public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players)
    {
        if (!Open) return null;
        WildVisitor? best = null;
        foreach (var who in players)
            if (MayGetOn(who) && (best is not { } one || Far(_at, who) < Far(_at, one)))
                best = who;
        return best is { } nearest ? ("prompt/jump-on", nearest.Entity) : null;
    }

    public void Accepts(WildVisitor who)
    {
        if (!MayGetOn(who)) return;
        (Foe, _missed) = (who.Id, false);
        Belongs(who.Id, who.Entity);
        _passed.Remove(who.Id);
        Now(Duel.Carries);
        if (!host.GetsOn(who)) Rode(WildRideEnd.Never, who.Id);
    }

    public void Rode(WildRideEnd end, uint who)
    {
        if (Does != Duel.Carries) return;
        if (end == WildRideEnd.Won)
        {
            _over = true;
            return;
        }
        Counts();
        _angry = end == WildRideEnd.Threw;
        // Its sting is still in the ground when they never sat on it: it has to tear it out.
        Now(end == WildRideEnd.Never ? Duel.TearsLoose : Duel.Threatens);
    }

    /// <summary>It was won, nobody took it along, and it has forgotten them: whoever wants it now has to fight for it again.</summary>
    void IWildPlay.Looks(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players)
    {
        if (!_over) return;
        (_over, _sated, _angry) = (false, false, false);
        // It was still theirs, though they went off and left it there.
        Frees();
        _passed.Clear();
        Now(Duel.Threatens);
    }

    /// <summary>Whether they can get on where they stand now.</summary>
    internal bool MayGetOn(in WildVisitor who)
    {
        if (!Open || Keeps != 0 && who.Id != Keeps || who is not { Up: true, Away: false } || Math.Abs(who.At.Y - _at.Y) > life.Over) return false;
        var (right, _) = From(Flat.Of(_at), _goes.Yaw, Flat.Of(who.At));
        return right <= -life.MountsLeft && Far(_at, who) <= life.MountsWithin;
    }

    /// <summary>One step of it. Null once it is won.</summary>
    /// <param name="fine">As <see cref="WildWalk.Next"/>.</param>
    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine)
    {
        if (_over) return null;
        (_home, _at, _t) = (_home ?? Flat.Of(at), at, _t + seconds);
        _goes.Begins(yaw);
        if (_hurtBy is { } by) Angered(by);
        var foe = Finds(at, players);
        Holds(seconds, players);
        switch (Does)
        {
            case Duel.Lies:
                // Whoever it has won against has to go away first.
                if (_sated && !Somebody(at, players)) _sated = false;
                else if (!_sated && foe is { } comes && (_angry || Far(at, comes) <= life.WakesWithin)) Now(Duel.GetsUp);
                return _goes.Still(life.Lies);
            case Duel.GetsUp:
                if (_t >= life.GetsUp.Seconds) Now(Duel.Threatens);
                return _goes.Still(life.GetsUp);
            case Duel.Threatens:
                return Threatens(seconds, at, foe);
            case Duel.Closes:
                return Closes(seconds, at, foe, fine);
            case Duel.Claws:
                if (Lands(life.Claws)) Hits(at, yaw, players, life.Claws);
                if (_t >= _claws.Seconds) Ends();
                return _goes.Still(_claws);
            case Duel.Draws:
                return Draws(seconds, at, foe, players);
            case Duel.Stings:
                return Stings(at, yaw, players);
            case Duel.Stuck:
                if (_t >= life.Sticks - (life.Misses.Seconds - life.Sting.At))
                {
                    // One that has just struck them for the last time has won, and goes on to say so.
                    if (Keeps != 0 && ++_unused >= Unused && Landed < life.Wins)
                    {
                        _passed.Add(Keeps);
                        Frees();
                    }
                    Now(Duel.TearsLoose);
                }
                return _goes.Still(life.Stuck);
            case Duel.TearsLoose:
                if (_t >= life.TearsLoose.Seconds) Ends();
                return _goes.Still(life.TearsLoose);
            case Duel.GoesHome:
                return GoesHome(seconds, at, foe, fine);
            default:
                if (_t >= life.LiesDown.Seconds) Now(Duel.Lies);
                return _goes.Still(life.LiesDown);
        }
    }

    private void Now(Duel next)
    {
        (Does, _t, _landed, _there) = (next, 0, false, false);
        if (next != Duel.GoesHome) return;
        Frees();
        _passed.Clear();
    }

    // ------------------------------------------------------------------------------------------------------------- whom

    private static double Far(WorldPosition at, in WildVisitor who) => Flat.Of(at).To(Flat.Of(who.At));

    /// <summary>Whether it could strike at them somewhere: they are on foot, about as high as it is, and not too far from its spot.</summary>
    private bool Reaches(in WildVisitor who, WorldPosition at) =>
        who is { Up: true, Away: false } && Math.Abs(who.At.Y - at.Y) <= life.Over && Home.To(Flat.Of(who.At)) <= life.Leash + life.Reach;

    /// <summary>The one it goes for: the one it went for already, unless somebody else is much nearer.</summary>
    private WildVisitor? Finds(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        WildVisitor? best = null;
        var least = double.MaxValue;
        _reached.Clear();
        foreach (var who in players)
        {
            if (!Reaches(who, at)) continue;
            _reached.Add(who.Id);
            var far = Far(at, who) - (who.Id == Foe ? Nearer : 0);
            if (far < least) (best, least) = (who, far);
        }
        // In the middle of a blow it doesn't change its mind.
        if (Does is not (Duel.Draws or Duel.Stings or Duel.Claws)) Foe = best?.Id ?? 0;
        return best;
    }

    /// <summary>Whether somebody is so near that it doesn't forget that it has won.</summary>
    private bool Somebody(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        foreach (var who in players)
            if (who.Up && Far(at, who) <= life.ForgetsBeyond)
                return true;
        return false;
    }

    private void Angered(uint by)
    {
        _hurtBy = null;
        // One that has won, and one that lies there, fights whoever strikes it.
        (Foe, _away) = (by, 0);
        if (_sated)
        {
            _sated = false;
            Forgets();
        }
        if (Does is Duel.Lies or Duel.LiesDown or Duel.GoesHome or Duel.GetsUp or Duel.Threatens) _angry = true;
        if (Does == Duel.GoesHome) Closes();
    }

    // ------------------------------------------------------------------------------------------------------------- up to them

    private WildStep Threatens(double seconds, WorldPosition at, WildVisitor? foe)
    {
        if (_t >= life.Threatens)
        {
            if (foe is { } stays && (_angry || Far(at, stays) <= life.LetsGoBeyond)) Closes();
            else Now(Duel.GoesHome);
        }
        return foe is { } who ? _goes.Turned(seconds, at, Flat.Of(who.At), life.Alert) : _goes.Still(life.Alert);
    }

    /// <summary>The fight begins, or goes on.</summary>
    private void Closes()
    {
        if (Does is Duel.Threatens or Duel.GoesHome) Counts();
        _angry = false;
        (_away, _pause, _backs, _edge, _edgeIn) = (0, mind.Dice.Between(life.Pauses.Least, life.Pauses.Most), 0, Probe.Later, 0);
        Now(Duel.Closes);
    }

    /// <summary>It counts its blows anew: so many with its claws until the next one with its sting.</summary>
    private void Counts() => (_untilSting, _wentBack) = (mind.Dice.Whole(life.Between.Least, life.Between.Most), false);

    /// <summary>A blow is over.</summary>
    private void Ends()
    {
        if (Landed >= life.Wins)
        {
            // Whoever it has won against, though it may be after somebody else by now.
            var lost = Keeps != 0 ? _keeper : _foe;
            if (!lost.IsNone) host.Tells(lost, StableReply.No("duel/won"));
            _sated = true;
            Forgets();
            Now(Duel.GoesHome);
        }
        else Closes();
    }

    private WildStep Closes(double seconds, WorldPosition at, WildVisitor? foe, bool fine)
    {
        var here = Flat.Of(at);
        _pause -= seconds;
        if (foe is not { } who)
        {
            if ((_away += seconds) >= life.LosesAfter) Now(Duel.GoesHome);
            return _goes.Still(life.Stands);
        }
        (_away, _foe) = (0, who.Entity);
        var them = Flat.Of(who.At);
        if (_backs > 0)
        {
            // Away from an edge, towards its spot, as far as there is a way.
            var back = _goes.Walks(seconds, at, Home, WildPace.Walk, fine);
            if ((_backs -= seconds) <= 0 || _goes.Lost) (_backs, _edgeIn) = (0, 0);
            return back;
        }
        var (far, off) = (here.To(them), Handling.Off(here.Toward(them), _goes.Yaw));
        var stings = _untilSting <= 0;
        if (stings && Edges(seconds, at) == Probe.Yes)
        {
            if (!_wentBack && here.To(Home) > AtHome * 2) (_backs, _wentBack) = (BacksFor, true);
            else
            {
                // At home, or with an edge where it went back to as well, it has its claws, and tries again after them.
                Counts();
                (_untilSting, stings) = (Math.Max(1, _untilSting), false);
            }
        }
        var (reach, aims) = stings ? (life.StingReach, life.StingAims) : (life.Reach, life.Aims);
        if (_pause <= 0 && far <= reach && Math.Abs(off) <= aims && Pace <= mind.Mount.Reins.Walk + Slow && (!stings || _edge == Probe.No))
        {
            _goes.Rests();
            return stings ? Draws(who) : Claws(off);
        }
        // A walk doesn't set off for the last bit of a way: from there it turns to them, or it would stand beside them and look past them.
        if (far > Math.Max(reach * (_pause > 0 ? 1 : Stops), reach * Stops + WildNumbers.ArrivedWithin) && Home.To(here.Along(here.Toward(them), 1)) <= life.Leash)
            return _goes.Walks(seconds, at, them.Along(them.Toward(here), Math.Min(far, reach * Stops)), far > life.RunsBeyond ? WildPace.Gallop : WildPace.Walk, fine);
        return _goes.Faces(seconds, at, them, fine, _pause > 0 ? WildNumbers.LooksAside : aims);
    }

    /// <summary>Whether there is a drop near it: looked at only now and then.</summary>
    private Probe Edges(double seconds, WorldPosition at)
    {
        if ((_edgeIn -= seconds) > 0) return _edge;
        _edge = PlayGround.Edge(host, at, life.Edge, life.Drop);
        _unsure = _edge == Probe.Later ? _unsure + seconds : 0;
        if (_unsure >= PlayGround.Waits) (_edge, _unsure) = (Probe.Yes, 0);
        _edgeIn = _edge == Probe.Later ? 0 : Looks;
        return _edge;
    }

    private WildStep GoesHome(double seconds, WorldPosition at, WildVisitor? foe, bool fine)
    {
        var here = Flat.Of(at);
        if (!_sated && foe is { } who && Far(at, who) <= life.WakesWithin && Home.To(Flat.Of(who.At)) <= life.Leash)
        {
            Closes();
            return _goes.Faces(seconds, at, Flat.Of(who.At), fine);
        }
        if (!_there)
        {
            var step = _goes.Walks(seconds, at, Home, WildPace.Walk, fine);
            // Where it can't get home it lies down where it is.
            _there = _goes.Lost || here.To(Home) <= AtHome;
            return step;
        }
        // It comes to a stand first.
        var stands = _goes.Faces(seconds, at, here.Along(_goes.Yaw, 5), fine);
        if (_goes.Busy) return stands;
        _told = false;
        Forgets();
        Now(Duel.LiesDown);
        return _goes.Still(life.LiesDown);
    }

    // ------------------------------------------------------------------------------------------------------------- its blows

    /// <summary>Metres to its right and ahead of it.</summary>
    private static (double Right, double Ahead) From(Flat at, double yaw, Flat who)
    {
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        var (x, z) = (who.X - at.X, who.Z - at.Z);
        return (x * cos - z * sin, x * sin + z * cos);
    }

    private WildStep Claws(double off)
    {
        _untilSting--;
        _claws = Math.Abs(off) <= life.AimsBoth ? life.BothClaws : off < 0 ? life.ClawLeft : life.ClawRight;
        Now(Duel.Claws);
        return _goes.Still(_claws);
    }

    /// <summary>True once: the blow of this clip lands in this step.</summary>
    private bool Lands(in DuelBlow blow) => !_landed && _t >= blow.At && (_landed = true);

    /// <summary>Whoever stands where it strikes and isn't just rolling away.</summary>
    private int Hits(WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, in DuelBlow blow)
    {
        var count = 0;
        foreach (var who in players)
            if (IsUnder(at, yaw, who, Flat.Of(who.At), blow)) count += Hits(who, blow.Harm);
        // One blow, however many it hits.
        if (count > 0) _blows++;
        return count;
    }

    private int Hits(in WildVisitor who, double harm)
    {
        _hits[who.Id] = _hits.GetValueOrDefault(who.Id) + 1;
        host.Hushes(who.Entity, life.FallsFree);
        host.Strikes(who.Entity, harm, life.Leaves);
        return 1;
    }

    private bool IsUnder(WorldPosition at, double yaw, in WildVisitor who, Flat where, in DuelBlow blow)
    {
        if (!Stands(who, at)) return false;
        var (right, ahead) = From(Flat.Of(at), yaw, where);
        var past = ahead - Math.Clamp(ahead, blow.From, blow.To);
        return right * right + past * past <= blow.Within * blow.Within;
    }

    private bool Stands(in WildVisitor who, WorldPosition at) => who is { Up: true, Away: false, Dodges: false } && Math.Abs(who.At.Y - at.Y) <= life.Over;

    // ------------------------------------------------------------------------------------------------------------- its sting

    private WildStep Draws(in WildVisitor who)
    {
        Counts();
        _aimed = (who.Id, who.Entity);
        (_wereAt, _missed, _signed) = (-1, false, false);
        _were.Clear();
        Now(Duel.Draws);
        return _goes.Still(life.Draws ?? life.Stands);
    }

    private WildStep Draws(double seconds, WorldPosition at, WildVisitor? foe, IReadOnlyList<WildVisitor> players)
    {
        var lasts = life.Draws?.Seconds ?? 0;
        if (!_signed && _t >= Math.Min(life.Signs, lasts))
        {
            _signed = true;
            host.Says(Call.Stings);
        }
        if (_wereAt < 0 && _t >= lasts - Watches)
        {
            _wereAt = _t;
            foreach (var who in players) _were[who.Id] = Flat.Of(who.At);
        }
        if (_t >= lasts)
        {
            // Now its tail comes over: whether it hits is seen from here on, so it goes by where they will be.
            _missed = !Meets(at, players);
            if (_missed && Keeps == 0 && _reached.Contains(_aimed.Id) && !_passed.Contains(_aimed.Id)) Belongs(_aimed.Id, _aimed.Entity);
            Now(Duel.Stings);
            return _goes.Still(_missed ? life.Misses : life.Strikes);
        }
        var act = life.Draws ?? life.Stands;
        if (_t > life.Follows || foe is not { } one) return _goes.Still(act);
        _aimed = (one.Id, one.Entity);
        return _goes.Turned(seconds, at, Flat.Of(one.At), act);
    }

    /// <summary>Whether somebody will be where its sting comes down, if they go on as they go now.</summary>
    private bool Meets(WorldPosition at, IReadOnlyList<WildVisitor> players)
    {
        foreach (var who in players)
        {
            var (now, on) = (Flat.Of(who.At), 0.0);
            if (_were.TryGetValue(who.Id, out var was) && _t - _wereAt > 0.05) on = life.Sting.At / (_t - _wereAt);
            else was = now;
            if (IsUnder(at, _goes.Yaw, who, new(now.X + (now.X - was.X) * on, now.Z + (now.Z - was.Z) * on), life.Sting)) return true;
        }
        return false;
    }

    private WildStep Stings(WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players)
    {
        var act = _missed ? life.Misses : life.Strikes;
        if (Lands(life.Sting))
        {
            var hit = _missed ? HitsBeside(at, yaw, players) : Hits(at, yaw, players, life.Sting);
            // They got away in the last moment: the next one is its sting again.
            if (!_missed && hit == 0) _untilSting = 0;
        }
        if (_t >= act.Seconds)
        {
            if (_missed)
            {
                // Its next blow with the sting comes after some with its claws again.
                Now(Duel.Stuck);
                // Once in a fight: from then on they know where to look for the prompt.
                if (!_told)
                    foreach (var who in players)
                        if (who.Id == (Keeps != 0 ? Keeps : _aimed.Id))
                        {
                            host.Tells(who.Entity, StableReply.Done("duel/sticks"));
                            _told = true;
                        }
            }
            else Ends();
        }
        return _goes.Still(act);
    }

    /// <summary>The one that misses comes down beside it: whoever has stepped there is hit.</summary>
    private int HitsBeside(WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players)
    {
        var count = 0;
        foreach (var who in players)
        {
            if (!Stands(who, at)) continue;
            var (right, ahead) = From(Flat.Of(at), yaw, Flat.Of(who.At));
            var (x, z) = (right - life.Lands.Right, ahead - life.Lands.Ahead);
            if (x * x + z * z <= life.LandsWithin * life.LandsWithin) count += Hits(who, life.Sting.Harm);
        }
        // One blow, however many it hits.
        if (count > 0) _blows++;
        return count;
    }
}
