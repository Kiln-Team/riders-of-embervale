// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Somebody feeds an animal in the middle of its game (src/Wild/Meals): their clip and its own begin in the same step, and whatever breaks off before the bite costs them nothing.</summary>
public sealed class FeedingTests
{
    private const double Dt = 1 / 30.0;
    private static readonly EntityId Ann = new(16);
    /// <summary>The crocodile's numbers, as their maker gave them (out/mounts/water/NOTES.md).</summary>
    private const string Croc = """{"clip": "feed", "stands": [-0.32, 4.27], "gives": 1.3, "lasts": 4.5, "reaches": 1.5}""";

    private readonly FakeWild _wild = new();
    private static readonly MealLife s_how = How(Croc);
    /// <summary>It lies here and faces that way.</summary>
    private static readonly WorldPosition s_lies = new(100, 0, 50);
    private const double Faces = 90;

    private static MealLife How(string meal) => new(MountPart.File("somebody", _ => $$"""{"key": "somebody", "meal": {{meal}}}""")["meal"]);

    private WildVisitor? Now => _wild.Players.TryGetValue(Ann, out var who) ? who : null;
    private static Flat Place => s_how.Before(Flat.Of(s_lies), Faces).At;

    private void Put(Flat at, double high = 0)
    {
        _wild.Players[Ann] = new(Ann, Ann.Value, new(at.X, high, at.Z));
        _wild.World.Places[Ann] = new(at.X, high, at.Z);
    }

    private Feeding Asks(Flat? at = null)
    {
        Put(at ?? Place.Along(0, 0.6));
        var meal = new Feeding(_wild, _wild.World, Now!.Value, Mounts.Default, Mounts.Default.Wild!, s_how);
        _ = meal.Asks();
        return meal;
    }

    /// <summary>Seconds until it is over.</summary>
    private double Lasts(Feeding meal, Action<double>? each = null)
    {
        for (var t = 0.0; t < 20; t += Dt)
        {
            each?.Invoke(t);
            if (!meal.Step(Dt, Now)) return t + Dt;
        }
        throw new InvalidOperationException("it never ends");
    }

    /// <summary>An animal that faces along +x, and somebody before it: a little to its left, which is towards +z, and they look back at it.</summary>
    [Fact]
    public void TheirPlaceIsBeforeIt()
    {
        var (at, yaw) = s_how.Before(new(100, 50), 90);
        Assert.Equal(104.27, at.X, 6);
        Assert.Equal(50.32, at.Z, 6);
        Assert.Equal(-90, yaw, 6);
    }

    [Fact]
    public void BothBeginInOneStepAndTheFoodLeavesTheHandAtTheBite()
    {
        var meal = Asks();
        Assert.Equal((Fed.Ready, 1.0), (meal.Is, meal.Worth));
        // Nothing is to be seen until it is the animal's turn.
        for (var i = 0; i < 30; i++) Assert.True(meal.Step(Dt, Now));
        Assert.Equal((0, 0), (_wild.Held, _wild.Aside.Count));

        meal.Starts(s_lies, Faces);
        var hand = Assert.Single(_wild.Hands);
        Assert.Equal((FakeWild.Apple, Mounts.Default.Rider.Full("feed")), (hand.Item, _wild.HandPose));
        var (_, stands, yaw) = Assert.Single(_wild.Aside);
        Assert.Equal(0, Flat.Of(stands).To(Place), 6);
        Assert.Equal(-90, yaw, 6);
        Assert.Equal((1, 1), (_wild.World.WalkHolds.Count(h => !h.Disposed), _wild.World.DodgeHolds.Count(h => !h.Disposed)));

        double gave = 0;
        var lasts = Lasts(meal, t =>
        {
            Assert.Equal(meal.Gave, hand.IsEmpty);
            if (meal.Gave && gave == 0) gave = meal.Since;
            // From the bite on their feet are their own, and only they are.
            Assert.Equal(meal.Gave ? 0 : 1, _wild.World.WalkHolds.Count(h => !h.Disposed));
        });
        Assert.InRange(gave, s_how.Gives - 1e-6, s_how.Gives + Dt);
        Assert.InRange(lasts, s_how.Lasts - Dt, s_how.Lasts + 2 * Dt);
        Assert.Equal((true, Fed.Over, 0, 0), (meal.Gave, meal.Is, _wild.Held, _wild.GivenBack));
    }

    /// <summary>Whoever wants to go on walks off once the food has left their hand, and nobody sooner.</summary>
    [Fact]
    public void WhoeverWalksOffAfterTheBiteHasDoneWithIt()
    {
        var meal = Asks();
        _wild.World.Walking.Add(Ann);
        meal.Starts(s_lies, Faces);
        Assert.InRange(Lasts(meal), s_how.Gives - 1e-6, s_how.Gives + 2 * Dt);
        Assert.Equal((true, 0, 0), (meal.Gave, _wild.Held, _wild.GivenBack));
    }

    /// <summary>Whatever ends it before the bite, they have their food back, once; after the bite it is gone.</summary>
    [Theory]
    [InlineData(0.5, 1), InlineData(2.0, 0)]
    public void WhatBreaksOffBeforeTheBiteCostsNothing(double after, int back)
    {
        foreach (var how in (Action<Feeding>[])[meal => meal.Ends(), _ => _wild.Players.Clear()])
        {
            _wild.GivenBack = 0;
            var meal = Asks();
            meal.Starts(s_lies, Faces);
            var done = false;
            Lasts(meal, t =>
            {
                if (done || t < after) return;
                done = true;
                how(meal);
            });
            meal.Ends();
            Assert.Equal((back, 0), (_wild.GivenBack, _wild.Held));
        }
    }

