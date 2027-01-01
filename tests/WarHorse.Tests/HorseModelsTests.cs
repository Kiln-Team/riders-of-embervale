// SPDX-License-Identifier: MIT
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a horse is drawn with, in the code, in the files and in what is cooked.</summary>
public sealed class HorseModelsTests
{
    private static string At(params string[] path) => Path.Combine([AssetAndProjectTests.RepoRoot, .. path]);

    private static JsonObject File(params string[] path) =>
        (JsonObject)JsonNode.Parse(System.IO.File.ReadAllText(At(path)), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;

    private static readonly JsonObject[] s_steps = [.. File("assets", "cook.json")["steps"]!.AsArray().Select(s => (JsonObject)s!).Where(s => (string?)s["op"] == "model")];

    private static readonly Dictionary<string, JsonNode?> s_items = Directory.GetFiles(At("blocks"), "*.json")
        .SelectMany(f => File("blocks", Path.GetFileName(f))["items"]?.AsObject().ToArray() ?? []).ToDictionary(i => i.Key, i => i.Value);

    private static IEnumerable<(string Coat, string Armor)> WornLooks =>
        from coat in Liveries.All from armor in HorseArmors.All where HorseModels.Made.NameOf(coat.Key, armor.Key).StartsWith("models/looks/", StringComparison.Ordinal) select (coat.Key, armor.Key);

    [Fact]
    public void WithNothingOnAHorseHasTheModelOfItsCreature()
    {
        JsonObject[] blocks = [.. Directory.GetFiles(At("blocks"), "*.json").Select(f => File("blocks", Path.GetFileName(f)))];
        var bodies = blocks.SelectMany(b => b["bodies"]?.AsObject().ToArray() ?? []).ToDictionary(b => b.Key, b => (string)b.Value!["model"]!);
        var creatures = blocks.SelectMany(b => b["creatures"]?.AsObject().ToArray() ?? []).ToDictionary(c => c.Key, c => c.Value!);
        foreach (var coat in Liveries.All)
        {
            var creature = creatures[HorseKinds.CreatureOf(coat.Key)];
            var its = (string?)creature["ai"]!["tune"]!["ModelResource.model"] is { } own ? Guid.Parse(own)
                : BlockIds.Derive(HorseKinds.ModId, "model", Path.ChangeExtension(bodies[(string)creature["body"]!], null));
            Assert.Equal(its, HorseModels.IdOf(HorseModels.Made.NameOf(coat.Key, null)));
            Assert.Single(s_steps, s => (string?)s["name"] == HorseModels.Made.NameOf(coat.Key, null));
        }
    }

    /// <summary>
    /// The horses somebody had before horses had to be tamed wear the armour of their coat, and there is a model of that on this coat. One that was
    /// tamed has saddle and bridle, and a wild one nothing. All of them on one skeleton, or a living body couldn't change between them.
    /// </summary>
    [Fact]
    public void AHorseIsBareInTheWildThenInSaddleAndBridleAndTheFirstOnesKeepTheirArmour()
    {
        var wild = File("blocks", "wild.json")["creatures"]!;
        foreach (var coat in Mounts.Default.WildCoats.Select(key => Liveries.Find(key)!))
        {
            var names = new[] { $"models/wild_{coat.Key}", $"models/tack_{coat.Key}", coat.Key == Liveries.Default ? "models/warhorse" : $"models/warhorse_{coat.Key}" };
            Assert.Equal(HorseModels.IdOf(names[0]), Guid.Parse((string)wild[WildKinds.CreatureOf(coat.Key)]!["ai"]!["tune"]!["ModelResource.model"]!));
            Assert.Equal(names[1], HorseModels.Made.NameOf(coat.Key, null));
            Assert.True(HorseModels.Made.Shows(coat.Key, coat.Armor!));
            if (!s_items.ContainsKey(HorseArmors.ItemOf(coat.Armor!))) Assert.Equal(names[2], HorseModels.Made.NameOf(coat.Key, coat.Armor));
            Assert.All(names, name => Assert.Equal("warhorse", (string?)Assert.Single(s_steps, s => (string?)s["name"] == name)["skeleton"]));
        }
    }

    /// <summary>A model that isn't in the package can't be drawn: an armour like that isn't seen, and a creature whose own it is would be an invisible horse.</summary>
    [Fact]
    public void EveryModelAHorseIsDrawnWithIsInThePackage()
    {
        var packed = File("assets", "assets.json")["entries"]!.AsArray().Where(e => (string?)e!["type"] == "keen::RenderModel" && System.IO.File.Exists(At("assets", (string)e["file"]!)))
            .Select(e => Guid.Parse((string)e!["guid"]!)).ToHashSet();
        foreach (var file in (string[])["creatures.json", "wild.json"])
            foreach (var (name, creature) in File("blocks", file)["creatures"]!.AsObject())
                if ((string?)creature!["ai"]!["tune"]!["ModelResource.model"] is { } its) Assert.True(packed.Contains(Guid.Parse(its)), $"{name} would be invisible");
        foreach (var coat in Liveries.All)
            foreach (var armor in HorseModels.Made.ArmorsOn(coat.Key).Append(null))
                Assert.True(packed.Contains(HorseModels.IdOf(HorseModels.Made.NameOf(coat.Key, armor))), $"{HorseModels.Made.NameOf(coat.Key, armor)} isn't there");
    }

    [Fact]
    public void AnArmourWithoutAModelIsWornAndTheHorseLooksAsBefore()
    {
        Assert.False(HorseModels.Made.Shows("bay", "from-the-future"));
        Assert.Equal("models/tack_bay", HorseModels.Made.NameOf("bay", "from-the-future"));
        Assert.Equal("models/tack_bay", HorseModels.Made.NameOf("a coat an update took away", null));
        Assert.Null(HorseModels.Made.ModelOn("bay", "bay", "from-the-future"));
    }

    /// <summary>What it sounds like goes by this: src/Sounds/TackSounds.cs.</summary>
    [Fact]
    public void AModelSaysWhetherItIsSaddleAndBridleAlone()
    {
        HorseModels.Animal warhorse = new(new() { ["bay"] = "models/tack_bay" }, ["t1"], new() { ["bay"] = "models/warhorse" }), pegasus = new(new() { ["pegasus"] = "models/wild_pegasus" }, ["l1"]);
        foreach (var looks in new HorseModels[] { new([warhorse, pegasus]), new([warhorse with { Firsts = null }, pegasus]) })
        {
            Assert.True(looks.IsTack(HorseModels.IdOf("models/tack_bay")));
            foreach (var other in new[] { "models/warhorse", "models/wild_bay", "models/looks/bay-t1", "models/wild_pegasus", "models/looks/pegasus-l1" }) Assert.False(looks.IsTack(HorseModels.IdOf(other)), other);
        }
        // Before the models without armour were there every horse came in it.
        Assert.False(new HorseModels([new(new() { ["bay"] = "models/warhorse" }, [])]).IsTack(HorseModels.IdOf("models/warhorse")));
    }

    /// <summary>A pegasus without an armour looks like the wild one. Its armours bring the saddle, and a horse has one always.</summary>
    [Fact]
    public void OnlyAPegasusWithoutAnArmourWearsNothing()
    {
        var made = HorseModels.Made;
        foreach (var coat in new[] { "bay", "black", "grey", "chestnut", "cream", "pegasus" })
        {
            Assert.Equal(coat == "pegasus", made.IsBare(coat, null));
            Assert.Equal(coat == "pegasus", made.IsBare(HorseModels.IdOf(made.NameOf(coat, null))));
            foreach (var armor in made.ArmorsOn(coat))
            {
                Assert.False(made.IsBare(coat, armor), $"{coat} in {armor}");
                Assert.False(made.IsBare(HorseModels.IdOf(made.NameOf(coat, armor))), $"{coat} in {armor}");
            }
        }
        // It wears one that there is no model of yet: it is drawn with nothing on, and its rider sits on what is drawn.
        Assert.True(made.IsBare("pegasus", "from-the-future"));
        Assert.False(made.IsBare(Guid.NewGuid()));
        Assert.Equal("pegasus", made.CoatOf(HorseModels.IdOf(made.NameOf("pegasus", null))));
    }

    /// <summary>Every mount drawn bare at home is recognized by its coat (so prompts sit at its saddle) and marked bare (so tack sounds stay quiet).</summary>
    [Fact]
    public void BareHomeModelsAreRecognizedForAllAnimals()
    {
        var made = HorseModels.Made;
        foreach (var coat in Liveries.All)
        {
            var bareName = made.BareNameOf(coat.Key);
            var bareId = HorseModels.IdOf(bareName);
            Assert.Equal(coat.Key, made.CoatOf(bareId));
            Assert.True(made.IsBare(bareId), $"{coat.Key} bare model {bareName} should count as bare");
            Assert.False(made.IsTack(bareId), $"{coat.Key} bare model {bareName} should not count as tack");
            var overrideId = made.BareModelOn(coat.Key);
            if (coat.Key == "pegasus") Assert.Null(overrideId);
            else Assert.Equal(bareId, overrideId);
        }
    }

    /// <summary>A tamed one lives on in the body it had in the wild, and one that is made for its owner gets a body of its own: all three are drawn with one model, so nothing pops onto it or off it.</summary>
    [Fact]
    public void ATamedPegasusIsDrawnWithTheModelItHadInTheWild()
    {
        var bare = HorseModels.IdOf(HorseModels.Made.NameOf("pegasus", null)).ToString();
        Assert.Equal(bare, ModelOf("pegasus.wild", WildKinds.CreatureOf("pegasus")));
        Assert.Equal(bare, ModelOf("creatures", HorseKinds.CreatureOf("pegasus")));

        static string? ModelOf(string file, string creature)
        {
            using var blocks = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", file + ".json")));
            return blocks.RootElement.GetProperty("creatures").GetProperty(creature).GetProperty("ai").GetProperty("tune").GetProperty("ModelResource.model").GetString();
        }
    }

    [Fact]
    public void AModelSaysWhichArmourIsOnIt()
    {
        var looks = new FakeWorld().Looks;
        foreach (var (coat, armor) in new[] { ("bay", "t1"), ("cream", "t6"), ("black", "l1"), ("pegasus", "l1") }) Assert.Equal(armor, looks.ArmorOf(looks.ModelOn(coat, coat, armor)!.Value));
        Assert.Equal("t4-violet", looks.ArmorOf(HorseModels.IdOf("models/warhorse_black")));
        Assert.Null(looks.ArmorOf(HorseModels.IdOf("models/tack_black")));
        Assert.Null(looks.ArmorOf(Guid.Empty));
        Assert.All(WornLooks, look => Assert.Equal(look.Armor, HorseModels.Made.ArmorOf(HorseModels.IdOf(HorseModels.Made.NameOf(look.Coat, look.Armor)))));
    }

    /// <summary>Whatever art/tools/join_armours.py has put in is whole.</summary>
    [Fact]
    public void EveryArmourThatIsAnItemIsWholeAndShowsOnEveryHorseItFits()
    {
        var recipes = Directory.GetFiles(At("content"), "*.json").SelectMany(f => File("content", Path.GetFileName(f))["recipes"]?["add"]?.AsArray().ToArray() ?? [])
            .Select(r => (string)r!["outputs"]![0]!["item"]!).ToList();
        var texts = new[] { "en", "de", "fr" }.ToDictionary(l => l, l => File("i18n", l + ".json"));
        foreach (var (name, item) in s_items.Where(i => i.Key.StartsWith(HorseArmors.ItemOf(""), StringComparison.Ordinal)))
        {
            var armor = Assert.Single(HorseArmors.All, a => HorseArmors.ItemOf(a.Key) == name);
            Assert.True(System.IO.File.Exists(At((string)item!["visual"]!["icon"]!)), $"{name} has no picture");
            Assert.Equal((string)item["name"]!, (string)texts["en"][armor.NameKey]!);
            foreach (var language in (string[])["de", "fr"])
            {
                Assert.Equal((string)item["texts"]![language]!["name"]!, (string)texts[language][armor.NameKey]!["text"]!);
                Assert.False(string.IsNullOrWhiteSpace((string)item["texts"]![language]!["description"]!));
            }
            Assert.Equal(armor.Key.Contains('-') ? 0 : 1, recipes.Count(r => r == $"{HorseKinds.ModId}.{name}"));
            Assert.All(Liveries.All, coat => Assert.True(HorseModels.Made.Shows(coat.Key, armor.Key) == HorseArmors.Fits(armor, coat.Key), $"{armor.Key} on {coat.Key}"));
        }
        // And nothing shows that can't be had. (The dragon's looks are art/dragon/armour/join.py's: DragonArmorTests.)
        Assert.All(WornLooks, look => Assert.Contains(HorseArmors.ItemOf(look.Armor), s_items.Keys));
        Assert.Equal(WornLooks.Select(l => HorseModels.Made.NameOf(l.Coat, l.Armor)).Order(StringComparer.Ordinal),
            s_steps.Where(s => (string?)s["skeleton"] != "dragon").Select(s => (string)s["name"]!).Where(n => n.StartsWith("models/looks/", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    /// <summary>The scripts that put the armours in and cook them have tests of their own, in their own language. The last one of the first runs it on this
    /// mod: it has nothing to write.</summary>
    [Theory]
    [InlineData("test_join_armours.py")]
    [InlineData("test_join_mount_armours.py")]
    [InlineData("test_cook_looks.py")]
    [InlineData("test_lean_models.py")]
    public void TheScriptsForTheArmoursWorkAndTheFirstHasBeenRun(string tests)
    {
        Assert.SkipWhen(tests == "test_cook_looks.py" && OperatingSystem.IsWindows(), "It cooks on Linux or a Mac.");
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        start.ArgumentList.Add(At("art", "tools", tests));
        try
        {
            using var python = Process.Start(start)!;
            var output = python.StandardOutput.ReadToEndAsync();
            var said = python.StandardError.ReadToEnd() + output.GetAwaiter().GetResult();
            Assert.True(python.WaitForExit(120_000), "it never ends");
            Assert.True(python.ExitCode == 0, said);
            Assert.Matches("Ran [1-9]", said);
        }
        catch (Win32Exception)
        {
            Assert.Skip("There is no Python here.");
        }
    }

    /// <summary>The world's step, the round of the screen and the picture ask for the same tables, and the first question of all makes them: nobody may get half of them, or keep one that was made out of less.</summary>
    [Fact]
    public void WhoeverAsksFirstAllGetTheSameAnswer()
    {
        var coat = Mounts.All.SelectMany(m => m.Coats).Last(c => c.Model is not null && !HorseModels.Made.Joins(c.Key)).Key;
        var model = HorseModels.Made.IdOf(coat, null);
        for (var i = 0; i < 300; i++)
        {
            HorseModels models = new([new(new() { ["bay"] = "models/tack_bay" }, ["t1"])]);
            using Barrier all = new(4);
            System.Collections.Concurrent.ConcurrentQueue<string> wrong = new();
            Thread[] ask = [.. Enumerable.Range(0, 4).Select(me => new Thread(() =>
            {
                all.SignalAndWait();
                // The one only wants to know whether it is bare, as the picture does; the others which coat it is.
                try
                {
                    if (me == 0) models.IsBare(coat, null);
                    else if (models.CoatOf(model) is var found && found != coat) wrong.Enqueue($"{found ?? "nobody's"}");
                }
                catch (Exception e) { wrong.Enqueue(e.GetType().Name); }
            }))];
            foreach (var one in ask) one.Start();
            foreach (var one in ask) one.Join();
            Assert.Empty(wrong);
            Assert.Equal(coat, models.CoatOf(model));
        }
    }
}
