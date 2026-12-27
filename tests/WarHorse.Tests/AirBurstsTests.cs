// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the wings do to the air and to the ground: <see cref="AirBursts"/> on each screen, <see cref="AirDust"/> on the server.</summary>
public sealed class AirBurstsTests
{
    private static readonly EntityId Pegasus = new(77);
    private static readonly AirLooks AirLooks = Mounts.Find("pegasus")!.Air!.Looks;
    private static readonly AirMarks Marks = Mounts.Find("pegasus")!.Air!.Marks;
    private static readonly string Press = Marks.Press!.Look, Flash = Marks.Flash!.Look, Loose = Marks.Loose!.Look, Breath = Marks.Breath!.Look;
    private static readonly GroundMarks Ground = Marks.Ground!;
    private static readonly string Wash = Ground.Wash!.Look, Spray = Ground.Spray!.Look, Blast = Ground.Blast!.Look, Crash = Ground.Crash!.Look,
        Turf = Ground.Turf!.Look, Splash = Ground.Splash!.Look, Drips = Ground.Drips!.Look;

    private sealed class Screen : IBurstPlayer
    {
        internal readonly List<(string Look, double Speed, double Count)> Played = [];
        internal int Strokes;
        public void Stroke(EntityId pegasus, IReadOnlyList<string> cues) => Strokes++;
        public void Burst(AirEffect effect, EntityId pegasus, double speed, double count)
        {
            Assert.Equal(Pegasus, pegasus);
            Played.Add((effect.Look, speed, count));
        }
    }

    /// <summary>Shows the looks one after the other, 60 steps a second.</summary>
    private static Screen Fly(EffectsAmount amount, double metres, double speed, params (AirLook? Look, double Seconds)[] looks) => Fly(FlightFeel.Full, amount, metres, speed, looks);

    private static Screen Fly(FlightFeel feel, EffectsAmount amount, double metres, double speed, params (AirLook? Look, double Seconds)[] looks)
    {
        var screen = new Screen();
        var bursts = new AirBursts(screen, Pegasus, Marks);
        var now = 100.0;
        foreach (var (look, seconds) in looks)
            for (var i = 0; i < seconds * 60; i++) bursts.Step(now += 1 / 60.0, look, speed, metres, amount, feel);
        return screen;
    }

    [Fact]
    public void EveryStrongBeatPressesTheAirOnce()
    {
        var seen = Fly(EffectsAmount.Full, 8, 18, (AirLook.Glide, 1), (AirLook.SurgeUp, AirLooks.SurgeAgainAfter), (AirLook.SurgeAgain, 1.4), (AirLook.Flap, 2));
        Assert.Equal([(Press, 18.0, 1.0), (Press, 18, 1)], seen.Played);
        Assert.Equal([(Press, 12.0, 1.0)], Fly(EffectsAmount.Full, 8, 12, (null, 1), (AirLook.LeapFly, 1.5), (AirLook.Flap, 1)).Played);
        Assert.Empty(Fly(EffectsAmount.Full, 8, 18, (AirLook.Glide, 1), (AirLook.SurgeUp, .2), (AirLook.Glide, 1)).Played);        // it was broken off before the wings came down
    }

    [Fact]
    public void InTheHoverEveryBeatPushesALittleAirDown()
    {
        var seen = Fly(EffectsAmount.Full, 8, 0, (AirLook.Brake, 1), (AirLook.Hover, 8 * AirLooks.Of(AirLook.Hover).BeatSeconds));
        Assert.Equal(Enumerable.Repeat((Breath, 0.0, 1.0), 8), seen.Played);
        Assert.Empty(Fly(EffectsAmount.Full, 40, 0, (AirLook.Hover, 4)).Played);
        Assert.Empty(Fly(EffectsAmount.Off, 8, 0, (AirLook.Hover, 4)).Played);
    }

