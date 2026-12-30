// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The files in mounts/: what the code takes from them, and what it says when one of them is wrong. Here it says it aloud; in a game the animal is left out.</summary>
public sealed class MountFileTests
{
    private static string Text(string key) => Mounts.Files()[key];

    private static Mount Read(string key, string text) => Mount.Read(key, name => name == key ? text : Mounts.Files().GetValueOrDefault(name));

    private static string WhyNot(string key, string text) => Assert.Throws<MountFileException>(() => Read(key, text)).Message;

    [Fact]
    public void EveryFileIsRead()
    {
        Assert.Empty(Mounts.Faults);
        Assert.Equal(Mounts.Files().Keys.Where(key => !key.EndsWith(".made", StringComparison.Ordinal)).Order(StringComparer.Ordinal), Mounts.All.Select(m => m.Key).Order(StringComparer.Ordinal));
        Assert.Equal(["horse", "pegasus"], Mounts.All.Take(2).Select(m => m.Key));
    }

    /// <summary>An animal that isn't finished lies in mounts/drafts/, where only the tools in art/ look.</summary>
    [Fact]
    public void ADraftIsNotInTheMod()
    {
        var mounts = Path.Combine(AssetAndProjectTests.RepoRoot, "mounts");
        var drafts = Directory.EnumerateFiles(Path.Combine(mounts, "drafts"), "*.json").Select(f => Path.GetFileName(f).Split('.')[0]).Distinct().ToArray();
        Assert.NotEmpty(drafts);
        Assert.All(drafts, key => Assert.Equal(File.Exists(Path.Combine(mounts, $"{key}.json")), Mounts.Find(key) is not null));
        Assert.DoesNotContain(Mounts.Files().Keys, key => key.Contains("draft", StringComparison.Ordinal) || key.EndsWith(".code", StringComparison.Ordinal));
    }

    /// <summary>A save has the coat alone: it says which animal it is.</summary>
    [Fact]
    public void ACoatBelongsToOneAnimal()
    {
        foreach (var mount in Mounts.All)
            foreach (var coat in mount.Coats) Assert.Same(mount, Mounts.Of(coat.Key));
        Assert.Equal(Mounts.All.SelectMany(m => m.Coats), Liveries.All);
        Assert.Same(Mounts.Default, Mounts.Of("a coat from the future"));
    }

    /// <summary>Whoever gets on or off stands beside it, and the walk round it ends there: not inside it.</summary>
    [Fact]
    public void ThePlacesBesideAnAnimalAreBesideIt()
    {
        using var lives = Strider.Lives();
        foreach (var mount in Mounts.All)
        {
            var t = mount.Times;
            foreach (var side in Enum.GetValues<MountSide>())
            {
                foreach (var at in new[] { t.Stand(side), t.Land(side) }) Assert.True(t.Outline.Depth(at) < 0 || t.InGate(side, at), $"{mount} {side}: {at} is inside it");
                Assert.True(t.StandsAfter(side).Length() > t.ClearOfHorse - 0.4, $"{mount} {side}: {t.StandsAfter(side)} is too near");
                if (t.HasFall) Assert.True(t.Outline.Depth(t.FallsTo(side)) < 0 && t.FallsTo(side).Length() >= t.ClearOfHorse, $"{mount} {side}: they fall into it");
            }
            Assert.True(t.StirrupAt < t.SeatedAt && t.RiseTo <= t.SeatedAt && t.CrossTo <= t.SeatedAt && t.TurnTo <= t.SeatedAt, $"{mount}: they sit before they have arrived");
            Assert.True(t.DropTo <= t.StandsAt && t.AsideTo <= t.StandsAt && t.BackTo <= t.StandsAt && t.FeetDownAt < t.StandsAt, $"{mount}: they stand before they are down");
            if (t.HasFall)
            {
                Assert.True(Math.Abs(t.Fall[0][2] - t.Seat.Position.Y) < 1e-6 && Math.Abs(t.Fall[0][3] - t.Seat.Position.Z) < 1e-6 && t.Fall[0][1] == 0, $"{mount}: the fall doesn't begin in the saddle");
                Assert.True(t.Fall[^1][0] <= t.FallStandsAt && t.FallLandsAt < t.FallStandsAt, $"{mount}: the fall is over too soon");
            }
        }
    }

