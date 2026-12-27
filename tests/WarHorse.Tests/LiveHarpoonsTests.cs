// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The harpoon throwers in the running game, as far as Kiln's offline server goes: it has things and creatures, but can neither build nor fasten. On a real server nobody ever saw one, with all tests green,
/// because none of them asked anything of a thing as Kiln has it.</summary>
public sealed class LiveHarpoonsTests
{
    private const double Step = 1 / 20.0;
    private static readonly WorldPosition s_at = new(1000, 200, -500);

    private static HungBody Top(Logger log) => new(HarpoonPlay.Tops[0], new(Vector3.Zero, Quaternion.Identity), new HorseShow(log, "A harpoon thrower"), log);

    /// <summary>What Kiln puts there for us is alive and has no serial: that has only what was spawned. The throwers are asked for all the same, as soon as somebody is near.</summary>
    [Fact]
    public void TheyAreAskedForOnAThingWithoutASerial()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var solid = kiln.Entities.Create(s_at);
        kiln.Step();
        kiln.As(mod, () =>
        {
            var thing = EntityRef.Of(solid);
            Assert.Equal((false, false, true), (thing.IsNone, thing.HasSerial, thing.IsAlive));

            var top = Top(mod.Context.Log);
            LiveHarpoons.Carries(solid, [top], Step, s_at, 0, near: false);
            Assert.Equal(HungBody.NotAsked, top.Lacks);
            LiveHarpoons.Carries(solid, [top], Step, s_at, 0, near: true);
            // This server has no creatures of ours, and says so: it was asked. A trap that never asks gives nothing up either.
            Assert.StartsWith("it didn't come: ", top.Lacks);
            for (var t = 0.0; t < HungBody.Most * (HungBody.Again + 2 * Step); t += Step) LiveHarpoons.Carries(solid, [top], Step, s_at, 0, near: true);
            Assert.True(top.GivenUp);
        });
    }

    /// <summary>Where the thing is gone nothing is made that would hang on nothing.</summary>
    [Fact]
    public void NothingIsAskedForOnAThingThatIsGone()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var solid = kiln.Entities.Create(s_at);
        kiln.Step();
        Assert.True(kiln.Entities.Destroy(solid));
        kiln.Step();
        kiln.As(mod, () =>
        {
            var top = Top(mod.Context.Log);
            foreach (var on in new[] { solid, EntityId.None })
                for (var i = 0; i < 100; i++) LiveHarpoons.Carries(on, [top], Step, s_at, 0, near: true);
            Assert.Equal(HungBody.NotAsked, top.Lacks);
        });
    }

    /// <summary>The log says once that they are ready.</summary>
    [Fact]
    public void TheLogSaysOnceThatTheyAreReady()
    {
        ThrowersCome come = new();
        Assert.Empty(Said(come, 3, near: true, ready: false));
        Assert.Equal(["both stand and are ready"], Said(come, 60, near: true, ready: true));
        // The game puts them away while nobody is near, and makes them again: that is nothing new.
        Assert.Empty(Said(come, 600, near: false, ready: false));
        Assert.Empty(Said(come, 3, near: true, ready: false));
        Assert.Empty(Said(come, 60, near: true, ready: true));
    }

    /// <summary>And once what they wait for, if they aren't ready after half a minute with somebody near.</summary>
    [Fact]
    public void TheLogSaysOnceWhatTheyWaitFor()
    {
        ThrowersCome come = new();
        Assert.Empty(Said(come, 600, near: false, ready: false));
        Assert.Empty(Said(come, ThrowersCome.Patience - 1, near: true, ready: false));
        var line = Assert.Single(Said(come, 600, near: true, ready: false));
        Assert.EndsWith(": nobody has asked for it", line);
        // They come after all.
        Assert.Equal(["both stand and are ready"], Said(come, 60, near: true, ready: true));
        Assert.Empty(Said(come, 600, near: true, ready: false));
    }

    private static List<string> Said(ThrowersCome come, double seconds, bool near, bool ready)
    {
        List<string> said = [];
        for (var t = 0.0; t < seconds; t += Step)
            if (come.Step(Step, near, ready, static () => HungBody.NotAsked) is { } line) said.Add(line);
        return said;
    }
}
