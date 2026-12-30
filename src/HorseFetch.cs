// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How a horse that should be with its owner isn't.</summary>
internal enum LeftBehind
{
    No,
    /// <summary>It stands out of reach and was told to follow.</summary>
    Out,
    /// <summary>It has no body and is on its way (<see cref="HorseRecord.Comes"/>).</summary>
    Away,
}

/// <summary>
/// Brings a horse that was left behind: its owner travelled, woke up or landed far away, or Kiln lost its body. It comes in as a new body as
/// soon as its owner stands where it can stand too. Until then one that follows is taken out of the world: Kiln.Pets would put it down beside
/// its owner wherever they are. One that waits for its owner to land or to come out stays where it is, and <see cref="HorseShelter"/> calls it.
/// </summary>
internal sealed class HorseFetch(IStableHost host, HorseKeeper keeper)
{
    private const double LookEvery = 0.75;
    /// <summary>Looks in a row that must agree.</summary>
    private const int Sure = 2;
    /// <summary>Seconds until the next try, twice as long after each one. A minute without need begins anew.</summary>
    internal const double FirstPause = 3, LongestPause = 60;

    private sealed class Look
    {
        internal int Left, Free;
        internal double Waits, Pause, Calm, WaitingForRoom;
        internal CharacterKey Owner;
        internal Guid WaitingMount;
    }

    private readonly Dictionary<EntityId, Look> _looks = [];
    private double _since;

    internal void Reset() => _looks.Clear();

    internal void Forget(EntityId player)
    {
        if (!_looks.Remove(player, out var look) || !host.Rules.MountsGoHomeByThemselves || look.Owner.IsNone) return;
        keeper.LeftWaiting(look.Owner, look.WaitingMount);
    }

    internal void Tick(double seconds)
    {
        _since += seconds;
        if (_since < LookEvery) return;
        var passed = _since;
        _since = 0;
        var here = host.InGame.ToHashSet();
        foreach (var player in _looks.Keys)
            if (!here.Contains(player)) Forget(player);
        foreach (var player in here) Watch(player, passed);
    }

    private void Watch(EntityId player, double passed)
    {
        var left = keeper.LeftBehindBy(player);
        if (left == LeftBehind.No)
        {
            if (!_looks.TryGetValue(player, out var last)) return;
            (last.Left, last.Free, last.WaitingForRoom) = (0, 0, 0);
            last.Waits -= passed;
            last.Calm += passed;
            if (last.Calm >= LongestPause) _looks.Remove(player);
            return;
        }
        if (!_looks.TryGetValue(player, out var look)) _looks[player] = look = new Look();
        // TakeAway retires the body while the owner is under a low roof or in the air.
        // HomeReturn cannot see it there. Keep trying to fetch it for the usual minute.
        if (host.Rules.MountsGoHomeByThemselves)
        {
            var owner = host.CharacterOf(player);
            var mount = host.StableOf(owner).Chosen;
            if (owner != look.Owner || mount != look.WaitingMount)
                (look.Owner, look.WaitingMount, look.WaitingForRoom) = (owner, mount, 0);
        }
        if (left == LeftBehind.Away && host.Rules.MountsGoHomeByThemselves)
        {
            look.WaitingForRoom += passed;
            if (look.WaitingForRoom >= host.Rules.ReturnDelaySeconds && keeper.EndWait(player))
            {
                _looks.Remove(player);
                return;
            }
        }
        else look.WaitingForRoom = 0;
        look.Calm = 0;
        look.Waits -= passed;
        look.Left++;
        look.Free = keeper.MayCome(player) ? look.Free + 1 : 0;
        if (look.Left < Sure || look.Waits > 0) return;
        if (look.Free >= Sure)
        {
            look.Waits = look.Pause = Math.Clamp(2 * look.Pause, FirstPause, LongestPause);
            _ = keeper.ComeAfter(player);
        }
        else if (left == LeftBehind.Out && look.Free == 0)
        {
            look.Waits = FirstPause;
            _ = keeper.TakeAway(player);
        }
    }
}
