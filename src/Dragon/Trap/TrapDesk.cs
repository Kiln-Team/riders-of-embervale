// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="TrapDesk"/> asks the running server (<see cref="LiveTraps"/>).</summary>
internal interface ITrapDeskHost : IHuntPlace
{
    WorldPosition? FeetOf(EntityId player);
    /// <summary>They have a trap in their hand.</summary>
    bool Holds(EntityId player);
    /// <summary>Why none can stand there whatever the land is like: another trap, they sit on a horse, this server can't build. Null: nothing of that.</summary>
    TrapVerdict? Refuses(EntityId player, WorldPosition bait);
    void Answers(EntityId player, TrapAsk ask, TrapVerdict verdict);
    /// <summary>It fits, and they have pressed the key.</summary>
    void Lays(EntityId player, TrapAsk ask, HuntTrap trap);
}

/// <summary>Whoever holds a trap asks all the time whether it could stand where they look. One question of each of them is judged after the other, a little in each step; of those that came meanwhile only the last counts.</summary>
internal sealed class TrapDesk(ITrapDeskHost host)
{
    /// <summary>What stands around a place, looked up once.</summary>
    private sealed class Around(WorldPosition middle, IHuntLook look)
    {
        private IHuntLook? _look = look;
        internal IReadOnlyList<HuntSolid>? Solids { get; private set; }
        internal double Age { get; private set; }

        internal void Tick(double seconds)
        {
            Age += seconds;
            if (_look?.Next() is not { } found) return;
            (Solids, _look, Age) = (found, null, 0);
        }

        internal bool Covers(WorldPosition bait) => Math.Abs(bait.X - middle.X) <= TrapNumbers.MovesOn && Math.Abs(bait.Z - middle.Z) <= TrapNumbers.MovesOn && Math.Abs(bait.Y - middle.Y) <= 10;
    }

    private sealed class Asker
    {
        internal TrapAsk? Next, Now;
        internal TrapJudge? Judge;
        internal Around? Known, Fresh;
        internal bool Blocked;
        internal double Quiet;
    }

    /// <summary>Whoever hasn't asked for so long has put it away.</summary>
    private const double Forgets = 20;
    private readonly Dictionary<EntityId, Asker> _askers = [];

    internal void Hear(EntityId player, TrapAsk ask)
    {
        if (!ask.Sound) return;
        if (!_askers.TryGetValue(player, out var asker)) _askers[player] = asker = new();
        asker.Quiet = 0;
        // That they pressed the key isn't forgotten because their view moved on after it.
        if (asker.Next is not { Sets: true } || ask.Sets) asker.Next = ask;
    }

    internal void Forget() => _askers.Clear();

    internal void Tick(double seconds)
    {
        foreach (var (player, asker) in _askers.ToArray())
        {
            asker.Known?.Tick(seconds);
            asker.Fresh?.Tick(seconds);
            if (asker.Fresh is { Solids: not null } fresh) (asker.Known, asker.Fresh) = (fresh, null);
            if ((asker.Quiet += seconds) > Forgets || host.FeetOf(player) is not { } feet)
            {
                _askers.Remove(player);
                continue;
            }
            if (asker.Now is null)
            {
                if (asker.Next is not { } next) continue;
                (asker.Now, asker.Next, asker.Judge) = (next, null, null);
            }
            Judges(player, asker, asker.Now, feet);
        }
    }

    private void Judges(EntityId player, Asker asker, TrapAsk ask, WorldPosition feet)
    {
        var bait = ask.Pose.Bait;
        TrapVerdict? verdict;
        if (asker.Judge is null)
        {
            if (!host.Holds(player))
            {
                (asker.Now, asker.Next) = (null, null);
                return;
            }
            verdict = feet.DistanceTo(bait) > TrapNumbers.Reaches ? new(TrapNo.TooFar) : host.Refuses(player, bait);
            if (verdict is null)
            {
                var covers = asker.Known?.Covers(bait) == true;
                if (asker.Fresh?.Covers(bait) == false) asker.Fresh = null;
                if (asker.Fresh is null && (!covers || asker.Known!.Age > (asker.Blocked ? TrapNumbers.LooksAgainBlocked : TrapNumbers.LooksAgain)))
                {
                    const float far = TrapNumbers.Seeks + TrapNumbers.MovesOn;
                    asker.Fresh = new(bait, host.Around(HuntTrap.At(bait, new(-far, -14, -far)), HuntTrap.At(bait, new(far, 50, far))));
                }
                // The old look is good enough until the new one is there.
                if (!covers) return;
                asker.Judge = new(host, asker.Known!.Solids!, bait, ask.Pose.Ahead);
                return;
            }
        }
        else verdict = asker.Judge.Step();
        if (verdict is null) return;
        (asker.Now, asker.Judge, asker.Blocked) = (null, null, verdict.No == TrapNo.InTheWay);
        if (ask.Sets && verdict is { No: TrapNo.None, Trap: { } trap }) host.Lays(player, ask, trap);
        else host.Answers(player, ask, verdict);
    }
}
