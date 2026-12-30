// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using System.Numerics;
using System.Reflection;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her last charge on one player's own screen (<see cref="DiveShow"/>): who gets the film shot and who doesn't, that their own view is always back in time, and what of the blow goes through it. What the shot shows is <see cref="ChargeShotTests"/>'.</summary>
public sealed class DiveShowTests
{
    /// <summary>When she strikes; and by that when the film begins, when it is over, and when the clouds fill the picture.</summary>
    private const double Strikes = 30, Films = Strikes - RageCourse.Films, Back = Strikes - RageCourse.Back, Clouds = Strikes - ChargeShot.Clouds;
    private static readonly EntityId She = new(7);
    private static readonly WorldPosition Place = new(1000, 60, 1000);

    /// <summary>One player's game, as a list of what was done to it.</summary>
    private sealed class Mine : IDiveScreen
    {
        internal double Clock, Away = 20;
        internal string? Needs;
        internal bool Refuses, NoPlayer, Gone, ThrowsEnding;
        internal readonly List<(double At, CameraOverride View)> Views = [];
        internal readonly List<(double At, ScreenEffect Effect)> Lit = [];
        internal readonly List<(double At, ulong Which, bool AtOnce)> Stopped = [];
        internal readonly List<(double At, string Cue, double Loud)> Heard = [];
        internal Action<string, double>? OnHear;
        internal readonly List<string> Said = [];
        internal readonly List<(double At, bool Film, bool Bars)> Seen = [];
        internal bool Barred;
        private double _until;
        internal void At(double now)
        {
            Clock = now;
            if (Clock >= _until) Barred = false;
        }

        public WorldPosition? Here() => NoPlayer ? null : new WorldPosition(Place.X + Away, Place.Y, Place.Z);
        public CinemaShots Shots { get; set; }
        public bool Flashes { get; set; } = true;
        public string? NeedsOwnView() => Needs;
        public bool Missing(EntityId body) => Gone;
        public int Presses { get; set; }
        public bool Films { get; private set; }
        public void Film(CameraOverride view)
        {
            Views.Add((Clock, view));
            Films = !Refuses;
        }
        public void FilmEnds()
        {
            Films = false;
            if (ThrowsEnding) throw new InvalidOperationException();
        }
        public void Bars(bool there) => (Barred, _until) = (there, Clock + 6);
        public ScreenHandle Screen(ScreenEffect effect)
        {
            Lit.Add((Clock, effect));
            return new((uint)Lit.Count);
        }
        public void Stop(ScreenHandle effect, bool atOnce) => Stopped.Add((Clock, effect.Value, atOnce));
        public void Hear(string cue, double volume)
        {
            Heard.Add((Clock, cue, volume));
            OnHear?.Invoke(cue, volume);
        }
        public void Says(string line) => Said.Add(line);
    }

    /// <summary>One charge as the server says it, step by step of a game with 60 pictures a second.</summary>
    private sealed class Game
    {
        internal readonly Mine Screen = new();
        internal readonly DiveShow Show;
        internal double Feels = 1, Widest, Step = 1 / 60.0;
        private readonly List<(double At, Action Does)> _comes = [];
        private double _clock = Strikes - 18.5;

