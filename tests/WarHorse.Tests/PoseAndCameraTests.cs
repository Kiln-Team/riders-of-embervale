// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a rider sees of the ride on themselves. Whatever is refused, late or broken: the player gets body and camera back.</summary>
public sealed partial class PoseAndCameraTests
{
    private static readonly EntityId Rider = new(16);
    private const double Step = 1 / 30.0;

    private sealed class FakePose(string name) : IPoseHandle
    {
        public string Name { get; } = name;
        public AnimationPlaybackStatus Status { get; set; } = AnimationPlaybackStatus.Playing;
        public bool Released { get; set; }
        /// <summary>What its state was told, where a pose is only a place in one: as it was asked for (RiderRoom.Say), and from then on by <see cref="FakeHost.SetPoseInput"/>.</summary>
        public Dictionary<string, float> Told { get; } = Says(name);
        private static Dictionary<string, float> Says(string name)
        {
            Dictionary<string, float> told = [];
            if (RiderRoom.Of(name) is not { } lies) return told;
            if (lies.Seat.At is { } at) told[Goes.Seat] = at.Seat;
            if (lies.Seat.At?.Gait is { } gait) told[Goes.Gait] = gait;
            if (lies.State.Asks) told[RiderRoom.Whose] = lies.Seat.Whose;
            if (lies.Seat.Way is { } way) told[RiderRoom.Way] = way;
            return told;
        }
    }

    private sealed class FakeHost : ISaddlePresentationHost
    {
        public HashSet<string> LivePoses { get; } = [.. RiderPose.Clips.Select(c => c.Name), .. WildPoses.All];
        public HashSet<string> RefusePoses { get; } = [];
        public bool RemoteCameraAvailable { get; set; } = true;
        public double Clock { get; set; } = 10;
        public List<string> Trace { get; } = [];
        public List<FakePose> Poses { get; } = [];
        public List<CameraOverride> SetCalls { get; } = [];
        public List<CameraLease> UpdateCalls { get; } = [];
        public List<CameraLease> EndCalls { get; } = [];
        public Queue<Task<CameraResult>> SetAnswers { get; } = new();
        public Queue<Task<CameraResult>> UpdateAnswers { get; } = new();
        public Queue<Task<CameraResult>> EndAnswers { get; } = new();
        public List<string> Warnings { get; } = [];
        private ulong _lease = 1;

        public EntityTransform? BodyTransform(EntityId body) => new(default, Quaternion.Identity, Vector3.One);
        public bool IsPoseLive(string name) => LivePoses.Contains(name);
        public List<(string Name, double In)> Starts { get; } = [];
        public Dictionary<string, float> Inputs { get; } = [];
        public void SetPoseInput(IPoseHandle lease, string input, float value)
        {
            Assert.False(((FakePose)lease).Released);
            if (((FakePose)lease).Told is { Count: > 0 } told)
            {
                Assert.True(told.ContainsKey(input), input);
                told[input] = value;
                return;
            }
            // Kiln throws for one that has no such number.
            var ways = WildPoses.LeansOf(((FakePose)lease).Name, Mounts.All.First(mount => mount.Rider.Shared && mount.Rider.Bare.Contains(((FakePose)lease).Name)).Rider);
            Assert.True(ways.HasFlag(input == WildPoses.ToTheSide ? LeanWays.ToTheSide : LeanWays.AheadOrBack), $"{((FakePose)lease).Name} has no {input}");
            Inputs[input] = value;
        }
        public (IPoseHandle? Lease, string? Reason) RequestPose(EntityId rider, string name, double startsIn)
        {
            Trace.Add($"request {name}");
            if (WildPoses.IsTimed(name)) Starts.Add((name, startsIn));
            if (RefusePoses.Contains(name)) return (null, "refused by the test");
            Poses.Add(new FakePose(name));
            return (Poses[^1], null);
        }
        public void ReleasePose(IPoseHandle lease)
        {
            var pose = (FakePose)lease;
            (pose.Released, pose.Status) = (true, AnimationPlaybackStatus.Released);
            Trace.Add($"release {pose.Name}");
        }
        public bool CanAcquireRemoteCamera(EntityId rider) => RemoteCameraAvailable;
        public bool CanManageCamera() => true;
        public bool ComesCloser { get; set; }
        public CameraProfile OutOfRock(CameraProfile view) => ComesCloser ? view with { Collision = CameraCollisionPolicy.Closer } : view;
        public Task<CameraResult> SetCamera(EntityId rider, CameraOverride view)
        {
            SetCalls.Add(view);
            return SetAnswers.Count > 0 ? SetAnswers.Dequeue() : Task.FromResult(Yes(new CameraLease(_lease++, CameraEndpoint.Remote, rider, 1)));
        }
        public List<CameraOverride> Updates { get; } = [];
        public Task<CameraResult> UpdateCamera(CameraLease lease, CameraOverride view)
        {
            UpdateCalls.Add(lease);
            Updates.Add(view);
            return UpdateAnswers.Count > 0 ? UpdateAnswers.Dequeue() : Task.FromResult(Yes(lease));
        }
        public Task<CameraResult> EndCamera(CameraLease lease)
        {
            EndCalls.Add(lease);
            return EndAnswers.Count > 0 ? EndAnswers.Dequeue() : Task.FromResult(Yes(lease));
        }
        public FlightFeel Wants { get; set; } = FlightFeel.Off;
        public RideFeel Riding { get; set; } = RideFeel.Full;
        public FlightFeel FlightFeelOf(EntityId rider) => Wants;
        public RideFeel RideFeelOf(EntityId rider) => Riding;
        /// <summary>A profile of its own for each, as the live one makes it: farther away the more they want.</summary>
        public CameraProfile Follows(CameraProfile air, AirCamera? view) => view is null ? air : air with { Distance = air.Distance + (float)view.At(45).Back };
        public List<(double At, AirKick Kick)> Kicks { get; } = [];
        public void PushCamera(CameraLease lease, in AirKick kick) => Kicks.Add((Clock, kick));
        public bool Aiming { get; set; }
        public AimNow Aim { get; set; } = new(true, true, AimArms.Bow, 0, 0, 7, 100);
        public MountBody? AimBody { get; private set; }
        public AimNow AimOf(EntityId rider, EntityId horse, in MountBody body)
        {
            AimBody = body;
            return Aiming ? Aim : new(false, false, AimArms.None, 0, 0, 0, 100);
        }
        public bool Room { get; set; } = true;
        public bool HasRoom(EntityId rider) => Room;
        public bool Swinging { get; set; }
        public bool Swings(EntityId rider) => Swinging;
        /// <summary>Since when the game has their body in our state; null: it does something else with it.</summary>
        public double? Sits { get; set; }
        public double? SitsSince(EntityId rider) => Sits;
        public List<AimShown> Shown { get; } = [];
        public void Shows(EntityId rider, in AimShown shown) => Shown.Add(shown);
        public List<string> Said { get; } = [];
        public double NowSeconds() => Clock;
        public void Info(string message) => Said.Add(message);
        public void Warn(string message) => Warnings.Add(message);
    }

    private static CameraResult Yes(CameraLease lease) => new(true, null, CameraReason.None, lease, 1, CameraCommitScope.ClientFrame);
    private static CameraResult No(CameraReason reason) => new(false, "no", reason, default, 0, CameraCommitScope.None);

    private readonly FakeHost _host = new();
    private ulong _step;

    private SaddlePresentation View(bool blocked = false, string? climb = null, Mount? on = null) => new(
        new RideSnapshot(new RideSessionId(1, new EntityId(2048), 7, 100), Rider, SaddlePolicy.ModId, RideStatus.Active, RideReason.None), on ?? WarHorse.Mounts.Default, _host, climb, 1.5, blocked);

    /// <summary>The view of a rider on an animal that flies: how the view goes with a flight is that animal's.</summary>
    private SaddlePresentation Flyer() => new(
        new RideSnapshot(new RideSessionId(1, new EntityId(2048), 7, 100), Rider, SaddlePolicy.ModId, RideStatus.Active, RideReason.None), Mounts.Find("pegasus")!, _host, null, 1.5, false);
    private static readonly AirCamera Full = Mounts.Find("pegasus")!.Air!.Marks.Camera(FlightFeel.Full)!;

