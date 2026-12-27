// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The game's own water under a dragon: <see cref="WaterPress"/>, <see cref="OwnRipples"/>, and how a screen learns where there is any (<see cref="WaterUnder"/>, <see cref="WatersUnder"/>).</summary>
public sealed class OwnRipplesTests
{
    private const double Lake = 80;

    /// <summary>The surface as the game takes the presses: at every picture each adds a cone, that breathes and begins softly. What it does with them after that is the game's.</summary>
    internal sealed class Surface : IPresses
    {
        internal sealed class One { internal double X, Z, Y, Radius, Strength, Fades, Began, Ended = double.NaN; internal bool Gone; }
        internal readonly Dictionary<uint, One> All = [];
        internal readonly List<One> Ever = [];
        internal readonly List<(double X, double Z)> Points = [];
        internal readonly List<double> Deep = [];
        internal double Clock;
        internal bool Drops;
        internal int Fails = -1, Loaded, Most, Room = 1000;
        private uint _next = 1;

        internal IEnumerable<One> Now => All.Values.Where(o => double.IsNaN(o.Ended));
        internal void Watch(double x, double z) { Points.Add((x, z)); Deep.Add(0); }
        public void Loads() => Loaded++;
        /// <summary>What fades still has its place in the game's list.</summary>
        public int Free => Room - All.Count;
        /// <summary>The same surface for somebody who may take no more than so many of all there are.</summary>
        internal IPresses For(int room) => new Part(this, room);
        private sealed class Part(Surface all, int room) : IPresses
        {
            public void Loads() => all.Loads();
            public int Free => room - all.All.Count;
            public VfxHandle Begin(WorldPosition at, float radius, float strength, float fades) => Free > 0 ? all.Begin(at, radius, strength, fades) : VfxHandle.None;
            public bool Move(VfxHandle press, WorldPosition to) => all.Move(press, to);
            public void End(VfxHandle press, bool atOnce) => all.End(press, atOnce);
        }
        public VfxHandle Begin(WorldPosition at, float radius, float strength, float fades)
        {
            if (Fails-- == 0 || Free <= 0) return VfxHandle.None;
            // With a 0 in one of them the game's own sum could come to nothing it can count with.
            Assert.True(radius > 0.2f && radius < 40 && fades > 0 && strength != 0 && Math.Abs(strength) <= WaterPress.Most && float.IsFinite(radius + strength + fades), $"{radius} {strength} {fades}");
            Ever.Add(All[_next] = new() { X = at.X, Y = at.Y, Z = at.Z, Radius = radius, Strength = strength, Fades = fades, Began = Clock });
            Most = Math.Max(Most, Now.Count());
            return new(_next++);
        }
        public bool Move(VfxHandle press, WorldPosition to)
        {
            if (!All.TryGetValue(press.Value, out var one) || one.Gone) return false;
            (one.X, one.Y, one.Z) = (to.X, to.Y, to.Z);
            return true;
        }
        public void End(VfxHandle press, bool atOnce)
        {
            Assert.True(All.TryGetValue(press.Value, out var one) && double.IsNaN(one.Ended), "ended twice");
            if (atOnce) All.Remove(press.Value);
            else one!.Ended = Clock;
        }

        internal void Picture(double now)
        {
            Clock = now;
            foreach (var (id, one) in All.ToArray())
            {
                if (one.Gone) continue;
                var fade = double.IsNaN(one.Ended) ? 0 : (now - one.Ended) / one.Fades;
                if (fade >= 1) { All.Remove(id); continue; }
                var soft = 1 - Math.Pow(1 - Math.Clamp((now - one.Began) / WaterPress.Soft, 0, 1), 2);
                // The drops fall anywhere.
                for (var i = 0; i < Points.Count && (one.Radius >= 1.8 || Drops); i++)
                {
                    var far = Math.Sqrt(Math.Pow(one.X - Points[i].X, 2) + Math.Pow(one.Z - Points[i].Z, 2));
                    Deep[i] += one.Strength * WaterPress.Strong * soft * (1 - fade * fade * 0.9) * Math.Max(0, 1 - far / (one.Radius * WaterPress.Wide * (1 - 0.44 * fade)));
                }
            }
        }
    }

