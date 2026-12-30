// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// What the horses are drawn with. A body comes with its coat and nothing on, and what it wears is put on it here.
internal sealed partial class HorseKeeper
{
    /// <summary>Bodies that had a look put on before Kiln.Pets said whose they are.</summary>
    private readonly HashSet<EntityId> _dressed = [];

    /// <summary>Metres from its owner, or from where it lay, in which Kiln.Pets makes a body.</summary>
    private const double MadeWithin = 8;

    /// <summary>
    /// The step in which a horse's body is made for its owner. Kiln.Pets says a few steps later that it is there (<see cref="Track"/>), and until
    /// then others would see it without what it wears.
    /// </summary>
    /// <param name="player">Who asked for it here; none when Kiln.Pets makes it by itself.</param>
    internal void Made(EntityId body, string coat, EntityId player, WorldPosition at)
    {
        if (player.IsNone) player = WhoseComes(coat, at);
        if (player.IsNone || host.CharacterOf(player) is not { IsNone: false } owner || RecordOf(owner).Livery != coat) return;
        if (LookOfNew(coat, host.StableOf(owner).TheChosen) is { } look && host.SetLook(body, look)) _dressed.Add(body);
    }

    /// <summary>Whether <paramref name="owner"/> is the only nearby player whose mount of <paramref name="coat"/> is being summoned at <paramref name="at"/>.</summary>
    internal bool OnlyBodyOf(EntityId owner, string coat, WorldPosition at) =>
        !Ready || WhoseComes(coat, at, spawningOnly: true) == owner;

    /// <summary>Kiln.Pets brings a horse back when its owner logs in, and gets a fallen one up where it lies. None when that can't be told.</summary>
    private EntityId WhoseComes(string coat, WorldPosition at, bool spawningOnly = false)
    {
        var whose = EntityId.None;
        foreach (var player in host.InGame)
        {
            if (host.CharacterOf(player) is not { IsNone: false, IsAccountOnly: false } key) continue;
            foreach (var pet in PetDesk.HorsesOf(key))
            {
                if (HorseKinds.LiveryOf(pet.Definition) != coat) continue;
                // A falling mount or a canceled revive also spawns a kiln.pets body (a lying decor one), which must never be taken for another's mount.
                if (pet.Transition == PetTransition.Downing)
                {
                    var lying = pet.RecoveryAnchor ?? (pet.Body.IsNone ? null : host.PositionOf(pet.Body.Id)) ?? host.PositionOf(player);
                    if (lying is null || lying.Value.DistanceTo(at) <= MadeWithin) return EntityId.None;
                    continue;
                }
                if (pet.Transition == PetTransition.None && pet.Life == PetLife.Downed && pet.Presence == PetPresence.RecoveryAnchor && pet.DownedBody.IsNone)
                {
                    if (pet.RecoveryAnchor is { } anchor && anchor.DistanceTo(at) <= MadeWithin) return EntityId.None;
                    continue;
                }
                if (!pet.Body.IsNone) continue;
                var near = pet.Transition switch { PetTransition.Spawning => host.PositionOf(player), PetTransition.Reviving => pet.RecoveryAnchor, _ => null };
                if (near is not { } there || there.DistanceTo(at) > MadeWithin) continue;
                if (!whose.IsNone) return EntityId.None;
                if (spawningOnly && pet.Transition != PetTransition.Spawning) return EntityId.None;
                whose = player;
            }
        }
        return whose;
    }

    /// <summary>The model for a body made by the creature of <paramref name="livery"/>; null when that has it already.</summary>
    private Guid? LookOfNew(string livery, TamedHorse? horse)
    {
        var (coat, armor) = ShownAs(livery, horse);
        return host.Looks.ModelOn(livery, coat, armor);
    }

    /// <summary>Kiln.Pets has said whose body this is. In the step it was made in it may have been taken for another one's, whose armour it has on then.</summary>
    private void DressBody(EntityId body, Guid? look)
    {
        var dressed = _dressed.Remove(body);
        if (look is not null || dressed) host.SetLook(body, look);
    }

