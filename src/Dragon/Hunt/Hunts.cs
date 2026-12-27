// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A trap as it stands in the game, and what a hunt asks there.</summary>
internal interface IHuntScene : IHuntHost
{
    /// <summary>One step of building it. True: all of it is there. Null: it can't be built here.</summary>
    bool? Builds();
    /// <summary>She has been lent: her voice and her blows come from this body.</summary>
    EntityId Dragon { set; }
    /// <summary>One can climb on or finish her: prompts and marks say so, and whoever takes one is named. Null: not any more.</summary>
    void Offers(HuntOffer? offer);
    /// <summary>This player finishes her: what the scene for it needs. Null: there can't be one, and she dies at once.</summary>
    IFinishStage? Finisher(EntityId player) => null;
    /// <summary>In each step while she lies there: for how many seconds yet. Then once 0.</summary>
    void Lies(double left);
    /// <summary>Takes away whatever is left of it.</summary>
    void Remove();
    /// <summary>She comes down there once more, and whoever is in this counts from afar too.</summary>
    void Again(IReadOnlyCollection<EntityId> who) { }
    /// <summary>In each step: where her feet come down once more, in metres from the bait. Null: she isn't on her way down.</summary>
    void ComesDownTo(Vector3? feet) { }
    /// <summary>In each step while she is there: her name and health on the screens of who is near (<see cref="DragonBossBar"/>).</summary>
    void Shows(HuntStage stage, double seconds, bool rages, HuntHigh high = HuntHigh.OnHerFeet) { }
    /// <summary>In each step of the fight, after its rules: what the harpoon throwers do. Null: the fight is over, and nobody is held by one any more.</summary>
    void Harpoons(HuntMind? mind, double seconds) { }
}

/// <summary>What the hunts ask the running game (<see cref="LiveHunts"/>).</summary>
internal interface IHuntsHost : IHuntPlace
{
    /// <summary>Why this player can't lay a trap now; null: they can.</summary>
    StableReply? Refuses(EntityId player);
    /// <summary>Where they stand, and the way they look.</summary>
    (WorldPosition At, Vector3 Looks)? Stance(EntityId player);
    /// <summary>A wild dragon comes to this player, and circles over them.</summary>
    StableReply Call(EntityId player);
    /// <summary>One is on its way, or there.</summary>
    bool Comes { get; }
    /// <summary>Null as long as she can't be handed over.</summary>
    IHuntSteed? Lend(string why);
    IHuntScene Build(HuntTrap trap, EntityId by);
    /// <summary>Why no dragon can come to a trap now, whoever it is for; null: one can.</summary>
    StableReply? NoneComes => null;
    void Answer(EntityId player, StableReply line);
    /// <summary>A line in the log about a ride on her, as the rides write theirs.</summary>
    void SayOfRide(string line);
    ulong Seed();
}

/// <summary>The hunts, one at a time. This is the way in for trying it out: by command a trap stands there, and a dragon has smelled it. Later the hunters build it themselves.</summary>
internal sealed class Hunts(IHuntsHost host)
{
    /// <summary>Seconds until the trap has to stand and a dragon has to be there, and how long what is left of the trap stays.</summary>
    internal const double StandsIn = 10, ComesIn = 45, Stays = 15;

    private sealed class Hunt(EntityId by, HuntTrap trap, IHuntScene scene)
    {
        internal EntityId By => by;
        internal HuntTrap Trap => trap;
        internal IHuntScene Scene => scene;
        internal bool Called, Ended, Offered, OfferedKill, Lies;
        internal double Waits;
        /// <summary>It is a trap that stood in the world before (<see cref="At"/>): once, how it ended.</summary>
        internal Action<TrapEnd>? Says;
        internal bool FellEarly;
        internal HuntMind? Mind;
        internal IHuntSteed? Steed;
        /// <summary>Of her breaks the first rider had reached so many as she threw them off.</summary>
        internal int Breaks;
    }

