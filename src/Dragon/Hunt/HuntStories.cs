// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>One of the game's places with a story or a use: of what kind, where its marker stands, how far its form goes from its own middle, and what lies in that form.</summary>
internal readonly record struct HuntStory(string Kind, WorldPosition Marker, double Radius, Func<WorldPosition, bool> Holds);

/// <summary>
/// Whether her blows reach the land of such a place. One point isn't enough for that: a bowl of 18 m is cut by a ball whose middle is 12 m up in the air, so the box of a flat place is missed from there; a place whose edge lies
/// under the rim isn't seen from the middle; and the boxes of the hollow halls lie altogether under the ground.
/// </summary>
internal static class HuntStories
{
    /// <summary>A marker stands beside the middle of its form by as much as the form is wide, and the corners are farther out than the sides: by the map's own data nothing of a place is farther from its marker than so many times its radius.</summary>
    internal const double Form = 2.2;
    /// <summary>No hole of hers is wider than this from its middle, however large the ball is that cuts it.</summary>
    private const double Widest = HuntGround.BowlWide / 2;
    /// <summary>So far up from the deepest point it is asked, in such steps: the ground at the rim on a slope is in it, too.</summary>
    private const double Up = 12, Step = 2;

    /// <summary>The kind of the first place that has to be left whole there; null: there is none.</summary>
    /// <param name="at">The middle of the ball that takes the ground.</param>
    /// <param name="vault">The kind of a vault so near that its cells have to be looked at (<see cref="HuntVaults"/>), whatever its form says: they go on under the meadow, and stand beside it. Empty: there is none.</param>
    internal static string? Keeps(IReadOnlyList<HuntStory> all, WorldPosition at, float radius, out string vault)
    {
        vault = "";
        foreach (var story in all)
        {
            var (x, z) = (story.Marker.X - at.X, story.Marker.Z - at.Z);
            var far = story.Radius * Form + Math.Max(radius, HuntVaults.Walls);
            if (x * x + z * z > far * far) continue;
            if (HuntVaults.Kinds.Contains(story.Kind)) vault = story.Kind;
            else if (Touches(story, at, radius)) return story.Kind;
        }
        return null;
    }

    private static bool Touches(in HuntStory story, WorldPosition at, float radius)
    {
        var rim = Math.Min(radius * 0.9, Widest);
        for (var i = -1; i < 8; i++)
        {
            var (side, ahead) = i < 0 ? (0, 0) : Math.SinCos(i * Math.PI / 4);
            for (var up = 0.0; up <= Up; up += Step)
                if (story.Holds(new(at.X + side * rim, at.Y - radius + up, at.Z + ahead * rim))) return true;
        }
        return story.Holds(at);
    }
}
