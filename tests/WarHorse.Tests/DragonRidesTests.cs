// SPDX-License-Identifier: MIT
// Around the ride on a wild dragon: how it begins and ends for a player, what their camera shows, and what stands on their screen. The ride itself is in DragonRideTests.
// With WARHORSE_RIDE_PAGES set to a file the pictures of the display are written there as JSON.
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class DragonRidesTests
{
    private static readonly EntityId Ann = new(7), Ben = new(8), Dragon = new(3);

    /// <summary>The game around the rides. The dragon and the ride on her are those of <see cref="FakeDragonRide"/>.</summary>
    private sealed class Game : IDragonRidesHost
    {
        internal readonly FakeDragonRide Steed;
        internal readonly List<string> Trace = [];
        internal readonly List<string> Said = [];
        internal StableReply? Why, NoCall;
        internal WorldPosition? At = FakeDragonRide.Middle;
        internal double? ReadyAfter = 0.2, ThereAfter = 3;
        internal bool Seats = true, Leaves, Breaks, EndsOnLetGo;
        internal int Stays, LetGos;
        internal double Clock, CalledAt = double.NaN;
        internal RideTaste Taste;
        private double _asked = double.NaN;

        internal Game(bool ground = false)
        {
            Steed = new(DragonRideRow.Air, 1, ground: ground);
            Rides = new(this);
            Steed.Instead = (word => Rides.Hear(Ann, word), Rides.Tick);
        }

        internal DragonRides Rides { get; }

        internal void Run(double seconds)
        {
            for (var end = Clock + seconds; Clock < end;)
            {
                Clock += 1 / 30.0;
                if (ReadyAfter is { } after && Clock - _asked >= after)
                {
                    _asked = double.NaN;
                    Rides.Hear(Ann, new(RideWord.Ready, Taste.Pack()));
                }
                // Until she is lent, only the clock runs.
                if (Rides.Ride is null) Rides.Tick(1 / 30.0);
                else Steed.Step();
            }
        }

        public StableReply? Refuses(EntityId player) => Why;
        public WorldPosition? PlaceOf(EntityId player) => At;
        /// <summary>Whether they get onto her from where they stand.</summary>
        internal Probe Found = Probe.Yes;
        public Probe Reaches(EntityId dragon, EntityId rider)
        {
            Assert.Equal((Dragon, Ann), (dragon, rider));
            return Found;
        }
        public StableReply Call(EntityId player)
        {
            CalledAt = Clock;
            Trace.Add("call");
            return NoCall ?? StableReply.Done("");
        }

        public bool Comes => !Leaves;
        public IDragonSteed? Lend(string why) => ThereAfter is { } after && Clock - CalledAt >= after ? Steed : null;
        public void Begins(EntityId rider, IDragonSteed steed, RideTaste taste)
        {
            Assert.Equal(Taste, taste);
            Trace.Add("begins");
        }

        public void Ended(EntityId rider, RideEnd how) => Trace.Add($"ended {how}");
        public void Put(EntityId player, WorldPosition at)
        {
            Assert.Equal(FakeDragonRide.Middle, at);
            Trace.Add("back");
        }

        public void Answer(EntityId player, StableReply line) => Said.Add(line.Key);
        public WildDifficulty Hard => WildDifficulty.Normal;
        public ulong Seed() => 11;

        public void Tell(EntityId rider, DragonRideView view)
        {
            if (view.Phase == DragonRidePhase.Boards && double.IsNaN(_asked)) _asked = Clock;
            if (view.Phase == DragonRidePhase.Over) Trace.Add("cleared");
            Steed.Tell(rider, view);
        }

        public bool Keeps(EntityId rider, in DragonHandover her) => Steed.Keeps(rider, her);
        public RideSnapshot? Board(EntityId dragon, EntityId rider) => Seats ? Steed.Board(dragon, rider) : null;
        public RideSnapshot Inspect(RideSessionId ride) => Steed.Inspect(ride);
        public void LetGo(RideSessionId ride)
        {
            if (Breaks) throw new NotSupportedException("a mistake of ours");
            LetGos++;
            Steed.LetGo(ride);
            if (EndsOnLetGo && Stays-- <= 0) Steed.Seat = RideStatus.Ended;
        }

        public PlayerInputSample Keys(EntityId rider) => Steed.Keys(rider);
        public double? Ground(WorldPosition place) => Steed.Ground(place);
        public void Shoot(EntityId rider, RideShot shot) => Steed.Shoot(rider, shot);
        public void Pose(EntityId rider, RidePose pose) { }
        public void Feels(EntityId rider, RideAnswer answer) { }
        public void Sounds(DragonCue cue) { }
        /// <summary>What the log says of somebody who pressed "Climb on" and doesn't get on.</summary>
        internal readonly List<string> InVain = [];
        public void Say(string line)
        {
            if (line.Contains("Climb on", StringComparison.Ordinal)) InVain.Add(line);
        }

        internal bool Near;
        public bool IsNear(EntityId dragon, EntityId rider) => Near;
    }

    [Fact]
    public void WhatARiderWantsComesWithTheFirstWordOfTheirGame()
    {
        foreach (var longer in new[] { false, true })
            foreach (var cinema in Enum.GetValues<CinemaShots>())
                foreach (var answered in new[] { false, true })
                    Assert.Equal(new RideTaste(longer, cinema, answered), RideTaste.Unpack(new RideTaste(longer, cinema, answered).Pack()));
        Assert.Equal(new RideTaste(false, CinemaShots.All), RideTaste.Unpack(0));
        Assert.Equal(CinemaShots.All, RideTaste.Unpack(-1).Cinema);
        Assert.Equal((CinemaShots.All, false), (new PlayerSettings().DragonCinemaShots, new PlayerSettings().MoreTimeForDragonKeys));
        Assert.Equal(WildDifficulty.Normal, new HorseSettings().Dragons.TamingADragon);
    }

    [Fact]
    public void ByCommandADragonComesAndThePlayerRidesHerToTheEnd()
    {
        var game = new Game { Taste = new(true, CinemaShots.Few) };
        var reply = game.Rides.Begin(Ann, DragonRideRow.Air);
        Assert.Equal((true, "dragon-ride/comes"), (reply.Ok, reply.Key));
        Assert.True(game.Rides.Carries(Ann) && !game.Rides.Carries(Ben));
        Assert.False(game.Rides.Begin(Ben, DragonRideRow.Air).Ok);
        // Nobody is asked for a dragon before the rider's game has answered.
        Assert.Empty(game.Trace);
        game.Run(1);
        Assert.Equal(["call"], game.Trace);
        game.Run(300);
        Assert.Equal(["call", "begins", "cleared", "ended Tamed"], game.Trace);
        Assert.Equal(["dragon-ride/tamed"], game.Said);
        Assert.Equal((1, true, false), (game.Steed.GivenBack, game.Steed.Fell, game.Rides.Carries(Ann)));
        // And again.
        Assert.True(game.Rides.Begin(Ben, DragonRideRow.Ground).Ok);
    }

    [Fact]
    public void TheMusicIsToldOfTheRidersRideAlone()
    {
        var game = new Game();
        List<(TuneStage? Stage, bool Breaks)> told = [];
        Assert.True(game.Rides.Begin(Ann, DragonRideRow.Air).Ok);
        for (var i = 0; i < 9000 && (i < 300 || game.Rides.Carries(Ann)); i++)
        {
            game.Run(1 / 60.0);
            Assert.Null(game.Rides.Tune(Ben));
            var now = game.Rides.Tune(Ann);
            var it = (now?.Stage, now?.Mood?.Is.HasFlag(TuneIs.Breaks) == true);
            if (told.Count == 0 || told[^1] != it) told.Add(it);
        }
        var ride = ((TuneStage?)TuneStage.Ride, false);
        Assert.Equal([(null, false), ride, (TuneStage.Ride, true), ride, (TuneStage.Ride, true), ride, (TuneStage.Tamed, false)], told.Take(7));
        Assert.Null(game.Rides.Tune(Ann));
    }

    [Theory]
    [InlineData("no mod", "dragon-ride/needs-mod", "cleared")]
    [InlineData("no dragon now", "admin/dragon-there", "call cleared")]
    [InlineData("she stays away", "dragon-ride/none-came", "call cleared")]
    [InlineData("she leaves", "dragon-ride/none-came", "call cleared")]
    [InlineData("they mount a horse", "horse/get-down-first", "call cleared")]
    [InlineData("they leave", null, "call")]
    [InlineData("no seat", "dragon-ride/no-seat", "call begins cleared ended NeverSat back")]
    public void WhenItComesToNothingThePlayerIsToldWhy(string what, string? told, string trace)
    {
        var game = new Game();
        if (what == "no mod") game.ReadyAfter = null;
        if (what == "no dragon now") game.NoCall = StableReply.No("admin/dragon-there");
        if (what == "she stays away") game.ThereAfter = null;
        if (what == "no seat") game.Seats = false;
        Assert.True(game.Rides.Begin(Ann, DragonRideRow.Air).Ok);
        game.Run(1);
        if (what == "she leaves") game.Leaves = true;
        if (what == "they mount a horse") game.Why = StableReply.No("horse/get-down-first");
        if (what == "they leave") game.At = null;
        game.Run(60);
        Assert.Equal((told ?? "", trace), (string.Join(' ', game.Said), string.Join(' ', game.Trace)));
        Assert.False(game.Rides.Carries(Ann));
        Assert.True(what != "no seat" || game.Steed is { GivenBack: 1, Fell: false });
    }

    [Theory]
    [InlineData("", "dragon-ride/tamed", "takes begins cleared ended Tamed", null)]
    [InlineData("no mod", "dragon-ride/needs-mod", "cleared", "their game didn't answer in 4 s")]
    [InlineData("she came to", "ride/not-now", "takes cleared", "it doesn't lie there any more, or they have gone away from it")]
    [InlineData("they mount a horse", "horse/get-down-first", "cleared", "they still sit on another animal")]
    [InlineData("they leave", "", "", "they are gone")]
    [InlineData("no seat", "dragon-ride/no-seat", "takes begins cleared ended NeverSat", null)]
    public void WhoeverClimbsOnGetsHerOnceTheirGameHasAnswered(string what, string told, string trace, string? logged)
    {
        var game = new Game(ground: true) { Seats = what != "no seat" };
        if (what == "no mod") game.ReadyAfter = null;
        Assert.True(game.Rides.Climb(Ann, Dragon, () =>
        {
            game.Trace.Add("takes");
            return what == "she came to" ? null : new DragonMount(game.Steed, FakeDragonRide.Middle, game.Steed.Stands!);
        }).Ok);
        Assert.False(game.Rides.Climb(Ben, Dragon, () => null).Ok);
        // The prompt pressed twice is no reason to tell them that somebody else has her.
        Assert.True(game.Rides.Climb(Ann, Dragon, () => null).Ok);
        Assert.Empty(game.Trace);
        if (what == "they mount a horse") game.Why = StableReply.No("horse/get-down-first");
        if (what == "they leave") game.At = null;
        game.Run(200);
        // Whoever didn't get to sit is still where they stood: nobody puts them anywhere.
        Assert.Equal((told, trace), (string.Join(' ', game.Said), string.Join(' ', game.Trace)));
        Assert.False(game.Rides.Carries(Ann));
        Assert.Equal(what is "" or "no seat" ? 1 : 0, game.Steed.GivenBack);
        // The log says why, once; the end of a ride that began has its own line.
        Assert.Equal(logged is null ? [] : [$"a ride on a dragon: player 7 pressed Climb on at 3 and nothing came of it, {logged}"], game.InVain);
    }

    /// <summary>Whether there is a way up is known before she is taken over: where there is none the hunt goes on, and they read where to go. Nobody is put on her back from afar.</summary>
    [Fact]
    public void WhereThereIsNoWayUpSheStaysWithTheHunt()
    {
        var game = new Game(ground: true) { Found = Probe.No };
        DragonMount? Takes()
        {
            game.Trace.Add("takes");
            return new DragonMount(game.Steed, FakeDragonRide.Middle, game.Steed.Stands!);
        }

        Assert.True(game.Rides.Climb(Ann, Dragon, Takes).Ok);
        game.Run(2);
        Assert.Equal(("dragon-hunt/closer", "cleared", false), (Assert.Single(game.Said), Assert.Single(game.Trace), game.Rides.Busy));
        // They read the same either way, but the log tells the two apart.
        Assert.EndsWith("they are too far from it, or not at its shoulders", Assert.Single(game.InVain));
        game.Near = true;
        game.Rides.Climb(Ann, Dragon, Takes);
        game.Run(2);
        Assert.Equal(2, game.InVain.Count);
        Assert.EndsWith("the way up from there isn't free, or there is no ground to stand on", game.InVain[1]);
        game.Trace.RemoveAt(1);
        // As long as they still walk nothing happens; then it goes on as ever.
        (game.Found, _) = (Probe.Later, game.Rides.Climb(Ann, Dragon, Takes));
        game.Run(1);
        Assert.True(game.Rides.Carries(Ann) && game.Rides.Ride is null);
        Assert.Single(game.Trace);
        game.Found = Probe.Yes;
        game.Run(1);
        Assert.Equal(["cleared", "takes", "begins"], game.Trace);
        Assert.NotNull(game.Rides.Ride);
    }

    /// <summary>Thrown off after a fight, the hunt may take her over again. It hears how far they came, once; and only then is she not given back here.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void WhoeverIsThrownOffMayGetASecondRide(int breaks, bool takes)
    {
        var game = new Game(ground: true);
        List<int> heard = [];
        Assert.True(game.Rides.Climb(Ann, Dragon, () => new DragonMount(game.Steed, FakeDragonRide.Middle, game.Steed.Stands!)
        {
            Thrown = reached =>
            {
                heard.Add(reached);
                return takes;
            },
        }).Ok);
        game.Run(1);
        while (game.Rides.Ride!.Game.Reached < breaks) game.Run(0.2);
        game.Steed.Reacts = null;
        game.Run(120);
        Assert.Equal([breaks], heard);
        Assert.Equal((takes ? 0 : 1, true, false), (game.Steed.GivenBack, game.Steed.Fell, game.Rides.Busy));
        Assert.Equal(["begins", "cleared", "ended Thrown"], game.Trace);
        Assert.Equal(["dragon-ride/thrown"], game.Said);
    }

    /// <summary>Whatever else ends a ride gives her back, and the hunt hears nothing of it.</summary>
    [Theory, InlineData("tamed"), InlineData("stopped"), InlineData("they leave")]
    public void NothingElseLeadsToASecondRide(string what)
    {
        var game = new Game(ground: true);
        game.Rides.Climb(Ann, Dragon, () => new DragonMount(game.Steed, FakeDragonRide.Middle, game.Steed.Stands!) { Breaks = 2, Thrown = _ => throw new NotSupportedException(what) });
        game.Run(20);
        // It began where the ride before it had got to.
        Assert.Equal(2, game.Rides.Ride!.Game.Reached);
        Assert.InRange(game.Rides.Ride.Game.Stamina, 0.02, DragonRideRow.Ground.Breaks[1]);
        if (what == "stopped") game.Rides.Stop();
        else if (what == "they leave") (game.Steed.Seat, game.Steed.Reason) = (RideStatus.Ended, RideReason.Disconnected);
        game.Run(120);
        Assert.Equal((1, false), (game.Steed.GivenBack, game.Rides.Busy));
        Assert.Equal(what == "tamed" ? "ended Tamed" : "ended Broken", game.Trace[^1]);
    }

    [Fact]
    public void WhoeverCantIsRefusedAtOnce()
    {
        var game = new Game { Why = StableReply.No("ride/not-now") };
        Assert.Equal("ride/not-now", game.Rides.Begin(Ann, DragonRideRow.Air).Key);
        (game.Why, game.At) = (null, null);
        Assert.Equal("horse/not-ready", game.Rides.Begin(Ann, DragonRideRow.Air).Key);
        Assert.Null(game.Rides.Stop());
        Assert.False(game.Rides.Carries(Ann));
        Assert.Empty(game.Trace);
    }

    [Theory]
    [InlineData(0.05, "cleared")]
    [InlineData(1, "call cleared")]
    [InlineData(3.3, "call begins cleared ended NeverSat back")]
    [InlineData(20, "call begins cleared ended Broken")]
    public void AnAdminEndsItAtAnyTime(double after, string trace)
    {
        var game = new Game();
        game.Rides.Begin(Ann, DragonRideRow.Air);
        game.Run(after);
        Assert.Equal("dragon-ride/stopped", game.Rides.Stop()?.Key);
        Assert.Equal(trace, string.Join(' ', game.Trace));
        Assert.False(game.Rides.Carries(Ann));
        // Whoever sat on her falls with the glider at hand.
        Assert.Equal(after > 10, game.Steed.Fell);
        game.Run(5);
        Assert.Equal(trace, string.Join(' ', game.Trace));
    }

    /// <summary>Whoever still counted as sitting there could never get on a horse again.</summary>
    [Fact]
    public void ARideThatBreaksOffLeavesNobodyInTheSaddle()
    {
        var game = new Game();
        game.Rides.Begin(Ann, DragonRideRow.Air);
        game.Run(20);
        game.Breaks = true;
        Assert.Throws<NotSupportedException>(() => game.Rides.Stop());
        Assert.Equal((false, false), (game.Rides.Carries(Ann), game.Rides.Busy));
        Assert.Equal("call begins cleared ended None", string.Join(' ', game.Trace));
        Assert.Null(game.Rides.Stop());
    }

    /// <summary>When a ground climb breaks off and the game didn't move the player, a second LetGo ends the seat — and keeps trying until Kiln says it is over.</summary>
    [Fact]
    public void ADragonSeatThatStaysActiveIsLetGoUntilItEnds()
    {
        var game = new Game(ground: true) { EndsOnLetGo = true, Stays = 2 };
        Assert.True(game.Rides.Climb(Ann, Dragon, () => new DragonMount(game.Steed, FakeDragonRide.Middle, game.Steed.Stands!)).Ok);
        game.Run(3);
        Assert.Equal(RideStatus.Active, game.Steed.Seat);
        Assert.Equal("dragon-ride/stopped", game.Rides.Stop()?.Key);
        Assert.Equal((1, RideStatus.Active), (game.LetGos, game.Steed.Seat));
        game.Run(5);
        Assert.Equal((3, RideStatus.Ended), (game.LetGos, game.Steed.Seat));
    }

    /// <summary>Remounting the same dragon can get the exact same seat back from Kiln, and a tamed handover keeps the seat: neither may be ended by a delayed retry.</summary>
    [Fact]
    public void RemountingOrKeepingADragonKeepsItsSeatOutOfRetries()
    {
        var remount = new Game(ground: true) { EndsOnLetGo = true, Stays = 1 };
        Assert.True(remount.Rides.Climb(Ann, Dragon, () => new DragonMount(remount.Steed, FakeDragonRide.Middle, remount.Steed.Stands!)).Ok);
        remount.Run(3);
        Assert.Equal("dragon-ride/stopped", remount.Rides.Stop()?.Key);
        Assert.Equal((1, RideStatus.Active), (remount.LetGos, remount.Steed.Seat));
        Assert.True(remount.Rides.Climb(Ann, Dragon, () => new DragonMount(remount.Steed, FakeDragonRide.Middle, remount.Steed.Stands!)).Ok);
        remount.Run(4);
        Assert.Equal((1, true, RideStatus.Active), (remount.LetGos, remount.Rides.Carries(Ann), remount.Steed.Seat));

        var kept = new Game { EndsOnLetGo = true };
        kept.Steed.Keeper = _ => true;
        Assert.True(kept.Rides.Begin(Ann, DragonRideRow.Air).Ok);
        kept.Run(300);
        Assert.Equal((0, RideStatus.Active, false), (kept.LetGos, kept.Steed.Seat, kept.Rides.Carries(Ann)));
        kept.Run(4);
        Assert.Equal((0, RideStatus.Active), (kept.LetGos, kept.Steed.Seat));
    }

    [Fact]
    public void HerVoiceIsTakenOutOfWhatTheWildOnesPlayAtAPlace()
    {
        Assert.Equal(DragonKinds.Roar, LentDragon.VoiceOf(DragonMoment.Roars));
        Assert.Equal(DragonKinds.Beat, LentDragon.VoiceOf(DragonMoment.Beats));
        Assert.Equal(4, Enum.GetValues<DragonMoment>().Count(m => LentDragon.VoiceOf(m) is not null));
    }

    [Fact]
    public void EveryPoseOfARiderIsOneThatTheModHas()
    {
        Assert.All(Enum.GetValues<RidePose>(), pose => Assert.Contains(DragonPoses.Of(pose), DragonPoses.All));
        Assert.All(DragonPoses.States, c => Assert.Equal(c.State, RiderStates.NameOf(c.Name)));
        Assert.All(Enum.GetValues<RidePose>(), pose => Assert.True(DragonPoses.Of(pose) != DragonPoses.Sits || pose == RidePose.Sits, $"{pose}"));
        // What answers a key has a second state for when it comes again, with the same clip; nothing else has.
        Assert.All(Enum.GetValues<RidePose>(), pose => Assert.Equal(OwnSeat.Lasts(pose) > 0, DragonPoses.Of(pose, true) != DragonPoses.Of(pose)));
        Assert.All(DragonPoses.Clips, c => Assert.All(DragonPoses.States.Where(s => s.Name == c.Name + DragonPoses.Again), s => Assert.Equal(c.Clip, s.Clip)));
        // Every one of them is in the recipe, under its GUID, and nothing else.
        var recipe = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json"))).RootElement;
        // Two files: whoever finishes her is in one of their own.
        var steps = recipe.GetProperty("steps").EnumerateArray().Where(s => s.TryGetProperty("skeleton", out var k) && k.GetString() is "@dragon_rider_skeleton" or "@dragon_finish_skeleton").ToArray();
        Assert.Equal(2, steps.Length);
        Assert.Equal(DragonPoses.Clips.Select(c => (c.Name, c.Clip)).Order(), steps.SelectMany(step => step.GetProperty("clips").EnumerateObject())
            .Select(c => (c.Name.Replace("dragonrider.", DragonPoses.Prefix, StringComparison.Ordinal), c.Value.GetProperty("guid").GetString()!)).Order());
    }
}

