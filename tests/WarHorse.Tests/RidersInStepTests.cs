// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json.Nodes;
using Xunit;

namespace WarHorse.Tests;

/// <summary>An animal whose gaits go on in step, its rider with it, and the quiet seat beside each clip they ride with. The graphs are followed as the game was measured to play them: a state begins at its first picture,
/// at once with the clip its numbers say; inside one the numbers glide, and it goes on by the mix of its clips' lengths.</summary>
public sealed partial class PoseAndCameraTests
{
    private const string Pacer = """
        {"format": 1, "key": "pacer", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "dapple", "model": "models/pacer"}], "parts": {"armour": false, "herds": false}, "gaits": {"canter": {"other_lead": false}, "gallop": {"other_lead": false}},
         "rider": {"clips": "pacer", "short": "6", "own": ["alert", "pounce" OWN], "aims": [AIMS]}, "made": {STEP}}
        """;
    private const string Step4 = "\"in_step\": {\"strides\": 4}";
    private static readonly string[] Quiet = [.. new[] { "", "_land", "_stop", "_pounce" }.Concat(new[] { "_walk", "_trot", "_canter", "_gallop" }.SelectMany(gait => new[] { gait, gait + "_left", gait + "_right" })).Select(name => AimSeat.Seats + name)];

    // With the clips that take it from standing into a trot and from one gait into the other, and a quiet seat beside each.
    private static readonly string[] Bridges = ["stand_to_trot", "walk_to_trot", "walk_to_trot_2", "walk_to_trot_3", "walk_to_trot_4", "trot_to_walk", "trot_to_walk_2", "trot_to_stand", "trot_to_stand_2"];
    private static IDisposable Crosses() => Mounts.With("pacer", TextOf([.. Quiet, .. Bridges.Select(name => $"{AimSeat.Seats}_{name}")], $"{Step4}, \"bridges\": {{{BridgeTests.Fore}}}", Bridges));

    private static string TextOf(IEnumerable<string> aims, string step = Step4, params string[] own) => Pacer.Replace("OWN", string.Concat(own.Select(name => $", \"{name}\""))).Replace("AIMS", string.Join(", ", aims.Select(name => $"\"{name}\""))).Replace("STEP", step);
    private static IDisposable Lives(IEnumerable<string>? aims = null) => Mounts.With("pacer", TextOf(aims ?? Quiet));

    /// <summary>What one body shows, how far it is through that clip, and where the number for its gait has glided to.</summary>
    private sealed class Clip(Mount mount, Func<string, double> seconds)
    {
        internal string State = "";
        internal double Share, Between;
        internal void Step(string state, double gait, double dt, bool goes)
        {
            var before = Between;
            if (state != State) (State, Share, Between) = (state, 0, gait);
            else
            {
                Between = gait + (Between - gait) * Math.Exp(-dt / Goes.Glides);
                Share = (Share + dt / (goes ? 4 * mount.Clips.StrideAt((before + Between) / 2) : seconds(state))) % 1;
            }
        }
    }

    /// <summary>The animal by its legs, its rider by all that decides what their body shows.</summary>
    private sealed class Pair
    {
        private readonly PoseAndCameraTests _test;
        private readonly HorseLegs _legs;
        internal readonly Mount Mount = Mounts.Find("pacer") ?? throw new InvalidOperationException(string.Join("; ", Mounts.Faults));
        internal readonly SaddlePresentation View;
        internal readonly Clip Animal, Rider;
        private PoseSays _says;
        internal readonly List<(double At, Legs Legs, string? Bridge, string Rider, double Off, double Apart)> Way = [];
        internal double Time;
        /// <summary>It comes up and down to its pace as it does under its rider, and knows what they want; otherwise it has it at once.</summary>
        internal bool Pushes;
        private double _pace;
        /// <summary>Until then something of the game's own has their body; and the back alone begins its gait again in the next step.</summary>
        internal double Thrown = -1;
        internal bool Anew;
        private object? _lease;