    private sealed class Flight(double pictures = 60, double strong = 1)
    {
        internal readonly Surface Water = new();
        internal OwnRipples Ripples = null!;
        internal double Clock = 10, X, Z, Height = 6, Speed, Yaw, Share = 1, Size = 1, Steps = 30;
        internal double? Lies = Lake;
        /// <summary>The game draws pictures, but not of her.</summary>
        internal bool Gone;
        private double _stepAt;

        internal Flight Begin() { Ripples = new(Water, strong); return this; }
        internal void Fly(double seconds, double turns = 0, double faster = 0, double strokes = 0, double opens = 0, Action? each = null)
        {
            var (end, stroke) = (Clock + seconds, strokes > 0 ? Clock + 0.1 : double.PositiveInfinity);
            while (Clock < end - 1e-9)
            {
                var picture = 1 / pictures;
                Clock += picture;
                (Yaw, Speed) = (Yaw + turns * Math.PI / 180 * picture, Speed + faster * picture);
                (X, Z) = (X + Math.Sin(Yaw) * Speed * picture, Z + Math.Cos(Yaw) * Speed * picture);
                Water.Clock = Clock;
                if (Clock >= _stepAt) { Ripples.Step(Clock, Share); _stepAt = Clock + 1 / Steps - 1e-6; }
                var hits = Clock >= stroke;
                if (hits) stroke += strokes;
                if (!Gone) Ripples.Drawn(new(X, Lake + Height, Z, Math.Sin(Yaw), Math.Cos(Yaw), Speed, Lies, Size), Clock, hits ? 1 : 0, opens);
                opens = 0;
                Water.Picture(Clock);
                each?.Invoke();
            }
        }
    }
    private static Flight Over(double pictures = 60, double strong = 1) => new Flight(pictures, strong).Begin();

    // ------------------------------------------------------------------------------------------------- one press

    [Theory]
    [InlineData(30), InlineData(60), InlineData(144)]
    public void APressIsAsDeepAsItIsToldHoweverManyPicturesThereAre(double pictures)
    {
        Surface water = new() { Drops = true };
        water.Watch(0, 0);
        water.Watch(0, 40);
        water.Watch(100, 0);
        var once = water.Begin(new(0, Lake, 0), 9, (float)WaterPress.Once(1.5, 0.4, 0.15, pictures), 0.15f);
        var drawn = water.Begin(new(0, Lake, 20), 4, (float)WaterPress.Drawn(1.5, 4, 25, pictures), 0.15f);
        var jumps = water.Begin(new(100, Lake, 0), 1, (float)WaterPress.Jumps(1.5, 0.1, pictures), 0.15f);
        for (var i = 1; i / pictures < 1.4; i++)
        {
            var t = i / pictures;
            water.Move(drawn, new(0, Lake, 20 + 25 * t));
            // It has been there for a while, and now it is here.
            water.Move(jumps, new(t is > 0.6 and <= 0.7001 ? 100 : 200, Lake, 0));
            if (once != VfxHandle.None && t >= 0.4)
            {
                water.End(once, false);
                once = VfxHandle.None;
            }
            water.Picture(t);
        }
        Assert.All(water.Deep, deep => Assert.InRange(deep, 1.25, 1.75));
    }

    // ------------------------------------------------------------------------------------------------- low and fast

    [Theory]
    [InlineData(30, 30), InlineData(60, 30), InlineData(144, 30), InlineData(60, 22), InlineData(60, 55)]
    public void LowOverALakeSheLeavesAFurrowAndTwoCrestsThatRunApart(double pictures, double speed)
    {
        var her = Over(pictures);
        her.Speed = speed;
        her.Fly(1.5);
        var z = her.Z;
        // On her way ahead: under her, where the crest is lifted first, and where the third lies.
        her.Water.Watch(0, z + 12);
        her.Water.Watch(OwnRipples.Aside, z + 12);
        her.Water.Watch(-OwnRipples.Aside - 2 * OwnRipples.Out, z + 12);
        double first = 0, third = 0;
        her.Fly(60 / speed, each: () => (first, third) = (Math.Min(first, her.Water.Deep[1]), Math.Min(third, her.Water.Deep[2])));
        Assert.InRange(her.Water.Deep[0], 1.3, 2.4);
        Assert.InRange(first, -1.9, -0.7);
        Assert.InRange(third, -1.5, -0.4);
        // The crest has gone from where it was: nothing stays there but what the water does itself.
        Assert.InRange(her.Water.Deep[1], -0.35, 0.35);
        Assert.InRange(her.Water.Deep[2], -0.35, 0.35);
        Assert.All(her.Water.Now, one => Assert.Equal(Lake, one.Y));
        Assert.InRange(her.Water.Most, 20, OwnRipples.Most);
    }

