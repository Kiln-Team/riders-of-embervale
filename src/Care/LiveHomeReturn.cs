// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Kiln adapter for <see cref="HomeReturn"/>.</summary>
internal sealed class LiveHomeReturn(LiveWorld world, OwnDragons own, LiveOwnDragons nest, Logger log) : IHomeReturnHost
{
    private HomeReturn? _logic;

    internal HomeReturn Logic => _logic ??= new HomeReturn(this);

    internal void Tick(double seconds) => Logic.Tick(seconds);
    internal void Reset() => _logic?.Reset();
    internal bool IsReturning(EntityId body) => _logic?.IsReturning(body) == true;

    /// <summary>When a player leaves the game and auto-return is enabled, clear any pending come-back flag and stop waiting dragons.</summary>
    internal void OnPlayerLeft(EntityId player)
    {
        if (!world.Ready || !world.Rules.MountsGoHomeByThemselves) return;
        world.Herd?.Fetch.Forget(player);
        if (own.RideOf(player) is { Borrowed: false, Serves: true, Carries: false } ride)
            ride.Stop();
    }

    public bool Ready => world.Ready;
    public HorseRules Rules => world.Rules;
    public IEnumerable<EntityId> InGamePlayers => world.InGame;
    public WorldPosition? PositionOf(EntityId entity) => world.PositionOf(entity);

    public IReadOnlyList<OutMountRef> OutMountsOf(EntityId player)
    {
        var owner = world.CharacterOf(player);
        if (owner.IsNone || owner.IsAccountOnly) return [];
        List<OutMountRef> list = [];

        if (world.Herd?.Keeper is { } keeper)
        {
            var stable = world.StableOf(owner);
            foreach (var body in keeper.Bodies)
            {
                if (body.Owner != owner || body.Horse.IsNone || world.Fights(body)) continue;
                if (world.PositionOf(body.Horse) is not { } pos) continue;
                var horse = stable.Find(body.Id);
                if (horse?.Care?.HasRunAway == true) continue;
                var ridden = !world.RiderOf(body.Horse).IsNone;
                list.Add(new OutMountRef(body.Horse, body.Id, IsDragon: false, body.Mount, horse?.Name, pos, ridden, horse?.FellAt is not null));
            }
        }

        if (own.RideOf(player) is { Borrowed: false, CanLeaveAlone: true } ride && !ride.Body.IsNone && world.PositionOf(ride.Body) is { } dPos)
        {
            var dragon = nest.StallOf(player)?.Chosen;
            list.Add(new OutMountRef(ride.Body, dragon?.Id ?? Guid.Empty, IsDragon: true, null, dragon?.Name, dPos, ride.Carries, IsDowned: false));
        }

        return list;
    }

    public async Task<bool> SendMountHomeAsync(EntityId player, OutMountRef mount)
    {
        if (!world.Ready || !world.Rules.MountsGoHomeByThemselves) return false;
        try
        {
            if (mount.IsDragon)
            {
                if (own.RideOf(player) is not { Borrowed: false, CanLeaveAlone: true } ride || ride.Body != mount.Body)
                    return false;
                var reply = own.Home(player);
                return reply.Ok;
            }
            var owner = world.CharacterOf(player);
            if (owner.IsNone || owner.IsAccountOnly) return false;
            var keeper = world.Herd?.Keeper;
            var live = keeper?.Bodies.FirstOrDefault(b => b.Owner == owner && b.Id == mount.MountId && b.Horse == mount.Body);
            if (live is not { Horse.IsNone: false } || !world.RiderOf(live.Value.Horse).IsNone || world.Fights(live.Value)) return false;
            if (world.StableOf(owner).Chosen != mount.MountId) return false;
            var replyHorse = await Stable.SendHome(player);
            return replyHorse.Ok;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Warn($"Auto-return home failed for {mount.Body}: {e.Message}");
            return false;
        }
    }

    public void Tell(EntityId player, StableReply reply) => world.Tell(player, reply);
}