        internal Game() => Show = new(Screen);
        internal Game At(double when, Action<Mine> does) { _comes.Add((when, () => does(Screen))); return this; }
        internal Game Hears(double at, DragonDoes what, DragonPhase phase, double seconds = 0, bool less = false)
        {
            _comes.Add((at, () => Show.Hear(new(what, phase, She, Place, Vector3.UnitX, 1, DragonNumbers.MadeAt) { Seconds = (float)seconds, Less = less })));
            return this;
        }
        /// <summary>From that moment on the server says nothing more but that it is over.</summary>
        internal Game IsCalledOff(double at, DragonDoes what)
        {
            _comes.RemoveAll(c => c.At > at);
            return Hears(at, what, DragonPhase.Over);
        }
        /// <param name="first">So many seconds before the blow is the first word of it that this player's game hears.</param>
        internal static Game Whole(double first = 18, bool less = false)
        {
            var game = new Game();
            for (var left = first; left > RageCourse.Springs; left -= RageCourse.SaidAgain) game.Hears(Strikes - left, DragonDoes.Charges, DragonPhase.Sign, left, less);
            return game.Hears(Strikes - RageCourse.Springs, DragonDoes.Charges, DragonPhase.Now, RageCourse.Springs, less).Hears(Strikes - RageCourse.Springs, DragonDoes.Tops, DragonPhase.Sign, RageCourse.Rises, less)
                .Hears(Strikes - RageCourse.Top, DragonDoes.Tops, DragonPhase.Now, RageCourse.Top, less).Hears(Strikes - RageCourse.Fixed, DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed, less).Hears(Strikes, DragonDoes.Bomb, DragonPhase.Now, less: less);
        }

        /// <summary>No step for so long.</summary>
        internal Game Stands(double seconds) { _clock += seconds; return this; }

        internal Game Runs(double to)
        {
            for (; _clock <= to; _clock += Step)
            {
                Screen.At(_clock);
                foreach (var one in _comes.Where(c => c.At <= _clock).ToArray())
                {
                    _comes.Remove(one);
                    one.Does();
                }
                Show.Step(_clock, Feels);
                Screen.Seen.Add((_clock, Screen.Films, Screen.Barred));
                Widest = Math.Max(Widest, Show.Wider(_clock));
            }
            return this;
        }

        internal double First => Screen.Seen.First(s => s.Film).At;
        internal double Last => Screen.Seen.Last(s => s.Film).At;
        internal bool Filmed => Screen.Seen.Any(s => s.Film);
        /// <summary>Everything is the player's own again.</summary>
        internal void IsOver()
        {
            Assert.False(Screen.Films || Screen.Barred || Show.Runs || Show.Any);
            Assert.Equal(0, Show.Wider(_clock));
        }
    }

    // ------------------------------------------------------------------------------------------------------- the shot

    [Fact]
    public void TheShotBeginsBeforeSheSpringsHasOneCutAndIsOverSixSecondsBeforeSheStrikes()
    {
        var game = Game.Whole().Runs(Strikes + 6);
        Assert.InRange(game.First, Films, Films + 0.05);
        Assert.InRange(game.Last, Back - 0.04, Back + 0.02);
        // The bars are there exactly as long as the film is.
        Assert.All(game.Screen.Seen, s => Assert.Equal(s.Film, s.Bars));
        // This game can't say how its picture was drawn: the film is gone over into. After that the only cut is the one in the clouds, and they are there by then.
        Assert.Equal(ChargeShot.Glides, game.Screen.Views[0].View.Blend!.In.TotalSeconds, 3);
        var cut = Assert.Single(game.Screen.Views.Skip(1), v => v.View.Blend!.In == TimeSpan.Zero).At;
        Assert.InRange(cut, Clouds, Clouds + 0.04);
        var clouds = game.Screen.Lit.Single(l => l.Effect.Order == 11);
        Assert.InRange(cut - clouds.At - clouds.Effect.FadeIn!.Value, 0, clouds.Effect.Seconds!.Value);
        // If nobody ended it the game would, and not much later.
        Assert.All(game.Screen.Views, v =>
        {
            Assert.True(v.View.Duration >= v.View.Blend!.In + v.View.Blend.Out);
            Assert.Equal(Math.Max(Back - v.At + 0.3, v.View.Blend.In.TotalSeconds), v.View.Duration.TotalSeconds, 1);
        });
        game.IsOver();
    }