    private void Tick(SaddlePresentation view, HorseGait gait = HorseGait.Standing, RiderAct act = RiderAct.None, bool blocked = false, int steps = 1)
    {
        for (var i = 0; i < steps; i++)
        {
            _host.Clock += Step;
            view.Tick(new SaddleTick(++_step, Step), gait, act, blocked);
        }
    }

    // ----------------------------------------------------------------------------------------------------------- poses

    [Theory]
    [InlineData(nameof(HorseGait.Standing), RiderPose.Sit)]
    [InlineData(nameof(HorseGait.Walk), RiderPose.Walk)]
    [InlineData(nameof(HorseGait.Backing), RiderPose.Walk)]
    [InlineData(nameof(HorseGait.Trot), RiderPose.Trot)]
    [InlineData(nameof(HorseGait.Canter), RiderPose.Canter)]
    [InlineData(nameof(HorseGait.Gallop), RiderPose.Gallop)]
    [InlineData(nameof(HorseGait.Airborne), RiderPose.Jump)]
    [InlineData(nameof(HorseGait.Swimming), RiderPose.Swim)]
    public void EveryGaitHasItsPose(string gait, string pose)
    {
        var view = View();
        Tick(view, Enum.Parse<HorseGait>(gait), steps: 10);
        Assert.Equal(pose, view.Pose.Current);
        Assert.Single(_host.Poses, p => !p.Released);
    }

    /// <summary>Whoever asks says "saddle_walk", and the player's body gets the one for the animal under it. One it doesn't have falls back as ever.</summary>
    [Fact]
    public void OnAnAnimalOfAnotherShapeTheySitInItsOwnPoses()
    {
        using var lives = Strider.Lives();
        var host = new FakeHost();
        foreach (var (name, _) in RiderPose.Others) host.LivePoses.Add(name);
        host.LivePoses.Remove("strider/saddle_trot_left");
        var pose = new RiderPose(host, Rider, Strider.Mount) { Moving = "saddle_up_l3" };
        void Asks(string name, HorseGait gait, RiderAct act = RiderAct.None)
        {
            pose.Update(1, gait, act);
            Assert.Equal(name, pose.Current);
            Assert.Equal($"strider/{name}", host.Poses[^1].Name);
        }
        Asks("saddle_up_l3", HorseGait.Standing);
        pose.Moving = null;
        Asks("saddle_walk", HorseGait.Walk);
        Asks("saddle_trot", HorseGait.Trot, RiderAct.Left);
        Asks("saddle_rear", HorseGait.Standing, RiderAct.Rear);
        Asks("saddle", HorseGait.Standing, RiderAct.Kick);
        Assert.Empty(host.Warnings);
    }

    [Fact]
    public void RearingWinsOverTheGait()
    {
        var view = View();
        Tick(view, HorseGait.Standing, RiderAct.Rear, steps: 10);
        Assert.Equal(RiderPose.Rear, view.Pose.Current);
    }

    [Theory]
    [InlineData(nameof(RiderAct.LandRunning), RiderPose.LandRunning)]
    [InlineData(nameof(RiderAct.Brake), RiderPose.Brake)]
    public void WhatTheHorseDoesInItsStrideHasAPoseToo(string act, string pose)
    {
        var view = View();
        Tick(view, HorseGait.Canter, Enum.Parse<RiderAct>(act), steps: 10);
        Assert.Equal(pose, view.Pose.Current);
    }

    [Fact]
    public void APoseThatIsMissingFallsBackToTheNearest()
    {
        Assert.Equal(RiderPose.Gallop, RiderPose.For(HorseGait.Canter, RiderAct.None, n => n is RiderPose.Gallop or RiderPose.Trot));
        Assert.Equal(RiderPose.Trot, RiderPose.For(HorseGait.Gallop, RiderAct.None, n => n is RiderPose.Trot));
        Assert.Equal(RiderPose.Sit, RiderPose.For(HorseGait.Gallop, RiderAct.Rear, _ => false));
        Assert.Equal(RiderPose.Canter, RiderPose.For(HorseGait.Gallop, RiderAct.LandRunning, n => n is not RiderPose.LandRunning));
    }

    /// <summary>On a dragon the answer to a key begins in the step it is asked for, however shortly after another change; and one that this game doesn't have is the nearest she has.</summary>
    [Fact]
    public void AnAnswerToAKeyWaitsForNoOtherChange()
    {
        foreach (var name in DragonPoses.All) _host.LivePoses.Add(name);
        var pose = new RiderPose(_host, Rider);
        string Shows(RidePose now, bool again = false)
        {
            pose.Air = DragonPoses.Of(now, again);
            pose.Update(Step, HorseGait.Standing, RiderAct.None);
            return pose.Current;
        }
        Assert.Equal(["dragon_sit", "dragon_lift", "dragon_lift_again", "dragon_lift_again"], [Shows(RidePose.Sits), Shows(RidePose.Lifts), Shows(RidePose.Lifts, true), Shows(RidePose.Sits)]);
        Assert.Single(_host.Poses, p => !p.Released);
        foreach (var name in DragonPoses.All.Where(DragonPoses.Answers)) _host.LivePoses.Remove(name);
        for (var i = 0; i < 6; i++) Shows(RidePose.Sits);
        Assert.Equal("dragon_sit", Shows(RidePose.Lifts));
        for (var i = 0; i < 6; i++) Shows(RidePose.Goes);
        Assert.Equal("dragon_low", pose.Current);
    }

    /// <summary>An animal's roll and what its rider makes of it lie in one timed state: nothing new is asked for, only the number of the clip is another, and the clock goes on.</summary>
    [Fact]
    public void AHeldRollGoesOnInTheStateOfItsRoll()
    {
        using var lives = WildCroc.Lives();
        var croc = Mounts.Find(WildCroc.Key)!;
        foreach (var name in croc.Rider.Bare) _host.LivePoses.Add(croc.Rider.Full(name));
        var pose = new RiderPose(_host, Rider, croc) { Bare = new BarePose("bare_left", 0, default) };
        pose.Update(Step, HorseGait.Swimming, RiderAct.None);
        var asked = Assert.Single(_host.Poses);
        pose.Bare = new BarePose("bare_left_held", -0.75, default);
        pose.Update(Step, HorseGait.Swimming, RiderAct.None);
        Assert.Equal("bare_left_held", pose.Current);
        Assert.Same(asked, Assert.Single(_host.Poses));
        Assert.False(asked.Released);
        Assert.Equal(RiderRoom.Of(croc.Rider.Full("bare_left_held"))!.Value.Seat.Way!.Value, asked.Told[RiderRoom.Way]);
    }

    [Fact]
    public void TheNextPoseIsThereBeforeTheOldOneGoes()
    {
        var view = View();
        Tick(view, HorseGait.Trot, steps: 10);
        Assert.Equal(["request saddle", "request saddle_trot", "release saddle"], _host.Trace);

        // A refusal keeps the rider sitting as they are.
        _host.RefusePoses.Add(RiderPose.Gallop);
        Tick(view, HorseGait.Gallop, steps: 10);
        Assert.Equal(RiderPose.Trot, view.Pose.Current);
        Assert.False(_host.Poses[1].Released);

        view.Stop();
        Assert.All(_host.Poses, p => Assert.True(p.Released));
    }

    [Fact]
    public void APoseTheGameEndedIsTakenAgain()
    {
        var view = View();
        _host.Poses[0].Status = AnimationPlaybackStatus.Released;
        Tick(view, steps: 10);
        Assert.Equal(2, _host.Poses.Count);
        Assert.True(view.Pose.Held);
    }

