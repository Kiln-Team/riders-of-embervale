// SPDX-License-Identifier: MIT
// The dragon's name and health at the top of the screen, with marks where the fight changes (HuntNumbers.UpAt, WeakAt); under that, what she is at. A panel of Kiln's HUD editor.
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

/// <summary>What is on the screen, from one frame to the next.</summary>
internal sealed class DragonBossModel
{
    /// <summary>Seconds in which what was taken of her is still shown beside what is left.</summary>
    private const double Lingers = 0.6;

    internal double Alpha { get; private set; }
    internal float Share { get; private set; }
    /// <summary>Where the bar stood a moment ago: the pale part behind it.</summary>
    internal float Before { get; private set; }
    /// <summary>What she is at. It stays while the bar fades.</summary>
    internal DragonBossSays Says { get; private set; }

    internal void Step(DragonBossView? said, double seconds)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        if (said is { Shows: true, Sound: true } now)
        {
            // One that begins, or she is whole again: nothing was taken.
            if (Alpha <= 0 || now.Share > Before) Before = now.Share;
            (Share, Says) = (now.Share, now.Says);
            Before = Math.Max(Share, Before - (float)(seconds / Lingers * Math.Max(Before - Share, 0.05f)));
        }
        Alpha = Math.Clamp(Alpha + (said is { Shows: true } ? seconds / 0.4 : -seconds / 0.6), 0, 1);
    }
}

internal sealed class DragonBossPainter(Func<string, string> text)
{
    internal const float Width = 720, Height = 84, Bar = 16, BarTop = 42, Under = 64;
    internal static readonly IReadOnlyList<float> Marks = [(float)HuntNumbers.WeakAt, .. HuntNumbers.UpAt.Reverse().Select(static at => (float)at)];
    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Groove = Color.FromRgba(0x14130f_e0), Edge = Color.FromRgba(0x8a7a55_ff), Left = Color.FromRgba(0xb8362c_ff),
        Light = Color.FromRgba(0xe05a44_ff), Taken = Color.FromRgba(0xf3d692_c0), Mark = Color.FromRgba(0xfffbec_d0);

    /// <summary>Her name, in the game's own lettering for a boss where Kiln has it.</summary>
    internal void Name(UiDraw ui, float middle, float top, float unit, double alpha)
    {
        var words = text("dragon-boss/name");
        var ink = Ink.WithAlpha((byte)Math.Round(255 * alpha));
        if (UiGameLook.Available)
        {
            // The game's own size for it. It takes no fading, so it comes and goes with half of the bar's.
            if (alpha >= 0.5) ui.StyledText(middle, top, words, GameTextStyle.BossName, 0, TextAlign.Center, UiLayer.Background);
            return;
        }
        words = words.ToUpperInvariant();
        ui.DrawText(UiLayer.Background, middle - ui.MeasureText(words, 26 * unit).Width / 2, top, words, ink, 26 * unit);
    }

    /// <summary>The line of i18n for what she is at; null: none.</summary>
    internal static string? Line(DragonBossSays says) => says switch
    {
        DragonBossSays.Netted => "dragon-boss/netted", DragonBossSays.Loose => "dragon-boss/loose", DragonBossSays.InTheAir => "dragon-boss/air",
        DragonBossSays.Rage => "dragon-boss/rage", DragonBossSays.Dazed => "dragon-boss/dazed", DragonBossSays.Down => "dragon-boss/down", _ => null,
    };

    /// <summary>What she is at, under the bar; her rage in the bar's own red.</summary>
    internal void Doing(UiDraw ui, float middle, float top, float unit, DragonBossModel m)
    {
        if (Line(m.Says) is not { } key) return;
        var words = text(key);
        var alpha = (byte)Math.Round(255 * m.Alpha);
        float size = 18 * unit, left = middle - ui.MeasureText(words, size).Width / 2, at = top + Under * unit;
        // A dark edge: it stands against the sky.
        ui.DrawText(UiLayer.Background, left + unit, at + unit, words, Groove.WithAlpha(alpha), size);
        ui.DrawText(UiLayer.Background, left, at, words, (m.Says == DragonBossSays.Rage ? Light : Ink).WithAlpha(alpha), size);
    }

