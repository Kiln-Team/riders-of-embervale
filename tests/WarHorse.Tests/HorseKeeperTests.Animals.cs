// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// An animal that is no horse in the same stable (Strider).
public sealed partial class HorseKeeperTests
{
    private IDisposable StridersLive()
    {
        var lives = Strider.Lives();
        _kiln.As(_mod, () => Stand.Define(_world.Rules));
        return lives;
    }

    [Fact]
    public void AnotherAnimalIsKeptAsAHorseIs()
    {
        using var lives = StridersLive();
        Give("black", Strong);
        Give("dusk", Swift);
        Assert.Equal("horse/coming", Call("dusk").Key);
        var pet = TheHorse();
        Assert.Equal("kiln-warhorse:strider-dusk", pet.Definition);
        var kind = _kiln.As(_mod, () => Pets.Definition(pet.Definition))!;
        Assert.Equal(("Strider", 3.0, 8.0), (kind.Name, kind.Movement.FollowDistance, kind.Movement.RunDistance));
        var body = Assert.Single(_keeper.Bodies);
        Assert.Equal(("dusk", "strider"), (body.Livery, body.Mount.Key));
        // Its gifts are worth what its own file says, and having nothing on doesn't make it weaker: nothing would fit it.
        Assert.Equal(HorseNumbers.Of(Swift, Strider.Mount), body.Numbers);
        Assert.NotEqual(HorseNumbers.Of(Swift), body.Numbers);
        Assert.DoesNotContain(HorseArmors.All, armor => HorseArmors.Fits(armor, "dusk"));
        Assert.Equal(body.Numbers.Health, body.Toughness(_world.Rules), 1e-9);

        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal("kiln-warhorse:horse-black", TheHorse().Definition);
        Assert.Equal(["black", "dusk"], Horses.Select(h => h.Livery));
        Assert.Equal((Swift, Strong), (Horse("dusk").Gifts, Horse("black").Gifts));
    }

    /// <summary>/horse mount: the first time they get one, after that the same one comes again.</summary>
    [Fact]
    public void AnAdminHasAnyAnimalBeforeThemAtOnce()
    {
        using var lives = StridersLive();
        _world.Rules.HorsesMustBeTamed = true;
        _world.Rules.HorsesPerPlayer = 2;
        foreach (var coat in new[] { "dusk", "black", "dusk", "black" })
        {
            var answer = Ask(p => _keeper.ToTry(p, coat));
            Assert.True(answer.Ok, $"{coat}: {answer.Key}");
            Assert.Equal(coat, Assert.Single(_keeper.Bodies).Livery);
            _world.UtcNow += TimeSpan.FromMinutes(1);
        }
        Assert.Equal(["black", "dusk"], Horses.Select(h => h.Livery).Order());
        // Two is all this server lets a player have, and an admin still has every animal to try.
        Assert.True(Ask(p => _keeper.ToTry(p, "reed")).Ok);
        Assert.Equal(3, Horses.Count);
    }

    /// <summary>Whatever it is asked and whatever it answers, what its owner reads doesn't call it a horse.</summary>
    [Fact]
    public void NothingSaidAboutAnotherAnimalCallsItAHorse()
    {
        using var lives = StridersLive();
        _world.Rules.HorsesMustBeTamed = true;
        _world.Rules.HorsesPerPlayer = 2;
        List<string> read = [];
        string Read(StableReply answer)
        {
            var line = answer.For(_ada.Entity.Id);
            read.Add(line);
            return line;
        }
        Assert.Equal("This mount is yours now. To call it, open your stable: press F10, type /horse, or blow a War Horn, which the Hunter can make.", Read(Tame(Wild("reed")).Reply));
        Read(Call());
        Read(Ask(_keeper.Call));
        Assert.Equal("Your mount follows you.", Read(Ask(_keeper.Follow)));
        Read(Ask(_keeper.Stay));
        Assert.Equal("Your mount is now called Clack.", Read(Ask(p => Task.FromResult(_keeper.Rename(p, "Clack")))));
        Read(Ask(p => _keeper.SetLivery(p, "dusk")));
        PlaceBody(1);
        _world.Riders[Body] = _ada.Entity.Id;
        Assert.Equal("Get off your mount first.", Read(Ask(_keeper.SendHome)));
        _world.Riders[Body] = new EntityId(99);
        Read(Ask(_keeper.Stay));
        _world.Riders.Clear();
        Read(Ask(_keeper.SendHome));
        Read(Ask(_keeper.SendHome));
        Assert.Equal("Your mount has no name of its own now.", Read(Ask(p => Task.FromResult(_keeper.Rename(p, null)))));
        Read(Ask(p => _keeper.Give(p, "dusk", null)));
        Read(Ask(p => _keeper.Give(p, "dusk", null)));
        Read(_kiln.As(_mod, () => _keeper.MayTame(_ada.Entity.Id)));
        Read(Ask(p => _keeper.Dress(p, Horses[0].Id, "t2")));
        Read(Ask(p => _keeper.Free(p, Horses[1].Id)));
        Read(Ask(p => _keeper.Remove(p)));
        Assert.All(read, line => Assert.False(WordsTests.NamesAHorse(line), line));
    }