    [Fact]
    public void FasterAndFasterTheFurrowIsAsDeepAllTheWay()
    {
        var her = Over();
        her.Speed = 22;
        her.Fly(1.5);
        for (var i = 0; i < 12; i++) her.Water.Watch(0, her.Z + 15 + 8 * i);
        her.Fly(3.5, faster: 9);
        Assert.All(her.Water.Deep, deep => Assert.InRange(deep, 1.2, 2.6));
        // Without laying it anew at every step.
        Assert.InRange(her.Water.Ever.Count, 40, 200);
    }

    [Fact]
    public void InACurveTheWakeLiesWhereSheCame()
    {
        var her = Over();
        her.Speed = 30;
        List<(double X, double Z)> way = [];
        her.Fly(3, turns: 50, each: () => way.Add((her.X, her.Z)));
        // The last two crests let down are the ones farthest behind her: as far to each side of her way as they would be on a straight one.
        var far = OwnRipples.Aside + (OwnRipples.Steps - 1) * OwnRipples.Out;
        var ends = her.Water.Now.Where(o => o.Strength > 0 && o.Radius < 4).Select(o => way.Min(at => Math.Sqrt(Math.Pow(at.X - o.X, 2) + Math.Pow(at.Z - o.Z, 2)))).OrderDescending().Take(2);
        Assert.All(ends, off => Assert.InRange(off, far - 1, far + 1));
    }

    [Theory]
    [InlineData(20, 56, 1), InlineData(20, 73, 1), InlineData(20, 56, 0.6), InlineData(20, 73, 0.6), InlineData(30, 73, 0.6), InlineData(60, 73, 0.6)]
    public void WithFewPicturesAndAtFullSpeedItIsAFurrowAndNotARowOfHoles(double pictures, double speed, double size)
    {
        var her = Over(pictures);
        (her.Speed, her.Size) = (speed, size);
        her.Fly(1.5);
        const int all = 12;
        foreach (var aside in (ReadOnlySpan<double>)[0, OwnRipples.Aside * size])
            for (var i = 0; i < all; i++) her.Water.Watch(aside, her.Z + 20 + i * 0.7);
        var high = new double[all];
        her.Fly(60 / speed, each: () => { for (var i = 0; i < all; i++) high[i] = Math.Min(high[i], her.Water.Deep[all + i]); });
        var deep = her.Water.Deep.Take(all).ToArray();
        Assert.InRange(deep.Min(), 0.9, 2.4);
        Assert.InRange(deep.Min() / deep.Max(), 0.7, 1);
        // And so are the crests beside it.
        Assert.InRange(high.Max(), -2, -0.5);
        Assert.InRange(high.Max() / high.Min(), 0.7, 1);
    }

    // ------------------------------------------------------------------------------------------------- what stands still

    [Theory]
    [InlineData(20, 30), InlineData(60, 30), InlineData(144, 30), InlineData(60, 73), InlineData(144, 73)]
    public void WhereSheIsntDrawnAnyMoreOrStopsNoHoleIsDug(double pictures, double speed)
    {
        foreach (var ends in (Action<Flight>[])[her => her.Gone = true, her => her.Speed = 0])
        {
            var her = Over(pictures);
            her.Speed = speed;
            her.Fly(1.5);
            // Everywhere a press lies now.
            foreach (var one in her.Water.Now.Where(o => o.Radius > 2).ToArray()) her.Water.Watch(one.X, one.Z);
            ends(her);
            her.Fly(0.6);
            // The furrow itself is 1.8 deep.
            Assert.All(her.Water.Deep, deep => Assert.InRange(deep, -2.6, 2.6));
            Assert.DoesNotContain(her.Water.Now, o => o.Radius > 2);
        }
    }

    [Fact]
    public void WhoIsSomewhereElseAtOnceBeginsAnewThere()
    {
        var her = Over();
        her.Speed = 30;
        her.Fly(1.5);
        var before = her.Water.Now.ToArray();
        her.X += 300;
        her.Fly(0.05);
        Assert.All(before, one => Assert.InRange(one.X, -20, 20));
        Assert.DoesNotContain(her.Water.Now, before.Contains);
        her.Fly(1);
        Assert.InRange(her.Water.Now.Count(o => o.Radius > 2), 21, 25);
    }

