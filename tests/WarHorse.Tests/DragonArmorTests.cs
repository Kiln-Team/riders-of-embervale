// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The armour of one's own dragon (out/dragon/armour/PROPOSAL.md): the item, how it is made and what that waits for.</summary>
public sealed class DragonArmorTests
{
    private static readonly EntityId Ada = new(1), Ben = new(2);

    private sealed class Learners : IDragonArmorRecipeHost
    {
        public HashSet<EntityId> Here { get; } = [Ada];
        public Dictionary<EntityId, bool?> Dragons { get; } = new() { [Ada] = false };
        public Dictionary<EntityId, bool?> Known { get; } = new() { [Ada] = false };
        public List<(EntityId Player, bool Announced)> Taught { get; } = [];
        public bool Works { get; set; } = true;
        public IEnumerable<EntityId> Players => Here;
        public bool? HasDragon(EntityId player) => Dragons.GetValueOrDefault(player);
        public bool? Knows(EntityId player) => Known.GetValueOrDefault(player);

        public void Teach(EntityId player, bool announce)
        {
            Taught.Add((player, announce));
            if (Works) Known[player] = true;
        }
    }

    private static void Seconds(DragonArmorRecipe recipe, int n)
    {
        for (var i = 0; i < n * 20; i++) recipe.Tick(0.05);
    }

    /// <summary>The dragon of a version without armour, as it reads and writes her: what it doesn't know it keeps.</summary>
    private sealed class Older
    {
        public Guid Id { get; set; }
        public string Color { get; set; } = "";
        [System.Text.Json.Serialization.JsonExtensionData]
        public Dictionary<string, JsonElement>? Rest { get; set; }
    }

    [Fact]
    public void AnOldSaveLoadsWithNothingOnHerAndAnOlderVersionKeepsWhatShIsWearing()
    {
        var old = JsonSerializer.Deserialize<DragonStall>("""{"Dragons":[{"Id":"11111111-1111-1111-1111-111111111111","Color":"b","TamedAt":"2026-12-01T00:00:00Z"}],"Calls":true}""")!;
        Assert.Null(Assert.Single(old.Dragons).Armor);
        old.Dragons[0].Armor = DragonArmor.Key;
        var written = JsonSerializer.Serialize(old.Dragons[0]);
        var again = JsonSerializer.Serialize(JsonSerializer.Deserialize<Older>(written)!);
        Assert.Equal(DragonArmor.Key, JsonSerializer.Deserialize<TamedDragon>(again)!.Armor);
        Assert.Equal(DragonArmor.Key, JsonSerializer.Deserialize<DragonStall>(JsonSerializer.Serialize(old))!.Chosen!.Armor);
    }

