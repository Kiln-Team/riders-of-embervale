// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a wild horse does at the moment.</summary>
internal enum WildMood
{
    Grazing, Looking, Wandering,
    /// <summary>Somebody is there: its head is up.</summary>
    Watching,
    /// <summary>They are too near: it goes away from them at a walk.</summary>
    Leaving,
    Running,
    /// <summary>It has run, and looks back.</summary>
    Settling,
    /// <summary>It stands with somebody it begins to trust.</summary>
    Trusting,
    /// <summary>It isn't its own master: it eats, or somebody sits on it.</summary>
    Held,
}

internal enum WildPace
{
    Stand,
    /// <summary>A few steps on with the nose in the grass.</summary>
    Browse,
    Walk,
    /// <summary>After somebody, or a way off them.</summary>
    Trot,
    Canter, Gallop,
}

/// <summary>One horse's own part of the herd's mind.</summary>
internal sealed class WildMind(WildHorseDeal deal)
{
    internal WildHorseDeal Deal { get; } = deal;
    internal Mount Mount { get; } = Mounts.Of(deal.Coat);
    internal WildLife Life { get; } = Mounts.Of(deal.Coat).Wild ?? Mounts.Default.Wild!;
    internal double Fear { get; set; }
    internal WildMood Mood { get; private set; }
    /// <summary>Where it goes, or null when it stands. The steering takes it away when there is no way.</summary>
    internal Flat? Goal { get; set; }
    internal WildPace Pace { get; private set; }
    /// <summary>Flat out after somebody: metres a second it gallops then, straight on. Null: as at any other time.</summary>
    internal double? Rushes { get; set; }
    /// <summary>Degrees it goes off the straight way there, past somebody or another horse.</summary>
    internal double Bends { get; set; }
    /// <summary>It runs off by itself, to no place in particular: its goal is only the way there, and lies elsewhere once something was in that way (<see cref="WildWalk"/>). Not one of a herd: they all run to one
    /// place, and each tree in a wood would part them.</summary>
    internal bool Away { get; set; }
    /// <summary>It lets another one pass first, and for how many seconds it has.</summary>
    internal bool Yields { get; set; }
    internal double Waited;
    /// <summary>It isn't on its way anywhere. One that has come up to somebody stands there for as long as they do.</summary>
    internal bool Stands => Goal is null || Meets is { } who && At is { } at && at.To(who) <= Life.ComesTo + WildNumbers.ComesAgain;
    /// <summary>What it turns to while it stands.</summary>
    internal Flat? Faces { get; private set; }
    /// <summary>It turns to that once it is so many degrees aside.</summary>
    internal double FacesFrom { get; private set; } = WildNumbers.LooksAside;
    /// <summary>Whom it trusts, and how much.</summary>
    internal (uint Id, double Trust)? Trusts { get; set; }
    /// <summary>What it does while it stands, null for nothing, and for how long it has been seen doing it: <see cref="WildWalk"/> counts, for it knows when the horse stands.</summary>
    internal WildAct? Act { get; private set; }
    internal double Acted { get; set; }
    internal bool Done => Act is null || !Act.Loops && Acted >= Act.Seconds;
    /// <summary>Seconds until it begins with that: no two horses of a herd lift their heads in the same picture.</summary>
    internal double StartsIn { get; set; }
    /// <summary>Somebody it goes up to, to <see cref="WildLife.ComesTo"/> metres before them, and stands there facing them.</summary>
    internal Flat? Meets { get; private set; }
    /// <summary>They hold food out to it, and what it brings its nose to is that and not themselves (<see cref="WildNumbers.PastThem"/>).</summary>
    internal bool Feeds { get; private set; }
    /// <summary>Its head is up and it is as good as at the hand (<see cref="WildNumbers.HandSoon"/>): they hold it out now, and it is there when its mouth comes. Its steering tells.</summary>
    internal bool Nears { get; set; }
    /// <summary>It has just taken fright: it shies before it runs. The steering takes it away once that has begun, or can't.</summary>
    internal bool Shies { get; set; }
    /// <summary>It has had enough of hunting (<see cref="HunterLife"/>): it sits down by those it hunted, and gets up for the one it trusts fully.</summary>
    internal bool Tires { get; set; }
    /// <summary>It sits: it stays where it is until it is full of fear.</summary>
    internal bool Sits { get; set; }
    /// <summary>It trusts somebody as much as it can.</summary>
    internal bool Sure => Trusts is { Trust: >= 1 - 1e-9 };
    /// <summary>Seconds until it does: a herd is startled together, and still not in the same picture.</summary>
    internal double ShiesIn { get; set; }
    /// <summary>The way it faces, in degrees: its steering tells.</summary>
    internal double Yaw { get; set; }
    /// <summary>Where it was when its herd thought last.</summary>
    internal Flat? At { get; set; }

