// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What is seen and heard of a dragon that somebody finishes (<see cref="FinishSeen"/>): all of it once and at its second, on her and the right way round, and nothing left over however it ends.</summary>
public sealed class FinishSeenTests
{
    private const double Zero = 10;
    private static readonly EntityId She = new(7);
    private static readonly WorldPosition Root = new(1000, 60, 1000);

    /// <summary>The first picture of her clip as the game has it, metres and turns from her root (out/dragon/finish/looks/tools/frame.py); and where in it the middle between her eyes, the back of her throat and her wrists are, which have no slot.</summary>
    private static readonly Dictionary<Slot, (Vector3 At, Quaternion Turn)> s_joints = new()
    {
        [Slot.Head] = (new(-0.892f, 0.792f, 5.414f), new(0.3966f, 0.6033f, -0.3748f, 0.5816f)), [Slot.Chest] = (new(-0.033f, 2.012f, 1.005f), new(0.0158f, 0.7002f, -0.0040f, 0.7137f)),
        [Slot.Generic04] = (new(-0.101f, 1.681f, 2.295f), new(0.1897f, 0.6071f, 0.2301f, 0.7365f)), [Slot.Generic00] = (new(-0.309f, 1.000f, 3.021f), new(0.1233f, 0.4773f, 0.1905f, 0.8489f)),
        [Slot.Generic03] = (new(-0.826f, 0.656f, 3.806f), new(0.0789f, 0.4934f, -0.1097f, 0.8592f)), [Slot.Generic02] = (new(-1.089f, 0.771f, 4.764f), new(0.1814f, 0.7364f, -0.2641f, 0.5959f)),
        [Slot.ArmL] = (new(-1.030f, 1.889f, 1.403f), new(-0.0128f, -0.5768f, 0.1597f, 0.8010f)), [Slot.Block] = (new(0.889f, 1.684f, 1.447f), new(0.0450f, -0.9831f, -0.0816f, 0.1578f)),
        [Slot.HandL] = (new(-1.669f, 1.279f, -0.671f), new(-0.2284f, 0.2364f, 0.2314f, 0.9156f)), [Slot.HandR] = (new(3.023f, 1.942f, 0.764f), new(0.2834f, 0.9321f, -0.0306f, 0.2233f)),
    };
    private static readonly Vector3 s_eyes = new(-0.729f, 0.832f, 6.1f), s_leftEye = new(-0.837f, 1.075f, 6.111f), s_throat = new(-1.338f, 0.58f, 5.728f), s_wristLeft = new(-4.275f, 0.225f, 1.125f), s_wristRight = new(5.49f, 0.225f, 2.211f);

    private sealed class Screen : IFeltScreen
    {
        internal sealed class Seen(string look, double since)
        {
            internal readonly string Look = look;
            internal readonly double Since = since;
            internal readonly List<(double At, float[] Numbers)> Told = [];
            internal readonly List<(double At, float Much)> Shone = [];
            internal WorldPosition At, First;
            internal Quaternion Turn;
            internal float Share = 1, Size = 1;
            internal bool Led;
            internal double Ended = double.PositiveInfinity;
        }

        internal readonly List<Seen> All = [];
        internal readonly List<(string Cue, double At)> Heard = [];
        internal readonly List<(double At, double Loud)> Fire = [];
        internal double Clock, FireEnds = double.PositiveInfinity;
        internal bool Drawn = true;
        /// <summary>Which way her nose points, how much larger than in the fight she is, and how the ground lies: metres over her root, at so many metres from it.</summary>
        internal float Nose, Hers = 1;
        internal Func<Vector3, double>? Land;

        internal Seen One(string look) => Assert.Single(All, s => s.Look == look);
        internal WorldPosition World(Vector3 on)
        {
            var off = Vector3.Transform(on * Hers, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Nose));
            return new(Root.X + off.X, Root.Y + off.Y, Root.Z + off.Z);
        }

