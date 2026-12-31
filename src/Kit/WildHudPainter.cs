// SPDX-License-Identifier: MIT
// How the wild horse's panel and the keys of the bucking look. It draws with a pen that knows only boxes, pictures and words, so a test
// can draw both without a game.
using Kiln;

namespace WarHorse;

/// <summary>What the two are drawn with. Everything is in units from the panel's upper left corner.</summary>
internal interface IWildPen
{
    /// <summary>Of everything that is drawn next, 0 to 1.</summary>
    double Alpha { set; }
    /// <summary>The game's torn dark strip.</summary>
    void Torn(Box at);
    void Fill(Box at, Color color, float round = 0);
    void Picture(string path, Box at, Color? tint = null);
    void Say(string words, float x, float y, float size, bool bold, Color ink);
    float WidthOf(string words, float size, bool bold);
}

internal sealed class WildHudPainter(Func<string, string> text)
{
    /// <summary>The panel with the bar for its trust, and how much of that this bar takes.</summary>
    internal const float Width = 350, Height = 158, TrustHeight = 32;
    internal const float BuckWidth = 300, BuckHeight = 226;

    /// <summary>A key with a longer name than a letter, of its height: it has to stay clear of its neighbours.</summary>
    private const float MostWide = 1.35f;
    private const float Left = 14, Inner = 74, Edge = 27, Row = 21, RowGap = 7, Icon = 21;

    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Groove = Color.FromRgba(0x14130f_cc), Middle = Color.FromRgba(0xfffbec_99),
        GiftFrom = Color.FromRgba(0xb98f4c_ff), GiftTo = Color.FromRgba(0xf3d692_ff),
        TrustFrom = Color.FromRgba(0xd8798a_ff), TrustTo = Color.FromRgba(0xffb9c2_ff), Lost = Color.FromRgba(0xe8604c_ff),
        LowFrom = Color.FromRgba(0xb8463c_ff), LowTo = Color.FromRgba(0xf09a8e_ff), DoneFrom = Color.FromRgba(0x7abb74_ff), DoneTo = Color.FromRgba(0xa2f09b_ff),
        Arrow = Color.FromRgba(0xffe9a8_ff), Plate = Color.FromRgba(0x26241f_b0);

    private static readonly HorseGift[] Gifts = Enum.GetValues<HorseGift>();

    /// <summary>One with wings has a bar more, and a row for it: so much higher is its panel than <see cref="Height"/>.</summary>
    internal static float WingsRow(WildHudMessage of) => of.HasWings ? Row + RowGap : 0;

    /// <summary>With less grip than this the next wrong throw can be the last.</summary>
    internal const double Low = 0.4;

    /// <summary>A wild one wears nothing. One whose tamed kind has saddle and bridle always is shown by the head that kind has.</summary>
    internal static string HeadOf(string coat) => (Liveries.Find(coat)?.Portrait ?? Liveries.Default) is var known && HorseModels.Made.IsBare(known, null) ? $"icons/hud/{known}-bare.png" : $"icons/hud/{known}.png";

    internal static string ArrowOf(LeanSign sign) => sign switch
    {
        LeanSign.Left => "icons/wild/lean-left.png",
        LeanSign.Right => "icons/wild/lean-right.png",
        LeanSign.Forward => "icons/wild/lean-forward.png",
        _ => "icons/wild/lean-back.png",
    };

    /// <summary>What a rider presses to lean there.</summary>
    internal static RideAction ActionOf(LeanSign sign) => sign switch
    {
        LeanSign.Left => RideAction.Left,
        LeanSign.Right => RideAction.Right,
        LeanSign.Forward => RideAction.Forward,
        _ => RideAction.Back,
    };

