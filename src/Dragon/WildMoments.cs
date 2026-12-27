// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The moments of a dragon without a rider of her own, as the server flies her: on a visit, in a hunt, and while she is tamed. Only for what she stirs up below her (<see cref="OwnWash"/>); all else of her flight each screen works
/// out by itself, as for one that is ridden (<see cref="OwnInTheAir"/>). Nothing of the game.
/// </summary>
internal sealed class WildMoments
{
    private readonly OwnMoments _moments = new();
    private double _at, _burns, _leaves = 1;

    /// <param name="over">Metres from her feet down to the ground or the water; null: nobody can tell.</param>
    /// <returns>Null: she flies in no clip, but stands, falls or lies.</returns>
    internal OwnOver? Step(double seconds, in DragonStep step, WorldPosition feet, double? over, double size)
    {
        _at = step.Began ? 0 : _at + seconds;
        var (clip, order) = (OwnAirClips.Of(step.Clip.Name), step.Order);
        var speed = order.Velocity.Length();
        var path = speed > 1e-3 ? Math.Asin(Math.Clamp(order.Velocity.Y / speed, -1, 1)) * 180 / Math.PI : 0;
        _moments.Step(seconds, new(clip, _at, speed, path, order.Bank, 1, over ?? double.PositiveInfinity));
        // Whoever stands below has to see where it burns, as long as it does; and in a fight the marks of all her blows.
        _burns = step.Clip.Flames(_at) ? DragonNumbers.StripBurns : Math.Max(0, _burns - seconds);
        var leaves = step.Fights || _burns > 0 ? OwnMoments.AimLeaves : 1;
        _leaves += (leaves - _leaves) * (1 - Math.Exp(-seconds / (leaves > _leaves ? 0.4 : 0.25)));
        return clip is null ? null : new(seconds, feet, order.Attitude, order.Velocity, over, size, _moments, _leaves);
    }
}
