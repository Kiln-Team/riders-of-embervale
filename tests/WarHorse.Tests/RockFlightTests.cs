// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her dive: she burns as she falls, rocks fly out of her crater and come down again (<see cref="RockFlight"/>), and she climbs out. What the server says of it, what each screen shows, and that code and files agree.</summary>
public sealed class RockFlightTests
{
    private static readonly EntityId She = new(500);
    private static readonly WorldPosition Crater = new(1000, 100, 2000);

    // ------------------------------------------------------------------------------------------------------- how it flies

    /// <summary>As Kiln moves a solid particle: first its speed, then its place.</summary>
    private static Vector3 Kilns(in RockFlight flight, float size, float t, float step)
    {
        var (speed, at) = (Vector3.Transform(Vector3.UnitY, flight.Turn) * RockFlight.InBlock * flight.Speed(size) * size, Vector3.Zero);
        for (var k = 0; k < (int)MathF.Round(t / step); k++)
        {
            speed.Y -= flight.Gravity * step;
            at += speed * step;
        }
        return at;
    }

    public static TheoryData<Vector3, float, bool> Ways => new()
    {
        { new(14, -45, -6), 1.3f, true }, { new(-10, -50, 3), 2, true }, { new(0, -40, 10), 1.6f, true }, { new(12, -0.5f, 3), 1.3f, false }, { new(-9, 4, 13), 1.5f, false },
    };

    [Theory, MemberData(nameof(Ways))]
    public void ItIsAtItsGoalAtThatSecondOnEveryScreen(Vector3 way, float seconds, bool large)
    {
        var flight = RockFlight.To(way, seconds, large);
        Assert.InRange(Vector3.Distance(way, flight.At(seconds)), 0, 0.01f);
        foreach (var (step, size) in new[] { (1 / 30f, 1f), (1 / 60f, 1f), (1 / 60f, 0.75f), (1 / 144f, 1.2f) })
        {
            // A step may end a little before or after that second: it is measured at the last whole one.
            var t = MathF.Round(seconds / step) * step;
            var solid = Kilns(flight, size, t, step);
            Assert.InRange(Vector3.Distance(solid, flight.At(t, step)), 0, 0.03f);
            // A third of a metre at thirty pictures a second, for the one that flies longest: it comes down with more than forty metres a second, so that is a hundredth of a second.
            Assert.InRange(Vector3.Distance(way, solid - flight.Leaves * (t - seconds) + new Vector3(0, flight.Gravity * seconds * (t - seconds), 0)), 0, 0.34f);
        }
    }

    [Fact]
    public void ALargeOneComesDownSteeplyAndASmallOneStaysLow()
    {
        var large = RockFlight.To(new(12, -45, 0), 1.6f, large: true);
        Assert.True((large.At(1.6f) - large.At(1.55f)).Y / 0.05f < -35);
        var small = RockFlight.To(new(15, 0, 0), 1.3f, large: false);
        Assert.InRange(Enumerable.Range(0, 131).Max(k => small.At(k / 100f).Y), 1.5f, 4);
    }

    // ------------------------------------------------------------------------------------------------------ code and files

