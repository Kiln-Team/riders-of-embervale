// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A controller's left stick click is Sprint and Sneak at once, and the stick says which (Nexus report 1206965: "pressing L3 causes my character to dismount").</summary>
public sealed class OneButtonTests
{
    private const double Dt = 1 / 60.0;
    private const PlayerInputButtons Sprint = PlayerInputButtons.Sprint, Sneak = PlayerInputButtons.Sneak, Click = Sprint | Sneak, None = PlayerInputButtons.None;
    private const PlayerInputFields All = PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint;

    /// <summary>What a player holds, step by step, as Kiln tells it.</summary>
    private sealed class Pad(bool stays = true)
    {
        private readonly OneButton _button = new();
        private PlayerInputButtons _was;
        private ulong _step;

        internal PlayerInputSample Last { get; private set; }

        internal PlayerInputSample Step(PlayerInputButtons held, float forward = 0)
        {
            Last = new(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, All, ++_step, _step, new(0, forward), Vector3.UnitZ, held, held & ~_was, _was & ~held);
            _was = held;
            return _button.Of(Last, stays);
        }

        internal PlayerInputSample Again() => _button.Of(Last, stays);
    }

    [Fact]
    public void WithTheStickPushedItIsSprintAndStaysOnUntilTheNextClick()
    {
        var pad = new Pad();
        pad.Step(None, 1);
        var first = pad.Step(Click, 1);
        Assert.Equal((Sprint, Sprint), (first.Held, first.Pressed));
        // Read twice in one step, both say the same.
        Assert.Equal(first, pad.Again());
        var on = pad.Step(Click, 1);
        Assert.Equal((Sprint, None), (on.Held, on.Pressed));
        for (var i = 0; i < 120; i++) Assert.Equal((Sprint, None, None), Keys(pad.Step(None, 1)));
        Assert.Equal((None, None, None), Keys(pad.Step(Click, 1)));
        Assert.Equal((None, None, None), Keys(pad.Step(None, 1)));
        Assert.Equal(Sprint, pad.Step(Click, 1).Held);
    }

    [Fact]
    public void LettingGoOfTheStickEndsTheSprint()
    {
        var pad = new Pad();
        pad.Step(Click, 1);
        Assert.Equal(Sprint, pad.Step(None, 0.5f).Held);
        Assert.Equal((None, None, Sprint), Keys(pad.Step(None, 0.1f)));
        Assert.Equal((None, None, None), Keys(pad.Step(None, 1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.3f)]
    [InlineData(-0.3f)]
    public void WithTheStickAtRestItIsSneakForAsLongAsItIsDown(float stick)
    {
        var pad = new Pad();
        Assert.Equal((Sneak, Sneak, None), Keys(pad.Step(Click, stick)));
        // Whoever pushes the stick with the button still down goes on sneaking: under water that is the way down.
        Assert.Equal((Sneak, None, None), Keys(pad.Step(Click, 1)));
        Assert.Equal((None, None, Sneak), Keys(pad.Step(None, 1)));
        Assert.Equal((None, None, None), Keys(pad.Step(None, 1)));
    }

    /// <summary>Where a taming asks for Sprint and a way, it is the button that counts, each time it goes down.</summary>
    [Fact]
    public void ForATamingSprintLastsAsLongAsTheButton()
    {
        var pad = new Pad(stays: false);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal((Sprint, Sprint, None), Keys(pad.Step(Click, -1)));
            Assert.Equal((Sprint, None, None), Keys(pad.Step(Click, -1)));
            Assert.Equal((None, None, Sprint), Keys(pad.Step(None, -1)));
        }
        Assert.Equal((Sneak, Sneak, None), Keys(pad.Step(Click)));
    }

    /// <summary>With a key for each, nothing is ever changed: both held, one after the other, in any order.</summary>
    [Fact]
    public void AKeyboardIsLeftAlone()
    {
        var pad = new Pad();
        foreach (var held in (PlayerInputButtons[])[None, Sprint, Click, Sneak, Click, Sprint, None, Sneak, None, Sprint | PlayerInputButtons.Jump, Click | PlayerInputButtons.Jump, None])
            foreach (var stick in (float[])[1, 0])
            {
                var told = pad.Step(held, stick);
                Assert.Equal(pad.Last, told);
            }
    }

    /// <summary>They put the controller down and take the keyboard.</summary>
    [Fact]
    public void AKeyOfItsOwnEndsIt()
    {
        var pad = new Pad();
        pad.Step(Click, 1);
        pad.Step(None, 1);
        Assert.Equal((Sneak, Sneak, None), Keys(pad.Step(Sneak, 1)));
        Assert.Equal((None, None, Sneak), Keys(pad.Step(None, 1)));
        Assert.Equal((Sprint, Sprint, None), Keys(pad.Step(Sprint, 1)));
        Assert.Equal((None, None, Sprint), Keys(pad.Step(None, 1)));
    }

    [Fact]
    public void WhatIsNotFreshOrNotKnownIsLeftAsItIs()
    {
        var button = new OneButton();
        Assert.Equal(default, button.Of(default));
        var stale = new PlayerInputSample(PlayerInputStatus.Stale, PlayerInputSource.Replicated, All, 5, 9, default, default, 0, 0, 0);
        Assert.Equal(stale, button.Of(stale));
        var blind = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Sneak, 6, 9, Vector2.UnitY, default, Sneak, Sneak, 0);
        Assert.Equal(blind, button.Of(blind));
    }

