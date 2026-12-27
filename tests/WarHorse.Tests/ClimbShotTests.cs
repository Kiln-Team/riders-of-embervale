// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The first picture of the climb onto a dragon that lies on a hill: it goes along with the ground they climb from, and on level ground it is what it always was.</summary>
public sealed class ClimbShotTests
{
    private static ClimbsOnWay Plan(MountSide side, Slope slope, float ground = 0)
    {
        var at = ClimbsOnWay.Stand(side);
        return ClimbsOnWay.Plan(false, new(at.X, ground, at.Y), ClimbWay.Turn(ClimbsOnWay.Neck + (side == MountSide.Left ? 86 : -86)), _ => ground, slope)!;
    }

    private static RideView First(ClimbsOnWay way) => DragonShots.Of(RideShot.Climbs, CinemaShots.All, way.Climb)[0];

    /// <summary>Where the picture is taken from and what it looks at, metres from her feet, her nose along z.</summary>
    private static (Vector3 Eye, Vector3 At) Of(RideView view)
    {
        var at = view.Round + Vector3.UnitY * view.Up;
        var (side, down) = (view.Side * MathF.PI / 180, view.Down * MathF.PI / 180);
        return (at + view.Away * new Vector3(-MathF.Sin(side) * MathF.Cos(down), MathF.Sin(down), -MathF.Cos(side) * MathF.Cos(down)), at);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void OnLevelGroundItIsAsItWas(bool left)
    {
        var (eye, at) = Of(First(Plan(left ? MountSide.Left : MountSide.Right, default)));
        Assert.Equal((1.25f, 2.45f), (MathF.Round(at.Y, 3), MathF.Round(eye.Y, 3)));
    }

    /// <summary>She lies along the hill, and so does what is asked of the ground: it is a plane through her feet.</summary>
    [Theory]
    [InlineData(0.25f, 0), InlineData(0.35f, 0), InlineData(0.5f, 0), InlineData(-0.35f, 0), InlineData(0, 0.35f), InlineData(0, -0.35f), InlineData(0.3f, 0.3f)]
    public void OnAHillItLooksAtThemAndNotIntoTheGround(float ahead, float right)
    {
        var normal = Vector3.Normalize(new Vector3(-right, 1, -ahead));
        var axis = Vector3.Cross(Vector3.UnitY, normal);
        var tilt = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Asin(axis.Length()));
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
        {
            var (eye, at) = Of(First(Plan(side, new Slope(tilt))));
            for (var t = 0f; t <= 1; t += 0.05f)
            {
                var place = Vector3.Lerp(at, eye, t);
                var over = place.Y - (ahead * place.Z + right * place.X);
                Assert.True(over > 0.45f, $"{side}: {over:0.00} m over the ground, {t:0%} of the way to the eye");
            }
            Assert.InRange(at.Y - (ahead * at.Z + right * at.X), 0.85f, 1.9f);
        }
    }
}
