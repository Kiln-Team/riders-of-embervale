// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What whoever aims a harpoon is told: whether she is near enough, where to aim, and what has become of a shot. And what of it is on the screen.</summary>
public sealed class HarpoonAimTests
{
    private static readonly WorldPosition Pivot = new(1000, 200, -500);
    private static HarpoonView View(string does = "Loaded", string chain = "None", ushort shot = 4) => new(0, new(71), new(72), new(73), Pivot, 0.7f)
    {
        Does = Enum.Parse<ThrowerDoes>(does), Chained = Enum.Parse<ChainDoes>(chain), Shot = shot, Taken = true, Own = true, Looks = Vector3.UnitZ,
    };

    private static Vector3 Way(double round, double up) => Vector3.Transform(Vector3.UnitZ, Turned(round, up));
    private static Quaternion Turned(double round, double up) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(round * Math.PI / 180)) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-up * Math.PI / 180));

    /// <summary>Strips over the clearing past a thrower, as she flies them: so far aside, so high, 24 metres a second.</summary>
    public static TheoryData<float, float> Strips => new() { { 6, 14 }, { 15, 14 }, { -25, 18 }, { 35, 12 }, { -12, 30 } };

    /// <summary>All the way over: whenever her place is near enough a look to the middle of the ring holds her, and so does every other inside the ring; one that goes where she was a second ago doesn't.</summary>
    [Theory, MemberData(nameof(Strips))]
    public void WhoeverAimsIntoTheRingHitsHer(float aside, float high)
    {
        var (goes, turn) = (new Vector3(0, 0, 24), Quaternion.Identity);
        var (reached, held, too) = (0, 0, 0);
        for (var z = -70f; z < 70; z += 1)
        {
            Vector3 her = new(aside, high, z);
            var lead = HarpoonLead.Of(-Vector3.UnitZ, her, turn, goes);
            if (lead.Reach == HarpoonReach.TooFar)
            {
                too++;
                Assert.True(lead.Metres > ChainNumbers.BoltFar);
                if (lead.Looks is { } far) Assert.Equal(-1, ChainPicture.Would(far, her, turn, goes));
                continue;
            }
            // So steep the thrower doesn't turn.
            if (lead.Looks is not { } looks) continue;
            reached++;
            Assert.InRange(looks.Length(), 0.999, 1.001);
            // At the very end of the chain not every other bolt of the ring is long enough.
            if (lead.Metres > ChainNumbers.BoltFar - 2) continue;
            Assert.Equal(HarpoonReach.Holds, HarpoonLead.Of(looks, her, turn, goes).Reach);
            if (HarpoonLead.Of(looks, her - goes, turn, goes).Looks is { } late && Vector3.Dot(late, looks) < 0.9f) Assert.Equal(-1, ChainPicture.Would(late, her, turn, goes));
            // The ring as it is drawn, for an eye that looks at its middle.
            var wide = Math.Atan(HarpoonPainter.Ring(lead.Metres, ChainNumbers.SeesOpen) * Math.Tan(ChainNumbers.SeesOpen * Math.PI / 360) / 540);
            var eye = Turned(Math.Atan2(looks.X, looks.Z) * 180 / Math.PI, Math.Asin(looks.Y) * 180 / Math.PI);
            for (var i = 0; i < 12; i++)
            {
                var (sin, cos) = Math.SinCos(i * Math.Tau / 12);
                var other = Vector3.Transform(new((float)(sin * Math.Sin(wide)), (float)(cos * Math.Sin(wide)), (float)Math.Cos(wide)), eye);
                held++;
                Assert.True(ChainPicture.Would(other, her, turn, goes) >= 0, $"{her}, {lead.Metres:0} m: {i} of 12 on the ring goes past her");
            }
        }
        Assert.True(reached > 50 && held > 500 && too > 20, $"{reached} {held} {too}");
    }

    [Fact]
    public void TheLeadIsShownWhereItIsInThePicture()
    {
        const float wide = 1920;
        var eye = Turned(40, 20);
        // Straight ahead: the middle.
        var (at, inside) = HarpoonLead.On(eye, 58, Way(40, 20), wide);
        Assert.True(inside);
        Assert.InRange((at - new Vector2(960, 540)).Length(), 0, 0.5);
        // To the right of it and over it.
        (at, inside) = HarpoonLead.On(eye, 58, Way(50, 27), wide);
        Assert.True(inside && at.X > 1050 && at.Y < 480);
        // Out of the picture it is on the edge of that side, also of what is behind them.
        foreach (var (round, up, side) in new[] { (130, 20, 1), (-50, 20, -1), (215, 10, 1), (225, 10, -1), (40, 85, 0), (40, -40, 0), (220, -20, 2) })
        {
            (at, inside) = HarpoonLead.On(eye, 58, Way(round, up), wide);
            Assert.False(inside);
            Assert.InRange(at.X, 0, wide);
            Assert.InRange(at.Y, 0, 1080);
            if (side is 1 or -1) Assert.True(Math.Sign(at.X - 960) == side && Math.Abs(at.X - 960) > 800, $"{round} {up}: {at}");
            if (side == 0) Assert.Equal(up > 20, at.Y < 540);
        }
    }

    // --------------------------------------------------------------------------------------------- what has become of a shot

    [Fact]
    public void TheServerAnswerSurvivesTheTransportAndNoDistanceIsInvented()
    {
        foreach (var came in Enum.GetValues<HarpoonCame>())
        {
            var reply = new HarpoonReply(came, came == HarpoonCame.TooFar ? 52.4f : came == HarpoonCame.Missed ? 6.8f : 0);
            var w = new NetWriter();
            reply.Encode(w);
            var r = new NetReader([.. w.ToArray(), 0, 0, 0]);
            Assert.Equal(reply, HarpoonReply.Decode(ref r));
        }
        Assert.Equal("Missed", HarpoonShot.Words(HarpoonCame.Missed, 0, (key, args) => Texts.Get("en", key, args)));
    }

    [Theory]
    [InlineData(1280, 720, 32, 16f / 9)]
    [InlineData(1920, 1080, 58, 16f / 9)]
    [InlineData(3440, 1440, 85, 3440f / 1440)]
    [InlineData(5120, 1440, 58, 32f / 9)]
    [InlineData(3840, 2160, 72, 2.35f)]
    [InlineData(1024, 768, 48, 4f / 3)]
    public void RingAgreesWithKilnsOwnProjection(float width, float height, float degrees, float aspect)
    {
        var turn = Turned(121, 67);
        CameraVisualSnapshot frame = new(new(Pivot, turn), degrees, aspect, 0.1f, 1000, 1, 1, 1, TimeSpan.Zero);
        foreach (var direction in new Vector3[] { Vector3.UnitZ, new(0.16f, 0.1f, 1), new(-0.14f, -0.12f, 1) })
        {
            var way = Vector3.Transform(direction, turn);
            WorldPosition at = new(Pivot.X + 30 * way.X, Pivot.Y + 30 * way.Y, Pivot.Z + 30 * way.Z);
            var on = frame.Project(at, default, new(width, height));
            Assert.True(on.OnScreen);
            var ring = HarpoonLead.On(turn, degrees, way, width * 1080 / height, aspect);
            Assert.True(ring.Inside);
            Assert.InRange(Vector2.Distance(ring.At * (height / 1080), on.Pixel!.Value), 0, 0.05f);
        }
    }

    [Fact]
    public void NoHarpoonControlsOverAMenuMapOrChat()
    {
        var play = new GameScreen(GameUiState.Play, HudScreen.InGame, ScreenKind.InGame, 0, null, 0, 1);
        Assert.True(HarpoonPanel.Playing(play));
        foreach (var kind in new[] { ScreenKind.Map, ScreenKind.Chat, ScreenKind.Loading, ScreenKind.PauseMenu, ScreenKind.Inventory, ScreenKind.MainMenu })
            Assert.False(HarpoonPanel.Playing(play with { Kind = kind }));
        Assert.False(HarpoonPanel.Playing(play with { Hud = HudScreen.NoUi }));
        Assert.False(HarpoonPanel.Playing(play with { PopupOpen = true }));
    }

    [Fact]
    public void TheWordsAreThereInEveryLanguage()
    {
        foreach (var language in new[] { "en", "de", "fr" })
        {
            string Says(HarpoonCame came, double metres = 7.4) => HarpoonShot.Words(came, metres, (key, args) => Texts.Get(language, key, args));
            var all = Enum.GetValues<HarpoonCame>().Select(came => Says(came)).Append(Says(HarpoonCame.Missed, double.PositiveInfinity)).ToList();
            Assert.Equal(all.Count, all.Distinct().Count());
            Assert.All(all, words => Assert.True(words.Length is > 3 and < 60 && !words.Contains('/') && !words.Contains('{'), words));
            Assert.Contains("7", Says(HarpoonCame.Missed));
            // What is out of reach is never said to be as far as the chain is long.
            Assert.Contains("49", Says(HarpoonCame.TooFar, 48.2));
            Assert.Contains("48", Says(HarpoonCame.TooFar, 61));
            Assert.Contains("63", Texts.Get(language, "harpoon/out-of-reach", "63"));
        }
    }

    // --------------------------------------------------------------------------------------------- on the screen

    private static HarpoonModel Shows(HarpoonReach reach, double metres, HarpoonView? view = null, double does = 5)
    {
        var model = new HarpoonModel();
        for (var i = 0; i < 60; i++) model.Step(view ?? View(), does, false, new(reach, metres, Vector3.UnitZ, new(0, 0, (float)metres)), Pivot, false, 1 / 60.0);
        return model;
    }

    private static List<WildHudTests.Drawn> Drawn(HarpoonModel model, Action<HarpoonPainter, WildHudTests.Pen> what)
    {
        var pen = new WildHudTests.Pen();
        what(new HarpoonPainter(static (key, args) => Texts.Get("en", key, args)), pen);
        return pen.All;
    }

    /// <summary>The mark in the middle is another one each time, in its shape and in its color: too far, near enough, and a bolt would hold her now. And how far she is stands under it.</summary>
    [Fact]
    public void TheMiddleSaysWhetherSheIsInReachAndWouldBeHit()
    {
        List<WildHudTests.Drawn> Middle(HarpoonModel model) => Drawn(model, (painter, pen) => painter.Middle(pen, model, 960, 540));
        var (far, near, holds) = (Middle(Shows(HarpoonReach.TooFar, 63)), Middle(Shows(HarpoonReach.Near, 41)), Middle(Shows(HarpoonReach.Holds, 41)));
        Assert.Equal("Too far: 63 m", Assert.Single(far, d => d.Kind == "words").Words);
        Assert.Equal("41 m", Assert.Single(near, d => d.Kind == "words").Words);
        List<WildHudTests.Drawn> Marks(List<WildHudTests.Drawn> all) => [.. all.Where(d => d.Kind == "fill" && d.Alpha > 0.05)];
        // A dot; a dot and four lines; and those longer, thicker and closer to it. Each with its dark edge.
        Assert.Equal((2, 10, 10), (Marks(far).Count, Marks(near).Count, Marks(holds).Count));
        Assert.Equal(3, new[] { far, near, holds }.Select(all => Marks(all)[1].Color).Distinct().Count());
        Assert.True(Marks(holds)[3].At.Width > Marks(near)[3].At.Width * 1.3 && Marks(holds)[3].At.Height > Marks(near)[3].At.Height * 1.5);
        Assert.True(Marks(holds)[3].At.Right > Marks(near)[3].At.Right + 3);
        // While it is wound there is a bar, and no mark that says it would hold.
        var winds = Middle(Shows(HarpoonReach.Holds, 41, View("Rewinds", "Falls"), 0.65));
        Assert.Equal(4, Marks(winds).Count);
        Assert.InRange(Marks(winds)[3].At.Width / HarpoonPainter.BarWide, 0.45, 0.55);
        // She isn't there at all: only the dot.
        var none = new HarpoonModel();
        for (var i = 0; i < 60; i++) none.Step(View(), 5, false, null, null, false, 1 / 60.0);
        Assert.Equal(2, Middle(none).Count);
    }

    [Fact]
    public void TheRangeWarningStandsOutBeforeTheShotInEveryLanguage()
    {
        foreach (var (language, expected) in new[] { ("en", "Too far: 98 m"), ("de", "Zu weit: 98 m"), ("fr", "Trop loin : 98 m") })
        {
            var painter = new HarpoonPainter((key, args) => Texts.Get(language, key, args));
            var pen = new WildHudTests.Pen();
            var far = Shows(HarpoonReach.TooFar, 98, View("Winds", "None"), 0.6);
            painter.Middle(pen, far, 960, 540);
            var warning = Assert.Single(pen.All, d => d.Kind == "words");
            var backing = Assert.Single(pen.All, d => d.Kind == "torn").At;
            Assert.Equal(expected, warning.Words);
            Assert.True(warning.Bold && warning.Size >= 24 && warning.Alpha == 1);
            Assert.Equal(960, warning.At.X + warning.At.Width / 2, 0.01f);
            Assert.True(backing.X < warning.At.X && backing.Right > warning.At.Right && backing.Y <= warning.At.Y && backing.Bottom >= warning.At.Bottom);
            Assert.True(backing.Y > pen.All.Where(d => d.Kind == "fill").Max(d => d.At.Bottom));
            Assert.True(backing.Bottom < 540 + HarpoonPainter.WordBelow);
            pen.All.Clear();
            painter.Middle(pen, Shows(HarpoonReach.Near, 40), 960, 540);
            Assert.DoesNotContain(pen.All, d => d.Kind == "torn");
            Assert.Equal("40 m", Assert.Single(pen.All, d => d.Kind == "words").Words);
        }
    }

    [Fact]
    public void TheRingIsRoundThePlaceToAimAtAndAnArrowSaysWhereSheIs()
    {
        var model = Shows(HarpoonReach.Near, 41);
        var ring = Drawn(model, (painter, pen) => painter.Lead(pen, model, (new(1200, 400), true), new Vector2(1000, 410), 40, 960));
        Assert.All(ring, d => Assert.Equal("fill", d.Kind));
        // Round it, and a line of dots from her to it.
        Assert.Equal(40, ring.Count(d => Math.Abs((new Vector2(d.At.X + d.At.Width / 2, d.At.Y + d.At.Height / 2) - new Vector2(1200, 400)).Length() - 40) < 0.1));
        Assert.Contains(ring, d => d.At.X is > 1010 and < 1100 && Math.Abs(d.At.Y - 408) < 6);
        var out_ = Drawn(model, (painter, pen) => painter.Lead(pen, model, (new(1830, 500), false), null, 40, 960));
        Assert.Equal(("picture", WildHudPainter.ArrowOf(LeanSign.Right)), (Assert.Single(out_).Kind, out_[0].Words));
        // Out of reach it is much fainter.
        var far = Shows(HarpoonReach.TooFar, 70);
        Assert.True(Drawn(far, (painter, pen) => painter.Lead(pen, far, (new(1200, 400), true), null, 40, 960))[1].Alpha < ring[1].Alpha / 2);
        // As wide as four metres where she is.
        Assert.Equal(2 * 540 / Math.Tan(29 * Math.PI / 180) / 40, HarpoonPainter.Ring(40, 58), 0.1);
    }

    [Fact]
    public void WhatHasBecomeOfAShotIsReadAndGoesAwayAgain()
    {
        var model = Shows(HarpoonReach.Holds, 30);
        List<WildHudTests.Drawn> Word() => Drawn(model, (painter, pen) => painter.Word(pen, model, 960, 540));
        Assert.Empty(Word());
        model.Says(HarpoonCame.Hit, 0);
        model.Step(View("Holds", "Snaps", 5), 0.1, false, null, null, false, 0.2);
        Assert.Equal("Hit! The chain holds the dragon.", Assert.Single(Word(), d => d.Kind == "words").Words);
        Assert.True(Word().Count > 40);
        model.Says(HarpoonCame.Missed, 6.6);
        // They have been thrown off: it is there all the same.
        for (var i = 0; i < 60; i++) model.Step(null, 0, false, null, null, false, 1 / 60.0);
        Assert.Equal(0, model.Alpha);
        Assert.Equal(("Missed by 7 m", 1.0), (Assert.Single(Word()).Words, Word()[0].Alpha));
        for (var i = 0; i < 60; i++) model.Step(null, 0, false, null, null, false, 1 / 60.0);
        Assert.Empty(Word());
        Assert.Null(model.Word);
    }

    /// <summary>The line in the log would have said it: their mouse turned them by so much, and the picture by a third of it.</summary>
    [Fact]
    public void TheLogSaysHowFastThePictureTurned()
    {
        var use = new HarpoonUse(1, 100);
        for (var t = 0.0; t <= 2; t += 0.01) use.Sees(Way(90 * t, 0), t > 0.3, 100 + t);
        Assert.Matches(@"^thrower 1: the picture turned 1(7[5-9]|80) degrees in 2\.0 s, (89|90|91) a second at the most; it hung on their shoulder from 0\.3 s on$", use.Line(102));
        Assert.EndsWith("it was the game's own view all the time", new HarpoonUse(0, 100).Line(101), StringComparison.Ordinal);
    }

    [Fact]
    public void AtTheEdgesTheWholeMarkClearsTheBossAndKeys()
    {
        foreach (var up in new[] { 20, 23, 30, -14, -16, -20 })
        {
            var (at, inside) = HarpoonLead.On(Quaternion.Identity, 58, Way(0, up), 1920, radius: HarpoonPainter.RingMost);
            var edge = inside ? HarpoonPainter.RingMost + 4 : 20;
            Assert.InRange(at.Y, 26 + DragonBossPainter.Height + edge, 1080 - HarpoonPainter.KeysFromBottom - edge);
        }
    }

    [Fact]
    public void AClickDuringABusyReadCanUseOnlyTheLastPictureOfThisGunner()
    {
        var use = new HarpoonUse(1, 100);
        use.Sees(Vector3.UnitX, true, 100);
        use.Sees(Vector3.UnitZ, true, 100.01);
        Assert.Equal(Vector3.UnitZ, use.Last(1, 100.02));
        Assert.Null(use.Last(0, 100.02));
        Assert.Null(use.Last(1, 100.07));
    }

    [Fact]
    public void NoGoldOrWrongDistanceWhenSheIsSuddenlyTooFar()
    {
        var model = Shows(HarpoonReach.Holds, 47);
        model.Step(View(), 5, false, new(HarpoonReach.TooFar, 49, Vector3.UnitZ, default), null, false, 1 / 60.0);
        Assert.Equal(0, model.Holds);
        Assert.Equal("Too far: 49 m", Assert.Single(Drawn(model, (p, pen) => p.Middle(pen, model, 960, 540)), d => d.Kind == "words").Words);
    }
}
