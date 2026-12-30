// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Getting up, sitting, getting down: what a player may do, what they read, and that nothing of a ride outlives it.</summary>
public sealed class SaddleTests : IDisposable
{
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    // The same character id on another account is another player.
    private static readonly CharacterKey Friend = new(6, Owner.Id);
    private static readonly EntityId Rider = new(16), Other = new(17), Horse = new(2048);

    private readonly FakeWorld _world = new() { SeatBody = Horse };
    private readonly SaddleCombatEngine _combat;
    private readonly SaddleCoordinator _saddle;
    private readonly Moments _moments = new();
    private ulong _step;

    public SaddleTests()
    {
        _world.Characters[Rider] = Owner;
        _world.Characters[Other] = Friend;
        _world.Places[Horse] = new(0, 0, 0);
        _world.SetHealth(Horse, 500, 500);
        _combat = new SaddleCombatEngine(_world);
        _saddle = new SaddleCoordinator(_world, _combat, null!);
        _saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default));
    }

    public void Dispose() => _moments.Dispose();

    private void Tick(int steps = 1)
    {
        for (var i = 0; i < steps; i++) _saddle.Tick(new SaddleTick(++_step, 1 / 60.0));
    }

    private void Ride()
    {
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Tick();
        Assert.Equal(Rider, _saddle.RiderOf(Horse));
    }

    private void Crouch()
    {
        _world.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Sneak);
        Tick();
    }

    [Fact]
    public void ThePromptSaysRideAndFallsBackToTheGamesOwnWord()
    {
        Assert.Equal("prompt/ride", _world.Prompts[Horse].Text);

        _world.RefuseOwnWords = true;
        _saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default));
        Assert.Null(_world.Prompts[Horse].Text);
        Assert.Empty(_world.Warnings);
    }

    [Fact]
    public void AFallenHorsesHelpPromptFallsBackToTheGamesOwnWord()
    {
        var lying = new EntityId(2049);
        var helped = EntityId.None;
        _world.RefuseOwnWords = true;
        _saddle.OfferHelp(lying, Owner, player => { helped = player; return Task.FromResult(StableReply.Done("")); });
        Assert.True(_world.Prompts.TryGetValue(lying, out var prompt));
        Assert.Null(prompt.Text);
        Assert.Empty(_world.Warnings);
        _world.Press(Rider, lying);
        Assert.Equal(Rider, helped);
    }

    [Fact]
    public void OnlyTheOwnerMountsUntilFriendsMay()
    {
        _world.Press(Other, Horse);
        Assert.Empty(_world.Boarded);
        Assert.Equal(["ride/not-yours"], _world.KeysTold(Other));

        _world.Rules.FriendsMayRide = true;
        _world.Press(Other, Horse);
        Assert.Single(_world.Boarded);
        Assert.Equal(Other, _saddle.RiderOf(Horse));
    }

    /// <summary>One who sits on a wild horse that bucks presses the key beside their own.</summary>
    [Fact]
    public void NobodySitsOnTwoHorses()
    {
        _saddle.SitsElsewhere = player => player == Rider;
        _world.Press(Rider, Horse);
        Assert.Empty(_world.Boarded);
        Assert.Equal(["horse/get-down-first"], _world.KeysTold(Rider));
        Assert.False(_saddle.Carries(Rider));
        _saddle.SitsElsewhere = static _ => false;
        Ride();
        Assert.True(_saddle.Carries(Rider));
        Assert.False(_saddle.Carries(Other));
    }

    [Fact]
    public void AFallenHorseCarriesNobody()
    {
        _world.SetHealth(Horse, 0, 500);
        Assert.Equal("ride/fallen", _saddle.Mount(Rider, Horse).Key);
        Assert.Empty(_world.Boarded);
    }

    [Fact]
    public void OfTwoWhoRaceForTheSaddleOneGetsItAndTheOtherIsTold()
    {
        _world.Rules.FriendsMayRide = true;
        _world.Press(Rider, Horse);
        _world.Press(Other, Horse);
        _world.SeatAll();
        Tick();

        Assert.Equal(Rider, _saddle.RiderOf(Horse));
        Assert.Equal(1, _saddle.RideCount);
        Assert.Equal(["ride/taken"], _world.KeysTold(Other));
    }

    [Theory]
    [InlineData(RideReason.OutOfRange, "ride/closer")]
    [InlineData(RideReason.Ineligible, "ride/needs-mod")]
    [InlineData(RideReason.ProtectionUnavailable, "ride/off")]
    [InlineData(RideReason.RiderBusy, "ride/other-ride")]
    [InlineData(RideReason.AuthorityLost, "ride/no-control")]
    [InlineData(RideReason.Unavailable, "ride/off")]
    [InlineData(RideReason.Stale, "ride/unconfirmed")]
    public void ARefusalIsASentenceNeverACode(RideReason reason, string key)
    {
        _world.RefuseBoarding = reason;
        Assert.Equal(key, _saddle.Mount(Rider, Horse).Key);
        Assert.NotEqual(key, Texts.Get("en", key));
        Assert.DoesNotContain(reason.ToString(), Texts.Get("en", key));
    }

    [Fact]
    public void EveryReasonTheSeatKnowsHasWordsOrIsMeantToBeSilent()
    {
        foreach (var reason in Enum.GetValues<RideReason>())
        {
            var refused = SaddlePolicy.Refused(reason);
            Assert.True(Texts.EnglishLines.ContainsKey(refused.Key), refused.Key);
            if (SaddlePolicy.Ended(reason) is { } ended) Assert.True(Texts.EnglishLines.ContainsKey(ended.Key), ended.Key);
        }
    }

    [Fact]
    public void WithoutSeatsTheHorseStillComesAndThePlayerIsToldOnce()
    {
        var world = new FakeWorld { NoRiding = "players can't be carried" };
        world.Characters[Rider] = Owner;
        var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!);
        Assert.False(saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default)));
        Assert.False(saddle.Offer(new HorseBody(new EntityId(2049), Owner, default, "black")));

        Assert.Empty(world.Prompts);
        Assert.Contains("ride/off", world.KeysTold(Rider));
        Assert.Contains("players can't be carried", Assert.Single(world.Warnings));
    }

    /// <summary>Newer Kilns call riding off too when a part of it didn't start: there is no prompt then, so what helps has to be said here.</summary>
    [Fact]
    public void WhereRidingDidntStartTheOwnerReadsThatItHasToBeStartedAgain()
    {
        var world = new FakeWorld { NoRiding = "nobody can get on a seat until the next start", NoSeats = "attachments.root did not start" };
        world.Characters[Rider] = Owner;
        var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!);
        Assert.False(saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default)));
        Assert.Equal(["ride/start-again"], world.KeysTold(Rider));
        Assert.Empty(world.Prompts);
    }

    /// <summary>A horse tamed out of a herd keeps the body it had there, and Kiln takes the gaits of no other creature for it: asked for the war horse's
    /// it said no, and the horse ran in its walk (lab, 12-23).</summary>
    [Theory]
    [InlineData(false, Liveries.Default, "war-horse")]
    [InlineData(true, Liveries.Default, "wild-horse")]
    [InlineData(false, "grey", "war-horse-grey")]
    [InlineData(true, "grey", "wild-horse-grey")]
    public void AHorseGoesInTheGaitsOfTheBodyItHas(bool wasWild, string coat, string creature)
    {
        _saddle.Offer(new HorseBody(Horse, Owner, default, coat, WasWild: wasWild));
        Ride();
        Assert.Equal(creature, Assert.Single(_world.GaitsOf));
    }

    [Fact]
    public void ARideHoldsPoseCameraGaitsAndRollAndTakesThePromptAway()
    {
        Ride();
        Assert.Single(_world.Views);
        Assert.Single(_world.Gaits);
        Assert.Single(_world.DodgeHolds);
        Assert.False(_world.Prompts.ContainsKey(Horse));
        Assert.Equal(1, _combat.TrackedCount);
        Assert.Equal(["Mounted"], _moments.Names);
        Assert.Equal(new HorseMoment(Horse, Rider, Rider), _moments.Last);
    }

    [Fact]
    public void CrouchGetsDownButNotAPressFromBeforeTheRide()
    {
        // Held while mounting, and pressed again in the first half second.
        _world.Input.Current = FakeWorld.Keys(1, PlayerInputButtons.Sneak);
        Ride();
        Tick(10);
        Crouch();
        Assert.Equal(1, _saddle.RideCount);

        // That same old press is still readable when the half second is over.
        Tick(40);
        Assert.Equal(1, _saddle.RideCount);

        Crouch();
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
        Assert.Equal(["Mounted", "Dismounted"], _moments.Names);
        Assert.True(_world.Prompts.ContainsKey(Horse));
    }

    [Fact]
    public void AnOldSampleThatArrivesLateIsNoPress()
    {
        ulong last = 55;
        Assert.False(SaddlePolicy.PressedCrouch(56, 1, ref last, FakeWorld.Keys(54, PlayerInputButtons.Sneak)));
        Assert.Equal(55UL, last);
    }

    [Fact]
    public void TheDismountCommandAnswersInBothCases()
    {
        Assert.Equal("ride/on-foot", _saddle.Dismount(Rider).Key);
        Ride();
        Assert.Equal("ride/on-foot", _saddle.Dismount(Other).Key);
        Assert.Equal("ride/down", _saddle.Dismount(Rider).Key);
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void ASeatThatDoesNotLetGoIsNotCalledADismount()
    {
        Ride();
        _world.EndAnswer = (RideStatus.Active, RideReason.AttachmentRefused);
        Assert.Equal("horse/try-again", _saddle.Dismount(Rider).Key);
        Assert.Equal(1, _saddle.RideCount);
        Assert.False(_world.Views[0].Stopped);

        Tick(40);
        Crouch();
        Assert.Equal(["horse/try-again"], _world.KeysTold(Rider));
        _world.EndAnswer = (RideStatus.Ended, RideReason.Voluntary);
        Crouch();
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void ARideThatKilnForgotLeavesNothingBehind()
    {
        Ride();
        _world.Seats.Clear();
        Tick();
        Assert.Equal(0, _world.Held);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _combat.TrackedCount);
        Ride();
    }

    [Fact]
    public void WhileTheSeatLooksForGroundTheHorseIsLetGoAndThePoseStays()
    {
        Ride();
        _world.EndAnswer = (RideStatus.Exiting, RideReason.Voluntary);
        _saddle.Dismount(Rider);
        Assert.True(_world.Gaits[0].Stopped);
        Assert.True(_world.DodgeHolds[0].Disposed);
        Assert.False(_world.Views[0].Stopped);

        Tick();
        Assert.Empty(_world.Told);
        _world.SetSeat(RideStatus.Ended, RideReason.Voluntary);
        Tick();
        Assert.True(_world.Views[0].Stopped);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Empty(_world.Told);
    }

    [Fact]
    public void AQuickRemountWaitsOnlyForTheCamera()
    {
        _world.CamerasLinger = true;
        Ride();
        _saddle.Dismount(Rider);
        Assert.False(_world.Views[0].Drained);

        Ride();
        Assert.Equal(2, _world.Views.Count);
        Assert.False(_world.Gaits[1].Stopped);
        Assert.True(_world.Views[1].CameraBlockedAtStart);
        Assert.True(_world.Views[1].CameraBlocked);

        _world.Views[0].CameraStillOut = false;
        Tick(2);
        Assert.False(_world.Views[1].CameraBlocked);
        Assert.Equal(1, _saddle.ViewCount);
    }

    [Fact]
    public void ARideThatTheServerEndsSaysSoInWords()
    {
        Ride();
        _world.SetSeat(RideStatus.Ended, RideReason.Forced);
        Tick();
        Assert.Equal(["ride/ended-for-you"], _world.KeysTold(Rider));
        Assert.Equal(0, _world.Held);
    }

    [Fact]
    public void ARiderWhoLeavesTheGameLeavesNothingBehind()
    {
        Ride();
        _world.Characters.Remove(Rider);
        Tick();
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
        Assert.Equal(0, _combat.TrackedCount);
        Assert.Empty(_world.Told);
        Assert.Equal(1, _world.EndCalls);
    }

    [Fact]
    public void AnotherPlayerInTheSameSlotGetsNothingOfTheRide()
    {
        Ride();
        _world.Characters[Rider] = Friend;
        var hit = new SaddleHurtContext { Target = Rider, Attacker = Other, Amount = 20 };
        _combat.ProcessHurt(ref hit);
        Assert.False(hit.Canceled);
        Tick();
        Assert.Equal(0, _world.Held);
        Assert.Empty(_world.Told);
    }

    /// <summary>Their own horse has its prompt there too, and the press says what helps.</summary>
    [Fact]
    public void OnTheirOwnHorseTheyReadThatRidingHasToBeStartedAgain()
    {
        _world.NoSeats = "creature_control.ground did not start";
        Assert.Equal("ride/start-again", _saddle.Mount(Rider, Horse).Key);
        Assert.Contains(_world.Notes, n => n.Contains("creature_control.ground did not start"));
        Assert.Empty(_world.Seats);
        _world.NoSeats = null;
        Assert.True(_saddle.Mount(Rider, Horse).Ok);
    }

    [Fact]
    public void OnTheirOwnHorseSomebodyKilnCantNameReadsWhatHelps()
    {
        _world.Nameless.Add(Rider);
        Assert.Equal("ride/unconfirmed", _saddle.Mount(Rider, Horse).Key);
        Assert.Contains(_world.Notes, n => n.Contains("Kiln can't name the player's body"));
        _world.Nameless.Clear();
        Assert.True(_saddle.Mount(Rider, Horse).Ok);
    }

    /// <summary>Only what is off for good in this start counts: what still waits for the world comes by itself.</summary>
    [Theory]
    [InlineData("attachments.root", CapabilityState.Unavailable, CapabilityReason.Policy, true)]
    [InlineData("attachments.root", CapabilityState.Unavailable, CapabilityReason.Faulted, true)]
    [InlineData("attachments.root", CapabilityState.Pending, CapabilityReason.Session, false)]
    [InlineData("creature_control", CapabilityState.Unavailable, CapabilityReason.ServiceMissing, true)]
    [InlineData("creature_control.ground", CapabilityState.Unavailable, CapabilityReason.Policy, true)]
    [InlineData("creature_control.ground", CapabilityState.Unavailable, CapabilityReason.Session, false)]
    [InlineData("players.input.move", CapabilityState.Unavailable, CapabilityReason.Faulted, true)]
    [InlineData("players.input.move", CapabilityState.Unavailable, CapabilityReason.Unknown, false)]
    [InlineData("attachments.player", CapabilityState.Unavailable, CapabilityReason.Policy, false)]
    public void WhatASeatNeedsAndDidNotStartIsNamed(string row, CapabilityState state, CapabilityReason reason, bool missing)
    {
        var why = SeatParts.Missing(name => name == row ? new(name, state, reason, "the hooks were refused", "kiln.world")
            : new(name, CapabilityState.Available, CapabilityReason.None, "", "kiln.world"));
        Assert.Equal(missing ? $"{row} did not start: the hooks were refused" : null, why);
    }

    [Fact]
    public void AHorseWhoseBodyIsGoneEndsItsRide()
    {
        Ride();
        _saddle.Withdraw(Horse);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _world.Held);
        Assert.Empty(_world.Prompts);
        Assert.Equal("ride/not-now", _saddle.Mount(Rider, Horse).Key);
    }

    [Fact]
    public void WhenTheHorseFallsAFriendInTheSaddleReadsItToo()
    {
        _world.Rules.FriendsMayRide = true;
        _world.Press(Other, Horse);
        _world.SeatAll();
        Tick();
        // The seat doesn't let go at the first try.
        _world.EndAnswer = (RideStatus.Active, RideReason.AttachmentRefused);
        _saddle.HorseFell(Horse);
        Assert.Equal(Other, _saddle.RiderOf(Horse));
        _world.EndAnswer = (RideStatus.Exiting, RideReason.Voluntary);
        Tick();
        Assert.True(_world.Gaits[0].Stopped);
        _world.SetHealth(Horse, 0, 500);
        _world.SetSeat(RideStatus.Ended, RideReason.Forced);
        Tick();
        Assert.Equal(["ride/horse-fell"], _world.KeysTold(Other));
        Assert.Equal(0, _world.Held);
        // Nobody rides a horse that lies there.
        Assert.False(_world.Prompts.ContainsKey(Horse));
    }

    [Fact]
    public void TheWorldsEndGivesEverythingBack()
    {
        Ride();
        _saddle.Reset();
        Assert.Equal(0, _world.Held);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(0, _combat.TrackedCount);
        Assert.False(_combat.HasActiveSubscriptions);
        Assert.Equal(1, _world.EndCalls);
        Tick();
    }

    /// <summary>What goes wrong in one ride ends that ride, once: after five errors in a minute Kiln would switch the mod off for everybody.</summary>
    [Fact]
    public void AnErrorInOneRideEndsItAndNothingElse()
    {
        Ride();
        _world.Trips = _ => throw new IndexOutOfRangeException("made up");
        for (var i = 0; i < 30; i++) Tick();
        Assert.Contains("made up", Assert.Single(_world.Warnings), StringComparison.Ordinal);
        Assert.Equal((0, 0, 1), (_saddle.RideCount, _world.Held, _world.EndCalls));
        Assert.True(_world.Views[0].Stopped);
        _world.Trips = null;
        Ride();
        Tick();
        Assert.Equal(1, _saddle.RideCount);
    }

    /// <summary>An error while the rider is still being moved leaves Kiln busy on that step: the broken ride's seat is ended again once the move arrives.</summary>
    [Fact]
    public void ABrokenRideDuringAMoveStillEndsItsSeat()
    {
        _world.CanMoveRiders = true;
        _world.MoveTakes = 2;
        _world.Places[Rider] = new(1.2, 0, 0);
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Tick();
        Assert.True(_world.MoveOnItsWay);
        var seat = Assert.Single(_world.Seats).Key;
        _world.Trips = _ => throw new IndexOutOfRangeException("made up");
        Tick();
        _world.Trips = null;
        Assert.Equal((0, RideStatus.Active), (_saddle.RideCount, _world.Seats[seat].Status));
        _world.StepMoves();
        _world.StepMoves();
        Assert.False(_world.MoveOnItsWay);
        Tick();
        Assert.Equal(RideStatus.Ended, _world.Seats[seat].Status);
    }

    /// <summary>Remounting the same horse before a broken ride's retry runs can get the exact same seat back from Kiln: the retry must not end the new ride.</summary>
    [Fact]
    public void RemountingTheSameHorseKeepsItsSeatOutOfBrokenRetries()
    {
        Ride();
        var seat = Assert.Single(_world.Seats).Key;
        _world.EndAnswer = (RideStatus.Active, RideReason.None);
        _world.Trips = _ => throw new IndexOutOfRangeException("made up");
        Tick();
        _world.Trips = null;
        Assert.Equal((0, RideStatus.Active), (_saddle.RideCount, _world.Seats[seat].Status));
        _world.Press(Rider, Horse);
        Assert.Equal(1, _saddle.RideCount);
        _world.EndAnswer = (RideStatus.Ended, RideReason.Voluntary);
        Tick(5);
        Assert.Equal((1, RideStatus.Active), (_saddle.RideCount, _world.Seats[seat].Status));
    }

    /// <summary>The view goes on after the ride until the camera is back. What goes wrong there would go wrong in every step too, and nobody's ride is left to end for it.</summary>
    [Fact]
    public void AnErrorInAViewAfterItsRideEndsThatViewAndNothingElse()
    {
        _world.CamerasLinger = true;
        Ride();
        Tick(40);
        Crouch();
        Assert.Equal((0, 1), (_saddle.RideCount, _saddle.ViewCount));
        _world.Views[0].Trips = _ => throw new IndexOutOfRangeException("made up");
        Tick(30);
        Assert.Contains("made up", Assert.Single(_world.Warnings), StringComparison.Ordinal);
        Assert.Equal(0, _saddle.ViewCount);
        Ride();
    }

    /// <summary>An error in the middle of getting off: the camera still comes back, and the next one finds the prompt.</summary>
    [Fact]
    public void WhatGoesWrongAsARideEndsLeavesNeitherTheViewNorThePromptBehind()
    {
        _world.CamerasLinger = true;
        Ride();
        Tick(40);
        var view = _world.Views[0];
        view.Trips = what =>
        {
            if (what != "stop") return;
            view.Trips = null;
            throw new IndexOutOfRangeException("made up");
        };
        Crouch();
        Assert.Equal((0, 0, true, true), (_saddle.RideCount, _world.Held, view.Stopped, _world.Prompts.ContainsKey(Horse)));
        Assert.Equal(1, _saddle.ViewCount);
        view.CameraStillOut = false;
        Tick();
        Assert.Equal(0, _saddle.ViewCount);
    }

    [Fact]
    public void TheRidersPoseChangesInTheStepInWhichKilnsDriverChangesTheHorsesClip()
    {
        _world.CanShowLegs = false;
        Ride();
        foreach (var (state, gait) in ((uint, HorseGait)[])[(HorseClips.WalkId, HorseGait.Walk), (HorseClips.IdOf(Legs.Trot), HorseGait.Trot),
            (HorseClips.RunId, HorseGait.Canter), (HorseClips.SprintId, HorseGait.Gallop), (HorseClips.IdleId, HorseGait.Standing)])
        {
            _world.Gaits[0].RequestedState = state;
            Tick();
            Assert.Equal(gait, _world.Views[0].Shown[^1].Gait);
        }
        Assert.Equal(["Mounted", "Walk", "Trot", "Canter", "Gallop", "Standing"], _moments.Names);
    }

    [Fact]
    public void WithoutTheJumpOfTheGameNothingPretendsToJump()
    {
        _world.JumpAvailable = false;
        Ride();
        _world.Input.Current = FakeWorld.Keys(_step + 1, PlayerInputButtons.Jump);
        Tick();
        // The horse runs up a bank.
        for (var i = 1; i < 20; i++)
        {
            _world.Places[Horse] = new(0, i * 0.05, 0);
            Tick();
        }
        Assert.Empty(_world.Clips);
        Assert.DoesNotContain("Jumped", _moments.Names);
    }
}
