// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnBoxesTests
{
    private static readonly WorldPosition s_home = new(4000, 300, -2500);
    private static Vector3 Off(WorldPosition at) => new((float)(at.X - s_home.X), (float)(at.Y - s_home.Y), (float)(at.Z - s_home.Z));

    /// <summary>Things of all widths, from a post to a wall longer than several squares.</summary>
    private static List<HuntSolid> Things(Random random, int count) =>
    [
        .. Enumerable.Range(0, count).Select(i =>
        {
            double Wide() => i % 12 == 0 ? random.NextDouble() * 70 : 0.1 + random.NextDouble() * 6;
            var (x, y, z) = (s_home.X + random.NextDouble() * 300 - 150, s_home.Y + random.NextDouble() * 40, s_home.Z + random.NextDouble() * 300 - 150);
            return new HuntSolid($"thing {i}", new(x, y, z), new(x + Wide(), y + 1 + random.NextDouble() * 20, z + Wide()));
        }),
    ];

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 12)]
    [InlineData(4, 900)]
    public void ItFindsWhatALookAtEveryThingFinds(int seed, int count)
    {
        var random = new Random(seed);
        var things = Things(random, count);
        var boxes = new OwnBoxes(things, Off);
        var all = things.Select(t => (Min: Off(t.Min), Max: Off(t.Max))).ToList();
        Assert.Equal(all, boxes.All.ToArray());
        List<(Vector3 Min, Vector3 Max)> found = [];
        for (var i = 0; i < 400; i++)
        {
            // Also places where nothing stands any more, to each side.
            var (left, low) = ((float)random.NextDouble() * 500 - 250, (float)random.NextDouble() * 500 - 250);
            var (right, high) = (left + (float)random.NextDouble() * 60, low + (float)random.NextDouble() * 60);
            boxes.Near(left, right, low, high, found);
            var meant = all.Where(b => b.Min.X <= right && b.Max.X >= left && b.Min.Z <= high && b.Max.Z >= low).ToList();
            Assert.Equal(meant.OrderBy(b => b.Min.X).ThenBy(b => b.Min.Z), found.OrderBy(b => b.Min.X).ThenBy(b => b.Min.Z));
        }
    }
}