        internal Pair(PoseAndCameraTests test)
        {
            _test = test;
            foreach (var (name, _) in RiderPose.Others) test._host.LivePoses.Add(name);
            _legs = new(Mount);
            View = test.View(on: Mount);
            // A clip of a bridge shows a little of what it leads into. How long any other lasts makes no difference here.
            Animal = new(Mount, state => Mount.Clips.Bridges.FirstOrDefault(one => one.State == uint.Parse(state))?.Until + 0.3 ?? 2);
            Rider = new(Mount, state => Mount.Clips.Bridges.FirstOrDefault(one => RiderRoom.Of(_shown)?.Seat.Full.EndsWith("_" + one.Name, StringComparison.Ordinal) == true)?.Until + 0.3 ?? 2);
        }
        private string _shown = "";

        // The clip of a way over stays the one it was until it has faded, whatever comes after it, and shows alone. Another one with a number may take it at last: that has a gait before it.
        private (double At, string Full)? _over;
        internal int Left;
        private void Leaves()
        {
            if (_legs.Crossing) _over = (Time, _shown);
            if (_over is not { } over || Time - over.At > 0.4) return;
            var (state, seat) = RiderRoom.Of(over.Full)!.Value;
            var at = seat.At!.Value;
            Assert.Equal(seat.Clip, Assert.Single(Plays(RiderRoom.Pose(state).Blend!, _says with { Seat = (short)at.Seat })).Key);
            if (!_legs.Crossing) Left++;
        }

        // The graph goes over from one state to another, and never from one to itself: what lies in one with a number that jumps must never follow each other.
        private void Follows(string before)
        {
            if (before.Length == 0 || before == _shown || RiderClips.StateFor(before) != RiderClips.StateFor(_shown)) return;
            var (was, now) = (RiderRoom.Of(before)!.Value.Seat, RiderRoom.Of(_shown)!.Value.Seat);
            // From gait to gait, or a weapon up or down over the same clip.
            Assert.True(was.At?.State == Goes.State || was.At is { } at && now.At == at with { Seat = now.At!.Value.Seat }, $"{Time:0.000} s: {before} -> {_shown}, both in {RiderClips.StateFor(_shown)}");
        }

