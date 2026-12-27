// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// A wild horse that is tamed lives on in the body it has: nothing goes and nothing comes in its place.
internal sealed partial class HorseKeeper
{
    /// <summary>Bodies of wild horses that are somebody's own now, or are just becoming it. Kiln.Pets may say later than its answer that one is there.</summary>
    private readonly HashSet<EntityId> _wild = [];

    /// <summary>
    /// The wild body becomes the horse's own where it stands. The herds let go of it and Kiln.Pets takes it in the same step, so nobody else has it
    /// in between. False: it is a wild one again, and this horse needs a body made for it.
    /// </summary>
    private async Task<bool> InItsOwnBody(PlayerRef who, PetId pet, WildHorse wild)
    {
        if (!host.TakesBodies || wild.HandOver?.Invoke() is not { } takesBack) return false;
        _wild.Add(wild.Body);
        try
        {
            var taken = await host.TakeBody(who, pet, wild.Body);
            if (!taken.Ok) host.Info($"A tamed horse gets a new body, Kiln didn't take the one it had: {taken.Reason}");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { host.Warn($"A tamed horse gets a new body, Kiln couldn't take the one it had: {e}"); }
        // What counts is whose it is now, not what was said of it.
        var theirs = PetDesk.Get(pet) is { } now && now.Body.Id == wild.Body;
        if (theirs) return true;
        _wild.Remove(wild.Body);
        takesBack();
        return false;
    }

    /// <summary>To the game this body is still wildlife, and Kiln sends no wildlife at a foe. The next one it gets is a war horse's.</summary>
    private bool FightsLater(EntityId body) => _wild.Contains(body) && host.Rules.HorseDefendsOwner;

    /// <summary>The model for a body of ours; null when it has that one already.</summary>
    private Guid? LookFor(HorseBody body, string coat, string? armor) =>
        body.WasWild ? HorseModels.IdOf(host.Looks.NameOf(coat, armor)) : host.Looks.ModelOn(body.Livery, coat, armor);
}
