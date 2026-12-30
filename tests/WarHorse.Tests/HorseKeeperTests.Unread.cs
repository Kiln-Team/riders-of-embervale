// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// A save in which something of the mounts can't be read: only that is missing, its owner reads why, and the save keeps it letter for letter.
public sealed partial class HorseKeeperTests
{
    /// <summary>As Kiln reads and writes the notes.</summary>
    private static readonly JsonSerializerOptions AsKiln = new() { IncludeFields = true, WriteIndented = false };

    private static string Written(StableRecord stable) => JsonSerializer.Serialize(stable, AsKiln);

    /// <summary>Clack, a bay that was called last and has a record with Kiln, and a black horse at home; then <paramref name="broken"/> in the place of <paramref name="whole"/>.</summary>
    private (string Note, string Stable) ASaveWith(string whole, string broken)
    {
        var pet = Grant("bay");
        string Made(string save) => save.Replace("00000001-0001-0002-0304-05060708090a", pet.Value.ToString(), StringComparison.Ordinal).Replace("dusk", "bay", StringComparison.Ordinal)
            .Replace("strider", "horse", StringComparison.Ordinal);
        var (note, stable) = (Made(LaterNote), Made(LaterStable));
        Assert.Contains(whole, stable);
        return (note, stable.Replace(whole, broken, StringComparison.Ordinal));
    }

    private void Load(string note, string stable)
    {
        _world.Records[Ada] = JsonSerializer.Deserialize<HorseRecord>(note, AsKiln)!;
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(stable, AsKiln)!;
        _kiln.As(_mod, _keeper.Reset);
        _world.Warnings.Clear();
    }

    private (string, string) Saved => (JsonSerializer.Serialize(_world.RecordOf(Ada), AsKiln), Written(_world.StableOf(Ada)));

    /// <summary>The window as its owner gets it, with nothing in the bag.</summary>
    private HorseView View => HorseView.Of(Horses, _ada.Entity.Id, _world.Rules, []);

    [Theory]
    [InlineData("\"Gifts\":{\"Speed\":0.9", "\"Gifts\":{\"Speed\":\"swift\"", "$.Gifts.Speed")]
    [InlineData("\"Share\":0.4", "\"Share\":[0.4,1]", "$.Share")]
    [InlineData("\"Id\":\"0000000b-0001-0002-0304-05060708090a\"", "\"Id\":11", "$.Id")]        // not even who it is
    [InlineData("\"Name\":\"Clack\"", "\"Name\":{\"en\":\"Clack\"}", "$.Name")]
    public void TheOneCalledLastCantBeReadAndTheOthersAreThere(string whole, string broken, string where)
    {
        var (note, stable) = ASaveWith(whole, broken);
        Load(note, stable);

        // The window opens with both. All that can be asked of the broken one is greyed out, and the line says why.
        Assert.Equal([Unread.One, "black"], View.Horses.Select(h => h.Livery));
        Assert.Equal(("Clack", true, true), (View.Horses[0].Name, View.Horses[0].Chosen, View.Horses[0].IsUnread));
        var page = WindowModel.Of(true, View, 0);
        Assert.Equal(("stable/unread", View.Horses[0].Id), (page.NoteKey, page.Picked));
        Assert.False(page.CanCall || page.CanRename || page.CanSetFree || page.CanChangeArmor || page.CanChangeLook);

        // Asked all the same, by a command, nothing happens.
        var its = View.Horses[0].Id;
        Assert.Equal("stable/unread", Call().Key);
        Assert.All([Ask(p => _keeper.Call(p, its)), Ask(p => _keeper.Free(p, its)), Ask(p => _keeper.Dress(p, its, "t2")), Ask(p => _keeper.Dress(p, its, null)),
            Ask(p => Task.FromResult(_keeper.Rename(p, "Other", its)))], answer => Assert.Contains(answer.Key, (string[])["stable/unread", "horse/call-wait"]));
        Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal((note, stable), Saved);
        // One line in the log, however often the window asks.
        var warned = Assert.Single(_world.Warnings);
        Assert.Contains("can't be read", warned);
        Assert.Contains($"Path: {where} ", warned);

        // The other one can be called, named and sent home, and the broken one stays as it was.
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal("kiln-warhorse:horse-black", TheHorse().Definition);
        Assert.True(Ask(p => Task.FromResult(_keeper.Rename(p, "Nero", Id("black")))).Ok);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        var broke = JsonDocument.Parse(stable).RootElement.GetProperty("Horses")[0].GetRawText();
        Assert.Contains(broke, Saved.Item2);

        // And after the next start it is still so.
        var last = Saved;
        Load(last.Item1, last.Item2);
        Assert.Equal([Unread.One, "black"], Horses.Select(h => h.Livery));
        Assert.Equal((true, "Nero"), (Horse("black").Chosen, Horse("black").Name));
        Assert.Contains(broke, Saved.Item2);
    }