    /// <summary>Another character in the same player slot ends the meal just like leaving: before the bite the food goes back, after it only the hand drops.</summary>
    [Theory]
    [InlineData(0.5, 1), InlineData(2.0, 0)]
    public void AnotherCharacterInTheSameSlotEndsTheMeal(double after, int back)
    {
        var meal = Asks();
        meal.Starts(s_lies, Faces);
        var swapped = false;
        var lasts = Lasts(meal, t =>
        {
            if (swapped || t < after) return;
            swapped = true;
            _wild.Players[Ann] = _wild.Players[Ann] with { Id = Ann.Value + 1 };
        });
        Assert.InRange(lasts, after, after + 2 * Dt);
        Assert.Equal((Fed.Over, back == 0, back, 0), (meal.Is, meal.Gave, _wild.GivenBack, _wild.Held));
    }

    /// <summary>The game can't say at once whether their place is free: they face the animal, and are put there in the step in which it can. Not once both clips have run for a while.</summary>
    [Theory]
    [InlineData(3, 2), InlineData(10, 1)]
    public void APlaceTheGameCantTellAboutIsAskedForAgain(int later, int puts)
    {
        var meal = Asks();
        var free = _wild.World.GroundAt;
        _wild.World.GroundAt = _ => (Probe.Later, default);
        meal.Starts(s_lies, Faces);
        for (var i = 0; i < 20; i++)
        {
            if (i == later) _wild.World.GroundAt = free;
            meal.Step(Dt, Now);
        }
        Assert.Equal(puts, _wild.Aside.Count);
        Assert.Equal(0.6, Flat.Of(_wild.Aside[0].At).To(Place), 6);
        if (puts == 2) Assert.Equal(0, Flat.Of(_wild.Aside[1].At).To(Place), 6);
    }

    [Fact]
    public void AnAnimalThatNeverBeginsDoesntWantIt()
    {
        var meal = Asks();
        Assert.InRange(Lasts(meal), Feeding.Waits - Dt, Feeding.Waits + 2 * Dt);
        Assert.Equal((1, 0, false), (_wild.GivenBack, _wild.Hands.Count, meal.Gave));
        // Too late.
        meal.Starts(s_lies, Faces);
        Assert.Equal((Fed.Over, 0, 0), (meal.Is, _wild.Hands.Count, _wild.Aside.Count));
    }

    /// <summary>Ending before the animal begins asks to give the food back without claiming in the log that it is already back in the bag.</summary>
    [Fact]
    public void EndingBeforeTheAnimalBeginsDoesNotClaimTheFoodIsBack()
    {
        var meal = Asks();
        Assert.Equal(Fed.Ready, meal.Is);
        meal.Ends();
        Assert.Equal(1, _wild.GivenBack);
        Assert.Contains(_wild.Infos, line => line.Contains("for it never began", StringComparison.Ordinal));
        Assert.DoesNotContain(_wild.Infos, line => line.Contains("food back", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void WhoHasNothingItEatsIsToldSo()
    {
        _wild.Food = 0;
        var meal = Asks();
        Assert.Equal(Fed.Over, meal.Is);
        Assert.Equal(["wild/no-food"], _wild.Lines);
        Assert.False(meal.Step(Dt, Now));
        Assert.Equal(0, _wild.GivenBack);
    }

    /// <summary>The food comes out of the bag when all of it is long over: it goes back in, and nothing begins.</summary>
    [Fact]
    public void ABagThatOpensTooLateGetsItBack()
    {
        var bag = _wild.Bag = new();
        var meal = Asks();
        Assert.Equal(Fed.Asks, meal.Is);
        meal.Starts(s_lies, Faces);
        Assert.Equal((Fed.Asks, 0), (meal.Is, _wild.Hands.Count));
        meal.Ends();
        bag.SetResult(_wild.Meal());
        Assert.True(SpinWait.SpinUntil(() => _wild.GivenBack == 1, 5000));
        Assert.Equal((Fed.Over, 0), (meal.Is, _wild.Held));
    }

    /// <summary>They are put into their place only where a step takes them there; else they turn to it and give it from where they are.</summary>
    [Theory]
    [InlineData("far"), InlineData("deep"), InlineData("water"), InlineData("wall")]
    public void WhereNoStepTakesThemThereTheyStayWhereTheyAre(string why)
    {
        var stood = Place.Along(0, why == "far" ? 2.5 : 1);
        var meal = Asks(stood);
        var world = _wild.World;
        if (why == "deep") world.GroundAt = above => (Probe.Yes, above with { Y = -1 });
        if (why == "water") world.Water = _ => true;
        if (why == "wall") world.Sight = (_, _) => Probe.No;
        meal.Starts(s_lies, Faces);
        var (_, at, yaw) = Assert.Single(_wild.Aside);
        Assert.Equal(0, Flat.Of(at).To(stood), 6);
        Assert.Equal(stood.Toward(Flat.Of(s_lies)), yaw, 6);
        Assert.Equal(Fed.Runs, meal.Is);
        Lasts(meal);
        Assert.Equal((true, 0), (meal.Gave, _wild.Held));
    }

    [Theory]
    [InlineData("gives", """{"clip": "feed", "stands": [0, 3], "gives": 5, "lasts": 4.5, "reaches": 1.5}""")]
    [InlineData("stands", """{"clip": "feed", "stands": [0, -3], "gives": 1, "lasts": 4.5, "reaches": 1.5}""")]
    [InlineData("reaches", """{"clip": "feed", "stands": [0, 3], "gives": 1, "lasts": 4.5}""")]
    public void ItsNumbersHaveToMakeSense(string name, string meal) => Assert.Contains($"meal.{name}", Assert.ThrowsAny<Exception>(() => How(meal)).Message);
}
