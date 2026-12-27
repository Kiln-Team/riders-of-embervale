// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Somebody whom an animal has thrown on their back (src/Wild/Falls): they lie, get up, and are free again, whatever becomes of the animal.</summary>
public sealed class FallenTests : IDisposable
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);

    private readonly IDisposable _lives = WildCat.Lives();
    private readonly FakeWild _wild = new();

    public void Dispose() => _lives.Dispose();

    private static KnockDown How => WildCat.Life.Hunts!.Knocks!;
    private static RiderClips Clips => Mounts.Find(WildCat.Key)!.Rider;
    private Fallen? Falls(double ago = 0.1) => Fallen.Begin(_wild, _wild.World, Ann, Clips, How, ago);

    /// <summary>Seconds until it is over, and whoever holds it lets it go then.</summary>
    private double Lasts(Fallen fallen, Func<double, bool>? there = null)
    {
        for (var t = 0.0; t < 10; t += Dt)
            if (!fallen.Step(Dt, there?.Invoke(t) ?? true))
            {
                fallen.Dispose();
                return t + Dt;
            }
        throw new InvalidOperationException("they lie there for good");
    }

    [Fact]
    public void AFailedHoldLeavesNeitherThePoseNorTheOtherHold()
    {
        _wild.World.TakingDodge = static () => throw new InvalidOperationException("the player left");
        Assert.Throws<InvalidOperationException>(() => Falls());
        Assert.Single(_wild.World.WalkHolds);
        Assert.Equal(0, _wild.Held);
    }

    [Fact]
    public void TheyLieGetUpAndAreFree()
    {
        var fallen = Falls()!;
        Assert.Equal((1, 1), (_wild.World.WalkHolds.Count, _wild.World.DodgeHolds.Count));
        var first = Assert.Single(_wild.OnFoot);
        Assert.Equal((Ann, Clips.Full("player_knocked"), -0.1), (first.Player, first.Pose, first.StartsIn));
        Assert.InRange(Lasts(fallen), How.UpAfter + How.UpFor - 0.1 - Dt, How.UpAfter + How.UpFor - 0.1 + 2 * Dt);
        Assert.Equal([Clips.Full("player_knocked"), Clips.Full("player_gets_up")], _wild.OnFoot.Select(p => p.Pose));
        // It begins where the animal's clip has it, not a step later.
        Assert.InRange(_wild.OnFoot[1].StartsIn, -Dt, 0);
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Struck from the front they stop at once. Struck from behind they go on before its paws for a moment, and their dodge is held from the blow on all the same.</summary>
    [Fact]
    public void WhoIsStruckFromBehindGoesOnForAMoment()
    {
        var (world, behind) = (_wild.World, How.Behind!);
        Assert.Equal((0, KnockDown.RunsOn), (How.StopsAfter, behind.StopsAfter));
        const double ago = 0.03;
        using var fallen = Fallen.Begin(_wild, world, Ann, Clips, behind, ago)!;
        Assert.Equal((0, 1), (world.WalkHolds.Count, world.DodgeHolds.Count));
        var t = ago;
        for (; world.WalkHolds.Count == 0 && t < 1; t += Dt) Assert.True(fallen.Step(Dt, true));
        Assert.InRange(t, behind.StopsAfter, behind.StopsAfter + Dt);
        fallen.Step(Dt, true);
        Assert.Single(world.WalkHolds);
    }

    /// <summary>The second pose is there before the first one goes: they never stand up in between.</summary>
    [Fact]
    public void TheyDontStandBetweenTheTwo()
    {
        using var fallen = Falls()!;
        for (var t = 0.0; t < How.UpAfter + 0.2; t += Dt)
        {
            Assert.True(fallen.Step(Dt, true));
            Assert.Single(_wild.OnFoot, p => !p.Over);
        }
        Assert.Equal(2, _wild.OnFoot.Count);
    }

    /// <summary>Whoever wants to walk goes as soon as their feet carry them, and nobody sooner.</summary>
    [Fact]
    public void WalkingEndsItOnceTheirFeetCarryThem()
    {
        _wild.World.Walking.Add(Ann);
        Assert.InRange(Lasts(Falls()!), How.UpAfter + How.WalksAfter - 0.1 - Dt, How.UpAfter + How.WalksAfter - 0.1 + 2 * Dt);
        Assert.Equal(0, _wild.Held);
    }

    [Theory]
    [InlineData(0.3)]
    [InlineData(1.2)]
    public void WhoDiesOrLeavesIsLetGo(double after)
    {
        Assert.InRange(Lasts(Falls()!, t => t < after), after, after + 2 * Dt);
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>Without the clips nobody is held, and nothing shows.</summary>
    [Fact]
    public void WithoutTheClipTheyStayOnTheirFeet()
    {
        _wild.World.NoClip.Add(Clips.Full("player_knocked"));
        Assert.Null(Falls());
        Assert.Equal((0, 0), (_wild.Held, _wild.World.WalkHolds.Count));
    }

    [Fact]
    public void WithoutTheSecondClipTheyJustStand()
    {
        _wild.World.NoClip.Add(Clips.Full("player_gets_up"));
        Assert.InRange(Lasts(Falls()!), How.UpAfter - 0.1 - Dt, How.UpAfter - 0.1 + 2 * Dt);
        Assert.Equal(0, _wild.Held);
    }

    /// <summary>The two lie in two states of the player's graph (<see cref="RiderRoom"/>): in the same one the second would never begin.</summary>
    [Fact]
    public void WhoeverThrowsThemDownHasBothClipsSideBySide()
    {
        _lives.Dispose();
        foreach (var mount in Mounts.All)
            if (mount.Wild?.Hunts?.Knocks is { } how)
            {
                var (down, up) = (mount.Rider.OnFoot.ToList().IndexOf(how.Down), mount.Rider.OnFoot.ToList().IndexOf(how.Up));
                Assert.True(down >= 0 && up >= 0 && down % 2 != up % 2, $"{mount.Key}: {string.Join(", ", mount.Rider.OnFoot)}");
            }
    }

    /// <summary>Something goes wrong as they get their feet back: they get their dodge back all the same, and stand up.</summary>
    [Fact]
    public void WhateverGoesWrongTheyGetTheOtherKeysBack()
    {
        _wild.World.WalkTrips = static () => throw new InvalidOperationException("the game can't do it");
        var fallen = Falls()!;
        for (var t = 0.0; t < 10 && fallen.Step(Dt, true); t += Dt) { }
        fallen.Dispose();
        Assert.All(_wild.World.DodgeHolds, hold => Assert.True(hold.Disposed));
        Assert.All(_wild.OnFoot, pose => Assert.True(pose.Over));
    }

    [Theory]
    [InlineData("clips", """["player_knocked"]""")]
    [InlineData("gets_up", "[0.95, 0.5]")]
    [InlineData("away", "[1.4, 1.45]")]
    [InlineData("room", "0")]
    public void ItsNumbersHaveToMakeSense(string name, string value)
    {
        using var other = WildCat.Lives(herds => herds["hunts"]!["leap"]!["knocks"]![name] = System.Text.Json.Nodes.JsonNode.Parse(value));
        Assert.Contains(Mounts.Faults, fault => fault.Contains($"knocks.{name}"));
    }
}
