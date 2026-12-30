// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The one door to a player's horses for the window and the commands. Server side, on the tick thread. Every call answers with a
/// line for the player (<see cref="StableReply"/>); none throws for something a player can do. Awaited on the tick thread, a call comes
/// back there.
/// </summary>
internal static class Stable
{
    private static HorseKeeper? s_keeper;

    /// <summary>The mod opens the stable when it loads, and closes it with null.</summary>
    internal static void Open(HorseKeeper? keeper)
    {
        if (s_keeper is { } old)
        {
            old.Changed -= Raise;
            old.SetFree -= Freed;
        }
        s_keeper = keeper;
        if (keeper is null) return;
        keeper.Changed += Raise;
        keeper.SetFree += Freed;
    }

    /// <summary>The server can keep horses now. When not, <paramref name="why"/> says it in words.</summary>
    internal static bool Ready(out StableReply why)
    {
        var ready = s_keeper is { Ready: true };
        why = ready ? StableReply.Done("") : NotReady;
        return ready;
    }

    /// <summary>The horse whose turn it is comes: where horses needn't be tamed the first call gives the player one, a horse at home gallops up, one that waits or is far comes here, one
    /// right beside the player takes them into the saddle, a fallen one that has rested is brought home healed in part.</summary>
    internal static Task<StableReply> Call(EntityId player) => s_keeper?.Call(player) ?? Closed;

    /// <summary>This horse comes, and from now on it is the one for everything here that names none. The one that was out goes home.</summary>
    internal static Task<StableReply> Call(EntityId player, Guid horse) => s_keeper?.Call(player, horse) ?? Closed;

