// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public class BurntGroundTests
{
    private sealed class Land : IBurntHost
    {
        internal readonly List<DragonBurntWord> Told = [];
        internal List<WorldPosition> Here = [new(0, 0, 0)];
        internal double Base = 1000;
        public void Tell(DragonBurntWord word) => Told.Add(word);
        public double FromBase(WorldPosition at) => Math.Max(0, Base - at.X);
        internal Func<double, double, double?> Height = static (x, _) => 5 + x * 0.1;
        internal Func<WorldPosition, bool> Wet = static _ => false;
        internal int Asked;
        public double? Ground(WorldPosition from, double down)
        {
            Asked++;
            return Height(from.X, from.Z) is { } y && y <= from.Y && y >= from.Y - down ? y : null;
        }
        public bool Earth(WorldPosition ground) => !Wet(ground);
        public IReadOnlyList<WorldPosition> Players() => Here;
    }

    private sealed class Screen : IBurntScreen
    {
        internal readonly Dictionary<uint, (bool Cracks, WorldPosition At, Vector3 Metres)> There = [];
        internal readonly List<uint> Faded = [], Cut = [];
        internal WorldPosition Eye;
        internal bool Works = true;
        internal int Tried;
        /// <summary>When it is, and until when what has ended still fades: as long the game keeps it.</summary>
        internal double Now;
        internal readonly List<double> Fade = [];
        internal int All => There.Count + Edges.Count + Fade.Count(until => until > Now);
        private uint _next;
        public WorldPosition? Here() => Eye;
        public VfxHandle Burnt(bool cracks, WorldPosition at, Quaternion turn, Vector3 metres)
        {
            Tried++;
            if (!Works) return VfxHandle.None;
            There[++_next] = (cracks, at, metres);
            return new(_next);
        }
        public void Lies(VfxHandle mark, WorldPosition at, Quaternion turn, Vector3 metres) => There[mark.Value] = There[mark.Value] with { At = at, Metres = metres };
        public bool Lives(VfxHandle mark) => There.ContainsKey(mark.Value) || Edges.ContainsKey(mark.Value);
        public void End(VfxHandle look, bool atOnce)
        {
            if (There.Remove(look.Value) && !atOnce) Fade.Add(Now + 20);                             // killTimeInSeconds in blocks/dragon-burnt.json
            (atOnce ? Cut : Faded).Add(look.Value);
            Edges.Remove(look.Value);
        }
        internal sealed class Lying(WorldPosition at, Quaternion turn, float wide, float[] numbers)
        {
            internal readonly WorldPosition At = at;
            internal readonly Quaternion Turn = turn;
            internal readonly float Wide = wide;
            internal float[] Numbers = numbers;
            internal float Left = 1;
        }
        internal readonly Dictionary<uint, Lying> Edges = [];
        public EffectsAmount Amount { get; set; } = EffectsAmount.Full;
        internal bool Flames;
        public bool Burns(in BurntMark place) => Flames;
        public VfxHandle LiesOnIt(WorldPosition at, Quaternion turn, float wide, ReadOnlySpan<float> numbers)
        {
            Edges[++_next] = new(at, turn, wide, numbers.ToArray());
            return new(_next);
        }
        public void Tell(VfxHandle look, ReadOnlySpan<float> numbers) => Edges[look.Value].Numbers = numbers.ToArray();
        public void Fades(VfxHandle look, float left) => Edges[look.Value].Left = left;
        /// <summary>What is black: a set counts as one.</summary>
        internal IEnumerable<Vector3> Middles => There.Values.Where(t => !t.Cracks).Select(t => t.Metres / BurntSeen.Picture);
    }

    private static void Pass(BurntGround ground, double seconds, WorldPosition? hunt = null)
    {
        for (var t = 0.0; t < seconds; t += 0.25)
        {
            if (hunt is { } bait) ground.Hunts(bait);
            ground.Step(0.25);
        }
    }

    [Fact]
    public void AStripOfFireBecomesAFewOblongMarksAndNoneIsStretchedTooFar()
    {
        Land land = new();
        BurntGround ground = new(land);
        // 45 m of it, a piece every 3 m, as her dive lays it.
        for (var i = 0; i <= 15; i++) ground.Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, new(0, 0, i * 3), Vector3.UnitZ, 3.5f));
        var marks = ground.Marks.ToArray();
        Assert.InRange(marks.Length, 3, 5);
        Assert.All(marks, m => Assert.InRange(m.Long / m.Wide, 1, BurntGround.Longest + 0.001));
        Assert.All(marks, m => Assert.Equal(3.5f, m.Wide));
        // All of it is black, from the first piece to the last.
        for (var z = -3.0; z <= 48; z += 0.5) Assert.Contains(marks, m => Math.Abs(z - m.At.Z) <= m.Long + 0.01);
    }

    private static DragonSign Digs(DragonDoes what, WorldPosition at, Vector3 way, bool digs = true) =>
        new(what, DragonPhase.Now, EntityId.None, at, way, what == DragonDoes.Erupts ? HuntNumbers.SeamWide : (float)DragonNumbers.StripWide, Seconds: 4, Digs: digs);

    /// <summary>Nobody is to see bare earth in her trench beside what is black, from near (three marks a place) or from far (one): it is as wide as <see cref="HuntGround"/> digs it, round at both ends, and has a bite every 3.2 metres.</summary>
    [Theory]
    // The line she tears standing: eight pieces every five metres. Her jet out of the air: five every 7.2.
    [InlineData(false, 7, 5, 8, 6.4, 45, 4)]
    [InlineData(true, 3.6, 7.2, 5, 0, 36, 5)]
    public void HerTrenchIsBlackFromRimToRim(bool fromTheAir, double first, double every, int pieces, double from, double to, int places)
    {
        foreach (var yaw in (double[])[0, 0.7, 2.5])
        {
            BurntGround ground = new(new Land { Height = static (_, _) => 5 });
            var (sin, cos) = Math.SinCos(yaw);
            for (var i = 0; i < pieces; i++) ground.Does(Digs(fromTheAir ? DragonDoes.GroundBurns : DragonDoes.Erupts, new(sin * (first + i * every), 5, cos * (first + i * every)), new((float)sin, 0, (float)cos)));
            Assert.Equal(places, ground.Count);
            Assert.All(ground.Marks, m => Assert.True(m is { Line: true, Wide: BurntGround.LineWide } && m.Long <= m.Wide * BurntGround.Longest + 0.001));
            foreach (var many in (int[])[1, BurntSeen.Few])
            {
                var black = ground.Marks.SelectMany(m => Enumerable.Range(0, many).Select(i => BurntSeen.Piece(m, many, i))).ToArray();
                var (dug, bare) = (0, 0);
                for (var along = from - 3; along <= to + 3; along += 0.1)
                    for (var aside = -2.5; aside <= 2.5; aside += 0.1)
                    {
                        var bite = Math.Clamp(Math.Round((along - from) / 3.2), 0, Math.Floor((to - from) / 3.2)) * 3.2 + from;
                        if (aside * aside + (along - bite) * (along - bite) > 2.5 * 2.5) continue;
                        dug++;
                        var (x, z) = (sin * along + cos * aside, cos * along - sin * aside);
                        if (!black.Any(p => On(p, x, z))) bare++;
                    }
                Assert.InRange((double)bare / dug, 0, 0.02);
            }
        }

        static bool On(BurntMark p, double x, double z)
        {
            var (sin, cos) = Math.SinCos(p.Yaw);
            var (east, north) = (x - p.At.X, z - p.At.Z);
            var (u, v) = ((east * cos - north * sin) / p.Wide, (east * sin + north * cos) / p.Long);
            return u * u + v * v < 1;
        }
    }

    [Fact]
    public void LinesCrossAndOnlyWhereATrenchIsDugAreTheySoWide()
    {
        BurntGround ground = new(new Land { Height = static (_, _) => 5 });
        for (var i = 0; i < 8; i++) ground.Does(Digs(DragonDoes.Erupts, new(0, 5, i * 5), Vector3.UnitZ));
        // Across it: its own places, though its middle is black already.
        for (var i = 0; i < 8; i++) ground.Does(Digs(DragonDoes.Erupts, new(i * 5 - 17.5, 5, 17.5), Vector3.UnitX));
        Assert.Contains(ground.Marks, m => m.Line && Math.Abs(Math.Sin(m.Yaw)) > 0.99);
        Assert.All((double[])[-17, -10, -5, 5, 10, 17], x => Assert.True(Black(ground.Marks, x, 17.5)));
        // The same line once more is the same places.
        var many = ground.Count;
        for (var i = 0; i < 8; i++) ground.Does(Digs(DragonDoes.Erupts, new(0, 5, i * 5), Vector3.UnitZ));
        Assert.Equal(many, ground.Count);
        // One that nobody hunts digs nothing.
        BurntGround wild = new(new Land { Height = static (_, _) => 5 });
        for (var i = 0; i < 5; i++) wild.Does(Digs(DragonDoes.GroundBurns, new(0, 5, i * 7.2), Vector3.UnitZ, false));
        Assert.All(wild.Marks, m => Assert.True(m is { Line: false, Wide: 3.5f }));
    }

    /// <summary>A gob that meets somebody on a wall or on wings bursts there: nothing under them gets black. One that comes down on the ground burns it.</summary>
    [Fact]
    public void AGobThatBurstsInTheAirBurnsNoGround()
    {
        BurntGround ground = new(new Land());
        ground.Does(new(DragonDoes.Spit, DragonPhase.Now, EntityId.None, new(0, 11, 0), Reach: 3.2f, Seconds: 0));
        Assert.Equal(0, ground.Count);
        ground.Does(new(DragonDoes.Spit, DragonPhase.Now, EntityId.None, new(0, 5, 0), Reach: 3.2f, Seconds: 5));
        Assert.Equal(1, ground.Count);
    }

    [Fact]
    public void WhatBurnsAgainStaysOneMark()
    {
        BurntGround ground = new(new Land());
        for (var i = 0; i < 20; i++) ground.Burns(new(0.1 * (i % 3), 0, 0), 3);
        Assert.Equal(1, ground.Count);
        // One floor higher is another place.
        ground.Burns(new(0, 9, 0), 3);
        Assert.Equal(2, ground.Count);
    }

    [Fact]
    public void OutsideAHuntItStaysTwoMinutesAndInOneUntilTheHuntIsOver()
    {
        Land land = new();
        BurntGround ground = new(land);
        ground.Burns(new(0, 0, 0), 3);
        Pass(ground, BurntGround.Stays - 1);
        Assert.Equal(1, ground.Count);
        Pass(ground, 2);
        Assert.Equal(0, ground.Count);
        Assert.Equal([1], land.Told[^1].Gone);

        WorldPosition bait = new(10, 0, 0);
        Pass(ground, 1, bait);
        ground.Burns(new(0, 0, 0), 3);
        ground.Burns(new(50, 0, 0), 3);
        // Far away somebody's own dragon burns something: that isn't the hunt's.
        ground.Burns(new(0, 0, 900), 3);
        Pass(ground, 600, bait);
        Assert.Equal(2, ground.Count);
        // Nobody says how it ended: it just isn't said any more.
        Pass(ground, BurntGround.HuntSaid + BurntGround.GoesOver + 0.5);
        Assert.Equal(0, ground.Count);
    }

    [Fact]
    public void ThereAreNeverMoreThanThatManyAndTheFarthestAndOldestGoesFirst()
    {
        Land land = new();
        BurntGround ground = new(land);
        ground.Burns(new(-900, 0, 0), 3);
        for (var i = 0; i < BurntGround.Most + 30; i++) ground.Burns(new(-20 * (i % 15), 0, 20 * (i / 15)), 3);
        Assert.Equal(BurntGround.Most, ground.Count);
        Assert.DoesNotContain(ground.Marks, m => m.Number == 1);
        // Where the player stands nothing is missing.
        Assert.Contains(ground.Marks, m => m.Number == 2);
    }

    [Fact]
    public void NothingBurnsInABaseNorIntoOne()
    {
        BurntGround ground = new(new Land { Base = 100 });
        ground.Burns(new(100, 0, 0), 3);
        ground.Burns(new(97, 0, 0), 3);
        Assert.Equal(0, ground.Count);
        ground.Burns(new(90, 0, 0), 3);
        Assert.Equal(1, ground.Count);
        Assert.Equal(0, ground.Warns(new(95, 0, 0), 15));
    }

    [Fact]
    public void WhoComesLaterHearsOfAllOfIt()
    {
        Land land = new();
        BurntGround ground = new(land);
        for (var i = 0; i < 60; i++) ground.Burns(new(-20 * i, 0, 0), 3);
        Pass(ground, 1);
        List<DragonBurntWord> heard = [];
        ground.Joins(heard.Add);
        ground.Step(0.05);
        Assert.Equal([true, false, false], heard.Select(w => w.Anew));
        Assert.Equal(60, heard.Sum(w => w.Marks.Count));
        // Also that there is nothing.
        BurntGround none = new(land);
        heard.Clear();
        none.Joins(heard.Add);
        none.Step(0.05);
        Assert.True(Assert.Single(heard).Anew);
    }

    [Fact]
    public void ASignGlowsAtOnceAndBecomesTheStarOrIsCalledOff()
    {
        Land land = new();
        BurntGround ground = new(land);
        var sign = ground.Warns(new(0, 0, 0), 15);
        // Without waiting for the next step.
        var mark = Assert.Single(Assert.Single(land.Told).Marks);
        Assert.Equal((sign, false, -1f), (mark.Number, mark.Black, mark.Glows));
        ground.Star(new(1, 0, 0), 15);
        mark = Assert.Single(ground.Marks);
        Assert.Equal((sign, true, (float)BurntGround.StarGlows), (mark.Number, mark.Black, mark.Glows));
        // Fire beside it doesn't stretch the star.
        ground.Burns(new(17, 0, 0), 10);
        Assert.Equal(2, ground.Count);
        ground.CallsOff(sign);
        Assert.Equal(2, ground.Count);

        var other = ground.Warns(new(0, 0, 80), 15);
        ground.CallsOff(other);
        Assert.Equal(2, ground.Count);
        Pass(ground, 0.5);
        Assert.Contains(land.Told, w => w.Gone.Contains(other));
    }

    private static bool Black(IEnumerable<BurntMark> marks, double x, double z) => marks.Any(m =>
    {
        var (sin, cos) = Math.SinCos(m.Yaw);
        return Math.Abs((x - m.At.X) * sin + (z - m.At.Z) * cos) <= m.Long && Math.Abs((x - m.At.X) * cos - (z - m.At.Z) * sin) <= m.Wide;
    });

    /// <summary>The ring of her storm runs in from far outside: behind it everything is black, and nothing before it.</summary>
    [Fact]
    public void WhereSheFallsOutOfTheSkyTheGroundGlowsBeforehandAndIsBurntAfterwards()
    {
        static DragonSign Says(DragonDoes what, DragonPhase phase, WorldPosition? at = null) => new(what, phase, new(7), at ?? new(0, 0, 0), Vector3.UnitZ, 9);
        BurntGround ground = new(new Land());
        ground.Does(Says(DragonDoes.Tops, DragonPhase.Now));
        Assert.Equal(0, ground.Count);
        ground.Does(Says(DragonDoes.Bomb, DragonPhase.Sign));
        Assert.True(Assert.Single(ground.Marks) is { Black: false, Glows: < 0 });
        ground.Does(Says(DragonDoes.Bomb, DragonPhase.Now, new(0.4, 0, 0)));
        Assert.True(Assert.Single(ground.Marks) is { Black: true, Glows: > 10, At.X: 0.4 });
        // It is burnt, whatever becomes of her now.
        ground.Does(Says(DragonDoes.Bomb, DragonPhase.Over));
        ground.Does(Says(DragonDoes.Dies, DragonPhase.Now));
        Assert.Equal(1, ground.Count);

        foreach (var ends in new[] { Says(DragonDoes.Bomb, DragonPhase.Over), Says(DragonDoes.Tops, DragonPhase.Over), Says(DragonDoes.Dazed, DragonPhase.Sign), Says(DragonDoes.Dies, DragonPhase.Now), Says(DragonDoes.Crashes, DragonPhase.Now) })
        {
            BurntGround spared = new(new Land());
            spared.Does(Says(DragonDoes.Bomb, DragonPhase.Sign));
            // Another one's end is none of hers.
            spared.Does(ends with { Body = new(8) });
            Assert.Equal(1, spared.Count);
            spared.Does(ends);
            Assert.Equal(0, spared.Count);
        }
        BurntGround home = new(new Land { Base = 5 });
        home.Does(Says(DragonDoes.Bomb, DragonPhase.Sign));
        home.Does(Says(DragonDoes.Bomb, DragonPhase.Now));
        Assert.Equal(0, home.Count);
    }

    [Theory]
    [InlineData(StormCourse.Least)]
    [InlineData(37)]
    [InlineData(StormCourse.Most)]
    public void TheGroundHerRingHasRunOverIsBurnt(float from)
    {
        Land land = new();
        BurntGround ground = new(land);
        StormCourse course = new(from);
        ground.Does(new(DragonDoes.Storm, DragonPhase.Now, EntityId.None, new(0, 5, 0), Vector3.UnitZ, from));
        for (var t = 0.05; t < StormCourse.Closed + 0.1; t += 0.05)
        {
            ground.Step(0.05);
            // The middle of no mark lies before the ring.
            Assert.All(ground.Marks, m => Assert.True(Math.Sqrt(m.At.X * m.At.X + m.At.Z * m.At.Z) > course.RingAt(t) - 2.5, $"{t:0.00}: {m.At} and the ring at {course.RingAt(t)}"));
        }
        var marks = ground.Marks.ToArray();
        Assert.InRange(marks.Length, 6, 36);
        for (var i = 0; i < 72; i++)
            for (var far = StormCourse.Ring; far <= from - 1; far += 1)
            {
                var (x, z) = Math.SinCos(i * Math.PI / 36);
                Assert.True(Black(marks, x * far, z * far), $"{far} m out, {i * 5} degrees: not burnt");
            }
        Assert.All(marks, m => Assert.InRange(m.Long / m.Wide, 1, BurntGround.Longest + 0.001));
        // Where they fight it isn't.
        Assert.False(Black(marks, 0, 0) || Black(marks, 10, 0) || Black(marks, 0, -12));
        // It lies on the hillside.
        Assert.All(marks, m => Assert.InRange(m.At.Y, 5 + m.At.X * 0.1 - 1.5, 5 + m.At.X * 0.1 + 1.5));
        var count = ground.Count;
        ground.Does(new(DragonDoes.Storm, DragonPhase.Over, EntityId.None, new(0, 5, 0), Vector3.UnitZ, from));
        Pass(ground, 3);
        Assert.Equal(count, ground.Count);
    }

    [Fact]
    public void StruckDownHerRingBurnsNothingMore()
    {
        BurntGround ground = new(new Land());
        ground.Does(new(DragonDoes.Storm, DragonPhase.Now, EntityId.None, new(0, 5, 0), Vector3.UnitZ, StormCourse.Most));
        ground.Step(1);
        var marks = ground.Marks.ToArray();
        Assert.True(Black(marks, 43, 0));
        ground.Does(new(DragonDoes.Storm, DragonPhase.Over, EntityId.None, new(0, 5, 0), Vector3.UnitZ, StormCourse.Most));
        Pass(ground, 4);
        Assert.Equal(marks.Length, ground.Count);
        Assert.False(Black(ground.Marks, 20, 0));
    }

    [Fact]
    public void AWordGoesOverTheWireAsItWas()
    {
        DragonBurntWord word = new(true, [new(7, new(1, 2, 3), 0.5f, 4, 3, false, -1), new(8, new(4, 5, 6), 1, 2, 2, true, 3, true), new(9, new(7, 8, 9), 1, 2, 2, Lies: BurntLies.Of(0.5f, [.. Enumerable.Range(0, 21).Select(i => i - 10f)]), Line: true)], [1, 2, 3]);
        var w = new NetWriter();
        word.Encode(w);
        var r = new NetReader(w.ToArray());
        var again = DragonBurntWord.Decode(ref r);
        Assert.True(again.Anew);
        Assert.Equal(word.Gone, again.Gone);
        Assert.Equal(word.Marks, again.Marks);
    }

    [Fact]
    public void OnTheScreenItGrowsOutOfItsMiddleAndFadesAtTheEnd()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(false, [new(1, new(5, 0, 0), 0, 3, 3)], []));
        seen.Step(0);
        // Several small ones make it, round its middle.
        Assert.Equal(BurntSeen.Close, screen.Middles.Count());
        Assert.All(screen.Middles, m => Assert.InRange(m.X, 3 * 0.44f * BurntSeen.Begins - 0.01f, 3 * 0.48f * BurntSeen.Begins + 0.01f));
        for (var t = 0.0; t < 2; t += 0.05) seen.Step(t);
        Assert.All(screen.Middles, m => Assert.InRange(m.X, 3 * 0.44f - 0.01f, 3 * 0.48f + 0.01f));
        // The strip goes on: the same mark becomes longer, without a second one.
        seen.Hear(new(false, [new(1, new(5, 0, 3), 0, 6, 3)], []));
        for (var t = 2.0; t < 4; t += 0.05) seen.Step(t);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
        Assert.Equal(3.0, screen.There.Values.Average(m => m.At.Z), 0.5);
        Assert.All(screen.Middles, m => Assert.InRange(m.Z, 6 * 0.44f - 0.01f, 6 * 0.48f + 0.01f));
        Assert.Empty(screen.Edges);
        seen.Hear(new(false, [], [1]));
        seen.Step(4);
        Assert.Equal(BurntSeen.Close, screen.Faded.Count);
        Assert.False(seen.Any);
    }

    [Fact]
    public void OnlyTheNearOnesArePaintedAndWhatTheGameDropsComesBack()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [.. Enumerable.Range(1, BurntSeen.Most + 20).Select(i => new BurntMark(i, new(i, 0, 0), 0, 3, 3))], []));
        seen.Hear(new(false, [new(999, new(900, 0, 0), 0, 3, 3)], []));
        seen.Step(0);
        // The nearest are made of several each, the others are one of the game's marks.
        var all = BurntSeen.Closes * BurntSeen.Close + BurntSeen.Fews * BurntSeen.Few + BurntSeen.Most - BurntSeen.Closes - BurntSeen.Fews;
        Assert.InRange(all, 1, 160);
        Assert.Equal(all, screen.There.Count);
        Assert.DoesNotContain(screen.There.Values, m => m.At.X > BurntSeen.Most + 4);
        // Told to one who joins it lies there already.
        Assert.Equal(BurntSeen.Most - BurntSeen.Closes - BurntSeen.Fews, screen.Middles.Count(m => Math.Abs(m.X - 3) < 0.01f));
        screen.There.Remove(screen.There.Keys.First());
        seen.Step(1);
        seen.Step(1.4);
        Assert.Equal(all, screen.There.Count);
        screen.Eye = new(900, 0, 0);
        seen.Step(2);
        seen.Step(2.4);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
        Assert.All(screen.There.Values, m => Assert.InRange(m.At.X, 896, 904));
        screen.Cut.Clear();
        seen.End();
        Assert.Empty(screen.There);
        Assert.Equal(BurntSeen.Close, screen.Cut.Count);
    }

    /// <summary>The game plays 1,024 effects at once, and each of its marks is asked for all over the picture. The first ten of a place and the fading ones over them made 514 of one trail.</summary>
    /// <summary>At the end of the longest fights 108 places are burnt, most of them pieces of her lines: none is left out, and there are no more marks than ever.</summary>
    [Fact]
    public void AfterALongFightNoPlaceIsMissing()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        // Round whoever looks: every fourth is something else.
        BurntMark Place(int i) => new(i + 1, new(20 + i * 0.6 * Math.Cos(i * 2.4), 0, i * 0.6 * Math.Sin(i * 2.4)), i, i % 4 == 0 ? 3.5f : 7.5f, 3.5f, Line: i % 4 != 0);
        var places = Enumerable.Range(0, BurntSeen.Most + BurntSeen.Lines).Select(Place).ToArray();
        seen.Hear(new(true, places, []));
        var most = 0;
        for (var t = 0.0; t < 20; t += 0.05)
        {
            screen.Now = t;
            // On foot, to and fro through the middle of it.
            screen.Eye = new(20 + 15 * Math.Sin(t * 0.4), 1.7, 0);
            seen.Step(t);
            most = Math.Max(most, screen.There.Count);
        }
        Assert.InRange(most, places.Length, BurntSeen.Top);
        for (var t = 20.0; t < 22; t += 0.05) seen.Step(screen.Now = t);
        Assert.Equal(places.Length, seen.Painted);
    }

    [Fact]
    public void WhoFliesOverAllOfItHasFewOfTheGamesEffectsAndNoneThatOnlyFade()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [.. Enumerable.Range(0, BurntGround.Most).Select(i => new BurntMark(i + 1, new(12 * (i % 20), 0, 12 * (i / 20)), 0, 3, 3))], []));
        var (most, marks) = (0, 0);
        for (var t = 0.0; t < 60; t += 0.05)
        {
            // To and fro at 40 m a second, now along the one side and now along the other.
            screen.Now = t;
            screen.Eye = new(120 + 200 * Math.Sin(t * 0.2), 20, 55 + 80 * Math.Sin(t * 0.33));
            seen.Step(t);
            Assert.Empty(screen.Fade);
            (most, marks) = (Math.Max(most, screen.All), Math.Max(marks, screen.There.Count));
            Assert.InRange(screen.There.Values.GroupBy(m => Math.Round(m.At.X / 12) * 1000 + Math.Round(m.At.Z / 12)).Count(), BurntSeen.Most - 12, BurntSeen.Most + 30);   // one that is just coming may wait until others have gone
        }
        Assert.InRange(marks, 130, BurntSeen.Top);                                                   // for a third of a second those that go lie under those that come
        // Who stands still then has all of them after a moment.
        for (var t = 60.0; t < 62; t += 0.05) seen.Step(screen.Now = t);
        Assert.Equal(BurntSeen.Close * BurntSeen.Closes + BurntSeen.Few * BurntSeen.Fews + BurntSeen.Most - BurntSeen.Closes - BurntSeen.Fews, screen.There.Count);
        // The hunt is over: what is seen fades, and what is burnt then comes at once.
        seen.Hear(new(false, [], [.. Enumerable.Range(1, 100)]));
        seen.Hear(new(false, [], [.. Enumerable.Range(101, 100)]));
        seen.Hear(new(false, [.. Enumerable.Range(300, 60).Select(i => new BurntMark(i, new(12 * (i % 10), 0, 12 * (i / 10 - 30)), 0, 3, 3))], []));
        for (var t = 62.0; t < 92; t += 0.05)
        {
            screen.Now = t;
            seen.Step(t);
            Assert.InRange(screen.All, 1, 400);
        }
        Assert.Empty(screen.Fade.Where(until => until > screen.Now));
    }

    /// <summary>Who goes to and fro at the border of a few marks and many sees the same ones all the time.</summary>
    [Fact]
    public void AtABorderNothingComesAndGoes()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [new(1, default, 0, 3, 3)], []));
        foreach (var (border, stays, near, far) in new[]
        {
            (BurntSeen.CloseFar, BurntSeen.CloseLeaves, BurntSeen.Close, BurntSeen.Few), (BurntSeen.FewFar, BurntSeen.FewLeaves, BurntSeen.Few, 1), (BurntSeen.Far, BurntSeen.StaysTo, 1, 0),
        })
        {
            var now = border * 100;
            void At(double metres, int many)
            {
                screen.Eye = new(metres + 3, 0, 0);
                for (var t = 0; t < 40; t++) seen.Step(now += 0.05);
                Assert.Equal(many, screen.There.Count);
            }
            At(stays + 1, far);
            At(border + 1, far);
            At(border - 1, near);
            var same = screen.There.Keys.ToArray();
            for (var i = 0; i < 5; i++)
            {
                At(border + 1, near);
                At(stays - 1, near);
                At(border - 1, near);
            }
            Assert.Equal(same, screen.There.Keys);
            At(stays + 1, far);
            At(border + 1, far);
        }
        Assert.Empty(screen.Faded);
    }

    private static bool IsBlack(IEnumerable<BurntMark> marks, double x, double z) => marks.Any(m =>
    {
        var (sin, cos) = Math.SinCos(m.Yaw);
        var (east, north) = (x - m.At.X, z - m.At.Z);
        var (u, v) = ((east * cos - north * sin) / m.Wide, (east * sin + north * cos) / m.Long);
        return u * u + v * v < 1;
    });

    /// <summary>Her fire catches every seven and a half metres at the soonest, and a place is seven wide: beads on a string.</summary>
    [Fact]
    public void WhereARiddenDragonsFireRunsOnTheGroundIsBurntWithoutGaps()
    {
        EntityId she = new(7), other = new(8);
        Land land = new();
        BurntGround ground = new(land);
        List<WorldPosition> way = [], apart = [];
        var z = 0.0;
        for (var i = 0; i < 12; i++, z += 7.6 + i % 3)
        {
            way.Add(new(6 * Math.Sin(i * 0.3), 5 + 0.6 * Math.Sin(i * 0.3), z));
            apart.Add(new(way[i].X - 60, 5 + (way[i].X - 60) * 0.1, z));
            ground.Does(Catches(she, way[i]));
            // A second one flies beside her: each has her own trail. And what nobody rides burns the ground as it always did.
            ground.Does(Catches(other, apart[i]));
            ground.Burns(new(100, 15, z), 3.5f);
            ground.Step(0.3);
        }
        var marks = ground.Marks.ToArray();
        Assert.All(marks, m => Assert.InRange(m.Long, 3.4f, 3.5f * BurntGround.Longest + 0.01f));
        Assert.Equal((11, 11, 12), (marks.Count(m => m.At.X is > -20 and < 20), marks.Count(m => m.At.X < -40), marks.Count(m => m.At.X > 90)));
        foreach (var trail in new[] { way, apart })
            foreach (var (from, to) in trail.Zip(trail.Skip(1)))
                for (var on = 0.0; on < 1; on += 0.02)
                {
                    var (x, y) = (from.X + (to.X - from.X) * on, from.Z + (to.Z - from.Z) * on);
                    Assert.True(IsBlack(marks, x, y), $"green at {x:0.0} {y:0.0}");
                    // As it is painted too, where one looks down at it.
                    Assert.True(IsBlack(marks.SelectMany(m => Enumerable.Range(0, BurntSeen.Few).Select(i => BurntSeen.Piece(m, BurntSeen.Few, i))), x, y), $"green between the marks at {x:0.0} {y:0.0}");
                }
        // It lies as the ground does between them.
        Assert.All(marks.Where(m => m.At.X < 20), m => Assert.Equal(5 + m.At.X * 0.1, m.At.Y, 0.25));
    }

    [Fact]
    public void AcrossAValleyAPauseOrABaseNothingIsJoined()
    {
        EntityId she = new(7);
        int Places(double metres, double pause, double up = 0, double wall = 1000)
        {
            BurntGround ground = new(new Land { Base = wall });
            ground.Does(Catches(she, new(0, 5, 0)));
            ground.Step(pause);
            ground.Does(Catches(she, new(metres, 5 + up, 0)));
            ground.Step(0.1);
            return ground.Marks.Count(m => m.Long > m.Wide * 1.1f) * 10 + ground.Count;
        }
        Assert.Equal(11, Places(8, 0.3));                                                             // one, a long one
        Assert.Equal(12, Places(12, 0.3));                                                            // too far for one: a second that begins at the first
        Assert.Equal(2, Places(15, 0.3));
        Assert.Equal(2, Places(8, 2));
        Assert.Equal(2, Places(8, 0.3, 12));
        Assert.Equal(1, Places(8, 0.3, 0, 12));                                                       // its rays would reach into somebody's base
    }

    private static DragonSign Catches(EntityId dragon, WorldPosition at) => new(DragonDoes.GroundBurns, DragonPhase.Now, dragon, at, Vector3.UnitZ, 3.5f, Seconds: 4);

    /// <summary>A mark goes no deeper than the ground it lies on needs, and follows it when it is dug.</summary>
    [Fact]
    public void AMarkIsAsDeepAsTheGroundUnderItAndADugPlaceHasFewer()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [new(1, default, 0, 3, 3)], []));
        seen.Step(1);
        // Nobody has looked yet: a slope or a trench may be under it.
        Assert.All(screen.There.Values, m => Assert.InRange(m.Metres.Y, 7, 11));
        var level = Flat_(1, 0, 0);
        seen.Hear(new(false, [level], []));
        seen.Step(2);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
        Assert.All(screen.There.Values, m => Assert.Equal(2, m.Metres.Y, 0.01f));
        Assert.False(BurntSeen.Dug(level));
        // A slope of thirty degrees is no hole, and it is black from its lowest spot to its highest.
        var slope = level with { Lies = BurntLies.Of(0, [.. Enumerable.Range(0, 21).Select(i => 0.58f * BurntLies.Rings[i / 7] * 3 * BurntLies.At(i % 7).Along)]) };
        Assert.False(BurntSeen.Dug(slope));
        Assert.InRange(BurntSeen.Metres(slope).Y, 2 * 0.58f * 3 * 1.2f + 2, 2 * 0.58f * 3 * 1.3f + 2.2f);
        // A trench through it, three metres deep.
        var trench = level with { Lies = BurntLies.Of(-3, [.. Enumerable.Range(0, 21).Select(i => i % 7 is 0 or 3 or 4 ? -3f : 0)]) };
        Assert.True(BurntSeen.Dug(trench));
        seen.Hear(new(false, [trench], []));
        for (var t = 3.0; t < 4; t += 0.05) seen.Step(t);
        Assert.Equal(BurntSeen.Few, screen.There.Count);
        Assert.All(screen.There.Values, m => Assert.InRange(m.Metres.Y, 6.5f, 9));
        Assert.Equal(6 + 1.4f * 11, BurntSeen.Metres(new(2, default, 0, 11, 11, Star: true, Lies: level.Lies)).Y, 0.01f);
    }

    [Fact]
    public void WhoLeavesAndComesBackSeesWhatTheServerSaysThen()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(false, [new(1, new(5, 0, 0), 0, 3, 3), new(2, new(15, 0, 0), 0, 3, 3)], []));
        seen.Step(0);
        // In the menu there are no steps. The first one comes in the next world, whose server has said long before what is burnt there.
        seen.WorldLeft();
        seen.Hear(new(true, [new(7, new(30, 0, 0), 0, 3, 3)], []));
        seen.Step(60);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
        Assert.All(screen.There.Values, m => Assert.InRange(m.At.X, 26, 34));
        // A server without dragons says nothing at all.
        seen.WorldLeft();
        Assert.True(seen.Any);
        seen.Step(120);
        Assert.Empty(screen.There);
        Assert.False(seen.Any);
    }

    [Fact]
    public void WhereNoEffectIsLeftItIsNotTriedInEveryPicture()
    {
        Screen screen = new() { Works = false };
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [new(1, default, 0, 3, 3, true, -1)], []));
        for (var t = 0.0; t < 3; t += 1 / 60.0) seen.Step(t);
        Assert.InRange(screen.Tried, 1, 2 * 3 / BurntSeen.LooksEvery + 2);
        screen.Works = true;
        for (var t = 3.0; t < 4; t += 1 / 60.0) seen.Step(t);
        Assert.Equal(BurntSeen.Close + 1, screen.There.Count);
    }

    /// <summary>In the menu no step of a world comes: all that was painted ends at the first step of the next one, and by then its server has already said what is burnt there.</summary>
    [Fact]
    public void WhoComesIntoAnotherWorldSeesWhatIsBurntThere()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [new(1, new(5, 0, 0), 0, 3, 3), new(2, new(9, 0, 0), 0, 3, 3)], []));
        seen.Step(0);
        Assert.Equal(2 * BurntSeen.Close, screen.There.Count);
        // Said as they left: it belongs to the world that is gone.
        seen.Hear(new(false, [new(3, new(12, 0, 0), 0, 3, 3)], []));
        seen.WorldLeft();
        Assert.True(seen.Any);
        seen.Hear(new(true, [new(1, new(30, 0, 0), 0, 3, 3)], []));
        seen.Step(60);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
        Assert.All(screen.There.Values, m => Assert.InRange(m.At.X, 26, 34));
        seen.Step(61);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
        seen.WorldLeft();
        seen.Step(62);
        Assert.Empty(screen.There);
        Assert.False(seen.Any);
    }

    [Fact]
    public void CracksGlowForAsLongAsTheyAreToldTo()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(false, [new(1, default, 0, 11, 11, false, -1)], []));
        seen.Step(0);
        Assert.True(Assert.Single(screen.There.Values).Cracks);
        seen.Step(100);
        Assert.Single(screen.There);
        // She strikes: black earth, and the cracks go on for a while.
        seen.Hear(new(false, [new(1, default, 0, 11, 11, true, 15, true)], []));
        seen.Step(101);
        Assert.Equal([false, true], screen.There.Values.Select(m => m.Cracks).Order());
        seen.Step(117);
        Assert.False(Assert.Single(screen.There.Values).Cracks);
    }

    [Fact]
    public void WhereNoEffectCanPlayYetItIsTriedAgain()
    {
        Screen screen = new() { Works = false };
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [new(1, default, 0, 3, 3)], []));
        seen.Step(0);
        Assert.Empty(screen.There);
        screen.Works = true;
        seen.Step(1);
        Assert.Equal(BurntSeen.Close, screen.There.Count);
    }

    /// <summary>The rays of the game's mark go 1.4 times as far as it is black: none may come far out of the place, and where one stands next to no grass may be left standing.</summary>
    [Theory]
    [InlineData(3.5f, BurntSeen.Close, 0.86, 1.09)]
    [InlineData(5f, BurntSeen.Close, 0.86, 1.09)]
    [InlineData(8.4f, BurntSeen.Close, 0.86, 1.09)]
    [InlineData(3.5f, BurntSeen.Few, 0.77, 1.14)]
    [InlineData(5f, BurntSeen.Few, 0.77, 1.14)]
    [InlineData(6.4f, BurntSeen.Few, 0.75, 1.38)]
    [InlineData(8.4f, BurntSeen.Few, 0.75, 1.38)]
    public void AFewMakeThePlaceBlackAndNoRayLooksOut(float length, int many, double least, double rays)
    {
        for (var number = 1; number <= 12; number++)
        {
            BurntMark place = new(number, new(100, 5, -40), 0.7f * number, length, 3.5f);
            var set = Enumerable.Range(0, many).Select(i => BurntSeen.Piece(place, many, i)).ToArray();
            bool Black(double aside, double along)
            {
                var (s, c) = Math.SinCos(place.Yaw);
                var (x, z) = (place.At.X + aside * c + along * s, place.At.Z + along * c - aside * s);
                return set.Any(p =>
                {
                    var (sin, cos) = Math.SinCos(p.Yaw);
                    var (east, north) = (x - p.At.X, z - p.At.Z);
                    var (u, v) = ((east * cos - north * sin) / p.Wide, (east * sin + north * cos) / p.Long);
                    return u * u + v * v < 1;
                });
            }
            var (all, bare) = (0, 0);
            for (var u = -0.9; u <= 0.9; u += 0.05)
                for (var v = -0.9; v <= 0.9; v += 0.05)
                    if (u * u + v * v < 0.81)
                    {
                        all++;
                        if (Black(u * place.Wide, v * place.Long)) bare++;
                    }
            Assert.InRange((double)bare / all, least, 1);
            foreach (var p in set)
                for (var a = 0.0; a < 6.28; a += 0.2)
                {
                    var (sin, cos) = Math.SinCos(p.Yaw);
                    var (u, v) = (1.4 * p.Wide * Math.Sin(a), 1.4 * p.Long * Math.Cos(a));
                    var (east, north) = (p.At.X + u * cos + v * sin - place.At.X, p.At.Z + v * cos - u * sin - place.At.Z);
                    var (s, c) = Math.SinCos(place.Yaw);
                    var (aside, along) = ((east * c - north * s) / place.Wide, (east * s + north * c) / place.Long);
                    Assert.InRange(Math.Sqrt(aside * aside + along * along), 0, rays);
                }
        }
    }

    [Fact]
    public void TheServerLooksHowTheGroundLiesWhenAMarkHasDoneGrowing()
    {
        Land land = new();
        BurntGround ground = new(land);
        // The ground of these tests rises a metre in ten towards +X.
        for (var i = 0; i < 3; i++)
        {
            ground.Burns(new(-10, 4, i * 3), 3.5f);
            ground.Step(0.3);
        }
        Assert.False(Assert.Single(ground.Marks).Lies.Known);
        Pass(ground, 1);
        var mark = Assert.Single(ground.Marks);
        Assert.True(mark.Lies.Known);
        Assert.Equal(mark, Assert.Single(land.Told[^1].Marks));
        BurntSeen.Lies(mark, out var rises);
        var turn = BurntSeen.Lies(mark, out _);
        var up = Vector3.Transform(Vector3.UnitY, turn);
        Assert.Equal(-0.1f, up.X / up.Y, 0.02f);
        Assert.Equal(0, up.Z / up.Y, 0.02f);
        Assert.Equal(0.1, Math.Sqrt(rises.Aside * rises.Aside + rises.Along * rises.Along), 0.02);
        // On a plane nothing is left over it or under it.
        Assert.All(BurntSeen.Numbers(mark, 0, false, false)[1..].SelectMany(Rests), n => Assert.InRange(n, -0.08f, 0.08f));
        // What the star looks like is its own, and so is a sign.
        ground.Star(new(-10, 4, 60), 15);
        Pass(ground, 2);
        Assert.False(ground.Marks.Single(m => m.Star).Lies.Known);
        // A hump beside the middle is known, in steps of a few centimetres, and which bearing it is on.
        var humped = Flat_(1, 0, 0) with { Lies = BurntLies.Of(0.25f, [.. Enumerable.Range(0, 21).Select(i => i == 7 + 2 ? 1.25f : 0.25f)]) };
        Assert.Equal((0.25f, 1.25f, 0.25f), (humped.Lies.Middle, humped.Lies.Spot(1, 2), humped.Lies.Spot(2, 2)));
        var rests = BurntSeen.Numbers(humped, 0, false, false)[1..].Select(Rests).ToArray();
        Assert.Equal(1, rests.Sum(r => r.Count(up => up > 0.5f)));
        Assert.InRange(rests[2][1], 0.7f, 1);
        // The same where another place is burnt.
        Assert.Equal(rests[2], Rests(-BurntSeen.Numbers(humped, 1 << 2, false, false)[3] - 1));
    }

    /// <summary>As the shader reads one of its numbers.</summary>
    private static float[] Rests(float told) => [((int)told & 255) / 32f - 4, ((int)told >> 8 & 255) / 32f - 4, ((int)told >> 16) / 32f - 4];
    private const float Level = 128 * (1 + 256 + 65536);

    [Fact]
    public void AStepLongerThanTheHuntMayBeSilentDoesntEndIt()
    {
        BurntGround ground = new(new Land());
        WorldPosition bait = new(10, 0, 0);
        Pass(ground, 1, bait);
        ground.Burns(new(0, 0, 0), 3);
        // The server saves: one long step, and she fights on.
        ground.Hunts(bait);
        ground.Step(BurntGround.HuntSaid * 2.5);
        Pass(ground, 200, bait);
        Assert.Equal(1, ground.Count);
        Pass(ground, BurntGround.HuntSaid + BurntGround.GoesOver + 0.5);
        Assert.Equal(0, ground.Count);
    }

    [Fact]
    public void WhenTheWorldGoesNobodyKeepsAMarkThatHasJustGone()
    {
        Land land = new();
        BurntGround ground = new(land);
        var sign = ground.Warns(new(0, 0, 0), 15);
        ground.CallsOff(sign);
        land.Told.Clear();
        ground.Reset();
        Assert.True(Assert.Single(land.Told).Anew);
        land.Told.Clear();
        ground.Reset();
        Assert.Empty(land.Told);
    }

    [Fact]
    public void NoRayGoesIntoABaseEither()
    {
        // As far as a mark is black it keeps away by itself; its rays go 1.4 times as far.
        Land land = new() { Base = 100 };
        BurntGround ground = new(land);
        ground.Burns(new(95.9, 0, 0), 3);
        Assert.Equal(0, ground.Count);
        ground.Burns(new(95.7, 0, 0), 3);
        Assert.Equal(1, ground.Count);
        ground = new(land);
        // A strip that leads up to it: the longer a mark is the farther go its rays at both ends.
        for (var x = 60.0; x < 100; x += 3) ground.Burns(new(x, 0, 0), 3);
        Assert.Contains(ground.Marks, m => m.Long > 5);
        Assert.All(ground.Marks, m => Assert.InRange(m.At.X + Math.Abs(Math.Sin(m.Yaw)) * m.Long * BurntGround.Rays, 0, 100));
        // And away from it.
        ground = new(land);
        for (var x = 94.0; x > 50; x -= 3) ground.Burns(new(x, 0, 0), 3.5f);
        Assert.Contains(ground.Marks, m => m.Long > 5);
        Assert.All(ground.Marks, m => Assert.InRange(m.At.X + Math.Abs(Math.Sin(m.Yaw)) * m.Long * BurntGround.Rays, 0, 100));
    }

    [Fact]
    public void WaterAndTarDontBurnBlack()
    {
        BurntGround ground = new(new Land { Wet = static at => at.X > 10 });
        for (var x = 0.0; x < 30; x += 3) ground.Burns(new(x, 0, 0), 3);
        Assert.InRange(ground.Marks.Max(m => m.At.X + m.Long), 9, 13);
        var before = ground.Count;
        ground.Star(new(20, 0, 30), 15);
        Assert.Equal(before, ground.Count);
        // But a sign is shown wherever she will strike.
        Assert.NotEqual(0, ground.Warns(new(20, 0, 60), 15));
    }

    [Fact]
    public void WhereSomebodyDigsLaterItLiesAsTheGroundDoesThen()
    {
        Land land = new() { Height = static (_, _) => 0 };
        BurntGround ground = new(land);
        ground.Burns(new(0, 0, 0), 3.5f);
        ground.Burns(new(0, 0, 60), 3.5f);
        Pass(ground, 3);
        Assert.All(ground.Marks, m => Assert.Equal((true, 0f), (m.Lies.Known, m.Lies.Middle)));
        // Nothing has changed: nobody is told anything.
        land.Told.Clear();
        land.Asked = 0;
        Pass(ground, 10);
        Assert.Empty(land.Told);
        Assert.InRange(land.Asked, 2 * 22 * 7, 2 * 22 * 10);
        // A trench as deep as her fire digs, along Z right through the first of them.
        land.Height = static (x, z) => Math.Abs(x) < 2.2 && z < 30 ? -4 : 0;
        Pass(ground, 2);
        var mark = Assert.Single(Assert.Single(land.Told).Marks);
        Assert.Equal((1, -4f), (mark.Number, mark.Lies.Middle));
        // On its two sides the ground is where it was; the first ring's spots are in its walls, and there nothing hangs over it.
        Assert.All(Enumerable.Range(0, BurntLies.Spots), i => Assert.InRange(mark.Lies.Spot(0, i), -4, -4));
        Assert.Contains(Enumerable.Range(0, BurntLies.Spots), i => mark.Lies.Spot(1, i) == 0);
        // Nobody can look there now: it is as it was.
        land.Told.Clear();
        land.Height = static (_, _) => null;
        land.Asked = 0;
        Pass(ground, 5);
        Assert.Empty(land.Told);
        Assert.InRange(land.Asked, 6, 10);
        // Somebody makes their base there.
        land.Height = static (_, _) => 0;
        land.Base = 2;
        Pass(ground, 2);
        Assert.Equal(0, ground.Count);
    }

    [Fact]
    public void OverAHoleNothingHangsInTheAir()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        // Level ground, but forward of it a wall goes down.
        var level = Flat_(1, 0, 0);
        var edge = level with { Lies = BurntLies.Of(0, [.. Enumerable.Range(0, 21).Select(i => i is 7 or 14 ? -7f : 0)]) };
        // The rest of it lies as before, and no singed grass hangs beyond the brink.
        Assert.Equal(BurntSeen.Lies(level, out _), BurntSeen.Lies(edge, out var rises));
        Assert.Equal((0f, 0f), (rises.Aside, rises.Along));
        var numbers = BurntSeen.Numbers(edge, 0, false, false);
        Assert.InRange(numbers[1], float.NegativeInfinity, -1);
        Assert.All(numbers[2..], n => Assert.Equal(Level, n));
        seen.Hear(new(true, [level], []));
        for (var t = 0.0; t < 2; t += 0.05) seen.Step(t);
        var before = Assert.Single(screen.Edges).Key;
        // It is dug beside it: the one that lies there now goes sooner than one that has only grown.
        seen.Hear(new(false, [edge], []));
        for (var t = 2.0; t < 2 + BurntSeen.EdgeGoes + 0.2; t += 0.05) seen.Step(t);
        Assert.NotEqual(before, Assert.Single(screen.Edges).Key);
        // Now all the ground has gone from under it.
        seen.Hear(new(false, [level with { Lies = BurntLies.Of(-7.5f, [.. Enumerable.Repeat(-7.5f, 21)]) }], []));
        for (var t = 4.0; t < 4 + BurntSeen.EdgeGoes + 0.2; t += 0.05) seen.Step(t);
        Assert.Empty(screen.Edges);
    }

    private static BurntMark Flat_(int number, double x, double z, float length = 3, bool star = false) => new(number, new(x, 0, z), 0, length, 3, Star: star, Lies: BurntLies.Of(0, stackalloc float[3 * BurntLies.Spots]));

    [Fact]
    public void WhatLiesOnItComesWhenItIsKnownHowTheGroundLiesAndGoesAsItHeals()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        var mark = Flat_(1, 5, 0);
        seen.Hear(new(false, [mark with { Lies = default }], []));
        for (var t = 0.0; t < 0.7; t += 0.05) seen.Step(t);
        Assert.Empty(screen.Edges);
        seen.Hear(new(false, [mark], []));
        for (var t = 0.7; t < 2; t += 0.05) seen.Step(t);
        var (first, edge) = Assert.Single(screen.Edges);
        Assert.Equal((3f, 11f, 1f), (edge.Wide, edge.Numbers[0], edge.Left));
        // Fire goes on: what lies there stays until the next is known, then one goes as the other comes.
        seen.Hear(new(false, [mark with { Long = 5, Lies = default }], []));
        for (var t = 2.0; t < 2.7; t += 0.05) seen.Step(t);
        Assert.Equal([first], screen.Edges.Keys);
        seen.Hear(new(false, [mark with { Long = 5 }], []));
        seen.Step(2.75);
        Assert.Equal(2, screen.Edges.Count);
        for (var t = 2.8; t < 7; t += 0.05) seen.Step(t);
        edge = Assert.Single(screen.Edges).Value;
        Assert.Equal(10 + 5 / 3f, edge.Numbers[0], 4);
        seen.Hear(new(false, [], [1]));
        for (var t = 7.0; t < 14.5; t += 0.05) seen.Step(t);
        Assert.InRange(edge.Left, 0.4f, 0.6f);
        Assert.True(seen.Any);
        for (var t = 14.5; t < 23; t += 0.05) seen.Step(t);
        Assert.Empty(screen.Edges);
        Assert.False(seen.Any);
    }

    [Theory]
    [InlineData(EffectsAmount.Full, BurntSeen.Edges)]
    [InlineData(EffectsAmount.Reduced, BurntSeen.Edges / 2)]
    public void OnlyTheNearestHaveItAndItDoesntComeAndGo(EffectsAmount amount, int most)
    {
        Screen screen = new() { Amount = amount };
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [.. Enumerable.Range(1, 60).Select(i => Flat_(i, 10 * i, 0)), Flat_(99, 0, 8, 11, true)], []));
        seen.Step(0);
        Assert.Equal(Math.Min(most, 7), screen.Edges.Count);
        Assert.DoesNotContain(screen.Edges.Values, e => e.At.Z != 0);
        // Told to one who joins: it doesn't glow any more, and it fades in.
        Assert.All(screen.Edges.Values, e => Assert.Equal((1f, 0f), (e.Numbers[0], e.Left)));
        seen.Hear(new(false, [.. Enumerable.Range(200, 40).Select(i => Flat_(i, 3 * (i - 220), -30))], []));
        for (var t = 0.1; t < 5; t += 0.1) seen.Step(t);
        Assert.Equal(most, screen.Edges.Count);
        // A step to and fro changes nothing.
        var before = screen.Edges.Keys.ToArray();
        for (var t = 5.0; t < 12; t += 0.1)
        {
            screen.Eye = new(t % 2, 0, 0);
            seen.Step(t);
        }
        Assert.Equal(before, screen.Edges.Keys);
        screen.Eye = new(0, 0, 500);
        for (var t = 12.0; t < 14; t += 0.1) seen.Step(t);
        Assert.Empty(screen.Edges);
    }

    [Fact]
    public void AshAndEmbersComeWhenTheFlamesHaveGone()
    {
        Screen screen = new() { Flames = true };
        BurntSeen seen = new(screen);
        seen.Hear(new(false, [Flat_(1, 0, 0)], []));
        for (var t = 0.0; t < 6; t += 0.05) seen.Step(t);
        var edge = Assert.Single(screen.Edges).Value;
        Assert.Equal((31f, 1f), (edge.Numbers[0], edge.Left));
        screen.Flames = false;
        for (var t = 6.0; t < 40; t += 0.05) seen.Step(t);
        Assert.Equal(11, edge.Numbers[0]);
        // It burns there once more, and glows once more.
        screen.Flames = true;
        for (var t = 40.0; t < 41; t += 0.05) seen.Step(t);
        Assert.Equal(31, edge.Numbers[0]);
        Assert.Single(screen.Edges);
    }

    [Fact]
    public void WhereTheNextPlaceIsBurntNoSingedGrassLies()
    {
        Screen screen = new();
        BurntSeen seen = new(screen);
        seen.Hear(new(true, [Flat_(1, 0, 0)], []));
        seen.Step(0);
        var edge = Assert.Single(screen.Edges).Value;
        Assert.All(edge.Numbers[1..], n => Assert.Equal(Level, n));
        // One that goes on ahead of it: the first of the seven spots is black now.
        seen.Hear(new(false, [Flat_(2, 0, 4)], []));
        seen.Step(0.1);
        Assert.Equal([-Level - 1, Level, Level, Level, Level, Level, Level], edge.Numbers[1..]);
        seen.Hear(new(false, [], [2]));
        seen.Step(0.2);
        Assert.All(edge.Numbers[1..], n => Assert.Equal(Level, n));
    }
}
