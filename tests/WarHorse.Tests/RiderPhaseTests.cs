// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Xunit;

namespace WarHorse.Tests;

public sealed class RiderPhaseTests
{
    // Client 27410447, 90 frames per gait, then gallop through frame 480. In a nested
    // blend the new gait's duration applies immediately, even while its poses mix.
    // Only the outer blend smooths the number used to advance its clock.
    private static double Share(Mount mount, bool outer)
    {
        double between = 0, share = 0;
        for (var frame = 0; frame < 480; frame++)
        {
            var gait = Math.Min(90, frame / 90 * 30);
            between = outer ? between + (gait - between) / (60 * Goes.Glides) : gait;
            share = (share + 1 / (60 * 4 * mount.Clips.StrideAt(between))) % 1;
        }
        return share;
    }

    [Fact]
    public void RidingUpThroughTheGaitsDoesNotLeaveTheHipsBehind()
    {
        foreach (var mount in Mounts.All.Where(m => m.Clips.GoInStep))
        {
            var file = Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", mount.Key + ".animations.json");
            var body = JsonNode.Parse(File.ReadAllText(file))!["animations"]!.AsObject().First().Value!["states"]![Goes.State]!["blend"]!;
            var pose = RiderRoom.Pose(RiderRoom.Of(mount.Rider.Full(RiderPose.Walk))!.Value.State);
            var outer = body["input"]!.GetValue<string>() == Goes.Gait;
            var rider = pose.Blend!.Input == Goes.Gait;
            if (mount.Key == "leopard")
            {
                // Actual final fractions in a replay of the two original graphs.
                Assert.Equal(0.92706, Share(mount, outer), 4);
                Assert.InRange(Math.Abs(Share(mount, true) - 0.88583) * 2.4, 0, 0.005);
                Assert.Equal(Share(mount, outer), Share(mount, rider));
            }
            Assert.Equal(outer, rider);
            if (outer) continue;
            // Ordinary and aimed seats have the same gait clock. Neither loses the
            // smooth turn within that gait, and both animals keep their own row.
            Assert.Equal(Goes.Seat, pose.Blend.Input);
            Assert.Equal(["60", "1380"], pose.Blend.Nested.Keys.OrderBy(int.Parse).ToArray());
            foreach (var row in pose.Blend.Nested.Values)
            {
                Assert.Equal((Goes.Gait, Goes.Glides), (row.Input, row.Smoothing));
                Assert.All(row.Nested.Values, turn => Assert.Equal((Goes.Seat, true, Goes.Glides), (turn.Input, turn.Circular, turn.Smoothing)));
            }
        }
    }
}

public sealed partial class PoseAndCameraTests
{
    // One server step is a 60 Hz tick converted to TimeSpan by TickInfo. Feeding
    // 1.0 / 60 directly makes the 0.7 s landing one step shorter than in the game.
    [Theory]
    [InlineData(true, 90)]
    [InlineData(false, 60)]
    public void TheRiderComesOutOfTheLeapWithTheMount(bool sprint, int number)
    {
        using var moments = new Moments();
        var mount = Mounts.Find("leopard")!;
        var dt = TimeSpan.FromSeconds(1.0 / 60).TotalSeconds;
        var outing = new LeapTests.Outing(mount.Coats[0].Key) { Every = dt };
        var world = outing.World;
        _host.LivePoses.UnionWith(RiderPose.Others.Select(c => c.Name));
        var view = View(on: mount);
        FakePose? lease = null;
        int spring = 0, fly = 0, landing = 0, back = 0;
        for (var frame = 1; frame <= 14 * 60; frame++)
        {
            // A raised bank gives the 58 steps in the air seen between the two poses.
            if (outing.At.Y > 5) world.Floor = static _ => 1.2;
            outing.Go(dt, frame > 60 ? 1 : 0, jump: frame is > 300 and <= 360, sprint: sprint);

            // Pass Ride's actual instructions on to the rider graph.
            var sent = world.Views[^1];
            if (sent.Shown.Count == 0) continue;
            view.Through(sent.Through.LastOrDefault());
            view.Beats(sent.Beat);
            var (gait, act) = sent.Shown[^1];
            _host.Clock += dt;
            view.Tick(new SaddleTick((ulong)frame, dt), gait, act, false, sent.Ground);
            var pose = _host.Poses[^1];
            if (pose != lease) _host.Sits = frame * dt;
            if (view.Pose.Current == "saddle_leap_spring" && spring == 0) spring = frame;
            if (world.Showing == mount.Leaps!.Flies!.State && fly == 0)
            {
                fly = frame;
                Assert.Equal(RiderPose.Leap, view.Pose.Current);
                Assert.NotSame(lease, pose);
            }
            if (world.Showing == mount.Leaps.LandsRunning!.State && landing == 0)
            {
                landing = frame;
                Assert.Equal("saddle_leap_land_run", view.Pose.Current);
                Assert.NotSame(lease, pose);
            }
            if (back > 0 || landing > 0 && world.Showing == Goes.StateId)
            {
                if (back == 0)
                {
                    back = frame;
                    Assert.Equal(Beat.Gait, sent.Beat);
                    Assert.NotSame(lease, pose);
                    var state = RiderRoom.Pose(RiderRoom.Of(pose.Name)!.Value.State);
                    Assert.Equal((true, false, false, 0.3f), (state.Loop, state.Timed, state.Sync, state.BlendIn));
                }
                else Assert.Same(lease, pose);
                Assert.Equal(Goes.StateId, world.Showing);
                Assert.Equal(number, world.Goes);
                Assert.Equal(number, pose.Told[Goes.Gait]);
            }
            lease = pose;
        }
        Assert.True(spring > 0 && back <= 10 * 60);
        Assert.Equal((50, 58, 43), (fly - spring, landing - fly, back - landing));
    }
}
