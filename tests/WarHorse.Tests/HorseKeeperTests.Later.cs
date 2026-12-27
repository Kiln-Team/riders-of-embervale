// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// A save that a later version of the mod has written, with an animal in it that this one doesn't know, and the way back to that version.
public sealed partial class HorseKeeperTests
{
    /// <summary>What this version writes: a chosen horse, one with wings, one that fell, one in the armour of its coat; an armour on its way.</summary>
    private const string TodaysNote = """{"Pet":"00000001-0001-0002-0304-05060708090a","Livery":"chestnut","Name":"Bella","Share":0.75,"HealthMax":612,"HomeSince":"2026-12-23T18:30:00Z","FellAt":null,"Comes":false}""";
    private const string TodaysStable = """{"Horses":[{"Id":"0000000b-0001-0002-0304-05060708090a","Pet":"00000001-0001-0002-0304-05060708090a","Coat":"chestnut","Gifts":{"Speed":0.9,"Stamina":0.6,"Jump":0.5,"Turning":0.4,"Health":0.3,"Strength":0.7,"Flight":0},"Armor":"t3","Look":null,"Name":"Bella","TamedAt":"2026-12-23T18:30:00Z","Share":0.75,"HealthMax":612,"HomeSince":"2026-12-23T18:30:00Z","FellAt":null,"Comes":false},{"Id":"0000000c-0001-0002-0304-05060708090a","Pet":"00000000-0000-0000-0000-000000000000","Coat":"pegasus","Gifts":{"Speed":0.5,"Stamina":0.5,"Jump":0.5,"Turning":0.5,"Health":0.5,"Strength":0.5,"Flight":0.8},"Armor":"l2","Look":null,"Name":"Sky","TamedAt":"2026-12-22T18:30:00Z","Share":null,"HealthMax":500,"HomeSince":null,"FellAt":null,"Comes":false},{"Id":"0000000d-0001-0002-0304-05060708090a","Pet":"00000000-0000-0000-0000-000000000000","Coat":"black","Gifts":{"Speed":0.1,"Stamina":0.2,"Jump":0.3,"Turning":0.4,"Health":0.5,"Strength":0.6,"Flight":0},"Armor":null,"Look":"grey-t4-azure","Name":null,"TamedAt":"2026-12-21T18:30:00Z","Share":null,"HealthMax":null,"HomeSince":null,"FellAt":"2026-12-23T18:30:00Z","Comes":true},{"Id":"0000000e-0001-0002-0304-05060708090a","Pet":"00000000-0000-0000-0000-000000000000","Coat":"bay","Gifts":{"Speed":0.5,"Stamina":0.5,"Jump":0.5,"Turning":0.5,"Health":0.5,"Strength":0.5,"Flight":0},"Armor":"t4-crimson","Look":null,"Name":null,"TamedAt":"2026-12-20T18:30:00Z","Share":null,"HealthMax":null,"HomeSince":null,"FellAt":null,"Comes":false}],"Chosen":"0000000b-0001-0002-0304-05060708090a","ToldOfTheWild":true,"KnowsHerds":true,"Owed":[{"Id":"00000015-0001-0002-0304-05060708090a","Armor":"t1","Given":true,"Had":2}],"Paying":{"Request":"0000001f-0001-0002-0304-05060708090a","Horse":"0000000c-0001-0002-0304-05060708090a","Armor":"l2","Before":"l1"}}""";

