// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// One figure of stars on her wings, or the way of the shooting star along one. No slot is on the skin the stars are painted on. But how the skin lies follows from the slots there are: the effect hangs on the
/// first of <paramref name="slots"/>, and six numbers out of the turns and places of the other five say the rest (art/dragon/armour/fx/stars.py learns them from her clips, shaders/night.hlsl reads them).
/// </summary>
/// <param name="bright">Its six brightest stars, the brightest first.</param>
/// <param name="numbers">Six floats, how far each number ever goes; then six rows of 61, what each is made of.</param>
internal sealed class NightFigure(string name, int index, Slot[] slots, byte[] bright, string numbers)
{
    internal const int Numbers = 6;
    private const int Row = 1 + 5 * 12;
    private readonly float[] _table = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(Convert.FromBase64String(numbers)).ToArray();

    internal string Name => name;
    /// <summary>Its place in the shader's tables.</summary>
    internal int Index => index;
    /// <summary>The slot its effect is played on.</summary>
    internal Slot On => slots[0];
    internal IReadOnlyList<Slot> Slots => slots;
    internal IReadOnlyList<byte> Bright => bright;

    /// <summary>What number0 is for it: how far her fire is (<see cref="BreathTold.Far"/>), or which star for a glint.</summary>
    internal float First(double told) => 32 * index + (float)Math.Clamp(told, 0, 31);

    /// <summary>number1 to number6: how the skin of her wing lies in this picture.</summary>
    /// <param name="drawn">Where this screen draws her slots (Vfx.ScreenSlotOf), all those of <see cref="NightStars.Slots"/>.</param>
    /// <param name="size">How big she is, 1 as she is made: the effect's "size" is the same.</param>
    /// <returns>False: one of the slots isn't there. Then nothing is told, and the figure fades by itself.</returns>
    internal bool Lies(IReadOnlyDictionary<Slot, (WorldPosition At, Quaternion Turn)> drawn, float size, Span<float> six)
    {
        if (!drawn.TryGetValue(slots[0], out var on) || size <= 0) return false;
        var back = Quaternion.Conjugate(on.Turn);
        Span<float> row = stackalloc float[Row];
        row[0] = 1;
        for (var i = 1; i < slots.Length; i++)
        {
            if (!drawn.TryGetValue(slots[i], out var other)) return false;
            var turn = back * other.Turn;
            Vector3 x = Vector3.Transform(Vector3.UnitX, turn), y = Vector3.Transform(Vector3.UnitY, turn), z = Vector3.Transform(Vector3.UnitZ, turn);
            var far = Vector3.Transform(new Vector3((float)(other.At.X - on.At.X), (float)(other.At.Y - on.At.Y), (float)(other.At.Z - on.At.Z)), back) / size;
            ReadOnlySpan<float> says = [x.X, y.X, z.X, far.X, x.Y, y.Y, z.Y, far.Y, x.Z, y.Z, z.Z, far.Z];
            says.CopyTo(row[(1 + (i - 1) * 12)..]);
        }
        for (var n = 0; n < Numbers; n++)
        {
            var sum = 0f;
            for (var i = 0; i < Row; i++) sum += row[i] * _table[Numbers + n * Row + i];
            // A pose no clip has must not throw a star across the sky.
            six[n] = float.IsFinite(sum) ? Math.Clamp(sum, -_table[n], _table[n]) : 0;
        }
        return true;
    }
}

/// <summary>
/// What the stars of the Stolen Night do, the dragon's own armor (blocks/dragon-night.vfx.json, shaders/night.hlsl; when each plays: out/dragon/armour/fx/NIGHT.md). The steady ones are painted on her.
/// Here is only what the looks have to be told; nothing in here plays them.
/// </summary>
internal static partial class NightStars
{
    /// <summary>One figure while her fire gathers; a star that twinkles; the shooting star at the boost; what the long dive leaves; the missing star; the moon behind the seat.</summary>
    internal const string Figure = "night-figure", Glint = "night-glint", Shoots = "night-shoots", Wake = "night-wake", Missing = "night-missing", Moon = "night-moon";
    internal static readonly IReadOnlyList<string> Effects = [Figure, Glint, Shoots, Wake, Missing, Moon];