        internal void Go(double seconds, double pace, double bend = 0, JumpWatch.Moment air = JumpWatch.Moment.None, double stops = 0, double water = 0)
        {
            for (var end = Time + seconds - 1e-9; Time < end; Time += PoseAndCameraTests.Step)
            {
                _pace = Pushes ? Math.Clamp(pace, _pace - 7 * PoseAndCameraTests.Step, _pace + 6.5 * PoseAndCameraTests.Step) : pace;
                if (Pushes && _pace is > 0 and < 0.55) _pace = pace > 0 ? 1.1 : 0;
                var legs = _legs.Step(new LegsStep(PoseAndCameraTests.Step, _pace, 0, air, false, stops, bend, water, Wants: Pushes ? pace : null));
                air = JumpWatch.Moment.None;
                if (Anew) _legs.Again();
                if (Anew) Animal.State = "";
                Anew = false;
                var act = legs switch
                {
                    Legs.Land => RiderAct.Land, Legs.LandRunning => RiderAct.LandRunning, Legs.Stop => RiderAct.Brake, Legs.StopShort => RiderAct.BrakeShort,
                    _ when _legs.Looks != 0 => _legs.Looks < 0 ? RiderAct.Left : RiderAct.Right,
                    _ => RiderAct.None,
                };
                View.Through(_legs.Crossing ? Mount.Rider.Through(_legs.State) : null);
                View.Beats(_legs.Beat);
                _test.Tick(View, _legs.Gait, act);
                var shown = _test._host.Shown[^1];
                // While they hold a weapon their body is told by us, otherwise by the lease of their pose: both say the same.
                var before = _shown;
                _shown = shown.Seat ?? shown.Pose!;
                Follows(before);
                _says = RiderRoom.Says(_shown, _says);
                var (state, lease) = (RiderClips.StateFor(_shown), _test._host.Poses[^1]);
                if (RiderRoom.Of(_shown)!.Value.Seat.At is { } at) Assert.Equal((state, at.Gait is null ? 0 : _says.Gait, at.Seat), (RiderClips.StateFor(lease.Name), at.Gait is null ? 0 : lease.Told[Goes.Gait], lease.Told[Goes.Seat]));
                if (RiderRoom.Of(_shown) is { State.Asks: true }) Assert.Equal(_says.Whose, lease.Told[RiderRoom.Whose]);
                Leaves();
                Animal.Step(_legs.State.ToString(), _legs.Number!.Value, PoseAndCameraTests.Step, _legs.State == Goes.StateId);
                // A pose that is asked for once more begins anew, and so does one that comes back.
                var thrown = Time < Thrown;
                lease.Status = thrown ? Kiln.AnimationPlaybackStatus.Waiting : Kiln.AnimationPlaybackStatus.Playing;
                if (lease != _lease) Rider.State = "";
                _lease = lease;
                if (Rider.State != (thrown ? "thrown" : state)) _test._host.Sits = thrown ? null : Time;
                Rider.Step(thrown ? "thrown" : state, _says.Gait - Goes.From(Mount.Rider.Whose), PoseAndCameraTests.Step, !thrown && Mount.Rider.IsGait(RiderClips.BareOf(_shown)));
                Way.Add((Time, legs, _legs.Crossing ? Mount.Clips.Bridges.First(one => one.State == _legs.State).Name : null, _shown, Math.IEEERemainder((Animal.Share - Rider.Share) * 4, 1), Animal.Between - Rider.Between));
            }
        }
    }

    private static bool IsGait(Legs legs) => legs is Legs.Wade or Legs.Walk or Legs.Trot or Legs.Canter or Legs.Gallop;

    /// <summary>Whatever comes in whatever order: a gait, a turn, a stop, the bow up in the middle of a stride and down again. In every gait their hips are where its back is, and half way between two they are half way too.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnimalAndRiderStayInOneStrideWhateverTheyDo(bool crosses)
    {
        using var lives = crosses ? Crosses() : Lives();
        var (changes, quiet, aims, wades, left, over) = (0, 0, 0, 0, 0, new HashSet<string>());
        for (var seed = 0; seed < 40; seed++)
        {
            var chance = new Random(seed);
            var pair = new Pair(this) { Pushes = crosses };
            _host.Aiming = false;
            double[] paces = [0, 2.4, 5, 8, 12];
            var pace = 0.0;
            for (var i = 0; i < 40; i++)
            {
                if (chance.Next(3) == 0) _host.Aiming = !_host.Aiming;
                else pace = paces[chance.Next(paces.Length)];
                pair.Go(0.3 + chance.NextDouble(), pace, chance.Next(4) switch { 0 => -0.8, 1 => 0.8, _ => 0 }, water: chance.Next(5) == 0 ? 1.4 : 0);
            }
            foreach (var (one, before) in pair.Way.Skip(1).Zip(pair.Way))
            {
                if (one.Bridge is { } bridge)
                {
                    over.Add(one.Rider);
                    // They sit in the clip that belongs to it from its first step to its last.
                    Assert.EndsWith(bridge, one.Rider, StringComparison.Ordinal);
                }
                else if (!IsGait(one.Legs)) continue;
                else if (before.Bridge is null && IsGait(before.Legs))
                {
                    if (one.Legs != before.Legs) changes++;
                    if (one.Legs != before.Legs && Legs.Wade == before.Legs) wades++;
                    if (one.Rider.Contains("aims_", StringComparison.Ordinal) != before.Rider.Contains("aims_", StringComparison.Ordinal)) aims++;
                }
                if (one.Rider.Contains("aims_", StringComparison.Ordinal)) quiet++;
                Assert.True(Math.Abs(one.Off) < 1e-6 && (one.Bridge is not null || Math.Abs(one.Apart) < 1e-6),
                    $"seed {seed}, {one.At:0.000} s: {one.Off:0.000} of a stride and {one.Apart:0.0} apart, {before.Legs} -> {one.Legs}, {before.Rider} -> {one.Rider}");
            }
            left += pair.Left;
            pair.View.Stop();
        }
        Assert.InRange(left, crosses ? 1000 : 0, crosses ? int.MaxValue : 0);
        Assert.InRange(wades, 20, int.MaxValue);
        Assert.All(new[] { changes, quiet, aims }, times => Assert.InRange(times, 100, int.MaxValue));
        // Every one of them, with a weapon up and without.
        Assert.Equal(crosses ? 2 * Bridges.Length : 0, over.Count);
        Assert.Empty(_host.Warnings);
    }

