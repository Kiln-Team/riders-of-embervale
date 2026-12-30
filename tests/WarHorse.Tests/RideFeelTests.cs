// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class RideFeelTests
{
    [Fact]
    public void EveryMountOpensTheViewAtItsOwnPaceWithoutTiltingOrShaking()
    {
        foreach (var mount in Mounts.All)
        {
            var camera = new GroundCamera(mount);
            var full = camera.Camera(RideFeel.Full)!;
            var soft = camera.Camera(RideFeel.Soft)!;
            Assert.Null(camera.Camera(RideFeel.Off));
            Assert.Equal(default, full.At(0));
            Assert.True(soft.Eases > full.Eases);
            var top = mount.Reins.Gallop;
            Assert.Equal(top, full.BySpeed[^1].Speed);
            Assert.InRange(full.At(top).Back, 0.29, 0.75);
            Assert.InRange(full.At(top).Opens, 2, 5.2);
            Assert.All(full.BySpeed.Zip(full.BySpeed.Skip(1)), pair =>
            {
                var (a, b) = pair;
                Assert.True(b.Speed > a.Speed && b.Opens > a.Opens && b.Back > a.Back);
                Assert.InRange(soft.At(b.Speed).Back / b.Back, 0.3, 0.35);
                Assert.InRange(soft.At(b.Speed).Opens / b.Opens, 0.3, 0.35);
            });
            var plain = SaddlePolicy.Steady(BodyFraming.Orbit(new EntityId(16), mount.CameraBounds, 1, 55));
            var profile = LiveAirCamera.Of(plain, full);
            Assert.Null(profile.Tilt);
            Assert.Equal(0, profile.Lead!.Seconds);
            Assert.All(profile.BySpeed!, row => Assert.Equal(0, row.TrembleMetres));
            Assert.Equal(plain.OffsetWorldY, profile.OffsetWorldY);
        }
    }

    [Fact]
    public void AStartPullsAwayAndOnlyARunningStopCarriesOn()
    {
        foreach (var mount in Mounts.All)
        {
            var camera = new GroundCamera(mount);
            AirKick At(double speed) => camera.Step(1.0 / 30, HorseGait.Standing, new(speed, null, false));
            Assert.Equal(default, At(0));
            Assert.True(At(mount.Reins.Walk).Back > 0);
            for (var i = 0; i < 30; i++) Assert.Equal(default, At(mount.Reins.Walk));
            Assert.Equal(default, At(0));
            Assert.True(At(mount.Reins.Gallop).Back > 0);
            for (var i = 0; i < 30; i++) Assert.Equal(default, At(mount.Reins.Gallop));
            Assert.InRange(At(0).Back, -0.13, -0.05);
            Assert.Equal(default, At(0));
        }
    }

    /// <summary>Meet the actual dust events in the clip, including the ones which start partway through a stride.
    /// The sounds start a few hundredths earlier so that the hit in the recording is at the contact.</summary>
    [Fact]
    public void TheBeatMeetsTheHindFeetAtTheClipsOwnPhase()
    {
        using var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var clips = recipe.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "clips")
            .SelectMany(s => s.GetProperty("clips").EnumerateObject()).ToLookup(x => x.Name, x => x.Value);
        foreach (var (key, name, gait, twice) in new[]
        {
            ("horse", "warhorse.canter", HorseGait.Canter, false), ("horse", "warhorse.gallop", HorseGait.Gallop, false),
            ("pegasus", "pegasus.gallop", HorseGait.Gallop, false), ("fox", "fox.canter", HorseGait.Canter, false),
            ("fox", "fox.gallop", HorseGait.Gallop, false), ("leopard", "leopard.gallop", HorseGait.Gallop, false),
            ("croc", "croc.gallop", HorseGait.Gallop, false), ("scorpion", "scorpion.run", HorseGait.Gallop, false),
            ("turtle", "turtle.walk", HorseGait.Walk, true), ("turtle", "turtle.trot", HorseGait.Trot, true),
        })
        {
            var mount = Mounts.Find(key)!;
            var stride = mount.Gaits.StrideOf(gait);
            var times = clips[name].Single().GetProperty("events").EnumerateArray()
                .Where(e => e.TryGetProperty("vfx", out _) && e.TryGetProperty("slot", out var slot) && slot.GetString() is "FootRL" or "FootRR" or "Generic10" or "Generic12")
                .Select(e => e.GetProperty("at").GetDouble()).ToArray();
            foreach (var hz in new[] { 20, 30, 60 })
            {
                var camera = new GroundCamera(mount);
                var beats = 0;
                for (var i = 0; i < 3 * stride * hz - 1e-6; i++)
                {
                    var at = (double)i / hz;
                    var kick = camera.Step(1.0 / hz, gait, new(mount.Gaits.SpeedOf(gait), at / stride % 1, false));
                    if (kick == default || at < stride) continue;
                    Assert.Contains(times, t => Math.Abs(t - at) <= 1.0 / hz + 0.001);
                    Assert.InRange(-kick.Up, 0.01, 0.06);
                    Assert.True(kick.Rises + kick.Falls < stride / (twice ? 2 : 1));
                    beats++;
                }
                Assert.Equal(twice ? 4 : 2, beats);
            }
        }
    }

    [Fact]
    public void TheViewCatchesUpWithoutOvershootingAndComesHome()
    {
        foreach (var mount in Mounts.All)
        {
            var lens = new RideViewFilm(mount);
            var steady = new RideViewFilm(mount, RideFeel.Off);
            var at = Vector3.Zero;
            var top = mount.Reins.Gallop;
            var full = new GroundCamera(mount).Camera(RideFeel.Full)!.At(top);
            var last = 0.0;
            for (var i = 0; i < 480; i++)
            {
                var speed = i is > 0 and < 240 ? top : 0;
                at.Z += (float)(speed / 60);
                var view = lens.Step(at, Quaternion.Identity, Vector3.UnitZ, speed, HorseGait.Standing, -1, false);
                var today = steady.Step(at, Quaternion.Identity, Vector3.UnitZ, speed, HorseGait.Standing, -1, false);
                var opens = view.Degrees - today.Degrees;
                Assert.Equal(today.Forward, view.Forward);
                Assert.InRange(opens, 0, full.Opens + 1e-6);
                Assert.True(i < 240 ? opens >= last - 1e-5 : opens <= last + 1e-5);
                if (i == 10) Assert.InRange(opens, 0.001, full.Opens / 2);
                if (i == 239) Assert.Equal(full.Back, today.Eye.Z - view.Eye.Z, 3);
                if (i == 479) Assert.InRange(Vector3.Distance(today.Eye, view.Eye), 0, 0.001);
                last = opens;
            }
        }
    }
}

