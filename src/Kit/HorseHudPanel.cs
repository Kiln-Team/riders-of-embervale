// SPDX-License-Identifier: MIT
// The horse's place on the screen: a panel of Kiln's HUD editor in the lower left, which the player moves, sizes and hides there. It shows
// what the server said last, and goes when the server says so, says nothing for a while, or a menu is open.
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

internal sealed class HorseHudPanel
{
    /// <summary>Where it comes in, in units of a screen 1080 high: from the left, and above the lower edge. Under it stay Kiln's lines and messages
    /// and the bars of other mods' pets, which begin at 0.72 of the height; the hotbar and its key hint begin farther right.</summary>
    internal const float FromLeft = 34, FromBottom = 312;
    /// <summary>The server says everything again every <see cref="HorseHudServer.AgainEvery"/> seconds. After this it is gone.</summary>
    internal const long SilenceMs = 6000;
    /// <summary>It makes room for the game's own things by this much at most, in the same units: it belongs in this corner.</summary>
    internal const float MostLift = 160;
    private const long LookAroundMs = 1500;

    private sealed record Heard(HorseHudMessage Said, long At, long Since = 0);

    private readonly HorseHudModel _model = new();
    private readonly WildPen _hints = new();
    internal KeyLearner Keys { get; init; } = new();
    private volatile Heard _heard = new(HorseHudMessage.Nothing, 0);
    private HorseHudPainter? _painter, _sample;
    private HudPanel? _panel;
    private HorseHudModel? _shown;
    private long _lookedAt;
    private float _lift, _lifted, _height;
    private double _clock;

    /// <summary>Where it was drawn in this frame, for the panel that stands over it; null while it isn't there.</summary>
    internal UiRect? Stands { get; private set; }

