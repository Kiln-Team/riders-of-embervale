// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What a rider has chosen for themselves.</summary>
/// <param name="Answered">Each key is answered for them (<see cref="PlayerSettings.TameWithoutQuickKeys"/>).</param>
internal readonly record struct RideTaste(bool Longer, CinemaShots Cinema, bool Answered = false)
{
    /// <summary>As the rider's game sends it, with its first word.</summary>
    internal int Pack() => (Longer ? 1 : 0) | (int)Cinema << 1 | (Answered ? 8 : 0);
    internal static RideTaste Unpack(int packed) => new((packed & 1) != 0, (packed >> 1 & 3) switch { 1 => CinemaShots.Few, 2 => CinemaShots.None, _ => CinemaShots.All }, (packed & 8) != 0);
}

/// <summary>A dragon that stands on the ground, for whoever climbs on: the ride's circle is around <paramref name="Middle"/>, and from there <paramref name="Stands"/> counts too.</summary>
internal readonly record struct DragonMount(IDragonSteed Steed, WorldPosition Middle, HuntWay Stands)
{
    /// <summary>She has thrown somebody off already, after so many of her breaks.</summary>
    internal int Breaks { get; init; }
    /// <summary>Asked when she throws this rider off, with the breaks they had reached: whether somebody has her from there on. Null: nobody does, and she is wild again.</summary>
    internal Func<int, bool>? Thrown { get; init; }
}

/// <summary>What the rides ask the running game, besides what each ride does (<see cref="LiveDragonRides"/>).</summary>
internal interface IDragonRidesHost : IDragonRideHost
{
    /// <summary>Why this player can't get on a dragon now; null: they can.</summary>
    StableReply? Refuses(EntityId player);
    WorldPosition? PlaceOf(EntityId player);
    /// <summary>A wild dragon comes to this player, and circles over them.</summary>
    StableReply Call(EntityId player);
    /// <summary>One is on its way, or there.</summary>
    bool Comes { get; }
    /// <summary>Whether they get onto her where she lies, from where they stand. Later: they still walk, or the land isn't known yet; it is asked again in the next step.</summary>
    Probe Reaches(EntityId dragon, EntityId rider) => Probe.Yes;
    /// <summary>For the log, where they don't: they stand near enough to her for it, so it is the way up that isn't free.</summary>
    bool IsNear(EntityId dragon, EntityId rider) => false;
    /// <summary>Null as long as she can't be handed over.</summary>
    IDragonSteed? Lend(string why);
    /// <summary>Their camera and their pose begin.</summary>
    void Begins(EntityId rider, IDragonSteed steed, RideTaste taste);
    /// <summary>And end.</summary>
    void Ended(EntityId rider, RideEnd how);
    void Put(EntityId player, WorldPosition at);
    void Answer(EntityId player, StableReply line);
    WildDifficulty Hard { get; }
    ulong Seed();
}

/// <summary>
/// The rides on wild dragons, one at a time. Up from the ground, where a hunt has left her dazed (<see cref="Climb"/>); and the way in for trying it out: by command a dragon comes,
/// and the player is put on her back in the air.
/// </summary>
internal sealed class DragonRides(IDragonRidesHost host)
{
    /// <summary>Seconds in which the rider's game has to answer, and in which a dragon has to be there.</summary>
    internal const double AnswersIn = 4, ComesIn = 40;

    private sealed class Rider(EntityId who, DragonRideRow row, WorldPosition home, Func<DragonMount?>? takes = null, EntityId dragon = default)
    {
        /// <summary>From the ground: her body there.</summary>
        internal EntityId Dragon => dragon;
        internal EntityId Who => who;
        internal DragonRideRow Row => row;
        /// <summary>Where they stood. She circles over it.</summary>
        internal WorldPosition Home => home;
        /// <summary>From the ground: takes her over, once. Null when she is called.</summary>
        internal Func<DragonMount?>? Takes => takes;
        internal RideTaste? Taste;
        internal bool Called;
        internal double Waits;
        internal DragonRide? Ride;
    }

    private Rider? _rider;
    private double _clock;
    /// <summary>Seats that were let go as a ride ended: watched until Kiln says they are over, and let go again where the game didn't move them (<see cref="DragonSeats.LetGo"/>).</summary>
    private readonly List<(RideSessionId Seat, double Since)> _leaving = [];

