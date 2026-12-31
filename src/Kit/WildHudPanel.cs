// SPDX-License-Identifier: MIT
// The wild horse on a player's screen: two panels of Kiln's HUD editor, which the player moves, sizes and hides there. The bars of the horse
// beside them stand over the panel of their own horse, the keys of the bucking in the lower middle, under the rider.
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

/// <param name="says">To the server.</param>
/// <param name="wants">To the server: whether the throws are to be answered for this player.</param>
/// <param name="answers">Whether the throws are to be answered for this player; null: their setting.</param>
/// <param name="clock">Milliseconds that go on; null: the computer's own.</param>
internal sealed class WildHudPanel(HorseHudPanel own, KeyLearner keys, Action<WildHudSeen> says, Func<WildHudTaste, bool> wants, Func<bool>? answers = null, Func<long>? clock = null)
{
    /// <summary>Where they come in, in units of a screen 1080 high: the bars from the left and over the lower edge, clear of the player's own horse;
    /// the arrows over the hotbar.</summary>
    internal const float FromLeft = 34, FromBottom = HorseHudPanel.FromBottom + HorseHudPainter.Height + 8, ArrowsFromBottom = 170;
    private const long LookAroundMs = 500;

    private sealed record Heard(WildHudMessage Said, long At);

    private readonly WildHudModel _model = new();
    private readonly WildHudPainter _painter = new(k => Texts.Local(k));
    private readonly WildPen _pen = new();
    private readonly Func<bool> _answers = answers ?? (static () => Settings.Player.TameWithoutQuickKeys);
    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private volatile Heard _heard = new(WildHudMessage.Nothing, 0);
    private HudPanel? _panel, _arrows;
    private WildHudModel? _sample;
    private long _lookedAt;
    /// <summary>The last number that was drawn, and the last one the server was told of.</summary>
    private volatile byte _drawn;
    private byte _told;
    /// <summary>What the server knows of <see cref="PlayerSettings.TameWithoutQuickKeys"/> in this ride: without a word of it, that they answer themselves.</summary>
    private bool _answered;
    private readonly PressedKeys _pressed = new();
    private float _lift, _lifted, _height;

    internal void Attach()
    {
        _panel = Hud.Panel("wild-horse", new HudPanelOptions
        {
            Title = Texts.Local("any:wild/horse"),
            Width = WildHudPainter.Width,
            Height = WildHudPainter.Height,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomLeft,
            OffsetX = FromLeft,
            OffsetY = -FromBottom,
            PlayHudOnly = true,
            Preview = ui => Sample(ui, _panel, _painter.Horse),
        });
        _arrows = Hud.Panel("wild-bucking", new HudPanelOptions
        {
            Title = Texts.Local("wild/hold-on"),
            Width = WildHudPainter.BuckWidth,
            Height = WildHudPainter.BuckHeight,
            Units = HudPanelUnits.Canvas1080,
            Anchor = HudAnchor.BottomCenter,
            OffsetY = -ArrowsFromBottom,
            PlayHudOnly = true,
            Preview = ui => Sample(ui, _arrows, Bucking),
        });
        (_panel.Visible, _arrows.Visible) = (false, false);
        Ui.Frame += Draw;
    }

    internal void Detach()
    {
        Ui.Frame -= Draw;
        _panel?.Dispose();
        _arrows?.Dispose();
        (_panel, _arrows) = (null, null);
    }

    /// <summary>The server's word (main thread; <see cref="Draw"/> runs on the render thread).</summary>
    internal void Receive(WildHudMessage message)
    {
        var now = _clock();
        var same = RidesAt(now) && !message.IsAnother(_heard.Said);
        // A new ride begins on the server with nobody answering for them, even when no step ran between two rides.
        if (!message.Bucks || !same) _answered = false;
        // The next ride counts from 1 again.
        if (message.Number == 0 || !same) (_drawn, _told) = (0, 0);
        _heard = new(message, now);
        Step();
    }

    private bool RidesAt(long now) => _heard is { Said.Bucks: true } heard && now - heard.At < HorseHudPanel.SilenceMs;

    /// <summary>They sit on one that wants them off.</summary>
    internal bool Rides => RidesAt(_clock());

    /// <summary>One step of the player's game, whether their keys are read in it or not.</summary>
    internal void Step()
    {
        var rides = Rides;
        var answered = rides && _answers();
        // A ride begins with nobody answering for them, and that needs no word.
        if (rides && answered != _answered)
        {
            if (wants(new WildHudTaste(answered))) _answered = answered;
        }
        else if (!rides) _answered = false;
        if (_drawn is var drawn && drawn != 0 && drawn != _told && drawn == _heard.Said.Number) says(new WildHudSeen(_told = drawn));
    }

