// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Use the same pack index and finished descriptions as a player installing Heights.</summary>
internal static class TwoMounts
{
    internal const string Id = "kiln-warhorse-heights";
    internal static readonly string Root = Path.Combine(AssetAndProjectTests.RepoRoot, "packs", "heights");

    internal static string Text(string key) => File.ReadAllText(Path.Combine(Root, "mounts", key + ".json"));

    internal static IDisposable Load(params PackFiles[] others)
    {
        // What it gathers from all mounts once and for all (TodayTests has the list) must not come from a test that has these two with it.
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(HorseSprings).TypeHandle);
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "kiln.mod.json")))!;
        Assert.Equal(Id, (string?)manifest["id"]);
        var source = new PackFiles(Id, (string)manifest["name"]!, (string)manifest["version"]!,
            path => File.Exists(Path.Combine(Root, path)), path => File.ReadAllBytes(Path.Combine(Root, path)));
        return Mounts.Install([source, .. others], Assert.Fail);
    }
}

public sealed class TwoMountsTests
{
    [Fact]
    public void HeightsCanLiveBesideTheExistingHerds()
    {
        var old = Mounts.All.Select(m => (m.Key, m.Order, m.Wild?.Map, m.Coats[0].Key)).ToArray();
        using var both = TwoMounts.Load();
        Assert.Empty(Mounts.Faults);
        Assert.Equal(old, Mounts.All.Take(old.Length).Select(m => (m.Key, m.Order, m.Wild?.Map, m.Coats[0].Key)));
        var rock = Mounts.Of("salamander-ember");
        Assert.Equal(("salamander", 8, "salamander"), (rock.Key, rock.Order, rock.Wild!.Map));
        Assert.Equal(0.738f, rock.Times.Seat.Position.Y);
        Assert.NotNull(rock.Clings);
        Assert.NotNull(rock.Heat);
        Assert.Same(rock.Wild.Cools, rock.Wild.Plays);
        Assert.NotNull(rock.Wild.Cools);
        Assert.Null(rock.Air);
        Assert.Null(rock.Reins.Swimmer);
        var sky = Mounts.Of("gryphon-gold");
        Assert.Equal(("gryphon", 9, "gryphon"), (sky.Key, sky.Order, sky.Wild!.Map));
        Assert.True(sky.Air!.SoarsInAir);
        Assert.Equal(1.198f, sky.Times.Seat.Position.Y);
        Assert.NotNull(sky.Perches);
        Assert.NotNull(sky.Strikes);
        Assert.Same(sky.Wild.Nests, sky.Wild.Plays);
        Assert.NotNull(sky.Wild.Nests);
        Assert.False(Mounts.Winged.Air!.SoarsInAir);
        Assert.Null(Mounts.Find("croc")!.Heat);
        Assert.NotNull(Mounts.Find("croc")!.Reins.Swimmer);
        Assert.Equal(["t1", "t4", "l2"], sky.Armour!.Made);
        Assert.Equal(["t1", "t4", "l2"], rock.Armour!.Made);
        foreach (var coat in rock.Coats.Concat(sky.Coats))
        {
            foreach (var key in rock.Armour.Made)
            {
                var armor = HorseArmors.Find(key)!;
                Assert.True(HorseArmors.Fits(armor, coat.Key));
                Assert.Equal("horse-armor-" + key, HorseArmors.ItemOf(key));
                var look = "models/looks/" + coat.Key + "-" + key;
                Assert.Equal(Kiln.BlockIds.Derive(TwoMounts.Id, "model", look), HorseModels.Made.IdOf(coat.Key, key));
            }
            Assert.False(HorseArmors.Fits(HorseArmors.Find("t2")!, coat.Key));
        }
        foreach (var animal in new[] { rock, sky })
        {
            foreach (var locale in new[] { "en", "de", "fr" })
                Assert.Equal(Texts.Get(locale, animal.Coats[0].NameKey), Texts.Get(locale, animal.Coats[0].CoatKey));
        }
    }

