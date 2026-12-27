// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The game's own grass under a dragon's wind (<see cref="DragonGrass"/>), on a meadow that bends as the game's shaders bend it (out/dragon/grass/NOTES.md).</summary>
public sealed class DragonGrassTests
{
    /// <summary>Each picture adds up what there is, the last sum that was more than nothing stays, and from then on the blades swing back.</summary>
    private sealed class Meadow : IPresses, IGrassScreen
    {
        internal sealed class One { internal WorldPosition At; internal double Radius, Strength, Fades, Began, Ended = double.NaN; }
        internal readonly record struct Blade(double X, double Z) { internal Vector2 Last { get; init; } internal double Since { get; init; } = double.NegativeInfinity; }

        internal readonly Dictionary<uint, One> All = [];
        internal readonly List<One> Ever = [];
        internal readonly DragonGrass Grass;
        internal Blade[] Blades = [];
        internal WorldPosition Feet = new(0, 100, 0);
        internal double High, Clock;
        internal bool Knows = true;
        internal int Loaded, Fails = -1, Most, Taken, Asked;
        private uint _next = 1;

        internal Meadow() => Grass = new(this, this);

        internal void Hears(DragonFeltWord word) => Grass.Hear(word, Clock);
        public (WorldPosition Feet, double High)? Stands()
        {
            Asked++;
            return Knows ? (Feet, High) : null;
        }
        public EffectsAmount Amount { get; set; }
        public void Loads() => Loaded++;
        public int Free => LiveGrassPresses.Room - Taken - All.Count;
        public VfxHandle Begin(WorldPosition at, float radius, float strength, float fades)
        {
            if (Fails-- == 0 || Free <= 0) return VfxHandle.None;
            Assert.True(Loaded > 0 && radius is >= 0.1f and <= 60 && strength != 0 && float.IsFinite(strength) && fades is >= 0.02f and <= 5 && double.IsFinite(at.X + at.Y + at.Z), $"{at} {radius} {strength} {fades}");
            Ever.Add(All[_next] = new() { At = at, Radius = radius, Strength = strength, Fades = fades, Began = Clock });
            Most = Math.Max(Most, All.Count);
            return new(_next++);
        }
        public bool Move(VfxHandle press, WorldPosition to) => throw new InvalidOperationException("none of them moves");
        public void End(VfxHandle press, bool atOnce)
        {
            Assert.True(All.TryGetValue(press.Value, out var one) && double.IsNaN(one.Ended), "ended twice");
            if (atOnce) All.Remove(press.Value);
            else one!.Ended = Clock;
        }

        /// <summary>Degrees it is bent, and which way: below 0 against the last push.</summary>
        internal (double Degrees, Vector2 Way) Bent(int blade)
        {
            var (last, age) = (Blades[blade].Last, Clock - Blades[blade].Since);
            if (last.Length() < 0.001f) return (0, default);
            return (45 * last.Length() * Math.Pow(2, -2.5 * age) * Math.Cos(2 * Math.PI * age), Vector2.Normalize(last));
        }

        internal void Runs(double until, double pictures, Action? each = null)
        {
            while (Clock < until - 1e-9)
            {
                Clock += 1 / pictures;
                Grass.Step(Clock);
                foreach (var (id, one) in All.ToArray())
                    if (Clock - one.Ended >= one.Fades) All.Remove(id);
                for (var i = 0; i < Blades.Length; i++)
                {
                    var (blade, sum) = (Blades[i], Vector2.Zero);
                    if (Math.Abs(blade.X - Feet.X) > 32 || Math.Abs(blade.Z - Feet.Z) > 32) continue;
                    foreach (var one in All.Values)
                    {
                        var over = double.IsNaN(one.Ended) ? 0 : (Clock - one.Ended) / one.Fades;
                        var soft = 1 - Math.Pow(1 - Math.Clamp((Clock - one.Began) / 0.25, 0, 1), 2);
                        var from = new Vector2((float)(blade.X - one.At.X), (float)(blade.Z - one.At.Z));
                        var away = Math.Sqrt(from.LengthSquared() + Math.Pow(Feet.Y - one.At.Y, 2));
                        sum += Vector2.Normalize(from) * (float)(one.Strength * soft * (1 - over * over) * Math.Max(0, 1 - away / (one.Radius * (1 - over * over / 2))));
                    }
                    if (sum.LengthSquared() > 0.001f) Blades[i] = blade with { Last = sum, Since = Clock };
                }
                each?.Invoke();
            }
        }
    }

    private static readonly EntityId s_she = new(7);

