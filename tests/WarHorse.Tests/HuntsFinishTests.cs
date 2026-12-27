// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;
using Stage = WarHorse.Tests.FinishSceneTests.Stage;

namespace WarHorse.Tests;

/// <summary>Somebody takes "Finish it", and what becomes of her, of the hunt and of all others on every way out of the scene.</summary>
public sealed partial class HuntsTests
{
    /// <summary>A hunt in which she lies dazed, with both of them at her head, and one step of everything in it.</summary>
    private sealed class Finish
    {
        internal readonly Meadow Meadow;
        internal readonly Hunts Hunts;
        internal readonly List<(EntityId Who, Stage Stage)> Stages = [];
        internal readonly List<EntityId> Asked = [];

        internal Finish(bool scene = true)
        {
            (Meadow, Hunts, _) = Dazed();
            Meadow.Hunt.Put(FakeHunt.Bo, Meadow.Hunt.Hunters[FakeHunt.Ada].At);
            Hunts.Climbs = p =>
            {
                Asked.Add(p);
                return StableReply.Done("");
            };
            if (scene) Meadow.Stage = p =>
            {
                Stages.Add((p, new Stage()));
                return Stages[^1].Stage;
            };
            For(Step);
        }

        internal Stage Stage => Stages[^1].Stage;
        internal HuntMind Mind => Hunts.Mind!;
        internal Finish For(double seconds, double step = Step)
        {
            for (var t = 0.0; t < seconds - 1e-9; t += step)
            {
                foreach (var (_, stage) in Stages) stage.Clock += step;
                Hunts.Tick(step);
                if (Mind is { Over: false }) Meadow.Hunt.Moves();
            }
            return this;
        }

        internal Finish Takes(EntityId who)
        {
            Meadow.Offer!.Finishes!(who);
            return this;
        }
    }

    [Fact]
    public void AFailedSeatRequestStillFinishesHerForBothHunters()
    {
        var one = new Finish();
        one.Meadow.Stage = _ => throw new InvalidOperationException("the seat is unavailable");
        one.Takes(FakeHunt.Bo).For(1);
        Assert.Equal(HuntEnd.Killed, one.Mind.End);
        Assert.Equal(HuntClips.Killed, Assert.Single(one.Meadow.Hunt.Deaths));
        Assert.Contains(FakeHunt.Ada, one.Mind.Hurt.Keys);
        Assert.Contains(FakeHunt.Bo, one.Mind.Hurt.Keys);
    }

    [Theory, InlineData(0.3), InlineData(2), InlineData(6)]
    public void AFailedStepReleasesThePlayerAndStillCountsOneDeath(double after)
    {
        var one = new Finish().Takes(FakeHunt.Bo).For(after);
        one.Stage.FailsOnStep = one.Stage.FailsAtEnd = true;
        one.For(Step);
        Assert.Equal(HuntEnd.Killed, one.Mind.End);
        Assert.Null(one.Meadow.Offer);
        Assert.False(one.Hunts.Busy);
        Assert.Contains(FakeHunt.Ada, one.Mind.Hurt.Keys);
        Assert.Contains(FakeHunt.Bo, one.Mind.Hurt.Keys);
        one.For(5);
        Assert.Single(one.Stage.Trace, what => what == "ends early");
        Assert.Single(one.Meadow.Hunt.Deaths);
    }

    [Fact]
    public void AFailedStopStillTakesThePromptsAway()
    {
        var one = new Finish();
        one.Meadow.Breaks = true;
        Assert.Throws<InvalidOperationException>(() => one.Hunts.Stop());
        Assert.Null(one.Meadow.Offer);
        Assert.False(one.Hunts.Busy);
        Assert.Equal(0, one.Meadow.Left[^1]);
    }

