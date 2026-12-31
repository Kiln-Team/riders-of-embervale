// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

// Animals that play a game of their own with whoever comes for them (IWildPlay).
internal sealed partial class WildHerds
{
    /// <summary>Whom no fall hurts, and for how many seconds more.</summary>
    private readonly Dictionary<EntityId, (CharacterKey Who, double Left)> _spared = [];
    private IDisposable? _falls;
    private IReadOnlyList<WildVisitor>? _now;
    /// <summary>Those whose game can't be played here, and those of whom that has been said.</summary>
    private readonly HashSet<WildLife> _barred = [], _saidBarred = [];
    /// <summary>On which day the game last refused one of these what its game needs.</summary>
    private readonly Dictionary<WildLife, int> _refused = [];

    /// <summary>The game and the herds, for one of them.</summary>
    private sealed partial class Field(WildHerds herds, IWildHost game, HerdHorse horse, Shore? shore = null) : IPlayHost
    {
        public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) => game.Ground(from, down);
        public (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => game.Awaits(from, down);
        public Probe Clear(WorldPosition from, WorldPosition to) => game.Clear(from, to);
        public Probe AwaitsClear(WorldPosition from, WorldPosition to) => game.AwaitsClear(from, to);
        public bool Water(WorldPosition at) => game.Water(at);
        public LeapAnswer Leap(in ProwlOrder order) => game.Leap(horse.Body, order);
        public void Says(Call call) => herds.Says(horse, call);
        public bool Carries(EntityId player) => game.Carries(player, horse.Life);
        public void Harms(EntityId player, double share, double leaves) => game.Harm(player, horse.Body, share, herds.WithEarlierBlows(player, share, leaves));
        public void Strikes(EntityId player, double share, double leaves) => game.Strike(player, horse.Body, share, herds.WithEarlierBlows(player, share, leaves));
        public void Hushes(EntityId player, double seconds) => herds.Spares(player, seconds);
        public void Notes(string line) => game.Info($"{horse.Mount.Key} {horse.Body}: {line}");
        public Probe Knocks(in WildVisitor who, KnockDown how, WorldPosition stands, double yaw, double ago) => herds.Knocks(horse, who, how, stands, yaw, ago);
        public IFeeding Feeds(in WildVisitor who, MealLife how) => herds.Gives(horse, who, how);
        public IRaid? Raids(EntityId feeder) => game.Raids(horse.Body, feeder);
        public void Tells(EntityId player, StableReply line) => game.Tell(player, line.On(horse.Mount));
        public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within) => game.Lays(effect, at, turn, within);
        public IDisposable? Stands(string thing, WorldPosition at, Quaternion turn, double lingers) =>
            game.Stands(thing, at, turn) is { } stands ? lingers > 0 ? new Lingerer(herds, stands, Flat.Of(at), lingers) : stands : null;
        public IDisposable? Holds(string look) => game.Holds(horse.Body, look);
        public void Plays(string cue, EntityId? at) => game.Sound(at ?? horse.Body, cue);
        public void Bursts(string effect, WorldPosition at, double much) => game.Bursts(effect, at, much);
        public bool GetsOn(WildVisitor who) => herds.GetsOn(horse, who);
        public bool Won(WildVisitor who) => herds.Won(horse, who);
        public Shore? Shore => shore;
    }

    /// <summary>A thing of a game that is over: it stands there until nobody is near it any more.</summary>
    private sealed class Lingerer(WildHerds herds, IDisposable thing, Flat at, double within) : IDisposable
    {
        private bool _over;

        public void Dispose()
        {
            if (_over) return;
            _over = true;
            herds._lingers.Add((thing, at, within));
        }
    }

    private readonly List<(IDisposable Thing, Flat At, double Within)> _lingers = [];

    /// <summary>A few times a second is enough: what nobody sees any more goes.</summary>
    private void Lingers(bool all = false)
    {
        for (var i = _lingers.Count - 1; i >= 0; i--)
        {
            var (thing, at, within) = _lingers[i];
            if (!all && Nearest(at) <= within) continue;
            _lingers.RemoveAt(i);
            thing.Dispose();
        }
    }

    /// <summary>It goes, and its game with it.</summary>
    private static void Ends(HerdHorse horse)
    {
        var play = horse.Play;
        (horse.Play, horse.Plays) = (null, false);
        play?.Ends();
    }

    /// <summary>Whether one with a game of its own can be there today; any other animal always can.</summary>
    private bool MayPlay(HerdBook book, HerdPlan plan) => MayPlay(plan.Life) && (plan.Life.Plays is null || !book.IsAway(plan.Square));

    /// <summary>Whether its game can be played here at all.</summary>
    private bool MayPlay(WildLife life)
    {
        if (life.Cools is not null && !host.Rules.WildDens || life.Nests is not null && !host.Rules.WildNests) return false;
        if (life.Plays is not { } plays) return true;
        if (_barred.Contains(life)) return false;
        if (!(plays.Leaps || plays.Dives) || host.CanLeap) return true;
        if (_saidBarred.Add(life)) Bars(life, "this Kiln can't fly a creature");
        return false;
    }

    private void Bars(WildLife life, string why) => host.Warn($"None of these in the wild here: {KeyOf(life)}. {char.ToUpperInvariant(why[0])}{why[1..]}.");

    /// <summary>One of them can lie in a bad place: it goes for the day. With a second one on the same day it isn't the place, and there are none of these until the server starts again.</summary>
    private void Refused(LiveHerd herd, HerdHorse horse, string why)
    {
        var day = host.Book?.Record.Day ?? 0;
        if (_refused.TryGetValue(horse.Life, out var last) && last == day)
        {
            if (_barred.Add(horse.Life)) Bars(horse.Life, why);
        }
        else
        {
            _refused[horse.Life] = day;
            host.Warn($"A wild {KeyOf(horse.Life)} at {horse.At.X:0} {horse.At.Y:0} {horse.At.Z:0} goes for the day: {why}.");
        }
        if (!herd.Freed) host.Book?.Flees(herd.Plan.Square);
        Drop(herd, horse);
    }

    private static string KeyOf(WildLife life)
    {
        foreach (var mount in Mounts.All)
            if (mount.Wild == life) return mount.Key;
        return life.Map;
    }

    /// <summary>Everybody as they are in this step: a game needs more than the herds' few looks a second. Who sits on a mount isn't on foot.</summary>
    private IReadOnlyList<WildVisitor> Now() => _now ??= Active(host.Visitors());

    private IReadOnlyList<WildVisitor> Active(IReadOnlyList<WildVisitor> visitors) =>
        [.. visitors.Select(v => v.Away || !Sits(v.Entity) ? v : v with { Away = true })];

    // Kiln settles the hits together after this step. Two animals see the same health, so the second must leave room for the first one's blow too.
    private readonly Dictionary<EntityId, decimal> _blows = [];

    private double WithEarlierBlows(EntityId player, double share, double leaves)
    {
        var before = _blows.GetValueOrDefault(player);
        _blows[player] = before + (decimal)share;
        return (double)Math.Min(1, before + (decimal)leaves);
    }

    private void Spares(EntityId player, double seconds)
    {
        // A short one never cuts a longer one off: they may still be on their way down from that.
        if (saddle.PlayerCharacterOf(player) is not { } who) return;
        if (_spared.TryGetValue(player, out var before) && before.Who == who) seconds = Math.Max(seconds, before.Left);
        _spared[player] = (who, seconds);
        HushFalls();
    }

    /// <summary>No fall hurts those who are spared just now, nor one that flies: it comes down as it likes.</summary>
    private void HushFalls() => _falls ??= saddle.HushFalls((who, _) =>
        _spared.TryGetValue(who, out var spared) && saddle.PlayerCharacterOf(who) == spared.Who || Find(who) is { Life.Soars: not null } or { Life.Cools: not null, Plays: true });

    private void Spared(double seconds)
    {
        if (_spared.Count == 0) return;
        foreach (var (player, (who, left)) in _spared.ToArray())
            if (left <= seconds) _spared.Remove(player);
            else _spared[player] = (who, left - seconds);
    }

    /// <summary>So much of a step counts in a game, and for whoever feeds or lies there with it, as on its back (<see cref="WildRide"/>). A server that hangs for two seconds moves neither its body nor theirs meanwhile:
    /// by the clock a blow they had just seen coming had struck in the very next step.</summary>
    private static double AtItsGame(double seconds) => Math.Min(seconds, WildNumbers.LongestStep);

    /// <summary>One step of its game. False: it isn't at it, and is looked after like any other.</summary>
    private bool Plays(LiveHerd herd, HerdHorse horse, double seconds)
    {
        seconds = AtItsGame(seconds);
        if (!herd.Plays || horse.Life.Plays is not { } life || horse.Ride is not null || horse.Taken) return false;
        if (horse.Body.IsNone)
        {
            // Without a body there is no game, whatever it was at.
            if (horse.Play is not null)
            {
                Ends(horse);
                (horse.Mind.Tires, horse.Mind.Sits) = (false, false);
            }
            if (herd.Hunt is { } tracks) Lurks(herd, horse, tracks, seconds);
            return true;
        }
        var play = horse.Play ??= life.Begins(horse.Mind, () => horse.Walk, new Field(this, host, horse, herd.Shore), herd.Hunt?.Prey ?? 0);
        if (!play.Plays)
        {
            // It is over since the last step: by a ride that ended, a key or a blow.
            if (horse.Plays) Settles(horse);
            if (horse.WonBy == 0 && !horse.Busy && !horse.Eats && horse.Lost <= 0) play.Looks(seconds, horse.At, horse.Yaw, Now());
            if (!play.Plays) return false;
        }
        if (!horse.Plays) Rises(horse);
        if (horse.Lost > 0) return true;
        horse.Mind.Fear = 0;
        if (play is NestMind nest && NestFlies(herd, horse, nest, seconds)) return true;
        var step = play.Step(seconds, horse.At, horse.Yaw, Now(), host.IsExact(horse.Body));
        if (play.Refused is { } why)
        {
            Refused(herd, horse, why);
            return true;
        }
        // Somebody got on in this step, or has won it: what it does now comes from elsewhere.
        if (horse.Busy) return true;
        if (step is { } told && !host.Steer(horse.Body, told)) horse.Walk.Waits();
        if (play.Gone) Leaves(herd, horse, play);
        else if (!play.Plays) Settles(horse);
        else Offers(horse);
        return true;
    }

    /// <summary>It begins its game: the herd leaves it alone from here on.</summary>
    private void Rises(HerdHorse horse)
    {
        LetGo(horse);
        if (horse.Life.Cools is not null) HushFalls();
        // Its game says whose it is from here on.
        horse.Bond.LetsGo();
        (horse.Plays, horse.Mind.Tires, horse.Mind.Sits, horse.Purrs) = (true, false, false, 0);
        horse.Mind.Hold(true);
    }

    /// <summary>Its game is over, and it stays: from here on it is looked after like the others.</summary>
    private static void Settles(HerdHorse horse)
    {
        // Whoever has done that much for it goes on with it: nobody else feeds it before their eyes.
        if (horse.Play is { Keeps: not 0 and var keeper }) _ = horse.Bond.Begin(keeper);
        (horse.Plays, horse.Mind.Fear) = (false, 0);
        horse.Walk.Waits();
        horse.Mind.Hold(false);
        horse.Play?.Settles();
    }

    /// <summary>Its body goes: for the rest of the day with it, or only until somebody comes for it again.</summary>
    private void Leaves(LiveHerd herd, HerdHorse horse, IWildPlay play)
    {
        if (play.GoneToday) Drop(herd, horse);
        else
        {
            LetGo(horse);
            host.Remove(horse.Body);
            horse.Body = EntityId.None;
        }
        Ends(horse);
        Guard();
    }

    /// <summary>Its game says that it is theirs. False: it is somebody else's by now.</summary>
    private bool Won(HerdHorse horse, WildVisitor who)
    {
        if (horse.Busy || !horse.Bond.Begin(who.Id)) return false;
        horse.WonBy = who.Id;
        _ = Takes(horse, who.Entity, who.Id, saddle.PlayerCharacterOf(who.Entity) ?? CharacterKey.None);
        return true;
    }

    /// <summary>Somebody was on it in the middle of its game. True: it goes on with that, and does what it does about them itself.</summary>
    private static bool PlaysOn(HerdHorse horse, WildRideEnd end)
    {
        if (!horse.Plays || horse.Play is not { } play) return false;
        play.Rode(end, horse.Bond.Friend);
        if (play.Plays && end != WildRideEnd.Won)
        {
            horse.Mind.Hold(true);
            horse.Bond.LetsGo();
            return true;
        }
        Settles(horse);
        return false;
    }
}