    [Fact]
    public void WingsThatOpenOutOfAFastDiveTearTheAir()
    {
        Assert.Equal([(Flash, 40.0, 1.0)], Fly(EffectsAmount.Full, 8, 40, (AirLook.Glide, 1), (AirLook.Tuck, 1), (AirLook.Stoop, 2), (AirLook.Unfurl, 1.2), (AirLook.Glide, 1)).Played);
        Assert.Empty(Fly(EffectsAmount.Full, 8, 24, (AirLook.Stoop, 2), (AirLook.Unfurl, 1)).Played);
        Assert.Empty(Fly(EffectsAmount.Full, 8, 40, (AirLook.Stoop, 2), (null, 1)).Played);                                         // into the ground: that is no opening
        Assert.Empty(Fly(EffectsAmount.Full, 8, 40, (AirLook.Stoop, 2), (AirLook.Unfurl, Marks.FlashAt - .1)).Played);          // the wings are still closed
    }

    [Fact]
    public void FartherAwayThereIsLessAndTheServersAmountCounts()
    {
        (AirLook?, double)[] beat = [(AirLook.SurgeUp, 1)];
        Assert.Equal(.5, Assert.Single(Fly(EffectsAmount.Full, 50, 18, beat).Played).Count);
        Assert.Empty(Fly(EffectsAmount.Full, 90, 18, beat).Played);
        Assert.Equal(.5, Assert.Single(Fly(EffectsAmount.Reduced, 8, 18, beat).Played).Count);
        Assert.Empty(Fly(EffectsAmount.Off, 8, 18, beat).Played);
    }

    [Fact]
    public void TheAirRushesPastWhoSitsOnItFrom22OnAndAllOfItAt45()
    {
        double At(double speed, double metres = 8, EffectsAmount amount = EffectsAmount.Full) => Marks.Rushes(AirLook.Glide, speed, metres, amount);
        Assert.Equal((0, 1), (At(22), At(45)));
        Assert.InRange(At(31), .45, .65);                       // the boost: seen well, and there is a lot more to come
        Assert.True(At(23) < At(31) && At(31) < At(38) && At(38) < At(44));
        Assert.Equal(0, At(45, metres: 30));                    // somebody else's
        Assert.Equal((.5, 0), (At(45, amount: EffectsAmount.Reduced), At(45, amount: EffectsAmount.Off)));
        Assert.Equal(0, Marks.Rushes(null, 45, 8, EffectsAmount.Full));
        Assert.Equal((1, 0), (Marks.Vapours(AirLook.Stoop, 40, 8, EffectsAmount.Full), Marks.Vapours(AirLook.Glide, 40, 8, EffectsAmount.Full)));
        Assert.Equal(0, Marks.Vapours(AirLook.Stoop, 25, 8, EffectsAmount.Full));                                             // no vapour before the dive is fast
    }

    // ------------------------------------------------------------------------------------------------------------ the boost

    /// <summary>The boost has a beginning: with its first stroke, and with no other beat of it.</summary>
    [Fact]
    public void ABoostBeginsWithOneStrokeAndTheNextBeatsAreAsAlways()
    {
        foreach (var (before, boost) in new[] { (AirLook.Flap, AirLook.Harder), (AirLook.Glide, AirLook.FlapHard) })
        {
            var seen = Fly(EffectsAmount.Full, 8, 24, (before, 1), (boost, 1), (AirLook.FlapHard, 8));
            Assert.Equal([(Press, 24.0, 1.0), (Flash, 24, 1)], seen.Played);
            Assert.Equal(1, seen.Strokes);
        }
        // With the stroke, and not with the key.
        var early = AirLooks.BoostPressesAt(AirLook.FlapHard) - Marks.Ahead;
        Assert.Empty(Fly(EffectsAmount.Full, 8, 24, (AirLook.Glide, 1), (AirLook.FlapHard, early - .05)).Played);
        Assert.NotEmpty(Fly(EffectsAmount.Full, 8, 24, (AirLook.Glide, 1), (AirLook.FlapHard, early + .05)).Played);
        Assert.Equal(0, Fly(EffectsAmount.Full, 8, 24, (AirLook.Glide, 1), (AirLook.FlapHard, .2), (AirLook.Glide, 2)).Strokes);     // let go before the wings came down
    }

