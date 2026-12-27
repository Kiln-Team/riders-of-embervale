// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary><see cref="HorseEvents"/> is one for the whole process: what listens to it runs alone.</summary>
[CollectionDefinition(nameof(HorseEvents), DisableParallelization = true)]
public sealed class HorseEventsCollection;

/// <summary>Which sound plays at which moment. The moments are raised through <see cref="HorseEvents"/>, as the game code does.</summary>
[Collection(nameof(HorseEvents))]
public sealed class SoundDirectorTests : IDisposable
{
    private static readonly EntityId Owner = new(1), Horse = new(500), Other = new(501), Enemy = new(900), Second = new(901);
    private readonly List<(double At, string Cue, EntityId On)> _heard = [];
    private readonly HorseSoundDirector _director;
    private double _now;
    private double? _metres;  // between the horse and its owner
    private HorseWind? _wind;
    private bool _bare;

    public SoundDirectorTests()
    {
        HorseEvents.Reset();
        _director = new HorseSoundDirector((cue, on, _) => _heard.Add((Math.Round(_now, 2), cue, on)), (_, _) => _metres) { WindOf = _ => _wind, IsBare = _ => _bare };
        _director.Listen();
    }

    public void Dispose()
    {
        _director.Stop();
        HorseEvents.Reset();
    }

    private static HorseMoment At(EntityId horse) => new(horse, Owner, EntityId.None);

    private void Run(double seconds)
    {
        for (var left = seconds; left > 1e-9; left -= 0.05)
        {
            _now += 0.05;
            _director.Advance(0.05);
        }
    }

    private string[] Cues() => _heard.Select(h => h.Cue).ToArray();

    /// <summary>The horn, and the call in the window that it opened, as fast as anybody can.</summary>
    private void BlowAndCall(EntityId horse)
    {
        _director.Blown(Owner);
        HorseEvents.RaiseCalled(At(horse), null!);
    }

    [Fact]
    public void TheHornBlowsOnceAndTheHorseAnswersAsItDiesAway()
    {
        BlowAndCall(Horse);
        Run(2.7);
        Assert.Equal([(0.0, "war-horn-a", Owner)], _heard);
        Run(1.0);
        Assert.Equal(["war-horn-a", "whinny"], Cues());
        Assert.Equal(Horse, _heard[^1].On);
        Assert.InRange(_heard[^1].At, 2.85, 3.0);
    }

    /// <summary>The answer is the call's: it comes right after that, and only waits for a horn that still sounds.</summary>
    [Theory]
    [InlineData(0.5, 2.9)]
    [InlineData(2.0, 2.9)]
    [InlineData(2.8, 3.2)]
    [InlineData(10.0, 10.4)]
    public void TheHorseAnswersTheCallAndNotTheHorn(double called, double answers)
    {
        _director.Blown(Owner);
        Run(called);
        HorseEvents.RaiseCalled(At(Horse), null!);
        Run(4);
        Assert.Equal(["war-horn-a", "whinny"], Cues());
        Assert.InRange(_heard[^1].At, answers - 0.051, answers + 0.101);
    }

    [Fact]
    public void ACallFromTheWindowOrTheCommandBlowsNoHorn()
    {
        HorseEvents.RaiseCalled(At(Horse), null!);
        Run(3);
        Assert.Equal(["whinny"], Cues());
        Assert.InRange(_heard[0].At, 0.35, 0.6);
    }

    [Fact]
    public void TheHornSoundsThoughNothingIsCalled()
    {
        _director.Blown(Owner);  // it opens the window, and that is closed again
        Run(30);
        Assert.Equal(["war-horn-a"], Cues());
    }

    [Fact]
    public void AHorseMountedByTheCallHasNoAnswerDue()
    {
        HorseEvents.RaiseCalled(At(Horse), null!);
        Run(0.1);
        HorseEvents.RaiseMounted(new(Horse, Owner, Owner), null!);
        Run(3);
        Assert.Equal(["mount", "nicker"], Cues());
        HorseEvents.RaiseArrived(At(Horse), null!);  // a catch-up later: the call is long answered
        Run(3);
        Assert.DoesNotContain("whinny", Cues());
    }

    [Fact]
    public void AHorseCalledFromBesideItAnswersWithItsNickerOnceMounted()
    {
        HorseEvents.RaiseCalled(At(Horse), null!);  // "Ride" in the window: the climb begins at once
        Run(0.1);
        HorseEvents.RaiseClimbing(new(Horse, Owner, Owner), MountSide.Left, 0.64, null!);
        Run(1.45);
        HorseEvents.RaiseMounted(new(Horse, Owner, Owner), null!);
        Run(5);
        Assert.Equal(["mount", "nicker"], Cues());
    }