    /// <summary>Seconds left of what it does.</summary>
    internal double Left;
    /// <summary>Seconds until it runs with the others; below 0 it doesn't.</summary>
    internal double RunsIn = -1;
    internal Flat Scare;
    internal WildDice Dice = new(WildDice.Mix(deal.Seed, 3));
    /// <summary>The last clip it grazed with, how near the one it watches has been, and seconds until it may step aside again, until it looks away from them, and until it follows its herd.</summary>
    internal WildAct? Grazed;
    internal double Nearest, AsideIn, CalmIn, FollowsIn;
    /// <summary>Seconds it gets its breath for after a run, once it has looked back.</summary>
    internal double Breathes;
    /// <summary>Seconds until it turns to what it faces.</summary>
    internal double TurnsIn;

    internal void Do(WildMood mood, double left, Flat? goal = null, WildPace pace = WildPace.Stand, Flat? faces = null, WildAct? act = null, double from = WildNumbers.LooksAside)
    {
        (Mood, Left, Goal, Pace, Faces, FacesFrom, Meets, Shies, ShiesIn, TurnsIn) = (mood, left, goal, goal is null ? WildPace.Stand : pace, faces, from, null, false, 0, 0);
        (Away, Rushes, Feeds) = (false, null, false);
        Acts(act);
    }

    /// <summary>It goes on with what it does already, unless that is over.</summary>
    internal void Acts(WildAct? act)
    {
        if (act == Act && !Done) return;
        (Act, Acted) = (act, 0);
        StartsIn = act is null || act == Life.Acts.EatHand || Sits ? 0 : Dice.Between(0, WildNumbers.NotInStep);
    }

    internal void Turns(Flat to) => Faces = to;

    /// <summary>It comes up to somebody, and stands before them.</summary>
    internal void Meet(WildMood mood, Flat who, WildAct? act = null)
    {
        Do(mood, 0, who, WildPace.Walk, who, act);
        Meets = who;
    }

    /// <summary>It is mounted or taken along, or is let go again.</summary>
    internal void Hold(bool held, Flat? faces = null)
    {
        if (held) Do(WildMood.Held, 0, faces: faces);
        else if (Mood == WildMood.Held) Do(WildMood.Looking, WildNumbers.LookLeast / 2);
    }

    /// <summary>It eats out of somebody's hand.</summary>
    internal void Eat(Flat who) => Eat(who, Life.Acts.EatHand);

    /// <summary>The same, and there it first does something else.</summary>
    internal void Eat(Flat who, WildAct? act)
    {
        Meet(WildMood.Held, who, act);
        Feeds = true;
    }
}

/// <summary>
/// A herd at its spot: it grazes, looks about and drifts over its meadow, lifts its heads when somebody comes, goes away from them, and runs when it
/// is frightened. Nothing here knows the game: where everybody is goes in, where each horse wants to go comes out. Called a few times a second.
/// </summary>
internal sealed class HerdMind(Flat home, ulong seed, WildLife? life = null)
{
    private readonly List<WildMind> _horses = [];
    private readonly WildLife _life = life ?? Mounts.Default.Wild!;
    private WildDice _dice = new(WildDice.Mix(seed, 4));
    private double _movesOn = WildNumbers.MovesOnLeast, _clock;
    /// <summary>The way it runs when it is frightened, and how many metres: all of it the same. And when that was.</summary>
    private double _way, _flees, _fled = double.NegativeInfinity;
    /// <summary>When one of the herd last began something, and with what.</summary>
    private double _began = double.NegativeInfinity;
    private readonly Dictionary<WildAct, double> _beganWith = [];