    /// <summary>A server that takes no poses: a rider rides on without them, and the log says it once and not with every try.</summary>
    [Fact]
    public void ARefusedPoseIsSaidOnce()
    {
        foreach (var (name, _) in RiderPose.Clips) _host.RefusePoses.Add(name);
        var view = View();
        for (var i = 0; i < 20; i++) Tick(view, i % 2 == 0 ? HorseGait.Canter : HorseGait.Standing, steps: 40);
        Assert.True(_host.Trace.Count > 5);
        Assert.Equal(_host.Warnings.Distinct().Count(), _host.Warnings.Count);
        Assert.InRange(_host.Warnings.Count(w => w.Contains("pose", StringComparison.Ordinal)), 1, 2);
    }

    // ------------------------------------------------------------------------------------------------ on a horse that bucks

    /// <summary>Each pose is asked for with the horse's start, the next one in the very step the horse goes on, and the lean goes into the one that is there.</summary>
    [Fact]
    public void OnAHorseThatBucksThePoseBeginsWithTheHorseAndFollowsTheLean()
    {
        var view = View(climb: "bare_on_l2");
        Tick(view, steps: 10);
        view.Move(null);
        view.Sway(new("bare_in", 0.15, default));
        Tick(view, steps: 3);
        Assert.Empty(_host.Inputs);
        view.Sway(new("bare_set", -0.01, new(0.5f, -0.25f)));
        Tick(view);
        Assert.Equal((0.5f, -0.25f), (_host.Inputs["side"], _host.Inputs["ahead"]));
        view.Sway(new("bare_set", -0.04, new(1, 0)));
        Tick(view);
        Assert.Equal((1f, 0f), (_host.Inputs["side"], _host.Inputs["ahead"]));
        view.Sway(new("bare_left", 0.12, new(1, 0)));
        Tick(view);
        Assert.Equal([("bare_on_l2", 0.0), ("bare_in", 0.15), ("bare_set", -0.01), ("bare_left", 0.12)], _host.Starts);
        Assert.Equal(["request bare_set", "release bare_in", "request bare_left", "release bare_set"], _host.Trace[^4..]);

        // Off with the kick: the fall wins over what the horse goes on doing.
        view.Move("bare_off_l");
        Tick(view, steps: 5);
        Assert.Equal(("bare_off_l", 0.0), _host.Starts[^1]);
        Assert.Equal("bare_off_l", view.Pose.Current);
        Assert.Single(_host.Poses, p => !p.Released);
    }

    /// <summary>One that is asked for again on the way begins where they are by then.</summary>
    [Fact]
    public void AFallThatIsAskedForLateGoesOnWhereTheyAre()
    {
        var view = View();
        view.Move("bare_off_r");
        Tick(view, steps: 10);
        _host.Poses[^1].Status = AnimationPlaybackStatus.Released;
        Tick(view);
        Assert.Equal(2, _host.Starts.Count);
        Assert.InRange(_host.Starts[1].In, -10.5 * Step, -8.5 * Step);
    }

    [Fact]
    public void NobodyAimsFromAHorseThatBucks()
    {
        var view = View();
        _host.Aiming = true;
        view.Sway(new("bare_set", 0, default));
        Tick(view, steps: 10);
        Assert.All(_host.Shown, s => Assert.Equal(default, s));
    }

    /// <summary>A game without these poses: they sit as in a saddle.</summary>
    [Fact]
    public void WithoutThePosesTheySitAsOnAnyHorse()
    {
        _host.LivePoses.ExceptWith(WildPoses.All);
        var view = View();
        view.Sway(new("bare_set", 0, new(1, 0)));
        Tick(view, steps: 10);
        Assert.Equal(RiderPose.Sit, view.Pose.Current);
        Assert.Empty(_host.Inputs);
    }

    [Fact]
    public void APoseIsMixedOfFiveClipsByTwoNumbers()
    {
        Assert.Equal(["bare_set", "bare_buck", "bare_left", "bare_right", "bare_up", "bare_hop"], WildPoses.Swaying);
        foreach (var name in WildPoses.Swaying)
        {
            var pose = WildPoses.Pose(name);
            Assert.Equal((null, name == "bare_set", true), (pose.Clip, pose.Loop, pose.Timed));
            var side = pose.Blend!;
            var ahead = side.Nested["0"];
            Assert.Equal(("side", "ahead"), (side.Input, ahead.Input));
            string[] clips = [side.Clips["-1"], side.Clips["1"], ahead.Clips["-1"], ahead.Clips["0"], ahead.Clips["1"]];
            Assert.Equal(((string[])["_to_left", "_to_right", "_to_back", "", "_to_ahead"]).Select(to => SaddleAim.ClipOf(name + to)), clips);
            Assert.Equal(WildPoses.ClipsOf(name).Select(SaddleAim.ClipOf).Order(), clips.Order());
        }
        foreach (var name in WildPoses.All.Except(WildPoses.Swaying).Where(WildPoses.IsTimed))
        {
            var pose = WildPoses.Pose(name);
            Assert.Equal((name, SaddleAim.ClipOf(name), false, null), (name, pose.Clip, pose.Loop, pose.Blend));
        }
        // Everything the horse does on the clock has its rider's part.
        Assert.All(HorseClips.Timed, c => Assert.Contains(WildPoses.Of(c.Name), WildPoses.All));
    }

    /// <summary>
    /// What begins together with an animal's clip is asked for with a start, and Kiln refuses the whole pose where that wasn't declared. So it was with the first animal's "feed" from 12-25 to 12-26: nobody
    /// who fed a horse, a pegasus or a leopard was seen to do anything. Here is every pose the mod has, as it is declared, beside whether it is asked for with a start.
    /// </summary>
    [Fact]
    public void EveryPoseIsDeclaredWithTheStartItIsAskedForWith()
    {
        string[] all = [.. RiderPose.Clips.Concat(RiderPose.Others).Select(c => c.Name), .. WildPoses.All, .. DragonPoses.All, .. RiderRoom.States.SelectMany(state => state.Seats).Select(seat => seat.Full)];
        Assert.All(all.Distinct(), full => Assert.True(WildPoses.HasStart(full) == (Declared(full)?.Timed ?? false), $"{full}: asked for with a start {WildPoses.HasStart(full)}, declared as {Declared(full)}"));

        // A start is needed by a hand held out, by whoever is thrown down and gets up again, by who goes up or comes off, and by all that goes with a throw or a stab.
        List<string> needs = [.. HorseClips.Timed.Select(c => WildPoses.Of(c.Name))];
        foreach (var mount in Mounts.All)
        {
            var on = mount.Rider;
            if (mount.Wild is not null) needs.Add(WildPoses.OffersTo(mount));
            needs.AddRange(on.OnFoot.Select(on.Full));
            needs.AddRange(on.Bare.Where(name => WildPoses.IsUp(name) || WildPoses.IsOff(name) || name.StartsWith("bare_lean_", StringComparison.Ordinal)).Select(on.Full));
        }
        Assert.All(needs.Distinct(), full => Assert.True(WildPoses.HasStart(full), $"{full} has no start"));
        Assert.False(WildPoses.Pose(WildPoses.Offers).Loop, "the hand goes out again and again");

        // The poses that stand for themselves come from two places, those in the shared states from a third. A dragon's rider and a saddle's have none with a start.
        static PlayerAnimPose? Declared(string full) => RiderRoom.Of(full) is { State: var state } ? RiderRoom.Pose(state) : !WildPoses.All.Contains(full) ? null
            : WildPoses.Pose(RiderClips.BareOf(full), Mounts.All.Select(mount => mount.Rider).FirstOrDefault(rider => rider.Bare.Concat(rider.OnFoot).Any(name => rider.Full(name) == full)));
    }

    private static Mount Flier => Mounts.All.Single(mount => mount.Rider.InTheAir.Count > 0);

