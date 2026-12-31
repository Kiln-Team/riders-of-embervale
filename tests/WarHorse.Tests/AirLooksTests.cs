// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The pegasus in the air: what the code knows of its clips against models/flight.json, which is written with them, the blocks and the cooked graph.</summary>
public sealed class AirLooksTests
{
    /// <summary>The looks of the one animal that flies.</summary>
    internal static AirLooks Pegasus => Mounts.Find("pegasus")!.Air!.Looks;
    private static readonly AirLooks AirLooks = Pegasus;
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([Root, .. path]))).RootElement;
    private static readonly JsonElement Flight = Read("models", "flight.json");
    private static JsonElement Moves => Read("blocks", "pegasus.animations.json").GetProperty("animations").GetProperty("pegasus-moves");
    private static IEnumerable<(string Kind, string Name, JsonElement Look)> Looks =>
        new[] { "states", "links", "moves" }.SelectMany(kind => Flight.GetProperty(kind).EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object).Select(p => (kind, p.Name, p.Value)));
    private static AirState Of(string name) => AirLooks.All.Select(AirLooks.Of).Single(s => s.Name == name);
    private static double D(JsonElement e, string key) => e.GetProperty(key).GetDouble();
    private static double[][] Table(JsonElement e) => [.. e.EnumerateArray().Select(r => r.EnumerateArray().Select(x => x.GetDouble()).ToArray())];

    [Fact]
    public void TheCodeKnowsTheClipsAsTheyAre()
    {
        const string again = "run art/pegasus/anim/write_looks.py";
        Assert.Equal(Looks.Select(l => l.Name).Order(StringComparer.Ordinal), AirLooks.All.Select(l => AirLooks.Of(l).Name).Order(StringComparer.Ordinal));
        foreach (var (kind, name, look) in Looks)
        {
            var (state, foot) = (Of(name), Flight.GetProperty("footfalls").GetProperty(kind == "moves" ? name : look.GetProperty("clips").EnumerateObject().First().Name));
            Assert.True((state.Seconds, state.Loops, state.BlendIn) == (D(foot, "seconds"), foot.GetProperty("loop").GetBoolean(), D(look, "blendIn")), $"{name}: {again}");
            if (look.TryGetProperty("leaveBetween", out var leave)) Assert.Equal([leave[0].GetDouble(), leave[1].GetDouble()], [state.LeaveFrom, state.LeaveTo]);
            if (look.TryGetProperty("beatSeconds", out var beat)) Assert.Equal(beat.GetDouble(), state.BeatSeconds, 4);
            if (look.TryGetProperty("goOverAt", out var over)) Assert.Equal(over.GetDouble(), state.GoOverAt);
            if (kind == "states")
            {
                Assert.Equal((D(look.GetProperty("when"), "hold"), D(look, "bankAtTurn1")), (state.Hold, state.Bank));
                foreach (var c in look.GetProperty("clips").EnumerateObject())
                {
                    var (nose, roll) = AirLooks.Lean(AirLooks.All.Single(l => AirLooks.Of(l) == state), D(c.Value, "turn"), D(c.Value, "climb"));
                    Assert.Equal((D(c.Value, "noseUp"), D(c.Value, "rollRight")), (nose, roll));
                }
            }
            if (kind == "links")
            {
                Assert.Equal((look.GetProperty("from").GetString(), look.GetProperty("into").GetString()), (AirLooks.Of(state.From!.Value).Name, AirLooks.Of(state.Into!.Value).Name));
                Assert.Equal(Table(look.GetProperty("leanAt")), state.LeanAt.Select(r => new[] { r.Seconds, r.Share }));
                Assert.Equal(look.TryGetProperty("leanIn", out var lean) ? lean.GetDouble() : state.BlendIn, state.LeanIn);
                Assert.True(state.GoOverAt < state.Seconds - .3, $"{name} leaves no time to be late");
            }
            if (look.TryGetProperty("bodyUp", out var up)) Assert.Equal(Table(up), state.BodyUp.Select(r => new[] { r.Seconds, r.Up }));
        }
        var steering = Flight.GetProperty("steering");
        Assert.Equal((D(steering, "reinPerSecond"), D(steering.GetProperty("spring"), "turn"), D(steering.GetProperty("spring"), "climb"), D(steering, "noseUpAtClimb1"), D(steering, "noseDownAtClimbMinus1")),
            (AirLooks.Rein, AirLooks.TurnSpring, AirLooks.ClimbSpring, AirLooks.NoseUp, AirLooks.NoseDown));
        Assert.Equal(D(Flight.GetProperty("rider"), "blendIn"), AirLooks.RiderBlendIn);
        var pivot = Flight.GetProperty("tilt").GetProperty("pivot");
        Assert.Equal(new Vector3(pivot[0].GetSingle(), pivot[1].GetSingle(), pivot[2].GetSingle()), AirLooks.Pivot);
    }

    [Fact]
    public void EveryLookIsAStateOfTheCookedGraphAndAllItsClipsAreInIt()
    {
        var guids = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("guid", out _)).ToLookup(e => e.GetProperty("file").GetString()!, e => e.GetProperty("guid").GetGuid());
        var files = Directory.GetFiles(Path.Combine(Root, "assets", "graphs"), "pegasus-moves*.graph.json");
        Assert.Equal(2, files.Length);
        foreach (var file in files)
        {
            var graph = JsonDocument.Parse(File.ReadAllText(file)).RootElement;
            var bytes = File.ReadAllBytes(Path.Combine(Root, "assets", "graphs", "graph_" + Path.GetFileName(file).Replace(".graph.json", ".bin", StringComparison.Ordinal)));
            Assert.Contains($"0x{AirLooks.Climb:x8}", graph.GetProperty("floatInputs").EnumerateArray().Select(n => n.GetString()));
            foreach (var (kind, name, look) in Looks)
            {
                Assert.Equal($"0x{Of(name).Id:x8}", graph.GetProperty("states").GetProperty(name).GetProperty("id").GetString());
                foreach (var clip in kind == "moves" ? [name] : look.GetProperty("clips").EnumerateObject().Select(c => c.Name))
                {
                    var guid = guids[$"cooked/clip_pegasus.{clip}{(Of(name).Loops ? "" : ".once")}.bin"].Last();   // a clip's own id is the last (BareGraphTests)
                    Assert.True(bytes.AsSpan().IndexOf(guid.ToByteArray()) >= 0, $"{Path.GetFileName(file)} doesn't fly {clip}: cook again");
                }
            }
            // what Kiln 33.28 asks of the cook when the creature's animation has flightRoles
            var idle = graph.GetProperty("states").GetProperty("Idle");
            var role = graph.GetProperty("flightRoles").GetProperty("grounded");
            Assert.Equal(("Idle", idle.GetProperty("id").GetString(), idle.GetProperty("guid").GetString()), (role.GetProperty("state").GetString(), role.GetProperty("id").GetString(), role.GetProperty("guid").GetString()));
        }
        Assert.Equal(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, "glide")), AirLooks.Of(AirLook.Glide).Id);
    }

    [Fact]
    public void TheBlocksFadeEachLookInAsTheClipsWereMadeFor()
    {
        foreach (var (kind, name, look) in Looks)
        {
            var state = Moves.GetProperty("states").GetProperty(name);
            Assert.Equal((D(look, "blendIn"), Of(name).Loops), (D(state, "blendIn"), state.GetProperty("loop").GetBoolean()));
            if (kind == "moves") Assert.Equal(name, state.GetProperty("clip").GetString());
            else Assert.Equal(look.GetProperty("clips").EnumerateObject().Select(c => (D(c.Value, "turn"), D(c.Value, "climb"), c.Name)).Order(), Places(state.GetProperty("blend")).Order());
        }

        // by the turn, and in each of its places by the climb
        static IEnumerable<(double, double, string)> Places(JsonElement turn) => Items(turn, "turn").SelectMany(t => t.What.ValueKind == JsonValueKind.String ? [(t.At, 0, t.What.GetString()!)]
            : Items(t.What.GetProperty("blend"), "climb").Select(c => (t.At, c.At, c.What.GetString()!)));
        static IEnumerable<(double At, JsonElement What)> Items(JsonElement blend, string number)
        {
            Assert.Equal((number, false, -1), (blend.GetProperty("input").GetString(), blend.GetProperty("circular").GetBoolean(), blend.GetProperty("smoothing").GetInt32()));
            return blend.GetProperty("clips").EnumerateObject().Select(c => (double.Parse(c.Name, System.Globalization.CultureInfo.InvariantCulture), c.Value));
        }
    }

    /// <summary>Kiln before 33.28 refuses both entries, and with them the creature: they come and go together (art/pegasus/flies.py).</summary>
    [Fact]
    public void ThePegasusFliesWithBothEntriesOrWithNone()
    {
        var ai = Read("blocks", "creatures.json").GetProperty("creatures").GetProperty("war-horse-pegasus").GetProperty("ai");
        Assert.Equal(Moves.TryGetProperty("flightRoles", out var roles), ai.TryGetProperty("flight", out _));
        if (roles.ValueKind == JsonValueKind.Object) Assert.Equal(("Idle", "mod"), (roles.GetProperty("grounded").GetString(), roles.GetProperty("looks").GetString()));
    }

    /// <summary>A beat of the wings is heard as they press on the air: two layers, from the one joint in the middle that the graph always moves. A link has no beat after the moment at which the next look is shown,
    /// or that look's first one would be heard twice.</summary>
    [Fact]
    public void EveryBeatOfTheWingsIsHeardAsTheyPress()
    {
        const double Lead = .145 / .95;                                                              // LEAD in art/sound/events.py
        string[] still = ["stoop", "tuck", "unfurl", "roll_left", "roll_right", "crash", "crash_down"];
        var clips = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Single(s => s.TryGetProperty("gltf", out var f) && f.GetString() == "../models/pegasus-air-clips.glb").GetProperty("clips");
        var beats = Read("models", "wingbeats.json").GetProperty("clips");
        Assert.Equal(Flight.GetProperty("footfalls").EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal), beats.EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal));
        foreach (var clip in clips.EnumerateObject())
        {
            var name = clip.Value.GetProperty("animation").GetString()!;
            var look = AirLooks.All.Select(AirLooks.Of).Where(s => name == s.Name || name.StartsWith(s.Name + "_", StringComparison.Ordinal)).MaxBy(s => s.Name.Length)!;
            var heard = !clip.Value.TryGetProperty("events", out var all) ? [] : all.EnumerateArray().Select(e => (Cue: e.TryGetProperty("comment", out var c) ? c.GetString()! : "", Slot: e.GetProperty("slot").GetString(), At: e.GetProperty("at").GetDouble()))
                .Where(e => e.Cue.StartsWith("wing-", StringComparison.Ordinal)).ToArray();
            Assert.All(heard, e => Assert.Equal("Pelvis", e.Slot));
            if (still.Contains(look.Name) || look.Name == "glide")
            {
                Assert.Equal(look.Name == "glide" ? ["wing-glide"] : [], heard.Select(e => e.Cue));
                continue;
            }
            var press = beats.GetProperty(name).EnumerateArray().Select(b => D(b, "at")).Where(at => look.Loops || at < look.GoOverAt).ToArray();
            if (look.Name.StartsWith("hit_air", StringComparison.Ordinal)) press = press[1..];           // what is left of the beat it breaks off
            Assert.NotEmpty(press);
            foreach (var layer in new[] { false, true })
            {
                var strikes = heard.Where(e => e.Cue.EndsWith("-feathers", StringComparison.Ordinal) == layer).Select(e => (e.At + Lead) % (look.Loops ? look.Seconds : 100)).Order().ToArray();
                Assert.Equal(press.Length, strikes.Length);
                Assert.All(press.Order().Zip(strikes), p => Assert.InRange(p.First - p.Second, -.002, .002));
            }
        }
    }

    [Fact]
    public void OnlyWhatTouchesTheGroundIsHeardBesides()
    {
        var clips = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Single(s => s.TryGetProperty("gltf", out var f) && f.GetString() == "../models/pegasus-air-clips.glb").GetProperty("clips");
        Assert.Equal(["crash", "crash_down", "landing", "takeoff", "takeoff_run"], clips.EnumerateObject().Where(c => c.Value.TryGetProperty("events", out var all) && all.EnumerateArray().Any(e => !e.TryGetProperty("comment", out var cue) || !cue.GetString()!.StartsWith("wing-", StringComparison.Ordinal))).Select(c => c.Value.GetProperty("animation").GetString()!).Order(StringComparer.Ordinal));
        Assert.Equal(Flight.GetProperty("footfalls").EnumerateObject().Select(c => c.Name).Order(StringComparer.Ordinal), clips.EnumerateObject().Select(c => c.Value.GetProperty("animation").GetString()!).Order(StringComparer.Ordinal));
    }

    // ------------------------------------------------------------------------------------------------------------ the rider

    [Fact]
    public void TheRiderHasAPoseForWhateverTheAnimalShows()
    {
        var poses = RiderPose.Clips.Where(c => AirLooks.IsSeat(c.Name)).ToDictionary(c => c.Name, c => c.Clip);
        var packed = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => Path.GetFileName(e.GetProperty("file").GetString()!).StartsWith("clip_rider_saddle_air_", StringComparison.Ordinal))
            .ToDictionary(e => Path.GetFileNameWithoutExtension(e.GetProperty("file").GetString()!)["clip_rider_".Length..], e => e.GetProperty("guid").GetString()!);
        Assert.Equal(packed.OrderBy(p => p.Key, StringComparer.Ordinal), poses.OrderBy(p => p.Key, StringComparer.Ordinal));
        var asked = new HashSet<string>();
        foreach (var look in AirLooks.All)
            foreach (var (turn, climb) in from t in new[] { -1, -.5, 0, .5, 1 } from c in new[] { -1, -.5, 0, .5, 1 } select (t, c))
                asked.Add(AirLooks.Seat(look, turn, climb, RiderPose.Sit));
        Assert.Equal(poses.Keys.Order(StringComparer.Ordinal), asked.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(nameof(AirLook.Glide), 0, 0, "saddle", 0, "glide")]
    [InlineData(nameof(AirLook.Glide), .3, 0, "saddle_air_glide", 0, "glide")]                     // not yet
    [InlineData(nameof(AirLook.Glide), .45, 0, "saddle_air_glide", 0, "glide_right")]
    [InlineData(nameof(AirLook.Glide), .3, 0, "saddle_air_glide_right", 0, "glide_right")]         // still
    [InlineData(nameof(AirLook.Glide), -.3, 0, "saddle_air_glide_right", 0, "glide")]
    [InlineData(nameof(AirLook.Glide), -.5, -.9, "saddle_air_glide_left", 0, "glide_down")]        // the steeper one wins
    [InlineData(nameof(AirLook.Glide), 0, .4, "saddle_air_glide_up", 0, "glide_up")]
    [InlineData(nameof(AirLook.Flap), 1, 0, "saddle_air_flap", .4, "flap")]                        // in the middle of the loop: later
    [InlineData(nameof(AirLook.Flap), 1, 0, "saddle_air_flap", 2.11, "flap_right")]                // as it begins again
    [InlineData(nameof(AirLook.Flap), 1, 0, "saddle_air_glide", .4, "flap_right")]                 // out of another look at once
    [InlineData(nameof(AirLook.Harder), 0, 0, "saddle_air_flap", .1, "hard")]                      // a link: where it leads
    [InlineData(nameof(AirLook.ReinIn), 0, -1, "saddle_air_glide_down", 0, "brake")]
    [InlineData(nameof(AirLook.Tuck), 0, -1, "saddle_air_glide_down", 0, "stoop")]                 // into the fast dive: down on the neck at once
    [InlineData(nameof(AirLook.Stoop), .5, -1, "saddle_air_stoop", 1, "stoop_right")]
    [InlineData(nameof(AirLook.Stoop), 0, 0, "saddle_air_stoop", 1, "stoop")]
    [InlineData(nameof(AirLook.Unfurl), 0, -.6, "saddle_air_stoop", 0, "glide_down")]
    [InlineData(nameof(AirLook.SurgeUp), 1, 1, "saddle_air_glide_up", 0, "surge")]
    [InlineData(nameof(AirLook.SurgeAgain), 0, 0, "saddle_air_surge", 0, "again")]
    [InlineData(nameof(AirLook.HitAir), -1, 0, "saddle_air_flap_left", .5, "struck")]              // thrown at once, not with the next beat
    [InlineData(nameof(AirLook.HitAirAgain), 0, 1, "saddle_air_struck", 0, "struck_again")]
    [InlineData(nameof(AirLook.Crash), 1, -1, "saddle_air_stoop", 0, "crash")]
    [InlineData(nameof(AirLook.CrashDown), 0, 0, "saddle_air_hover", 0, "crash_down")]
    [InlineData(nameof(AirLook.WaterOff), 1, 1, "saddle_swim", 0, "wateroff")]
    [InlineData(nameof(AirLook.WaterIn), 0, -1, "saddle_air_glide_down", 0, "waterin")]
    [InlineData(nameof(AirLook.LeapFly), 1, 0, "saddle_leap", 0, "leap")]
    [InlineData(nameof(AirLook.RollLeft), 1, 0, "saddle_air_glide_right", 0, "roll_left")]        // by its side, whatever the turn is
    [InlineData(nameof(AirLook.RollRight), 0, -1, "saddle_air_stoop", 0, "roll_right")]
    [InlineData(nameof(AirLook.TakeOff), 1, 1, "saddle", 0, "takeoff")]
    public void TheRiderSitsAsTheAnimalFlies(string look, double turn, double climb, string now, double since, string seat) =>
        Assert.Equal(AirLooks.Seats + seat, AirLooks.Seat(Enum.Parse<AirLook>(look), turn, climb, now, since));

    [Fact]
    public void ABowIsDrawnInTheAirFromTheSeatOfAHorseThatStands()
    {
        var aim = new AimSeat();
        aim.Step(new(.03, "saddle_air_glide", AimArms.None, 0, 0));
        Assert.Null(aim.Body);
        aim.Step(new(.03, "saddle_air_glide", AimArms.Bow, 0, 0));
        Assert.Equal((AimSeat.Seats, AimSeat.Hold(AimArms.Bow, 0, 0)), (aim.Body, aim.Held));
        aim.Step(new(.03, "saddle_air_flap_left", AimArms.Bow, 0, 0));
        Assert.Equal(AimSeat.Seats, aim.Body);
        aim.Step(new(.03, "saddle_air_flap_left", AimArms.None, 0, 0));
        Assert.Null(aim.Body);
    }

    // ------------------------------------------------------------------------------------------------------------ the lean

    [Fact]
    public void ALinkLeansFromTheOneLookIntoTheOther()
    {
        Assert.Equal(AirLooks.Lean(AirLook.Glide, .5, -.5), AirLooks.Lean(AirLook.ReinIn, .5, -.5, 0));
        Assert.Equal(AirLooks.Lean(AirLook.Brake, .5, -.5), AirLooks.Lean(AirLook.ReinIn, .5, -.5, 5));
        foreach (var (turn, climb) in new[] { (0.0, 0.0), (.5, -.5), (-1, -1) })     // glide and fast dive lean alike, so the way between them changes no order
            Assert.All(new[] { 0, .4, .9 }, since => Assert.Equal(AirLooks.Lean(AirLook.Glide, turn, climb), AirLooks.Lean(AirLook.Tuck, turn, climb, since)));
        Assert.Equal((0, 0), AirLooks.Lean(AirLook.LeapFly, 1, 1, 0));                          // on the ground the horse is level
        Assert.Equal(AirLooks.Lean(AirLook.Flap, 1, 1), AirLooks.Lean(AirLook.LeapFly, 1, 1, .8));
        Assert.Equal((0, 0), AirLooks.Lean(AirLook.TakeOff, 1, 1));
        Assert.Equal((-15, 22), AirLooks.Lean(AirLook.Glide, .5, -17 / 36.0) is var (nose, roll) ? (Math.Round(nose), Math.Round(roll)) : default);
    }

    [Fact]
    public void AStrongBeatCanFollowAnother()
    {
        Assert.Equal((AirLook.SurgeUp, AirLook.SurgeAgain, AirLook.SurgeUp), (AirLooks.Surge(AirLook.Glide), AirLooks.Surge(AirLook.SurgeUp), AirLooks.Surge(AirLook.SurgeAgain)));
        var (one, two) = (AirLooks.Of(AirLook.SurgeUp), AirLooks.Of(AirLook.SurgeAgain));
        Assert.NotEqual(one.Id, two.Id);
        Assert.Equal((one.Seconds, one.BlendIn, one.GoOverAt), (two.Seconds, two.BlendIn, two.GoOverAt));
        Assert.True(one.BlendIn < AirLooks.SurgePressesTo && AirLooks.SurgePressesFrom <= .15 && AirLooks.SurgePressesAt <= .4, "it may swell, but it has to answer the key");
        Assert.True(AirLooks.SurgeAgainAfter < one.GoOverAt, "the second press comes before the first beat has gone over into flapping");
    }

    [Fact]
    public void ABeatsPushSwellsAndDiesAwayWithTheWings()
    {
        Assert.Equal((0, 0, 1), (AirLooks.Pressed(AirLook.SurgeUp, 0), AirLooks.Pressed(AirLook.SurgeUp, AirLooks.SurgePressesFrom), AirLooks.Pressed(AirLook.SurgeAgain, AirLooks.SurgePressesTo)));
        Assert.Equal(.5, AirLooks.Pressed(AirLook.SurgeUp, AirLooks.SurgePressesAt), 6);
        Assert.Equal(AirLooks.Pressed(AirLook.SurgeUp, .3), AirLooks.Pressed(AirLook.LeapFly, .3 + AirLooks.LeapPressesLater), 6);
        Assert.Equal(1, AirLooks.Pressed(AirLook.Flap, 0));
        for (var (t, before, step) = (0.0, 0.0, 0.0); t < .8; t += 1 / 60.0)
        {
            var now = AirLooks.Pressed(AirLook.SurgeUp, t);
            Assert.InRange(now - before, 0, .07);                               // in no step more than a fifteenth of it
            Assert.InRange(Math.Abs(now - before - step), 0, .014);             // and no edge where it begins or ends
            (step, before) = (now - before, now);
        }
        Assert.True(AirLooks.SurgePressesTo < AirLooks.SurgeGlidesFrom && AirLooks.SurgeGlidesFrom < AirLooks.SurgeAgainAfter, "no beat is broken off while it presses");
    }

    [Fact]
    public void ABlowCanFollowAnotherButDisturbsNoDiveAndNoRoll()
    {
        Assert.Equal((AirLook.HitAir, AirLook.HitAirAgain, AirLook.HitAir), (AirLooks.Hit(AirLook.Glide), AirLooks.Hit(AirLook.HitAir), AirLooks.Hit(AirLook.HitAirAgain)));
        var (one, two) = (AirLooks.Of(AirLook.HitAir), AirLooks.Of(AirLook.HitAirAgain));
        Assert.NotEqual(one.Id, two.Id);
        Assert.Equal((one.Seconds, one.BlendIn, one.GoOverAt), (two.Seconds, two.BlendIn, two.GoOverAt));
        Assert.True(one.BlendIn <= .1, "a blow that comes slowly is none");
        Assert.True(one.BlendIn < AirLooks.HitCaughtAt && AirLooks.HitCaughtAt < AirLooks.HitAgainAfter && AirLooks.HitAgainAfter < one.GoOverAt);
        AirLook[] not = [AirLook.Stoop, AirLook.Tuck, AirLook.Unfurl, AirLook.RollLeft, AirLook.RollRight, AirLook.SurgeUp, AirLook.SurgeAgain, AirLook.LeapFly, AirLook.TakeOff, AirLook.Landing, AirLook.TakeOffRun, AirLook.TouchDownRun, AirLook.Crash, AirLook.CrashDown, AirLook.WaterOff, AirLook.WaterIn];
        Assert.Equal(not.Order(), AirLooks.All.Where(l => !AirLooks.ShowsHit(l)).Order());
    }

    [Fact]
    public void OutOfTheWaterItBeatsLikeForAKeyAndIntoItNoLeanIsOrdered()
    {
        var (off, into) = (AirLooks.Of(AirLook.WaterOff), AirLooks.Of(AirLook.WaterIn));
        Assert.False(off.Loops || into.Loops);
        Assert.Equal(AirLook.Flap, off.Into);
        Assert.Equal((0, 0), AirLooks.Lean(AirLook.WaterOff, 1, 1, 0));      // a swimming horse has none
        Assert.Equal((0, 0), AirLooks.Lean(AirLook.WaterIn, 1, -1, .2));
        Assert.Equal(AirLooks.Pressed(AirLook.SurgeUp, .38), AirLooks.Pressed(AirLook.WaterOff, .38 + AirLooks.WaterPressesLater), 9);
        Assert.True(into.Seconds > into.GoOverAt + 1, "the game may take its time until it says that the horse swims");
    }

    [Fact]
    public void ACrashSkidsAtSpeedAndStandsAgainAtTheEnd()
    {
        Assert.Equal((AirLook.Crash, AirLook.Crash, AirLook.CrashDown, AirLook.CrashDown), (AirLooks.CrashOf(20, 3), AirLooks.CrashOf(25, 25), AirLooks.CrashOf(10, 30), AirLooks.CrashOf(3, 1)));
        foreach (var look in new[] { AirLook.Crash, AirLook.CrashDown })
        {
            var state = AirLooks.Of(look);
            Assert.False(state.Loops);
            Assert.True(state.BlendIn < AirLooks.CrashHits, "a body that hits the ground doesn't come down softly");
            Assert.Equal(AirLooks.CrashStands, state.GoOverAt, 6);
            Assert.True(state.Seconds > state.GoOverAt + .4, "a step that is late may not show the crash again");
            Assert.Equal((0, 0), AirLooks.Lean(look, 1, -1, .2));      // it lies on the ground: no lean is ordered
        }
        Assert.Equal(0, AirLooks.Slid(AirLook.CrashDown, 5, 1));
        Assert.InRange((AirLooks.Slid(AirLook.Crash, 16, .01) - AirLooks.Slid(AirLook.Crash, 16, 0)) / .01, 15, 16.001);      // it goes on as fast as it came
        Assert.InRange(AirLooks.Slid(AirLook.Crash, 16, 9), 3, 3.5);
        Assert.Equal(AirLooks.SlideMost, AirLooks.Slid(AirLook.Crash, 45, AirLooks.SlideSeconds), 6);
    }

    [Fact]
    public void ARollGoesOnceRoundAndLeansLikeTheGlide()
    {
        Assert.Equal((AirLook.RollLeft, AirLook.RollRight), (AirLooks.Roll(-1), AirLooks.Roll(1)));
        foreach (var look in new[] { AirLook.RollLeft, AirLook.RollRight })
        {
            var (state, made) = (AirLooks.Of(look), Flight.GetProperty("moves").GetProperty(AirLooks.Of(look).Name));
            Assert.Equal((AirLook.Glide, made.GetProperty("side").GetInt32()), (state.Into!.Value, state.Side));
            Assert.All(Table(made.GetProperty("turned")), r => Assert.Equal(360 * state.Side * r[1], AirLooks.Turned(look, r[0]), .05));
            Assert.Equal((0, 360 * state.Side), (AirLooks.Turned(look, 0), AirLooks.Turned(look, 5)));
            Assert.True(state.GoOverAt < state.Seconds - .3, "no time to be late");
            foreach (var (turn, climb) in new[] { (0.0, 0.0), (.5, -.5), (-1, 1) }) Assert.Equal(AirLooks.Lean(AirLook.Glide, turn, climb), AirLooks.Lean(look, turn, climb, .4));
        }
    }

    [Fact]
    public void ALeanTurnsTheAnimalAboutItsMiddle()
    {
        Assert.Equal(Vector3.Zero, AirLooks.Offset(0, 0));
        var up = AirLooks.Offset(30, 0);                                  // the nose goes up, so the middle would go back
        Assert.True(up is { X: 0, Z: > .8f and < 1f }, $"{up}");
        var right = AirLooks.Offset(0, 40);                               // over to the right: the middle would go right
        Assert.True(right.X is < -1.1f and > -1.2f, $"{right}");
        Assert.All(new[] { up, right }, o => Assert.Equal(0, o.Y));
    }

    /// <summary>Not at their highest: there, and at their lowest, the change into the glide pulls at the tips the most; at .9 of a beat it is one of the gentlest.</summary>
    [Theory]
    [InlineData(0, false), InlineData(.7, false), InlineData(.9, true), InlineData(.99, false), InlineData(1.9, true)]          // parts of a beat
    public void AFlappingLookIsLeftWhileTheWingsRiseToLevel(double beats, bool may) => Assert.Equal(may, AirLooks.Of(AirLook.Flap).MayLeave(beats * AirLooks.Of(AirLook.Flap).BeatSeconds));

    // ------------------------------------------------------------------------------------------------------------ a flyer with less

    private static readonly AirLook[] Must = [AirLook.Glide, AirLook.Flap, AirLook.TakeOff, AirLook.Landing, AirLook.TakeOffRun, AirLook.TouchDownRun, AirLook.Crash, AirLook.CrashDown];

    /// <summary>A flyer like the pegasus, but without these roles.</summary>
    private static Mount Without(params string[] roles) => Mount.Read("mule", key => key != "mule" ? Mounts.Files().GetValueOrDefault(key)
        : """{"key": "mule", "like": "pegasus", "order": 9, "coats": [{"key": "dun"}], "parts": {"flies": {"looks": {"roles": {ROLES}}}}}"""
            .Replace("ROLES", string.Join(", ", roles.Select(role => $"\"{role}\": false")), StringComparison.Ordinal));

    [Theory]
    [InlineData("glide"), InlineData("flap"), InlineData("takeoff"), InlineData("landing"), InlineData("takeoff_run"), InlineData("touchdown_run"), InlineData("crash"), InlineData("crash_down")]
    public void AFlyerWithoutWhatItMustHaveIsRefused(string role) =>
        Assert.Contains($"roles.{role} is missing", Assert.Throws<MountFileException>(() => Without(role)).Message);

    [Fact]
    public void ALinkWithoutItsEndsIsRefused()
    {
        Assert.Contains("roles.tuck is a link without its into: there is no stoop", Assert.Throws<MountFileException>(() => Without("stoop")).Message);
        Assert.Contains("roles.hover_off is a link without its from: there is no hover", Assert.Throws<MountFileException>(() => Without("hover")).Message);
    }

    /// <summary>The numbers that belong to looks a flyer may leave out, and its hind legs that hang.</summary>
    private static readonly string[] OfTheOtherLooks =
    [
        "hover_turn_rate", "hover_rise", "hover_sink", "hover_brakes_over", "surge_presses_from", "surge_presses_at", "surge_presses_to", "surge_again_after", "surge_glides_from",
        "leap_presses_later", "water_presses_later", "beat_ends_below", "boost_presses_in_harder", "boost_presses_in_flap_hard", "hit_caught_at", "hit_again_after",
        "tucked", "stoops_at", "stoops_still", "stoops_down", "stoops_down_still", "hind_legs",
    ];

    /// <summary>The pegasus with its own file changed where it says how it looks in the air (parts.flies.looks).</summary>
    private static Mount Rewritten(Action<JsonObject> change, Action<JsonObject>? rider = null)
    {
        var file = JsonNode.Parse(Mounts.Files()["pegasus"])!;
        change(file["parts"]!["flies"]!["looks"]!.AsObject());
        rider?.Invoke(file["rider"]!.AsObject());
        return Mount.Read("pegasus", key => key == "pegasus" ? file.ToJsonString() : Mounts.Files().GetValueOrDefault(key));
    }

    [Theory]
    [InlineData("hover_turn_rate"), InlineData("surge_presses_at"), InlineData("surge_glides_from"), InlineData("boost_presses_in_harder"), InlineData("hit_caught_at"), InlineData("stoops_at"), InlineData("slide_seconds")]
    public void ANumberOfALookItHasMustBeSaid(string name) =>
        Assert.Contains($"flies.looks.{name} is missing", Assert.Throws<MountFileException>(() => Rewritten(looks => Assert.True(looks.Remove(name)))).Message);

    /// <summary>A wild one's body, also after it was tamed, has a graph without the layer of the hind legs. All else it shows is the same.</summary>
    [Fact]
    public void AWildOnesGraphIsToldNothingOfItsHindLegs()
    {
        AirShow tame = new(Pegasus), wild = new(Pegasus, wild: true);
        foreach (var show in new[] { tame, wild }) show.Take(AirLook.Glide, 0.5, 10);
        for (var i = 0; i < 30; i++)
        {
            var (one, other) = (tame.Move(1 / 30.0, i), wild.Move(1 / 30.0, i));
            Assert.NotNull(one.Hind);
            Assert.Null(other.Hind);
            Assert.Equal(one with { Hind = null }, other);
        }
    }

    /// <summary>Its file says the eight looks it must have and no number of any other: it is read, and it flies on numbers that are all numbers.</summary>
    [Fact]
    public void AFlyerWithOnlyWhatItMustHaveShowsNothingElse()
    {
        // Only an animal that soars has a look of its own for that.
        Assert.All(Enum.GetValues<AirLook>().Except([AirLook.Soar]), look => Assert.Equal(look, Pegasus.Shows(look)));
        Assert.Equal(AirLook.Glide, Pegasus.Shows(AirLook.Soar));
        var mule = Rewritten(file =>
        {
            foreach (var name in OfTheOtherLooks) Assert.True(file.Remove(name), name);
            var roles = file["roles"]!.AsObject();
            string[] must = ["glide", "flap", "takeoff", "landing", "takeoff_run", "touchdown_run", "crash", "crash_down"];
            foreach (var role in roles.Select(one => one.Key).Except(must).ToArray()) roles.Remove(role);
        }, rider => Assert.True(rider.Remove("bare_air"))); // the leans of seats it hasn't
        var looks = mule.Air!.Looks;
        Assert.Null(looks.Hind);
        Assert.Equal(Must.Order(), looks.All.Order());
        Assert.False(looks.Surges);
        var (show, seats) = (new AirShow(looks), looks.RiderSeats.ToArray());

        void Had(in AirPicture picture)
        {
            Assert.Contains(picture.Look, Must);
            Assert.Equal(looks.Of(picture.Look).Id, picture.State);
            Assert.Contains(picture.Seat, seats);
            Assert.True(double.IsFinite(picture.Turn) && double.IsFinite(picture.Climb) && float.IsFinite(picture.Lean.LengthSquared()) && float.IsFinite(picture.Aside.LengthSquared()), $"{picture}");
        }
        foreach (var first in Enum.GetValues<AirLook>())
            foreach (var then in Enum.GetValues<AirLook>())
            {
                Assert.Contains(looks.Shows(then), Must);
                show.Take(first, 0.5, 10);
                Had(show.Move(1 / 30.0));
                show.Go(then);
                Had(show.Move(1 / 30.0));
            }

        // And through a flight in which everything is asked for, with the links between the looks and without.
        var body = new Flying(mule.Air.Wings);
        body.Take(0, 18, 0, 0, leaps: 4);       // out of a leap, whose push has no beat to go by
        show.Take(AirLook.Glide, 0, 0);
        var (random, wish, dt) = (new Random(7), default(AirWish), 1 / 30.0);
        for (var i = 0; i < 9000; i++)
        {
            if (i % 40 == 0) wish = new(random.Next(-1, 2), random.Next(-1, 2), random.Next(2) == 0, false, random.Next(2) == 0, 0, null, random.Next(-60, 61));
            var now = wish with { Beats = random.Next(30) == 0, Rolls = random.Next(60) == 0 ? random.Next(2) * 2 - 1 : 0 };
            body.Step(new AirStep(dt, now, true));
            Assert.True(float.IsFinite(body.Velocity.LengthSquared()), $"step {i}: {body.Velocity}");
            Had(show.Fly(dt, body, now, 0, simple: i % 2000 > 1500));
        }
    }
}
