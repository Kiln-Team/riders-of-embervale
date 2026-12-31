// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;
using static WarHorse.WallSense;

namespace WarHorse.Tests;

/// <summary>The rider's view goes on over rock as on the ground: level, their own, and no more than their game can show.</summary>
public sealed class CrawlCameraTests
{
    /// <summary>What the player's game says it can do: a Kiln that waits for the mouse, a later one, and one that can't turn the view at all.</summary>
    public static readonly TheoryData<float, bool> Games = new() { { ViewHelp.Few, false }, { ViewHelp.Many, true }, { 0, false } };

    private sealed class Screen(ViewTurns can) : ISaddlePresentationHost
    {
        internal double Clock = 10;
        internal bool Menu;
        internal double Yaw, Pitch = 12;
        /// <summary>What it says to a view that is to turn.</summary>
        internal CameraReason Refuses;
        internal readonly List<(double At, CameraOverride View)> Asked = [];
        internal readonly List<string> Said = [], Warned = [];
        internal AirCamera? Last;
        private CameraResult Yes(CameraLease lease) => new(true, null, CameraReason.None, lease, 1, CameraCommitScope.ClientFrame);

        public EntityTransform? BodyTransform(EntityId body) => new(default, Quaternion.Identity, Vector3.One);
        public bool IsPoseLive(string name) => true;
        public (IPoseHandle? Lease, string? Reason) RequestPose(EntityId rider, string name, double startsIn) => throw new NotSupportedException();
        public void SetPoseInput(IPoseHandle lease, string input, float value) => throw new NotSupportedException();
        public void ReleasePose(IPoseHandle lease) => throw new NotSupportedException();
        public bool CanAcquireRemoteCamera(EntityId rider) => true;
        public bool CanManageCamera() => true;
        public CameraProfile OutOfRock(CameraProfile view) => view with { Collision = CameraCollisionPolicy.Closer };
        public ViewTurns TurnsOf(EntityId rider) => can;
        public (double Yaw, double Pitch, bool Menu)? ViewOf(EntityId rider) => (Yaw, Pitch, Menu);
        public Task<CameraResult> SetCamera(EntityId rider, CameraOverride view)
        {
            Asked.Add((Clock, view));
            return Task.FromResult(Yes(new(1, CameraEndpoint.Remote, rider, 1)));
        }
        public Task<CameraResult> UpdateCamera(CameraLease lease, CameraOverride view)
        {
            Asked.Add((Clock, view));
            return Task.FromResult(Refuses == CameraReason.None || view.Profile?.Turn is null ? Yes(lease) : new(false, "no", Refuses, default, 0, CameraCommitScope.None));
        }
        public Task<CameraResult> EndCamera(CameraLease lease) => Task.FromResult(Yes(lease));
        public FlightFeel FlightFeelOf(EntityId rider) => FlightFeel.Off;
        public RideFeel RideFeelOf(EntityId rider) => RideFeel.Full;
        public CameraProfile Follows(CameraProfile air, AirCamera? view)
        {
            Last = view;
            return view is null ? air : air with { Distance = air.Distance + (float)view.BySpeed[0].Back };
        }
        public void PushCamera(CameraLease lease, in AirKick kick) { }
        public AimNow AimOf(EntityId rider, EntityId horse, in MountBody body) => new(false, false, AimArms.None, 0, 0, 0, 100);
        public bool HasRoom(EntityId rider) => true;
        public bool Swings(EntityId rider) => false;
        public double? SitsSince(EntityId rider) => null;
        public void Shows(EntityId rider, in AimShown shown) { }
        public double NowSeconds() => Clock;
        public void Info(string message) => Said.Add(message);
        public void Warn(string message) => Warned.Add(message);
    }

    /// <summary>A ride with its rider's view, step by step as the server has both.</summary>
    private sealed class Watched : IDisposable
    {
        internal readonly CrawlRide Ride;
        internal readonly Screen Screen;
        internal readonly SaddleCamera Camera;
        internal readonly List<(double At, CrawlFrame? Frame, bool Headfirst)> Frames = [];
        internal readonly CrawlNumbers How;
        /// <summary>It is in the water: it goes on its feet, and nobody feels a way ahead of it.</summary>
        internal bool Swims;

