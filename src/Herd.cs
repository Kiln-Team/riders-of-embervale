// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Everything the mod runs for the horses of one server world, wired together.</summary>
internal sealed class Herd
{
    internal HorseKeeper Keeper { get; }
    internal SaddleCoordinator Saddle { get; }
    internal SaddleCombatEngine Combat { get; }
    internal HorseGuard Guard { get; }
    internal HorseShelter Shelter { get; }
    internal HorseFollow? Follow { get; }
    internal HorseTrot? Trot { get; }
    internal HorseFetch Fetch { get; }
    internal HorseArrival Arrival { get; }
    internal HorseManners Manners { get; }
    internal HorseWinds Winds { get; }
    private readonly ISaddleHost _saddleHost;
    private readonly RisingAir _air;
    private readonly LiveWorld? _live;
    private readonly Ridge? _ridge = Mounts.All.FirstOrDefault(m => m.Air?.SoarsInAir == true)?.Air?.Soaring?.Ridge;

    internal Herd(IStableHost stable, ISaddleHost saddle, ISaddleCombatHost combat, IHorseGuardHost guard, IShelterHost shelter,
        IArrivalHost arrival, IMannersHost manners, Logger log, Random? random = null, IFollowHost? follow = null)
    {
        _saddleHost = saddle;
        _live = stable as LiveWorld;
        _air = saddle.Rules.RisingAir;
        Keeper = new HorseKeeper(stable, log);
        Combat = new SaddleCombatEngine(combat);
        Saddle = new SaddleCoordinator(saddle, Combat, log);
        Guard = new HorseGuard(guard, saddle.Blows, log, Saddle.WaitsOf, () => Saddle.SharedAils);
        Shelter = new HorseShelter(shelter);
        var followHost = follow ?? guard as IFollowHost;
        Follow = followHost is null ? null : new HorseFollow(followHost, Shelter.WaitsOutside, Guard.Fights);
        Fetch = new HorseFetch(stable, Keeper);
        Arrival = new HorseArrival(arrival, log);
        Trot = followHost is null ? null : new HorseTrot(followHost, body => Shelter.WaitsOutside(body.Pet) || Guard.Fights(body.Pet) ||
            Arrival.Comes(body.Horse) || Follow!.HasLease(body.Horse) || saddle.IsHorseDead(body.Horse));
        Manners = new HorseManners(manners, random ?? Random.Shared);
        Winds = new HorseWinds(() => saddle.Rules);
        Saddle.GetsUp = Manners.IsRising;
        Saddle.WindOf = Winds.Of;
        Manners.WindOf = Winds.Heard;

        Keeper.Defending = Guard.Fights;
        Keeper.BodyCame += body =>
        {
            Winds.Add(body);
            Saddle.Offer(body);
            Guard.Add(body);
            Shelter.Add(body);
            Follow?.Add(body);
            Trot?.Add(body);
            Manners.Add(body);
        };
        Keeper.BodyWent += body =>
        {
            Arrival.Finish(body.Horse);
            Follow?.Remove(body);
            Trot?.Remove(body);
            Guard.Remove(body);
            Shelter.Remove(body);
            Manners.Remove(body);
            Saddle.Withdraw(body.Horse);
            Winds.Remove(body, Keeper.Comes(body.Owner));
        };
        Keeper.GotUp += Manners.Rise;
        Keeper.Attacking += horse =>
        {
            Follow?.Yield(horse);
            Trot?.Yield(horse);
            Manners.Attend(horse);
        };
        Guard.Attacking += horse =>
        {
            Follow?.Yield(horse);
            Trot?.Yield(horse);
            Manners.Attend(horse);
        };
        Keeper.Wanted += horse =>
        {
            Follow?.Yield(horse);
            Trot?.Yield(horse);
            Guard.Yield(horse);
            Manners.Attend(horse);
        };
        Saddle.Boarding += horse =>
        {
            Follow?.Yield(horse);
            Trot?.Yield(horse);
            Guard.Yield(horse);
            Manners.Attend(horse);
        };
        // No horse gallops through deep water.
        Saddle.Floating += Arrival.Finish;
        if (Trot is not null) Saddle.Floating += Trot.Yield;
        Keeper.Falling += body =>
        {
            Follow?.Yield(body.Horse);
            Trot?.Yield(body.Horse);
            Guard.Yield(body.Horse);
            Saddle.HorseFell(body.Horse);
        };
        Keeper.Swallowed = Saddle.Swallowed;
        Keeper.LiesDown += (lying, owner) => Saddle.OfferHelp(lying, owner, Keeper.Revive, Keeper.AnimalOf(owner));
        Saddle.Dismounted += body =>
        {
            Shelter.Forget(body.Pet);
            _ = Keeper.AfterRide(body);
        };
        Saddle.LeftInTheAir += body =>
        {
            Shelter.Forget(body.Pet);
            _ = Keeper.FromTheAir(body);
        };
    }

    internal void Tick(SaddleTick tick)
    {
        _air.Step(_saddleHost, tick.DeltaSeconds, _ridge, _live);
        Saddle.Tick(tick);
        Arrival.Tick(tick.DeltaSeconds);
        Guard.Tick(tick.DeltaSeconds);
        Shelter.Tick(tick.DeltaSeconds);
        // Before the one that may take the reins: they need its own speeds.
        Trot?.Tick(tick.DeltaSeconds);
        Follow?.Tick(tick.DeltaSeconds);
        Fetch.Tick(tick.DeltaSeconds);
        Keeper.Tick(tick.DeltaSeconds);
        Winds.Tick(tick.DeltaSeconds);
        Manners.Tick(tick);
    }

    /// <summary>The world ends, or the mod unloads. Players first: each gets their body, camera and keys back.</summary>
    internal void Reset()
    {
        _air.Reset();
        Saddle.Reset();
        Arrival.Reset();
        Follow?.Reset();
        Trot?.Reset();
        Guard.Reset();
        Shelter.Reset();
        Fetch.Reset();
        Manners.Reset();
        Keeper.Reset();
        Winds.Reset();
    }
}
