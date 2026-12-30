// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// One with wings, through the herds and the stable together: out of one stable, through the air, and into another one.
public sealed partial class TamedSeamTests
{
    private void InTheAir()
    {
        (World.CanDrive, World.KnowsFeet) = (true, true);
        _keeper.IsUpWithOne = _herds.HasUpThere;
        _wild.Stalls = (player, horse) => _kiln.As(_mod, () => _keeper.Wins(player, horse));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneWithWingsSetFreeFliesOffAndAFriendWinsItUpThere(bool lands)
    {
        using var lives = WildWings.Lives();
        InTheAir();
        Give(_ada, WildWings.Coat, Swift);
        var gifts = HorsesOf(_ada)[0].Gifts;
        Put(_ada, new(5000, 5000));
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        World.Places[BodyOf(Ada)] = new(5012, 0, 5000);
        Run(0.1);
        Assert.Equal("stable/set-free", Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[0].Id)).Key);
        var free = Assert.Single(Assert.Single(_herds.Freed).Horses);
        Assert.True(Until(() => free.Aloft, 2), "it doesn't fly off");
        // Nobody frightened it: nothing is said of that.
        Assert.True(Until(() => !free.Aloft, 90, () => Put(_ben, Flat.Of(free.At).Along(0, 60))), "it comes down nowhere");
        Assert.DoesNotContain(_wild.Lines, line => line.StartsWith("wild/flew", StringComparison.Ordinal));
        World.Places.Remove(_ada);
        _wild.Players.Remove(_ada);

        Put(_ben, Flat.Of(free.At).Along(0, 30));
        Run(20);
        GetsOn(_ben, free);
        void Rides() => _wild.Players[_ben] = new WildVisitor(_ben, _ben.Value, World.Places[_ben] = World.Places[free.Body], Away: true);
        Assert.True(Until(() => HorsesOf(_ben).Count > 0, 80, () =>
        {
            World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = _herds.SeenBy(_ben)?.Sign ?? default };
            Rides();
        }), $"they don't win it\n{string.Join("\n", _wild.Infos.TakeLast(20))}");
        // It is theirs while it still flies.
        Assert.True(World.Places[free.Body].Y > 20);
        var theirs = Assert.Single(HorsesOf(_ben));
        Assert.Equal((WildWings.Coat, gifts, HorseWhereabouts.Home), (theirs.Livery, theirs.Gifts, theirs.Where));
        Assert.Equal("horse/get-down-first", Ask(_ben, _keeper.Call).Key);
        Assert.Empty(HorsesOf(_ada));

        Assert.True(Until(() => free.Ride is null, 90, () =>
        {
            var step = _step % 30;
            World.Input.Current = lands ? FakeWorld.Keys(_step + 1, step < 3 ? PlayerInputButtons.Sneak : 0)
                : FakeWorld.Keys(_step + 1, step is >= 5 and < 9 ? PlayerInputButtons.Sneak | (step == 7 ? PlayerInputButtons.Jump : 0) : 0);
            if (free.Ride is not null) Rides();
        }), "they never get off it");
        Run(2);
        theirs = Assert.Single(HorsesOf(_ben));
        Assert.Equal(lands ? HorseWhereabouts.Out : HorseWhereabouts.Home, theirs.Where);
        Assert.Empty(_herds.Freed.SelectMany(herd => herd.Horses));
        Assert.DoesNotContain(free.Body, _wild.Bodies);
        if (lands) return;
        Assert.Equal(LeftBehind.Away, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ben)));
        World.Places[_ben] = World.Places[_ben] with { Y = 0 };
        Assert.Equal("horse/coming", Ask(_ben, _keeper.ComeAfter).Key);
        Assert.Equal(HorseWhereabouts.Out, Assert.Single(HorsesOf(_ben)).Where);
    }

    private HerdHorse WonInTheAir(bool fullStable)
    {
        InTheAir();
        World.Rules.HorsesPerPlayer = 1;
        Give(_ada, WildWings.Coat, Swift);
        Put(_ada, new(5000, 5000));
        Assert.True(Ask(_ada, _keeper.Call).Ok);
        World.Places[BodyOf(Ada)] = new(5012, 0, 5000);
        Run(0.1);
        Assert.Equal("stable/set-free", Ask(_ada, p => _keeper.Free(p, HorsesOf(_ada)[0].Id)).Key);
        var free = Assert.Single(Assert.Single(_herds.Freed).Horses);
        Assert.True(Until(() => free.Aloft, 2));
        Assert.True(Until(() => !free.Aloft, 90, () => Put(_ben, Flat.Of(free.At).Along(0, 60))));
        Put(_ada, Flat.Of(free.At).Along(0, 50));

        Put(_ben, Flat.Of(free.At).Along(0, 30));
        Run(20);
        GetsOn(_ben, free);
        if (fullStable) Give(_ben, "bay");
        void Rides() => _wild.Players[_ben] = new WildVisitor(_ben, _ben.Value, World.Places[_ben] = World.Places[free.Body], Away: true);
        Assert.True(Until(() => free.Ride is { End: WildRideEnd.Won }, 80, () =>
        {
            World.Input.Current = FakeWorld.Keys(_step + 1) with { Move = _herds.SeenBy(_ben)?.Sign ?? default };
            Rides();
        }), "they never win up there");
        Assert.Equal(!fullStable, free.Kept is not null);
        return free;
    }

    [Fact]
    public void OneWithWingsIsStillInTheWinnersStableAfterLeavingMidFlightAndRejoining()
    {
        using var lives = WildWings.Lives();
        var free = WonInTheAir(fullStable: false);
        var win = Assert.Single(_wild.Won);
        Assert.Equal((_ben, free.Body), (win.Player, win.Horse.Body));
        _kiln.Pets.Leave(Ben);
        World.Characters.Remove(_ben);
        _wild.Players.Remove(_ben);
        Run(2);

        Assert.Empty(_wild.TakenIn);
        Assert.DoesNotContain(win.Horse.Body, _wild.Bodies);
        Assert.Empty(_herds.Freed.SelectMany(herd => herd.Horses));
        var back = Join(Ben);
        var mine = Assert.Single(HorsesOf(back));
        Assert.Equal((win.Id, WildWings.Coat, HorseWhereabouts.Home), (mine.Id, mine.Livery, mine.Where));
        Assert.True(Ask(back, _keeper.Call).Ok);
        Assert.Equal(HorseWhereabouts.Out, Assert.Single(HorsesOf(back)).Where);
    }

    /// <summary>Winning a flying mount in the air, then leaving while another character takes that slot, must not grant or hand off the mount to the next character.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneWithWingsLeftInTheAirDoesNotGoToTheNextCharacterInThatSlot(bool fullStable)
    {
        using var lives = WildWings.Lives();
        var free = WonInTheAir(fullStable);

        // Ben leaves mid-air and Cam (whose stable has room) takes Ben's slot.
        var cam = Kiln.TestKit.HarnessPets.Character(3);
        _wild.Told.Clear();
        _wild.TakenIn.Clear();
        World.Characters[_ben] = cam;
        _wild.Players[_ben] = new WildVisitor(_ben, 900, World.Places[free.Body], Away: true);
        Run(2);

        Assert.Null(free.Ride);
        Assert.Empty(_wild.TakenIn);
        Assert.Empty(World.StableOf(cam).Horses);
        Assert.DoesNotContain(_wild.Told, t => t.Player == _ben);
        if (!fullStable)
        {
            Assert.Empty(_herds.Freed.SelectMany(herd => herd.Horses));
            Assert.Single(World.StableOf(Ben).Horses);
        }
    }
}
