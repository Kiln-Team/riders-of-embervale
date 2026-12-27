// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.InteropServices;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The wind of her storm in the game's own step, by the very code that pushes them on a server.</summary>
public sealed class StormWindsTests
{
    private const string Moves = "velocity", Speed = "Velocity", Place = "CurrentTransform";

    /// <summary>It is in their speed as the game moves them, and in no other moment: whatever the step makes of how they fall stays, and nothing is left when it is over.</summary>
    [Fact]
    public void TheWindIsInTheStepAloneAndGoesWithTheStorm()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        kiln.As(mod, () =>
        {
            StormWinds.Attach(mod.Context.Log);
            mod.Context.Tick.Pre += StormWinds.Tick;
        });
        try
        {
            Vector3 own = new(1, -2, 0.5f);
            // Ten metres out from her along x, and one who stands beside them and isn't in it.
            var (one, other) = (Put(kiln, new(1010, 100, 2000), own), Put(kiln, new(1010, 100, 2003), own));
            List<(Vector3 One, Vector3 Other)> moved = [];
            var watches = true;
            kiln.Programs.Add(Moves, new() { Read = [Place], Write = [Speed] }, _ =>
            {
                if (!watches) return;
                moved.Add((Of(kiln, one), Of(kiln, other)));
                // They fall faster in each step.
                Set(kiln, one, Of(kiln, one) - 0.1f * Vector3.UnitY);
            });
            void Still(int steps)
            {
                moved.Clear();
                var before = Of(kiln, one);
                kiln.Step(steps);
                Assert.Equal(steps, moved.Count);
                Assert.All(moved, m => Assert.Equal((before.X, before.Z), (m.One.X, m.One.Z)));
            }
            kiln.Step(3);
            Still(2);

            StormWind wind = new(new(1000, 100, 2000), new(30), StormWinds.Ago(5));
            void Blows()
            {
                StormWinds.Blows(one, new(wind, StormPace.Player, new(1, 1, 0)));
                Assert.True(StormWinds.BlowsAt(one) && !StormWinds.BlowsAt(other));
                moved.Clear();
                var before = Of(kiln, one);
                kiln.Step(3);
                Assert.Equal(3, moved.Count);
                Assert.All(moved, m => Assert.True(m.One.X > own.X + 1 && m.One.Z == own.Z && m.Other == own, $"{m}"));
                Assert.True((Of(kiln, one) - before + 0.3f * Vector3.UnitY).Length() < 1e-4f, $"{before} {Of(kiln, one)}");
            }
            Blows();
            StormWinds.Blows(one, null);
            Assert.False(StormWinds.BlowsAt(one));
            Still(3);

            // Nobody has said that it is over, and by its own clock it is: it blows no more.
            Blows();
            StormWinds.Blows(one, new(wind with { Begins = StormWinds.Ago(StormCourse.Still + 0.1) }, StormPace.Player, new(1, 1, 0)));
            Still(3);
            StormWinds.Blows(one, null);
            watches = false;
            Assert.True(mod.IsLoaded, kiln.DumpLogs());
        }
        finally
        {
            kiln.As(mod, () =>
            {
                mod.Context.Tick.Pre -= StormWinds.Tick;
                StormWinds.Detach();
            });
        }
    }

    private static EntityId Put(KilnHarness kiln, WorldPosition at, Vector3 speed)
    {
        var it = kiln.Entities.Create(at);
        // Metres in 32.32 fixed point, as the game has them.
        long[] place = [(long)(at.X * 4294967296.0), (long)(at.Y * 4294967296.0), (long)(at.Z * 4294967296.0), 0, 0, 0];
        kiln.Entities.SetBytes(it, Place, MemoryMarshal.AsBytes(place.AsSpan()));
        Set(kiln, it, speed);
        return it;
    }

    private static Vector3 Of(KilnHarness kiln, EntityId who) => MemoryMarshal.Read<Vector3>(kiln.Entities.GetBytes(who, Speed)!);
    private static void Set(KilnHarness kiln, EntityId who, Vector3 speed) => kiln.Entities.SetBytes(who, Speed, MemoryMarshal.AsBytes([speed]));
}