        public WorldPosition? Here() => Root;
        public FlightFeel Wanted => FlightFeel.Full;
        public bool Flashes { get; set; } = true;
        public float Day { get; set; } = 1;
        public (WorldPosition At, Vector3 Goes)? Flying(EntityId body, Slot slot) => Drawn && body == She && s_joints.TryGetValue(slot, out var on) ? (World(on.At), Vector3.Zero) : null;
        public Quaternion? Turned(EntityId body, Slot slot) => Drawn && body == She && s_joints.TryGetValue(slot, out var on) ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, Nose) * on.Turn : null;
        public double? Ground(WorldPosition at) => Land is { } land ? Root.Y + land(new((float)(at.X - Root.X), (float)(at.Y - Root.Y), (float)(at.Z - Root.Z))) : null;

        private VfxHandle Adds(string look, WorldPosition at, Quaternion turn, float size, float share, ReadOnlySpan<float> numbers, bool led)
        {
            All.Add(new(look, Clock) { At = at, First = at, Turn = turn, Size = size, Share = share, Led = led });
            All[^1].Told.Add((Clock, numbers.ToArray()));
            return new((uint)All.Count);
        }
        private Seen Of(VfxHandle look) => All[(int)look.Value - 1];
        public VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines)
        {
            var made = Adds(look, at, turn, size, 1, numbers, true);
            Shines(made, shines);
            return made;
        }
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => Show(look, at, turn, size, number0, number7, lasts, 1);
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts, float share)
        {
            Assert.Null(lasts);  // it is over by itself, as its file says
            return Adds(look, at, turn, size, share, [number0, 0, 0, 0, 0, 0, 0, number7], false);
        }
        public void Tells(VfxHandle look, ReadOnlySpan<float> numbers) => Of(look).Told.Add((Clock, numbers.ToArray()));
        public void Shines(VfxHandle light, float much) => Of(light).Shone.Add((Clock, much));
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn)
        {
            Assert.Equal(double.PositiveInfinity, Of(look).Ended);
            (Of(look).At, Of(look).Turn) = (at, turn);
        }
        public void Stops(VfxHandle look)
        {
            Assert.Equal(double.PositiveInfinity, Of(look).Ended);
            Of(look).Ended = Clock;
        }
        public void CallsOff(VfxHandle look) { }
        public void Sounds(DragonCue cue, WorldPosition from, double loud) => Heard.Add((cue.Cue, Clock));
        public SoundHandle Loops(DragonCue cue, EntityId on, double loud)
        {
            Assert.Equal("finish-fire", cue.Cue);
            Fire.Add((Clock, loud));
            FireEnds = double.PositiveInfinity;
            return new(1);
        }
        public void Louder(SoundHandle loop, double loud) => Fire.Add((Clock, loud));
        public void Quiet(SoundHandle loop) => FireEnds = Clock;
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way) { (mouth, way) = (Root, Vector3.UnitZ); return default; }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => throw new InvalidOperationException(look);
        public VfxHandle Wear(string look, EntityId body, Slot slot) => throw new InvalidOperationException(look);
        public void Shake(double now, double metres, double hertz, double down) { }
        public void Knock(double now, Vector3 way, double metres, bool thrown) { }

        /// <summary>Nothing is left that somebody would have to end, and no fire is heard.</summary>
        internal void IsOut()
        {
            Assert.All(All.Where(s => s.Led), s => Assert.True(s.Ended <= Clock, s.Look));
            Assert.True(Fire.Count == 0 || FireEnds <= Clock);
        }
    }

    /// <summary>The scene from that second to the other, with the blow as <see cref="FinishShow"/> says it.</summary>
    private static FinishSeen Runs(Screen screen, double from, double to, double pictures = 60, bool less = false, bool filmed = false, Action<FinishSeen, double>? does = null)
    {
        screen.Clock = Zero + from;
        var seen = new FinishSeen(screen, She, screen.Hers, less, from, Zero + from) { Filmed = filmed };
        for (var (k, goes) = (0, true); goes && from + k / pictures <= to; k++)
        {
            var t = from + k / pictures;
            screen.Clock = Zero + t;
            if (t >= FinishTimes.Blow) seen.Struck();
            does?.Invoke(seen, t);
            goes = seen.Step(screen.Clock);
        }
        return seen;
    }

    [Theory, InlineData(30), InlineData(60), InlineData(144)]
    public void EverythingComesOnceAtItsSecondAndNothingIsLeft(double pictures)
    {
        var screen = new Screen { Day = 0 };
        var seen = Runs(screen, 0, 20, pictures, filmed: true);
        Assert.False(seen.Step(screen.Clock));
        screen.IsOut();
        void Comes(string look, double at, double ends = double.PositiveInfinity)
        {
            var one = screen.One(look);
            Assert.InRange(one.Since - Zero - at, -0.001, 1.01 / pictures);
            if (!double.IsInfinity(ends)) Assert.InRange(one.Ended - Zero - ends, -0.15, 0.15);
        }
        Comes(DragonKinds.FinishJaws, 0, FinishSeen.Smokes + 0.7);
        Comes(DragonKinds.FinishBreath, FinishSeen.Breathes);
        Comes(DragonKinds.FinishBursts, FinishSeen.Blow, FinishSeen.Blow + 4);
        Comes(DragonKinds.FinishCracks, FinishSeen.Blow, FinishSeen.Blow + 3);
        Comes(DragonKinds.FinishEmbers, FinishSeen.Blow + 0.15, FinishSeen.Over);
        // Her right wing falls first, and then her left one.
        Assert.All(screen.All.Where(s => s.Look == DragonKinds.FinishFalls).Select(s => s.Since - Zero).Zip([FinishSeen.Right, FinishSeen.Left], (is_, wanted) => is_ - wanted), off => Assert.InRange(off, -0.001, 1.01 / pictures));
        Assert.Equal(2, screen.All.Count(s => s.Look == DragonKinds.FinishFalls));
        Assert.InRange(screen.One(DragonKinds.FinishRuns).Since - Zero, FinishSeen.Runs, FinishSeen.Runs + 0.1);
        Assert.InRange(screen.One(DragonKinds.FinishSmoke).Ended - Zero, FinishSeen.Over - 0.3, FinishSeen.Over + 0.05);
        // The light of the film goes with the film's end.
        Assert.True(screen.One(DragonKinds.FinishLamp).Ended - Zero <= FinishTimes.Ends + 0.75);
        // Her fire is highest at the blow, as she is heard.
        var top = screen.One(DragonKinds.FinishJaws).Told.MaxBy(told => told.Numbers[0]);
        Assert.InRange(top.At - Zero - FinishSeen.Blow, -0.05, 0.05);
        Assert.InRange(top.Numbers[0], 1.5f, 1.6f);
        Assert.InRange(screen.Fire.MaxBy(f => f.Loud).At - Zero - FinishSeen.Blow, -0.05, 0.05);
        // Both boots, and everything else once.
        Assert.Equal(FinishSeen.Cues.Select(c => c.Cue).Where(c => c != "finish-fire").Append("finish-steps").Order(), screen.Heard.Select(h => h.Cue).Order());
        Assert.All(screen.Heard.Where(h => h.Cue == "finish-steps").Select(h => h.At - Zero).Zip([FinishSeen.OnJaw, FinishSeen.OnCheek], (is_, wanted) => is_ - wanted), off => Assert.InRange(off, -0.05, 0.02));
    }

    [Theory, InlineData(0f, 1f), InlineData(2f, 1f), InlineData(-1.2f, 1.6f)]
    public void ItIsOnHerTheRightWayRound(float nose, float hers)
    {
        var screen = new Screen { Nose = nose, Hers = hers };
        Runs(screen, 0, FinishSeen.Left + 0.1);
        var jaws = screen.One(DragonKinds.FinishJaws);
        Assert.Equal(hers, jaws.Size, 3);
        WorldPosition In(Vector3 frame) => new(jaws.At.X + Off(frame).X, jaws.At.Y + Off(frame).Y, jaws.At.Z + Off(frame).Z);
        Vector3 Off(Vector3 frame) => Vector3.Transform(frame * hers, jaws.Turn);
        // The frame in which the looks are made: her eyes are 0.70 ahead and 0.10 up in it, the left one 0.27 to the left, and the back of her throat is under it.
        Near(screen.World(s_eyes), In(new(0, 0.10f, 0.70f)), 0.05 * hers);
        Near(screen.World(s_leftEye), In(new(-0.27f, 0.10f, 0.70f)), 0.05 * hers);
        Near(screen.World(s_throat), In(new(0, -0.54f, 0.25f)), 0.06 * hers);
        // Both wings throw up their dust three quarters of the way to the wrist, on the ground, along the wing.
        foreach (var (arm, wrist) in new[] { (s_joints[Slot.ArmL].At, s_wristLeft), (s_joints[Slot.Block].At, s_wristRight) })
        {
            var on = Vector3.Lerp(arm, wrist, 0.75f);
            var dust = Assert.Single(screen.All, s => s.Look == DragonKinds.FinishFalls && s.At.DistanceTo(screen.World(on with { Y = 0 })) < 0.3 * hers);
            var way = Vector3.Transform(Vector3.UnitZ, dust.Turn);
            var wing = Vector3.Transform((wrist - arm) with { Y = 0 }, Quaternion.CreateFromAxisAngle(Vector3.UnitY, nose));
            Assert.True(Vector3.Dot(way, Vector3.Normalize(wing)) > 0.99f);
        }
    }

    private static void Near(WorldPosition wanted, WorldPosition is_, double metres) => Assert.True(wanted.DistanceTo(is_) <= metres, $"{wanted.DistanceTo(is_):0.000} m off");

    [Fact]
    public void TheSparkRunsFromHerBreastToHerThroatWithoutAJump()
    {
        var screen = new Screen();
        List<WorldPosition> way = [];
        Runs(screen, FinishSeen.Runs - 0.1, FinishSeen.Smokes + 0.3, does: (_, _) =>
        {
            if (screen.All.Find(s => s.Look == DragonKinds.FinishRuns) is { } spark && double.IsInfinity(spark.Ended)) way.Add(spark.At);
        });
        Assert.True(way.Count > 60);
        Near(screen.World(s_joints[Slot.Chest].At), way[0], 0.7);
        Near(screen.World(s_throat), way[^1], 0.08);
        Assert.All(way.Zip(way.Skip(1)), step => Assert.True(step.First.DistanceTo(step.Second) < 0.12));
    }

    [Theory, InlineData(0f, 1f), InlineData(2f, 1.6f)]
    public void WhatBurstOutOfHerBurnsDownOnTheGroundBeforeHerJaws(float nose, float hers)
    {
        static float Brightest(Screen screen) => screen.One(DragonKinds.FinishEmbers).Shone.Max(s => s.Much);
        var night = new Screen { Nose = nose, Hers = hers, Day = 0 };
        // Her head goes on moving; they lie where they fell.
        Runs(night, 0, 20, does: (_, t) => night.Nose = nose + (t > FinishSeen.Blow + 0.5 ? 0.1f : 0));
        night.Nose = nose;
        var embers = night.One(DragonKinds.FinishEmbers);
        Assert.Equal(embers.First, embers.At);
        Assert.Equal(hers, embers.Size, 3);
        Near(night.World(new(-2.3f, 0.1f, 7.05f)), embers.At, 0.35 * hers);
        Assert.InRange(Brightest(night), 0.99f, 1);
        Screen day = new() { Day = 1 }, less = new() { Day = 0 };
        Runs(day, 0, 20);
        Runs(less, 0, 20, less: true);
        Assert.InRange(Brightest(day), 0.25f, 0.35f);
        Assert.InRange(Brightest(less), 0.5f, 0.7f);
    }

    [Fact]
    public void CalledOffBeforeTheBlowNothingIsLeftAndNothingComes()
    {
        var screen = new Screen();
        var seen = Runs(screen, 0, FinishSeen.Blow - 0.3);
        seen.CallsOff();
        screen.IsOut();
        var (looks, sounds) = (screen.All.Count, screen.Heard.Count);
        for (var k = 0; k < 600; k++)
        {
            screen.Clock += 1 / 60.0;
            Assert.False(seen.Step(screen.Clock));
        }
        Assert.Equal((looks, sounds), (screen.All.Count, screen.Heard.Count));
        Assert.DoesNotContain(screen.All, s => s.Look == DragonKinds.FinishBursts);
    }

    [Fact]
    public void AfterTheBlowSheBurnsOutHoweverItEnds()
    {
        var screen = new Screen();
        Runs(screen, 0, 20, does: (seen, t) => { if (t > FinishSeen.Blow + 0.1) seen.CallsOff(); });
        Assert.True(screen.One(DragonKinds.FinishSmoke).Ended - Zero > FinishSeen.Smokes + 2);
        screen.IsOut();
    }

    [Fact]
    public void WithoutTheServersBlowNothingBurstsOut()
    {
        var screen = new Screen { Clock = Zero };
        var seen = new FinishSeen(screen, She, 1, false, 0, Zero);
        for (var t = 0.0; t < FinishSeen.Blow + 0.2; t += 1 / 60.0) seen.Step(screen.Clock = Zero + t);
        Assert.DoesNotContain(screen.All, s => s.Look is DragonKinds.FinishBursts or DragonKinds.FinishCracks);
        seen.CallsOff();
        screen.IsOut();
    }

    [Fact]
    public void WhoeverComesLateSeesTheRestAndHearsNothingThatIsOver()
    {
        var screen = new Screen();
        Runs(screen, FinishSeen.Smokes + 0.5, 20);
        Assert.Equal([DragonKinds.FinishJaws, DragonKinds.FinishSmoke], screen.All.Select(s => s.Look).Distinct().Order());
        Assert.Empty(screen.Heard);
        screen.IsOut();
    }

    [Fact]
    public void ItGoesOutWhileSheIsntDrawnAndComesBackWithHer()
    {
        var screen = new Screen();
        Runs(screen, 0, 3.4, does: (_, t) => screen.Drawn = t is < 1 or > 3);
        var jaws = screen.All.Where(s => s.Look == DragonKinds.FinishJaws).ToList();
        Assert.Equal(2, jaws.Count);
        Assert.InRange(jaws[0].Ended - Zero, 1.45, 1.6);
        Assert.InRange(jaws[1].Since - Zero, 3, 3.05);
        Assert.DoesNotContain(screen.All, s => s.Look == DragonKinds.FinishBreath);
    }

    [Fact]
    public void ItsLightIsThereInTheFilmAtNightAndNowhereElse()
    {
        static float Lamp(float day, bool filmed)
        {
            var screen = new Screen { Day = day };
            Runs(screen, 0, 3, filmed: filmed);
            return screen.All.Find(s => s.Look == DragonKinds.FinishLamp)?.Shone[^1].Much ?? 0;
        }
        Assert.Equal(0, Lamp(1, true));
        Assert.Equal(0, Lamp(0, false));
        Assert.InRange(Lamp(0, true), 0.99f, 1);
        Assert.InRange(Lamp(0.3f, true), 0.3f, 0.7f);
        // The film ends in the middle of it: the light goes too, and not from one picture to the next.
        var screen = new Screen { Day = 0 };
        Runs(screen, 0, 3, filmed: true, does: (seen, t) => seen.Filmed = t < 2);
        Assert.InRange(screen.One(DragonKinds.FinishLamp).Ended - Zero, 2.3, 2.5);
    }

    [Fact]
    public void WhoeverWantsNoFlashesAndAServerThatShowsLessHaveLessLightAndTheSameScene()
    {
        static Screen Whole(bool flashes, bool less)
        {
            var screen = new Screen { Flashes = flashes };
            Runs(screen, 0, 20, less: less);
            return screen;
        }
        var (all, dim, less) = (Whole(true, false), Whole(false, false), Whole(true, true));
        foreach (var one in (Screen[])[dim, less])
        {
            Assert.Equal(all.All.Select(s => s.Look).Order(), one.All.Select(s => s.Look).Order());
            Assert.True(one.One(DragonKinds.FinishBursts).Shone[0].Much < 0.4f);
            Assert.True(one.One(DragonKinds.FinishJaws).Shone.Max(s => s.Much) < 0.65f * all.One(DragonKinds.FinishJaws).Shone.Max(s => s.Much));
        }
        Assert.All(less.All.Where(s => !s.Led), s => Assert.Equal(0.5f, s.Share));
        Assert.All(dim.All, s => Assert.Equal(1, s.Share));
    }

    [Fact]
    public void WhatFallsLiesOnTheGroundThereIs()
    {
        // The ground rises a quarter of a metre with every metre to her left.
        var screen = new Screen { Land = on => -0.25 * on.X };
        Runs(screen, 0, FinishSeen.Left + 0.1);
        var bursts = screen.One(DragonKinds.FinishBursts);
        Assert.Equal(screen.World(s_joints[Slot.Head].At).Y - Root.Y + 0.25 * s_joints[Slot.Head].At.X, bursts.Told[0].Numbers[7], 2);
        Assert.All(screen.All.Where(s => s.Look == DragonKinds.FinishFalls), s => Assert.Equal(Root.Y - 0.25 * (s.At.X - Root.X), s.At.Y, 2));
        var embers = screen.One(DragonKinds.FinishEmbers);
        Assert.Equal(Root.Y - 0.25 * (embers.At.X - Root.X) + 0.1, embers.At.Y, 2);
    }

    [Fact]
    public void HerSkinGlowsOnceMoreAndGoesOut()
    {
        Assert.InRange(FinishSeen.Glow(0), 0.01f, 0.05f);
        Assert.Equal(1, FinishSeen.Glow(FinishSeen.Blow), 2);
        Assert.Equal(0, FinishSeen.Glow(FinishSeen.Smokes + 0.3), 3);
        for (var t = -1.0; t < 12; t += 0.01)
        {
            Assert.InRange(FinishSeen.Glow(t), 0, 1);
            Assert.InRange(FinishSeen.Glow(t + 0.01) - FinishSeen.Glow(t), -0.05f, 0.05f);
        }
    }
}