    /// <summary>What the version with other animals writes, letter for letter: the made-up strider of its tests is the one that was called last, and a black horse is at home.</summary>
    internal const string LaterNote = """{"Pet":"00000001-0001-0002-0304-05060708090a","Livery":"dusk","Name":"Clack","Share":0.4,"HealthMax":612,"HomeSince":null,"FellAt":null,"Comes":false}""";
    internal const string LaterStable = """{"Horses":[{"Id":"0000000b-0001-0002-0304-05060708090a","Pet":"00000001-0001-0002-0304-05060708090a","Coat":"dusk","Animal":"strider","Gifts":{"Speed":0.9,"Stamina":0.6,"Jump":0.5,"Turning":0.4,"Health":0.3,"Strength":0.7,"Flight":0},"Armor":null,"Look":null,"Name":"Clack","TamedAt":"2026-12-23T18:30:00Z","Share":0.4,"HealthMax":612,"HomeSince":null,"FellAt":null,"Comes":false},{"Id":"0000000c-0001-0002-0304-05060708090a","Pet":"00000000-0000-0000-0000-000000000000","Coat":"black","Animal":"horse","Gifts":{"Speed":0.5,"Stamina":0.5,"Jump":0.5,"Turning":0.5,"Health":0.5,"Strength":0.5,"Flight":0},"Armor":"t3","Look":null,"Name":null,"TamedAt":"2026-12-22T18:30:00Z","Share":null,"HealthMax":500,"HomeSince":null,"FellAt":null,"Comes":false}],"Chosen":"0000000b-0001-0002-0304-05060708090a","ToldOfTheWild":true,"KnowsHerds":true,"Owed":[],"Paying":null}""";
    private static readonly Guid Clack = new("0000000b-0001-0002-0304-05060708090a");