    private static JsonElement Json(string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, file)), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement;

    private static readonly JsonElement s_looks = Json("blocks/dragon.vfx.json").GetProperty("vfx");

    [Theory]
    [InlineData(DragonKinds.Rock, RockFlight.Steep), InlineData(DragonKinds.RockSmall, RockFlight.Flat)]
    public void TheSolidRockAndItsFireFlyByTheSameNumbers(string look, float gravity)
    {
        var parts = s_looks.GetProperty(look).GetProperty("particles").EnumerateArray().ToArray();
        var rock = Assert.Single(parts, p => p.TryGetProperty("model", out _));
        Assert.Equal((RockFlight.InBlock, -gravity, 1), (rock.GetProperty("speed").GetSingle(), rock.GetProperty("gravity").GetSingle(), rock.GetProperty("maxCount").GetInt32()));
        // Longer than any of them flies: two seconds at the most.
        Assert.True(rock.GetProperty("lifetime").GetDouble() > 2.2);
        Assert.All(parts.Where(p => p.TryGetProperty("shader", out _)), p =>
        {
            Assert.Equal("shaders/build/meteor.spv", p.GetProperty("shader").GetProperty("file").GetString());
            Assert.Equal(gravity, p.GetProperty("shader").GetProperty("constants")[5].GetSingle());
        });
    }

    /// <summary>An effect flies the model of a thing: that thing, its model and the picture that stands in for it until a player's game has learned it have to be there.</summary>
    [Fact]
    public void EverySolidPieceHasItsThingItsModelAndItsPicture()
    {
        var things = Json("content/dragon-rocks.json").GetProperty("templates").GetProperty("add").EnumerateArray().ToDictionary(t => "prop:" + t.GetProperty("name").GetString(), t => t.GetProperty("fields").GetProperty("ModelResource.model").GetString());
        var solid = s_looks.EnumerateObject().Where(l => l.Value.TryGetProperty("particles", out _)).SelectMany(l => l.Value.GetProperty("particles").EnumerateArray()).Where(p => p.TryGetProperty("model", out _)).ToArray();
        Assert.Equal(things.Keys.Order(), solid.Select(p => p.GetProperty("model").GetString()!).Distinct().Order());
        Assert.All(solid, p => Assert.True(File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, p.GetProperty("fallbackTexture").GetString()!))));
        // Kiln refuses these beside a model.
        Assert.All(solid, p => Assert.DoesNotContain(p.EnumerateObject(), f => f.Name is "texture" or "shader" or "blend" or "align" or "lit" or "emissive"));
        var steps = Json("assets/cook.json").GetProperty("steps").EnumerateArray().Where(s => s.TryGetProperty("name", out var n) && n.GetString()!.StartsWith("models/rocks/", StringComparison.Ordinal)).ToArray();
        Assert.Equal(things.Count, steps.Length);
        var materials = Json("blocks/rocks.materials.json").GetProperty("materials");
        Assert.All(steps, s => Assert.All(s.GetProperty("materialMap").EnumerateObject(), m => Assert.True(materials.TryGetProperty(m.Value.GetString()!, out _))));
    }

    // -------------------------------------------------------------------------------------------------------- the server

    private sealed class Server(Func<double, double, double> ground) : IDragonShowHost
    {
        internal readonly List<DragonFeltWord> Felt = [];
        public EffectsAmount Amount { get; set; } = EffectsAmount.Full;
        public double? Ground(WorldPosition from, double down) => ground(from.X, from.Z) is var y && from.Y >= y && from.Y - down <= y ? y : null;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => (Crater, Quaternion.Identity);
        public float Size(EntityId body) => 1;
        public void Tell(DragonFeltWord word) => Felt.Add(word);
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonStruckWord word) { }
        public void Tell(DragonCloudWord word) { }
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) { }
        public void Jolts(EntityId rider, double metres) { }
        public void Tell(DragonBurnsWord word) { }
    }

    [Fact]
    public void TheServerSaysHowTheGroundLiesWhereARockComesDown()
    {
        var host = new Server((x, _) => 100 + 0.4 * (x - Crater.X));
        var show = new DragonShow(host);
        WorldPosition at = new(Crater.X + 10, 104, Crater.Z);
        show.Does(new(DragonDoes.Rock, DragonPhase.Sign, She, at, new(6, -45, 8), 2.5f, 1, 1.5f));
        show.Does(new(DragonDoes.Rock, DragonPhase.Now, She, at, default, 2.5f, 1, 4));
        host.Amount = EffectsAmount.Off;
        show.Does(new(DragonDoes.Rock, DragonPhase.Over, She, at));
        Assert.Equal([DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], host.Felt.Select(f => f.Phase));
        Assert.Equal(0.4f, host.Felt[0].Lean.X, 3);
        Assert.Equal(0, host.Felt[0].Lean.Y, 3);
        Assert.Equal(new Vector3(6, -45, 8).Length(), host.Felt[0].Far, 3);
        Assert.Equal([false, false, true], host.Felt.Select(f => f.Less));
        Assert.All(host.Felt, f => Assert.True(f.Sound));
        var w = new NetWriter();
        foreach (var word in host.Felt) word.Encode(w);
        var reader = new NetReader(w.ToArray());
        foreach (var word in host.Felt) Assert.Equal(word, DragonFeltWord.Decode(ref reader));
    }

    // -------------------------------------------------------------------------------------------------------- the screens

    private sealed class Screen : IFeltScreen
    {
        internal readonly List<(string Look, WorldPosition At, Quaternion Turn, float Size, float Number0, float Share)> Shown = [];
        internal readonly List<(string Look, WorldPosition From, RockFlight Flight)> Thrown = [];
        internal readonly List<(string Look, Slot Slot)> Worn = [];
        internal readonly Dictionary<VfxHandle, string> Names = [];
        internal readonly List<string> CalledOff = [], Stopped = [], Ended = [];
        public WorldPosition? Here() => Crater with { Z = Crater.Z + 12 };
        public FlightFeel Wanted => FlightFeel.Full;
        public bool Flashes { get; init; } = true;
        internal readonly List<(string Look, float Much)> Shone = [];
        public void Shines(VfxHandle look, float much) => Shone.Add((Names[look], much));
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way) { (mouth, way) = (Crater, Vector3.UnitZ); return JawsSeen.Drawn; }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => Show(look, at, turn, size, float.NaN, float.NaN, null);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => Show(look, at, turn, size, number0, number7, lasts, 1);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts, float share) { Shown.Add((look, at, turn, size, number0, share)); return New(look); }
        public VfxHandle Throws(string look, WorldPosition from, in RockFlight flight, float size) { Thrown.Add((look, from, flight)); return New(look); }
        public VfxHandle Wear(string look, EntityId body, Slot slot) { Worn.Add((look, slot)); return New(look); }
        public void CallsOff(VfxHandle look) => CalledOff.Add(Names[look]);
        public void Gone(VfxHandle look) => Ended.Add(Names[look]);
        public void Stops(VfxHandle look) => Stopped.Add(Names[look]);
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) { }
        public void Shake(double now, double metres, double hertz, double down) { }
        public void Knock(double now, Vector3 way, double metres, bool thrown) { }
        private VfxHandle New(string look)
        {
            var handle = new VfxHandle((uint)Names.Count + 1);
            Names[handle] = look;
            return handle;
        }
    }

    private static DragonFeltWord Says(DragonDoes what, DragonPhase phase, WorldPosition at, Vector3 way = default, float seconds = 0, float hard = 1) =>
        new(what, phase, She, at, way == default ? default : Vector3.Normalize(way), hard, DragonNumbers.MadeAt) { Seconds = seconds, Far = way.Length() };

    private static void Runs(DragonFeels feels, double from, double to)
    {
        for (var t = from; t <= to + 1e-9; t += 1 / 60.0) feels.Step(t);
    }

    [Fact]
    public void ARockShowsItsPlaceFliesThereAndBursts()
    {
        var (screen, at, way) = (new Screen(), Crater with { X = Crater.X + 14 }, new Vector3(12, -45, 0));
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Sign, at, way, 1.5f) with { Lean = new(0.5f, 0) });
        feels.Step(10);
        var place = Assert.Single(screen.Shown);
        Assert.Equal((DragonKinds.RockFalls, at, 1f, 1.5f, 1f), (place.Look, place.At, place.Size, place.Number0, place.Share));
        // It lies on the slope: that rises towards +x.
        Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.UnitY, place.Turn), Vector3.Normalize(new(-0.5f, 1, 0))), 0, 0.001f);
        var (look, from, flight) = Assert.Single(screen.Thrown);
        Assert.Equal((DragonKinds.Rock, at.X - 12, at.Y + 45), (look, Math.Round(from.X, 2), Math.Round(from.Y, 2)));
        Assert.InRange(Vector3.Distance(way, flight.At(1.5f)), 0, 0.01f);
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Now, at, seconds: 4));
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Over, at));
        feels.Step(11.5);
        Assert.Equal([DragonKinds.RockFalls, DragonKinds.RockBursts, DragonKinds.RockBurns], screen.Shown.Select(s => s.Look));
        Assert.All(screen.Shown, s => Assert.Equal(place.Turn, s.Turn));
        Assert.Equal(4, screen.Shown[2].Number0);
        Assert.Empty(screen.CalledOff);
        Assert.Empty(screen.Ended);
    }

    /// <summary>She is beaten while a meteor is still up there: at the place where nothing strikes any more nothing burns on, and its light goes with it. That of a rock goes by itself, as before.</summary>
    [Fact]
    public void TheSignOfAMeteorThatDoesNotComeGoesOutWithItsLight()
    {
        var (screen, other) = (new Screen(), Crater with { X = Crater.X + 9 });
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Meteor, DragonPhase.Sign, Crater, new(60, -120, 0), 2.2f));
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Sign, other, new(6, -44, 0), 1.6f));
        Runs(feels, 10, 11);
        feels.Hear(Says(DragonDoes.Meteor, DragonPhase.Over, Crater));
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Over, other));
        Runs(feels, 11 + 1 / 60.0, 11.2);
        Assert.Equal([DragonKinds.MeteorSign, DragonKinds.RockFalls], screen.CalledOff);
        // The rocks themselves are gone at once.
        Assert.Equal([DragonKinds.MeteorFalls, DragonKinds.Rock], screen.Ended);
        Assert.All(screen.Shone, s => Assert.Equal(DragonKinds.MeteorSign, s.Look));
        Assert.Equal(screen.Shone.Select(s => s.Much).OrderDescending(), screen.Shone.Select(s => s.Much));
        Assert.InRange(screen.Shone[^1].Much, 0.15f, 0.4f);
        Assert.True(feels.Any);
        Runs(feels, 11.2 + 1 / 60.0, 11.4);
        Assert.Equal([DragonKinds.MeteorFalls, DragonKinds.Rock, DragonKinds.MeteorSign], screen.Ended);
        Assert.False(feels.Any);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void AMeteorStrikesLessBrightlyForWhoeverWantsNoFlashes(bool flashes)
    {
        var screen = new Screen { Flashes = flashes };
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Meteor, DragonPhase.Now, Crater, seconds: 4));
        feels.Step(10);
        Assert.Equal([DragonKinds.MeteorStrikes, DragonKinds.RockBurns], screen.Shown.Select(s => s.Look));
        Assert.Equal(flashes ? [] : [(DragonKinds.MeteorStrikes, DragonFeels.Softer)], screen.Shone);
    }

    /// <summary>The sign of a meteor is ten metres wide. Right beside the hole of the last one it lies as the land does, and not on edge.</summary>
    [Fact]
    public void BesideAHoleTheSignOfAMeteorLiesAsTheLandDoes()
    {
        double Land(double x, double z) => 100 + 0.2 * (x - Crater.X) - (Math.Sqrt((x - Crater.X + 1.5) * (x - Crater.X + 1.5) + (z - Crater.Z) * (z - Crater.Z)) < HuntFinale.Hole / 2 ? HuntFinale.Hole / 3 : 0);
        var host = new Server(Land);
        new DragonShow(host).Does(new(DragonDoes.Meteor, DragonPhase.Sign, She, new(Crater.X, 100, Crater.Z), new(60, -120, 0), HuntFinale.Rim, 1, 2.2f));
        var lean = Assert.Single(host.Felt).Lean;
        // At its edge it is no more than so far over the ground or under it.
        Assert.InRange(HuntFinale.Rim * (lean - new Vector2(0.2f, 0)).Length(), 0, 0.3);
    }

    [Fact]
    public void AtTheEdgeOfARoofTheSignOfAMeteorLiesAsTheRoofDoes()
    {
        var host = new Server((x, _) => x < Crater.X + 1 ? 100 + 0.1 * (x - Crater.X) : 95);
        new DragonShow(host).Does(new(DragonDoes.Meteor, DragonPhase.Sign, She, new(Crater.X, 100, Crater.Z), new(60, -120, 0), HuntFinale.Rim, 1, 2.2f));
        var lean = Assert.Single(host.Felt).Lean;
        Assert.InRange((lean - new Vector2(0.1f, 0)).Length(), 0, 0.01);
    }

    [Fact]
    public void ASmallOneIsSmallerInEverything()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Sign, Crater, new(15, 0, 0), 1.3f, 0.6f));
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Now, Crater, default, 4, 0.6f));
        feels.Step(10);
        Assert.Equal((DragonKinds.RockSmall, RockFlight.Flat), (screen.Thrown[0].Look, screen.Thrown[0].Flight.Gravity));
        Assert.All(screen.Shown, s => Assert.Equal(0.64f, s.Size, 3));
    }

    [Fact]
    public void WithManyInTheAirEachOneHasItsOwnPlaceAndOnlyTheOneThatDoesNotComeGoes()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        for (var k = 0; k < RockFlight.Most; k++) feels.Hear(Says(DragonDoes.Rock, DragonPhase.Sign, Crater with { X = Crater.X + 8 + k }, new(6, -44, k), 1.6f));
        feels.Step(10);
        Assert.Equal((RockFlight.Most, RockFlight.Most), (screen.Shown.Count, screen.Thrown.Count));
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Now, Crater with { X = Crater.X + 9 }, seconds: 4));
        feels.Hear(Says(DragonDoes.Rock, DragonPhase.Over, Crater with { X = Crater.X + 12 }));
        feels.Step(10.5);
        Assert.Equal([DragonKinds.RockFalls], screen.CalledOff);
        Assert.Equal([DragonKinds.Rock], screen.Ended);
        Assert.Single(screen.Shown, s => s.Look == DragonKinds.RockBursts);
    }

    [Fact]
    public void SheClimbsOutTowardsWhereSheGoes()
    {
        var screen = new Screen();
        var feels = new DragonFeels(screen);
        feels.Hear(Says(DragonDoes.Climbs, DragonPhase.Sign, Crater, Vector3.UnitX, 1.4f));
        Runs(feels, 10, 10.8);
        Assert.Equal([(DragonKinds.Heaves, 0.9f)], screen.Shown.Select(s => (s.Look, s.Number0)));
        Runs(feels, 10.8, 11.39);
        Assert.Equal([DragonKinds.Heaves, DragonKinds.BreaksOut, DragonKinds.Gust], screen.Shown.Select(s => s.Look));
        Assert.All(screen.Shown.Take(2), s => Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.UnitZ, s.Turn), Vector3.UnitX), 0, 0.001f));
        feels.Hear(Says(DragonDoes.Climbs, DragonPhase.Now, Crater with { X = Crater.X + 7.9 }));
        feels.Step(11.4);
        Assert.Equal((DragonKinds.Ring, Crater.X + 7.9), (screen.Shown[^1].Look, screen.Shown[^1].At.X));
    }
}
