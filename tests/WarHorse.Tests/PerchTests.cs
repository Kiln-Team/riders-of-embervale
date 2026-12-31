// SPDX-License-Identifier: MIT
using Kiln;
using System.Numerics;
using Xunit;
using static WarHorse.WallSense;

namespace WarHorse.Tests;

/// <summary>Ten-centimetre voxels, lip at Y=0, approached from negative Z. The ceiling is a shelf with air below it.</summary>
internal sealed class PerchCliff(string shape)
{
    internal bool Gone, Unknown;
    internal int Rays;
    internal WallSense Sense() => new(Cast);

    private bool Solid(WorldPosition at)
    {
        if (Gone) return false;
        var y = Math.Floor(at.Y * 10) / 10;
        var z = Math.Floor(at.Z * 10) / 10;
        return shape switch
        {
            "face" => z >= 0,
            "slope" => y < z * 0.75,
            "flat" => y < -2,
            "ceiling" => z >= 0 && y is < 0 and >= -2,
            "thin" => z >= 0 && y is < 0 and >= -0.5,
            "narrow" => z is >= 0 and < 1 && y < 0,
            "blocked" => z >= 0 && (y < 0 || y > 2),
            "step" => z >= (y < -0.5 ? 0 : 0.3) && y < 0,
            "round" => z >= 0 && y < 0 && (z >= 0.4 || y < -0.4 || Math.Pow(z - 0.4, 2) + Math.Pow(y + 0.5, 2) <= 0.21),
            _ => z >= 0 && y < 0,
        };
    }

    private VoxelRayResult Cast(WorldPosition start, WorldPosition to)
    {
        Rays++;
        if (Unknown) return new(false, "NotLoaded", null);
        var way = Delta(to, start);
        var steps = Math.Max(1, (int)Math.Ceiling(way.Length() * 100));
        for (var i = 0; i <= steps; i++)
        {
            var at = Add(start, way * ((float)i / steps));
            if (Solid(at)) return new(true, null, new(at, at.DistanceTo(start), 999, (ushort)(shape switch { "roof" => 139, "snow" => 8, "earth" => 1, "lava" => 34, "tar" => 51, _ => 4 })));
        }
        return new(true, null, null);
    }

    internal Probe Scan(Perches how, WorldPosition feet, Vector3 ahead, out PerchGrip grip)
    {
        var search = new PerchSearch(how, Sense());
        grip = default;
        for (var i = 0; i < 9; i++)
        {
            var before = Rays;
            var found = search.Find(feet, ahead, 1.0 / 30, out grip);
            Assert.InRange(Rays - before, 1, 6);
            if (found == Probe.Yes) return found;
        }
        return Probe.No;
    }

    internal void Contacts(WorldPosition feet, Quaternion turn, Perches how)
    {
        foreach (var sign in new[] { -1, 1 })
        {
            WorldPosition Point(Vector3 foot) => Add(feet, Vector3.Transform(foot with { X = sign * foot.X }, turn));
            var talon = Point(how.Fore);
            var paw = Point(how.Hind);
            // Either side of the contact must be air then rock, including on the diagonal of the rounded edge.
            Assert.False(Solid(talon with { Y = talon.Y + 0.04 }));
            // It can come to rest right on the border of two cells.
            Assert.True(Solid(talon with { Y = talon.Y - 0.04 }) || Solid(talon with { Y = talon.Y - 0.04, Z = talon.Z + 0.01 }), $"fore {talon}");
            Assert.False(Solid(paw with { Z = paw.Z - 0.04 }));
            Assert.True(Solid(paw with { Z = paw.Z + 0.04 }), $"hind {paw}");
            Assert.False(Solid(feet));
        }
    }
}

/// <summary>Rock as the game's own rays see it: cells of half a metre, to the sides all of them, and exactly as high up as they are filled. The land in front of the edge lies 20 m lower.</summary>
/// <param name="turned">Which way the wall faces, in degrees.</param>
/// <param name="round">Metres the shelf has dropped at the very edge, and half as much a metre further in.</param>
internal sealed class CellCliff(double turned, double round = 0.4)
{
    internal bool Dug;

    internal double High(double x, double z)
    {
        (x, z) = ((Math.Floor(x * 2) + 0.5) / 2, (Math.Floor(z * 2) + 0.5) / 2);
        var (sin, cos) = Math.SinCos(turned * Math.PI / 180);
        var into = -x * sin - z * cos;
        return into < 0 || Dug ? -20 : 0.1 * Math.Sin(1.3 * x + 0.7 * z) + 0.25 * Math.Min(into, 3) - round * Math.Pow(2, -into);
    }

    internal WallSense Sense() => new(Cast);

    internal VoxelRayResult Cast(WorldPosition from, WorldPosition to)
    {
        var way = Delta(to, from);
        var steps = Math.Max(1, (int)Math.Ceiling(way.Length() * 100));
        for (var i = 0; i <= steps; i++)
        {
            var at = Add(from, way * ((float)i / steps));
            if (at.Y < High(at.X, at.Z)) return new(true, null, new(at, at.DistanceTo(from), 999, 16));
        }
        return new(true, null, null);
    }
}