    internal static Task<StableReply> SendHome(EntityId player) => s_keeper?.SendHome(player) ?? Closed;
    internal static bool NeedsSendHome(EntityId player)
    {
        try { return s_keeper?.NeedsSendHome(player) ?? false; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }
    internal static Task<StableReply> SendHomeWhenFree(EntityId player, Func<bool>? stillWanted = null) =>
        s_keeper?.SendHomeWhenFree(player, stillWanted) ?? Closed;
    internal static Task<StableReply> Follow(EntityId player) => s_keeper?.Follow(player) ?? Closed;
    internal static Task<StableReply> Stay(EntityId player) => s_keeper?.Stay(player) ?? Closed;

    /// <summary>Helps a fallen horse up. The player stands beside it for a moment; the answer comes when it is over.</summary>
    internal static Task<StableReply> Revive(EntityId player) => s_keeper?.Revive(player) ?? Closed;

    /// <summary>Names the horse. An empty name takes the name away.</summary>
    internal static StableReply Rename(EntityId player, string? name) => s_keeper?.Rename(player, name) ?? NotReady;

    internal static StableReply Rename(EntityId player, string? name, Guid horse) => s_keeper?.Rename(player, name, horse) ?? NotReady;

    /// <summary>The horse leaves its owner for good (<see cref="SetFree"/>).</summary>
    internal static Task<StableReply> Free(EntityId player, Guid horse) => s_keeper?.Free(player, horse) ?? Closed;

    /// <summary>Only where horses needn't be tamed: gives the horse another coat (<see cref="Liveries"/>). Name, wounds and order stay.</summary>
    internal static Task<StableReply> SetLivery(EntityId player, string livery) => s_keeper?.SetLivery(player, livery) ?? Closed;

    /// <summary>Puts an armour from the player's bag on this horse, or takes off what it wears (null) (<see cref="HorseKeeper.Dress"/>).</summary>
    internal static Task<StableReply> Dress(EntityId player, Guid horse, string? armor) => s_keeper?.Dress(player, horse, armor) ?? Closed;

    /// <summary>The same for their tamed dragon (<see cref="HorseKeeper.DressDragon"/>).</summary>
    internal static Task<StableReply> DressDragon(EntityId player, TamedDragon hers, string? armor) => s_keeper?.DressDragon(player, hers, armor) ?? Closed;

    /// <summary>An armour that is theirs again (<see cref="HorseKeeper.Returns"/>).</summary>
    internal static StableReply? Returns(EntityId player, string armor) => s_keeper is { } keeper ? keeper.Returns(player, armor) : StableReply.No(DragonArmor.Busy);

    /// <summary>The dragon's armour a player has to put on her.</summary>
    internal static IReadOnlyList<ArmorChoice> DragonArmorsOf(EntityId player)
    {
        try { return s_keeper?.DragonArmorsOf(player) ?? []; }
        catch (KilnUnavailableException) { return []; }
    }

    /// <summary>A line for somebody a herd ran from, the first time (<see cref="HorseKeeper.HintAboutHerds"/>).</summary>
    internal static StableReply HintAboutHerds(EntityId player) => s_keeper?.HintAboutHerds(player) ?? StableReply.Done("");

    /// <summary>To try out how a horse looks as another one (<see cref="HorseKeeper.TryLook"/>).</summary>
    internal static StableReply TryLook(EntityId player, string words) => s_keeper?.TryLook(player, words) ?? NotReady;

    /// <summary>The armours a player has for their horses. Never throws.</summary>
    internal static IReadOnlyList<ArmorChoice> ArmorsOf(EntityId player)
    {
        try { return s_keeper?.ArmorsOf(player) ?? []; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }

    /// <summary>The player's horse now. Never throws; <see cref="HorseState.None"/> when there is none or nothing can be read.</summary>
    internal static HorseState StateOf(EntityId player)
    {
        try { return s_keeper?.StateOf(player) ?? HorseState.None; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return HorseState.None; }
    }

    /// <summary>All horses of the player, in the order they came. Never throws.</summary>
    internal static IReadOnlyList<HorseState> HorsesOf(EntityId player)
    {
        try { return s_keeper?.HorsesOf(player) ?? []; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }

    /// <summary>Whether the player has a horse; null while it can't be told. Never throws.</summary>
    internal static bool? HasHorse(EntityId player)
    {
        try { return s_keeper?.HasHorse(player); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    /// <summary>There is a stall for one more horse: to be asked before a taming begins.</summary>
    internal static StableReply MayTame(EntityId player) => s_keeper?.MayTame(player) ?? NotReady;

    /// <summary>A wild horse is this player's now (<see cref="HorseKeeper.Take"/>). Refused, nothing has changed.</summary>
    internal static Task<TameResult> Take(PlayerRef owner, WildHorse horse) => s_keeper?.Take(owner, horse) ?? Task.FromResult(new TameResult(NotReady));

    /// <summary>The same for one that is won while it carries them through the air (<see cref="HorseKeeper.Wins"/>): its number there, or null.</summary>
    internal static Guid? Wins(EntityId player, WildHorse horse) => s_keeper?.Wins(player, horse);

    /// <summary>A player set a horse free; it is nobody's by now. The place is where it stood and the way it faced, in degrees, or its owner's
    /// place and null when it was at home.</summary>
    internal static event Action<TamedHorse, WorldPosition, double?>? SetFree;

    /// <summary>For admins: gives a player one more horse, or takes one away for good (without <paramref name="horse"/> the one whose turn it is).</summary>
    internal static Task<StableReply> Give(EntityId player, string? coat = null, HorseGifts? gifts = null) => s_keeper?.Give(player, coat, gifts) ?? Closed;
    /// <summary>For admins, to try one out: an animal in this coat comes to the player, one they have or a new one.</summary>
    internal static Task<StableReply> ToTry(EntityId player, string coat) => s_keeper?.ToTry(player, coat) ?? Closed;
    internal static Task<StableReply> Remove(EntityId player, Guid? horse = null) => s_keeper?.Remove(player, horse) ?? Closed;

    /// <summary>Something <see cref="StateOf"/> shows changed for this player (in game). Health and distance change without it.</summary>
    internal static event Action<EntityId>? Changed;

    /// <summary>Feeds the player's nearest mount by hand.</summary>
    internal static Func<EntityId, Task<StableReply>>? FeedNearest { get; set; }
    internal static Task<StableReply> Feed(EntityId player) => FeedNearest?.Invoke(player) ?? Closed;

    /// <summary>Marks a runaway mount's ~150 m search area on the owner's map.</summary>
    internal static Func<EntityId, Guid, StableReply>? MarkRunawayArea { get; set; }
    internal static StableReply MarkRunaway(EntityId player, Guid mountId = default) => MarkRunawayArea?.Invoke(player, mountId) ?? NotReady;

    /// <summary>Stable places visible to a player, and giving or clearing a place from F10.</summary>
    internal static Func<EntityId, IReadOnlyList<PlaceEntry>>? PlacesOfPlayer { get; set; }
    internal static Func<EntityId, Guid, bool, PlaceEntry?>? PlaceOfMount { get; set; }
    internal static Func<EntityId, Guid, Guid, bool, StableReply>? AssignPlaceToMount { get; set; }
    internal static Func<EntityId, Guid, StableReply>? UnassignPlaceById { get; set; }
    internal static Func<EntityId, Guid, bool, bool, StableReply>? SetMountWandersAtHome { get; set; }

    internal static IReadOnlyList<PlaceEntry> PlacesOf(EntityId player)
    {
        try { return PlacesOfPlayer?.Invoke(player) ?? []; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }

    internal static PlaceEntry? PlaceOf(EntityId player, Guid mountId, bool isDragon)
    {
        try { return PlaceOfMount?.Invoke(player, mountId, isDragon); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    internal static StableReply AssignPlace(EntityId player, Guid placeId, Guid mountId, bool isDragon) =>
        AssignPlaceToMount?.Invoke(player, placeId, mountId, isDragon) ?? NotReady;

    internal static StableReply UnassignPlace(EntityId player, Guid placeId) =>
        UnassignPlaceById?.Invoke(player, placeId) ?? NotReady;

    internal static StableReply SetWanders(EntityId player, Guid mountId, bool isDragon, bool wanders) =>
        SetMountWandersAtHome?.Invoke(player, mountId, isDragon, wanders) ?? NotReady;

    internal static void Reset()
    {
        Open(null);
        (Changed, SetFree, FeedNearest, MarkRunawayArea) = (null, null, null, null);
        (PlacesOfPlayer, PlaceOfMount, AssignPlaceToMount, UnassignPlaceById, SetMountWandersAtHome) = (null, null, null, null, null);
    }

    private static void Raise(EntityId player) => Changed?.Invoke(player);
    private static void Freed(TamedHorse horse, WorldPosition at, double? yaw) => SetFree?.Invoke(horse, at, yaw);
    private static StableReply NotReady => StableReply.No("horse/not-ready");
    private static Task<StableReply> Closed => Task.FromResult(NotReady);
}