    /// <summary>One that is at home can't be read: the one that was called last comes as ever, and a new one still finds a stall.</summary>
    [Fact]
    public void OneAtHomeThatCantBeReadIsInNobodysWay()
    {
        var (note, stable) = ASaveWith("\"Coat\":\"black\"", "\"Coat\":[\"black\"]");
        Load(note, stable);
        Assert.Equal(["bay", Unread.One], Horses.Select(h => h.Livery));
        Assert.Equal("horse/coming", Call().Key);
        Assert.True(Tame(Wild("grey")).Reply.Ok);
        Assert.Equal(["bay", Unread.One, "grey"], Horses.Select(h => h.Livery));
        Assert.Contains("\"Coat\":[\"black\"]", Saved.Item2);
        // Whoever is set free makes room for the next in the row, which isn't made up for that.
        Assert.True(Free(Id("grey")).Ok);
        Assert.True(Free(Id("bay")).Ok);
        Assert.Equal([Unread.One], Horses.Select(h => h.Livery));
        Assert.Equal("stable/unread", Call().Key);
        Assert.Contains("\"Coat\":[\"black\"]", Saved.Item2);
    }

    /// <summary>What is no animal at all is kept too, and what never was one goes as before.</summary>
    [Fact]
    public void WhatIsNoAnimalInTheListStaysThere()
    {
        var stable = JsonSerializer.Deserialize<StableRecord>("""{"Horses":[5,null,"Bella"],"Chosen":"0000000b-0001-0002-0304-05060708090a"}""", AsKiln)!;
        stable.Agree(new HorseRecord(), default);
        Assert.Equal((2, new Guid("0000000b-0001-0002-0304-05060708090a")), (stable.Horses.Count, stable.Chosen));
        Assert.All(stable.Horses, one => Assert.True(one.IsUnread && one.IsAway && one.Id != Guid.Empty));
        Assert.StartsWith("""{"Horses":[5,"Bella"],""", Written(stable));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<StableRecord>("""{"Horses":{"Bella":1}}""", AsKiln));
        Assert.Null(JsonSerializer.Deserialize<StableRecord>("""{"Horses":null}""", AsKiln)!.Horses);
    }

    /// <summary>The whole note can't be read: one card says it for all, nothing can be asked, and nothing new may come into what is only a stand-in.</summary>
    [Fact]
    public void AStableThatCantBeReadAtAllTakesNothingInAndGivesNothingAway()
    {
        var (note, _) = ASaveWith("Clack", "Clack");
        _world.Records[Ada] = JsonSerializer.Deserialize<HorseRecord>(note, AsKiln)!;
        _world.Stables[Ada] = StableRecord.Unreadable();
        var card = Assert.Single(View.Horses);
        Assert.Equal((Unread.All, "", true, 1), (card.Livery, card.Name, card.Chosen, View.Stalls));
        var page = WindowModel.Of(true, View, 0);
        Assert.Equal((WindowPage.Stable, "stable/unread-all"), (page.Page, page.NoteKey));
        Assert.False(page.CanCall || page.CanRename || page.CanSetFree || page.CanChangeArmor || page.ShowOrders);

        Bag.AddRange(["t2", DragonArmor.Key]);
        var hers = new TamedDragon { Id = Guid.NewGuid() };
        Assert.All([Call(), Ask(_keeper.SendHome), Ask(_keeper.Follow), Ask(p => _keeper.Free(p, card.Id)), Ask(p => _keeper.Dress(p, card.Id, "t2")),
            Ask(p => _keeper.DressDragon(p, hers, DragonArmor.Key)), Ask(p => Task.FromResult(_keeper.Rename(p, "Other", null))), Ask(p => _keeper.Give(p, "grey", null)),
            Ask(p => Task.FromResult(_keeper.MayTame(p))), Tame(Wild("grey")).Reply], answer => Assert.Equal((false, "stable/unread-all"), (answer.Ok, answer.Key)));
        // The wild one goes on living, an armour stays where it is, and nothing is written about the horse that Kiln has.
        Assert.Equal((0, null), (_wentWild, hers.Armor));
        Assert.Equal("stable/unread-all", _kiln.As(_mod, () => _keeper.Returns(_ada.Entity.Id, DragonArmor.Key))?.Key);
        Assert.Equal(["t2", DragonArmor.Key], Bag);
        Assert.Empty(_world.StableOf(Ada).Owed);
        Assert.Equal(note, JsonSerializer.Serialize(_world.RecordOf(Ada), AsKiln));
        Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        _kiln.As(_mod, () => _keeper.Tick(HorseKeeper.HandOverEvery));
        _kiln.Step(5);
        Assert.Single(Horses);
        // Whoever else plays here has theirs.
        var ben = Join(Ben);
        Assert.Equal("horse/first", Ask(_keeper.Call, ben).Key);
    }

    /// <summary>Only the note about the one that is out can't be read: the stable has the same of it, and all goes on.</summary>
    [Fact]
    public void WithoutTheNoteTheStableSaysWhatItSaid()
    {
        var (_, stable) = ASaveWith("Clack", "Clack");
        Load("{}", stable);
        Assert.Equal((2, "Clack", "bay"), (Horses.Count, State.Name, State.Livery));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal((2, "Clack"), (Horses.Count, State.Name));
    }

    /// <summary>The next start of a version that can't read the note: it stands in the save as it was, and something else stands in for it.</summary>
    private void LoadWithoutTheNote(string stable)
    {
        Load("{}", stable);
        _world.Records[Ada] = HorseRecord.Unreadable();
        _kiln.As(_mod, _keeper.Reset);
    }

    /// <summary>The note stays in the save as it was while life goes on without it. The version that can read it again finds an old note then, and none of them becomes what stands in there.</summary>
    [Fact]
    public void ANoteThatCanBeReadAgainTakesNobodysPlace()
    {
        var (note, stable) = ASaveWith("Clack", "Clack");
        LoadWithoutTheNote(stable);
        var gifts = Horse("bay").Gifts;
        Assert.True(Ask(p => Task.FromResult(_keeper.Rename(p, "Bella", null))).Ok);
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.True(Ask(p => Task.FromResult(_keeper.Rename(p, "Nero", null))).Ok);
        Assert.Equal([("bay", "Bella", false), ("black", "Nero", true)], Horses.Select(h => (h.Livery, h.Name, h.Chosen)));

        // Once more without it, and then with it.
        LoadWithoutTheNote(Saved.Item2);
        Assert.Equal([("bay", "Bella", false), ("black", "Nero", true)], Horses.Select(h => (h.Livery, h.Name, h.Chosen)));
        Load(note, Saved.Item2);
        Assert.Equal([("bay", "Bella", false), ("black", "Nero", true)], Horses.Select(h => (h.Livery, h.Name, h.Chosen)));
        Assert.Equal((gifts, HorseGifts.Average, "t3"), (Horse("bay").Gifts, Horse("black").Gifts, Horse("black").Armor));
        // From here on the note is the truth again.
        Assert.Equal("horse/coming", Call("bay").Key);
        Load(Saved.Item1, Saved.Item2);
        Assert.Equal([("bay", "Bella", true), ("black", "Nero", false)], Horses.Select(h => (h.Livery, h.Name, h.Chosen)));
        Assert.DoesNotContain("NoteIsOld", Saved.Item2);
    }

    /// <summary>Set free while the note about it couldn't be read: that note doesn't bring it back.</summary>
    [Fact]
    public void ANoteThatCanBeReadAgainBringsNobodyBack()
    {
        var (note, stable) = ASaveWith("Clack", "Clack");
        LoadWithoutTheNote(stable);
        Assert.True(Free(Id("bay")).Ok);
        var one = Saved.Item2;
        Assert.True(Free(Id("black")).Ok);
        var none = Saved.Item2;
        Load(note, one);
        Assert.Equal(["black"], Horses.Select(h => h.Livery));
        Load(note, none);
        Assert.Empty(Horses);
    }

    /// <summary>Neither the one that was called last nor the note about it can be read, but Kiln still has its record. Whoever is called instead stays who it is.</summary>
    [Fact]
    public void WhoeverIsCalledInsteadStaysWhoItIs()
    {
        var (_, stable) = ASaveWith("\"Share\":0.4", "\"Share\":[0.4,1]");
        LoadWithoutTheNote(stable);
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal([Unread.One, "black"], Horses.Select(h => h.Livery));
        Assert.Equal("kiln-warhorse:horse-black", TheHorse().Definition);
        Assert.Contains("\"Share\":[0.4,1]", Saved.Item2);
    }

    /// <summary>One that is won stays who it is too.</summary>
    [Fact]
    public void WhoeverIsTamedInsteadStaysWhoItIs()
    {
        var (_, stable) = ASaveWith("\"Share\":0.4", "\"Share\":[0.4,1]");
        LoadWithoutTheNote(stable);
        Assert.True(Tame(Wild("grey")).Reply.Ok);
        Assert.Equal([Unread.One, "black", "grey"], Horses.Select(h => h.Livery));
    }

    /// <summary>Really letter for letter: spaces, signs that Kiln would write another way, and half a sign, which can't be written at all.</summary>
    [Theory]
    [InlineData("{ \"Id\": 5,  \"Name\": \"Bär & Söhne\" }", "Bär & Söhne")]
    [InlineData("{\"Id\":\"0000000b-0001-0002-0304-05060708090a\",\"Share\":\"\",\"Name\":\"\\ud83d\"}", null)]
    [InlineData("{\"Id\":\"\\ud83d\",\"Name\":\"Clack\",\"Share\":1.50e0}", "Clack")]
    [InlineData("\"\\ud83d\"", null)]
    public void WhatCantBeReadIsWrittenAsItStoodThere(string broken, string? name)
    {
        var stable = JsonSerializer.Deserialize<StableRecord>($$"""{"Horses":[{{broken}},{"Id":"0000000c-0001-0002-0304-05060708090a","Coat":"black","Name":"Nero"}],"Chosen":"0000000c-0001-0002-0304-05060708090a"}""", AsKiln)!;
        stable.Agree(new HorseRecord(), default);
        Assert.Equal([(true, name), (false, "Nero")], stable.Horses.Select(h => (h.IsUnread, h.Name)));
        Assert.StartsWith($$"""{"Horses":[{{broken}},{"Id":"0000000c-""", Written(stable));
    }

    /// <summary>What a later version notes of a whole stable, and this one has no word for.</summary>
    [Fact]
    public void WhatALaterVersionWritesOfTheStableStays()
    {
        var (note, stable) = ASaveWith("\"KnowsHerds\":", "\"Perches\":{\"Of\":[3,4]},\"KnowsHerds\":");
        Load(note, stable);
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Contains("\"Perches\":{\"Of\":[3,4]}", Saved.Item2);
    }

    /// <summary>The one the horn called is gone for good: the next one is one that can come.</summary>
    [Fact]
    public void TheNextOneTheWindowOpensOnIsOneThatCanCome()
    {
        var (note, stable) = ASaveWith("\"Coat\":\"black\"", "\"Coat\":[\"black\"]");
        Load(note, stable);
        Assert.True(Tame(Wild("grey")).Reply.Ok);
        Assert.Equal("horse/coming", Call("bay").Key);
        Assert.True(Free(Id("bay")).Ok);
        Assert.Equal([(Unread.One, false), ("grey", true)], Horses.Select(h => (h.Livery, h.Chosen)));
    }

    /// <summary>It has its stall: no other one is tamed into that. Only an admin can take it out, and what it was stands in the log then.</summary>
    [Fact]
    public void OneThatCantBeReadHasItsStallUntilAnAdminTakesItOut()
    {
        _world.Rules.HorsesPerPlayer = 2;
        var (note, stable) = ASaveWith("\"Coat\":\"black\"", "\"Coat\":[\"black\"]");
        Load(note, stable);
        Assert.Equal("stable/full", Tame(Wild("grey")).Reply.Key);
        Assert.Equal("stable/full", Ask(p => Task.FromResult(_keeper.MayTame(p))).Key);
        Assert.Equal((2, 2), (View.Horses.Count, View.Stalls));
        _world.Warnings.Clear();
        Assert.True(Ask(p => _keeper.Remove(p, Horse(Unread.One).Id)).Ok);
        Assert.Contains("\"Coat\":[\"black\"]", Assert.Single(_world.Warnings));
        Assert.Equal(["bay"], Horses.Select(h => h.Livery));
        Assert.True(Tame(Wild("grey")).Reply.Ok);
    }

    [Fact]
    public void ANoteThatCantBeReadHasOneStandInAndOneLineInTheLog()
    {
        var (asked, broken, warnings) = (0, true, new List<string>());
        var whole = new DragonStall();
        var notes = new Notes<DragonStall>("The note about the dragon", who =>
        {
            asked++;
            return who == Ada && broken ? throw new InvalidDataException("character/1 key 'dragons' does not read as DragonStall") : whole;
        }, DragonStall.Unreadable, warnings.Add);
        var stands = notes.Of(Ada);
        Assert.True(stands.IsUnread);
        for (var again = 0; again < 5; again++) Assert.Same(stands, notes.Of(Ada));
        Assert.Equal(1, asked);
        Assert.Contains("does not read as DragonStall", Assert.Single(warnings));
        Assert.Same(whole, notes.Of(Ben));   // everybody else has theirs
        // Another world, or the same one repaired.
        broken = false;
        Assert.Same(stands, notes.Of(Ada));
        notes.Forget();
        Assert.Same(whole, notes.Of(Ada));
        Assert.Single(warnings);
    }

    /// <summary>An extreme saved fall date does not throw when opening the stable or cost the player their horses.</summary>
    [Fact]
    public void AnExtremeFallDateStillOpensTheStableAndKeepsEveryHorse()
    {
        var (note, stable) = ASaveWith("\"HealthMax\":500,\"HomeSince\":null,\"FellAt\":null", "\"HealthMax\":500,\"HomeSince\":null,\"FellAt\":\"9999-12-31T23:59:59Z\"");
        Load(note, stable);
        try
        {
            Stable.Open(_keeper);
            var horses = _kiln.As(_mod, () => Stable.HorsesOf(_ada.Entity.Id));
            Assert.Equal(["bay", "black"], horses.Select(h => h.Livery));
            Assert.Equal((HorseWhereabouts.Downed, TimeSpan.Zero), (horses[1].Where, horses[1].RestsFor));

            var view = HorseView.Of(horses, _ada.Entity.Id, _world.Rules, []);
            var page = WindowModel.Of(true, view, 0);
            Assert.Equal((WindowPage.Stable, 2), (page.Page, view.Horses.Count));
            var damaged = WindowModel.Of(true, view, 0, horses[1].Id);
            Assert.Equal(("window/rested-other-note", true), (damaged.NoteKey, damaged.CanCall));
        }
        finally { Stable.Reset(); }

        // Both the healthy chosen mount and the damaged entry remain usable.
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("horse/rested", Call("black").Key);
        Assert.Null(_world.RecordOf(Ada).FellAt);

        // Extreme dates on the chosen mount (both bounds) also leave StateOf and HorsesOf working.
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        _world.RecordOf(Ada).FellAt = DateTime.MaxValue;
        Assert.Equal((HorseWhereabouts.Downed, TimeSpan.Zero), (State.Where, State.RestsFor));
        _world.RecordOf(Ada).FellAt = DateTime.MinValue;
        Assert.Equal((HorseWhereabouts.Downed, TimeSpan.Zero), (State.Where, State.RestsFor));
    }

    /// <summary>Rest and call cooldowns also stay safe when the clock itself stands at the end of DateTime, or steps backwards.</summary>
    [Fact]
    public void CooldownsAndRestAtExtremeDatesDoNotOverflow()
    {
        _world.UtcNow = new(9999, 12, 31, 23, 59, 59, DateTimeKind.Utc);
        Assert.Equal("horse/first", Ask(_keeper.Call).Key);
        Assert.Equal(TimeSpan.FromSeconds(3), State.CallReadyIn);
        Assert.Equal("horse/call-wait", Ask(_keeper.Call).Key);

        // Failed unasked fetch at the end of DateTime does not overflow _notBefore.
        Assert.Equal("horse/stays", Ask(_keeper.Stay).Key);
        PlaceBody(300);
        var search = new TaskCompletionSource<bool>();
        _world.Searches.Enqueue(search.Task);
        var sent = _kiln.As(_mod, () => _keeper.Send(_keeper.Bodies.Single(), PetOrder.Follow));
        _kiln.StepUntil(() => _world.Expected.Count == 2, maxSteps: 100);
        _world.Roof = true;
        search.SetResult(true);
        _kiln.StepUntil(() => sent.IsCompleted, maxSteps: 100);
        Assert.False(sent.Result);
        _world.Roof = false;
        Assert.False(Sent(PetOrder.Follow));
        Assert.Equal(2, _world.Expected.Count);

        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.Equal(TimeSpan.FromMinutes(5), State.RestsFor);

        // A clock stepping backwards neither overflows nor locks the player out.
        _world.UtcNow -= TimeSpan.FromHours(1);
        Assert.Equal((TimeSpan.Zero, TimeSpan.Zero), (State.CallReadyIn, State.RestsFor));
    }
}
