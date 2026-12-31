// SPDX-License-Identifier: MIT
// The horse on a player's HUD, in the look of the game's own bars: the head in its colour, the name, health, and under it the breath. It is
// drawn with the game's art and font and falls back to plain shapes where a game build has none of them. The player moves and sizes it in
// Kiln's HUD editor.
#pragma warning disable KILNX033  // the game's art, nine-slices and styled text (mod API 0.2.35)
using Kiln;

namespace WarHorse;

/// <summary>The pictures the panel is made of. The game's own come from the game and are never shipped.</summary>
internal sealed class HorseHudArt
{
    internal UiGameArt? Panel, Bar, Notch, Line;
    private readonly Dictionary<string, (UiImage? Large, UiImage? Small)> _heads = [], _bare = [];
    private readonly Dictionary<CareNeedKind, (UiImage? Large, UiImage? Small)> _needs = [];

    internal static HorseHudArt Load(Func<string, UiImage?> load)
    {
        var art = new HorseHudArt();
        foreach (var need in Enum.GetValues<CareNeedKind>())
            art._needs[need] = (load(StablePainter.IconOf(need, small: false)), load(StablePainter.IconOf(need, small: true)));
        foreach (var livery in Liveries.All)
        {
            art._heads[livery.Key] = (load($"icons/hud/{livery.Portrait}.png"), load($"icons/hud/{livery.Portrait}-small.png"));
            if (HorseModels.Made.IsBare(livery.Key, null)) art._bare[livery.Key] = (load($"icons/hud/{livery.Portrait}-bare.png"), load($"icons/hud/{livery.Portrait}-bare-small.png"));
        }
        return art;
    }

    /// <summary>Asked every frame: each answer is a snapshot, and the first ones say that Kiln still loads the picture.</summary>
    internal void Find()
    {
        Panel = UiGameLook.ArtAt("hud.playerStatus.barBackground");
        Bar = UiGameLook.ArtAt("menu.basicWidgetBackgroundWide");
        Notch = UiGameLook.ArtAt("hud.playerStatus.measuringScaleStepMinor");
        Line = UiGameLook.ArtAt("hud.playerStatus.measuringScaleStepMajor");
    }

    internal UiImage? Need(CareNeedKind need, float pixels) =>
        _needs.TryGetValue(need, out var one) ? pixels <= 28 ? one.Small ?? one.Large : one.Large ?? one.Small : null;

    /// <summary>A coat without a picture shows as its animal's first coat does, never as another animal.</summary>
    /// <param name="bare">It wears nothing (<see cref="HorseHudMessage.Bare"/>).</param>
    internal UiImage? Head(string livery, float pixels, bool bare = false)
    {
        if (bare && _bare.TryGetValue(livery, out var own) && (pixels <= 68 ? own.Small ?? own.Large : own.Large) is { } without) return without;
        if (!_heads.TryGetValue(livery, out var head) || head.Large is null && head.Small is null) _ = _heads.TryGetValue(Mounts.Of(livery).Coats[0].Key, out head);
        return pixels <= 68 ? head.Small ?? head.Large : head.Large;
    }
}

/// <summary>Draws a <see cref="HorseHudModel"/>. All measures are the panel's own units: a pixel at 1920x1080 at the size it comes in.</summary>
internal sealed class HorseHudPainter(HorseHudArt art, Func<string, string> text)
{
    /// <summary>The largest it gets: what the HUD editor shows and moves.</summary>
    internal const float Width = 340, Height = 62;

    private const UiLayer Layer = UiLayer.Background;
    private static readonly Color Dark = Color.FromRgba(0x26241f_e6), Notches = Color.FromRgba(0x1c1b16_ff), Cap = Color.FromRgba(0xfbfff4_eb),
        Ink = Color.FromRgba(0xf1ecd9_ff), Quiet = Color.FromRgba(0xcfcab6_ff), Warning = Color.FromRgba(0xf0b870_ff), Outline = Color.FromRgba(0x1b1914_8c);

    private readonly UiTokenOverride _ink = new();
    private (string Text, float Room, float Size, string Shown) _name = ("", 0, 0, "");
    private float _near;

    // Set for the frame that is drawn.
    private UiDraw _ui = null!;
    private float _x, _y, _k;
    private double _alpha;