    [Theory]
    [InlineData(20), InlineData(144)]
    public void TheLastBlendFitsItsLeaseAndTheViewStillComesBackOnTime(int rate)
    {
        var game = Game.Whole();
        game.Step = 1.0 / rate;
        game.Runs(Films + 2).Stands(0.5).Runs(Back + 1);
        var last = game.Screen.Views[^1];
        Assert.Equal(ChargeShot.Views[^1].Opens, last.View.Lens!.FieldOfViewDegrees);
        Assert.InRange(last.View.Blend!.In.TotalSeconds, 1.7 - game.Step - 0.002, 1.7);
        Assert.True(last.View.Duration >= last.View.Blend.In);
        Assert.InRange(game.Last, Back - game.Step - 0.001, Back + game.Step + 0.001);
        Assert.All(game.Screen.Seen, s => Assert.Equal(s.Film, s.Bars));
    }

    [Theory]
    [InlineData(75, -24, false), InlineData(85, 20, true)]
    public void TheFilmAndTheShelterUseTheSameClearing(double away, double centre, bool film)
    {
        var game = Game.Whole().At(0, s => s.Away = away);
        game.Runs(Films - 1);
        game.Show.Hear(new(DragonDoes.RedSky, DragonPhase.Sign, She, Place with { X = Place.X + centre }, Vector3.UnitZ, 1));
        Assert.Equal(film, game.Runs(Back + 1).Filmed);
    }

    [Fact]
    public void AChargeThatNobodyConfirmsCannotTakeTheirViewLater()
    {
        var game = new Game().Hears(Strikes - 18, DragonDoes.Charges, DragonPhase.Sign, 18).Runs(Back);
        Assert.False(game.Filmed);
        game.IsOver();
    }

    [Fact]
    public void TheyCanTurnShotsOffWhileWaitingAndWhileWatching()
    {
        Assert.False(Game.Whole().At(Films - 0.5, s => s.Shots = CinemaShots.None).Runs(Back).Filmed);
        Assert.True(Game.Whole().At(Films + 1, s => s.Shots = CinemaShots.None).Runs(Back).Last < Films + 1.05);
    }

    [Theory]
    [InlineData(0.5), InlineData(3.6), InlineData(6.4)]
    public void LosingHerOrTravellingAwayGivesTheViewBack(double after)
    {
        foreach (var change in new Action<Mine>[] { s => s.Gone = true, s => s.Away = 250, s => s.NoPlayer = true })
        {
            var game = Game.Whole().At(Films + after, change).Runs(Strikes + 6);
            Assert.InRange(game.Last, Films + after - 0.02, Films + after + DiveShow.Lasts + 0.03);
            game.IsOver();
        }
    }

    [Fact]
    public void AnOlderWordCannotExtendTheFilmOrRepeatTheBlow()
    {
        var game = Game.Whole().Hears(Strikes - 6.8, DragonDoes.Charges, DragonPhase.Sign, 14)
            .Hears(Strikes + 0.05, DragonDoes.Bomb, DragonPhase.Now).Hears(Strikes + 0.1, DragonDoes.Bomb, DragonPhase.Sign, 7)
            .Runs(Strikes + 10);
        Assert.InRange(game.Last, Back - 0.04, Back + 0.02);
        Assert.Single(game.Screen.Heard, h => h.Cue == DiveSeen.Blow);
        Assert.Single(game.Screen.Lit, l => Black(l.Effect));
        game.IsOver();
    }

    [Fact]
    public void ADuplicateSignCannotBlinkTwice()
    {
        var game = Game.Whole().Hears(Strikes - RageCourse.Fixed + 0.01, DragonDoes.Bomb, DragonPhase.Sign, RageCourse.Fixed).Runs(Strikes + 4);
        Assert.Single(game.Screen.Lit, l => Black(l.Effect));
    }

    [Fact]
    public void AFailureGivingBackTheCameraDoesNotHideTheDisplay()
    {
        var game = Game.Whole().Runs(Films + 1);
        Assert.True(game.Screen.Barred);
        game.Screen.ThrowsEnding = true;
        Assert.Throws<InvalidOperationException>(game.Show.End);
        Assert.False(game.Screen.Barred);
    }