    [Fact]
    public void WhenSheCannotBeBeatenAnyMoreTheOfferAndSeatEnd()
    {
        var one = new Finish();
        var old = one.Meadow.Offer!.Finishes!;
        one.Meadow.Hunt.Beatable = false;
        one.For(Step);
        Assert.Null(one.Meadow.Offer!.Finishes);
        old(FakeHunt.Ada);
        Assert.Empty(one.Meadow.Hunt.Deaths);
        one.Meadow.Hunt.Beatable = true;
        one.For(Step).Takes(FakeHunt.Bo).For(2);
        one.Meadow.Hunt.Beatable = false;
        one.For(5);
        Assert.Equal(["begins", "ends early"], one.Stage.Trace);
        Assert.Empty(one.Meadow.Hunt.Deaths);
        Assert.Equal(HuntStage.Dazed, one.Mind.Stage);
        Assert.Null(one.Meadow.Offer!.Finishes);
    }

    [Fact]
    public void RemovalInTheStepOfTheBlowEndsTheSeatWithoutAStrike()
    {
        var one = new Finish().Takes(FakeHunt.Ada).For(1 + FinishTimes.Blow - 0.1);
        one.Meadow.Hunt.GiveBack();
        one.For(0.25, 0.25);
        Assert.Equal(HuntEnd.Broken, one.Mind.End);
        Assert.Equal(["begins", "ends early"], one.Stage.Trace);
        Assert.Empty(one.Meadow.Hunt.Deaths);
    }

    [Fact]
    public void SheDiesWithTheBlowAndOnlyOnce()
    {
        var one = new Finish().Takes(FakeHunt.Ada);
        Assert.Equal((HuntStage.Finishes, false), (one.Mind.Stage, one.Meadow.Hunt.Dead));
        // From here on there is no prompt, and no weapon does anything to her.
        one.For(Step);
        Assert.Equal((0.0, "offer gone", false), (one.Mind.MayActFor, one.Meadow.Trace[^1], one.Mind.MayBeClimbed));
        Assert.Equal(0, one.Meadow.Hunt.Hit(FakeHunt.Bo, 0.5));
        one.For(1 + FinishTimes.Blow - 0.1);
        Assert.Equal((false, HuntStage.Finishes), (one.Meadow.Hunt.Dead, one.Mind.Stage));
        one.For(0.2);
        Assert.Equal((true, HuntEnd.Killed, 0), (one.Meadow.Hunt.Dead, one.Mind.End, one.Meadow.Hunt.GivenBack));
        Assert.Contains(FakeHunt.Ada, one.Mind.Hurt.Keys);
        Assert.Equal(["begins", "strikes"], one.Stage.Trace);
        // The hunt is over, and they are still in the picture until its end.
        one.For(FinishTimes.Ends);
        Assert.Equal(["begins", "strikes", "ends"], one.Stage.Trace);
        Assert.Single(one.Meadow.Hunt.Deaths);
        Assert.InRange(one.Stage.When("ends") - one.Stage.When("begins"), FinishTimes.Ends, FinishTimes.Ends + 0.05);
    }

    /// <summary>The music's piece for the scene has its great hit at the second of the blow, so it is told when the scene really began.</summary>
    [Fact]
    public void TheMusicIsToldWhenTheSceneBeganAndThatSheDied()
    {
        var one = new Finish();
        Assert.Equal(TuneStage.Held, one.Hunts.Tune!.Value.Now.Stage);
        one.Takes(FakeHunt.Ada);
        double? began = null, strikes = null;
        List<TuneStage> stages = [];
        for (var t = 0.0; t < 12 && one.Hunts.Tune is { } tune; t += Step)
        {
            if (stages.Count == 0 || stages[^1] != tune.Now.Stage) stages.Add(tune.Now.Stage);
            if (tune.Now is { Stage: TuneStage.Finish, In: { } at }) began ??= t - at;
            if (tune.Now.Stage == TuneStage.Killed) strikes ??= t;
            one.For(Step);
        }
        Assert.Equal([TuneStage.Held, TuneStage.Finish, TuneStage.Killed], stages);
        Assert.InRange(strikes!.Value - began!.Value, FinishTimes.Blow - 0.001, FinishTimes.Blow + 2 * Step);
    }