    [Fact]
    public void AHorseHasOneVoice()
    {
        BlowAndCall(Horse);
        Run(3.2);                                       // its answer has just begun
        HorseEvents.RaiseMounted(new(Horse, Owner, Owner), null!);
        Run(5);
        Assert.Equal(["war-horn-a", "whinny", "mount"], Cues());

        HorseEvents.RaiseArrived(At(Other), null!);     // it greets its owner, and is called in the middle of it
        Run(0.4);
        _heard.Clear();
        HorseEvents.RaiseCalled(At(Other), null!);
        var from = _now;
        Run(5);
        Assert.Equal(["whinny"], Cues());
        Assert.InRange(_heard[0].At - from, 1.6, 1.8);
    }

    [Fact]
    public void AHorseThatCameToTheCallNickersOnceItStandsByItsOwner()
    {
        _metres = 22;
        BlowAndCall(EntityId.None);
        Run(1);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(3);
        _metres = 5;                                    // sooner here than its answer is over
        Run(1.5);
        Assert.Equal(["war-horn-a", "whinny"], Cues());
        Run(2);
        Assert.Equal(["war-horn-a", "whinny", "nicker"], Cues());
        _metres = 30;
        Run(3);
        _metres = 4;
        Run(20);
        Assert.Equal(3, _heard.Count);                  // once for each call
    }

    [Theory]
    [InlineData(3.0)]   // no good place farther off: it is made beside its owner
    [InlineData(null)]  // gone, or this game can't say
    [InlineData(22.0)]  // it never gets there
    public void AHorseThatDidNotComeRunningOnlyWhinnies(double? metres)
    {
        _metres = metres;
        HorseEvents.RaiseCalled(At(EntityId.None), null!);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(40);
        _metres = 3;
        Run(5);
        Assert.Equal(["whinny"], Cues());
    }

    /// <summary>The demo of 12-22: horn, answer, arrival, up, a ride, down.</summary>
    [Fact]
    public void ADaysRideSoundsAsInTheDemo()
    {
        var on = new HorseMoment(Horse, Owner, Owner);
        _metres = 22;
        BlowAndCall(EntityId.None);
        Run(1);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(8);
        _metres = 4;
        Run(3.1);
        HorseEvents.RaiseClimbing(on, MountSide.Left, 1.24, null!);
        Run(2);
        HorseEvents.RaiseMounted(on, null!);
        Run(20);
        HorseEvents.RaiseFeetDown(on, null!);
        Run(0.4);
        HorseEvents.RaiseDismounted(on, null!);
        Run(5);
        Assert.Equal(["war-horn-a", "whinny", "nicker", "mount", "nicker", "dismount", "nicker"], Cues());
        Assert.InRange(_heard[1].At, 2.85, 3.0);
        Assert.InRange(_heard[2].At, 9.9, 10.1);
        Assert.InRange(_heard[4].At - _heard[3].At, 0.65, 0.8);
        Assert.InRange(_heard[6].At - _heard[5].At, 1.35, 1.5);
    }

    [Fact]
    public void ARiddenHorseDoesNotAnswer()
    {
        HorseEvents.RaiseCalled(new(Horse, Owner, Rider: new EntityId(2)), null!);
        Run(3);
        Assert.Empty(_heard);
    }

    [Fact]
    public void AHorseThatWasAwayAnswersWhenItAppears()
    {
        BlowAndCall(EntityId.None);
        Run(5);
        Assert.DoesNotContain("whinny", Cues());
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(1);
        Assert.Equal(["war-horn-a", "whinny"], Cues());
        Assert.InRange(_heard[^1].At, 5.25, 5.4);
    }

    [Fact]
    public void ACallThatMovesTheHorseStillGetsOneAnswerFromTheNewBody()
    {
        BlowAndCall(Horse);
        Run(0.2);
        HorseEvents.RaiseLeaving(At(Horse), null!);
        HorseEvents.RaiseArrived(At(Other), null!);
        Run(4);
        var answer = Assert.Single(_heard, h => h.Cue == "whinny");
        Assert.Equal(Other, answer.On);
        Assert.InRange(answer.At, 2.85, 3.0);
        Assert.DoesNotContain("nicker", Cues());
    }

    [Fact]
    public void ASecondHornWhileTheFirstStillSoundsIsSilent()
    {
        BlowAndCall(Horse);
        Run(0.5);
        BlowAndCall(Horse);
        Run(4);
        Assert.Equal(["war-horn-a", "whinny"], Cues());
    }