    internal Flat Home { get; private set; } = home;
    /// <summary>The middle of the ground it grazes on now.</summary>
    internal Flat Middle { get; private set; } = home;
    internal IReadOnlyList<WildMind> Horses => _horses;
    internal WildMind? Lead => _horses.MaxBy(h => h.Deal.Gifts.Mean);
    /// <summary>Whom a horse took fright at in the last <see cref="Think"/>, so that it ran and the others with it.</summary>
    internal Passer? RanFrom { get; private set; }

    internal WildMind Join(WildHorseDeal deal)
    {
        var mind = new WildMind(deal);
        // Not all of them put their heads down in the same moment.
        mind.Do(WildMood.Grazing, mind.Dice.Between(0.2, 4));
        _horses.Add(mind);
        return mind;
    }

    internal void Drop(WildMind mind) => _horses.Remove(mind);

    /// <summary>It has come down somewhere, and grazes about there from now on.</summary>
    internal void Settles(Flat at) => (Home, Middle, _movesOn) = (at, at, WildNumbers.MovesOnLeast);

    /// <summary>Where the horses of a herd stand when a player comes near: about its spot, apart from each other.</summary>
    internal static IReadOnlyList<Flat> Places(Flat home, ulong seed, int count, WildLife? life = null)
    {
        var dice = new WildDice(WildDice.Mix(seed, 5));
        List<Flat> places = [];
        var apart = (life ?? Mounts.Default.Wild!).Apart;
        for (var tries = 0; places.Count < count && tries < 400; tries++)
        {
            var place = home.Along(dice.Between(0, 360), WildNumbers.HerdWide * Math.Sqrt(dice.Share()));
            if (places.TrueForAll(p => p.To(place) >= apart)) places.Add(place);
        }
        return places;
    }

    internal void Think(double seconds, IReadOnlyList<Passer> passers, Func<WildMind, Flat?> where)
    {
        _clock += seconds;
        MoveOn(seconds);
        RanFrom = null;
        foreach (var horse in _horses)
        {
            horse.At = where(horse);
            if (horse.At is not { } at) continue;
            horse.Fear = horse.Life.Nerves.After(horse.Fear, seconds, at, horse.Life.Of(horse.Deal.Rarity).Nerves, passers, horse.Trusts);
            horse.AsideIn -= seconds;
            horse.CalmIn -= seconds;
            horse.FollowsIn -= seconds;
            if (horse.RunsIn >= 0) horse.RunsIn = Math.Max(0, horse.RunsIn - seconds);
        }
        foreach (var horse in _horses)
        {
            if (horse.At is not { } at) continue;
            if (horse.Mood == WildMood.Held)
            {
                horse.RunsIn = -1;
                continue;
            }
            if (horse.Mood != WildMood.Running && horse.Fear >= WildNumbers.BoltFrom)
            {
                var who = horse.Life.Nerves.Scariest(at, passers);
                RanFrom ??= who;
                Bolt(horse, who?.At ?? horse.Scare, at, herd: true);
            }
            else Go(horse, seconds, at, passers, where);
        }
        foreach (var horse in _horses)
        {
            // Those whose moment comes before the herd thinks again.
            if (horse.RunsIn is not (>= 0 and < WildNumbers.ThinksEvery) || horse.At is not { } at) continue;
            var waits = horse.RunsIn;
            Run(horse, at);
            horse.ShiesIn = waits;
        }
        foreach (var horse in _horses)
        {
            horse.Yields = false;
            horse.Bends = horse.Goal is { } goal && horse.At is { } at ? Past(horse, at, goal, passers) : 0;
            // Nobody waits for good: whoever is in its way may have stopped there, or wait as well.
            horse.Waited = horse.Yields ? horse.Waited + seconds : 0;
            if (horse.Waited > WildNumbers.WaitsMost) horse.Yields = false;
        }
    }