    /// <param name="x">Left edge of the panel in pixels, with <paramref name="y"/> its top.</param>
    /// <param name="k">Pixels to a unit.</param>
    internal void Draw(UiDraw ui, HorseHudModel m, float x, float y, float k, double alpha = 1, bool showNeeds = false, double clock = 0)
    {
        (_ui, _x, _y, _k, _alpha) = (ui, x, y, k, alpha * m.Alpha);
        if (_alpha <= 0.004 || k <= 0) return;
        art.Find();
        var said = m.Now;
        float big = (float)m.Size, wind = (float)m.WindRow;
        float Of(float near, float riding) => near + (riding - near) * big;

        float healthY = Of(24, 24.5f), healthH = Of(9.5f, 13), windH = Of(6, 8.5f);
        var windY = healthY + healthH + Of(3.5f, 4.5f);
        var heat = said.Mode == HorseHudMode.Riding && said.Mountain.Has(MountainMoves.Heat);
        var row = heat ? 1 : wind;
        var high = healthY + healthH + Of(7, 7.5f) + row * (windY + windH - healthY - healthH);
        var r = high / 2 + 3;
        float top = 3, left = r - 2, inner = 2 * r + 7;

        // The small panel is as wide as its words.
        float nameSize = Of(15, 16.5f), wordSize = Of(13.5f, 14.5f);
        var says = Mounts.Of(said.Livery).Words;
        var name = said.Name.Length > 0 ? said.Name : text(says["horse/kind"]);
        var word = m.Word is { } key ? text(says[key]) : "";
        float nameWide = Measure(name, nameSize), wordWide = word.Length > 0 ? Measure(word, wordSize) : 0;
        var near = Math.Clamp(inner - left + nameWide + (wordWide > 0 ? wordWide + 14 : 0) + 17, 220, Width - left);
        _near = _near <= 0 || m.Alpha < 0.2 ? near : _near + (near - _near) * Math.Min(1, 8 * ui.DeltaSeconds);
        var wide = Of(_near, Width - left);
        float right = left + wide, edge = Of(17, 19);  // the strip is cut at a slant

        Torn(left, top, right, top + high);
        Words(name, word, inner, right - edge, top + Of(4, 4.5f), nameSize, wordSize, nameWide, wordWide, m);
        Bar(inner, top + healthY, right - edge - inner, healthH, m.Health, HorseHudColors.Now.Health, 1, false);
        if (wind > 0.01f)
        {
            var c = HorseHudColors.Now.Wind;
            c = c with { Fill = HorseHudColors.Dulled(c.Fill, m.Dull), End = HorseHudColors.Dulled(c.End, m.Dull) };
            float windWide = heat ? right - edge - inner - SpotRoom : (right - edge - inner) * 0.875f, windTop = top + windY;
            Bar(inner, windTop, windWide, windH, m.Wind, c, wind, true);
            // From here on it can gallop again, or use its wings.
            if (m.Dull > 0.01)
            {
                var at = inner + windWide * (float)HorseHudMessage.Unpack(said.Back);
                Rect(at - 0.8f, windTop - 2, at + 0.8f, windTop + windH + 2, Cap, m.Dull * wind);
            }
        }
        if (heat) Spots(said.Tires ? right - edge - SpotRoom + 6 : inner, top + windY + windH / 2, m.Heat.Fill, said.Mountain, clock);
        Head(said.Livery, said.Bare, r, top + high / 2, r, said.Mode == HorseHudMode.Near && said.Doing == HorseDoing.Down);
        if (showNeeds && said.Mode == HorseHudMode.Riding && said.NeedFlags != 0)
            NeedBadges(said.NeedFlags, right + 4, top + (high - NeedBadgeSize) / 2, clock);
    }

    private const int SpotCount = 8;
    private const float SpotRoom = 10 * SpotCount + 6;
    internal static double Lit(double share, int spot) => Math.Clamp(share * SpotCount - spot, 0, 1);

    private void Spots(float x, float y, double share, MountainHud mountain, double clock)
    {
        var flare = mountain.Has(MountainMoves.Burning) ? PulseAlpha(true, clock) : 1;
        var rim = mountain.Has(MountainMoves.Protected) ? Cap : Quiet;
        var ember = Color.FromRgba(0xff9028_ff);
        for (var i = 0; i < SpotCount; i++, x += 10)
        {
            var light = Lit(share, i);
            Rect(x, y - 4, x + 8, y + 4, Notches, 1, 4);
            Rect(x, y - 4, x + 8, y + 4, rim, mountain.Has(MountainMoves.Protected) ? 1 : 0.55, 4, 1);
            if (light <= 0) continue;
            Rect(x, y - 4, x + 8, y + 4, ember, 0.25 + light * 0.75, 4);
            Rect(x + 2, y - 2, x + 6, y + 2, Cap, light * flare * (0.25 + 0.75 * share), 2);
        }
    }

    internal const float NeedBadgeSize = 24, NeedBadgeGap = 4;

