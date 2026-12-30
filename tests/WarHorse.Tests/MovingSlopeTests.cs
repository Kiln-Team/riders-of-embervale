// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class MovingSlopeTests
{
    // Hold each measured grade long enough to separate preview errors from changes
    // of grade. Supply the server transform and client cells only, with no feet.
    [Theory]
    [InlineData(11.0, 23.0, -9.7, 16.1, -7.4, 0.094)]
    [InlineData(12.8, -19.8, 20.7, -10.0, 13.3, 0.056)]
    [InlineData(7.1, 19.2, 27.6, 7.7, 13.6, 0.085)]
    public void SteadyDiagonalFollowsClientGroundAtRidingSpeed(double pace, double along, double across,
        double serverPitch, double serverRoll, double groundOverServer)
    {
        const double rad = Math.PI / 180;
        double Ground(double x, double z) => z * Math.Tan(along * rad) + x * Math.Tan(across * rad);
        GroundHeightReading? Read(WorldPosition p, double down) => new GroundHeightReading(true, null, true, Ground(p.X, p.Z));
        var turn = new HorseSprings.Lie(Quaternion.Identity).With(serverPitch * rad, serverRoll * rad);
        foreach (var mount in Mounts.All)
        {
            var body = new HorseSprings.Body();
            body.Is(mount);
            for (var i = 0; i < 300; i++)
            {
                // 30 updates and 60 pictures per second.
                var z = i / 2 * pace / 30;
                var sent = new HorseSprings.Stance {
                    Y = (long)((Ground(0, z) - groundOverServer) * HorseSprings.Stance.One),
                    Z = (long)(z * HorseSprings.Stance.One), Turn = turn,
                };
                var drawn = body.Draw(sent, i / 60.0, Read);
                if (i < 240) continue;
                var pose = new HorseSprings.Lie(drawn.Turn);
                Assert.InRange(Math.Abs(pose.Across / rad - across * mount.Footing.Across), 0, 0.1);
                Assert.InRange(Math.Abs(pose.Along / rad - along), 0, mount.Footing.LegsTake + 0.1);
                if (mount.Key == "pegasus" && pace == 11)
                {
                    Assert.InRange(pose.Along / rad, 20.9, 21.2);
                    Assert.InRange(Math.Abs(drawn.Y / HorseSprings.Stance.One - Ground(0, z)), 0, 0.09);
                }
            }
        }
    }
}