    /// <summary>In the middle of a gallop: up it goes into the quiet seat, and down again into the riding clip. Nothing begins anew: it is one state all along, and a number glides.</summary>
    [Fact]
    public void AWeaponGoesUpAndDownInTheMiddleOfAGallop()
    {
        using var lives = Lives();
        var pair = new Pair(this);
        pair.Go(2, 12);
        Assert.Equal("pacer/saddle_gallop", pair.Way[^1].Rider);
        var (asked, share) = (_host.Poses.Count, pair.Rider.Share);
        _host.Aiming = true;
        pair.Go(Step, 12);
        Assert.Equal(("pacer/saddle_aims_gallop", "saddle_aim_bow_0_0"), (pair.Way[^1].Rider, _host.Shown[^1].Hold));
        Assert.Equal(Goes.Round, _host.Poses[^1].Told[Goes.Seat]);
        pair.Go(0.7, 12);
        _host.Aiming = false;
        pair.Go(Step, 12);
        Assert.Equal(("pacer/saddle_gallop", null, 0f), (pair.Way[^1].Rider, _host.Shown[^1].Hold, _host.Poses[^1].Told[Goes.Seat]));
        var gone = (0.7 + 2 * Step) / (4 * pair.Mount.Clips.StrideOf(Legs.Gallop)!.Value);
        Assert.Equal((share + gone) % 1, pair.Rider.Share, 2 * Step);
        pair.Go(3, 12);
        Assert.Equal((asked, 0.0), (_host.Poses.Count, Math.Round(pair.Way[^1].Off, 6)));
    }

    /// <summary>Round a turn and out of it, and from gait to gait, somebody who swings a weapon keeps their swing: no pose is asked for that would end it.</summary>
    [Fact]
    public void NothingOfThatEndsASwing()
    {
        using var lives = Lives();
        var pair = new Pair(this);
        pair.Go(1, 2.4);
        var asked = _host.Poses.Count;
        _host.Swinging = true;
        foreach (var (pace, bend) in new[] { (2.4, 0.8), (5, 0.8), (8, 0), (12, -0.8), (7, -0.8), (2.4, 0) }) pair.Go(1.5, pace, bend);
        Assert.Equal(asked, _host.Poses.Count);
        string[] sat = ["walk_right", "trot_right", "canter", "gallop_left", "canter_left"];
        Assert.Subset(pair.Way.Select(one => one.Rider).ToHashSet(), sat.Select(name => "pacer/saddle_" + name).ToHashSet());
        Assert.All(pair.Way, one => Assert.Equal(0, one.Off, 1e-6));
    }