    [Fact]
    public void HerCardShowsWhatSheWearsAndItCanBeChangedOnlyWhileTheirOwnerIsNotOnHer()
    {
        var game = new FakeOwn();
        Assert.Null(game.All.CardOf(FakeOwn.Ann));
        Assert.True(game.All.Give(FakeOwn.Ann, "a").Ok);
        var hers = game.Stalls[FakeOwn.Ann].Chosen!;
        var card = game.All.CardOf(FakeOwn.Ann)!;
        Assert.Equal((hers.Id, "", "", HorseWhereabouts.Home), (card.Id, card.Name, card.Armor, card.Where));
        Assert.Equal("own-dragon/none", game.All.Dress(FakeOwn.Ann, Guid.NewGuid(), DragonArmor.Key).Result.Key);
        Assert.Equal("own-dragon/none", game.All.Dress(FakeOwn.Ben, hers.Id, DragonArmor.Key).Result.Key);
        Assert.Empty(game.Dressed);
        Assert.True(game.All.Dress(FakeOwn.Ann, hers.Id, DragonArmor.Key).Result.Ok);
        Assert.Equal(DragonArmor.Key, game.All.CardOf(FakeOwn.Ann)!.Armor);
        Assert.True(game.All.Begin(FakeOwn.Ann, "a").Ok);
        game.Run(5, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        Assert.Equal(HorseWhereabouts.Ridden, game.All.CardOf(FakeOwn.Ann)!.Where);
        Assert.Equal("own-dragon/get-off-first", game.All.Dress(FakeOwn.Ann, hers.Id, null).Result.Key);
        Assert.Equal(DragonArmor.Key, hers.Armor);
    }

    [Fact]
    public void HerBodyIsDrawnWithItAsSoonAsItIsThereAndWhenItIsPutOnOrTakenOff()
    {
        var game = new FakeOwn();
        game.All.Give(FakeOwn.Ann, "a");
        var hers = game.Stalls[FakeOwn.Ann].Chosen!;
        hers.Armor = DragonArmor.Key;
        Assert.True(game.All.Begin(FakeOwn.Ann, "a").Ok);
        game.Run(5, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        var body = game.All.RideOf(FakeOwn.Ann)!.Body;
        Assert.Equal([(body, "a", DragonArmor.Key)], game.Drawn);        // once, not in every step
        hers.Armor = null;
        game.Run(OwnRide.LooksAtArmor * 2);
        Assert.Equal((body, "a", null), game.Drawn[^1]);
        game.Draws = false;
        hers.Armor = DragonArmor.Key;
        game.Run(1);
        Assert.Equal(2, game.Drawn.Count);
        game.Draws = true;
        game.Run(OwnRide.LooksAtArmor * 2);
        Assert.Equal((body, "a", DragonArmor.Key), game.Drawn[^1]);
        Assert.Equal(3, game.Drawn.Count);
    }

    /// <summary>Where their own wears no armour, no dragon of theirs is asked to be drawn anew: not she, and not a borrowed one of either colour.</summary>
    [Fact]
    public void WithoutArmourNothingIsDrawn()
    {
        var game = new FakeOwn();
        game.All.Give(FakeOwn.Ann, "a");
        Assert.True(game.All.Begin(FakeOwn.Ann, "a").Ok);
        game.Run(5, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        Assert.Empty(game.Drawn);
        game.All.RideOf(FakeOwn.Ann)!.Reset();
        Assert.True(game.All.Begin(FakeOwn.Ann, "b").Ok);
        game.Run(5, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        Assert.Empty(game.Drawn);
    }

    /// <summary>An admin's borrowed dragon (`/horse dragon mine`): of their own one's colour when none is named, of the first where they have none.</summary>
    [Theory]
    [InlineData(null, "", "a")]
    [InlineData("b", "", "b")]
    [InlineData("b", "  ", "b")]
    [InlineData("b", "a", "a")]
    [InlineData("a", "B", "b")]
    public void ABorrowedDragonHasTheColourOfTheirOwnUnlessOneIsNamed(string? own, string named, string borrowed)
    {
        var game = new FakeOwn();
        if (own is not null) game.All.Give(FakeOwn.Ann, own);
        Assert.True(game.All.Begin(FakeOwn.Ann, named).Ok);
        game.Run(5, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        Assert.Equal(borrowed, game.Bodies[game.All.RideOf(FakeOwn.Ann)!.Body].Looks);
    }

    /// <summary>The owner's report: theirs is of the second colour and wears it, `mine a` put them on a bare one of the first, and nothing said why.</summary>
    [Theory]
    [InlineData("b", "a")]
    [InlineData("a", "b")]
    [InlineData("b", "")]
    public void ABorrowedDragonWearsWhatTheirOwnWearsAndItIsSeenToBeThere(string own, string named)
    {
        var game = new FakeOwn { Night = true };
        game.All.Give(FakeOwn.Ann, own);
        var hers = game.Stalls[FakeOwn.Ann].Chosen!;
        hers.Armor = DragonArmor.Key;
        Assert.True(game.All.Begin(FakeOwn.Ann, named).Ok);
        game.Run(10, () => game.Shone.Count > 0 && game.Told.Count > 0 && game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        game.Run(2);
        var body = game.All.RideOf(FakeOwn.Ann)!.Body;
        var borrowed = named.Length == 0 ? own : named;
        Assert.Equal([(body, borrowed, DragonArmor.Key)], game.Drawn);
        // Her power and the stars on her go by what she is seen to wear.
        Assert.NotEmpty(game.Shone);
        Assert.NotEmpty(game.Told);
        // Nothing of the ride is saved: not their first night in it, and not one of their first flights.
        Assert.Empty(game.Nights);
        Assert.Equal(0, game.Flights);
        Assert.DoesNotContain(game.Told, t => (t.Word.What & NightSeen.First) != 0);
        // Nothing of it is the borrowed one's: theirs is as before, the stable leaves her alone meanwhile, and no armour comes or goes.
        Assert.Equal("own-dragon/get-off-first", game.All.Dress(FakeOwn.Ann, hers.Id, null).Result.Key);
        Assert.Equal("own-dragon/get-off-first", game.All.Free(FakeOwn.Ann).Key);
        Assert.Same(hers, Assert.Single(game.Stalls[FakeOwn.Ann].Dragons));
        Assert.Equal((own, DragonArmor.Key), (hers.Color, hers.Armor));
        Assert.Empty(game.Dressed);
        Assert.Empty(game.Returned);
    }

    /// <summary>Taming gives nobody a second one, so no tamed dragon can be theirs and go without what the first wears.</summary>
    [Fact]
    public void SomebodyWithADragonOfOneColourTamesNoneOfTheOther()
    {
        var game = new FakeOwn();
        game.All.Give(FakeOwn.Ann, "a");
        var hers = game.Stalls[FakeOwn.Ann].Chosen!;
        hers.Armor = DragonArmor.Key;
        Assert.Equal("own-dragon/full", game.All.MayTame(FakeOwn.Ann)?.Key);
        Assert.False(game.All.Takes(FakeOwn.Ann, "b", default, () => throw new InvalidOperationException("her body stays with the wild ones")));
        Assert.Same(hers, Assert.Single(game.Stalls[FakeOwn.Ann].Dragons));
    }

    /// <summary>The two looks and their ids, as the models' maker names them (HANDOVER.md), and that the code asks for them exactly when the cook makes them.</summary>
    [Fact]
    public void TheLooksAreAskedForWhenTheyAreCooked()
    {
        Assert.Equal(Guid.Parse("d2778dfe-6476-5d1d-82ba-290bc25acc10"), DragonArmor.LookOf("a", DragonArmor.Key));
        Assert.Equal(Guid.Parse("5e544d8d-d9b3-541a-9fed-e298dcc17068"), DragonArmor.LookOf("b", DragonArmor.Key));
        Assert.Null(DragonArmor.LookOf("a", null));
        Assert.Null(DragonArmor.LookOf("a", "dawn"));
        var cooked = File("assets", "cook.json").GetProperty("steps").EnumerateArray().Count(s => s.TryGetProperty("name", out var name) && name.GetString() is "models/looks/dragon-a-night" or "models/looks/dragon-b-night");
        Assert.Equal(DragonArmor.Cooked ? 2 : 0, cooked);
    }

    [Fact]
    public void ADragonSetFreeGivesHerArmourBack()
    {
        var game = new FakeOwn();
        game.All.Give(FakeOwn.Ann, "a");
        game.Stalls[FakeOwn.Ann].Chosen!.Armor = DragonArmor.Key;
        Assert.True(game.All.Free(FakeOwn.Ann).Ok);
        Assert.Equal([(FakeOwn.Ann, DragonArmor.Key)], game.Returned);
        game.All.Give(FakeOwn.Ann, "a");
        game.Returned.Clear();
        Assert.True(game.All.Free(FakeOwn.Ann).Ok);
        Assert.Empty(game.Returned);
    }

    /// <summary>It is on its way between the bag and her, or the horses' keeper isn't there: she stays, and so does what she wears.</summary>
    [Fact]
    public void SheIsNotSetFreeAsLongAsHerArmourCannotBeGivenBack()
    {
        var game = new FakeOwn { TakesBack = false };
        game.All.Give(FakeOwn.Ann, "a");
        var hers = game.Stalls[FakeOwn.Ann].Chosen!;
        hers.Armor = DragonArmor.Key;
        Assert.Equal(DragonArmor.Busy, game.All.Free(FakeOwn.Ann).Key);
        Assert.Same(hers, game.Stalls[FakeOwn.Ann].Chosen);
        Assert.Equal(DragonArmor.Key, hers.Armor);
        game.TakesBack = true;
        Assert.True(game.All.Free(FakeOwn.Ann).Ok);
        Assert.Null(game.Stalls[FakeOwn.Ann].Chosen);
        Assert.Equal([(FakeOwn.Ann, DragonArmor.Key)], game.Returned);
    }

    [Fact]
    public void HerCardTravelsWithTheHorses()
    {
        HorseView view = new() { Dragon = new() { Id = Guid.NewGuid(), Name = "Ember", Where = HorseWhereabouts.Out, Armor = DragonArmor.Key, ArmorStays = true,
            Armors = [new(DragonArmor.Key, 2, false), new(DragonArmor.Key, 1, true)] } };
        var writer = new NetWriter();
        view.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var got = HorseView.Decode(ref reader).Dragon!;
        Assert.Equal(view.Dragon.Armors, got.Armors);
        Assert.Equal(view.Dragon, got with { Armors = view.Dragon.Armors });
    }

    [Fact]
    public void TheFirstTamedDragonBringsTheRecipeAndTheGameSaysSo()
    {
        Learners host = new();
        DragonArmorRecipe recipe = new(host);
        Seconds(recipe, 5);
        Assert.Empty(host.Taught);
        host.Dragons[Ada] = true;       // the ride of taming has succeeded
        Seconds(recipe, 5);
        Assert.Equal([(Ada, true)], host.Taught);
    }

    [Fact]
    public void WhoOwnsADragonAlreadyGetsItAtTheNextLoginWithoutAWord()
    {
        Learners host = new();
        DragonArmorRecipe recipe = new(host);
        host.Dragons[Ada] = null;       // their character isn't known in the first moment
        Seconds(recipe, 3);
        Assert.Empty(host.Taught);
        host.Dragons[Ada] = true;
        Seconds(recipe, 3);
        Assert.Equal([(Ada, false)], host.Taught);
    }

    [Fact]
    public void WhoKnowsItKeepsItAndATryThatFailedIsMadeAgain()
    {
        Learners host = new();
        DragonArmorRecipe recipe = new(host);
        Seconds(recipe, 2);
        (host.Works, host.Dragons[Ada]) = (false, true);
        Seconds(recipe, 3);
        Assert.True(host.Taught.Count > 1);
        host.Works = true;
        Seconds(recipe, 1);
        var tries = host.Taught.Count;
        host.Dragons[Ada] = false;      // set free: nobody takes the recipe away
        Seconds(recipe, 3);
        Assert.Equal(tries, host.Taught.Count);
    }

    [Fact]
    public void WhereNobodyCanTellNothingHappensAndAnotherWhoComesLaterIsNotTakenForTheOneWhoLeft()
    {
        Learners host = new();
        DragonArmorRecipe recipe = new(host);
        (host.Known[Ada], host.Dragons[Ada]) = (null, true);
        Seconds(recipe, 3);
        Assert.Empty(host.Taught);
        host.Known[Ada] = false;
        host.Dragons[Ada] = false;
        Seconds(recipe, 2);
        host.Here.Remove(Ada);
        Seconds(recipe, 2);
        host.Here.Add(Ada);             // the game gives the number to somebody else, who owns a dragon
        host.Dragons[Ada] = true;
        (host.Dragons[Ben], host.Known[Ben]) = (false, false);
        host.Here.Add(Ben);
        Seconds(recipe, 2);
        Assert.Equal([(Ada, false)], host.Taught);
    }

    private static JsonElement File(params string[] path) => JsonDocument.Parse(
        System.IO.File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])),
        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }).RootElement;

    private static JsonElement TheItem => File("blocks", "dragon-armour.items.json").GetProperty("items").GetProperty(DragonArmor.Item);
    private static JsonElement TheRecipe => Assert.Single(File("content", "dragon-armor.json").GetProperty("recipes").GetProperty("add").EnumerateArray());

    [Fact]
    public void TheItemSaysItsNameInEveryLanguageAsTheWindowDoesAndHasAPicture()
    {
        Assert.Equal(("The Stolen Night", "legendary", 1), (TheItem.GetProperty("name").GetString(), TheItem.GetProperty("rarity").GetString(), TheItem.GetProperty("stack").GetInt32()));
        foreach (var language in (string[])["en", "fr", "de"])
        {
            var says = language == "en" ? TheItem : TheItem.GetProperty("texts").GetProperty(language);
            Assert.Equal(Texts.Get(language, DragonArmor.NameKey), says.GetProperty("name").GetString());
            Assert.False(string.IsNullOrWhiteSpace(says.GetProperty("description").GetString()));
        }
        Assert.Equal("icons/dragon-armor-night.png", TheItem.GetProperty("visual").GetProperty("icon").GetString());
        Assert.True(System.IO.File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, "icons", "dragon-armor-night.png")));
    }

