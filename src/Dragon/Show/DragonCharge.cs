// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How the fire looks that a rider holds back: what <see cref="DragonKinds.Charge"/> between her jaws and <see cref="DragonKinds.Neck"/> on her throat are told in every picture, both the same.
/// Three things can be read from it without any bar: coals that begin to glow; a flash, sparks and the first flames at the corners of her mouth at <see cref="Ready"/>; a greater flash at
/// <see cref="Full"/>, and from then on it stays as it is.
/// </summary>
/// <remarks>
/// <see cref="BreathTold.Down"/> is something else here than for her breath: seconds since it was lit, or minus the seconds since it was broken off (shaders/charge.hlsl). Both looks go on until
/// <see cref="Ended"/> says that nothing is left; they ride along with her, so they have to be moved until then. They aren't counted in <see cref="FireRoom"/>: they are gone before the fire of the same
/// dragon comes down anywhere.
/// </remarks>
internal static class DragonCharge
{
    /// <summary>Seconds after which she can fire, and after which there is no more to come.</summary>
    internal const double Ready = 0.5, Full = 1.6;
    /// <summary>Seconds in which the glow goes out, and in which the last of it does: when it is broken off some smoke is left.</summary>
    internal const double Dims = 0.25, SmokesFor = 1.1;
    /// <summary>Seconds after <see cref="Full"/> in which the flash there dies down (number0 runs from 2 to 3).</summary>
    private const double Settles = 0.5;
    /// <summary>How bright it is as it begins, just before she can fire, from then on, just before it is full, and full.</summary>
    private const double Begins = 0.1, Coals = 0.28, Fire = 0.55, Nearly = 0.8, All = 1;
    /// <summary>By how much a flash is brighter, and seconds in which about two thirds of that are gone.</summary>
    private const double Flash = 0.9, FlashFull = 1, Fades = 0.16;

    /// <param name="held">Seconds for which it has been held.</param>
    internal static BreathTold Holds(double held)
    {
        held = Math.Max(0, held);
        return new((float)Far(held), 0, (float)(Level(held) + Flares(held)));
    }

    /// <summary>After it ended. Null: nothing of it is left, end both at once.</summary>
    /// <param name="held">Seconds for which it had been held.</param>
    /// <param name="since">Seconds since then.</param>
    /// <param name="fires">She lets it go, and the fire comes. Otherwise it was broken off.</param>
    internal static BreathTold? Ended(double held, double since, bool fires)
    {
        since = Math.Max(since, 0.001);
        if (since >= (fires ? Dims : SmokesFor)) return null;
        var left = Math.Max(0, 1 - since / Dims);
        var level = Level(Math.Max(0, held));
        // When she lets it go it flashes once more, the stronger the more there is. Smoke needs no light, but nothing at all would be black.
        var bright = fires ? (level + 0.8) * left : Math.Max(level * left * left, 0.004);
        return new((float)Far(held), (float)(fires ? since : -since), (float)bright);
    }

    private static double Far(double held) => held < Ready ? held / Ready : held < Full ? 1 + (held - Ready) / (Full - Ready) : 2 + Math.Min(1, (held - Full) / Settles);

    private static double Level(double held) =>
        held < Ready ? Begins + (Coals - Begins) * held / Ready : held < Full ? Fire + (Nearly - Fire) * (held - Ready) / (Full - Ready) : All;

    private static double Flares(double held) =>
        held < Ready ? 0 : held < Full ? Flash * Math.Exp((Ready - held) / Fades) : FlashFull * Math.Exp((Full - held) / Fades);
}
