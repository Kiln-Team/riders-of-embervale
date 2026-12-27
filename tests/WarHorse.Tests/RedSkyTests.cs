// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The sky of the last act on one player's screen (<see cref="RedSky"/>): how it comes and goes, that nothing of it stays, and what is made up for that screen alone.</summary>
public sealed class RedSkyTests
{
    private const double Step = 1 / 60.0;
    private static readonly EntityId She = new(500), Other = new(501);
    private static readonly WorldPosition Middle = new(1000, 100, 2000);
    private static readonly Vector3 Slant = new(0, 0, 1);

    private sealed class Held
    {
        internal string Look = "";
        internal WorldPosition At;
        internal SkyTold Told;
        internal float Bright, Count;
        internal bool Ended;
    }

    private sealed class Heard
    {
        internal DragonCue Cue = null!;
        internal WorldPosition? At;
        internal float Loud;
        internal double Began;
        internal bool Ended;
    }

    private sealed class Dimmed
    {
        internal ScreenEffect Look = new();
        internal float Strength;
        internal double Began;
        internal bool Ended;
    }

    private sealed class Screen : ISkyScreen
    {
        internal double Now;
        internal (WorldPosition At, Vector3 Ahead)? Sees = (Middle with { X = Middle.X + 20, Y = Middle.Y + 2 }, -Vector3.UnitX);
        internal WorldPosition? Hers = Middle;
        internal float Light = 1;
        internal readonly List<Held> Looks = [];
        internal readonly List<Dimmed> Dark = [];
        internal readonly List<Heard> Sounded = [];
        internal readonly List<(string Look, WorldPosition From, RockFlight Flight, double At)> Far = [];
        internal readonly List<(string Look, WorldPosition At)> Single = [];
        internal readonly List<uint> CalledOff = [];
        /// <summary>The game has no room for anything more; and how often it was asked.</summary>
        internal bool Full;
        internal int Asked;

        public (WorldPosition At, Vector3 Ahead)? Eye() => Sees;
        public WorldPosition? Body(EntityId body) => body == She ? Hers : null;
        public float Daylight() => Light;
        public bool Flashes { get; set; } = true;

        public VfxHandle Hangs(string look, WorldPosition at, in SkyTold told, float bright, float count)
        {
            Asked++;
            if (Full) return VfxHandle.None;
            Looks.Add(new() { Look = look, At = at, Told = told, Bright = bright, Count = count });
            return new((uint)Looks.Count);
        }

        public void Tell(VfxHandle look, WorldPosition at, in SkyTold told, float bright)
        {
            var one = Looks[(int)look.Value - 1];
            Assert.False(one.Ended);
            (one.At, one.Told, one.Bright) = (at, told, bright);
        }

        public void End(VfxHandle look)
        {
            Assert.False(Looks[(int)look.Value - 1].Ended);
            Looks[(int)look.Value - 1].Ended = true;
        }

        public VfxHandle Throws(string look, WorldPosition from, in RockFlight flight, double lasts)
        {
            Far.Add((look, from, flight, Now));
            return new((uint)Far.Count);
        }
        public void CallsOff(VfxHandle look, in RockFlight flight)
        {
            Assert.Equal(Far[(int)look.Value - 1].Flight, flight);
            CalledOff.Add(look.Value);
        }
        public void Once(string look, WorldPosition at) => Single.Add((look, at));

        public ScreenHandle Dims(ScreenEffect look)
        {
            Assert.Empty(look.Problems());
            Asked++;
            if (Full) return ScreenHandle.None;
            Dark.Add(new() { Look = look, Strength = look.Strength ?? 1, Began = Now });
            return new((uint)Dark.Count);
        }

        public void Dims(ScreenHandle look, float strength) => Dark[(int)look.Value - 1].Strength = strength;
        public void Clears(ScreenHandle look, bool atOnce) => Dark[(int)look.Value - 1].Ended = true;

        public SoundHandle Sounds(DragonCue cue, WorldPosition? at, float loud)
        {
            Assert.InRange(loud, 0, 1);
            Asked++;
            if (Full) return SoundHandle.None;
            Sounded.Add(new() { Cue = cue, At = at, Loud = loud, Began = Now });
            return new((uint)Sounded.Count);
        }