    // ------------------------------------------------------------------------------------------------------- in the saddle

    private static readonly EntityId Rider = new(1), Horse = new(2048);
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));

    private sealed class Outing
    {
        private readonly SaddleCoordinator _saddle;
        private PlayerInputButtons _was;
        private ulong _step;

        internal Outing()
        {
            World.Characters[Rider] = Owner;
            World.Places[Horse] = new(0, 0, 0);
            World.SetHealth(Horse, 500, 500);
            _saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            _saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default));
            World.Press(Rider, Horse);
            World.SeatAll();
            Go(1);
            Assert.Equal(1, Rides);
        }

        internal FakeWorld World { get; } = new();
        internal int Rides => _saddle.RideCount;
        internal double Speed => World.Driven[^1].Speed;

        internal void Go(double seconds, float forward = 0, PlayerInputButtons held = 0)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                _step++;
                World.Input.Current = new(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, All, _step, _step, new(0, forward), Vector3.UnitZ, held, held & ~_was, _was & ~held);
                _was = held;
                World.Obey(Horse, Dt);
                _saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
            }
        }
    }

    /// <summary>The report: the click threw them off. Now it gallops as with the key held, and only a click with the stick at rest gets them off.</summary>
    [Fact]
    public void AClickInTheSaddleGallopsAndGetsOffOnlyWithTheStickAtRest()
    {
        var (pad, board, walks) = (new Outing(), new Outing(), new Outing());
        foreach (var ride in (Outing[])[pad, board, walks]) ride.Go(2, 1);
        pad.Go(0.1, 1, Click);
        pad.Go(4.9, 1);
        board.Go(5, 1, Sprint);
        walks.Go(5, 1);
        Assert.Equal(1, pad.Rides);
        Assert.Equal(board.Speed, pad.Speed, 0.01);
        Assert.True(pad.Speed > walks.Speed + 1, $"{pad.Speed} and {walks.Speed} without");

        // Another click, and it runs as it did before.
        pad.Go(0.1, 1, Click);
        pad.Go(5, 1);
        Assert.Equal(1, pad.Rides);
        Assert.Equal(walks.Speed, pad.Speed, 0.05);

        pad.Go(4);
        Assert.Equal(1, pad.Rides);
        pad.Go(0.1, 0, Click);
        pad.Go(2);
        Assert.Equal(0, pad.Rides);
    }

    /// <summary>On their own dragon: the click is her hard beat of wings, not the way down.</summary>
    [Fact]
    public void AClickOnADragonDoesntLandHer()
    {
        var (pad, board) = (FakeOwn.Flying(), FakeOwn.Flying());
        pad.Hold(1, 0, Click).Run(0.1);
        pad.Hold(1).Run(6);
        board.Hold(1, 0, Sprint).Run(6.1);
        Assert.Equal((OwnPhase.Flies, OwnPhase.Flies), (pad.Ride.Phase, board.Ride.Phase));
        Assert.Equal(board.Dragon.Velocity.Length(), pad.Dragon.Velocity.Length(), 0.5);
        Assert.Equal(board.Dragon.At.Y, pad.Dragon.At.Y, 1.0);
    }

    private static (PlayerInputButtons Held, PlayerInputButtons Pressed, PlayerInputButtons Released) Keys(in PlayerInputSample of) => (of.Held, of.Pressed, of.Released);
}