    /// <summary>It is no horse's: nothing that goes through the horses' armours knows it.</summary>
    [Fact]
    public void NoHorseCanWearIt()
    {
        Assert.Null(HorseArmors.Find(DragonArmor.Key));
        Assert.DoesNotContain(HorseArmors.All, a => HorseArmors.ItemOf(a.Key) == DragonArmor.Item);
    }

    [Fact]
    public void ItIsMadeWhereTheLegendaryArmoursAreWithTheProposalsThings()
    {
        var legendary = File("content", "horse-armor-legend.json").GetProperty("recipes").GetProperty("add")[0];
        foreach (var field in (string[])["station", "menuGroup"])
            Assert.Equal(legendary.GetProperty(field).GetString(), TheRecipe.GetProperty(field).GetString());
        static string[] Stacks(JsonElement recipe, string list) =>
            [.. recipe.GetProperty(list).EnumerateArray().Select(s => $"{s.GetProperty("item").GetString()} {s.GetProperty("count").GetInt32()}")];
        Assert.Equal(["Material_T7_Celesthium_Bar 20", "Material_T7_Moonstone 20", "Material_T7_Diamond 10", "Material_T7_Sparkling_Dust 6",
            "Material_T7_Ancient_Infusion 4", "Material_T7_Archaic_Core 4", "Material_T7_WildBeast_Scales 15"], Stacks(TheRecipe, "inputs"));
        Assert.Equal([$"{HorseKinds.ModId}.{DragonArmor.Item} 1"], Stacks(TheRecipe, "outputs"));
    }