    /// <summary>One whose legs stand far out: from wherever they come, they go round it and then in between two legs, never through one.</summary>
    [Fact]
    public void ThereIsAWayInBetweenLegsThatStandFarOut()
    {
        var crab = Read("crab", """{"key": "crab", "like": "horse", "order": 9, "coats": [{"key": "red"}], "mounting": {"outline": [[1.9, 2], [2, -2], [-2, -2], [-1.9, 2]], "gate": {"place": [-2.1, 0.2], "half": 0.35}}}""").Times;
        foreach (var side in Enum.GetValues<MountSide>())
        {
            foreach (var from in new Vector2[] { new(0, 4), new(3, -3), new(-3, -3), new(-3, 0.3f), new(3, 0.3f), new(1.6f, 1.9f), new(-1.7f, -1.5f) })
            {
                var way = crab.WayTo(side, from);
                Assert.Equal((from, crab.Stand(side)), (way[0], way[^1]));
                // The last stretch goes in; nothing before it crosses the outline, but a start inside, which goes straight out of it.
                for (var i = crab.Outline.Depth(from) > 0 ? 2 : 1; i < way.Count - 1; i++) Assert.False(crab.Outline.Crosses(way[i - 1], way[i]), $"{side} from {from}: {way[i - 1]} to {way[i]}");
                Assert.True(crab.InGate(side, way[^2]), $"{side} from {from}: in at {way[^2]}");
            }
            // Between the legs already: straight on.
            var near = crab.Stand(side) * new Vector2(1.6f, 1);
            Assert.Equal([near, crab.Stand(side)], crab.WayTo(side, near));
        }
        Assert.Contains("gate", WhyNot("crab", """{"key": "crab", "like": "horse", "order": 9, "coats": [{"key": "red"}], "mounting": {"gate": {"place": [-0.1, 0.2], "half": 0.35}}}"""), StringComparison.Ordinal);
        Assert.False(Mounts.Default.Times.InGate(MountSide.Left, Mounts.Default.Times.Stand(MountSide.Left)));
    }

    /// <summary>On a long animal they walk farther to the stirrup than beside the horse, if it has clips for that. Which of the long ones it is, the spot says they start from.</summary>
    [Fact]
    public void ALongAnimalHasLongerWalksEachForTheSpotItBeginsAt()
    {
        const string start = """{"key": "crab", "like": "horse", "order": 9, "coats": [{"key": "red"}], "mounting": {"outline": [[1.9, 2], [2, -4], [-2, -4], [-1.9, 2]], "gate": {"place": [-2.1, 0.2], "half": 0.35}""";
        const string few = """{"name": "0", "metres": 0, "seconds": 0.28, "steps": [0.13]}, {"name": "5", "metres": 3.8, "seconds": 1.12, "steps": [1.08]}""";
        const string round = """, {"name": "6", "metres": 5, "seconds": 2.1, "steps": [2.06], "round": [-2.3, -4.4]}, {"name": "7", "metres": 6, "seconds": 2.1, "steps": [2.06], "round": [0, -4.6]}, {"name": "8", "metres": 4.8, "seconds": 1.5, "steps": [1.46], "round": [0.5, 3]}""";
        string Crab(string more, string rows) => start + more + ", \"walk\": {\"ups\": [" + rows + "]}}}";
        var mine = Read("crab", Crab(", \"longest_walk\": 8", few + round));
        foreach (var (side, x, name) in new[] { (MountSide.Left, -1f, 'l'), (MountSide.Right, 1f, 'r') })
        {
            string? Up(Mount mount, float across, float ahead) => ClimbWay.Plan(mount, side, new(x * across, 0, ahead), Quaternion.Identity, 0)?.Clip;
            Assert.Equal($"saddle_up_{name}6", Up(mine, 2.3f, -4.7f));
            Assert.Equal($"saddle_up_{name}7", Up(mine, 0.3f, -4.6f));
            Assert.Equal($"saddle_up_{name}8", Up(mine, 0.6f, 3));
            // Near enough for the others: as beside the horse, whatever spot is near.
            Assert.Equal($"saddle_up_{name}5", Up(mine, 2.2f, 2.4f));
            // Too far for the one that belongs to the spot: the next one that is in time.
            Assert.Equal($"saddle_up_{name}6", Up(Read("crab", Crab(", \"longest_walk\": 8", few + round.Replace("\"round\": [0.5, 3]", "\"round\": [2.3, -4.8]"))), 2.3f, -4.8f));
            // Without a word about the length it is as it was; without such clips the longest of the others hurries.
            Assert.Null(Up(Read("crab", Crab("", few + round)), 0.3f, -4.6f));
            Assert.Equal($"saddle_up_{name}5", Up(Read("crab", Crab(", \"longest_walk\": 8", few)), 0.3f, -4.6f));
        }
    }