    internal DragonRide? Ride => _rider?.Ride;
    /// <summary>Where the ride of this player is, for the music. Null: they are on no wild dragon.</summary>
    internal TuneNow? Tune(EntityId player) => _rider is { Ride: { } ride } one && one.Who == player ? ride.Phase switch
    {
        DragonRidePhase.LiftsOff or DragonRidePhase.Opens or DragonRidePhase.Rides => new(TuneStage.Ride),
        DragonRidePhase.Breaks => new(TuneStage.Ride, Mood: new(Is: TuneIs.Breaks)),
        DragonRidePhase.Ends or DragonRidePhase.Glides => new(TuneStage.Tamed),
        DragonRidePhase.Throws => new(TuneStage.Thrown),
        _ => null,
    } : null;
    /// <summary>This player waits for her, or is on her.</summary>
    internal bool Carries(EntityId player) => _rider is { } one && one.Who == player;
    /// <summary>Somebody waits for her, or is on her.</summary>
    internal bool Busy => _rider is not null;

    internal StableReply Begin(EntityId player, DragonRideRow row) => Begin(player, row, null);

    /// <summary>Somebody climbs on where she lies. She is taken over with <paramref name="takes"/> as soon as their game has answered: until then she may still come to, or be killed.</summary>
    internal StableReply Climb(EntityId player, EntityId dragon, Func<DragonMount?> takes) => Begin(player, DragonRideRow.Ground, takes, dragon);

    private StableReply Begin(EntityId player, DragonRideRow row, Func<DragonMount?>? takes, EntityId dragon = default)
    {
        // Whoever takes the prompt twice is climbing on already.
        if (_rider is { } one) return takes is not null && one.Who == player ? StableReply.Done("dragon-ride/comes") : StableReply.No("admin/dragon-ridden");
        if (host.Refuses(player) is { } why) return why;
        if (host.PlaceOf(player) is not { } home) return StableReply.No("horse/not-ready");
        _rider = new(player, row, home, takes, dragon);
        // Their game has to draw the keys, so it is asked first. Its answer says how they want it.
        host.Tell(player, new DragonRideView { Phase = DragonRidePhase.Boards });
        return StableReply.Done("dragon-ride/comes");
    }

    /// <summary>A word of a player's game.</summary>
    internal void Hear(EntityId player, DragonRideWord word)
    {
        if (_rider is not { } one || one.Who != player) return;
        if (word.Word == RideWord.Ready) one.Taste ??= RideTaste.Unpack(word.Prompt);
        else one.Ride?.Hear(word);
    }

    /// <summary>An admin ends it.</summary>
    /// <returns>Null: there is nothing to end.</returns>
    internal StableReply? Stop()
    {
        if (_rider is not { } one) return null;
        // Whatever goes wrong with it, nobody stays in the saddle here: they could never get on a horse again.
        try { one.Ride?.Stop(); }
        finally { Finish(one); }
        return StableReply.Done("dragon-ride/stopped");
    }

    /// <summary>The server stops, or the mod goes.</summary>
    internal void Reset()
    {
        _ = Stop();
        foreach (var (seat, _) in _leaving.ToArray())
            if (host.Inspect(seat).Status is RideStatus.Boarding or RideStatus.Active) host.LetGo(seat);
        _leaving.Clear();
    }

    internal void Tick(double seconds)
    {
        _clock += seconds;
        IsOff();
        if (_rider is not { } one) return;
        if (one.Ride is { } ride)
        {
            ride.Tick(seconds);
            if (ride.Over) Finish(one);
            return;
        }
        one.Waits += seconds;
        if (host.PlaceOf(one.Who) is null)
        {
            _rider = null;
            Logs(one, "they are gone");
        }
        else if (one.Taste is not { } taste)
        {
            if (one.Waits > AnswersIn) Gives(one, StableReply.No("dragon-ride/needs-mod"), $"their game didn't answer in {AnswersIn:0} s");
        }
        else if (one.Takes is { } takes)
        {
            if (host.Refuses(one.Who) is { } no)
            {
                Gives(one, no);
                return;
            }
            // Before she is taken over: where nobody gets on her the hunt goes on.
            var there = host.Reaches(one.Dragon, one.Who);
            if (there == Probe.Later) return;
            if (there == Probe.No) Gives(one, StableReply.No("dragon-hunt/closer"), host.IsNear(one.Dragon, one.Who) ? "the way up from there isn't free, or there is no ground to stand on" : null);
            else if (takes() is { } mount) Sets(one, taste, mount.Steed, mount.Middle, mount);
            else Gives(one, StableReply.No("ride/not-now"), "it doesn't lie there any more, or they have gone away from it");
        }
        else if (!one.Called)
        {
            (one.Called, one.Waits) = (true, 0);
            if (host.Call(one.Who) is { Ok: false } no) Gives(one, no);
        }
        else if (host.Refuses(one.Who) is { } why) Gives(one, why);
        else if (host.Lend("somebody gets on its back") is { } steed) Sets(one, taste, steed, one.Home, null);
        else if (!host.Comes || one.Waits > ComesIn) Gives(one, StableReply.No("dragon-ride/none-came"));
    }