    // First of all: the lists below are made of it (NightStars.Made.cs).
    private static readonly NightFigure[] s_figures = Made();

    /// <summary>The eight figures, in the order in which they light up: from the tips of her wings inwards, left and right in turn.</summary>
    internal static readonly IReadOnlyList<NightFigure> Figures = s_figures[..8];
    /// <summary>The way of the shooting star, on her left and on her right.</summary>
    internal static readonly IReadOnlyList<NightFigure> Ways = s_figures[8..];
    /// <summary>The unfinished dragon on her right wing, in which a star is missing: <see cref="Missing"/> is told its numbers.</summary>
    internal static NightFigure Unfinished => s_figures[1];
    /// <summary>All slots that say how her wings lie: once in every picture is enough for everything here.</summary>
    internal static readonly IReadOnlyList<Slot> Slots = [.. s_figures.SelectMany(f => f.Slots).Distinct()];
    /// <summary>The moon hangs on the joint the seat is on, without any offset.</summary>
    internal const Slot Seat = Slot.Generic00;

    /// <summary>Seconds after the fire came in which the figures are dark and come back, and after it was broken off in which they go out: so long they have to be told their numbers.</summary>
    internal const double Dark = 3.05, LetGo = 0.55;

    /// <summary>What the figures are told of her fire: number0 by <see cref="NightFigure.First"/>, and number7. Null: nothing of it is left, end them all at once.</summary>
    /// <param name="held">Seconds for which it is or had been held.</param>
    /// <param name="since">Seconds since it ended; null while it is held.</param>
    /// <param name="fires">She let it go, and the fire came. Otherwise it was broken off.</param>
    internal static (float Far, float Ended)? Told(double held, double? since, bool fires)
    {
        var far = DragonCharge.Holds(held).Far;
        if (since is not { } ended) return (far, 0);
        if (ended >= (fires ? Dark : LetGo)) return null;
        var after = (float)Math.Max(ended, 0.001);
        return (far, fires ? after : -after);
    }

    /// <summary>Metres a second at which the long dive leaves its first star behind, and at which it leaves all there are.</summary>
    internal const double WakeFrom = 42, WakeAll = 70;
    /// <summary>number0 of <see cref="Wake"/>, 0 to 1: the faster, the thicker.</summary>
    internal static float Thick(double speed) => (float)Math.Clamp((speed - WakeFrom) / (WakeAll - WakeFrom), 0, 1);
    /// <summary>Where it comes from: the tips of both wings, and the fallen star before the end of her tail. Metres in the slot's own axes, for her as she is made.</summary>
    internal static readonly IReadOnlyList<(Slot On, Vector3 At)> WakeAt = [(Slot.HandPalmL, new(-5.9f, 0, 0)), (Slot.HandPalmR, new(-5.9f, 0, 0)), (Slot.Generic09, new(0.825f, 0.234f, 0))];

    /// <summary>Seconds from one star that twinkles to the next: two or three a second over both wings.</summary>
    internal const double GlintLeast = 0.3, GlintMost = 0.6;

    /// <summary>Which star twinkles next, and after how many seconds. Never one of the two figures before it, so two neighbours never do it together.</summary>
    /// <param name="last">What this gave before; anything at first.</param>
    internal static (int Figure, int Star, double After) NextGlint((int Figure, int Before) last, Random by)
    {
        int figure;
        do figure = by.Next(Figures.Count); while (figure == last.Figure || figure == last.Before);
        var bright = Figures[figure].Bright;
        return (figure, bright[by.Next(bright.Count)], GlintLeast + (GlintMost - GlintLeast) * by.NextDouble());
    }
}
