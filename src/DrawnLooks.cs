// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>How far a horse's look is on this screen.</summary>
internal enum LookState
{
    /// <summary>What is drawn is what it should be.</summary>
    There,
    /// <summary>The game still loads it.</summary>
    Comes,
    /// <summary>This game can't draw it, and shows what it showed before.</summary>
    Refused,
}

/// <param name="Drawn">The model it is drawn with now.</param>
/// <param name="Chosen">The one the server asked for; empty when it is its creature's own.</param>
/// <param name="Why">Why this game can't draw it, in Kiln's words; empty otherwise.</param>
internal readonly record struct DrawnLook(Guid Drawn, Guid Chosen, LookState State, string Why = "");

/// <summary>What <see cref="DrawnLooks"/> needs of the running game. Tests put their own in its place.</summary>
internal interface ILookHost
{
    /// <summary>Whether this game can draw a horse in another look, and say which one it draws.</summary>
    bool Ready { get; }
    /// <summary>The horses this screen draws, and other creatures as well.</summary>
    IEnumerable<EntityId> Horses { get; }
    DrawnLook? Read(EntityId horse);
    /// <summary>Calls back in the step in which a horse is really drawn with another model.</summary>
    void Listen(Action<EntityId> drawn);
}

/// <summary>
/// What this screen really draws each horse in. The server only says what a horse wears; every player's game loads the model for itself and
/// changes it when it has it. An armour's light and effects go by this, or they would hang in the air around a bare horse.
/// </summary>
/// <param name="warns">The log. A look that stays away has its line there, once for each look: an armour that never came on said nothing to anybody.</param>
internal sealed class DrawnLooks(ILookHost host, HorseModels models, Action<string>? warns = null)
{
    /// <summary>Seconds a look may take to load until the log says so.</summary>
    internal const double LoadsFor = 10;
    /// <summary>Seconds between two looks. A change is heard of at once; this is for horses that come into sight or go out of it.</summary>
    internal const double LooksEvery = 0.25;
    /// <summary>Looks for which one that is no horse of ours is passed over, four to eight: its number can be another's by then, and there can be
    /// hundreds of them.</summary>
    private static int PassesOver(EntityId stranger) => 4 + (int)(stranger.Value % 5);

    private readonly Dictionary<EntityId, (string Armor, Mount Mount)> _on = [];
    private readonly Dictionary<EntityId, int> _strangers = [];
    private readonly ConcurrentDictionary<EntityId, Mount> _mounts = new();
    private readonly ConcurrentDictionary<Guid, bool> _refused = new();
    private readonly ConcurrentDictionary<EntityId, bool> _tack = new(), _nothing = new();
    private readonly Dictionary<EntityId, (Guid Look, double Seconds)> _comes = [];
    private readonly HashSet<(Guid, LookState)> _said = [];
    private double _wait;
    private bool _listens;

    /// <summary>A horse is drawn with this armour from now on; null: with none, or it isn't drawn any more.</summary>
    internal event Action<EntityId, string?>? Changed;

    internal string? ArmorOn(EntityId horse) => _on.TryGetValue(horse, out var look) ? look.Armor : null;
    /// <summary>Whether it is drawn in armour as a horse with wings.</summary>
    internal bool HasWings(EntityId horse) => _on.TryGetValue(horse, out var look) && look.Mount.Flies;
    /// <summary>Whether it is drawn in armour as a horse, with wings or without. The effects of an armour sit where they belong on that body (<see cref="ArmorRows"/>), and on no other.</summary>
    internal bool IsHorse(EntityId horse) => _on.TryGetValue(horse, out var look) && look.Mount.Armour is { Made.Count: 0 };

    /// <summary>Which animal this is, by its model: a player's game hears nothing else of that. Null for anything that isn't ours, and as long as it hasn't been looked at. Any thread.</summary>
    internal Mount? MountOf(EntityId horse) => _mounts.GetValueOrDefault(horse);
    /// <summary>Visible mounts currently known on this screen. Any thread.</summary>
    internal IEnumerable<EntityId> KnownMounts => _mounts.Keys;

    /// <summary>Whether it is drawn in saddle and bridle alone. Any thread.</summary>
    internal bool InTack(EntityId horse) => _tack.ContainsKey(horse);
    /// <summary>Whether it is drawn with nothing on, not even a saddle: a pegasus without an armour, or a wild one. Any thread.</summary>
    internal bool WearsNothing(EntityId horse) => _nothing.ContainsKey(horse);
    internal bool AnyWithoutArmor => !_tack.IsEmpty || !_nothing.IsEmpty;

