// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The music: its table (<see cref="Score"/>), what plays when on one screen (<see cref="TuneMind"/>), and who is told what (<see cref="TuneSays"/>).</summary>
public sealed class TuneMindTests
{
    private const double Frame = 1 / 60.0;
    private static readonly Score Table = Score.Load();

    /// <summary>The game: what it plays, how loud, and since when. Eight voices, as the game has them for music.</summary>
    private sealed class Game : ITunePlayer
    {
        internal sealed class Voice(string cue, double from)
        {
            internal string Cue => cue;
            internal double From => from;
            internal double Loud, Ends = double.PositiveInfinity;
        }

        internal double Now;
        internal readonly Dictionary<long, Voice> All = [];
        /// <summary>Everything that began to be heard, with its second; and what was begun only to have it in memory.</summary>
        internal readonly List<(string Cue, double At)> Began = [];
        internal readonly List<string> Warmed = [];
        internal HashSet<string>? Files;
        internal bool Hushed;
        internal int MostVoices;

        internal IEnumerable<Voice> Heard => All.Values.Where(v => v.Ends > Now && v.Loud > Table.Unheard);
        internal double Loud(string cue) => All.Values.LastOrDefault(v => v.Cue == cue && v.Ends > Now)?.Loud ?? 0;
        internal static string Piece(string cue) => cue.Split('-')[1];

        public bool Has(string cue) => Files?.Contains(cue) ?? true;
        public long Starts(string cue, double loud)
        {
            Assert.True(Has(cue), cue);
            var piece = Table.Find(Piece(cue))!;
            All[All.Count + 1] = new(cue, Now) { Loud = loud, Ends = Now + piece.Length + (piece.Loops ? Table.Seam : 0) };
            MostVoices = Math.Max(MostVoices, All.Values.Count(v => v.Ends > Now));
            // All layers of a piece begin in one step, and one of them at least can be heard: alone and unheard it is only made ready.
            if (loud > Table.Unheard) Began.Add((cue, Now));
            else Warmed.Add(cue);
            return All.Count;
        }
        public void Turns(long sound, double loud, double seconds)
        {
            All[sound].Loud = loud;
            if (loud == 0) All[sound].Ends = Math.Min(All[sound].Ends, Now + seconds);
        }
        public void Stops(long sound, double seconds) => All[sound].Ends = Math.Min(All[sound].Ends, Now + seconds);
        public bool Plays(long sound) => All[sound].Ends > Now;
        public void Hushes(bool game) => Hushed = game;
    }

    private sealed class Screen
    {
        internal readonly Game Game = new();
        internal readonly TuneMind Mind;
        internal bool On = true;
        private TuneWord _word;
        private double _said, _stage;
        internal Screen() => Mind = new(Table, Game);
        internal double Now => Game.Now;
        internal string? Piece => Mind.Now?.Name;

        /// <summary>The server's word, now and once a second from here on.</summary>
        internal void Says(TuneWord word)
        {
            if (word.Stage != _word.Stage) _stage = Now - word.In;
            _word = word;
            Speaks();
        }
        private void Speaks()
        {
            var word = _word with { In = (float)(Now - _stage), Blow = _word.Blow < 0 ? -1 : (float)Math.Max(_word.Blow - (Now - _blowSaid), 0) };
            Mind.Hear(word, Now);
            _said = Now;
        }
        private double _blowSaid;
        internal void SaysBlow(double seconds, TuneStage stage = TuneStage.Red, double since = 0)
        {
            _blowSaid = Now;
            Says(new(stage, (float)since, (float)seconds));
        }

        internal void Goes(double seconds, bool silent = false)
        {
            for (var until = Now + seconds; Now < until - 1e-9;)
            {
                Game.Now += Frame;
                if (!silent && Now - _said >= 1) Speaks();
                Mind.Step(Now, On);
            }
        }

        /// <summary>When this piece began to be heard last.</summary>
        internal double Began(string piece) => Game.Began.Last(b => Game.Piece(b.Cue) == piece).At;
        internal int Times(string piece) => Game.Began.Count(b => Game.Piece(b.Cue) == piece && b.Cue.EndsWith(Table.Find(piece)!.Layers[0] == TuneLayer.Full ? piece : "grand", StringComparison.Ordinal));
    }

