// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The running game, for the horse on a player's HUD.</summary>
internal sealed class LiveHorseHud(LiveWorld world, NetChannel channel) : IHorseHudHost
{
    public IEnumerable<EntityId> Players => Capabilities.Is("kiln.players") ? Kiln.Players.All.Where(p => p.InGame).Select(p => p.Entity) : [];

    /// <summary>The ones in the wild, once there are any (<see cref="Kit.ShowWild"/>).</summary>
    internal WildHerds? Wild { get; set; }
    public (string Coat, double Share, HorseWind Wind)? JustWon(EntityId player) => Wild?.FlownBy(player);
    public HorseState StateOf(EntityId player) => Stable.StateOf(player);

    public EntityId MountOwnerOf(EntityId player)
    {
        foreach (var ride in world.Herd.Saddle.Rides)
            if (ride.Rider == player && ride.Snapshot.Status is RideStatus.Boarding or RideStatus.Active) return world.PlayerOf(ride.Horse.Owner);
        return EntityId.None;
    }

    public MountainHud MountainOf(EntityId player)
    {
        foreach (var ride in world.Herd.Saddle.Rides)
            if (ride.Rider == player && ride.Phase == RidePhase.Seated)
                return MountainHud.Of(ride, Settings.Rules);
        return Wild?.WonFlight(player) is { } flight ? MountainHud.JustWon(Settings.Rules, flight) : default;
    }

    public HorseWind? WindOf(EntityId horse) => world.Herd.Winds.Of(horse);
    public bool Tires => Settings.Rules.HorsesTire;
    public CareRules CareRules => Settings.Rules.Care;
    public string? ClipOf(EntityId horse) => world.Herd.Manners.DoingOf(horse);
    public bool Comes(EntityId horse) => world.Herd.Arrival.Comes(horse);
    public bool Fights(EntityId horse) => PetOf(horse) is { } pet && world.Herd.Guard.Fights(pet);
    public bool WaitsOutside(EntityId horse) => PetOf(horse) is { } pet && world.Herd.Shelter.WaitsOutside(pet);

    private PetId? PetOf(EntityId horse)
    {
        foreach (var body in world.Herd.Keeper.Bodies)
            if (body.Horse == horse) return body.Pet;
        return null;
    }

    public bool Send(EntityId player, HorseHudMessage message)
    {
        try { return channel.SendTo(player, message); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }
}
