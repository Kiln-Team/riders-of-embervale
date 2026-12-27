// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Kiln.Pets' requests as <see cref="HorseKeeper"/> uses them: a part of Kiln that is off on this server is a refusal like any
/// other, not an exception.</summary>
internal static class PetDesk
{
    internal static Task<PetResult> Grant(PlayerRef who, string definition) =>
        Capabilities.Is("pets.records") ? Pets.Grant(who, definition, PetRequest.New()) : Off("pets.records");

    internal static Task<PetResult> Release(PlayerRef who, PetId pet) =>
        Capabilities.Is("pets.records") ? Pets.Release(who, pet, PetRequest.New()) : Off("pets.records");

    internal static Task<PetResult> Summon(PlayerRef who, PetId pet) =>
        Capabilities.Is("pets.summon") ? Pets.Summon(who, pet, PetRequest.New()) : Off("pets.summon");

    internal static Task<PetResult> Dismiss(PlayerRef who, PetId pet) =>
        Capabilities.Is("pets.summon") ? Pets.Dismiss(who, pet, PetRequest.New()) : Off("pets.summon");

    // A horse that lies there can be helped up also where the rows for falling are off by now: Kiln.Pets itself knows best.
    internal static async Task<PetResult> Revive(PlayerRef who, PetId pet)
    {
        try { return await Pets.Revive(who, pet, PetRequest.New()); }
        catch (KilnUnavailableException) { return await Off("pets.downed"); }
    }

    internal static Task<PetResult> Order(PlayerRef who, PetId pet, PetOrder order, EntityId target = default) =>
        Capabilities.Is("pets.follow")
            ? Pets.Command(who, pet, order, target.IsNone ? EntityRef.None : EntityRef.Of(target), PetRequest.New())
            : Off("pets.follow");

    private static Task<PetResult> Off(string capability) => Task.FromResult(
        new PetResult(false, $"{nameof(PetRefusal.RecordsUnavailable)}: {capability} is off: {Capabilities.Why(capability)}", null, Guid.Empty, []));

    internal static PetSnapshot? Get(PetId pet)
    {
        try { return Pets.Get(pet); }
        catch (KilnUnavailableException) { return null; }
    }

    /// <summary>The character's horses: one, or for a moment two (<see cref="HorseKeeper"/>).</summary>
    internal static IReadOnlyList<PetSnapshot> HorsesOf(CharacterKey owner)
    {
        try { return [.. Pets.Of(owner).Where(p => p.Life != PetLife.Released && HorseKinds.LiveryOf(p.Definition) is not null)]; }
        catch (KilnUnavailableException) { return []; }
    }
}