    private Hunt? _now;
    /// <summary>The one after which somebody rides her now, for the first time.</summary>
    private Hunt? _ridden;
    /// <summary>Somebody waits for a place for their trap.</summary>
    private (EntityId By, WorldPosition From, HuntSearch Search)? _looking;

    /// <summary>Somebody wants to climb on, and stands where they can. Whoever takes it up gets her with <see cref="Climb"/>.</summary>
    internal Func<EntityId, StableReply> Climbs { get; set; } = static _ => StableReply.No("ride/not-now");

    /// <summary>Why this player can't have one more dragon, wherever they stand; null: they can.</summary>
    internal Func<EntityId, StableReply?> NoRoom { get; set; } = static _ => null;

    private StableReply? Room(EntityId player)
    {
        try { return NoRoom(player); }
        // What the world has saved of their dragons can't be read. That is asked in every step while she lies there, so it is said where it matters: when they take the prompt.
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or KilnUnavailableException) { return null; }
    }

    /// <summary>Who has read since they laid their trap that they can't tame what comes to it.</summary>
    private readonly HashSet<EntityId> _knows = [];

    /// <summary>They have laid a trap. Whoever has a dragon already reads now that this one can't be theirs, and not after the whole fight.</summary>
    internal void Laid(EntityId by)
    {
        if (Room(by) is null) _knows.Remove(by);
        else
        {
            _knows.Add(by);
            host.Answer(by, StableReply.No("dragon-hunt/have-one"));
        }
    }

    /// <summary>They have brought the net down on her. The same line, if they haven't had it for a trap of theirs.</summary>
    private void Caught(EntityId by)
    {
        if (!_knows.Remove(by) && Room(by) is not null) host.Answer(by, StableReply.No("dragon-hunt/have-one"));
    }

    internal HuntMind? Mind => _now?.Mind;
    internal HuntTrap? Trap => _now?.Trap;
    /// <summary>Where the fight is, for the music, and the place of its bait. Null: there is none.</summary>
    internal (TuneNow Now, WorldPosition Bait)? Tune => _now is { Mind: { } mind } hunt ? (mind.Tune(_finish?.At), hunt.Trap.Bait) : null;
    /// <summary>A trap waits for a dragon, or one is at it.</summary>
    internal bool Busy => _now is { Ended: false };

    internal bool Looks => _looking is not null;

    /// <summary>Looks for a place for a trap, for a second or two. Whoever asks last gets one, and whoever asked before them is told.</summary>
    internal StableReply Begin(EntityId player)
    {
        if (Busy) return StableReply.No("dragon-hunt/already");
        if (host.Refuses(player) is { } why) return why;
        if (host.Stance(player) is not { } stance) return StableReply.No("horse/not-ready");
        if (_looking is { } other && other.By != player) host.Answer(other.By, StableReply.No("dragon-hunt/somebody-else"));
        _looking = (player, stance.At, new(host, stance.At, stance.Looks));
        return StableReply.Done("dragon-hunt/looks");
    }

    /// <summary>One step of looking for a place. Only where there is one a trap is built: until then nothing has been put up, and nothing of what it costs may be taken.</summary>
    private void Seek(EntityId by, WorldPosition from, HuntSearch search)
    {
        if (host.Stance(by) is not { } stance || stance.At.DistanceTo(from) > HuntNumbers.StaysWithin)
        {
            _looking = null;
            host.Answer(by, StableReply.No("dragon-hunt/walked-off"));
            return;
        }
        if (search.Step() is not { } no) return;
        _looking = null;
        if (search.Trap is not { } trap)
            host.Answer(by, no switch
            {
                HuntNo.Uneven => StableReply.No("dragon-hunt/uneven", HuntNumbers.Around * 2),
                HuntNo.Blocked => StableReply.No("dragon-hunt/blocked", HuntNumbers.Clearing),
                HuntNo.AtBase => StableReply.No("dragon-hunt/at-base", HuntNumbers.FromBase),
                HuntNo.Shroud => StableReply.No("dragon-hunt/deadly-shroud"),
                _ => StableReply.No("horse/not-ready"),
            });
        else if (host.Refuses(by) is { } why) host.Answer(by, why);
        else
        {
            Clear();
            _now = new(by, trap, host.Build(trap, by));
            host.Answer(by, StableReply.Done("dragon-hunt/stands"));
            Laid(by);
        }
    }

    /// <summary>A dragon has smelled the bait of a trap that a player has set up (<see cref="StandingTraps"/>): the same hunt as by command from here on. If none comes, the trap goes on standing there and isn't touched.</summary>
    /// <param name="by">For whom she comes: somebody who is near it.</param>
    /// <returns>Not null: why there is no hunt.</returns>
    internal StableReply? At(HuntTrap trap, IHuntScene scene, EntityId by, Action<TrapEnd> ended)
    {
        if (Busy || Looks) return StableReply.No("dragon-hunt/already");
        if (host.NoneComes is { } why) return why;
        Clear();
        _now = new(by, trap, scene) { Says = ended };
        return null;
    }

    /// <summary>Somebody hit the knot.</summary>
    internal void KnotHit(EntityId by)
    {
        if (_now is not { Ended: false } hunt) return;
        if (hunt.Mind is { } mind)
        {
            var before = mind.Stage;
            mind.KnotHit(by);
            if (mind.Stage != before && mind.Stage == HuntStage.Netted) Caught(by);
            return;
        }
        // Before she was there: nothing is left for her to be caught in.
        hunt.Scene.Net(HuntNet.OnTheGround);
        hunt.FellEarly = true;
        Gives(hunt, StableReply.No("dragon-hunt/fell-early"));
    }

    /// <summary>She goes over to whoever climbs on.</summary>
    /// <returns>Null: she doesn't lie there any more, or they have gone away from her.</returns>
    internal DragonMount? Climb(EntityId player)
    {
        if (_now is not { Ended: false, Mind: { Way: { } way } mind, Steed: { } steed } hunt || !mind.Climb(player)) return null;
        Offer(hunt, null);
        if (mind.Last) return new(steed, hunt.Trap.Bait, way) { Breaks = hunt.Breaks };
        _ridden = hunt;
        return new(steed, hunt.Trap.Bait, way) { Thrown = breaks => Again(hunt, player, breaks) };
    }

    /// <summary>She has thrown them off, the first time: the hunt goes on where it ended, for the last bit of it.</summary>
    /// <returns>Whether she is the hunt's again.</returns>
    private bool Again(Hunt hunt, EntityId rider, int breaks)
    {
        if (_ridden != hunt || hunt.Mind is not { } mind || _now is { Ended: false }) return false;
        _ridden = null;
        if (!mind.FallsAgain()) return false;
        Clear();
        (_now, hunt.Ended, hunt.Waits, hunt.Breaks) = (hunt, false, 0, breaks);
        hunt.Scene.Again(mind.Hurt.Keys.Append(rider).ToHashSet());
        return true;
    }

    private void Wants(EntityId player)
    {
        if (_now is not { Ended: false, Mind: { } mind })
        {
            Logs("it doesn't lie there any more");
            return;
        }
        var reply = !mind.MayBeClimbed ? StableReply.No("ride/not-now") : Room(player) is { } full ? full : !mind.IsBeside(player) ? StableReply.No(mind.AwaitsAnother(player) ? "admin/dragon-ridden" : "dragon-hunt/closer") : Climbs(player);
        if (reply.Ok) mind.Awaits(player);
        else
        {
            host.Answer(player, reply);
            Logs(mind.MayBeClimbed ? DragonRides.Why(reply) : "its time on the ground is over");
        }

        void Logs(string why) => host.SayOfRide(DragonRides.InVain(player, _now?.Steed?.Body ?? default, why));
    }

    /// <summary>The body of the one that is hunted now; none: there isn't one.</summary>
    internal EntityId Lies => _now is { Ended: false, Steed: { } steed } ? steed.Body : default;

    /// <summary>Somebody finishes her now, or she has died of it and they are still in its picture.</summary>
    private FinishScene? _finish;

    /// <summary>Somebody wants to finish her, and stands at her head: the prompt is only there. The first one does it, also when two take it in the same step.</summary>
    private void Finishes(EntityId player)
    {
        if (_now is not { Ended: false, Mind: { } mind } hunt) return;
        if (!mind.MaySlay(player) || !hunt.Scene.Rules.CanBeBeaten || hunt.Steed is { Over: true })
        {
            host.Answer(player, StableReply.No("ride/not-now"));
            return;
        }
        // One at a time; and where dragons can't be beaten there is nothing to be seen either.
        FinishScene? scene = null;
        if (_finish is null)
        {
            try
            {
                if (hunt.Scene.Finisher(player) is { } stage) scene = new(player, stage, hunt.Scene.Say);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { hunt.Scene.Say($"no finishing scene: {e.Message}"); }
        }
        _finish ??= scene;
        _ = mind.Slay(player, scene);
    }

    /// <summary>They hold interact and want no more of the scene.</summary>
    internal void Skips(EntityId player)
    {
        if (_finish is { } scene && scene.Who == player) scene.Skip();
    }

    private void Finishing(double seconds)
    {
        if (_finish is not { } scene) return;
        // Before advancing past the blow, check that she still belongs to this hunt. Afterwards the death itself has closed the loan.
        if (scene.Says == FinishSays.Runs && (_now is not { Steed.Over: false } hunt || !hunt.Scene.Rules.CanBeBeaten))
        {
            CallsOff();
            return;
        }
        scene.Tick(seconds);
        if (scene.Over) _finish = null;
    }

    /// <summary>The hunt has ended before the blow: nobody finishes her any more. After it the scene goes on without the hunt.</summary>
    private void CallsOff()
    {
        if (_finish is not { Says: FinishSays.Runs } scene) return;
        _finish = null;
        scene.Breaks();
    }

    /// <param name="mind">Null: there is nothing to offer any more.</param>
    private void Offer(Hunt hunt, HuntMind? mind)
    {
        var left = mind?.MayActFor ?? 0;
        var kill = left > 0 && hunt.Scene.Rules.CanBeBeaten;
        if (hunt.Offered != left > 0 || hunt.OfferedKill != kill)
        {
            (hunt.Offered, hunt.OfferedKill) = (left > 0, kill);
            hunt.Scene.Offers(left > 0 && mind!.Places is var (seat, head) ? new(Wants, kill ? Finishes : null, seat, head, p => Room(p) is not null) { Of = mind.MayActOf, Last = mind.Last } : null);
        }
        if (left > 0 || hunt.Lies) hunt.Scene.Lies(left);
        hunt.Lies = left > 0;
    }

    /// <summary>An admin wants to see the next part of the fight.</summary>
    internal StableReply Next(EntityId player)
    {
        if (_now is not { Ended: false, Mind: { } mind }) return StableReply.No("dragon-hunt/next-none");
        return mind.Next(player) switch
        {
            HuntNext.NetFalls => StableReply.Done("dragon-hunt/next-net"),
            HuntNext.NetBursts => StableReply.Done("dragon-hunt/next-bursts"),
            HuntNext.TakesOff => StableReply.Done("dragon-hunt/next-air"),
            HuntNext.Beaten => StableReply.Done("dragon-hunt/next-beaten"),
            _ => StableReply.No("dragon-hunt/next-wait"),
        };
    }

    /// <summary>An admin asks for one blow or one piece in the air.</summary>
    internal StableReply Do(EntityId player, HuntOrder order)
    {
        if (_now is not { Ended: false, Mind: { } mind }) return StableReply.No("dragon-hunt/next-none");
        return Says(mind.Order(order, player), order.Name);
    }

    private static StableReply Says(HuntDo did, object name) => did is HuntDo.Begins or HuntDo.Next or HuntDo.TakesOff ? StableReply.Done(did.Line(), name) : StableReply.No(did.Line(), name);

    /// <summary>An admin ends it.</summary>
    /// <returns>Null: there is nothing to end.</returns>
    internal StableReply? Stop()
    {
        // Whoever rides her goes on; but thrown off she is gone.
        _ridden = null;
        if (_now is null && _looking is null) return null;
        _looking = null;
        try { _now?.Mind?.Stop(); }
        finally { Clear(); }
        return StableReply.Done("dragon-hunt/stopped");
    }

    /// <summary>The server stops, or the mod goes.</summary>
    internal void Reset()
    {
        // Whoever is tied to her comes first, whatever goes wrong with the hunt after that.
        var finish = _finish;
        _finish = null;
        try { finish?.Breaks(); }
        finally
        {
            _knows.Clear();
            _ = Stop();
        }
    }

    internal void Tick(double seconds)
    {
        if (_looking is { } looking) Seek(looking.By, looking.From, looking.Search);
        // First its clock, then what comes of it for her: she dies in the step of the blow.
        Finishing(seconds);
        if (_now is not { } hunt) return;
        hunt.Waits += seconds;
        if (hunt.Ended)
        {
            if (hunt.Waits > Stays) Clear();
        }
        else if (hunt.Mind is { } mind)
        {
            mind.Tick(seconds);
            if (mind.Refused is var (by, why))
            {
                mind.Refused = null;
                host.Answer(by, Says(why, new TextKey("dragon-hunt/do-it")));
            }
            hunt.Scene.Shows(mind.Stage, seconds, mind.Rages, mind.High);
            hunt.Scene.ComesDownTo(mind.ComesDownTo);
            hunt.Scene.Harpoons(mind.Over ? null : mind, seconds);
            Offer(hunt, mind);
            if (!mind.Over) return;
            CallsOff();
            (hunt.Ended, hunt.Waits) = (true, 0);
            Says(hunt, TrapEnd.Used);
        }
        else if (hunt.Scene.Builds() is not { } stands || !stands && hunt.Waits > StandsIn) Gives(hunt, StableReply.No("dragon-hunt/not-here"));
        else if (!stands) return;
        else if (!hunt.Called)
        {
            (hunt.Called, hunt.Waits) = (true, 0);
            if (host.Call(hunt.By) is { Ok: false } no) Gives(hunt, no);
        }
        else if (host.Lend("it smells the bait of a trap") is { } steed)
        {
            hunt.Scene.Dragon = steed.Body;
            hunt.Steed = steed;
            hunt.Mind = new HuntMind(hunt.Scene, steed, hunt.Trap.Bait, hunt.Trap.Ahead, hunt.Trap.Ground, host.Seed(), new HuntFloor(host, hunt.Trap));
        }
        else if (!host.Comes || hunt.Waits > ComesIn) Gives(hunt, StableReply.No("dragon-ride/none-came"));
    }

    private void Gives(Hunt hunt, StableReply why)
    {
        (hunt.Ended, hunt.Waits) = (true, 0);
        if (hunt.Says is null)
        {
            host.Answer(hunt.By, why);
            return;
        }
        // It goes on standing there, and whoever keeps the traps knows what to do with it and what to say.
        _now = null;
        Says(hunt, hunt.FellEarly ? TrapEnd.FellEarly : TrapEnd.NoneCame);
    }

    private static void Says(Hunt hunt, TrapEnd how)
    {
        var says = hunt.Says;
        hunt.Says = null;
        says?.Invoke(how);
    }

    private void Clear()
    {
        if (_now is not { } hunt) return;
        _now = null;
        CallsOff();
        Offer(hunt, null);
        hunt.Scene.ComesDownTo(null);
        hunt.Scene.Harpoons(null, 0);
        // Her name and health go from their screens, also where the trap goes on standing.
        hunt.Scene.Shows(HuntStage.Over, 0, false);
        if (hunt.Says is null) hunt.Scene.Remove();
        else Says(hunt, TrapEnd.Stopped);
    }
}
