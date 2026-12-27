// SPDX-License-Identifier: MIT
// "The dragon is down", on the screen of every hunter: how long it still is, and what one can do. A panel of Kiln's HUD editor. And the signs where one can do it (DownSigns.cs).
#pragma warning disable KILNX033
using System.Globalization;
using Kiln;

namespace WarHorse;

/// <summary>What is on the screen, from one frame to the next. The server says it once a second; in between the seconds run on here.</summary>
internal sealed class HuntDownModel
{
    internal double Alpha { get; private set; }
    internal double Left { get; private set; }
    internal HuntDownView Now { get; private set; }

    internal void Step(HuntDownView said, bool isNew, double seconds)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        if (said.Left > 0)
        {
            Now = said;
            Left = isNew ? said.Left : Math.Max(Left - seconds, 0);
        }
        Alpha = Math.Clamp(Alpha + (said.Left > 0 ? seconds / 0.2 : -seconds / 0.35), 0, 1);
    }
}

internal sealed class HuntDownPainter(Func<string, string> text)
{
    /// <summary>With one line under the title, and with two: whoever has a dragon already reads more.</summary>
    internal const float Width = 560, Short = 104, Height = Short + Row;
    private const float Row = 25;
    /// <summary>With less time than this the bar is red.</summary>
    internal const double Hurry = 8;
    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Groove = Color.FromRgba(0x14130f_cc), Time = Color.FromRgba(0xf3d692_ff), Late = Color.FromRgba(0xe8604c_ff);

    internal void Draw(IWildPen pen, HuntDownModel m)
    {
        pen.Alpha = m.Alpha;
        var lines = Says(m.Now);
        var more = Row * (lines.Length - 1);
        pen.Torn(new(0, 0, Width, Short + more));
        const float edge = 36, room = Width - 2 * edge;
        var late = m.Left < Hurry;
        var seconds = Math.Ceiling(m.Left).ToString(CultureInfo.CurrentCulture) + " s";
        var clock = pen.WidthOf(seconds, 28, true);
        Fits(pen, text(m.Now.Last ? "dragon-hunt/down-last" : "dragon-hunt/down"), edge, 12, 28, true, room - clock - 16);
        pen.Say(seconds, Width - edge - clock, 12, 28, true, late ? Late : Ink);
        for (var i = 0; i < lines.Length; i++) Fits(pen, text(lines[i]), edge, 47 + Row * i, 19, false, room);
        var bar = new Box(edge, 78 + more, room, 9);
        pen.Fill(bar, Groove, 4);
        var left = bar.Width * (float)Math.Clamp(m.Now.Of > 0 ? m.Left / m.Now.Of : 0, 0, 1);
        if (left > 1) pen.Fill(bar with { Width = left }, late ? Late : Time, 4);
    }

    /// <summary>What this player can do with her, line by line.</summary>
    internal static string[] Says(HuntDownView now) => now switch
    {
        { Full: true, Dies: true } => ["dragon-hunt/down-full", "dragon-hunt/down-finish"],
        { Full: true } => ["dragon-hunt/down-full"],
        { Dies: true } => ["dragon-hunt/down-both"],
        _ => ["dragon-hunt/down-climb"],
    };

    /// <summary>Smaller in a language where it doesn't fit.</summary>
    private static void Fits(IWildPen pen, string words, float x, float y, float size, bool bold, float room)
    {
        var fits = Math.Min(size, size * room / Math.Max(1, pen.WidthOf(words, size, bold)));
        pen.Say(words, x, y + (size - fits) / 2, fits, bold, Ink);
    }
}

internal sealed class HuntDownPanel
{
    /// <summary>The server says something every second. After so long without a word it is over here.</summary>
    internal const long SilenceMs = 3500;
    internal const float FromTop = 118;

    private sealed record Heard(HuntDownView Said, long At);

    private readonly HuntDownModel _model = new();
    private readonly HuntDownPainter _painter = new(k => Texts.Local(k));
    private readonly WildPen _pen = new();
    private volatile Heard _heard = new(default, 0);
    private Heard? _drawn;
    private HudPanel? _panel;

    internal void Attach()
    {
        _panel = Hud.Panel("dragon-down", new HudPanelOptions
        {
            Title = Texts.Local("dragon-hunt/down"),
            Width = HuntDownPainter.Width,
            Height = HuntDownPainter.Height,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.TopCenter,
            OffsetY = FromTop,
            PlayHudOnly = true,
            Preview = ui =>
            {
                // As tall as it gets: that much room it needs where one puts it.
                if (_panel is { } panel) _painter.Draw(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), SampleModel(full: true));
            },
        });
        _panel.Visible = false;
        Ui.Frame += Draw;
    }

    internal void Detach()
    {
        Ui.Frame -= Draw;
        _panel?.Dispose();
        _panel = null;
    }

    /// <summary>The server's word (main thread; <see cref="Draw"/> runs on the render thread).</summary>
    internal void Receive(HuntDownView view) => _heard = new(view, Environment.TickCount64);

    /// <summary>Another server, or none.</summary>
    internal void Forget() => _heard = new(default, 0);

    private void Draw(UiDraw ui)
    {
        if (_panel is not { } panel) return;
        var heard = _heard;
        var on = Environment.TickCount64 - heard.At < SilenceMs && !HorseHudPanel.StepsAside(Ui.Screens.Current);
        _model.Step(on ? heard.Said : default, heard != _drawn, ui.DeltaSeconds);
        if (on) _drawn = heard;
        panel.Visible = _model.Alpha > 0;
        if (_model.Alpha <= 0) return;
        if (panel.IsVisible) _painter.Draw(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), _model);
        // Also where a player has put the panel away: without them nobody finds the places.
        if (FilmBars.There || ui.Height <= 0) return;
        var unit = ui.Height / 1080f;
        var pen = _pen.On(ui, 0, 0, unit);
        DownSigns.Paint(pen, DownSigns.Draw(DownSigns.Of(_model.Now), Render.Camera, ui.Width / unit, static k => Texts.Local(k), words => pen.WidthOf(words, DownSigns.Letters, true)),
            _model.Alpha, Environment.TickCount64 % 1_100_000 / 1000.0);
    }

    internal static HuntDownModel SampleModel(double left = 27, bool dies = true, bool full = false, bool last = false)
    {
        var model = new HuntDownModel();
        model.Step(new(left, last ? HuntNumbers.AgainFor : HuntNumbers.MayActFor, dies, full, last), true, 0.25);
        return model;
    }
}
