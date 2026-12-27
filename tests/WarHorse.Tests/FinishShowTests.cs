// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The scene on a player's own screen (<see cref="FinishShow"/>): one clock, the film for whoever does it and for nobody else, and their own view back in every case.</summary>
public sealed class FinishShowTests
{
    private static readonly EntityId She = new(7), Other = new(8);
    private static readonly WorldPosition Feet = new(1000, 60, 1000);

    private sealed class Mine : IDiveScreen
    {
        internal double Clock;
        internal bool Refuses, Barred, Offered, FailsAtEnd;
        internal readonly List<(double At, CameraOverride View)> Views = [];
        internal readonly List<double> Bared = [], Ended = [];
        public WorldPosition? Here() => Feet;
        public CinemaShots Shots { get; set; } = CinemaShots.All;
        public bool Flashes => true;
        public string? NeedsOwnView() => null;
        public int Presses => 0;
        public bool Films { get; private set; }
        public void Film(CameraOverride view)
        {
            Views.Add((Clock, view));
            Films = !Refuses;
        }
        public void FilmEnds()
        {
            Films = false;
            Ended.Add(Clock);
            if (FailsAtEnd) throw new InvalidOperationException("camera lost");
        }
        public void Bars(bool there)
        {
            Barred = there;
            if (there) Bared.Add(Clock);
        }
        public void OffersSkip(bool there) => Offered = there;
        public ScreenHandle Screen(ScreenEffect effect) => ScreenHandle.None;
        public void Stop(ScreenHandle effect, bool atOnce) { }
        public void Hear(string cue, double volume) { }
        public void Says(string line) { }
    }