public sealed class DragonRideCameraTests
{
    private static readonly EntityId Rider = new(7), Dragon = new(3);

    /// <summary>A camera that answers when it is told to. Nothing else of the host is used by a ride's camera.</summary>
    internal sealed class Host : ISaddlePresentationHost
    {
        /// <summary>For whoever shows a pose too: this game has none.</summary>
        internal bool Poseless;
        /// <summary>Or it has all of them: those that were asked for.</summary>
        internal List<string>? Posed;
        private sealed class Pose : IPoseHandle
        {
            public AnimationPlaybackStatus Status => AnimationPlaybackStatus.Playing;
        }
        internal double Clock = 100;
        internal bool Remote = true, Slow, Throws;
        /// <summary>A refusal that may be none: only the answer was lost.</summary>
        internal bool Lost;
        internal CameraReason Refuses;
        internal FlightFeel Wants = FlightFeel.Full;
        internal readonly List<(double At, string What, CameraOverride? View)> Asked = [];
        internal readonly List<AirKick> Kicks = [];
        internal readonly List<string> Lines = [];
        private readonly Queue<TaskCompletionSource<CameraResult>> _waits = new();

        private Task<CameraResult> Answers(string what, CameraOverride? view, CameraLease lease)
        {
            Asked.Add((Clock, what, view));
            if (Throws) throw new InvalidOperationException("no camera here");
            var result = Refuses == CameraReason.None ? new CameraResult(true, null, CameraReason.None, lease, 1, CameraCommitScope.ClientFrame)
                : new CameraResult(false, "no", Refuses, Lost ? lease : default, 0, CameraCommitScope.None, Lost);
            if (!Slow) return Task.FromResult(result);
            var wait = new TaskCompletionSource<CameraResult>(result);
            _waits.Enqueue(wait);
            return wait.Task;
        }