    /// <summary>Something of the game's own has their body for a moment, a hard blow. As their pose comes back it begins at its first picture, wherever the back is in its stride; with the next stride it begins once
    /// more, and from then on they are in it again, whatever gait follows.</summary>
    [Theory]
    [InlineData(1.30, 12)]
    [InlineData(1.45, 12)]
    [InlineData(1.52, 8)]
    [InlineData(1.80, 5)]
    [InlineData(2.05, 2.4)]
    public void WhoIsThrownAboutComesBackIntoTheStride(double after, double pace)
    {
        using var lives = Lives();
        var pair = new Pair(this);
        pair.Go(after, pace);
        var stride = pair.Mount.Clips.StrideOf(pair.Way[^1].Legs)!.Value;
        var asked = _host.Poses.Count;
        pair.Thrown = pair.Time + 0.4;
        pair.Go(0.4, pace);
        var back = pair.Way.Count;
        pair.Go(2 * Step, pace);
        Assert.True(Math.Abs(pair.Way[back].Off) > 0.08, $"{pair.Way[back].Off:0.000}");
        // In the middle of a swing they wait: it would end.
        _host.Swinging = true;
        pair.Go(stride + 2 * Step, pace);
        Assert.Equal(asked, _host.Poses.Count);
        _host.Swinging = false;
        pair.Go(stride + 2 * Step, pace);
        Assert.Equal(((asked + 1, _host.Poses[^1].Name, (byte)1), true), ((_host.Poses.Count, _host.Poses[^2].Name, _host.Shown[^1].Again), _host.Poses[^2].Released));
        var there = pair.Way.Count;
        foreach (var next in new[] { pace, 5, 12, 8, 2.4 }) pair.Go(2, next, 0.8);
        // Half a step beside it at most, and nobody asks again.
        Assert.All(pair.Way.Skip(there - 1), one => Assert.InRange(Math.Abs(one.Off), 0, Step / 2 / stride + 1e-6));
        Assert.Equal(asked + 1, _host.Poses.Count);
    }

    /// <summary>The back begins its gait again, and nothing makes its rider do so: they begin in the same step.</summary>
    [Fact]
    public void TheyBeginAgainWithTheBack()
    {
        using var lives = Lives();
        var pair = new Pair(this);
        pair.Go(1.45, 12);
        var asked = _host.Poses.Count;
        pair.Anew = true;
        pair.Go(3, 12);
        Assert.Equal(asked + 1, _host.Poses.Count);
        Assert.All(pair.Way, one => Assert.Equal(0, one.Off, 1e-6));
    }

    /// <summary>Out of standing a gait begins at its first picture, and so does the quiet seat beside it, in the same step. Into the next gait it goes on in step.</summary>
    [Fact]
    public void OutOfStandingTheQuietSeatBeginsWithTheGait()
    {
        using var lives = Lives();
        var pair = new Pair(this);
        _host.Aiming = true;
        pair.Go(1, 0);
        Assert.Equal("pacer/saddle_aims", pair.Way[^1].Rider);
        var stood = pair.Way.Count;
        pair.Go(1, 2.4);
        pair.Go(1, 5);
        Assert.Equal(["pacer/saddle_aims_walk", "pacer/saddle_aims_trot"], pair.Way.Skip(stood).Select(one => one.Rider).Distinct());
        Assert.All(pair.Way.Skip(stood), one => Assert.Equal(0, one.Off, 1e-6));
        // It rises into the walk with the weapon up from the first moment on, not over a seat without one.
        Assert.Equal((0f, (float)Goes.Round), (_host.Poses[^1].Told[Goes.Gait] - Goes.From(pair.Mount.Rider.Whose) - 30, _host.Poses[^1].Told[Goes.Seat]));
        // The weapon is up all the while.
        Assert.All(_host.Shown.Skip(5), one => Assert.NotNull(one.Hold));
    }

