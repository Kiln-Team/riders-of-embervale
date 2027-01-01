using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The model files of the horse and of the horn: the four levels, the materials and what the mod shows of them.</summary>
public sealed class ModelFilesTests
{
    private static readonly string Root = FindRoot();
    private static string[] LevelsOf(string animal) => [$"{animal}.glb", $"{animal}_lod1.glb", $"{animal}_lod2.glb", $"{animal}_lod3.glb"];

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "WarHorse.csproj"))) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("The mod's folder was not found.");
    }

    private static JsonDocument Json(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([Root, .. path])));

    [Theory]
    [InlineData("warhorse"), InlineData("pegasus")]
    public void EveryLevelHasTheSameSkeletonAndFitsTheCook(string animal)
    {
        var full = new Glb(LevelsOf(animal)[0]);
        foreach (var file in LevelsOf(animal))
        {
            var level = new Glb(file);
            Assert.Equal(full.Joints, level.Joints);
            Assert.True(full.BindMatrices.SequenceEqual(level.BindMatrices), $"{file}: another bind pose, the horse would jump when the level changes");
            foreach (var (material, positions, _) in level.Primitives()) Assert.True(positions.Length < 65_535, $"{file} {material}");
        }
    }

    /// <summary>The code's slots stand on the horse's joints (seat, hooves, nose): the pegasus has them all, first, in the same order and at the same places, and its wings after them.
    /// Only the horse's legs were since turned for the foot solver, bones along x, and got soles (art/model/leg_order.py, LegsTests): a joint of a pegasus's leg stands as it did before.</summary>
    [Fact]
    public void ThePegasusHasTheHorsesJointsAndThenItsWings()
    {
        Glb horse = new("warhorse.glb"), pegasus = new("pegasus.glb");
        var shared = horse.Joints.Length - 4 - OfArmours.Length;
        Assert.Equal([.. Soles, .. OfArmours], horse.Joints[shared..]);
        Assert.Equal(horse.Joints[..shared], pegasus.Joints[..shared]);
        string[] turned = ["root"]; // its legs' bones point like the horse's since the game's foot solver works on them (art/kit/leg_order.py)
        for (var i = 0; i < shared; i++)
        {
            Matrix4x4 a = horse.Bind(i), b = pegasus.Bind(i);
            Assert.True(Vector3.Distance(a.Translation, b.Translation) < 1e-5f, $"{horse.Joints[i]} is at {a.Translation} on the horse, at {b.Translation} on the pegasus");
            var alike = Math.Abs(Quaternion.Dot(Quaternion.CreateFromRotationMatrix(a), Quaternion.CreateFromRotationMatrix(b))) > 1 - 1e-6f;
            Assert.True(alike != turned.Contains(horse.Joints[i]), $"{horse.Joints[i]} is turned {(alike ? "alike" : "differently")} on the two");
        }
        Assert.Equal([.. OfArmours, .. Soles], pegasus.Joints[(shared + 76)..]); // its soles came last of all: no joint got another number
        Assert.All(pegasus.Joints[shared..(shared + 76)], j => Assert.StartsWith("wing_", j, StringComparison.Ordinal));
        Assert.All(Soles, j => Assert.True(Vector3.Distance(horse.Bind(Array.IndexOf(horse.Joints, j)).Translation, pegasus.Bind(Array.IndexOf(pegasus.Joints, j)).Translation) < 1e-5f, $"{j} has another place on the pegasus"));
    }

    private static readonly string[] Soles = ["f_sole_L", "f_sole_R", "r_sole_L", "r_sole_R"];

    // What turns, floats or hangs on an armour by itself: art/model/armour_float.py says how, art/anim/armour_joints.py puts it into skeletons and clips.
    private static readonly string[] OfArmours = ["turn_head", "turn_neck", "turn_croup", "float_fl", "float_fr", "float_rl", "float_rr", "float_top", "page", "hang_tusk", "hang_throat", "stream", "rear_poll",
        "hang_neck", "hang_hip", "breath_L", "breath_R", "hang_breast"];

    /// <summary>An armour is changed on the living body, so every model a horse can wear has the horse's skeleton, joint by joint and in its place, and every one for the pegasus the pegasus's.
    /// The armours' own joints stand behind the end of both (the pegasus's soles behind those): so no joint that was there before got another number.</summary>
    [Fact]
    public void EveryModelOfAHorseHasItsJointsAndThoseOfTheArmoursLast()
    {
        Glb horse = new("warhorse.glb"), pegasus = new("pegasus.glb");
        Assert.Equal(OfArmours, horse.Joints[^OfArmours.Length..]);
        Assert.Equal([.. OfArmours, .. Soles], pegasus.Joints[^(OfArmours.Length + Soles.Length)..]);
        for (var i = 1; i <= OfArmours.Length; i++)
            Assert.True(Vector3.Distance(horse.Bind(horse.Joints.Length - i).Translation, pegasus.Bind(pegasus.Joints.Length - Soles.Length - i).Translation) < 1e-5f, $"{OfArmours[^i]} has another place on the pegasus");
        var models = Path.Combine(Root, "models");
        var others = Directory.EnumerateFiles(Path.Combine(models, "armour"), "*.glb").Concat(Directory.EnumerateFiles(models, "tack*.glb")).Concat(Directory.EnumerateFiles(models, "wild*.glb")).ToArray();
        Assert.True(others.Length >= 8);
        Assert.All(others, file =>
        {
            var name = Path.GetRelativePath(models, file);
            Glb model = new(name), animal = name.Contains("_pegasus", StringComparison.Ordinal) ? pegasus : horse;
            Assert.True(animal.Joints.SequenceEqual(model.Joints), $"{name} has other joints: art/anim/armour_joints.py and art/model/leg_order.py, then build it again");
            Assert.True(animal.BindMatrices.SequenceEqual(model.BindMatrices), $"{name}: another bind pose, the horse would jump when it puts it on");
        });
    }

    /// <summary>A joint without a track stands still where it is at rest, half a metre beside a horse that rears: every clip of the whole body moves the armours' joints. The hind legs' clips are a layer over
    /// others and move only their own.</summary>
    [Theory]
    [InlineData("warhorse-clips.glb", true), InlineData("pegasus-ground-clips.glb", true), InlineData("pegasus-wild-clips.glb", true), InlineData("pegasus-air-clips.glb", true), InlineData("pegasus-hind-clips.glb", false)]
    public void EveryClipMovesTheJointsOfTheArmours(string file, bool moves)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "models", file));
        using var json = JsonDocument.Parse(bytes.AsMemory(20, BitConverter.ToInt32(bytes, 12)));
        var names = json.RootElement.GetProperty("nodes").EnumerateArray().Select(n => n.TryGetProperty("name", out var name) ? name.GetString()! : "").ToArray();
        Assert.All(OfArmours, joint => Assert.Contains(joint, names));
        foreach (var clip in json.RootElement.GetProperty("animations").EnumerateArray())
        {
            var tracks = clip.GetProperty("channels").EnumerateArray().Select(c => c.GetProperty("target")).Select(t => (names[t.GetProperty("node").GetInt32()], t.GetProperty("path").GetString()!)).ToHashSet();
            foreach (var joint in OfArmours)
                foreach (var path in (string[])["translation", "rotation"])
                    Assert.True(tracks.Contains((joint, path)) == moves, $"{clip.GetProperty("name").GetString()}: {joint} {(moves ? "has no" : "has a")} {path}: run art/anim/armour_joints.py on models/{file}");
        }
    }

    /// <summary>A gallop or a rear looks under the armour: coat cut away there shows the sky through the horse.</summary>
    [Theory]
    [InlineData("warhorse.glb")]
    [InlineData("warhorse_lod1.glb")]
    public void UpCloseTheBodyIsClosed(string file)
    {
        var edges = new Dictionary<(Vector3, Vector3), int>();
        foreach (var (material, positions, indices) in new Glb(file).Primitives())
        {
            if (material is not ("WH_Coat" or "WH_Mouth" or "WH_Hoof" or "WH_Eye")) continue;
            for (var i = 0; i < indices.Length; i += 3)
                for (var k = 0; k < 3; k++)
                {
                    var a = positions[indices[i + k]];
                    var b = positions[indices[i + (k + 1) % 3]];
                    var key = Before(a, b) ? (a, b) : (b, a);
                    edges[key] = edges.GetValueOrDefault(key) + 1;
                }
        }
        Assert.Empty(edges.Where(e => e.Value == 1));

        static bool Before(Vector3 a, Vector3 b) => (a.X, a.Y, a.Z).CompareTo((b.X, b.Y, b.Z)) < 0;
    }

    /// <summary>The game draws one side of a face unless the material says otherwise: the far flank plate and a turned rein would vanish.</summary>
    [Fact]
    public void ThinPiecesAreDrawnFromBothSides()
    {
        using var file = Json("blocks", "warhorse.materials.json");
        var thin = 0;
        foreach (var material in file.RootElement.GetProperty("materials").EnumerateObject())
        {
            if (material.Name.Split('.')[1] is not ("steel" or "brass" or "leather" or "cloth" or "hair")) continue;
            thin++;
            Assert.True(material.Value.TryGetProperty("doubleSided", out var both) && both.GetBoolean(), material.Name);
        }
        Assert.Equal(25, thin);
    }

    /// <summary>The horse's own, what the pegasus adds to them (its feathers, coat and cloth, and the bare one's coat and hooves) and the armours', each with a limit of its own. Too large? A new picture first goes through art/tools/round_looks.py:
    /// that takes a quarter off.</summary>
    [Fact]
    public void TexturesStayASmallDownload()
    {
        var files = new DirectoryInfo(Path.Combine(Root, "models", "textures")).GetFiles()
            .ToLookup(f => f.Name.StartsWith("feather_", StringComparison.Ordinal) || f.Name.Contains("_pearl", StringComparison.Ordinal), f => f.Length);
        Assert.InRange(files[false].Sum(), 1, 31_000_000);
        Assert.InRange(files[true].Sum(), 1, 10_000_000);
        Assert.InRange(new DirectoryInfo(Path.Combine(Root, "models", "textures", "armour")).GetFiles().Sum(f => f.Length), 1, 94_000_000);
    }

    /// <summary>What ships is rounded (art/tools/round_looks.py, the last step before the cook), by less than a hundredth of a millimetre, its triangles stand in the graphics card's order, and the full quality stays in the
    /// repository, outside the package.</summary>
    [Fact]
    public void EveryModelShipsRoundedAndIsKeptInFullQuality()
    {
        string models = Path.Combine(Root, "models"), full = Path.Combine(Root, "art", "full", "models");
        var files = Directory.EnumerateFiles(models, "*.glb", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(models, f)).Where(f => !Path.GetFileName(f).Contains("-clips", StringComparison.Ordinal) && !f.EndsWith("-rider.glb", StringComparison.Ordinal))
            // The dragon in the game's size is made out of the rounded one (art/dragon/size.py), and DragonFilesTests compares the two.
            .Where(f => !f.StartsWith("sized" + Path.DirectorySeparatorChar, StringComparison.Ordinal)).ToList();
        Assert.InRange(files.Count, 50, 500);
        foreach (var file in files)
        {
            Assert.True(File.Exists(Path.Combine(full, file)), $"{file} is not rounded: python3 art/tools/round_looks.py");
            // Paint by paint: fur that is cut into fur_1, fur_2 ... is one paint in the file that ships, in fewer parts.
            var (now, was) = (new Glb(file).Primitives().ToLookup(p => p.Material), new Glb(Path.Combine(full, file)).Primitives().ToLookup(p => p.Material.StartsWith("fur_", StringComparison.Ordinal) ? "fur_1" : p.Material));
            Assert.Equal(was.Select(p => p.Key), now.Select(p => p.Key));
            foreach (var paint in now)
            {
                Assert.True(paint.Count() <= was[paint.Key].Count() && paint.Sum(p => p.Positions.Length) <= was[paint.Key].Sum(p => p.Positions.Length), $"{file} {paint.Key}: more parts or points than it was made with");
                foreach (var at in paint.SelectMany(p => p.Positions))
                    if (at * 65_536 is var p && p != new Vector3(MathF.Round(p.X), MathF.Round(p.Y), MathF.Round(p.Z))) Assert.Fail($"{file} {paint.Key}: {at} is not rounded");
                Assert.True(Triangles(paint) == Triangles(was[paint.Key]), $"{file} {paint.Key}: other triangles than in art/full: python3 art/tools/round_looks.py");
            }
        }

        // The same triangles in any order, which is the graphics card's (art/tools/lean_models.py): how many, and the sum of what each one's three rounded places make, in their order.
        static (int, ulong, ulong) Triangles(IEnumerable<(string Material, Vector3[] Positions, int[] Indices)> parts)
        {
            var (many, one, two) = (0, 0UL, 0UL);
            foreach (var (_, positions, indices) in parts)
                for (var i = 0; i < indices.Length; i += 3)
                {
                    var (a, b) = (0x9E3779B97F4A7C15UL, 0xC2B2AE3D27D4EB4FUL);
                    for (var k = 0; k < 3; k++)
                        for (var axis = 0; axis < 3; axis++)
                        {
                            var number = (ulong)(long)MathF.Round(positions[indices[i + k]][axis] * 65_536);
                            a = BitOperations.RotateLeft((a ^ number) * 0xFF51AFD7ED558CCDUL, 31);
                            b = BitOperations.RotateLeft((b + number) * 0xC4CEB9FE1A85EC53UL, 29);
                        }
                    (many, one, two) = (many + 1, one + (a ^ (a >> 29)), two + (b ^ (b >> 32)));
                }
            return (many, one, two);
        }
    }

    /// <summary>The pictures too, by their names here (`round_looks.py --check` compares every pixel): each has its full quality outside the package, except pictures of light and the eye, which ship as they are.
    /// The dragon's ship at half their size, out of a folder of their own; the big ones lie beside it and stay out of the package (WarHorse.csproj). Only the light of her rage has none: art/dragon/rage/paint.py paints it at that size.</summary>
    [Fact]
    public void EveryPictureShipsRoundedAndIsKeptInFullQuality()
    {
        string pictures = Path.Combine(Root, "models", "textures"), full = Path.Combine(Root, "art", "full", "models", "textures");
        string[] Names(string of) => [.. Directory.EnumerateFiles(of, "*.png", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(of, f).Replace('\\', '/')).Order(StringComparer.Ordinal)];
        string[] whole = ["_glow.png", "t5_eye.png", "t6_feathers.png"];
        Assert.Equal(Names(pictures).Where(n => !n.StartsWith("dragon/", StringComparison.Ordinal) && !whole.Any(w => n.EndsWith(w, StringComparison.Ordinal))), Names(full));
        var hers = Names(Path.Combine(pictures, "dragon"));
        Assert.NotEmpty(hers);
        Assert.Empty(hers.Where(n => n.StartsWith("half/", StringComparison.Ordinal)).Select(n => n["half/".Length..]).Except(hers).Where(n => !n.EndsWith("_rage.png", StringComparison.Ordinal)));
        Assert.True(Names(full).Sum(n => new FileInfo(Path.Combine(full, n)).Length) > 1.15 * Names(full).Sum(n => new FileInfo(Path.Combine(pictures, n)).Length), "The pictures that ship are hardly smaller: are they rounded?");
    }

    /// <summary>A potion-kind item has nothing in the hand unless its look names a model of the mod's own and an effect: then Kiln makes it a template for the right hand.</summary>
    [Fact]
    public void TheHornHasAModelForTheHand()
    {
        using var blocks = Json("blocks", "items.json");
        var item = blocks.RootElement.GetProperty("abilities").GetProperty("war-horn").GetProperty("item");
        var look = item.GetProperty("visual");
        Assert.True(look.TryGetProperty("model", out var model) && model.TryGetGuid(out _), "visual.model is no GUID: nothing in the hand");
        Assert.True(look.TryGetProperty("vfx", out var effect), "visual.vfx is gone: without it Kiln 33.25 makes no template for the hand");
        Assert.True(blocks.RootElement.GetProperty("vfx").TryGetProperty(effect.GetString()!, out _), $"no effect {effect}");
        // The one way to hold it in which this grip points the bell ahead and up.
        Assert.Equal("GreatSword", item.GetProperty("tweak").GetProperty("equipment.primaryAnimationSet").GetString());

        using var assets = Json("assets", "assets.json");
        var cooked = Assert.Single(assets.RootElement.GetProperty("entries").EnumerateArray(), e => e.TryGetProperty("guid", out var g) && g.GetString() == model.GetString());
        Assert.Equal("keen::RenderModel", cooked.GetProperty("type").GetString());
        foreach (var file in new[] { cooked.GetProperty("file"), cooked.GetProperty("patch")[0].GetProperty("blob") })
            Assert.NotEqual(0, new FileInfo(Path.Combine(Root, "assets", file.GetString()!)).Length);
        foreach (var map in blocks.RootElement.GetProperty("materials").GetProperty("horn.surface").EnumerateObject().Where(m => m.Value.ValueKind == JsonValueKind.String && m.Name != "comment"))
            Assert.True(File.Exists(Path.Combine(Root, map.Value.GetString()!)), map.Name);
    }

    /// <summary>The model's origin is the hand's slot. Where the lips are in it while a horn is blown, and where the middle of the fist is, was measured on the game's drinking clip
    /// (art/horn/make_model.py); glTF has x the other way round.</summary>
    [Fact]
    public void TheHornIsBlownAtTheMouthAndHeldAtTheNeck()
    {
        Vector3 lips = new(.034f, .178f, -.031f), fist = new(0, .028f, -.014f);
        var triangles = int.MaxValue;
        foreach (var file in (string[])["war-horn.glb", "war-horn_lod1.glb", "war-horn_lod2.glb", "war-horn_lod3.glb"])
        {
            var (material, points, indices) = Assert.Single(new Glb(file).Primitives());
            Assert.Equal("Horn", material);
            Assert.InRange(indices.Length / 3, 1, Math.Min(5_000, triangles - 1));
            triangles = indices.Length / 3;
            Assert.InRange(points.Min(p => Vector3.Distance(p, lips)), 0, .02f);
            Assert.InRange(points.Max(p => Vector3.Distance(p, lips)), .45f, .6f);
            if (file == "war-horn.glb") Assert.InRange(points.Min(p => Vector3.Distance(p, fist)), .01f, .02f);  // a neck of 2 to 4 cm, and the fist's middle inside it
        }
    }

    [Fact]
    public void TheModLoadsThePicturesTheArtMade()
    {
        foreach (var art in Directory.GetFiles(Path.Combine(Root, "art", "portraits"), "*.png"))
            Assert.Equal(File.ReadAllBytes(art), File.ReadAllBytes(Path.Combine(Root, "icons", "portraits", Path.GetFileName(art))));
        Assert.Equal(File.ReadAllBytes(Path.Combine(Root, "art", "icons", "war-horn-256.png")), File.ReadAllBytes(Path.Combine(Root, "icons", "war-horn.png")));
    }

    /// <summary>Every horse and pegasus, wild, in tack and in each armour, at the levels that have a mouth.</summary>
    public static TheoryData<string> WithAMouth => [.. Directory.EnumerateFiles(Path.Combine(Root, "models"), "*.glb", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(Path.Combine(Root, "models"), f)).Where(f => new Glb(f).Has("WH_Mouth")).Order(StringComparer.Ordinal)];

    /// <summary>With the mouth open the gums came out through the skin behind the lips: they hung on the jaw, the skin over them only half (art/model/jaw.py).
    /// So the skin under every point of the lower gums goes with the jaw nearly as far as that point, or farther: before that .79 were missing, now .12, and .27 at one point under a plate of T5.</summary>
    [Theory, MemberData(nameof(WithAMouth))]
    public void TheSkinOfTheLowerJawGoesWithTheGumsUnderIt(string file)
    {
        var horse = new Glb(file);
        float[] gumsGo = horse.Share("WH_Mouth", "jaw", "jaw_001"), skinGoes = horse.Share("WH_Coat", "jaw", "jaw_001");
        Vector3[] gums = Of("WH_Mouth"), skin = Of("WH_Coat");
        var nose = skin.Max(p => p.Z);
        var looked = 0;
        for (var i = 0; i < gums.Length; i++)
        {
            if (gumsGo[i] < .5f || nose - gums[i].Z is < .17f or > .32f) continue;
            var under = Enumerable.Range(0, skin.Length).Where(k => skin[k].Y < gums[i].Y - .005f && Vector2.Distance(new(skin[k].X, skin[k].Z), new(gums[i].X, gums[i].Z)) < .02f).ToArray();
            if (under.Length == 0) continue;
            looked++;
            Assert.True(under.Min(k => skinGoes[k]) > gumsGo[i] - .3f, $"{file}: {nose - gums[i].Z:0.00} m behind the nose the gums go with the jaw by {gumsGo[i]:0.00}, the skin under them by {under.Min(k => skinGoes[k]):0.00}");
        }
        Assert.True(looked > 20, $"{file}: only {looked} points of the gums have skin under them");

        Vector3[] Of(string material) => horse.Primitives().Single(p => p.Material == material).Positions;
    }

    public static TheoryData<string> ArmouredPegasuses => [.. Directory.EnumerateFiles(Path.Combine(Root, "models", "armour"), "*_pegasus*.glb").Select(f => Path.GetRelativePath(Path.Combine(Root, "models"), f)).Order(StringComparer.Ordinal)];

    /// <summary>A long feather is swept back, and bends in flight at a second joint near its tip. The gold shafts of L1 were straight and hung on its first joint alone: their ends stood 5 cm beside the feather at rest
    /// and 12 cm in flight (art/model/shafts.py). So whatever metal reaches the outer third of a long feather lies on the feather there and goes with its tip as the feather does.</summary>
    [Theory, MemberData(nameof(ArmouredPegasuses))]
    public void MetalFarOutOnALongFeatherLiesOnItAndBendsWithIt(string file)
    {
        var model = new Glb(file);
        var joints = model.Joints;
        var (_, places, triangles) = model.Primitives().Single(p => p.Material == "WH_Feather");
        var looked = 0;
        foreach (var feather in from i in Enumerable.Range(1, 10) from side in "LR" select $"wing_primary{i:00}_{side}")
        {
            var tip = feather.Insert(feather.Length - 2, "_tip");
            string[] both = joints.Contains(tip) ? [feather, tip] : [feather];
            float[] ofIt = model.Share("WH_Feather", both), bends = model.Share("WH_Feather", both[1..]);
            var root = model.Bind(Array.IndexOf(joints, feather)).Translation;
            var end = Enumerable.Range(0, places.Length).Where(k => ofIt[k] > .99f).Select(k => places[k]).MaxBy(p => Vector3.Distance(p, root));
            float Along(Vector3 p) => Vector3.Dot(p - root, end - root) / Vector3.DistanceSquared(end, root);
            var surface = triangles.Chunk(3).Where(t => t.All(k => ofIt[k] > .99f) && t.Any(k => Along(places[k]) > .55f)).ToArray();
            foreach (var metal in model.Primitives().Select(p => p.Material).Where(m => m is "AR_Main" or "AR_Fine"))
            {
                var points = model.Primitives().Single(p => p.Material == metal).Positions;
                float[] onIt = model.Share(metal, both), goes = model.Share(metal, both[1..]);
                foreach (var i in Enumerable.Range(0, points.Length).Where(i => onIt[i] > .99f && Along(points[i]) > .66f))
                {
                    looked++;
                    var (off, share) = surface.Select(t => Nearest(points[i], t)).MinBy(n => n.Off);
                    Assert.True(off < .02f, $"{file}: {metal} stands {off * 100:0.0} cm off {feather} at {Along(points[i]):0.00} of its length");
                    Assert.True(Math.Abs(goes[i] - share) < .1f, $"{file}: {metal} goes with the tip of {feather} by {goes[i]:0.00} at {Along(points[i]):0.00} of its length, the feather by {share:0.00}");
                }
            }

            // How far a point is from a triangle of the feather, and how much the feather goes with its tip there. Thirty-two steps along the edges: to a millimetre on the far levels' long triangles too.
            (float Off, float Share) Nearest(Vector3 p, int[] t)
            {
                var best = (Off: float.MaxValue, Share: 0f);
                for (var a = 0; a <= 32; a++)
                    for (var b = 0; a + b <= 32; b++)
                    {
                        float u = a / 32f, v = b / 32f, w = 1 - u - v;
                        var off = Vector3.Distance(p, places[t[0]] * u + places[t[1]] * v + places[t[2]] * w);
                        if (off < best.Off) best = (off, bends[t[0]] * u + bends[t[1]] * v + bends[t[2]] * w);
                    }
                return best;
            }
        }
        // Only those have metal so far out: the shafts of L1, and the feathers with the riders' names of T7.
        Assert.Equal(Path.GetFileName(file) is "l1_pegasus.glb" or "l1_pegasus_lod1.glb" or "t7_pegasus.glb" or "t7_pegasus_lod1.glb" or "t7_pegasus_lod2.glb", looked > 0);
    }

    internal sealed class Glb
    {
        private readonly JsonElement _json;
        private readonly byte[] _data;

        public Glb(string name)
        {
            var file = File.ReadAllBytes(Path.Combine(Root, "models", name));
            var length = BitConverter.ToInt32(file, 12);
            _json = JsonDocument.Parse(file.AsMemory(20, length)).RootElement;
            _data = file[(28 + length)..];
        }

        public string[] Joints => [.. Skin.GetProperty("joints").EnumerateArray().Select(j => _json.GetProperty("nodes")[j.GetInt32()].GetProperty("name").GetString()!)];

        public float[] BindMatrices => Read<float>(Skin.GetProperty("inverseBindMatrices").GetInt32(), 16);

        /// <summary>How a joint stands in the bind pose.</summary>
        public Matrix4x4 Bind(int joint) => Matrix4x4.Invert(MemoryMarshal.Cast<float, Matrix4x4>(BindMatrices)[joint], out var stands) ? stands : throw new InvalidOperationException($"joint {joint}");

        private JsonElement Skin => _json.GetProperty("skins")[0];

        public IEnumerable<(string Material, Vector3[] Positions, int[] Indices)> Primitives()
        {
            foreach (var mesh in _json.GetProperty("meshes").EnumerateArray())
                foreach (var part in mesh.GetProperty("primitives").EnumerateArray())
                {
                    var index = part.GetProperty("indices").GetInt32();
                    var wide = _json.GetProperty("accessors")[index].GetProperty("componentType").GetInt32() == 5125;
                    yield return (
                        _json.GetProperty("materials")[part.GetProperty("material").GetInt32()].GetProperty("name").GetString()!,
                        Read<Vector3>(part.GetProperty("attributes").GetProperty("POSITION").GetInt32(), 1),
                        wide ? Read<int>(index, 1) : Array.ConvertAll(Read<ushort>(index, 1), i => (int)i));
                }
        }

        /// <summary>How far the picture places of a material's points are off in the game, which keeps them as half floats. The cook refuses a model from 0.002 on.</summary>
        public float PicturesOff(string material) => _json.GetProperty("meshes").EnumerateArray().SelectMany(m => m.GetProperty("primitives").EnumerateArray())
            .Where(p => _json.GetProperty("materials")[p.GetProperty("material").GetInt32()].GetProperty("name").GetString() == material)
            .SelectMany(p => Read<float>(p.GetProperty("attributes").GetProperty("TEXCOORD_0").GetInt32(), 2)).Max(x => Math.Abs(x - (float)(Half)x));

        public bool Has(string material) => _json.TryGetProperty("materials", out var all) && all.EnumerateArray().Any(m => m.GetProperty("name").GetString() == material);

        /// <summary>How much of each point of a material goes with these joints, 0 to 1.</summary>
        public float[] Share(string material, params string[] joints)
        {
            var part = _json.GetProperty("meshes").EnumerateArray().SelectMany(m => m.GetProperty("primitives").EnumerateArray())
                .Single(p => _json.GetProperty("materials")[p.GetProperty("material").GetInt32()].GetProperty("name").GetString() == material).GetProperty("attributes");
            var ours = joints.Select(j => Array.IndexOf(Joints, j)).ToHashSet();
            var which = Read<byte>(part.GetProperty("JOINTS_0").GetInt32(), 4);
            var weights = Read<ushort>(part.GetProperty("WEIGHTS_0").GetInt32(), 4);
            return [.. Enumerable.Range(0, which.Length / 4).Select(i => Enumerable.Range(4 * i, 4).Sum(k => ours.Contains(which[k]) ? weights[k] / 65535f : 0))];
        }

        private T[] Read<T>(int accessor, int perElement) where T : unmanaged
        {
            var a = _json.GetProperty("accessors")[accessor];
            var view = _json.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            Assert.False(view.TryGetProperty("byteStride", out _));
            var start = Offset(view) + Offset(a);
            return MemoryMarshal.Cast<byte, T>(_data.AsSpan(start))[..(a.GetProperty("count").GetInt32() * perElement)].ToArray();

            static int Offset(JsonElement e) => e.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
        }
    }
}
