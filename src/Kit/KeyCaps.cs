// SPDX-License-Identifier: MIT
// A key of the player's keyboard as a picture: a small light frame with its name in it, as it is printed on the key. The taming ride and the riding out of a wild horse draw their keys with it.
using Kiln;

namespace WarHorse;

internal static class KeyCap
{
    /// <summary>Of the letters, of the cap's height; and what is free on both sides of a longer name.</summary>
    private const float Letters = 0.5f, Beside = 0.2f;
    /// <summary>So much of its frame's colour is in one that is down: its letters still stand out from it.</summary>
    private const float Filled = 0.42f;
    private static readonly Color Face = Color.FromRgba(0x3a362e_ff);

    /// <summary>A letter's cap is square, a longer name's as wide as it needs.</summary>
    internal static float WidthOf(IWildPen pen, string key, float high) => Math.Max(high, pen.WidthOf(key, high * Letters, true) + 2 * Beside * high);

    /// <summary>In its middle <paramref name="x"/>, <paramref name="y"/>; never wider than <paramref name="most"/>, the letters get smaller then.</summary>
    /// <param name="down">1: somebody presses it. It lies flat then, and is filled with the colour of its frame.</param>
    internal static void Draw(IWildPen pen, string key, float x, float y, float high, Color frame, Color ink, float most = float.PositiveInfinity, float down = 0)
    {
        var wide = Math.Min(most, WidthOf(pen, key, high));
        var size = Math.Min(high * Letters, high * Letters * (wide - 2 * Beside * high) / Math.Max(1, pen.WidthOf(key, high * Letters, true)));
        var line = Math.Max(1.5f, high / 24);
        Box at = new(x - wide / 2, y - high / 2, wide, high);
        pen.Fill(at, frame, high * 0.17f);
        pen.Fill(new(at.X + line, at.Y + line, wide - 2 * line, high - 2 * line - high * 0.05f * (1 - down)), HorseHudColors.Mix(Face, frame, Filled * down), high * 0.13f);
        // The letters of the game's font stand a little low in their line.
        pen.Say(key, x - pen.WidthOf(key, size, true) / 2, y - size * 0.62f - high * 0.025f, size, true, ink);
    }

    internal const float LineHeight = 34;
    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Frame = Color.FromRgba(0xf3d692_ff);

    /// <summary>One short line on a torn plate, round <paramref name="x"/> and from <paramref name="y"/> down: a key, and what it does.</summary>
    /// <param name="key">Null: nobody knows it, and <paramref name="named"/> says it by what it does.</param>
    internal static void Line(IWildPen pen, string? key, string named, string does, float x, float y)
    {
        const float size = 17, gap = 9, edge = 22, cap = 26;
        var first = key is null ? pen.WidthOf(named, size, true) : WidthOf(pen, key, cap);
        var wide = first + gap + pen.WidthOf(does, size, false);
        var from = x - wide / 2;
        pen.Torn(new(from - edge, y, wide + 2 * edge, LineHeight));
        if (key is null) pen.Say(named, from, y + 7, size, true, Frame);
        else Draw(pen, key, from + first / 2, y + LineHeight / 2, cap, Frame, Ink);
        pen.Say(does, from + first + gap, y + 7, size, false, Ink);
    }
}
