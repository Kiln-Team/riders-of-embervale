// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What blows may take from an animal that nobody is to kill now (<see cref="IWildPlay.Spares"/>). Several of one moment all tell its health from before the first of them, so what they took is kept for some steps.</summary>
internal sealed class LeastHealth
{
    private const ulong Steps = 4;
    private readonly List<(EntityId Body, ulong Step, int Took)> _took = [];

    /// <param name="step">The server's step now, not the one the blow tells: a blow that a mod deals (Combat.Damage, spells) tells none.</param>
    /// <param name="before">Its health before the blow, and all it can have; below 0 when nobody knows: then nothing is taken.</param>
    /// <param name="spares">The share of its full health that is left in any case.</param>
    /// <returns>So much of the amount is taken.</returns>
    internal int Takes(EntityId body, ulong step, int amount, int before, int max, double spares)
    {
        _took.RemoveAll(took => took.Step > step || step - took.Step >= Steps);
        if (before < 0 || max <= 0) return 0;
        foreach (var took in _took)
            if (took.Body == body) before -= took.Took;
        var takes = Math.Min(amount, Math.Max(0, before - (int)Math.Ceiling(max * spares)));
        if (takes > 0) _took.Add((body, step, takes));
        return takes;
    }
}