    /// <summary>The bars of a wild horse, two in a row, and under them its trust. With wings all of it is a row higher (<see cref="WingsRow"/>).</summary>
    internal void Horse(IWildPen pen, WildHudModel m)
    {
        pen.Alpha = m.Alpha;
        var high = Height + WingsRow(m.Now) - TrustHeight * (1 - (float)m.TrustRow);
        pen.Torn(new(Left, 0, Width - Left, high));
        pen.Picture(HeadOf(m.Now.Coat), new(0, 5, 84, 84));

        // Name and rarity in one line, smaller in a language where they don't fit.
        string name = text(Mounts.Of(m.Now.Coat).Words["wild/horse"]), rarity = text(StablePainter.RarityKeys[Math.Clamp((int)m.Now.Rarity, 0, StablePainter.RarityKeys.Length - 1)]);
        const float room = Width - Edge - Inner - 14;
        var size = Math.Min(1, room / (pen.WidthOf(name, 21, true) + 8 + pen.WidthOf(rarity, 18, false)));
        pen.Say(name, Inner + 14, 8 + 21 * (1 - size) / 2, 21 * size, true, Ink);
        pen.Say(rarity, Inner + 14 + pen.WidthOf(name, 21 * size, true) + 8 * size, 10.5f + 18 * (1 - size) / 2, 18 * size, false,
            StablePainter.Rarities[Math.Clamp((int)m.Now.Rarity, 0, StablePainter.Rarities.Count - 1)]);

        const float between = 16, from = Inner + 14, wide = (Width - Edge - from - between) / 2;
        for (var i = 0; i < Gifts.Length; i++)
        {
            var wings = Gifts[i] == HorseGift.Flight;
            if (wings && !m.Now.HasWings) continue;
            var at = new Box(from + i % 2 * (wide + between), 39 + i / 2 * (Row + RowGap), wide, Row);
            pen.Picture(StablePainter.IconOf(Gifts[i], small: true), at with { Width = Icon, Height = Icon }, StablePainter.Icon);
            var bar = new Box(at.X + Icon + 7, at.Y + 6, at.Width - Icon - 7, 9);
            Meter(pen, bar, (byte)(m.Now.Gifts >> 8 * (int)Gifts[i]) / 255f, wings ? StablePainter.WingFrom : GiftFrom, wings ? StablePainter.WingTo : GiftTo);
            // The usual horse.
            pen.Fill(new(bar.X + bar.Width / 2 - 1, bar.Y - 3, 2, 15), Middle);
        }

        if (m.TrustRow <= 0.01) return;
        pen.Alpha = m.Alpha * Math.Max(0, 2 * m.TrustRow - 1);
        var last = high - TrustHeight - 1;
        pen.Picture("icons/wild/trust.png", new(from, last, 22, 22));
        var trust = new Box(from + 30, last + 6, Width - Edge - from - 30, 11);
        Meter(pen, trust, (float)m.Trust.Fill, TrustFrom, TrustTo, coming: (float)m.Trust.Coming);
    }

