// SPDX-License-Identifier: MIT
// Her name and health at the top of the screen of everybody who is near while she fights. The game's own boss bar needs a boss part on her body, and Kiln makes no pet of a boss:
// she is to become somebody's pet, so the bar is the mod's (src/Kit/DragonBossPanel.cs) and the server says what is on it.
using Kiln;

namespace WarHorse;

/// <summary>What she is at, in a few words under her bar (i18n <c>dragon-boss/...</c>).</summary>
internal enum DragonBossSays : byte { None, Netted, Loose, InTheAir, Rage, Dazed, Down }

/// <summary>The server to one player: how the dragon that fights near them is.</summary>
/// <param name="Share">Of her full health, 0 to 1.</param>
/// <param name="Shows">False: the bar goes.</param>
/// <param name="Room">She is up and fighting (not under the net, not dazed) and this player is near: their camera gives her room (<see cref="CameraRoom"/>).</param>
internal readonly record struct DragonBossView(float Share, bool Shows, bool Room, DragonBossSays Says = DragonBossSays.None) : INetMessage<DragonBossView>
{
    public void Encode(NetWriter w) => w.Single(Share).Bool(Shows).Bool(Room).Byte((byte)Says);
    public static DragonBossView Decode(ref NetReader r) => new(r.Single(), r.Bool(), r.Bool(), (DragonBossSays)r.Byte());

    internal bool Sound => Share is >= 0 and <= 1 && Says <= DragonBossSays.Down;
}

/// <summary>What <see cref="DragonBossBar"/> asks the running game.</summary>
internal interface IBossHost
{
    /// <summary>Who is in the game, and where.</summary>
    IEnumerable<(EntityId Player, WorldPosition At)> Players();
    WorldPosition? Where(EntityId body);
    /// <summary>Of her full health; null: nobody can tell.</summary>
    float? Share(EntityId body);
    void Tell(EntityId player, DragonBossView view);
}

/// <summary>The server's side: who has the bar on their screen, and what it says.</summary>
internal sealed class DragonBossBar(IBossHost host)
{
    /// <summary>Metres from her within which the bar appears, and beyond which it goes again.</summary>
    internal const double Sees = 90, Loses = 110;
    /// <summary>Metres from her within which the camera gives her room, and beyond which it stops.</summary>
    internal const double RoomFrom = 40, RoomTo = 44;
    /// <summary>Seconds between two words while nothing changes, and while her health does. What she is at is said in the same step.</summary>
    internal const double Every = 1, Soonest = 0.25;

    private readonly Dictionary<EntityId, (double At, DragonBossView Said)> _told = [];
    private double _clock;

    /// <summary>At every step of the server while a hunt's dragon is there.</summary>
    internal void Step(EntityId body, HuntStage stage, double seconds, bool rages = false, HuntHigh high = HuntHigh.OnHerFeet)
    {
        _clock += seconds;
        // From the net on her to where she lies dazed: then she is finished, climbed, or gets up and goes.
        if (stage is < HuntStage.Netted or > HuntStage.Dazed || body.IsNone || host.Where(body) is not { } her || host.Share(body) is not { } share)
        {
            Ends();
            return;
        }
        var fights = stage is >= HuntStage.Fights and <= HuntStage.Up;
        // In the air, struck down and dazed say more than her rage does.
        var says = stage switch { HuntStage.Dazed => DragonBossSays.Dazed, _ when high == HuntHigh.InTheAir => DragonBossSays.InTheAir, _ when high == HuntHigh.Struck => DragonBossSays.Down, _ when rages => DragonBossSays.Rage, HuntStage.Loose or HuntStage.Up => DragonBossSays.Loose, _ => DragonBossSays.Netted };
        HashSet<EntityId> near = [];
        foreach (var (player, at) in host.Players())
        {
            var has = _told.TryGetValue(player, out var last);
            var away = at.DistanceTo(her);
            if (away > (has ? Loses : Sees)) continue;
            near.Add(player);
            DragonBossView view = new(Math.Clamp(share, 0, 1), true, fights && away <= (has && last.Said.Room ? RoomTo : RoomFrom), says);
            var changed = !has || last.Said.Room != view.Room || Math.Abs(last.Said.Share - view.Share) > 0.002f;
            if (has && last.Said.Says == view.Says && _clock - last.At < (changed ? Soonest : Every)) continue;
            host.Tell(player, view);
            _told[player] = (_clock, view);
        }
        foreach (var player in _told.Keys.Where(p => !near.Contains(p)).ToArray()) Takes(player);
    }

    /// <summary>She is tamed, dead or gone, or the hunt is over some other way.</summary>
    internal void Ends()
    {
        foreach (var player in _told.Keys.ToArray()) Takes(player);
    }

    private void Takes(EntityId player)
    {
        if (_told.Remove(player, out var last)) host.Tell(player, last.Said with { Shows = false, Room = false });
    }
}

internal sealed class LiveBossHost(LiveWorld world) : IBossHost
{
    public IEnumerable<(EntityId Player, WorldPosition At)> Players()
    {
        foreach (var player in world.InGame)
            if (world.PositionOf(player) is { } at) yield return (player, at);
    }

    public WorldPosition? Where(EntityId body) => world.PositionOf(body);
    public float? Share(EntityId body) => world.TryGetHealth(body, out var health) && health.Max > 0 ? (float)health.Current / health.Max : null;
    public void Tell(EntityId player, DragonBossView view) => Kit.TellBoss(player, view);
}