    /// <summary>With a horse and another animal in the stable each line is about the one it happens to.</summary>
    [Fact]
    public void ALineIsAboutTheAnimalItHappensTo()
    {
        using var lives = StridersLive();
        Give("black", Strong);
        Give("reed", Swift);
        var call = Call("reed");
        Assert.Equal("reed", _world.RecordOf(Ada).Livery);
        Assert.Equal("Your mount is on the way.", call.For(_ada.Entity.Id));
        Assert.Equal("Your horse is on the way.", Call("black").For(_ada.Entity.Id));
    }

    /// <summary>Something is wrong in its file after an update: then it isn't there, and nothing of what its owner has with it is written over. The next update brings it back.</summary>
    [Fact]
    public void AnAnimalThatIsLeftOutOfAGameWaitsForTheNextOne()
    {
        Guid its;
        using (StridersLive())
        {
            Give("reed", Swift);
            Give("black", Strong);
            Assert.Equal("horse/coming", Call("reed").Key);
            Assert.Equal("horse/named", Ask(p => Task.FromResult(_keeper.Rename(p, "Clack"))).Key);
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            its = Id("reed");
        }
        using (Mounts.With(Strider.Key, "{}"))
        {
            Assert.NotEmpty(Mounts.Faults);
            Assert.Equal("stable/away", Call().Key);
            Assert.Empty(_kiln.Pets.Bodies);
            var mine = _world.StableOf(Ada).Find(its)!;
            Assert.Equal(("reed", "reed", "Clack"), (mine.Coat, _world.RecordOf(Ada).Livery, mine.Name));
            // The others are there as ever.
            Assert.Equal("horse/coming", Call("black").Key);
            Assert.Equal("reed", _world.StableOf(Ada).Find(its)!.Coat);
            _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(JsonSerializer.Serialize(_world.StableOf(Ada)))!;
        }
        using (StridersLive())
        {
            Assert.Equal((its, "Clack", Swift), (Id("reed"), Horse("reed").Name, Horse("reed").Gifts));
            Assert.Equal("horse/coming", Call("reed").Key);
            Assert.Equal("kiln-warhorse:strider-reed", TheHorse().Definition);
            Assert.Equal(["reed", "black"], Horses.Select(h => h.Livery));
        }
    }

    /// <summary>A save with a pegasus in a game whose mod has no pegasus: the file is gone, or something is wrong in it. Its pets begin as a horse's do, and still nobody makes a horse of it.
    /// It is named in the log, everything it had stays in the save, also when its owner takes another one, and with the file it is back as it was.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("{}", false)]
    [InlineData(null, true)]
    [InlineData("{}", true)]
    public void AnAnimalWhoseFileIsGoneStaysInTheSaveAsItIs(string? file, bool fromBefore)
    {
        Give("black", Strong);
        Give("pegasus", Swift);
        Assert.Equal("horse/coming", Call("pegasus").Key);
        Assert.Equal("horse/named", Ask(p => Task.FromResult(_keeper.Rename(p, "Comet"))).Key);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        var its = Id("pegasus");
        var pet = TheHorse().Id;
        (_world.RecordOf(Ada).Share, _world.RecordOf(Ada).HomeSince) = (0.4, null);
        var gifts = Horse("pegasus").Gifts;
        Reload(fromBefore);
        _world.Warnings.Clear();
        using (Mounts.With("pegasus", file))
        {
            Assert.Null(Mounts.Find("pegasus"));
            Assert.Equal("stable/away", Call().Key);
            Assert.Contains("mounts/pegasus.json", Assert.Single(_world.Warnings));
            Assert.Contains("Comet", _world.Warnings[0]);
            Assert.Equal("stable/away", Ask(_keeper.SendHome).Key);
            Assert.Equal("stable/away", Ask(p => _keeper.Dress(p, its, null)).Key);
            Assert.Equal("stable/away", Ask(p => _keeper.Free(p, its)).Key);
            Assert.Empty(_kiln.Pets.Bodies);
            Assert.Equal((pet, "kiln-warhorse:horse-pegasus"), (TheHorse().Id, TheHorse().Definition));
            var mine = _world.StableOf(Ada).Find(its)!;
            Assert.Equal(("pegasus", "Comet", 0.4, gifts), (mine.Coat, mine.Name, mine.Share, mine.Gifts));
            Assert.Equal("pegasus", _world.RecordOf(Ada).Livery);
            // The horses are there as ever, and none of them turns into anything.
            Assert.Equal("horse/coming", Call("black").Key);
            Assert.Equal("kiln-warhorse:horse-black", TheHorse().Definition);
            Assert.Equal("stable/away", Ask(p => _keeper.Call(p, its)).Key);
            Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
            Assert.Equal(("pegasus", "Comet", gifts), (mine.Coat, mine.Name, mine.Gifts));
            Assert.InRange(mine.Share!.Value, 0.4, 0.45);
            Assert.Single(_world.Warnings);
            Reload(false);
        }
        Assert.Equal((its, "Comet", gifts), (Id("pegasus"), Horse("pegasus").Name, Horse("pegasus").Gifts));
        Assert.InRange(_world.StableOf(Ada).Find(its)!.Share!.Value, 0.4, 0.45);
        Assert.Equal(["black", "pegasus"], Horses.Select(h => h.Livery).Order());
        _world.UtcNow += TimeSpan.FromMinutes(1);
        Assert.Equal("horse/coming", Call("pegasus").Key);
        Assert.Equal("kiln-warhorse:horse-pegasus", TheHorse().Definition);

        // As a save is written and read; one from before the kit doesn't say which animal it is.
        void Reload(bool before)
        {
            var saved = JsonSerializer.Serialize(_world.StableOf(Ada));
            Assert.Contains("\"Animal\":\"horse\"", saved);
            if (before) saved = System.Text.RegularExpressions.Regex.Replace(saved, "\"Animal\":\"[a-z]*\",", "");
            _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(saved)!;
            _keeper.Reset();
        }
    }

