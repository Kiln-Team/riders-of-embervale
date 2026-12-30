// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a dragon does on a visit.</summary>
internal enum DragonMood { Comes, Circles, Warns, Dives, Climbs, Leaves, Falls, Lies }

/// <summary>What everybody near hears or sees of it, besides its body.</summary>
internal enum DragonMoment
{
    Roars, TipsOver,
    /// <summary>The jet leaves its mouth.</summary>
    Breathes,
    /// <summary>The jet meets the ground (<see cref="DragonMind.Fire"/>).</summary>
    Burns,
    StopsBreathing, BreaksOff,
    /// <summary>Struck in the throat, on the ground: her fire is out at once, and she coughs (that is in her clip).</summary>
    Chokes,
    /// <summary>Its wings push down hardest.</summary>
    Beats,
    /// <summary>Beaten: its breast strikes the ground; then its hips, its tail and its wings; and it lies there and moves no more.</summary>
    HitsGround, Settles, LiesStill,
    /// <summary>The last call of one that is killed on the ground. In the air it comes with its fall.</summary>
    Calls,
}

/// <summary>How a visit ended.</summary>
internal enum DragonEnd
{
    Flew,
    /// <summary>It has lain on the ground long enough. What became of it when it was beaten is <see cref="DragonEnding"/>'s business.</summary>
    Beaten,
}

/// <summary>What a visit is for.</summary>
internal enum DragonVisit
{
    /// <summary>It came by itself: the dice decide.</summary>
    Drawn,
    /// <summary>Called for one of the shroud's creatures, and called for one player.</summary>
    Shroud, Player,
    /// <summary>Called to be looked at: it circles at a height and does nothing else.</summary>
    Look,
}

/// <param name="Who">The player it is called for.</param>
/// <param name="Height">How high it circles; 0: as high as always.</param>
internal readonly record struct DragonErrand(DragonVisit For, EntityId Who = default, double Height = 0);

/// <summary>Why it flew off.</summary>
internal enum DragonLeft { No, HadItsDives, FoundNobody, FoundNoWay, Alone, SwitchedOff, Wounded, SentAway, Free }

/// <summary>Why it roared at somebody and didn't burn them.</summary>
internal enum DragonGaveUp { No, NoGoodMoment, PreyWentOutOfReach, SomethingBetween, WayBlocked, NoWayDown, PlayerTooNear, Wounded }

/// <summary>What a dragon asks the world, in metres from where its visit began.</summary>
internal interface IDragonHost
{
    /// <summary>The shroud's creatures about a place.</summary>
    IReadOnlyList<DragonCreature> Creatures(Vector3 middle, double within);
    /// <summary>The height of the ground under a place in the air; null where nobody can tell now.</summary>
    float? Ground(Vector3 place);
    /// <summary>Nothing solid between two places. One ray. Null: nobody can tell in this step.</summary>
    bool? Clear(Vector3 from, Vector3 to);
}

/// <summary>What a dragon does in one step.</summary>
/// <param name="Began">The clip begins in this step.</param>
/// <param name="Turn">The graph's numbers, from -1 to 1.</param>
/// <param name="Looks">0: ahead, 1: down at the ground, for prey; -1: back at whoever sits on its neck.</param>
internal readonly record struct DragonStep(DragonOrder Order, DragonClip Clip, bool Began, double Turn, double Climb, double Looks, IReadOnlyList<DragonMoment> Moments, IReadOnlyList<DragonBurn> Burns)
{
    /// <summary>Seconds since its rider pressed a wrong key: its neck jerks. 0: it doesn't.</summary>
    internal double Jerks { get; init; }
    /// <summary>Hunters fight her, and have to see the ground they stand on: she stirs up little there (<see cref="WildMoments"/>).</summary>
    internal bool Fights { get; init; }

    /// <summary>The same number of the graph turns the head of a tamed one to where her rider looks, -1: far to the left, 1: far to the right (art/dragon/CLIPS.md). Whoever sits on her is 1 there, and
    /// 4 is the same picture, so that nothing between shows the jerk.</summary>
    internal static double Turned(double look) => 3 + Math.Clamp(look, -1, 1);
    /// <summary>And of the number "look" it is a part of its own that swings the tail of a ridden one: 3 to the left, 5 to the right.</summary>
    internal static double Tail(double swings) => 4 + Math.Clamp(swings, -1, 1);
}

/// <summary>
/// One visit of a dragon: it comes, circles, chooses, warns, dives with fire, climbs and flies off, or falls. Nothing here knows the game: where everybody is goes
/// in, how it flies, what it looks like and whom it burns come out. Called in every step of the server.
/// </summary>
internal sealed class DragonMind
{
    private readonly DragonBook _book;
    private readonly Func<DragonRules> _rules;
    private readonly IDragonHost _host;
    private readonly DragonWay _way;
    private readonly DragonLooks _looks = new();
    /// <summary>Players it has breathed fire at on this visit, and what each player has taken of its health.</summary>
    private readonly HashSet<EntityId> _had = [];
    private readonly Dictionary<EntityId, double> _hurt = [];
    private readonly int _mostDives, _mostRounds;
    private readonly bool _hunts, _onlyLooks;
    private readonly DragonErrand _errand;