    // A world gives this one away a single time, so nothing of ours may ask for it: nobody could make a second one.
    [Fact]
    public void NothingAsksForWhatAWorldHasOnlyOnce()
    {
        var ours = new[] { "content", "blocks" }.SelectMany(folder => Directory.GetFiles(Path.Combine(AssetAndProjectTests.RepoRoot, folder), "*.json")).ToArray();
        Assert.Contains(ours, f => Path.GetFileName(f) == "dragon-trap.json");
        Assert.All(ours, f => Assert.DoesNotContain("Material_T7_Vorgoth_Blood", System.IO.File.ReadAllText(f)));
    }

    [Fact]
    public void TheRecipeAsksForTheKnowledgeTheCodeGives()
    {
        var known = Assert.Single(File("quests", "dragon-armor.json").GetProperty("knowledge").EnumerateObject());
        Assert.Equal((DragonArmor.Knowledge, "player"), (known.Name, known.Value.GetProperty("scope").GetString()));
        Assert.False(known.Value.TryGetProperty("type", out _));                // a yes or no
        Assert.Equal(new Dictionary<string, string>
        {
            ["knowledgeRequirement.knowledgeOrQueryId"] = NativeIds.Knowledge(HorseKinds.ModId, DragonArmor.Knowledge).ToString(),
            ["knowledgeRequirement.compareValue"] = "1",
            ["knowledgeRequirement.compareOperator"] = "Equals",
            ["knowledgeRequirement.type"] = "SimpleBool",
            ["knowledgeRequirement.isExplicitPlayerKnowledgeQuery"] = "True",
        }, TheRecipe.GetProperty("fields").EnumerateObject().ToDictionary(f => f.Name, f => f.Value.ToString()));
    }

