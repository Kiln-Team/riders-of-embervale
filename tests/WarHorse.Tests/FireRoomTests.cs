// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How much of the dragons' fire one screen shows at the same time (<see cref="FireRoom"/>).</summary>
public sealed class FireRoomTests(ITestOutputHelper says)
{
    private const double Hz = 60;
    private static readonly WorldPosition Me = new(1000, 101.6, 2000);

    /// <summary>A part of an effect as the file has it.</summary>
    private readonly record struct Part(double Rate, double Burst, double Lo, double Hi, double For);

    private static readonly Dictionary<string, Part[]> Files = JsonDocument
        .Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.vfx.json")), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement.GetProperty("vfx")
        .EnumerateObject().Where(static p => p.Value.TryGetProperty("particles", out _)).ToDictionary(static p => p.Name, static p => p.Value.GetProperty("particles").EnumerateArray().Select(static e =>
        {
            double Of(string name) => e.TryGetProperty(name, out var v) ? v.GetDouble() : 0;
            var life = e.GetProperty("lifetime");
            var (lo, hi) = life.ValueKind == JsonValueKind.Array ? (life[0].GetDouble(), life[1].GetDouble()) : (life.GetDouble(), life.GetDouble());
            return new Part(Of("rate"), Of("burst"), lo, hi, Of("duration"));
        }).ToArray());

    /// <summary>A screen that counts by itself, piece by piece, by the lifetimes in the file: it knows nothing of what <see cref="FireRoom"/> believes.</summary>
    private sealed class Counts : IFireScreen
    {
        internal sealed class Effect(string look, WorldPosition at, double born)
        {
            internal readonly string Look = look;
            internal WorldPosition At = at;
            internal readonly double Born = born;
            internal bool Comes = true;
            internal double Share = 1, Left = 1;
            internal readonly List<(double At, double Many, Part Of)> Pieces = [];
            internal double Alive(double now) => Pieces.Sum(p => p.Many * (now - p.At < p.Of.Lo ? 1 : now - p.At >= p.Of.Hi ? 0 : (p.Of.Hi - (now - p.At)) / (p.Of.Hi - p.Of.Lo)));
        }

        private uint _next;
        internal double Now;
        internal readonly Dictionary<uint, Effect> All = [];
        internal readonly Dictionary<uint, (WorldPosition Mouth, Vector3 Way)> Dragons = [];
        internal readonly List<(string Look, WorldPosition At, float Share)> Once_ = [];
        internal int Begun, Popped, Jets, JetsEnded;

        internal double Pieces => All.Values.Sum(e => e.Alive(Now));
        internal IEnumerable<Effect> Of(string look) => All.Values.Where(e => e.Look == look);

        internal void Goes(double passed)
        {
            foreach (var (id, e) in All.ToList())
            {
                foreach (var part in Files.GetValueOrDefault(e.Look, []))
                    if (e.Comes && part.Rate > 0 && (part.For == 0 || Now - e.Born < part.For)) e.Pieces.Add((Now, part.Rate * passed * e.Share, part));
                e.Pieces.RemoveAll(p => Now - p.At >= p.Of.Hi);
                if (!e.Comes && e.Pieces.Count == 0) All.Remove(id);
            }
        }