    /// <summary>A horse runs from a place, at once, and with <paramref name="herd"/> all the others do.</summary>
    internal void Bolt(WildMind horse, Flat from, Flat at, bool herd)
    {
        horse.Scare = from;
        // One that ran by itself a while ago leads nobody.
        if (_clock - _fled > WildNumbers.PanicSpreads + 2 * WildNumbers.ThinksEvery) (_way, _flees) = (herd ? Together(from, at) : from.Toward(at), _dice.Between(_life.FleeLeast, _life.FleeMost));
        _fled = _clock;
        Run(horse, at);
        var away = from.Toward(at);
        foreach (var other in _horses)
        {
            if (other == horse || other.Mood is WildMood.Held or WildMood.Running) continue;
            other.Scare = from;
            // Who stands right before the first one goes with it, or it would be run over.
            if (herd && other.RunsIn < 0) other.RunsIn = other.Dice.Between(0.1, other.At is { } there && at.To(there) < WildNumbers.SeesRunning && Math.Abs(Handling.Off(at.Toward(there), away)) < 35 ? WildNumbers.PanicSpreads / 2 : WildNumbers.PanicSpreads);
            else if (!herd) other.Fear = Math.Max(other.Fear, (WildNumbers.WatchFrom + WildNumbers.LeaveFrom) / 2);
        }
    }

    /// <summary>The way a herd runs from a place: to where most of it is already. When that is in the midst of them it goes with the first.</summary>
    private double Together(Flat from, Flat first)
    {
        double x = 0, z = 0, all = 0;
        foreach (var horse in _horses)
        {
            // Those that run count, and the nearest the most: for one that has strayed behind the scare nobody runs through it.
            if (horse.Mood == WildMood.Held || horse.At is not { } at || from.To(at) is not (> 0.01 and var far)) continue;
            var counts = horse.Life.Nerves.Nearness(far);
            (x, z, all) = (x + counts * (at.X - from.X) / far, z + counts * (at.Z - from.Z) / far, all + counts);
        }
        return Math.Sqrt(x * x + z * z) > all * WildNumbers.OnOneSide ? default(Flat).Toward(new(x, z)) : from.Toward(first);
    }

    private void Run(WildMind horse, Flat at)
    {
        horse.RunsIn = -1;
        horse.Fear = Math.Max(horse.Fear, WildNumbers.BoltFrom - 0.01);
        // All the same way and as far, or they would run into each other: whoever is on the wrong side of the one they run from goes round them (Past).
        var goal = at.Along(_way + horse.Dice.Between(-WildNumbers.FleeAside, WildNumbers.FleeAside), _flees + horse.Dice.Between(-WildNumbers.FleeOwn, WildNumbers.FleeOwn));
        var ran = horse.Mood == WildMood.Running;
        horse.Do(WildMood.Running, WildNumbers.FleeLongest, goal, WildPace.Gallop);
        horse.Sits = false;
        horse.Shies = !ran;
    }

