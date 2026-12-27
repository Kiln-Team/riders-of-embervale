// SPDX-License-Identifier: MIT
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>"Melee attacks while mounted work exactly once": the game counts the blows somebody strikes in the air, takes one, and starts over when they stand on the ground.</summary>
public sealed class AirBlowsTests
{
    private const int At = 92;
    private static readonly AimTold Rides = new(1, 0, 0, 0, AimArms.Blade);

    /// <summary>What the game does with a press, after what we do before it.</summary>
    private static bool Works(byte[] state, bool ground, bool presses, AimTold? told)
    {
        if (told is { } rider && AirBlows.Counted(rider, ref state[0], At)) state[At] = 0;
        if (ground) state[At] = 0;
        if (!presses || state[At] != 0) return false;
        if (!ground) state[At]++;
        return true;
    }

    private static int Strikes(int presses, bool ground, AimTold? told)
    {
        var state = new byte[104];
        return Enumerable.Range(0, presses * 60).Count(step => Works(state, ground, step % 60 == 0, told));
    }

    [Fact]
    public void TheGameTakesOneBlowInTheAirAndEveryBlowOnTheGround()
    {
        Assert.Equal(1, Strikes(6, ground: false, told: null));
        Assert.Equal(6, Strikes(6, ground: true, told: null));
    }

    [Fact]
    public void WhoRidesStrikesAsOftenAsTheyPress() => Assert.Equal(6, Strikes(6, ground: false, Rides));

    /// <summary>Whoever got off and jumps has one blow in the air like everybody.</summary>
    [Fact]
    public void WhoDoesNotRideKeepsTheGamesRule() => Assert.Equal(1, Strikes(6, ground: false, AimTold.Off));

    /// <summary>A player's own game takes what the server said some steps ago and works out every step since again, over and over. Each blow has to begin there in the very step of the key, whatever the lag, and in every time it is worked out.</summary>
    [Theory, InlineData(0), InlineData(1), InlineData(6), InlineData(12), InlineData(40)]
    public void ThePlayersOwnGameTakesEveryPressToo(int lag)
    {
        const int steps = 360, apart = 60;
        var server = new List<byte[]> { new byte[104] };
        for (var step = 0; step < steps; step++)
        {
            var next = (byte[])server[^1].Clone();
            Assert.Equal(step % apart == 0, Works(next, ground: false, step % apart == 0, Rides));
            server.Add(next);

            var own = (byte[])server[Math.Max(0, step - lag)].Clone();
            for (var again = Math.Max(0, step - lag); again <= step; again++)
                Assert.True(Works(own, ground: false, again % apart == 0, Rides) == (again % apart == 0), $"step {again}, worked out in step {step}");
        }
    }

    /// <summary>A server without this version of the mod still counts, and a game that keeps the number elsewhere has no place for us.</summary>
    [Fact]
    public void NothingIsTouchedWhereNothingIsCounted()
    {
        var state = new byte[104];
        Assert.False(AirBlows.Counted(Rides, ref state[0], At));
        state[At] = 3;
        Assert.True(AirBlows.Counted(Rides, ref state[0], At));
        Assert.False(AirBlows.Counted(AimTold.Off, ref state[0], At));
        Assert.False(AirBlows.Counted(Rides, ref state[0], -1));
    }
}

/// <summary>"Heavy blows from the saddle met nobody": for the key held down the game takes another blow in the air than on the ground, and a rider is in the air to it.</summary>
public sealed class OnTheGroundTests
{
    private const ulong Ground = 1UL << 1, Running = 1UL << 7, Fights = 1UL << 40;
    private const ulong Press = 1, Tap = 2, Hold = 4, Release = 8, SkillHeld = 1UL << 9;
    private static readonly BlowFooting At = new(24, Ground, 40, 0xF, 0xE00);
    private static readonly EntityId Rider = new(8893), Other = new(8894);
    private static readonly AimTold Rides = new(1, 0, 0, 0, AimArms.Blade);

    private readonly OnTheGround _it = new();
    private readonly byte[] _actor = new byte[64], _input = new byte[64];

    public OnTheGroundTests() => TakesOff();

    private ulong States
    {
        get => BitConverter.ToUInt64(_actor, At.States);
        set => BitConverter.TryWriteBytes(_actor.AsSpan(At.States), value);
    }

    private ulong Keys { set => BitConverter.TryWriteBytes(_input.AsSpan(At.Keys), value); }

    private void Puts(AimTold told, EntityId? who = null) => _it.Puts(who ?? Rider, told, ref _actor[0], ref _input[0], At);
    private void TakesOff(EntityId? who = null) => _it.TakesOff(who ?? Rider, ref _actor[0], At);

    /// <summary>What a sword has for the key held down, in the game's own order: the heavy one with its mark for the ground, one without for the air. The hit of the heavy blow asks for the mark.</summary>
    private (string Blow, bool Marked) Chooses() => (States & Ground) != 0 ? ("heavy", true) : ("light, then heavy", false);

