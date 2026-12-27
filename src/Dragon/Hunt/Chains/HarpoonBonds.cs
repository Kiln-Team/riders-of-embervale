// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The two chains across her while she lies bound (HARPOON ART's: out/dragon/chains/CHAINS.md, "the chains across her are in"): one over the base of her neck, one over the wing that is up. One creature tied to her root, and the
/// same one once more for their glow; both have the seconds of her own clips and begin with them. Here is what they show, step by step.
/// </summary>
internal sealed class HarpoonBonds
{
    internal const string Kind = "harpoon-bonds", Glow = "harpoon-bonds-heat", Waits = "bonds_waits";
    /// <summary>What the glow wears.</summary>
    internal static readonly Guid GlowLooks = HorseModels.IdOf("models/harpoon/bonds_heat");
    internal static readonly IReadOnlyList<string> States = [Waits, .. new[] { "bonds_crash", "bonds_lies", "bonds_free", "bonds_burns" }.SelectMany(static s => new[] { s + "_left", s + "_right" })];

    /// <summary>The links that burst in her rage lie there until that second of their clip, and lose so much of their light in a second.</summary>
    internal const double BurnsFor = 9;
    internal const float CoolsBy = 0.6f;

    /// <summary>Over her body each of them tears, or bursts, to both sides: from there to there, metres from her root, x to her right, as she lies on her left side.</summary>
    internal readonly record struct Across(Vector3 From, Vector3 To, Vector3 AndTo);
    internal static readonly Across
        NeckTears = new(new(0.2f, 3.48f, 1.03f), new(-2.34f, 0, 2.48f), new(1.2f, 0, 2.43f)), WingTears = new(new(1.77f, 3.27f, 1.28f), new(2.12f, 0, 3.15f), new(1.44f, 0, -2.11f)),
        WingBursts = new(new(1.76f, 3.16f, 0.58f), new(2.11f, 0, 3.15f), new(1.42f, 0, -2.11f)), NeckBursts = new(new(0.17f, 4.59f, -0.22f), new(-1.34f, 0, 1.35f), new(1.24f, 0, 1.47f));

    private double _for;

    /// <summary>The state of both.</summary>
    internal string Shows { get; private set; } = Waits;
    /// <summary>How bright the glow is, 0 to 1.</summary>
    internal float Light { get; private set; }

    /// <param name="fell">Seconds since she struck the ground; below 0: she hasn't yet.</param>
    /// <param name="crash">So long her own clip of that goes on.</param>
    /// <param name="left">She lies on her left side.</param>
    /// <param name="heat">Of the chains that hold her.</param>
    internal void Step(HuntTied tied, double fell, double crash, bool left, float heat, double seconds)
    {
        var shows = Of(tied, fell, crash, left);
        // Nothing holds her any more as the last one bursts, but its links still fall and lie there. If her rage was cut short before that, they are gone with it.
        if (shows == Waits && Burns(Shows) && _for + seconds is var on && on >= HuntClips.ChainsBurst[^1] - 0.1 && on < BurnsFor) shows = Shows;
        _for = shows == Shows ? _for + seconds : 0;
        Shows = shows;
        Light = !Burns(shows) ? 0 : tied == HuntTied.Burns ? heat : (float)Math.Clamp(1 - CoolsBy * (_for - HuntClips.ChainsBurst[^1]), 0, 1);
    }

    private static bool Burns(string state) => state.StartsWith("bonds_burns", StringComparison.Ordinal);

    internal static string Of(HuntTied tied, double fell, double crash, bool left) => (tied switch
    {
        HuntTied.Falls when fell >= 0 => "bonds_crash",
        HuntTied.Lies => fell < crash ? "bonds_crash" : "bonds_lies",
        HuntTied.Frees => "bonds_free",
        HuntTied.Burns => "bonds_burns",
        _ => null,
    }) is { } state ? state + (left ? "_left" : "_right") : Waits;
}
