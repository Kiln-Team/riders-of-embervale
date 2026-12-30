// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class StableBlocksTests
{
    private static JsonDocument StablesJson() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "stables.json")));

    [Fact]
    public void AllSixPiecesAreDefinedInBaseWithCraftableRecipesAndRealArt()
    {
        using var doc = StablesJson();
        var raw = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "stables.json"));
        // All stand-in vanilla looks have been replaced by our cooked models.
        Assert.DoesNotContain("Prop_Decoration_", raw, StringComparison.Ordinal);

        var props = doc.RootElement.GetProperty("props");
        var containers = doc.RootElement.GetProperty("containers");

        foreach (var spec in StableBlocks.All)
        {
            var section = spec.Kind == StablePieceKind.FeedTrough ? containers : props;
            Assert.True(section.TryGetProperty(spec.Block, out var block), $"missing block {spec.Block}");
            Assert.False(string.IsNullOrWhiteSpace(block.GetProperty("name").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(block.GetProperty("description").GetString()));

            var visual = block.GetProperty("visual");
            Assert.Equal(spec.Icon, visual.GetProperty("icon").GetString());
            var iconPath = Path.Combine(AssetAndProjectTests.RepoRoot, spec.Icon);
            Assert.True(File.Exists(iconPath), $"missing icon {spec.Icon}");

            var placement = block.GetProperty("placement");
            Assert.Equal("floor", placement.GetProperty("on").GetString());
            Assert.True(placement.GetProperty("inBase").GetBoolean());

            var recipe = block.GetProperty("recipe");
            var needs = recipe.GetProperty("needs");
            Assert.NotEmpty(needs.EnumerateObject());
            foreach (var item in needs.EnumerateObject())
                Assert.True(item.Value.GetInt32() > 0, $"{spec.Block} need {item.Name}");
        }

        // Feed Trough stays one container block for its whole life (no feed-trough-full container).
        Assert.False(containers.TryGetProperty("feed-trough-full", out _));
        var troughLook = props.GetProperty("feed-trough-look");
        Assert.False(troughLook.TryGetProperty("recipe", out _));
        Assert.Equal("767309f1-6b8c-5c7f-850d-87042c64cced", troughLook.GetProperty("visual").GetProperty("model").GetString());
        Assert.Equal("icons/stable/feed_trough.png", troughLook.GetProperty("visual").GetProperty("icon").GetString());
        AssertColliderBounds(troughLook, expectedBoxes: 1);

        var trough = containers.GetProperty(StableBlocks.FeedTrough);
        Assert.Equal(StableBlocks.FeedTroughSlots, trough.GetProperty("slots").GetInt32());
        Assert.False(trough.GetProperty("craftingStock").GetBoolean());
        Assert.False(trough.GetProperty("areaDeposit").GetBoolean());
        Assert.Equal("Feed Trough", trough.GetProperty("windowTitle").GetString());
        Assert.False(trough.GetProperty("lid").GetProperty("moves").GetBoolean());
        // Kiln 33.42 forbids colliders directly on ContainerBlock: it copies the box's parts from feed-trough-look and repeats its values (below).
        Assert.False(trough.TryGetProperty("collider", out _));
        Assert.False(trough.TryGetProperty("colliders", out _));
        Assert.Equal("feed-trough-look", trough.GetProperty("visual").GetProperty("like").GetString());
        Assert.Equal("icons/stable/feed_trough.png", trough.GetProperty("visual").GetProperty("icon").GetString());

        // Non-craftable filling prop: models/stable/feed_trough_fill with a tiny 4-5 cm box strictly inside the trough's floor.
        var troughFill = props.GetProperty(StableBlocks.FeedTroughFill);
        Assert.False(troughFill.TryGetProperty("recipe", out _));
        Assert.Equal("e5bd9586-3d4a-58db-81d9-9eaca643095a", troughFill.GetProperty("visual").GetProperty("model").GetString());
        AssertColliderBounds(troughFill, expectedBoxes: 1);
        var fillBox = troughFill.GetProperty("colliders")[0];
        var fc = fillBox.GetProperty("center");
        var fs = fillBox.GetProperty("size");
        Assert.InRange(fs[0].GetDouble(), 0.04, 0.05);
        Assert.InRange(fs[1].GetDouble(), 0.04, 0.05);
        Assert.InRange(fs[2].GetDouble(), 0.04, 0.05);
        Assert.True(fc[1].GetDouble() - fs[1].GetDouble() / 2 > 0.05 && fc[1].GetDouble() + fs[1].GetDouble() / 2 < 0.70);
        Assert.True(Math.Abs(fc[0].GetDouble()) + fs[0].GetDouble() / 2 < 1.0);
        Assert.True(Math.Abs(fc[2].GetDouble()) + fs[2].GetDouble() / 2 < 0.45);

        // All five prop pieces use their cooked model GUIDs, custom icons, and exact box counts from ART-HANDOVER.md.
        foreach (var (name, guid, icon, boxCount) in new[]
        {
            (StableBlocks.StrawBed, "ebff8763-9e9d-528c-8d09-c70222a2f29a", "icons/stable/straw-bed.png", 1),
            (StableBlocks.WideStrawBed, "70280450-33cd-55f5-b657-3d96751e3daa", "icons/stable/straw-bed-wide.png", 1),
            (StableBlocks.Stall, "18060962-ec22-560c-813a-4372b1d44221", "icons/stable/stall.png", 16),
            (StableBlocks.Roost, "667428f6-03ae-582a-b1be-a5cec83f80c2", DragonHome.RoostIcon, 12),
            (StableBlocks.WaterTrough, "613fbaa5-b800-5638-b5b3-d6aa032d31fe", "icons/stable/water-trough.png", 1),
        })
        {
            var piece = props.GetProperty(name);
            var visual = piece.GetProperty("visual");
            Assert.Equal(guid, visual.GetProperty("model").GetString());
            Assert.Equal(icon, visual.GetProperty("icon").GetString());
            AssertColliderBounds(piece, boxCount);
        }

        // Dragon Roost sets placement reach within Enshrouded's 7..31 m clamp so players can stand back and see the full ring.
        var roostReach = props.GetProperty(StableBlocks.Roost).GetProperty("tweak").GetProperty("equipment.maxDistance").GetDouble();
        Assert.InRange(roostReach, 16.0, 31.0);

        // If assets/assets.json is present in this checkout, verify all referenced stable model GUIDs are served.
        var assetsPath = Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "assets.json");
        if (File.Exists(assetsPath))
        {
            using var assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
            var guids = assets.RootElement.GetProperty("entries").EnumerateArray()
                .Where(e => e.TryGetProperty("guid", out _))
                .Select(e => e.GetProperty("guid").GetString()!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var expected in new[]
            {
                "ebff8763-9e9d-528c-8d09-c70222a2f29a",
                "70280450-33cd-55f5-b657-3d96751e3daa",
                "18060962-ec22-560c-813a-4372b1d44221",
                "667428f6-03ae-582a-b1be-a5cec83f80c2",
                "613fbaa5-b800-5638-b5b3-d6aa032d31fe",
                "767309f1-6b8c-5c7f-850d-87042c64cced",
                "e5bd9586-3d4a-58db-81d9-9eaca643095a",
            })
                Assert.Contains(expected, guids);
            Assert.DoesNotContain("1131b7b8-2886-5b1a-9d95-790e3fc2c282", guids);
        }
    }

    private static void AssertColliderBounds(JsonElement prop, int expectedBoxes)
    {
        var boxes = prop.GetProperty("colliders").EnumerateArray().ToArray();
        Assert.Equal(expectedBoxes, boxes.Length);
        Assert.InRange(boxes.Length, 1, 16); // Kiln PropCompiler.MaxColliders = 16
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;
        foreach (var box in boxes)
        {
            var c = box.GetProperty("center");
            var s = box.GetProperty("size");
            Assert.Equal(3, c.GetArrayLength());
            Assert.Equal(3, s.GetArrayLength());
            double cx = c[0].GetDouble(), cy = c[1].GetDouble(), cz = c[2].GetDouble();
            double sx = s[0].GetDouble(), sy = s[1].GetDouble(), sz = s[2].GetDouble();
            Assert.True(sx > 0 && sy > 0 && sz > 0);
            Assert.True(sx <= 32 && sy <= 32 && sz <= 32); // Kiln PropCompiler.MaxColliderSize = 32 m
            minX = Math.Min(minX, cx - sx / 2); maxX = Math.Max(maxX, cx + sx / 2);
            minY = Math.Min(minY, cy - sy / 2); maxY = Math.Max(maxY, cy + sy / 2);
            minZ = Math.Min(minZ, cz - sz / 2); maxZ = Math.Max(maxZ, cz + sz / 2);
        }
        Assert.True(maxX - minX <= 32 && maxY - minY <= 32 && maxZ - minZ <= 32);
    }

    [Fact]
    public void PieceLookupRoundTripsByBlockTemplateAndKind()
    {
        foreach (var spec in StableBlocks.All)
        {
            Assert.Equal(spec, StableBlocks.Of(spec.Kind));
            Assert.Equal(spec, StableBlocks.ByBlock(spec.Block));
            Assert.Equal(spec, StableBlocks.ByBlock(spec.Block.ToUpperInvariant()));
            Assert.Equal(spec, StableBlocks.ByTemplate(spec.Template));
            Assert.Equal(spec, StableBlocks.ByTemplate(spec.Template.ToUpperInvariant()));
        }
        // feed-trough-fill is in no piece list (never becomes a PlaceRecord), matched only by IsFeedTroughFillTemplate.
        Assert.Null(StableBlocks.ByBlock(StableBlocks.FeedTroughFill));
        Assert.Null(StableBlocks.ByTemplate(StableBlocks.FeedTroughFillTemplate));
        Assert.True(StableBlocks.IsFeedTroughFillTemplate(StableBlocks.FeedTroughFillTemplate));
        Assert.True(StableBlocks.IsFeedTroughFillTemplate(StableBlocks.FeedTroughFillTemplate.ToUpperInvariant()));
        Assert.False(StableBlocks.IsFeedTroughFillTemplate(StableBlocks.Of(StablePieceKind.FeedTrough).Template));
        Assert.Null(StableBlocks.ByBlock("unknown"));
        Assert.Null(StableBlocks.ByTemplate("other.mod.prop"));
    }

    [Fact]
    public void BedAndStallSizingSplitsNarrowAndWideMountsByMeasuredDimensions()
    {
        var narrow = Mounts.All.Where(m => !StableBlocks.IsWide(m)).Select(m => m.Key).Order().ToArray();
        var wide = Mounts.All.Where(StableBlocks.IsWide).Select(m => m.Key).Order().ToArray();
        Assert.Equal(["fox", "horse", "leopard", "pegasus"], narrow);
        Assert.Equal(["croc", "scorpion", "turtle"], wide);

        foreach (var mount in Mounts.All)
        {
            Assert.Equal(!StableBlocks.IsWide(mount), StableBlocks.Fits(StablePieceKind.StrawBed, mount));
            Assert.True(StableBlocks.Fits(StablePieceKind.WideStrawBed, mount));
            // Stall free interior is 3.6 x 4.8 m, 3.4 m under cross beams: wide/oversized mounts do not fit inside.
            var fitsStall = !StableBlocks.IsWide(mount) && mount.Headroom <= StableBlocks.StallInnerHeight + 1e-6;
            Assert.Equal(fitsStall, StableBlocks.Fits(StablePieceKind.Stall, mount));
            Assert.False(StableBlocks.Fits(StablePieceKind.Roost, mount));
            Assert.False(StableBlocks.Fits(StablePieceKind.FeedTrough, mount));
            Assert.False(StableBlocks.Fits(StablePieceKind.WaterTrough, mount));
        }

        Assert.True(StableBlocks.FitsRoost(StablePieceKind.Roost));
        Assert.False(StableBlocks.FitsRoost(StablePieceKind.Stall));
        Assert.True(StableBlocks.Of(StablePieceKind.Stall).HasOwnRoof);
        Assert.True(StableBlocks.Of(StablePieceKind.Roost).HasOwnRoof);
        Assert.False(StableBlocks.Of(StablePieceKind.StrawBed).HasOwnRoof);
        Assert.False(StableBlocks.Of(StablePieceKind.WideStrawBed).HasOwnRoof);
    }

    [Fact]
    public void StablesJsonLowersThroughKilnBlockCompilerWithZeroWarnings()
    {
        const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var asm = typeof(LayerBlock).Assembly;
        var blockJson = asm.GetType("Kiln.BlockJson", throwOnError: true)!;
        var strict = (JsonSerializerOptions)blockJson.GetProperty("SharedOptions", Hidden)!.GetValue(null)!;
        var modBlocksType = asm.GetType("Kiln.ModBlocks", throwOnError: true)!;
        var compilerType = asm.GetType("Kiln.Compiler", throwOnError: true)!;
        var lowerOpen = compilerType.GetMethod("Lower", Hidden)!;

        var mod = Activator.CreateInstance(modBlocksType, HorseKinds.ModId, 1UL)!;
        modBlocksType.GetField("ManifestClients", Hidden)!.SetValue(mod, "mod");
        modBlocksType.GetField("OwnedByMod", Hidden)!.SetValue(mod, true);
        var handles = (System.Collections.IDictionary)modBlocksType.GetField("Handles", Hidden)!.GetValue(mod)!;
        var warnings = (IList<string>)modBlocksType.GetField("Warnings", Hidden)!.GetValue(mod)!;

        Dictionary<string, JsonObject> lowered = [];
        void LowerSection<T>(JsonElement section) where T : class, IBlock
        {
            var lower = lowerOpen.MakeGenericMethod(typeof(T));
            foreach (var entry in section.EnumerateObject())
            {
                var block = entry.Value.Deserialize<T>(strict)!;
                var tuple = lower.Invoke(null, [mod, entry.Name, block, false])!;
                var handle = tuple.GetType().GetField("Item1")!.GetValue(tuple)!;
                var low = tuple.GetType().GetField("Item2")!.GetValue(tuple)!;
                handles[entry.Name] = handle;
                lowered[entry.Name] = (JsonObject)low.GetType().GetProperty("Json", Hidden)!.GetValue(low)!;
            }
        }

        using var doc = StablesJson();
        LowerSection<PropBlock>(doc.RootElement.GetProperty("props"));
        LowerSection<ContainerBlock>(doc.RootElement.GetProperty("containers"));

        Assert.Empty(warnings);

        // Feed Trough clones vanilla chest (Container family), copies custom model + collider from feed-trough-look, and keeps its template & item ids.
        var feedTemplate = lowered[StableBlocks.FeedTrough]["templates"]![0]!;
        var feedItem = lowered[StableBlocks.FeedTrough]["items"]![0]!;
        Assert.Equal("item:Prop_Storage_24_T1_Box", (string)feedTemplate["base"]!);
        Assert.Equal($"{HorseKinds.ModId}.{StableBlocks.FeedTrough}.prop", (string)feedTemplate["name"]!);
        Assert.Equal($"{HorseKinds.ModId}.{StableBlocks.FeedTrough}", (string)feedItem["name"]!);
        Assert.Equal($"{HorseKinds.ModId}.feed-trough-look.prop", (string)feedTemplate["copyComponents"]!["ModelResource"]!);
        Assert.Equal($"{HorseKinds.ModId}.feed-trough-look.prop", (string)feedTemplate["copyComponents"]!["ColliderResourceComponent"]!);
        Assert.Contains("ToggleAnimation", feedTemplate["removeComponents"]!.AsArray().Select(n => (string)n!));
        Assert.Contains("AnimationGraphResourceComponent2", feedTemplate["removeComponents"]!.AsArray().Select(n => (string)n!));
        Assert.Equal(StableBlocks.FeedTroughSlots, (int)feedTemplate["fields"]!["InventorySetup.genericSlotCount"]!);

        // A copy of a mod's own piece has the values of the game piece it started from, not those the mod gave it: the placed trough was seen as a clay pot
        // (12-29). So the trough repeats the look's model, its box and the box it is placed with, each value the same.
        var lookJson = lowered["feed-trough-look"];
        Dictionary<string, double> Numbers(JsonObject json, string start, params string[] holders) => holders
            .SelectMany(h => (h == "template" ? json["templates"]![0]!["fields"] : h == "item" ? json["items"]![0]!["fields"] : json[h]) as JsonObject ?? [])
            .Where(f => f.Key.StartsWith(start, StringComparison.Ordinal)).ToDictionary(f => f.Key, f => Math.Round((double)f.Value!, 5));
        var trough = lowered[StableBlocks.FeedTrough];
        Assert.Equal((string)lookJson["templates"]![0]!["fields"]!["ModelResource.model"]!, (string)feedTemplate["fields"]!["ModelResource.model"]!);
        var box = Numbers(lookJson, "ColliderResourceComponent.", "template");
        Assert.Equal(7, box.Count);
        Assert.Equal(box, Numbers(trough, "ColliderResourceComponent.", "templateTweak"));
        var placed = box.ToDictionary(f => f.Key.Replace("ColliderResourceComponent.colliders[0]", "equipment.placementColliders[0]"), f => f.Value);
        Assert.Equal(placed, Numbers(trough, "equipment.placementColliders[0]", "tweak"));
        var room = Numbers(lookJson, "equipment.placementAABB", "item");
        Assert.Equal(6, room.Count);
        Assert.Equal(room, Numbers(trough, "equipment.placementAABB", "tweak"));

        // Feed Trough Filling is a non-craftable prop with a tiny 5 cm box at (0, 0.25, 0) inside the trough's floor.
        var fillJson = lowered[StableBlocks.FeedTroughFill];
        Assert.Null(fillJson["recipes"]);
        Assert.Equal(StableBlocks.FeedTroughFillTemplate, (string)fillJson["templates"]![0]!["name"]!);
        Assert.Equal(0.025, (double)fillJson["templates"]![0]!["fields"]!["ColliderResourceComponent.colliders[0].dataArray[0].shape.halfSize.x"]!, 4);
        Assert.Equal(0.25, (double)fillJson["templates"]![0]!["fields"]!["ColliderResourceComponent.colliders[0].dataArray[0].offset.y"]!, 4);

        // Stall grows collider arrays to 16 boxes; Roost grows to 12 boxes and sets placement reach to 24 m.
        Assert.Equal(16, (int)lowered[StableBlocks.Stall]["templates"]![0]!["growArrays"]!["ColliderResourceComponent.colliders[0].dataArray"]!);
        var roostJson = lowered[StableBlocks.Roost];
        Assert.Equal(12, (int)roostJson["templates"]![0]!["growArrays"]!["ColliderResourceComponent.colliders[0].dataArray"]!);
        Assert.Equal(24, (double)roostJson["tweak"]!["equipment.maxDistance"]!);
    }
}