    private void Go(WildMind horse, double seconds, Flat at, IReadOnlyList<Passer> passers, Func<WildMind, Flat?> where)
    {
        horse.Left -= seconds;
        if (horse.Mood == WildMood.Running)
        {
            if (horse.Left <= 0 || horse.Goal is not { } far || at.To(far) <= WildNumbers.RunsOut)
            {
                // Each for as long as it needs. Then it grazes where it has come to, and goes back later.
                horse.Breathes = horse.Dice.Between(WildNumbers.BreathesLeast, WildNumbers.BreathesMost);
                horse.FollowsIn = horse.Dice.Between(WildNumbers.StaysLeast, WildNumbers.StaysMost);
                horse.Do(WildMood.Settling, horse.Breathes + horse.Dice.Between(WildNumbers.LooksBackLeast, WildNumbers.LooksBackMost), faces: horse.Scare);
                horse.TurnsIn = horse.Dice.Between(0, WildNumbers.TurnsBackWithin);
            }
            return;
        }
        // One that ran off sits down again once it has its breath.
        if (horse is { Tires: true, Sits: false, Sure: false } && (horse.Mood != WildMood.Settling || horse.Left <= 0)) horse.Sits = true;
        if (horse.Sits && StaysSitting(horse)) return;
        // What goes by the hoof or through its whole body it ends first, whoever comes.
        var amid = horse.Act is { Until: > 0 } && horse.Acted > 0 && !horse.Done;
        if (amid && horse.Acted < horse.Act!.Until) return;
        var who = horse.Life.Nerves.Scariest(at, passers);
        var stares = who is { } comes && horse.Life.Nerves.Frightens(at, horse.Life.Of(horse.Deal.Rarity).Nerves, comes);
        // One that comes sprinting, or with a weapon out, it looks at until it runs itself: there is no walking away from them.
        // And one that has just run doesn't go on before somebody who only stands there.
        if (who is { } near && horse.Fear >= WildNumbers.LeaveFrom && (stares || horse.Mood != WildMood.Settling) && (horse.Mood == WildMood.Leaving || near is { Armed: false, Gear: < Gear.Sprints }))
        {
            if (horse.Mood == WildMood.Leaving && horse.Goal is { } to && at.To(to) > WildNumbers.ArrivedWithin) return;
            var goal = at.Along(near.At.Toward(at) + horse.Dice.Between(-30, 30), horse.Dice.Between(WildNumbers.StepsAwayLeast, WildNumbers.StepsAwayMost));
            horse.Do(WildMood.Leaving, 0, goal, WildPace.Walk);
        }
        else if (amid) return;
        else if (Friend(horse, at, passers) is { } friend) Trust(horse, at, friend);
        else if (who is { } seen && (stares || horse.Mood != WildMood.Settling && horse.Fear >= WildNumbers.WatchFrom || horse.Mood is WildMood.Watching or WildMood.Leaving && (horse.Fear >= WildNumbers.EasyBelow || horse.CalmIn > 0)))
        {
            if (stares) horse.CalmIn = horse.Dice.Between(WildNumbers.CalmsLeast, WildNumbers.CalmsMost);
            Watch(horse, at, seen.At);
        }
        // Whom it watched has gone too far off to be seen: it looks after them for a while.
        else if (who is null && horse.Mood == WildMood.Watching && horse.Fear >= WildNumbers.EasyBelow) return;
        else if (horse.Mood != WildMood.Settling || !Settle(horse)) Pass(horse, at, where);
    }

    /// <summary>One that has sat down by somebody stays there: it neither grazes nor wanders, and nobody near moves it. Once it trusts somebody fully it gets up, for nobody gets on a cat that sits.</summary>
    /// <returns>False: it has got up.</returns>
    private static bool StaysSitting(WildMind horse)
    {
        var life = horse.Life.Hunts!;
        if (horse.Sure)
        {
            if (horse.Act != life.SitsUp) horse.Do(WildMood.Looking, 0, act: life.SitsUp);
            else if (horse.Done) horse.Sits = false;
            return horse.Sits;
        }
        if (horse.Act == life.Sitting) return true;
        if (horse.Act != life.SitsDown) horse.Do(WildMood.Looking, 0, act: life.SitsDown);
        else if (horse.Done) horse.Do(WildMood.Looking, 0, act: life.Sitting);
        return true;
    }