    /// <param name="mount">Null: she flies.</param>
    private void Sets(Rider one, RideTaste taste, IDragonSteed steed, WorldPosition middle, DragonMount? mount)
    {
        host.Begins(one.Who, steed, taste);
        one.Ride = new DragonRide(host, steed, one.Who, one.Row, DragonRideEase.Of(host.Hard, taste.Longer), host.Seed(), middle, stands: mount?.Stands, breaks: mount?.Breaks ?? 0, takes: mount?.Thrown, answered: taste.Answered);
    }

    /// <param name="because">For the log, where it can say more than the player reads.</param>
    private void Gives(Rider one, StableReply why, string? because = null)
    {
        _rider = null;
        host.Tell(one.Who, DragonRideView.Nothing);
        host.Answer(one.Who, why);
        Logs(one, because ?? Why(why));
    }

    private void Logs(Rider one, string why)
    {
        if (one.Takes is not null) host.Say(InVain(one.Who, one.Dragon, why));
    }

    /// <summary>For the log: a press of "Climb on" that nothing comes of, one line for each. What is refused at once is said by whoever asked (<see cref="Hunts"/>), the rest here.</summary>
    internal static string InVain(EntityId who, EntityId dragon, string why) => $"a ride on a dragon: player {who.Value} pressed Climb on at {dragon.Value} and nothing came of it, {why}";

    /// <summary>What a player reads then, in the log's words.</summary>
    internal static string Why(StableReply no) => no.Key switch
    {
        "admin/dragon-ridden" => "somebody else took it first",
        "dragon-hunt/closer" => "they are too far from it, or not at its shoulders",
        "horse/get-down-first" => "they still sit on another animal",
        "horse/not-ready" => "nobody knows where they are",
        "own-dragon/full" => "they have a dragon already",
        "ride/not-now" => "they are down",
        "dragon-ride/needs-kiln" => "Kiln can't seat anyone on a dragon here",
        var key => $"they were told {key}",
    };

    private void IsOff()
    {
        for (var i = _leaving.Count - 1; i >= 0; i--)
        {
            var (seat, since) = _leaving[i];
            // A remount on the same dragon can get the very same seat back from Kiln: never end what carries somebody now.
            if (_rider?.Ride?.HeldSeat == seat)
            {
                _leaving.RemoveAt(i);
                continue;
            }
            var status = host.Inspect(seat).Status;
            if (status is RideStatus.Ended or RideStatus.Refused)
            {
                _leaving.RemoveAt(i);
                continue;
            }
            if (status is RideStatus.Boarding or RideStatus.Active && _clock - since >= OwnRide.OffWithin)
            {
                host.LetGo(seat);
                _leaving[i] = (seat, _clock);
            }
        }
    }

    private void Finish(Rider one)
    {
        _rider = null;
        if (one.Ride?.LeftSeat is { } left && !_leaving.Exists(l => l.Seat == left)) _leaving.Add((left, _clock));
        // A ride says itself that it is over, unless it broke off in the middle.
        if (one.Ride is not { Over: true }) host.Tell(one.Who, DragonRideView.Nothing);
        if (one.Ride is not { } ride) return;
        host.Ended(one.Who, ride.End);
        // They were taken up for nothing.
        if (ride.End == RideEnd.NeverSat && one.Takes is null) host.Put(one.Who, one.Home);
        if ((ride.Kept ? StableReply.Done("own-dragon/yours") : Says(ride.End)) is { } line) host.Answer(one.Who, line);
    }

    private static StableReply? Says(RideEnd how) => how switch
    {
        RideEnd.Tamed => StableReply.Done("dragon-ride/tamed"),
        RideEnd.Thrown => StableReply.No("dragon-ride/thrown"),
        RideEnd.NeverSat => StableReply.No("dragon-ride/no-seat"),
        _ => null,
    };
}
