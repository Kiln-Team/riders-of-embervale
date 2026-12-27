// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her breath: what the server says of it (<see cref="DragonShow"/>) and what each player's own game makes of that (<see cref="DragonBreaths"/>).</summary>
public sealed class DragonShowTests
{
    private static readonly EntityId She = new(500);
    private static readonly WorldPosition Mouth = new(1000, 103, 2000);
    private static readonly Vector3 Down12 = new(0, -MathF.Sin(12 * MathF.PI / 180), MathF.Cos(12 * MathF.PI / 180));

    // ------------------------------------------------------------------------------------------------------------ the ground

    [Theory]
    [InlineData(0, 0), InlineData(0.2, 0), InlineData(-0.1, 0.3)]
    public void TheFireEndsWhereItMeetsASlope(double x, double z)
    {
        Vector3[] seen = [.. new (float X, float Z)[] { (0, 0), (0, 14), (10, 12), (-10, 12), (0, 20) }.Select(p => new Vector3(p.X, (float)(-3 + x * p.X + z * p.Z), p.Z))];
        var ground = GroundPlane.Through(seen)!.Value;
        Assert.Equal(3, ground.Down, 3);
        Assert.Equal((x, z), (Math.Round(ground.RiseX, 3), Math.Round(ground.RiseZ, 3)));
        var end = Down12 * ground.Meets(Vector3.Zero, Down12)!.Value;
        Assert.Equal(-3 + x * end.X + z * end.Z, end.Y, 3);
        Assert.Equal(0, ground.Under(end), 3);
    }

    [Fact]
    public void AFireThatGoesUpMeetsNoGroundAndWithoutALookThereIsNone()
    {
        Assert.Null(GroundPlane.Through([]));
        var level = GroundPlane.Through([new(0, -4, 0)])!.Value;
        Assert.Equal(new GroundPlane(4, 0, 0), level);
        Assert.Null(level.Meets(Vector3.Zero, Vector3.Normalize(new(0, 0.2f, 1))));
        Assert.Equal(0, level.Meets(new(0, -5, 0), Down12));        // her jaws are in the earth
    }

    // ---------------------------------------------------------------------------------------------------------- the server