    private static DragonFeltWord Says(DragonDoes what, double x = 0, double z = 0, DragonPhase phase = DragonPhase.Now, float reach = 0, float hard = 1, double y = 100, float size = DragonNumbers.MadeAt) =>
        new(what, phase, s_she, new(x, y, z), Vector3.UnitZ, hard, size) { Reach = reach };

    // ------------------------------------------------------------------------------------------------- how it looks

    [Theory]
    [InlineData(10)]
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void EachPushOfHerStormLaysTheWholeFieldFlatOutwardsAndItStandsAgainBeforeTheNext(double pictures)
    {
        double[] far = [5, 8, 11, 15, 19];
        // The front of dust needs a while to get to them: until then no blade moves.
        const double gets = 10 / StormCourse.FrontRuns;
        // Somebody stands ten metres from its middle; the blades lie on the other side of it and to both its sides.
        var meadow = new Meadow { Feet = new(10, 100, 0) };
        meadow.Blades = [.. far.SelectMany(f => new Meadow.Blade[] { new(f, 0), new(0, f), new(0, -f), new(-f * 0.8, f * 0.6) })];
        var heard = 0;
        void Hears()
        {
            if (heard < StormCourse.Pushes.Count && meadow.Clock >= StormCourse.Pushes[heard]) meadow.Hears(Says(DragonDoes.Gust, reach: HuntNumbers.StormWide));
            else return;
            heard++;
        }
        for (var n = 0; n < StormCourse.Pushes.Count; n++)
        {
            var push = StormCourse.Pushes[n];
            meadow.Runs(push + gets - 1 / pictures, pictures, Hears);
            Assert.Equal((n + 1, 3 * n), (heard, meadow.Ever.Count));
            // It has come up by then and swings, as grass does, a good third as far as it lay: 1.2 to 1.7 seconds lie between two pushes.
            const double swings = 35;
            for (var i = 0; i < meadow.Blades.Length; i++) Assert.InRange(meadow.Bent(i).Degrees, -swings, swings);
            var most = new double[meadow.Blades.Length];
            meadow.Runs(push + gets + 0.75, pictures, () =>
            {
                Hears();
                for (var i = 0; i < most.Length; i++)
                {
                    var (degrees, way) = meadow.Bent(i);
                    if (Vector2.Dot(way, new((float)meadow.Blades[i].X, (float)meadow.Blades[i].Z)) > 0) most[i] = Math.Max(most[i], degrees);
                    Assert.True(Math.Abs(degrees) < 88, $"{i} goes into the ground");
                }
            });
            Assert.All(most, m => Assert.True(m > 40, $"{m:0}"));
        }
        meadow.Runs(StormCourse.Pushes[^1] + 4, pictures);
        for (var i = 0; i < meadow.Blades.Length; i++) Assert.True(Math.Abs(meadow.Bent(i).Degrees) < 1);
        Assert.Empty(meadow.All);
        Assert.False(meadow.Grass.Any);
    }

    [Fact]
    public void ItRunsOutwardsAndNoBladeIsEverPulledTowardsHer()
    {
        var meadow = new Meadow { Blades = [new(4, 0), new(12, 0), new(18, 0)] };
        var half = new double[3];
        meadow.Hears(Says(DragonDoes.Lands));
        meadow.Runs(DragonGrass.Lasts, 60, () =>
        {
            for (var i = 0; i < 3; i++)
            {
                var (degrees, way) = meadow.Bent(i);
                Assert.True(degrees == 0 || way.X > 0.99f);
                if (degrees > 10 && half[i] == 0) half[i] = meadow.Clock;
            }
        });
        Assert.True(half[0] > 0 && half[1] > half[0] && half[2] > half[1] && half[2] - half[0] is > 0.1 and < 0.3, string.Join(' ', half));
    }

    // ------------------------------------------------------------------------------------------------- what bends it