        public void Sounds(SoundHandle sound, WorldPosition? at, float loud) => (Sounded[(int)sound.Value - 1].At, Sounded[(int)sound.Value - 1].Loud) = (at, loud);
        public void Silences(SoundHandle sound, double fades) => Sounded[(int)sound.Value - 1].Ended = true;

        internal Held? Now_(string look) => Looks.SingleOrDefault(l => l.Look == look && !l.Ended);
        internal Dimmed? Dark_ => Dark.SingleOrDefault(d => !d.Ended);
        /// <summary>Nothing is held any more.</summary>
        internal bool Clear => Looks.All(l => l.Ended) && Dark.All(d => d.Ended) && Sounded.Where(s => s.Cue == DragonKinds.SkyHums || s.Cue == DragonKinds.MeteorRoars).All(s => s.Ended);
    }

    private readonly Screen _screen = new();
    private readonly RedSky _sky;
    private DragonFeltWord? _again;
    private double _againIn;

    public RedSkyTests() => _sky = new(_screen, new Random(5));

    private static DragonFeltWord Says(DragonPhase phase, float hard, double seconds, EntityId? of = null) =>
        new(DragonDoes.RedSky, phase, of ?? She, Middle, Slant, hard) { Seconds = (float)seconds, Reach = HuntFinale.SkyReach, Far = 1 };

    /// <summary>As the server says it: once with its seconds, and then every second with none.</summary>
    private void Turns(float hard, double seconds)
    {
        _sky.Hear(Says(DragonPhase.Sign, hard, seconds));
        (_again, _againIn) = (Says(DragonPhase.Sign, hard, 0), HuntFinale.SkyAgain);
    }

    private void Clears()
    {
        _sky.Hear(Says(DragonPhase.Over, 1, HuntFinale.SkyOut));
        _again = null;
    }

    private void Run(double seconds, Action? each = null)
    {
        for (var steps = (int)Math.Round(seconds / Step); steps > 0; steps--)
        {
            _screen.Now += Step;
            if (_again is not null && (_againIn -= Step) <= 0)
            {
                _againIn = HuntFinale.SkyAgain;
                _sky.Hear(_again);
            }
            if (_sky.Any) _sky.Step(_screen.Now);
            each?.Invoke();
        }
    }