    private sealed class Server : IDragonShowHost
    {
        internal readonly List<DragonBreathWord> Said = [];
        internal (WorldPosition Feet, Quaternion Turn)? Body = (new(1000, 100, 1992), Quaternion.Identity);
        internal double? Height = 100;
        /// <summary>Metres on each metre towards +x.</summary>
        internal double Rises;
        internal int Looks;
        public double? Ground(WorldPosition from, double down)
        {
            Looks++;
            return Height + Rises * (from.X - Mouth.X) is { } y && from.Y >= y && from.Y - down <= y ? y : null;
        }
        internal float Big = 1;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => Body;
        public float Size(EntityId body) => Big;
        public void Tell(DragonBreathWord word) => Said.Add(word);
        internal readonly List<DragonFeltWord> Felt = [];
        internal readonly List<DragonStruckWord> Hits = [];
        internal readonly List<double> Jolted = [];
        public void Tell(DragonFeltWord word) => Felt.Add(word);
        public void Tell(DragonStruckWord word) => Hits.Add(word);
        internal readonly List<DragonCloudWord> Clouds = [];
        public void Tell(DragonCloudWord word) => Clouds.Add(word);
        internal readonly List<DragonBurnsWord> Burning = [];
        public void Tell(DragonBurnsWord word) => Burning.Add(word);
        public EffectsAmount Amount { get; set; }
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) => Jolted.Add(shake.Metres * hard);
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(EntityId rider, double metres) { }
    }

    private static DragonSign Breath(DragonPhase phase, float seconds = 0) => new(DragonDoes.Breath, phase, She, Mouth, Down12, 28, Seconds: seconds);

    [Theory]
    [InlineData(190, 80)]
    [InlineData(0, 240)]
    public void TheHarpoonAtThePostsStillSpeaksWhenSheIsFarAway(int across, int up)
    {
        var server = new Server { Body = (Mouth with { X = Mouth.X + across, Y = Mouth.Y + up }, Quaternion.Identity) };
        var show = new DragonShow(server);
        foreach (var phase in new[] { DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over })
            show.Does(new(DragonDoes.Harpoon, phase, She, Mouth, Vector3.UnitZ, 6));
        Assert.Equal(3, server.Felt.Count);
        Assert.All(server.Felt, word =>
        {
            Assert.Equal(Mouth, word.At);
            Assert.True(word.Sound);
        });
    }

    [Fact]
    public void TheServerSaysEachMomentOnceAndHowTheGroundLies()
    {
        var server = new Server();
        var show = new DragonShow(server);
        show.Does(Breath(DragonPhase.Sign, 1.6f));
        for (var i = 0; i < 32; i++) show.Step(0.05);
        show.Does(Breath(DragonPhase.Now, 2.6f));
        for (var i = 0; i < 52; i++) show.Step(0.05);
        show.Does(Breath(DragonPhase.Over));
        show.Does(Breath(DragonPhase.Over));
        Assert.Equal([(DragonPhase.Sign, 1.6f), (DragonPhase.Now, 2.6f), (DragonPhase.Over, 0f)], server.Said.Select(w => (w.Phase, w.Seconds)));
        Assert.Equal(3, server.Said[1].Ground!.Value.Down, 3);
        Assert.True(server.Looks <= 16, $"{server.Looks} looks at the ground for one that stands still");
        Assert.All(server.Said, w => Assert.True(w.Sound));
    }

    [Fact]
    public void OfOneThatFliesItSaysAgainWhereSheIs()
    {
        var server = new Server();
        var show = new DragonShow(server);
        show.Does(Breath(DragonPhase.Now, 2));
        WorldPosition saidAt = default;
        for (var i = 1; i <= 21; i++)
        {
            // Half a turn to the east while she comes 30 m on.
            server.Body = (new(1000 + 1.5 * i, 100, 1992), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));
            var before = server.Said.Count;
            show.Step(0.05);
            if (server.Said.Count > before) saidAt = server.Body.Value.Feet;
        }
        Assert.InRange(server.Said.Count, 4, 5);
        var last = server.Said[^1];
        Assert.Equal((DragonPhase.Now, 0f), (last.Phase, last.Seconds));
        Assert.True(Vector3.Distance(last.Way, new(Down12.Z, Down12.Y, 0)) < 0.001, $"{last.Way}");
        Assert.Equal(8, last.Mouth.X - saidAt.X, 3);
        Assert.Equal(3, last.Mouth.Y - saidAt.Y, 3);
    }

    [Fact]
    public void WhenSheGoesOrTheWorldDoesTheFireGoesOut()
    {
        foreach (var ends in new Action<DragonShow>[] { s => s.Gone(She), s => s.Stop() })
        {
            var server = new Server { Height = null };
            var show = new DragonShow(server);
            ends(show);
            Assert.Empty(server.Said);
            show.Does(Breath(DragonPhase.Now, 2));
            Assert.Null(server.Said[0].Ground);
            ends(show);
            Assert.Equal([DragonPhase.Now, DragonPhase.Over], server.Said.Select(w => w.Phase));
        }
    }

    [Fact]
    public void GroundThatHurtsIsSeenToBurn()
    {
        var server = new Server();
        new DragonShow(server).Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, Mouth, Vector3.UnitZ, 3.5f, Seconds: 4));
        // Each player's game draws it, for it looks otherwise by day.
        var word = Assert.Single(server.Burning);
        Assert.Equal((Mouth, (float)DragonNumbers.StripBurns), (word.At, word.Seconds));
        // What a tamed one sets alight burns in the trail of her fire.
        new DragonShow(server).Does(new(DragonDoes.GroundBurns, DragonPhase.Now, She, Mouth, Vector3.UnitZ, 3.5f, Seconds: 4));
        Assert.Single(server.Burning);
        // Its flames stand on the slope, whichever way the jet went. Where nobody knows how the ground lies it is level.
        WorldPosition at = Mouth with { Y = 100 };
        server.Rises = 0.5;
        new DragonShow(server).Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, at, Vector3.UnitX, 3.5f, Seconds: 4));
        Assert.Equal(0, Vector3.Distance(Vector3.Normalize(new(-0.5f, 1, 0)), Vector3.Transform(Vector3.UnitY, server.Burning[^1].Turn)), 0.001);
        server.Height = null;
        new DragonShow(server).Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, at, Vector3.UnitX, 3.5f, Seconds: 4));
        Assert.Equal(0, Vector3.Distance(Vector3.UnitY, Vector3.Transform(Vector3.UnitY, server.Burning[^1].Turn)), 0.001);
    }

    /// <summary>What burns there burns on for seconds each time: on rough ground there were dozens of trails for one.</summary>
    [Fact]
    public void OverRoughGroundTheTrailBeginsAnewTwiceASecondAtMost()
    {
        static bool Anew(double degrees, double after) => DragonBreaths.Tilted(new((float)Math.Sin(degrees * Math.PI / 180), (float)Math.Cos(degrees * Math.PI / 180), 0), Vector3.UnitY, 10, 10 + after);
        Assert.Equal((false, false), (Anew(7, 0.1), Anew(7, 60)));
        Assert.Equal((false, true), (Anew(12, 0.4), Anew(12, 0.5)));
        Assert.True(Anew(15, 0.02));                                                                 // its outer flames would hang in the air
    }

    [Fact]
    public void AWordArrivesAsItWasSaid()
    {
        foreach (var ground in new GroundPlane?[] { null, new(3, 0.1f, -0.2f) })
        {
            var said = new DragonBreathWord(She, DragonPhase.Now, 2.64f, 28, Mouth, Down12, ground, 0.75f);
            var writer = new NetWriter();
            said.Encode(writer);
            var reader = new NetReader(writer.ToArray());
            Assert.Equal(said, DragonBreathWord.Decode(ref reader));
            Assert.True(said.Sound);
        }
        Assert.False(new DragonBreathWord(She, DragonPhase.Now, 2, 28, Mouth, Vector3.Zero, null).Sound);
        Assert.False(new DragonBreathWord(She, DragonPhase.Now, 2, 28, Mouth, Down12, null, 0).Sound);
        Assert.False(new DragonBreathWord(She, (DragonPhase)7, 2, 28, Mouth, Down12, null).Sound);
        Assert.False(new DragonBreathWord(She, DragonPhase.Now, float.NaN, 28, Mouth, Down12, null).Sound);
    }

    // ---------------------------------------------------------------------------------------------------- a player's screen

    private sealed class Screen : IBreathScreen
    {
        private uint _next;
        internal readonly Dictionary<uint, string> Runs = [];
        internal readonly List<string> All = [];
        internal readonly List<(string Look, BreathTold Told)> Told = [];
        internal readonly List<(WorldPosition Mouth, WorldPosition To, float Metres, bool Splashes)> Aims = [];
        /// <summary>What goes along with the end of the fire. It has a list of its own: <see cref="All"/> and <see cref="Runs"/> are about her mouth.</summary>
        private static readonly string[] s_ground = [DragonKinds.Strike, DragonKinds.Trail, DragonKinds.Trench, DragonKinds.Scar, DragonKinds.Steam];
        internal readonly List<(string Look, WorldPosition At)> Laid = [];
        internal readonly List<string> Struck = [];
        internal readonly List<WorldPosition> Lit = [];
        internal IEnumerable<string> AtHerMouth => Runs.Values.Where(r => !s_ground.Contains(r));
        internal IEnumerable<string> OnTheGround => Runs.Values.Where(r => s_ground.Contains(r));
        internal IEnumerable<WorldPosition> Scorched => Laid.Where(l => l.Look == DragonKinds.Trail).Select(l => l.At);
        internal readonly List<(string Look, float Size)> Sizes = [];
        /// <summary>Where each thing at her mouth was shown last.</summary>
        internal readonly Dictionary<string, WorldPosition> At = [];
        internal JawsSeen Sees = JawsSeen.Drawn;
        internal WorldPosition Mouth = DragonShowTests.Mouth;
        internal WorldPosition? Middle;
        internal Vector3 Way = Down12;
        internal float LastFar(string look) => Told.Last(t => t.Look == look).Told.Far;

        private VfxHandle Runs_(string look)
        {
            Runs[++_next] = look;
            if (!s_ground.Contains(look)) All.Add(look);
            return new(_next);
        }
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            Assert.Equal(She, body);
            (mouth, way) = Sees == JawsSeen.Drawn ? (Mouth, Way) : (default, default);
            return Sees;
        }
        public WorldPosition? Throat(EntityId body) => Middle;
        public void Burns(WorldPosition at, double seconds, float metres)
        {
            Assert.Contains((seconds, metres), new[] { (DragonBreaths.LightsFor, 12f), (DragonNumbers.StripBurns + WildStrips.Longer, WildStrips.Lights) });
            Lit.Add(at);
        }
        public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told)
        {
            At[look] = at;
            Sizes.Add((look, size));
            Told.Add((look, told));
            if (s_ground.Contains(look)) Laid.Add((look, at));
            return Runs_(look);
        }
        public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told)
        {
            At[Runs[look.Value]] = at;
            Told.Add((Runs[look.Value], told));
            if (s_ground.Contains(Runs[look.Value])) Laid.Add((Runs[look.Value], at));
        }
        public void Once(string look, WorldPosition at, Quaternion turn, float size)
        {
            At[look] = at;
            Sizes.Add((look, size));
            if (look is DragonKinds.Blast or DragonKinds.Breaks) Struck.Add(look);
            else All.Add(look);
        }
        public VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes)
        {
            Aims.Add((mouth, to, metres, splashes));
            return Runs_("fire");
        }
        public void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes)
        {
            Assert.Equal("fire", Runs[fire.Value]);
            Aims.Add((mouth, to, metres, splashes));
        }
        public void End(VfxHandle look, bool atOnce) => Assert.True(Runs.Remove(look.Value));
    }

    private sealed class Play
    {
        internal readonly Screen Screen = new();
        internal readonly DragonBreaths Breaths;
        internal double Now = 50;
        internal Play() => Breaths = new(Screen);
        internal float Big = 1;
        internal void Hears(DragonPhase phase, float seconds = 0, GroundPlane? ground = null) => Breaths.Hear(new DragonBreathWord(She, phase, seconds, 28, Mouth, Down12, ground, Big));
        internal void For(double seconds, Action? each = null)
        {
            for (var i = 0; i < Math.Round(seconds * 60); i++)
            {
                each?.Invoke();
                Breaths.Step(Now += 1 / 60.0);
            }
        }
    }

    private static readonly GroundPlane Level = new(3, 0, 0);

    /// <summary>In a hunt her fire digs a trench 1.1 metres deep where its flames are to stand: they go a good half of the way down with the ground, and none of them hangs over its rim.</summary>
    [Fact]
    public void FlamesInATrenchStandAPartOfTheWayDown()
    {
        Trench server = new();
        DragonShow show = new(server);
        WorldPosition at = new(1000, 100, 2000);
        show.Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, at, Vector3.UnitZ, 3.5f, Seconds: 4, Digs: true));
        Assert.Empty(server.Burning);
        server.Deep = 1.1;
        for (var t = 0.0; t < DragonShow.DugAfter + 0.06; t += 0.05) show.Step(0.05);
        var word = Assert.Single(server.Burning);
        Stands(word.At, word.Ground, WildStrips.Wide);
        // They are out when the ground stops to hurt.
        Assert.Equal(DragonNumbers.StripBurns, word.Seconds + DragonShow.DugAfter, 3);
        show.Does(new(DragonDoes.Erupts, DragonPhase.Now, She, at, Vector3.UnitZ, 2.6f, Digs: true));
        var burst = Assert.Single(server.Felt);
        Stands(burst.At, burst.Ground, 2.32f);
        // She is gone before it was dug: they burn all the same, and not in the next hunt.
        show.Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, at, Vector3.UnitZ, 3.5f, Seconds: 4, Digs: true));
        show.Gone(She);
        Assert.Equal(2, server.Burning.Count);
        show.Step(5);
        Assert.Equal(2, server.Burning.Count);

        void Stands(WorldPosition middle, IReadOnlyList<float> ground, float far)
        {
            Assert.Equal((at.X, at.Z), (middle.X, middle.Z));
            Assert.InRange(middle.Y - 98.9, 0.3, 0.55);
            Assert.Equal(7, ground.Count);
            for (var i = 0; i < 7; i++)
            {
                var (x, z) = Math.SinCos(2 * Math.PI * i / 7);
                var over = middle.Y + ground[i] - server.High(at.X + x * far, at.Z + z * far);
                Assert.InRange(over, -0.01, 0.55);
                // Beside the trench on the meadow, as before.
                if (Math.Abs(x) * far > 2.5) Assert.Equal(0, over, 0.01);
            }
        }
    }

    /// <summary>A meadow at 100 metres with a trench along z in it.</summary>
    private sealed class Trench : IDragonShowHost
    {
        internal double Deep;
        internal double High(double x, double z) => 100 - Deep * Math.Max(0, 1 - Math.Pow((x - 1000) / 2.5, 2));
        public double? Ground(WorldPosition from, double down) => High(from.X, from.Z) is var y && y <= from.Y && y >= from.Y - down ? y : null;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => null;
        public float Size(EntityId body) => (float)(1 / DragonNumbers.MadeAt);
        internal readonly List<DragonFeltWord> Felt = [];
        internal readonly List<DragonBurnsWord> Burning = [];
        public void Tell(DragonFeltWord word) => Felt.Add(word);
        public void Tell(DragonBurnsWord word) => Burning.Add(word);
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonStruckWord word) { }
        public void Tell(DragonCloudWord word) { }
        public EffectsAmount Amount => EffectsAmount.Full;
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) { }
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(EntityId rider, double metres) { }
    }

    [Fact]
    public void AWildOnesStripBurnsWhereTheServerSaysAndNotInTheNextWorld()
    {
        Screen screen = new();
        WildStrips strips = new(screen);
        DragonBurnsWord word = new(new(3, 4, 5), Quaternion.Identity, (float)DragonNumbers.StripBurns);
        strips.Hear(word with { Turn = default });
        strips.Hear(word with { At = new(double.NaN, 0, 0) });
        strips.Hear(word);
        strips.Step();
        Assert.Equal((new WorldPosition(3, 4, 5), 1), (Assert.Single(screen.Lit), screen.All.Count(l => l == DragonKinds.Flames)));
        strips.Hear(word);
        strips.Left();
        Assert.False(strips.Any);
        strips.Step();
        Assert.Single(screen.Lit);
    }

    [Fact]
    public void SheDrawsBreathThenItBurstsOutThenSheCoughsSmoke()
    {
        var play = new Play();
        play.Hears(DragonPhase.Sign, 1.6f, Level);
        play.For(0.5);
        Assert.Equal([DragonKinds.Draws, DragonKinds.Maw], play.Screen.AtHerMouth.Order());
        var early = play.Screen.LastFar(DragonKinds.Maw);
        play.For(1.05);
        Assert.True(play.Screen.LastFar(DragonKinds.Maw) > 0.9 && early is > 0.2f and < 0.4f, $"{early} {play.Screen.LastFar(DragonKinds.Maw)}");
        Assert.True(play.Screen.Told.Zip(play.Screen.Told.Skip(2)).All(t => t.Second.Told.Far >= t.First.Told.Far));     // it only grows
        play.Hears(DragonPhase.Now, 2.6f, Level);
        play.For(0.1);
        Assert.Equal([DragonKinds.Maw, "fire"], play.Screen.AtHerMouth.Order());
        Assert.Contains((DragonKinds.Draws, BreathTold.BurstsOut), play.Screen.Told.Select(t => (t.Look, t.Told.Far)));
        play.For(2.5);
        play.Hears(DragonPhase.Over);
        play.For(0.1);
        Assert.Equal([DragonKinds.Maw], play.Screen.Runs.Values);
        play.For(0.5);
        Assert.Equal([DragonKinds.Coughs], play.Screen.Runs.Values);
        play.For(2);
        Assert.Empty(play.Screen.Runs);
        Assert.False(play.Breaths.Any);
        Assert.Equal([DragonKinds.Draws, DragonKinds.Maw, DragonKinds.Bursts, "fire", DragonKinds.Coughs], play.Screen.All);
    }

    [Fact]
    public void TheFireFollowsHerJawsAndTheGroundIsScorchedWhereItWas()
    {
        var play = new Play();
        play.Hears(DragonPhase.Now, 2.6f, Level);
        var t = 0.0;
        play.For(2.6, () =>
        {
            t += 1 / 60.0;
            var yaw = (float)((t / 2.6 * 2 - 1) * 50 * Math.PI / 180);
            play.Screen.Way = Vector3.Transform(Down12, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
            play.Screen.Mouth = new(1000 + 3 * Math.Sin(yaw), 103, 2000);
        });
        Assert.All(play.Screen.Aims, aim =>
        {
            Assert.True(aim.Splashes);
            Assert.Equal(aim.Metres, aim.Mouth.DistanceTo(aim.To), 3);
            Assert.InRange(aim.To.Y, 99.95, 100.05);
        });
        var way = play.Screen.Scorched.Zip(play.Screen.Scorched.Skip(1)).Sum(two => two.First.DistanceTo(two.Second));
        Assert.InRange(way, 14, 34);
        // One strip: it goes along with the fire and is never begun anew, and one blast where it came down.
        Assert.All(play.Screen.Scorched.Zip(play.Screen.Scorched.Skip(1)), two => Assert.InRange(two.First.DistanceTo(two.Second), 0, 1.2));
        Assert.Equal([DragonKinds.Strike, DragonKinds.Trail], play.Screen.OnTheGround.Order());
        Assert.Equal([DragonKinds.Blast], play.Screen.Struck);
    }

    /// <summary>What is at her jaws is as big as she is. The fire reaches as far and burns the ground as wide as ever: that is what it does, not how it looks.</summary>
    [Theory]
    [InlineData(1f, 0), InlineData(0.75f, 0.35), InlineData(1.2f, 0)]
    public void OfASmallerOneEverythingAtHerJawsIsSmallerAndTheFireReachesAsFar(float size, double ahead)
    {
        var play = new Play { Big = size };
        play.Hears(DragonPhase.Sign, 1.6f, Level);
        play.For(1.6);
        play.Hears(DragonPhase.Now, 1, Level);
        play.For(1);
        play.Hears(DragonPhase.Over);
        play.For(2);
        Assert.Equal([(DragonKinds.Draws, size), (DragonKinds.Maw, size), (DragonKinds.Bursts, size), (DragonKinds.Strike, 1), (DragonKinds.Blast, 1), (DragonKinds.Trail, 1), (DragonKinds.Coughs, size)], play.Screen.Sizes);
        Assert.All(play.Screen.Aims, aim =>
        {
            Assert.Equal(ahead, aim.Mouth.DistanceTo(Mouth), 3);
            Assert.Equal(aim.Metres, aim.Mouth.DistanceTo(aim.To), 3);
            Assert.InRange(aim.To.Y, 99.95, 100.05);
        });
    }

    [Fact]
    public void TheServerSaysHowBigSheIs()
    {
        // One that an admin has made a little bigger than she is in the game.
        var server = new Server { Big = 1.2f };
        const float is_ = 1.2f * DragonNumbers.MadeAt;
        var show = new DragonShow(server);
        show.Does(Breath(DragonPhase.Now, 2));
        show.Does(new(DragonDoes.Crashes, DragonPhase.Now, She, Mouth, Vector3.UnitZ, 0));
        Assert.Equal((is_, is_), (Assert.Single(server.Said).Size, Assert.Single(server.Felt).Size));
        Assert.Equal(DragonFeel.Of(DragonDoes.Crashes, DragonPhase.Now)!.Shakes[0].Metres * Math.Sqrt(is_), Assert.Single(server.Jolted), 3);
        // Nonsense: the size she is modelled in.
        server.Big = float.NaN;
        show.Does(Breath(DragonPhase.Sign, 2));
        Assert.Equal(1, server.Said[^1].Size);
    }

    /// <summary>The game's own flames are at the end of a jet in a quarter of a second, however long it is; the server's fire flies. So it grows, and comes down on nothing before it has got there.</summary>
    [Fact]
    public void AFireThatIsLetGoOfFliesToWhereItGoes()
    {
        var play = new Play();
        play.Hears(DragonPhase.Now, 2, Level);
        var takes = 180 / OwnNumbers.JetSpeed;
        for (var i = 1; i < takes * 60 - 2; i++)
        {
            play.Breaths.Hear(new DragonAimWord(She, new(0, -3, 180), FireEnds.Ground));
            play.For(1 / 60.0);
            Assert.InRange(play.Screen.Aims[^1].Metres, Math.Max(0, (i - 2) / 60.0 * OwnNumbers.JetSpeed), Math.Max(DragonBreaths.Shortest, i / 60.0 * OwnNumbers.JetSpeed) + 0.1);
            Assert.False(play.Screen.Aims[^1].Splashes);
        }
        Assert.Empty(play.Screen.OnTheGround);
        play.For(0.2, () => play.Breaths.Hear(new DragonAimWord(She, new(0, -3, 180), FireEnds.Ground)));
        Assert.True(play.Screen.Aims[^1].Splashes);
        Assert.InRange(play.Screen.Aims[^1].Metres, 179.9, 180.2);
        Assert.Contains(DragonKinds.Strike, play.Screen.OnTheGround);
    }

    /// <summary>Whoever keeps the key down burns a whole breath in one go. The server says it again and again, each word good for a while (LiveOwnDragons): on every screen that is one fire from the first to the last.</summary>
    [Fact]
    public void AWholeBreathIsOneFire()
    {
        const double every = DragonShow.LooksAgain * 0.9;
        var play = new Play();
        var (clock, tells) = (0.0, 0.0);
        play.For(12, () =>
        {
            if (clock >= tells)
            {
                play.Hears(DragonPhase.Now, (float)(4 * every), Level);
                tells = clock + every;
            }
            // Over the land they sweep.
            play.Breaths.Hear(new DragonAimWord(She, new((float)Math.Sin(clock) * 60, -3, 170), FireEnds.Ground));
            clock += 1 / 60.0;
            if (clock > 1) Assert.Equal((1, true), (play.Screen.Runs.Values.Count(r => r == "fire"), play.Screen.Aims[^1].Splashes));
        });
        Assert.Single(play.Screen.All, "fire");
        Assert.Single(play.Screen.All, DragonKinds.Bursts);
        play.Hears(DragonPhase.Over);
        play.For(0.1);
        Assert.DoesNotContain("fire", play.Screen.Runs.Values);
    }

    /// <summary>A burning trail lights what stands beside it: one light for several metres, the next as the last one goes, and never many of them.</summary>
    [Theory]
    [InlineData(0, 3)]          // she holds it on one place for nine seconds
    [InlineData(12, 13)]
    [InlineData(60, 22)]
    public void ATrailHasFewLights(double speed, int most)
    {
        var play = new Play();
        play.Hears(DragonPhase.Now, 0, Level);
        var (step, out_, when) = (0, 0.0, new List<double>());
        play.For(9, () =>
        {
            out_ += speed / 60;
            play.Screen.Mouth = Mouth with { X = Mouth.X + out_ };
            if (step++ % 2 == 0) play.Breaths.Hear(new DragonAimWord(She, new(20, -3, 0), FireEnds.Ground));
            while (when.Count < play.Screen.Lit.Count) when.Add(play.Now);
        });
        Assert.InRange(play.Screen.Lit.Count, most - 1, most);
        Assert.All(when.Zip(when.Skip(1)), two => Assert.True(two.Second - two.First >= DragonBreaths.LightsApart - 0.02));
        // One shines for 4.6 seconds.
        Assert.All(when, w => Assert.InRange(when.Count(other => other > w - 4.6 && other <= w), 1, 12));
        if (speed == 0) Assert.All(when.Zip(when.Skip(1)), two => Assert.InRange(two.Second - two.First, 3.3, 3.5));
    }

    /// <summary>Somebody aims it: it leaves the mouth this screen draws, whichever way her jaws point, and ends where the server says, on ground or at a wall, or in the air.</summary>
    [Fact]
    public void AnAimedFireGoesWhereItsRiderAims()
    {
        var play = new Play();
        play.Hears(DragonPhase.Sign, 0.35f, Level);
        void Aims(Vector3 off, FireEnds ends) => play.Breaths.Hear(new DragonAimWord(She, off, ends));
        Aims(new(20, -3, 0), FireEnds.Ground);
        play.For(0.35);
        play.Hears(DragonPhase.Now, 0, Level);
        // The server says it thirty times in a second, a screen draws sixty.
        var step = 0;
        play.For(0.5, () => { if (step++ % 2 == 0) Aims(new(20, -3, 0), FireEnds.Ground); });
        var last = play.Screen.Aims[^1];
        Assert.True(last.Splashes);
        Assert.InRange(last.To.DistanceTo(new(play.Screen.Mouth.X + 20, play.Screen.Mouth.Y - 3, play.Screen.Mouth.Z)), 0, 0.05);
        Assert.NotEmpty(play.Screen.Scorched);
        // Up a wall: it splashes there, and the ground isn't scorched for it. It goes over and doesn't jump.
        var from = play.Screen.Aims.Count;
        play.For(0.5, () => { if (step++ % 2 == 0) Aims(new(0, 6, 15), FireEnds.Stands); });
        Assert.True(play.Screen.Aims[^1].Splashes);
        Assert.Equal([DragonKinds.Strike], play.Screen.OnTheGround);
        // Only one that gives way flies apart.
        Assert.Equal([DragonKinds.Blast], play.Screen.Struck);
        play.For(DragonBreaths.BreaksEvery + 0.1, () => { if (step++ % 2 == 0) Aims(new(0, 6, 15), FireEnds.Breaks); });
        Assert.Equal([DragonKinds.Strike], play.Screen.OnTheGround);
        Assert.Equal([DragonKinds.Blast, DragonKinds.Breaks, DragonKinds.Breaks], play.Screen.Struck);
        Assert.All(play.Screen.Aims.Skip(from).Zip(play.Screen.Aims.Skip(from + 1)), two => Assert.InRange(two.First.To.DistanceTo(two.Second.To), 0, 8));
        // Into the air.
        play.For(0.5, () => { if (step++ % 2 == 0) Aims(new(0, 20, 70), FireEnds.Air); });
        Assert.False(play.Screen.Aims[^1].Splashes);
        Assert.InRange(play.Screen.Aims[^1].Metres, 72, 73);
        Assert.Empty(play.Screen.OnTheGround);
        // Nobody says it any more, though she still burns: then it goes by her jaws again.
        play.For(1);
        Assert.InRange(play.Screen.Aims[^1].To.Y, 99.9, 100.1);
        // And one of whom nothing is known has no fire for all that.
        play.Breaths.Hear(new DragonAimWord(new(4711), new(0, -3, 9), FireEnds.Ground));
        play.For(0.1);
        Assert.Single(play.Screen.Runs.Values, "fire");

        var said = new DragonAimWord(She, new(1.5f, -20, 44), FireEnds.Digs, 1.5f);
        var w = new NetWriter();
        said.Encode(w);
        NetReader r = new(w.ToArray());
        Assert.Equal(said, DragonAimWord.Decode(ref r));
        Assert.True(said.Sound && !(said with { Off = Vector3.Zero }).Sound && !(said with { Ends = (FireEnds)9 }).Sound && !(said with { Off = new(float.NaN, 0, 0) }).Sound && !(said with { Off = new(0, 500, 0) }).Sound);
    }

    /// <summary>A tamed one's fire begins in the middle between her open jaws, and all that is at her mouth with it; it still ends where the server says. A wild one's stays where it was.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATamedOnesFireBeginsBetweenHerJaws(bool tamed)
    {
        var play = new Play();
        var (mouth, middle) = (play.Screen.Mouth, play.Screen.Mouth with { Y = play.Screen.Mouth.Y - 0.17 });
        play.Screen.Middle = middle;
        void Aims() { if (tamed) play.Breaths.Hear(new DragonAimWord(She, new(20, -3, 0), FireEnds.Ground)); }
        play.Hears(DragonPhase.Sign, 0.35f, Level);
        Aims();
        play.For(0.35, Aims);
        play.Hears(DragonPhase.Now, 0, Level);
        play.For(0.5, Aims);
        play.Hears(DragonPhase.Over, 0, Level);
        // Longer than a rider's last word counts: the smoke after it comes from there too.
        play.For(DragonBreaths.Coughs + 1);
        var from = tamed ? middle : mouth;
        foreach (var look in (string[])[DragonKinds.Draws, DragonKinds.Maw, DragonKinds.Bursts, DragonKinds.Coughs]) Assert.Equal((look, from), (look, play.Screen.At[look]));
        Assert.All(play.Screen.Aims, a => Assert.InRange(a.Mouth.DistanceTo(from), 0, 0.01));
        if (tamed) Assert.InRange(play.Screen.Aims[^1].To.DistanceTo(new(mouth.X + 20, mouth.Y - 3, mouth.Z)), 0, 0.05);
    }

    /// <summary>What an aimed fire leaves goes by what it meets: a trench glows below the surface, water steams, and nothing flat hangs over a hole that is only just being dug.</summary>
    [Fact]
    public void WhatItLeavesGoesByWhatItMeets()
    {
        foreach (var (ends, there) in new (FireEnds, string[])[] { (FireEnds.Ground, [DragonKinds.Strike, DragonKinds.Trail]), (FireEnds.Digs, [DragonKinds.Strike, DragonKinds.Trench, DragonKinds.Scar, DragonKinds.Scar]), (FireEnds.Stands, [DragonKinds.Strike]), (FireEnds.Water, [DragonKinds.Steam]) })
        {
            var play = new Play();
            var z = 20f;
            play.Hears(DragonPhase.Now, 3, Level);
            // The first blow is on its way: it still says ground.
            play.For(DragonBreaths.KnowsAfter - 0.1, () => play.Breaths.Hear(new DragonAimWord(She, new(0, -3, z += 0.75f), ends == FireEnds.Water ? ends : FireEnds.Ground)));
            Assert.Empty(play.Screen.Scorched);
            play.For(1, () => play.Breaths.Hear(new DragonAimWord(She, new(0, -3, z += 0.75f), ends)));
            Assert.Equal(there.Order(), play.Screen.OnTheGround.Order());
            if (ends == FireEnds.Digs)
            {
                Assert.All(play.Screen.Laid.Where(l => l.Look == DragonKinds.Trench), l => Assert.InRange(l.At.Y, 98.7, 98.9));
                // Its edges lie beside it, on the ground, and never over the hole.
                Assert.All(play.Screen.Laid.Where(l => l.Look == DragonKinds.Scar), l => Assert.True(Math.Abs(l.At.X - Mouth.X) - DragonBreaths.ScarAside is > -0.1 and < 0.8 && l.At.Y is > 100 and < 100.2, $"{l.At}"));
                // She stands, but the end of her fire runs at 45 metres a second: larger pieces, and one side set back, or it would be pairs of spots.
                Assert.All(play.Screen.Sizes.Where(s => s.Look == DragonKinds.Scar), s => Assert.InRange(s.Size, 1.3f, 1.7f));
                var sides = play.Screen.Laid.Where(l => l.Look == DragonKinds.Scar).ToList();
                Assert.InRange(Math.Abs(sides.Where(l => l.At.X > Mouth.X).Max(l => l.At.Z) - sides.Where(l => l.At.X < Mouth.X).Max(l => l.At.Z)), 1, 2.1);
                // Held on one place she burns at the bottom of her hole, and what is seen of it stays where it was.
                play.For(0.5, () => play.Breaths.Hear(new DragonAimWord(She, new(0, -4.8f, z), ends, 1.8f)));
                Assert.Equal(there.Order(), play.Screen.OnTheGround.Order());
                Assert.InRange(play.Screen.Laid.Last(l => l.Look == DragonKinds.Trench).At.Y, 98.7, 98.9);
                Assert.InRange(play.Screen.Laid.Last(l => l.Look == DragonKinds.Strike).At.Y, 98.1, 98.3);
            }
            // At 45 metres a second the end of it still is where it is said to be.
            Assert.InRange(play.Screen.Laid.Last(l => l.Look == there[0]).At.Z - Mouth.Z, z - 3.5, z);
            play.Hears(DragonPhase.Over);
            play.For(3);
            Assert.Empty(play.Screen.Runs);
        }
    }

    /// <summary>The jet spreads on its way, and whoever rides her sees the strike from far off. What burns on is as wide as it hurts.</summary>
    [Fact]
    public void AFireFromFarOffStrikesWider()
    {
        foreach (var (metres, wide, blow) in new[] { (20f, 1f, 1f), (50f, 1.25f, 1.75f), (78f, 1.5f, 1.8f) })
        {
            var play = new Play();
            play.Hears(DragonPhase.Now, 3, Level);
            play.For(1, () => play.Breaths.Hear(new DragonAimWord(She, new(0, -3, metres), FireEnds.Ground)));
            Assert.All(play.Screen.Sizes.Where(s => s.Look is DragonKinds.Strike), s => Assert.Equal(wide, s.Size, 0.02));
            Assert.Equal(blow, Assert.Single(play.Screen.Sizes, s => s.Look == DragonKinds.Blast).Size, 0.02);
            Assert.Contains((DragonKinds.Trail, 1f), play.Screen.Sizes);
        }
    }

    [Fact]
    public void OneThatFliesFastLeavesNoBurstBehind()
    {
        foreach (var (speed, bursts) in new[] { (2.0, true), (45.0, false) })
        {
            var play = new Play();
            void Flies() => play.Screen.Mouth = new(play.Screen.Mouth.X, play.Screen.Mouth.Y, play.Screen.Mouth.Z + speed / 60);
            play.Hears(DragonPhase.Sign, 0.35f, Level);
            play.For(0.35, Flies);
            play.Hears(DragonPhase.Now, 1, Level);
            play.For(0.5, Flies);
            Assert.Equal(bursts, play.Screen.All.Contains(DragonKinds.Bursts));
        }
    }

    /// <summary>In sweep_fire her head goes round at almost 20 metres a second for the last fifth of a second before the fire comes. That is no flying.</summary>
    [Fact]
    public void OneThatThrowsHerHeadRoundStillBurstsOut()
    {
        var play = new Play();
        play.Hears(DragonPhase.Sign, 1.9f, Level);
        play.For(1.7);
        void Throws() => play.Screen.Mouth = new(play.Screen.Mouth.X, play.Screen.Mouth.Y, play.Screen.Mouth.Z + 19.8 / 60);
        play.For(0.2, Throws);
        play.Hears(DragonPhase.Now, 1, Level);
        play.For(0.05, Throws);
        play.For(0.3);
        Assert.Contains(DragonKinds.Bursts, play.Screen.All);
    }

    [Fact]
    public void WithoutGroundInItsWayTheFireEndsWhereItNoLongerHurts()
    {
        var play = new Play();
        play.Hears(DragonPhase.Now, 2, null);
        play.For(1);
        Assert.All(play.Screen.Aims, aim => Assert.True(!aim.Splashes && Math.Abs(aim.Metres - 28) < 0.01));
        Assert.Empty(play.Screen.Scorched);
    }

    [Fact]
    public void ABreathThatIsBrokenOffLeavesNoFireAndNoSmoke()
    {
        var play = new Play();
        play.Hears(DragonPhase.Sign, 1.6f, Level);
        play.For(1);
        play.Hears(DragonPhase.Over);
        play.For(2);
        Assert.Contains((DragonKinds.Draws, BreathTold.BrokenOff), play.Screen.Told.Select(t => (t.Look, t.Told.Far)));
        Assert.Equal([DragonKinds.Draws, DragonKinds.Maw], play.Screen.All);
        Assert.Empty(play.Screen.Runs);
    }

    /// <summary>Two may say the same moment, and one that flies is told of again and again.</summary>
    [Fact]
    public void TheSameWordAgainBeginsNothingAnew()
    {
        var play = new Play();
        foreach (var (phase, seconds) in new[] { (DragonPhase.Sign, 1.6f), (DragonPhase.Now, 1f), (DragonPhase.Over, 0f) })
            for (var i = 0; i < 4; i++)
            {
                play.Hears(phase, i == 0 ? seconds : 0, Level);
                play.For(0.2);
            }
        Assert.Equal([DragonKinds.Draws, DragonKinds.Maw, DragonKinds.Bursts, "fire", DragonKinds.Coughs], play.Screen.All);
    }

    [Theory]
    [InlineData(1.6f, 1.6 + DragonBreaths.Late), InlineData(0f, DragonBreaths.LateUnknown)]
    public void WhenTheLastWordIsLostItGoesOutByItself(float said, double after)
    {
        foreach (var phase in new[] { DragonPhase.Sign, DragonPhase.Now })
        {
            var play = new Play();
            play.Hears(phase, said, Level);
            play.For(after - 0.1);
            Assert.NotEmpty(play.Screen.Runs);
            play.For(DragonBreaths.Coughs + DragonBreaths.CoughsFor + 0.3);
            Assert.Empty(play.Screen.Runs);
            Assert.False(play.Breaths.Any);
        }
    }

    [Fact]
    public void ALongSignShowsOnlyItsLastSeconds()
    {
        var play = new Play();
        play.Hears(DragonPhase.Sign, 5, Level);
        play.For(5 - DragonBreaths.Draws - 0.1);
        Assert.Empty(play.Screen.Runs);
        play.For(0.3);
        Assert.Equal(2, play.Screen.Runs.Count);
    }

    [Fact]
    public void WhereSheIsNotDrawnNothingIsAndWhoSeesHerLaterSeesHerBurn()
    {
        var play = new Play();
        play.Screen.Sees = JawsSeen.Nowhere;
        play.Hears(DragonPhase.Now, 3, Level);
        play.For(1);
        Assert.Empty(play.Screen.All);
        play.Screen.Sees = JawsSeen.NotYet;
        play.For(1 / 60.0);
        play.Screen.Sees = JawsSeen.Drawn;
        play.For(0.5);
        Assert.Equal([DragonKinds.Maw, "fire"], play.Screen.AtHerMouth.Order());
        Assert.DoesNotContain(DragonKinds.Bursts, play.Screen.All);
        play.Screen.Sees = JawsSeen.Nowhere;
        play.For(0.1);
        Assert.Empty(play.Screen.Runs);
    }

    [Theory]
    [InlineData(JawsSeen.Unknown), InlineData(JawsSeen.NotYet)]
    internal void AGameThatCannotSeeHerJawsTakesTheServersWord(JawsSeen sees)
    {
        var play = new Play();
        play.Screen.Sees = sees;
        play.Hears(DragonPhase.Now, 3, Level);
        play.For(1);
        Assert.Equal(Mouth, play.Screen.Aims[^1].Mouth);
        Assert.True(play.Screen.Aims[^1].Splashes);
    }

    [Fact]
    public void WhenTheModGoesNothingStays()
    {
        var play = new Play();
        play.Hears(DragonPhase.Now, 3, Level);
        play.For(1);
        play.Breaths.End();
        Assert.Empty(play.Screen.Runs);
        Assert.False(play.Breaths.Any);
    }

    [Fact]
    public void AnEffectsUpGoesTheWayOfTheFire()
    {
        foreach (var way in new[] { Down12, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitX, Vector3.Normalize(new(-1, -2, 0.5f)) })
            Assert.True(Vector3.Distance(way, Vector3.Transform(Vector3.UnitY, DragonBreaths.Up(way))) < 0.001, $"{way}");
    }

    /// <summary>What draws on a player's screen runs on the game's main thread. Where that game is the server too, World.* answers on another thread alone and throws:
    /// the whole breath was gone in the game, and no test and no server had shown it.</summary>
    [Theory]
    [InlineData("LiveBreaths.cs", "internal sealed class LiveDragonShow")]
    [InlineData("DragonBreaths.cs", null)]
    [InlineData("FireRoom.cs", null)]
    [InlineData("DragonFeels.cs", null)]
    [InlineData("TreesSeen.cs", null)]
    [InlineData("DragonClouds.cs", null)]
    [InlineData("DragonCamera.cs", null)]
    [InlineData("CameraRoom.cs", null)]
    public void WhatDrawsOnAScreenAsksNothingOfTheServersTick(string file, string? until)
    {
        var code = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "src", "Dragon", "Show", file));
        if (until is not null) code = code[..code.IndexOf(until, StringComparison.Ordinal)];
        var asks = code.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && System.Text.RegularExpressions.Regex.IsMatch(l, @"\b(World|Items|Creatures|Players)\.[A-Z]"));
        Assert.Empty(asks);
    }
}
