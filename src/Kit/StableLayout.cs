// SPDX-License-Identifier: MIT
// Where everything stands in the stable window, in units: a pixel at 1920x1080 at Kiln's usual size. The lower part, about the picked horse,
// always has its room; the cards take what is left above it and scroll when that is too little (a large UI size, a small screen).
namespace WarHorse;

internal readonly record struct Box(float X, float Y, float Width, float Height)
{
    internal float Right => X + Width;
    internal float Bottom => Y + Height;
}

/// <param name="Wings">One of the horses has wings: every card has room for that gift, and all stay of one size.</param>
/// <param name="Looks">The looks are there to choose from.</param>
/// <param name="Grow">How much larger the player has Kiln's text. Rows of text grow with it.</param>
/// <param name="Care">Care needs are on: each card gets three small bars under its gifts.</param>
/// <param name="PlaceLine">Places are on: each card gets a line saying where it lives.</param>
internal sealed record StableLayout(float Width, float Height, int Horses, int Stalls, bool Wings = false, bool Looks = false, float Grow = 1, bool Care = false, bool PlaceLine = false)
{
    internal const float CardGap = 14, Portrait = 98, Slot = 84, LookSide = 84, HeadHeight = 50, PlaceCardHeight = 148;
    /// <summary>What the frame of a window without a title row takes on each side.</summary>
    internal const float Frame = 24;
    private const float CardWidth = 288, NarrowestCard = 234, HeadGap = 14, Under = 16;

    /// <summary>One gift on a card, and the room between two.</summary>
    internal const float GiftRow = 26, GiftGap = 12, CareRowHeight = 18, CareRowGap = 8, PlaceRowHeight = 22, PlaceRowGap = 6;

    private float GiftsBottom => 14 + Portrait + 16 + GiftRows * (GiftRow + GiftGap) - GiftGap;
    internal float CareRowY => GiftsBottom + CareRowGap;
    internal float PlaceRowY => Care ? CareRowY + CareRowHeight + PlaceRowGap : GiftsBottom + CareRowGap;
    private float CardExtra => (Care ? CareRowGap + CareRowHeight : 0) + (PlaceLine ? (Care ? PlaceRowGap : CareRowGap) + PlaceRowHeight : 0);

    internal float CardHeight => GiftsBottom + CardExtra + 14;
    internal int GiftRows => Wings ? 4 : 3;

    internal int Columns => Math.Clamp((int)((Width + CardGap) / (NarrowestCard + CardGap)), 1, 4);

    /// <summary>The horses, and empty stalls beside them that say there is room. Never fewer than there are horses.</summary>
    internal int Cells => CellsOf(Horses, Stalls, Columns);
    internal int Rows => (Cells + Columns - 1) / Columns;

    private static int CellsOf(int horses, int stalls, int columns) =>
        Math.Max(horses, Math.Min(stalls, Math.Max(1, (horses + columns - 1) / columns) * columns));

    /// <summary>The cards' part of the window, and how high they are together: more than that part, they scroll.</summary>
    internal Box Cards => new(0, HeadHeight + HeadGap, Width, Math.Max(60, Lower - Under - HeadHeight - HeadGap));
    internal float CardsHeight => Rows * CardHeight + (Rows - 1) * CardGap;

    /// <summary>One card, from the upper left corner of them all.</summary>
    internal Box Card(int i)
    {
        var width = (Width - (Columns - 1) * CardGap) / Columns;
        return new(i % Columns * (width + CardGap), i / Columns * (CardHeight + CardGap), width, CardHeight);
    }

    /// <summary>One gift on a card, from the card's upper left corner: two in a row, wings alone in the last.</summary>
    internal Box CardGift(int i)
    {
        const float Left = 18, Right = 14, Between = 18;
        var width = (Card(0).Width - Left - Right - Between) / 2;
        return new(Left + i % 2 * (width + Between), 14 + Portrait + 16 + i / 2 * (GiftRow + GiftGap), width, GiftRow);
    }

