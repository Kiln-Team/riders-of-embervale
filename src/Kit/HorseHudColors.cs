// SPDX-License-Identifier: MIT
// The colours of the horse's bars: the ones the game gives its own health and stamina, read from its UI data when it starts. A game
// without that data (a dedicated server, a build Kiln can't read yet) leaves the first ones.
using System.Text.Json;
using Kiln;

namespace WarHorse;

/// <summary>One bar's colours, as the game names them.</summary>
/// <param name="Empty">The part that is missing.</param>
/// <param name="End">What the filling turns to at its end.</param>
internal readonly record struct HudBarColors(Color Empty, Color Fill, Color End, Color Lost, Color Coming);

internal sealed record HorseHudColors(HudBarColors Health, HudBarColors Wind)
{
    /// <summary>The game's one UI configuration.</summary>
    private const string Bundle = "resource:46e14df6-fb8f-4f66-9463-e23b9e19e48e/keen::FbUiBundle/0";

    internal static readonly HorseHudColors First = new(
        new(Color.FromRgba(0x6e3a36_88), Color.FromRgba(0x7abb74_ff), Color.FromRgba(0xa2f09b_ff), Color.FromRgba(0xf04038_ff), Color.FromRgba(0x68c4d4_c0)),
        new(Color.FromRgba(0x2c5a50_66), Color.FromRgba(0x4ca794_ff), Color.FromRgba(0x90f0da_ff), Color.FromRgba(0xf07068_ff), Color.FromRgba(0x78e098_ff)));

    internal static HorseHudColors Now { get; private set; } = First;

    /// <summary>Reads them once, at boot.</summary>
    internal static void Learn(BootContext boot, Logger log)
    {
        try
        {
            if (boot.GameData.Read(Bundle) is { Ok: true, Data.Value: var bundle }) Now = From(bundle);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"The horse's bars keep their own colors: {e.Message}");
        }
    }

    internal static HorseHudColors From(JsonElement bundle)
    {
        if (At(bundle, "hud", "playerStatus") is not { } status) return First;
        var wind = Bar(At(status, "staminaColors"), First.Wind);
        // The game draws its stamina as a ring that runs from nearly black to bright. A flat bar of that would look empty at its start, so
        // it begins further up the same run, and what is missing stays in the background.
        if (wind != First.Wind) wind = wind with { Fill = Mix(wind.Empty, wind.End, 0.4), Empty = wind.Empty.WithAlpha(0x66) };
        return new(Bar(At(status, "healthColors"), First.Health), wind);
    }

    private static HudBarColors Bar(JsonElement? bar, HudBarColors or) => bar is not { } b ? or : new(
        ColorAt(b, "rangeColor") ?? or.Empty, ColorAt(b, "fillColor") ?? or.Fill, ColorAt(b, "fillEndColor") ?? or.End,
        ColorAt(b, "damageColor") ?? or.Lost, ColorAt(b, "healColor") ?? or.Coming);

    /// <summary>A colour of the game's: one number, red in its lowest byte. A see-through one is a field nobody filled in.</summary>
    private static Color? ColorAt(JsonElement bar, string name) =>
        At(bar, name, "value") is { ValueKind: JsonValueKind.Number } n && n.TryGetUInt32(out var c) && c >> 24 != 0
            ? new Color((byte)c, (byte)(c >> 8), (byte)(c >> 16), (byte)(c >> 24)) : null;

    private static JsonElement? At(JsonElement from, params ReadOnlySpan<string> path)
    {
        foreach (var name in path)
            if (from.ValueKind != JsonValueKind.Object || !from.TryGetProperty(name, out from)) return null;
        return from;
    }

    internal static Color Mix(Color a, Color b, double t) => new(Mix(a.R, b.R, t), Mix(a.G, b.G, t), Mix(a.B, b.B, t), Mix(a.A, b.A, t));

    private static byte Mix(byte a, byte b, double t) => (byte)Math.Clamp(Math.Round(a + (b - a) * t), 0, 255);

    /// <summary>The same colour with the life gone out of it.</summary>
    internal static Color Dulled(Color c, double how)
    {
        var grey = (byte)(0.75 * (0.3 * c.R + 0.59 * c.G + 0.11 * c.B) + 12);
        return Mix(c, new Color(grey, (byte)(grey * 0.97), (byte)(grey * 0.9), c.A), 0.85 * how);
    }
}