    [Fact]
    public void OnceItIsOverNothingBeginsAnyMore()
    {
        var her = Over();
        her.Speed = 30;
        her.Fly(1);
        her.Ripples.End();
        Assert.Empty(her.Water.Now);
        her.Fly(1, strokes: 0.3, opens: 1);
        Assert.Empty(her.Water.Now);
        Assert.False(her.Ripples.Runs);
    }

    [Fact]
    public void WhatIsNoNumberDoesntPress()
    {
        Assert.Equal(0, WaterPress.Once(double.NaN, 0.3, 0.1, 60));
        Assert.Equal(0, WaterPress.Drawn(1, 0, 30, 60));
        Assert.Equal(0, WaterPress.Drawn(1, 4, double.NaN, 60));
        Assert.Equal(0, WaterPress.Jumps(1, 0, 60));
        var her = Over();
        her.Speed = double.NaN;
        her.Fly(0.5, strokes: 0.2);
        her.Speed = 30;
        her.Size = 0;
        her.Fly(0.5, strokes: 0.2, opens: 1);
        Assert.DoesNotContain(her.Water.Ever, o => o.Radius > 2);
    }

    // ------------------------------------------------------------------------------------------------- how many there are

    [Fact]
    public void TwoDragonsAndFourSwimmersAtOneLakeHaveRoomAndAThirdDragonWaits()
    {
        Surface water = new() { Room = 128 };
        var dragons = Enumerable.Range(0, 3).Select(_ => new OwnRipples(water.For(LiveWaterPresses.Dragons), 1)).ToArray();
        var swimmers = Enumerable.Range(0, 4).Select(_ => new SwimRipples(water.For(LiveWaterPresses.Swimmers), new(0.7, 1.3, 4.1, 0.5))).ToArray();
        var z = new double[3];
        int most = 0, begun = 0, steps = 0, busiest = 0;
        for (var i = 1; i < 60 * 14; i++)
        {
            var now = 10 + i / 60.0;
            water.Clock = now;
            WaterWord Swims(int k) => new(new(100 * k, Lake, 3 * i / 60.0), Quaternion.Identity, 3, 0, 1, Math.Max(0, Math.Sin(now * 5 + k)) * (Math.Sin(now * 2.5 + k / 2.0) > 0 ? 1 : -1));
            // At times faster and slower, and beating their wings all the while. The third comes later, and stays when one of the others has gone.
            bool Flies(int d) => d switch { 0 => true, 1 => now < 20, _ => now > 14 };
            double Speed(int d) => 34 + 16 * Math.Sin(now * 1.3 + d);
            if (i % 2 == 0)
            {
                begun = water.Ever.Count;
                for (var k = 0; k < 4; k++) swimmers[k].Step(Swims(k), now);
                for (var d = 0; d < 3; d++) dragons[d].Step(now, Flies(d) ? 1 : 0);
                busiest = Math.Max(busiest, water.Ever.Count - begun);
                steps++;
            }
            for (var k = 0; k < 4; k++) swimmers[k].Drawn(Swims(k), now);
            for (var d = 0; d < 3; d++)
            {
                z[d] += Speed(d) / 60;
                dragons[d].Drawn(new(1000 * (d + 1), Lake + 6, z[d], 0, 1, Speed(d), Lake, 1), now, (i + 20 * d) % 66 == 0 ? 1 : 0, (i + 100 * d) % 300 == 0 ? 1 : 0);
            }
            water.Picture(now);
            most = Math.Max(most, water.All.Count);
            int Wake(int d) => water.Now.Count(o => o.Radius is > 3.2f and < 5 && Math.Abs(o.X - 1000 * (d + 1)) < 100);
            if (now < 12) continue;
            Assert.All(Enumerable.Range(0, 4), k => Assert.Contains(water.Now, o => Math.Abs(o.X - 100 * k) < 0.01));
            Assert.True(Wake(0) >= 21, $"{now}: {Wake(0)}");
            if (now < 20) Assert.True(Wake(1) >= 21, $"{now}: {Wake(1)}");
            if (now is > 14 and < 20) Assert.Equal(0, Wake(2));
            if (now > 21) Assert.True(Wake(2) >= 21, $"{now}: {Wake(2)}");
        }
        Assert.InRange(most, 60, LiveWaterPresses.Swimmers);
        Assert.InRange(busiest, 1, 2 * 25);
        Assert.InRange(water.Ever.Count / (double)steps, 0, 12);
    }