    [Theory]
    [InlineData((int)DragonDoes.Dazed), InlineData((int)DragonDoes.Cools), InlineData((int)DragonDoes.Dies)]
    public void TheFightEndingAlsoEndsTheFilm(int what)
    {
        var game = Game.Whole().Hears(Films + 2, (DragonDoes)what, DragonPhase.Now).Runs(Films + 2.05);
        Assert.True(game.Filmed);
        game.IsOver();
    }

    /// <summary>Whoever is in the middle of something that needs their eyes keeps them, and so does whoever doesn't want film shots; and the blow is the same for all.</summary>
    [Theory]
    [InlineData("they glide", CinemaShots.All, 20), InlineData("they ride", CinemaShots.All, 20), InlineData("a window is open", CinemaShots.Few, 20)]
    [InlineData(null, CinemaShots.None, 20), InlineData(null, CinemaShots.All, 81)]
    public void WhoHasNoShotSeesTheSameFromTheGround(string? needs, CinemaShots shots, double away)
    {
        var game = Game.Whole().At(0, s => (s.Needs, s.Shots, s.Away) = (needs, shots, away)).Runs(Strikes + 6);
        Assert.False(game.Filmed);
        Assert.Empty(game.Screen.Views);
        Assert.Equal(needs is null ? 0 : 1, game.Screen.Said.Count);
        var whole = Game.Whole().At(0, s => s.Away = away).Runs(Strikes + 6);
        // The clouds are only in the film. That it grows dark as she winds herself up is for everybody near her.
        Assert.Equal(whole.Screen.Lit.Where(l => l.Effect.Order != 11).Select(l => (Math.Round(l.At, 2), l.Effect)), game.Screen.Lit.Select(l => (Math.Round(l.At, 2), l.Effect)));
        Assert.Equal(away < DiveShow.Far ? 3 : 0, game.Screen.Lit.Count(l => l.Effect.Vignette is not null));
        Assert.Equal(whole.Screen.Heard, game.Screen.Heard);
        game.IsOver();
    }

    [Theory]
    [InlineData(CinemaShots.All), InlineData(CinemaShots.Few)]
    public void AllAndFewAreTheSameHereForThereIsOnlyOne(CinemaShots shots) => Assert.True(Game.Whole().At(0, s => s.Shots = shots).Runs(Back).Filmed);

    /// <summary>In the middle of a jump: as soon as they stand, but never so late that nothing is left of it.</summary>
    [Fact]
    public void WhoLandsInTimeGetsWhatIsLeftOfIt()
    {
        var game = Game.Whole().At(0, s => s.Needs = "they are in the air").At(Films + 0.3, s => s.Needs = null).Runs(Strikes + 6);
        Assert.InRange(game.First, Films + 0.3, Films + 0.35);
        Assert.InRange(game.Last, Back - 0.04, Back + 0.02);
        game.IsOver();

        var late = Game.Whole().At(0, s => s.Needs = "they are in the air").At(Films + DiveShow.Waits + 0.1, s => s.Needs = null).Runs(Strikes + 6);
        Assert.False(late.Filmed);
        late.IsOver();
    }

    /// <summary>The first word of it may come late, to somebody who has just got here: the shot is over at the same moment all the same, and only shorter; and too late it isn't there at all.</summary>
    [Theory]
    [InlineData(0.2), InlineData(0.45), InlineData(0.6)]
    public void ALateWordMakesTheShotShorterAndNotLater(double late)
    {
        var game = Game.Whole(RageCourse.Films - late).Runs(Strikes + 6);
        Assert.Equal(late < DiveShow.Waits, game.Filmed);
        game.IsOver();
        if (!game.Filmed) return;
        Assert.InRange(game.First, Films + late, Films + late + 0.05);
        Assert.InRange(game.Last, Back - 0.04, Back + 0.02);
    }

