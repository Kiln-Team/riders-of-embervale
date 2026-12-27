// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One stride of a line of tracks.</summary>
/// <param name="Yaw">The way it was walked, in degrees.</param>
internal readonly record struct Print(Flat At, double Yaw);

/// <summary>
/// The line of strides that leads towards a hunting animal's spot. It comes from far off in gentle bends and ends a little before the spot. It is the same for the same herd on the same day, and another one the
/// next day.
/// </summary>
internal static class HunterTracks
{
    /// <summary>From the far end to the near one.</summary>
    /// <param name="turned">The same line, so many degrees farther round the spot (<see cref="HunterWay"/>).</param>
    internal static IReadOnlyList<Print> Line(HunterLife life, Flat spot, ulong seed, int day, double turned = 0)
    {
        var dice = new WildDice(WildDice.Mix(seed, (ulong)day, WildDice.Of("tracks")));
        var far = dice.Between(life.Line.Least, life.Line.Most);
        // It is laid from the spot outwards, and swings about one way: so it bends, and never turns back on itself.
        var (way, swing, wave, from) = (dice.Between(0, 360) + turned, dice.Between(15, 30), dice.Between(30, 50), dice.Between(0, 2 * Math.PI));
        var at = spot;
        List<Print> prints = [];
        for (var gone = life.Stride; gone <= far; gone += life.Stride)
        {
            var yaw = way + swing * Math.Sin(2 * Math.PI * gone / wave + from);
            at = at.Along(yaw, life.Stride);
            if (gone >= life.Stops) prints.Add(new(at, Handling.Off(yaw + 180, 0)));
        }
        prints.Reverse();
        return prints;
    }
}