    private static void On(double expected, double at) => Assert.InRange(at, expected - Frame, expected + Frame);

    // ------------------------------------------------------------------------------------------------- the table

    [Fact]
    public void EveryPieceInTheTableHasItsPlaceAndEveryStageFindsItsPiece()
    {
        var used = Enum.GetValues<TuneStage>().Select(Table.Of).SelectMany(c => new[] { c.Plays, c.Before }).Where(p => p is not null).ToHashSet();
        Assert.All(Table.Pieces, p => Assert.Contains(p, used));
        // Three voices for one piece and three for the next: more the game hasn't got.
        Assert.All(Table.Pieces, p => Assert.InRange(p.Layers.Count, 1, TuneMind.Voices / 2));
        // Refused is the last one that is asked for.
        Assert.All(Table.Pieces.Where(p => p.Layers.Count > 1), p => Assert.Equal(TuneLayer.Beat, p.Layers[0]));
        Assert.All(Table.Pieces, p => Assert.All(p.Layers, l => Assert.InRange(Table.Mix(p, l, new(1)).Gain, Table.Unheard, 1)));
        Assert.Equal((12, 0), (Table.Find("dive")!.Length, Table.Find("winshort")!.Hit));
        // The great hit of the piece is the blow of the scene.
        Assert.Equal(FinishTimes.Blow, Table.Find("win")!.Hit!.Value, 2);
    }

    [Fact]
    public void TheOrchestraComesInAsHerHealthFallsAndEachAngerIsAStep()
    {
        var ground = Table.Find("ground1")!;
        double Of(TuneLayer layer, TuneMood mood) => Table.Mix(ground, layer, mood).Gain;
        Assert.Equal(Table.Unheard, Of(TuneLayer.Grand, new(1)));
        Assert.True(Of(TuneLayer.Grand, new(0.9)) > Table.Unheard);
        Assert.True(Of(TuneLayer.Grand, new(0.8)) > Of(TuneLayer.Grand, new(0.9)));
        for (var anger = 1; anger <= 3; anger++) Assert.True(Of(TuneLayer.Metal, new(1, anger)) > Of(TuneLayer.Metal, new(1, anger - 1)));
        Assert.True(Of(TuneLayer.Beat, new(1, 2, 0, TuneIs.Calm)) < Of(TuneLayer.Beat, new(1, 2)) / 2);
        // Dead: the orchestra alone, and quietly, whatever else there is.
        Assert.Equal((Table.Unheard, Table.Unheard), (Of(TuneLayer.Beat, new(1, 3, 0, TuneIs.Down)), Of(TuneLayer.Metal, new(1, 3, 0, TuneIs.Down))));
        Assert.InRange(Of(TuneLayer.Grand, new(1, 0, 0, TuneIs.Down)), 0.2, 0.5);
        var ride = Table.Find("ride")!;
        Assert.Equal(Table.Mix(ride, TuneLayer.Metal, new(1)).Gain / 2, Table.Mix(ride, TuneLayer.Metal, new(Is: TuneIs.Breaks)).Gain, 6);
    }

    /// <summary>Two pieces that meet may have a time of their own for it; after her dive nothing of it is left under the first beat of the last act.</summary>
    [Theory]
    [InlineData("ground1", "air", 0.15), InlineData("finale", "held", 0.4), InlineData("held", "win", 0.25), InlineData("rage", "dive", 0), InlineData("dive", "finale", 0), InlineData("air", "finale", 0.15), InlineData("lure", "ground1", 0.3)]
    public void EachJoinHasItsOwnFade(string from, string to, double fade)
    {
        var screen = new Screen();
        TuneStage Of(string piece) => piece == "dive" ? TuneStage.Red : Enum.GetValues<TuneStage>().First(s => Table.Of(s).Plays?.Name == piece);
        if (from == "dive") screen.SaysBlow(12);
        else screen.Says(new(Of(from)));
        screen.Goes(5.5);
        Assert.Equal(from, screen.Piece);
        if (to == "dive") screen.SaysBlow(12);
        else screen.Says(new(Of(to)));
        while (screen.Piece != to) screen.Goes(Frame);
        var old = screen.Game.All.Values.Where(v => Game.Piece(v.Cue) == from && v.Ends > screen.Began(to) - Frame / 2).ToArray();
        Assert.Equal(Table.Find(from)!.Layers.Count, old.Length);
        Assert.All(old, v => Assert.Equal((0, screen.Began(to) + fade), (v.Loud, v.Ends)));
    }