    [Fact]
    public void TwoOwnersCallingAtOnceEachGetTheirOwnHornAndAnswer()
    {
        var friend = new EntityId(2);
        BlowAndCall(Horse);
        Run(0.3);
        _director.Blown(friend);
        HorseEvents.RaiseCalled(new(Other, friend, EntityId.None), null!);
        Run(4);
        Assert.Equal([Owner, Horse], _heard.Where(h => h.On == Owner || h.On == Horse).Select(h => h.On));
        Assert.Equal([friend, Other], _heard.Where(h => h.On == friend || h.On == Other).Select(h => h.On));
        Assert.Equal(4, _heard.Count);
    }

    [Fact]
    public void AHorseThatFallsOrLeavesTakesItsDueSoundsAlongButNotTheHorn()
    {
        BlowAndCall(Horse);
        Run(0.1);
        HorseEvents.RaiseDowned(At(Horse), null!);
        Run(3);
        Assert.Equal(["war-horn-a"], Cues());
    }

    [Fact]
    public void AWorldThatEndsTakesEverythingDueAlong()
    {
        BlowAndCall(Horse);
        _director.Forget();
        Run(3);
        Assert.Equal(["war-horn-a"], Cues());
    }

    [Fact]
    public void ACatchUpBesideItsOwnerIsANickerNotOften()
    {
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(2);
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(2);
        Assert.Equal(["nicker"], Cues());
    }

    [Fact]
    public void EveryMomentOfGettingOnAndOffHasItsSoundWhereItHappens()
    {
        var on = new HorseMoment(Horse, Owner, Owner);
        HorseEvents.RaiseClimbing(on, MountSide.Left, 0.9, null!);
        HorseEvents.RaiseStepped(on, null!);
        HorseEvents.RaiseStepped(on, null!);
        HorseEvents.RaiseInStirrup(on, MountSide.Left, null!);
        HorseEvents.RaiseMounted(on, null!);
        Assert.Equal([("boots", Owner), ("boots", Owner), ("stirrup", Horse), ("tack-shift", Horse), ("mount", Horse)], _heard.Select(h => (h.Cue, h.On)));
        // Without a saddle there is nothing that creaks under them.
        _heard.Clear();
        _bare = true;
        HorseEvents.RaiseInStirrup(on, MountSide.Left, null!);
        HorseEvents.RaiseLeavingSeat(on, MountSide.Left, null!);
        Assert.DoesNotContain(_heard, h => h.Cue == "tack-shift");
        _bare = false;
        Run(5);
        Assert.Equal("nicker", _heard[^1].Cue);
        _heard.Clear();
        HorseEvents.RaiseLeavingSeat(on, MountSide.Left, null!);
        HorseEvents.RaiseFeetDown(on, null!);
        HorseEvents.RaiseDismounted(on, null!);
        Run(3);
        Assert.Equal([("tack-shift", Horse), ("dismount", Owner), ("nicker", Horse)], _heard.Select(h => (h.Cue, h.On)));
    }

    [Fact]
    public void WhoIsThrownLandsWithAThudOfTheirOwnAndTheHorseSaysNothing()
    {
        HorseEvents.RaiseThrown(new(Horse, EntityId.None, Owner), null!);
        Run(5);
        Assert.Equal([("rider-thud", Owner)], _heard.Select(h => (h.Cue, h.On)));
    }

    [Fact]
    public void UpAndDownAgainAtOnceIsOneNicker()
    {
        HorseEvents.RaiseMounted(new(Horse, Owner, Owner), null!);
        Run(1);
        HorseEvents.RaiseFeetDown(new(Horse, Owner, Owner), null!);
        Run(5);
        Assert.Equal(["mount", "nicker", "dismount"], Cues());
    }

    [Fact]
    public void ARideCutShortMakesNoSoundOfItsOwn()
    {
        HorseEvents.RaiseStepped(new(Horse, Owner, Owner), null!);  // the climb is broken off here
        Run(3);
        Assert.Equal(["boots"], Cues());
        HorseEvents.RaiseDismounted(At(Horse), null!);              // thrown: neither the seat nor the ground was left on purpose
        Run(3);
        Assert.Equal(["boots"], Cues());
    }

    [Fact]
    public void AHorseHelpedUpNickersOnceItStands()
    {
        // As the keeper raises it: the body it stands up in is new.
        HorseEvents.RaiseArrived(At(Horse), null!);
        HorseEvents.RaiseRevived(At(Horse), null!);
        Run(6);
        var nicker = Assert.Single(_heard);
        Assert.Equal(("nicker", Horse), (nicker.Cue, nicker.On));
        Assert.InRange(nicker.At, HorseSoundDirector.StandsAgainAfter, HorseSoundDirector.StandsAgainAfter + 0.06);
        Assert.True(nicker.At > HorseClips.Seconds(HorseClips.Rise));
    }

