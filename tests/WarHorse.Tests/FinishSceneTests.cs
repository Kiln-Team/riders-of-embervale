// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The scene in which somebody finishes a dragon (<see cref="FinishScene"/>): its one clock, and that they are let go on every way out of it, once.</summary>
public sealed class FinishSceneTests
{
    /// <summary>The running game, as far as the scene knows it.</summary>
    internal sealed class Stage(double comes = 1) : IFinishStage
    {
        internal double Clock;
        internal FinisherIs? Now;
        internal readonly List<(double At, string What)> Did = [];
        internal readonly List<double?> Went = [];

        public FinisherIs Finisher => Now ?? (Clock >= comes ? FinisherIs.Stands : FinisherIs.Comes);
        public void Begins() => Did.Add((Clock, "begins"));
        internal bool FailsOnStep, FailsAtEnd;
        public void Goes(double? at, double seconds)
        {
            if (FailsOnStep) throw new InvalidOperationException("the seat stopped answering");
            Went.Add(at);
        }
        public void Strikes() => Did.Add((Clock, "strikes"));
        public void Ends(FinishEnd how)
        {
            How = how;
            Did.Add((Clock, how == FinishEnd.Whole ? "ends" : "ends early"));
            if (FailsAtEnd) throw new ArgumentException("the screen is gone");
        }
        /// <summary>What the line in the log says of it.</summary>
        internal FinishEnd? How;
        internal string[] Trace => [.. Did.Select(static d => d.What)];
        internal double When(string what) => Did.Single(d => d.What == what).At;
    }

    private static readonly EntityId Ada = new(11);

    [Fact]
    public void TheSceneNeverTakesControlWhenTheGameCannotProtectThem()
    {
        var shelter = new HuntShelter(() => 0, (_, _) => throw new InvalidOperationException("no hurt events"), _ => { });
        var held = false;
        Assert.Throws<InvalidOperationException>(() => LiveFinish.HoldForScene(shelter, Ada, _ => { held = true; return null; }));
        Assert.False(held);
        Assert.False(shelter.Any);

        var (keptOff, safeOff) = (false, false);
        var noShroud = new HuntShelter(() => 0, (_, _) => new OnDispose(() => keptOff = true), _ => { },
            (_, _) => throw new InvalidOperationException("no rules"));
        Assert.Throws<InvalidOperationException>(() => LiveFinish.HoldForScene(noShroud, Ada, _ => { held = true; return null; }));
        Assert.False(held);
        Assert.True(keptOff);
        Assert.False(noShroud.Any);

        keptOff = false;
        var cantHold = new HuntShelter(() => 0, (_, _) => new OnDispose(() => keptOff = true), _ => { },
            (_, _) => new OnDispose(() => safeOff = true));
        Assert.Throws<InvalidOperationException>(() => LiveFinish.HoldForScene(cantHold, Ada, _ => throw new InvalidOperationException("no walk hold")));
        Assert.True(keptOff);
        Assert.True(safeOff);
        Assert.False(cantHold.Any);
    }

