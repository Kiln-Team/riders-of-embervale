// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One fire that a rider holds back, as this screen counts it from the server's words: what is in her jaws goes by it (<see cref="DragonCharges"/>), and the stars on her wings (<see cref="NightShow"/>).</summary>
internal sealed class HeldFire
{
    /// <summary>Seconds by which it may differ from what the server says before it is set to that: a word comes a little late, and not always equally late.</summary>
    private const double Apart = 0.15;

    internal DragonPhase Phase { get; private set; } = DragonPhase.Sign;
    /// <summary>When it began, by this game's clock; when it ended, and for how long it had been held then.</summary>
    internal double Since { get; private set; }
    internal double Ended { get; private set; }
    internal double Held { get; private set; }
    internal float Size { get; private set; } = 1;
    private double _heardAt;

    /// <summary>A word of the server's about the fire of one body.</summary>
    /// <param name="last">The one this screen has of her.</param>
    /// <returns>The one it is about from now on: the same, or a new one. Null: it ends a fire that this screen never saw.</returns>
    internal static HeldFire? Hears(HeldFire? last, DragonChargeWord word, double now)
    {
        if (word.Phase != DragonPhase.Sign)
        {
            if (last is { Phase: DragonPhase.Sign }) last.Over(word.Phase, word.Held, now);
            return last;
        }
        // A new one, though the smoke of the last isn't gone yet.
        if (last is not { Phase: DragonPhase.Sign }) last = new() { Since = now - word.Held };
        else if (Math.Abs(now - last.Since - word.Held) > Apart) last.Since = now - word.Held;
        (last._heardAt, last.Size) = (now, word.Size);
        return last;
    }

    /// <summary>One that nobody says anything more about is broken off.</summary>
    internal void Silence(double now)
    {
        if (Phase == DragonPhase.Sign && now - _heardAt > DragonCharges.Silence) Over(DragonPhase.Over, now - Since, now);
    }

    private void Over(DragonPhase how, double held, double now) => (Phase, Held, Ended) = (how, held, now);
}