    [Fact]
    public void WhoPlaysWithTheBoostGetsNoStorm()
    {
        (AirLook?, double)[] again = [(AirLook.FlapHard, .8), (AirLook.Glide, .4), (AirLook.FlapHard, .8), (AirLook.Glide, .4)];
        Assert.Equal(1, Fly(EffectsAmount.Full, 8, 24, again).Strokes);
        Assert.Equal(2, Fly(EffectsAmount.Full, 8, 24, [.. again, (AirLook.Glide, Marks.BoostAgain), (AirLook.FlapHard, .8)]).Strokes);
    }

    /// <summary>Lines shoot past for half a second; not at all for who wants it calm. What is heard is no effect: it stays.</summary>
    [Fact]
    public void TheLinesOfABoostAreGoneInHalfASecond()
    {
        double At(double since, EffectsAmount amount = EffectsAmount.Full) => Marks.Gusts(since, amount);
        Assert.Equal((0, 1, 0), (At(-.01), At(.15), At(Marks.GustSeconds)));
        Assert.True(At(0) > AirTrail.Seen);                                                       // the effect begins at once, not a step later
        Assert.True(At(.3) > At(.4) && At(.4) > At(.48));
        Assert.Equal((.5, 0), (At(.15, EffectsAmount.Reduced), At(.15, EffectsAmount.Off)));
        Assert.Equal(0, At(double.PositiveInfinity));
        (AirLook?, double)[] boost = [(AirLook.Glide, 1), (AirLook.FlapHard, 1)];
        Assert.Equal([Press], Fly(FlightFeel.Calm, EffectsAmount.Full, 8, 24, boost).Played.Select(p => p.Look));
        Assert.Empty(Fly(FlightFeel.Off, EffectsAmount.Full, 8, 24, boost).Played);
        Assert.Empty(Fly(FlightFeel.Full, EffectsAmount.Off, 8, 24, boost).Played);
        Assert.Equal((1, 1), (Fly(FlightFeel.Off, EffectsAmount.Full, 8, 24, boost).Strokes, Fly(FlightFeel.Full, EffectsAmount.Off, 8, 24, boost).Strokes));
    }

    /// <summary>The stroke that code adds is the beat the clip has at that moment, and both are in the package.</summary>
    [Fact]
    public void TheFirstStrokeIsTheClipsOwnBeatOnceMore()
    {
        using var recipe = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var steps = recipe.RootElement.GetProperty("steps").EnumerateArray().ToArray();
        var cues = steps.Where(s => s.GetProperty("op").GetString() == "cue").Select(s => s.GetProperty("name").GetString()).ToArray();
        Assert.All(Marks.Stroke, cue => Assert.Contains(cue, cues));
        var clips = steps.Where(s => s.GetProperty("op").GetString() == "clips").SelectMany(s => s.GetProperty("clips").EnumerateObject()).Where(c => c.Name.StartsWith("pegasus.", StringComparison.Ordinal)).ToDictionary(c => c.Name, c => c.Value);     // every animal's rider has clips of the same names, with ids of their own
        foreach (var (clip, look) in new[] { ("pegasus.harder.once", AirLook.Harder), ("pegasus.flap_hard", AirLook.FlapHard) })
        {
            var beats = clips[clip].GetProperty("events").EnumerateArray().Where(e => Marks.Stroke.Contains(e.TryGetProperty("comment", out var c) ? c.GetString() : null)).Select(e => e.GetProperty("at").GetDouble()).ToArray();
            Assert.InRange(AirLooks.BoostPressesAt(look) - Marks.Ahead - beats.Min(), -.05, .05);      // heard as one
        }
    }