    /// <summary>Two take it in the same step, and somebody else has just taken "Climb on": the first one has her, and nobody else gets anything of it.</summary>
    [Fact]
    public void OnlyTheFirstFinishesHer()
    {
        var one = new Finish();
        var (climbs, finishes) = (one.Meadow.Offer!.Climbs, one.Meadow.Offer.Finishes!);
        climbs(FakeHunt.Bo);
        Assert.Equal([FakeHunt.Bo], one.Asked);
        finishes(FakeHunt.Ada);
        finishes(FakeHunt.Bo);
        climbs(FakeHunt.Bo);
        Assert.Equal([FakeHunt.Ada], one.Stages.Select(static s => s.Who));
        Assert.Equal([FakeHunt.Bo], one.Asked);
        // Bo's game answers only now.
        Assert.Null(one.Hunts.Climb(FakeHunt.Bo));
        // And Bo can't skip it for them.
        one.Hunts.Skips(FakeHunt.Bo);
        one.For(2);
        Assert.Null(one.Hunts.Climb(FakeHunt.Bo));
        Assert.Equal((HuntStage.Finishes, 1), (one.Mind.Stage, one.Stages.Count));
        one.For(FinishTimes.Blow);
        Assert.Single(one.Meadow.Hunt.Deaths);
    }

    /// <summary>Whatever she had begun before, and blows that are on their way: from the prompt on nobody near her is hurt by it, neither who finishes her nor who looks on.</summary>
    [Fact]
    public void WhatSheHadBegunHurtsNobodyInIt()
    {
        var one = new Finish().Takes(FakeHunt.Ada);
        var hurt = one.Meadow.Hunt.Harmed.Count;
        for (var t = 0.0; t < 1 + FinishTimes.Ends + 2; t += 0.5)
        {
            foreach (var who in (EntityId[])[FakeHunt.Ada, FakeHunt.Bo])
                foreach (var blow in (HuntBlow[])[HuntBlow.Line, HuntBlow.Treads, HuntBlow.RageLeft, HuntBlow.Slam]) one.Mind.Lands(new(who, blow, 0.5));
            one.For(0.5);
        }
        Assert.Equal((hurt, HuntEnd.Killed), (one.Meadow.Hunt.Harmed.Count, one.Mind.End));
    }

    /// <summary>Without a scene for them, or when they skip it, she dies as she always did.</summary>
    [Fact]
    public void WithoutASceneSheDiesAtOnce()
    {
        var none = new Finish(scene: false).Takes(FakeHunt.Ada);
        Assert.Equal((true, HuntEnd.Killed, HuntClips.Killed), (none.Meadow.Hunt.Dead, none.Mind.End, Assert.Single(none.Meadow.Hunt.Deaths)));

        var skips = new Finish().Takes(FakeHunt.Ada).For(2);
        Assert.False(skips.Meadow.Hunt.Dead);
        skips.Hunts.Skips(FakeHunt.Ada);
        skips.For(Step);
        Assert.Equal((true, HuntClips.Killed), (skips.Meadow.Hunt.Dead, Assert.Single(skips.Meadow.Hunt.Deaths)));
        Assert.Equal(["begins", "ends early"], skips.Stage.Trace);

        var cant = new Finish().Takes(FakeHunt.Ada);
        cant.Stage.Now = FinisherIs.Cant;
        cant.For(Step);
        Assert.Equal((true, HuntClips.Killed), (cant.Meadow.Hunt.Dead, Assert.Single(cant.Meadow.Hunt.Deaths)));
    }