    /// <summary>One step of the player's game, with what they hold down.</summary>
    /// <param name="pressed">What they hold down.</param>
    internal void Step(PressedKey pressed)
    {
        _pressed.Step(pressed);
        Step();
    }

    /// <summary>Another server, or none: what the last one said is not true here.</summary>
    internal void Forget()
    {
        _heard = new(WildHudMessage.Nothing, 0);
        (_drawn, _told, _answered) = (0, 0, false);
        _pressed.Step(PressedKey.None);
    }

    private void Draw(UiDraw ui)
    {
        if (_panel is not { } panel || _arrows is not { } arrows) return;
        var heard = _heard;
        var on = _clock() - heard.At < HorseHudPanel.SilenceMs && !HorseHudPanel.StepsAside(Ui.Screens.Current);
        var pressed = _pressed.Take();
        // The right key goes down by itself then, and one of their own is no wrong one.
        if (_answers()) pressed = WildHudModel.Answer(heard.Said);
        _model.Step(on ? heard.Said : WildHudMessage.Nothing, ui.DeltaSeconds, pressed);
        // The switch for the player's own horse isn't for this one: without its bars nobody can tell a good horse from a poor one.
        (panel.Visible, arrows.Visible) = (_model.Showing, _model.Bucking);
        if (_model.Showing && panel.IsVisible)
        {
            // The row for its wings goes on top, where there is room: what stands under the panel keeps its place.
            var more = WildHudPainter.WingsRow(_model.Now) * panel.Scale;
            _painter.Horse(_pen.On(ui, panel.Rect.X, Math.Max(Math.Min(0, panel.Rect.Y), panel.Rect.Y - more - Lift(ui, panel.Rect, more)), panel.Scale), _model);
        }
        if (_model.Bucking && arrows.IsVisible) Bucking(_pen.On(ui, arrows.Rect.X, arrows.Rect.Y, arrows.Scale), _model);
        if (on && heard.Said is { Shows: true, Guide: { } guide })
            MountainHints.Draw(ui, _pen, MountainHints.Guide(keys, guide.Line), guide.First, guide.Second);
        // Also where a player has hidden the panel: they go by the animal alone, and their line takes as long.
        if (on && _model.Bucking) _drawn = heard.Said.Number;
    }

    private void Bucking(IWildPen pen, WildHudModel model) => _painter.Bucking(pen, model, action => RideKeyNames.Of(keys, action));

    /// <summary>What the player sees while they arrange their HUD.</summary>
    private void Sample(UiDraw ui, HudPanel? panel, Action<IWildPen, WildHudModel> draw)
    {
        if (panel is null) return;
        _sample ??= SampleModel();
        draw(_pen.On(ui, panel.Rect.X, panel.Rect.Y, panel.Scale), _sample);
    }

    internal static WildHudModel SampleModel()
    {
        var model = new WildHudModel();
        var said = WildHudMessage.Of(new(default, "grey", new(.78, .55, .66, .4, .6, .83), 0.45, false, true, System.Numerics.Vector2.UnitX, 0.7, 0.4));
        for (var i = 0; i < 4; i++) model.Step(said, 0.2);
        return model;
    }

    /// <summary>Pixels it stands higher than its place: over the player's own horse where that made room for the chat. Only at the place it comes
    /// in; where a player puts it, it stays. It never comes down again, as the other panel doesn't.</summary>
    /// <param name="more">Pixels it is higher than <paramref name="at"/>, on top.</param>
    private float Lift(UiDraw ui, UiRect at, float more)
    {
        if (ui.Height != _height) (_height, _lift, _lifted, _lookedAt) = (ui.Height, 0, 0, 0);
        var now = _clock();
        if (now - _lookedAt >= LookAroundMs)
        {
            _lookedAt = now;
            var unit = ui.Height / 1080f;
            var home = Math.Abs(at.X - FromLeft * unit) < 2 && Math.Abs(ui.Height - at.Y - at.Height - FromBottom * unit) < 2;
            var others = Ui.GameHud.PartsAvailable ? HorseHudPanel.Parts() : [];
            if (own.Stands is { } horse) others = others.Append(horse);
            _lift = !home ? 0 : Math.Max(_lift, HorseHudPanel.LiftOver(at with { Y = at.Y - more, Height = at.Height + more }, others, 8 * unit, (HorseHudPanel.MostLift + HorseHudPainter.Height) * unit));
        }
        _lifted += (_lift - _lifted) * Math.Min(1, 8 * ui.DeltaSeconds);
        return MathF.Round(_lifted);
    }
}