        internal Watched(ShapeLand land, WorldPosition from, ViewTurns can)
        {
            Ride = new(land, from);
            Screen = new(can);
            var mount = Mounts.Find("salamander")!;
            How = mount.Clings!.Crawl!;
            Camera = new(new(new RideSessionId(1, CrawlRide.Body, 7, 100), CrawlRide.Rider, SaddlePolicy.ModId, RideStatus.Active, RideReason.None), mount, Screen, 1.5, false);
            var way = new CrawlAhead(How, land);
            Ride.Told = ride =>
            {
                const double Seconds = 1 / 30.0;
                Screen.Clock += Seconds;
                var (its, pace) = (ride.Ride, ride.Went[^1].Goes);
                if (Swims) way.Forget();
                else way.Step(Seconds, its.Crawling, ride.Feet, ride.Lies, pace);
                Camera.Crawls(new CrawlSeen(Seconds, Swims ? null : its.Crawling, ride.Feet, ride.Lies, pace), way);
                Camera.Tick(false, false, new RideMotion(pace, null, false), HorseGait.Trot, Seconds);
                Frames.Add((Screen.Clock, Camera.Over, ride.Ahead.Y < -0.8f));
            };
        }

        public void Dispose() => Ride.Dispose();
    }

    /// <summary>Up a face, over the top and down the other side.</summary>
    private static readonly ShapeLand Rock = new(p => Math.Min(p.Y, Math.Max(Math.Max(-p.Z, p.Z - 14), p.Y - 10)));

    [Theory]
    [MemberData(nameof(Games))]
    public void OverAWholeRockItStaysLevelAndWithinWhatTheGameTakes(float most, bool looking)
    {
        using var all = new Watched(Rock, new(0, 0, -20), new(most, looking));
        all.Ride.Forward(28, until: () => all.Ride.Feet.Z > 24);
        Assert.InRange(all.Ride.Feet.Y, -0.1, 0.1);
        Assert.Empty(all.Screen.Warned);
        var (views, first) = (all.Screen.Asked, all.Screen.Asked[0].View.Profile!);
        foreach (var (_, view) in views)
        {
            // One and the same view everywhere: it can't roll, for only its player and a turn up or down move it.
            Assert.Equal((first.RotationMode, first.Rotation, first.Follow, first.Collision), (view.Profile!.RotationMode, view.Profile.Rotation, view.Profile.Follow, view.Profile.Collision));
            Assert.Equal(CameraRotationMode.FreeOrbit, view.Profile.RotationMode);
            if (most == 0) Assert.Null(view.Profile.Turn);
            if (view.Profile.Turn is not { } turn) continue;
            Assert.True(Math.Abs(turn.PitchDegrees) <= most && turn.YawDegrees == 0, $"{turn}");
            // With the mouse at rest nothing turns it faster than that.
            Assert.InRange(turn.DegreesPerSecond, 5, 30);
        }
        if (most > 0) Assert.True(all.Frames.Where(f => f.Headfirst).Max(f => f.Frame!.Value.Down) > 20);
        // No more than Kiln takes: ten a second, and sixteen at once.
        var (tokens, at) = (16.0, views[0].At);
        foreach (var (when, _) in views)
        {
            tokens = Math.Min(16, tokens + 10 * (when - at)) - 1;
            at = when;
            Assert.True(tokens >= 0, $"{when:0.0} s");
        }
    }

    [Fact]
    public void AMenuHasTheViewToItself()
    {
        using var all = new Watched(new ShapeLand(p => Math.Min(p.Y, Math.Max(p.Z, p.Y - 40))), new(0, 40, -20), new(ViewHelp.Few, false));
        all.Ride.Forward(14, until: () => all.Ride.Feet.Y < 24);
        Assert.True(all.Camera.Over!.Value.Down > 20);
        all.Screen.Menu = true;
        all.Ride.Forward(0.5);
        Assert.Equal(0, all.Camera.Over!.Value.Down);
        Assert.Equal(0, all.Screen.Asked[^1].View.Profile!.Turn?.PitchDegrees ?? 0);
        var asked = all.Screen.Asked.Count;
        all.Ride.Forward(1);
        Assert.InRange(all.Screen.Asked.Count - asked, 0, 1);
        all.Screen.Menu = false;
        all.Ride.Forward(1.5);
        Assert.True(all.Camera.Over!.Value.Down > 5);
    }

