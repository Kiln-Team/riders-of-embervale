// SPDX-License-Identifier: MIT
// The server's half of the horse's HUD panel: it decides which player sees which horse and tells their game when something changes.
using Kiln;

namespace WarHorse;

/// <summary>What the panel's server side asks about players and horses.</summary>
internal interface IHorseHudHost
{
    IEnumerable<EntityId> Players { get; }
    HorseState StateOf(EntityId player);
    /// <summary>The one this player flies that was wild a moment ago and is theirs, but isn't anybody's to call before they are down with it (<see cref="WildHerds.FlownBy"/>).</summary>
    (string Coat, double Share, HorseWind Wind)? JustWon(EntityId player) => null;
    /// <summary>The owner of the horse this player sits on, or none on foot.</summary>
    EntityId MountOwnerOf(EntityId player);
    HorseWind? WindOf(EntityId horse);
    MountainHud MountainOf(EntityId player) => default;
    bool Tires { get; }
    /// <summary>Current care rules, for packing low-need riding warnings.</summary>
    CareRules CareRules => CareRules.Off;
    /// <summary>The clip of what it does of itself, or null (<see cref="HorseManners.DoingOf"/>).</summary>
    string? ClipOf(EntityId horse);
    bool Fights(EntityId horse);
    /// <summary>It runs up to its owner after a call.</summary>
    bool Comes(EntityId horse);
    /// <summary>It waits where its owner went inside.</summary>
    bool WaitsOutside(EntityId horse);
    /// <summary>False when the player has no War Horse in their game, or left.</summary>
    bool Send(EntityId player, HorseHudMessage message);
}

internal sealed class HorseHudServer(IHorseHudHost host)
{
    /// <summary>Seconds between two looks at a horse that is on somebody's screen, and at a player who sees none.</summary>
    internal const double LookEvery = 0.2, LookOutEvery = 1;
    /// <summary>Said again this often though nothing changed: the client takes a panel away that it hears nothing more about.</summary>
    internal const double AgainEvery = 2;
    /// <summary>The horse shows from here, and until it is a little farther: it trots after its owner at the edge of that.</summary>
    internal const double NearMetres = 40, FarMetres = 48;
    /// <summary>One that fell shows from farther away, for its owner has to find it.</summary>
    internal const double FallenMetres = 90;
    /// <summary>With less than this it is hurt, whatever else it does.</summary>
    internal const double HurtBelow = 0.35;

    private sealed class Seen
    {
        internal HorseHudMessage Last = HorseHudMessage.Nothing;
        internal double SaidAt = double.NegativeInfinity;
    }

    private readonly Dictionary<EntityId, Seen> _seen = [];
    private double _now, _nextLook, _nextLookOut;

    /// <summary>How many players have a panel now.</summary>
    internal int Showing => _seen.Count;

    internal void Tick(double seconds)
    {
        _now += seconds;
        if (_now < _nextLook) return;
        _nextLook = _now + LookEvery;
        var everyone = _now >= _nextLookOut;
        if (everyone)
        {
            _nextLookOut = _now + LookOutEvery;
            var here = host.Players.ToHashSet();
            foreach (var gone in _seen.Keys.Where(p => !here.Contains(p)).ToArray()) _seen.Remove(gone);
            foreach (var player in here) Tell(player);
        }
        else foreach (var player in _seen.Keys.ToArray()) Tell(player);
    }

    /// <summary>Something happened to this player's horse, or to a ride of theirs: they see it at once.</summary>
    internal void Look(EntityId player)
    {
        if (!player.IsNone) Tell(player);
    }

    /// <summary>The world ends: entity ids mean nothing in the next one.</summary>
    internal void Reset()
    {
        _seen.Clear();
        (_nextLook, _nextLookOut) = (_now, _now);
    }