public sealed class PerchTests
{
    /// <summary>A player who flies at a ledge that looks good catches it, whichever way it faces and however its cells fall.</summary>
    [Fact]
    public void InTheGamesOwnRockItTakesHoldWhicheverWayTheWallFaces()
    {
        using var mounts = TwoMounts.Load();
        var how = Mounts.Of("gryphon-gold").Perches!;
        for (var turned = 0; turned < 360; turned += 9)
            foreach (var high in new[] { -1.0, 0, 1 })
                foreach (var aside in new[] { 0, 20 })
                {
                    CellCliff cliff = new(turned);
                    var (way, search) = ((turned + 180 + aside) * Math.PI / 180, new PerchSearch(how, cliff.Sense()));
                    Vector3 ahead = new((float)Math.Sin(way), 0, (float)Math.Cos(way));
                    var (found, grip) = (Probe.No, default(PerchGrip));
                    // Five metres a second, thirty looks a second.
                    for (var left = 8.0; left > 2 && found != Probe.Yes; left -= 5 / 30.0) found = search.Find(Add(new(0, high, 0), -ahead * (float)left), ahead, 1 / 30.0, out grip);
                    Assert.True(found == Probe.Yes, $"faces {turned}, {high} m over it, {aside} degrees aside");
                    Assert.InRange(Math.Abs(Handling.Off(grip.Heading, turned + 180)), 0, 20);
                    var hind = grip.HindAt(how);
                    foreach (var sign in new[] { -1, 1 })
                    {
                        // No foot hangs in the air, and none is deep in the rock.
                        var talon = grip.At(how.Inset, 0, sign * how.Fore.X);
                        Assert.InRange(talon.Y - cliff.High(talon.X, talon.Z), -0.3, 0.3);
                        var paw = Add(hind, grip.Side * (sign * how.Hind.X));
                        Assert.False(cliff.Cast(Add(paw, -grip.In * 2), Add(paw, -grip.In * 0.35f)).Hit is not null, $"faces {turned}: a paw deep in the rock");
                        Assert.True(cliff.Cast(paw, Add(paw, grip.In * 0.35f)).Hit is not null, $"faces {turned}: a paw in the air");
                    }
                    // Nothing has changed, however its cells fall. And then somebody digs it away.
                    Assert.Equal(Probe.Yes, search.StillThere());
                    cliff.Dug = true;
                    Assert.Equal(Probe.No, search.StillThere());
                }
    }

    [Theory]
    [InlineData("sharp")]
    [InlineData("round")]
    [InlineData("step")]
    [InlineData("ceiling")]
    [InlineData("snow")]
    [InlineData("earth")]
    public void BothPairsFindTheStoneFromAboveBelowAndEitherSide(string shape)
    {
        using var mounts = TwoMounts.Load();
        var how = Mounts.Of("gryphon-gold").Perches!;
        var cliff = new PerchCliff(shape);
        foreach (var yaw in new[] { -24, -12, 0, 12, 24 })
        foreach (var high in new[] { -1.4, -0.7, 0, 0.7, 1.4 })
        foreach (var distance in new[] { 2, 4, 6 })
        {
            var angle = (float)Flying.Radians(yaw);
            var ahead = new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle));
            var result = cliff.Scan(how, new(0, high, -distance), ahead, out var grip);
            Assert.True(result == Probe.Yes, $"{shape}, yaw {yaw}, y {high}, {distance} m");
            Assert.InRange(Math.Abs(grip.Heading), 0, 1);
            var turn = Quaternion.CreateFromYawPitchRoll((float)Flying.Radians(grip.Heading), -(float)Flying.Radians(grip.Pitch), 0);
            cliff.Contacts(grip.Feet, turn, how);
        }
    }

    [Theory]
    [InlineData("roof")]
    [InlineData("lava")]
    [InlineData("tar")]
    [InlineData("thin")]
    [InlineData("face")]
    [InlineData("slope")]
    [InlineData("flat")]
    [InlineData("blocked")]
    public void NoPurchase(string shape)
    {
        using var mounts = TwoMounts.Load();
        var how = Mounts.Of("gryphon-gold").Perches!;
        var cliff = new PerchCliff(shape);
        Assert.Equal(Probe.No, cliff.Scan(how, new(0, 0, -5), Vector3.UnitZ, out _));
    }

    [Fact]
    public void UnknownIsNotAnEdgeAndARealEdgeCanBeTooNarrowToStandOn()
    {
        using var mounts = TwoMounts.Load();
        var how = Mounts.Of("gryphon-gold").Perches!;
        var cliff = new PerchCliff("narrow") { Unknown = true };
        var search = new PerchSearch(how, cliff.Sense());
        Probe Look() => search.Find(new(0, 0, -5), Vector3.UnitZ, 0.05, out _);
        Assert.Equal(Probe.Later, Look());
        cliff.Unknown = false;
        Assert.Equal(Probe.Later, Look());
        Assert.Equal(Probe.Later, Look());
        Assert.Equal(Probe.Yes, Look());
        Assert.Equal(Probe.Yes, search.StillThere());
        Assert.Equal(Probe.No, search.CanStand(out _));
        cliff.Gone = true;
        Assert.Equal(Probe.No, search.StillThere());
    }
}