    [Theory]
    [InlineData(0.05), InlineData(0.9), InlineData(3), InlineData(4.5), InlineData(7)]
    public void AnyPressOfJumpOrDodgeEndsItAtOnceAndForGood(double after)
    {
        var game = Game.Whole().At(Films + after, s => s.Presses++).Runs(Strikes + 6);
        Assert.True(game.Last <= Films + after + 0.02, $"{game.Last - Films:0.00}");
        Assert.All(game.Screen.Seen, s => Assert.Equal(s.Film, s.Bars));
        // Whoever has skipped it sees no clouds either.
        if (after < RageCourse.Films - ChargeShot.Clouds - 0.3) Assert.DoesNotContain(game.Screen.Lit, l => l.Effect.Order == 11);
        game.IsOver();
    }

    /// <summary>A press before it doesn't count, and neither does a step down.</summary>
    [Fact]
    public void WhatTheyDidBeforeAndAStepDownDoNotEndIt()
    {
        var game = Game.Whole().At(Films - 0.1, s => s.Presses += 3).At(Films + 1, s => s.Needs = "they fall").At(Films + 1.2, s => s.Needs = null).Runs(Strikes);
        Assert.InRange(game.Last, Back - 0.04, Back + 0.02);
    }

    [Fact]
    public void WhoIsStruckOrFallsOrOpensAWindowMeanwhileHasTheirOwnViewBack()
    {
        var game = Game.Whole().At(Films + 1, s => s.Needs = "they fall").Runs(Strikes);
        Assert.InRange(game.Last, Films + 1, Films + 1 + DiveShow.Lasts + 0.03);
        Assert.False(game.Screen.Barred);
    }

    /// <summary>Something else has the camera, or this game can't: no bars over their own view.</summary>
    [Fact]
    public void WhereTheCameraIsRefusedTheBarsGoToo()
    {
        var game = Game.Whole().At(0, s => s.Refuses = true).Runs(Strikes + 6);
        Assert.False(game.Filmed);
        Assert.True(game.Screen.Seen.Last(s => s.Bars).At <= Films + 0.5);
        game.IsOver();
    }

    /// <summary>The hunt ends, the server goes away, something goes wrong: at whatever moment, from the first dark to the last of the blow.</summary>
    [Fact]
    public void CalledOffAtAnyMomentNothingStays()
    {
        for (var at = Strikes - 18.2; at < Strikes + 3; at += 0.1)
        {
            // The server takes back what it has said last: her charge, that she rises, the place she falls on.
            if (at < Strikes)
            {
                var off = Game.Whole().IsCalledOff(at, at < Strikes - RageCourse.Springs ? DragonDoes.Charges : at < Strikes - RageCourse.Fixed ? DragonDoes.Tops : DragonDoes.Bomb).Runs(at + 0.02);
                off.IsOver();
                AllStopped(off, 5, 8, 9, 10);
                var lit = off.Screen.Lit.Count;
                off.Runs(Strikes + 3).IsOver();
                Assert.Equal((lit, 0), (off.Screen.Lit.Count, off.Screen.Heard.Count));
            }
            var gone = Game.Whole().Runs(at);
            gone.Show.End();
            gone.IsOver();
            // What made it dark was over by itself long before the blow.
            if (at < Strikes) AllStopped(gone, 5, 8, 9, 10);
            else AllStopped(gone, 5);
        }

        static void AllStopped(Game game, params int?[] orders)
        {
            var lit = game.Screen.Lit;
            Assert.Equal(lit.Select((l, i) => (l.Effect.Order, Which: (ulong)i + 1)).Where(l => orders.Contains(l.Order)).Select(l => l.Which), game.Screen.Stopped.Select(s => s.Which).Where(w => orders.Contains(lit[(int)w - 1].Effect.Order)).Order());
        }
    }