    /// <summary>
    /// Its way past the other horses and the people: straight on if nobody stands there, else the least it has to bend to either side to keep clear of them all. It keeps to a side once chosen.
    /// </summary>
    private double Past(WildMind horse, Flat at, Flat goal, IReadOnlyList<Passer> passers)
    {
        var runs = horse.Mood == WildMood.Running;
        var (clear, sees, keeps) = runs ? (horse.Life.ClearRunning, WildNumbers.SeesRunning, WildNumbers.KeepsSideRunning) : (horse.Life.Clear, WildNumbers.Sees, WildNumbers.KeepsSide);
        if (horse.Meets is null)
            foreach (var stands in _horses.Where(other => other != horse && (other.Stands || other.Yields) && other.At is not null).Select(other => other.At!.Value).Concat(passers.Where(p => p.IsBeside).Select(p => p.At)))
            {
                if (stands.To(goal) >= clear) continue;
                // Somebody stands where it wants to: it comes to a stand before them.
                horse.Goal = at.To(stands) > clear + WildNumbers.ArrivedWithin ? goal = stands.Along(stands.Toward(at), clear) : null;
                if (horse.Goal is null) return 0;
            }
        var (left, way) = (at.To(goal), at.Toward(goal));
        List<(double From, double To)> taken = [];
        List<(double Off, double Far, double Clear)> there = [];
        var last = false;
        foreach (var other in _horses)
        {
            if (other == horse) last = true;
            if (other == horse || other.At is not { } stands) continue;
            Takes(stands, clear);
            // Two that walk past each other don't both go round: one of them stands until the other is by.
            if (!last && horse.Pace == WildPace.Walk && !other.Stands && at.To(stands) < clear + 1 && Math.Abs(Handling.Off(at.Toward(stands), horse.Yaw)) < 100) horse.Yields = true;
        }
        foreach (var passer in passers)
            if (passer.IsBeside && (horse.Meets is not { } meets || meets.To(passer.At) > clear)) Takes(passer.At, runs ? WildNumbers.ClearOfScare : clear);
        if (taken.Count == 0) return 0;
        var (best, costs) = (0.0, double.MaxValue);
        foreach (var bends in taken.SelectMany(t => (double[])[t.From, t.To]).Prepend(0))
        {
            if (Math.Abs(bends) > WildNumbers.BendsMost || taken.Exists(t => bends > t.From + 0.01 && bends < t.To - 0.01)) continue;
            var cost = Math.Abs(bends) + (bends * horse.Bends < 0 ? keeps : 0);
            if (cost < costs) (best, costs) = (bends, cost);
        }
        return costs < double.MaxValue ? best : Between();

        // They are all about it: it goes where it comes past them with the most room, and not through one of them.
        double Between()
        {
            var (between, most) = (horse.Bends, Room(horse.Bends) + WildNumbers.MoreRoom);
            for (var bends = 0.0; bends <= WildNumbers.BendsMost; bends += WildNumbers.BendsEach)
                foreach (var side in (double[])[bends, -bends])
                    if (Room(side) is var room && room > most + 0.001) (between, most) = (side, room);
            return between;
        }

        // How near it comes to anybody that way: 1 is as far as it wants to keep.
        double Room(double bends) => there.Min(one => Math.Abs(Handling.Off(one.Off, bends)) is < 90 and var beside ? one.Far * Math.Sin(beside * Math.PI / 180) / one.Clear : one.Far / one.Clear);

        void Takes(Flat stands, double clear)
        {
            var far = at.To(stands);
            // Who is beyond the place it goes to is no obstacle.
            if (far > sees || far > left + clear) return;
            var off = Handling.Off(at.Toward(stands), way);
            var wide = far <= clear ? 90 : Math.Asin(clear / far) * 180 / Math.PI;
            taken.Add((off - wide, off + wide));
            there.Add((off, far, clear));
        }
    }

    /// <summary>It stands with its head up and its ears on them. When they have come a good deal nearer, and not from right ahead, it steps away to the other side.</summary>
    private static void Watch(WildMind horse, Flat at, Flat who)
    {
        var far = at.To(who);
        if (horse.Mood != WildMood.Watching) horse.Nearest = far;
        var off = Handling.Off(at.Toward(who), horse.Yaw);
        // One that is just about to step aside still does.
        var act = horse is { Mood: WildMood.Watching, Acted: 0 } && horse.Act == (off > 0 ? horse.Life.Acts.UneasyLeft : horse.Life.Acts.UneasyRight) ? horse.Act : null;
        if (act is null && horse.Life.Acts.UneasyLeft is not null && far < WildNumbers.AsideWithin && far <= horse.Nearest - WildNumbers.AsideFor && horse.AsideIn <= 0 && Math.Abs(off) is > WildNumbers.AsideFrom and < 150)
            (act, horse.Nearest, horse.AsideIn) = (off > 0 ? horse.Life.Acts.UneasyLeft : horse.Life.Acts.UneasyRight, far, WildNumbers.AsideEvery);
        horse.Do(WildMood.Watching, 0, faces: who, act: act ?? horse.Life.Acts.Uneasy);
    }