    /// <summary>Its seats in the air without a saddle go round as those under one do, as slowly from one into the next, and each is mixed by the numbers it has clips for.</summary>
    [Fact]
    public void ASeatInTheAirWithoutASaddleLeansOnlyTheWaysItHasClipsFor()
    {
        var rider = Flier.Rider;
        Assert.Equal(Flier.Air!.Looks.RiderSeats.Select(RunPoses.Bare).Append(WildPoses.Falls).Append(WildPoses.Flings).Order(StringComparer.Ordinal), rider.InTheAir.Keys.Order(StringComparer.Ordinal));
        Assert.All(rider.InTheAir.Keys, name => Assert.Contains(name, rider.Bare));
        // On the ground it throws them about as a horse does.
        Assert.Equal(Mounts.Default.Rider.Bare, rider.Bare.Except(rider.InTheAir.Keys));
        foreach (var (name, ways) in rider.InTheAir)
        {
            var pose = WildPoses.Pose(name, rider);
            Assert.Equal((true, false, name == WildPoses.Falls ? 0.12f : name == WildPoses.Flings ? 0.2f : (float)rider.AirBlendIn), (pose.Loop, pose.Timed, pose.BlendIn));
            Assert.Equal(ways == LeanWays.None ? SaddleAim.ClipOf(name) : null, pose.Clip);
            List<string> inputs = [], clips = [];
            for (var blend = pose.Blend; blend is not null; blend = blend.Nested.Values.SingleOrDefault())
            {
                inputs.Add(blend.Input);
                clips.AddRange(blend.Clips.Values);
                Assert.Equal(["-1", "0", "1"], blend.Clips.Keys.Concat(blend.Nested.Keys).Order(StringComparer.Ordinal));
            }
            string[] wanted = [.. ways.HasFlag(LeanWays.ToTheSide) ? ["side"] : Array.Empty<string>(), .. ways.HasFlag(LeanWays.AheadOrBack) ? ["ahead"] : Array.Empty<string>()];
            Assert.Equal(wanted, inputs);
            if (ways != LeanWays.None) Assert.Equal(WildPoses.ClipsOf(name).Select(SaddleAim.ClipOf).Order(), clips.Order());
        }
        Assert.Equal(LeanWays.All, rider.InTheAir["bare_air_glide"]);
        Assert.Equal(LeanWays.ToTheSide, rider.InTheAir["bare_air_roll_left"]);
        Assert.Equal(LeanWays.AheadOrBack, rider.InTheAir["bare_air_stoop"]);
        Assert.Equal(LeanWays.None, rider.InTheAir["bare_air_brake"]);
    }

    /// <summary>Thrown about in the air: the seat is asked for once, without a start on the clock, the lean goes into it, and none is told a number it hasn't.</summary>
    [Fact]
    public void OnOneThatThrowsThemAboutInTheAirTheyFollowTheLean()
    {
        var pose = new RiderPose(_host, Rider, Flier) { Bare = new BarePose("bare_air_glide", 0, new(0.5f, -0.25f)) };
        void Goes(string name, Vector2 lean)
        {
            pose.Bare = new BarePose(name, 0, lean);
            for (var i = 0; i < 3; i++) pose.Update(Step, HorseGait.Airborne, RiderAct.None);
            Assert.Equal(name, pose.Current);
        }
        Goes("bare_air_glide", new(0.5f, -0.25f));
        Assert.Equal((0.5f, -0.25f), (_host.Inputs["side"], _host.Inputs["ahead"]));
        _host.Inputs.Clear();
        Goes("bare_air_roll_left", new(-1, 0.5f));
        Assert.Equal([("side", -1f)], _host.Inputs.Select(one => (one.Key, one.Value)));
        _host.Inputs.Clear();
        Goes("bare_air_falls", new(-1, 0.5f));
        Assert.Equal([("ahead", 0.5f)], _host.Inputs.Select(one => (one.Key, one.Value)));
        _host.Inputs.Clear();
        Goes("bare_air_brake", new(-1, 0.5f));
        Assert.Empty(_host.Inputs);
        Assert.Empty(_host.Starts);
        Assert.Equal(4, _host.Poses.Count);
        Assert.Single(_host.Poses, one => !one.Released);
        // A game without it: the seat under the saddle.
        _host.LivePoses.Remove("bare_air_hover");
        (pose.Bare, pose.Air) = (new BarePose("bare_air_hover", 0, default), "saddle_air_hover");
        pose.Update(Step, HorseGait.Airborne, RiderAct.None);
        Assert.Equal("saddle_air_hover", pose.Current);
    }

    /// <summary>On one of their own that wears nothing: where there are clips made on the bare back they are in those, up onto it and in the air, and in the ones of the saddle everywhere else.</summary>
    [Fact]
    public void WithoutASaddleTheyHaveTheClipsOfTheBareBackWhereThereAreSome()
    {
        var pose = new RiderPose(_host, Rider, Flier) { Unsaddled = true, Moving = "saddle_up_l3" };
        void Goes(string name, HorseGait gait = HorseGait.Standing)
        {
            for (var i = 0; i < 12; i++) pose.Update(Step, gait, RiderAct.None);
            Assert.Equal(name, pose.Current);
            Assert.Single(_host.Poses, one => !one.Released);
        }
        Goes("bare_on_l3");
        pose.Moving = null;
        Goes(RiderPose.Sit);
        Goes(RiderPose.Gallop, HorseGait.Gallop);
        // The numbers of the ride that won it are gone: nothing throws them about.
        (_host.Inputs["side"], _host.Inputs["ahead"]) = (1, -1);
        pose.Air = "saddle_air_glide_left";
        Goes("bare_air_glide_left", HorseGait.Airborne);
        Assert.Equal(0, _host.Inputs["side"]);
        pose.Air = "saddle_air_brake";
        Goes("bare_air_brake", HorseGait.Airborne);
        _host.LivePoses.Remove("bare_air_hover");
        pose.Air = "saddle_air_hover";
        Goes("saddle_air_hover", HorseGait.Airborne);
        pose.Air = null;
        pose.Moving = "saddle_down_l";
        Goes("saddle_down_l");
        // It puts an armour on, and that brings a saddle.
        (pose.Unsaddled, pose.Moving, pose.Air) = (false, null, "saddle_air_glide");
        Goes("saddle_air_glide", HorseGait.Airborne);
        // Each seat in the air has its twin, or they'd rise and sink on it with every turn.
        Assert.All(Flier.Air!.Looks.RiderSeats, seat => Assert.Contains(RunPoses.Bare(seat), Flier.Rider.InTheAir.Keys));
    }

    /// <summary>In the air they aim from the seat of the saddle, which the graph of aiming has to know them by, bare back or not; and then their own place is lower.</summary>
    [Fact]
    public void WhoAimsOnABareBackInTheAirSitsAsInASaddle()
    {
        var view = new SaddlePresentation(new RideSnapshot(new RideSessionId(1, new EntityId(2048), 7, 100), Rider, SaddlePolicy.ModId, RideStatus.Active, RideReason.None), Flier, _host, bare: true);
        Tick(view, steps: 12);
        Assert.False(view.OnBareBack);
        view.Fly("saddle_air_glide");
        Tick(view, HorseGait.Airborne, steps: 12);
        Assert.True(view.OnBareBack);
        Assert.Equal(new AimShown("bare_air_glide", null, null), _host.Shown[^1]);
        Assert.Contains("bare_air_glide", SaddleAim.Poses);
        _host.Aiming = true;
        Tick(view, HorseGait.Airborne, steps: 12);
        Assert.Equal(new AimShown("bare_air_glide", "saddle_aims", "saddle_aim_bow_0_0"), _host.Shown[^1]);
        Assert.False(view.OnBareBack);
        _host.Aiming = false;
        Tick(view, HorseGait.Airborne, steps: 12);
        Assert.True(view.OnBareBack);
        view.Unsaddled(false);
        Tick(view, HorseGait.Airborne, steps: 12);
        Assert.False(view.OnBareBack);
    }

    // ----------------------------------------------------------------------------------------------------------- camera

    [Fact]
    public void ACameraThatFailsIsNoFaultOfTheRide()
    {
        var answer = new TaskCompletionSource<CameraResult>();
        _host.SetAnswers.Enqueue(answer.Task);
        var view = View();
        answer.SetException(new InvalidOperationException("transport gone"));
        Tick(view);
        Assert.NotEmpty(_host.Warnings);
        view.Stop();
        Assert.True(view.Drained);
    }