    [Fact]
    public void ASaveOfTodayIsReadAndWrittenBackTheSame()
    {
        var note = JsonSerializer.Deserialize<HorseRecord>(TodaysNote)!;
        var stable = JsonSerializer.Deserialize<StableRecord>(TodaysStable)!;
        stable.Agree(note, new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc));
        Assert.DoesNotContain(stable.Horses, horse => horse.IsAway);
        // And now each says which animal it is.
        Assert.All(stable.Horses, horse => Assert.Equal(Mounts.Of(horse.Coat).Key, horse.Animal));
        Assert.Equal((TodaysNote, TodaysStable), (JsonSerializer.Serialize(note), System.Text.RegularExpressions.Regex.Replace(JsonSerializer.Serialize(stable), "\"Animal\":\"[a-z]+\",", "")));
    }

    /// <summary>Whatever its owner tries, it stays in the save letter for letter, also what this version has no word for. It is no horse, it doesn't come, its owner reads why, and the log names it.
    /// The other horses are there as ever.</summary>
    [Theory]
    [InlineData("strider", "dusk", "strider-dusk")]
    [InlineData("horse", "roan", "horse-roan")]      // a horse with a coat that came later
    [InlineData(null, "roan", "horse-roan")]
    [InlineData("ox", "bay", "ox-bay")]              // another animal, and its coat has a name that a horse's has too
    public void AnAnimalOfALaterVersionStaysInTheSaveAsItIs(string? kind, string coat, string pets)
    {
        _kiln.As(_mod, () => Assert.True(Pets.Define(HorseKinds.Definition(Liveries.Default, _world.Rules) with
            { Id = $"{HorseKinds.ModId}:{pets}", Creature = "game:war-horse", AlsoTakes = [] }).Ok));
        var pet = Wait(() => Pets.Grant(_ada, $"{HorseKinds.ModId}:{pets}", PetRequest.New())).Pet!.Id;
        string Made(string save) => save.Replace("00000001-0001-0002-0304-05060708090a", pet.Value.ToString(), StringComparison.Ordinal).Replace("\"dusk\"", $"\"{coat}\"", StringComparison.Ordinal)
            .Replace("\"Animal\":\"strider\",", kind is null ? "" : $"\"Animal\":\"{kind}\",", StringComparison.Ordinal);
        // A word more, that only its own version knows.
        var (note, stable) = (Made(LaterNote), Made(LaterStable).Replace("\"Comes\":false},{", "\"Comes\":false,\"Sting\":{\"Drops\":3}},{", StringComparison.Ordinal));
        Assert.Contains("Sting", stable);
        _world.Records[Ada] = JsonSerializer.Deserialize<HorseRecord>(note)!;
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(stable)!;
        _world.Warnings.Clear();
        (string, string) Saved() => (JsonSerializer.Serialize(_world.RecordOf(Ada)), JsonSerializer.Serialize(_world.StableOf(Ada)));

        Assert.Equal("stable/away", Call().Key);
        Assert.Equal("Clack can't come: this server's version of the mod doesn't know its kind. It is safe in your stable and comes back when the mod does.", Call().For(_ada.Entity.Id));
        Assert.All([Ask(_keeper.SendHome), Ask(_keeper.Follow), Ask(_keeper.Stay), Ask(_keeper.Revive), Ask(p => _keeper.SetLivery(p, "grey")), Ask(p => _keeper.Call(p, Clack)), Ask(p => _keeper.Free(p, Clack)),
            Ask(p => _keeper.Dress(p, Clack, "t2")), Ask(p => _keeper.Dress(p, Clack, null))], answer => Assert.Contains(answer.Key, (string[])["stable/away", "horse/call-wait"]));
        Assert.Equal(LeftBehind.No, _kiln.As(_mod, () => _keeper.LeftBehindBy(_ada.Entity.Id)));
        Assert.Equal((note, stable), Saved());
        Assert.Empty(_kiln.Pets.Bodies);
        Assert.Equal((pet, $"{HorseKinds.ModId}:{pets}"), (TheHorse().Id, TheHorse().Definition));
        var warned = Assert.Single(_world.Warnings);
        Assert.All((string[])["Clack", kind ?? "not said", coat], word => Assert.Contains(word, warned));
        // The window has it as one it doesn't know, not as a bay.
        var shown = coat == "bay" ? pets : coat;
        Assert.Equal((shown, "Clack", true, HorseWhereabouts.Home), (State.Livery, State.Name, State.Chosen, State.Where));
        Assert.Null(Liveries.Find(shown));
        Assert.Equal([shown, "black"], Horses.Select(h => h.Livery));

        // Another one's turn. It goes on being what it is, with its wound.
        Assert.Equal("horse/coming", Call("black").Key);
        Assert.Equal("kiln-warhorse:horse-black", TheHorse().Definition);
        Assert.Equal("stable/away", Ask(p => _keeper.Call(p, Clack)).Key);
        Assert.Equal("horse/goes-home", Ask(_keeper.SendHome).Key);
        JsonObject Its(string save) => JsonNode.Parse(save)!["Horses"]!.AsArray().Single(h => (string?)h!["Id"] == Clack.ToString())!.AsObject();
        var (before, after) = (Its(stable), Its(Saved().Item2));
        Assert.InRange((double)after["Share"]!, 0.4, 0.45);
        // It heals at home as every horse does, and has no record with Kiln while another one has.
        foreach (var word in (string[])["Pet", "Share", "HomeSince"]) Assert.True(before.Remove(word) && after.Remove(word));
        Assert.Equal(before.ToJsonString(), after.ToJsonString());

        // The next start, and the way back: read once more, nothing changes any more. (Looked at once before, so that the black horse's own way home is in the stable too.)
        Assert.Equal([shown, "black"], Horses.Select(h => h.Livery));
        var last = Saved().Item2;
        _world.Stables[Ada] = JsonSerializer.Deserialize<StableRecord>(last)!;
        _kiln.As(_mod, _keeper.Reset);
        Assert.Equal(2, Horses.Count);
        Assert.Equal(2, _world.Warnings.Count);
        Assert.Equal(last, Saved().Item2);
    }

    /// <summary>Its note is all there is (the stable of that save is lost): it still doesn't become a horse.</summary>
    [Fact]
    public void AnAnimalOfALaterVersionThatOnlyTheNoteTellsOfIsNoHorseEither()
    {
        LoadBeta1(LaterNote);
        Assert.Equal("stable/away", Call().Key);
        var mine = Assert.Single(_world.StableOf(Ada).Horses);
        Assert.Equal(("dusk", "Clack", 0.4, null), (mine.Coat, mine.Name, mine.Share, mine.Armor));
        Assert.Equal(LaterNote, JsonSerializer.Serialize(_world.RecordOf(Ada)));
    }

    /// <summary>A horse that gets another coat from this version is no longer what the later one wrote down.</summary>
    [Fact]
    public void AnotherCoatTakesTheLaterVersionsWordAway()
    {
        var note = new HorseRecord { Pet = Guid.NewGuid(), Livery = "pegasus" };
        var stable = new StableRecord();
        stable.Add(new TamedHorse { Coat = "black", Animal = "horse" });
        stable.Agree(note, default);
        Assert.Equal(("pegasus", "pegasus", false), (stable.Horses[0].Coat, stable.Horses[0].Animal, stable.Horses[0].IsAway));
    }
}