    /// <summary>A move that plays once has a quiet seat beside it in the same state: the weapon goes up and down in the middle of it, and the move goes on.</summary>
    [Fact]
    public void InTheMiddleOfAMoveTheWeaponGoesUpAndDown()
    {
        using var lives = Lives();
        foreach (var (name, _) in RiderPose.Others) _host.LivePoses.Add(name);
        var view = View(on: Mounts.Find("pacer"));
        _host.Aiming = true;
        Tick(view, steps: 30);
        view.Through("saddle_pounce");
        Tick(view);
        Assert.Equal(new AimShown("pacer/saddle_pounce", "pacer/saddle_aims_pounce", "saddle_aim_bow_0_0"), _host.Shown[^1]);
        Tick(view, steps: 10);
        _host.Aiming = false;
        Tick(view, steps: 5);
        Assert.Equal(new AimShown("pacer/saddle_pounce", null, null), _host.Shown[^1]);
        view.Through(null);
        Tick(view, steps: 30);
        Assert.Equal(new AimShown("pacer/saddle", null, null), _host.Shown[^1]);
        view.Through("saddle_pounce");
        Tick(view, steps: 5);
        _host.Aiming = true;
        var asked = _host.Poses.Count;
        Tick(view, steps: 10);
        Assert.Equal(("pacer/saddle_pounce", "pacer/saddle_aims_pounce", true), (_host.Shown[^1].Pose, _host.Shown[^1].Seat, _host.Shown[^1].Hold is not null));
        // Only a number is another: no pose begins anew.
        Assert.Equal((asked, (float)Goes.Round), (_host.Poses.Count, _host.Poses[^1].Told[Goes.Seat]));
        // Without a quiet one the weapon is down, as it always was.
        view.Through("saddle_alert");
        Tick(view, steps: 30);
        Assert.Null(_host.Shown[^1].Hold);
        Assert.Subset(SaddleAim.Poses.ToHashSet(), _host.Shown.SelectMany(one => new[] { one.Pose!, one.Seat ?? one.Pose! }).ToHashSet());
        Assert.Contains("pacer/saddle_walk", SaddleAim.Seated);
    }

    internal static Dictionary<string, double> Plays(Kiln.PlayerAnimBlend blend, PoseSays says) =>
        Plays(blend, input => input switch { Goes.Gait => says.Gait, Goes.Seat => says.Seat, RiderRoom.Whose => says.Whose, _ => throw new InvalidOperationException(input) });

    /// <summary>What a blend shows once its numbers stand still, each clip with its share of it.</summary>
    internal static Dictionary<string, double> Plays(Kiln.PlayerAnimBlend blend, Func<string, double> number)
    {
        var keys = blend.Clips.Keys.Concat(blend.Nested.Keys).Select(key => (At: double.Parse(key, System.Globalization.CultureInfo.InvariantCulture), Key: key)).OrderBy(key => key.At).ToArray();
        var (at, first, round) = (number(blend.Input), keys[0].At, keys[^1].At - keys[0].At);
        at = blend.Circular == true ? first + ((at - first) % round + round) % round : Math.Clamp(at, first, first + round);
        var next = Array.FindIndex(keys, key => key.At >= at);
        Dictionary<string, double> all = [];
        void Put(string key, double share)
        {
            if (share <= 0) return;
            foreach (var (clip, of) in blend.Clips.TryGetValue(key, out var one) ? new() { [one] = 1 } : Plays(blend.Nested[key], number)) all[clip] = all.GetValueOrDefault(clip) + share * of;
        }
        var share = next == 0 ? 0 : (at - keys[next - 1].At) / (keys[next].At - keys[next - 1].At);
        Put(keys[next].Key, next == 0 ? 1 : share);
        if (next > 0) Put(keys[next - 1].Key, 1 - share);
        return all;
    }