    [Fact]
    public void HerLandingsHerStrokesAndHerWindBendItAndNothingElse()
    {
        (DragonDoes, DragonPhase)[] bends = [.. Enum.GetValues<DragonDoes>().SelectMany(d => Enum.GetValues<DragonPhase>().Select(p => (d, p))).Where(m => DragonGrass.Of(Says(m.d, phase: m.p)) is not null)];
        Assert.Equal([(DragonDoes.Drop, DragonPhase.Now), (DragonDoes.Leap, DragonPhase.Now), (DragonDoes.Leap, DragonPhase.Over), (DragonDoes.Lands, DragonPhase.Now), (DragonDoes.TakesOff, DragonPhase.Now),
            (DragonDoes.Crashes, DragonPhase.Now), (DragonDoes.Beats, DragonPhase.Now), (DragonDoes.Swipe, DragonPhase.Now), (DragonDoes.Bomb, DragonPhase.Now), (DragonDoes.Gust, DragonPhase.Now), (DragonDoes.Winds, DragonPhase.Now)], bends);
        // What only happens to her is told to the players' games already, but for the stroke of a tamed one: that is for the grass alone, and nothing else is seen or felt of it.
        Assert.All(bends, m => Assert.Equal(m.Item1 != DragonDoes.Winds, DragonFeel.Told(m.Item1, m.Item2) is not null));

        GrassGust Of(DragonFeltWord word) => DragonGrass.Of(word)!.Value;
        // Her storm and the meteor are as wide as they are, whoever she is; all else goes by her size.
        Assert.Equal((32, 43), (Of(Says(DragonDoes.Gust, reach: HuntNumbers.StormWide, size: 0.4f)).Reach, Of(Says(DragonDoes.Bomb, size: 0.4f)).Reach));
        Assert.Equal(Of(Says(DragonDoes.Lands)).Reach / 2, Of(Says(DragonDoes.Lands, size: DragonNumbers.MadeAt / 2)).Reach, 6);
        // The higher she hangs the less of it.
        Assert.Equal((0.8, 0.4), (Math.Round(Of(Says(DragonDoes.Beats, hard: 0.3f)).Hard, 6), Math.Round(Of(Says(DragonDoes.Beats, hard: 0.15f)).Hard, 6)));
        // A gust starts at her breast and a wing at her side, and not where they strike.
        Assert.Equal(new WorldPosition(0, 100, -3), Of(Says(DragonDoes.Gust, reach: 12) with { Feet = new(0, 2, -6) }).At);
        Assert.Equal(new WorldPosition(2, 100, 0), Of(Says(DragonDoes.Swipe, x: 5) with { Feet = new(-5, 0, 0) }).At);
    }

    [Fact]
    public void ItIsThereOnlyForWhoStandsInItAndSeesIt()
    {
        int Laid(Action<Meadow> where, DragonFeltWord? word = null)
        {
            var meadow = new Meadow();
            where(meadow);
            meadow.Hears(word ?? Says(DragonDoes.Lands));
            meadow.Runs(1.5, 60);
            Assert.False(meadow.Grass.Any);
            Assert.Empty(meadow.All);
            return meadow.Ever.Count;
        }

        Assert.Equal(3, Laid(static _ => { }));
        Assert.Equal(3, Laid(static m => m.High = 1.4));                                                // on a horse
        Assert.Equal(0, Laid(static m => m.High = 4.35));                                               // on her own neck
        Assert.Equal((3, 0), (Laid(static m => m.Feet = new(50, 100, 0)), Laid(static m => m.Feet = new(56, 100, 0))));
        Assert.Equal((3, 3), (Laid(static m => m.Feet = new(12, 106, 0)), Laid(static m => m.Feet = new(12, 94, 0))));      // up and down a steep slope
        Assert.Equal((3, 0), (Laid(static m => m.Feet = new(20, 107.9, 0)), Laid(static m => m.Feet = new(20, 108.1, 0)))); // as far as her storm throws people, and on a wall over her
        Assert.Equal((0, 0), (Laid(static m => m.Feet = new(2, 104, 0)), Laid(static m => m.Feet = new(2, 96, 0))));        // on a wall beside her, and deep in a hole
        Assert.Equal(3, Laid(static m => m.Feet = new(4, 97, 0)));                                      // in a crater whose rim she stands on
        Assert.Equal(0, Laid(static m => m.High = double.NaN));
        Assert.Equal(0, Laid(static m => m.Feet = new(double.NaN, 100, 0)));
        Assert.Equal(0, Laid(static m => m.Feet = new(0, double.NaN, 0)));
        Assert.Equal(0, Laid(static m => m.Knows = false));
        Assert.Equal(0, Laid(static m => m.Amount = EffectsAmount.Off));
        Assert.Equal(0, Laid(static _ => { }, Says(DragonDoes.Lands) with { Size = float.NaN }));
    }

    [Fact]
    public void ReducedIsHalfOfItAndItWaitsAMomentUntilThePlayerIsKnown()
    {
        var (full, half) = (new Meadow { Knows = false }, new Meadow { Amount = EffectsAmount.Reduced });
        foreach (var meadow in new[] { full, half })
        {
            meadow.Hears(Says(DragonDoes.Lands));
            meadow.Runs(0.05, 60);
            meadow.Knows = true;
            meadow.Runs(0.5, 60);
        }
        Assert.Equal(full.Ever.Select(o => o.Strength / 2), half.Ever.Select(o => o.Strength), (a, b) => Math.Abs(a - b) < 1e-5);
        Assert.Equal(full.Ever.Select(o => o.Radius), half.Ever.Select(o => o.Radius));
        // The game measures from the height of who looks on.
        Assert.All(full.Ever, o => Assert.Equal(100, o.At.Y));
        Assert.Equal((1, 1), (full.Loaded, half.Loaded));
    }