        internal void Answer()
        {
            var wait = _waits.Dequeue();
            wait.SetResult((CameraResult)wait.Task.AsyncState!);
        }

        public bool CanAcquireRemoteCamera(EntityId rider) => Remote;
        public bool CanManageCamera() => true;
        public CameraProfile OutOfRock(CameraProfile view) => view with { Collision = CameraCollisionPolicy.Closer };
        public Task<CameraResult> SetCamera(EntityId rider, CameraOverride view) => Answers("set", view, new(5, CameraEndpoint.Remote, rider, 1));
        public Task<CameraResult> UpdateCamera(CameraLease lease, CameraOverride view) => Answers("update", view, lease);
        public Task<CameraResult> EndCamera(CameraLease lease) => Answers("end", null, lease);
        public FlightFeel FlightFeelOf(EntityId rider) => Wants;
        public List<AirCamera?> Went { get; } = [];
        public CameraProfile Follows(CameraProfile air, AirCamera? view)
        {
            Went.Add(view);
            return air;
        }

        public void PushCamera(CameraLease lease, in AirKick kick) => Kicks.Add(kick);
        public double NowSeconds() => Clock;
        public void Info(string message) => Lines.Add(message);
        public void Warn(string message) => Lines.Add(message);

        public EntityTransform? BodyTransform(EntityId body) => throw new NotSupportedException();
        public bool IsPoseLive(string name) => Posed is not null || (Poseless ? false : throw new NotSupportedException());
        public (IPoseHandle? Lease, string? Reason) RequestPose(EntityId rider, string name, double startsIn)
        {
            if (Posed is null) return Poseless ? (null, "no poses here") : throw new NotSupportedException();
            Posed.Add(name);
            return (new Pose(), null);
        }
        public void SetPoseInput(IPoseHandle lease, string input, float value) => Assert.NotNull(Posed);
        public void ReleasePose(IPoseHandle lease) => Assert.NotNull(Posed);
        public AimNow AimOf(EntityId rider, EntityId horse, in MountBody body) => throw new NotSupportedException();
        public bool HasRoom(EntityId rider) => throw new NotSupportedException();
        public bool Swings(EntityId rider) => Posed is null ? throw new NotSupportedException() : false;
        public double? SitsSince(EntityId rider) => Posed is null ? throw new NotSupportedException() : null;
        public void Shows(EntityId rider, in AimShown shown) => Assert.NotNull(Posed);
    }

    private readonly Host _host = new();

    private DragonRideCamera Camera(CinemaShots wanted = CinemaShots.All) => new(_host, Rider, Dragon, wanted);

    private void Run(DragonRideCamera camera, double seconds)
    {
        for (var end = _host.Clock + seconds; _host.Clock < end;)
        {
            _host.Clock += 0.05;
            camera.Tick();
        }
    }

    private static readonly RideShot[] Shots = [RideShot.Follows, RideShot.Opening, RideShot.Break, RideShot.End, RideShot.Climbs];

    /// <summary>She is tamed: the view behind her becomes the one her rider turns, over the same lease, for Kiln gives a mod only one.</summary>
    [Fact]
    public void TheViewOfATamedOneGoesOnOverTheSameLease()
    {
        var camera = Camera();
        camera.Shoot(RideShot.Follows);
        Run(camera, 2);
        Assert.Equal(CameraRotationMode.FollowHeading, _host.Asked[^1].View!.Profile!.RotationMode);
        camera.Shoot(RideShot.Steers);
        Run(camera, 2);
        Assert.Equal(["set", "update"], _host.Asked.Select(a => a.What));
        var (behind, steers) = (_host.Asked[0].View!, _host.Asked[1].View!);
        Assert.Equal((CameraRotationMode.FreeOrbit, behind.Profile!.Distance, behind.Lens), (steers.Profile!.RotationMode, steers.Profile.Distance, steers.Lens));
        Assert.True(steers.Blend!.In.TotalSeconds > 1 && _host.Went.Count == 2);
        camera.Stop();
        Assert.True(camera.Drained || _host.Asked[^1].What == "end");
    }