    /// <summary>On the pegasus every seat in the air has a twin without a saddle. Another back has a few that each serve for more, and what it has none for is the seat of the saddle.</summary>
    [Fact]
    public void TheGryphonHasEveryFlightSeatItsRiderAsksFor()
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Find("gryphon")!;
        var path = Path.Combine(TwoMounts.Root, "models", "mounts", "gryphon", "gryphon.rider.json");
        var clips = JsonNode.Parse(File.ReadAllText(path))!["clips"]!.AsObject();
        var flight = mount.Air!.Looks.RiderSeats.ToArray();
        Assert.Equal(41, flight.Length);
        Assert.All(flight, name => Assert.Contains(name, mount.Rider.Names));
        var wanted = mount.Rider.Names.Concat(mount.Rider.Bare).Where(AirLooks.IsSeat).Select(name => "rider_" + name);
        var made = clips.Select(c => c.Key).Where(name => name.StartsWith("rider_saddle_air_") || name.StartsWith("rider_bare_air_"));
        Assert.Equal(wanted.Order(StringComparer.Ordinal), made.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AFewSeatsAreEnoughOnTheBareBackOfOneThatFlies()
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Find("gryphon")!;
        var rider = mount.Rider;
        Assert.Equal(rider.InTheAir.Keys.Order(StringComparer.Ordinal), rider.Bare);
        foreach (var (saddle, bare) in new[]
        {
            ("glide", "glide"), ("glide_left", "glide"), ("glide_down", "glide"), ("flap_up", "flap"), ("hover_right", "hover"), ("again", "again"), ("brake", "glide"), ("brake_left", "glide"), ("stoop_right", "glide"),
            ("perch_in", "perch_in"), ("perch_look", "perch"), ("perch_spring", "perch_spring"), ("landing", "landing"), ("hard", "hard"), ("hard_left", "hard"),
        }) Assert.Equal("bare_air_" + bare, rider.Bareback("saddle_air_" + saddle));
        Assert.All(new[] { "roll_left", "crash_down", "perch_over" }, seat => Assert.DoesNotContain(rider.Bareback("saddle_air_" + seat), rider.Bare));
        Assert.Equal("saddle_air_perch", rider.Through(mount.Perches!.Hold));
        foreach (var name in rider.InTheAir.Keys.Concat(mount.Air!.Looks.RiderSeats))
        {
            var (state, seat) = RiderRoom.Of(rider.Full(name))!.Value;
            Assert.False(state.Timed || WildPoses.HasStart(rider.Full(name)));
            Assert.InRange(state.BlendIn - rider.AirBlendIn, -0.0501, 0.0501);
            Assert.Equal(WildPoses.Is(name), RiderRoom.IsBare(seat.Whose));
            Assert.Equal(LeanWays.None, WildPoses.LeansOf(rider.Full(name), rider));
            // From one into any other, with the saddle or without: two in one state, and the second would never begin.
            Assert.Single(state.Seats, other => other.Full.StartsWith("gryphon/", StringComparison.Ordinal));
        }
        Assert.All(Mounts.Winged.Air!.Looks.RiderSeats, seat => Assert.Contains(Mounts.Winged.Rider.Bareback(seat), Mounts.Winged.Rider.InTheAir.Keys));
        Assert.All(Mounts.Winged.Air!.Looks.RiderSeats, seat => Assert.Equal(RunPoses.Bare(seat), Mounts.Winged.Rider.Bareback(seat)));
    }

    [Theory]
    [InlineData("""{"also":["glibe"]}""", "glibe")]
    [InlineData("""{"also":["glide"],"to_the_side":["glide"]}""", "horse's back")]
    [InlineData("""{"also":["glide"],"through":{"brake":"flap"}}""", "isn't among its seats")]
    [InlineData("""{"also":["glide"],"through":{"glide":"glide"}}""", "a seat of its own")]
    [InlineData("""{"also":["glide"],"through":{"brakes":"glide"}}""", "under its saddle")]
    public void ASlipInTheListOfItsBareBackIsSaid(string seats, string says)
    {
        var made = JsonNode.Parse(TwoMounts.Text("gryphon"))!;
        var list = JsonNode.Parse(seats)!.AsObject();
        foreach (var name in new[] { "to_the_side", "ahead_or_back", "fades_in" }) list[name] ??= false;
        made["rider"]!["bare_air"] = list;
        var files = Mounts.Files();
        files["gryphon"] = made.ToJsonString();
        Assert.Contains(says, Assert.Throws<MountFileException>(() => Mount.Read("gryphon", files.GetValueOrDefault)).Message);
    }

