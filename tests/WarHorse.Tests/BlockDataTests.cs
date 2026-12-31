// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The numbers and names that live in a block file and in the code: both must say the same.</summary>
public sealed class BlockDataTests
{
    private static Blow Rear => Mounts.Default.Fights.Front!;
    private static Blow Kick => Mounts.Default.Fights.Behind!;
    private static Trample Trample => Mounts.Default.Fights.Trample!;

    private static Gaits Gaits => Mounts.Default.Gaits;

    private static JsonObject File(params string[] path) => (JsonObject)JsonNode.Parse(
        System.IO.File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])),
        documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;

    /// <summary>The first animal's, in all its coats, and of the pegasus that is made of it.</summary>
    internal static JsonObject Creatures => (JsonObject)File("blocks", "creatures.json")["creatures"]!;

    /// <summary>Those of every animal: each that came later has a file of its own, which art/kit/blocks.py writes.</summary>
    internal static IReadOnlyDictionary<string, JsonObject> Everyones => Mounts.All.Select(mount => $"{mount.Key}.creatures.json")
        .Where(file => System.IO.File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", file))).Select(file => (JsonObject)File("blocks", file)["creatures"]!)
        .Prepend(Creatures).SelectMany(file => file).ToDictionary(one => one.Key, one => (JsonObject)one.Value!);

    [Fact]
    public void EveryLiveryHasACreatureThatDiffersOnlyInItsLook()
    {
        Assert.Equal(Liveries.All.Select(l => HorseKinds.CreatureOf(l.Key)).Order(), Everyones.Keys.Order());
        var bodies = new HashSet<string>();
        string? shape = null, unshod = null;
        foreach (var (name, block) in Creatures)
        {
            var copy = (JsonObject)block!.DeepClone();
            var tune = (JsonObject)copy["ai"]!["tune"]!;
            if (tune["ModelResource.model"] is { } model) Assert.True(bodies.Add(model.ToString()), $"{name} wears another horse's body");
            tune.Remove("ModelResource.model");
            if (name == HorseKinds.CreatureOf("pegasus")) // it has wings, so its skeleton and its clips are others; how it lives and moves is not
            {
                Assert.Equal(("pegasus-body", "pegasus-moves"), ((string)copy["body"]!, (string)copy["animation"]!));
                Assert.True(bodies.Add("pegasus-body"));
                (copy["body"], copy["animation"]) = ("warhorse-body", "warhorse-moves");
                // It can fly, or not yet (art/pegasus/flies.py): then it starts on the ground, and no hit throws it out of the sky.
                if (copy["ai"]!["flight"] is JsonObject flight) Assert.Equal("""{"startsFlying":false,"fallsWhenHit":false}""", flight.ToJsonString());
                ((JsonObject)copy["ai"]!).Remove("flight");
            }
            foreach (var own in (string[])["comment", "name", "$comment"]) copy.Remove(own);
            if (name != HorseKinds.CreatureOf("pegasus")) Assert.Equal(shape ??= copy.ToJsonString(), copy.ToJsonString());
            // How the hooves find the ground: that the pegasus has not (LegsTests, and the test of the slope below).
            foreach (var feet in tune.Select(t => t.Key).Where(k => k.StartsWith("GenericFeetIK", StringComparison.Ordinal) || k.EndsWith("hasPostProcessGraph", StringComparison.Ordinal) || k.EndsWith("LongitudinalFactor", StringComparison.Ordinal)).ToArray()) tune.Remove(feet);
            Assert.Equal(unshod ??= copy.ToJsonString(), copy.ToJsonString());
        }
        Assert.True(bodies.Count >= Creatures.Count - 1);
    }

    /// <summary>The wild ones of every animal: the horses' stand in a file of their own, another animal's beside its own (art/kit/blocks.py).</summary>
    private static JsonObject WildOnes => new(Directory.GetFiles(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks"), "*wild.json")
        .SelectMany(file => (JsonObject)File("blocks", Path.GetFileName(file))["creatures"]!).Select(c => KeyValuePair.Create(c.Key, c.Value?.DeepClone())));

    /// <summary>The wild ones are the same horses: only what they are to others differs.</summary>
    [Fact]
    public void EveryLiveryHasAWildHorseWithTheSameBody()
    {
        var wild = WildOnes;
        Assert.Equal(Liveries.OfHerds.Select(l => WildKinds.CreatureOf(l.Key)).Order(), wild.Select(c => c.Key).Order());
        foreach (var livery in Liveries.OfHerds)
        {
            var (own, other) = ((JsonObject)Everyones[HorseKinds.CreatureOf(livery.Key)]!.DeepClone(), (JsonObject)wild[WildKinds.CreatureOf(livery.Key)]!.DeepClone());
            var (ai, wildAi) = ((JsonObject)own["ai"]!, (JsonObject)other["ai"]!);
            Assert.Equal("Wildlife", (string)wildAi["faction"]!);
            // Nothing goes for them of its own, and they have no blow.
            Assert.Equal(0, (double)wildAi["threat"]!);
            Assert.False(other.ContainsKey("behaviour"));
            Assert.Equal(44, (double)wildAi["sight"]!);
            if (own.ContainsKey("behaviour")) ai["sight"] = 44;
            // One that leaps at somebody is carried through the air by us.
            if (Mounts.Of(livery.Key).Wild is { Plays.Leaps: true })
            {
                Assert.Equal("""{"startsFlying":false,"fallsWhenHit":false}""", wildAi["flight"]!.ToJsonString());
                wildAi.Remove("flight");
            }
            foreach (var one in (string[])["faction", "threat", "relations"])
            {
                ai.Remove(one);
                wildAi.Remove(one);
            }
            // Nothing of a tamed one's tack is heard on them: the same moves, without its sounds (AnimationFilesTests).
            if ((string)other["animation"]! is { } graph && graph.EndsWith("-bare", StringComparison.Ordinal)) other["animation"] = graph.Replace("-bare", "-moves", StringComparison.Ordinal);
            // And what they are drawn with: HorseModelsTests.
            foreach (var one in new[] { ai, wildAi }) ((JsonObject)one["tune"]!).Remove("ModelResource.model");
            foreach (var one in (string[])["comment", "$comment", "name", "behaviour"])
            {
                own.Remove(one);
                other.Remove(one);
            }
            Assert.True(JsonNode.DeepEquals(own, other), $"{livery.Key} differs in more than that");
        }
    }

    [Fact]
    public void AHorseWithNobodyOnItLeavesTheWalkBeforeItMovesAtARun()
    {
        foreach (var (name, block) in Creatures)
        {
            var tune = (JsonObject)block!["ai"]!["tune"]!;
            double Number(string key) => double.Parse((string)tune[key]!, System.Globalization.CultureInfo.InvariantCulture);
            // From these speeds on the game itself plays "run" and "sprint"; only under a rider does Kiln choose the gait.
            var (run, sprint) = (Number("ClientLocomotion.runSpeed"), Number("ClientLocomotion.sprintSpeed"));
            Assert.True(run > Number("Movement.dataStorage[3]") && run < Gaits.Until(HorseGait.Canter), $"{name} runs from {run} m/s");
            Assert.True(sprint > Number("Movement.dataStorage[4]") && sprint <= Gaits.From(HorseGait.Gallop), $"{name} sprints from {sprint} m/s");
        }
    }

    /// <summary>The game puts a body under water when that is deeper than this over its feet and it falls in hard, or sinks far enough; there it loses its breath, and
    /// only a player swims up again. No water is so deep: a horse floats, whatever way it got in.</summary>
    [Fact]
    public void NoHorseGoesUnderWater()
    {
        foreach (var (name, block) in Everyones)
            Assert.True(double.Parse((string)block["ai"]!["tune"]!["Locomotion.waterConfig.minDiveWaterDepth"]!, System.Globalization.CultureInfo.InvariantCulture) >= 1000, name);
    }

    [Fact]
    public void TheHorseGoesAlongASlopeAndTheCreatureItIsMadeFromDoesNot()
    {
        // The patch only adds the components: with a share of its own in it, every wild Vukah would tilt.
        var patch = Assert.Single((JsonObject)File("blocks", "slopes.json")["resourcePatches"]!).Value!;
        Assert.Equal(["addComponents", "format", "resource", "type"], ((JsonObject)patch).Select(p => p.Key).Order());
        Assert.Equal(["SlopeAlignment", "GenericFeetIKComponent"], ((JsonArray)patch["addComponents"]!).Select(c => (string)c!));
        foreach (var (name, block) in Creatures)
        {
            Assert.True((string)block!["ai"]!["like"]! == "vukah", $"{name} is made from another creature than the one the patch is for");
            var tune = (JsonObject)block["ai"]!["tune"]!;
            Assert.Equal("true", (string)tune["SlopeAlignment.isEnabled"]!);
            // Kiln writes the solver and post-process components from the animation block.
            var anim = (string)block["animation"]!;
            Assert.DoesNotContain(tune, field => field.Key.Contains("GenericFeetIK", StringComparison.Ordinal) || field.Key.Contains("hasPostProcessGraph", StringComparison.Ordinal));
            var mount = anim == "pegasus-moves" ? Mounts.Find("pegasus")! : Mounts.Default;
            foreach (var way in (string[])["Longitudinal", "Lateral"])
            {
                var share = double.Parse((string)tune[$"SlopeAlignment.default{way}Factor"]!, System.Globalization.CultureInfo.InvariantCulture);
                // A player's screen reckons back from the mount's tilt to the slope.
                Assert.Equal(way == "Longitudinal" ? mount.Footing.ServerAlong : mount.Footing.Across, share, 6);
                Assert.Equal((string)tune[$"SlopeAlignment.default{way}Factor"]!, (string)tune[$"SlopeAlignment.current{way}Factor"]!);
            }
        }
    }

    /// <summary>A player's screen reckons back from the lean the server sends to the slope across: every animal's own share has to stand in all its creatures, the wild ones too.</summary>
    [Fact]
    public void EveryAnimalsShareOfASlopeAcrossIsTheOneItsCreaturesHave()
    {
        var read = 0;
        foreach (var mount in Mounts.All)
            foreach (var name in (string[])[$"{mount.Key}.creatures.json", $"{mount.Key}.wild.json"])
            {
                if (!System.IO.File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", name))) continue;
                foreach (var (creature, block) in (JsonObject)File("blocks", name)["creatures"]!)
                    foreach (var when in (string[])["default", "current"])
                    {
                        if (block!["ai"]?["tune"]?[$"SlopeAlignment.{when}LateralFactor"] is not { } share) continue;
                        Assert.True(Math.Abs(mount.Footing.Across - double.Parse((string)share!, System.Globalization.CultureInfo.InvariantCulture)) < 1e-6, $"{creature} in blocks/{name}: {share}, its mount leans by {mount.Footing.Across}");
                        read++;
                    }
            }
        Assert.True(read >= 10, $"only {read} found");
    }

    /// <summary>The smoke of the breath was far too thick. It is in the game's own jet: its puffs are made thinner and its fog is taken out, each as an entry of its own, for this player's eyes only, and
    /// never thicker, whatever a game update puts in these places.</summary>
    [Theory]
    [InlineData("dragon-jet-smoke", "particles[25].maxCount: 64", "gpuResourceData[8447]: 61", "gpuResourceData[8451]: 61")]
    // The ball of fog round her mouth: how dense. The body along the jet: how much it hides, and its colour.
    [InlineData("dragon-jet-fog", "gpuResourceData[2464]: 0", "gpuResourceData[2465]: 0", "gpuResourceData[2466]: 0", "gpuResourceData[2467]: 0", "gpuResourceData[13766]: 0", "gpuResourceData[13767]: 0",
        "gpuResourceData[13772]: 0", "gpuResourceData[13773]: 0", "gpuResourceData[13774]: 0")]
    public void TheSmokeInTheGamesOwnJetIsOnlyEverMadeThinner(string name, params string[] numbers)
    {
        var patches = (JsonObject)File("blocks", "dragon-jet.json")["resourcePatches"]!;
        Assert.Equal(["dragon-jet-fog", "dragon-jet-smoke"], patches.Select(p => p.Key).Order());
        var patch = (JsonObject)patches[name]!;
        Assert.Equal(["format", "personal", "resource", "set", "type"], patch.Select(p => p.Key).Order());
        Assert.True((bool)patch["personal"]!);
        Assert.Equal(DragonKinds.Fire, Kiln.VfxId.Of(new Guid((string)patch["resource"]!)));
        Assert.Equal("keen::VfxResource", (string)patch["type"]!);
        Assert.Equal(numbers, ((JsonObject)patch["set"]!).Select(p => $"{p.Key}: {(int)Assert.Single((JsonObject)p.Value!, v => v.Key == "max").Value!}"));
    }

    /// <summary>A mod can't paint the ground with an effect of its own: two of the game's that nothing uses get another picture, for this player's eyes only, and the seconds in which it fades.</summary>
    [Theory]
    [InlineData("dragon-burnt-ground", "2940b593-3dfe-4865-83ca-6b115a77c7e2", "c58eace6-e9bd-4b70-bfeb-86f3fd6fe525", 15f)]
    [InlineData("dragon-burnt-cracks", "1a87c550-eb3a-4ba6-b2e6-387792b69a52", "a250f1f4-f984-450f-8e27-7d1d7c989521", 8f)]
    public void BurntGroundIsTwoOfTheGamesOwnEffectsWithAnotherPictureThatFadesSlowly(string name, string effect, string picture, float fades)
    {
        var patches = (JsonObject)File("blocks", "dragon-burnt.json")["resourcePatches"]!;
        Assert.Equal(["dragon-burnt-cracks", "dragon-burnt-ground"], patches.Select(p => p.Key).Order());
        var patch = (JsonObject)patches[name]!;
        Assert.True((bool)patch["personal"]!);
        Assert.Equal("keen::VfxResource", (string)patch["type"]!);
        Assert.Equal(effect, (string)patch["resource"]!);
        Assert.Equal(name == "dragon-burnt-ground" ? DragonKinds.BurntGround : DragonKinds.BurntCracks, Kiln.VfxId.Of(new Guid(effect)));
        var set = (JsonObject)patch["set"]!;
        Assert.Equal(picture, (string)set["decals[0].decal"]!);
        Assert.Equal(fades, BitConverter.ToSingle([.. Enumerable.Range(208, 4).Select(i => (byte)(int)set[$"gpuResourceData[{i}]"]!)]));
        // The game takes an effect away so many seconds after its end, whatever is left of it.
        Assert.True((int)set["killTimeInSeconds"]! > fades);
        Assert.True((float)set["cullingDistanceMin"]! >= BurntSeen.Far && (float)set["cullingDistanceMax"]! > BurntSeen.StaysTo);
        Assert.Equal(8, set.Count);
    }

    /// <summary>What the bytes in blocks/dragon-jet.json make of the game's numbers.</summary>
    [Fact]
    public void TheBytesOfTheJetsSmokeAreTheNumbersItsCommentSays()
    {
        static float Capped(float was, params byte[] most) => BitConverter.ToSingle([.. BitConverter.GetBytes(was).Zip(most, Math.Min)]);
        Assert.Equal(0.03125f, Capped(0.5f, 255, 255, 255, 61));
        Assert.Equal(0, Capped(0.1f, 0, 0, 0, 0));
        Assert.Equal(0, Capped(1, 255, 255, 0, 0));
        // An eighth of the fog, should a little of it be wanted back.
        Assert.Equal(0.1f / 8, Capped(0.1f, 0, 0, 76, 60), 0.0001f);
        Assert.Equal(1f / 8, Capped(1, 255, 255, 0, 62));
        Assert.Equal(1.0 / 8, Math.Pow((99 / 255.0 + 0.055) / 1.055, 2.4), 0.002);
    }

    /// <summary>A rider's place is one on the horse, and the game turns it with the horse's whole body: however that is tilted, they sit in the saddle.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(25, 0)]
    [InlineData(-30, 8)]
    public void OnASlopeTheRiderSitsInTheSaddleAndTheWaysBeginAndEndThere(float nose, float side)
    {
        const float degree = MathF.PI / 180;
        var horse = new EntityTransform(new WorldPosition(10, 5, -3), System.Numerics.Quaternion.CreateFromYawPitchRoll(40 * degree, nose * degree, side * degree), System.Numerics.Vector3.One);
        Assert.Equal(40, horse.YawDegrees, 2);
        // The horse's own axes and back: nothing is lost, so what is planned beside a tilted horse is beside it.
        var saddle = SaddlePolicy.SaddleOffset.Position;
        var there = SaddleRoom.InWorld(horse, saddle);
        Assert.True((SaddleRoom.OnHorse(horse, there) - saddle).Length() < 0.001f);
        // The lean into a turn is about the horse's own length, on top of the slope.
        var leans = Mounts.Default.Lean.Of(SaddlePolicy.SaddleOffset, 1, 12);
        Assert.Equal(leans.Position.Z, saddle.Z, 4);
        Assert.True(RiderLeans.InTheSaddle(leans, Mounts.Default));
    }

    [Fact]
    public void EveryLiveryHasAPetOfItsCreatureAndBack()
    {
        foreach (var livery in Liveries.All)
        {
            var kind = HorseKinds.Definition(livery.Key, new HorseRules());
            Assert.Equal(livery.Key, HorseKinds.LiveryOf(kind.Id));
            Assert.Equal($"{HorseKinds.ModId}:{HorseKinds.CreatureOf(livery.Key)}", kind.Creature);
            Assert.True(Everyones.ContainsKey(HorseKinds.CreatureOf(livery.Key)));
            Assert.Equal(PetPvpMode.Off, kind.Targets.Pvp);
            // The block says the same, and calls its creature by the name it has in blocks/.
            var block = HorseKinds.Block(livery.Key, new HorseRules());
            Assert.Equal((HorseKinds.CreatureOf(livery.Key), null), (block.Creature.Name, block.Creature.Inline));
            Assert.Equal(HorseKinds.TakesOver(livery.Key).Select(wild => $"{HorseKinds.ModId}:{wild}"), kind.AlsoTakes);
            Assert.Equal(HorseKinds.TakesOver(livery.Key), block.AlsoTakes.Select(wild => wild.Name));
            Assert.Equal((kind.Name, kind.Level, kind.Movement, kind.Targets, kind.Downed, kind.Limits, kind.Hud),
                (block.Name, block.Level, block.Movement, block.Targets, block.Downed, block.Limits, block.Hud));
            Assert.Equal((kind.Revive.ChannelDuration, kind.Revive.RangeMeters, kind.Revive.HealthFraction, kind.Revive.MaxOwnerDisplacement),
                (block.Revive.ChannelDuration, block.Revive.RangeMeters, block.Revive.HealthFraction, block.Revive.MaxOwnerDisplacement));
        }
        // A livery an update took away is still a horse of ours.
        Assert.Equal(Liveries.Default, HorseKinds.LiveryOf("kiln-warhorse:horse-zebra"));
        Assert.Null(HorseKinds.LiveryOf("other-mod:horse-bay"));
    }

    /// <summary>Kiln has to know the wild horse before the pet that takes over its body. It does as long as our pets are made by the code
    /// (HorseKinds.Define), which names the creature blocks, and not by a file: Kiln defines what such a block names before the block.</summary>
    [Fact]
    public void AHorseTakesOverTheWildOneOfItsOwnCoatAndTheOneWithWingsNone()
    {
        var wild = WildOnes;
        foreach (var livery in Liveries.All)
        {
            var takes = HorseKinds.TakesOver(livery.Key);
            if (!livery.InHerds) Assert.Empty(takes);
            else Assert.Contains(Assert.Single(takes), wild);
        }
        Assert.Equal(wild.Select(w => w.Key).Order(), Liveries.All.SelectMany(l => HorseKinds.TakesOver(l.Key)).Order());
        foreach (var file in Directory.GetFiles(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks"), "*.json"))
            Assert.False(File("blocks", Path.GetFileName(file)).ContainsKey("pets"), $"{file} defines pets");
    }

    /// <summary>Kiln.Pets lets a horse walk only with a clearance measured on the running game's build for exactly this body.
    /// lab/clearance_lab.py measures it: after a game update, or a change of these sizes, measure again.</summary>
    [Fact]
    public void EveryHorsesWayThroughGapsWasMeasuredForTheBodyItHas()
    {
        var creatures = Everyones;
        var profiles = File("pets", "clearance.json")["profiles"]!.AsArray().Where(p => p!["creature"]!.ToString().StartsWith($"{HorseKinds.ModId}:", StringComparison.Ordinal)).ToArray();
        Assert.Equal(Liveries.All.Select(l => HorseKinds.CreatureOf(l.Key)).Order(), profiles.Select(p => p!["creature"]!.ToString().Replace($"{HorseKinds.ModId}:", "", StringComparison.Ordinal)).Order());
        Assert.Single(profiles.Select(p => (long)p!["game"]!).Distinct());
        foreach (var p in profiles)
        {
            var tune = creatures[p!["creature"]!.ToString().Split(':')[1]]!["ai"]!["tune"]!;
            double Tuned(string path) => double.Parse(tune[path]!.ToString(), System.Globalization.CultureInfo.InvariantCulture);
            double Measured(string key) => (double)p["body"]![key]!;
            Assert.Equal(
                (Tuned("PathWalker.horizontalRadius"), Tuned("PathWalker.height"), Tuned("MovementColliderConfig.width"), Tuned("MovementColliderConfig.height")),
                (Measured("walkerRadius"), Measured("walkerHeight"), Measured("colliderWidth"), Measured("colliderHeight")));
            Assert.Contains("control-w5-open", p["calibration"]!["passed"]!.AsArray().Select(x => x!.ToString()));
        }
        Assert.Contains("PreserveNewest", System.IO.File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "WarHorse.csproj")).Split("pets/**\" Copy")[1][..60], StringComparison.Ordinal);
    }

    /// <summary>Kiln.Pets looks for them in the folder of the mod whose pet it is, and that is this one for the animals of a pack as well. Without them it never walks:
    /// in the lab a called one stood 16 m away until somebody came for it.</summary>
    [Fact]
    public void TheAnimalsOfAPackFindTheirWayTheSame()
    {
        var here = File("pets", "clearance.json")["profiles"]!.AsArray();
        var packs = Directory.GetDirectories(Path.Combine(AssetAndProjectTests.RepoRoot, "packs")).Select(d => Path.Combine(d, "pets", "clearance.json")).Where(System.IO.File.Exists).ToArray();
        Assert.NotEmpty(packs);
        foreach (var row in packs.SelectMany(p => JsonNode.Parse(System.IO.File.ReadAllText(p))!["profiles"]!.AsArray()))
            Assert.True(JsonNode.DeepEquals(row, here.SingleOrDefault(p => p!["creature"]!.ToString() == row!["creature"]!.ToString())), row!["creature"]!.ToString());
    }

    /// <summary>Kiln.Pets tells it whom to fight, but the game's AI takes up only a foe it sees: not one behind it, with a twig between, or
    /// beyond its sight (at night a Vukah's is six tenths). The horse stood there while its owner was bitten to death.</summary>
    [Fact]
    public void AHorseKnowsOfEveryFoeItIsSentAt()
    {
        foreach (var (name, block) in Everyones)
        {
            if (block!["behaviour"] is null) continue; // Only a block attack turns the game's AI on.
            var ai = block["ai"]!;
            // The mount on one side of its owner, the foe on the other, by day and by night.
            Assert.True(ai["sight"]!.GetValue<double>() >= Balance.GuardRange + Balance.StrayRange, $"{name} sight < {Balance.GuardRange + Balance.StrayRange}");
            Assert.Equal(1, ai["nightSight"]?.GetValue<double>());
            Assert.Equal(180, ai["sightAngle"]!.GetValue<double>());
            Assert.Equal("false", ai["tune"]!["combatCommitmentSetup.checks.lineOfSight"]!.ToString());
            Assert.Equal("0", ai["tune"]!["combatCommitmentSetup.loss.outOfSight"]!.ToString());
        }
    }

    /// <summary>The game's AI keeps any distance between "prefered" less and more its variation. Where that went beyond the strike's reach the
    /// horse stood beside the foe for good, and never struck.</summary>
    [Fact]
    public void AHorseThatFightsAloneStandsWhereItsBlowReaches()
    {
        foreach (var (_, block) in Creatures)
        {
            var tune = block!["ai"]!["tune"]!;
            double Tuned(string name) => double.Parse(tune["combatSetup." + name]!.ToString(), System.Globalization.CultureInfo.InvariantCulture);
            var range = block["behaviour"]!["attacks"]![0]!["range"]!.GetValue<double>();
            Assert.True(Tuned("preferedDistance") + Tuned("preferedDistanceVariation") < range);
            Assert.True(Tuned("preferedDistanceEngaged") + Tuned("preferedDistanceEngagedVariation") < range);
        }
    }

    /// <summary>Kiln measures a blow's angle from the horse's chest bone to the foe's. A wolf that bites at the horse's breast has its own
    /// chest right below the horse's, or a little behind it.</summary>
    [Theory]
    [InlineData(0.9, 0)]
    [InlineData(1.0, 0)]
    [InlineData(1.0, 30)]
    [InlineData(1.4, 45)]
    [InlineData(2.8, 45)]
    public void ItsBlowHitsALowFoeRightInFrontOfIt(double metres, double degreesAside)
    {
        var away = OffTheHorsesNose(metres, degreesAside);
        foreach (var (_, block) in Creatures)
            Assert.True(away < block!["behaviour"]!["attacks"]![0]!["angle"]!.GetValue<double>() / 2, $"{away:F0} degrees off");
    }

    /// <summary>What stands behind the horse is the kick's.</summary>
    [Theory]
    [InlineData(1.5, 180)]
    [InlineData(2.0, 150)]
    [InlineData(2.8, 135)]
    public void ItsBlowLeavesWhatStandsBehindIt(double metres, double degreesAside)
    {
        var away = OffTheHorsesNose(metres, degreesAside);
        foreach (var (_, block) in Creatures)
            Assert.True(away > block!["behaviour"]!["attacks"]![0]!["angle"]!.GetValue<double>() / 2, $"{away:F0} degrees off");
    }

    /// <summary>The angle Kiln gets for a wolf that faces the horse, its middle this far from the horse's middle.</summary>
    private static double OffTheHorsesNose(double metres, double degreesAside)
    {
        const double ChestUp = 1.61, ChestAhead = 0.48;        // the joint "chest" of the clip "rear" when the blow lands, at 1.5 s
        const double FoesChestUp = 0.7, FoesChestAhead = 0.6;  // a wolf's, stretched out for a bite
        var (chest, aside) = (metres - FoesChestAhead, degreesAside * Math.PI / 180);
        var (side, ahead, down) = (chest * Math.Sin(aside), chest * Math.Cos(aside) - ChestAhead, ChestUp - FoesChestUp);
        return Math.Acos(ahead / Math.Sqrt(side * side + ahead * ahead + down * down)) * 180 / Math.PI;
    }

    [Fact]
    public void TheGaitsStartAndEndWhereTheAnimationDoes()
    {
        var gaits = (JsonArray)File("blocks", "animations.json")["animations"]!["warhorse-moves"]!["gaits"]!;
        var known = new Dictionary<string, (double, double)>
        {
            ["Walk"] = (Gaits.From(HorseGait.Walk), Gaits.Until(HorseGait.Walk)),
            ["trot"] = (Gaits.From(HorseGait.Trot), Gaits.Until(HorseGait.Trot)),
            ["Run"] = (Gaits.From(HorseGait.Canter), Gaits.Until(HorseGait.Canter)),
            ["Sprint"] = (Gaits.From(HorseGait.Gallop), Gaits.Until(HorseGait.Gallop)),
        };
        foreach (var gait in gaits)
            Assert.Equal(known[gait!["state"]!.ToString()], (gait["enterAt"]!.GetValue<double>(), gait["leaveBelow"]!.GetValue<double>()));
        Assert.True(gaits.Count >= 3);
    }

    [Fact]
    public void TheClipsCodeStartsAreStatesOfTheAnimation()
    {
        // Kiln's rule for a state's id (docs/kiln/modding/blocks.md): uuid5 of its name under the mod's animation namespace.
        var ns = new Guid("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77");
        foreach (var (name, state, seconds) in HorseClips.All)
        {
            Assert.Equal(Uuid5(ns, $"{HorseKinds.ModId}:state:{name}"), state);
            Assert.InRange(seconds, 0.1, 10);
        }
        foreach (var (name, state, seconds) in HorseClips.Timed)
        {
            Assert.Equal(Uuid5(ns, $"{HorseKinds.ModId}:state:{name}"), state);
            Assert.InRange(seconds, 0.1, 10);
        }
        foreach (var (name, state) in HorseClips.Ours.Values) Assert.Equal(Uuid5(ns, $"{HorseKinds.ModId}:state:{name}"), state);
        Assert.InRange(Rear.HitAt, 0, Rear.Lasts);
        Assert.InRange(Kick.HitAt, 0, Kick.Lasts);
        Assert.Equal(["rear", "kick"], [Rear.Sequence, Kick.Sequence]);
    }

    /// <summary>What the anim lane measured on its clips, beside what the code believes of them.</summary>
    [Fact]
    public void BlowsAndClipsLastAndLandAsTheAnimationSays()
    {
        Assert.SkipUnless(System.IO.File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "footfalls.json")), "models/footfalls.json comes with the anim lane");
        var clips = (JsonObject)File("models", "footfalls.json")["clips"]!;
        double Seconds(string clip) => clips[clip]!["seconds"]!.GetValue<double>();
        foreach (var blow in (Blow[])[Rear, Kick])
        {
            Assert.Equal(blow.Lasts, Seconds(blow.Sequence), 0.02);
            var hit = ((JsonArray)clips[blow.Sequence]!["moments"]!).Single(m => m!["kind"]!.ToString() == "hit")!;
            Assert.Equal(blow.HitAt, hit["at"]!.GetValue<double>(), 0.02);
            // x right, y up, z ahead. The hooves are well inside what the blow reaches.
            Assert.Equal(blow.Ahead, hit["pos"]![2]!.GetValue<double>(), 0.7);
        }
        foreach (var clip in (string[])[HorseClips.Rise, HorseClips.Look, HorseClips.Graze]) Assert.Equal(HorseClips.Seconds(clip), Seconds(clip), 0.02);
        foreach (var (clip, seconds) in ((string, double)[])[("land", Mounts.Default.Clips.LandSeconds), ("stop", Mounts.Default.Clips.StopSeconds), ("stop_short", Mounts.Default.Clips.StopShortSeconds)])
            Assert.Equal(seconds, Seconds(clip), 0.02);
        // It is left in the stride, as the off hind lands: there the gaits begin.
        foreach (var clip in (string[])["land_run", "land_run_slow", "land_run_fast"])
            Assert.Equal(Mounts.Default.Clips.LandRunningSeconds, ((JsonArray)clips[clip]!["rh"]!)[0]!["at"]!.GetValue<double>(), 0.01);
        Assert.Equal(0, HorseClips.Seconds(HorseClips.Winded) % Seconds(HorseClips.Winded), 0.02);

        var graph = File("blocks", "animations.json")["animations"]!["warhorse-moves"]!.ToJsonString();
        foreach (var name in Mounts.Default.Moves.Select(m => m.Sequence).Concat(HorseClips.Ours.Values.Select(s => s.Name))) Assert.Contains($"\"{name}\"", graph, StringComparison.Ordinal);
    }

    /// <summary>The numbers in the block are those of a horse of <see cref="Balance.BlockLevel"/>.</summary>
    [Fact]
    public void AHorseOnItsOwnHitsAsHardAndInTheSameMomentAsUnderARider()
    {
        foreach (var (name, block) in Creatures)
        {
            // The AI faces its foe: a kick here would hurt the one in front of the horse.
            var own = Assert.Single((JsonArray)block!["behaviour"]!["attacks"]!)!;
            Assert.Equal(Rear.Sequence, own["plays"]!.ToString());
            Assert.Equal(Rear.HitAt, own["hitAt"]!.GetValue<double>());
            Assert.Equal(Balance.AloneRearAgain, own["cooldown"]!.GetValue<double>());
            Assert.InRange(own["range"]!.GetValue<double>(), Rear.Ahead, Rear.Ahead + Rear.Radius);
            Assert.Equal(Balance.Damage(Rear, Balance.BlockLevel, 1), own["onHit"]![0]!["damage"]!["blunt"]!.GetValue<double>(), 1.0);
            Assert.True(Balance.BlockLevel == block["stats"]!["level"]!.GetValue<int>(), name);
        }
    }

    [Fact]
    public void TheTableInTheDocsShowsTheNumbersOfTheCode()
    {
        var rows = System.IO.File.ReadAllLines(Path.Combine(AssetAndProjectTests.RepoRoot, "docs", "BALANCE.md"))
            .Select(l => l.Split('|', StringSplitOptions.TrimEntries)).Where(c => c.Length == 10 && int.TryParse(c[1], out _)).ToList();
        Assert.Equal(5, rows.Count);
        foreach (var row in rows)
        {
            var level = int.Parse(row[1]);
            Assert.Equal($"{Balance.Damage(Rear, level, 1)}", row[4]);
            Assert.Equal($"{Balance.Damage(Kick, level, 1)}", row[5]);
            Assert.Equal($"{Balance.TrampleDamage(Mounts.Default, Gaits.Until(HorseGait.Canter), level, 1)} to {Balance.TrampleDamage(Mounts.Default, Trample.FullAt, level, 1)}", row[6]);
        }
    }

    [Fact]
    public void TheRidersPosesAreTheClipsOfTheirNames()
    {
        // art/make_rider_pose.py names a clip this way.
        var dns = new Guid("6ba7b810-9dad-11d1-80b4-00c04fd430c8");
        foreach (var (name, clip) in RiderPose.Clips) Assert.Equal(Uuid5(dns, $"{HorseKinds.ModId}:clip/rider_{name}"), new Guid(clip));
    }

    internal static Guid Uuid5(Guid ns, string name)
    {
        var hash = System.Security.Cryptography.SHA1.HashData([.. ns.ToByteArray(bigEndian: true), .. System.Text.Encoding.UTF8.GetBytes(name)]);
        hash[6] = (byte)(hash[6] & 0x0F | 0x50);
        hash[8] = (byte)(hash[8] & 0x3F | 0x80);
        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }
}