    [Fact]
    public void NeitherAnEchoNorAnotherDragonCanChangeTheLightAboveHer()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(10.5);
        var charge = new DragonFeltWord(DragonDoes.Charges, DragonPhase.Now, She, Middle, Slant, 1) { Seconds = 5 };
        _sky.Hear(charge);
        Run(0.1);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Above);
        _sky.Hear(charge with { Body = Other, Seconds = 20 });
        Run(0.1);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Above);
        _sky.Hear(charge with { Phase = DragonPhase.Sign, Seconds = 20 });
        Run(0.1);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Above);
    }

    /// <summary>Ten seconds, evenly and without a stop.</summary>
    [Fact]
    public void ItGrowsInTenSecondsAndIsGoneEightAfterTheEnd()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        var (before, at) = (0f, 0.0);
        Run(HuntFinale.SkyIn, () =>
        {
            at += Step;
            Assert.InRange(_sky.Red - before, 0, 1.02 * Step / HuntFinale.SkyIn);
            Assert.InRange(_sky.Red, at / HuntFinale.SkyIn - 0.01, at / HuntFinale.SkyIn + 0.01);
            before = _sky.Red;
        });
        Run(3);
        Assert.Equal(1, _sky.Red);
        // She has not struck yet, so none falls.
        Assert.Empty(_screen.Far);
        Turns(1, 0);
        // Said again and again it stays as it is.
        Run(4);
        Assert.Equal(1, _sky.Red);
        Assert.NotEmpty(_screen.Far);
        Clears();
        Run(HuntFinale.SkyOut / 2);
        Assert.InRange(_sky.Red, 0.45f, 0.55f);
        Assert.False(_screen.Clear);
        Run(HuntFinale.SkyOut / 2 + 0.1);
        Assert.True(_screen.Clear);
        Run(2);
        Assert.False(_sky.Any);
    }

    /// <summary>Somebody shot her down before she could climb: then the first of them falls less than three seconds after she is down, and by then all of the sky is there.</summary>
    [Fact]
    public void WhenSheIsDownEarlyTheRestOfItComesFaster()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(3);
        Assert.InRange(_sky.Red, 0.28f, 0.32f);
        Turns(1, 0);
        var before = _sky.Red;
        Run(HuntFinale.First, () =>
        {
            Assert.InRange(_sky.Red - before, 0, 1.02 * Step / RedSky.ForLate);
            before = _sky.Red;
        });
        Assert.InRange(_sky.Red, 0.97f, 1);
    }

    /// <summary>What it does to the land comes with it, and nobody can say when that began: a tenth of the time in there is next to nothing of it.</summary>
    [Fact]
    public void ItsLightRisesWithIt()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(HuntFinale.SkyIn / 10);
        Assert.InRange(_screen.Now_(DragonKinds.RedEdge)!.Bright, 0, 0.01f * RedSky.Bright(1));
        Assert.InRange(_screen.Dark_!.Strength, 0, 0.04f);
        var (light, dark) = (_screen.Now_(DragonKinds.RedEdge)!.Bright, _screen.Dark_!.Strength);
        Run(HuntFinale.SkyIn * 0.9 + 0.1, () =>
        {
            var (l, d) = (_screen.Now_(DragonKinds.RedEdge)!.Bright, _screen.Dark_!.Strength);
            Assert.True(l >= light && d >= dark && l - light < 0.01f * RedSky.Bright(1) && d - dark < 0.01f);
            (light, dark) = (l, d);
        });
        Assert.Equal((RedSky.Bright(1), 1), (light, dark));
    }

    private float Open => _screen.Now_(DragonKinds.RedSky)?.Told.Red ?? 0;

    /// <summary>The sky answers her: nearly closed when she opens her mouth, most of it open when her roar is over, and then it goes on to the end. What it does to the land isn't hurried by that.</summary>
    [Fact]
    public void ItBreaksOpenWithHerRoar()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(RedSky.OpensAt);
        Assert.InRange(Open, 0, 0.02f);
        var before = Open;
        void Grows()
        {
            Assert.InRange(Open - before, 0, 1.02 * Step * RedSky.OpensMost);
            before = Open;
        }
        Run(RedSky.OpenAt - RedSky.OpensAt, Grows);
        Assert.InRange(Open, RedSky.OpensBy - 0.03, RedSky.OpensBy + 0.01);
        Assert.InRange(_screen.Dark_!.Strength, 0, 0.12f);
        Run(HuntFinale.SkyIn - RedSky.OpenAt + 0.1, Grows);
        Assert.Equal(1, Open);
    }

    /// <summary>It closes evenly and is never seen to jump, also when it is told to come again on its way out.</summary>
    [Fact]
    public void ItClosesAsEvenlyAsTheRedGoes()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(4);
        var (open, red, before) = (Open, _sky.Red, Open);
        Clears();
        Run(HuntFinale.SkyOut / 2, () =>
        {
            Assert.InRange(before - Open, -0.0001, 1.02 * Step / HuntFinale.SkyOut);
            before = Open;
        });
        Assert.InRange(Open / open - _sky.Red / red, -0.01, 0.01);
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(HuntFinale.SkyIn, () =>
        {
            Assert.InRange(Open - before, -0.0001, 1.02 * Step / HuntFinale.SkyIn);
            before = Open;
        });
        Assert.Equal(1, Open);
    }

    /// <summary>For somebody who only now gets there it doesn't tear open: they never heard the roar.</summary>
    [Fact]
    public void ForWhoeverComesLateItOpensEvenly()
    {
        Turns(1, 0);
        var before = 0f;
        Run(RedSky.ForLate + 0.1, () =>
        {
            Assert.InRange(Open - before, 0, 1.02 * Step / RedSky.ForLate);
            before = Open;
        });
        Assert.Equal(1, Open);
    }

    /// <summary>Whoever gets there in the middle of it, with no word of its beginning.</summary>
    [Fact]
    public void ForWhoeverComesLateItIsThereInFour()
    {
        Turns(1, 0);
        Run(RedSky.ForLate / 2);
        Assert.InRange(_sky.Red, 0.45f, 0.55f);
        Run(RedSky.ForLate / 2 + 0.1);
        Assert.Equal(1, _sky.Red);
    }

    [Fact]
    public void WithoutAWordItGoesByItself()
    {
        Turns(1, 0);
        Run(5);
        Assert.Equal(1, _sky.Red);
        _again = null;
        Run(HuntFinale.SkyForgets - 1.1);
        Assert.Equal(1, _sky.Red);
        Run(1.2 + RedSky.Forgotten);
        Assert.True(_screen.Clear);
        Assert.False(_sky.Any);
    }

    [Fact]
    public void ItIsRedOnlyNearTheFightAndGoneForWhoeverTravels()
    {
        Turns(1, 0);
        Run(5);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Red, 3);
        _screen.Sees = (Middle with { X = Middle.X + 170, Y = Middle.Y + 90 }, Vector3.UnitZ);
        Run(0.1);
        Assert.InRange(_screen.Now_(DragonKinds.RedSky)!.Told.Red, 0.2f, 0.8f);
        _screen.Sees = (Middle with { X = Middle.X + 201 }, Vector3.UnitZ);
        Run(0.1);
        Assert.True(_screen.Clear);
        // Back again it comes up, not all at once.
        _screen.Sees = (Middle, Vector3.UnitZ);
        Run(0.1);
        Assert.InRange(_screen.Now_(DragonKinds.RedSky)!.Told.Red, 0, 0.1f);
        Run(RedSky.ForLate);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Red, 3);
        // Nothing to look from: a screen that loads.
        _screen.Sees = null;
        Run(0.1);
        Assert.True(_screen.Clear);
    }

    /// <summary>The effect goes by itself a second and a half after its seconds stand still; so what was held before a hitch is let go of and begun anew. Nobody sees that: it is as red as before, and its lights and its hum go on.</summary>
    [Fact]
    public void AfterAHitchItIsAsRedAsBefore()
    {
        Turns(1, 0);
        Run(5);
        var (before, dark, seconds) = (_screen.Now_(DragonKinds.RedSky)!, _screen.Dark_!, _screen.Now_(DragonKinds.RedSky)!.Told.Seconds);
        var held = _screen.Looks.Where(l => l.Look is DragonKinds.RedLight or DragonKinds.RedEdge).ToArray();
        _screen.Now += 1.5;
        Run(Step);
        Assert.True(before.Ended && dark.Ended);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Red);
        Assert.Equal(1, _screen.Dark_!.Strength);
        Assert.True(_screen.Now_(DragonKinds.RedSky)!.Told.Seconds > seconds);
        Assert.All(held, l => Assert.False(l.Ended));
        Assert.False(Assert.Single(_screen.Sounded, s => s.Cue == DragonKinds.SkyHums).Ended);
        Clears();
        Run(HuntFinale.SkyOut + 0.1);
        Assert.True(_screen.Clear);
    }

    [Fact]
    public void AfterALongerPauseItIsBegunAnew()
    {
        Turns(1, 0);
        Run(5);
        var before = _screen.Now_(DragonKinds.RedSky);
        _screen.Now += RedSky.ForLate + 1;
        Run(Step);
        Assert.True(before!.Ended);
        Assert.InRange(_screen.Now_(DragonKinds.RedSky)?.Told.Red ?? 0, 0, 0.1f);
        Run(RedSky.ForLate);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Red, 3);
        Assert.Equal(1, _screen.Looks.Count(l => l.Look == DragonKinds.RedSky && !l.Ended));
    }

    /// <summary>A world can end at any time, and then nobody here is asked any more: the game takes the colours off the picture by itself.</summary>
    [Fact]
    public void WhatLiesOverThePictureEndsByItselfAndHasNoGap()
    {
        Turns(1, 0);
        Run(5);
        Run(12, () =>
        {
            var dark = _screen.Dark_;
            Assert.NotNull(dark);
            Assert.InRange(_screen.Now - dark.Began, 0, RedSky.DimsFor - 0.5);
        });
        Assert.All(_screen.Dark, d => Assert.Equal((RedSky.DimsFor, 0f), (d.Look.Seconds!.Value, d.Look.FadeIn!.Value)));
        Assert.InRange(_screen.Dark.Count, 8, 10);
        Assert.Equal(1, _screen.Dark_!.Strength);
    }

    [Theory, InlineData(0), InlineData(0.55f), InlineData(1)]
    public void ThePicturesColoursAreOnesKilnTakes(float day)
    {
        var look = RedSky.Dusk(day);
        Assert.Empty(look.Problems());
        Assert.InRange(look.Gamma!.Value, 0.3f, 1);
        Assert.InRange(RedSky.Bright(day), 0.7f, 2.9f);
    }

    [Fact]
    public void ItsLightsStandBeforeHerBehindHerAndBehindTheCamera()
    {
        Turns(1, 0);
        Run(5);
        var (eye, _) = _screen.Sees!.Value;
        var fronts = _screen.Looks.Where(l => l.Look == DragonKinds.RedLight && !l.Ended).ToArray();
        Assert.Equal(2, fronts.Length);
        var (hers, theirs) = (fronts.MinBy(l => l.At.DistanceTo(Middle))!, fronts.MaxBy(l => l.At.DistanceTo(Middle))!);
        Assert.True(hers.At.DistanceTo(eye) < Middle.DistanceTo(eye) && hers.At.Y > Middle.Y + 8);
        Assert.True(theirs.At.DistanceTo(Middle) > eye.DistanceTo(Middle) && theirs.At.Y > eye.Y);
        Assert.True(_screen.Now_(DragonKinds.RedEdge)!.At.X < Middle.X);
        Assert.Equal(RedSky.Bright(1), hers.Bright, 3);
        // She is out of this game's sight: there is nothing to shine on.
        _screen.Hers = null;
        Run(0.1);
        Assert.Equal(1, _screen.Looks.Count(l => l.Look == DragonKinds.RedLight && !l.Ended));
        Assert.Null(_screen.Now_(DragonKinds.RedEdge));
        // And by night there is less against them.
        _screen.Light = 0;
        Run(0.1);
        Assert.InRange(_screen.Now_(DragonKinds.RedLight)!.Bright, 0.8f, 1.61f * RedSky.Bright(0));
        Assert.True(RedSky.Bright(0) < RedSky.Bright(1));
    }

    [Fact]
    public void FlashesAreOnlyForWhoeverWantsThem()
    {
        Turns(1, 0);
        Run(3);
        Assert.Equal(1, _screen.Now_(DragonKinds.RedSky)!.Told.Flashes);
        _screen.Flashes = false;
        Run(0.1);
        Assert.Equal(0, _screen.Now_(DragonKinds.RedSky)!.Told.Flashes);
    }

    /// <summary>They are only there to be seen: far from the fight, out of the same part of the sky as the others, and one hears each of them later than one sees it.</summary>
    [Fact]
    public void FarOffTheyFallAlongTheHorizonAndTheThunderComesLater()
    {
        Turns(1, 0);
        Run(42);
        Assert.InRange(_screen.Far.Count, 25, 50);
        var eye = _screen.Sees!.Value.At;
        foreach (var (look, from, flight, _) in _screen.Far)
        {
            Assert.Equal(DragonKinds.MeteorFar, look);
            var way = flight.At(flight.Seconds);
            WorldPosition to = new(from.X + way.X, from.Y + way.Y, from.Z + way.Z);
            Assert.InRange(Math.Sqrt(Math.Pow(to.X - eye.X, 2) + Math.Pow(to.Z - eye.Z, 2)), RedSky.FarOff.From - 0.1, RedSky.FarOff.To + 0.1);
            Assert.True(Math.Sqrt(Math.Pow(to.X - Middle.X, 2) + Math.Pow(to.Z - Middle.Z, 2)) >= RedSky.FarFromFight - 0.1);
            Assert.True(from.Y > Middle.Y + 80 && flight.Leaves.Z > 0, "out of where the others come from");
        }
        var thunder = _screen.Sounded.Where(s => s.Cue == DragonKinds.Thunder).ToArray();
        Assert.InRange(_screen.Far.Count - thunder.Length, 0, 4);
        var first = _screen.Far[0];
        Assert.InRange(thunder[0].Began - first.At, first.Flight.Seconds + RedSky.FarOff.From / RedSky.Sound - 0.05, first.Flight.Seconds + RedSky.FarOff.To / RedSky.Sound + 0.05);
        // With the end of it no new one comes.
        var count = _screen.Far.Count;
        Clears();
        Run(10);
        Assert.Equal(count, _screen.Far.Count);
        Assert.False(_sky.Any);
    }

    /// <summary>Somebody leaves in the middle of it and comes back, or goes to another world: nobody stepped meanwhile. What was red then says nothing any more, and no old thunder comes all at once.</summary>
    [Fact]
    public void InTheNextWorldNothingOfItIsLeft()
    {
        Turns(1, 0);
        Run(12);
        _again = null;
        _sky.Hear(Says(DragonPhase.Sign, 1, 0));
        var (looks, sounds) = (_screen.Looks.Count, _screen.Sounded.Count);
        _screen.Now += 30;
        Run(10);
        Assert.Equal((looks, sounds), (_screen.Looks.Count, _screen.Sounded.Count));
        Assert.True(_screen.Clear);
        Assert.False(_sky.Any);
        // And another fight there begins as every one does.
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(HuntFinale.SkyIn / 2);
        Assert.InRange(_sky.Red, 0.48f, 0.52f);
    }

    /// <summary>With her end nothing falls any more, at once: those far off that are still up there burst, and one hears nothing of what they would have done.</summary>
    [Fact]
    public void WhenSheIsBeatenNothingFallsFarOffEither()
    {
        Turns(1, 0);
        Run(20);
        while (_screen.Far.Count(f => _screen.Now - f.At is > 0.3 and < 2) == 0) Run(Step);
        var up = _screen.Far.Select((f, i) => (f.At, f.From, f.Flight, Look: (uint)i + 1)).Where(f => _screen.Now + Step - f.At < f.Flight.Seconds).ToArray();
        // Of those that have struck by now the thunder still comes.
        var due = _screen.Far.Count(f => _screen.Now + Step - f.At >= f.Flight.Seconds) - _screen.Sounded.Count(s => s.Cue == DragonKinds.Thunder);
        var heard = _screen.Sounded.Count(s => s.Cue == DragonKinds.Thunder);
        Clears();
        Run(Step);
        Assert.Equal(up.Select(f => f.Look), _screen.CalledOff);
        Assert.Equal(up.Length, _screen.Single.Count(s => s.Look == DragonKinds.MeteorOut));
        foreach (var (at, from, flight, _) in up)
        {
            var there = flight.At((float)(_screen.Now - at));
            Assert.Contains(_screen.Single, s => s.At.DistanceTo(new(from.X + there.X, from.Y + there.Y, from.Z + there.Z)) < 0.1);
        }
        Run(6);
        Assert.Equal(heard + due, _screen.Sounded.Count(s => s.Cue == DragonKinds.Thunder));
    }

    /// <summary>The climb is broken off early on: no thunder of clouds that never came.</summary>
    [Fact]
    public void WithoutItsCloudsNoThunderComes()
    {
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        Run(2);
        Clears();
        Run(10);
        Assert.DoesNotContain(_screen.Sounded, s => s.Cue == DragonKinds.Thunder);
    }

    /// <summary>It is still going as it is announced again: again it takes its ten seconds, from where it is.</summary>
    [Fact]
    public void AnnouncedAgainWhileItGoesItComesAsSlowly()
    {
        Turns(1, 0);
        Run(5);
        Clears();
        Run(HuntFinale.SkyOut / 2);
        Turns(HuntFinale.SkyAtFirst, HuntFinale.SkyIn);
        var before = _sky.Red;
        Run(3, () =>
        {
            Assert.InRange(_sky.Red - before, 0, 1.02 * Step / HuntFinale.SkyIn);
            before = _sky.Red;
        });
        Assert.InRange(_sky.Red, 0.78f, 0.82f);
    }

    /// <summary>The game has room for so many effects, and each it refuses writes a line in its log: it isn't asked again in every picture. As soon as there is room all of it is there.</summary>
    [Fact]
    public void WhatTheGameHasNoRoomForIsTriedNowAndThen()
    {
        _screen.Full = true;
        Turns(1, 0);
        Run(5);
        // The sky, its air, three lights, the colours and the hum, each about twice a second and not sixty times.
        Assert.InRange(_screen.Asked, 7, 7 * 12);
        _screen.Full = false;
        Run(RedSky.TriesAgain + 0.1);
        Assert.Equal(5, _screen.Looks.Count(l => !l.Ended));
        Assert.NotNull(_screen.Dark_);
        Assert.Single(_screen.Sounded, s => s.Cue == DragonKinds.SkyHums && !s.Ended);
    }

    private static DragonFeltWord Meteor(DragonPhase phase, WorldPosition at, float seconds = 2.2f) =>
        new(DragonDoes.Meteor, phase, She, at, Vector3.Normalize(new(0, -1, 1)), 1) { Seconds = seconds, Reach = HuntFinale.Rim, Far = 170 };

    [Fact]
    public void OneHearsAMeteorComeAndStrike()
    {
        Turns(1, 0);
        Run(3);
        _sky.Hear(Meteor(DragonPhase.Sign, Middle));
        Run(Step);
        var roar = Assert.Single(_screen.Sounded, s => s.Cue == DragonKinds.MeteorRoars);
        Assert.InRange(roar.At!.Value.DistanceTo(Middle), 160, 171);
        var quiet = roar.Loud;
        Run(2.1);
        Assert.InRange(roar.At!.Value.DistanceTo(Middle), 0, 12);
        Assert.True(roar.Loud > 2 * quiet);
        _sky.Hear(Meteor(DragonPhase.Now, Middle, 4));
        Run(0.1);
        Assert.True(roar.Ended);
        Assert.Equal(Middle, Assert.Single(_screen.Sounded, s => s.Cue == DragonKinds.MeteorBlow).At);
        Assert.Empty(_screen.Single);
    }

    [Fact]
    public void SheIsBeatenWhileOneIsInTheAirAndItBurstsThere()
    {
        Turns(1, 0);
        Run(3);
        _sky.Hear(Meteor(DragonPhase.Sign, Middle));
        Run(1.1);
        _sky.Hear(Meteor(DragonPhase.Over, Middle));
        Clears();
        Run(0.1);
        // One of those far off may burst as well.
        var (look, at) = Assert.Single(_screen.Single, s => s.At.DistanceTo(Middle) < 100);
        Assert.Equal(DragonKinds.MeteorOut, look);
        Assert.InRange(at.Y - Middle.Y, 50, 70);
        Assert.Equal(at, Assert.Single(_screen.Sounded, s => s.Cue == DragonKinds.MeteorBlow).At);
        Assert.DoesNotContain(_screen.Sounded, s => s.Cue == DragonKinds.MeteorStones);
        Run(HuntFinale.SkyOut);
        Assert.True(_screen.Clear);
    }

    /// <summary>The word that one struck may be lost, or somebody leaves.</summary>
    [Fact]
    public void NoRoarStaysInTheAir()
    {
        _sky.Hear(Meteor(DragonPhase.Sign, Middle));
        Run(4);
        Assert.True(_screen.Clear);
        Assert.False(_sky.Any);
    }

    [Fact]
    public void OfTwoFightsTheNearerOnesSkyIsSeen()
    {
        Turns(1, 0);
        Run(5);
        var far = Says(DragonPhase.Sign, 0.6f, 5, Other) with { At = Middle with { X = Middle.X + 400 } };
        _sky.Hear(far);
        _sky.Hear(far with { Phase = DragonPhase.Over, Seconds = 8 });
        Run(2);
        Assert.Equal(1, _sky.Red);
    }

    [Fact]
    public void TheFirstWordOfTheNextWorldCanArriveBeforeItsFirstStep()
    {
        Turns(1, 0);
        Run(5);
        _again = null;
        _sky.Hear(Meteor(DragonPhase.Sign, Middle));
        _sky.Leaves();
        _sky.Hear(Says(DragonPhase.Sign, HuntFinale.SkyAtFirst, HuntFinale.SkyIn, Other));
        _sky.End(keepWords: true);
        Assert.True(_screen.Clear);
        Run(0.5);
        Assert.True(_sky.Red > 0);
        Assert.DoesNotContain(_screen.Sounded, s => s.Cue == DragonKinds.MeteorRoars);
    }

    [Fact]
    public void AnErrorOrTheModsEndTakesAllOfIt()
    {
        Turns(1, 0);
        _sky.Hear(Meteor(DragonPhase.Sign, Middle));
        Run(1);
        _again = null;
        _sky.End();
        Assert.True(_screen.Clear);
        Assert.False(_sky.Any);
    }

    [Theory, InlineData(12, 1), InlineData(0, 0), InlineData(21, 0), InlineData(6, 0.157), InlineData(18, 0.157), InlineData(16.8, 0.6)]
    public void HowLightItIsGoesByTheClock(double hours, double light) => Assert.InRange(RedSky.Daylight(hours, 6, 18), light - 0.06, light + 0.06);
}
