// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Where "Finish it" is offered round the head of a dragon that lies there. The game shows somebody a prompt from 1.25 m off, from their feet to the thing that has it. In the middle of her head, almost
/// a metre over the ground, that is hardly more than her skull: one
/// place in seven round it had the prompt, and none where the ground lies half a metre lower. She lies in ground that she has torn up herself. So there are some on the ground, on each side of it and before her mouth.
/// </summary>
internal static class FinishPlaces
{
    /// <summary>Metres from the feet to a prompt from which the game shows it.</summary>
    internal const float Shows = 1.25f;
    /// <summary>Over the ground: near to the feet of whoever stands there, also on a clod or in a hole.</summary>
    internal const float High = 0.4f;
    /// <summary>In a crater the ground can be two metres below her. They can still finish her there, even without the walk up her jaw. Leave a little room for the slope.</summary>
    internal const float Above = 2.1f;
    private const float Below = 2.25f;
    /// <summary>The ground is looked for from so high over hers, for she may lie under a roof.</summary>
    internal const float LooksFrom = 2.5f;

    /// <summary>The way from the middle of her head to her mouth, as one on her: she lies with it turned a little to her left.</summary>
    internal static readonly Vector2 Muzzle = Vector2.Normalize(new(-0.24f, 0.97f));
    /// <summary>Metres ahead of the middle of her head, and to its right.</summary>
    private static readonly Vector2[] s_round = [new(0.3f, -1), new(0.3f, 1), new(1.3f, -0.9f), new(1.3f, 0.9f), new(2.3f, -0.5f), new(2.3f, 0.5f)];
    /// <summary>One that is too near to where one climbs on goes so much farther ahead at the most; after that it isn't there.</summary>
    private const float Ahead = 1.2f;

    /// <summary>"Climb on" stands on either side of her neck, up to so far behind the place where one climbs: it keeps 2.5 m away from the middle of her head, and as far from all of these. So nobody ever gets both at once.</summary>
    internal const float FromClimbs = NeckPrompts.FromHead, ClimbsBack = NeckPrompts.BackMost;

    /// <summary>Those on the ground; the one in her head comes to them.</summary>
    /// <param name="head">The middle of her head, in the world.</param>
    /// <param name="ground">How high the ground is below a place; null: nobody knows.</param>
    internal static IEnumerable<WorldPosition> Of(EntityTransform her, float size, WorldPosition head, Func<WorldPosition, double?> ground)
    {
        var middle = SaddleRoom.OnHorse(her, head);
        Vector2 at = new(middle.X, middle.Z), side = new(Muzzle.Y, -Muzzle.X);
        var climbs = Climbs(size).Where(c => Vector2.Distance(c, at) >= FromClimbs).ToArray();
        foreach (var one in s_round)
            for (var more = 0f; more <= Ahead; more += 0.1f)
            {
                var place = at + (Muzzle * (one.X + more) + side * one.Y) * size;
                if (climbs.Any(c => Vector2.Distance(c, place) < FromClimbs)) continue;
                var there = SaddleRoom.InWorld(her, new(place.X, 0, place.Y));
                var high = ground(there with { Y = there.Y + LooksFrom }) ?? there.Y;
                if (high - there.Y is >= -Below and <= Above) yield return there with { Y = high + High };
                break;
            }
    }

    /// <summary>Everywhere one may be asked to climb on, as on her.</summary>
    private static IEnumerable<Vector2> Climbs(float size)
    {
        var back = ClimbsOnWay.OnHer(-Vector2.UnitY) - ClimbsOnWay.OnHer(default);
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
            for (var far = 0f; far <= ClimbsBack + 0.01f; far += 0.05f) yield return ClimbsOnWay.Stand(side, size) + back * (far * size);
    }
}
