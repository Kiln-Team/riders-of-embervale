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
    internal HorseFetch Fetch { get; }
    internal HorseArrival Arrival { get; }
    internal HorseManners Manners { get; }
    internal HorseWinds Winds { get; }

    internal Herd(IStableHost stable, ISaddleHost saddle, ISaddleCombatHost combat, IHorseGuardHost guard, IShelterHost shelter,
        IArrivalHost arrival, IMannersHost manners, Logger log, Random? random = null)
    {
        Keeper = new HorseKeeper(stable, log);
        Combat = new SaddleCombatEngine(combat);
        Saddle = new SaddleCoordinator(saddle, Combat, log);
        Guard = new HorseGuard(guard, saddle.Blows, log, Saddle.WaitsOf, () => Saddle.SharedAils);
        Shelter = new HorseShelter(shelter);
        Fetch = new HorseFetch(stable, Keeper);
        Arrival = new HorseArrival(arrival, log);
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
            Manners.Add(body);
        };
        Keeper.BodyWent += body =>
        {
            Arrival.Finish(body.Horse);
            Guard.Remove(body);
            Shelter.Remove(body);
            Manners.Remove(body);
            Saddle.Withdraw(body.Horse);
            Winds.Remove(body, Keeper.Comes(body.Owner));
        };
        Keeper.GotUp += Manners.Rise;
        Keeper.Attacking += Manners.Attend;
        Guard.Attacking += Manners.Attend;
        Keeper.Wanted += horse =>
        {
            Guard.Yield(horse);
            Manners.Attend(horse);
        };
        Saddle.Boarding += horse =>
        {
            Guard.Yield(horse);
            Manners.Attend(horse);
        };
        // No horse gallops through deep water.
        Saddle.Floating += Arrival.Finish;
        Keeper.Falling += body =>
        {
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
        Saddle.Tick(tick);
        Arrival.Tick(tick.DeltaSeconds);
        Guard.Tick(tick.DeltaSeconds);
        Shelter.Tick(tick.DeltaSeconds);
        Fetch.Tick(tick.DeltaSeconds);
        Keeper.Tick(tick.DeltaSeconds);
        Winds.Tick(tick.DeltaSeconds);
        Manners.Tick(tick);
    }

    /// <summary>The world ends, or the mod unloads. Players first: each gets their body, camera and keys back.</summary>
    internal void Reset()
    {
        Saddle.Reset();
        Arrival.Reset();
        Guard.Reset();
        Shelter.Reset();
        Fetch.Reset();
        Manners.Reset();
        Keeper.Reset();
        Winds.Reset();
    }
}