    /// <summary>She becomes smaller while they look at her: the same picture of her, over the same lease and once.</summary>
    [Fact]
    public void TheViewGoesWithHerSize()
    {
        var camera = Camera();
        camera.Shoot(RideShot.Steers);
        Run(camera, 2);
        camera.Size = 0.6f;
        Run(camera, 5);
        Assert.Equal(["set", "update"], _host.Asked.Select(a => a.What));
        var (made, small) = (_host.Asked[0].View!.Profile!, _host.Asked[1].View!.Profile!);
        Assert.Equal(made.Distance * 0.6f, small.Distance, 0.01f);
        Assert.True((made.OffsetLocal * 0.6f - small.OffsetLocal).Length() < 0.01f && MathF.Abs(made.OffsetWorldY * 0.6f - small.OffsetWorldY) < 0.01f, $"{small.OffsetLocal} {small.OffsetWorldY}");
        Assert.Equal(_host.Asked[0].View!.Lens, _host.Asked[1].View!.Lens);
        // And one that is small from the start is asked for so at once.
        _host.Asked.Clear();
        var later = new DragonRideCamera(_host, Rider, Dragon, CinemaShots.All) { Size = 0.6f };
        later.Shoot(RideShot.Steers);
        Run(later, 5);
        Assert.Equal(small.Distance, Assert.Single(_host.Asked).View!.Profile!.Distance, 0.01f);
    }

    /// <summary>Where a camera of this view is, seen from her feet while she flies level.</summary>
    private static (Vector3 At, Vector3 Looks) Stands(in RideView view)
    {
        var profile = DragonShots.Profile(view, Dragon, Rider);
        var looks = Vector3.Transform(Vector3.UnitZ, profile.Rotation ?? Quaternion.Identity);
        return (profile.OffsetLocal + Vector3.UnitY * profile.OffsetWorldY - looks * profile.Distance, looks);
    }

    [Fact]
    public void TheKeysComeWithTheCameraBehindHerAndAboveHerWings()
    {
        var (at, looks) = Stands(DragonShots.Follows);
        Assert.InRange(at.X, -0.01f, 0.01f);
        Assert.True(at.Z < -12 * DragonNumbers.MadeAt && at.Y > DragonMeasures.Seat.Y + 1.5f && looks.Z > 0.9f && looks.Y < 0, $"{at} {looks}");
        // Both wings are in the picture, 21:9 or 16:9: more than half of each at the distance of her shoulders.
        var half = MathF.Tan(DragonShots.Follows.Opens / 2 * MathF.PI / 180) * 16 / 9 * -at.Z;
        Assert.True(half > 14 * DragonNumbers.MadeAt, $"{half:0} m to each side");
    }

    [Fact]
    public void EachShotShowsWhatItIsFor()
    {
        // The hands take hold: from the front left, near, and the rider is in the middle.
        var (at, looks) = Stands(DragonShots.Of(RideShot.Opening, CinemaShots.All)[0]);
        Assert.True(at.X < -1 && at.Z > DragonMeasures.Seat.Z && looks.Z < 0 && (at - DragonMeasures.Seat).Length() < 6, $"{at} {looks}");
        // Against the sky: from under her, upwards.
        (at, looks) = Stands(DragonShots.Of(RideShot.Break, CinemaShots.All)[0]);
        Assert.True(at.Y < -5 * DragonNumbers.MadeAt && looks.Y > 0.2f, $"{at} {looks}");
        // The ground far below: from over the rider, down past their face.
        (at, looks) = Stands(DragonShots.Of(RideShot.Break, CinemaShots.All)[1]);
        Assert.True(at.Y > DragonMeasures.Seat.Y + 2 && at.Z > DragonMeasures.Seat.Z && looks.Y < -0.5f, $"{at} {looks}");
        // Her head and theirs: she looks back over her left shoulder, so from her right, behind the rider.
        (at, looks) = Stands(DragonShots.Of(RideShot.End, CinemaShots.All)[1]);
        Assert.True(at.X > 1.5f && at.Z < DragonMeasures.Seat.Z && looks.X < 0 && looks.Z > 0, $"{at} {looks}");
        // None stands in her: her neck is 1.6 m wide, and her body not more than 3.
        foreach (var view in Shots.SelectMany(s => DragonShots.Of(s, CinemaShots.All)))
        {
            var place = Stands(view).At;
            Assert.True(MathF.Abs(place.X) > 1.5f || place.Y > DragonMeasures.Seat.Y + 1.5f || place.Y < -1, $"{view}: {place}");
        }
    }

    [Theory]
    [InlineData("Opening", DragonRideNumbers.Opens)]
    [InlineData("Break", DragonRideNumbers.RiseLasts)]
    [InlineData("End", DragonRideNumbers.RiseLasts + DragonRideNumbers.Ends)]
    [InlineData("Climbs", 4.5 + 0.9 + 3.4)]          // once they sit: she wakes, crouches, tears herself up
    public void AShotIsBackBehindHerBeforeTheNextKey(string name, double lasts)
    {
        var climb = DragonClimb.Beside;
        var views = DragonShots.Of(Enum.Parse<RideShot>(name), CinemaShots.All, climb);
        if (name == "Climbs") lasts += climb.Sits;
        Assert.True(views[^1].Shows(DragonShots.Follows));
        for (var i = 1; i < views.Count; i++) Assert.True(views[i].At >= views[i - 1].At + 0.4, $"{name} {i}");
        // The sign before a figure takes 0.7 s more, and the prompt comes after it.
        Assert.True(views[^1].At + views[^1].Blend <= lasts + DragonRideNumbers.Sign + 0.05, $"{views[^1].At + views[^1].Blend} > {lasts}");
        Assert.All(views, v => Assert.InRange(v.Opens, 35, 75));
    }

    /// <summary>From the first step until she is about to leap the rider is in the picture, on whichever side they climb: on their way up, in the seat as she lies, and as she comes up to her feet. The
    /// camera stays on that side of her, off the ground, and out of the wing she has spread out.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoeverClimbsOnIsInThePictureAllTheTime(bool left)
    {
        var side = left ? MountSide.Left : MountSide.Right;
        var climb = DragonClimb.Beside with { Side = side };
        var views = DragonShots.Of(RideShot.Climbs, CinemaShots.All, climb);
        Assert.Equal(3, views.Count);
        var (near, lifts) = (views[0], views[1]);
        // Slowly out of their own view, and near them by the time they take hold.
        Assert.InRange(near.Blend, 0.9, 1.3);
        Assert.Equal(climb.Sits, lifts.At);
        var stand = ClimbsOnWay.Stand(side);
        Vector3 foot = new(stand.X, 0, stand.Y), head = foot + Vector3.UnitY * 1.85f, seat = new(ClimbsOnWay.Under.X, 1.6f, ClimbsOnWay.Under.Y);
        foreach (var at in (Vector3[])[foot, head, seat, seat + Vector3.UnitY * 0.95f]) Assert.True(Shows(near, at), $"{at} isn't in the first picture");
        for (var up = 0f; up <= 1; up += 0.1f)
        {
            var hips = Vector3.Lerp(seat, DragonMeasures.Seat, up);
            Assert.True(Shows(lifts, hips + Vector3.UnitY * 0.95f) && Shows(lifts, hips - Vector3.UnitY * 0.5f), $"{hips} isn't in the second picture");
        }
        Assert.True(Shows(DragonShots.Follows, DragonMeasures.Seat + Vector3.UnitY * 0.95f));
        foreach (var view in views)
        {
            var place = Stands(view).At;
            Assert.True(place.Y > 1.8f && (view.Shows(DragonShots.Follows) || MathF.Sign(place.X) == (left ? -1 : 1)), $"{view}: {place}");
        }
    }

    /// <summary>Whether that place, seen from her feet, is in the picture, a tenth off its edges.</summary>
    private static bool Shows(in RideView view, Vector3 place)
    {
        var profile = DragonShots.Profile(view, Dragon, Rider);
        var off = Vector3.Transform(place - Stands(view).At, Quaternion.Inverse(profile.Rotation ?? Quaternion.Identity));
        var most = 0.9f * MathF.Tan(view.Opens / 2 * MathF.PI / 180) * off.Z;
        return off.Z > 0.5f && MathF.Abs(off.Y) < most && MathF.Abs(off.X) < most * 16 / 9;
    }

    /// <summary>Whoever wants no film, and whoever gets onto their own, looks about as they like until they sit.</summary>
    [Fact]
    public void WithoutAFilmTheirOwnViewStaysUntilTheySit()
    {
        var climb = DragonClimb.Beside;
        Assert.Equal(DragonShots.Follows with { At = climb.Sits }, Assert.Single(DragonShots.Of(RideShot.Climbs, CinemaShots.None, climb)));
        _host.Poseless = true;
        var views = new OwnViews(_host);
        views.Begins(Rider, Dragon, 1, climb);
        for (var at = 0.0; at < climb.Sits - 0.1; at += 0.05)
        {
            _host.Clock += 0.05;
            views.Tick(0.05);
        }
        Assert.Empty(_host.Asked);
        for (var at = 0.0; at < 0.5; at += 0.05)
        {
            _host.Clock += 0.05;
            views.Tick(0.05);
        }
        Assert.Equal("set", Assert.Single(_host.Asked).What);
    }

    [Fact]
    public void WhoeverWantsNoFilmSeesTheRideFromBehind()
    {
        Assert.All(Shots, shot => Assert.Equal(DragonShots.Follows, Assert.Single(DragonShots.Of(shot, CinemaShots.None))));
        Assert.Single(DragonShots.Of(RideShot.Break, CinemaShots.Few));
        Assert.Equal(DragonShots.Of(RideShot.End, CinemaShots.All), DragonShots.Of(RideShot.End, CinemaShots.Few));
    }