    internal static double PulseAlpha(bool pulsing, double clock) =>
        pulsing ? 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(clock * 6.5)) : 1.0;

    internal static Color NeedColor(CareNeedKind kind, bool pulsing) => pulsing
        ? Color.FromRgba(0xf07264_ff)
        : kind switch
        {
            CareNeedKind.Food => Color.FromRgba(0xf5c060_ff),
            CareNeedKind.Water => Color.FromRgba(0x7fd0ff_ff),
            _ => Color.FromRgba(0xc4b5f5_ff),
        };

    private void NeedBadges(byte flags, float x, float y, double clock)
    {
        ReadOnlySpan<(CareNeedKind Kind, byte Warn, byte Pulse)> list =
        [
            (CareNeedKind.Food, HorseHudMessage.WarnFood, HorseHudMessage.PulseFood),
            (CareNeedKind.Water, HorseHudMessage.WarnWater, HorseHudMessage.PulseWater),
            (CareNeedKind.Rest, HorseHudMessage.WarnRest, HorseHudMessage.PulseRest),
        ];
        foreach (var (kind, warn, pulse) in list)
        {
            if ((flags & warn) == 0) continue;
            var pulsing = (flags & pulse) != 0;
            var a = PulseAlpha(pulsing, clock);
            var tint = NeedColor(kind, pulsing);
            Rect(x, y, x + NeedBadgeSize, y + NeedBadgeSize, Dark, a, 4);
            Rect(x, y, x + NeedBadgeSize, y + NeedBadgeSize, tint, a * 0.9, 4, 1.3f);
            Need(kind, x + 3, y + 3, NeedBadgeSize - 6, tint, a);
            x += NeedBadgeSize + NeedBadgeGap;
        }
    }

    private void Need(CareNeedKind kind, float x, float y, float s, Color tint, double a)
    {
        if (art.Need(kind, s * _k) is { } picture)
            _ = _ui.NineSliceImage(picture, X(x), Y(y), X(x + s), Y(y + s), new UiNineSliceOptions { Stretch = true }, Faded(tint, a), Layer);
    }

    private void Words(string name, string word, float from, float to, float y, float nameSize, float wordSize, float nameWide, float wordWide, HorseHudModel m)
    {
        var room = to - from - (wordWide > 0 ? wordWide + 10 : 0);
        Say(nameWide > room ? Cut(name, room, nameSize) : name, from, y, nameSize, Ink, 1, TextAlign.Left);
        if (wordWide > 0) Say(word, to, y + (nameSize - wordSize) * 0.62f, wordSize, m.Warns ? Warning : Quiet, m.WordAlpha, TextAlign.Right);
    }

    /// <summary>A long name ends in an ellipsis. Kept until something about it changes: measuring it letter by letter is slow.</summary>
    private string Cut(string name, float room, float size)
    {
        if (_name.Text == name && Math.Abs(_name.Room - room) < 0.5f && Math.Abs(_name.Size - size * _k) < 0.1f) return _name.Shown;
        var letters = new System.Globalization.StringInfo(name);
        var keep = letters.LengthInTextElements;
        var shown = name;
        while (keep > 1 && Measure(shown, size) > room) shown = letters.SubstringByTextElements(0, --keep).TrimEnd() + "…";
        _name = (name, room, size * _k, shown);
        return shown;
    }

    /// <summary>The game's torn dark strip.</summary>
    private void Torn(float x0, float y0, float x1, float y1)
    {
        // Its corners keep their shape as long as both fit into the height.
        if (art.Panel is { Height: > 0 } a && _ui.NineSlice(a, X(x0), Y(y0), X(x1), Y(y1), Faded(Dark), Layer, new UiNineSliceOptions { Scale = _k * (y1 - y0) / a.Height }))
            return;
        Rect(x0, y0, x1, y1, Dark, 1, 1.5f);
    }

    private void Bar(float x, float y, float w, float h, HudMeter meter, HudBarColors c, double alpha, bool hangs)
    {
        float fill = w * (float)meter.Fill, lost = w * (float)meter.Lost, coming = w * (float)meter.Coming;
        Rect(x, y, x + w, y + h, c.Empty, alpha);
        if (lost > fill + 0.3f) Rect(x + fill, y, x + lost, y + h, c.Lost, alpha);
        if (coming > fill + 0.3f) Rect(x + fill, y, x + coming, y + h, c.Coming, alpha);
        if (fill <= 0.3f) return;

        if (!(fill > h && art.Bar is { Height: > 0 } b && _ui.NineSlice(b, X(x) - 0.8f * _k * h / 128, Y(y), X(x + fill), Y(y + h), Faded(c.Fill, alpha), Layer,
                new UiNineSliceOptions { Scale = _k * h / b.Height })))
            Rect(x, y, x + fill, y + h, c.Fill, alpha);
        // It brightens towards its end: layers that all reach to it and each begin a little later, too faint to be told apart.
        const int Layers = 18;
        float glow = Math.Min(fill, w * 0.3f), end = X(x + fill);
        var bright = 0.0;
        for (var i = 1; i <= Layers; i++)
        {
            var from = X(x + fill - glow * (Layers + 1 - i) / Layers);
            if (from >= end) break;
            var wanted = 0.92 * i * i / (Layers * Layers);
            _ui.DrawRect(Layer, from, Y(y), end, Y(y + h), Faded(c.End, alpha * (wanted - bright) / (1 - bright)));
            bright = wanted;
        }

        // A notch each tenth from the edge the bars turn to each other, a broken line at the half.
        for (var i = 1; i < 10; i++)
        {
            var at = x + w * i / 10;
            if (at > x + fill - 1) break;
            var half = i == 5;
            float wide = half ? h * 0.5f : h * 0.42f, high = half ? h : h * 0.44f, from = half || !hangs ? y : y + h - high;
            if ((half ? art.Line : art.Notch) is { } mark && _ui.NineSlice(mark, X(at - wide / 2), Y(from), X(at + wide / 2), Y(from + high), Faded(Notches, alpha), Layer,
                    new UiNineSliceOptions { Stretch = true, FlipY = hangs && !half })) continue;
            Rect(at - 0.7f, from, at + 0.7f, from + high, Notches, alpha);
        }
        if (fill > 2) Rect(x + fill - 2, y - 1.1f, x + fill + 1.6f, y + h + 1.1f, Cap, alpha, 1.4f);
    }

    private void Head(string livery, bool bare, float cx, float cy, float r, bool down)
    {
        var tint = Faded(down ? Color.FromRgba(0x8c8680_ff) : Color.White);
        if (art.Head(livery, 2 * r * _k, bare) is { } head &&
            _ui.NineSliceImage(head, X(cx - r), Y(cy - r), X(cx + r), Y(cy + r), new UiNineSliceOptions { Stretch = true }, tint, Layer)) return;
        Rect(cx - r, cy - r, cx + r, cy + r, Dark, 1, r);
        Rect(cx - r + 3, cy - r + 3, cx + r - 3, cy + r - 3, Quiet, 0.8, r - 3, 1.5f);
    }

    // ------------------------------------------------------------------------------------------------------------- pens

    private float X(float x) => MathF.Round(_x + x * _k);
    private float Y(float y) => MathF.Round(_y + y * _k);

    private Color Faded(Color c, double alpha = 1) => c.WithAlpha((byte)Math.Clamp(Math.Round(c.A * alpha * _alpha), 0, 255));

    private void Rect(float x0, float y0, float x1, float y1, Color c, double alpha, float round = 0, float line = 0) =>
        _ui.DrawRect(Layer, X(x0), Y(y0), Math.Max(X(x0) + 1, X(x1)), Y(y1), Faded(c, alpha), round * _k, line * _k);

    private const GameTextStyle Style = GameTextStyle.UiListName;

    /// <summary>The game's bold face at a size in units; Kiln's own size and text settings are for Kiln's windows, not for this.</summary>
    private float StyleSize(float size) => UiGameLook.Scale.Scale is > 0 and var s ? size * _k / s : size * _k;

    private float Measure(string words, float size)
    {
        if (UiGameLook.Available && _ui.MeasureStyledText(words, Style, StyleSize(size)) is { Width: > 0 } m) return m.Width / _k;
        return _ui.MeasureText(words, size * _k).Width / _k;
    }

    private void Say(string words, float x, float y, float size, Color ink, double alpha, TextAlign align)
    {
        var looks = UiGameLook.Available;
        float px = X(x), py = Y(y), o = Math.Max(1, MathF.Round(0.9f * _k));
        if (!looks && align == TextAlign.Right) px -= Measure(words, size) * _k;
        ReadOnlySpan<(float, float)> around = [(-o, 0), (o, 0), (0, -o), (0, o), (0, o + 1)];
        foreach (var (dx, dy) in around) Put(px + dx, py + dy, Outline);
        Put(px, py, ink);

        void Put(float at, float line, Color c)
        {
            c = Faded(c, alpha);
            if (!looks)
            {
                _ui.DrawText(Layer, at, line, words, c, size * _k);
                return;
            }
            _ink.SetType(Style, UiGameLook.Tokens.TypeOf(Style) with { Color = UiToken.Ink, Uppercase = false }).SetColor(UiToken.Ink, c);
            using (_ui.TokenOverride(_ink)) _ui.StyledText(at, line, words, Style, StyleSize(size), align, Layer);
        }
    }
}
