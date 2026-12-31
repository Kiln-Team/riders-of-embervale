// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class RidgeTests
{
    private static readonly WorldPosition At = new(32, 100, -48);
    private readonly FakeWorld _world = new();
    private RisingAir Air => _world.Rules.RisingAir;
    private int _rays;

    // A lip at 104 m. Air west of the lip is open only down to the valley floor.
    private void Valley(double west, double east, bool known = true)
    {
        _world.GroundAt = start =>
        {
            _rays++;
            return (known ? Probe.Yes : Probe.Later, start with { Y = start.X > At.X + 8 ? east : west });
        };
        _world.Sight = (_, to) =>
        {
            _rays++;
            return to.Y > (to.X > At.X + 8 ? east : west) ? Probe.Yes : Probe.No;
        };
    }

    private void Pass(double seconds, WorldPosition at, bool flying = true, int party = 1)
    {
        var ridge = Mounts.Of("gryphon-gold").Air!.Soaring!.Ridge;
        for (var i = 0; i < Math.Round(seconds * 30); i++)
        {
            if (flying)
                for (uint id = 1; id <= party; id++) Air.Near(new(id), at);
            Air.Step(_world, 1.0 / 30, ridge, null);
        }
    }

    [Fact]
    public void ThePartySeesOneHandfulOfFeathersAndDustRisingThroughEachColumn()
    {
        using var mounts = TwoMounts.Load();
        Valley(70, 104);
        Air.Add(new(At with { X = 44, Y = 90 }, At with { X = 44, Y = 125 }, 10, 7, 8, default));
        Air.Add(new(At with { X = 100, Y = 90 }, At with { X = 100, Y = 125 }, 10, 7, 8, default));
        Pass(0.9, At, party: 4);
        Assert.Equal([44, 32], _world.Sprays.Select(one => one.At.X));
        var mark = Mounts.Of("gryphon-gold").Air!.Soaring!.Ridge.Mark;
        Assert.All(_world.Sprays, one => Assert.Equal((mark.Look, At.Y - 2), (one.Look, one.At.Y)));
        using var block = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(TwoMounts.Root, "blocks", "gryphon.vfx.json")));
        var motes = block.RootElement.GetProperty("vfx").GetProperty(mark.Look).GetProperty("particles").EnumerateArray().ToArray();
        Assert.Equal(["vfx/gryphon/wind.png", "vfx/gryphon/feather.png", "vfx/gryphon/soft.png"], motes.Select(e => e.GetProperty("texture").GetString()));
        Assert.All(motes, e =>
        {
            // The shader carries the particles up the column.
            Assert.Equal("shaders/build/gryphon.spv", e.GetProperty("shader").GetProperty("file").GetString());
            Assert.True(e.GetProperty("burst").GetInt32() > 0);
            Assert.True(e.GetProperty("lifetime")[1].GetDouble() <= mark.Lasts);
        });
        _world.Rules.EffectsAmount = EffectsAmount.Off;
        Pass(3, At, party: 4);
        Assert.Equal(2, _world.Sprays.Count);
        Assert.Equal(5.5, Air.LiftAt(At));
        _world.Rules.EffectsAmount = EffectsAmount.Reduced;
        Pass(0.7, At, party: 4);
        Assert.Equal(4, _world.Sprays.Count);
    }

    [Fact]
    public void OnlyAHighWestFacingDropCatchesTheWind()
    {
        using var mounts = TwoMounts.Load();
        Valley(70, 104);
        Pass(1, At, false);
        Assert.Equal(0, _rays);
        Valley(104, 70);
        Pass(1, At);
        Assert.Equal(0, Air.LiftAt(At));
        Valley(95, 104);
        Pass(1, At);
        Assert.Equal(0, Air.LiftAt(At));
        Valley(70, 104, known: false);
        Pass(1, At);
        Assert.Equal(0, Air.LiftAt(At));
        Assert.InRange(_rays, 1, 12);
        Valley(70, 104);
        Pass(1, At);
        Assert.Equal(5.5, Air.LiftAt(At));
        Assert.Equal(0, Air.LiftAt(At with { Y = 140 }));
        Assert.Equal(0, Air.LiftAt(At with { X = 49 }));
        Assert.True(Air.LiftAt(At with { Y = 138 }) < Air.LiftAt(At));
    }

    [Fact]
    public void SeveralFlyersShareTheProbeBudgetAndKeepTheirLastPosition()
    {
        using var mounts = TwoMounts.Load();
        Valley(95, 104);
        var ridge = Mounts.Of("gryphon-gold").Air!.Soaring!.Ridge;
        for (var i = 0; i < 60; i++)
        {
            for (uint id = 1; id <= 6; id++) Air.Near(new(id), At with { Z = At.Z + id * 48 });
            Air.Step(_world, 1.0 / 30, ridge, null);
        }
        Assert.InRange(_rays, 12, 16);
        Valley(70, 104);
        Pass(2, At, party: 6);
        Assert.Equal(5.5, Air.LiftAt(At));
        for (var id = 1; id <= 6; id++)
            Assert.Equal(0, Air.LiftAt(At with { Z = At.Z + id * 48 }));
    }

    [Fact]
    public void ATemporaryLossOfTerrainCannotStopTheRides()
    {
        using var mounts = TwoMounts.Load();
        _world.GroundAt = _ => throw new InvalidOperationException();
        Pass(1, At);
        Assert.Equal(0, Air.LiftAt(At));
        Valley(70, 104);
        Pass(1, At);
        Assert.Equal(5.5, Air.LiftAt(At));
    }

    [Fact]
    public void TheSamePlaceForBothRidersAndAfterReset()
    {
        using var mounts = TwoMounts.Load();
        Valley(70, 104);
        Pass(10, At with { X = 34 }, party: 3);
        Assert.Equal(2, _rays);
        Pass(12, At with { Z = -50 }, party: 3);  // 22 seconds spans the first renewal, before the next at 24.
        Assert.Equal(4, _rays);
        Assert.Equal(5.5, Air.LiftAt(At));
        var edge = At with { X = 20 };
        Assert.Equal(2.75, Air.LiftAt(edge));
        Air.Reset();
        Assert.Equal(0, Air.LiftAt(At));
        Pass(1, At with { X = 30 });
        Assert.Equal(2.75, Air.LiftAt(edge));
        Pass(20, At, false);
        Assert.Equal(0, Air.LiftAt(At));
        var before = _rays;
        _world.Rules.RisingAirEnabled = false;
        Pass(5, At);
        Assert.Equal(before, _rays);
    }
}
