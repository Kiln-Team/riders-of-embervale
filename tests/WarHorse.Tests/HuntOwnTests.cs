// SPDX-License-Identifier: MIT
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

public sealed class HuntOwnTests
{
    [Fact]
    public void TheGroundIsKeptForNoneOfTheFightsOwnThingsAndForEverybodyElse()
    {
        EntityId net = new(11), post = new(12), target = new(13), dragonOfOnesOwn = new(14), horse = new(15), wild = new(16), ofTheGame = new(17), next = new(18);
        var asked = 0;
        List<(EntityId, Guid, string?)> spawned =
        [
            (net, Guid.NewGuid(), TrapMoves.Tag), (post, Guid.NewGuid(), TrapMoves.Tag), (target, DragonTargets.All[0].Template, DragonKinds.Tag),
            (dragonOfOnesOwn, Guid.NewGuid(), DragonKinds.Tag), (wild, Guid.NewGuid(), WildKinds.Tag),
        ];
        var own = new HuntOwn(() => { asked++; return spawned; });
        // The horse, called as a pet, and the game's own creature are in no list.
        EntityId[] near = [net, post, target, dragonOfOnesOwn, horse, wild, ofTheGame];

        Assert.Equal([dragonOfOnesOwn, horse, wild, ofTheGame], own.Others(near));
        Assert.Equal([dragonOfOnesOwn, horse, wild, ofTheGame], own.Others(near));
        Assert.Equal(1, asked);

        // Somebody new comes: asked once more. A number that was a post's and is another's now: asked anew after a while.
        spawned.Add((next, Guid.NewGuid(), TrapMoves.Tag));
        Assert.Equal([horse], own.Others([horse, next]));
        Assert.Equal(2, asked);
        spawned.RemoveAll(s => s.Item1 == post);
        own.Forgets();
        Assert.Equal([post], own.Others([post, net]));
    }
}