    /// <summary>Every gait, round a turn and straight, with a weapon up and without: one state, a place for each, and there it plays as good as alone.</summary>
    [Fact]
    public void AllTheirGaitsLieInOneState()
    {
        foreach (var aims in new string[]?[] { null, [], ["saddle_aims_gallop"] })
        {
            using (Lives(aims))
            {
                var rider = Mounts.Find("pacer")!.Rider;
                string[] straight = [.. new[] { RiderPose.Walk, RiderPose.Trot, RiderPose.Canter, RiderPose.Gallop }.SelectMany(gait => new[] { gait, gait + "_left", gait + "_right" })];
                Assert.Equal(straight.Concat(straight.Select(rider.QuietOf).OfType<string>()).Order(), rider.Names.Where(rider.IsGait).Order());
                (RiderRoom.Shared State, RiderRoom.Seat Seat) At(string name) => RiderRoom.Of(rider.Full(name))!.Value;
                var goes = Assert.Single(rider.Names.Where(rider.IsGait).Select(name => At(name).State).Distinct());
                Assert.Equal((rider.FadeOf(RiderPose.Walk), true, false), (goes.BlendIn, goes.Mixed, goes.Asks));
                var pose = RiderRoom.Pose(goes);
                Assert.Equal((null, true, false), (pose.Clip, pose.Loop, pose.Timed));
                foreach (var seat in goes.Seats.Where(seat => seat.Whose == rider.Whose))
                {
                    var says = RiderRoom.Says(seat.Full, default);
                    Assert.Equal((6, 2), (says.Whose, says.Own));
                    var plays = Plays(pose.Blend!, input => input == Goes.Gait ? says.Gait : input == Goes.Seat ? says.Seat : throw new InvalidOperationException(input));
                    // The two circles touch only where neither stands.
                    Assert.Equal((seat.Clip, 1.0), (Assert.Single(plays).Key, Math.Round(plays.Values.Single(), 9)));
                }
                // Sitting still they have one of their own with the quiet seat beside it, and only if there is one.
                Assert.Equal(rider.QuietOf(RiderPose.Sit) is not null, At(RiderPose.Sit).Seat.At is not null);
                if (rider.QuietOf(RiderPose.Sit) is not { } quiet) continue;
                Assert.Same(At(RiderPose.Sit).State, At(quiet).State);
                var sits = RiderRoom.Pose(At(quiet).State).Blend!;
                Assert.Equal([At(RiderPose.Sit).Seat.Clip, At(quiet).Seat.Clip], new[] { 0.0, Goes.Round }.Select(at => Assert.Single(Plays(sits, new PoseSays((byte)rider.Whose, 0, (short)at, 1))).Key));
                // Any other goes over as fast as the clip beside it, for their hips are the same.
                foreach (var name in Quiet.Where(name => rider.At(name) is null)) Assert.InRange(At(name).State.BlendIn - At(rider.Rides(name)).State.BlendIn, -1e-9, 0.25);
            }
        }
    }