    [Fact]
    public void ACameraThatComesAfterTheRideIsGivenBack()
    {
        var answer = new TaskCompletionSource<CameraResult>();
        _host.SetAnswers.Enqueue(answer.Task);
        var view = View();
        view.Stop();
        Assert.False(view.Drained);
        var lease = new CameraLease(42, CameraEndpoint.Remote, Rider, 1);
        answer.SetResult(Yes(lease));
        Tick(view);
        Assert.Equal([lease], _host.EndCalls);
        Tick(view);
        Assert.True(view.Drained);
    }

    [Fact]
    public void WhileAnotherRideHoldsTheCameraOnlyTheCameraWaits()
    {
        var view = View(blocked: true);
        Assert.Single(_host.Poses);
        Tick(view, blocked: true);
        Assert.Empty(_host.SetCalls);
        Tick(view);
        Assert.Single(_host.SetCalls);
    }

    [Fact]
    public void ABusyCameraIsAskedAgainAfterAMoment()
    {
        _host.SetAnswers.Enqueue(Task.FromResult(No(CameraReason.Negotiation)));
        var view = View();
        Tick(view, steps: 5);
        Assert.Single(_host.SetCalls);
        Tick(view, steps: 15);
        Assert.Equal(2, _host.SetCalls.Count);
        Assert.NotEqual(0UL, view.Camera.Lease.Value);
    }

    /// <summary>A big spell of another mod can hold the camera for longer than all tries took: the rider lost the riding view for the rest of the ride.</summary>
    [Fact]
    public void ACameraAnotherModHoldsForLongIsTakenAsSoonAsItIsFree()
    {
        for (var i = 0; i < 4 * SaddleCamera.MaxRetries; i++) _host.SetAnswers.Enqueue(Task.FromResult(No(CameraReason.Busy)));
        var view = View();
        for (var i = 0; i < 4 * SaddleCamera.MaxRetries; i++)
        {
            Tick(view, steps: 2);
            Assert.Equal(0UL, view.Camera.Lease.Value);
            _host.Clock += SaddleCamera.RetrySeconds;
        }
        Tick(view, steps: 2);
        Assert.NotEqual(0UL, view.Camera.Lease.Value);
        view.Stop();
        Tick(view, steps: 2);
        Assert.True(view.Drained);
    }

    [Fact]
    public void ARideThatEndsWhileTheCameraIsBusyAsksNoMore()
    {
        for (var i = 0; i < 3; i++) _host.SetAnswers.Enqueue(Task.FromResult(No(CameraReason.Busy)));
        var view = View();
        Tick(view, steps: 2);
        view.Stop();
        var asked = _host.SetCalls.Count;
        _host.Clock += 2 * SaddleCamera.RetrySeconds;
        Tick(view, steps: 5);
        Assert.Equal(asked, _host.SetCalls.Count);
        Assert.True(view.Drained);
    }

    [Fact]
    public void ACameraThatAppearsAfterTheJoinIsTakenOnce()
    {
        _host.RemoteCameraAvailable = false;
        var view = View();
        Tick(view, steps: 30);
        Assert.Empty(_host.SetCalls);
        _host.RemoteCameraAvailable = true;
        Tick(view, steps: 40);
        Assert.Single(_host.SetCalls);
        Assert.NotEqual(0UL, view.Camera.Lease.Value);
    }

    [Fact]
    public void TheLeaseIsRenewedAndARefusedRenewalKeepsIt()
    {
        var view = View();
        Tick(view);
        var lease = view.Camera.Lease;
        _host.UpdateAnswers.Enqueue(Task.FromResult(No(CameraReason.RateLimit)));
        _host.Clock += SaddleCamera.RenewAfter.TotalSeconds + 1;
        Tick(view, steps: 2);
        Assert.Equal(lease, view.Camera.Lease);
        Assert.Single(_host.UpdateCalls);
        _host.Clock += SaddleCamera.RetrySeconds;
        Tick(view, steps: 2);
        Assert.Equal([lease, lease], _host.UpdateCalls);
        Assert.Single(_host.SetCalls);
        view.Stop();
        Assert.Equal([lease], _host.EndCalls);
    }

    [Fact]
    public void ABusyEndIsAskedAgainUntilTheCameraIsBack()
    {
        var view = View();
        Tick(view);
        var lease = view.Camera.Lease;
        _host.UpdateAnswers.Enqueue(Task.FromException<CameraResult>(new InvalidOperationException("failed")));
        _host.EndAnswers.Enqueue(Task.FromResult(No(CameraReason.Busy)));
        _host.Clock += SaddleCamera.RenewAfter.TotalSeconds + 1;
        Tick(view);
        view.Stop();
        Tick(view, steps: 2);
        Assert.False(view.Drained);
        _host.Clock += SaddleCamera.RetrySeconds;
        Tick(view, steps: 2);
        Assert.True(view.Drained);
        Assert.Equal([lease, lease], _host.EndCalls);
    }

    [Fact]
    public void ARenewalOnItsWayDoesNotKeepTheCamera()
    {
        var view = View();
        Tick(view);
        var lease = view.Camera.Lease;
        var renewal = new TaskCompletionSource<CameraResult>();
        _host.UpdateAnswers.Enqueue(renewal.Task);
        _host.Clock += SaddleCamera.RenewAfter.TotalSeconds + 1;
        Tick(view);
        view.Stop();
        Assert.Equal([lease], _host.EndCalls);
        renewal.SetResult(Yes(lease));
        Tick(view);
        Assert.True(view.Drained);
        Assert.Single(_host.EndCalls);
    }

    // ---------------------------------------------------------------------------------------------------------- in the air

    /// <summary>In the air the view keeps to the middle of the animal, which flies straight on while its feet go round in a roll; on the ground to its feet.</summary>
    [Fact]
    public void InTheAirTheViewKeepsToItsMiddle()
    {
        var view = Flyer();
        Tick(view, steps: 10);
        view.Fly("saddle_air_takeoff");
        Tick(view, steps: 30);
        Assert.Empty(_host.Updates);                                           // the way in goes on to its end first
        Tick(view, steps: 60);
        for (var i = 0; i < 300; i++)
        {
            view.Fly("saddle_air_glide");
            Tick(view);
        }
        var air = Assert.Single(_host.Updates);
        Assert.Equal(TimeSpan.Zero, air.Blend!.In);
        var ground = _host.SetCalls[0].Profile!;
        Assert.Equal((ground.Distance, ground.RotationMode, ground.Follow), (air.Profile!.Distance, air.Profile.RotationMode, air.Profile.Follow));

        static Vector3 Looks(CameraProfile p, Vector3 feet, Quaternion body) => feet + Vector3.Transform(p.OffsetLocal, body) + new Vector3(0, p.OffsetWorldY, 0);
        Assert.True((Looks(ground, default, Quaternion.Identity) - Looks(air.Profile, default, Quaternion.Identity)).Length() < 1e-4);
        // Once round about its middle: the view stays where it is.
        for (var roll = 0; roll < 360; roll += 15)
        {
            var body = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Flying.Radians(roll));
            var middle = new Vector3(0, AirLooksTests.Pegasus.Pivot.Y, 0);
            Assert.True((Looks(air.Profile, middle - Vector3.Transform(middle, body), body) - Looks(ground, default, Quaternion.Identity)).Length() < 1e-4);
        }

