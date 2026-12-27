// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A dragon on this player's own view: when the camera gives her room (<see cref="CameraRoom"/>), and the one camera it shares with the shake of her blows
/// (<see cref="DragonCamera"/>).</summary>
public sealed class DragonCameraTests
{
    private const double Step = 1.0 / 60;
    private static readonly (double, double) Game = (5, 1.6);

    private sealed class Room
    {
        private readonly CameraRoom _room = new();
        private double _now = 100;
        internal (double Distance, double Height)? At;
        internal bool Any => _room.Any;

        internal (double Distance, double Height)? For(double seconds, bool near, bool own = false, (double, double)? game = null, bool none = false)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Step); i++) At = _room.Step(_now += Step, near, own, none ? null : game ?? Game);
            return At;
        }
    }

    [Fact]
    public void TheCameraGoesOutOverASecondAndComesBackOverTwo()
    {
        var room = new Room();
        Assert.Null(room.For(1, near: false));
        // Halfway there, then there: three metres farther and a little higher.
        var half = room.For(0.6, near: true)!.Value;
        Assert.InRange(half.Distance, 6.3, 6.7);
        Assert.InRange(half.Height, 1.86, 1.94);
        Assert.Equal((8.0, 2.2), Rounded(room.For(0.7, near: true)));
        Assert.InRange(room.For(1, near: false)!.Value.Distance, 6.3, 6.7);
        Assert.Null(room.For(1.1, near: false));
        Assert.False(room.Any);
    }

    [Fact]
    public void AnAimedArrowHasTheGamesOwnViewAtOnceAndForAWhile()
    {
        var room = new Room();
        room.For(2, near: true);
        Assert.Null(room.For(0.3, near: true, own: true));
        // Between two arrows it stays where the game has it.
        Assert.Null(room.For(1.4, near: true));
        Assert.NotNull(room.For(0.3, near: true));
    }

    [Fact]
    public void WithAWallBehindThePlayerItStillGoesAsFarAsWithRoom()
    {
        var room = new Room();
        room.For(0.1, near: true, game: (2, 1.6));
        Assert.Equal((8.0, 2.2), Rounded(room.For(2, near: true)));
        // Back against the wall: the camera's own care for rock takes it from there.
        Assert.Equal((8.0, 2.2), Rounded(room.For(1, near: true, game: (2, 1.6))));
        // And where the game's camera is no third person one, it is the game's.
        Assert.Null(room.For(0.1, near: true, none: true));
        Assert.False(room.Any);
    }

    private static (double, double) Rounded((double Distance, double Height)? at) => (Math.Round(at!.Value.Distance, 2), Math.Round(at.Value.Height, 2));

    private sealed class Lens : IOwnCamera
    {
        internal readonly List<(string What, CameraOverride? View, CameraUpdateTiming? Timing)> Asked = [];
        internal readonly List<Vector3> Kicks = [];
        internal CameraReason Refuses = CameraReason.None;
        internal bool CantStandBack;
        private ulong _next = 1;
        public bool Follows { get; set; } = true;

        public Task<CameraResult> Set(CameraOverride view) => Asks("set", view, null, new CameraLease(_next++, CameraEndpoint.Remote, new EntityId(1), 1));
        public Task<CameraResult> Update(CameraLease lease, CameraOverride view, CameraUpdateTiming timing) => Asks("update", view, timing, lease);
        public Task<CameraResult> End(CameraLease lease) => Asks("end", null, null, lease);
        public void Kick(CameraLease lease, Vector3 metres, TimeSpan rises, TimeSpan falls) => Kicks.Add(metres);
        public Quaternion? Looks() => Quaternion.Identity;
        internal double? Opening = 60;
        public double? Opens() => Opening;
        /// <summary>The game's answers wait until they are let go.</summary>
        internal readonly Queue<Action> Waits = [];
        internal bool Slow;

        private Task<CameraResult> Asks(string what, CameraOverride? view, CameraUpdateTiming? timing, CameraLease lease)
        {
            if (CantStandBack && view?.Profile is not null) throw new InvalidOperationException("no");
            Asked.Add((what, view, timing));
            var says = Refuses == CameraReason.None
                ? new CameraResult(true, null, CameraReason.None, lease, 1, CameraCommitScope.ClientFrame)
                : new CameraResult(false, "no", Refuses, default, 0, CameraCommitScope.None);
            if (!Slow) return Task.FromResult(says);
            TaskCompletionSource<CameraResult> later = new();
            Waits.Enqueue(() => later.SetResult(says));
            return later.Task;
        }
    }

    private sealed class Own
    {
        internal readonly Lens Lens = new();
        internal readonly List<string> Said = [];
        internal readonly DragonCamera Camera;
        private double _now = 100;
        private double _metres;

        internal Own() => Camera = new(Lens, Said.Add);

        internal void Shakes(double metres) => Camera.Shake(_now, _metres = metres, 8, 0);
        internal void Knocked() => Camera.Knock(_now, -Vector3.UnitY, 0.2, false);

        internal void For(double seconds)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Step); i++) Camera.Step(_now += Step);
        }

        internal int Count(string what) => Lens.Asked.Count(a => a.What == what);
        internal CameraOverride Last => Lens.Asked.Last(a => a.View is not null).View!;
    }

    private static CameraOverride Harpoon(Vector3 beside) => new(Profile: new CameraProfile(new EntityId(9), 1.9f, beside), Lens: new CameraLens(58), Duration: TimeSpan.FromSeconds(60),
        Blend: new CameraBlend(TimeSpan.FromSeconds(0.45), TimeSpan.FromSeconds(0.5)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingWhileTheHarpoonCameraIsBeingSetEndsItsLease(bool slow)
    {
        var own = new Own();
        own.Lens.Slow = slow;
        own.Camera.Sees(Harpoon(Vector3.UnitY));
        own.For(Step);
        Assert.Equal(1, own.Count("set"));
        own.Camera.Stop();
        if (slow)
        {
            own.Lens.Slow = false;
            own.Lens.Waits.Dequeue()();
            own.For(Step);
        }
        Assert.Equal(1, own.Count("end"));
        own.For(2 * Step);
        Assert.False(own.Camera.Busy);
        Assert.Equal(1, own.Count("end"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHarpoonAndAFilmGiveTheCameraBackWhicheverEndsLast(bool leavesFirst)
    {
        var own = new Own();
        own.Camera.Sees(Harpoon(Vector3.UnitY));
        own.For(0.2);
        own.Camera.Film(Shot(23));
        own.For(0.2);
        if (leavesFirst) own.Camera.Sees(null);
        own.Camera.FilmEnds();
        own.For(0.2);
        if (!leavesFirst)
        {
            Assert.Equal(new EntityId(9), own.Last.Profile!.Follow);
            own.Camera.Sees(null);
            own.For(0.2);
        }
        Assert.Equal(1, own.Count("set"));
        Assert.Equal(1, own.Count("end"));
        Assert.False(own.Camera.Busy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IfTheHarpoonViewIsRefusedAfterAFilmTheFilmStillEnds(bool throws)
    {
        var own = new Own();
        own.Camera.Film(Shot(23));
        own.For(0.2);
        own.Camera.Sees(Harpoon(Vector3.UnitY));
        own.Camera.FilmEnds();
        if (throws) own.Lens.CantStandBack = true;
        else own.Lens.Refuses = CameraReason.Busy;
        own.For(Step);
        own.Lens.Refuses = CameraReason.None;
        own.For(Step);
        Assert.Equal(1, own.Count("end"));
    }

    [Fact]
    public void TheViewBehindAHarpoonComesOnceAndIsGivenBack()
    {
        var own = new Own();
        own.Camera.Stands((8, 2.2));
        own.For(0.2);
        own.Lens.Asked.Clear();
        own.Camera.Sees(Harpoon(new(0.35f, 1.8f, 0)));
        own.For(0.4);
        // Once, with its way there; and as long as it is on that way it isn't asked for anew.
        Assert.Equal(1, own.Lens.Asked.Count);
        Assert.Equal((CameraUpdateTiming?)CameraUpdateTiming.Restart, own.Lens.Asked[0].Timing);
        Assert.Equal(new EntityId(9), own.Last.Profile!.Follow);
        own.For(1);
        Assert.Equal(1, own.Lens.Asked.Count);
        // Her blows shake it, though not so far that it would be in the harpoon; and that has no way there. The shot kicks it.
        own.Shakes(0.3);
        own.For(0.5);
        Assert.Equal(2, own.Lens.Asked.Count);
        Assert.Equal(((CameraUpdateTiming?)CameraUpdateTiming.Preserve, TimeSpan.Zero), (own.Lens.Asked[1].Timing, own.Last.Blend!.In));
        Assert.Equal((float)ChainNumbers.SeesShakes, own.Last.Shake!.AmplitudeMetres, 0.001f);
        own.Knocked();
        own.For(0.1);
        Assert.InRange(own.Lens.Kicks[^1].Length(), 0.01, ChainNumbers.SeesShakes + 0.001);
        own.Camera.Kicks(new(0, 0, -0.1f), 0.03, 0.3);
        Assert.Contains(new Vector3(0, 0, -0.1f), own.Lens.Kicks);
        own.Shakes(0);
        own.Camera.Stands(null);
        own.Camera.Sees(null);
        own.For(0.1);
        Assert.Equal("end", own.Lens.Asked[^1].What);
        Assert.False(own.Camera.Busy);
        Assert.Empty(own.Said);
    }

    [Fact]
    public void WhereItCantBeTheBlowsStillShakeAndTheirOwnViewStays()
    {
        var own = new Own();
        own.Lens.CantStandBack = true;
        own.Camera.Sees(Harpoon(Vector3.UnitY));
        own.For(0.2);
        own.Camera.Sees(Harpoon(Vector3.UnitY));
        own.For(0.2);
        Assert.Single(own.Said);
        own.Shakes(0.3);
        own.For(0.2);
        Assert.Equal(0.3f, own.Last.Shake!.AmplitudeMetres, 0.001f);
    }

    [Fact]
    public void TheShakeAndTheRoomAreOneCameraAndNeitherEndsItForTheOther()
    {
        var own = new Own();
        own.Shakes(0.2);
        own.For(0.2);
        Assert.Null(own.Last.Profile);
        own.Camera.Stands((8, 2.2));
        own.For(0.2);
        // The room comes into the lease there is, and the shake goes on in it.
        Assert.Equal((1, 8f, 2.2f, 0.2f), (own.Count("set"), own.Last.Profile!.Distance, own.Last.Profile.OffsetWorldY, own.Last.Shake!.AmplitudeMetres));
        Assert.Equal((EntityId.None, CameraRotationMode.FreeOrbit, CameraCollisionPolicy.Closer), (own.Last.Profile.Follow, own.Last.Profile.RotationMode, own.Last.Profile.Collision));
        // The shake is over: the room stays.
        own.Shakes(0);
        own.For(1);
        Assert.Equal((0, 0f), (own.Count("end"), own.Last.Shake!.AmplitudeMetres));
        Assert.NotNull(own.Last.Profile);
        // The room is over while something shakes: the shake stays.
        own.Shakes(0.2);
        own.Camera.Stands(null);
        own.For(1);
        Assert.Equal((0, 0.2f), (own.Count("end"), own.Last.Shake!.AmplitudeMetres));
        Assert.Null(own.Last.Profile);
        // Nothing of either: the camera is given back, once.
        own.Shakes(0);
        own.For(1);
        Assert.Equal((1, 1), (own.Count("set"), own.Count("end")));
        Assert.False(own.Camera.Busy);
    }

    [Fact]
    public void WhereItStandsGoesAlongAtEveryStepAndALongStayIsBegunAnew()
    {
        var own = new Own();
        for (var i = 0; i < 12; i++)
        {
            own.Camera.Stands((5 + 0.05 * i, 1.6));
            own.For(Step);
        }
        Assert.InRange(own.Lens.Asked.Count, 10, 12);
        Assert.InRange(own.Last.Profile!.Distance, 5.45f, 5.55f);
        own.Lens.Asked.Clear();
        // Standing still nothing is said, but before the lease runs out it is begun anew.
        own.For(5);
        Assert.InRange(own.Lens.Asked.Count(a => a.Timing == CameraUpdateTiming.Restart), 2, 3);
        Assert.InRange(own.Lens.Asked.Count, 2, 4);
        Assert.All(own.Lens.Asked, a => Assert.True(a.View!.Duration > TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void ARefusedChangeKeepsTheLeaseAndAnUnknownOneIsAskedAnew()
    {
        var own = new Own();
        own.Shakes(0.1);
        own.For(0.1);
        own.Lens.Refuses = CameraReason.Busy;
        own.Shakes(0.3);
        own.For(1.2);
        Assert.Equal(1, own.Count("set"));
        // Not at every step: it rests after a refusal.
        Assert.InRange(own.Count("update"), 2, 4);
        own.Lens.Refuses = CameraReason.UnknownLease;
        own.Shakes(0.1);
        own.For(0.6);
        own.Lens.Refuses = CameraReason.None;
        own.For(1.2);
        Assert.True(own.Count("set") >= 2);
    }

    [Fact]
    public void WhereNoCameraCanStandBackTheBlowsStillShake()
    {
        var own = new Own();
        own.Lens.Follows = false;
        own.Camera.Stands((8, 2.2));
        own.For(0.5);
        Assert.Empty(own.Lens.Asked);
        own.Shakes(0.2);
        own.For(0.2);
        Assert.Null(own.Last.Profile);
        // And where the game refuses it outright.
        var other = new Own();
        other.Lens.CantStandBack = true;
        other.Camera.Stands((8, 2.2));
        other.Shakes(0.2);
        other.For(0.5);
        Assert.Null(other.Last.Profile);
        Assert.Equal(0.2f, other.Last.Shake!.AmplitudeMetres);
        Assert.Single(other.Said);
    }

    [Fact]
    public void AKnockGoesOnTheCameraThereIsAndTheModsEndGivesItBack()
    {
        var own = new Own();
        own.Knocked();
        own.For(0.2);
        Assert.Equal(new Vector3(0, -0.2f, 0), Assert.Single(own.Lens.Kicks));
        own.Camera.Stands((8, 2.2));
        own.For(0.2);
        own.Camera.Stop();
        Assert.Equal(1, own.Count("end"));
        Assert.False(own.Camera.Busy);
        own.For(0.5);
        Assert.Equal(1, own.Count("set"));
    }

    // ------------------------------------------------------------------------------------------ the film shot of her dive

    private static CameraOverride Shot(float away) => new(Profile: new CameraProfile(new EntityId(7), away, Vector3.Zero, 0, CameraRotationMode.FollowHeading), Lens: new CameraLens(50),
        Duration: TimeSpan.FromSeconds(3), Blend: new CameraBlend(TimeSpan.Zero, TimeSpan.Zero), InputPolicy: CameraInputPolicy.VisualOnly);

    /// <summary>A mod has one camera at a time. The film is a change of the one there is, and afterwards it stands back from her as before: from one picture to the next.</summary>
    [Fact]
    public void TheFilmTakesTheCameraThereIsAndGivesItBackAsItWas()
    {
        var own = new Own();
        own.Camera.Stands((8, 2.2));
        own.Shakes(0.2);
        own.For(0.5);
        var asked = own.Lens.Asked.Count;
        own.Camera.Film(Shot(23));
        own.For(1);
        own.Camera.Film(Shot(17));
        own.Knocked();
        own.For(1);
        // The two views and nothing else: no shake, no knock, no room.
        Assert.Equal([("update", 23f, CameraUpdateTiming.Restart), ("update", 17f, CameraUpdateTiming.Restart)], own.Lens.Asked.Skip(asked).Select(a => (a.What, a.View!.Profile!.Distance, a.Timing!.Value)));
        Assert.Empty(own.Lens.Kicks);
        Assert.True(own.Camera.Films);
        own.Camera.FilmEnds();
        own.For(Step);
        Assert.Equal(("update", CameraUpdateTiming.Restart, 8f, TimeSpan.Zero), (own.Lens.Asked[^1].What, own.Lens.Asked[^1].Timing, own.Last.Profile!.Distance, own.Last.Blend!.In));
        Assert.Null(own.Last.Lens);
        Assert.Equal((1, 0), (own.Count("set"), own.Count("end")));
        // What struck them meanwhile doesn't come after it.
        own.For(1);
        Assert.Empty(own.Lens.Kicks);
    }

    [Fact]
    public void WithoutAnythingElseTheCameraIsTheirsAgainInTheNextStep()
    {
        var own = new Own();
        own.Camera.Film(Shot(23));
        own.For(1);
        Assert.Equal(1, own.Count("set"));
        own.Camera.FilmEnds();
        own.For(Step);
        Assert.Equal("end", own.Lens.Asked[^1].What);
        own.For(1);
        Assert.False(own.Camera.Busy);
        Assert.Equal(2, own.Lens.Asked.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IfTheCameraCannotStandBackAfterASkipTheFilmLeaseEnds(bool throws)
    {
        var own = new Own();
        own.Camera.Film(Shot(23));
        own.For(0.1);
        own.Camera.Stands((8, 2.2));
        own.Camera.FilmEnds();
        if (throws) own.Lens.CantStandBack = true;
        else own.Lens.Refuses = CameraReason.Busy;
        own.For(Step);
        own.Lens.Refuses = CameraReason.None;
        if (!throws) own.For(Step);
        Assert.Equal(1, own.Count("end"));
        Assert.False(own.Camera.Films);
    }

    [Fact]
    public void LeavingBetweenTheAnswerAndTheNextStepGivesTheLeaseBack()
    {
        var own = new Own();
        own.Camera.Film(Shot(23));
        own.For(Step);
        own.Camera.Stop();
        Assert.Equal(["set", "end"], own.Lens.Asked.Select(a => a.What));
        Assert.False(own.Camera.Busy);
    }

    [Fact]
    public void IfTheCameraAnswersAfterStopItIsGivenBackAsSoonAsThereIsAStep()
    {
        var own = new Own();
        own.Lens.Slow = true;
        own.Camera.Film(Shot(23));
        own.For(Step);
        own.Camera.Stop();
        Assert.False(own.Camera.Films);
        own.Lens.Slow = false;
        own.Lens.Waits.Dequeue()();
        own.For(2 * Step);
        Assert.Equal(["set", "end"], own.Lens.Asked.Select(a => a.What));
        Assert.False(own.Camera.Busy);
    }

    /// <summary>A game that hasn't answered yet when the film is over: it goes as soon as it is there.</summary>
    [Fact]
    public void AFilmThatIsOverBeforeItIsThereGoesAsSoonAsItComes()
    {
        var own = new Own();
        own.Lens.Slow = true;
        own.Camera.Film(Shot(23));
        own.For(0.1);
        own.Camera.FilmEnds();
        own.For(0.2);
        Assert.Single(own.Lens.Asked);
        own.Lens.Slow = false;
        own.Lens.Waits.Dequeue()();
        own.For(2 * Step);
        Assert.Equal(["set", "end"], own.Lens.Asked.Select(a => a.What));
        own.For(1);
        Assert.False(own.Camera.Busy);
    }

    /// <summary>Something else has the camera: whoever asked for the film hears that, and the blow shakes the view all the same as soon as it can.</summary>
    [Fact]
    public void ARefusedFilmIsSaidAndTakesNothingElseAlong()
    {
        var own = new Own();
        own.Lens.Refuses = CameraReason.AlreadyOwned;
        own.Camera.Film(Shot(23));
        own.For(0.1);
        Assert.False(own.Camera.Films);
        Assert.Contains(own.Said, s => s.Contains("film shot"));
        own.Lens.Refuses = CameraReason.None;
        own.Shakes(0.3);
        own.For(4);
        Assert.Equal(0.3f, own.Last.Shake!.AmplitudeMetres);
        Assert.Null(own.Last.Lens);
    }

    /// <summary>The wall of dust throws the lens open from as wide as it was, together with the shake; and where the game doesn't say how wide that is only the shake comes.</summary>
    [Theory]
    [InlineData(60.0), InlineData(null)]
    public void TheLensOpensFromWhereItWasAndIsTheirsAgain(double? opening)
    {
        var own = new Own();
        own.Lens.Opening = opening;
        own.Shakes(0.4);
        own.Camera.Widens(13);
        own.For(0.1);
        Assert.Equal(opening is null ? null : 73f, own.Last.Lens?.FieldOfViewDegrees);
        // The game's own number now has ours in it: it isn't taken for theirs.
        own.Lens.Opening = 73;
        own.Camera.Widens(6);
        own.For(0.2);
        Assert.Equal(opening is null ? null : 66f, own.Last.Lens?.FieldOfViewDegrees);
        Assert.Equal(0.4f, own.Last.Shake!.AmplitudeMetres);
        own.Camera.Widens(0);
        own.For(0.2);
        Assert.Null(own.Last.Lens);
        own.Shakes(0);
        own.For(1);
        Assert.False(own.Camera.Busy);
    }

    [Fact]
    public void ARefusedSwitchFromTheFightCameraStillGetsTheShoulderView()
    {
        var own = new Own();
        own.Camera.Stands((8, 2.2));
        own.For(0.2);
        own.Lens.Refuses = CameraReason.Busy;
        own.Camera.Sees(HarpoonsSeen.Sees);
        own.For(2 * Step);
        own.Lens.Refuses = CameraReason.None;
        own.For(1);
        Assert.Equal(3, own.Lens.Asked.Count);
        Assert.Equal(HarpoonsSeen.Sees.Profile, own.Last.Profile);
        Assert.Equal(HarpoonsSeen.Sees.Blend, own.Last.Blend);
    }

    [Fact]
    public void LateFirstFrameStillGetsTheWholeEntryBeforeAShake()
    {
        var own = new Own();
        own.Lens.Slow = true;
        own.Camera.Sees(HarpoonsSeen.Sees);
        own.For(0.6);
        own.Shakes(0.07);
        own.Lens.Slow = false;
        own.Lens.Waits.Dequeue()();
        own.For(0.25);
        Assert.Single(own.Lens.Asked);
        own.For(0.15);
        Assert.Equal(1, own.Count("update"));
        Assert.Equal(TimeSpan.Zero, own.Last.Blend!.In);
    }
}
