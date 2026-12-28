// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Who may make a War Horn, and that the recipe, the knowledge it asks for and the code mean the same thing.</summary>
public sealed class HornRecipeTests
{
    private static readonly EntityId Ada = new(1), Ben = new(2);

    private sealed class Host : IHornRecipeHost
    {
        public HashSet<EntityId> Here { get; } = [Ada];
        public Dictionary<EntityId, bool?> Horses { get; } = new() { [Ada] = false };
        public Dictionary<EntityId, bool?> Known { get; } = new() { [Ada] = false };
        public List<(EntityId Player, bool Announced)> Taught { get; } = [];
        public bool Works { get; set; } = true;
        public IEnumerable<EntityId> Players => Here;
        public bool HorsesMustBeTamed { get; set; } = true;
        public bool? HasMount(EntityId player) => Horses.GetValueOrDefault(player);
        public bool? Knows(EntityId player) => Known.GetValueOrDefault(player);

        public void Teach(EntityId player, bool announce)
        {
            Taught.Add((player, announce));
            if (Works) Known[player] = true;
        }
    }

    private readonly Host _host = new();
    private readonly HornRecipe _recipe;

    public HornRecipeTests() => _recipe = new HornRecipe(_host);

    private void Seconds(int n)
    {
        for (var i = 0; i < n * 20; i++) _recipe.Tick(0.05);
    }

    [Fact]
    public void TheFirstHorseBringsTheRecipeAndTheGameSaysSo()
    {
        Seconds(5);
        Assert.Empty(_host.Taught);
        _host.Horses[Ada] = true;
        Seconds(5);
        Assert.Equal([(Ada, true)], _host.Taught);
    }

    [Fact]
    public void WhoHadAHorseBeforeTheRuleGetsItWithoutAWord()
    {
        _host.Horses[Ada] = null;       // their character isn't known in the first moment
        Seconds(3);
        Assert.Empty(_host.Taught);
        _host.Horses[Ada] = true;
        Seconds(3);
        Assert.Equal([(Ada, false)], _host.Taught);
    }

    [Theory]
    [InlineData(false, true, true)]     // only a dragon: a player of the beta could not call theirs with a horn they could not make
    [InlineData(true, false, true)]
    [InlineData(null, true, true)]
    [InlineData(true, null, true)]
    [InlineData(false, false, false)]
    [InlineData(false, null, null)]
    [InlineData(null, false, null)]
    public void ADragonIsAMountToo(bool? horse, bool? dragon, bool? mount) => Assert.Equal(mount, LiveHornRecipe.Either(horse, dragon));

    [Fact]
    public void WhereTheHornGivesAHorseEverybodyCanMakeOne()
    {
        _host.HorsesMustBeTamed = false;
        Seconds(3);
        Assert.Equal([(Ada, false)], _host.Taught);
    }

    [Fact]
    public void WhoKnowsItIsLeftAloneAndKeepsItWithoutAHorse()
    {
        _host.Known[Ada] = true;
        _host.Horses[Ada] = true;
        Seconds(3);
        _host.Horses[Ada] = false;
        Seconds(3);
        Assert.Empty(_host.Taught);
    }

    [Fact]
    public void ItIsTriedAgainUntilTheyKnowIt()
    {
        Seconds(2);
        (_host.Works, _host.Horses[Ada]) = (false, true);
        Seconds(4);
        Assert.InRange(_host.Taught.Count, 3, 5);
        _host.Works = true;
        Seconds(1);
        var tries = _host.Taught.Count;
        Seconds(5);
        Assert.Equal(tries, _host.Taught.Count);
        Assert.All(_host.Taught, t => Assert.True(t.Announced));
    }

    [Fact]
    public void NothingHappensWhereNobodyCanTell()
    {
        (_host.Known[Ada], _host.Horses[Ada]) = (null, true);
        Seconds(5);
        Assert.Empty(_host.Taught);
    }

    [Fact]
    public void AnotherPlayerWhoComesLaterIsNotTakenForTheOneWhoLeft()
    {
        Seconds(2);
        _host.Here.Remove(Ada);
        Seconds(2);
        _host.Here.Add(Ada);            // the game gives the number to somebody else, who owns a horse
        _host.Horses[Ada] = true;
        (_host.Horses[Ben], _host.Known[Ben]) = (false, false);
        _host.Here.Add(Ben);
        Seconds(2);
        Assert.Equal([(Ada, false)], _host.Taught);
    }

    // --------------------------------------------------------------------------------------------------------- the files

