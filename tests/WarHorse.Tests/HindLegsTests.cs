// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The hind legs of the pegasus in the air: the two late numbers they go by, against models/pegasus-hind.json, and the layer that carries them, against the files it was made from.</summary>
public sealed class HindLegsTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([Root, .. path]))).RootElement;
    private static readonly JsonElement Hind = Read("models", "pegasus-hind.json");
    private static readonly HindHang Own = AirLooksTests.Pegasus.Hind!;
    private static JsonElement StepOf(string clips) => Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Single(s => s.TryGetProperty("gltf", out var f) && f.GetString() == $"../models/{clips}").GetProperty("clips");

    [Fact]
    public void TheCodeKnowsHowLateTheyAre()
    {
        foreach (var (name, hang) in new[] { ("turn", Own.OnTurn), ("climb", Own.OnClimb) })
        {
            var late = Hind.GetProperty("late").GetProperty(name);
            Assert.Equal((late.GetProperty("spring").GetDouble(), late.GetProperty("damping").GetDouble(), late.GetProperty("behind").GetDouble()), (hang.Spring, hang.Damping, hang.Behind));
        }
        var up = Hind.GetProperty("up");
        Assert.Equal((up.GetProperty("spring").GetDouble(), up.GetProperty("damping").GetDouble(), up.GetProperty("over").GetDouble()), (Own.Up.Spring, Own.Up.Damping, Own.Up.Over));
        Assert.Equal(Hind.GetProperty("far").GetDouble(), Own.Far);
    }

    /// <summary>The numbers of art/pegasus/anim/hind_film.py for the same flight: what was looked at is what flies.</summary>
    [Fact]
    public void TheyHangAsInTheFilm()
    {
        (double Turn, double Climb)[] film = [(0, .6), (0, .6), (.0112, .6), (.5481, .6029), (1.2464, -.0932), (1.0995, -.7144), (.7706, -.7303), (.7862, -.6229), (.9512, -.5294), (.9623, -.4695)];
        var legs = new HindLegs(Own);
        legs.Step(0, .6, 0);                                             // the first step only says where they are
        for (var i = 1; i <= 180; i++)
        {
            var t = i / 60.0;
            legs.Step(t < .5 ? 0 : Math.Min((t - .5) * 2.5, .9), t < 1 ? .6 : -.4, 1 / 60.0);
            if (i % 20 == 0) Assert.Equal(film[i / 20], (legs.Turn, legs.Climb), Near);
        }

        static bool Near((double Turn, double Climb) a, (double Turn, double Climb) b) => Math.Abs(a.Turn - b.Turn) < 5e-4 && Math.Abs(a.Climb - b.Climb) < 5e-4;
    }

    /// <summary>A quick change of side, as the body does it: they are still on the old side while it goes over, swing past, and are where it is two seconds later.</summary>
    [Theory]
    [InlineData(1 / 60.0), InlineData(1 / 30.0), InlineData(1 / 20.0)]
    public void TheyComeLateAndSwingPast(double dt)
    {
        var legs = new HindLegs(Own);
        double body = -.9, most = 0, crossed = 0, came = 0;
        for (var t = 0.0; t < 6; t += dt) legs.Step(body, 0, dt);
        Assert.Equal(-.9, legs.Turn, 0.03);
        for (var t = 0.0; t < 6; t += dt)
        {
            var x = Math.Min(t / .7, 1);
            body = -.9 + 1.8 * x * x * (3 - 2 * x);
            legs.Step(body, 0, dt);
            if (body > 0 && crossed == 0) crossed = t;
            if (legs.Turn > 0 && came == 0) came = t;
            most = Math.Max(most, legs.Turn);
            Assert.InRange(legs.Turn, -Own.Far, Own.Far);
        }
        Assert.InRange(came - crossed, .10, .35);
        Assert.InRange(most, .95, Own.Far);
        Assert.Equal(.9, legs.Turn, 0.03);
    }

    /// <summary>Out of a dive, and out of a small correction downhill: the body is level again after half a second or less, the legs come down behind it without a jerk and don't swing past.</summary>
    [Theory]
    [InlineData(-1, .5, 1 / 60.0), InlineData(-1, .5, 1 / 30.0), InlineData(-1, .5, 1 / 20.0)]
    [InlineData(-.3, .3, 1 / 60.0), InlineData(-.3, .3, 1 / 30.0), InlineData(-.3, .3, 1 / 20.0)]
    public void OutOfADiveTheyAreLetDown(double deep, double seconds, double dt)
    {
        var legs = new HindLegs(Own);
        legs.Step(0, 0, 0);
        for (var t = dt; t < 2; t += dt) legs.Step(0, deep * Math.Min(t / seconds, 1), dt);
        double was = legs.Climb, half = 0, fastest = 0, most = double.MinValue;
        Assert.InRange(was, deep * 1.15, deep * .85);                    // into it they go as before
        for (var t = dt; t < 4; t += dt)
        {
            var x = Math.Min(t / seconds, 1);
            legs.Step(0, deep * (1 - x * x * (3 - 2 * x)), dt);
            if (half == 0 && legs.Climb > deep / 2) half = t;
            (fastest, most, was) = (Math.Max(fastest, (legs.Climb - was) / dt), Math.Max(most, legs.Climb), legs.Climb);
        }
        Assert.InRange(half, seconds / 2 + .35, seconds / 2 + .85);
        Assert.InRange(fastest, 0, 1.1);
        Assert.InRange(most, 0, .06);
        Assert.Equal(0, legs.Climb, 0.03);
    }

    [Fact]
    public void AfterAPauseTheyAreWhereTheBodyIs()
    {
        var legs = new HindLegs(Own);
        legs.Step(.2, -.3, 0);
        legs.Step(1, 1, .02);
        Assert.InRange(legs.Turn, .1, .3);
        legs.Step(-.7, .4, HindLegs.Pause + .1);
        Assert.Equal((-.7f, .4f), (legs.Turn, legs.Climb));
        legs.Step(-.7, .4, double.NaN);
        Assert.Equal((-.7f, .4f), (legs.Turn, legs.Climb));
    }

    /// <summary>Each look with legs of its own is one the pegasus has, for the same time; its clips are cooked, start no sound and no effect, and are in the graph.</summary>
    [Fact]
    public void EveryLookOfTheirsIsInTheGraph()
    {
        var names = AirLooksTests.Pegasus.All.Select(AirLooksTests.Pegasus.Of).ToDictionary(s => s.Name);
        var cooked = StepOf(Hind.GetProperty("clips").GetString()!);
        var wanted = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var look in Hind.GetProperty("looks").EnumerateObject())
        {
            var (state, seconds, loop) = (names[look.Name], look.Value.GetProperty("seconds").GetDouble(), look.Value.GetProperty("loop").GetBoolean());
            Assert.Equal(state.Loops, loop);
            if (loop) Assert.Equal(0, seconds / state.Seconds - Math.Round(seconds / state.Seconds), 3);           // their beats stay with the wings, however long it goes on
            else Assert.Equal(state.Seconds, seconds, 0.02);
            foreach (var clip in look.Value.GetProperty("clips").EnumerateObject())
            {
                Assert.All((string[])["turn", "climb"], k => Assert.Contains(clip.Value.GetProperty(k).GetDouble(), (double[])[-Own.Far, 0, Own.Far]));
                wanted.Add($"pegasus.{clip.Name}{(loop ? "" : ".once")}");
            }
        }
        Assert.Equal(wanted, cooked.EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.All(cooked.EnumerateObject(), c => Assert.False(c.Value.TryGetProperty("events", out _), c.Name));
        var guids = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("guid", out _)).ToLookup(e => e.GetProperty("file").GetString()!, e => e.GetProperty("guid").GetString()!);
        foreach (var file in Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "graph_pegasus-moves.*.bin"))
        {
            var bytes = File.ReadAllBytes(file);
            Assert.All(wanted, c => Assert.True(bytes.AsSpan().IndexOf(new Guid(guids[$"cooked/clip_{c}.bin"].First()).ToByteArray()) >= 0, $"{Path.GetFileName(file)} has no {c}: run art/anim/turn_graph.py"));
        }
        var numbers = Read("assets", "graphs", "pegasus-moves.pegasus-body.graph.json").GetProperty("floatInputs").EnumerateArray().Select(n => n.GetString()).ToArray();
        // The engine fills twelve of a creature's sixteen places, with speed and moveDirection among them: these four are all there is room for. The game finds each by its name, so their order says nothing.
        string[] engine = ["0x251ea4f4", "0x28bb2ff6"];
        Assert.Equal(new[] { HorseTurns.Turn, AirLooks.Climb, HindLegs.TurnName, HindLegs.ClimbName }.Select(n => $"0x{n:x8}").Concat(engine).Order(StringComparer.Ordinal), numbers.Order(StringComparer.Ordinal));
    }

    /// <summary>Where they are their clip's own, the layer shows the pose below, saved. With the game's empty pose there they jump by up to 50 degrees when a change into or out of a landing or a fall is broken off.</summary>
    [Theory]
    [InlineData("pegasus-moves"), InlineData("pegasus-moves.pegasus-body")]
    public void TheyRestOnTheSavedPose(string graph)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Root, "assets", "graphs", $"graph_{graph}.bin"));
        var prefix = new[] { "kiln-warhorse.pegasus-moves", "kiln-warhorse.pegasus-moves.pegasus-body" }.Single(p => Times($"{p}.hind.rest") > 0);
        Assert.Equal((3, 2), (Times($"{prefix}.hind.below"), Times($"{prefix}.hind.empty")));   // itself, under the layer, in the rest; and that one itself and in its state's pose

        int Times(string node)
        {
            var id = BitConverter.GetBytes(node.Aggregate(0x811C9DC5u, (h, c) => (h ^ c) * 0x01000193));
            var n = 0;
            for (var at = bytes.AsSpan().IndexOf(id); at >= 0; n++)
            {
                var next = bytes.AsSpan(at + 4).IndexOf(id);
                at = next < 0 ? -1 : at + 4 + next;
            }
            return n;
        }
    }

    /// <summary>How it flies is finished since 12-23: wings, trunk, neck, head, forelegs and tail stay as they were on that day. The layer has the joints of the hind legs and the cloth over them and no other, and the
    /// clips under it are the same files. Whoever changes the flight on purpose puts the new sum here. The sum is that of the files with the armours' eighteen joints in them: every joint from before has the very
    /// same numbers in all 144 as on that day (art/anim/armour_joints.py --cooked OLD NEW).
    /// 12-23, a new sum: nobody changed the flight, the files the clips are cooked from became smaller (art/anim/smaller.py: turns in 16 bits, places in steps of 1/131072 m). At the worst moment a joint stands
    /// 4.3 mm from where it stood, the tip of a wing in flap_right; in the horse's own clips .8 mm at most. The cook itself is up to 6.8 mm off what the clips say, before and after.
    /// And once more on 12-23, 139 of the 144 clips: the knees of the forelegs went on closing until the hoof was inside the leg. They stop at 138 degrees now (art/pegasus/anim/knees.py), which turns only what hangs below the
    /// knee; in the two crash clips the forelegs slide out in front instead of going round through the breastplate. Every other joint is within .06 mm of before.
    /// And on 12-29: the pegasus's four legs were hung on each other with x along each bone for the foot solver (art/pegasus/leg_order.py). Compared across all 144 cooked flight clips against 37a87a3ac,
    /// all 166 non-leg joints moved at most 0.009 mm, the .glb source differs by at most 0.139 mm, and the hung leg chains differ by up to 2.935 mm at r_hoof_R (flap_hard_right) from animcook's own rotation rounding (tolerance 0.0004).</summary>
    [Fact]
    public void NothingElseOfTheFlightHasMoved()
    {
        string[] legs = ["thigh", "lower_leg", "hind_foot", "r_toe", "r_hoof", "skirt_r"];
        var layer = Assert.Single(Read("blocks", "pegasus.animations.json").GetProperty("animations").GetProperty("pegasus-moves").GetProperty("layers").EnumerateArray());
        var joints = layer.GetProperty("bones").EnumerateArray().Select(b => b.GetString()!).ToArray();
        Assert.Equal(("hind", false, 18), (layer.GetProperty("name").GetString(), layer.TryGetProperty("reference", out _), joints.Distinct().Count()));  // no reference: it replaces, it doesn't add
        Assert.All(joints, j => Assert.Contains(legs, l => j.StartsWith(l, StringComparison.Ordinal)));
        Assert.Equal(joints, Hind.GetProperty("joints").EnumerateArray().Select(j => j.GetString()!));

        using var sum = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var clip in StepOf("pegasus-air-clips.glb").EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal))
            sum.AppendData(File.ReadAllBytes(Path.Combine(Root, "assets", "cooked", $"clip_{clip}.bin")));
        Assert.Equal("30A79CD79259102B92613061070BCFA78A80C1EE049C2AC34AE2ED0397AA5A98", Convert.ToHexString(sum.GetHashAndReset()));
    }
}