    private sealed class Felt : IFeltScreen
    {
        /// <summary>Every look that was begun.</summary>
        internal readonly List<string> Looks = [];
        public (WorldPosition At, Vector3 Goes)? Flying(EntityId body, Slot slot) => Seen ? (Feet, Vector3.Zero) : null;
        public Quaternion? Turned(EntityId body, Slot slot) => Seen ? Quaternion.Identity : null;
        /// <summary>She is drawn, so that something can burn on her.</summary>
        internal bool Seen { get; init; }
        public VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines)
        {
            Looks.Add(look);
            return new((uint)Looks.Count);
        }
        public WorldPosition? Here() => Feet;
        public FlightFeel Wanted => FlightFeel.Full;
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = (Feet, Vector3.UnitZ);
            return default;
        }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) { }
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts)
        {
            Looks.Add(look);
            return VfxHandle.None;
        }
        public VfxHandle Wear(string look, EntityId body, Slot slot)
        {
            Looks.Add(look);
            return VfxHandle.None;
        }
        public void CallsOff(VfxHandle look) { }
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) { }
        public void Stops(VfxHandle look) { }
        public void Shake(double now, double metres, double hertz, double down) { }
        public void Knock(double now, Vector3 way, double metres, bool thrown) { }
    }

    /// <summary>One player's game with a server that says every half second how far it is. The clips begin at second 10, and the word of the prompt comes a second before.</summary>
    private sealed class Game
    {
        internal const double Zero = 10;
        internal readonly Mine Screen = new();
        internal readonly Felt Felt = new() { Seen = true };
        internal readonly FinishShow Show;
        internal readonly List<double> Skipped = [];
        internal Func<double, bool> Holds = static _ => false;
        internal bool Yours = true;
        /// <summary>The server's last word before the end, how long each is on its way, and when it says that it is over.</summary>
        internal double Silent = double.PositiveInfinity, Over = Zero + FinishTimes.Ends;
        /// <summary>And from then on its words come again.</summary>
        internal double Again = double.PositiveInfinity;
        internal Func<double, double> Late = static _ => 0.05;
        internal double Pictures = 60;
        private readonly List<(double At, FinishView View)> _comes = [];
        private double _says = Zero - 1;
        private bool _over;

        internal Game()
        {
            Show = new(Screen, Felt, static _ => null, () => Skipped.Add(Screen.Clock));
            Screen.Clock = Zero - 1.5;
        }

        internal Game Runs(double to)
        {
            while (Screen.Clock < to)
            {
                var now = Screen.Clock += 1 / Pictures;
                for (; _says <= now && _says < Over; _says += 0.5)
                    if (_says < Silent || _says >= Again) _comes.Add((_says + Late(_says), new(She, 1, Feet, 0, (float)(_says - Zero), Yours)));
                if (!_over && now >= Over && (Over < Silent || Over >= Again))
                {
                    _over = true;
                    _comes.Add((now + Late(now), new(She, 1, Feet, 0, 0, Yours, Over: true)));
                }
                foreach (var word in _comes.Where(w => w.At <= now).ToList())
                {
                    Show.Hear(word.View);
                    _comes.Remove(word);
                }
                Show.Step(now, Holds(now), 1);
            }
            return this;
        }

        /// <param name="wholly">Nothing is left of the scene at once. Else the last smoke still rises out of her for a while (<see cref="FinishSeen.Over"/>), and that ends by itself.</param>
        internal void IsTheirOwnAgain(bool wholly = false)
        {
            Assert.False(Show.Films || Screen.Films || Screen.Barred || Screen.Offered);
            if (!wholly) Runs(Math.Max(Screen.Clock, Zero + FinishSeen.Over + 0.5));
            Assert.False(Show.Films || Screen.Films || Screen.Barred || Screen.Offered || Show.Any);
        }
    }

    [Fact]
    public void EvenAFailedCameraReleaseTakesAwayTheBarsAndSkip()
    {
        var game = new Game().Runs(Game.Zero + 2);
        Assert.True(game.Screen.Barred && game.Screen.Offered);
        game.Screen.FailsAtEnd = true;
        try { game.Show.End(); }
        catch (InvalidOperationException) { }
        game.IsTheirOwnAgain(wholly: true);
    }

    [Fact]
    public void FinishingAloneKeepsTheScreenAwakeEvenWithoutFilm()
    {
        using KilnHarness kiln = new();
        var mod = kiln.Load<LongLooksTests.LooksMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        kiln.As(mod, () =>
        {
            var game = new Game();
            game.Screen.Shots = CinemaShots.None;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var shows = typeof(DragonShows);
            DragonShows.Attach(mod.Context.Log);
            try
            {
                DragonShows.Fight(false, false);
                shows.GetField("_finish", flags)!.SetValue(null, game.Show);
                void Step() => shows.GetMethod("OnStep", flags)!.Invoke(null, [default(TickInfo)]);
                Step();
                DragonShows.Hear(new(She, 1, Feet, 0, -0.2f, true));
                Step();
                Assert.True(game.Screen.Offered);
                shows.GetMethod("Left", flags)!.Invoke(null, [default(NetPeer)]);
                game.IsTheirOwnAgain(wholly: true);
            }
            finally { DragonShows.Detach(); }
        });
    }

    [Theory, InlineData(30), InlineData(60), InlineData(144)]
    public void WhoeverDoesItHasTheWholeFilm(double pictures)
    {
        var game = new Game { Pictures = pictures }.Runs(Game.Zero + 3);
        Assert.True(game.Show.Films && game.Screen.Barred && game.Screen.Offered);
        game.Runs(Game.Zero + FinishTimes.Ends + 0.5);
        game.IsTheirOwnAgain();
        Assert.Equal(FinishShots.Views.Count, game.Screen.Views.Count);
        // Every cut is in its second, with one word's way of delay at the most, and a picture until it is heard and one until it is shown.
        foreach (var (view, seen) in FinishShots.Views.Zip(game.Screen.Views).Skip(1)) Assert.InRange(seen.At - Game.Zero, view.At, view.At + 0.05 + 2.1 / pictures);
        Assert.InRange(Assert.Single(game.Screen.Ended) - Game.Zero, FinishTimes.Ends, FinishTimes.Ends + 0.1);
        // The bars are said again long before they would go by themselves.
        Assert.True(game.Screen.Bared.Zip(game.Screen.Bared.Skip(1)).All(static b => b.Second - b.First < 2));
        // A shot nobody ends does so by itself, and none outlasts the scene by much.
        Assert.All(game.Screen.Views, v => Assert.InRange(v.At + v.View.Duration.TotalSeconds - Game.Zero, FinishTimes.Ends, FinishTimes.Ends + 0.5));
        // At its end they are given their own view softly; whenever it breaks off before, with a cut.
        Assert.Equal(FinishShow.GivesBack, game.Screen.Views[^1].View.Blend.Out.TotalSeconds, 3);
        Assert.All(game.Screen.Views.SkipLast(1), static v => Assert.Equal(TimeSpan.Zero, v.View.Blend.Out));
        Assert.Empty(game.Skipped);
    }

    [Fact]
    public void NobodyElseHasAnyFilm()
    {
        var game = new Game { Yours = false }.Runs(Game.Zero + 5);
        Assert.Empty(game.Screen.Views);
        Assert.False(game.Screen.Barred || game.Screen.Offered);
        game.Holds = static _ => true;
        game.Runs(Game.Zero + FinishTimes.Ends + 1);
        Assert.Empty(game.Skipped);
        game.IsTheirOwnAgain();
    }

    /// <summary>They want none, or something else has the camera: they see the same clips through their own view, without bars, and can skip it all the same.</summary>
    [Fact]
    public void WithoutAFilmTheSceneGoesOn()
    {
        foreach (var none in (bool[])[true, false])
        {
            var game = new Game { Holds = static t => t is > Game.Zero + 2 and < Game.Zero + 4 };
            if (none) game.Screen.Shots = CinemaShots.None;
            else game.Screen.Refuses = true;
            game.Runs(Game.Zero + 1);
            Assert.False(game.Show.Films || game.Screen.Barred);
            Assert.Equal((none ? 0 : 1, true), (Math.Min(1, game.Screen.Views.Count), game.Screen.Offered));
            game.Runs(Game.Zero + 5);
            Assert.InRange(Assert.Single(game.Skipped) - Game.Zero, 2 + FinishTimes.SkipHeld, 2 + FinishTimes.SkipHeld + 0.05);
            game.Runs(Game.Zero + FinishTimes.Ends + 0.5).IsTheirOwnAgain();
        }
    }

    /// <summary>Kiln's way of keeping a camera out of rock begins at her feet, on the ground, and in a hole it took the whole film into her. The places themselves see to it (<see cref="FinishShots.For"/>).</summary>
    [Fact]
    public void NothingMovesTheCameraOfTheFilm()
    {
        var game = new Game().Runs(Game.Zero + FinishTimes.Ends);
        Assert.NotEmpty(game.Screen.Views);
        Assert.All(game.Screen.Views, v => Assert.Equal(CameraCollisionPolicy.None, v.View.Profile!.Collision));
    }

    /// <summary>The ground is higher where they stand, says the server: the cut to the blow comes sooner (<see cref="FinishShots.For"/>).</summary>
    [Fact]
    public void OnUnevenGroundTheCutToTheBlowComesSooner()
    {
        foreach (var (uneven, sooner) in ((float, double)[])[(0.1f, 0), (0.5f, 0.42), (-0.8f, 0.42)])
        {
            var game = new Game();
            game.Show.Hear(new(She, 1, Feet, 0, 0, true, Uneven: uneven));
            double? cut = null;
            for (var t = 0.0; t < 3.5; t += 1 / 60.0)
            {
                game.Screen.Clock = Game.Zero + t;
                game.Show.Hear(new(She, 1, Feet, 0, (float)t, true, Uneven: uneven));
                game.Show.Step(Game.Zero + t, false, 1);
                if (cut is null && t > 1 && game.Screen.Views[^1].View.Blend.In == TimeSpan.Zero) cut = t;
            }
            Assert.InRange(cut ?? -1, FinishShots.Cuts - sooner - 0.001, FinishShots.Cuts - sooner + 0.04);
        }
    }

    /// <summary>The key that took the prompt may still be down: it has to come up first. And a short press is none.</summary>
    [Fact]
    public void OnlyHoldingTheKeyAnewSkipsIt()
    {
        var held = new Game { Holds = static t => t < Game.Zero + 3 }.Runs(Game.Zero + 5);
        Assert.Empty(held.Skipped);
        var taps = new Game { Holds = static t => t % 0.8 < 0.4 }.Runs(Game.Zero + 5);
        Assert.Empty(taps.Skipped);
        // The server says that it is over, and it is so with the next picture.
        var skips = new Game { Holds = static t => t > Game.Zero + 1, Over = Game.Zero + 1.7 }.Runs(Game.Zero + 2);
        Assert.Single(skips.Skipped);
        skips.IsTheirOwnAgain(wholly: true);
        Assert.InRange(Assert.Single(skips.Screen.Ended) - Game.Zero, 1.7, 1.8);
    }

    /// <summary>The line goes dead, in the look and after the blow; or they leave this world.</summary>
    [Fact]
    public void WithoutAWordFromTheServerTheyHaveTheirOwnViewBack()
    {
        foreach (var at in (double[])[-0.4, 1, 5])
        {
            var game = new Game { Silent = Game.Zero + at }.Runs(Game.Zero + at + FinishShow.Silence + 0.6);
            game.IsTheirOwnAgain();
        }
        var leaves = new Game().Runs(Game.Zero + 2);
        leaves.Show.Leaves();
        leaves.Show.End();
        leaves.IsTheirOwnAgain(wholly: true);
    }

    /// <summary>The server stands still for some seconds after the blow, and goes on: it is the same scene, and nothing burns in her twice.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void AfterASilenceTheSameSceneGoesOn(bool yours)
    {
        var from = Game.Zero + FinishTimes.Blow + 0.2;
        var whole = new Game { Yours = yours }.Runs(Game.Zero + FinishTimes.Ends + 0.5);
        var game = new Game { Yours = yours, Silent = from, Again = from + FinishShow.Silence + 0.7 }.Runs(from + FinishShow.Silence + 0.5);
        Assert.False(game.Show.Films || game.Screen.Offered);
        game.Runs(from + FinishShow.Silence + 1.3);
        Assert.Equal((yours, yours), (game.Show.Films, game.Screen.Offered));
        game.Runs(Game.Zero + FinishTimes.Ends + 0.5);
        // The film has its own light, and that comes again with it.
        static string[] Burning(Game of) => [.. of.Felt.Looks.Where(static l => l != DragonKinds.FinishLamp)];
        Assert.NotEmpty(Burning(whole));
        Assert.Equal(Burning(whole), Burning(game));
        game.IsTheirOwnAgain();
    }

    /// <summary>A slow line: words late by different times, and some in one heap. No cut comes twice, and the picture doesn't go to and fro.</summary>
    [Fact]
    public void ASlowLineDoesntShakeTheClock()
    {
        var game = new Game { Late = static t => 0.1 + 0.25 * Math.Abs(Math.Sin(7 * t)) }.Runs(Game.Zero + FinishTimes.Ends + 1);
        Assert.Equal(FinishShots.Views.Count, game.Screen.Views.Count);
        foreach (var (view, seen) in FinishShots.Views.Zip(game.Screen.Views).Skip(1)) Assert.InRange(seen.At - Game.Zero, view.At, view.At + 0.4);
        game.IsTheirOwnAgain();
    }

    /// <summary>Whoever comes to it in the middle, and whoever begins another one: always the picture of that second.</summary>
    [Fact]
    public void InTheMiddleOfItItIsTheLatestPicture()
    {
        var game = new Game();
        game.Show.Hear(new(She, 1, Feet, 0, 5, true));
        game.Show.Step(100, false, 1);
        Assert.Equal(1, game.Screen.Views.Count);
        Assert.True(game.Show.Films);
        game.Show.Hear(new(Other, 1, Feet, 0, -1, true));
        game.Show.Step(100.1, false, 1);
        Assert.Equal((2, 1), (game.Screen.Views.Count, game.Screen.Ended.Count));
        Assert.True(game.Show.Films);
        game.Show.End();
        game.IsTheirOwnAgain(wholly: true);
    }

    /// <summary>What no server means is nothing.</summary>
    [Fact]
    public void AWordThatMakesNoSenseDoesNothing()
    {
        var game = new Game();
        FinishView[] bad = [new(EntityId.None, 1, Feet, 0, 1, true), new(She, float.NaN, Feet, 0, 1, true), new(She, 1, Feet, 0, float.NaN, true), new(She, 1, Feet, float.NaN, 1, true), new(She, 1, Feet, 0, 1e9f, true)];
        foreach (var word in bad) game.Show.Hear(word);
        game.Show.Step(1, false, 1);
        Assert.Empty(game.Screen.Views);
        game.IsTheirOwnAgain(wholly: true);
    }
}