    // ---------------------------------------------------------------------------------------------------- "Under the night sky"

    /// <summary>Ann on her own dragon of the first colour, which wears <paramref name="armor"/>.</summary>
    private static FakeOwn Aloft(string? armor, bool night = false)
    {
        var game = new FakeOwn { Night = night };
        game.All.Give(FakeOwn.Ann, "a");
        game.Stalls[FakeOwn.Ann].Chosen!.Armor = armor;
        Assert.True(game.All.Begin(FakeOwn.Ann, "a", borrowed: false).Ok);
        game.Run(5, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        return game;
    }

    /// <summary>What of her breath comes back in two seconds, from nearly none.</summary>
    private static double Gets(FakeOwn game)
    {
        game.Ride.Wind.Spend(1, WindRules.Of(game.Rule));
        game.Run(HorseWind.WaitsFor + 0.5);
        var from = game.Ride.Wind.Share;
        game.Run(2);
        return game.Ride.Wind.Share - from;
    }

    [Fact]
    public void UnderTheNightSkyHerBreathComesBackAQuarterFasterAndByDayAsEver()
    {
        var bare = Gets(Aloft(null, night: true));
        Assert.InRange(bare, 0.02, 0.6);
        Assert.Equal(bare, Gets(Aloft(DragonArmor.Key)), 6);                                              // by day nothing
        Assert.Equal(bare * 1.25, Gets(Aloft(DragonArmor.Key, night: true)), 6);
        // A later version's armour does nothing here, and neither does hers where the server has armour powers off.
        Assert.Equal(bare, Gets(Aloft("from-a-newer-version", night: true)), 6);
        var off = Aloft(DragonArmor.Key, night: true);
        off.Rule.ArmorPowers = false;
        off.Run(OwnRide.LooksAtArmor);
        Assert.Equal(bare, Gets(off), 6);
    }

    [Fact]
    public void ItComesWithDuskGoesWithDawnAndWithTheArmourTakenOff()
    {
        var game = Aloft(DragonArmor.Key);
        var day = Gets(game);
        game.Night = true;                                                                                // dusk
        Assert.Equal(day * 1.25, Gets(game), 6);
        Assert.Equal(day * 1.25, Gets(game), 6);                                                          // by night
        game.Night = false;                                                                               // dawn
        Assert.Equal(day, Gets(game), 6);
        game.Night = true;
        game.Stalls[FakeOwn.Ann].Chosen!.Armor = null;                                                    // taken off in the middle of it
        game.Run(OwnRide.LooksAtArmor * 2);
        Assert.Equal(day, Gets(game), 6);
    }

    [Fact]
    public void HerRiderIsShownThePowerForAsLongAsItHoldsAndTheySit()
    {
        var game = Aloft(DragonArmor.Key);
        game.Run(10);
        Assert.Empty(game.Shone);                                                                        // by day
        game.Night = true;
        game.Run(10);
        Assert.All(game.Shone, s => Assert.Equal((FakeOwn.Ann, ArmorPowers.Lasts), (s.Rider, s.Seconds)));
        Assert.InRange(game.Shone.Count, 3, 5);
        // It is renewed before it runs out.
        Assert.All(game.Shone.Zip(game.Shone.Skip(1)), two => Assert.True(two.Second.At - two.First.At < ArmorPowers.Lasts - 1));

        void NoMore()
        {
            var count = game.Shone.Count;
            game.Run(10);
            Assert.Equal(count, game.Shone.Count);
        }

        game.Stalls[FakeOwn.Ann].Chosen!.Armor = null;
        game.Run(OwnRide.LooksAtArmor * 2);
        NoMore();
        var before = game.Shone.Count;
        game.Stalls[FakeOwn.Ann].Chosen!.Armor = DragonArmor.Key;
        game.Run(OwnRide.LooksAtArmor * 2);
        Assert.Equal(before + 1, game.Shone.Count);                                                      // at once
        // Off her back: nothing is shown any more, and what is there runs out.
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.1);
        Assert.Equal(OwnPhase.Goes, game.Ride.Phase);
        NoMore();
    }