    private double _in, _left, _thinks, _alone, _beats, _asks, _down, _sawAt;
    /// <summary>Seconds since it roared at this prey; below 0 it hasn't yet.</summary>
    private double _roared;
    private int _dives, _rounds, _tries;
    /// <summary>In so many steps more it may look at the ground it crashes on.</summary>
    private int _looksDown;
    /// <summary>Which of <see cref="DragonNumbers.Passes"/> it looks for now, how often it has corrected its aim for this way down, and to where; and how the ground rises about its prey.</summary>
    private int _pass, _corrects;
    private Vector3 _before;
    private Vector2 _rises;
    private DragonTarget _prey;
    /// <summary>Those to whom no way down led. It doesn't go for them again on this visit.</summary>
    private readonly HashSet<EntityId> _noWay = [];
    private DragonDive _dive;
    /// <summary>Where its prey was when the land about it was looked at.</summary>
    private Vector3 _looked;
    /// <summary>Seconds until the first flame meets the ground.</summary>
    private double _flameIn;
    private bool _settled, _settling, _brokeOff, _looksForPrey, _sent;
    /// <summary>Whose way low over the ground has been seen to be free: 1 the one wing's, 2 the other's, 4 its body's.</summary>
    private const int AllOfIt = 7;
    /// <summary>Metres either end of a checked ray may shift before it is looked at again.</summary>
    private const float WayMove = 0.1f;
    private int _waySeen;
    /// <summary>Where each bit of <see cref="_waySeen"/> was seen to be free.</summary>
    private readonly (Vector3 Start, Vector3 End)[] _wayRays = new (Vector3, Vector3)[3];
    /// <summary>The jet leaves its mouth now; it has done so on this dive; and it has met the ground.</summary>
    private bool _breathes, _breathed, _burnt, _swept;
    /// <summary>It shuts its wings on this dive.</summary>
    private bool _shut;
    /// <summary>Its mouth opens on this dive, and doesn't shut again because its prey ran on a little.</summary>
    private bool _opens;
    /// <summary>A clip it plays once as soon as it can, and the one it comes out of this dive with.</summary>
    private DragonClip? _once, _pull;
    /// <summary>How it was killed on the ground, when whoever had it knows better than to have it lie there dead at once.</summary>
    private DragonDeath? _dies;
    /// <summary>And where it lay then. Null: not known yet.</summary>
    private Vector3? _lay;
    private Quaternion _attitude = Quaternion.Identity;
    /// <summary>The middle of the players it flies for: from there all of it has to be seen.</summary>
    private Vector3 _eyes;

    internal DragonMind(DragonBook book, Func<DragonRules> rules, IDragonHost host, double health, ulong seed, DragonErrand errand = default)
    {
        (_book, _rules, _host, Health, _errand) = (book, rules, host, health, errand);
        _way = new(errand.Height > 0 ? errand.Height : DragonNumbers.Height, DragonNumbers.Radius);
        var dice = new WildDice(seed);
        _hunts = dice.Share() < DragonNumbers.HuntsPlayers;
        _onlyLooks = !_hunts && dice.Share() < DragonNumbers.OnlyLooks;
        _mostDives = dice.Whole(1, DragonNumbers.MostDives);
        _mostRounds = dice.Whole(1, DragonNumbers.MostRounds);
        if (errand.For != DragonVisit.Drawn)
        {
            (_hunts, _onlyLooks) = (errand.For == DragonVisit.Player, errand.For == DragonVisit.Look);
            // Nobody gets a second dive on one visit. And one that was called waits for its prey as long as it can.
            if (_hunts) _mostDives = 1;
            _mostRounds = DragonNumbers.MostRounds;
        }
        _once = DragonClips.Roar;
    }

    internal DragonMood Mood { get; private set; } = DragonMood.Comes;
    internal DragonLeft Left { get; private set; }
    /// <summary>Why the last dive, or the wait for it, came to nothing.</summary>
    internal DragonGaveUp GaveUp { get; private set; }
    /// <summary>While it warned: ways down that led over uneven ground, and ways with something beside them.</summary>
    internal (int Uneven, int Blocked) Refused { get; private set; }
    /// <summary>The best it could still have flown when its prey was no longer where its fire comes down; null when nothing led there in sight.</summary>
    internal DragonDive? Lost { get; private set; }
    /// <summary>Of its health, 0 to 1.</summary>
    internal double Health { get; private set; }
    internal Vector3 Middle => _way.Middle;
    internal Vector3 Eyes => _eyes;
    internal double Yaw => _way.Yaw;
    /// <summary>The air below its feet when it had to pull up out of its last dive before that was over.</summary>
    internal float? PulledUpAt => _way.PulledUpAt;
    /// <summary>The ground that burns, or null.</summary>
    internal DragonFire? Fire { get; private set; }
    /// <summary>Null as long as it is there.</summary>
    internal DragonEnd? End { get; private set; }
    /// <summary>Who gave it the last hit, and everybody who took some of its health.</summary>
    internal EntityId BeatenBy { get; private set; }
    internal IReadOnlyCollection<EntityId> HurtBy => _hurt.Keys;
    /// <summary>What it goes for at the moment.</summary>
    internal DragonTarget? Prey => Mood is DragonMood.Warns or DragonMood.Dives ? _prey : null;
    /// <summary>Where its prey was when it last looked, also after the dive.</summary>
    internal Vector3? LastPrey => _prey.Entity.IsNone ? null : _prey.At;
    /// <summary>Where the fire will come down, once that is settled.</summary>
    internal DragonDive? Settled => Mood == DragonMood.Dives && _settled && !_brokeOff ? _dive : null;

    /// <summary>Where it comes into the world.</summary>
    /// <param name="fromYaw">Degrees: the side it comes from.</param>
    internal Vector3 Start(double fromYaw, IReadOnlyList<DragonVisitor> players) =>
        _way.Start((float)(ComesFrom(fromYaw, players) * Math.PI / 180), Edge, _errand.Height > 0 ? _errand.Height : DragonNumbers.ComesAt);

