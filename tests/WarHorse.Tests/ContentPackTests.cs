// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace WarHorse.Tests;

public sealed class ContentPackTests(ITestOutputHelper output) : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("riders-");
    public void Dispose() => _root.Delete(recursive: true);

    // A real mod folder, a copy of an existing animal under fresh keys. No game files.
    internal PackFiles Make(string key, int digit, int format = 1)
    {
        var id = "test-" + key;
        var folder = _root.CreateSubdirectory(id).FullName;
        void Write(string name, object value)
        {
            var path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(value));
        }
        Write("kiln.mod.json", new { id, name = key, version = "1.0.0", side = "both", clients = "mod", apiVersion = "0.2.85",
            dependencies = new Dictionary<string, string> { [HorseKinds.ModId] = ">=1.0.0-beta.8" } });
        Write("riders.json", new { pack = format, mounts = new[] { key }, effects = new[] { key + "-light" }, sounds = new[] { key + "-call" } });
        Write("i18n/en.json", new Dictionary<string, string> { ["coat/" + key + "-red"] = key });
        foreach (var lang in new[] { "de", "fr" })
            Write($"i18n/{lang}.json", new Dictionary<string, object> { ["coat/" + key + "-red"] = new { en = key, text = key + "-" + lang } });
        var animal = JsonNode.Parse(Mounts.Files()["fox"].Replace("fox", key))!;
        animal["order"] = digit + 2;
        animal["rider"]!["short"] = digit.ToString();
        Write($"mounts/{key}.json", animal);
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "kiln.mod.json")))!;
        return new(manifest["id"]!.ToString(), manifest["name"]!.ToString(), manifest["version"]!.ToString(),
            path => File.Exists(Path.Combine(folder, path)), path => File.ReadAllBytes(Path.Combine(folder, path)));
    }

    [Fact]
    public void AFolderJoinsTheBookWithoutChangingTheOtherAnimals()
    {
        var original = Mounts.All;
        using (Mounts.Install([Make("dusk", 6)], Assert.Fail))
        {
            Assert.Empty(Mounts.Faults);
            Assert.Equal("dusk-fr", Texts.Get("fr", "coat/dusk-red"));
            Assert.Equal("test-dusk", Mounts.EffectOwner("dusk-light"));
            Assert.Equal("test-dusk", Mounts.SoundOwner("dusk-call"));
            Assert.Equal("test-dusk:mount-dusk", HorseKinds.Definition("dusk-red", new()).Creature);
            Assert.Equal("test-dusk", Mounts.CreatureOwner("wild-dusk"));
            var models = HorseModels.Made;
            var bare = Kiln.BlockIds.Derive("test-dusk", "model", models.BareNameOf("dusk-red"));
            Assert.Equal(bare, models.BareModelOn("dusk-red"));
            Assert.Equal("dusk-red", models.CoatOf(bare));
            Assert.Equal(original.Select(m => m.Key), Mounts.All.Take(original.Count).Select(m => m.Key));
            Assert.Equal("test-dusk", Mounts.Of("dusk-red").ModId);
            Assert.Equal("dusk", Mounts.Of("dusk-red").Wild!.Map);
            Assert.Same(Mounts.Find("dusk"), Mounts.Of("dusk-arctic"));
            Assert.Contains(RiderRoom.States, s => s.Seats.Any(row => row.Full.StartsWith("dusk/")));
        }
        Assert.Same(original, Mounts.All);
        Assert.Null(Liveries.Find("dusk-red"));
        Assert.False(Texts.EnglishLines.ContainsKey("coat/dusk-red"));
    }

    [Fact]
    public void JoinNamesThePackInBothDirectionsAndComparesExactVersions()
    {
        var pack = Make("dusk", 6);
        var other = Make("dawn", 7);
        var offer = PackJoin.Offer([pack]);
        Assert.Null(PackJoin.Difference([], ""));
        Assert.Null(PackJoin.Difference([pack, other], PackJoin.Offer([other, pack])));
        Assert.Contains(pack.Id, PackJoin.Difference([pack], ""));
        Assert.Contains(pack.Name, PackJoin.Difference([], offer));
        var titled = pack with { Name = "Dämmerung, eau @ feu" };
        var pretty = PackJoin.Offer([titled]);
        Assert.Null(PackJoin.Difference([pack], pretty));
        Assert.Contains(titled.Name, PackJoin.Difference([], pretty, Texts.De));
        Assert.DoesNotContain(pack.Id, PackJoin.Difference([], pretty, Texts.De));
        var line = PackJoin.Difference([pack], PackJoin.Offer([pack with { Version = "1.0.1" }]));
        Assert.Contains("dusk", line);
        Assert.Contains("1.0.0", line);
        Assert.Contains("1.0.1", line);
        Assert.StartsWith("Dieser Server", PackJoin.Difference([pack], PackJoin.Offer([pack with { Version = "2.0.0" }]), Texts.De));
        Assert.StartsWith("Installez", PackJoin.Difference([pack], "", Texts.Fr));
    }

    [Fact]
    public void AnAbsentPacksHerdSquaresStayInTheWorldBook()
    {
        var pack = Make("dusk", 6);
        var book = new HerdBook(new WildRecord { World = 42 });
        HerdSquare square;
        using (Mounts.Install([pack], Assert.Fail))
        {
            square = new HerdSquare(-4, 7, Mounts.Find("dusk")!.Wild!.Map);
            book.Found(square, new(15, 23, 42), .67, 2);
        }
        var before = JsonSerializer.Serialize(book.Find(square));
        book = new HerdBook(JsonSerializer.Deserialize<WildRecord>(JsonSerializer.Serialize(book.Record))!);
        book.Morning();
        book.Found(new HerdSquare(-4, 7), new(1, 2, 3), .6, 1);
        using (Mounts.Install([pack], Assert.Fail))
        {
            var same = new HerdSquare(-4, 7, Mounts.Find("dusk")!.Wild!.Map);
            Assert.NotNull(book.Find(same));
            Assert.Equal(before, JsonSerializer.Serialize(book.Find(same)));
        }
    }

    [Fact]
    public void AConflictOrNewerFormatCostsOnlyThatPack()
    {
        List<string> warnings = [];
        using var installed = Mounts.Install([Make("dusk", 6), Make("dawn", 7, 2), Make("mist", 6)], warnings.Add);
        Assert.Equal(2, warnings.Count);
        Assert.Contains("Update", warnings[0]);
        Assert.Equal("dawn", Mounts.NeedsUpdate);
        Assert.Contains("mist", warnings[1]);
        Assert.Equal("dusk", Mounts.All.Last().Key);
        Assert.Single(Mounts.Packs);
    }

    [Fact]
    public void OnePackAndTwoMoreFitWithTheOriginalMounts()
    {
        void Count(int packs)
        {
            var states = RiderRoomTests.Places(out var parts);
            var budget = packs == 0 ? RiderRoom.Most : RiderRoom.WithPacks;
            output.WriteLine($"PACK_ROOM {packs}: {states.Length} of {budget} ({parts})");
            Assert.Equal(states.Length, states.Distinct(StringComparer.Ordinal).Count());
            Assert.True(states.Length <= budget, parts);
        }
        Assert.False(Settings.HasMountainSettings);
        Count(0);
        using var both = TwoMounts.Load();
        Assert.True(Settings.HasMountainSettings);
        Count(1);
        using var others = TwoMounts.Load(Make("dawn", 8), Make("mist", 9));
        Assert.NotNull(Mounts.Find("salamander"));
        Count(3);
    }

    [Fact]
    public void ThreePacksGiveTheSameGraphInEitherOrder()
    {
        PackFiles[] packs = [Make("dusk", 6), Make("dawn", 7), Make("mist", 8)];
        string[] Read(IEnumerable<PackFiles> order)
        {
            using var installed = Mounts.Install(order, Assert.Fail);
            Assert.Equal(3, Mounts.Packs.Count);
            return [.. RiderRoom.States.Select(s => JsonSerializer.Serialize(RiderRoom.Pose(s)))];
        }
        Assert.Equal(Read(packs), Read(packs.Reverse()));
    }
}