    /// <summary>They log out in the middle of it, at whatever moment, and into another world: nothing of the blow comes there, and nothing that was said just before they left.</summary>
    [Fact]
    public void WhoLeavesTheWorldTakesNothingOfItIntoTheNext()
    {
        for (var at = Strikes - 18.2; at < Strikes + 3; at += 0.1)
        {
            var game = Game.Whole().Runs(at);
            // Said between two steps of their game, and then they are gone.
            game.Show.Hear(new(DragonDoes.Bomb, DragonPhase.Now, She, Place, Vector3.UnitX, 1, DragonNumbers.MadeAt));
            game.Show.Leaves();
            // The first step in the next world.
            game.Show.End();
            game.IsOver();
            var (lit, heard) = (game.Screen.Lit.Count, game.Screen.Heard.Count);
            for (var now = at + 5; now < at + 20; now += 0.1) game.Show.Step(now, 1);
            Assert.Equal((lit, heard), (game.Screen.Lit.Count, game.Screen.Heard.Count));
            game.IsOver();
        }
    }

    /// <summary>A game that stands still for a moment doesn't show what is over, and gives the view back in its next step.</summary>
    [Fact]
    public void AGameThatStandsStillCatchesUp()
    {
        // From her spring to the top: it cuts to where she is by now, and goes on from there.
        var game = Game.Whole().Runs(Strikes - 11.9);
        var before = game.Screen.Views.Count;
        game.Stands(4.6).Runs(Strikes - 7.15);
        Assert.Equal([ChargeShot.Views[1].Opens, ChargeShot.Views[3].Opens], game.Screen.Views.Skip(before).Select(v => v.View.Lens!.FieldOfViewDegrees));
        Assert.Equal(TimeSpan.Zero, game.Screen.Views[before].View.Blend!.In);
        game.Runs(Strikes);
        Assert.Equal(ChargeShot.Views[^1].Opens, game.Screen.Views[^1].View.Lens!.FieldOfViewDegrees);
        Assert.InRange(game.Last, Back - 0.04, Back + 0.02);
        game = Game.Whole().Runs(Strikes - 6.9);
        Assert.True(game.Screen.Films);
        game.Stands(3).Runs(Strikes - 3.8);
        Assert.False(game.Screen.Films || game.Screen.Barred);
    }

    // ------------------------------------------------------------------------------------------------------- the blow

    private static bool Black(ScreenEffect effect) => effect.Fill is { } fill && fill.Color.StartsWith("#0000", StringComparison.Ordinal);
    private static bool White(ScreenEffect effect) => effect.Fill is { } fill && fill.Color.StartsWith("#fff", StringComparison.Ordinal);
    private static bool Brown(ScreenEffect effect) => effect.Fill is { } fill && fill.Color.StartsWith("#30", StringComparison.Ordinal);

    [Fact]
    public void TheBlowIsABlinkOfBlackTheFlashAndThenTheWallOfDust()
    {
        var game = Game.Whole().Runs(Strikes + 6);
        var black = game.Screen.Lit.Single(l => Black(l.Effect));
        Assert.InRange(Strikes - black.At, 0.05, DiveShow.BlackBefore + 0.02);
        var opens = Assert.Single(game.Screen.Stopped);
        Assert.InRange(opens.At - Strikes, DiveShow.BlackAfter - 0.01, DiveShow.BlackAfter + 0.03);
        Assert.InRange(game.Screen.Lit.Single(l => White(l.Effect)).At - opens.At, -0.001, 0.02);
        // The wall of dust: its colour, its sound and the lens, all as it gets there.
        var arrives = Strikes + DiveSeen.FrontAt(20);
        Assert.InRange(game.Screen.Lit.Single(l => Brown(l.Effect)).At, arrives - 0.01, arrives + 0.03);
        Assert.Equal([DiveSeen.Blow, DiveSeen.Front], game.Screen.Heard.Select(h => h.Cue));
        Assert.InRange(game.Screen.Heard[0].At, Strikes - 0.001, Strikes + 0.02);
        Assert.InRange(arrives - game.Screen.Heard[1].At, DiveSeen.FrontSwells - 0.03, DiveSeen.FrontSwells + 0.01);
        Assert.InRange(game.Widest, DiveShow.FrontOpens - 1, DiveShow.FrontOpens);
        game.IsOver();
    }