    /// <summary>It has to go. A dive it has begun it finishes.</summary>
    internal void Send() => _sent = true;

    /// <summary>Fire leaves its mouth.</summary>
    internal bool Breathes => _breathes;

    /// <summary>Somebody else flew it until now (<see cref="DragonLoan"/>). It has had enough of players, and flies off from where it is and as it flies.</summary>
    internal void Free(Vector3 at, float? overGround, Vector3 velocity, Quaternion attitude, double health)
    {
        (Health, Fire, _once, _breathes, _attitude) = (health, null, null, false, attitude);
        _way.Middle = at with { Y = overGround is { } over ? at.Y - over : Middle.Y };
        _eyes = _way.Middle;
        _way.Takes(velocity, attitude);
        Leave(DragonLeft.Free);
    }

    /// <summary>Somebody hurt it while it was in somebody else's hands.</summary>
    internal void Remembers(EntityId who, double share)
    {
        if (!who.IsNone && share > 0) _hurt[who] = _hurt.GetValueOrDefault(who) + share;
    }

    /// <summary>Whoever had it has killed it, or let others do that. It lies there from now on; in the air it falls.</summary>
    /// <param name="how">On the ground. Null: it is dead at once.</param>
    /// <param name="at">Where it lies now. Null: where it is in its next step.</param>
    internal void Dies(float? overGround, Vector3 velocity, Quaternion attitude, IReadOnlyCollection<EntityId> by, DragonDeath? how = null, Vector3? at = null)
    {
        foreach (var who in by)
            if (!who.IsNone) _hurt.TryAdd(who, 0);
        (BeatenBy, Fire, _once, _breathes, _attitude) = (by.FirstOrDefault(), null, null, false, attitude);
        _way.Takes(velocity, attitude);
        if (overGround > DragonNumbers.LiesWithin)
        {
            _way.Drop();
            Go(DragonMood.Falls);
            return;
        }
        _way.Lie();
        Go(DragonMood.Lies);
        (_dies, _lay) = (how, at);
        if (how is { From: > 0 }) _looks.GoesOn(how.Clip, _in = how.From);
        if (how is not null) return;
        _looks.Lie();
        // It strikes no ground.
        _in = _way.Crashes.Clip.Seconds;
    }

    /// <summary>The side nearest to the one asked for on which nobody looks; that one itself when somebody looks everywhere.</summary>
    internal static double ComesFrom(double yaw, IReadOnlyList<DragonVisitor> players)
    {
        for (var off = 0; off <= 180; off += 15)
            foreach (var side in new[] { yaw + off, yaw - off })
                if (!IsSeen(Place(side), players)) return side;
        return yaw;

        static Vector3 Place(double side) => new Flat(0, 0).Along(side, Edge) is var at ? new((float)at.X, (float)DragonNumbers.ComesAt, (float)at.Z) : default;
    }

    /// <summary>Where it comes into the world, along the ground: it needs a few metres more to turn in.</summary>
    private const double Edge = DragonNumbers.Sight - 4;

    /// <summary>Whether somebody who is near enough looks there.</summary>
    private static bool IsSeen(Vector3 at, IReadOnlyList<DragonVisitor> players)
    {
        foreach (var player in players)
        {
            var way = at - player.At;
            if (DragonPrey.Flat(way) <= DragonNumbers.SeenWithin && Vector3.Dot(Vector3.Normalize(way), Vector3.Normalize(player.Looks)) > Math.Cos(DragonNumbers.Looks * Math.PI / 180)) return true;
        }
        return false;
    }

    /// <summary>Somebody hits it.</summary>
    /// <param name="share">Of its full health.</param>
    /// <param name="left">What the game says it has left as this hit comes, when known. In a step after another hit that is less than <see cref="Step"/> was told: the game takes a hit a step late.</param>
    /// <returns>What of that may reach it: never the last of its health, for in the air it doesn't die.</returns>
    internal double Hurt(EntityId who, double share, double? left = null)
    {
        if (Mood is DragonMood.Falls or DragonMood.Lies || share <= 0) return 0;
        if (left is { } now) Health = Math.Min(Health, now);
        var takes = Math.Clamp(Health - DragonNumbers.HeldAt, 0, share);
        Health -= takes;
        if (!who.IsNone) _hurt[who] = _hurt.GetValueOrDefault(who) + takes;
        if (takes >= DragonNumbers.HeavyHit && Mood is DragonMood.Circles or DragonMood.Leaves) _once ??= DragonClips.Hit;
        if (takes < share && _rules().CanBeBeaten)
        {
            BeatenBy = who;
            _way.Drop();
            Go(DragonMood.Falls);
        }
        return takes;
    }