        private VfxHandle New(string look, WorldPosition at, float share = 1)
        {
            var e = All[++_next] = new(look, at, Now);
            foreach (var part in Files.GetValueOrDefault(look, []))
                if (part.Burst > 0) e.Pieces.Add((Now, part.Burst * share, part));
            return new(_next);
        }

        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = Dragons[body.Value];
            return JawsSeen.Drawn;
        }
        public WorldPosition? Throat(EntityId body) => null;
        internal int Lit;
        public void Burns(WorldPosition at, double seconds, float metres) => Lit++;
        public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told)
        {
            Begun++;
            return New(look, at);
        }
        public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told) => Running(look).At = at;
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => Once(look, at, turn, size, 1);
        public void Once(string look, WorldPosition at, Quaternion turn, float size, float share)
        {
            Once_.Add((look, at, share));
            All[New(look, at, share).Value].Comes = false;
        }
        public VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes)
        {
            Jets++;
            return New("fire", mouth);
        }
        public void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes) => Assert.Equal("fire", Running(fire).Look);
        // As Kiln has it: one that was stopped is forgotten, and nothing can be said to it any more.
        public void End(VfxHandle look, bool atOnce)
        {
            var e = Running(look);
            if (e.Look == "fire") JetsEnded++;
            if (atOnce && e.Left > 0.1 && e.Alive(Now) > 1 && e.Look != DragonKinds.Maw) Popped++;
            e.Comes = false;
            if (atOnce) All.Remove(look.Value);
        }
        public void Thins(VfxHandle look, float share) => Running(look).Share = share;
        public void Fades(VfxHandle look, float left)
        {
            var e = Running(look);
            Assert.True(left <= e.Left);
            e.Left = left;
        }
        private Effect Running(VfxHandle look)
        {
            Assert.True(All.TryGetValue(look.Value, out var e) && e.Comes, "something is said to an effect that was stopped");
            return e!;
        }
    }

    private sealed class Scene
    {
        internal readonly Counts Screen = new() { Now = 50 };
        internal readonly FireRoom Room;
        internal readonly DragonBreaths Breaths;
        internal double Most;
        private bool _wild;
        internal Scene() => Breaths = new(Room = new(Screen));

        /// <summary>One that burns from this mouth.</summary>
        internal EntityId Dragon(uint id, WorldPosition mouth, Vector3 way)
        {
            Screen.Dragons[id] = (mouth, Vector3.Normalize(way));
            return new(id);
        }

        internal void Hears(EntityId she, DragonPhase phase, float seconds = 0) =>
            Breaths.Hear(new DragonBreathWord(she, phase, seconds, 28, Screen.Dragons[she.Value].Mouth, Screen.Dragons[she.Value].Way, new(3, 0, 0)));

        internal void For(double seconds, Action<double>? each = null)
        {
            for (var i = 0; i < Math.Round(seconds * Hz); i++)
            {
                Screen.Now += 1 / Hz;
                Screen.Goes(1 / Hz);
                each?.Invoke(Screen.Now);
                Room.Begins(Screen.Now, Me, Breaths.WildBurns);
                Breaths.Step(Screen.Now);
                Room.Fits();
                Most = Math.Max(Most, Screen.Pieces);
                // What it believes is what there is. Of a wild one's patches it only knows about how many they are.
                _wild |= Breaths.WildBurns;
                if (!_wild) Assert.Equal(Screen.Pieces, Room.Pieces(Screen.Now), 12.0);
            }
        }
    }

    [Fact]
    public void ItKnowsWhatTheFileHas()
    {
        foreach (var (look, parts) in FireRoom.Parts)
            Assert.Equal(Files[look].Select(static p => new FirePart(p.Rate, (int)p.Burst, p.Lo, p.Hi, p.For)), parts);
        Assert.Equal(DragonKinds.Pieces * Files[DragonKinds.Flames].Sum(static p => p.Burst), FireRoom.Patches, 10.0);
    }

    /// <summary>Two dragons burn walls that give way, near and far, and a wild one draws breath and sweeps the ground between them.</summary>
    [Fact]
    public void TwoDragonsAtWallsAndTheWildOnesSweepStayUnderTheCeiling()
    {
        var scene = new Scene();
        var one = scene.Dragon(1, new(1000, 110, 1990), new(0, -0.2f, 1));
        var two = scene.Dragon(2, new(1080, 115, 2000), new(0, -0.2f, 1));
        var wild = scene.Dragon(3, new(1030, 103, 2010), new(0, -0.21f, 1));
        var (top, when) = (0.0, "");
        void Walls(double now)
        {
            // Each breaks through and goes on over the ground now and then.
            var over = now % 5 < 3.5 ? FireEnds.Breaks : FireEnds.Digs;
            scene.Breaths.Hear(new DragonAimWord(one, new(0, -6, 30 + (float)(now % 5)), over));
            scene.Breaths.Hear(new DragonAimWord(two, new(10, -8, 60 + (float)(now % 5)), FireEnds.Breaks));
            Assert.All(scene.Screen.Of(DragonKinds.Strike).Where(e => e.Comes && e.At.X < 1010), e => Assert.Equal(1, e.Share));
            Assert.All(scene.Screen.All.Values.Where(e => e.Comes), e => Assert.InRange(e.Share, e.Look == DragonKinds.Draws ? FireRoom.LeastSign : e.Look == DragonKinds.Strike ? FireRoom.Least : 0, 1));
            if (scene.Screen.Pieces > top) (top, when) = (scene.Screen.Pieces, $"{now - 50:0.0} s: " + string.Join(", ", scene.Screen.All.Values.GroupBy(e => e.Look).Select(g => $"{g.Key[(g.Key.IndexOf('-') + 1)..]} {g.Sum(e => e.Alive(now)):0}")));
        }
        scene.Hears(one, DragonPhase.Now, 30);
        scene.Hears(two, DragonPhase.Now, 30);
        scene.For(6, Walls);
        scene.Hears(wild, DragonPhase.Sign, 1.9f);
        scene.For(1.9, Walls);
        scene.Hears(wild, DragonPhase.Now, 2.6f);
        var burnt = 0;
        var from = scene.Screen.Now;
        scene.For(2.6, now =>
        {
            Walls(now);
            // The server has Kiln draw them, one after the other as the fire goes over them.
            if (now - from > burnt * 0.4 && burnt < DragonKinds.Pieces) scene.Screen.Once(DragonKinds.Flames, new(1030, 100, 2020 + 7.5 * burnt++), Quaternion.Identity, 1);
            scene.Screen.Dragons[3] = (scene.Screen.Dragons[3].Mouth, Vector3.Normalize(new((float)Math.Sin(now * 1.2), -0.21f, (float)Math.Cos(now * 1.2))));
        });
        scene.Hears(wild, DragonPhase.Over);
        scene.For(8, Walls);
        says.WriteLine($"most {scene.Most:0} at {when}");
        says.WriteLine($"begun {scene.Screen.Begun}, popped {scene.Screen.Popped}, walls near {scene.Screen.Once_.Count(o => o.Look == DragonKinds.Breaks && o.At.X < 1020)} far {scene.Screen.Once_.Count(o => o.Look == DragonKinds.Breaks && o.At.X > 1020)}");
        Assert.InRange(scene.Most, 600, FireRoom.Most);
        // None of the three jets went out before its time.
        Assert.Equal((3, 1), (scene.Screen.Jets, scene.Screen.JetsEnded));
        Assert.Equal(0, scene.Screen.Popped);
    }

    /// <summary>One dragon digs as long as its rider likes: its strike, its jet and all of its trench stay whole. Without the smoke there is room for all of it.</summary>
    [Fact]
    public void OneThatDigsForLongKeepsAllOfItsTrench()
    {
        var scene = new Scene();
        var one = scene.Dragon(1, new(1000, 130, 1990), new(0, -0.5f, 1));
        scene.Hears(one, DragonPhase.Now, 30);
        void Digs(double now)
        {
            // She flies at 12 metres a second.
            scene.Screen.Dragons[1] = (new(1000, 130, 1990 + (now - 50) * 12), scene.Screen.Dragons[1].Way);
            scene.Breaths.Hear(new DragonAimWord(one, new(0, -30, 40), FireEnds.Digs));
        }
        scene.For(20, now =>
        {
            Digs(now);
            Assert.All(scene.Screen.All.Values, e => Assert.Equal(1, e.Left));
        });
        says.WriteLine($"most {scene.Most:0}, begun {scene.Screen.Begun}");
        Assert.InRange(scene.Most, 500, FireRoom.Most - FireRoom.Spare);
        Assert.InRange(scene.Screen.Of(DragonKinds.Trench).Count(), 3, 5);
        Assert.Equal(0, scene.Screen.Popped);
        Assert.Equal(1, Assert.Single(scene.Screen.Of(DragonKinds.Strike), e => e.Comes).Share);
        // It ends: all of it burns out, and nothing is left behind.
        scene.Hears(one, DragonPhase.Over);
        scene.For(1);
        Assert.NotEmpty(scene.Screen.Of(DragonKinds.Trench));
        scene.For(10);
        Assert.Empty(scene.Screen.All);
        Assert.False(scene.Room.Any || scene.Breaths.Any);
    }

    /// <summary>Of two that dig, the one farther away leaves less behind, and strikes thinner only if that isn't enough.</summary>
    [Fact]
    public void TheFarthestGoesFirst()
    {
        var scene = new Scene();
        var near = scene.Dragon(1, new(1000, 130, 1990), new(0, -0.5f, 1));
        var far = scene.Dragon(2, new(1200, 130, 1990), new(0, -0.5f, 1));
        // Two of them have room for all they burn.
        var farther = scene.Dragon(3, new(1300, 130, 1990), new(0, -0.5f, 1));
        scene.Hears(near, DragonPhase.Now, 30);
        scene.Hears(far, DragonPhase.Now, 30);
        scene.Hears(farther, DragonPhase.Now, 30);
        var gone = 0;
        scene.For(12, now =>
        {
            scene.Breaths.Hear(new DragonAimWord(near, new(0, -30, 30 + (float)(now - 50) * 3), FireEnds.Digs));
            scene.Breaths.Hear(new DragonAimWord(far, new(0, -30, 30 + (float)(now - 50) * 3), FireEnds.Digs));
            scene.Breaths.Hear(new DragonAimWord(farther, new(0, -30, 30 + (float)(now - 50) * 3), FireEnds.Digs));
            // Of one trench the oldest goes first.
            foreach (var trench in scene.Screen.Of(DragonKinds.Trench).ToLookup(e => Math.Round(e.At.X / 100)))
            {
                var goes = trench.Where(e => e.Left < 1).ToList();
                gone += goes.Count;
                Assert.All(goes, g => Assert.All(trench.Except(goes), e => Assert.True(g.Born < e.Born)));
            }
        });
        Assert.NotEqual(0, gone);
        double Lies(bool isFar) => scene.Screen.All.Values.Where(e => e.Look is DragonKinds.Trench or DragonKinds.Scar && e.At.X > 1250 == isFar && (e.At.X < 1100 || isFar)).Sum(e => e.Alive(scene.Screen.Now));
        says.WriteLine($"most {scene.Most:0}, begun {scene.Screen.Begun}, near {Lies(false):0} far {Lies(true):0}, popped {scene.Screen.Popped}");
        Assert.InRange(scene.Most, 800, FireRoom.Most);
        Assert.True(Lies(false) > 2 * Lies(true) && Lies(false) > 150, $"{Lies(false)} {Lies(true)}");
        Assert.All(scene.Screen.Of(DragonKinds.Strike).Where(e => e.Comes), e => Assert.Equal(1, e.Share));
        // Nothing comes and goes at every step.
        Assert.InRange(scene.Screen.Begun, 6, 60);
    }

    /// <summary>The next stretch begins before the last ends, at the same place: there is no gap.</summary>
    [Fact]
    public void AStripHasNoGaps()
    {
        var scene = new Scene();
        var one = scene.Dragon(1, new(1000, 103, 1990), new(0, -0.2f, 1));
        scene.Hears(one, DragonPhase.Now, 6);
        var z = 5f;
        scene.For(6, _ =>
        {
            scene.Breaths.Hear(new DragonAimWord(one, new(0, -3, z += 0.3f), FireEnds.Ground));
            if (scene.Screen.Now > 50 + DragonBreaths.KnowsAfter + 0.1) Assert.Contains(scene.Screen.Of(DragonKinds.Trail), e => e.Comes && e.Share == 1);
        });
        var born = scene.Screen.Of(DragonKinds.Trail).Select(e => e.Born).Order().ToList();
        Assert.InRange(born.Count, 3, 4);
        Assert.All(born.Zip(born.Skip(1)), two => Assert.Equal(FireRoom.StretchFor, two.Second - two.First, 0.05));
    }

    [Fact]
    public void WhenTheModGoesWhatStillBurnsOutGoesToo()
    {
        var scene = new Scene();
        var one = scene.Dragon(1, new(1000, 103, 1990), new(0, -0.2f, 1));
        scene.Hears(one, DragonPhase.Now, 6);
        scene.For(5);
        scene.Breaths.End();
        scene.Room.Stop();
        Assert.DoesNotContain(scene.Screen.All.Values, e => e.Comes);
        Assert.False(scene.Room.Any);
    }
}