    /// <summary>Whether this game has tried to draw such a horse and couldn't. Any thread.</summary>
    internal bool CantDraw(string coat, string armor) => !_refused.IsEmpty && models.ModelOn(coat, coat, armor) is { } look && _refused.ContainsKey(look);

    /// <summary>The tick thread, every step.</summary>
    internal void Step(double seconds)
    {
        if ((_wait -= seconds) > 0) return;
        _wait = LooksEvery;
        if (!host.Ready)
        {
            KeepOnly([]);
            return;
        }
        if (!_listens) host.Listen(Look);
        _listens = true;
        HashSet<EntityId> here = [.. host.Horses];
        foreach (var horse in here)
        {
            if (_strangers.TryGetValue(horse, out var passes) && passes > 0) _strangers[horse] = passes - 1;
            else Look(horse);
            if (warns is not null) Waits(horse, LooksEvery);
        }
        KeepOnly(here);
    }

    private void Waits(EntityId horse, double seconds)
    {
        if (!_mounts.ContainsKey(horse) || host.Read(horse) is not { State: not LookState.There } look)
        {
            _comes.Remove(horse);
            return;
        }
        var waited = _comes.TryGetValue(horse, out var one) && one.Look == look.Chosen ? one.Seconds + seconds : 0;
        _comes[horse] = (look.Chosen, waited);
        if (look.State == LookState.Comes && waited < LoadsFor || !_said.Add((look.Chosen, look.State))) return;
        warns!($"{horse} should look like {Named(look.Chosen)} and is still drawn as {Named(look.Drawn)}: " +
            (look.State == LookState.Comes ? $"this game has been loading it for {LoadsFor:0} seconds." : $"this game can't draw it ({(look.Why.Length > 0 ? look.Why : "Kiln gives no reason")})."));
    }

    private string Named(Guid model) => models.LookOf(model) is { } look ? $"{look.Coat} in {look.Armor}" : models.CoatOf(model) ?? (model == Guid.Empty ? "its creature's own model" : $"model {model}");

    private void KeepOnly(HashSet<EntityId> here)
    {
        foreach (var gone in _comes.Keys.Where(h => !here.Contains(h)).ToArray()) _comes.Remove(gone);
        foreach (var gone in _on.Keys.Where(h => !here.Contains(h)).ToArray()) Put(gone, null);
        foreach (var gone in _tack.Keys)
            if (!here.Contains(gone)) _tack.TryRemove(gone, out _);
        foreach (var gone in _nothing.Keys)
            if (!here.Contains(gone)) _nothing.TryRemove(gone, out _);
        foreach (var (gone, _) in _mounts)
            if (!here.Contains(gone)) _mounts.TryRemove(gone, out _);
        foreach (var gone in _strangers.Keys.Where(h => !here.Contains(h)).ToArray()) _strangers.Remove(gone);
    }

    private void Look(EntityId horse)
    {
        if (host.Read(horse) is not { } look)
        {
            _strangers[horse] = 1;          // perhaps it is only just coming
            Put(horse, null);
            _tack.TryRemove(horse, out _);
            _nothing.TryRemove(horse, out _);
            _mounts.TryRemove(horse, out _);
            return;
        }
        if ((models.CoatOf(look.Drawn) ?? models.CoatOf(look.Chosen)) is { } coat)
        {
            _strangers.Remove(horse);
            _mounts[horse] = Mounts.Of(coat);
        }
        else
        {
            _strangers[horse] = PassesOver(horse);
            _mounts.TryRemove(horse, out _);
        }
        if (look.State == LookState.Refused) _refused[look.Chosen] = true;
        else if (look.State == LookState.There) _refused.TryRemove(look.Chosen, out _);
        if (models.IsTack(look.Drawn)) _tack[horse] = true;
        else _tack.TryRemove(horse, out _);
        if (models.IsBare(look.Drawn)) _nothing[horse] = true;
        else _nothing.TryRemove(horse, out _);
        // One that comes into sight is made with its look at once, and there is nothing to see of it until that is loaded.
        Put(horse, look.State == LookState.Comes && look.Drawn == look.Chosen ? null : models.LookOf(look.Drawn));
    }

    private void Put(EntityId horse, (string Coat, string Armor)? look)
    {
        (string Armor, Mount Mount)? now = look is { } on ? (on.Armor, Mounts.Of(on.Coat)) : null;
        if (now is null ? !_on.ContainsKey(horse) : _on.TryGetValue(horse, out var before) && before == now) return;
        if (now is { } wears) _on[horse] = wears;
        else _on.Remove(horse);
        Changed?.Invoke(horse, look?.Armor);
    }
}