    /// <summary>After a run: first it looks back at what frightened it, then it gets its breath, and some shake it off at last. False when all that is over.</summary>
    private bool Settle(WildMind horse)
    {
        if (horse.Left > horse.Breathes) horse.Acts(horse.Life.Acts.Uneasy);
        else if (horse.Left > 0) horse.Acts(horse.Life.Acts.Winded);
        else if (horse.Act == horse.Life.Acts.Shake) return !horse.Done;
        else if (horse.Life.Acts.Shake is { } shake && IsNew(shake) && horse.Dice.Share() < WildNumbers.ShakesOff)
        {
            horse.Do(WildMood.Settling, 0, act: shake);
            _beganWith[shake] = _clock;
        }
        else return false;
        return true;
    }

    private static Passer? Friend(WildMind horse, Flat at, IReadOnlyList<Passer> passers)
    {
        if (horse.Trusts is not { Trust: > 0 } trusts) return null;
        foreach (var passer in passers)
            if (passer.Id == trusts.Id && passer.IsBeside && passer.At.To(at) <= WildNumbers.NearnessWithin) return passer;
        return null;
    }

    private static void Trust(WildMind horse, Flat at, Passer friend)
    {
        // It comes to somebody who stands still, and to nobody who goes about: it is no dog.
        var comes = WildNerves.Noise(friend) <= 0 && friend.At.To(at) > horse.Life.ComesTo + WildNumbers.ComesAgain;
        if (horse.Meets is { } goes && goes.To(friend.At) < WildNumbers.ComesAgain && WildNerves.Noise(friend) <= 0) return;                // it is on its way to them
        if (comes) horse.Meet(WildMood.Trusting, friend.At);
        else horse.Do(WildMood.Trusting, 0, faces: friend.At);
    }

    /// <summary>Nothing happens: it grazes, goes a few steps on with its nose in the grass, looks about, shakes itself, or goes elsewhere.</summary>
    private void Pass(WildMind horse, Flat at, Func<WildMind, Flat?> where)
    {
        if (horse.Mood == WildMood.Wandering && horse.Goal is { } to && at.To(to) > WildNumbers.ArrivedWithin && horse.Left > 0) return;
        // Whatever it does it does to its end.
        if (!horse.Done && !horse.Act!.Loops) return;
        var calm = horse.Mood is WildMood.Grazing or WildMood.Looking;
        if (calm && horse.Act is not null)
        {
            horse.Do(horse.Mood, horse.Dice.Between(WildNumbers.PauseLeast, WildNumbers.PauseMost));
            return;
        }
        if (calm && horse.Left > 0 || _clock - _began < WildNumbers.NotAtOnce) return;
        // One that has just walked grazes first.
        var next = horse.Mood == WildMood.Wandering ? 0 : horse.Dice.Share();
        if (at.To(Middle) > WildNumbers.HerdWide && horse.FollowsIn <= 0 && Meadow(horse, at, null, where) is { } home) Wander(horse, at, home, WildPace.Walk);
        else if (next >= WildNumbers.Grazes && next < WildNumbers.GoesOn && horse.Life.Acts.WalkLow is not null && Meadow(horse, at, WildPace.Browse, where) is { } ahead) Wander(horse, at, ahead, WildPace.Browse);
        else if (next >= WildNumbers.GoesOn && next < WildNumbers.Wanders && Meadow(horse, at, WildPace.Walk, where) is { } goal) Wander(horse, at, goal, WildPace.Walk);
        else if (next >= WildNumbers.Wanders && (next < WildNumbers.Looks ? horse.Life.Acts.Look : horse.Life.Acts.Shake) is { } act && IsNew(act))
        {
            horse.Do(WildMood.Looking, 0, act: act);
            _beganWith[act] = _clock;
        }
        else if (!Graze(horse)) return;
        _began = _clock;
    }