    [Fact]
    public void SheRestsAsMuchQuickerOnTheGroundWithNobodyOnHer()
    {
        static double Waits(bool night)
        {
            var game = new FakeOwn { Night = night };
            game.All.Give(FakeOwn.Ann, "b");
            game.Stalls[FakeOwn.Ann].Chosen!.Armor = DragonArmor.Key;
            Assert.True(game.All.Call(FakeOwn.Ann).Ok);
            game.Run(90, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Waits);
            Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
            var got = Gets(game);
            Assert.Empty(game.Shone);
            return got;
        }

        var day = Waits(false);
        Assert.InRange(day, 0.02, 0.6);
        Assert.Equal(day * 1.25, Waits(true), 6);
    }

    // ---------------------------------------------------------------------------------------------------- what everybody is told of its stars

    [Fact]
    public void EverybodyNearIsToldOfItsStarsWhileSheWearsIt()
    {
        var game = Aloft(DragonArmor.Key);
        game.Told.Clear();
        game.Run(10);
        Assert.InRange(game.Told.Count, 9, 11);
        Assert.All(game.Told, t => Assert.Equal((game.Ride.Body, NightSeen.Worn | NightSeen.Ridden, 1f, -1f), (t.Word.Body, t.Word.What, t.Word.Size, t.Word.Moon)));
        game.Stalls[FakeOwn.Ann].Chosen!.Armor = null;                           // taken off in the middle: said once, and no more
        game.Told.Clear();
        game.Run(5);
        Assert.Equal(NightSeen.Nothing, Assert.Single(game.Told).Word.What);
    }