    // -------------------------------------------------------------------------------------------------- one that is like another

    [Fact]
    public void OneThatIsLikeAnotherHasAllItDoesNotSayItself()
    {
        var mule = Read("mule", """{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "gaits": {"walk": {"speed": 2.1}}, "turns": {"rate": [[0, 90], [6, 40]]}, "handling": {"rate_ease": [0.1, 0.2]}}""");
        var horse = Mounts.Default;
        Assert.Equal((2.1, horse.Reins.Trot, horse.Reins.Build), (mule.Reins.Walk, mule.Reins.Trot, mule.Reins.Build));
        Assert.Equal(horse.Gaits.From(HorseGait.Walk), mule.Gaits.From(HorseGait.Walk));
        // A list is taken whole, never joined.
        (double, double, double)[] turns = [(0, 90, 0.1), (6, 40, 0.2)];
        Assert.Equal(turns, mule.Reins.Turns);
        Assert.Equal(["dun"], mule.Coats.Select(coat => coat.Key));
    }

    [Fact]
    public void FalseTakesAwayWhatTheOtherOneHas()
    {
        var mule = Read("mule", """{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "gaits": {"gallop": false}, "missing": {"gallop": "canter"}}""");
        Assert.False(mule.Gaits.Has(HorseGait.Gallop));
        Assert.Equal(Mounts.Default.Reins.Canter, mule.Reins.Gallop);
        Assert.Equal((Legs.Canter, Legs.CanterOff), (mule.Clips.InsteadOf(Legs.Gallop), mule.Clips.InsteadOf(Legs.CanterOff)));
        // The gallop on its other lead is gone with it.
        Assert.Equal(Legs.Canter, mule.Clips.InsteadOf(Legs.GallopOff));
        // Nothing is fast enough for a gait it doesn't have.
        Assert.Equal(double.PositiveInfinity, mule.Gaits.From(HorseGait.Gallop));
        Assert.Equal(HorseGait.Canter, mule.Gaits.GaitOf(mule.Gaits.Band(30, 0)));
    }

    // ------------------------------------------------------------------------------------------------------- what is wrong in it

    [Fact]
    public void ItNamesThePlaceOfWhatIsWrong()
    {
        var horse = Text("horse");
        Assert.Contains("horse.handling.settle is missing", WhyNot("horse", horse.Replace("\"settle\"", "\"setle\"")));
        Assert.Contains("horse.gaits.trot.speed has to be a number", WhyNot("horse", horse.Replace("\"speed\": 4.6", "\"speed\": \"fast\"")));
        Assert.Contains("nothing reads horse.handling.jumps", WhyNot("horse", horse.Replace("\"settle\"", "\"jumps\": 2, \"settle\"")));
        Assert.Contains("can't be read", WhyNot("horse", horse + "}"));
        Assert.Contains("can't be read", WhyNot("horse", horse.Replace("\"settle\"", "\"stand\": 1, \"settle\"")));
        Assert.Contains("calls itself", WhyNot("horse", horse.Replace("\"key\": \"horse\"", "\"key\": \"mule\"")));
    }