    [Theory]
    [InlineData("salamander", "croc")]
    [InlineData("gryphon", "pegasus")]
    public void AnotherAnimalCanHaveTheseParts(string key, string like)
    {
        var made = JsonNode.Parse(TwoMounts.Text(key))!;
        made["key"] = "newt";
        made["parts"]!["herds"]!["map"] = "near";
        made["coats"]![0]!["key"] = "spotted";
        var files = Mounts.Files();
        files["newt"] = made.ToJsonString();
        var newt = Mount.Read("newt", files.GetValueOrDefault);
        Assert.Equal("near", newt.Wild!.Map);
        Assert.NotNull(newt.Wild.Plays);
        Assert.True(like == "croc" ? newt is { Heat: not null, Clings: not null } : newt is { Perches: not null, Air.SoarsInAir: true, Strikes: not null });
    }

    /// <summary>A cue that the pack's index doesn't name is looked for in the mod itself, and nobody ever hears it.</summary>
    [Fact]
    public void ThePacksIndexNamesEveryCueOfTheTwo()
    {
        JsonNode Read(params string[] path) => JsonNode.Parse(File.ReadAllText(Path.Combine([TwoMounts.Root, .. path])))!;
        string[] keys = ["salamander", "gryphon"];
        var cook = Read("assets", "cook.json");
        var audio = cook["steps"]!.AsArray().Where(s => (string?)s!["tool"] == "soundcook").ToArray();
        var expected = new List<JsonNode>();
        foreach (var key in keys)
        {
            var draft = Read("mounts", "drafts", key + ".audio.json");
            Assert.Equal((string)draft["guidNamespace"]!, (string)cook["guidNamespace"]!);
            foreach (var step in draft["steps"]!.AsArray()) expected.Add(step!);
        }
        var takes = audio.Where(step => (string?)step!["op"] == "sound").Select(step => (string)step!["src"]!);
        var files = Directory.EnumerateFiles(Path.Combine(TwoMounts.Root, "audio"), "*", SearchOption.AllDirectories)
            .Select(f => "../" + Path.GetRelativePath(TwoMounts.Root, f).Replace('\\', '/'));
        Assert.Equal(files.Order(), takes.Order());
        Assert.Equal(expected.Count, audio.Length);
        for (var i = 0; i < audio.Length; ++i)
            Assert.True(JsonNode.DeepEquals(expected[i], audio[i]), $"Stale sound step {expected[i]["name"]}");
        string[] made = [.. audio.Where(step => (string?)step!["op"] == "cue").Select(step => (string)step!["name"]!)];
        Assert.Equal(made.Order(), Read("riders.json")["sounds"]!.AsArray().Select(cue => (string)cue!).Order());
        using var both = TwoMounts.Load();
        var (rock, sky) = (Mounts.Find("salamander")!, Mounts.Find("gryphon")!);
        Assert.All((string[])[rock.Heat!.Trail.Sound, rock.Wild!.Cools!.Hiss, rock.Wild.Cools.Douse, .. sky.Air!.Marks.Hushed, .. sky.Air.Marks.Stroke], cue => Assert.Contains(cue, made));
    }

    [Fact]
    public void MountainRulesReadLive()
    {
        var settings = new HorseSettings();
        var rules = new HorseRules(() => settings);
        Assert.True(rules.WallClimbing && rules.StoredHeat && rules.EmberTrail && rules.HeatShield && rules.RisingAirEnabled);
        Assert.True(rules.Perching && rules.DivingStrike && rules.WildDens && rules.WildNests);
        Assert.True(rules.ClimbBuiltWalls);
        settings = new() { Mountain = new() { WallGripOnBuildings = false, WildNests = false } };
        Assert.False(rules.ClimbBuiltWalls);
        Assert.False(rules.WildNests);
    }
}
