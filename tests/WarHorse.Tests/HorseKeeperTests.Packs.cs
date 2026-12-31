// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed partial class HorseKeeperTests
{
    [Fact]
    public void RemovingTheLastCalledMountsPackKeepsItsWholeSaveUntilItReturns()
    {
        using var folders = new ContentPackTests(TestContext.Current.TestOutputHelper!);
        var pack = folders.Make("dusk", 6);
        var record = JsonSerializer.Deserialize<HorseRecord>(LaterNote.Replace("dusk", "dusk-red"))!;
        var stable = JsonSerializer.Deserialize<StableRecord>(LaterStable.Replace("strider", "dusk").Replace("\"dusk\",\"Animal", "\"dusk-red\",\"Animal"))!;
        var horse = stable.TheChosen!;
        using (Mounts.Install([pack], Assert.Fail))
        {
            horse.Say();
            Assert.Equal(pack.Id, horse.Pack);
            horse.Armor = "t2";
            horse.Care = new() { Food = .25, Water = .75, Rested = .4 };
            horse.Heat = .42;
            horse.HomePlace = Guid.NewGuid();
            horse.Comes = record.Comes = true;
        }
        var saved = JsonSerializer.Serialize(stable);
        _world.Records[Ada] = record;
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(saved)!;
        _world.Warnings.Clear();
        Assert.Equal("stable/pack", Call().Key);
        Assert.Equal("stable/pack", _kiln.As(_mod, () => _keeper.Rename(_ada.Entity.Id, "Gone", Clack)).Key);
        Assert.Equal("stable/pack", Ask(p => _keeper.Free(p, Clack)).Key);
        Assert.Equal(HorseWhereabouts.Home, State.Where);
        Assert.Equal("Clack", State.Name);
        var writer = new NetWriter();
        new HorseView { Ready = true, Horses = [HorseCard.Of(State, _ada.Entity.Id)] }.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var model = WindowModel.Of(true, HorseView.Decode(ref reader), 0);
        Assert.Equal("window/pack", model.NoteKey);
        Assert.Equal(pack.Name, Assert.Single(model.NoteArgs));
        Assert.False(model.CanRename || model.CanCall || model.CanSetFree || model.CanChangeArmor);
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Empty(_world.Warnings);
        Assert.Equal(saved, JsonSerializer.Serialize(_world.StableOf(Ada)));
        using (Mounts.Install([pack with { Id = "different" }], Assert.Fail))
            Assert.True(_world.StableOf(Ada).TheChosen!.IsAway);
        using (Mounts.Install([pack], Assert.Fail))
        {
            Assert.False(_world.StableOf(Ada).TheChosen!.IsAway);
            Assert.Equal(saved, JsonSerializer.Serialize(_world.StableOf(Ada)));
        }
    }

    /// <summary>Its saddle is a model of the pack, not of the mod: with the wrong one it would go on looking like a wild animal until the next call.</summary>
    [Fact]
    public void APacksAnimalThatStaysInItsWildBodyGetsItsOwnSaddle()
    {
        using var folders = new ContentPackTests(TestContext.Current.TestOutputHelper!);
        using var installed = Mounts.Install([folders.Make("dusk", 6)], Assert.Fail);
        _kiln.As(_mod, () => Stand.Define(_world.Rules));
        _world.TakesBodies = true;
        var tamed = Tame(Wild("dusk-red") with { Body = FakeWorld.FirstOfTheKit, HandOver = () => () => Assert.Fail("it is ours") });
        Assert.Equal((true, FakeWorld.FirstOfTheKit), (tamed.Reply.Ok, tamed.Body));
        Assert.Equal(BlockIds.Derive("test-dusk", "model", _world.Looks.NameOf("dusk-red", null)), _world.LooksOn[tamed.Body]);
    }

    /// <summary>It was out when the server started without its pack. Another one is called, ridden and sent home, and then the pack is there again.</summary>
    [Fact]
    public void AnotherMountCanBeCalledWhileAPackIsGoneAndItsOwnComesBackAsItWas()
    {
        using var folders = new ContentPackTests(TestContext.Current.TestOutputHelper!);
        var pack = folders.Make("dusk", 6);
        string kind;
        using (Mounts.Install([pack], Assert.Fail))
        {
            _kiln.As(_mod, () => Stand.Define(_world.Rules));
            kind = HorseKinds.DefinitionOf("dusk-red");
        }
        var pet = Wait(() => Pets.Grant(_ada, kind, PetRequest.New())).Pet!.Id;
        Assert.True(Wait(() => Pets.Summon(_ada, pet, PetRequest.New())).Ok);
        string Made(string save) => save.Replace("00000001-0001-0002-0304-05060708090a", pet.Value.ToString()).Replace("\"dusk\"", "\"dusk-red\"")
            .Replace("\"Animal\":\"strider\",", "\"Animal\":\"dusk\",\"Pack\":\"test-dusk\",\"PackName\":\"dusk\",").Replace("\"Share\":0.4,\"HealthMax\":612,\"HomeSince\":null,\"FellAt\":null,\"Comes\":false},{", "\"Heat\":0.42,\"Share\":0.4,\"HealthMax\":612,\"HomeSince\":null,\"FellAt\":null,\"Comes\":false,\"HomePlace\":\"00000033-0001-0002-0304-05060708090a\"},{");
        _world.Records[Ada] = JsonSerializer.Deserialize<HorseRecord>(Made(LaterNote))!;
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(Made(LaterStable))!;
        var its = MyStable.Find(Clack)!;
        Assert.Equal((true, "dusk", .42), (its.IsAway, its.NeedsPack, its.Heat));
        // While it was out the live pet supplied health. Without its definition on restart
        // that pet cannot tell us the state of the animal in the saved stall.
        _world.Records[Ada].Share = null;
        its.Care = new() { Food = .12, Water = .18, Rested = .15 };
        var saved = (its.Share, its.HomeSince, its.HealthMax, its.FellAt, its.Comes, JsonSerializer.Serialize(its.Care));

        Assert.Equal("stable/pack", Call().Key);
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal(Guid.Empty, its.Pet);
        Assert.Equal(saved, (its.Share, its.HomeSince, its.HealthMax, its.FellAt, its.Comes, JsonSerializer.Serialize(its.Care)));
        Assert.Equal("black", HorseKinds.LiveryOf(Assert.Single(_kiln.Pets.Of(Ada), p => p.Life != PetLife.Released).Definition));
        Assert.Single(_kiln.Pets.Bodies);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        // Two starts, one of them without the pack.
        for (var i = 0; i < 2; i++)
        {
            _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(JsonSerializer.Serialize(MyStable))!;
            _kiln.As(_mod, _keeper.Reset);
            Assert.Equal("stable/pack", Ask(p => _keeper.Call(p, Clack)).Key);
        }

        using var installed = Mounts.Install([pack], Assert.Fail);
        Assert.Equal("horse/coming", Call("dusk-red").Key);
        its = MyStable.TheChosen!;
        Assert.Equal((Clack, "Clack", "dusk-red", .42, new Guid("00000033-0001-0002-0304-05060708090a")), (its.Id, its.Name, its.Coat, its.Heat, its.HomePlace));
        Assert.Equal(new HorseGifts(.9, .6, .5, .4, .3, .7), its.Gifts);
        Assert.Equal(kind, Assert.Single(_kiln.Pets.Of(Ada), p => p.Life != PetLife.Released).Definition);
        Assert.Single(_kiln.Pets.Bodies);
    }

    /// <summary>What the betas before this one write of all their animals: read and written back letter for letter, whatever packs there are and in whatever order.</summary>
    [Theory]
    [InlineData("", 7)]
    [InlineData("dusk", 7)]
    [InlineData("dusk mist", 7)]
    [InlineData("mist dusk", 7)]
    [InlineData("", 6)]
    [InlineData("dusk mist", 6)]
    public void ASaveOfAnEarlierBetaStaysAsItIsWithAnyPacks(string keys, int beta)
    {
        using var folders = new ContentPackTests(TestContext.Current.TestOutputHelper!);
        var n = 0;
        // Beta.6 knew neither care nor a bed of its own.
        var care = beta < 7 ? "" : $$$""","Care":{{{JsonSerializer.Serialize(new CareRecord { Food = .25, Water = .75, Rested = .4 })}}},"HomePlace":"00000033-0001-0002-0304-05060708090a","WandersAtHome":true""";
        var saved = "{\"Horses\":[" + string.Join(',', Mounts.All.Select(mount =>
            $$$"""{"Id":"000000{{{0x20 + n++:x2}}}-0001-0002-0304-05060708090a","Pet":"00000000-0000-0000-0000-000000000000","Coat":"{{{mount.Coats[0].Key}}}","Animal":"{{{mount.Key}}}","Gifts":{"Speed":0.9,"Stamina":0.6,"Jump":0.5,"Turning":0.4,"Health":0.3,"Strength":0.7,"Flight":0},"Armor":null,"Look":null,"Name":"N{{{n}}}","TamedAt":"2026-12-23T18:30:00Z","Share":0.4,"HealthMax":612,"HomeSince":"2026-12-23T18:30:00Z","FellAt":null,"Comes":false{{{care}}}}"""))
            + "],\"Chosen\":\"00000020-0001-0002-0304-05060708090a\",\"ToldOfTheWild\":true,\"KnowsHerds\":true,\"Owed\":[],\"Paying\":null}";
        Assert.Equal(7, n);
        using var installed = Mounts.Install([.. keys.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select((key, i) => folders.Make(key, key == "dusk" ? 6 : 7))], Assert.Fail);
        var stable = JsonSerializer.Deserialize<StableRecord>(saved)!;
        Assert.DoesNotContain(stable.Horses, horse => horse.IsAway || horse.IsUnsaid || horse.NeedsPack is not null);
        Assert.Equal(saved, JsonSerializer.Serialize(stable));
        foreach (var horse in stable.Horses) horse.Say();
        Assert.Equal(saved, JsonSerializer.Serialize(stable));
    }
}