    /// <summary>In the animals' own graphs: all gaits of one that goes in step lie in one state, each just as in its own; and any other has no such state.</summary>
    [Fact]
    public void InTheGraphsAllGaitsLieInOneStateToo()
    {
        foreach (var mount in Mounts.All)
        {
            var file = Path.Combine(ModFolder(), "blocks", $"{mount.Key}.animations.json");
            var graphs = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file))!["animations"]!.AsObject().Select(one => one.Value!.AsObject()).ToArray() : [];
            foreach (var graph in graphs)
            {
                var states = graph["states"]!.AsObject();
                Assert.DoesNotContain(states, state => state.Key.EndsWith("_in_step", StringComparison.Ordinal));
                Assert.Equal((mount.Key, mount.Clips.GoInStep), (mount.Key, states.ContainsKey(Goes.State)));
                if (states[Goes.State] is not { } goes) continue;
                Assert.Equal((true, false, graph["walk"]!["blendIn"]!.GetValue<double>()), (goes["loop"]!.GetValue<bool>(), goes["sync"] is not null, goes["blendIn"]!.GetValue<double>()));
                var ring = goes["blend"]!;
                var low = mount.Leaps?.Running is { ByNumber: true };
                if (low)
                {
                    // One end is the gaits as they are, whatever pace it came down with, and the other the same gathered.
                    Assert.Equal(("lands", false, 2), (ring["input"]!.GetValue<string>(), ring["circular"]!.GetValue<bool>(), ring["clips"]!.AsObject().Count));
                    var gathered = ring["clips"]![$"{RunningLeap.Low}"]!["blend"]!;
                    ring = ring["clips"]!["100"]!["blend"]!;
                    Assert.Equal((Goes.Gait, false, Goes.Glides), (gathered["input"]!.GetValue<string>(), gathered["circular"]!.GetValue<bool>(), gathered["smoothing"]!.GetValue<double>()));
                    Assert.Equal(ring["clips"]!.AsObject().Select(one => one.Key), gathered["clips"]!.AsObject().Select(one => one.Key));
                    // Its landings see the same pace when it gathers itself again right away: no other clip while one is on its way out.
                    foreach (var (name, state) in states.Where(state => state.Key != Goes.State && state.Value!["blend"]?["input"]?.GetValue<string>() == "lands"
                        && !state.Value["blend"]!["clips"]!.AsObject().ContainsKey("-1")))      // the half hidden wild fox uses the same number for something else: two clips half each at 0, which no landing has
                    {
                        var clips = state!["blend"]!["clips"]!.AsObject().ToDictionary(one => double.Parse(one.Key, CultureInfo.InvariantCulture), one => one.Value!.ToJsonString());
                        var paces = clips.Keys.Where(pace => pace < 100).Order().ToArray();
                        double[] all = [.. paces, 100, RunningLeap.Low, .. paces.Select(pace => RunningLeap.Low + pace)];
                        Assert.Equal(all, clips.Keys.Order().ToArray());
                        Assert.All(paces, pace => Assert.Equal((name, clips[pace]), (name, clips[RunningLeap.Low + pace])));
                        Assert.Equal((clips[paces[^1]], clips[paces[0]]), (clips[100], clips[RunningLeap.Low]));
                    }
                }
                Assert.Equal((Goes.Gait, false, Goes.Glides), (ring["input"]!.GetValue<string>(), ring["circular"]!.GetValue<bool>(), ring["smoothing"]!.GetValue<double>()));
                foreach (var (gait, legs, engine) in new[] { (HorseGait.Walk, Legs.Walk, "walk"), (HorseGait.Trot, Legs.Trot, "trot"), (HorseGait.Canter, Legs.Canter, "run"), (HorseGait.Gallop, Legs.Gallop, "sprint") })
                {
                    var there = ring["clips"]![$"{WarHorse.Goes.At(legs)}"];
                    Assert.Equal((mount.Key, legs, mount.Gaits.Has(gait)), (mount.Key, legs, there is not null));
                    // The walk by itself has the steps to the side and backwards as well.
                    if (there is null || legs == Legs.Walk) continue;
                    var alone = states[engine] ?? graph[engine]!;
                    Assert.True(JsonNode.DeepEquals(alone["blend"] ?? alone["clip"], there is JsonObject item ? item["blend"] ?? item["clip"] : there), $"{mount.Key}: {legs}: {alone.ToJsonString()} and {there.ToJsonString()}");
                }
            }
        }
    }

    private static string ModFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks"))) return dir.FullName;
        throw new DirectoryNotFoundException("the mod's own folder");
    }

    [Theory]
    [InlineData("saddle_aims_hover", Step4, "saddle_aims_hover, and they have no clip")]
    [InlineData("saddle_walk", Step4, "saddle_walk, and they have no clip")]
    [InlineData("saddle_aims_walk", "", "gaits go on in step")]
    public void AQuietSeatThatBelongsToNothingIsRefused(string aims, string step, string says)
    {
        using var lives = Mounts.With("pacer", TextOf([aims], step));
        Assert.Null(Mounts.Find("pacer"));
        Assert.Contains(says, string.Join("; ", Mounts.Faults), StringComparison.Ordinal);
    }
}
