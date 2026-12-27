// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Her weight as she walks and turns: when one of her four comes down, by the seconds of the clip (models/dragon-flight.json), and where under her that is.</summary>
internal static class DragonFootfalls
{
    /// <summary>Each of her four where it comes down, read off the clips themselves (models/dragon-ground-clips.glb): metres of her full size, X to her right, Z ahead.
    /// In the order in which left and right of a pair stand beside one another.</summary>
    private static readonly (string What, Vector3 Walking, Vector3 TurningLeft)[] s_four =
    [
        ("leftFootStrikes", new(-1.45f, 0, 0), new(-1.05f, 0, -1.5f)),
        ("rightFootStrikes", new(1.45f, 0, 0), new(1.8f, 0, -0.85f)),
        ("leftHandStrikes", new(-4.5f, 0, 5.15f), new(-5.3f, 0, 2.8f)),
        ("rightHandStrikes", new(4.5f, 0, 5.15f), new(3.4f, 0, 4.9f)),
    ];

    /// <summary>Only in these clips she goes over the ground step by step; where a blow sets her feet down, the blow says it.</summary>
    private static bool Walks(string clip) => clip.StartsWith("walk", StringComparison.Ordinal) || clip.StartsWith("turn_", StringComparison.Ordinal)
        || clip.StartsWith("stalk", StringComparison.Ordinal) || clip.StartsWith("step_", StringComparison.Ordinal) || clip.StartsWith("burn_walk", StringComparison.Ordinal) || clip.StartsWith("burn_step", StringComparison.Ordinal);

    /// <summary>Where each of her four comes down from <paramref name="from"/> up to, not with, <paramref name="to"/> seconds after the clip began.</summary>
    internal static IEnumerable<Vector3> Between(DragonClip clip, double from, double to)
    {
        if (!Walks(clip.Name)) yield break;
        for (var which = 0; which < s_four.Length; which++)
            foreach (var at in DragonTables.Moments(clip.Name, s_four[which].What))
            {
                var next = clip.Loops ? at + Math.Ceiling((from - at) / clip.Seconds) * clip.Seconds : at;
                if (next >= from && next < to) yield return Place(clip.Name, which);
            }
    }

    private static Vector3 Place(string clip, int which)
    {
        if (clip.StartsWith("turn_left", StringComparison.Ordinal)) return s_four[which].TurningLeft;
        if (!clip.StartsWith("turn_right", StringComparison.Ordinal)) return s_four[which].Walking;
        // A turn to the right is the left one in a mirror.
        var other = s_four[which ^ 1].TurningLeft;
        return other with { X = -other.X };
    }
}