    /// <param name="at">The point it turns about (<see cref="DragonNumbers.Turns"/>).</param>
    /// <param name="overGround">Metres of air below its feet, when known.</param>
    /// <param name="health">What the game says it has left, 0 to 1.</param>
    internal DragonStep Step(double seconds, Vector3 at, float? overGround, double health, IReadOnlyList<DragonVisitor> players)
    {
        seconds = Math.Min(seconds, DragonNumbers.MovesMost);
        List<DragonMoment> moments = [];
        IReadOnlyList<DragonBurn> burns = [];
        // One that is beaten has none of its own any more, whatever the game says about its body.
        if (Mood is not (DragonMood.Falls or DragonMood.Lies)) Health = health;
        var before = _in;
        _in += seconds;
        _asks -= seconds;
        if (_roared >= 0) _roared += seconds;
        Follow(seconds, players);

        if (Mood is DragonMood.Comes or DragonMood.Circles or DragonMood.Warns or DragonMood.Climbs && MustLeave() is not DragonLeft.No and var why) Leave(why);
        switch (Mood)
        {
            case DragonMood.Comes when at.Y <= Middle.Y + _way.Height + 10:
                Circle(DragonNumbers.Round);
                break;
            case DragonMood.Circles when _errand.For != DragonVisit.Look && (_left -= seconds) <= 0:
                LookAbout(players);
                break;
            case DragonMood.Warns:
                Warn(seconds, at, players, moments);
                break;
            case DragonMood.Dives:
                Dive(seconds, at, players, moments);
                break;
            case DragonMood.Leaves when _in > DragonNumbers.LeavesMost || at.Y >= Middle.Y + Math.Max(DragonNumbers.ComesAt, _way.Height) && !IsSeen(at, players):
                End ??= DragonEnd.Flew;
                break;
            case DragonMood.Falls when _in > DragonNumbers.FallsMost:
                _way.Land();
                break;
            case DragonMood.Lies when _dies is { } dies:
                bool Now(double when) => before < when && _in >= when;
                if (Now(dies.Calls)) moments.Add(DragonMoment.Calls);
                foreach (var when in dies.Strikes)
                    if (Now(when)) moments.Add(DragonMoment.Settles);
                if (Now(dies.Clip.Seconds)) moments.Add(DragonMoment.LiesStill);
                if (_in >= dies.Clip.Seconds + DragonNumbers.LiesFor) End ??= DragonEnd.Beaten;
                break;
            case DragonMood.Lies:
                foreach (var part in s_strikes)
                    if (_way.Strikes(part) is var when && before < when && _in >= when) moments.Add(part == s_strikes[0] ? DragonMoment.HitsGround : DragonMoment.Settles);
                if (_in >= _way.Crashes.Clip.Seconds + DragonNumbers.LiesFor) End ??= DragonEnd.Beaten;
                break;
        }

        if (Fire is { } fire)
        {
            burns = fire.Step(seconds, players, _host.Creatures(Middle, Around), place => !_host.Clear(MouthOf(at), place + Vector3.UnitY));     // not known stays not known
            if (fire.Out) Fire = null;
        }

        var was = _way.Part;
        var order = _dies is null ? _way.Step((float)seconds, at, overGround) : Rests(at);
        _attitude = order.Attitude;
        switch (Mood, _way.Part)
        {
            case (DragonMood.Dives, DragonPart.Climb):
                Go(DragonMood.Climbs);
                break;
            // It can break off as high as it circles.
            case (DragonMood.Climbs or DragonMood.Dives, DragonPart.Circle):
                Circle(DragonNumbers.LooksAgain);
                break;
            case (DragonMood.Falls, DragonPart.Crash):
                Go(DragonMood.Lies);
                break;
            case (DragonMood.Lies, DragonPart.Lie) when was != DragonPart.Lie && _dies is null:
                moments.Add(DragonMoment.LiesStill);
                break;
        }

        // Before anything of it strikes. One that was killed where it stood doesn't slide.
        if (Mood == DragonMood.Lies && _dies is null && _looksDown > 0)
        {
            _looksDown--;
            var crash = _way.Crashes;
            if (Slope(at + _way.Struck * (_in < crash.Clip.Seconds ? crash.Looks : 0), crash.Looks) is { } rises)
            {
                _way.Meets(rises);
                _looksDown = 0;
            }
        }

        var began = _looks.Step(seconds, _once ?? Wants(seconds, at));
        if (began && _looks.Clip == _once)
        {
            _once = null;
            if (_looks.Clip == DragonClips.Roar)
            {
                _roared = 0;
                moments.Add(DragonMoment.Roars);
            }
        }
        // What is beaten beats its wings no more and looks for nobody.
        var beaten = Mood is DragonMood.Falls or DragonMood.Lies;
        if (beaten || (_swept || Mood != DragonMood.Dives) && !_looks.Flames) StopBreathing(moments);
        if (_looks.Pushes && !beaten) moments.Add(DragonMoment.Beats);
        _down = beaten ? 0 : Math.Clamp(_down + (Mood == DragonMood.Circles ? seconds : -seconds) / DragonClips.LooksIn, 0, 1);
        // On the ground the graph's numbers say how that lies, no longer how it flies.
        var (turn, climb) = Mood == DragonMood.Lies ? (_way.Ground.X, _way.Ground.Y) : (order.Bank / DragonClips.FullTurn, order.Pitch / DragonClips.FullClimb);
        return new(order, _looks.Clip, began, Math.Clamp(turn, -1, 1), Math.Clamp(climb, -1, 1), _down, moments, burns);
    }

    /// <summary>For the very step in which it dies where it lay: without an order the game begins to set it upright, and whoever kills it may be tied to it.</summary>
    internal DragonOrder? Stays => _dies is not null && _lay is { } at ? Rests(at) : null;

    /// <summary>It stays where it lay, and as it lay there: along a slope too. Whatever moved it a little, as when somebody got off it, is made good slowly.</summary>
    private DragonOrder Rests(Vector3 at)
    {
        _lay ??= at;
        var off = _lay.Value - at;
        return new(off.Length() > 1 ? Vector3.Normalize(off) : off, _attitude, 0, 0) { Rests = true };
    }

    /// <summary>What of it strikes the ground: the big blow first.</summary>
    private static readonly string[] s_strikes = ["breast", "hips", "tail", "wings"];

