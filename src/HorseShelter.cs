// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Whether a horse's owner has the ground under their feet. Falls: a jump is one too.</summary>
internal enum OwnerAir { No, Falls, Flies }

internal interface IShelterHost
{
    /// <summary>A roof or rock close above the player, too low for this animal. Null when it can't be told now.</summary>
    bool? UnderLowRoof(EntityId player, Mount mount);
    /// <summary>Whether the player is off the ground, as the game itself sees it. Null when it can't be told now.</summary>
    OwnerAir? AirOf(EntityId player);
    WorldPosition? PositionOf(EntityId entity);
    EntityId PlayerOf(CharacterKey character);
    EntityId RiderOf(EntityId horse);
    PetOrder? OrderOf(HorseBody horse);
    void Order(HorseBody horse, PetOrder order);
}

/// <summary>
/// The horse waits where its owner can't be followed: outside while they are in a house or a tunnel, on the ground while they glide, fly or
/// fall a long way. Kiln.Pets puts a pet that finds no way beside its owner after a few seconds: for a horse that means standing in the
/// kitchen, or falling out of the sky again and again. Its owner still told it to follow, and that is what the window shows.
/// </summary>
internal sealed class HorseShelter(IShelterHost host)
{
    private const double LookEvery = 0.75;
    /// <summary>Looks in a row that must agree: a doorway or a tree house plank doesn't stop the horse.</summary>
    private const int Sure = 2;
    /// <summary>Metres a second downwards, from one look to the next. A jump never gets there; two looks in a row are a fall of some 15 m.</summary>
    private const double FallsFast = 6;

    private sealed class Look
    {
        internal int Away, Back;
        internal bool Waits, WaitsBelow;
        internal double? Height;
    }

    private readonly Dictionary<PetId, (HorseBody Body, Look Look)> _horses = [];
    private double _since;

    internal void Add(HorseBody body) => _horses[body.Pet] = (body, new Look());
    internal void Remove(HorseBody body) => _horses.Remove(body.Pet);
    internal void Reset() => _horses.Clear();

    /// <summary>The horse stands still only because its owner is indoors or in the air.</summary>
    internal bool WaitsOutside(PetId pet) => _horses.TryGetValue(pet, out var h) && h.Look.Waits;

    /// <summary>The owner gave an order themselves: theirs counts from now on.</summary>
    internal void Forget(PetId pet)
    {
        if (_horses.TryGetValue(pet, out var h)) (h.Look.Waits, h.Look.WaitsBelow, h.Look.Away, h.Look.Back) = (false, false, 0, 0);
    }

    internal void Tick(double seconds)
    {
        _since += seconds;
        if (_since < LookEvery) return;
        var passed = _since;
        _since = 0;
        // A copy: an order can take a horse away, when it is far off and comes to its owner as a new body.
        foreach (var (body, look) in _horses.Values.ToArray())
        {
            var owner = host.PlayerOf(body.Owner);
            var height = owner.IsNone ? null : host.PositionOf(owner)?.Y;
            var fell = (look.Height - height) / passed;
            look.Height = height;
            if (owner.IsNone || !host.RiderOf(body.Horse).IsNone) continue;

            var above = Above(host.AirOf(owner), look, fell);
            if (above is { } up) look.WaitsBelow = up && look.Waits;
            // Either is reason enough. Only when neither can be is the owner back.
            var away = above == true ? true : host.UnderLowRoof(owner, body.Mount) switch { true => true, false => above, null => null };
            if (away is not { } gone) continue;

            var order = host.OrderOf(body);
            // Counted only while it follows: called or told to follow meanwhile, or our word didn't get through, it is told again.
            look.Away = gone && order == PetOrder.Follow ? look.Away + 1 : 0;
            look.Back = gone ? 0 : look.Back + 1;
            if (look.Away >= Sure)
            {
                (look.Waits, look.WaitsBelow, look.Away) = (true, above == true, 0);
                host.Order(body, PetOrder.Stay);
            }
            else if (look.Waits && look.Back >= Sure)
            {
                if (order == PetOrder.Stay) host.Order(body, PetOrder.Follow);
                // An order can be skipped. Until it is seen to follow it still stands for our reason, not for its owner's.
                look.Waits = host.OrderOf(body) == PetOrder.Stay;
            }
        }
    }

    /// <summary>Whether the owner is up in the air for longer than a jump. A glider put away above the ground is no landing.</summary>
    private static bool? Above(OwnerAir? air, Look look, double? fell) => air switch
    {
        OwnerAir.Flies => true,
        OwnerAir.Falls => look.WaitsBelow || fell >= FallsFast,
        OwnerAir.No => false,
        _ => null,
    };
}