/// <summary>Draws with the game's art and letters, and with plain shapes where a game build has none of them.</summary>
internal sealed class WildPen : IWildPen
{
    private const UiLayer Layer = UiLayer.Background;
    private static readonly Color Dark = Color.FromRgba(0x26241f_e6), Outline = Color.FromRgba(0x1b1914_8c);
    private static readonly UiNineSliceOptions Stretched = new() { Stretch = true };

    private readonly Dictionary<string, UiImage?> _pictures = [];
    private readonly UiTokenOverride _ink = new();
    private UiDraw _ui = null!;
    private float _x, _y, _k;

    public double Alpha { private get; set; }

    /// <summary>For this frame, with the panel's upper left corner in pixels and the pixels to a unit.</summary>
    internal WildPen On(UiDraw ui, float x, float y, float k)
    {
        (_ui, _x, _y, _k) = (ui, x, y, k);
        return this;
    }

    private float X(float x) => MathF.Round(_x + x * _k);
    private float Y(float y) => MathF.Round(_y + y * _k);
    private Color Faded(Color c) => c.WithAlpha((byte)Math.Clamp(Math.Round(c.A * Alpha), 0, 255));

    public void Torn(Box at)
    {
        if (UiGameLook.ArtAt("hud.playerStatus.barBackground") is { Height: > 0 } art &&
            _ui.NineSlice(art, X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), Faded(Dark), Layer, new UiNineSliceOptions { Scale = Math.Min(1, _k * at.Height / art.Height) })) return;
        Fill(at, Dark, 1.5f);
    }

    public void Fill(Box at, Color color, float round = 0) =>
        _ui.DrawRect(Layer, X(at.X), Y(at.Y), Math.Max(X(at.X) + 1, X(at.Right)), Math.Max(Y(at.Y) + 1, Y(at.Bottom)), Faded(color), round * _k);

    public void Picture(string path, Box at, Color? tint = null)
    {
        // A picture shrunk to less than half its size flickers, so there is a small one of each.
        var small = path.EndsWith("-small.png", StringComparison.Ordinal) ? path : path[..^4] + "-small.png";
        var large = small[..^10] + ".png";
        if ((at.Width * _k <= Load(small)?.Width * 1.25f ? Load(small) : Load(large) ?? Load(small)) is { } picture)
            _ = _ui.NineSliceImage(picture, X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), Stretched, Faded(tint ?? Color.White), Layer);
    }

    private UiImage? Load(string path) => _pictures.TryGetValue(path, out var known) ? known : _pictures[path] = Mounts.Picture(path);

    private static GameTextStyle Style(bool bold) => bold ? GameTextStyle.UiListName : GameTextStyle.UiControl;

    /// <summary>Kiln's own size and text settings are for Kiln's windows, not for this.</summary>
    private float Size(float size) => UiGameLook.Scale.Scale is > 0 and var s ? size * _k / s : size * _k;

    public float WidthOf(string words, float size, bool bold)
    {
        if (UiGameLook.Available && _ui.MeasureStyledText(words, Style(bold), Size(size)) is { Width: > 0 } m) return m.Width / _k;
        return _ui.MeasureText(words, size * _k).Width / _k;
    }

    public void Say(string words, float x, float y, float size, bool bold, Color ink)
    {
        float px = X(x), py = Y(y), o = Math.Max(1, MathF.Round(0.9f * _k));
        ReadOnlySpan<(float, float)> around = [(-o, 0), (o, 0), (0, -o), (0, o), (0, o + 1)];
        foreach (var (dx, dy) in around) Put(px + dx, py + dy, Outline);
        Put(px, py, ink);

        void Put(float at, float line, Color c)
        {
            c = Faded(c);
            if (!UiGameLook.Available)
            {
                _ui.DrawText(Layer, at, line, words, c, size * _k);
                return;
            }
            var style = Style(bold);
            _ink.SetType(style, UiGameLook.Tokens.TypeOf(style) with { Color = UiToken.Ink, Uppercase = false }).SetColor(UiToken.Ink, c);
            using (_ui.TokenOverride(_ink)) _ui.StyledText(at, line, words, style, Size(size), TextAlign.Left, Layer);
        }
    }
}