    /// <summary>The coat and the armour a horse is drawn with: its own and what it wears, or what somebody tries out on it.</summary>
    private (string Coat, string? Armor) ShownAs(string coat, TamedHorse? horse) =>
        horse?.Look is { } tried && host.Looks.Find(tried, coat) is { } look ? look : (coat, horse?.Armor);

    /// <summary>What the last bodies that went had on: Kiln takes the body away first, and says after that that the horse fell.</summary>
    private readonly Queue<(EntityId Horse, string? Armor, DateTime At)> _wentIn = new();
    /// <summary>So long that counts: the game gives the number to another body one day.</summary>
    private static readonly TimeSpan WentJustNow = TimeSpan.FromSeconds(5);

    /// <summary>The armour this horse is seen in, or was as it fell; null: none, or it is no horse of anybody's.</summary>
    internal string? ArmorOn(EntityId horse)
    {
        foreach (var body in _bodies.Values)
            if (body.Horse == horse) return ArmorOn(body);
        return _wentIn.LastOrDefault(w => w.Horse == horse && host.UtcNow - w.At < WentJustNow).Armor;
    }

    /// <summary>Which animal a body of somebody's is; null for any other.</summary>
    internal Mount? MountOf(EntityId horse)
    {
        foreach (var body in _bodies.Values)
            if (body.Horse == horse) return body.Mount;
        return null;
    }

    /// <summary>Whether a body of somebody's is drawn with nothing on, not even a saddle.</summary>
    internal bool IsBare(EntityId horse)
    {
        foreach (var body in _bodies.Values)
            if (body.Horse == horse) return body.IsBare;
        return false;
    }

    private string? ArmorOn(HorseBody body) => ShownAs(body.Livery, host.StableOf(body.Owner).Find(body.Id)).Armor;

    private void WentIn(HorseBody body)
    {
        _wentIn.Enqueue((body.Horse, ArmorOn(body), host.UtcNow));
        if (_wentIn.Count > 8) _wentIn.Dequeue();
    }

    /// <summary>For one that may have another look on.</summary>
    private bool DressAgain(HorseBody body, TamedHorse? horse)
    {
        var (coat, armor) = ShownAs(body.Livery, horse);
        if (!host.SetLook(body.Horse, LookFor(body, coat, armor))) return false;
        if (body.Worn is { } worn) worn.Bare = host.Looks.IsBare(coat, armor);
        return true;
    }

    /// <summary>
    /// Shows a horse in another look, to try that out: the one this player rides, else their own that is out. It is only drawn so, on this body and
    /// on every one it gets, until it is asked for with no name, or something is put on it or taken off: then it looks as what it is and wears.
    /// </summary>
    internal StableReply TryLook(EntityId player, string words)
    {
        if (!Ready) return StableReply.No("horse/not-ready");
        var key = host.CharacterOf(player);
        HorseBody[] near = [.. _bodies.Values.Where(b => host.RiderOf(b.Horse) == player), .. _bodies.Values.Where(b => b.Owner == key)];
        if (near.Length == 0 || host.StableOf(near[0].Owner).Find(near[0].Id) is not { } horse) return StableReply.No("admin/look-none-out");
        var (body, before) = (near[0], horse.Look);
        var own = string.IsNullOrWhiteSpace(words);
        if (!own && host.Looks.Find(words, body.Livery) is null)
        {
            var armors = string.Join(", ", host.Looks.ArmorsOn(body.Livery));
            return StableReply.No("admin/looks", string.Join(", ", host.Looks.CoatsBeside(body.Livery)), armors.Length > 0 ? armors : "-").On(body.Mount);
        }
        horse.Look = own ? null : words.Trim();
        if (DressAgain(body, horse))
        {
            var (coat, armor) = ShownAs(body.Livery, horse);
            return (own ? StableReply.Done("admin/look-own") : StableReply.Done("admin/look-set", armor is null ? coat : $"{coat}-{armor}")).On(body.Mount);
        }
        horse.Look = before;
        return StableReply.No("admin/look-cant").On(body.Mount);
    }
}
