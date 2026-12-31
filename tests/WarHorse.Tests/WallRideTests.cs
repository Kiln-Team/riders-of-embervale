// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How the wild one is steered on the wall of its den.</summary>
public sealed class WallRideTests
{
    internal static Clings Read()
    {
        var draft = Path.Combine(TwoMounts.Root, "mounts", "drafts", "salamander.code.json");
        var part = MountPart.File("fixture", _ => "{\"key\":\"fixture\",\"clings\":" +
            System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(draft))!["parts"]!["clings"]!.ToJsonString() + "}");
        return new(part["clings"]);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    public void ItStepsRoundNoFasterThanItsFeetAndEasesInAndOut(int ticks)
    {
        var how = Read();
        var ride = new WallRide(how);
        double dt = 1.0 / ticks;
        ride.Enter(-Vector3.UnitZ, Vector3.UnitY);
        Assert.Equal(default, ride.Steer(-Vector2.UnitY, dt));
        HashSet<string> clips = [];
        List<float> bends = [];
        foreach (var way in new[] { -Vector2.UnitY, Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY })
        {
            var (last, took) = (ride.Turn, 0.0);
            for (; took < 4 && Vector3.Dot(ride.Facing, new Vector3(way, 0)) < 0.99999f; took += dt)
            {
                var was = ride.Facing;
                var velocity = ride.Steer(way, dt);
                var turned = Math.Acos(Math.Clamp(Vector3.Dot(was, ride.Facing), -1, 1)) * 180 / Math.PI / dt;
                Assert.InRange(turned, 0, 90.5);
                Assert.True(velocity.Length() < 1.7f || turned < 65, $"{turned} at {velocity.Length()} m/s");
                Assert.True(Math.Abs(ride.Turn - last) <= 300 * dt + 0.01, $"from {last} to {ride.Turn}");
                Assert.True(velocity == default || Vector3.Dot(Vector3.Normalize(velocity), ride.Facing) > 0.999f);
                Assert.InRange(Math.Abs(Vector3.Dot(ride.Normal, ride.Facing)), 0, 0.0001f);
                last = ride.Turn;
                clips.Add(ride.Steps(velocity.Length()));
                if (velocity.Length() > 1.7f) bends.Add(ride.Bend);
            }
            // A quarter turn in a good second, a half turn in two and a half.
            Assert.InRange(took, 1, 3);
        }
        // On the spot a clip of its own; as it walks one state, which the graph mixes by the turn.
        Assert.Equal(["climb", "climb_turn_left", "climb_turn_right"], clips.Where(clip => clip != "climb_idle").Order());
        Assert.True(bends.Min() < -0.9f && bends.Max() > 0.9f, $"{bends.Min()} to {bends.Max()}");
        ride.Steer(Vector2.UnitY, dt);
        Assert.Equal(("climb", "climb_idle"), (ride.Steps(1.8), ride.Steps(0)));

        // Slower and to a stand without a jump.
        foreach (var (speed, way, ends) in new[] { (how.Sprint, Vector2.UnitY, how.Sprint), (how.Speed, Vector2.UnitY, how.Speed), (how.Speed, default, 0) })
        {
            for (double t = 0; t < 0.4; t += dt)
            {
                var was = ride.Pace;
                ride.Steer(way, dt, speed);
                Assert.True(Math.Abs(ride.Pace - was) <= how.Sprint / how.Ease * dt + 0.001);
            }
            Assert.Equal(ends, ride.Pace, 0.001f);
        }

        // Let go in the middle of a turn: it slows down within a third of a second.
        for (double t = 0; t < 0.6; t += dt) ride.Steer(-Vector2.UnitY, dt);
        Assert.InRange(Math.Abs(ride.Turn), 85, 91);
        ride.Steer(default, dt);
        Assert.InRange(Math.Abs(ride.Turn), 60, 89);
        for (double t = 0; t < 0.35; t += dt) Assert.Equal(default, ride.Steer(default, dt));
        Assert.Equal(0, ride.Turn);
        ride.Leave();
        Assert.Equal(default, ride.Steer(Vector2.UnitX, 1));
    }
}