    [Theory]
    [InlineData("""{"key": "mule", "like": "donkey"}""", "there is no mounts/donkey.json")]
    [InlineData("""{"key": "mule", "like": "mule"}""", "like itself")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": []}""", "coats is empty")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "gaits": {"gallop": false}}""", "instead of its gallop")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "gaits": {"gallop": false}, "missing": {"gallop": "gallop"}}""", "missing leads from gallop")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "missing": {"leap": "jump", "jump": "leap"}}""", "goes round in a circle")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "gifts": {"speed": [1.1, 1.2]}}""", "speed has to go from something up to 1")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "missing": {"leap": "fly"}}""", "missing.fly is no clip")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "missing": {"laep": "jump"}}""", "nothing reads mule.missing.laep")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "gaits": {"trot": {"from": 6.5}}}""", "doesn't go up")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"rate_ease": [0.1]}}""", "rate_ease has to have 5 numbers")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "water": {"floats": 1}}""", "doesn't go up from wet to afloat")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "mounting": {"outline": [[1, 1], [-1, 1], [-1, -1], [1, -1]]}}""", "clockwise")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "mounting": {"outline": [[-1, 1], [0, 0.2], [1, 1], [1, -1], [-1, -1]]}}""", "without a dent")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "mounting": {"down": {"clear": false}}}""", "clear has to be a number")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "skeleton": {"legs": []}}""", "legs has to have one to")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"footing": {"shares": [0, 1]}}}""", "shares has to be")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"footing": {"hollow_reach": 1.0}}}""", "hollow_reach has to be")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "fights": {"front": {"hits_at": 3}}}""", "after the clip's end")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "idles": [{"clip": "idle_dance"}]}""", "made.seconds has no such clip")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "rider": {"clips": "mule", "short": "m"}}""", "short has to be one digit")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "rider": {"clips": "mule"}}""", "both there or both empty")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "rider": {"without": ["saddle_dance"]}}""", "has saddle_dance")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "sounds": {"on_clips": {"steps": {"hoof-walk": "hop"}}}}""", "has to be one of")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"ground": {"snow": 0.2}}}""", "has to be from 0.3 to 1")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"ground": {"mud": 1.2}}}""", "has to be from 0.3 to 1")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"ground": {"in": 0}}}""", "has to be above zero")]
    public void AFileThatCannotBeRightIsRefused(string text, string why) => Assert.Contains(why, WhyNot("mule", text));

    // ------------------------------------------------------------------------------------------------------------------ in a game

    /// <summary>Two animals that share the name of a block or a pet are one animal in a save. Only the pegasus, which was a coat of the horse once, has pets that are called like a horse's.</summary>
    [Fact]
    public void EachAnimalHasNamesOfItsOwn()
    {
        var coats = Mounts.All.SelectMany(m => m.Coats).Select(coat => coat.Key).ToArray();
        foreach (var names in new Func<string, string>[] { HorseKinds.CreatureOf, WildKinds.CreatureOf, HorseKinds.DefinitionOf })
            Assert.Equal(2 * coats.Length, coats.Select(names).Concat(coats).Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(coats.Select(HorseKinds.CreatureOf).Intersect(coats.Select(WildKinds.CreatureOf)));
        Assert.Equal(["pegasus"], Mounts.All.GroupBy(m => m.Kinds.PetPrefix).SelectMany(like => like.Skip(1)).Select(m => m.Key));
    }

    [Theory]
    [InlineData("not even a table")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}], "handling": {"settle": "soon"}}""")]
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "bay"}]}""")]      // somebody else's coat
    [InlineData("""{"key": "mule", "like": "horse", "order": 1, "coats": [{"key": "dun", "model": "models/mule"}]}""")]      // somebody else's place: the first by name keeps it, and EveryFileIsRead fails long before a player sees it
    [InlineData("""{"key": "mule", "like": "horse", "order": 9, "coats": [{"key": "dun"}]}""")]      // nothing to be drawn with
    public void ABrokenAnimalIsLeftOutAndTheOthersStay(string text)
    {
        var all = Mounts.All;
        using (Mounts.With("mule", text))
        {
            Assert.Contains("mule", Assert.Single(Mounts.Faults));
            Assert.Equal(all.Select(m => m.Key), Mounts.All.Select(m => m.Key));
            Assert.Equal("horse", Mounts.Of("bay").Key);
            Assert.Null(Mounts.Find("mule"));
        }
        Assert.Same(all, Mounts.All);
    }

    /// <summary>An animal's file is laid over the horse's, and tables join: without a word about them it would live in all of the horse's lands as well.</summary>
    [Theory]
    [InlineData("leopard", "ColdHeights")]
    [InlineData("fox", "Wetland ColdHeights")]
    [InlineData("scorpion", "Desert")]
    [InlineData("croc", "TallTrees")]
    [InlineData("turtle", "Wetland")]
    public void EachAnimalLivesInItsOwnLandsOnly(string key, string lands) =>
        Assert.Equal(lands.Split(' ').Order(StringComparer.Ordinal), Enum.GetValues<Biome>().Where(biome => Mounts.Find(key)!.Wild!.Likes(biome) > 0).Select(biome => biome.ToString()).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("""{"clips":{"turn":4.8},"before_lie":[{"clip":"turn","loops":[1,2147483647]}]}""", "loops")]
    [InlineData("""{"clips":{"turn":4800},"before_lie":[{"clip":"turn","no_cut":true}]}""", "no_cut")]
    [InlineData("""{"clips":{"turn":1},"before_lie_down":"turn"}""", "before_lie_down")]
    [InlineData("""{"clips":{"turn":1},"wired":["turn","turn"]}""", "wired")]
    [InlineData("""{"clips":{"turn":1},"aliases":{"turn":""},"wired":["turn"]}""", "turn")]
    [InlineData("""{"clips":{"":1},"before_lie":[{"clip":""}]}""", "clips")]
    public void UnusableHomeDataFailsAtTheNamedSettingBeforeAPlayerCalls(string home, string field)
    {
        var file = MountPart.File("sample", _ => "{\"key\":\"sample\",\"parts\":{\"home\":" + home + "}}");
        var error = Assert.Throws<MountFileException>(() => new HomeSpecs(file["parts"]["home"]));
        Assert.Contains("sample.parts.home", error.Message);
        Assert.Contains(field, error.Message);
    }

    [Fact]
    public void YardStatesUseTheMeasuredTimingsDistancesAndArmorRules()
    {
        foreach (var mount in Mounts.All)
        {
            Assert.NotNull(mount.Yard);
            Assert.NotEmpty(mount.Yard!.Tags);
            Assert.NotEmpty(mount.Yard.Clips);
            Assert.Null(mount.Yard.WiredClipId("missing_clip"));
            foreach (var clip in mount.Yard.Clips.Keys)
            {
                Assert.Equal(Kiln.PlayerAnimStates.IdOf(Kiln.BlockIds.Derive(SaddlePolicy.ModId, "state", clip)), mount.Yard.WiredClipId(clip));
            }
        }

        var horse = Mounts.Find("horse")!;
        var pegasus = Mounts.Find("pegasus")!;
        var fox = Mounts.Find("fox")!;
        var leopard = Mounts.Find("leopard")!;

        // Horse has roll (9.67 s) + yard_shake (2.8 s); pegasus inherits yard data WITHOUT roll.
        Assert.Equal(9.67, horse.Yard!.DurationOf("roll"), 2);
        Assert.Equal(2.8, horse.Yard.DurationOf("yard_shake"), 2);
        Assert.False(pegasus.Yard!.HasClip("roll"));
        Assert.Equal(2.8, pegasus.Yard.DurationOf("yard_shake"), 2);
        Assert.Equal(4.92, horse.Yard.Meetings.Single(m => m.Kind == "greet").Ahead, 2);
        Assert.Equal(-0.94, horse.Yard.Meetings.Single(m => m.Kind == "groom").Side, 2);
        Assert.Equal(2.35, horse.Yard.Meetings.Single(m => m.Kind == "groom").Ahead, 2);
        Assert.Equal(["l3", "t1", "t6"], horse.Yard.Meetings.Single(m => m.Kind == "greet").ExcludeArmor);

        // Fox & leopard exact handover distances and armor rules.
        Assert.Equal(4.38, fox.Yard!.Meetings.Single(m => m.Kind == "greet" && m.WithTags.Contains("spotted")).Ahead, 2);
        Assert.Equal(4.48, fox.Yard.Meetings.Single(m => m.Kind == "greet" && m.WithTags.Contains("brush")).Ahead, 2);
        Assert.Equal(4.28, leopard.Yard!.Meetings.Single(m => m.Kind == "greet" && m.WithTags.Contains("spotted")).Ahead, 2);
        var foxPlay = fox.Yard.Meetings.Single(m => m.Kind == "play" && m.WithTags.Contains("spotted"));
        Assert.Equal((5.0, 0.4, "play_bow", "play_swat"), (foxPlay.Ahead, foxPlay.SecondDelay, foxPlay.Clip, foxPlay.PartnerClip));
        Assert.True(fox.Yard.Meetings.Single(m => m.Kind == "greet" && m.WithTags.Contains("spotted")).BareOnly);
        Assert.True(leopard.Yard.Solo.Single(s => s.Clip == "roll").BareOnly);

        // Dragon roost visit distances (ART-HANDOVER.md "Yard" > "Dragon"), interpolation, min dragon size, armor, and clip timings.
        Assert.Equal("greet", horse.Yard.NestGreetClip);
        Assert.Equal("greet", pegasus.Yard.NestGreetClip);
        Assert.Equal("greet", fox.Yard.NestGreetClip);
        Assert.Equal("greet", leopard.Yard.NestGreetClip);
        Assert.Equal(1.2, horse.Yard.NestGreetDelay, 2);
        Assert.Equal(1.2, fox.Yard.NestGreetDelay, 2);
        Assert.Equal(1.2, leopard.Yard.NestGreetDelay, 2);

        Assert.Equal(5.90, horse.Yard.NestGreetDistanceAt(0.6), 2);
        Assert.Equal(7.66, horse.Yard.NestGreetDistanceAt(0.8), 2);
        Assert.Equal(8.455, horse.Yard.NestGreetDistanceAt(0.9), 3);
        Assert.Equal(9.25, horse.Yard.NestGreetDistanceAt(1.0), 2);
        Assert.Equal(10.68, horse.Yard.NestGreetDistanceAt(1.2), 2);
        Assert.Equal(9.25, pegasus.Yard.NestGreetDistanceAt(1.0), 2);

        Assert.Equal(6.39, fox.Yard.NestGreetDistanceAt(0.6), 2);
        Assert.Equal(7.96, fox.Yard.NestGreetDistanceAt(0.8), 2);
        Assert.Equal(9.39, fox.Yard.NestGreetDistanceAt(1.0), 2);
        Assert.Equal(10.66, fox.Yard.NestGreetDistanceAt(1.2), 2);

        Assert.Equal(6.41, leopard.Yard.NestGreetDistanceAt(0.6), 2);
        Assert.Equal(7.87, leopard.Yard.NestGreetDistanceAt(0.8), 2);
        Assert.Equal(9.23, leopard.Yard.NestGreetDistanceAt(1.0), 2);
        Assert.Equal(10.42, leopard.Yard.NestGreetDistanceAt(1.2), 2);

        // No horse and no pegasus for a dragon under 70%; fox greets bare only; horse/pegasus exclude l3/t1/t6; leopard keeps armor.
        Assert.False(horse.Yard.CanGreetRoostAt(0.69, null));
        Assert.True(horse.Yard.CanGreetRoostAt(0.70, null));
        Assert.False(horse.Yard.CanGreetRoostAt(1.0, "l3"));
        Assert.True(horse.Yard.CanGreetRoostAt(1.0, "l1"));
        Assert.False(pegasus.Yard.CanGreetRoostAt(0.69, null));
        Assert.True(pegasus.Yard.CanGreetRoostAt(0.70, null));
        Assert.True(fox.Yard.CanGreetRoostAt(0.60, null));
        Assert.False(fox.Yard.CanGreetRoostAt(1.0, "l1"));
        Assert.True(leopard.Yard.CanGreetRoostAt(0.60, "l1"));
        Assert.True(leopard.Yard.CanGreetRoostAt(0.60, "t1"));
        var croc = Mounts.Find("croc")!.Yard!;
        var turtle = Mounts.Find("turtle")!.Yard!;
        var scorpion = Mounts.Find("scorpion")!.Yard!;
        Assert.True(croc.CanGreetRoostAt(0.6, "t1"));
        Assert.True(turtle.CanGreetRoostAt(0.6, "t1"));
        Assert.Equal(10.49, croc.NestGreetDistanceAt(1));
        Assert.Equal(9.41, turtle.NestGreetDistanceAt(1));
        Assert.Equal(6.90, croc.Meetings.Single(m => m.WithTags.Contains("longjaw")).Ahead);
        Assert.Equal(5.66, turtle.Meetings.Single(m => m.WithTags.Contains("shelled")).Ahead);
        var mixed = turtle.Meetings.Single(m => m.WithTags.Contains("longjaw"));
        Assert.Equal((6.32, 0.60), (mixed.Ahead, mixed.SecondDelay));
        Assert.False(scorpion.CanGreetRoost);
        Assert.Equal(8, scorpion.Meetings.Single(m => m.WithTags.Contains("stinger")).Ahead);
        Assert.Equal(7.2, scorpion.DurationOf("clean"));

        // Dragon yard clips & snout table match ART-HANDOVER.md / yard-legs exact lengths.
        Assert.Equal(7.6, DragonHome.YardDurationOf("sniff_low"), 3);
        Assert.Equal(13.108, DragonHome.YardDurationOf("stretch"), 3);
        Assert.Equal(7.4, DragonHome.YardDurationOf("scratch"), 3);
        Assert.Equal(["scratch", "sniff_low", "stretch"], DragonHome.YardWired.Order(StringComparer.Ordinal));
        foreach (var clip in DragonHome.YardWired)
            Assert.Equal(clip, DragonHome.ResolveClip(clip, HomePosture.Standing).Name);
        Assert.Equal(4.03, DragonHome.SnoutAhead(0.6), 2);
        Assert.Equal(5.38, DragonHome.SnoutAhead(0.8), 2);
        Assert.Equal(6.72, DragonHome.SnoutAhead(1.0), 2);
        Assert.Equal(8.07, DragonHome.SnoutAhead(1.2), 2);
    }

    [Theory]
    [InlineData("""{"clips":{"greet":0}}""", "greet")]
    [InlineData("""{"clips":{"greet":4},"wired":["missing"]}""", "wired")]
    [InlineData("""{"clips":{"greet":4},"solo":[{"clip":"nope"}]}""", "clip")]
    [InlineData("""{"clips":{"greet":4},"meetings":[{"kind":"greet","with":["hoof"],"clip":"greet","exclude_armor":["badarmor"]}]}""", "exclude_armor")]
    [InlineData("""{"clips":{"greet":4},"nest_greet_distances":[[1.0,9.0],[0.8,7.0]]}""", "nest_greet_distances")]
    public void UnusableYardDataFailsAtTheNamedSetting(string yard, string field)
    {
        var file = MountPart.File("sample", _ => "{\"key\":\"sample\",\"parts\":{\"yard\":" + yard + "}}");
        var error = Assert.Throws<MountFileException>(() => new YardSpecs(file["parts"]["yard"]));
        Assert.Contains("sample.parts.yard", error.Message);
        Assert.Contains(field, error.Message);
    }
}
