// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Where a tamed dragon's head points her fire, and where her mouth is then, by the animator's table (<see cref="DragonTables.RideAim"/>). Two angles say it, in her own axes: to the side, and up from
/// straight ahead over her nose or down past her breast. They are also two numbers of her graph, so what one sees is what burns.
/// </summary>
internal static class OwnHead
{
    private static readonly DragonFireTable s_aim = DragonTables.RideAim;

    /// <summary>The height at which her neck does nothing of its own for the fire.</summary>
    internal static double Rests => s_aim.HeightAt0;
    /// <summary>Degrees to the side for all of the head's number.</summary>
    internal static double SideMost => s_aim.SideAt1;

    /// <summary>The two angles of a way in her own axes, and that way again, one metre long.</summary>
    internal static (double Side, double Height) Of(Vector3 way) => (Math.Asin(Math.Clamp(way.X, -1, 1)) * 180 / Math.PI, Math.Atan2(way.Y, way.Z) * 180 / Math.PI);
    internal static Vector3 Way(double side, double height)
    {
        var (s, h) = (side * Math.PI / 180, height * Math.PI / 180);
        return new((float)Math.Sin(s), (float)(Math.Cos(s) * Math.Sin(h)), (float)(Math.Cos(s) * Math.Cos(h)));
    }

    /// <summary>The height that a "climb" shows.</summary>
    internal static double HeightOf(double climb) => Within(0, s_aim.HeightAt0 + climb * s_aim.HeightAt1).Height;

    /// <summary>As near to it as there are poses.</summary>
    internal static (double Side, double Height) Within(double side, double height) => (Math.Clamp(side, s_aim.Sides[0], s_aim.Sides[^1]), Math.Clamp(height, s_aim.Heights[0], s_aim.Heights[^1]));

    /// <summary>What the graph is told: her head's number, from the middle, and "climb".</summary>
    /// <param name="turned">Degrees to the right the clip under it has turned her neck already (<see cref="Turned"/>).</param>
    internal static (double Head, double Climb) Numbers(double side, double height, double turned = 0)
    {
        if (turned != 0)
        {
            var bends = Of(Vector3.Transform(Way(side, height), HuntWay.Level(-(float)turned)));
            (side, height) = Within(bends.Side, bends.Height);
        }
        return (side / s_aim.SideAt1, (height - s_aim.HeightAt0) / s_aim.HeightAt1);
    }

    /// <summary>In the bends of her walk all of her neck goes round with them.</summary>
    /// <param name="turn">The graph's number for the bend.</param>
    internal static double Turned(double turn) => s_aim.Turned * Math.Clamp(turn, -1, 1);

    /// <summary>Metres from the point she turns about to where the fire leaves her mouth, in her own axes.</summary>
    /// <param name="clip">What she burns in.</param>
    /// <param name="turn">The graph's number for how she leans in it or bends, -1 to 1.</param>
    internal static Vector3 Mouth(string clip, double turn, double side, double height)
    {
        // As she stands she doesn't lean, and there is one clip.
        var home = s_aim.Home[clip];
        if (turn != 0) home = Vector3.Lerp(home, s_aim.Home[clip + (turn < 0 ? "_left" : "_right")], (float)Math.Min(1, Math.Abs(turn)));
        var ((i, right), (j, up)) = (Between(s_aim.Sides, side), Between(s_aim.Heights, height));
        var reach = Vector3.Lerp(Vector3.Lerp(s_aim.Reach[i][j], s_aim.Reach[i][j + 1], up), Vector3.Lerp(s_aim.Reach[i + 1][j], s_aim.Reach[i + 1][j + 1], up), right);
        return home + reach - DragonNumbers.Turns;
    }

    private static (int From, float Share) Between(double[] poses, double at)
    {
        var i = 0;
        while (i < poses.Length - 2 && poses[i + 1] < at) i++;
        return (i, (float)Math.Clamp((at - poses[i]) / (poses[i + 1] - poses[i]), 0, 1));
    }
}
