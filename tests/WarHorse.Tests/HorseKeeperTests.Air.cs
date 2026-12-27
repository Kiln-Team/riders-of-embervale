// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// One that is won while it carries them through the air (HorseKeeper.Wins): it is theirs from that step on, and its body follows once they are down.
public sealed partial class HorseKeeperTests
{
    private bool _isUp;

    private Guid WonUpThere(string coat = "pegasus", double share = 1)
    {
        _world.Rules.HorsesMustBeTamed = true;
        _keeper.IsUpWithOne = _ => _isUp;
        var id = _kiln.As(_mod, () => _keeper.Wins(_ada.Entity.Id, Wild(coat, Swift, share)));
        _isUp = true;
        return Assert.NotNull(id);
    }

    private TameResult Down(string coat, Guid kept, bool aloft = false)
    {
        _isUp = false;
        return Tame(Wild(coat) with { Kept = kept, IsAloft = aloft });
    }

    [Fact]
    public void TheirFirstOneIsInTheStableAtOnceAndStandsWithThemOnceTheyLand()
    {
        var id = WonUpThere(share: 0.6);
        var mine = Assert.Single(Horses);
        Assert.Equal((id, "pegasus", HorseWhereabouts.Home), (mine.Id, mine.Livery, mine.Where));
        Assert.Equal(Swift.For("pegasus"), mine.Gifts);
        Assert.Empty(_kiln.Pets.Of(Ada));
        Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));

        // Nothing else can be done with it before they are down: there would be two of it, or one in the wild again.
        foreach (var request in (Func<EntityId, Task<StableReply>>[])[_keeper.Call, _keeper.SendHome, p => _keeper.Call(p, id), p => _keeper.Free(p, id), p => _keeper.Dress(p, id, null)])
            Assert.Equal("horse/get-down-first", Ask(request).Key);
        Assert.Empty(_kiln.Pets.Of(Ada));
        Assert.Single(Horses);

        var tamed = Down("pegasus", id);
        Assert.Equal(("stable/tamed-first", true, id, 1), (tamed.Reply.Key, tamed.First, tamed.Horse!.Id, _wentWild));
        Assert.Equal((id, HorseWhereabouts.Out, 1), (State.Id, State.Where, Horses.Count));
        Assert.Equal(Body, tamed.Body);
    }

    [Fact]
    public void AnotherOneOfTheirsStaysOutUntilTheyLand()
    {
        Give("bay");
        Call();
        var id = WonUpThere();
        Assert.Equal(("bay", HorseWhereabouts.Out), (State.Livery, State.Where));
        Assert.Equal(["bay", "pegasus"], Horses.Select(h => h.Livery));
        var tamed = Down("pegasus", id);
        // They have known since the win that it is theirs.
        Assert.Equal((true, "", false), (tamed.Reply.Ok, tamed.Reply.Key, tamed.First));
        Assert.Equal((id, HorseWhereabouts.Out, HorseWhereabouts.Home), (State.Id, State.Where, Horse("bay").Where));
        Assert.Equal(2, Horses.Count);
    }

    /// <summary>The server stops while they fly it, or they leave: it waits in the stable and can be called.</summary>
    [Fact]
    public void AfterARestartInMidAirACallBringsIt()
    {
        var id = WonUpThere();
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(JsonSerializer.Serialize(_world.Stables[Ada]))!;
        _isUp = false;
        Assert.Equal((id, HorseWhereabouts.Home), (State.Id, State.Where));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal((id, HorseWhereabouts.Out), (State.Id, State.Where));
        Assert.Single(Horses);
    }

    [Fact]
    public void WhoGotOffItInTheAirIsFollowedByItOnceTheyStand()
    {
        Give("bay");
        Call();
        var id = WonUpThere();
        var tamed = Down("pegasus", id, aloft: true);
        Assert.Equal((true, "", EntityId.None), (tamed.Reply.Ok, tamed.Reply.Key, tamed.Body));
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal(LeftBehind.Away, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        Assert.Equal("horse/coming", Ask(_keeper.ComeAfter).Key);
        Assert.Equal((id, HorseWhereabouts.Out), (State.Id, State.Where));
        Assert.Equal(2, Horses.Count);
    }

    /// <summary>They have set it free, or an admin has taken it, while its body still waited for its turn: it is not in the stable a second time.</summary>
    [Fact]
    public void WhatTheyHavePartedWithSinceDoesNotComeBack()
    {
        Give("bay");
        var id = WonUpThere();
        _isUp = false;
        Assert.Equal("stable/set-free", Ask(p => _keeper.Free(p, id)).Key);
        var (wild, tamed) = (_wentWild, Down("pegasus", id));
        Assert.Equal(("stable/not-here", wild), (tamed.Reply.Key, _wentWild));
        Assert.Null(tamed.Horse);
        Assert.Equal("bay", Assert.Single(Horses).Livery);
        Assert.Empty(_kiln.Pets.Bodies);
    }

    [Fact]
    public void WithoutAStallNothingIsWonUpThere()
    {
        _world.Rules.HorsesPerPlayer = 1;
        Give("bay");
        Assert.Null(_kiln.As(_mod, () => _keeper.Wins(_ada.Entity.Id, Wild("pegasus"))));
        Assert.Equal("bay", Assert.Single(Horses).Livery);
        Leave(Ada);
        Assert.Null(_kiln.As(_mod, () => _keeper.Wins(_ada.Entity.Id, Wild("pegasus"))));
    }
}
