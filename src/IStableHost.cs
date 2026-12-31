// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="HorseKeeper"/> needs of the game beside Kiln.Pets. Tests put their own in its place.</summary>
internal interface IStableHost
{
    /// <summary>The next step of the server.</summary>
    Task NextStep();
    /// <summary>A server world runs here and its records can be read.</summary>
    bool Ready { get; }
    HorseRules Rules { get; }
    DateTime UtcNow { get; }
    /// <summary>The character a player in game plays; none when it isn't known (yet).</summary>
    CharacterKey CharacterOf(EntityId player);
    PlayerRef RefOf(EntityId player);
    /// <summary>Every player in game.</summary>
    IEnumerable<EntityId> InGame { get; }
    /// <summary>The player in game with this character, or <see cref="EntityId.None"/>.</summary>
    EntityId PlayerOf(CharacterKey character);
    HorseRecord RecordOf(CharacterKey character);
    StableRecord StableOf(CharacterKey character);
    WorldPosition? PositionOf(EntityId entity);
    /// <summary>Who sits on the horse, or <see cref="EntityId.None"/>.</summary>
    EntityId RiderOf(EntityId horse);
    /// <summary>Puts a player who stands beside the horse into its saddle.</summary>
    StableReply Mount(EntityId player, EntityId horse);
    /// <summary>Gets whoever rides it off its back. They read <paramref name="why"/>.</summary>
    void EndRide(EntityId horse, StableReply why);
    /// <summary>Open sky or a high enough roof above the player: a horse of this coat fits there. True when it can't be told.</summary>
    bool RoomFor(EntityId player, string coat);
    /// <summary>Alive, and not swimming. True when it can't be told.</summary>
    bool OnTheirFeet(EntityId player);
    /// <summary>Whether the player is off the ground (<see cref="IShelterHost.AirOf"/>).</summary>
    OwnerAir? AirOf(EntityId player);
    /// <summary>Whether the game works this body: it puts one to sleep that no player is near. Null when it can't be told.</summary>
    bool? IsAwake(EntityId horse);
    /// <summary>It stands still only because its owner is indoors or in the air (<see cref="HorseShelter"/>).</summary>
    bool WaitsOutside(PetId pet);
    void OwnerOrdered(PetId pet);
    /// <summary>Sets a body's health to a share (0 to 1) of its maximum.</summary>
    void SetHealthShare(EntityId horse, double share);
    /// <summary>The next body made for this player shall gallop up from a distance, or stand at <paramref name="at"/>, facing
    /// <paramref name="yaw"/> or its owner. False when there is no good place to gallop from: then it stands where Kiln.Pets makes it.</summary>
    Task<bool> ExpectBody(EntityId player, string livery, WorldPosition? at, double? yaw = null);
    void ForgetExpected(EntityId player);
    /// <summary>Kiln.Pets has named whose body this is. Places it if its arrival waited on that.</summary>
    void BodyArrived(EntityId player, EntityId horse, string livery) { }
    EntityTransform? TransformOf(EntityId entity);
    void Tell(EntityId player, StableReply line);
    void Warn(string message);
    void Info(string message);
    IArmorHost Armors { get; }
    HorseModels Looks { get; }
    /// <summary>Has every player's game draw this body with another model, until the body is gone; null: with its creature's own again. False:
    /// this Kiln can't do that.</summary>
    bool SetLook(EntityId horse, Guid? model);
    /// <summary>This Kiln can make a wild horse's body its owner's (<see cref="TakeBody"/>), and draw it with a saddle on.</summary>
    bool TakesBodies { get; }
    /// <summary>The body becomes that of this horse, which has none. Refused, it is as it was.</summary>
    /// <param name="keepHealth">True: keep the living body's health (wild taming). False: keep the pet's saved health (home handover).</param>
    Task<PetResult> TakeBody(PlayerRef owner, PetId pet, EntityId body, bool keepHealth = true);
}

/// <summary>Horse armour in the bags of the players, by its key (<see cref="HorseArmors"/>), and the disk that keeps both.</summary>
internal interface IArmorHost
{
    /// <summary>This armour is an item here, so it can leave a horse.</summary>
    bool IsItem(string armor);
    /// <summary>Those in a player's bag, each as often as they have it. Null when it can't be told.</summary>
    IReadOnlyList<string>? Carried(EntityRef player);
    /// <summary>Takes one out of the bag of that session. The same request never takes a second one, also after a restart. False: nothing
    /// happened. Null: it isn't known whether the item is gone.</summary>
    Task<bool?> Take(EntityRef player, string armor, Guid request);
    /// <summary>Puts one into the bag of that session. False: nothing happened, as a rule because there is no room or the session ended.</summary>
    Task<bool> Give(EntityRef player, string armor);
    /// <summary>Has the game write the world now, and with it the characters of all players. Over when that is done, or takes too long; true
    /// when it is done.</summary>
    Task<bool> Save();
}

/// <summary>What a horse has on: one object for all who know its body, so that a change reaches each of them.</summary>
internal sealed class Worn(string? armor)
{
    internal string? Armor { get; set; } = armor;
    /// <summary>It is drawn with nothing on, not even a saddle (<see cref="HorseModels.IsBare(string, string?)"/>).</summary>
    internal bool Bare { get; set; }
}

/// <summary>A horse's body in the world and whose it is.</summary>
/// <param name="Gifts">What it was born with; null for an average horse.</param>
/// <param name="Id">Which of its owner's horses it is (<see cref="TamedHorse.Id"/>).</param>
/// <param name="Worn">What it wears; null when that isn't known.</param>
/// <param name="WasWild">It is the body of a wild horse that was tamed: its creature's own look has no saddle.</param>
internal readonly record struct HorseBody(EntityId Horse, CharacterKey Owner, PetId Pet, string Livery, HorseGifts? Gifts = null, Guid Id = default, Worn? Worn = null, bool WasWild = false, Func<CareFactors>? Care = null)
{
    /// <summary>Which animal it is: its coat says so.</summary>
    internal Mount Mount { get; } = Mounts.Of(Livery);
    internal HeatStore? Heat { get; } = Mounts.Of(Livery).Heat is null ? null : new();
    internal HorseNumbers Numbers
    {
        get
        {
            var own = HorseNumbers.Of(Gifts, Mount);
            return Care is null ? own : own.WithCare(Care(), Mount.Flies);
        }
    }
    /// <summary>The creature its body was made as. A tamed one keeps the body it had in the herd, and Kiln takes the gaits of no other creature for it.</summary>
    internal string Creature => WasWild ? WildKinds.CreatureOf(Livery) : HorseKinds.CreatureOf(Livery);
    /// <summary>Whoever rides it sits on its bare back.</summary>
    internal bool IsBare => Worn is { Bare: true };
    /// <summary>How much it takes, by what it was born with and what it wears: 1 is an average horse in the armour of tier 4.</summary>
    internal double Toughness(HorseRules rules) => Numbers.Health * (Worn is null ? 1 : HorseArmors.Toughness(Worn.Armor, Livery, rules));
}