        view.Fly(null);
        Tick(view, steps: 5);
        Assert.Equal(2, _host.Updates.Count);
        Assert.Equal(ground, _host.Updates[1].Profile);
    }

    /// <summary>On the ground too it keeps out of rock: whoever looked up from the saddle had it in the ground. Down again it goes over to the view of the ride softly, not at once.</summary>
    [Fact]
    public void OnTheGroundAndInTheAirTheViewKeepsOutOfRock()
    {
        _host.ComesCloser = true;
        var view = View();
        Tick(view, steps: 120);
        view.Fly("saddle_air_glide");
        Tick(view, steps: 5);
        view.Fly(null);
        Tick(view, steps: 120);
        Assert.Equal(CameraCollisionPolicy.Closer, _host.SetCalls[0].Profile!.Collision);
        Assert.Equal([CameraCollisionPolicy.Closer, CameraCollisionPolicy.Closer], _host.Updates.Select(u => u.Profile!.Collision));
        Assert.Equal([0, SaddleCamera.LandsIn], _host.Updates.Select(u => u.Blend!.In.TotalSeconds));
        Assert.Equal(_host.SetCalls[0].Profile, _host.Updates[1].Profile);
    }

    [Fact]
    public void WhoAimsUpThereGetsTheViewOfTheAirBack()
    {
        var view = View();
        Tick(view, steps: 120);
        view.Fly("saddle_air_glide");
        Tick(view, steps: 5);
        _host.Aiming = true;
        Tick(view, steps: 20);
        _host.Aiming = false;
        Tick(view, steps: 120);
        Assert.Equal(2, _host.SetCalls.Count);
        Assert.Equal(_host.Updates[0].Profile, _host.SetCalls[1].Profile);
        Assert.Equal(2, _host.Updates.Count);                                  // to the air, and given for the aim: nothing more
    }

    /// <summary>What a player wants of the view up there counts at once, and only up there. Off is the view that has always been.</summary>
    [Fact]
    public void EachFeelOfAFlightIsAViewOfItsOwn()
    {
        var view = Flyer();
        _host.Wants = FlightFeel.Full;
        Tick(view, steps: 120);
        Assert.Empty(_host.Updates);
        var ground = _host.SetCalls[0].Profile!;
        view.Fly("saddle_air_glide");
        foreach (var (wants, back) in new[] { (FlightFeel.Full, Full.At(45).Back), (FlightFeel.Calm, 1.2), (FlightFeel.Off, 0) })
        {
            var before = _host.Updates.Count;
            _host.Wants = wants;
            Tick(view, steps: 10);
            Assert.Equal(before + 1, _host.Updates.Count);                     // one question for the whole flight
            Assert.Equal(ground.Distance + back, _host.Updates[^1].Profile!.Distance, 0.001);
            Assert.Equal(TimeSpan.Zero, _host.Updates[^1].Blend!.In);
        }
        view.Fly(null);
        Tick(view, steps: 10);
        Assert.Equal(ground, _host.Updates[^1].Profile);
        Assert.Single(_host.SetCalls);
    }

    /// <summary>A Kiln that won't have the view that follows the flight shows the one of the first flights: the rider is never left with their own camera for it.</summary>
    [Fact]
    public void WithoutAViewThatFollowsItIsTheOneBeforeIt()
    {
        var view = Flyer();
        _host.Wants = FlightFeel.Full;
        Tick(view, steps: 120);
        var ground = _host.SetCalls[0].Profile!;
        _host.UpdateAnswers.Enqueue(Task.FromResult(No(CameraReason.MalformedRemote)));
        view.Fly("saddle_air_glide");
        Tick(view, steps: 20);
        Assert.Equal(2, _host.Updates.Count);
        Assert.Equal(ground.Distance + (float)Full.At(45).Back, _host.Updates[0].Profile!.Distance, 0.001);
        Assert.Equal(ground.Distance, _host.Updates[1].Profile!.Distance, 0.001);
        view.Fly(null);
        Tick(view, steps: 10);
        view.Fly("saddle_air_glide");
        Tick(view, steps: 10);
        Assert.Equal(ground.Distance, _host.Updates[^1].Profile!.Distance, 0.001);
        Assert.Single(_host.SetCalls);
        Assert.Single(_host.Said, s => s.Contains("doesn't follow the flight"));
    }

    /// <summary>A push comes when it is due, to whoever wants such, and never into the game's own view of somebody who aims.</summary>
    [Fact]
    public void PushesGoOnlyToWhoeverWantsThem()
    {
        var view = Flyer();
        _host.Wants = FlightFeel.Full;
        Tick(view, steps: 120);
        view.Fly("saddle_air_glide");
        Tick(view, steps: 5);
        var at = _host.Clock;
        view.Push(AirPush.Beats, 0.2);
        Tick(view, steps: 30);
        var (came, kick) = Assert.Single(_host.Kicks);
        Assert.Equal(Full.Beat, kick);
        Assert.InRange(came - at, 0.2 - 1e-6, 0.2 + 1.5 * Step);
        _host.Aiming = true;
        Tick(view, steps: 20);
        view.Push(AirPush.Lands, 0);
        Tick(view, steps: 5);
        _host.Aiming = false;
        Tick(view, steps: 60);
        Assert.Single(_host.Kicks);
        foreach (var wants in new[] { FlightFeel.Calm, FlightFeel.Off })
        {
            _host.Wants = wants;
            Tick(view, steps: 5);
            foreach (var push in Enum.GetValues<AirPush>()) view.Push(push, 0);
            Tick(view, steps: 5);
        }
        Assert.Single(_host.Kicks);
    }

    /// <summary>A crash is felt: hard at once and gone in less than half a second. The view shakes, it doesn't turn, and it asks a handful of times.</summary>
    [Fact]
    public void ACrashShakesTheViewAndLetsItRest()
    {
        var view = View();
        Tick(view, steps: 120);
        view.Fly("saddle_air_stoop");
        Tick(view, steps: 5);
        var from = _host.Updates.Count;
        // As the breast hits, not as the clip begins.
        view.Jolt(1, AirLooksTests.Pegasus.CrashHits);
        Tick(view, steps: 2);
        Assert.Equal(from, _host.Updates.Count);
        Tick(view, steps: 2);
        Assert.Equal(SaddleCamera.JoltsMost, _host.Updates[from].Shake!.AmplitudeMetres, 0.001);
        Tick(view, steps: 60);
        var shakes = _host.Updates.Skip(from).Select(u => u.Shake?.AmplitudeMetres ?? 0).ToArray();
        Assert.Equal(SaddleCamera.Jolts.Length, shakes.Length);
        Assert.Equal(0, shakes[^1]);
        Assert.Equal(shakes.OrderDescending(), shakes);
        Assert.All(_host.Updates.Skip(from), u => Assert.Equal(_host.Updates[from - 1].Profile, u.Profile));
        Assert.Single(_host.SetCalls);
        // A light one is lighter.
        _host.Clock += 5;
        Tick(view, steps: 5);
        from = _host.Updates.Count;
        view.Jolt(0.25, 0);
        Tick(view);
        Assert.InRange(_host.Updates[from].Shake!.AmplitudeMetres, SaddleCamera.JoltsLeast, 0.16);
    }

    /// <summary>A blow of their own is felt as it lands, a heavy one more, and none so much as a crash. Two foes with one blow are one jolt.</summary>
    [Fact]
    public void ABlowThatLandsIsFelt()
    {
        var view = View();
        Tick(view, steps: 120);
        double Feels(double heavy)
        {
            _host.Clock += 5;
            Tick(view, steps: 5);
            var from = _host.Updates.Count;
            view.Meets(heavy);
            view.Meets(heavy);
            Tick(view, steps: 60);
            var shakes = _host.Updates.Skip(from).Select(u => u.Shake?.AmplitudeMetres ?? 0).ToArray();
            Assert.Equal(SaddleCamera.Jolts.Length, shakes.Length);
            Assert.Equal(0, shakes[^1]);
            return shakes[0];
        }
        var (light, heavy) = (Feels(0), Feels(1));
        Assert.Equal((SaddleCamera.Landing / 4, SaddleCamera.Landing), (Math.Round(light, 4), Math.Round(heavy, 4)));
        Assert.True(heavy < SaddleCamera.JoltsLeast);
        // Not over a crash that still goes on: that one dies away as it would have.
        _host.Clock += 5;
        Tick(view, steps: 5);
        view.Jolt(1, 0);
        Tick(view);
        Assert.Equal(SaddleCamera.JoltsMost, _host.Updates[^1].Shake!.AmplitudeMetres, 4);
        view.Meets(1);
        Tick(view, steps: 3);
        Assert.Equal(SaddleCamera.JoltsMost * SaddleCamera.Jolts[1].Share, _host.Updates[^1].Shake!.AmplitudeMetres, 4);
        // Nor in place of one on its way: a pegasus shows its fall before its breast hits the ground.
        _host.Clock += 5;
        Tick(view, steps: 5);
        view.Jolt(1, 0.2);
        view.Meets(1);
        var before = _host.Updates.Count;
        Tick(view, steps: 60);
        Assert.Equal(SaddleCamera.JoltsMost, _host.Updates.Skip(before).Max(u => u.Shake?.AmplitudeMetres ?? 0), 4);
    }

    // ------------------------------------------------------------------------------------------------------------- aim

    [Fact]
    public void WhoAimsHasTheGamesOwnViewAndThenTheRidersAgain()
    {
        var view = View();
        Tick(view, steps: 10);
        _host.Aiming = true;
        Tick(view, steps: 60);
        var gives = Assert.Single(_host.Updates);                              // one question, not one a step
        Assert.Equal(TimeSpan.FromSeconds(SaddleCamera.AimTurn), gives.Duration);
        Assert.Equal(gives.Duration, gives.Blend!.Out);                        // all of it is the way back
        Assert.Single(_host.SetCalls);
        Assert.False(view.CameraActiveOrPending);

        _host.Aiming = false;
        Tick(view, steps: (int)(SaddleCamera.AimRests / Step) - 2);
        Assert.Single(_host.SetCalls);
        Tick(view, steps: 5);
        Assert.Equal(2, _host.SetCalls.Count);
        Assert.Equal(TimeSpan.FromSeconds(SaddleCamera.AimTurnBack), _host.SetCalls[1].Blend!.In);
        Assert.True(view.CameraActiveOrPending);
    }

    [Fact]
    public void BetweenTwoShotsTheViewStays()
    {
        var view = View();
        Tick(view, steps: 10);
        for (var shot = 0; shot < 4; shot++)
        {
            _host.Aiming = true;
            Tick(view, steps: 20);
            _host.Aiming = false;
            Tick(view, steps: 10);
        }
        Assert.Single(_host.Updates);
        Assert.Single(_host.SetCalls);
    }

    [Fact]
    public void AViewThatCannotBeGivenIsAskedForOncePerAim()
    {
        var view = View();
        Tick(view, steps: 10);
        _host.UpdateAnswers.Enqueue(Task.FromResult(No(CameraReason.RateLimit)));
        _host.Aiming = true;
        Tick(view, steps: 60);
        Assert.Single(_host.Updates);
        Assert.True(view.CameraActiveOrPending);
        view.Stop();
        Tick(view, steps: 2);
        Assert.Single(_host.EndCalls);
        Assert.True(view.Drained);
    }

    [Fact]
    public void GettingOffWhileAimingLeavesNoCameraBehind()
    {
        var view = View();
        Tick(view, steps: 10);
        _host.Aiming = true;
        var late = new TaskCompletionSource<CameraResult>();
        _host.UpdateAnswers.Enqueue(late.Task);
        Tick(view, steps: 2);
        view.Stop();
        Assert.Single(_host.EndCalls);
        late.SetResult(No(CameraReason.UnknownLease));
        Tick(view, steps: 120);
        Assert.Single(_host.SetCalls);
        Assert.True(view.Drained);
    }

    /// <summary>The seat didn't let go of them half-way down: they ride on, and with the rider's view.</summary>
    [Fact]
    public void WhoGetsBackIntoTheSaddleHasTheRidersViewAgain()
    {
        var view = View();
        Tick(view);
        view.Move("saddle_down_l");
        _host.EndAnswers.Enqueue(Task.FromResult(No(CameraReason.Busy)));      // their own view takes a moment longer
        view.GiveCameraBack();
        Tick(view, steps: 3);
        Assert.Single(_host.SetCalls);
        view.Move(null);
        Tick(view, steps: 60);
        Assert.Equal(2, _host.EndCalls.Count);
        Assert.Equal(2, _host.SetCalls.Count);
        Assert.NotEqual(0ul, view.Camera.Lease.Value);
        view.Stop();
        Tick(view, steps: 5);
        Assert.True(view.Drained);
        Assert.Equal(3, _host.EndCalls.Count);
        Assert.Equal(2, _host.SetCalls.Count);
    }

    [Fact]
    public void WhoGetsOffKeepsTheirOwnView()
    {
        var view = View();
        Tick(view);
        view.Move("saddle_down_l");
        view.GiveCameraBack();
        Tick(view, steps: 60);
        view.Stop();
        Tick(view, steps: 5);
        Assert.Single(_host.SetCalls);
        Assert.Single(_host.EndCalls);
        Assert.True(view.Drained);
    }

    /// <summary>A change of the legs ends a swing, and a turn of the horse only leans the rider: it waits, and comes at the beginning of a stride.</summary>
    [Fact]
    public void ATurnOfTheHorseWaitsForTheEndOfASwing()
    {
        var view = View();
        Tick(view, HorseGait.Canter, steps: 40);
        _host.Swinging = true;
        Tick(view, HorseGait.Canter, RiderAct.Left, steps: 50);
        Assert.Equal(RiderPose.Canter, view.Pose.Current);
        _host.Swinging = false;
        var waits = 50;
        for (; view.Pose.Current == RiderPose.Canter; waits++) Tick(view, HorseGait.Canter, RiderAct.Left);
        Assert.Equal(RiderPose.Canter + RiderPose.ToTheLeft, view.Pose.Current);
        var into = ((waits - 1) * Step / AimSeat.Strides[RiderPose.Canter] + 0.5) % 1 - 0.5;
        Assert.InRange(into * AimSeat.Strides[RiderPose.Canter], -1e-6, Step * 1.01);

        Tick(view, HorseGait.Canter, steps: 40);
        Assert.Equal(RiderPose.Canter, view.Pose.Current);                     // without a swing it comes and goes at once
        _host.Swinging = true;
        Tick(view, HorseGait.Gallop, RiderAct.Left);
        Assert.Equal(RiderPose.Gallop + RiderPose.ToTheLeft, view.Pose.Current);       // and another gait has other legs
        Tick(view, HorseGait.Gallop, RiderAct.Rear, steps: 20);
        Assert.Equal(RiderPose.Rear, view.Pose.Current);
    }

    /// <summary>A stroke only this animal has bends into a turn, and its rider with it, as far as there is a clip for that side.</summary>
    [Fact]
    public void AStrokeOfItsOwnGoesRoundABendWithItsRider()
    {
        using var lives = Leaper.Lives(rider: """{"clips": "leaper", "short": "6", "own": ["swim_fast", "swim_fast_left"]}""");
        foreach (var (name, _) in RiderPose.Others) _host.LivePoses.Add(name);
        var view = View(on: Mounts.Find(Leaper.Key));
        view.Through("saddle_swim_fast");
        Tick(view, HorseGait.Swimming, steps: 20);
        Assert.Equal("saddle_swim_fast", view.Pose.Current);
        Tick(view, HorseGait.Swimming, RiderAct.Left, steps: 20);
        Assert.Equal(("saddle_swim_fast_left", "leaper/saddle_swim_fast_left"), (view.Pose.Current, _host.Poses[^1].Name));
        Tick(view, HorseGait.Swimming, RiderAct.Right, steps: 20);
        Assert.Equal("saddle_swim_fast", view.Pose.Current);
        Assert.Single(_host.Poses, p => !p.Released);
    }

    /// <summary>If the graph has no room for what an animal's rider needs, they take the nearest of their own, and only without any of them the horse's: nobody stands on an animal.</summary>
    [Fact]
    public void NobodyRidesWithoutAPose()
    {
        foreach (var mount in Mounts.All.Where(mount => !mount.Rider.Shared))
            foreach (var its in (string[][])[[], [RiderPose.Sit], [RiderPose.Sit, RiderPose.Walk, RiderPose.Canter]])
            {
                _host.LivePoses.Clear();
                foreach (var (name, _) in RiderPose.Clips) _host.LivePoses.Add(name);
                foreach (var name in its) _host.LivePoses.Add(mount.Rider.Full(name));
                foreach (var gait in Enum.GetValues<HorseGait>())
                    foreach (var act in Enum.GetValues<RiderAct>())
                    {
                        var view = View(on: mount);
                        Tick(view, gait, act, steps: 20);
                        var shown = _host.Poses.Single(p => !p.Released).Name;
                        Assert.Contains(shown, _host.LivePoses);
                        Assert.Equal(its.Length > 0, shown.Contains('/'));
                        Assert.Equal(shown, _host.Shown[^1].Pose);
                        view.Stop();
                    }
                var up = View(on: mount, climb: "saddle_up_l2");
                Tick(up);
                Assert.Equal("saddle_up_l2", _host.Poses.Single(p => !p.Released).Name);
                up.Stop();
            }
        Assert.Empty(_host.Warnings);
    }

    /// <summary>On an animal whose rider has a clip for the turn on the spot: a swing goes on through it, whether the turn begins or ends meanwhile, and the weapon stays up.</summary>
    [Fact]
    public void ATurnOnTheSpotTakesNothingOutOfTheRidersHands()
    {
        using var lives = Leaper.Lives(rider: """{"clips": "leaper", "short": "6", "own": ["turn_left"]}""");
        foreach (var (name, _) in RiderPose.Others) _host.LivePoses.Add(name);
        const string turns = "saddle_turn_left";
        var view = View(on: Mounts.Find(Leaper.Key));
        Tick(view, steps: 20);
        view.Through(turns);
        Tick(view, steps: 20);
        Assert.Equal((turns, "leaper/saddle_turn_left"), (view.Pose.Current, _host.Poses[^1].Name));
        Assert.Equal(new AimShown("leaper/saddle_turn_left", null, null), _host.Shown[^1]);             // a blow finds them in the clip they are in
        _host.Aiming = true;
        Tick(view, steps: 20);
        Assert.Equal(new AimShown("leaper/saddle_turn_left", "leaper/saddle_turn_left", "saddle_aim_bow_0_0"), _host.Shown[^1]);
        view.Through(null);
        Tick(view, steps: 20);
        Assert.Equal(new AimShown("leaper/saddle", "leaper/saddle", "saddle_aim_bow_0_0"), _host.Shown[^1]);
        Assert.Subset(SaddleAim.Poses.ToHashSet(), _host.Shown.Select(s => s.Pose!).ToHashSet());       // and the graph knows them all
        view.Through(turns);
        Tick(view, steps: 20);
        _host.Aiming = false;

        _host.Swinging = true;
        view.Through(null);
        Tick(view, steps: 40);
        Assert.Equal(turns, view.Pose.Current);
        _host.Swinging = false;
        Tick(view, steps: 20);
        Assert.Equal(RiderPose.Sit, view.Pose.Current);
        _host.Swinging = true;
        view.Through(turns);
        Tick(view, steps: 40);
        Assert.Equal(RiderPose.Sit, view.Pose.Current);
        view.Through(null);
        Tick(view, HorseGait.Walk, steps: 20);
        Assert.Equal(RiderPose.Walk, view.Pose.Current);                       // and a gait has other legs
        Assert.Single(_host.Poses, p => !p.Released);
    }

    [Theory]
    [InlineData((byte)AimArms.Wand)]
    [InlineData((byte)AimArms.Shield)]
    [InlineData((byte)AimArms.Long)]
    public void AWeaponThatIsSwungIsToldWithTheWayTheyLook(byte arms)
    {
        var view = View();
        Tick(view, steps: 10);
        (_host.Aiming, _host.Aim) = (true, new(false, false, (AimArms)arms, 60, 0, 7, 100));
        Tick(view, steps: 10);
        Assert.Equal(new AimShown("saddle", null, null, "saddle_aim_turn_r60", (AimArms)arms), _host.Shown[^1]);
        _host.Aim = _host.Aim with { Wants = true, Aims = true };              // a swing, with the other key down
        Tick(view, steps: 60);
        _host.Aim = _host.Aim with { Aims = false };
        Tick(view, steps: 60);
        Assert.Equal(2, _host.Shown.Count);
        Assert.Empty(_host.Said);
    }

    [Fact]
    public void OnlyWhoIsSettledSits()
    {
        var view = View(climb: "saddle_up_l1");
        _host.Aiming = true;
        Tick(view, steps: 5);
        Assert.Empty(_host.Shown);
        view.Move(null);
        Tick(view, steps: 15);
        Assert.Equal(new AimShown("saddle", "saddle_aims", "saddle_aim_bow_0_0"), _host.Shown[^1]);
        view.Move("saddle_down_l");
        Tick(view, steps: 5);
        var told = _host.Shown.Count;
        view.Stop();
        Assert.Equal(default, _host.Shown[^1]);
        Assert.Equal(told, _host.Shown.Count);
        Assert.Single(_host.Said, l => l.Contains("they got off", StringComparison.Ordinal));
    }

    /// <summary>What a rider may and nobody else (<see cref="AirBlows"/>: blow after blow in the air) ends with the saddle, in the same step: whoever jumps off up there, and whose horse dies or leaves under them.
    /// Every end of a ride comes to Stop (SaddleCoordinator.Drop).</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void WhatOnlyARiderMayEndsWithTheSaddle(bool flies)
    {
        var view = View();
        if (flies) view.Fly("saddle");
        Tick(view, steps: 10);
        Assert.NotEqual(default, _host.Shown[^1]);
        view.Stop();
        Assert.Equal(default, _host.Shown[^1]);
    }

    /// <summary>On the way down the first step tells it already.</summary>
    [Fact]
    public void WhoGetsOffIsNoRiderFromTheFirstStepOn()
    {
        var view = View();
        Tick(view, steps: 10);
        view.Move("saddle_down_l");
        Tick(view, steps: 1);
        Assert.Equal(default, _host.Shown[^1]);
    }

    [Fact]
    public void AnAimThatGoesOnIsToldOnce()
    {
        var view = View();
        Tick(view, steps: 10);
        _host.Aiming = true;
        Tick(view, steps: 60);
        Assert.Equal([new("saddle", null, null), new("saddle", "saddle_aims", "saddle_aim_bow_0_0")], _host.Shown);
        _host.Aiming = false;
        Tick(view, steps: 60);
        Assert.Equal(new AimShown("saddle", null, null), _host.Shown[^1]);
        Assert.Equal(3, _host.Shown.Count);
        view.Stop();
        Assert.Equal(default, _host.Shown[^1]);
        Assert.Empty(_host.Said.Where(l => l.Contains("aim", StringComparison.Ordinal)));
    }

    /// <summary>Each mount passes its own body geometry to aiming and melee reach, including bareback mounts.</summary>
    [Fact]
    public void TheRiddenAnimalsOwnBodyGoesToAimingAndReach()
    {
        foreach (var mount in Mounts.All)
        {
            var chosen = Mounts.Of(mount.Coats[0].Key);
            var view = View(on: chosen);
            Tick(view);
            Assert.Equal(MountBody.Of(mount), _host.AimBody);
        }
        var croc = Mounts.Find("croc")!;
        Tick(View(on: Mounts.Of(croc.Coats[0].Key)));
        Assert.NotEqual(MountBody.Horse, _host.AimBody);
        Assert.Equal(croc.Times.Seat.Position.Y, _host.AimBody!.Value.SeatHeight, 3);
        Assert.True(_host.AimBody.Value.Nose > 2.3);

        var bare = new SaddlePresentation(new RideSnapshot(new RideSessionId(1, new EntityId(2048), 7, 100), Rider, SaddlePolicy.ModId, RideStatus.Active, RideReason.None), Flier, _host, bare: true);
        Tick(bare);
        Assert.Equal(MountBody.Of(Flier, bare: true), _host.AimBody);
        bare.Unsaddled(false);
        Tick(bare);
        Assert.Equal(MountBody.Horse, _host.AimBody);
    }
}