    [Fact]
    public void AHorseHelpedUpAfterACallNickersToo()
    {
        HorseEvents.RaiseCalled(At(EntityId.None), null!);  // it lies at home: the call lays it at its owner's feet
        Run(6);
        _metres = 12;
        HorseEvents.RaiseArrived(At(Horse), null!);
        HorseEvents.RaiseRevived(At(Horse), null!);
        Run(2);
        _metres = 3;
        Run(10);
        Assert.Equal(["nicker"], Cues());
    }

    private void Gait(HorseGait from, HorseGait to) => HorseEvents.RaiseGaitChanged(At(Horse), from, to, null!);

    [Fact]
    public void ALongGallopLeavesItBlowingWhenItPullsUp()
    {
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(2.5);
        Gait(HorseGait.Gallop, HorseGait.Airborne);  // a jump does not give it its breath back
        Run(0.5);
        Gait(HorseGait.Airborne, HorseGait.Gallop);
        Run(2);
        Gait(HorseGait.Gallop, HorseGait.Trot);
        Run(1);
        Assert.Empty(_heard);
        Gait(HorseGait.Trot, HorseGait.Standing);
        Run(3);
        Assert.Equal(["breath-heavy", "breath-heavy", "snort"], Cues());
    }

    /// <summary>Its rider hears it before it is out of breath, and it blows when it pulls up, however short the last gallop was.</summary>
    [Fact]
    public void AHorseThatHasLittleBreathLeftIsHeardAtTheGallop()
    {
        _wind = new HorseWind(Mounts.Default.Gaits);
        var rules = new WindRules(Limits: true, Lasts: 25, Returns: 12);
        Gait(HorseGait.Canter, HorseGait.Gallop);
        for (var i = 0; i < 18 * 20; i++) Works(WindEffort.Strains);
        Assert.Empty(_heard);
        for (var i = 0; i < 7 * 20; i++) Works(WindEffort.Strains);
        Assert.InRange(_heard.Count, 2, 4);
        Assert.All(_heard, h => Assert.Equal("breath-heavy", h.Cue));
        Assert.All(_heard.Zip(_heard.Skip(1)), p => Assert.True(p.Second.At - p.First.At > 2));

        Gait(HorseGait.Gallop, HorseGait.Canter);
        _heard.Clear();
        for (var i = 0; i < 3 * 20; i++) Works(WindEffort.Canters);
        Assert.Empty(_heard);
        Gait(HorseGait.Canter, HorseGait.Standing);
        Run(3);
        Assert.Equal(["breath-heavy", "breath-heavy", "snort"], Cues());

        void Works(WindEffort effort)
        {
            _wind.Step(0.05, effort, rules);
            Run(0.05);
        }
    }

    /// <summary>On a server where horses don't tire nothing warns of it, and it blows after a gallop all the same.</summary>
    /// <summary>A pegasus is heard like a galloping horse: while its wings work and little breath is left. A glide and a jump are silent.</summary>
    [Fact]
    public void ATiredPegasusIsHeardWhileItsWingsWork()
    {
        var rules = WindRules.Of(new HorseRules());
        _wind = new HorseWind(Mounts.Default.Gaits);
        void Flies(double seconds, double strains)
        {
            for (var left = seconds; left > 1e-9; left -= 0.05)
            {
                _wind!.Fly(0.05, new AirEffort(strains * 0.05, 0, strains > 0), rules);
                Run(0.05);
            }
        }
        HorseEvents.RaiseGaitChanged(At(Horse), HorseGait.Gallop, HorseGait.Airborne, null!);
        Flies(18, 1);
        Assert.Empty(_heard);                                                  // a good part of it is left
        Flies(5.5, 1);
        Assert.Equal(["breath-heavy", "breath-heavy", "breath-heavy"], Cues());
        Assert.InRange(_heard[1].At - _heard[0].At, 2.1, 2.3);                 // as often as at a gallop
        Flies(5, 0);
        Assert.Equal(3, _heard.Count);
        Flies(0.5, 1);
        Assert.Equal(4, _heard.Count);
        HorseEvents.RaiseGaitChanged(At(Horse), HorseGait.Airborne, HorseGait.Standing, null!);
        Flies(3, 1);
        Assert.Equal(4, _heard.Count);
    }

