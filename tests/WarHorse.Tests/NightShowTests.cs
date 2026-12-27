// SPDX-License-Identifier: MIT
// What each player's game shows of the stars of the dragon's armour: when each effect begins, what it is told, and when it ends (out/dragon/armour/fx/NIGHT.md).
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class NightShowTests
{
    private const double Step = 1 / 30.0;
    private static readonly EntityId Hers = new(50);

    private sealed class Effect
    {
        internal required string Look;
        internal required Slot On;
        internal Vector3 Offset;
        internal float Size, Count;
        internal double? Lasts;
        internal double Began;
        internal readonly float[] Numbers = new float[8];
        /// <summary>When the code ended it, and whether at once.</summary>
        internal (double At, bool AtOnce)? Ended;
    }

    private sealed class Screen : INightScreen
    {
        internal double Now;
        internal bool Draws = true;
        /// <summary>How often it was asked where something of hers is drawn.</summary>
        internal int Asked;
        internal readonly List<Effect> All = [];
        private readonly List<Effect> _by = [];

        public (WorldPosition At, Quaternion Turn)? Drawn(EntityId body, Slot slot)
        {
            Asked++;
            return Draws ? (new WorldPosition((int)slot % 5, 40 + (int)slot % 3, (int)slot % 7), Quaternion.Identity) : null;
        }

        public VfxHandle Begin(string look, EntityId body, Slot on, Vector3 offset, float size, float count, ReadOnlySpan<float> numbers, double? lasts)
        {
            Assert.Equal(Hers, body);
            Assert.True(Draws, $"the game takes no {look} on a body it doesn't have");
            Effect one = new() { Look = look, On = on, Offset = offset, Size = size, Count = count, Lasts = lasts, Began = Now };
            numbers.CopyTo(one.Numbers);
            All.Add(one);
            _by.Add(one);
            return new VfxHandle((uint)_by.Count);
        }

        public void Tell(VfxHandle look, ReadOnlySpan<float> numbers)
        {
            var one = _by[(int)look.Value - 1];
            for (var i = 0; i < numbers.Length; i++)
                if (!float.IsNaN(numbers[i])) one.Numbers[i] = numbers[i];
        }

        public void End(VfxHandle look, bool atOnce)
        {
            var one = _by[(int)look.Value - 1];
            Assert.Null(one.Ended);
            one.Ended = (Now, atOnce);
        }

        internal Effect[] Of(string look) => [.. All.Where(e => e.Look == look)];
    }

    private readonly Screen _screen = new();
    private readonly NightShow _show;
    private DragonNightWord? _said;
    private double _saysIn, _saidAt;

    public NightShowTests() => _show = new(_screen, new Random(7));

    private static DragonNightWord Says(NightSeen what, float size = 1, Vector3 way = default, float moon = -1) => new(Hers, what, size, way, moon);

    /// <summary>The server says this now, and again every second, as it does.</summary>
    private void Hears(NightSeen what, float size = 1, Vector3 way = default, float moon = -1)
    {
        _said = Says(what, size, way, moon);
        _show.Hear(_said);
        (_saysIn, _saidAt) = (1, _screen.Now);
        // The words that are said only once.
        _said = _said with { What = what & ~(NightSeen.Boosts | NightSeen.First) };
    }

    private void Run(double seconds)
    {
        for (var steps = (int)Math.Round(seconds / Step); steps > 0; steps--)
        {
            _screen.Now += Step;
            if (_said is not null && (_saysIn -= Step) <= 0)
            {
                _saysIn = 1;
                // The moon is as old by then as the server has it.
                _show.Hear(_said.Moon < 0 ? _said : _said with { Moon = _said.Moon + (float)(_screen.Now - _saidAt) });
            }
            _show.Step(_screen.Now);
        }
    }

    private void Fire(DragonPhase phase, double held) => _show.Hear(new DragonChargeWord(Hers, phase, (float)held));

    private void Charges(double seconds)
    {
        for (var held = 0.0; held < seconds - 1e-9; held += 1)
        {
            Fire(DragonPhase.Sign, held);
            Run(Math.Min(1, seconds - held));
        }
    }

    // ---------------------------------------------------------------------------------------------------- her fire

    [Fact]
    public void EightFiguresLightUpWhileHerFireGathersAndGoDarkAndComeBackAfterTheJet()
    {
        Hears(NightSeen.Worn, size: 1.2f);
        Run(Step);
        Fire(DragonPhase.Sign, 0);
        Run(Step);
        var figures = _screen.Of(NightStars.Figure);
        Assert.Equal(NightStars.Figures.Select(f => f.On), figures.Select(e => e.On));
        Assert.All(figures, e => Assert.Equal((1.2f, 1f, (double?)null), (e.Size, e.Count, e.Lasts)));
        for (var i = 0; i < 8; i++) Assert.InRange(figures[i].Numbers[0], 32 * i, 32 * i + 0.2f);
        Charges(1.6);
        for (var i = 0; i < 8; i++) Assert.InRange(figures[i].Numbers[0], 32 * i + 2 - 0.1f, 32 * i + 2.1f);
        Assert.All(figures, e => Assert.Equal(0, e.Numbers[7]));
        Fire(DragonPhase.Now, 1.6);
        Run(1);
        Assert.All(figures, e => Assert.InRange(e.Numbers[7], 0.9f, 1.05f));
        Run(NightStars.Dark - 1 - 0.1);
        Assert.All(figures, e => Assert.Null(e.Ended));
        Run(0.2);
        Assert.All(figures, e => Assert.True(e.Ended is { AtOnce: true }));
        Assert.Equal(8, _screen.Of(NightStars.Figure).Length);
    }

    [Fact]
    public void BrokenOffTheyGoOutInHalfASecond()
    {
        Hears(NightSeen.Worn);
        Charges(1);
        Fire(DragonPhase.Over, 1);
        Run(0.3);
        var figures = _screen.Of(NightStars.Figure);
        Assert.All(figures, e => Assert.True(e.Numbers[7] < 0 && e.Ended is null));
        Run(0.4);
        Assert.All(figures, e => Assert.True(e.Ended is { AtOnce: true }));
    }

    [Fact]
    public void ANewChargeWhileTheOldIsStillComingBackBeginsAnew()
    {
        Hears(NightSeen.Worn);
        Charges(1.6);
        Fire(DragonPhase.Now, 1.6);
        Run(1);
        var old = _screen.Of(NightStars.Figure);
        Fire(DragonPhase.Sign, 0);
        Run(Step);
        Assert.All(old, e => Assert.True(e.Ended is { AtOnce: true }));
        var now = _screen.Of(NightStars.Figure)[8..];
        Assert.Equal(8, now.Length);
        Assert.All(now, e => Assert.True(e.Ended is null && e.Numbers[7] == 0));
    }

    [Fact]
    public void WithoutItOrTakenOffInTheMiddleThereAreNoFigures()
    {
        Charges(1);
        Assert.Empty(_screen.All);
        Fire(DragonPhase.Over, 1);
        Run(1);
        Hears(NightSeen.Worn);
        Charges(1);
        Assert.Equal(8, _screen.Of(NightStars.Figure).Length);
        Hears(NightSeen.Nothing);
        _said = null;
        Run(Step);
        Assert.All(_screen.All, e => Assert.True(e.Ended is { AtOnce: true }));
        Charges(1);
        Assert.Equal(8, _screen.Of(NightStars.Figure).Length);
    }

    [Fact]
    public void WhenTheServerSaysNothingMoreEverythingGoesOutAtOnce()
    {
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Ridden, moon: 0);
        Charges(1);
        Assert.NotEmpty(_screen.All);
        _said = null;
        var silent = _screen.Now;
        Run(NightShow.Silence + 0.5);
        Assert.All(_screen.All.Where(e => e.Look is NightStars.Figure or NightStars.Moon), e => Assert.True(e.Ended is { AtOnce: true }));
        Assert.All(_screen.All.Where(e => e.Ended is not null), e => Assert.True(e.Ended!.Value.At <= silent + NightShow.Silence + 2 * Step));
        Assert.False(_show.Any);
    }

    // ---------------------------------------------------------------------------------------------------- the boost, the missing star, the glints

    [Fact]
    public void ABoostShootsAStarAlongBothWings()
    {
        Hears(NightSeen.Worn | NightSeen.Ridden | NightSeen.Boosts);
        Run(Step);
        var shoots = _screen.Of(NightStars.Shoots);
        Assert.Equal(NightStars.Ways.Select(w => w.On), shoots.Select(e => e.On));
        for (var i = 0; i < 2; i++) Assert.Equal((NightStars.Ways[i].First(0), 0f, NightShow.ShootsFor), (shoots[i].Numbers[0], shoots[i].Numbers[7], shoots[i].Lasts!.Value));
        Run(3);
        Assert.Equal(2, _screen.Of(NightStars.Shoots).Length);                  // once, though the server goes on saying the rest
    }

    [Fact]
    public void TheFirstNightIsShownOnce()
    {
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Ridden | NightSeen.First);
        Run(3);
        var one = Assert.Single(_screen.Of(NightStars.Missing));
        Assert.Equal((NightStars.Unfinished.On, NightStars.Unfinished.First(0), NightShow.MissingFor), (one.On, one.Numbers[0], one.Lasts!.Value));
    }

    [Fact]
    public void WhatHappensWhileSheIsNotDrawnYetWaitsAMoment()
    {
        _screen.Draws = false;
        Hears(NightSeen.Worn | NightSeen.Boosts);
        Run(0.5);
        Assert.Empty(_screen.All);
        _screen.Draws = true;
        Run(Step);
        Assert.Equal(2, _screen.Of(NightStars.Shoots).Length);
        _screen.Draws = false;
        Hears(NightSeen.Worn | NightSeen.Boosts);
        Run(2);
        _screen.Draws = true;
        Run(1);
        Assert.Equal(2, _screen.Of(NightStars.Shoots).Length);                  // too late by now
    }

    [Theory]
    [InlineData((int)NightSeen.Night, true)]
    [InlineData((int)NightSeen.Still, true)]
    [InlineData((int)(NightSeen.Night | NightSeen.Still), true)]
    [InlineData((int)NightSeen.Nothing, false)]
    public void StarsTwinkleByNightAndByDayWhileSheStands(int how, bool twinkle)
    {
        Hears(NightSeen.Worn | (NightSeen)how);
        Run(20);
        var glints = _screen.Of(NightStars.Glint);
        if (!twinkle)
        {
            Assert.Empty(glints);
            return;
        }
        Assert.InRange(glints.Length, 20 / NightStars.GlintMost - 3, 20 / NightStars.GlintLeast + 1);
        Assert.All(glints, e => Assert.Equal(NightShow.GlintFor, e.Lasts!.Value));
        Assert.All(glints, e => Assert.Contains(NightStars.Figures, f => f.On == e.On && f.Bright.Any(star => f.First(star) == e.Numbers[0])));
    }

    [Fact]
    public void NoneTwinkleWhileHerFiguresAreLitAndHalfAsManyWhereTheServerShowsLess()
    {
        Hears(NightSeen.Worn | NightSeen.Night);
        Run(20);
        var full = _screen.Of(NightStars.Glint).Length;
        _screen.All.Clear();
        Charges(3);
        Assert.Empty(_screen.Of(NightStars.Glint));
        Fire(DragonPhase.Over, 3);
        Run(1);
        _screen.All.Clear();
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Less);
        Run(20);
        Assert.InRange(_screen.Of(NightStars.Glint).Length, full / 2 - 6, full / 2 + 6);
    }

    // ---------------------------------------------------------------------------------------------------- the dive and the moon

    [Fact]
    public void ALongDiveLeavesStarsAtHerTipsAndTailAndTheFasterTheThicker()
    {
        var way = new Vector3(0, -48, 36);                                       // 60 m/s
        Hears(NightSeen.Worn | NightSeen.Shuts, size: 1.3f, way: way);
        Run(0.2);
        var wake = _screen.Of(NightStars.Wake);
        Assert.Equal(NightStars.WakeAt.Select(w => (w.On, w.At * 1.3f)), wake.Select(e => (e.On, e.Offset)));
        Assert.All(wake, e => Assert.Equal((NightStars.Thick(60), way.X, way.Y, way.Z, 1f, (double?)null), (e.Numbers[0], e.Numbers[1], e.Numbers[2], e.Numbers[3], e.Count, e.Lasts)));
        Hears(NightSeen.Worn | NightSeen.Shuts, size: 1.3f, way: new(0, 0, 30));
        Run(Step);
        Assert.All(wake, e => Assert.Equal((0f, 30f, (object?)null), (e.Numbers[0], e.Numbers[3], (object?)e.Ended)));     // slower: no new ones, those in the air stay
        Hears(NightSeen.Worn, size: 1.3f);
        Run(Step);
        Assert.All(wake, e => Assert.True(e.Ended is { AtOnce: false }));
        Assert.Equal(3, _screen.Of(NightStars.Wake).Length);
    }

    [Fact]
    public void ASlowDiveLeavesNoneAndLessIsHalf()
    {
        Hears(NightSeen.Worn | NightSeen.Shuts, way: new(0, -30, 20));
        Run(1);
        Assert.Empty(_screen.All);
        Hears(NightSeen.Worn | NightSeen.Shuts | NightSeen.Less, way: new(0, -48, 36));
        Run(Step);
        Assert.All(_screen.Of(NightStars.Wake), e => Assert.Equal(0.5f, e.Count));
    }

    [Fact]
    public void TheMoonRisesWithNightfallAndSetsWhenSheIsGotOff()
    {
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Ridden, moon: 0);
        Run(10);
        var moon = Assert.Single(_screen.Of(NightStars.Moon));
        Assert.Equal((NightStars.Seat, Vector3.Zero), (moon.On, moon.Offset));
        Assert.InRange(moon.Lasts!.Value, NightShow.MoonLasts - 0.1, NightShow.MoonLasts);
        Assert.InRange(moon.Numbers[0], 9.9f, 10.1f);
        Hears(NightSeen.Worn | NightSeen.Night);                                 // got off
        Run(Step);
        Assert.True(moon.Ended is { AtOnce: true });
    }

    [Fact]
    public void WhoComesWhileItStandsSeesWhatIsLeftOfIt()
    {
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Ridden, moon: 40);
        Run(Step);
        var moon = Assert.Single(_screen.Of(NightStars.Moon));
        Assert.InRange(moon.Numbers[0], 40f, 40.1f);
        Assert.InRange(moon.Lasts!.Value, NightShow.MoonLasts - 40.1, NightShow.MoonLasts - 40);
    }

    // ---------------------------------------------------------------------------------------------------- out of sight, and another size

    private Effect[] Lasting => [.. _screen.All.Where(e => e.Look is NightStars.Figure or NightStars.Wake or NightStars.Moon)];

    /// <summary>The game ends what hangs on a body that goes out of its sight, and nothing says so.</summary>
    [Fact]
    public void WhatStillGoesOnBeginsAnewWhenSheComesBackIntoSight()
    {
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Ridden | NightSeen.Shuts, way: new(0, -48, 36), moon: 0);
        Charges(1);
        var old = Lasting;
        Assert.Equal(8 + 3 + 1, old.Length);
        // Drawn anew in between: that isn't gone.
        _screen.Draws = false;
        Run(NightShow.Lost / 2);
        _screen.Draws = true;
        Run(Step);
        Assert.Equal(old, Lasting);
        Assert.All(old, e => Assert.Null(e.Ended));
        _screen.Draws = false;
        for (var held = 1; held < 4; held++)
        {
            Fire(DragonPhase.Sign, held);
            Run(1);
        }
        Assert.Equal(old, Lasting);
        _screen.Draws = true;
        Run(2 * Step);
        Assert.All(old, e => Assert.True(e.Ended is { AtOnce: true }));
        var now = Lasting[old.Length..];
        Assert.Equal(old.Select(e => (e.Look, e.On)).Order(), now.Select(e => (e.Look, e.On)).Order());
        Assert.All(now, e => Assert.Null(e.Ended));
        Assert.All(now.Where(e => e.Look == NightStars.Figure), e => Assert.True(e.Numbers[0] % 32 >= 2));                // as far as her fire is by now
        Assert.InRange(now.Single(e => e.Look == NightStars.Moon).Lasts!.Value, NightShow.MoonLasts - 5, NightShow.MoonLasts - 4);
    }

    [Fact]
    public void NothingBeginsOnHerBeforeThisScreenHasHer()
    {
        _screen.Draws = false;
        Hears(NightSeen.Worn | NightSeen.Night | NightSeen.Ridden | NightSeen.Shuts, way: new(0, -48, 36), moon: 5);
        Charges(3);
        Assert.Empty(_screen.All);
        _screen.Draws = true;
        Run(Step);
        Assert.Equal(8 + 3 + 1, Lasting.Length);
    }

    [Fact]
    public void WhenHerSizeChangesTheyBeginAnewInTheNewOne()
    {
        Hears(NightSeen.Worn);
        Charges(1);
        var old = Lasting;
        Hears(NightSeen.Worn, size: 1.3f);
        Run(Step);
        Assert.All(old, e => Assert.True(e.Ended is { AtOnce: true }));
        Assert.Equal(8, Lasting.Length - old.Length);
        Assert.All(Lasting[old.Length..], e => Assert.Equal((1.3f, true), (e.Size, e.Ended is null)));
    }

    [Fact]
    public void ByDayInTheAirNothingIsAskedAsLongAsNothingPlays()
    {
        Hears(NightSeen.Worn | NightSeen.Ridden);
        Run(10);
        Assert.Equal((0, 0), (_screen.Asked, _screen.All.Count));
    }

    [Fact]
    public void ItsWordTravels()
    {
        var word = Says(NightSeen.Worn | NightSeen.Shuts | NightSeen.First, 1.25f, new(1, -50, 3), 12.5f);
        var writer = new NetWriter();
        word.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        Assert.Equal(word, DragonNightWord.Decode(ref reader));
        Assert.True(word.Sound);
        Assert.False((word with { Way = new(float.NaN, 0, 0) }).Sound);
        Assert.False((word with { Body = EntityId.None }).Sound);
    }
}