    private const double Around = DragonNumbers.PreyWithin + 40;

    /// <summary>The middle goes where most of the players are.</summary>
    private void Follow(double seconds, IReadOnlyList<DragonVisitor> players)
    {
        List<DragonVisitor>? group = null;
        var near = players.Where(p => DragonPrey.Flat(p.At - Middle) <= DragonNumbers.DrawsWithin).OrderBy(p => DragonPrey.Flat(p.At - Middle)).ToList();
        // Whoever is at home doesn't keep it here.
        _alone = near.Exists(p => (!p.AtBase || _errand.For == DragonVisit.Look) && DragonPrey.Flat(p.At - Middle) <= DragonNumbers.Together) ? 0 : _alone + seconds;
        foreach (var one in near)
        {
            var with = near.FindAll(p => DragonPrey.Flat(p.At - one.At) <= DragonNumbers.Together);
            if (with.Count > (group?.Count ?? 0)) group = with;
        }
        if (group is null) return;
        _eyes = group.Aggregate(Vector3.Zero, (sum, p) => sum + p.At) / group.Count;
        var way = (Mood is DragonMood.Warns or DragonMood.Dives ? Beside(_eyes) : _eyes) - Middle;
        var most = (float)(DragonNumbers.Follows * seconds);
        _way.Middle += way.Length() <= most ? way : Vector3.Normalize(way) * most;
    }

    /// <summary>The same place, or one a little beside its prey when that stands there.</summary>
    private Vector3 Beside(Vector3 place)
    {
        var off = (place - _prey.At) with { Y = 0 };
        if (off.Length() >= DragonNumbers.Beside) return place;
        // On a hillside it has to dive along the slope, for up or down it the ground is in its way: so the middle lies above its prey or below it, whichever is nearer.
        if (_rises.Length() > DragonNumbers.SlopeTurns)
        {
            var up = Vector3.Normalize(new Vector3(_rises.X, 0, _rises.Y));
            off = Vector3.Dot(Middle - _prey.At, up) < 0 ? -up : up;
        }
        if (off.Length() < 1) off = (Middle - _prey.At) with { Y = 0 };
        if (off.Length() < 1) off = Vector3.UnitX;
        return (_prey.At + Vector3.Normalize(off) * (float)DragonNumbers.Beside) with { Y = place.Y };
    }

    /// <summary>Why it has to leave now. One that was called comes and stays with the setting off too.</summary>
    private DragonLeft MustLeave() =>
        Health < DragonNumbers.FleesBelow ? DragonLeft.Wounded
        : _sent ? DragonLeft.SentAway
        : _alone >= DragonNumbers.AloneFor ? DragonLeft.Alone
        : _errand.For == DragonVisit.Drawn && _rules().Amount == WildDragonsAmount.Off ? DragonLeft.SwitchedOff
        : DragonLeft.No;

    private void Leave(DragonLeft why)
    {
        Left = why;
        _way.Leave(why == DragonLeft.Wounded || why == DragonLeft.Free && Health < DragonNumbers.FleesBelow ? DragonNumbers.FleesAt : DragonNumbers.LeavesAt);
        Go(DragonMood.Leaves);
    }

    /// <summary>A round is over: it goes for somebody, flies another one, or leaves.</summary>
    private void LookAbout(IReadOnlyList<DragonVisitor> players)
    {
        if (_dives < _mostDives && _rounds < _mostRounds && _noWay.Count <= DragonNumbers.TriesAnother && Choose(players) is { } prey)
        {
            _prey = prey;
            // It has roared for one it found no way to. For a creature of the shroud it doesn't roar again; to a player its roar is the warning, so they always hear it.
            var warned = _noWay.Count > 0 && prey.Character is null;
            (_roared, _thinks, _once, GaveUp, Refused) = (warned ? DragonNumbers.WarnsForFire : -1, 0, warned ? null : DragonClips.Roar, DragonGaveUp.No, default);
            Go(DragonMood.Warns);
        }
        else if (_dives >= _mostDives) Leave(DragonLeft.HadItsDives);
        // The land lets it come down on nobody here: it doesn't hang about.
        else if (_noWay.Count > 0) Leave(_dives > 0 ? DragonLeft.HadItsDives : DragonLeft.FoundNoWay);
        else if (++_rounds >= _mostRounds) Leave(_dives > 0 ? DragonLeft.HadItsDives : DragonLeft.FoundNobody);  // rounds without a dive
        else _left = DragonNumbers.Round;
    }

    private DragonTarget? Choose(IReadOnlyList<DragonVisitor> players)
    {
        var rules = _rules();
        var angry = Health < DragonNumbers.AngryBelow && _hurt.Count > 0;
        var called = !angry && _errand.For == DragonVisit.Player;
        if ((angry || called || _hunts && rules.Hunt == DragonsHuntPlayers.Yes)
            && DragonPrey.Among([.. players.Where(p => !_noWay.Contains(p.Entity) && (!called || p.Entity == _errand.Who))], Middle, rules, _hurt, angry, _had, InPeace) is { } player) return player;
        return _onlyLooks || called ? null : DragonPrey.Among([.. _host.Creatures(Middle, DragonNumbers.PreyWithin).Where(c => !_noWay.Contains(c.Entity))], players, Middle);
    }

    /// <summary>One that was called for a player goes for them, whenever the last one did.</summary>
    private bool InPeace(string character) => _errand.For != DragonVisit.Player && _book.InPeace(character);