    [Fact]
    public void AHorseThatCannotTireIsNotHeardAtTheGallop()
    {
        var winds = new HorseWinds(static () => new HorseRules { HorsesTire = false });
        var body = new HorseBody(new EntityId(7), default, default, Liveries.Default);
        winds.Add(body);
        _wind = winds.Heard(body.Horse);
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(60);
        Assert.Empty(_heard);
        Gait(HorseGait.Gallop, HorseGait.Standing);
        Run(3);
        Assert.Equal(["breath-heavy", "breath-heavy", "snort"], Cues());
    }

    [Fact]
    public void AShortGallopOrALongRestLeavesItQuiet()
    {
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(3);
        Gait(HorseGait.Gallop, HorseGait.Walk);
        Run(3);
        Gait(HorseGait.Walk, HorseGait.Gallop);
        Run(6);
        Gait(HorseGait.Gallop, HorseGait.Trot);
        Run(HorseSoundDirector.RestedAfter + 1);
        Gait(HorseGait.Trot, HorseGait.Walk);
        Run(3);
        Assert.Empty(_heard);
    }

    [Fact]
    public void GallopingOffAgainOrFallingCutsTheBlowingShort()
    {
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(5);
        Gait(HorseGait.Gallop, HorseGait.Standing);
        Run(0.4);
        Gait(HorseGait.Standing, HorseGait.Gallop);
        Run(5);
        Assert.Equal(["breath-heavy"], Cues());
        Gait(HorseGait.Gallop, HorseGait.Standing);
        HorseEvents.RaiseDowned(At(Horse), null!);
        Run(3);
        Assert.Equal(["breath-heavy"], Cues());
    }

    [Fact]
    public void GettingDownAtAGallopLeavesItBlowingToo()
    {
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(5);
        HorseEvents.RaiseDismounted(At(Horse), null!);  // the ride ends in the gallop: no gait follows it
        Run(4);
        Assert.Equal(["breath-heavy", "breath-heavy", "snort"], Cues());

        // Nor does it nicker while it blows.
        _heard.Clear();
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(5);
        Gait(HorseGait.Gallop, HorseGait.Standing);
        HorseEvents.RaiseFeetDown(At(Horse), null!);
        Run(6);
        Assert.Equal(["dismount", "breath-heavy", "breath-heavy", "snort"], Cues());

        // And the time it stood about does not count as galloping on the next ride.
        _heard.Clear();
        Run(60);
        Gait(HorseGait.Canter, HorseGait.Gallop);
        Run(1);
        Gait(HorseGait.Gallop, HorseGait.Walk);
        Run(4);
        Assert.Empty(_heard);
    }

    /// <summary>Out of the air into something: the thud, its hooves, and then it says what it thinks of that.</summary>
    [Fact]
    public void ACrashIsHeardAndThenTheHorse()
    {
        // A clip that brings its own needs none of ours.
        HorseEvents.RaiseCrashed(At(Horse), 30, true, null!);
        Run(1.5);
        Assert.Empty(Cues());
        HorseEvents.RaiseCrashed(At(Horse), 30, false, null!);
        Run(0.5);
        Assert.Equal(["trample-hit", "land"], Cues());
        Run(1);
        Assert.Equal(3, Cues().Length);
        Assert.StartsWith("snort", Cues()[2]);
    }

    [Fact]
    public void BlowsThudOnWhatTheyHitOncePerBody()
    {
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Enemy, 9f, null!);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Enemy, 9f, null!);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Trample, Second, 9f, null!);
        Run(1);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Kick, Enemy, 0f, null!);
        HorseEvents.RaiseBlowLanded(At(Horse), HorseBlow.Rear, EntityId.None, 0f, null!);
        Assert.Equal(["trample-hit", "trample-hit", "hoof-hit", "hoof-hit"], Cues());
        Assert.Equal([Enemy, Second, Enemy, Horse], _heard.Select(h => h.On));
    }

    [Fact]
    public void AStoppedDirectorHearsNothing()
    {
        _director.Stop();
        HorseEvents.RaiseStepped(At(Horse), null!);
        HorseEvents.RaiseClimbing(At(Horse), MountSide.Left, 1, null!);
        HorseEvents.RaiseInStirrup(At(Horse), MountSide.Left, null!);
        HorseEvents.RaiseMounted(At(Horse), null!);
        HorseEvents.RaiseLeavingSeat(At(Horse), MountSide.Left, null!);
        HorseEvents.RaiseFeetDown(At(Horse), null!);
        HorseEvents.RaiseCalled(At(Horse), null!);
        HorseEvents.RaiseRevived(At(Horse), null!);
        Run(3);
        Assert.Empty(_heard);
    }
}