    [Theory]
    [InlineData((int)FinishEnd.Whole)]
    [InlineData((int)FinishEnd.Skipped)]
    [InlineData((int)FinishEnd.CalledOff)]
    public void TheSceneProtectsFromTheShroudThroughTheSecondAfterExitAndEndsCleanly(int ending)
    {
        var how = (FinishEnd)ending;
        using var kiln = new KilnHarness();
        var mod = kiln.Load<HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var ada = kiln.Players.Join("Ada", position: new WorldPosition(4, 0, 0)).Entity;
        var other = kiln.Players.Join("Ed", position: new WorldPosition(8, 0, 0)).Entity;
        var her = kiln.Entities.Create(new WorldPosition(0, 0, 0));
        kiln.Step();
        kiln.Combat.SetHealth(ada, 100, 100);
        kiln.Combat.SetHealth(other, 100, 100);
        var clock = 10.0;
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var stage = kiln.As(mod, () => new LiveFinish(world, new LiveDragons(world, log), her, ada, null, log, _ => { }, () => clock));

        // Active from the prompt itself, before any tick, and only for the finisher.
        kiln.As(mod, () =>
        {
            Assert.True(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.True(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.Single(Kiln.Rules.Active);
            Assert.False(Kiln.Rules.Of(other).FreezeShroudTimer);
            Assert.False(Combat.GetHealth(other)!.Value.Invulnerable);
            Assert.True(Events.HasSubscribers<EntityFallEvent>());
        });

        // Hits on Ada are blocked while hits dealt by Ada still land.
        kiln.Step();
        kiln.Combat.Hit(ada, 25, other);
        kiln.Combat.Hit(other, 20, ada);
        kiln.Step(2);
        Assert.Equal(100, kiln.Combat.Health(ada)!.Current);
        Assert.Equal(80, kiln.Combat.Health(other)!.Current);

        // Stays on through the scene and straight into the second after exit without a tick gap.
        kiln.As(mod, () =>
        {
            stage.Begins();
            clock += 5.0;
            stage.Step(0.05);
            Assert.True(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.True(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.Single(Kiln.Rules.Active);

            stage.Ends(how);
            Assert.True(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.True(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.Single(Kiln.Rules.Active);
            Assert.False(stage.Rests);

            clock += FinishTimes.SafeAfter / 2;
            stage.Step(FinishTimes.SafeAfter / 2);
            Assert.True(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.True(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.False(stage.Rests);

            clock += FinishTimes.SafeAfter / 2 + 0.01;
            stage.Step(FinishTimes.SafeAfter / 2 + 0.01);
            Assert.False(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.False(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.Empty(Kiln.Rules.Active);
            Assert.False(Events.HasSubscribers<EntityFallEvent>());
            Assert.True(stage.Rests);
        });

        // Hits hurt Ada again once the second after exit is over.
        kiln.Combat.Hit(ada, 25, other);
        kiln.Step(2);
        Assert.Equal(75, kiln.Combat.Health(ada)!.Current);
        Assert.DoesNotContain(kiln.LogsOf(mod), static line => line.ToString().Contains("trouble ending", StringComparison.Ordinal));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void ForgetEndsShroudProtectionAtOnce(bool endedFirst)
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var ada = kiln.Players.Join("Ada", position: new WorldPosition(4, 0, 0)).Entity;
        var her = kiln.Entities.Create(new WorldPosition(0, 0, 0));
        kiln.Step();
        kiln.Combat.SetHealth(ada, 100, 100);
        var clock = 10.0;
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var stage = kiln.As(mod, () => new LiveFinish(world, new LiveDragons(world, log), her, ada, null, log, _ => { }, () => clock));

        kiln.As(mod, () =>
        {
            if (endedFirst) stage.Ends(FinishEnd.Whole);
            Assert.True(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.Single(Kiln.Rules.Active);
            stage.Forget();
            Assert.False(Kiln.Rules.Of(ada).FreezeShroudTimer);
            Assert.False(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.Empty(Kiln.Rules.Active);
            Assert.False(Events.HasSubscribers<EntityFallEvent>());
            Assert.True(stage.Rests);
        });
        Assert.DoesNotContain(kiln.LogsOf(mod), static line => line.ToString().Contains("trouble ending", StringComparison.Ordinal));
    }

    private sealed class OnDispose(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }

    public sealed class HandsMod : Mod;

    /// <summary>What they hold themselves is hidden while they have the spear, and comes back at the end. Where Kiln can't hide it, it is in the picture, and the scene goes on all the same.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void TheSceneGoesOnWithTheirOwnWeaponInThePicture(bool hides)
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var ada = kiln.Players.Join("Ada", position: new WorldPosition(4, 0, 0)).Entity;
        var her = kiln.Entities.Create(new WorldPosition(0, 0, 0));
        kiln.Step();
        Assert.True(Visuals.Available);
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var stage = kiln.As(mod, () => new LiveFinish(world, new LiveDragons(world, log), her, ada, null, log, _ => { }));
        bool[] Hidden() => [.. new[] { VisualSlot.MainHand, VisualSlot.Shield }.Select(slot => kiln.Visuals.Effective(ada, slot) is { Hidden: true })];

        // Kiln hides nothing for a call that comes from no mod.
        if (hides) kiln.As(mod, stage.Begins);
        else stage.Begins();
        Assert.Equal([false, hides], Hidden());
        Assert.Equal(hides ? LiveSpear.InHand : (ItemId?)null, kiln.Visuals.Effective(ada, VisualSlot.MainHand)?.Item);
        Assert.Equal(hides ? 0 : 1, kiln.LogsOf(mod).Count(static line => line.ToString().Contains("their own weapon stays in the picture: ", StringComparison.Ordinal)));
        Assert.Equal(FinisherIs.Comes, kiln.As(mod, () => stage.Finisher));

        kiln.As(mod, () => stage.Ends(FinishEnd.Skipped));
        Assert.Equal([false, false], Hidden());
        Assert.Null(kiln.Visuals.Effective(ada, VisualSlot.MainHand));
        Assert.DoesNotContain(kiln.LogsOf(mod), static line => line.ToString().Contains("trouble ending", StringComparison.Ordinal));
        kiln.As(mod, stage.Forget);
        Assert.True(stage.Rests);
    }

    [Theory]
    [InlineData((int)FinishEnd.Skipped, false), InlineData((int)FinishEnd.Skipped, true)]
    [InlineData((int)FinishEnd.Gone, false), InlineData((int)FinishEnd.Gone, true)]
    [InlineData((int)FinishEnd.CalledOff, false), InlineData((int)FinishEnd.Whole, true)]
    public void OnlyTheFinisherHoldsItAndOnlyTheNeckKeepsIt(int ending, bool struck)
    {
        var how = (FinishEnd)ending;
        using var kiln = new KilnHarness();
        var mod = kiln.Load<HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var ada = kiln.Players.Join("Ada", position: new WorldPosition(4, 0, 0)).Entity;
        var other = kiln.Players.Join("Ed", position: new WorldPosition(8, 0, 0)).Entity;
        var her = kiln.Entities.Create(new WorldPosition(0, 0, 0));
        kiln.Step();
        var log = mod.Context.Log;
        var world = new LiveWorld(null!, log);
        var neck = new LiveSpear(world, her, log);
        var stage = kiln.As(mod, () => new LiveFinish(world, new LiveDragons(world, log), her, ada, neck, log, _ => { }));
        VisualOverride? Hand() => kiln.Visuals.Effective(ada, VisualSlot.MainHand);

        kiln.As(mod, stage.Begins);
        Assert.Equal(LiveSpear.InHand, Hand()?.Item);
        Assert.True(Hand()!.Value.Flags.HasFlag(VisualOverrideFlags.ApplyWhenEmpty));
        Assert.True(kiln.Visuals.Effective(ada, VisualSlot.Shield)?.Hidden);
        Assert.Null(kiln.Visuals.Effective(other, VisualSlot.MainHand));
        if (struck)
        {
            kiln.As(mod, stage.Strikes);
            Assert.True(neck.Struck);
            kiln.As(mod, () => stage.Step(1.0 / 60));
            Assert.Equal(LiveSpear.InHand, Hand()?.Item);
            if (how == FinishEnd.Whole)
            {
                kiln.As(mod, () => stage.Step(1.0 / 60));
                Assert.True(Hand()?.Hidden);
            }
        }
        kiln.As(mod, () => stage.Ends(how));
        kiln.As(mod, stage.Forget);
        Assert.Null(Hand());
        Assert.Null(kiln.Visuals.Effective(ada, VisualSlot.Shield));
        Assert.Equal(!struck, neck.Over);
        Assert.True(stage.Rests);
        kiln.As(mod, neck.Ends);
        Assert.True(neck.Over);
    }

    private static (FinishScene Scene, Stage Stage) Runs(double to, double step = 1 / 30.0, Stage? stage = null, params (double At, Action<FinishScene, Stage> Does)[] does)
    {
        stage ??= new Stage();
        var scene = new FinishScene(Ada, stage);
        for (var next = 0; stage.Clock < to;)
        {
            stage.Clock += step;
            while (next < does.Length && stage.Clock >= does[next].At) does[next++].Does(scene, stage);
            scene.Tick(step);
        }
        return (scene, stage);
    }

    /// <summary>However long the server's steps are, everything falls in the first of them after its second, and nothing adds up.</summary>
    [Theory]
    [InlineData(1 / 120.0), InlineData(1 / 30.0), InlineData(0.1), InlineData(0.12), InlineData(0.4)]
    public void TheBlowAndTheEndComeInTheirSecond(double step)
    {
        var (scene, stage) = Runs(14, step);
        Assert.Equal(["begins", "strikes", "ends"], stage.Trace);
        var begins = stage.When("begins");
        Assert.InRange(begins, 1, 1 + step + 1e-9);
        Assert.InRange(stage.When("strikes") - begins, FinishTimes.Blow, FinishTimes.Blow + step + 1e-9);
        Assert.InRange(stage.When("ends") - begins, FinishTimes.Ends, FinishTimes.Ends + step + 1e-9);
        Assert.Equal((true, FinishSays.Struck), (scene.Over, scene.Says));
        // After its end nobody is moved any more.
        Assert.True(stage.Went[^1] < FinishTimes.Ends);
    }

    /// <summary>The whole server stands still for longer than all of it takes: she is dead, and they are free.</summary>
    [Fact]
    public void AServerThatStandsStillEndsItInOneStep()
    {
        var (scene, stage) = Runs(2);
        Assert.Equal(["begins"], stage.Trace);
        scene.Tick(20);
        Assert.Equal((true, FinishSays.Struck), (scene.Over, scene.Says));
        Assert.Equal(["begins", "strikes", "ends"], stage.Trace);
        scene.Tick(1);
        scene.Skip();
        scene.Breaks();
        Assert.Equal(3, stage.Did.Count);
    }

    [Fact]
    public void WhoeverNeverGetsThereFinishesHerAtOnce()
    {
        var (scene, stage) = Runs(6, stage: new Stage(comes: 100));
        Assert.Equal(FinishSays.AtOnce, scene.Says);
        Assert.Equal(["ends early"], stage.Trace);
        Assert.Equal(FinishEnd.TooLong, stage.How);
        Assert.InRange(stage.When("ends early"), FinishTimes.ThereWithin, FinishTimes.ThereWithin + 0.1);
    }

    /// <summary>They leave the game, die or are taken elsewhere; nothing carries them; they want no more of it; she is gone.</summary>
    [Theory]
    [InlineData("gone"), InlineData("cant"), InlineData("skips"), InlineData("breaks")]
    public void EveryWayOutLetsThemGoOnce(string how)
    {
        var before = how == "breaks" ? FinishSays.Lost : FinishSays.AtOnce;
        // On their way there, in the look, and after the blow.
        foreach (var at in (double[])[0.5, 2, 1 + FinishTimes.Blow - 0.1, 1 + FinishTimes.Blow + 0.5])
        {
            var (scene, stage) = Runs(14, does: (at, (s, g) =>
            {
                if (how == "gone") g.Now = FinisherIs.Gone;
                else if (how == "cant") g.Now = FinisherIs.Cant;
                else if (how == "skips") s.Skip();
                else s.Breaks();
            }));
            var struck = at > 1 + FinishTimes.Blow;
            Assert.Equal((true, struck ? FinishSays.Struck : before), (scene.Over, scene.Says));
            Assert.Equal((string[])[.. at > 1 ? ["begins"] : (string[])[], .. struck ? ["strikes"] : (string[])[], "ends early"], stage.Trace);
            Assert.InRange(stage.When("ends early"), at, at + 0.07);
            Assert.Equal(how switch { "gone" => FinishEnd.Gone, "cant" => FinishEnd.Cant, "skips" => FinishEnd.Skipped, _ => FinishEnd.CalledOff }, stage.How);
        }
    }

    /// <summary>What the server's own clock says of the blow counts, also in the very step in which they leave.</summary>
    [Fact]
    public void AnEndThatIsReachedInTheSameStepIsNone()
    {
        var (scene, stage) = Runs(FinishTimes.Ends);
        Assert.False(scene.Over);
        scene.Skip();
        scene.Tick(FinishTimes.Ends - scene.At!.Value + 0.001);
        Assert.Equal((true, FinishSays.Struck), (scene.Over, scene.Says));
        Assert.Equal("ends", stage.Trace[^1]);
    }
}