    // ------------------------------------------------------------------------------------------------- how many

    [Fact]
    public void TwoWordsOfOneMomentAreOneGustAndTheHarderOneCounts()
    {
        var both = new Meadow();
        both.Hears(Says(DragonDoes.Swipe, x: -5) with { Feet = new(5, 0, 0) });
        both.Hears(Says(DragonDoes.Swipe, x: 5) with { Feet = new(-5, 0, 0) });
        both.Runs(0.1, 60);
        both.Hears(Says(DragonDoes.Beats, hard: 0.3f));
        both.Runs(2, 60);
        Assert.Equal(3, both.Ever.Count);

        // A stroke, and right after it her gust: the gust takes its place.
        var harder = new Meadow { Blades = [new(3, 0), new(6, 0), new(10, 0)] };
        harder.Hears(Says(DragonDoes.Beats, hard: 0.3f));
        harder.Runs(0.2, 60);
        harder.Hears(Says(DragonDoes.Gust, reach: 12));
        harder.Runs(2, 60, () => { for (var i = 0; i < 3; i++) Assert.True(Math.Abs(harder.Bent(i).Degrees) < 88); });
        Assert.Equal(6, harder.Ever.Count);
        Assert.Empty(harder.All);
    }

    [Theory]
    [InlineData(EffectsAmount.Full)]
    [InlineData(EffectsAmount.Reduced)]
    public void AStrokeInTheMiddleOfAPushOfHerStormDoesntCutItShort(EffectsAmount amount)
    {
        // Each stroke of her wings is said as well as each push of the storm.
        var meadow = new Meadow { Amount = amount };
        meadow.Hears(Says(DragonDoes.Gust, reach: HuntNumbers.StormWide));
        meadow.Runs(0.45, 60);
        meadow.Hears(Says(DragonDoes.Beats, hard: 0.3f));
        meadow.Runs(0.6, 60);
        Assert.Equal((3, 3), (meadow.Ever.Count, meadow.All.Count));
        Assert.All(meadow.All.Values, o => Assert.True(double.IsNaN(o.Ended)));
    }

    [Fact]
    public void ACrowdOfDragonsTakesNoMoreThanItsShareOfTheGamesList()
    {
        var meadow = new Meadow();
        for (var beat = 0; beat < 8; beat++)
        {
            for (var i = 0; i < 25; i++) meadow.Hears(Says(DragonDoes.Beats, (i % 5 - 2) * 14, (i / 5 - 2) * 14, hard: 0.3f));
            meadow.Runs(meadow.Clock + 0.5, 60);
        }
        Assert.InRange(meadow.Most, 30, 40);
        meadow.Runs(meadow.Clock + 1, 60);
        Assert.Empty(meadow.All);
        Assert.Equal(0, meadow.Grass.Presses);
    }

    [Fact]
    public void TwoAtOnceDontTakeEachOthersRoom()
    {
        // Room for one and a half: one of them comes, and that one whole.
        var meadow = new Meadow { Taken = LiveGrassPresses.Room - 4 };
        meadow.Hears(Says(DragonDoes.Lands, x: -14));
        meadow.Hears(Says(DragonDoes.Lands, x: 14));
        meadow.Runs(0.4, 60);
        Assert.Equal(3, meadow.All.Count);
        Assert.All(meadow.All.Values, o => Assert.Equal(-14, o.At.X));
        meadow.Runs(1.5, 60);
        Assert.Empty(meadow.All);
    }

