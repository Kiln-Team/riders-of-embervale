// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the harness has stepped until it was
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// What War Horse 1.0.0-beta.1 has left with its testers, read by today's mod. The files in beta1/ were written by that build's own DLL (out of the package of
// 22 December, commit 5756ad2b): nothing in them is by hand.
public sealed partial class HorseKeeperTests
{
    private static string[] Beta1Lines(string name) => File.ReadAllLines(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "beta1", name));

    public static TheoryData<string> Beta1Horses() => [.. Beta1Lines("horses.txt").Where(line => !line.StartsWith("none", StringComparison.Ordinal))];

    private const string InBeta1 = "5d0c8f3e-7a42-4e19-9b55-0c1f2a3b4d5e";

    [Theory]
    [MemberData(nameof(Beta1Horses))]
    public void TheHorseThatBeta1ItselfHasSavedIsThereWithAllItHad(string line)
    {
        var (how, coat, note) = line.Split(' ', 3) is [var a, var b, var c] ? (a, b, c) : throw new InvalidDataException(line);
        _world.Rules.HorsesMustBeTamed = true;  // as the mod comes; the harness has it off
        var pet = Grant(coat);
        if (how == "fallen")
        {
            Assert.True(Wait(() => Pets.Summon(_ada, pet, PetRequest.New())).Ok);
            _kiln.Pets.Down(pet);
            _kiln.Step(5);
        }
        _world.UtcNow = new(2026, 12, 22, 17, 57, 0, DateTimeKind.Utc);     // three minutes after the time in the files
        LoadBeta1(note.Replace(InBeta1, pet.Value.ToString(), StringComparison.Ordinal));

        var horse = Assert.Single(Horses);
        Assert.Equal((how == "unnamed" ? null : "Bess", coat, HorseGifts.Average), (horse.Name, horse.Livery, horse.Gifts));
        Assert.Equal(coat switch { "bay" => "t4-crimson", "black" => "t4-violet", "grey" => "t4-azure", "chestnut" => "t4-forest", _ => "t4-gilded" }, horse.Armor);
        if (how == "wounded") Assert.Equal((66, 120), (horse.Health, horse.HealthMax));     // a quarter, and ten percent of the whole for each minute at home
        if (how == "fallen") Assert.Equal((HorseWhereabouts.Downed, TimeSpan.FromMinutes(2)), (horse.Where, horse.RestsFor));

        // A call brings it, without any taming, and it is the same record with Kiln: as fast, as strong and as hard to hurt as it was.
        Assert.Equal(how == "fallen" ? "horse/helped-up" : "horse/coming", (how == "fallen" ? Ask(_keeper.Revive) : Call()).Key);
        Assert.Equal((pet, HorseKinds.DefinitionOf(coat)), (TheHorse().Id, TheHorse().Definition));
        var body = Assert.Single(_keeper.Bodies);
        Assert.Equal((HorseNumbers.Average, 1d), (body.Numbers, body.Toughness(_world.Rules)));
    }

    [Fact]
    public void WhoHadNoHorseInBeta1HasNone()
    {
        LoadBeta1(Assert.Single(Beta1Lines("horses.txt"), line => line.StartsWith("none", StringComparison.Ordinal)).Split(' ', 3)[2]);
        Assert.Empty(Horses);
    }

    /// <summary>The other tests write such a note themselves: the same words as that build.</summary>
    [Fact]
    public void TheNoteOfTheseTestsIsThatOfBeta1()
    {
        var pet = new Guid(InBeta1);
        const string home = "\"2026-12-22T17:54:00Z\"";
        foreach (var coat in Beta1Coats)
            Assert.Equal(
            [
                $"healthy {coat} {Beta1(pet, coat)}", $"unnamed {coat} {Beta1(pet, coat, name: "null", healthMax: "null")}",
                $"wounded {coat} {Beta1(pet, coat, share: "0.25", homeSince: home)}", $"fallen {coat} {Beta1(pet, coat, fellAt: home)}",
                $"coming {coat} {Beta1(pet, coat, share: "0.5", homeSince: home, comes: true)}",
            ], Beta1Lines("horses.txt").Where(line => line.Split(' ')[1] == coat));
    }

    private static readonly string[] Beta1Coats = ["bay", "black", "grey", "chestnut", "cream"];

    /// <summary>By these names Kiln finds what that build has saved: the notes, each horse's own record, its creature, and the horn in a bag.</summary>
    [Fact]
    public void WhatBeta1HasSavedIsStillFoundUnderItsName()
    {
        var names = Beta1Lines("names.txt").Select(line => line.Split(' ')).ToArray();
        Assert.Equal(HorseRecord.Key, names.Single(n => n[0] == "note")[1]);
        Assert.Equal(["riding-tips", "{\"RidesWithTips\":2}"], names.Single(n => n[0] == "tips")[1..]);
        Assert.Equal(Beta1Coats.Select(coat => $"{coat} {HorseKinds.DefinitionOf(coat)} {HorseKinds.CreatureOf(coat)}"), names.Where(n => n[0] == "pet").Select(n => string.Join(' ', n[1..])));
        var horn = names.Single(n => n[0] == "horn");
        Assert.Equal((Horn.Ability, BlockIds.Derive(HorseKinds.ModId, "ability-item", Horn.Block).ToString()), (horn[1], horn[2]));
    }
}