    [Fact]
    public void AWordIsReadAsItWasWrittenAndAMadeUpOneIsNone()
    {
        var word = new TuneWord(TuneStage.Red, 3.5f, 11.25f, 0.4f, 2, 5, TuneIs.Calm | TuneIs.Down) { Sent = 1234.5 };
        var writer = new NetWriter();
        word.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        Assert.Equal(word, TuneWord.Decode(ref reader));
        Assert.True(word.Sound);
        Assert.False((word with { Stage = (TuneStage)99 }).Sound);
        Assert.False((word with { Blow = float.NaN }).Sound);
        Assert.False((word with { Health = 7 }).Sound);
        Assert.False((word with { In = float.PositiveInfinity }).Sound);
    }

    // ------------------------------------------------------------------------------------------------- one screen

    [Fact]
    public void ItsFilesComeFirstAndThenAllLayersBeginInOneStep()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Lure));
        screen.Goes(0.2);
        Assert.Null(screen.Piece);
        Assert.False(screen.Game.Hushed);
        Assert.Equal(["music-lure-beat", "music-lure-grand"], screen.Game.Warmed);
        screen.Goes(0.3);
        Assert.Equal("lure", screen.Piece);
        Assert.True(screen.Game.Hushed);
        Assert.Single(screen.Game.Began.Select(b => b.At).Distinct());
        Assert.Equal(2, screen.Game.Heard.Count());
        // The others follow by themselves, one after the other, long before she is caught: every file of the fight once.
        screen.Goes(25);
        Assert.Equal(Table.Pieces.Where(p => p.With == "fight").Sum(p => p.Layers.Count), screen.Game.Warmed.Count);
        Assert.Equal(screen.Game.Warmed.Count, screen.Game.Warmed.Distinct().Count());
        Assert.Equal(1, screen.Times("lure"));
    }

    [Fact]
    public void ALoopBeginsAgainOnItsBarAndItsErrorsDontAddUp()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Lure));
        screen.Goes(1);
        var first = screen.Began("lure");
        for (var i = 1; i <= 6; i++)
        {
            screen.Goes(32);
            On(first + i * 32, screen.Began("lure"));
        }
        Assert.True(screen.Game.MostVoices <= TuneMind.Voices);
    }

    [Fact]
    public void AnotherStageBeginsOnTheNextBar()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Lure));
        screen.Goes(9.1);
        var first = screen.Began("lure");
        screen.Says(new(TuneStage.Ground));
        screen.Goes(0.5);
        Assert.Equal("lure", screen.Piece);
        screen.Goes(2);
        Assert.Equal("ground1", screen.Piece);
        On(first + 10, screen.Began("ground1"));
        screen.Goes(1);
        Assert.All(screen.Game.Heard, v => Assert.Equal("ground1", Game.Piece(v.Cue)));
    }

    [Theory]
    [InlineData(11.62), InlineData(12.0), InlineData(12.44), InlineData(13.24), InlineData(14.04), InlineData(15.6)]
    public void TheDiveEndsOnHerBlowHoweverLongSheClimbs(double climbs)
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Air));
        screen.Goes(31.3);
        var red = screen.Now;
        screen.SaysBlow(climbs);
        screen.Goes(climbs - 0.1);
        Assert.Equal("dive", screen.Piece);
        screen.Goes(0.1);
        On(red + Math.Max(climbs - 12, 0), screen.Began("dive"));
        var strikes = screen.Now;
        screen.Says(new(TuneStage.Finale));
        screen.Goes(0.1);
        Assert.Equal("finale", screen.Piece);
        On(strikes, screen.Began("finale"));
        Assert.Equal(1, screen.Times("dive"));
    }

    /// <summary>She charges herself up: its piece is cut in with her first heartbeat, wherever the one before it is, and ends as she springs; there the dive's begins, and on her blow the last act's. Shot down she comes to it from the ground.</summary>
    [Theory]
    [InlineData(false, 31.3), InlineData(false, 7.9), InlineData(true, 12.6)]
    public void HerChargeIsCutInAndEndsAsSheSprings(bool shotDown, double plays)
    {
        var screen = new Screen();
        screen.Says(new(shotDown ? TuneStage.Again : TuneStage.Air));
        screen.Goes(plays);
        var from = screen.Piece;
        var begins = screen.Now;
        // The piece is as long as she charges herself up, to the sample.
        Assert.Equal(RageCourse.Charges, Table.Find("rage")!.Length, 6);
        screen.SaysBlow(RageCourse.Begins, TuneStage.Rage);
        screen.Goes(RageCourse.Charges - 0.1);
        Assert.Equal(("rage", 1), (screen.Piece, screen.Times("rage")));
        On(begins, screen.Began("rage"));
        Assert.All(screen.Game.All.Values.Where(v => Game.Piece(v.Cue) == from && v.Loud == 0 && v.Ends >= begins), v => Assert.Equal(begins + 0.6, v.Ends, 0.05));
        screen.Goes(0.1);
        screen.SaysBlow(12);
        screen.Goes(11.9);
        Assert.Equal("dive", screen.Piece);
        On(begins + RageCourse.Charges, screen.Began("dive"));
        screen.Goes(0.1);
        screen.Says(new(TuneStage.Finale));
        screen.Goes(0.1);
        On(begins + RageCourse.Begins, screen.Began("finale"));
        Assert.Equal((1, 1), (screen.Times("rage"), screen.Times("dive")));
    }

    /// <summary>Whoever comes into it too late hears nothing of its beats beside hers, but the dive from its first one on.</summary>
    [Fact]
    public void WhoeverComesInTheMiddleOfHerChargeWaitsForTheDive()
    {
        var screen = new Screen();
        screen.SaysBlow(18, TuneStage.Rage, 4);
        screen.Goes(5.9);
        Assert.Equal((0, 0), (screen.Times("rage"), screen.Times("dive")));
        var springs = screen.Now + 0.1;
        screen.Goes(1);
        On(springs, screen.Began("dive"));
    }

    [Fact]
    public void WithoutADiveTheFinaleComesAsSheLands()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Air));
        screen.Goes(20);
        screen.Says(new(TuneStage.Red));
        screen.Goes(5.3);
        Assert.Equal("air", screen.Piece);
        // It was taken back after it had begun: up there it goes on.
        screen.SaysBlow(12);
        screen.Goes(3);
        Assert.Equal("dive", screen.Piece);
        screen.Says(new(TuneStage.Air));
        screen.Goes(2.1);
        Assert.Equal("air", screen.Piece);
        screen.Says(new(TuneStage.Finale));
        var lands = screen.Now;
        screen.Goes(0.1);
        On(lands, screen.Began("finale"));
    }

    [Fact]
    public void WhoeverComesJustBeforeTheBlowHearsNoDiveThatHasNoTimeLeft()
    {
        var screen = new Screen();
        screen.SaysBlow(4);
        screen.Goes(3);
        Assert.Equal("air", screen.Piece);
        Assert.Equal(0, screen.Times("dive"));
    }

    [Fact]
    public void TheSceneHasItsOwnPieceAndHerDeathInItDoesntCutIt()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Held));
        screen.Goes(7);
        screen.Says(new(TuneStage.Finish));
        var begins = screen.Now;
        screen.Goes(FinishTimes.Blow);
        On(begins, screen.Began("win"));
        screen.Says(new(TuneStage.Killed));
        screen.Goes(5);
        Assert.Equal("win", screen.Piece);
        // The fight is taken down while it still rings.
        screen.Says(default);
        screen.Goes(4);
        Assert.Equal("win", screen.Piece);
        Assert.True(screen.Game.Hushed);
        screen.Goes(10);
        Assert.Null(screen.Piece);
        Assert.False(screen.Game.Hushed);
        Assert.Equal((1, 0), (screen.Times("win"), screen.Times("winshort")));
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public void AQuickDeathHasTheShortOneAlsoWhenTheSceneIsSkipped(bool scene)
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Held));
        screen.Goes(7);
        if (scene)
        {
            screen.Says(new(TuneStage.Finish));
            screen.Goes(2);
        }
        screen.Says(new(TuneStage.Killed));
        var dies = screen.Now;
        screen.Goes(30);
        On(dies, screen.Began("winshort"));
        Assert.Equal(1, screen.Times("winshort"));
        Assert.False(screen.Game.Hushed);
        Assert.Empty(screen.Game.Heard);
    }

    [Fact]
    public void WhoeverIsDeadHearsTheOrchestraAloneAndAllOfItOnceTheyStand()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Again, Health: 0.4f));
        screen.Goes(6);
        var from = screen.Began("ground2");
        screen.Says(new(TuneStage.Again, Health: 0.4f, Is: TuneIs.Down));
        screen.Goes(3);
        Assert.Equal("music-ground2-grand", Assert.Single(screen.Game.Heard).Cue);
        Assert.InRange(screen.Game.Loud("music-ground2-grand"), 0.1, 0.5);
        screen.Says(new(TuneStage.Again, Health: 0.4f));
        screen.Goes(1);
        Assert.Equal(3, screen.Game.Heard.Count());
        Assert.Equal(from, screen.Began("ground2"));
    }

    [Fact]
    public void FarAwayItGoesOutAndItComesBack()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Ground));
        screen.Goes(10);
        screen.Says(default);
        screen.Goes(1);
        Assert.True(screen.Game.Hushed);
        // Back while it still goes out: never two of them.
        screen.Says(new(TuneStage.Ground));
        screen.Goes(1);
        Assert.Equal("ground1", screen.Piece);
        Assert.True(screen.Game.MostVoices <= TuneMind.Voices + 1, $"{screen.Game.MostVoices} voices");
        screen.Says(default);
        screen.Goes(4);
        Assert.Empty(screen.Game.Heard);
        Assert.False(screen.Game.Hushed);
        Assert.False(screen.Mind.Any);
    }

    [Fact]
    public void AServerThatSaysNothingMoreIsTheEndOfIt()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Finale));
        screen.Goes(5);
        screen.Goes(Table.Silence + Table.Ends + 0.5, silent: true);
        Assert.Empty(screen.Game.Heard);
        Assert.False(screen.Game.Hushed);
    }

    [Fact]
    public void AGameThatStoodStillGoesOnWithTheSamePiece()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Ground));
        screen.Goes(5);
        screen.Game.Now += 20;
        screen.Goes(4, silent: true);
        int Times() => screen.Game.Began.Count(v => v.Cue == "music-ground1-beat");
        Assert.Equal((1, "ground1"), (Times(), screen.Piece));
        // Longer than the piece itself: it begins anew.
        screen.Game.Now += 70;
        screen.Goes(4);
        Assert.Equal((2, "ground1", false), (Times(), screen.Piece, screen.Game.Heard.Count() > 3));
    }

    [Fact]
    public void SheFliesAwayAndANewFightBeginsWithoutTwoMusics()
    {
        var screen = new Screen();
        for (var fight = 1; fight <= 2; fight++)
        {
            screen.Says(new(TuneStage.Lure));
            screen.Goes(20);
            screen.Says(new(TuneStage.Leaves));
            screen.Goes(3);
            Assert.Equal(("lost", fight), (screen.Piece, screen.Times("lost")));
            screen.Says(default);
            screen.Goes(1);
        }
        screen.Says(new(TuneStage.Lure));
        screen.Goes(4);
        Assert.Equal("lure", screen.Piece);
        Assert.All(screen.Game.Heard, v => Assert.Equal("lure", Game.Piece(v.Cue)));
        Assert.True(screen.Game.MostVoices <= TuneMind.Voices + 1, $"{screen.Game.MostVoices} voices");
    }

    [Fact]
    public void WhoeverComesWhenSheIsLongDeadHearsNothing()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Killed, In: 9));
        screen.Goes(5);
        Assert.Empty(screen.Game.Began);
        Assert.False(screen.Game.Hushed);
    }

    [Fact]
    public void SwitchedOffItIsSilentAtOnceAndTheGamesOwnComesBack()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Ground));
        screen.Goes(5);
        screen.On = false;
        screen.Goes(Table.Stops + 0.1);
        Assert.Empty(screen.Game.Heard);
        Assert.False(screen.Game.Hushed);
        screen.On = true;
        screen.Goes(1.5);
        Assert.Equal("ground1", screen.Piece);
        // Out of the world: no step comes after this.
        screen.Mind.Leaves(screen.Now);
        Assert.False(screen.Game.Hushed);
        Assert.False(screen.Mind.Any);
        screen.Game.Now += Table.Stops + 0.1;
        Assert.Empty(screen.Game.Heard);
    }

    [Fact]
    public void WithoutItsLayersTheOneFilePlaysAndWithoutAnyTheGamesOwnGoesOn()
    {
        var screen = new Screen();
        screen.Game.Files = ["music-ground1", "music-lure-beat"];
        screen.Says(new(TuneStage.Lure));
        screen.Goes(12);
        Assert.Empty(screen.Game.Began);
        Assert.False(screen.Game.Hushed);
        screen.Says(new(TuneStage.Ground));
        screen.Goes(1);
        Assert.Equal("music-ground1", Assert.Single(screen.Game.Heard).Cue);
        screen.Says(new(TuneStage.Ground, Is: TuneIs.Down));
        screen.Goes(2);
        Assert.InRange(screen.Game.Loud("music-ground1"), 0.2, 0.5);
        Assert.True(screen.Game.Hushed);
    }

    [Fact]
    public void ALateFrameAtTheSeamLosesNoPiece()
    {
        var screen = new Screen();
        screen.Says(new(TuneStage.Ground));
        screen.Goes(63.9);
        screen.Game.Now += 1.3;
        screen.Goes(1);
        Assert.Equal((2, "ground1"), (screen.Game.Began.Count(b => b.Cue == "music-ground1-beat"), screen.Piece));
        // From there on it counts from when it really began.
        Assert.InRange(screen.Mind.Now!.Value.In, 0.9, 1.1);
    }

    [Fact]
    public void AnAdminHearsAPieceAndTurnsItsLayersWhereItIs()
    {
        var screen = new Screen();
        Assert.False(screen.Mind.Tries("nothing", 0));
        Assert.True(screen.Mind.Tries("air", 0));
        screen.Goes(5);
        Assert.Equal(("air", 3), (screen.Piece, screen.Game.Heard.Count()));
        var from = screen.Mind.Now!.Value.In;
        Assert.True(screen.Mind.Tries("air", 1 << (int)TuneLayer.Metal));
        screen.Goes(5);
        Assert.Equal("music-air-metal", Assert.Single(screen.Game.Heard).Cue);
        Assert.Equal(from + 5, screen.Mind.Now!.Value.In, 1);
        // One that doesn't loop is heard once, and once more when it is asked for again.
        for (var i = 1; i <= 2; i++)
        {
            Assert.True(screen.Mind.Tries("lost", 0));
            screen.Goes(1);
            Assert.Equal(("lost", i), (screen.Piece, screen.Times("lost")));
            screen.Goes(12);
            Assert.Null(screen.Piece);
        }
        Assert.True(screen.Mind.Tries("held", 0));
        screen.Goes(2);
        Assert.True(screen.Mind.Tries("", 0));
        screen.Goes(4);
        Assert.False(screen.Mind.Any);
        Assert.False(screen.Game.Hushed);
    }

    /// <summary>Everything that can happen in any order: no voice is left over, never more than the game has, and at the end it is still.</summary>
    [Fact]
    public void WhateverComesNothingIsLeftOver()
    {
        var dice = new Random(7);
        for (var game = 0; game < 40; game++)
        {
            var screen = new Screen();
            for (var i = 0; i < 60; i++)
            {
                var stage = (TuneStage)dice.Next((int)TuneStage.SkyLost + 1);
                if (stage == TuneStage.Red) screen.SaysBlow(dice.NextDouble() * 16);
                else screen.Says(new(stage, Health: dice.NextSingle(), Anger: (byte)dice.Next(4), Right: (byte)dice.Next(6), Is: (TuneIs)dice.Next(16)));
                screen.On = dice.Next(12) != 0;
                screen.Goes(dice.NextDouble() * (dice.Next(4) == 0 ? 40 : 3));
                if (screen.Piece is { } piece && Table.Find(piece)!.Loops) Assert.InRange(screen.Game.All.Values.Count(v => v.Ends > screen.Now && Game.Piece(v.Cue) == piece), Table.Find(piece)!.Layers.Count, 2 * Table.Find(piece)!.Layers.Count + 1);
            }
            Assert.True(screen.Game.MostVoices <= TuneMind.Voices + 1, $"game {game}: {screen.Game.MostVoices} voices at once");
            screen.On = true;
            screen.Says(default);
            screen.Goes(35);
            Assert.DoesNotContain(screen.Game.All.Values, v => v.Ends > screen.Now);
            Assert.False(screen.Mind.Any);
            Assert.False(screen.Game.Hushed);
        }
    }

    // ------------------------------------------------------------------------------------------------- the server's side

    private sealed class World : ITuneHost
    {
        internal static readonly EntityId One = new(7), Two = new(8);
        internal readonly Dictionary<EntityId, (WorldPosition At, bool Up)> There = new() { [One] = (new(1000, 100, 2010), true), [Two] = (new(1000, 100, 2300), true) };
        internal readonly Dictionary<EntityId, TuneNow> Rides = [];
        internal TuneNow? Now;
        internal readonly List<(EntityId Player, TuneWord Word)> Told = [];
        public IEnumerable<(EntityId Player, WorldPosition At, bool Up)> Players() => There.Select(p => (p.Key, p.Value.At, p.Value.Up));
        public (TuneNow Now, WorldPosition Bait)? Fight() => Now is { } now ? (now, new(1000, 100, 2000)) : null;
        public TuneNow? Own(EntityId player) => Rides.TryGetValue(player, out var ride) ? ride : null;
        public void Tell(EntityId player, TuneWord word) => Told.Add((player, word));
        internal readonly List<(TuneStage Stage, int Hear)> Noted = [];
        public void Notes(TuneStage stage, int hear) => Noted.Add((stage, hear));
        internal TuneWord Last(EntityId player) => Told.Last(t => t.Player == player).Word;
    }

    [Fact]
    public void ItIsSaidOnEveryChangeAndOnceASecondToWhoeverIsNear()
    {
        var world = new World();
        var says = new TuneSays(world, Table);
        void Goes(double seconds) { for (var i = 0; i < Math.Round(seconds * 20); i++) says.Step(0.05); }
        Goes(5);
        Assert.Empty(world.Told);
        world.Now = new(TuneStage.Ground);
        Goes(10);
        Assert.All(world.Told, t => Assert.Equal(World.One, t.Player));
        Assert.InRange(world.Told.Count, 9, 11);
        Assert.InRange(world.Last(World.One).In, 8.9f, 10.1f);
        // At once, in the very step.
        world.Now = new(TuneStage.Red, Blow: 12.4);
        says.Step(0.05);
        Assert.Equal((TuneStage.Red, 0f, 12.4f), (world.Last(World.One).Stage, world.Last(World.One).In, world.Last(World.One).Blow));
        world.There[World.One] = (world.There[World.One].At, false);
        says.Step(0.05);
        Assert.Equal(TuneIs.Down, world.Last(World.One).Is);
        // The other one comes, and stays a little farther out than where it began.
        world.There[World.Two] = (new(1000, 100, 2000 + Table.Near - 1), true);
        says.Step(0.05);
        Assert.Equal(TuneStage.Red, world.Last(World.Two).Stage);
        world.There[World.Two] = (new(1000, 100, 2000 + Table.Far - 1), true);
        Goes(2);
        Assert.Equal(TuneStage.Red, world.Last(World.Two).Stage);
        world.There[World.Two] = (new(1000, 100, 2000 + Table.Far + 1), true);
        Goes(3);
        Assert.Equal(default, world.Last(World.Two));
        Assert.Single(world.Told, t => t.Player == World.Two && t.Word.Stage == TuneStage.None);
        world.Now = null;
        Goes(3);
        Assert.Equal(default, world.Last(World.One));
        Assert.Single(world.Told, t => t.Player == World.One && t.Word.Stage == TuneStage.None);
        Assert.Equal([(TuneStage.Ground, 1), (TuneStage.Red, 1), (TuneStage.None, 0)], world.Noted);
    }

    [Fact]
    public void ARideOfTheirOwnComesBeforeAFightNearThem()
    {
        var world = new World { Now = new(TuneStage.Ground) };
        var says = new TuneSays(world, Table);
        for (var i = 0; i < 40; i++) says.Step(0.05);
        world.Rides[World.One] = new(TuneStage.SkyRide, Mood: new(Right: 2));
        says.Step(0.05);
        Assert.Equal((TuneStage.SkyRide, 0f, (byte)2), (world.Last(World.One).Stage, world.Last(World.One).In, world.Last(World.One).Right));
        // Thrown off: nothing plays for a moment, also not the fight.
        world.Rides[World.One] = new(TuneStage.Thrown);
        says.Step(0.05);
        Assert.Equal(TuneStage.Thrown, world.Last(World.One).Stage);
        world.Rides.Clear();
        says.Step(0.05);
        Assert.Equal(TuneStage.Ground, world.Last(World.One).Stage);
        Assert.InRange(world.Last(World.One).In, 2f, 2.3f);
        says.Ends();
        Assert.Equal(default, world.Last(World.One));
        says.Ends();
        Assert.Single(world.Told, t => t.Word.Stage == TuneStage.None);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void CallingOffTheFightEndsBothPartsOfTheClimax(bool charging)
    {
        var screen = new Screen();
        screen.SaysBlow(charging ? 26 : 12, charging ? TuneStage.Rage : TuneStage.Red);
        screen.Goes(1);
        Assert.Equal(charging ? "rage" : "dive", screen.Piece);
        screen.Says(default);
        screen.Goes(Table.Ends + 0.2);
        Assert.Empty(screen.Game.Heard);
        Assert.False(screen.Game.Hushed);
    }

    [Fact]
    public void HerChargeIsHeardAsFarOutAsTheRestOfTheFight()
    {
        var world = new World { Now = new(TuneStage.Air) };
        var says = new TuneSays(world, Table);
        says.Step(0.1);
        world.There[World.One] = (new(1000, 100, 2000 + Table.Far - 1), true);
        world.Now = new(TuneStage.Rage, Blow: 26);
        says.Step(0.1);
        says.Step(0.1);
        Assert.Equal(TuneStage.Rage, world.Last(World.One).Stage);
    }

    [Fact]
    public void ADelayedWordKeepsTheOriginalBeatAndCannotUndoSilence()
    {
        var screen = new Screen();
        var word = new TuneWord(TuneStage.Rage, 12, 14) { Sent = 1000 };
        screen.Mind.Hear(word, screen.Now);
        screen.Goes(1.5, silent: true);
        var next = word with { Sent = 1001, In = 13, Blow = 13 };
        screen.Mind.Hear(next, screen.Now);
        screen.Goes(0.25, silent: true);
        screen.Mind.Hear(next, screen.Now);
        screen.Goes(0.5, silent: true);
        On(2, screen.Began("dive"));
        screen.Mind.Hear(new(TuneStage.None) { Sent = 1002 }, screen.Now);
        screen.Mind.Hear(word with { Sent = 1001.5, In = 0, Blow = 26 }, screen.Now);
        screen.Goes(Table.Ends + 0.5, silent: true);
        Assert.False(screen.Game.Hushed);
        screen.Mind.Leaves(screen.Now);
        screen.Mind.Hear(new(TuneStage.Rage, Blow: 26) { Sent = 1 }, screen.Now);
        screen.Goes(0.5, silent: true);
        Assert.Equal("rage", screen.Piece);
    }
}