    [Fact]
    public void OneLeaseGoesThroughAllShots()
    {
        var camera = Camera();
        camera.Shoot(RideShot.Opening);
        Run(camera, 6);
        Assert.Equal(["set", "update", "update"], _host.Asked.Select(a => a.What));
        Assert.Equal([0, 1.4, 3.8], _host.Asked.Select(a => Math.Round(a.At - 100, 1)));
        Assert.All(_host.Asked, a => Assert.Equal((CameraInputPolicy.VisualOnly, CameraCollisionPolicy.Closer, Dragon), (a.View!.InputPolicy, a.View.Profile!.Collision, a.View.Profile.Follow)));
        Assert.Equal(TimeSpan.FromSeconds(2), _host.Asked[^1].View!.Blend!.In);
        // Only the view behind her goes along with her speed.
        Assert.Equal([DragonShots.Air], _host.Went);
        // The same view again is no request.
        camera.Shoot(RideShot.Follows);
        Run(camera, 30);
        Assert.Equal(3, _host.Asked.Count);
        // A lease ends by itself after two minutes, so it is asked for again in time.
        Run(camera, 40);
        Assert.Equal((4, "update", TimeSpan.Zero), (_host.Asked.Count, _host.Asked[^1].What, _host.Asked[^1].View!.Blend!.In));
        camera.Stop();
        Run(camera, 0.2);
        Assert.Equal(("end", true, false), (_host.Asked[^1].What, camera.Drained, camera.ActiveOrPending));
        camera.Shoot(RideShot.Break);
        Run(camera, 5);
        Assert.Equal(5, _host.Asked.Count);
    }

    [Fact]
    public void ALateAnswerLeavesOutWhatIsOver()
    {
        _host.Slow = true;
        var camera = Camera();
        camera.Shoot(RideShot.Break);
        Run(camera, 2.8);
        Assert.Single(_host.Asked);
        // The rider is asked for something already.
        camera.Shoot(RideShot.Follows);
        Assert.Single(_host.Asked);
        _host.Answer();
        Run(camera, 0.1);
        Assert.Equal(2, _host.Asked.Count);
        Assert.True(camera.View is { } view && view.Shows(DragonShots.Follows));
        _host.Answer();
        Run(camera, 5);
        Assert.Equal(2, _host.Asked.Count);
        // It ends while an answer is on its way.
        camera.Shoot(RideShot.Break);
        camera.Stop();
        // The end goes out at once: there may be no other step.
        Assert.Equal((4, "end", false), (_host.Asked.Count, _host.Asked[^1].What, camera.Drained));
        _host.Answer();
        Run(camera, 0.1);
        Assert.Equal((4, false), (_host.Asked.Count, camera.Drained));
        _host.Answer();
        Run(camera, 0.1);
        Assert.True(camera.Drained);
    }

    /// <summary>A lease lasts two minutes: so long somebody would look at a dragon that is gone.</summary>
    [Fact]
    public void AnEndThatIsRefusedIsAskedForAgain()
    {
        var camera = Camera();
        camera.Shoot(RideShot.Follows);
        Run(camera, 1);
        _host.Refuses = CameraReason.RateLimit;
        camera.Stop();
        Run(camera, 0.7);
        Assert.Equal((false, true, 2), (camera.Drained, camera.ActiveOrPending, _host.Asked.Count(a => a.What == "end")));
        _host.Refuses = CameraReason.None;
        Run(camera, 0.7);
        Assert.Equal((true, 3), (camera.Drained, _host.Asked.Count(a => a.What == "end")));
        Assert.Empty(_host.Lines);

        // It isn't asked for without an end, and one that is gone already isn't asked for twice.
        _host.Asked.Clear();
        foreach (var (why, most) in new[] { (CameraReason.RateLimit, DragonRideCamera.MostRetries), (CameraReason.UnknownLease, 1) })
        {
            (_host.Refuses, camera) = (CameraReason.None, Camera());
            camera.Shoot(RideShot.Follows);
            Run(camera, 1);
            _host.Asked.Clear();
            _host.Refuses = why;
            camera.Stop();
            Run(camera, 10);
            Assert.Equal((true, most), (camera.Drained, _host.Asked.Count));
        }
        Assert.Single(_host.Lines);
    }

    [Fact]
    public void AViewWhoseAnswerWasLostIsEndedToo()
    {
        (_host.Refuses, _host.Lost) = (CameraReason.TransportTimeout, true);
        var camera = Camera();
        camera.Shoot(RideShot.Follows);
        Run(camera, 0.2);
        Assert.True(camera.ActiveOrPending);
        (_host.Refuses, _host.Lost) = (CameraReason.None, false);
        camera.Stop();
        Run(camera, 0.2);
        Assert.Equal(("end", true), (_host.Asked[^1].What, camera.Drained));
    }