    [Fact]
    public void WhoWantsNoBrightFlashesHasNoneAndTheDarkComesSoftly()
    {
        foreach (var game in (Game[])[Game.Whole().At(0, s => s.Flashes = false), Game.Whole(less: true)])
        {
            game.Runs(Strikes + 6);
            Assert.DoesNotContain(game.Screen.Lit, l => White(l.Effect));
            Assert.DoesNotContain(game.Screen.Lit, l => l.Effect.Fill is { Amount: > 0.8f });
            Assert.True(game.Screen.Lit.Single(l => Black(l.Effect)).Effect.FadeIn >= 0.25f);
            game.IsOver();
        }
    }

    /// <summary>The player's own number for what goes through their view counts for the lens too; and far off it is nothing.</summary>
    [Fact]
    public void WhoWantsNothingToGoThroughTheirViewHasNothingAndFarOffThereIsNone()
    {
        var game = Game.Whole();
        game.Feels = 0;
        Assert.Equal(0, game.Runs(Strikes + 6).Widest);
        var far = Game.Whole().At(0, s => s.Away = DiveShow.None + 5).Runs(Strikes + 6);
        Assert.Empty(far.Screen.Lit);
        Assert.Empty(far.Screen.Heard);
        far.IsOver();
        var nobody = Game.Whole().At(0, s => s.NoPlayer = true).Runs(Strikes + 6);
        Assert.False(nobody.Filmed);
        Assert.Empty(nobody.Screen.Lit);
        nobody.IsOver();
    }

    [Fact]
    public void AnUnexpectedEarlyBlowAlsoEndsTheDarkOfTheCharge()
    {
        var game = new Game().Hears(Strikes - 17, DragonDoes.Charges, DragonPhase.Sign, 17)
            .Hears(Films, DragonDoes.Bomb, DragonPhase.Now).Runs(Films + 0.1);
        var darks = game.Screen.Lit.Select((l, i) => (l.Effect.Order, Which: (ulong)i + 1)).Where(l => l.Order is 8 or 9 or 10).ToList();
        Assert.NotEmpty(darks);
        Assert.All(darks, d => Assert.Contains(game.Screen.Stopped, s => s.Which == d.Which));
    }