    [Fact]
    public void NothingIsToldWithoutItWithoutHerLooksOrWithEffectsOff()
    {
        var bare = Aloft(null, night: true);
        bare.Run(5);
        Assert.Empty(bare.Told);
        Assert.Empty(bare.Nights);
        var unlit = Aloft(null, night: true);
        unlit.Drawable = false;
        unlit.Stalls[FakeOwn.Ann].Chosen!.Armor = DragonArmor.Key;
        unlit.Run(5);
        Assert.Empty(unlit.Told);
        Assert.Empty(unlit.Nights);                                              // nobody's first night is used up unseen
        var plain = Aloft(null, night: true);
        plain.Draws = false;                                                     // the game can't give her the look yet: no stars on bare wings
        plain.Stalls[FakeOwn.Ann].Chosen!.Armor = DragonArmor.Key;
        plain.Run(5);
        Assert.Empty(plain.Told);
        Assert.Empty(plain.Nights);
        plain.Draws = true;
        plain.Run(1);
        Assert.NotEmpty(plain.Told);
        Assert.Equal([FakeOwn.Ann], plain.Nights);
        var off = Aloft(null, night: true);
        off.Rule.EffectsAmount = EffectsAmount.Off;
        off.Stalls[FakeOwn.Ann].Chosen!.Armor = DragonArmor.Key;
        off.Run(5);
        Assert.Empty(off.Told);
        off.Rule.EffectsAmount = EffectsAmount.Reduced;
        off.Run(2);
        Assert.All(off.Told, t => Assert.True((t.Word.What & NightSeen.Less) != 0));
        Assert.NotEmpty(off.Told);
    }

