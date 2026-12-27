// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What the light of a harpoon's chain looks like while her rage burns it away (art/harpoon/trial.py, temper).</summary>
internal static class ChainLooks
{
    /// <summary>How the light grows with the heat: a dull red for long, orange late, nearly white only at the end. The picture on the links (models/textures/harpoon/chain_heat.png) says where they are cooler.</summary>
    private static readonly (float At, float R, float G, float B)[] s_heats =
        [(0, 0, 0, 0), (0.06f, 0.0018f, 0.0002f, 0), (0.3f, 0.0075f, 0.0009f, 0.0001f), (0.55f, 0.04f, 0.0065f, 0.0004f), (0.75f, 0.2f, 0.048f, 0.0032f), (0.9f, 0.55f, 0.22f, 0.028f), (1, 1, 0.62f, 0.2f)];

    /// <summary>The colour's bytes are bent by so much against the light they stand for. Nobody has measured yet whether the game takes them as they are (1) or as those of a picture (2.2): this is in the middle, so that the red is seen early in both. The one number to change once it is seen in a game.</summary>
    internal const float Bent = 1.5f;

    /// <summary>The glow of the creature that carries the chain's light (<see cref="ModelColors.Glow"/>).</summary>
    /// <param name="heat">How hot it is: 0 cold, 1 as it bursts.</param>
    internal static Color Heat(float heat)
    {
        if (!(heat > 0)) return Color.Black;
        var above = Array.FindIndex(s_heats, h => h.At >= heat);
        if (above < 0) above = s_heats.Length - 1;
        var (from, to) = (s_heats[Math.Max(above - 1, 0)], s_heats[above]);
        var on = to.At > from.At ? Math.Clamp((heat - from.At) / (to.At - from.At), 0, 1) : 1;
        return new(Byte(from.R, to.R), Byte(from.G, to.G), Byte(from.B, to.B));

        byte Byte(float a, float b) => (byte)MathF.Round(255 * MathF.Pow(float.Lerp(a, b, on), 1 / Bent));
    }
}
