// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where one finishes a dragon that lies there, and where one climbs on: a player sees it from every side, also with their back to her.</summary>
public sealed class DownSignsTests
{
    private const float Fov = 60 * MathF.PI / 180;
    private static readonly WorldPosition Head = new(1000, 50.79, 2000), Seat = new(1000.9, 52, 1996.5);
    private static readonly HuntDownView Both = new(30, 40, true, false, false, Head, Seat);

    /// <summary>A camera behind a player who stands so far from her head, on that side of it, and looks so far past it.</summary>
    private static RenderCamera Eye(double metres, double side, double past, double up = -12, double behind = 4.5)
    {
        var from = side * Math.PI / 180;
        WorldPosition feet = new(Head.X + metres * Math.Sin(from), 50, Head.Z + metres * Math.Cos(from));
        var turned = Quaternion.CreateFromYawPitchRoll((float)(from + Math.PI + past * Math.PI / 180), (float)(-up * Math.PI / 180), 0);
        var looks = Vector3.Transform(Vector3.UnitZ, turned);
        return new(new(feet.X - looks.X * behind, feet.Y + 1.6 - looks.Y * behind, feet.Z - looks.Z * behind), turned, Fov, distance: (float)behind);
    }

    private static IReadOnlyList<SignDrawn> Draws(HuntDownView now, RenderCamera eye, float wide = 1920, string language = "en")
    {
        var pen = new WildHudTests.Pen();
        return DownSigns.Draw(DownSigns.Of(now), eye, wide, k => Texts.Get(language, k), w => pen.WidthOf(w, DownSigns.Letters, true));
    }

    private static bool Meet(Box a, Box b) => a.X < b.Right - 0.01f && b.X < a.Right - 0.01f && a.Y < b.Bottom - 0.01f && b.Y < a.Bottom - 0.01f;

    [Theory, InlineData("en"), InlineData("de"), InlineData("fr")]
    public void WhereverTheyStandAndLookASignSaysWhereSheCanBeFinished(string language)
    {
        foreach (var wide in new[] { 1440f, 1920f, 2580f })
            foreach (var metres in new[] { 1.6, 3, 8, 20, 60, 119 })
                for (var side = 0; side < 360; side += 30)
                    for (var past = -180; past < 180; past += 15)
                        foreach (var up in new[] { -55.0, -12, 20 })
                        {
                            var here = FormattableString.Invariant($"{language} {wide}: {metres} m, side {side}, past {past}, up {up}");
                            var all = Draws(Both, Eye(metres, side, past, up), wide, language);
                            Assert.Equal(["prompt/finish-it", "prompt/climb-on"], all.Select(s => s.Sign.Key));
                            Box line = new((wide - HuntDownPainter.Width) / 2, HuntDownPanel.FromTop, HuntDownPainter.Width, HuntDownPainter.Height);
                            foreach (var one in all)
                            {
                                var at = DownSigns.All(one);
                                Assert.True(at.X >= 0 && at.Right <= wide && at.Y >= 0 && at.Bottom <= 1080, $"{here}: {one.Sign.Key} is outside, {at}");
                                Assert.False(Meet(at, line), $"{here}: {one.Sign.Key} is on the line that says she is down, {at}");
                            }
                            Assert.False(Meet(DownSigns.All(all[0]), DownSigns.All(all[1])), $"{here}: one is on the other, {all[0].Plate} {all[1].Plate}");
                        }
    }

    [Fact]
    public void TheArrowStandsOverHerHeadOrPointsToTheSideWhereSheIs()
    {
        var alone = Both with { Seat = null };
        // In front of them: over her head, and that is what it points at.
        var eye = Eye(8, 0, 0);
        var one = Assert.Single(Draws(alone, eye));
        Assert.True(eye.Project(Head with { Y = Head.Y + DownSigns.OverHead }, 1920, 1080, out var there, out _));
        Assert.Equal((LeanSign.Back, there), (one.Points, one.Tip));
        Assert.True(one.Plate.Bottom < there.Y && one.Plate.X < there.X && one.Plate.Right > there.X);
        Assert.Equal($"{Texts.Get("en", "prompt/finish-it")}  8 m", one.Words);
        // Beside her head nobody has to know how far.
        Assert.Equal(Texts.Get("en", "prompt/finish-it"), Assert.Single(Draws(alone, Eye(2, 0, 0))).Words);
        // Where the key works the game's own prompt is there, and nothing stands before her face; how one gets on is still to be seen.
        for (var side = 0; side < 360; side += 45)
        {
            Assert.Empty(Draws(alone, Eye(DownSigns.AtHerHead - 0.05, side, 0)));
            Assert.Single(Draws(alone, Eye(DownSigns.AtHerHead + 0.05, side, 0)));
            Assert.Equal(["prompt/climb-on"], Draws(Both, Eye(1, side, 0)).Select(static s => s.Sign.Key));
        }
        // They look past her: she is on the other side.
        foreach (var past in new[] { 70, 100, 150, 179 })
        {
            Assert.Equal((LeanSign.Left, DownSigns.Side), (Draws(alone, Eye(8, 40, past))[0].Points, Draws(alone, Eye(8, 40, past))[0].Tip.X));
            Assert.Equal((LeanSign.Right, 1920 - DownSigns.Side), (Draws(alone, Eye(8, 40, -past))[0].Points, Draws(alone, Eye(8, 40, -past))[0].Tip.X));
        }
        // Without a picture there is no sign.
        Assert.Empty(Draws(alone, default));
    }

    /// <summary>The marks before these were five pixels wide on every screen, and one was looked for over her body for twenty seconds.</summary>
    [Fact]
    public void ItIsAsLargeAsTheTitleOfTheLine()
    {
        var pen = new WildHudTests.Pen();
        DownSigns.Paint(pen, Draws(Both, Eye(8, 0, 0)), 1, 0.3);
        Assert.All(pen.All.Where(d => d.Kind == "words"), w => Assert.InRange(w.Size, 26, 28));
        Assert.Equal(2, pen.All.Count(d => d.Kind == "picture" && d.At is { Width: >= 40, Height: >= 40 }));
    }

    [Fact]
    public void EachReadsOnlyWhatTheyCanDo()
    {
        string[] Keys(HuntDownView now) => [.. DownSigns.Of(now).Select(s => s.Key)];
        Assert.Equal(["prompt/finish-it"], Keys(Both with { Full = true }));
        Assert.Equal(["prompt/climb-on"], Keys(Both with { Dies = false }));
        Assert.Empty(Keys(Both with { Dies = false, Full = true }));
        // It couldn't be offered at her head.
        Assert.Equal(["prompt/climb-on"], Keys(Both with { Head = null }));
        Assert.Empty(Keys(default));
    }
}