    private static void Wander(WildMind horse, Flat at, Flat goal, WildPace pace) =>
        horse.Do(WildMood.Wandering, at.To(goal) / (pace == WildPace.Browse ? horse.Life.Browses : horse.Mount.Reins.Walk) * WildNumbers.WayTakes + WildNumbers.WayTakesMore, goal, pace);

    /// <summary>Never its own last clip again, nor one that another has just begun with: two horses that do the same in step look like one horse twice. False when there is none for it at the moment.</summary>
    private bool Graze(WildMind horse)
    {
        var first = horse.Dice.Whole(0, horse.Life.Acts.Grazing.Count - 1);
        for (var i = 0; i < horse.Life.Acts.Grazing.Count; i++)
        {
            var act = horse.Life.Acts.Grazing[(first + i) % horse.Life.Acts.Grazing.Count];
            if (act == horse.Grazed || !IsNew(act)) continue;
            (horse.Grazed, _beganWith[act]) = (act, _clock);
            horse.Do(WildMood.Grazing, 0, act: act);
            return true;
        }
        return false;
    }

    /// <summary>No other horse has just begun with it.</summary>
    private bool IsNew(WildAct act) => !_beganWith.TryGetValue(act, out var at) || _clock - at >= WildNumbers.NotAlike;

    /// <summary>A place to go to, not beside another horse and not where another one goes.</summary>
    /// <param name="pace">Null: back to the herd.</param>
    private Flat? Meadow(WildMind horse, Flat at, WildPace? pace, Func<WildMind, Flat?> where)
    {
        // One that has strayed goes no farther off, as long as it doesn't go back.
        var within = Math.Max(WildNumbers.HerdWide, at.To(Middle));
        for (var tries = 0; tries < 8; tries++)
        {
            var place = pace switch
            {
                null => Middle.Along(horse.Dice.Between(0, 360), WildNumbers.HerdWide * 0.8 * Math.Sqrt(horse.Dice.Share())),
                WildPace.Browse => at.Along(horse.Yaw + horse.Dice.Between(-WildNumbers.BrowsesAhead, WildNumbers.BrowsesAhead), horse.Dice.Between(WildNumbers.BrowsesLeast, WildNumbers.BrowsesMost)),
                _ => at.Along(horse.Dice.Between(0, 360), horse.Dice.Between(WildNumbers.WanderLeast, WildNumbers.WanderMost)),
            };
            if (place.To(Middle) > within || pace != WildPace.Browse && _horses.Exists(other => other != horse && where(other) is { } stands && IsOnTheWay(at, place, stands))) continue;
            if (_horses.TrueForAll(other => other == horse || Off(where(other), place) && Off(other.Goal, place))) return place;
        }
        return null;

        bool Off(Flat? other, Flat place) => other is not { } there || there.To(place) >= horse.Life.Apart;

        // It chooses a way that is free, as long as there is one.
        bool IsOnTheWay(Flat at, Flat place, Flat stands)
        {
            var off = Handling.Off(at.Toward(stands), at.Toward(place)) * Math.PI / 180;
            var far = at.To(stands);
            return Math.Abs(off) < Math.PI / 2 && far * Math.Cos(off) < at.To(place) && Math.Abs(far * Math.Sin(off)) < horse.Life.Clear;
        }
    }

    /// <summary>The herd grazes a piece off and goes on, its lead first.</summary>
    private void MoveOn(double seconds)
    {
        if ((_movesOn -= seconds) > 0) return;
        _movesOn = _dice.Between(WildNumbers.MovesOnLeast, WildNumbers.MovesOnMost);
        Middle = Home.Along(_dice.Between(0, 360), WildNumbers.HerdRoams * Math.Sqrt(_dice.Share()));
        var lead = Lead;
        // One that has fled stays away as long as it wanted to.
        foreach (var horse in _horses) horse.FollowsIn = Math.Max(horse.FollowsIn, horse == lead ? 0 : horse.Dice.Between(WildNumbers.FollowsLeast, WildNumbers.FollowsMost));
    }
}