    /// <summary>Where its prey is now; null when it may not go for it any more.</summary>
    private DragonTarget? Still(IReadOnlyList<DragonVisitor> players)
    {
        if (_prey.Character is { } character)
        {
            foreach (var player in players)
                if (player.Entity == _prey.Entity)
                    return DragonPrey.May(player, _rules(), !_hurt.ContainsKey(player.Entity) && InPeace(character)) ? _prey with { At = player.At } : null;
            return null;
        }
        foreach (var creature in _host.Creatures(Middle, Around))
            if (creature.Entity == _prey.Entity) return DragonPrey.May(creature, players) ? _prey with { At = creature.At } : null;
        return null;
    }

    /// <summary>It has roared, and waits for the moment from which a dive leads there.</summary>
    private void Warn(double seconds, Vector3 at, IReadOnlyList<DragonVisitor> players, List<DragonMoment> moments)
    {
        if ((_thinks -= seconds) <= 0)
        {
            _thinks = DragonNumbers.ThinksEvery;
            var late = _in > DragonNumbers.WarnsMost;
            if (late || Still(players) is not { } prey)
            {
                GaveUp = late ? DragonGaveUp.NoGoodMoment : DragonGaveUp.PreyWentOutOfReach;
                if (late) _noWay.Add(_prey.Entity);
                // A round without a dive.
                _rounds++;
                Circle(DragonNumbers.LooksAgain);
                return;
            }
            _prey = prey;
            _rises = Rises(prey.At);
        }
        if (_roared < DragonNumbers.WarnsLeast) return;
        if (_asks > 0 || Moment(at) is not { } dive || _roared + dive.FlameAt < DragonNumbers.WarnsForFire) return;
        NextWay();
        // A hill beside its way: from another side of its circle there is none. What nobody could look at is looked at again on the way down.
        _waySeen = 0;
        var even = IsEven(dive) && ComesOver(dive, at);
        if (!even || !WayIsFree(dive, _prey.At.Y + dive.Pass.Low))
        {
            _asks = DragonNumbers.LandEvery;
            Refused = even ? Refused with { Blocked = Refused.Blocked + 1 } : Refused with { Uneven = Refused.Uneven + 1 };
            return;
        }
        _dives++;
        (_dive, _flameIn) = (dive, dive.FlameAt);
        (_settled, _settling, _brokeOff, _breathed, _burnt, _swept, _opens, _waySeen) = (false, false, false, false, false, false, false, 0);
        (_pull, _thinks, _sawAt) = (null, 0, 0);
        _looked = _prey.At;
        _shut = DragonClips.Shuts(dive.Falls, at.Y - _prey.At.Y - dive.Pass.Low);
        _way.Dive(_prey.At, dive.Falls, dive.Curve, dive.Pass.Low, dive.Before);
        Go(DragonMood.Dives);
        moments.Add(DragonMoment.TipsOver);
    }

    /// <summary>A dive that leads to its prey from here. A few ways down in each step, all of them several times a second: enough to miss no moment.</summary>
    private DragonDive? Moment(Vector3 at)
    {
        for (var i = 0; i < DragonNumbers.LooksPerStep; i++)
        {
            var (falls, curve) = (DragonNumbers.Falls[_tries % DragonNumbers.Falls.Length], DragonNumbers.Curves[_tries / DragonNumbers.Falls.Length]);
            var dive = DragonAim.Look(_way, at, _prey.At, falls, curve, _eyes, DragonNumbers.Passes[_pass], _before, _rises);
            if (dive is { } good && good.Good(DragonNumbers.Sight)) return good;
            // Its fire would come down beside its prey or beyond it: once more, towards a place that lies so much to the other side.
            if (dive is { Misses: true, Shows: true } off && _corrects < DragonNumbers.Corrects)
            {
                _before += (_prey.At - off.Middle) with { Y = 0 };
                _corrects++;
            }
            else NextWay();
        }
        return null;
    }

    /// <summary>The next of all the ways down; and after the last one those that stay higher, once it has looked for the lowest long enough.</summary>
    private void NextWay()
    {
        (_before, _corrects) = (default, 0);
        if (++_tries < DragonNumbers.Falls.Length * DragonNumbers.Curves.Length) return;
        _tries = 0;
        _pass = (_pass + 1) % Math.Min(DragonNumbers.Passes.Length, 1 + (int)(_in / DragonNumbers.HigherAfter));
    }

    /// <summary>How the land rises about a place, for each metre in X and in Z. Level when nobody knows.</summary>
    private Vector2 Rises(Vector3 place)
    {
        var rises = Slope(place, DragonNumbers.SlopeWithin) ?? default;
        return rises.Length() > DragonNumbers.SteepMost ? Vector2.Normalize(rises) * DragonNumbers.SteepMost : rises;
    }

    /// <summary>The same out of four looks so far from the place; null when nobody knows.</summary>
    private Vector2? Slope(Vector3 place, float off)
    {
        if (High(off, 0) is not { } east || High(-off, 0) is not { } west || High(0, off) is not { } north || High(0, -off) is not { } south) return null;
        return new Vector2(east - west, north - south) / (2 * off);

        float? High(float x, float z) => _host.Ground(place + new Vector3(x, DragonNumbers.SlopeWithin, z));
    }