    private static JsonElement File(params string[] path) => JsonDocument.Parse(
        System.IO.File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])),
        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }).RootElement;

    private static JsonElement Recipe => Assert.Single(File("content", "horn.json").GetProperty("recipes").GetProperty("add").EnumerateArray());

    [Fact]
    public void TheRecipeAsksForTheKnowledgeTheCodeGives()
    {
        var known = Assert.Single(File("quests", "horn.json").GetProperty("knowledge").EnumerateObject());
        Assert.Equal((HornRecipe.Knowledge, "player"), (known.Name, known.Value.GetProperty("scope").GetString()));
        Assert.False(known.Value.TryGetProperty("type", out _));                // a yes or no
        Asks(Recipe);
    }

    private static void Asks(JsonElement recipe) => Assert.Equal(new Dictionary<string, string>
    {
        ["knowledgeRequirement.knowledgeOrQueryId"] = NativeIds.Knowledge(HorseKinds.ModId, HornRecipe.Knowledge).ToString(),
        ["knowledgeRequirement.compareValue"] = "1",
        ["knowledgeRequirement.compareOperator"] = "Equals",
        ["knowledgeRequirement.type"] = "SimpleBool",
        ["knowledgeRequirement.isExplicitPlayerKnowledgeQuery"] = "True",
    }, recipe.GetProperty("fields").EnumerateObject().ToDictionary(f => f.Name, f => f.Value.ToString()));

    [Fact]
    public void WhateverElseIsMadeWaitsForTheFirstHorseToo()
    {
        var recipes = Files("content").SelectMany(f => Under(f, "recipes") is { } r && r.TryGetProperty("add", out var add) ? add.EnumerateArray() : []).ToList();
        // All but the dragon's armour, which waits for a tamed dragon (DragonArmorTests).
        Assert.All(recipes.Where(r => !r.GetProperty("outputs")[0].GetProperty("item").GetString()!.EndsWith("." + DragonArmor.Item, StringComparison.Ordinal)), Asks);
        foreach (var what in (string[])["guid", "name"])
            Assert.Equal(recipes.Count, recipes.Select(r => r.GetProperty(what).GetString()).Distinct().Count());

        // Each makes one thing, and one that is there: an item of its own, or the item of an ability.
        var things = Files("blocks").SelectMany(f => Names(f, "items").Concat(Names(f, "abilities").Select(a => a + ".item")))
            .Select(n => HorseKinds.ModId + "." + n).ToHashSet();
        var made = recipes.Select(r => Assert.Single(r.GetProperty("outputs").EnumerateArray()).GetProperty("item").GetString()!).ToList();
        Assert.All(made, m => Assert.Contains(m, things));
        // A recipe in a block file asks too (Kiln 33.28), or it would be on everybody's list.
        Assert.All(Files("blocks").SelectMany(Recipes), r => Assert.StartsWith("knowledge:", r.GetProperty("unlock").GetString()));

        // The armours, as soon as they are items: one recipe for each, the legendary ones too, and none for the five colours of the old one.
        var armors = HorseArmors.All.Where(a => things.Contains($"{HorseKinds.ModId}.{HorseArmors.ItemOf(a.Key)}")).ToList();
        Assert.Equal(armors.Where(a => !a.Key.Contains('-')).Select(a => $"{HorseKinds.ModId}.{HorseArmors.ItemOf(a.Key)}").Order(StringComparer.Ordinal),
            made.Where(m => m.Contains(HorseArmors.ItemOf(""))).Order(StringComparer.Ordinal));

        static IEnumerable<JsonElement> Files(string folder) =>
            Directory.GetFiles(Path.Combine(AssetAndProjectTests.RepoRoot, folder), "*.json").Select(f => File(folder, Path.GetFileName(f)));
        static JsonElement? Under(JsonElement file, string section) => file.TryGetProperty(section, out var found) ? found : null;
        static IEnumerable<string> Names(JsonElement file, string section) => Under(file, section)?.EnumerateObject().Select(o => o.Name) ?? [];
        static IEnumerable<JsonElement> Recipes(JsonElement e) => e.ValueKind switch
        {
            JsonValueKind.Object => e.EnumerateObject().SelectMany(p => p.Name == "recipe" ? [p.Value] : p.Name == "recipes" ? p.Value.EnumerateObject().Select(r => r.Value) : Recipes(p.Value)),
            JsonValueKind.Array => e.EnumerateArray().SelectMany(Recipes),
            _ => [],
        };
    }

    [Fact]
    public void ItIsTheRecipeOfBeta1InAllButTheQuestion()
    {
        // What Kiln made of the recipe while it stood in blocks/items.json, as the kiln.log of a real game has it.
        Assert.Equal("a4b00dbe-9c31-5f2c-ad13-7a19737b9a5f", BlockIds.Derive(HorseKinds.ModId, "recipe", "war-horn.item").ToString());
        Assert.Equal("a4b00dbe-9c31-5f2c-ad13-7a19737b9a5f", Recipe.GetProperty("guid").GetString());
        Assert.Equal("kiln-warhorse.war-horn.item.recipe", Recipe.GetProperty("name").GetString());
        Assert.Equal(("0x841ad755", "0x841ad755/8c91ca52-be38-468c-ae74-bc6a5ffab28e"),
            (Recipe.GetProperty("station").GetString(), Recipe.GetProperty("menuGroup").GetString()));
        Assert.Equal(["Material_T2_CorruptedBoarTusk 2", "Material_T2_Copper_Bar 3", "Material_T2_Reptile_Leather 2", "Material_T2_Linen 2"], Stacks("inputs"));
        Assert.Equal(["kiln-warhorse.war-horn.item 1"], Stacks("outputs"));
        // And only once: with a second recipe in the block file the horn would be on the list for everybody.
        Assert.False(File("blocks", "items.json").GetProperty("abilities").GetProperty(Horn.Block).GetProperty("item").TryGetProperty("recipe", out _));

        static IEnumerable<string> Stacks(string list) =>
            Recipe.GetProperty(list).EnumerateArray().Select(s => $"{s.GetProperty("item").GetString()} {s.GetProperty("count").GetInt32()}");
    }
}