    // ---------------------------------------------------------------------------------------- the lower part, from below

    private float ButtonHeight => 49;
    internal Box Hints => new(0, Height - 28 * Grow, Width, 28 * Grow);
    internal Box Buttons => new(0, Hints.Y - 14 - ButtonHeight, Width, ButtonHeight);
    /// <summary>The looks to choose from, with their names under them; no height where a horse keeps its coat.</summary>
    internal Box LooksRow => Looks ? new(0, Buttons.Y - 14 - LookSide - 26 * Grow, Width, LookSide + 26 * Grow) : new(0, Buttons.Y, Width, 0);
    internal int GiftColumns => Wings ? 4 : 3;
    private float WordRow => 28 * Grow;
    internal Box Words => new(0, LooksRow.Y - 16 - 2 * WordRow - 6, Width, 2 * WordRow + 6);
    /// <summary>What the horse wears, its name, and the line about it.</summary>
    internal Box About => new(0, Words.Y - 12 - AboutHeight, Width, AboutHeight);
    /// <summary>What the horse wears, as a picture; everything else about it stands to the right of that.</summary>
    internal Box ArmorSlot => new(0, About.Y + (About.Height - Slot) / 2, Slot, Slot);
    /// <summary>The armours to choose from. While they are there they take the place of the gifts, the looks and the buttons.</summary>
    internal Box ArmorRow => new(0, Words.Y, Width, Buttons.Bottom - Words.Y);
    internal const float ArmorBar = 8;

    /// <summary>One of <paramref name="count"/> armours, all in one row as wide as <paramref name="width"/>. Under each is a bar, and a line of text under them all.</summary>
    internal Box Armor(int i, int count, float width)
    {
        const float Gap = 12, Smallest = 44;
        var side = Math.Clamp((width - (count - 1) * Gap) / Math.Max(1, count), Smallest, Math.Min(Slot, ArmorRow.Height - 26 * Grow - ArmorBar - 14));
        return new(i * (side + Gap), ArmorRow.Y, side, side);
    }


    private float AboutHeight => Math.Max(Slot, (38 + 2 * 24) * Grow);
    /// <summary>The line above the lower part.</summary>
    internal float Lower => About.Y - 14;

    /// <summary>One gift with its word in the lower part.</summary>
    internal Box Word(int i)
    {
        var width = (Width - (GiftColumns - 1) * 40) / GiftColumns;
        return new(i % GiftColumns * (width + 40), Words.Y + i / GiftColumns * (WordRow + 6), width, WordRow);
    }

    /// <summary>One place card on the Places page, from the upper left corner of them all.</summary>
    internal Box PlaceCard(int i)
    {
        var width = (Width - (Columns - 1) * CardGap) / Columns;
        return new(i % Columns * (width + CardGap), i / Columns * (PlaceCardHeight + CardGap), width, PlaceCardHeight);
    }

    internal float PlacesHeight(int count)
    {
        var rows = Math.Max(1, (count + Columns - 1) / Columns);
        return rows * PlaceCardHeight + (rows - 1) * CardGap;
    }

    /// <summary>The window that shows all of it at once, frame and all.</summary>
    internal static (float Width, float Height) WindowFor(int horses, int stalls, bool wings, bool looks, float grow, bool care = false, bool placeLine = false)
    {
        const float Inner = 4 * CardWidth + 3 * CardGap;
        // Two rows at most: eight horses, what a stable has. More of them scroll.
        var rows = Math.Min(2, (CellsOf(horses, stalls, 4) + 3) / 4);
        var one = new StableLayout(Inner, 0, horses, stalls, wings, looks, grow, care, placeLine);
        return (Inner + 2 * Frame, HeadHeight + HeadGap + rows * one.CardHeight + (rows - 1) * CardGap + Under - one.Lower + 2 * Frame);
    }
}