    /// <summary>Whether the ground that would burn is as even as its fire was reckoned for, and none of it, nor what comes after it, comes near its feet.</summary>
    private bool IsEven(in DragonDive dive)
    {
        var on = Vector3.Normalize((dive.To - dive.From) with { Y = 0 });
        for (var i = 0; i < DragonNumbers.GroundLooks + DragonNumbers.GroundBeyond; i++)
        {
            var beyond = i - DragonNumbers.GroundLooks + 1;
            var place = beyond > 0 ? dive.To + on * (float)(beyond * DragonNumbers.BeyondEvery) : Vector3.Lerp(dive.From, dive.To, i / (DragonNumbers.GroundLooks - 1f));
            if (_host.Ground(place with { Y = Math.Max(place.Y, _prey.At.Y) + dive.Pass.Low }) is not { } ground) return false;
            if (ground > _prey.At.Y + dive.Pass.Low - DragonNumbers.ClearBelow || beyond <= 0 && Math.Abs(ground - place.Y) > DragonNumbers.GroundUneven) return false;
        }
        return true;
    }

    /// <summary>Whether no hill lies before the ground that would burn: over one it would have to pull up early, and be out of sight after that.</summary>
    private bool ComesOver(in DragonDive dive, Vector3 at)
    {
        var nth = 0;
        foreach (var (there, right) in DragonAim.Before(_way, at, _prey.At, dive))
        {
            if (!Air(there, DragonNumbers.Turns.Y + DragonNumbers.AirBefore) || nth++ % 3 == 0 && (!Air(there + right, DragonNumbers.WingsBefore) || !Air(there - right, DragonNumbers.WingsBefore))) return false;
        }
        return true;

        // Seen from higher up: a hill may be higher than its way.
        bool Air(Vector3 place, float least) => _host.Ground(place + Vector3.UnitY * 40) is { } ground && place.Y - ground >= least;
    }

    private void Dive(double seconds, Vector3 at, IReadOnlyList<DragonVisitor> players, List<DragonMoment> moments)
    {
        _flameIn -= seconds;
        // The last flame is down, or would be.
        if (_flameIn + _dive.FlameUntil - _dive.FlameAt <= 0) _way.Free();
        if (_brokeOff) return;
        if (!_breathed)
        {
            var why = DragonGaveUp.No;
            if ((_thinks -= seconds) <= 0)
            {
                (_thinks, _looksForPrey) = (DragonNumbers.ThinksEvery, true);
                why = WhyNot(at, players);
            }
            if (why == DragonGaveUp.No && _looksForPrey && !StillSees(at)) why = DragonGaveUp.SomethingBetween;
            if (why == DragonGaveUp.No && _waySeen != AllOfIt && !WayIsFree(_dive, _way.Lowest)) why = DragonGaveUp.WayBlocked;
            if (why == DragonGaveUp.No && _settling)
            {
                if (_waySeen == AllOfIt) (_settled, _settling) = (true, false);
                else if (_flameIn - seconds < DragonNumbers.SettlesBefore) why = DragonGaveUp.WayBlocked;
            }
            if (why != DragonGaveUp.No)
            {
                (_brokeOff, GaveUp) = (true, why);
                // Shortly before the fire it is in the middle of its turn, and would come out of it far out of sight. Then it flies its dive to the end, as it was seen to go, only without fire.
                var off = _way.Copy();
                off.BreakOff(at);
                if (DragonAim.Away(off, at, _eyes) <= DragonNumbers.Sight) _way.BreakOff(at);
                moments.Add(DragonMoment.BreaksOff);
                return;
            }
        }
        if (!_settled) return;
        if (!_breathed && _flameIn <= DragonNumbers.FireFalls)
        {
            _breathes = _breathed = true;
            moments.Add(DragonMoment.Breathes);
            if (_prey.Character is { } character)
            {
                _had.Add(_prey.Entity);
                _book.Hunts(character);
            }
        }
        // The last flame that burns the ground leaves it as long before it meets it as the first did. It breathes on over their heads until its mouth closes.
        _swept = _breathed && _flameIn + _dive.FlameUntil - _dive.FlameAt <= DragonNumbers.FireFalls;
        if (_flameIn > 0 || _burnt) return;
        _burnt = true;
        // An older one is out by now: there are more seconds between two dives than grass burns for.
        Fire = new(_dive.From, _dive.To, _dive.FlameUntil - _dive.FlameAt, _rules());
        moments.Add(DragonMoment.Burns);
    }

    /// <summary>Whether it goes on with its dive, or why not. Until the place is settled it follows its prey.</summary>
    private DragonGaveUp WhyNot(Vector3 at, IReadOnlyList<DragonVisitor> players)
    {
        if (Health < DragonNumbers.FleesBelow) return DragonGaveUp.Wounded;
        if (Still(players) is not { } prey) return DragonGaveUp.PreyWentOutOfReach;
        _prey = prey;
        if (_settled || _settling) return DragonGaveUp.No;
        // One that runs may be out of its reach for a moment. What counts is where they are when the place is settled.
        if (DragonAim.Best(_way, at, prey.At, _dive, _eyes, DragonPrey.Flat(prey.At - _looked) < DragonNumbers.Stands) is { } dive)
        {
            (_dive, _flameIn) = (dive, dive.FlameAt);
            _way.Aim(prey.At, dive.Falls, dive.Curve);
            ForgetMovedWay(dive, _way.Lowest);
        }
        else dive = _dive with { Aside = double.MaxValue };
        if (_flameIn - DragonNumbers.ThinksEvery >= DragonNumbers.SettlesBefore) return DragonGaveUp.No;
        if (!dive.Holds)
        {
            Lost = dive.Aside < double.MaxValue ? dive : null;
            return DragonGaveUp.NoWayDown;
        }
        // Nobody else is burnt with one of the shroud's creatures.
        var fire = new DragonFire(dive.From, dive.To, 1, _rules());
        if (prey.Character is null && players.Any(p => fire.Along(p.At, DragonNumbers.FromPlayers - DragonNumbers.StripWide) is not null)) return DragonGaveUp.PlayerTooNear;
        _settling = true;
        return DragonGaveUp.No;
    }