    /// <summary>Down a cliff into the sea: with no way under it any more the view isn't left looking down.</summary>
    [Fact]
    public void InTheWaterItIsThePlainViewAgain()
    {
        using var all = new Watched(new ShapeLand(p => Math.Min(p.Y, Math.Max(p.Z, p.Y - 40))), new(0, 40, -20), new(ViewHelp.Many, true));
        all.Ride.Forward(14, until: () => all.Ride.Feet.Y < 24);
        Assert.True(all.Camera.Over is { Down: > 20, Out: > 0 });
        all.Swims = true;
        all.Ride.Go(5);
        var frame = all.Camera.Over!.Value;
        Assert.Equal((all.How.View.Distance, 0f, 0f, 0f), (frame.Distance, frame.Down, frame.Out, frame.Close));
        var asked = all.Screen.Asked.Count;
        all.Ride.Go(2);
        Assert.InRange(all.Screen.Asked.Count - asked, 0, 1);
    }

    [Fact]
    public void WhatTheGameRefusesLeavesThePlainView()
    {
        using var all = new Watched(Rock, new(0, 0, -20), new(ViewHelp.Few, false));
        all.Screen.Refuses = CameraReason.ClientCapability;
        all.Ride.Forward(6);
        Assert.Null(all.Camera.Over);
        all.Screen.Refuses = CameraReason.None;
        all.Ride.Forward(2);
        Assert.Empty(all.Screen.Warned);
        Assert.NotEqual(0ul, all.Camera.Lease.Value);
        Assert.Null(all.Screen.Asked[^1].View.Profile!.Turn);
        Assert.Contains(all.Screen.Said, line => line.Contains("plain one over rock"));
    }

    /// <summary>With the camera near them the rider is in the middle, and the middle no longer runs ahead or behind.</summary>
    [Fact]
    public void BesideACameraThatIsNearTheMiddleIsTheRider()
    {
        using var all = new Watched(Rock, new(0, 0, -20), new(ViewHelp.Few, false));
        var v = all.How.View;
        var far = all.Camera.OverRock(RideFeel.Full, new(v.Distance));
        var lead = all.Screen.Last!.Leads;
        var near = all.Camera.OverRock(RideFeel.Full, new(1.8f, Close: 1));
        Assert.Equal((-v.Lags, v.LagsMost), (lead.Seconds, lead.Most), (a, b) => Math.Abs(a.Item1 - b.Item1) < 1e-3 && Math.Abs(a.Item2 - b.Item2) < 1e-3);
        Assert.Equal(new Vector3(0, v.Rider.Y + v.Closes.Over, v.Rider.X), near.OffsetLocal);
        Assert.Equal(0, near.OffsetWorldY);
        Assert.InRange(all.Screen.Last!.Leads.Most, 0, 0.01);
        Assert.True(far.OffsetLocal.Y > near.OffsetLocal.Y && near.Distance < far.Distance - 5);
        // Half way it is between the two, so nothing jumps.
        var half = all.Camera.OverRock(RideFeel.Full, new(3.5f, Close: 0.5f));
        Assert.True(Vector3.Distance(half.OffsetLocal, (far.OffsetLocal + near.OffsetLocal) / 2) < 1e-4f);
    }

    private sealed record Later { public float WhileLooking { get; init; } }

    /// <summary>Built against a Kiln without it the mod asks for nothing it doesn't have, whatever the player's game says.</summary>
    [Fact]
    public void WhatOnlyALaterKilnHasIsFoundByItsName()
    {
        Assert.Equal(default, ViewHelp.Of(CameraCapability.None));
        Assert.Equal(new(ViewHelp.Few, false), ViewHelp.Of(CameraCapability.LocalTurn));
        var both = typeof(CameraTurn).GetProperty("WhileLooking") is not null;
        Assert.Equal(both ? new(ViewHelp.Many, true) : new(ViewHelp.Few, false), ViewHelp.Of(CameraCapability.LocalTurn | (CameraCapability)(1 << 16)));
        var later = new Later();
        ViewHelp.LookingIn(typeof(Later))!.SetValue(later, 1f);
        Assert.Equal(1, later.WhileLooking);
        Assert.Null(ViewHelp.LookingIn(typeof(ViewTurns)));
        var plain = new CameraProfile(CrawlRide.Body, 9, default, 0, CameraRotationMode.FreeOrbit, null, CameraCollisionPolicy.Closer);
        Assert.Same(plain, ViewHelp.Down(plain, 40, 20, 0.5, default));
        Assert.Equal(-85, ViewHelp.Down(plain, 130, 20, 0.5, new(ViewHelp.Few, false)).Turn!.PitchDegrees);
    }
}