    /// <summary>
    /// The graph sends the beats of a look until the next one is half there. In a boost that is up to a moment before the strong beat for a key: the one before is
    /// silent then, and only then.
    /// </summary>
    [Fact]
    public void AStrongBeatIsHeardAlone()
    {
        var (bursts, now) = (new AirBursts(new Screen(), Pegasus, Marks), 100.0);
        double Silent(AirLook look, double seconds)
        {
            var silent = 0;
            for (var i = 0; i < seconds * 60; i++)
            {
                bursts.Step(now += 1 / 60.0, look, 24, 8, EffectsAmount.Full, FlightFeel.Full);
                if (bursts.Alone(now)) silent++;
            }
            return silent / 60.0;
        }
        Assert.Equal(0, Silent(AirLook.FlapHard, 2));
        Assert.Equal(Marks.Alone, Silent(AirLook.SurgeUp, 1), 0.02);
        Assert.Equal(Marks.Alone, Silent(AirLook.SurgeAgain, 1), 0.02);
        Assert.Equal(0, Silent(AirLook.Harder, 1));
        // Long enough for all that the look before may still send, and over as the strong one comes; that one is never touched.
        var beats = ClipBeats("pegasus.surge_up");
        Assert.All(beats, b => Assert.StartsWith("wing-strong", b.Cue));
        Assert.InRange(Marks.Alone, AirLooks.Of(AirLook.SurgeUp).BlendIn / 2, beats.Min(b => b.At));
        Assert.Empty(Marks.Hushed.Where(c => c.StartsWith("wing-strong", StringComparison.Ordinal)));
        string[] others = [.. new[] { "pegasus.flap_hard", "pegasus.flap", "pegasus.hover" }.SelectMany(ClipBeats).Select(b => b.Cue).Distinct()];
        Assert.Equal(others.Order(), Marks.Hushed.Order());

        static (string Cue, double At)[] ClipBeats(string clip)
        {
            using var recipe = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
            return [.. recipe.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "clips").SelectMany(s => s.GetProperty("clips").EnumerateObject())
                .Where(c => c.Name == clip || c.Name == clip + ".once").SelectMany(c => c.Value.GetProperty("events").EnumerateArray())
                .Select(e => (Cue: e.TryGetProperty("comment", out var n) ? n.GetString() ?? "" : "", At: e.GetProperty("at").GetDouble())).Where(e => e.Cue.StartsWith("wing-", StringComparison.Ordinal))];
        }
    }

    private sealed class Edge : IScreenEdge
    {
        internal readonly List<double> Begun = [];
        internal readonly List<(uint Edge, double Strength)> Turned = [];
        internal int Ended;
        internal bool Works = true;
        public ScreenHandle Begin(double strength)
        {
            Begun.Add(strength);
            return Works ? new ScreenHandle((uint)Begun.Count) : ScreenHandle.None;
        }
        public void Turn(ScreenHandle edge, double strength) => Turned.Add((edge.Value, strength));
        public void End(ScreenHandle edge) => Ended++;
    }

    [Fact]
    public void TheEdgesOfThePictureDarkenOnlyOnTheOwnRideAndOnlyInFull()
    {
        double At(AirLook? look, bool own = true, EffectsAmount amount = EffectsAmount.Full, FlightFeel feel = FlightFeel.Full) => AirBurst.Edges(look, own, amount, feel);
        Assert.Equal((1, 1, 0, 0), (At(AirLook.Harder), At(AirLook.FlapHard), At(AirLook.Flap), At(null)));
        Assert.Equal((0, .5, 0), (At(AirLook.Harder, own: false), At(AirLook.Harder, amount: EffectsAmount.Reduced), At(AirLook.Harder, amount: EffectsAmount.Off)));
        Assert.Equal((0, 0), (At(AirLook.Harder, feel: FlightFeel.Calm), At(AirLook.Harder, feel: FlightFeel.Off)));
    }

    [Fact]
    public void TheEdgesAreBegunOnceAndNeverStay()
    {
        var screen = new Edge();
        var edge = new BoostEdge(screen);
        var now = 10.0;
        void For(double seconds, double strength)
        {
            for (var i = 0; i < seconds * 60; i++) edge.Step(now += 1 / 60.0, strength);
        }

        For(1, 0);
        Assert.Empty(screen.Begun);
        For(5, 1);
        Assert.Equal((1.0, 0), (Assert.Single(screen.Begun), screen.Ended));
        For(1, 0);
        Assert.Equal((1, 1), (screen.Begun.Count, screen.Ended));
        For(BoostEdge.Longest * 2, 1);                                                               // it would end by itself: a long boost begins it anew before that
        Assert.InRange(screen.Begun.Count, 3, 4);
        edge.End();
        Assert.Equal(screen.Begun.Count, screen.Ended);
        Assert.InRange(LiveEdge.Look.Vignette!.Amount!.Value, .1f, .35f);                           // it lies over the game's own HUD
        Assert.Equal((float)BoostEdge.Longest, LiveEdge.Look.Seconds);

        var deaf = new Edge { Works = false };
        edge = new BoostEdge(deaf);
        For(10, 1);
        Assert.InRange(deaf.Begun.Count, 4, 6);                                                      // where Kiln can't, it isn't asked at every step
        Assert.Equal(0, deaf.Ended);
    }

    /// <summary>A dragon's edges change with every step she takes. Kiln plays eight effects over a picture and refuses the ninth: the black and the flash of a dive need their places.</summary>
    [Fact]
    public void EdgesThatChangeAtEveryStepAreOneEffectAndNotOneForEachStep()
    {
        var screen = new Edge();
        var edge = new BoostEdge(screen);
        double now = 10, last = 0;
        for (var i = 0; i < 40 * 60; i++) edge.Step(now += 1 / 60.0, last = 0.6 + 0.4 * Math.Sin(i * 0.21));
        Assert.Equal((1, 0), (screen.Begun.Count, screen.Ended));
        Assert.All(screen.Turned, one => Assert.Equal(1u, one.Edge));
        Assert.Equal(last, screen.Turned[^1].Strength);                                              // and it is as dark as she says now
        Assert.InRange(screen.Turned.Count, 2000, 40 * 60);

        for (var i = 0; i < 80 * 60; i++) edge.Step(now += 1 / 60.0, 0.6 + 0.4 * Math.Sin(i * 0.21));
        Assert.Equal((3, 2), (screen.Begun.Count, screen.Ended));                                    // two minutes in one go: anew only because Kiln would end it by itself
        edge.Step(now + 0.1, 0);
        Assert.Equal((3, 3), (screen.Begun.Count, screen.Ended));
    }

    /// <summary>Calm is for whoever gets sick of speed: what is slow stays, nothing flashes, and little rushes past.</summary>
    [Fact]
    public void APlayerWhoWantsItCalmSeesTheSlowThingsAndWhoWantsNoneSeesNone()
    {
        (AirLook?, double)[] dive = [(AirLook.Glide, 1), (AirLook.SurgeUp, 1), (AirLook.Stoop, 2), (AirLook.Unfurl, 1.2), (AirLook.Crash, 1)], hover = [(AirLook.Hover, 1.5 * AirLooks.Of(AirLook.Hover).BeatSeconds)];
        string[] Seen(FlightFeel feel, params (AirLook?, double)[] looks) => [.. Fly(feel, EffectsAmount.Full, 8, 40, looks).Played.Select(p => p.Look)];
        Assert.Equal([Press, Flash, Loose], Seen(FlightFeel.Full, dive));
        Assert.Equal([Press, Loose], Seen(FlightFeel.Calm, dive));
        Assert.Contains(Breath, Seen(FlightFeel.Calm, hover));
        Assert.Empty(Seen(FlightFeel.Off, [.. dive, .. hover]));
        Assert.Equal(.5, Fly(FlightFeel.Calm, EffectsAmount.Reduced, 8, 18, (AirLook.SurgeUp, 1)).Played.Single().Count);          // no more than the server has
        Assert.Empty(Fly(FlightFeel.Full, EffectsAmount.Off, 8, 18, (AirLook.SurgeUp, 1)).Played);
        var all = Enum.GetValues<AirRole>();
        Assert.All(all, role => Assert.Equal((1.0, 0.0), (AirBurst.Felt(role, FlightFeel.Full), AirBurst.Felt(role, FlightFeel.Off))));
        Assert.Equal([AirRole.Flash, AirRole.Vapour, AirRole.Gust], all.Where(role => AirBurst.Felt(role, FlightFeel.Calm) == 0));
        Assert.Equal([AirRole.Rush], all.Where(role => AirBurst.Felt(role, FlightFeel.Calm) is > 0 and < 1));
    }

    // ------------------------------------------------------------------------------------------------------------ the ground

    private sealed class Field(GroundKind kind) : IAirDustStage
    {
        internal readonly List<(string Look, WorldPosition At, double Yaw, Color Tint, double Size, double Count)> Blown = [];
        internal double Lies = 50;
        public (GroundKind Kind, double? Y) Below(WorldPosition from, double down) => from.Y > Lies && from.Y - down <= Lies ? (kind, Lies) : (GroundKind.Earth, null);
        public void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count) => Blown.Add((effect.Look, at, yawDegrees, tint, size, count));
    }

    private static Field Over(GroundKind kind, AirLook look, double seconds, double height, double speed, double water = 0, EffectsAmount amount = EffectsAmount.Full, Func<double, double>? sinks = null)
    {
        var field = new Field(kind);
        var dust = new AirDust(field, Marks, () => amount);
        for (var t = 0.0; t < seconds; t += 1 / 30.0)
        {
            var high = sinks?.Invoke(t) ?? height;
            dust.Step(new(1 / 30.0, new EntityTransform(new(100, 50 + high, 200 + speed * t), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Vector3.One), high, water, speed, look, t, Marks));
        }
        return field;
    }

    [Fact]
    public void ALowFlightDrivesTheGroundsDustAside()
    {
        var low = Over(GroundKind.Snow, AirLook.Glide, 2, 2, 20);
        Assert.InRange(low.Blown.Count, 7, 10);                 // one for every 4.5 metres
        Assert.All(low.Blown, b => Assert.Equal((Wash, AirDust.Tint(GroundKind.Snow), 50.0, 90.0), (b.Look, b.Tint, Math.Round(b.At.Y, 3), Math.Round(b.Yaw, 3))));
        Assert.Equal(Ground.Lead(20), low.Blown[0].At.X - 100, 3);                               // before the horse, where its rider sees it
        Assert.InRange(Over(GroundKind.Earth, AirLook.Stoop, 2, 2, 45).Blown.Count, 14, 19);      // never more often than nine times a second
        Assert.Empty(Over(GroundKind.Earth, AirLook.Glide, 2, 6.5, 20).Blown);
        Assert.Empty(Over(GroundKind.Earth, AirLook.Glide, 2, 2, 20, amount: EffectsAmount.Off).Blown);
        var (near, far) = (Over(GroundKind.Earth, AirLook.Glide, .1, 1, 20).Blown[0], Over(GroundKind.Earth, AirLook.Glide, .1, 5, 20).Blown[0]);
        Assert.True(near.Size > far.Size && near.Count > 2 * far.Count);
        Assert.Equal(near.Count / 2, Over(GroundKind.Earth, AirLook.Glide, .1, 1, 20, amount: EffectsAmount.Reduced).Blown[0].Count, 6);
    }

    [Fact]
    public void WhereTheGroundRisesAheadTheDustStaysBelowTheHorse()
    {
        var field = new Field(GroundKind.Earth) { Lies = 58 };
        new AirDust(field, Marks, () => EffectsAmount.Full).Step(new(1 / 30.0, new EntityTransform(new(100, 52, 200), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), Vector3.One), 2, 0, 20, AirLook.Glide, 0, Marks));
        Assert.Equal(new WorldPosition(100, 50, 200), Assert.Single(field.Blown).At);
    }

    [Fact]
    public void OverWaterItIsSprayOffTheWatersFace()
    {
        var sea = Over(GroundKind.Sand, AirLook.Glide, 1, 12, 20, water: 10);
        Assert.NotEmpty(sea.Blown);
        Assert.All(sea.Blown, b => Assert.Equal((Spray, 60.0), (b.Look, Math.Round(b.At.Y, 3))));
    }

    [Fact]
    public void ItSplashesOnceAsItGoesIntoTheWaterAndNothingBlowsUnderIt()
    {
        var slow = Over(GroundKind.Sand, AirLook.Brake, 2, 0, 2, water: 10, sinks: t => 11 - 2 * t);
        var one = Assert.Single(slow.Blown, b => b.Look == Splash);
        Assert.Equal(60, one.At.Y, 1);                         // on the water's face
        Assert.Equal(slow.Blown[^1], one);
        var hard = Over(GroundKind.Sand, AirLook.Stoop, 1, 0, 30, water: 10, sinks: t => 15 - 20 * t).Blown.Single(b => b.Look == Splash);
        Assert.True(hard.Size > one.Size && hard.Count > one.Count);
        // Hooves that only touch the water make no splash of their own each time.
        Assert.DoesNotContain(Over(GroundKind.Sand, AirLook.Glide, 3, 0, 20, water: 10, sinks: t => 10.05 + .2 * Math.Sin(9 * t)).Blown, b => b.Look == Splash);
    }

    [Fact]
    public void OutOfTheWaterTheFirstBeatStrikesItAndThenWaterRunsOff()
    {
        var looks = Over(GroundKind.Sand, AirLook.LeapFly, 3, 0, 6, water: 10, sinks: t => 8.2 + 3 * t).Blown.Where(b => b.Look != Spray).ToList();
        Assert.Equal([Splash, Splash], looks.TakeWhile(b => b.Look == Splash).Select(b => b.Look));
        var drips = looks.Skip(2).ToList();
        Assert.All(drips, b => Assert.Equal(Drips, b.Look));
        Assert.InRange(drips.Count, 10, 15);
        Assert.True(drips[0].Count > drips[^1].Count && drips[0].At.Y > 60);         // off the horse, not off the water
        Assert.Empty(Over(GroundKind.Sand, AirLook.LeapFly, 3, 0, 6, water: 10, amount: EffectsAmount.Off, sinks: t => 8.2 + 3 * t).Blown);
    }

    [Fact]
    public void ATakeOffAndALandingShakeTheGroundOnce()
    {
        Assert.Equal(Blast, Assert.Single(Over(GroundKind.Earth, AirLook.TakeOff, 1.5, 0, 0).Blown).Look);
        var landing = Assert.Single(Over(GroundKind.Earth, AirLook.Landing, 2, 0, 0, sinks: t => Math.Max(0, 3 - 2 * t)).Blown);
        Assert.Equal((Blast, 50.0), (landing.Look, Math.Round(landing.At.Y, 3)));
        Assert.Single(Over(GroundKind.Earth, AirLook.TouchDownRun, 1, 0, 9, sinks: t => Math.Max(0, 1 - 2 * t)).Blown, b => b.Look == Blast);
    }

    [Fact]
    public void ACrashTearsUpTheGroundOnceAndLeavesFeathers()
    {
        foreach (var look in new[] { AirLook.Crash, AirLook.CrashDown })
        {
            Assert.Equal([Crash], Over(GroundKind.Sand, look, 1.2, 0, 0).Blown.Select(b => b.Look));
            Assert.Equal([Crash, Turf], Over(GroundKind.Grass, look, 1.2, 0, 0).Blown.Select(b => b.Look));
            Assert.Equal([Spray], Over(GroundKind.Sand, look, 1.2, 3, 0, water: 3).Blown.Select(b => b.Look));
            Assert.Equal([(Loose, 20.0, 1.0)], Fly(EffectsAmount.Full, 8, 20, (AirLook.Glide, 1), (look, 1.2)).Played);
        }
        Assert.Contains(Over(GroundKind.Earth, AirLook.Crash, .6, 0, 12).Blown, b => b.Look == Wash);          // it skids through its own dust
    }

    [Fact]
    public void AHoverRightAboveTheGroundBlowsWithEachBeat()
    {
        var beat = AirLooks.Of(AirLook.Hover).BeatSeconds;
        Assert.InRange(Over(GroundKind.Grass, AirLook.Hover, 6 * beat, 3, 0).Blown.Count, 5, 7);
        Assert.Empty(Over(GroundKind.Grass, AirLook.Hover, 6 * beat, 5.5, 0).Blown);
    }

    [Theory]
    [InlineData("TerrainSnow", false, nameof(GroundKind.Snow))]
    [InlineData("TerrainIce", false, nameof(GroundKind.Snow))]
    [InlineData("TerrainDirtDesertFineSand", false, nameof(GroundKind.Sand))]
    [InlineData("TerrainSandstone", false, nameof(GroundKind.Stone))]
    [InlineData("TerrainGrasslandFertileHighgrass", false, nameof(GroundKind.Grass))]
    [InlineData("TerrainGrasslandRubble", false, nameof(GroundKind.Stone))]
    [InlineData("TerrainDirtGrassland", false, nameof(GroundKind.Earth))]
    [InlineData("TerrainStoneSteppesLimestone", false, nameof(GroundKind.Stone))]
    [InlineData("Cell92", false, nameof(GroundKind.Earth))]
    [InlineData(null, false, nameof(GroundKind.Earth))]
    [InlineData("WoodRough", true, nameof(GroundKind.Stone))]
    public void TheGroundIsKnownByItsName(string? name, bool built, string kind) => Assert.Equal(Enum.Parse<GroundKind>(kind), AirDust.KindOf(name, built));

    /// <summary>Through Kiln's own ray and its own table of materials. The ray's Material is the number the game's server gave for plain ground: no place in that table.</summary>
    [Fact]
    public void TheGroundUnderARealFlightIsKnownByTheLowByteOfItsVoxel()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        kiln.VoxelMaterials.Add(9, "TerrainSnow").Add(12, "TerrainDirtDesertFineSand").Add(20, "TerrainGrasslandFertileHighgrass").Add(31, "TerrainDirtGrassland").Add(40, "TerrainStone").Add(129, "WoodRough");
        ushort voxel = 0;
        kiln.Queries.Voxels = ray => FakeVoxelAnswer.Hit(ray.From with { Y = 100 }, 0x2f2607aa, voxel);
        var dust = kiln.As(mod, () => new LiveDust(mod.Context.Log));
        (GroundKind Kind, double? Y) Under(ushort one)
        {
            voxel = one;
            kiln.Step();
            return kiln.As(mod, () => dust.Below(new WorldPosition(3, 104, 5), 8));
        }

        Assert.True(SpinWait.SpinUntil(() => Under(0x6c09).Kind == GroundKind.Snow, 10_000), $"the snow was never known: {Under(0x6c09).Kind}\n{kiln.DumpLogs()}");
        Assert.Equal([GroundKind.Sand, GroundKind.Grass, GroundKind.Earth, GroundKind.Stone, GroundKind.Stone, GroundKind.Earth],
            new ushort[] { 0xff0c, 0x6c14, 0xff1f, 0xff28, 0xff81, 0xff5c }.Select(v => Under(v).Kind));          // the last one has no name
        Assert.Equal(100, Under(0x6c09).Y!.Value, 3);
    }
}