    /// <summary>What is written of a made-up animal whose turn it is, for a version that doesn't know it; and what that one leaves of it is the same animal here, with all it had.</summary>
    [Fact]
    public void ASaveWithAnAnimalThatAnOlderVersionDoesntKnowComesBackFromThere()
    {
        using var lives = StridersLive();
        static Guid N(int n) => new(n, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        var day = new DateTime(2026, 12, 23, 18, 30, 0, DateTimeKind.Utc);
        var note = new HorseRecord { Pet = N(1), Livery = "dusk", Name = "Clack", Share = 0.4, HealthMax = 612 };
        var stable = new StableRecord { ToldOfTheWild = true, KnowsHerds = true };
        stable.Add(new() { Id = N(11), Pet = N(1), Coat = "dusk", Gifts = new(.9, .6, .5, .4, .3, .7), Name = "Clack", TamedAt = day, Share = 0.4, HealthMax = 612 }, choose: true);
        stable.Add(new() { Id = N(12), Coat = "black", Gifts = HorseGifts.Average, Armor = "t3", TamedAt = day.AddDays(-1), HealthMax = 500 });
        stable.Agree(note, day);
        Assert.Equal((LaterNote, LaterStable), (JsonSerializer.Serialize(note), JsonSerializer.Serialize(stable)));

        (_world.Records[Ada], _world.Stables[Ada]) = (JsonSerializer.Deserialize<HorseRecord>(LaterNote)!, JsonSerializer.Deserialize<StableRecord>(LaterStable)!);
        Assert.Equal(("dusk", "Clack", HorseWhereabouts.Home), (State.Livery, State.Name, State.Where));
        Assert.Equal("horse/coming", Call().Key);
        Assert.Equal("kiln-warhorse:strider-dusk", TheHorse().Definition);
        Assert.Equal(N(11), Id("dusk"));
        Assert.Equal(0.4, Assert.Single(_world.Shares).Share, 0.02);
        Assert.Empty(_world.Warnings);
    }

    /// <summary>Its animal is here, and its coat isn't: a later version has it, or an update took it away. It stays as it is, and whoever has the coat finds it again. Given another coat of its own kind
    /// it would have lost its own for good.</summary>
    [Fact]
    public void ACoatThatIsGoneStaysInTheSave()
    {
        using (StridersLive())
        {
            Give("dusk", Swift);
            Assert.Equal("strider", _world.StableOf(Ada).Horses.Single().Animal);
        }
        const string dusk = """, {"key": "dusk", "model": "models/strider_dusk"}""";
        Assert.Contains(dusk, Strider.Text);
        using (Mounts.With(Strider.Key, Strider.Text.Replace(dusk, "")))
        {
            Assert.Equal("dusk", Assert.Single(Horses).Livery);
            Assert.Equal("stable/away", Call().Key);
            Assert.Equal(("dusk", "strider"), (_world.StableOf(Ada).Horses.Single().Coat, _world.StableOf(Ada).Horses.Single().Animal));
        }
        using (StridersLive())
        {
            Assert.Equal("horse/coming", Call().Key);
            Assert.Equal("kiln-warhorse:strider-dusk", TheHorse().Definition);
        }
    }
}