    [Fact]
    public void FourDragonsOfThePlayersInHerStormCostAFewQuestionsASecondAndHalfTheRoom()
    {
        // Each of the four hovers where it is and beats its wings once in 0.8 s; she pushes, and her own strokes are said too.
        var (meadow, words) = (new Meadow { Feet = new(6, 100, 0) }, 0);
        void Says_(DragonFeltWord word)
        {
            words++;
            meadow.Hears(word);
        }
        for (var i = 0; i < 200; i++)
        {
            var at = i * 0.1;
            meadow.Runs(at, 60);
            for (var d = 0; d < 4; d++)
                if (i % 8 == 2 * d) Says_(Says(DragonDoes.Winds, 18 * Math.Cos(d * Math.PI / 2), 18 * Math.Sin(d * Math.PI / 2), hard: 0.8f));
            if (i % 13 == 0) Says_(Says(DragonDoes.Gust, reach: HuntNumbers.StormWide));
            if (i % 11 == 0) Says_(Says(DragonDoes.Beats, hard: 0.3f));
        }
        meadow.Runs(22, 60);
        Assert.InRange(words, 120, 160);
        // The ground under the player is looked at once for each word and once more when the front of a push is there, and not in every step.
        Assert.InRange(meadow.Asked, 1, words + 16);
        Assert.InRange(meadow.Most, 9, LiveGrassPresses.Room / 2);
        Assert.Empty(meadow.All);
    }

    // ------------------------------------------------------------------------------------------------- when nothing steps

    [Fact]
    public void WhatBeganBeforeAPictureHungOrInAnotherWorldIsOverAfterwards()
    {
        var meadow = new Meadow();
        meadow.Hears(Says(DragonDoes.Lands));
        meadow.Runs(0.05, 60);
        Assert.Single(meadow.All);
        meadow.Clock += 20;
        meadow.Runs(meadow.Clock + 0.05, 60);
        Assert.Empty(meadow.All);
        Assert.Single(meadow.Ever);
        Assert.False(meadow.Grass.Any);
    }

    [Fact]
    public void WhatWasSaidWhileNobodyLookedDoesntComeAfterwards()
    {
        var meadow = new Meadow();
        for (var i = 0; i < 500; i++) meadow.Hears(Says(DragonDoes.Lands, x: i % 2 * 25));
        meadow.Clock += 2;
        // What is said now does.
        meadow.Hears(Says(DragonDoes.Lands, x: 7));
        meadow.Runs(meadow.Clock + 0.3, 60);
        Assert.Equal(3, meadow.Ever.Count);
        Assert.All(meadow.Ever, o => Assert.Equal(7, o.At.X));
        // One that waited for the player as their world went away.
        var waits = new Meadow { Knows = false };
        waits.Hears(Says(DragonDoes.Lands));
        waits.Runs(0.02, 60);
        waits.Clock += 20;
        waits.Knows = true;
        waits.Runs(waits.Clock + 0.5, 60);
        Assert.Empty(waits.Ever);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void WithAFewPicturesASecondItStillWaitsForThePlayer(double pictures)
    {
        // The first question about a body has no answer yet, whenever it comes; the next one has.
        var meadow = new Meadow { Knows = false };
        meadow.Hears(Says(DragonDoes.Lands));
        meadow.Runs(1 / pictures, pictures);
        meadow.Knows = true;
        meadow.Runs(3, pictures);
        Assert.Equal(3, meadow.Ever.Count);
        Assert.Empty(meadow.All);
    }

    [Fact]
    public void WhatTheGameRefusesLeavesNoHalfAndAtTheEndNothingStays()
    {
        // The third is what keeps the blades in the middle out of the ground: without it the second one goes too.
        var refused = new Meadow { Fails = 2 };
        refused.Hears(Says(DragonDoes.Lands));
        refused.Runs(0.4, 60);
        Assert.Single(refused.All);
        refused.Runs(1, 60);
        Assert.False(refused.Grass.Any);
        Assert.Empty(refused.All);

        var ends = new Meadow();
        ends.Hears(Says(DragonDoes.Lands));
        ends.Runs(0.3, 60);
        ends.Hears(Says(DragonDoes.Bomb, x: 25));
        ends.Grass.End();
        ends.Grass.End();
        Assert.False(ends.Grass.Any);
        Assert.All(ends.All.Values, o => Assert.False(double.IsNaN(o.Ended)));
        ends.Runs(0.5, 60);
        Assert.Equal(3, ends.Ever.Count);
        // In the next world it may have to be loaded again.
        ends.Hears(Says(DragonDoes.Lands));
        ends.Runs(0.6, 60);
        Assert.Equal((2, 4), (ends.Loaded, ends.Ever.Count));
    }

    [Fact]
    public void TheWordOfATamedOnesStrokeGoesOverTheWireLikeAnyOther()
    {
        var word = Says(DragonDoes.Winds, 3, 4, hard: 0.6f);
        var w = new NetWriter();
        word.Encode(w);
        var reader = new NetReader(w.ToArray());
        var heard = DragonFeltWord.Decode(ref reader);
        Assert.Equal((word.What, word.Body, word.At, word.Hard, word.Size), (heard.What, heard.Body, heard.At, heard.Hard, heard.Size));
        Assert.True(heard.Sound);
    }
}