    [Fact]
    public void WhereThereIsNoRoomForARingItIsntLetDownEither()
    {
        var her = Over();
        her.Water.Room = 11;
        her.Fly(5, strokes: 0.4);
        // From 8.5 m on, wider by 1.6 m each time; what takes the middle away again is as wide as none of these.
        for (var radius = 8.5; radius < 20; radius += 1.6)
        {
            var some = her.Water.Ever.Where(o => Math.Abs(o.Radius - radius) < 0.01).ToArray();
            Assert.InRange(some.Count(o => o.Strength > 0), 0, some.Count(o => o.Strength < 0));
        }
        Assert.Contains(her.Water.Ever, o => Math.Abs(o.Radius - 8.5) < 0.01);
    }

    // ------------------------------------------------------------------------------------------------- as she hovers

    [Theory]
    [InlineData(30), InlineData(60), InlineData(144)]
    public void EachStrokePressesAHollowAndSendsARingOut(double pictures)
    {
        var her = Over(pictures);
        her.Fly(0.5);
        her.Water.Watch(0, 0);
        her.Water.Watch(0, 8.5);
        var high = 0.0;
        // One stroke alone.
        her.Fly(2.6, strokes: 60, each: () => high = Math.Min(high, her.Water.Deep[1]));
        Assert.InRange(her.Water.Deep[0], 0.7 * OwnRipples.Hollow, 1.35 * OwnRipples.Hollow);
        Assert.InRange(high, -1.7, -0.9);
        // What is left there is the edge of the hollow.
        Assert.InRange(her.Water.Deep[1], -0.3, 0.3);
        Assert.DoesNotContain(her.Water.Now, o => o.Radius > 2);
    }

    [Fact]
    public void SheHoversWithDropsAllRoundHerAndNoWake()
    {
        var her = Over();
        HashSet<(double, double)> spots = [];
        her.Fly(3, strokes: 1.1, each: () => { foreach (var one in her.Water.Now.Where(o => o.Radius < 2)) spots.Add((one.X, one.Z)); });
        Assert.InRange(spots.Count, 60, 90);
        Assert.All(spots, at => Assert.InRange(Math.Sqrt(at.Item1 * at.Item1 + at.Item2 * at.Item2), 7.9, 17.1));
        Assert.DoesNotContain(her.Water.Ever, o => Math.Abs(o.Radius - 4.6) < 0.01 || Math.Abs(o.Radius - 3.3) < 0.01);
        Assert.InRange(her.Water.Most, 6, OwnRipples.Most);
    }

    [Fact]
    public void ARingWithoutItsInnerHalfIsNone()
    {
        var her = Over();
        her.Speed = 5;
        her.Fly(0.5);
        var before = her.Water.Ever.Count;
        her.Fly(0.01, opens: 1);
        her.Water.Fails = 1;
        her.Fly(0.05);
        Assert.Equal(before + 1, her.Water.Ever.Count);
        Assert.DoesNotContain(her.Water.Now, o => o.Radius > 2);
    }

    [Fact]
    public void PullingUpHardOverALakeIsTheGreatestRing()
    {
        double Highest(double strokes, double opens)
        {
            var her = Over();
            (her.Speed, her.Height) = (40, 9);
            her.Fly(1);
            her.Water.Watch(her.X + 16, her.Z + 1);
            var high = 0.0;
            her.Fly(2, strokes: strokes, opens: opens, each: () => high = Math.Min(high, her.Water.Deep[0]));
            return -high;
        }
        Assert.InRange(Highest(0, 1), 1.5 * Highest(60, 0), 6);
    }

    // ------------------------------------------------------------------------------------------------- and when there is nothing of it

    [Fact]
    public void OverLandHighUpOrWithoutEffectsNothingMoves()
    {
        foreach (var set in (Action<Flight>[])[her => her.Lies = null, her => her.Height = 40, her => her.Share = 0, her => her.Height = -5])
        {
            var her = Over();
            her.Speed = 30;
            set(her);
            her.Fly(1, strokes: 0.4, opens: 1);
            Assert.Empty(her.Water.Ever);
            // And if it comes to that on the way, all of it ends at once.
            her = Over();
            her.Speed = 30;
            her.Fly(1, strokes: 0.4);
            Assert.NotEmpty(her.Water.Now);
            set(her);
            her.Fly(0.1);
            Assert.Empty(her.Water.Now);
            Assert.False(her.Ripples.Runs);
        }
    }