    internal void Draw(IWildPen pen, DragonBossModel m)
    {
        pen.Alpha = m.Alpha;
        var bar = new Box(0, BarTop, Width, Bar);
        pen.Fill(new(bar.X - 3, bar.Y - 3, bar.Width + 6, bar.Height + 6), Edge, 4);
        pen.Fill(bar, Groove, 2);
        if (m.Before > m.Share) pen.Fill(bar with { Width = bar.Width * m.Before }, Taken, 2);
        if (m.Share > 0)
        {
            pen.Fill(bar with { Width = bar.Width * m.Share }, Left, 2);
            pen.Fill(new(bar.X, bar.Y, bar.Width * m.Share, bar.Height * 0.35f), Light, 2);
        }
        // Over the bar and a little beyond it, so that they are seen on a full one and on an empty one.
        foreach (var at in Marks) pen.Fill(new(bar.Width * at - 1, bar.Y - 5, 2, bar.Height + 10), Mark);
    }
}

internal sealed class DragonBossPanel
{
    /// <summary>The server says something at least once a second. After so long without a word it is over here.</summary>
    internal const long SilenceMs = 3000;
    /// <summary>Where the game's compass is: it goes away for as long as her name stands there.</summary>
    private const float FromTop = 26;

    private sealed record Heard(DragonBossView Said, long At);

    private readonly DragonBossModel _model = new();
    private readonly DragonBossPainter _painter = new(k => Texts.Local(k));
    private readonly WildPen _pen = new();
    private volatile Heard _heard = new(default, 0);
    private HudPanel? _panel;
    private IDisposable? _compass;

    /// <summary>A dragon fights near this player now: their camera gives her room.</summary>
    internal bool GivesRoom => Now is { Shows: true, Room: true };

    private DragonBossView? Now => _heard is { } heard && Environment.TickCount64 - heard.At < SilenceMs ? heard.Said : null;

    internal void Attach()
    {
        _panel = Hud.Panel("dragon-boss", new HudPanelOptions
        {
            Title = Texts.Local("dragon-boss/name"),
            Width = DragonBossPainter.Width,
            Height = DragonBossPainter.Height,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.TopCenter,
            OffsetY = FromTop,
            PlayHudOnly = true,
            Preview = ui =>
            {
                if (_panel is { } panel) Paint(ui, panel, SampleModel());
            },
        });
        _panel.Visible = false;
        Ui.Frame += Draw;
    }

    internal void Detach()
    {
        Ui.Frame -= Draw;
        Forget();
        _panel?.Dispose();
        _panel = null;
    }

    /// <summary>The server's word (main thread; <see cref="Draw"/> runs on the render thread).</summary>
    internal void Receive(DragonBossView view)
    {
        _heard = new(view, Environment.TickCount64);
        Hides(view.Shows);
    }

    /// <summary>Another server, or none.</summary>
    internal void Forget()
    {
        _heard = new(default, 0);
        Hides(false);
    }

    /// <summary>One step of the player's game: the compass comes back also when the server just stops saying anything.</summary>
    internal void Step()
    {
        if (_compass is not null && Now is not { Shows: true }) Hides(false);
    }

    private void Hides(bool away)
    {
        if (away == (_compass is not null)) return;
        if (!away)
        {
            _compass!.Dispose();
            _compass = null;
            return;
        }
        try { if (Ui.GameHud.PartsAvailable) _compass = Ui.GameHud.Hide(GameHudPart.Compass); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }  // it stays, and the name stands over it
    }

    private void Draw(UiDraw ui)
    {
        if (_panel is not { } panel) return;
        var said = HorseHudPanel.StepsAside(Ui.Screens.Current) ? null : Now;
        _model.Step(said, ui.DeltaSeconds);
        panel.Visible = _model.Alpha > 0;
        if (_model.Alpha > 0 && panel.IsVisible) Paint(ui, panel, _model);
    }

    private void Paint(UiDraw ui, HudPanel panel, DragonBossModel model)
    {
        _painter.Draw(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), model);
        _painter.Name(ui, panel.Rect.X + panel.Rect.Width / 2, panel.Rect.Y, panel.Scale, model.Alpha);
        _painter.Doing(ui, panel.Rect.X + panel.Rect.Width / 2, panel.Rect.Y, panel.Scale, model);
    }

    internal static DragonBossModel SampleModel(float share = 0.62f)
    {
        var model = new DragonBossModel();
        for (var i = 0; i < 4; i++) model.Step(new(share, true, true, DragonBossSays.Loose), 0.25);
        return model;
    }
}