    [Theory, InlineData("Shield"), InlineData("Blade"), InlineData("Long"), InlineData("Pair")]
    public void ARiderWithABladeStrikesTheHeavyBlowOfTheGround(string arms)
    {
        States = Running;
        Keys = Hold;
        Assert.Equal(("light, then heavy", false), Chooses());
        Puts(Rides with { Arms = Enum.Parse<AimArms>(arms) });
        Assert.Equal(("heavy", true), Chooses());
        TakesOff();
        Assert.Equal(Running, States);
    }

    [Theory, InlineData(Press), InlineData(Tap), InlineData(Hold), InlineData(Release), InlineData(Press | Hold)]
    public void EveryKeyOfABlowCounts(ulong keys)
    {
        Keys = keys;
        Puts(Rides);
        Assert.Equal(Ground, States);
    }

    /// <summary>A bow, a staff and a wand stay as they were, and so do empty hands.</summary>
    [Theory, InlineData("None"), InlineData("Bow"), InlineData("Staff"), InlineData("Wand")]
    public void WhatIsNoBladeIsLeftOut(string arms)
    {
        States = Running;
        Keys = Hold;
        Puts(Rides with { Arms = Enum.Parse<AimArms>(arms) });
        Assert.Equal(Running, States);
    }

    [Fact]
    public void WhoDoesNotRideIsLeftOut()
    {
        Keys = Hold;
        Puts(AimTold.Off);
        Puts(Rides with { Pose = 0 });
        Assert.Equal(0UL, States);
    }

    /// <summary>Some weapons have a skill for the ground alone, a leap: it has to stay out of the saddle, with the key of a blow down as well. And without a key nothing is chosen.</summary>
    [Theory, InlineData(0UL), InlineData(SkillHeld), InlineData(SkillHeld | Hold), InlineData(1UL << 5)]
    public void OnlyTheKeyOfABlowCounts(ulong keys)
    {
        Keys = keys;
        Puts(Rides);
        Assert.Equal(0UL, States);
    }

    /// <summary>Whoever stands on the ground by the game's own word, in the step they get on, stays there.</summary>
    [Fact]
    public void WhoStandsThereAnywayIsNotTakenOff()
    {
        States = Ground;
        Keys = Hold;
        Puts(Rides);
        TakesOff();
        Assert.Equal(Ground, States);
    }

    /// <summary>What the game made of them in between is kept: the one bit is ours.</summary>
    [Fact]
    public void WhatTheGameChangedMeanwhileStays()
    {
        States = Running;
        Keys = Hold;
        Puts(Rides);
        States = States & ~Running | Fights;
        TakesOff();
        Assert.Equal(Fights, States);
    }

    /// <summary>They are taken off without a word about who they are by then: off the horse, dead or with a bow in hand. And once only: what the game says later is its own.</summary>
    [Fact]
    public void TheyAreTakenOffWhateverBecameOfThemAndOnlyOnce()
    {
        Keys = Hold;
        Puts(Rides);
        Keys = 0;
        TakesOff();
        Assert.Equal(0UL, States);
        States = Ground;
        TakesOff();
        Assert.Equal(Ground, States);
    }

    /// <summary>What comes after the game's choice is a stage of its own, made ready on its own and off on its own: without it nobody is left standing there.</summary>
    [Fact]
    public void NobodyIsPutThereWhereNobodyTakesThemOff()
    {
        var fresh = new OnTheGround();
        Keys = Hold;
        fresh.Puts(Rider, Rides, ref _actor[0], ref _input[0], At);
        Assert.Equal(0UL, States);

        Puts(Rides);
        Assert.Equal(Ground, States);
        States = 0; // the game's own word, a step later
        Puts(Rides);
        Puts(Rides, Other);
        Assert.Equal(0UL, States);
    }

    /// <summary>The last rider gets off while the game chooses: the stage after it asks on its own whether anybody rides, and has to run for who still stands there.</summary>
    [Fact]
    public void SomebodyWhoStandsThereIsWaitedFor()
    {
        Assert.False(_it.Holds);
        Keys = Hold;
        Puts(Rides);
        Assert.True(_it.Holds);
        TakesOff();
        Assert.False(_it.Holds);
    }

    [Fact]
    public void OneRiderIsNotTakenForAnother()
    {
        Keys = Hold;
        Puts(Rides);
        TakesOff(Other);
        Assert.Equal(Ground, States);
        TakesOff();
        Assert.Equal(0UL, States);
    }

    /// <summary>A player's own game works a step out again and again: it comes out the same each time, and leaves nothing.</summary>
    [Fact]
    public void EveryTimeAStepIsWorkedOutIsTheSame()
    {
        States = Running;
        Keys = Hold;
        for (var again = 0; again < 40; again++)
        {
            Puts(Rides);
            Assert.Equal(("heavy", true), Chooses());
            TakesOff();
            Assert.Equal(Running, States);
        }
    }
}