    [Fact]
    public void ItIsLoadedBeforeSheComesToALake()
    {
        var her = Over();
        her.Lies = null;
        her.Fly(1);
        Assert.Equal((1, 0), (her.Water.Loaded, her.Water.Ever.Count));
    }

    [Fact]
    public void WhatTheGameTookAwayBeginsAnew()
    {
        var her = Over();
        her.Speed = 30;
        her.Fly(1);
        var all = her.Water.Now.Count();
        foreach (var one in her.Water.All.Values) one.Gone = true;
        her.Fly(0.6);
        Assert.Equal(all, her.Water.All.Values.Count(o => !o.Gone));
    }

    [Fact]
    public void OneNumberMakesAllOfItLessOrMore()
    {
        double Deep(double strong)
        {
            var her = Over(strong: strong);
            her.Speed = 30;
            her.Fly(1);
            her.Water.Watch(0, her.Z + 10);
            her.Fly(2);
            return her.Water.Deep[0];
        }
        Assert.Equal(0.5, Deep(0.5) / Deep(1), 1);
        Assert.Equal(2, Deep(2) / Deep(1), 1);
        Assert.True(OwnAirMarks.Made.Water is { Strong: > 0, Reach: > 40 and < 75 });
    }

    // ------------------------------------------------------------------------------------------------- where there is water

    [Fact]
    public void TheServerSaysHowHighTheWaterLiesAndWhenItEnds()
    {
        List<double?> said = [];
        // A lake from 100 m on, land before it.
        WaterUnder under = new((from, down) => from.Z > 100 && from.Y - down < Lake ? Lake : null, said.Add);
        double z = 0, high = 10;
        void Fly(double seconds) { for (var i = 0; i < seconds * 20; i++, z += 1.5) under.Step(new(0.05, new(0, Lake + high, z), Quaternion.Identity, new(0, 0, 30), high, 1, new OwnMoments())); }
        Fly(2.5);
        Assert.Empty(said);
        Fly(0.8);
        // She isn't there yet, and it is known.
        Assert.Equal([Lake], said);
        Assert.True(z < 101);
        Fly(3);
        Assert.InRange(said.Count, 3, 5);
        Assert.All(said, y => Assert.Equal(Lake, y));
        high = 60;
        Fly(1);
        Assert.Null(said[^1]);
        var all = said.Count;
        Fly(3);
        under.Ends();
        Assert.Equal(all, said.Count);
        high = 8;
        Fly(0.5);
        under.Ends();
        Assert.Equal([Lake, null], said[all..]);
    }

    [Fact]
    public void OverARiverThatFallsItIsSaidWhenItLiesOtherwiseAndNotAtEveryLook()
    {
        List<double?> said = [];
        WaterUnder under = new((from, _) => Lake - from.Z * 0.02, said.Add);
        for (var i = 0; i < 100; i++) under.Step(new(0.05, new(0, Lake + 6, i * 1.5), Quaternion.Identity, new(0, 0, 30), 8, 1, new OwnMoments()));
        // 3 m in five seconds.
        Assert.InRange(said.Count, 8, 14);
    }

    [Theory]
    [InlineData(812.25, 1.4f), InlineData(null, 1f)]
    public void AWordOfItArrivesAsItWasSaid(double? height, float size)
    {
        LakeWord word = new(new(77), height, size);
        var w = new NetWriter();
        word.Encode(w);
        var r = new NetReader(w.ToArray());
        Assert.Equal(word, LakeWord.Decode(ref r));
    }

    [Fact]
    public void AScreenKeepsItUntilItIsToldOtherwiseOrHearsNothing()
    {
        EntityId her = new(77), other = new(78);
        WatersUnder.Hear(new(her, Lake, 1.2f), 100);
        WatersUnder.Hear(new(other, double.NaN, 1), 100);
        Assert.Equal(Lake, WatersUnder.Of(her, 101)?.Height);
        Assert.Null(WatersUnder.Of(other, 101));
        Assert.Null(WatersUnder.Of(her, 100 + WatersUnder.Forgets + 0.1));
        WatersUnder.Hear(new(her, null, 1.2f), 101);
        Assert.Null(WatersUnder.Of(her, 101));
    }
}
