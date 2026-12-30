// SPDX-License-Identifier: MIT
// Her page in the stable window: what each button does wherever she is, on the same game as her flights (OwnRideTests.cs). How the page looks is in StableWindowTests.cs.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnDragonPageTests(ITestOutputHelper output)
{
    private static readonly EntityId Ann = FakeOwn.Ann, Ben = FakeOwn.Ben;

    private static FakeOwn Owned(string color = "b", string? armor = null)
    {
        var game = new FakeOwn();
        Assert.True(game.All.Give(Ann, color).Ok);
        Hers(game).Armor = armor;
        return game;
    }

    private static TamedDragon Hers(FakeOwn game) => game.Stalls[Ann].Chosen!;
    private static DragonCard Card(FakeOwn game) => game.All.CardOf(Ann)!;

    /// <summary>As the server sends it.</summary>
    private static WindowModel Page(FakeOwn game, params HorseCard[] horses)
    {
        var view = new HorseView { Horses = horses, Dragon = Card(game) with { WhyNot = game.All.WhyNot(Ann)?.Key ?? "" } };
        return WindowModel.Of(true, view, 0, Card(game).Id);
    }

    /// <summary>A click on her page, all the way: what the window asks for it, and what the server says.</summary>
    private static StableReply Click(FakeOwn game, StableClick what)
    {
        var page = Page(game);
        return KitServer.Ask(Ann, page.AsksFor(new(what, page.Picked))!, game.All).Result;
    }

    private static StableReply Ask(FakeOwn game, KitAsk ask, string text = "") => game.All.Asked(Ann, Hers(game).Id, ask, text);

    private static FakeOwn Waiting(FakeOwn game)
    {
        Assert.Equal("own-dragon/coming", Click(game, StableClick.Call).Key);
        game.Run(90, () => game.Ride.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        return game;
    }

    private static void Goes(FakeOwn game, float metres) => game.AnnAt = game.Dragon.Feet + new Vector3(0, 0, metres);

    private static FakeOwn Riding(FakeOwn game)
    {
        Goes(Waiting(game), 5);
        Assert.True(Click(game, StableClick.Call).Ok);
        game.Run(20, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        return game;
    }

    private static void TakesOff(FakeOwn game)
    {
        game.Run(10, () => game.Ride.Feet!.IsStanding);
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold();
        game.Run(12, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    /// <summary>What works on her page: call or get on, send home, name, set free, her armour.</summary>
    private static (bool Call, bool Home, bool Name, bool Free, bool Armor) Works(WindowModel page) => (page.CanCall, page.CanSendHome, page.CanRename, page.CanSetFree, page.CanChangeArmor);

    [Fact]
    public void AtHomeSheCanBeCalledNamedDressedAndSetFree()
    {
        var game = Owned();
        var card = Card(game);
        Assert.Equal(("b", HorseWhereabouts.Home, false, -1f, true), (card.Color, card.Where, card.Beside, card.Distance, card.Calls));
        var page = Page(game);
        Assert.Equal((true, false, true, true, true), Works(page));
        Assert.False(page.OffersMount || page.ShowOrders || page.TakesOrders || page.ShowHelpUp || page.ShowLooks || page.CanOrder);
        Assert.Equal(("", null, WindowFocus.Call), (page.Note, page.Metres, page.Focus));
        Assert.Equal("own-dragon/coming", Click(game, StableClick.Call).Key);
    }

    /// <summary>From the call to her back and home again, each time as the page shows it then.</summary>
    [Fact]
    public void ThePageGoesWithHer()
    {
        var game = Owned();
        Assert.True(Click(game, StableClick.Call).Ok);
        game.Run(3);
        // On her way, high over them: called again she only goes on coming, and she can be sent home or set free.
        var page = Page(game);
        Assert.Equal((true, true, true, true, true), Works(page));
        Assert.True(page.ShowOrders && !page.TakesOrders && !page.OffersMount);
        Assert.InRange(page.Metres!.Value, 40, 130);
        Assert.Equal("own-dragon/coming", Click(game, StableClick.Call).Key);
        Assert.Equal(1, game.All.Out);

        game.Run(90, () => game.Ride.Phase == OwnPhase.Waits);
        Goes(game, 40);
        page = Page(game);
        Assert.Equal((true, true, true, true, true), Works(page));
        Assert.Equal((false, 40), (page.OffersMount, page.Metres));
        // Beside her there is nothing to call, but they are too far off to get on.
        Goes(game, 15);
        page = Page(game);
        Assert.Equal((false, true, true, true, true), Works(page));
        Assert.Equal((true, "own-dragon/closer", 15), (page.OffersMount, page.Note, page.Metres));
        Goes(game, 6);
        page = Page(game);
        Assert.Equal((true, true, true, true, true), Works(page));
        Assert.Equal((true, "", KitAsk.DragonMount), (page.OffersMount, page.Note, page.AsksFor(new(StableClick.Call, page.Picked))!.Ask));

        Assert.True(Click(game, StableClick.Call).Ok);
        game.Run(20, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.True(game.All.Carries(Ann));
        page = Page(game);
        Assert.Equal((false, false, true, false, false), Works(page));
        Assert.Equal(("own-dragon/get-off-first", true, WindowFocus.Card), (page.Note, page.ShowOrders, page.Focus));
        Assert.Null(page.Metres);
        // In the air it is the same.
        TakesOff(game);
        Assert.Equal((false, false, true, false, false), Works(Page(game)));

        Assert.Equal("own-dragon/leaves", game.All.Stop(Ann)!.Value.Key);
        page = Page(game);
        Assert.Equal((HorseWhereabouts.Home, true, false), (Card(game).Where, page.CanCall, page.ShowOrders));
    }

    /// <summary>A button that can't do its thing now is grey, and the line says why: in the words that the server would answer with.</summary>
    [Theory]
    [InlineData("roof", "own-dragon/no-sky")]
    [InlineData("horse", "horse/get-down-first")]
    [InlineData("sky", "own-dragon/sky-full")]
    [InlineData("gone", "horse/not-ready")]
    public void WhereSheCantComeTheCallSaysWhy(string what, string says)
    {
        var game = Owned();
        if (what == "roof") game.Roof = true;
        else if (what == "horse") game.Why = StableReply.No("horse/get-down-first");
        else if (what == "gone") game.TooFar = true;
        else
            for (var i = 0u; i < OwnRules.MostOut; i++) Assert.True(game.All.Begin(new(20 + i), "a").Ok);
        var page = Page(game);
        Assert.Equal((false, says), (page.CanCall, page.Note));
        var reply = Ask(game, KitAsk.DragonCall);
        Assert.Equal((false, says), (reply.Ok, reply.Key));
        Assert.Null(game.All.RideOf(Ann));
        // All that needs no sky still works.
        Assert.Equal((true, true, true), (page.CanRename, page.CanSetFree, page.CanChangeArmor));
    }

    /// <summary>One that is out needs no place in the sky, and one that waits beside them no open sky over it.</summary>
    [Fact]
    public void OneThatIsOutIsntKeptAwayByWhatKeepsOneAtHome()
    {
        var game = Waiting(Owned());
        for (var i = 0u; i < OwnRules.MostOut - 1; i++) Assert.True(game.All.Begin(new(20 + i), "a").Ok);
        Goes(game, 60);
        Assert.Null(game.All.WhyNot(Ann));
        Goes(game, 5);
        game.Roof = true;
        Assert.Null(game.All.WhyNot(Ann));
        game.Why = StableReply.No("ride/not-now");
        Assert.Equal(("ride/not-now", "ride/not-now"), (game.All.WhyNot(Ann)!.Value.Key, Ask(game, KitAsk.DragonMount).Key));
        game.Run(3);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
    }

    /// <summary>"Get on" does what the prompt on her does: she lies down first, and it isn't a leap from afar.</summary>
    [Fact]
    public void TheyGetOnFromTheWindowAsWithThePrompt()
    {
        var game = Waiting(Owned());
        Goes(game, 30);
        Assert.Equal("own-dragon/closer", Ask(game, KitAsk.DragonMount).Key);
        Goes(game, 12);
        Assert.Equal("own-dragon/closer", Ask(game, KitAsk.DragonMount).Key);
        game.Run(6);
        Assert.Equal((OwnPhase.Waits, false), (game.Ride.Phase, game.Ride.Feet!.IsLying));
        Goes(game, 5);
        Assert.False(game.Ride.Feet!.IsLying);
        Assert.Equal((true, ""), Ask(game, KitAsk.DragonMount) is var on ? (on.Ok, on.Key) : default);
        // Twice is as good as once.
        Assert.True(Ask(game, KitAsk.DragonMount).Ok);
        game.Run(20, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(WindowModel.Sits(new HorseView { Dragon = Card(game) }));
        Assert.Equal("own-dragon/get-off-first", Ask(game, KitAsk.DragonMount).Key);
        Assert.Equal("own-dragon/get-off-first", Ask(game, KitAsk.DragonCall).Key);
        Assert.Equal(1, game.All.Out);
        Assert.Empty(game.Lines);
    }

    /// <summary>The window shows her as she was up to a second ago.</summary>
    [Fact]
    public void WhoeverPressesGetOnAfterSheHasGoneIsTold()
    {
        var game = Waiting(Owned());
        Goes(game, 5);
        Assert.Equal("own-dragon/home", Click(game, StableClick.SendHome).Key);
        Assert.Equal("own-dragon/not-out", Ask(game, KitAsk.DragonMount).Key);
        Assert.Equal("own-dragon/not-out", Ask(game, KitAsk.DragonHome).Key);
        Assert.True(Ask(game, KitAsk.DragonCall).Ok);
        Assert.Equal("own-dragon/closer", Ask(game, KitAsk.DragonMount).Key);
        Assert.Equal(1, game.All.Out);
    }

    [Theory]
    [InlineData("  Ember  ", "Ember")]
    [InlineData("<b>{0} Ember\u200b\n", "b0 Ember")]
    [InlineData("Abcdefghijklmnopqrstuvwxyz", "Abcdefghijklmnopqrstuvwx")]
    [InlineData(" <> ", null)]
    [InlineData("", null)]
    public void HerNameFollowsTheRulesOfAMountsName(string typed, string? kept)
    {
        var game = Owned();
        Hers(game).Name = "Before";
        var request = WindowModel.Names(new HorseView { Dragon = Card(game) }, Hers(game).Id, typed);
        Assert.Equal(KitAsk.DragonName, request.Ask);
        var reply = KitServer.Ask(Ann, request, game.All).Result;
        Assert.Equal((true, kept is null ? "own-dragon/unnamed" : "own-dragon/named"), (reply.Ok, reply.Key));
        Assert.Equal((kept, HorseKeeper.CleanName(typed)), (Hers(game).Name, kept));
        Assert.Equal(kept ?? "", Card(game).Name);
        // It is saved with her, and she can be named while they ride her.
        Assert.Equal(kept, System.Text.Json.JsonSerializer.Deserialize<DragonStall>(System.Text.Json.JsonSerializer.Serialize(game.Stalls[Ann]))!.Chosen!.Name);
        Riding(game);
        Assert.True(Ask(game, KitAsk.DragonName, "Cinder").Ok);
        Assert.Equal("Cinder", Hers(game).Name);
    }

    /// <summary>An id that isn't theirs does nothing, whoever's it is, and neither does one of a horse.</summary>
    [Theory]
    [InlineData((byte)KitAsk.DragonCall)]
    [InlineData((byte)KitAsk.DragonMount)]
    [InlineData((byte)KitAsk.DragonHome)]
    [InlineData((byte)KitAsk.DragonName)]
    [InlineData((byte)KitAsk.DragonFree)]
    public void SomebodyElsesDragonIsntAskedForAnything(byte ask)
    {
        var game = Waiting(Owned(armor: DragonArmor.Key));
        Goes(game, 5);
        game.All.Give(Ben, "a");
        foreach (var (who, which) in new[] { (Ben, Hers(game).Id), (Ann, game.Stalls[Ben].Chosen!.Id), (Ann, Guid.NewGuid()), (Ann, Guid.Empty) })
        {
            var reply = KitServer.Ask(who, new((KitAsk)ask, "Mine", which), game.All).Result;
            Assert.Equal((false, "own-dragon/none"), (reply.Ok, reply.Key));
        }
        game.Run(2);
        Assert.Equal((OwnPhase.Waits, 1), (game.Ride.Phase, game.All.Out));
        Assert.Null(Hers(game).Name);
        Assert.Null(game.Stalls[Ben].Chosen!.Name);
        Assert.Equal(DragonArmor.Key, Hers(game).Armor);
        Assert.Empty(game.Returned);
        // A server without dragons does nothing either.
        Assert.Equal(default, KitServer.Ask(Ann, new((KitAsk)ask, "Mine", Hers(game).Id)).Result);
    }

    /// <summary>Set free she gives her armour back first, once, whether by the button or by the command.</summary>
    [Theory]
    [InlineData(true, "home")]
    [InlineData(true, "comes")]
    [InlineData(true, "waits")]
    [InlineData(false, "home")]
    [InlineData(false, "waits")]
    public void SetFreeSheLeavesHerArmourOnce(bool button, string where)
    {
        var game = Owned(armor: DragonArmor.Key);
        if (where == "comes")
        {
            Assert.True(Click(game, StableClick.Call).Ok);
            game.Run(3);
        }
        else if (where == "waits") Waiting(game);
        var hers = Hers(game);
        StableReply Frees() => button ? game.All.Asked(Ann, hers.Id, KitAsk.DragonFree) : game.All.Free(Ann);

        // Nobody can take it for them just now (their bag is being changed): she stays theirs, with it on.
        game.TakesBack = false;
        Assert.Equal("own-dragon/busy", Frees().Key);
        // Or what is owed to them can't be read: then they read that, and not to try again.
        game.NotBack = "stable/unread-all";
        Assert.Equal((false, "stable/unread-all"), (Frees() is var no ? no.Ok : default, no.Key));
        Assert.Equal((hers, DragonArmor.Key), (Hers(game), hers.Armor));
        Assert.Empty(game.Returned);
        game.TakesBack = true;
        Assert.Equal("own-dragon/free", Frees().Key);
        // Pressed again at once, before their window knows.
        Assert.Equal("own-dragon/none", Frees().Key);
        Assert.Equal([(Ann, DragonArmor.Key)], game.Returned);
        Assert.Null(game.All.CardOf(Ann));
        game.Run(30);
        Assert.Equal((0, false), (game.All.Out, game.There));
        // The next one is another one: what was meant for the last doesn't reach her.
        game.All.Give(Ann, "a");
        Assert.Equal("own-dragon/none", game.All.Asked(Ann, hers.Id, KitAsk.DragonFree).Key);
        Assert.NotNull(game.All.CardOf(Ann));
    }

    /// <summary>What is saved of theirs can't be read: her card is there and says so, everything on her page is grey, and whatever is asked all the same changes nothing. No other dragon can become theirs
    /// meanwhile, for she wouldn't be kept.</summary>
    [Fact]
    public void SheCantBeReadAndNothingIsDoneToHer()
    {
        var game = new FakeOwn();
        var stands = game.Stalls[Ann] = DragonStall.Unreadable();
        var card = Card(game);
        Assert.Equal((Unread.One, true, HorseWhereabouts.Home, false), (card.Color, card.IsUnread, card.Where, card.Calls));
        Assert.NotEqual(Guid.Empty, card.Id);
        Assert.Equal(card.Id, Card(game).Id);
        var page = Page(game, new HorseCard { Id = Guid.NewGuid(), Chosen = true });
        Assert.Equal((false, false, false, false, false), Works(page));
        Assert.Equal(("own-dragon/unread", card.Id, WindowFocus.Card), (page.Note, page.Picked, page.Focus));
        Assert.False(page.ShowOrders);

        Assert.All(Enum.GetValues<KitAsk>().Where(ask => ask is >= KitAsk.DragonArmor and <= KitAsk.DragonFree), ask => Assert.Equal((false, "own-dragon/unread"), KitServer.Ask(Ann, new(ask, "Other", card.Id), game.All).Result is var no ? (no.Ok, no.Key) : default));
        Assert.All([game.All.Call(Ann), game.All.Free(Ann), game.All.Give(Ann, "a"), game.All.MayTame(Ann)!.Value], no => Assert.Equal((false, "own-dragon/unread"), (no.Ok, no.Key)));
        game.All.HorseCalled(Ann);
        Assert.Same(stands, game.Stalls[Ann]);
        Assert.Equal((0, false, 0), (stands.Dragons.Count, stands.Calls, game.All.Out));
        Assert.Empty(game.Returned);
        // An admin's borrowed one still flies, and is nothing that her page is about.
        Assert.True(game.All.Begin(Ann, "a").Ok);
        Assert.Equal((HorseWhereabouts.Home, "own-dragon/unread"), (Card(game).Where, Page(game).Note));
        // Whoever else plays here has theirs.
        Assert.True(game.All.Give(Ben, "a").Ok);
        Assert.False(game.All.CardOf(Ben)!.IsUnread);
    }

    /// <summary>The mounts can't be read, and with them what goes between the bag and her: she comes and has her name as ever, and what would move her armour is grey.</summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData(DragonArmor.Key, false)]
    public void WhileTheMountsCantBeReadHerArmourStaysWhereItIs(string? armor, bool free)
    {
        var game = Owned(armor: armor);
        var all = new HorseCard { Id = Guid.NewGuid(), Livery = Unread.All, Chosen = true };
        var page = Page(game, all);
        Assert.Equal((true, false, true, free, false), Works(page));
        Assert.Equal(("", "stable/unread-all"), (page.Note, page.NoteKey));
        // With one of them it isn't so.
        Assert.Equal((true, false, true, true, true), Works(Page(game, all with { Livery = Unread.One }, all with { Id = Guid.NewGuid(), Livery = "bay" })));
        Assert.Equal((true, ""), (Page(game, all with { Livery = Unread.One }) is var one && one.CanSetFree && one.CanChangeArmor, one.NoteKey));
    }

    [Theory]
    [InlineData("""{"Dragons":null}""", false)]
    [InlineData("""{"Dragons":[null]}""", false)]
    [InlineData("""{"Dragons":[]}""", true)]
    [InlineData("""{}""", true)]
    public void AHoleInTheListOfThemIsNoDragon(string saved, bool whole) =>
        Assert.Equal(whole, System.Text.Json.JsonSerializer.Deserialize<DragonStall>(saved)!.IsWhole);

    /// <summary>`/horse dragon mine`, and they have landed and got off: one that isn't theirs waits beside them.</summary>
    private static FakeOwn BesideABorrowedOne(FakeOwn game)
    {
        Assert.True(game.All.Begin(Ann, "a").Ok);
        game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        var ground = game.Dragon.Feet.Y - 40;
        game.High = (_, _) => FakeOwn.Home.Y + ground;
        // On her they are on a dragon, whoever's she is: nothing goes until they are off.
        if (game.Stalls[Ann].Chosen is not null)
        {
            Assert.Equal((false, false, true, false, false), Works(Page(game)));
            foreach (var ask in new[] { KitAsk.DragonCall, KitAsk.DragonMount, KitAsk.DragonHome, KitAsk.DragonFree }) Assert.Equal("own-dragon/get-off-first", Ask(game, ask).Key);
        }
        game.Hold().Run(3);
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(60, () => game.Ride.Phase == OwnPhase.Stands);
        game.Run(4);
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(15, () => game.Ride.Phase == OwnPhase.Waits);
        game.Run(2);
        Assert.Equal((OwnPhase.Waits, "a"), (game.Ride.Phase, game.Dragon.Looks));
        Assert.True(game.Ride.WaitsFrom(FakeOwn.World(game.AnnAt)) < OwnNumbers.GetsOnFrom);
        return game;
    }

    /// <summary>The horn, its command and her page are about the dragon they keep. A borrowed one beside them came in her place before, and nothing of that ride was saved.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhereABorrowedOneWaitsTheirOwnIsCalled(bool button)
    {
        var game = BesideABorrowedOne(Owned("b"));
        var (lent, flights) = (game.Dragon, game.Flights);
        // Theirs is at home, and that is what her page says. The other one isn't taken for her either: the button would say "Get on" instead of "Call".
        Assert.Equal((HorseWhereabouts.Home, false, -1f), (Card(game).Where, Card(game).Beside, Card(game).Distance));
        Assert.Equal((true, false, true, true, true), Works(Page(game)));
        Assert.Equal((true, false), (Card(game).Calls, game.All.IsBeside(Ann)));
        Assert.Equal("own-dragon/not-out", Ask(game, KitAsk.DragonMount).Key);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);

        Assert.Equal("own-dragon/coming", (button ? Click(game, StableClick.Call) : game.All.Call(Ann)).Key);
        game.Run(90, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Waits);
        Assert.Equal((OwnPhase.Waits, "b", true, 1), (game.Ride.Phase, game.Dragon.Looks, lent.Gone, game.All.Out));
        Assert.Equal(HorseWhereabouts.Out, Card(game).Where);
        Goes(game, 5);
        Assert.True(Click(game, StableClick.Call).Ok);
        game.Run(20, () => game.Ride.Phase == OwnPhase.Stands);
        TakesOff(game);
        game.Run(1);
        // And this ride counts.
        Assert.Equal(flights + 1, game.Flights);
    }

    /// <summary>A borrowed one is no part of setting theirs free, and with none of their own there is none to call: she stays where she is, for them to get on again.</summary>
    [Fact]
    public void ABorrowedOneStaysWhenTheirOwnIsSetFree()
    {
        var game = BesideABorrowedOne(Owned("b", DragonArmor.Key));
        Assert.Equal("own-dragon/free", Ask(game, KitAsk.DragonFree).Key);
        Assert.Equal([(Ann, DragonArmor.Key)], game.Returned);
        Assert.Null(game.All.CardOf(Ann));
        Assert.Equal("own-dragon/none", game.All.Call(Ann).Key);
        game.Run(5);
        Assert.Equal((OwnPhase.Waits, "a"), (game.Ride.Phase, game.Dragon.Looks));
        game.Prompt!(Ann);
        game.Run(15, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal((OwnPhase.Stands, 0), (game.Ride.Phase, game.Flights));
    }

    [Fact]
    public void WhileTheyRideHerNothingIsLost()
    {
        var game = Riding(Owned(armor: DragonArmor.Key));
        foreach (var flies in new[] { false, true })
        {
            if (flies) TakesOff(game);
            foreach (var ask in new[] { KitAsk.DragonFree, KitAsk.DragonHome, KitAsk.DragonCall, KitAsk.DragonMount }) Assert.Equal("own-dragon/get-off-first", Ask(game, ask).Key);
            Assert.True(game.All.Carries(Ann));
            Assert.Equal(DragonArmor.Key, Hers(game).Armor);
            Assert.Empty(game.Returned);
        }
    }

    /// <summary>Whoever was called last is the one the window opens on, she or a mount: then one press calls them again.</summary>
    [Fact]
    public void TheWindowOpensOnTheOneCalledLast()
    {
        var game = Owned();
        HorseCard horse = new() { Id = Guid.NewGuid(), Chosen = true, Where = HorseWhereabouts.Home };
        HorseView View() => new() { Horses = [horse], Dragon = Card(game) };
        Assert.True(Card(game).Calls);
        Assert.Equal((Card(game).Id, WindowFocus.Call), (WindowModel.Of(true, View(), 0).Picked, WindowModel.Of(true, View(), 0).Focus));
        game.All.HorseCalled(Ann);
        Assert.False(Card(game).Calls);
        Assert.Equal((horse.Id, WindowFocus.Call), (WindowModel.Of(true, View(), 0).Picked, WindowModel.Of(true, View(), 0).Focus));
        Assert.Equal(Card(game).Id, WindowModel.Of(true, View(), 0, Card(game).Id).Picked);
        Assert.True(Ask(game, KitAsk.DragonCall).Ok);
        Assert.Equal((true, Card(game).Id), (Card(game).Calls, WindowModel.Of(true, View(), 0).Picked));
        Assert.Equal(1, game.HorsesHome);
        Assert.Equal(horse.Id, WindowModel.Of(true, View(), 0, horse.Id).Picked);
        Assert.Equal(horse.Id, WindowModel.Of(true, new HorseView { Horses = [horse] }, 0).Picked);
    }

    /// <summary>They have ridden on, or gone through a shrine, and call her from far beyond where she waits.</summary>
    [Theory]
    [InlineData(150)]
    [InlineData(1500)]
    public void CalledFromFarOffSheIsThereInTime(float metres)
    {
        var game = Waiting(Owned());
        Goes(game, metres);
        game.Run(1);
        Assert.Equal((true, (int)metres), Page(game) is var page ? (page.CanCall, page.Metres!.Value) : default);
        Assert.True(Click(game, StableClick.Call).Ok);
        var called = game.Clock;
        game.Run(90, () => game.All.RideOf(Ann) is not { Serves: true, Phase: not OwnPhase.Waits });
        output.WriteLine($"{metres} m: {game.All.RideOf(Ann)?.Phase} after {game.Clock - called:0} s, says {string.Join(", ", game.Lines)}");
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        Assert.InRange(DragonPrey.Flat(game.Dragon.Feet - game.AnnAt), 10, 45);
        Assert.Equal(1, game.Bodies.Values.Count(b => !b.Gone));
    }

    /// <summary>Whoever stands in deadly Shroud can call her: she lands beside it where there is room, and where there is none says so and flies home.</summary>
    [Theory]
    [InlineData(20, true)]
    [InlineData(200, false)]
    public void CalledIntoDeadlyShroudSheNeverLandsInIt(float wide, bool lands)
    {
        var game = Owned();
        game.Shroud = at => DragonPrey.Flat(at) < wide;
        Assert.Null(game.All.WhyNot(Ann));
        Assert.True(Click(game, StableClick.Call).Ok);
        game.Run(120, () => game.All.RideOf(Ann) is not { Serves: true, Phase: not OwnPhase.Waits });
        output.WriteLine($"Shroud {wide} m about them: {game.All.RideOf(Ann)?.Phase}, says {string.Join(", ", game.Lines)}");
        if (lands)
        {
            Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
            Assert.True(DragonPrey.Flat(game.Dragon.Feet) > wide);
        }
        else Assert.Equal((OwnEnd.NoRoom, "own-dragon/no-room", "own-dragon/gave-up"), (game.Ride.End, game.Lines[0], game.Lines[^1]));
    }

    /// <summary>Where the horn gives a horse, and they have only the dragon, her page has both calls.</summary>
    [Fact]
    public void TheFirstHorseCanStillBeCalledFromHerPage()
    {
        var card = Card(Owned());
        var page = WindowModel.Of(true, new HorseView { Tamed = false, Dragon = card, CallWaitSeconds = 0 }, 0);
        Assert.True(page.ShowFirst && page.CanCallFirst && page.CanCall);
        Assert.Equal(new HorseRequest(KitAsk.Call), page.AsksFor(new(StableClick.First, card.Id)));
        Assert.Equal(new HorseRequest(KitAsk.DragonCall, Horse: card.Id), page.AsksFor(new(StableClick.Call, card.Id)));
        Assert.False(WindowModel.Of(true, new HorseView { Dragon = card }, 0).ShowFirst);
        Assert.False(WindowModel.Of(true, new HorseView { Tamed = false, Dragon = card, Horses = [new() { Id = Guid.NewGuid() }] }, 0, card.Id).ShowFirst);
    }

    /// <summary>On her page no click asks anything of a horse, and on a horse's none asks anything of her.</summary>
    [Fact]
    public void EachClickGoesToWhomItIsAbout()
    {
        var game = Owned();
        HorseCard horse = new() { Id = Guid.NewGuid(), Chosen = true };
        var view = new HorseView { Horses = [horse], Dragon = Card(game) };
        KitAsk[] hers = [KitAsk.DragonArmor, KitAsk.DragonCall, KitAsk.DragonMount, KitAsk.DragonHome, KitAsk.DragonName, KitAsk.DragonFree];
        foreach (var (picked, about) in new[] { (view.Dragon!.Id, true), (horse.Id, false) })
        {
            var page = WindowModel.Of(true, view, 0, picked);
            Assert.Equal(picked, page.Picked);
            foreach (var click in new[] { StableClick.Call, StableClick.SendHome, StableClick.Free, StableClick.Wear })
                Assert.Equal(about, hers.Contains(page.AsksFor(new(click, picked, DragonArmor.Key))!.Ask));
            foreach (var click in new[] { StableClick.None, StableClick.Pick, StableClick.Name, StableClick.Armor, StableClick.Close }) Assert.Null(page.AsksFor(new(click, picked)));
            Assert.Equal(about, hers.Contains(WindowModel.Names(view, picked, "x").Ask));
            Assert.True(WindowModel.IsThere(view, picked));
        }
        Assert.False(WindowModel.IsThere(view, Guid.NewGuid()) || WindowModel.IsThere(null, horse.Id));
    }

    [Fact]
    public void HerCardSurvivesTheWire()
    {
        var card = new DragonCard
        {
            Id = Guid.NewGuid(), Color = "b", Calls = true, Name = "Glut Ö", Where = HorseWhereabouts.Out, Beside = true, Distance = 12.5f, WhyNot = "Geh näher heran.", Armor = DragonArmor.Key, ArmorStays = true,
            Armors = [new(DragonArmor.Key, 2, true)],
        };
        var writer = new NetWriter();
        new HorseView { Dragon = card }.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var got = HorseView.Decode(ref reader).Dragon!;
        Assert.Equal(card.Armors, got.Armors);
        Assert.Equal(card, got with { Armors = card.Armors });
        // They go by number to a server that may be of another day: new ones stand at the end.
        Assert.Equal((11, 12, 16), ((int)KitAsk.DragonArmor, (int)KitAsk.DragonCall, (int)KitAsk.DragonFree));
    }

    [Fact]
    public void RunawayWaitsForAnAcceptedMountRequestEvenWhileSheLiesDown()
    {
        var game = Waiting(Owned());
        Goes(game, 5);
        Assert.True(Ask(game, KitAsk.DragonMount).Ok);
        Assert.False(game.All.DropForRunaway(Ann, Hers(game).Id));
        game.Run(20, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
    }

    [Fact]
    public async Task ADelayedArmorClickCannotPutReturnedArmorBackOnARunaway()
    {
        var game = Owned();
        var hers = Hers(game);
        hers.Care = new CareRecord { RanAway = new() };
        var reply = await game.All.Dress(Ann, hers.Id, DragonArmor.Key);
        Assert.Equal("care/is-ran-away", reply.Key);
        Assert.Null(hers.Armor);
        Assert.Empty(game.Dressed);
    }

    [Theory]
    [InlineData(30f)]
    [InlineData(-30f)]
    public void WaitingFarBelowOrAboveACliffOffersCallInsteadOfMount(float vertical)
    {
        var game = Waiting(Owned());
        var feet = game.Ride.Feet!.Feet;

        // Existing level-ground distances stay unchanged.
        game.AnnAt = feet + new Vector3(0, 0, 7.5f);
        var page = Page(game);
        Assert.True(game.All.IsBeside(Ann));
        Assert.Equal((true, true, ""), (page.OffersMount, page.CanCall, page.Note));

        game.AnnAt = feet + new Vector3(0, 0, 8.5f);
        page = Page(game);
        Assert.True(game.All.IsBeside(Ann));
        Assert.Equal((true, false, "own-dragon/closer"), (page.OffersMount, page.CanCall, page.Note));

        game.AnnAt = feet + new Vector3(0, 0, 23.5f);
        page = Page(game);
        Assert.True(game.All.IsBeside(Ann));
        Assert.Equal((true, false, "own-dragon/closer"), (page.OffersMount, page.CanCall, page.Note));
        Assert.Equal("own-dragon/here", game.All.Call(Ann).Key);

        game.AnnAt = feet + new Vector3(0, 0, 24.5f);
        page = Page(game);
        Assert.False(game.All.IsBeside(Ann));
        Assert.Equal((false, true, ""), (page.OffersMount, page.CanCall, page.Note));

        // On a bluff 30 m above or below the waiting dragon, only a few metres across on the map:
        // F10 offers Call instead of Get on, and calling brings her to the new level.
        game.AnnAt = feet + new Vector3(5, vertical, 0);
        game.AnnLooks = 90;
        game.High = (x, _) => x > FakeOwn.Home.X + feet.X + 2 ? FakeOwn.Home.Y + vertical : FakeOwn.Home.Y;

        Assert.True(game.Ride.WaitsFrom(FakeOwn.World(game.AnnAt)) > OwnNumbers.ComesFrom);
        Assert.False(game.All.IsBeside(Ann));
        page = Page(game);
        Assert.InRange(page.Metres!.Value, 29, 31);
        Assert.Equal((false, true, "", KitAsk.DragonCall), (page.OffersMount, page.CanCall, page.Note, page.AsksFor(new(StableClick.Call, page.Picked))!.Ask));
        Assert.Equal("own-dragon/closer", Ask(game, KitAsk.DragonMount).Key);

        Assert.Equal("own-dragon/coming", Click(game, StableClick.Call).Key);
        Assert.Equal(OwnPhase.Arrives, game.Ride.Phase);
        game.Run(120, () => game.Ride.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        Assert.InRange(game.Ride.Feet!.Feet.Y, vertical - 2, vertical + 2);
    }
}