    private void Tell(EntityId player)
    {
        var known = _seen.GetValueOrDefault(player);
        var message = Of(player, known?.Last.Mode == HorseHudMode.Near);
        if (message.Mode == HorseHudMode.None)
        {
            if (known is null) return;
            _seen.Remove(player);
            host.Send(player, message);
            return;
        }
        known ??= new Seen();
        if (message == known.Last && _now - known.SaidAt < AgainEvery) return;
        if (!host.Send(player, message))
        {
            _seen.Remove(player);
            return;
        }
        (known.Last, known.SaidAt) = (message, _now);
        _seen[player] = known;
    }

    /// <summary>What this player's screen shows now. <paramref name="shown"/>: the panel of a horse nearby is up.</summary>
    internal HorseHudMessage Of(EntityId player, bool shown = false)
    {
        if (host.JustWon(player) is { } won)
            return Message(HorseHudMode.Riding, HorseDoing.Follows, "", won.Coat, null, won.Share, won.Wind) with { Mountain = host.MountainOf(player) };
        if (host.MountOwnerOf(player) is { IsNone: false } mountOf &&
            host.StateOf(mountOf) is { Where: HorseWhereabouts.Ridden } mount && mount.Rider == player)
            return Message(HorseHudMode.Riding, mount, HorseDoing.Follows) with { Mountain = host.MountainOf(player) };

        // Also in the moment in which a friend's horse falls or goes home under them: that one is its owner's to look after.
        var state = host.StateOf(player);
        if (state.Distance is not { } metres) return HorseHudMessage.Nothing;  // at home, or none
        var reach = state.IsDowned ? FallenMetres : NearMetres;
        if (metres > (shown ? reach * FarMetres / NearMetres : reach)) return HorseHudMessage.Nothing;
        return Message(HorseHudMode.Near, state, DoingOf(state));
    }

    private HorseHudMessage Message(HorseHudMode mode, HorseState state, HorseDoing doing)
    {
        // Down it has nothing left, whatever its record says it will get up with.
        var needs = mode == HorseHudMode.Riding && !state.IsDowned ? HorseHudMessage.PackNeeds(state.Care, host.CareRules) : (byte)0;
        return Message(mode, doing, state.Name ?? "", state.Livery, state.Armor, state.IsDowned ? 0 : ShareOf(state), state.IsDowned ? null : host.WindOf(state.Horse), needs);
    }

    private HorseHudMessage Message(HorseHudMode mode, HorseDoing doing, string name, string coat, string? armor, double health, HorseWind? wind, byte needFlags = 0) => new()
    {
        Mode = mode,
        Doing = doing,
        Name = name,
        Livery = coat,
        Bare = HorseModels.Made.IsBare(coat, armor),
        Health = HorseHudMessage.Pack(health),
        Tires = host.Tires && wind is not null,
        Wind = HorseHudMessage.Pack(host.Tires ? wind?.Share ?? 1 : 1),
        Spent = host.Tires && wind is { Spent: true },
        Back = HorseHudMessage.Pack(wind?.Back ?? HorseWind.BackAt),
        NeedFlags = needFlags,
    };

    private static double ShareOf(HorseState state) => state.HealthMax > 0 ? (double)state.Health / state.HealthMax : 1;

    /// <summary>The one word its owner reads. What needs them comes first, what it does of its own last.</summary>
    internal HorseDoing DoingOf(HorseState state)
    {
        if (state.IsDowned) return HorseDoing.Down;
        if (state.Where == HorseWhereabouts.Ridden) return HorseDoing.WithFriend;
        if (state.GoesHome) return HorseDoing.GoesHome;
        var clip = host.ClipOf(state.Horse);
        if (clip == HorseClips.Rise) return HorseDoing.GetsUp;
        if (state.Order == HorseOrder.Defend || host.Fights(state.Horse)) return HorseDoing.Fights;
        if (host.Comes(state.Horse)) return HorseDoing.Comes;
        if (ShareOf(state) < HurtBelow) return HorseDoing.Hurt;
        if (clip == HorseClips.Winded || host.Tires && host.WindOf(state.Horse) is { Spent: true }) return HorseDoing.Rests;
        if (clip == HorseClips.Graze) return HorseDoing.Grazes;
        return state.Order == HorseOrder.Stay || host.WaitsOutside(state.Horse) ? HorseDoing.Waits : HorseDoing.Follows;
    }
}