    /// <summary>One look from its mouth to its prey. One that nobody could take is taken again in the next step: that is no wall, for a while.</summary>
    private bool StillSees(Vector3 at)
    {
        if (_host.Clear(MouthOf(at), _prey.At + Vector3.UnitY * 1.5f) is not { } free) return _in - _sawAt <= DragonNumbers.BlindMost;
        (_looksForPrey, _sawAt) = (false, _in);
        return free;
    }

    /// <summary>Forgets any of the three looks whose ray has shifted since it was seen to be free.</summary>
    private void ForgetMovedWay(in DragonDive dive, float low)
    {
        if (_waySeen == 0) return;
        var on = Vector3.Normalize((dive.To - dive.From) with { Y = 0 });
        for (var i = 0; i < 3; i++)
        {
            var side = 1 << i;
            if ((_waySeen & side) == 0) continue;
            var (start, end) = WayRay(dive, on, low, i);
            if (Vector3.DistanceSquared(start, _wayRays[i].Start) > WayMove * WayMove || Vector3.DistanceSquared(end, _wayRays[i].End) > WayMove * WayMove)
                _waySeen &= ~side;
        }
    }

    /// <summary>Three looks along its way low over the ground, one for each wing and one for its body, and each until somebody could take it. False: there is something.</summary>
    private bool WayIsFree(in DragonDive dive, float low)
    {
        var on = Vector3.Normalize((dive.To - dive.From) with { Y = 0 });
        for (var i = 0; i < 3; i++)
        {
            var side = 1 << i;
            if ((_waySeen & side) != 0) continue;
            var (start, end) = WayRay(dive, on, low, i);
            var free = _host.Clear(start, end);
            if (free == false) return false;
            if (free == true)
            {
                _waySeen |= side;
                _wayRays[i] = (start, end);
            }
        }
        return true;
    }

    private static (Vector3 Start, Vector3 End) WayRay(in DragonDive dive, Vector3 on, float low, int index)
    {
        var off = index switch { 0 => DragonNumbers.Wing, 1 => -DragonNumbers.Wing, _ => 0 };
        var aside = new Vector3(on.Z, 0, -on.X) * (float)off;
        Vector3 start = dive.From + aside, end = dive.To + on * 20 + aside;
        start.Y = end.Y = low;
        return (start, end);
    }

    private Vector3 MouthOf(Vector3 at) => at + Vector3.Transform(DragonNumbers.Mouth, _attitude);

    private void StopBreathing(List<DragonMoment> moments)
    {
        if (!_breathes) return;
        _breathes = false;
        moments.Add(DragonMoment.StopsBreathing);
    }

    private void Circle(double seconds)
    {
        _left = seconds;
        Go(DragonMood.Circles);
    }

    private void Go(DragonMood mood)
    {
        (Mood, _in) = (mood, 0);
        if (mood is DragonMood.Falls) (_once, Fire) = (null, null);
        if (mood is DragonMood.Lies) _looksDown = DragonNumbers.CrashLooks;
        // First the lowest again.
        if (mood is DragonMood.Warns) _pass = 0;
    }

    private DragonClip Wants(double seconds, Vector3 at)
    {
        switch (Mood)
        {
            case DragonMood.Dives:
                // Its mouth opens before the flame leaves it, and before it comes out of its fall.
                _opens |= _flameIn - Math.Max(DragonNumbers.FireFalls, _dive.FlameAt - _dive.PullsOutAt) <= DragonClips.DiveFireIn.Seconds;
                var fire = !_brokeOff && (_breathes || !_breathed && _opens);
                return _way.Part switch
                {
                    DragonPart.Tip => _shut ? DragonClips.PlungeIn : DragonClips.DiveIn,
                    DragonPart.PullOut => _pull ??= (_shut, _brokeOff) switch
                    {
                        (true, true) => DragonClips.PlungeOut,
                        (true, _) => DragonClips.PlungeOutFire,
                        (_, true) => DragonClips.PullOut,
                        _ => DragonClips.PullOutFire,
                    },
                    _ when _shut => fire ? DragonClips.PlungeFire : DragonClips.Plunge,
                    _ => fire ? DragonClips.DiveFire : DragonClips.Dive,
                };
            case DragonMood.Climbs:
                return DragonClips.Launch;
            case DragonMood.Leaves:
                return Health < DragonNumbers.FleesBelow ? DragonClips.Launch : DragonClips.Beat;
            case DragonMood.Falls:
                return _looks.Clip == DragonClips.FallIn || _looks.Clip == DragonClips.Fall ? DragonClips.Fall : DragonClips.FallIn;
            case DragonMood.Lies when _dies is { } dies:
                return _looks.Clip == dies.Clip || _looks.Clip == dies.Dead ? dies.Dead : dies.Clip;
            case DragonMood.Lies:
                return _looks.Clip == _way.Crashes.Clip || _looks.Clip == _way.Crashes.Dead ? _way.Crashes.Dead : _way.Crashes.Clip;
            case DragonMood.Circles:
                _beats = (_beats + seconds) % (DragonNumbers.Beats + DragonNumbers.Glides);
                return _beats < DragonNumbers.Beats || at.Y < Middle.Y + _way.Height - 8 ? DragonClips.Beat : DragonClips.Glide;
            default:
                return DragonClips.Glide;
        }
    }
}