    internal void Attach()
    {
        var art = HorseHudArt.Load(Mounts.Picture);
        (_painter, _sample) = (new(art, k => Texts.Local(k)), new(art, k => Texts.Local(k)));
        _panel = Hud.Panel("horse", new HudPanelOptions
        {
            Title = Texts.Local("window/title"),
            Width = HorseHudPainter.Width,
            Height = HorseHudPainter.Height,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomLeft,
            OffsetX = FromLeft,
            OffsetY = -FromBottom,
            PlayHudOnly = true,
            Preview = DrawSample,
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
    internal void Receive(HorseHudMessage message)
    {
        var now = Environment.TickCount64;
        var last = _heard;
        var same = last.Said.Livery == message.Livery && last.Said.Mountain.Cue == message.Mountain.Cue && now - last.At < SilenceMs;
        _heard = new(message, now, same ? last.Since : now);
    }

    /// <summary>The player sits on their own animal.</summary>
    internal bool Rides => _heard is { Said.Mode: HorseHudMode.Riding } heard && Environment.TickCount64 - heard.At < SilenceMs;

    /// <summary>The animal this player sits on, as the server last said; null when not riding or stale.</summary>
    internal Mount? RidingMount => _heard is { Said.Mode: HorseHudMode.Riding } heard && Environment.TickCount64 - heard.At < SilenceMs
        ? Mounts.Of(heard.Said.Livery) : null;

    /// <summary>Another server, or none: what the last one said is not true here.</summary>
    internal void Forget() => _heard = new(HorseHudMessage.Nothing, 0);

    private void Draw(UiDraw ui)
    {
        Stands = null;
        if (_panel is not { } panel || _painter is not { } painter) return;
        var heard = _heard;
        var on = Settings.Player.ShowHorseOnScreen && Environment.TickCount64 - heard.At < SilenceMs && !StepsAside(Ui.Screens.Current);
        if (on && heard.Said is { Mode: HorseHudMode.Riding, Mountain: { Cue: not MountainCue.None } mountain } &&
            MountainHints.Show(mountain.Cue, Settings.Player.ShowRidingTips, Environment.TickCount64 - heard.Since))
            MountainHints.Draw(ui, _hints, MountainHints.Line(Keys, mountain.Cue), mountain.Lip);
        _model.Step(on ? heard.Said : HorseHudMessage.Nothing, ui.DeltaSeconds);
        panel.Visible = _model.Showing;
        if (!_model.Showing || !panel.IsVisible) return;
        var at = panel.Rect;
        var y = at.Y - Lift(ui, at);
        Stands = new(at.X, y, at.Width, at.Height);
        _clock += Math.Clamp(double.IsFinite(ui.DeltaSeconds) ? ui.DeltaSeconds : 0, 0, 0.25);
        painter.Draw(ui, _model, at.X, y, panel.Scale, showNeeds: Settings.Player.ShowWhatMyMountNeeds, clock: _clock);
    }

    /// <summary>While the player writes in the chat, which opens in its corner, during a film shot, and while the game shows none of its own HUD. Under a menu Kiln
    /// draws no panel (<see cref="HudPanelOptions.PlayHudOnly"/>); it is taken away here too, so that it fades in again behind it.</summary>
    internal static bool StepsAside(GameScreen screen) => screen.Kind == ScreenKind.Chat || screen.Hud == HudScreen.NoUi || screen.CoversWorld || FilmBars.There;

    /// <summary>What the player sees while they arrange their HUD: a ride, with something missing everywhere.</summary>
    private void DrawSample(UiDraw ui)
    {
        if (_panel is not { } panel || _sample is not { } painter) return;
        if (_shown is null)
        {
            _shown = new();
            _shown.Step(new HorseHudMessage { Mode = HorseHudMode.Riding, Health = HorseHudMessage.Pack(0.86), Tires = true, Wind = HorseHudMessage.Pack(0.55) }, 0.2);
            _shown.Step(_shown.Now, 0.2);
        }
        painter.Draw(ui, _shown, panel.Rect.X, panel.Rect.Y, panel.Scale);
    }

    // ----------------------------------------------------------------------------------------------- the game's own things

    /// <summary>Pixels it stands higher than its place, because the game shows something there: its chat, for one. Only at the place it comes
    /// in; where a player puts it, it stays.</summary>
    private float Lift(UiDraw ui, UiRect at)
    {
        if (ui.Height != _height) (_height, _lift, _lifted, _lookedAt) = (ui.Height, 0, 0, 0);
        var now = Environment.TickCount64;
        if (now - _lookedAt >= LookAroundMs)
        {
            _lookedAt = now;
            var unit = ui.Height / 1080f;
            var home = Math.Abs(at.X - FromLeft * unit) < 2 && Math.Abs(ui.Height - at.Y - at.Height - FromBottom * unit) < 2;
            // It never comes down again: the chat fades and returns, and a panel that jumps with it is worse than one that stands higher.
            _lift = !home ? 0 : Math.Max(_lift, Ui.GameHud.PartsAvailable ? LiftOver(at, Parts(), 10 * unit, MostLift * unit) : 0);
        }
        _lifted += (_lift - _lifted) * Math.Min(1, 8 * ui.DeltaSeconds);
        return MathF.Round(_lifted);
    }

    internal static IEnumerable<UiRect> Parts()
    {
        foreach (var part in Ui.GameHud.Parts)
            if (part is { Drawn: true, IsHidden: false, ScreenRect: { } r } && part.Part is GameHudPart.Chat or GameHudPart.Hotbar or GameHudPart.Quests)
                yield return r;
    }

    /// <summary>How far up it has to go to stand clear of all of them; 0 when it is clear, or when that is more than <paramref name="most"/>.</summary>
    internal static float LiftOver(UiRect at, IEnumerable<UiRect> others, float gap, float most)
    {
        var y = at.Y;
        foreach (var o in others.Where(o => o.Width > 0 && o.Height > 0 && o.X < at.X + at.Width && o.X + o.Width > at.X).OrderByDescending(o => o.Y))
            if (o.Y < y + at.Height && o.Y + o.Height > y) y = o.Y - gap - at.Height;
        return at.Y - y <= most ? at.Y - y : 0;
    }
}
