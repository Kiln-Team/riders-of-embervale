// SPDX-License-Identifier: MIT
// How far an animal has gathered itself for its great leap (Leaping), for its rider's eyes: a bar that fills as long as they hold Jump. The server says when it begins and what became of it; in between
// the rider's own game counts, so that the bar runs as smoothly as their picture.
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

/// <summary>Server to rider.</summary>
/// <param name="Share">How much of the whole leap it has now (<see cref="HorseHudMessage.Pack"/>). Once it is over: what it left the ground with, and 0 if nothing came of it.</param>
/// <param name="Most">More than this its breath doesn't give now.</param>
/// <param name="Seconds">Until it has all of it; 0: it is over.</param>
internal sealed record MountCharge(byte Share, byte Most, float Seconds) : INetMessage<MountCharge>
{
    public void Encode(NetWriter w) => w.Byte(Share).Byte(Most).Single(Seconds);
    public static MountCharge Decode(ref NetReader r) => new(r.Byte(), r.Byte(), r.Single());
}

/// <summary>What is on the rider's screen of it, from one frame to the next.</summary>
internal sealed class ChargeModel
{
    /// <summary>Seconds: how fast it comes, how long it stays once it has left the ground, and how fast it goes.</summary>
    internal const double FadeIn = 0.08, Stays = 0.25, FadeOut = 0.25, GlowIn = 0.1;

    private sealed record Heard(MountCharge Said, long At);

    private volatile Heard _heard = new(new(0, 0, 0), 0);
    private Heard? _shown, _past;
    private double _since, _from;

    internal double Alpha { get; private set; }
    /// <summary>How full it is, and how full it can get: 0 to 1.</summary>
    internal double Share { get; private set; }
    internal double Most { get; private set; } = 1;
    /// <summary>1 once it is full: longer brings nothing more.</summary>
    internal double Glow { get; private set; }

    /// <summary>The server's word (main thread; <see cref="Step"/> runs on the render thread).</summary>
    internal void Hears(MountCharge said, long now) => _heard = new(said, now);

    /// <param name="rides">They sit on one that leaps. Else nothing is there, and what was said before counts for nothing.</param>
    internal void Step(double seconds, long now, bool rides)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        var heard = _heard;
        var said = heard.Said;
        var goes = said.Seconds > 0 && float.IsFinite(said.Seconds);
        if (!rides)
        {
            (_past, Alpha, Glow, Share) = (heard, 0, 0, 0);
            return;
        }
        if (ReferenceEquals(heard, _past)) return;
        // Counted by the frames from here on: the clock that every program has goes in steps one can see.
        if (!ReferenceEquals(heard, _shown)) (_shown, _since, _from) = (heard, Math.Clamp((now - heard.At) / 1000.0, 0, 1), HorseHudMessage.Unpack(said.Share));
        else _since += seconds;
        if (goes)
        {
            Most = HorseHudMessage.Unpack(said.Most);
            Share = Math.Min(Most, _from + (1 - _from) * Math.Min(1, _since / said.Seconds));
        }
        else if (_from > 0) Share = _from;
        var there = goes || _from > 0 && _since < Stays;
        Alpha = Toward(Alpha, there ? 1 : 0, seconds / (there ? FadeIn : FadeOut));
        Glow = Toward(Glow, Share >= Most ? 1 : 0, seconds / GlowIn);
    }

    private static double Toward(double from, double to, double step) => from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);
}

internal static class ChargeMark
{
    internal const float Width = 260, Height = 34;
    private const float Side = 22, High = 10;
    private const int Steps = 26;
    private static readonly Color Groove = Color.FromRgba(0x14130f_cc), From = Color.FromRgba(0xb98f4c_ff), To = Color.FromRgba(0xf3d692_ff), Whole = Color.FromRgba(0xfffbec_ff), Never = Color.FromRgba(0xe8604c_66);

    internal static void Paint(IWildPen pen, ChargeModel m)
    {
        var bar = new Box(Side, (Height - High) / 2, Width - 2 * Side, High);
        pen.Alpha = m.Alpha;
        pen.Torn(new(0, 0, Width, Height));
        // Full: an edge of light round it.
        if (m.Glow > 0)
        {
            pen.Alpha = m.Alpha * m.Glow;
            pen.Fill(new(bar.X - 2, bar.Y - 2, bar.Width + 4, bar.Height + 4), Whole, 2);
            pen.Alpha = m.Alpha;
        }
        pen.Fill(bar, Groove with { A = (byte)(Groove.A + (255 - Groove.A) * m.Glow) });
        var most = bar.Width * (float)m.Most;
        if (m.Most < 1) pen.Fill(new(bar.X + most, bar.Y, bar.Width - most, bar.Height), Never);
        var full = bar.Width * (float)m.Share;
        for (var i = 0; i < Steps && full > 0.5f; i++)
            pen.Fill(new(bar.X + full * i / Steps, bar.Y, full / Steps + 0.5f, bar.Height), HorseHudColors.Mix(HorseHudColors.Mix(From, To, (i + 0.5) / Steps * m.Share), Whole, 0.6 * m.Glow));
        if (full > 2) pen.Fill(new(bar.X + full - 2, bar.Y - 1.5f, 3, bar.Height + 3), Whole, 1);
    }
}

internal sealed class ChargePanel
{
    /// <summary>In the middle, over the game's hotbar and under the animal.</summary>
    internal const float FromBottom = 250;

    private readonly ChargeModel _model = new();
    private readonly WildPen _pen = new();
    private volatile bool _rides;
    private long _said;
    private HudPanel? _panel;
    private ChargeModel? _sample;

    internal void Attach()
    {
        _panel = Hud.Panel("mount-leap", new HudPanelOptions
        {
            Title = Texts.Local("hud/leap"),
            Width = ChargeMark.Width,
            Height = ChargeMark.Height,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomCenter,
            OffsetY = -FromBottom,
            PlayHudOnly = true,
            Preview = Sample,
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

    /// <summary>How the animal on this player's screen is.</summary>
    internal void Hears(HorseHudMessage said) => (_said, _rides) = (Environment.TickCount64, said.Mode == HorseHudMode.Riding && Mounts.Of(said.Livery).Leaps is not null);
    internal void Hears(MountCharge said) => _model.Hears(said, Environment.TickCount64);
    /// <summary>Another server: nothing the one before said is true any more.</summary>
    internal void Forget() => _rides = false;

    private void Draw(UiDraw ui)
    {
        if (_panel is not { } panel) return;
        var now = Environment.TickCount64;
        _model.Step(ui.DeltaSeconds, now, _rides && now - Volatile.Read(ref _said) < HorseHudPanel.SilenceMs && !HorseHudPanel.StepsAside(Ui.Screens.Current));
        panel.Visible = _model.Alpha > 0;
        if (_model.Alpha > 0 && panel.IsVisible) ChargeMark.Paint(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), _model);
    }

    private void Sample(UiDraw ui)
    {
        if (_panel is not { } panel) return;
        if (_sample is null)
        {
            _sample = new();
            _sample.Hears(new(HorseHudMessage.Pack(0.6), HorseHudMessage.Full, 60), 0);
            for (var i = 0; i < 4; i++) _sample.Step(0.05, 0, rides: true);
        }
        ChargeMark.Paint(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), _sample);
    }
}