    /// <summary>Where to lean: the player's own four keys for that, or four arrows on a controller, of which one lights up. Under them the grip that is left, and how much of it all is over.</summary>
    internal void Bucking(IWildPen pen, WildHudModel m, Func<RideAction, string?> named)
    {
        const float middle = BuckWidth / 2, centre = 89, apart = 48, rests = 34, lit = 66;
        // Free between the four, for a word.
        var free = 2 * (apart - rests / 2);
        foreach (var sign in WildHudModel.Signs)
        {
            var on = sign == m.Sign ? (float)m.Lit : 0;
            var press = m.Key(sign);
            var (x, y) = sign switch { LeanSign.Left => (-1, 0), LeanSign.Right => (1, 0), LeanSign.Forward => (0, -1), _ => (0, 1) };
            // The lit one grows outwards, away from the others.
            float side = rests + (lit - rests) * on, away = apart + (lit - rests) / 4 * on;
            // Whichever they press is seen, not only the one that is lit.
            var alpha = m.BuckAlpha * (0.38 + 0.62 * Math.Max(on, Math.Max(0.7 * press.Down, press.Tint)));
            pen.Alpha = alpha;
            var colour = HorseHudColors.Mix(Ink, Arrow, on);
            // A lit key fills its square; an arrow has air around it.
            if (named(ActionOf(sign)) is { } key)
            {
                var high = side * (1 - 0.1f * on);
                KeyLook.Cap(pen, alpha, key, middle + x * away, centre + y * away, high, colour, colour, press, MostWide * side);
                if (y == 0) free = Math.Min(free, 2 * (away - Math.Min(MostWide * side, KeyCap.WidthOf(pen, key, high)) / 2));
            }
            else
            {
                KeyLook.Arrow(pen, alpha, ArrowOf(sign), middle + x * away, centre + y * away, side, colour, press);
                if (y == 0) free = Math.Min(free, 2 * (away - side / 2));
            }
        }
        // That a key has to stay down is said in the middle of them. Where long names of keys leave no room for it, it isn't.
        const float letters = 16, smallest = 12;
        var word = text("wild/hold");
        var size = m.Taps ? 0 : Math.Min(letters, letters * (free - 5) / pen.WidthOf(word, letters, true));
        if (size >= smallest && m.Lit > 0)
        {
            pen.Alpha = m.BuckAlpha * m.Lit;
            pen.Say(word, middle - pen.WidthOf(word, size, true) / 2, centre - size * 0.62f, size, true, KeyLook.Tinted(Ink, m.Key(m.Sign)));
        }
        pen.Alpha = m.BuckAlpha;
        const float top = BuckHeight - 42, wide = BuckWidth - 2 * 44;
        var left = 44 + m.Held.Aside;
        Box plate = new(left - 38, top - 7, wide + 52, 42);
        KeyLook.Ring(pen, m.BuckAlpha, plate, 8, m.Held);
        if (m.Held.Tint > 0)
        {
            // Its edge has the colour of what came of the throw.
            const float edge = 2.5f;
            pen.Alpha = m.BuckAlpha * m.Held.Tint;
            pen.Fill(new(plate.X - edge, plate.Y - edge, plate.Width + 2 * edge, plate.Height + 2 * edge), KeyLook.Tinted(Plate, m.Held), 8 + edge);
            pen.Alpha = m.BuckAlpha;
        }
        pen.Fill(plate, m.Held.Tint > 0 ? Plate with { A = (byte)double.Lerp(Plate.A, 0xff, m.Held.Tint) } : Plate, 8);
        pen.Picture("icons/wild/grip.png", new(left - 32, top - 1, 28, 28), KeyLook.Tinted(StablePainter.Icon, m.Held));
        var low = m.Grip.Fill < Low;
        Meter(pen, new(left, top, wide, 14), (float)m.Grip.Fill, KeyLook.Tinted(low ? LowFrom : GiftFrom, m.Held), KeyLook.Tinted(low ? LowTo : GiftTo, m.Held), lost: (float)m.Grip.Lost);
        Meter(pen, new(left, top + 20, wide, 6), (float)m.Done.Fill, DoneFrom, DoneTo);
    }

    private static void Meter(IWildPen pen, Box at, float value, Color from, Color to, float lost = 0, float coming = 0)
    {
        // One colour runs into the other in steps too small to be told apart.
        var steps = Math.Clamp((int)(at.Width / 6), 8, 40);
        pen.Fill(at, Groove);
        var full = at.Width * Math.Clamp(value, 0, 1);
        if (lost > value) pen.Fill(at with { Width = at.Width * Math.Min(1, lost) }, Lost);
        if (coming > value) pen.Fill(at with { Width = at.Width * Math.Min(1, coming) }, to.WithAlpha(0x60));
        for (var i = 0; i < steps && full > 0.5f; i++)
            pen.Fill(new(at.X + full * i / steps, at.Y, full * (steps - i) / steps, at.Height), HorseHudColors.Mix(from, to, (i + 0.5) / steps));
    }
}
