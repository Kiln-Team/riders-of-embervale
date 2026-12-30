// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnDiveReviewTests
{
    private static FakeOwn Up(double height = 100)
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Run(5);
        var ground = FakeOwn.Home.Y + game.Dragon.Feet.Y - height;
        game.High = (_, _) => ground;
        game.Pitch = -80;
        return game;
    }

    private static FakeOwn LastStep()
    {
        var probe = Up();
        probe.Run(8, () => probe.Ride.ActiveDive is not null);
        Assert.NotNull(probe.Ride.ActiveDive);
        var game = Up();
        game.Run(probe.Clock - game.Clock - game.Step);
        Assert.True(game.Ride.DiveWarning);
        return game;
    }

    [Fact]
    public void CareAtTheStartOfADiveCountsForItsStrikeSpeed()
    {
        var game = new FakeOwn();
        game.Rule.MountsNeedCare = true;
        game.Rule.CareMaxDropPercent = 60;
        var ann = FakeOwn.Ann;
        DragonHandover her = new(new(77), new RideSnapshot(new(1, new(77), 1, 900), ann, SaddlePolicy.ModId, RideStatus.Active, RideReason.None),
            new(new(0, 0, 30), Quaternion.Identity, 0, 0), DragonClips.Glide, 1.2);
        Assert.True(game.All.Takes(ann, DragonBook.Names[0], her, () => game.Receives(her, DragonNumbers.Turns + Vector3.UnitY * 100)));
        var dragon = game.StallOf(ann)!.Chosen!;
        var gifts = dragon.Gifts;
        Assert.Equal(1.05, game.Ride.CareNow.Flight);
        dragon.Care = new() { Rested = 0 };
        game.Pitch = -80;
        game.Hold(1).Run(15, () => game.Ride.ActiveDive is not null || game.Dragon.Touched > 0);
        Assert.Null(game.Ride.ActiveDive);
        Assert.True(game.Dragon.Touched > 0);
        Assert.Empty(game.DiveDigs);
        Assert.Equal(gifts, dragon.Gifts);
    }

    [Theory]
    [InlineData("sneak")]
    [InlineData("fire")]
    [InlineData("missing")]
    [InlineData("look")]
    public void LastFreeInputStillWins(string input)
    {
        var game = LastStep();
        switch (input)
        {
            case "sneak": game.Hold(1, 0, PlayerInputButtons.Sneak); break;
            case "fire": game.Aims(true); break;
            case "missing": game.Line = default; break;
            case "look": game.Pitch = Wings.LevelLook; break;
        }
        game.Run(2);
        Assert.DoesNotContain(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Contains(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Over });
        Assert.Empty(game.DiveDigs);
    }

    [Fact]
    public void RisingHillDoesNotSupplyFortyMetresOfDive()
    {
        var game = Up(45);
        var floor = game.High(0, 0)!.Value;
        var start = game.Dragon.Feet;
        game.High = (_, z) => floor + Math.Clamp((z - FakeOwn.Home.Z - start.Z) * 0.28, 0, 12);
        game.Run(5, () => game.Ride.ActiveDive is not null || game.Dragon.Touched > 0);
        Assert.Null(game.Ride.ActiveDive);
    }

    [Fact]
    public void UnknownShroudCannotBeAssumedSafe()
    {
        var game = Up();
        game.ShroudKnown = _ => false;
        game.Run(6);
        Assert.Empty(game.DiveDigs);
        Assert.DoesNotContain(game.Signs, s => s.Sign.Phase == DragonPhase.Now);
    }

    [Fact]
    public void RefusedOrUnansweredDigNeverOrdersHerBelowIntactRock()
    {
        var game = Up();
        game.CraterLowersGround = false;
        game.Run(10, () =>
        {
            if (game.Ride.ActiveDive is { } dive)
                Assert.True(dive.Feet.Y + 0.01 >= dive.Spot.Y, $"depth {dive.Spot.Y - dive.Feet.Y}");
            return game.Ride.Phase == OwnPhase.Stands;
        });
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.DoesNotContain(game.DiveDigs, d => d.Edge);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void LongStepsCannotSkipTheWarningOrThrowHerOffTheRim(double step)
    {
        var game = Up(180);
        game.Run(6, () => game.Ride.DiveWarning);
        Assert.True(game.Ride.DiveWarning);
        game.Step = step;
        game.Run(25, () => game.Ride.Phase == OwnPhase.Stands);
        var strike = Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign });
        Assert.Single(game.Signs, s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.True(game.Ride.Carries);
        var rim = FakeOwn.Off(strike.Sign.At) + strike.Sign.Way * OwnDive.RimAhead(1);
        Assert.True(Vector3.Distance(game.Dragon.Feet, rim) < 1, $"feet {game.Dragon.Feet} rim {rim}");
    }

    [Theory]
    [InlineData(40, 39.7, 44.4)]
    [InlineData(45, 40.6, 45.4)]
    [InlineData(60, 44.0, 48.9)]
    [InlineData(100, 51.9, 56.6)]
    public void RealFlightToImpact(int height, double before, double impact)
    {
        var game = Up(height);
        var way = game.Ride.Way!;
        var wish = new AirWish(1, 0, false, false, false, 0, 0, -80);
        var h = (double)height;
        double? at = null;
        for (var i = 0; i < 300 && h > 0; i++)
        {
            var order = way.Step(game.Step, wish, true, null, out _);
            h += order.Velocity.Y * game.Step;
            if (h <= -order.Velocity.Y * 0.5) at ??= way.Speed;
        }
        Assert.InRange(at!.Value, before - 0.1, before + 0.1);
        Assert.InRange(way.Speed, impact - 0.1, impact + 0.1);
        var actual = Up(height);
        actual.Run(9, () => actual.Ride.ActiveDive is not null || actual.Dragon.Touched > 0);
        Assert.Equal(impact >= 45, actual.Ride.ActiveDive is not null);
    }

    [Theory]
    [InlineData(0, 41)]
    [InlineData(0, 15)]
    [InlineData(9, 41)]
    [InlineData(9, 15)]
    public void LandFromTheRecordedSpeedAndHeight(int height, int speed)
    {
        var game = new FakeOwn();
        var ann = FakeOwn.Ann;
        DragonHandover her = new(new(77), new RideSnapshot(new(1, new(77), 1, 900), ann, SaddlePolicy.ModId, RideStatus.Active, RideReason.None),
            new(new(0, 0, speed), Quaternion.Identity, 0, 0), DragonClips.Glide, 1.2);
        Assert.True(game.All.Takes(ann, DragonBook.Names[0], her, () => game.Receives(her, DragonNumbers.Turns + Vector3.UnitY * height)));
        Assert.Equal(speed, game.Ride.Way!.Speed);
        Assert.Equal(height, game.Dragon.Feet.Y, 3);
        game.Pitch = speed > 30 ? -24 : -18;
        game.Hold(speed > 30 ? 0 : -1).Run(25, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.DoesNotContain(game.Signs, mark => mark.Sign.What == DragonDoes.Bomb);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void OlderHollowInSavedLandCannotBeDeepened(int aside)
    {
        var probe = Up();
        probe.Run(6, () => probe.Ride.ActiveDive is not null);
        var strike = probe.Ride.ActiveDive!;
        var game = Up();
        var land = game.High(0, 0)!.Value;
        var middle = FakeOwn.World(strike.Spot - strike.Ahead * HuntGround.BowlBehind + Vector3.UnitX * aside);
        game.High = (x, z) => land - Math.Max(0, 3 - (Math.Pow(x - middle.X, 2) + Math.Pow(z - middle.Z, 2)) / 12);
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Contains(game.Signs, mark => mark.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Empty(game.DiveDigs);
    }

    [Fact]
    public void ClockAndAllSixCratersFollowTheTamedDragonThroughTheSave()
    {
        var game = new FakeOwn();
        var ann = FakeOwn.Ann;
        DragonHandover her = new(new(77), new RideSnapshot(new(1, new(77), 1, 900), ann, SaddlePolicy.ModId, RideStatus.Active, RideReason.None),
            new(new(0, 0, 26), Quaternion.Identity, 0, 0), DragonClips.Glide, 1.2);
        Assert.True(game.All.Takes(ann, DragonBook.Names[0], her, () => game.Receives(her, new(0, 200, 0))));
        var now = (game.Now - DateTime.UnixEpoch).TotalSeconds;
        for (var i = 5; i >= 0; --i) game.Ride.DiveLimits.RecordStrike(now - i * 50, true);
        Assert.Same(game.Stalls[ann].Chosen!.Dives, game.Ride.DiveLimits);
        game.All.Reset();
        var save = JsonSerializer.Serialize(game.Stalls[ann]);
        var again = new FakeOwn();
        again.Stalls[ann] = JsonSerializer.Deserialize<DragonStall>(save)!;
        Assert.True(again.All.Call(ann).Ok);
        var limits = again.Ride.DiveLimits;
        Assert.Equal(39, limits.CooldownLeft(now + 1));
        Assert.Equal(0, limits.CooldownLeft(now + 40));
        Assert.False(limits.CanDig(now + 3349));
        Assert.True(limits.CanDig(now + 3350));
        Assert.Equal(5, limits.CratersInLastHour(now + 3350));
    }

    [Fact]
    public void OnlyOneRiderMayStartOrDeepenThisBowl()
    {
        var sites = new OwnDiveSites();
        var (one, two) = (new EntityId(1501), new EntityId(1502));
        var target = new WorldPosition(-0.1, 5, -0.1);
        Assert.True(sites.Reserve(one, target, Vector3.UnitZ));
        Assert.False(sites.Reserve(two, target, -Vector3.UnitZ));
        sites.Cancel(one);
        Assert.False(sites.Strike(one));
        Assert.True(sites.Reserve(two, target, Vector3.UnitZ));
        Assert.True(sites.Strike(two));
        Assert.False(sites.Strike(two));
        sites.Cancel(two);
        Assert.False(sites.Reserve(one, target with { X = 15 }, Vector3.UnitZ));
        Assert.True(sites.Reserve(one, target with { X = 30 }, Vector3.UnitZ));
    }

    [Fact]
    public void ServerRequiresTheSamePlayerAndTheRightToEdit()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<FinishSceneTests.HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var builder = kiln.Players.Join("Ada", rights: PlayerPermissions.EditWorld).Entity;
        var visitor = kiln.Players.Join("Ben", rights: PlayerPermissions.KickBan).Entity;
        kiln.Step();
        kiln.As(mod, () =>
        {
            var ada = Players.Find(builder);
            var ben = Players.Find(visitor);
            Assert.True(OwnDiveLand.MayEdit(ada, ada, default));
            Assert.False(OwnDiveLand.MayEdit(ben, ben, default));
            Assert.False(OwnDiveLand.MayEdit(ada, ben, default));
            Assert.False(OwnDiveLand.MayEdit(null, ada, default));
        });
    }

    [Fact]
    public void MissingSteeringAfterImpactDoesNotDismountALiveRider()
    {
        var game = Up();
        game.Run(6, () => game.Ride.ActiveDive is { Struck: true });
        Assert.True(game.Ride.ActiveDive?.Struck);
        game.Line = default;
        game.Run(7, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.True(game.Ride.Carries);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
    }

    [Fact]
    public void FireAlreadyBurningOnTheWayDownCannotTurnIntoAStrike()
    {
        var game = Up(100);
        game.Pitch = Wings.LevelLook;
        game.Fires(true);
        Assert.True(game.Dragon.JetBurns);
        game.Pitch = -80;
        game.Run(6, () => game.Dragon.Touched > 0);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Bomb);
        Assert.Empty(game.DiveDigs);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.6)]
    [InlineData(10.0)]
    public void GroundRunsOncePerActualStepAndOnlyTheMeasuredHoleCounts(double delay)
    {
        var game = Up();
        var earth = new FakeEarth { Follows = delay, NoBowls = true };
        var site = new HuntGround(earth, null, 3) { NetHangs = false };
        WorldPosition? start = null;
        Vector3 Off(WorldPosition at) => FakeOwn.Off(at) - FakeOwn.Off(start!.Value);
        game.OnPrepareDive = (at, way) =>
        {
            start ??= at;
            site.DivesTo(Off(at), way);
        };
        game.DiveHoleCheck = (at, way) =>
        {
            var spot = Off(at);
            return new(site.DivesTo(spot, way) ?? 0, site.BowlMay(spot, way));
        };
        game.CraterLowersGround = false;
        var old = game.High(0, 0)!.Value;
        game.High = (x, z) => start is { } origin ? old + earth.High((float)(x - origin.X), (float)(z - origin.Z)) : old;
        var sent = 0;
        var saw = false;
        for (var n = 0; n < 420 && game.Ride.Phase != OwnPhase.Stands; ++n)
        {
            if (start is not null) site.Step(game.Step, []);
            game.Run(game.Step);
            while (sent < game.DiveDigs.Count)
            {
                var dig = game.DiveDigs[sent++];
                site.Struck(dig.Edge ? HuntScar.Edge : HuntScar.Dive, Off(dig.Spot), dig.Way);
            }
            if (game.Ride.ActiveDive is not { Struck: true, Climbing: false } dive) continue;
            var at = FakeOwn.World(dive.Falls);
            saw |= dive.HasHole;
            Assert.True(FakeOwn.World(dive.Feet).Y >= game.High(at.X, at.Z) - 0.02);
        }
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Single(game.DiveDigs, dig => !dig.Edge);
        Assert.Equal(delay < 1, saw);
    }

    private sealed class Land(FakeOwn game) : IBurntHost
    {
        public void Tell(DragonBurntWord word) { }
        public double FromBase(WorldPosition at) => 1000;
        public double? Ground(WorldPosition from, double down) => game.High(from.X, from.Z);
        public bool Earth(WorldPosition ground) => true;
        public IReadOnlyList<WorldPosition> Players() => [];
    }

    [Fact]
    public void ASecondRiderArrivingWhileSheLiesThereGetsTheBurnThenTheClimb()
    {
        var game = Up();
        var ground = new BurntGround(new Land(game));
        game.OnSign = sign => ground.Does(sign);
        game.Run(8, () => game.Ride.ActiveDive is { Struck: true });
        Assert.True(game.Ride.ActiveDive?.Struck);
        List<DragonBurntWord> heard = [];
        ground.Joins(heard.Add);
        ground.Step(game.Step);
        Assert.Contains(heard.SelectMany(w => w.Marks), mark => mark.Black && mark.Star);
        var after = game.Signs.Count;
        game.Run(8, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Single(game.Signs.Skip(after), s => s.Sign is { What: DragonDoes.Climbs, Phase: DragonPhase.Now });
        Assert.DoesNotContain(game.Signs.Skip(after), s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
    }

    [Fact]
    public void CameraFollowsHerAboveTheCraterThenReturnsControl()
    {
        var game = Up().Seen();
        game.Begins(FakeOwn.Ann, game.Ride.Body);
        game.Run(12, () => game.Ride.Phase == OwnPhase.Stands);
        game.Run(0.15);
        var views = game.Camera!.Asked.Where(a => a.View?.Profile != null).Select(a => a.View!.Profile!).ToList();
        Assert.Contains(views, v => v.RotationMode == CameraRotationMode.FollowHeading && v.Distance == OwnCamera.Dive.Away);
        Assert.Equal(CameraRotationMode.FreeOrbit, views.Last().RotationMode);
    }

    [Fact]
    public void DeadlyGroundAppearsAfterCommit()
    {
        var game = Up();
        game.Run(6, () => game.Ride.ActiveDive != null);
        Assert.NotNull(game.Ride.ActiveDive);
        game.Shroud = _ => true;
        game.Run(1);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.True(game.Ride.Carries);
        Assert.Equal([true, false], game.DiveViews.Select(s => s.Dives));
        Assert.Empty(game.DiveDigs);
        Assert.DoesNotContain(game.Signs, s => s.Sign.Phase == DragonPhase.Now);
    }

    [Theory]
    [InlineData("sleep")]
    [InlineData("reset")]
    [InlineData("home")]
    [InlineData("portal")]
    [InlineData("off")]
    [InlineData("lost")]
    public void InterruptionsReleaseTheSeatAndViewWithoutLateHits(string why)
    {
        var game = Up();
        var ride = game.Ride;
        game.Run(8, () => ride.ActiveDive is { Struck: true });
        Assert.True(ride.ActiveDive?.Struck);
        switch (why)
        {
            case "sleep": game.Dragon.Awake = false; break;
            case "reset": game.All.Reset(); break;
            case "home": game.All.Stop(FakeOwn.Ann); break;
            case "portal": game.Throws(RideReason.OwnerUnloaded); break;
            case "off": game.Hold(keys: PlayerInputButtons.Sneak | PlayerInputButtons.Jump); break;
            case "lost": game.Dragon.Gone = true; break;
        }
        game.Run(6);
        Assert.False(ride.Carries);
        Assert.Null(ride.ActiveDive);
        Assert.False(game.DiveViews.Last().Dives);
        Assert.DoesNotContain(game.Signs, s => s.Sign.What == DragonDoes.Climbs);
        Assert.DoesNotContain(game.DiveDigs, d => d.Edge);
        if (why is "off" or "lost" or "home" or "sleep") Assert.Single(game.Rescued);
        if (why == "portal") Assert.Empty(game.Rescued);
    }
}

internal sealed partial class FakeOwn
{
    internal readonly List<WorldPosition> Rescued = [];
    public void SaveRider(EntityId rider, WorldPosition near, WorldPosition rim) => Rescued.Add(rim);
}