    /// <summary>Whoever still had the film would see the blow through it: the server's own time ends it in any case.</summary>
    [Fact]
    public void ABlowThatIsSaidWithoutASignEndsTheFilm()
    {
        var game = new Game().Hears(Strikes - 14, DragonDoes.Charges, DragonPhase.Sign, 14).Hears(Films + 1, DragonDoes.Bomb, DragonPhase.Now).Runs(Films + 0.9);
        Assert.True(game.Screen.Films);
        game.Runs(Films + 1.05);
        Assert.False(game.Screen.Films || game.Screen.Barred);
        Assert.Contains(game.Screen.Lit, l => White(l.Effect));
        game.Runs(Films + 8).IsOver();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LiveDiveSoundsFollowTheServersVolume(bool ridden)
    {
        var before = HorseSounds.Volume;
        List<(string Cue, float Volume, SoundScene Scene)> played = [];
        var live = new LiveDiveScreen(null!, null!, (cue, volume, scene) => played.Add((cue, volume, scene)));

        List<(string Cue, float Volume, SoundScene Scene)> Run(double away, float serverVolume)
        {
            played.Clear();
            HorseSounds.Volume = () => serverVolume;
            var game = ridden ? new Game() : Game.Whole();
            game.Screen.Away = away;
            game.Screen.OnHear = live.Hear;
            if (ridden)
            {
                game.Show.Ridden(new(DragonDoes.Bomb, DragonPhase.Now, She, Place, Vector3.UnitX, 1, DragonNumbers.MadeAt));
                for (var t = 0.0; t <= 4; t += game.Step)
                {
                    game.Screen.At(t);
                    game.Show.Step(t, 1);
                }
            }
            else game.Runs(Strikes + 6);
            Assert.Equal([DiveSeen.Blow, DiveSeen.Front], game.Screen.Heard.Select(h => h.Cue));
            return [.. played];
        }

        try
        {
            Assert.Empty(Run(20, 0f));
            Assert.Empty(Run(20, -0.5f));

            var nearFull = Run(20, 1f);
            var farFull = Run(45, 1f);
            var nearMid = Run(20, 0.4f);
            var farMid = Run(45, 0.4f);
            var farShare = (float)DiveShow.Share(45);

            Assert.Equal([(DiveSeen.Blow, 1f, SoundScene.Ambience), (DiveSeen.Front, 1f, SoundScene.Ambience)], nearFull);
            Assert.Equal(2, farFull.Count);
            Assert.All(farFull, one => Assert.Equal((farShare, SoundScene.Ambience), (one.Volume, one.Scene)));
            Assert.Equal([DiveSeen.Blow, DiveSeen.Front], farFull.Select(one => one.Cue));
            Assert.Equal(2, nearMid.Count);
            Assert.All(nearMid, one => Assert.Equal(0.4f, one.Volume, 0.001f));
            Assert.Equal([DiveSeen.Blow, DiveSeen.Front], nearMid.Select(one => one.Cue));
            Assert.Equal(2, farMid.Count);
            Assert.All(farMid, one => Assert.Equal(farShare * 0.4f, one.Volume, 0.001f));
            Assert.Equal([DiveSeen.Blow, DiveSeen.Front], farMid.Select(one => one.Cue));

            played.Clear();
            HorseSounds.Volume = () => 1.5f;
            live.Hear(DiveSeen.Blow, 0.5);
            live.Hear(DiveSeen.Front, double.NaN);
            live.Hear(DiveSeen.Front, 0);
            Assert.Single(played);
            Assert.Equal((DiveSeen.Blow, 0.5f, SoundScene.Ambience), played[0]);
        }
        finally { HorseSounds.Volume = before; }
    }

    [Fact]
    public void CinemaShotsGuidanceMatchesTheLastDiveShotTimingAndStart()
    {
        var game = Game.Whole().Runs(Strikes + 6);
        var duration = game.Last - game.First;
        var beforeStrike = Strikes - game.Last;
        Assert.True(game.First < Strikes - RageCourse.Springs, "The last dive shot starts while the dragon is still on the ground.");
        Assert.Equal(7.2, RageCourse.Films - RageCourse.Back, 3);
        Assert.InRange(duration, 7.0, 7.5);
        Assert.InRange(beforeStrike, RageCourse.Back - 0.05, RageCourse.Back + 0.05);
        Assert.True(RageCourse.Spares > 0);

        // Skip controls remain intact.
        var skipped = Game.Whole().At(Films + 0.5, s => s.Presses++).Runs(Strikes + 6);
        Assert.True(skipped.Last <= Films + 0.55);

        var settingsText = typeof(PlayerSettings).GetProperty(nameof(PlayerSettings.DragonCinemaShots))!.GetCustomAttribute<CommentAttribute>()!.Text;
        var readmeLine = File.ReadLines(Path.Combine(AssetAndProjectTests.RepoRoot, "README.md"))
            .Single(l => l.StartsWith("| Dragon cinema shots |", StringComparison.Ordinal));
        var readmeText = readmeLine.Split('|')[3].Trim();

        foreach (var (where, text) in new[] { ("Settings.cs", settingsText), ("README.md", readmeText) })
        {
            Assert.DoesNotContain("three", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("seven", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("ground", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("six seconds", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("hurts", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Jump", text, StringComparison.Ordinal);
            Assert.Contains("Dodge", text, StringComparison.Ordinal);
            Assert.True(text.Contains("All", StringComparison.Ordinal) && text.Contains("Few", StringComparison.Ordinal), where);
        }
    }
}