    [Fact]
    public void TheFirstNightOnHerIsSaidOnceAndNightfallBringsTheMoon()
    {
        var game = Aloft(DragonArmor.Key);
        game.Run(2);
        Assert.Empty(game.Nights);
        game.Night = true;                                                       // night falls while she is ridden
        var fell = game.Clock;
        game.Run(10);
        Assert.Equal([FakeOwn.Ann], game.Nights);
        Assert.Single(game.Told, t => (t.Word.What & NightSeen.First) != 0);
        var moons = game.Told.Where(t => t.Word.Moon >= 0).ToArray();
        Assert.InRange(moons[0].Word.Moon, 0, 0.1f);
        Assert.All(moons, t => Assert.Equal(t.At - fell, t.Word.Moon, 0.2));
        game.Run(NightShow.MoonLasts);
        Assert.Equal(-1, game.Told[^1].Word.Moon);
        // Off her back and gone: told that nobody sits on her, and at the end that there is nothing left.
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.1);
        game.Run(1);
        Assert.Equal(NightSeen.Nothing, game.Told[^1].Word.What & NightSeen.Ridden);
        game.Run(OwnNumbers.LeavesFor + 1);
        Assert.Equal(NightSeen.Nothing, game.Told[^1].Word.What);
    }

    [Fact]
    public void WhoGetsOnAfterDarkSeesNoMoon()
    {
        var game = Aloft(DragonArmor.Key, night: true);
        game.Run(5);
        Assert.All(game.Told, t => Assert.Equal(-1, t.Word.Moon));
        Assert.Equal([FakeOwn.Ann], game.Nights);
    }

    [Theory]
    [InlineData("died")]
    [InlineData("left")]
    [InlineData("body gone")]
    public void HoweverTheyComeOffHerTheLastWordIsThatNothingIsLeft(string how)
    {
        var game = Aloft(DragonArmor.Key, night: true);
        game.Run(2);
        if (how == "died") game.Throws(RideReason.Forced);
        else if (how == "left") game.Throws(RideReason.Disconnected);
        else game.Dragon.Gone = true;
        game.Run(OwnNumbers.LeavesFor + 2);
        Assert.Equal(NightSeen.Nothing, game.Told[^1].Word.What);
        var said = game.Told.Count;
        game.Run(5);
        Assert.Equal(said, game.Told.Count);
    }

    [Fact]
    public void ABoostIsSaidOnce()
    {
        var game = Aloft(DragonArmor.Key);
        game.Run(1);
        game.Told.Clear();
        game.Hold(1, keys: PlayerInputButtons.Sprint).Run(1.5);
        Assert.Single(game.Told, t => (t.Word.What & NightSeen.Boosts) != 0);
    }

    [Fact]
    public void InTheLongDiveWithShutWingsHerWayIsSaidManyTimesASecond()
    {
        var game = Aloft(DragonArmor.Key);
        game.High = (_, _) => -3000;
        game.Hold(1).Pitch = -75;
        game.Run(15, () => game.Ride.Way!.Plunges);
        Assert.True(game.Ride.Way!.Plunges);
        game.Run(0.2);
        game.Told.Clear();
        game.Run(1);
        Assert.InRange(game.Told.Count, 7, 12);
        Assert.All(game.Told, t => Assert.True((t.Word.What & NightSeen.Shuts) != 0 && t.Word.Way.Y < -20, $"{t.Word}"));
    }
}
