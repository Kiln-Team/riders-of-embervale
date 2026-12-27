// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnDiveAsksTests
{
    private static FakeOwn Up(double height)
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Run(5);
        var ground = FakeOwn.Home.Y + game.Dragon.Feet.Y - height;
        game.High = (_, _) => ground;
        game.Pitch = -80;
        return game;
    }

    // A second question on the same server step doesn't make a piece of terrain arrive sooner.
    private sealed class Tiles(FakeOwn game, int steps)
    {
        private readonly Dictionary<(int, int), double> _asked = [];
        private static (int, int) Tile(Vector3 at) => ((int)Math.Floor(at.X / 8), (int)Math.Floor(at.Z / 8));

        internal bool Ready(Vector3 at)
        {
            _asked.TryAdd(Tile(at), game.Clock);
            return game.Clock + 1e-6 >= _asked[Tile(at)] + steps * game.Step;
        }
    }

    [Fact]
    public void LoadedMaterialIsTheLowByteAndOnlyARealHitCanReplaceTheTarRay()
    {
        var known = new GroundHeightReading(true, null, true, 714.25) { Voxel = 0xd62a };
        Assert.Equal(42, LiveOwnDragons.DiveMaterial(known));
        Assert.Null(LiveOwnDragons.DiveMaterial(known with { Ok = false, Reason = "NotLoaded" }));
        Assert.Null(LiveOwnDragons.DiveMaterial(known with { Voxel = 0 }));
        Assert.Null(LiveOwnDragons.DiveMaterial(known with { Found = false }));
        Assert.Null(LiveOwnDragons.DiveMaterial(known with { Inside = true }));
        Assert.Null(LiveOwnDragons.DiveMaterial(null));
    }

    [Theory]
    [InlineData(45, 1)]
    [InlineData(45, 5)]
    [InlineData(45, 30)]
    [InlineData(60, 1)]
    [InlineData(60, 5)]
    [InlineData(60, 30)]
    [InlineData(95, 1)]
    [InlineData(95, 5)]
    [InlineData(95, 30)]
    public void LoadsEachNewPieceInFlight(int height, int steps)
    {
        var game = Up(height);
        var tiles = new Tiles(game, steps);
        game.ShroudKnown = tiles.Ready;
        game.WaterReady = new Tiles(game, steps).Ready;
        game.TarReady = new Tiles(game, steps).Ready;
        game.RayReady = new Tiles(game, steps).Ready;
        game.AirReady = new Tiles(game, steps).Ready;
        game.OnSign = sign =>
        {
            if (sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign or DragonPhase.Now })
                Assert.True(tiles.Ready(FakeOwn.Off(sign.At)));
        };
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.True(game.Signs.Any(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }), string.Join(" / ", game.Trace.TakeLast(5)));
        Assert.Single(game.DiveDigs, d => !d.Edge);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(game.Ride.Carries);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(95)]
    public void NoAnswerMeansOneSafePullOutWithoutWarning(int height)
    {
        var game = Up(height);
        var touched = game.Dragon.Touched;
        game.ShroudKnown = _ => false;
        game.Run(6);
        Assert.Equal(touched, game.Dragon.Touched);
        Assert.True(game.Ride.Carries);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Empty(game.DiveDigs);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Empty(game.Lines);
        Assert.Single(game.Trace, line => line.Contains("unknown ground"));
    }

    [Fact]
    public void MomentarilyMissingAfterCommitDoesNotUndoTheStrike()
    {
        var game = Up(95);
        game.Run(6, () => game.Ride.ActiveDive is not null);
        Assert.NotNull(game.Ride.ActiveDive);
        game.ShroudKnown = game.WaterReady = game.TarReady = game.LandReady = _ => false;
        game.Run(game.Step);
        game.ShroudKnown = game.WaterReady = game.TarReady = game.LandReady = _ => true;
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
    }

    [Theory]
    [InlineData(45)]
    [InlineData(60)]
    [InlineData(95)]
    public void GroundRayAndHeightMayTakeASecondEvenWithNoEngineHeight(int height)
    {
        var game = Up(height);
        game.NoBodyHeight = true;
        game.LandReady = new Tiles(game, 30).Ready;
        game.RayReady = new Tiles(game, 30).Ready;
        game.Run(9, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.True(game.Signs.Any(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }), string.Join(" / ", game.Trace.TakeLast(5)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShortReadFailureKeepsTheKnownExitUnlessFreshEvidenceRulesItOut(bool tar)
    {
        var game = Up(95);
        game.Run(6, () => game.Ride.ActiveDive is { Struck: true });
        Assert.True(game.Ride.ActiveDive?.Struck);
        game.ShroudKnown = game.WaterReady = game.LandReady = game.AirReady = _ => false;
        game.Water = _ => tar;
        game.Hold(keys: PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.3);
        Assert.Equal(tar ? 0 : 1, game.Rescued.Count);
    }

    [Fact]
    public void NoDamageWhileTheSeatIsPresentButThePlayerCannotBeRead()
    {
        var game = Up(95);
        game.Run(6, () => game.Ride.ActiveDive is not null);
        Assert.NotNull(game.Ride.ActiveDive);
        game.RiderState = Probe.Later;
        game.Run(0.1);
        Assert.True(game.Ride.Carries);
        Assert.Empty(game.DiveDigs);
        game.RiderState = Probe.Yes;
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
    }

    [Fact]
    public void BuildRightsAreNeverInferredFromAnEarlierClearRead()
    {
        var game = Up(95);
        game.DiveHoleCheck = (_, _) => new(0, false, "build zones unavailable");
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
        Assert.Contains(game.Trace, line => line.Contains("build zones unavailable"));
    }

    [Theory]
    [InlineData(60, "Shroud")]
    [InlineData(70, "tar")]
    [InlineData(80, "water")]
    [InlineData(95, "Shroud")]
    [InlineData(95, "water")]
    public void DistantHazardBeyondTheTurnLeavesTheDiveAlone(int height, string hazard)
    {
        var game = Up(height);
        var from = game.Dragon.Feet;
        bool Distant(Vector3 at) => DragonPrey.Flat(at - from) is >= 150 and <= 220;
        game.Shroud = at => hazard == "Shroud" && Distant(at);
        game.Water = at => hazard == "tar" && Distant(at);
        game.WaterDepth = at => hazard == "water" && Distant(at) ? 45 : 0;
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);

        var strike = Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.True(DragonPrey.Flat(FakeOwn.Off(strike.Sign.At) - from) < 100);
        Assert.Single(game.DiveDigs, d => !d.Edge);
        Assert.DoesNotContain("own-dragon/dive-shroud", game.Lines);
        Assert.True(game.Ride.Carries);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
    }

    [Theory]
    [InlineData(75, 30)]
    [InlineData(90, 45)]
    [InlineData(95, 15)]
    public void WaterJustBelowHerStillMakesHerTurnAway(int height, int depth)
    {
        var game = Up(height);
        game.Lake = game.Dragon.Feet.Y - height + depth;
        var lowest = double.PositiveInfinity;
        game.Run(6, () =>
        {
            lowest = Math.Min(lowest, game.Dragon.Feet.Y - game.Lake);
            return game.Ride.Phase != OwnPhase.Flies;
        });
        Assert.True(lowest > 4, $"Only {lowest:0.0} m over water");
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Single(game.Trace, line => line.Contains("no strike") && line.Contains("water"));
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Empty(game.DiveDigs);
    }

    [Theory]
    [InlineData("water")]
    [InlineData("tar")]
    [InlineData("Shroud")]
    public void KnownDangerBeatsOtherMissingAnswers(string hazard)
    {
        var game = Up(95);
        game.ShroudKnown = _ => hazard == "Shroud";
        game.Shroud = _ => true;
        game.WaterReady = _ => hazard == "water";
        game.TarReady = _ => hazard == "tar";
        game.Water = _ => true;
        if (hazard == "water") game.Lake = game.Dragon.Feet.Y - 90;
        game.Run(6);
        Assert.Empty(game.DiveDigs);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Single(game.Trace, line => line.Contains("no strike") && line.Contains(hazard));
    }

    [Theory]
    [InlineData("water")]
    [InlineData("tar")]
    [InlineData("ground")]
    [InlineData("ray")]
    [InlineData("room")]
    [InlineData("rider")]
    public void MissingAnswerCannotAuthorizeABlow(string missing)
    {
        var game = Up(95);
        var touched = game.Dragon.Touched;
        switch (missing)
        {
            case "water": game.WaterReady = _ => false; break;
            case "tar": game.TarReady = _ => false; break;
            case "ground": game.LandReady = _ => false; break;
            case "ray": game.RayReady = _ => false; break;
            case "room": game.AirReady = _ => false; break;
            case "rider": game.RiderState = Probe.Later; break;
        }
        game.Run(6);
        Assert.Equal(touched, game.Dragon.Touched);
        Assert.Empty(game.DiveDigs);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Single(game.Trace, line => line.Contains("no strike"));
    }
}

internal sealed partial class FakeOwn
{
    internal Func<Vector3, bool>? WaterReady, TarReady, RayReady, LandReady, AirReady;
    internal Probe? RiderState;
    internal bool NoBodyHeight;
    internal Func<Vector3, double>? WaterDepth;
    public double? DiveWater(WorldPosition at) => WaterReady?.Invoke(Off(at)) == false ? null : WaterDepth?.Invoke(Off(at)) ?? WaterOver(at);
    public Probe DiveTar(WorldPosition at) => TarReady?.Invoke(Off(at)) == false ? Probe.Later : Water(Off(at)) ? Probe.Yes : Probe.No;
    public Probe DiveRider(EntityId rider, WorldPosition feet, float size) => RiderState ?? (PlaceOf(rider) is null ? Probe.No : Probe.Yes);
    public (bool Known, WorldPosition? At) DiveLine(WorldPosition from, WorldPosition to)
    {
        var result = Meets(from, to);
        return RayReady?.Invoke(Off(result.At ?? to)) == false ? default : result;
    }
}