    /// <summary>They leave the game, die or lose the line before the blow: she dies all the same, at once, and what she leaves is there for all who hurt her, them too.</summary>
    [Fact]
    public void WhoeverIsGoneBeforeTheBlowHasFinishedHerAllTheSame()
    {
        foreach (var at in (double[])[0.5, 2, 1 + FinishTimes.Blow - 0.2])
        {
            var one = new Finish().Takes(FakeHunt.Ada).For(at);
            one.Stage.Now = FinisherIs.Gone;
            one.For(Step);
            Assert.Equal((true, HuntEnd.Killed, "ends early"), (one.Meadow.Hunt.Dead, one.Mind.End, one.Stage.Trace[^1]));
            Assert.Equal(HuntClips.Killed, Assert.Single(one.Meadow.Hunt.Deaths));
            Assert.Contains(FakeHunt.Ada, one.Mind.Hurt.Keys);
            one.For(3);
            Assert.Single(one.Meadow.Hunt.Deaths);
        }
        // After it she dies on, whoever leaves.
        var after = new Finish().Takes(FakeHunt.Ada).For(1 + FinishTimes.Blow + 0.2);
        after.Stage.Now = FinisherIs.Gone;
        after.For(1);
        Assert.Equal((HuntEnd.Killed, "ends early"), (after.Mind.End, after.Stage.Trace[^1]));
        Assert.Single(after.Meadow.Hunt.Deaths);
    }

    /// <summary>An admin ends the hunt, the server stops, or she is taken away in the middle of it: nobody stays in the picture.</summary>
    [Fact]
    public void WhateverEndsTheHuntLetsThemGo()
    {
        var stopped = new Finish().Takes(FakeHunt.Ada).For(2);
        Assert.True(stopped.Hunts.Stop()!.Value.Ok);
        Assert.Equal((false, 1, "ends early"), (stopped.Meadow.Hunt.Dead, stopped.Meadow.Hunt.GivenBack, stopped.Stage.Trace[^1]));

        var gone = new Finish().Takes(FakeHunt.Ada).For(2);
        gone.Meadow.Hunt.GiveBack();
        gone.For(2 * Step);
        Assert.Equal((true, false, "ends early"), (gone.Mind.Over, gone.Meadow.Hunt.Dead, gone.Stage.Trace[^1]));

        foreach (var at in (double[])[0.5, 2, 1 + FinishTimes.Blow + 1])
        {
            var reset = new Finish().Takes(FakeHunt.Ada).For(at);
            reset.Hunts.Reset();
            Assert.Equal("ends early", reset.Stage.Trace[^1]);
            var did = reset.Stage.Did.Count;
            reset.Hunts.Tick(1);
            Assert.Equal(did, reset.Stage.Did.Count);
        }

        // Also when the hunt itself can't be ended: whoever is tied to her comes first.
        var torn = new Finish().Takes(FakeHunt.Ada).For(2);
        torn.Meadow.Breaks = true;
        Assert.Throws<InvalidOperationException>(torn.Hunts.Reset);
        Assert.Equal("ends early", torn.Stage.Trace[^1]);

        // An admin who ends it after the blow doesn't take the end of the picture from them.
        var over = new Finish().Takes(FakeHunt.Ada).For(1 + FinishTimes.Blow + 0.5);
        _ = over.Hunts.Stop();
        Assert.Equal("strikes", over.Stage.Trace[^1]);
    }

    /// <summary>On a slow server, and on one that stands still in the middle of it.</summary>
    [Fact]
    public void ASlowServerFinishesHerInTheSameSecond()
    {
        foreach (var step in (double[])[0.1, 0.12])
        {
            var one = new Finish().Takes(FakeHunt.Ada).For(16, step);
            Assert.InRange(one.Stage.When("strikes") - one.Stage.When("begins"), FinishTimes.Blow, FinishTimes.Blow + step + 1e-9);
            Assert.Equal(("ends", HuntEnd.Killed), (one.Stage.Trace[^1], one.Mind.End));
            Assert.Single(one.Meadow.Hunt.Deaths);
        }
        var hangs = new Finish().Takes(FakeHunt.Ada).For(2);
        hangs.For(30, 30);
        Assert.Equal(["begins", "strikes", "ends"], hangs.Stage.Trace);
        Assert.Single(hangs.Meadow.Hunt.Deaths);
        Assert.Equal(HuntEnd.Killed, hangs.Mind.End);
    }
}