    [Fact]
    public void ACameraThatCannotBeAskedEndsNoRide()
    {
        _host.Throws = true;
        var camera = Camera();
        camera.Shoot(RideShot.Opening);
        Run(camera, 10);
        camera.Stop();
        Run(camera, 1);
        Assert.True(camera.Drained);
        Assert.Contains("no camera here", Assert.Single(_host.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public void AGameWithoutACameraLeavesTheRideAlone()
    {
        _host.Refuses = CameraReason.ClientCapability;
        var camera = Camera();
        camera.Shoot(RideShot.Follows);
        Run(camera, 30);
        Assert.InRange(_host.Asked.Count, 2, DragonRideCamera.MostRetries);
        Assert.Single(_host.Lines);
        camera.Stop();
        Run(camera, 1);
        Assert.True(camera.Drained);
        // The same where there is nobody to ask.
        _host.Asked.Clear();
        (_host.Remote, _host.Refuses) = (false, CameraReason.None);
        camera = Camera();
        camera.Shoot(RideShot.Opening);
        Run(camera, 10);
        camera.Stop();
        Assert.Empty(_host.Asked);
        Assert.True(camera.Drained);
    }

    [Fact]
    public void ALostLeaseIsAskedForAgain()
    {
        var camera = Camera();
        camera.Shoot(RideShot.Follows);
        Run(camera, 1);
        _host.Refuses = CameraReason.UnknownLease;
        camera.Shoot(RideShot.Break);
        _host.Refuses = CameraReason.None;
        Run(camera, 1);
        Assert.Equal(["set", "update", "set"], _host.Asked.Select(a => a.What));
    }

    [Fact]
    public void TheFallIsSeenFromBehindTheRiderAndThenTheViewIsTheirs()
    {
        var camera = Camera(CinemaShots.None);
        camera.Shoot(RideShot.Follows);
        Run(camera, 1);
        camera.Shoot(RideShot.Falls);
        Run(camera, 0.1);
        var (_, what, view) = _host.Asked[^1];
        Assert.Equal(("update", Rider, TimeSpan.FromSeconds(DragonShots.FallsFor + DragonShots.FallsBack)), (what, view!.Profile!.Follow, view.Duration));
        Run(camera, 5);
        Assert.Equal((2, true), (_host.Asked.Count, camera.Drained));
    }

    [Fact]
    public void KeysPushThePictureUnlessTheRiderWantsNone()
    {
        var camera = Camera();
        camera.Feels(RideAnswer.Right);
        camera.Shoot(RideShot.Follows);
        Run(camera, 0.2);
        camera.Feels(RideAnswer.Right);
        camera.Feels(RideAnswer.Late);
        Assert.Equal([DragonShots.Air.Boost, DragonShots.Air.Hit], _host.Kicks);
        foreach (var wants in new[] { FlightFeel.Calm, FlightFeel.Off })
        {
            _host.Wants = wants;
            camera.Feels(RideAnswer.Wrong);
        }
        Assert.Equal(2, _host.Kicks.Count);
    }
}

public sealed class DragonRideHudTests
{
    private static DragonRideView Asks(int prompt, RideKey key = RideKey.RollLeft, DragonRidePhase phase = DragonRidePhase.Rides) =>
        new() { Phase = phase, Stamina = HorseHudMessage.Pack(0.62), Grips = 2, MostGrips = 3, Prompt = prompt, Key = key, WindowMs = 1400 };

    private static void Run(DragonRideModel model, DragonRideView said, double seconds)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += 1 / 60.0) model.Step(said, 1 / 60.0);
    }

    [Fact]
    public void AKeyIsThereAtOnceAndItsTimeRunsOut()
    {
        var model = new DragonRideModel();
        model.Step(DragonRideView.Nothing, 1);
        Assert.False(model.Showing);
        Run(model, Asks(0), 1);
        Assert.Equal((1, 0), (model.Alpha, model.KeyAlpha));
        Run(model, Asks(1), 0.1);
        Assert.Equal((1, RideKey.RollLeft, 1.0), (model.Prompt, model.Key, model.KeyAlpha));
        Assert.InRange(model.Left, 0.9, 1);
        Run(model, Asks(1), 0.6);
        Assert.InRange(model.Left, 0.45, 0.55);
        Run(model, Asks(1), 1);
        Assert.Equal(0, model.Left);
        // Right: that is seen for a moment, on the key it was for, and then it goes.
        var right = Asks(0) with { Answered = 1, Answer = RideAnswer.Right };
        Run(model, right, 0.1);
        Assert.Equal((RideAnswer.Right, RideKey.RollLeft, 1.0), (model.Answer, model.Key, model.KeyAlpha));
        Assert.InRange(model.Answers, 0.7, 0.9);
        Run(model, right, 0.8);
        Assert.Equal((0, 0), (model.Answers, model.KeyAlpha));
        // The next one takes the place of an answer that is still seen.
        Run(model, Asks(0) with { Answered = 2, Answer = RideAnswer.Late }, 0.1);
        Run(model, Asks(3, RideKey.Beat) with { Answered = 2, Answer = RideAnswer.Late }, 0.1);
        Assert.Equal((RideKey.Beat, 0.0, 3), (model.Key, model.Answers, model.Prompt));
    }

    [Fact]
    public void HoldOnStaysAsLongAsTheHandHasToHold()
    {
        var model = new DragonRideModel();
        Run(model, Asks(4, RideKey.Hold), 0.5);
        var held = Asks(0) with { Answered = 4, Answer = RideAnswer.Right, Holds = true };
        Run(model, held, 3);
        Assert.Equal((RideKey.Hold, 1.0, 1.0, true), (model.Key, model.KeyAlpha, model.Left, model.Holds));
        Run(model, Asks(5, RideKey.Rein) with { Answered = 4, Answer = RideAnswer.Right }, 0.1);
        Assert.Equal((RideKey.Rein, false), (model.Key, model.Holds));
    }

    /// <summary>Letting go after a right Hold keeps the same prompt id: the slip still shows red once on the Hold key, whether the green answer is gone or still fading.</summary>
    [Fact]
    public void LettingGoAfterHoldingShowsTheMistakeOnce()
    {
        // Held long enough for the green answer to fade, then let go.
        var model = new DragonRideModel();
        Run(model, Asks(0), 0.5);
        Run(model, Asks(4, RideKey.Hold), 0.3);
        Pressed(model, Asks(4, RideKey.Hold), PressedKey.Interact, 1 / 60.0);
        var held = Asks(0) with { Answered = 4, Answer = RideAnswer.Right, Holds = true };
        Pressed(model, held, PressedKey.Interact, 1);
        Assert.Equal((RideKey.Hold, 0.0, 1.0, true), (model.Key, model.Answers, model.KeyAlpha, model.Holds));
        var letGo = Asks(0) with { Answered = 4, Answer = RideAnswer.LetGo, Holds = false, Grips = 1 };
        model.Step(letGo, 1 / 60.0);
        Assert.Equal((RideKey.Hold, false, RideAnswer.LetGo, 1.0, 1.0, KeySays.Wrong, 1.0, 0.0), (model.Key, model.Holds, model.Answer, model.Answers, model.KeyAlpha, model.Plate.Says, model.Plate.Shake, model.Plate.Pop));
        // Repeated views don't replay it; it finishes, fades out, and gives way to the next key.
        model.Step(letGo, 0.1);
        Assert.True(model.Answers < 1 && model.Plate.Shake < 1);
        Run(model, letGo, 0.8);
        Assert.Equal((0.0, 0.0), (model.Answers, model.KeyAlpha));
        Run(model, Asks(5, RideKey.Rein) with { Answered = 4, Answer = RideAnswer.LetGo }, 0.1);
        Assert.Equal((RideKey.Rein, 0.0, false), (model.Key, model.Answers, model.Holds));

        // Let go while the green answer is still showing: switches immediately to the red mistake once.
        var quick = new DragonRideModel();
        Run(quick, Asks(0), 0.5);
        Run(quick, Asks(4, RideKey.Hold), 0.3);
        Pressed(quick, Asks(4, RideKey.Hold), PressedKey.Interact, 1 / 60.0);
        Pressed(quick, held, PressedKey.None, 0.15);
        Assert.True(quick.Answer == RideAnswer.Right && quick.Answers > 0);
        quick.Step(letGo, 1 / 60.0);
        Assert.Equal((RideKey.Hold, false, RideAnswer.LetGo, 1.0, 1.0, KeySays.Wrong, 1.0, 0.0), (quick.Key, quick.Holds, quick.Answer, quick.Answers, quick.KeyAlpha, quick.Plate.Says, quick.Plate.Shake, quick.Plate.Pop));
        Run(quick, letGo, 0.8);
        Assert.Equal((0.0, 0.0), (quick.Answers, quick.KeyAlpha));

        // Also on the last grip, when the ride enters Throws on the same step as LetGo, or after an earlier local wrong guess on that prompt.
        var thrown = new DragonRideModel();
        Run(thrown, Asks(0), 0.5);
        Run(thrown, Asks(4, RideKey.Hold), 0.3);
        Pressed(thrown, Asks(4, RideKey.Hold), PressedKey.Jump, 1 / 60.0);
        Run(thrown, held, 1);
        var falls = Asks(0, phase: DragonRidePhase.Throws) with { Answered = 4, Answer = RideAnswer.LetGo, Holds = false, Grips = 0 };
        thrown.Step(falls, 1 / 60.0);
        Assert.Equal((RideKey.Hold, false, RideAnswer.LetGo, 1.0, 1.0, KeySays.Wrong, 1.0), (thrown.Key, thrown.Holds, thrown.Answer, thrown.Answers, thrown.KeyAlpha, thrown.Plate.Says, thrown.Plate.Shake));
        Run(thrown, falls, 0.8);
        Assert.Equal((0.0, 0.0), (thrown.Answers, thrown.KeyAlpha));
    }

    [Fact]
    public void ACinemaShotHasBarsAndNothingElse()
    {
        var model = new DragonRideModel();
        Run(model, Asks(0), 1);
        Run(model, Asks(0, phase: DragonRidePhase.Breaks) with { Cinema = true }, 1);
        Assert.Equal((1, 0, 0), (model.Bars, model.Alpha, model.KeyAlpha));
        Run(model, Asks(0), 1);
        Assert.Equal((0, 1), (model.Bars, model.Alpha));
        // The end: the bars, and later in the shot that she is yours; then how to let go; then nothing.
        var ends = Asks(0, phase: DragonRidePhase.Ends) with { Cinema = true, Stamina = 0 };
        Run(model, ends, 3);
        Assert.Equal((1, 0), (model.Bars, model.Yours));
        Run(model, ends, 2);
        Assert.Equal(1, model.Yours);
        // Until it is known whether they keep her the key does nothing, and nobody is told of it.
        Run(model, Asks(0, phase: DragonRidePhase.Glides), DragonRideNumbers.HandsOver + 0.4);
        Assert.Equal((0, 0, 0), (model.Bars, model.Yours, model.Goes));
        Run(model, Asks(0, phase: DragonRidePhase.Glides), 1);
        Assert.Equal((0, 0, 1), (model.Bars, model.Yours, model.Goes));
        Run(model, DragonRideView.Nothing, 2);
        Assert.False(model.Showing);
    }

    private static DragonRideModel Pressed(DragonRideModel model, DragonRideView said, PressedKey pressed, double seconds)
    {
        for (var i = 0; i < (int)Math.Round(seconds * 60); i++) model.Step(said, 1 / 60.0, pressed);
        return model;
    }

    /// <summary>What they press for each of her keys.</summary>
    private static PressedKey KeysFor(RideKey key) => DragonRidePainter.ActionsOf(key).Aggregate(PressedKey.None, (all, action) => all | PressedKeys.Of(action));

    /// <summary>Their own game says at once whether it was the right key, by the same rules as the server. The server's word comes later, and nothing is said twice.</summary>
    [Fact]
    public void TheKeyAnswersBeforeTheServerDoes()
    {
        foreach (var key in Enum.GetValues<RideKey>().Where(k => k != RideKey.None))
        {
            var model = new DragonRideModel();
            Run(model, Asks(0), 0.5);
            Run(model, Asks(1, key), 0.3);
            Pressed(model, Asks(1, key), KeysFor(key), 1 / 60.0);
            Assert.Equal((RideAnswer.Right, 1.0, KeySays.Right, 1.0), (model.Answer, model.Answers, model.Plate.Says, model.Plate.Pop));
            Pressed(model, Asks(1, key), KeysFor(key), 0.1);
            Assert.All(DragonRidePainter.ActionsOf(key), action => Assert.Equal(1, model.Press(action).Down));
            // A slow line: it stays right until the word comes, and then it goes without another ring.
            Pressed(model, Asks(1, key), PressedKey.None, 0.7);
            Assert.True(model.Answers > 0 && model.Answer == RideAnswer.Right && model.KeyAlpha == 1, $"{key}");
            var right = Asks(0) with { Answered = 1, Answer = RideAnswer.Right };
            for (var i = 0; i < 30; i++)
            {
                model.Step(right, 1 / 60.0);
                Assert.True(model.Plate.Pop == 0 && model.Answers < 0.5, $"{key}: said twice");
            }
            Assert.Equal(0, model.KeyAlpha);
        }
    }

    [Fact]
    public void AWrongKeyIsSaidAtOnceTooAndTheServerHasTheLastWord()
    {
        var model = new DragonRideModel();
        // What was held before it was asked for means nothing.
        Pressed(model, Asks(0), PressedKey.Forward, 0.5);
        Pressed(model, Asks(1), PressedKey.Forward, 0.3);
        Assert.Equal(0, model.Answers);
        Pressed(model, Asks(1), PressedKey.Jump, 1 / 60.0);
        Assert.Equal((RideAnswer.Wrong, 1.0, KeySays.Wrong, 1.0), (model.Answer, model.Answers, model.Plate.Says, model.Plate.Shake));
        Pressed(model, Asks(0) with { Answered = 1, Answer = RideAnswer.Wrong }, PressedKey.None, 0.1);
        Assert.InRange(model.Answers, 0.7, 0.9);
        // Right here, but too late for the server: that is said.
        Run(model, Asks(2) with { Answered = 1, Answer = RideAnswer.Wrong }, 0.3);
        Assert.Equal((0.0, 0.0), (model.Answers, model.Plate.Tint));
        Pressed(model, Asks(2) with { Answered = 1, Answer = RideAnswer.Wrong }, PressedKey.Left, 0.1);
        Assert.Equal(RideAnswer.Right, model.Answer);
        Pressed(model, Asks(0) with { Answered = 2, Answer = RideAnswer.Late }, PressedKey.Left, 1 / 60.0);
        Assert.Equal((RideAnswer.Late, 1.0, KeySays.Wrong), (model.Answer, model.Answers, model.Plate.Says));
    }

    [Fact]
    public void AnotherRideBeginsWithItsOwnFirstKey()
    {
        var model = new DragonRideModel();
        Run(model, Asks(1), 1);
        Run(model, Asks(0) with { Answered = 1, Answer = RideAnswer.Wrong, Stamina = 0 }, 1);
        Run(model, DragonRideView.Nothing, 2);
        // What was the last answer of the last ride isn't seen again, and its strength doesn't run up from nothing.
        var full = Asks(0) with { Stamina = HorseHudMessage.Full, Phase = DragonRidePhase.Rides };
        Run(model, full, 1 / 60.0);
        Assert.Equal((1.0, 0.0), (model.Strength.Fill, model.Answers));
        Run(model, full with { Prompt = 1, Key = RideKey.Spur, WindowMs = 1600 }, 0.1);
        Assert.Equal((RideKey.Spur, 1.0), (model.Key, model.KeyAlpha));
    }

    // ------------------------------------------------------------------------------------------------------- the pictures

    private static readonly (string Name, Func<RideAction, string?> Of)[] Boards =
    [
        ("keys", a => KeyLearner.Usual(a) is { } code ? new KeyChord(code, KeyMods.None).ToString() : "Ctrl"),
        // Somebody's own, with the longest names there are.
        ("own keys", a => a switch { RideAction.Sprint => "NumpadMultiply", RideAction.Jump => "BrowserForward", RideAction.Forward => "NumpadSubtract", RideAction.Left => "ContextMenu", _ => "PageDown" }),
        ("pad", _ => null),
    ];

    private static List<WildHudTests.Drawn> Draws(Action<DragonRidePainter, IWildPen> how, string language)
    {
        var pen = new WildHudTests.Pen();
        how(new DragonRidePainter(k => Texts.Get(language, k)), pen);
        return pen.All;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void EveryKeyFitsOnItsPlate(string language)
    {
        foreach (var (board, named) in Boards)
            foreach (var key in Enum.GetValues<RideKey>().Where(k => k != RideKey.None))
            {
                var all = Draws((p, pen) => p.Key(pen, DragonRidePanel.SampleModel(key), named), language);
                var told = $"{language} {board} {key}";
                // Every key that has to be down is there with its name, and what it does. A controller's stick says itself with an arrow.
                foreach (var action in DragonRidePainter.ActionsOf(key))
                    if (named(action) is { } cap) Assert.Contains(all, d => d.Kind == "words" && d.Words == cap);
                    else Assert.True(all.Any(d => d.Kind == "picture") || all.Count(d => d.Kind == "words") == 2, told);
                Assert.Contains(all, d => d.Words == Texts.Get(language, DragonRidePainter.WordOf(key)));
                Assert.All(all, d => Assert.True(d.At.X >= -12 && d.At.X + d.At.Width <= DragonRidePainter.KeyWidth + 12 && d.At.Y + d.At.Height <= DragonRidePainter.KeyHeight, $"{told}: {d}"));
                Assert.DoesNotContain(all, d => d.Words.StartsWith("dragon-ride/", StringComparison.Ordinal) || d.Words.StartsWith("key/", StringComparison.Ordinal));
                // The key itself stands on the plate.
                var plate = all.Where(d => d.Kind == "fill").Skip(1).First().At;
                Assert.All(all.Where(d => d.Kind == "words" && d.At.Y < 90 || d.Kind == "picture"), d => Assert.True(d.At.X >= plate.X && d.At.X + d.At.Width <= plate.X + plate.Width, $"{told}: {d}"));
            }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void HerStrengthAndTheLinesOfTheEndFit(string language)
    {
        var model = DragonRidePanel.SampleModel();
        var all = Draws((p, pen) => p.Strength(pen, model), language);
        var name = Assert.Single(all, d => d.Kind == "words");
        Assert.All(all.Where(d => d.Kind == "picture"), hand => Assert.True(hand.At.X > name.At.X + name.At.Width + 6, $"{language}: {name}"));
        Assert.Equal((3, 2), (all.Count(d => d.Kind == "picture"), all.Count(d => d.Kind == "picture" && d.Alpha > 0.5)));
        Assert.All(all, d => Assert.True(d.At.X >= 0 && d.At.X + d.At.Width <= DragonRidePainter.StrengthWidth + 0.01f, $"{language}: {d}"));

        // On a narrow screen too, 4:3.
        Run(model, Asks(0, phase: DragonRidePhase.Ends) with { Cinema = true }, 5);
        foreach (var (words, after) in new[] { (1, 0.2), (2, 4) })
        {
            Run(model, Asks(0, phase: DragonRidePhase.Glides), after);
            foreach (var (_, named) in Boards)
            {
                all = Draws((p, pen) => p.Bars(pen, model, 1440, named), language);
                Assert.Equal(words, all.Count(d => d.Kind == "words"));
                Assert.All(all.Where(d => d.Kind == "words"), d => Assert.True(d.At.X > 0 && d.At.X + d.At.Width < 1440 && !d.Words.Contains('{'), $"{language}: {d}"));
            }
        }
    }

    /// <summary>Everything a player reads from her lying there up to the end of a ride, one after the other and as it fades: no words lie on others or under another panel, on a wide screen (1280 x 720 too: the same picture, smaller) and on a narrow one.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void NoLineOfTheRideLiesOnAnother(string language)
    {
        string T(string key) => Texts.Get(language, key);
        var letGo = T("dragon-ride/let-go");
        foreach (var how in new[] { "kept", "not kept", "thrown" })
            foreach (var (board, named) in Boards)
                foreach (var wide in new[] { 1440f, 1920f })
                {
                    var (down, ride, own) = (new HuntDownModel(), new DragonRideModel(), new OwnDragonModel());
                    var (lies, rides, theirs) = (new HuntDownPainter(T), new DragonRidePainter(T), new OwnDragonPainter(T));
                    List<double> goes = [];
                    var clock = 0.0;
                    void Goes(double seconds, DragonRideView said, HuntDownView offer = default, OwnDragonView? flies = null)
                    {
                        for (var end = clock + seconds; clock < end; clock += 1 / 30.0)
                        {
                            down.Step(offer, false, 1 / 30.0);
                            ride.Step(said, 1 / 30.0);
                            own.Step(flies ?? new OwnDragonView(), 1 / 30.0);
                            List<(string From, WildHudTests.Drawn What)> all = [];
                            void Panel(string from, float x, float y, Action<IWildPen> draws)
                            {
                                var pen = new WildHudTests.Pen();
                                draws(pen);
                                all.AddRange(pen.All.Where(d => d.Alpha > 0.01).Select(d => (from, d with { At = d.At with { X = d.At.X + x, Y = d.At.Y + y } })));
                            }

                            // As the panels are placed: DragonRidePanel, HuntDownPanel and OwnDragonPanel.
                            if (down.Alpha > 0) Panel("down", (wide - HuntDownPainter.Width) / 2, HuntDownPanel.FromTop, pen => lies.Draw(pen, down));
                            if (ride.Alpha > 0) Panel("strength", (wide - DragonRidePainter.StrengthWidth) / 2, DragonRidePanel.StrengthFromTop, pen => rides.Strength(pen, ride));
                            if (ride.KeyAlpha > 0) Panel("key", (wide - DragonRidePainter.KeyWidth) / 2, 1080 - DragonRidePanel.KeyFromBottom - DragonRidePainter.KeyHeight, pen => rides.Key(pen, ride, named));
                            Panel("bars", 0, 0, pen => rides.Bars(pen, ride, wide, named));
                            const float breath = 1080 - OwnDragonPanel.BreathFromBottom - OwnDragonPainter.BreathHeight;
                            if (own.Alpha > 0) Panel("breath", (wide - OwnDragonPainter.BreathWidth) / 2, breath, pen => theirs.Breath(pen, own));
                            if (own.Landing > 0) Panel("land", (wide - OwnDragonPainter.BreathWidth) / 2, breath, pen => theirs.Landing(pen, own, named));
                            if (own.Keys > 0) Panel("own keys", (wide - OwnDragonPainter.KeysWidth) / 2, 1080 - OwnDragonPanel.KeysFromBottom - OwnDragonPainter.KeysHeight, pen => theirs.Keys(pen, own, named));

                            var words = all.Where(a => a.What.Kind == "words").ToList();
                            foreach (var (from, one) in words)
                            {
                                Assert.True(one.At.X > 0 && one.At.X + one.At.Width < wide && one.At.Y > 0 && one.At.Y + one.At.Height < 1080, $"{language} {board} {how}: {one}");
                                foreach (var (other, what) in all.Where(a => a.What.Kind == "words" || a.From != from && a.From != "bars").Where(a => !(IsOwn(a.From) && IsOwn(from))))
                                    Assert.True(what == one || !Meet(one.At, what.At), $"{language}, {board}, {how}, {wide}, {clock:0.0} s: {from} \"{one.Words}\" {one.At} and {other} {what.Kind} \"{what.Words}\" {what.At}");
                            }

                            if (words.Exists(w => w.From == "bars" && w.What.Words == letGo)) goes.Add(clock);
                        }
                    }

                    var (cinema, nothing) = (Asks(0) with { Cinema = true }, DragonRideView.Nothing);
                    foreach (var last in new[] { false, true })
                        foreach (var full in new[] { false, true })
                            Goes(1, nothing, new(20, last ? 60 : 45, !full, full, last));
                    Goes(1, Asks(0, phase: DragonRidePhase.Boards) with { Cinema = true });
                    Goes(1, Asks(0, phase: DragonRidePhase.Opens) with { Cinema = true });
                    var prompt = 0;
                    foreach (var key in Enum.GetValues<RideKey>().Where(k => k != RideKey.None))
                    {
                        Goes(0.6, Asks(++prompt, key) with { Answered = prompt - 1, Answer = RideAnswer.Right });
                        Goes(0.4, Asks(0) with { Answered = prompt, Answer = (RideAnswer)(1 + prompt % 4), Holds = key == RideKey.Hold });
                        if (key == RideKey.Rein) Goes(1.5, cinema with { Phase = DragonRidePhase.Breaks, Answered = prompt });
                    }

                    if (how == "thrown")
                    {
                        // The third slip, and even if she lay there at once.
                        Goes(0.6, Asks(0, phase: DragonRidePhase.Throws) with { Answered = prompt, Grips = 0 });
                        Goes(1, nothing);
                        Goes(2, nothing, new(60, 60, true, false, true));
                        Assert.Empty(goes);
                        continue;
                    }

                    Goes(5, Asks(0, phase: DragonRidePhase.Ends) with { Cinema = true, Stamina = 0, Answered = prompt });
                    var decided = clock + DragonRideNumbers.HandsOver;
                    var glides = Asks(0, phase: DragonRidePhase.Glides) with { Answered = prompt };
                    if (how == "kept")
                    {
                        // Theirs: the next thing they read is their own dragon's.
                        Goes(DragonRideNumbers.HandsOver, glides);
                        Goes(4, nothing, flies: new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 255, Landing = OwnLanding.Can, Learns = true });
                        Assert.True(own.Landing > 0 && own.Keys > 0);
                        Assert.Empty(goes);
                        continue;
                    }

                    Goes(5, glides);
                    Goes(1, nothing);
                    Assert.InRange(goes[0], decided, decided + 0.7);
                    Assert.InRange(goes[^1], decided + 3.3, decided + 4);
                }

        // How the lines of the own dragon make room for each other is its own display's.
        static bool IsOwn(string panel) => panel is "breath" or "land" or "own keys";
        static bool Meet(Box a, Box b) => a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
    }

    [Fact]
    public void ThePicturesOfTheRide()
    {
        if (Environment.GetEnvironmentVariable("WARHORSE_RIDE_PAGES") is not { Length: > 0 } file) return;
        var pages = new Dictionary<string, List<WildHudTests.Drawn>>();
        foreach (var (board, named) in Boards)
            foreach (var key in Enum.GetValues<RideKey>().Where(k => k != RideKey.None))
                pages[$"{board} {key}"] = Draws((p, pen) => p.Key(pen, DragonRidePanel.SampleModel(key), named), key is RideKey.Beat ? "de" : key is RideKey.Hold ? "fr" : "en");
        foreach (var answer in new[] { RideAnswer.Right, RideAnswer.Late })
        {
            var model = DragonRidePanel.SampleModel();
            model.Step(Asks(0) with { Answered = 1, Answer = answer }, 0.05);
            pages[$"answer {answer}"] = Draws((p, pen) => p.Key(pen, model, Boards[0].Of), "en");
        }
        foreach (var (board, named) in new[] { Boards[0], Boards[2] })
            foreach (var (name, key, pressed, after) in new[] { ("asked", RideKey.Rein, PressedKey.None, 0.1), ("the first of two keys is down", RideKey.Rein, PressedKey.Sprint, 0.1), ("pressed right", RideKey.Rein, PressedKey.Sprint | PressedKey.Back, 0.1),
                ("pressed wrong", RideKey.Rein, PressedKey.Left, 0.1), ("asked for a roll", RideKey.RollLeft, PressedKey.None, 0.1), ("roll pressed right", RideKey.RollLeft, PressedKey.Left, 0.1) })
                pages[$"state, {board}, {name}"] = Draws((p, pen) => p.Key(pen, Pressed(DragonRidePanel.SampleModel(key), Asks(1, key), pressed, after), named), "en");
        pages["strength"] = Draws((p, pen) => p.Strength(pen, DragonRidePanel.SampleModel()), "en");
        pages["strength, German"] = Draws((p, pen) => p.Strength(pen, DragonRidePanel.SampleModel()), "de");
        var film = DragonRidePanel.SampleModel();
        Run(film, Asks(0, phase: DragonRidePhase.Ends) with { Cinema = true }, 6);
        pages["film"] = Draws((p, pen) => p.Bars(pen, film, 1920, Boards[0].Of), "en");
        Run(film, Asks(0, phase: DragonRidePhase.Glides), 4);
        pages["glides"] = Draws((p, pen) => p.Bars(pen, film, 1920, Boards[0].Of), "en");
        File.WriteAllText(file, JsonSerializer.Serialize(pages));
    }
}

public sealed class DragonMeasuresTests
{
    private static JsonElement File(params string[] path) => JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path]))).RootElement;
    private static Vector3 Vector(JsonElement of) => new(of[0].GetSingle(), of[1].GetSingle(), of[2].GetSingle());

    /// <summary>Whoever changes her body changes one file here, and this says which numbers.</summary>
    [Fact]
    public void TheSeatIsWhereHerModelHasIt()
    {
        var rider = File("models", "dragon-measures.json").GetProperty("rider");
        Assert.Equal(DragonMeasures.SeatJoint, rider.GetProperty("in").GetProperty("joint").GetString());
        Assert.Equal(DragonMeasures.SeatJoint, File("blocks", "dragon.bodies.json").GetProperty("bodies").GetProperty("dragon-a-body").GetProperty("slots").GetProperty(DragonMeasures.SeatSlot).GetString());
        // The file's X is the other way round in the game, and its metres are those of the size she is modelled in.
        Assert.True((Vector(rider.GetProperty("root")) with { X = 0 } * DragonNumbers.MadeAt - DragonMeasures.Seat).Length() < 0.01f, $"{DragonMeasures.Seat}");

        // The joint as it rests in the model the game has, turned over the same way.
        var bytes = System.IO.File.ReadAllBytes(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", "dragon.glb"));
        var nodes = JsonDocument.Parse(bytes.AsMemory(20, BitConverter.ToInt32(bytes, 12))).RootElement.GetProperty("nodes").EnumerateArray().ToArray();
        var at = Array.FindIndex(nodes, n => n.TryGetProperty("name", out var name) && name.GetString() == DragonMeasures.SeatJoint);
        var (place, turn) = (Vector3.Zero, Quaternion.Identity);
        for (var node = at; node >= 0; node = Array.FindIndex(nodes, n => n.TryGetProperty("children", out var c) && c.EnumerateArray().Any(k => k.GetInt32() == node)))
        {
            var own = nodes[node].TryGetProperty("rotation", out var r) ? new Quaternion(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle()) : Quaternion.Identity;
            (place, turn) = (Vector3.Transform(place, own) + (nodes[node].TryGetProperty("translation", out var t) ? Vector(t) : Vector3.Zero), own * turn);
        }
        (place, turn) = (place with { X = -place.X }, new(turn.X, -turn.Y, -turn.Z, turn.W));
        Assert.True((place - DragonMeasures.Joint).Length() < 0.005f, $"{DragonMeasures.SeatJoint} rests at {place}");
        Assert.True(MathF.Abs(Quaternion.Dot(turn, DragonMeasures.JointTurn)) > 0.99999f, $"{DragonMeasures.SeatJoint} is turned by {turn}");
        var inJoint = Vector3.Transform(DragonMeasures.Seat - DragonMeasures.Joint, Quaternion.Conjugate(DragonMeasures.JointTurn));
        var says = Vector(rider.GetProperty("in").GetProperty("at"));
        Assert.True((inJoint - says with { X = -says.X } * DragonNumbers.MadeAt).Length() < 0.02f, $"{inJoint}, the file says {says}");
        // And the rider's own origin and lean, as their clips are made: in the file it is half a metre of the game below the hips already, at the size she has.
        var origin = Vector(rider.GetProperty("origin")) * DragonNumbers.MadeAt;
        Assert.True((DragonMeasures.Joint + Vector3.Transform(origin with { X = -origin.X }, DragonMeasures.JointTurn) - DragonMeasures.Rider).Length() < 0.002f, $"{DragonMeasures.Rider}");
        var leans = DragonMeasures.JointTurn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -rider.GetProperty("pitch").GetSingle() * MathF.PI / 180);
        Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(leans), DragonMeasures.RiderTurn)) > 0.99999f, $"{DragonMeasures.RiderTurn}");
    }

    [Fact]
    public void SheCarriesThemThereAndTheModSteers()
    {
        // Half a metre from their own origin up to the hips, along their own body; they look ahead, and lean back with her neck.
        var hips = Vector3.Transform(DragonMeasures.Seat - DragonMeasures.Rider, Quaternion.Conjugate(DragonMeasures.RiderTurn));
        Assert.True((hips - new Vector3(0, 0.502f, 0)).Length() < 0.01f, $"{hips}");
        var ahead = Vector3.Transform(Vector3.UnitZ, DragonMeasures.RiderTurn);
        Assert.True(ahead.Z > 0.83f && ahead.Y is > 0.4f and < 0.6f && MathF.Abs(ahead.X) < 0.001f, $"{ahead}");
        Assert.True(Vector3.Transform(Vector3.UnitX, DragonMeasures.RiderTurn).X > 0.999f);
        var seat = DragonSeats.SeatOn(default);
        Assert.Equal((RideDrive.Mod, DragonMeasures.SeatSlot, true), (seat.Drive, seat.Slot?.Name, seat.InheritScale));
        Assert.True(seat.BoardingRange <= 32);
    }
}