public sealed partial class PoseAndCameraTests
{
    private void OnLand(SaddlePresentation view, int steps, bool landed = false)
    {
        for (var i = 0; i < steps; i++)
        {
            _host.Clock += Step;
            view.Tick(new SaddleTick(++_step, Step), HorseGait.Gallop, RiderAct.None, false, new RideMotion(12, _step % 16 / 16.0, landed && i == 0));
        }
    }

    [Fact]
    public void GroundStepsNeedNoRenewalsAndNeverComeThroughAnAimOrAnOffOrSoftView()
    {
        var view = View();
        OnLand(view, 180);
        var ground = Assert.Single(_host.SetCalls).Profile!;
        var full = Assert.Single(_host.Updates).Profile!;
        Assert.True(full.Distance > ground.Distance);
        Assert.InRange(_host.Kicks.Count, 7, 9);
        _host.Kicks.Clear();
        OnLand(view, 12, landed: true);
        var hit = Assert.Single(_host.Kicks).Kick;
        Assert.InRange(hit.Up, -0.14, -0.08);
        Assert.Equal(0, hit.At(hit.Rises + hit.Falls));
        _host.Kicks.Clear();
        _host.Aiming = true;
        OnLand(view, 45, landed: true);
        Assert.Equal(SaddleCamera.AimTurn, _host.Updates[^1].Duration.TotalSeconds);
        _host.Aiming = false;
        OnLand(view, 45, landed: true);
        Assert.Equal(full, _host.SetCalls[^1].Profile);
        Assert.Empty(_host.Kicks);
        _host.Riding = RideFeel.Soft;
        OnLand(view, 90, landed: true);
        Assert.InRange(_host.Updates[^1].Profile!.Distance, ground.Distance + 0.01f, full.Distance - 0.01f);
        _host.Riding = RideFeel.Off;
        OnLand(view, 90, landed: true);
        Assert.Equal(ground, _host.Updates[^1].Profile);
        Assert.Empty(_host.Kicks);
    }

    [Fact]
    public void WaterKeepsTheSteadyViewAndTheFlightKeepsItsOwn()
    {
        var view = Flyer();
        OnLand(view, 120);
        var ground = _host.SetCalls[0].Profile!;
        var ride = Assert.Single(_host.Updates).Profile!;
        _host.Kicks.Clear();
        Tick(view, HorseGait.Swimming, steps: 60);
        Assert.Equal(ground, _host.Updates[^1].Profile);
        _host.Wants = FlightFeel.Full;
        view.Fly("saddle_air_glide");
        Tick(view, HorseGait.Airborne, steps: 60);
        Assert.Equal(ground.Distance + Full.At(45).Back, _host.Updates[^1].Profile!.Distance, 3);
        Assert.Empty(_host.Kicks);
        view.Fly(null);
        OnLand(view, 60);
        Assert.Equal(ride, _host.Updates[^1].Profile);
        Assert.Equal(SaddleCamera.LandsIn, _host.Updates[^1].Blend!.In.TotalSeconds);
    }

    [Fact]
    public void ARefusedGroundProfileLeavesTheLeaseAndFlightAlone()
    {
        var view = Flyer();
        _host.UpdateAnswers.Enqueue(Task.FromResult(No(CameraReason.ClientCapability)));
        OnLand(view, 180);
        Assert.Single(_host.Updates);
        Assert.Empty(_host.Kicks);
        Assert.Empty(_host.EndCalls);
        _host.Wants = FlightFeel.Full;
        view.Fly("saddle_air_glide");
        Tick(view, HorseGait.Airborne, steps: 30);
        Assert.Equal(_host.SetCalls[0].Profile!.Distance + Full.At(45).Back, _host.Updates[^1].Profile!.Distance, 3);
        view.Stop();
        Assert.Single(_host.EndCalls);
    }
}
