// SPDX-License-Identifier: MIT
namespace WarHorse.Tests;

/// <summary>
/// Somebody who just flies about, over flat ground and with no plan. Along with the boost while there is plenty of breath, up again when the ground comes near, with the
/// boost or with a beat or two, down when there is height and the bar gets low, and now and then for fun. They see the bar as one sees it, plenty, some, little, and
/// don't count; every change of mind takes them a moment, and they never do anything at the right tenth of a second.
/// </summary>
internal static class OrdinaryRider
{
    /// <param name="Seconds">Until the ground, or the most.</param>
    /// <param name="Middle">The share of the time with the bar between a quarter and three quarters.</param>
    /// <param name="Empty">The share of the time in which the wings refuse.</param>
    /// <param name="Low">The share of the time with less than a tenth.</param>
    internal readonly record struct Flown(double Seconds, double Middle, double Empty, double Low, double Average, double Height, int Beats, double Boosts, int Dives);

    /// <param name="careless">Their wings beat and boost for as long as there is any breath.</param>
    internal static Flown Fly(int seed, AirToll toll, double most = 420, bool careless = false)
    {
        var (random, air, dives) = (new Random(seed), new Air(14, 40) { Toll = toll }, 0);
        double Some(double from, double to) => from + random.NextDouble() * (to - from);
        bool Down() => air.At.Y <= 1 || air.T >= most;
        while (!Down())
        {
            var (high, bar) = (air.At.Y, air.Wind.Share);
            var (plenty, some) = careless ? (0.1, 0.02) : (Some(0.4, 0.55), Some(0.2, 0.35));
            if (high < 16 && bar > plenty)
            {
                var (to, stops) = (Some(35, 65), careless ? 0 : Some(0.2, 0.3));
                air.Pitch = Some(14, 34);
                air.Until(r => r.Y > to || r.Share < stops || Down(), Some(4, 8), 1, sprint: true);
            }
            else if (high < 16 && (bar > some || high < 9) && !air.Wind.Spent)
            {
                air.Pitch = Some(-2, 12);
                for (var i = random.Next(1, 3); i > 0 && !Down(); i--) air.Fly(0.1, 1, beat: true).Until(_ => Down(), 0.9, 1);
            }
            else if (high > 26 && (bar < plenty || random.Next(4) == 0))
            {
                var to = Some(8, 14);
                air.Pitch = -Some(24, 55);
                air.Until(r => r.Y < to + 0.35 * -r.Up || Down(), 8, 1);
                // The speed of it carries them up again.
                air.Pitch = random.Next(2) == 0 ? Some(10, 35) : Wings.LevelLook;
                air.Until(r => r.Speed < 17 || Down(), Some(1.2, 3), 1);
                dives++;
            }
            else if (bar > plenty)
            {
                air.Pitch = Wings.LevelLook + Some(-4, 8);
                air.Yaw += random.Next(3) == 0 ? Some(-90, 90) : 0;
                air.Until(r => r.Y < 6 || Down(), Some(2, 6), 1, sprint: true);
                if (random.Next(4) == 0) air.Fly(0.1, 1, beat: true);
            }
            air.Pitch = Wings.LevelLook + Some(-2, 4);
            air.Until(_ => Down(), Some(0.5, 2.5), 1);
        }
        var rows = air.Rows;
        return new(air.T, rows.Average(r => r.Share is >= 0.25 and <= 0.75 ? 1.0 : 0), rows.Average(r => r.Spent ? 1.0 : 0), rows.Average(r => r.Share < 0.1 ? 1.0 : 0),
            rows.Average(r => r.Share), rows.Average(r => r.Y), rows.Count(r => r.Beat), rows.Average(r => r.Powers ? 1.0 : 0), dives);
    }
}
