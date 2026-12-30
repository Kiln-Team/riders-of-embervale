// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeHunt
{
    /// <summary>Whom nothing hurts for a while, from when and for how long.</summary>
    internal List<(double At, IReadOnlyList<EntityId> Who, double Seconds)> Sheltered { get; } = [];
    public void Shelters(IReadOnlyList<EntityId> who, double seconds, double after) => Sheltered.Add((Clock + after, who, seconds));
}

/// <summary>What was found when her dive was read once more by somebody who hadn't built it.</summary>
public sealed class HuntDiveReviewTests
{
    // ------------------------------------------------------------------------------------------------- whose land it is

    private const float Hole = 7.66f, Bowl = 15;
    private static readonly WorldPosition Meadow = new(1000, 60, 1000);

    /// <summary>A place whose box goes so far to its sides, from so far over the meadow to so far; the marker stands in its middle, or so far beside it.</summary>
    private static HuntStory Box(string kind, double half, double from, double to, double beside = 0) => new(kind, new(Meadow.X + beside, Meadow.Y, Meadow.Z), half,
        at => Math.Abs(at.X - Meadow.X) <= half && Math.Abs(at.Z - Meadow.Z) <= half && at.Y - Meadow.Y >= from && at.Y - Meadow.Y <= to);

    /// <summary>The ball that takes the ground there, so far from the middle of the place.</summary>
    private static string? Keeps(HuntStory story, double away, float ball, float deep, out string vault) =>
        HuntStories.Keeps([story], new(Meadow.X + away, Meadow.Y - deep + ball, Meadow.Z), ball, out vault);

    /// <summary>The ball of a bowl has its middle twelve metres up in the air: a shrine's box ends far below that, and the bowl was cut through it.</summary>
    [Theory]
    [InlineData(0, true), InlineData(10, true), InlineData(18, true), InlineData(20, false), InlineData(60, false)]
    public void ABowlNeverReachesIntoThePlaceOfAStoryHoweverFlatItIs(double away, bool kept)
    {
        var shrine = Box("flame-shrine", 10, -1, 6);
        Assert.Equal(kept ? "flame-shrine" : null, Keeps(shrine, away, Bowl, HuntGround.BowlDeep, out var vault));
        Assert.Equal("", vault);
    }

    /// <summary>The hole beside it is asked about at its rim too, not only in its middle.</summary>
    [Theory]
    [InlineData(0, true), InlineData(16, true), InlineData(18.7, false)]
    public void TheHoleIsAskedAboutAtItsRim(double away, bool kept) => Assert.Equal(kept ? "elixir-well" : null, Keeps(Box("elixir-well", 10, -1, 6), away, Hole, HuntGround.DiveDeep, out _));

    /// <summary>The boxes of the hollow halls lie under the meadow, and of a dungeon parts go on beside its box: its cells are looked at there, whatever the box says, and far away they aren't.</summary>
    [Theory]
    [InlineData("hollow-halls", 0, true), InlineData("dungeon", 40, true), InlineData("tomb", 55, true), InlineData("ancient-vault", 90, false)]
    public void NearAVaultItsCellsAreLookedAtAlsoWhereItsBoxIsUnderTheGroundOrEnds(string kind, double away, bool asked)
    {
        Assert.Null(Keeps(Box(kind, 20, -40, -8), away, Hole, HuntGround.DiveDeep, out var vault));
        Assert.Equal(asked ? kind : "", vault);
    }

    /// <summary>A place that has to be left whole counts also where a vault is as near.</summary>
    [Fact]
    public void AVaultBesideAShrineDoesNotHideTheShrine()
    {
        HuntStory[] both = [Box("dungeon", 30, -30, -5), Box("flame-shrine", 10, -1, 6)];
        Assert.Equal("flame-shrine", HuntStories.Keeps(both, new(Meadow.X, Meadow.Y + 2, Meadow.Z), Hole, out _));
        Assert.Equal("flame-shrine", HuntStories.Keeps([both[1], both[0]], new(Meadow.X, Meadow.Y + 2, Meadow.Z), Hole, out _));
    }

    /// <summary>One look at the cells that goes wrong takes no place from her for the rest of the fight.</summary>
    [Fact]
    public void WhereReadingTheCellsFailsOnceTheyAreReadAgain()
    {
        var fails = 3;
        var vaults = new HuntVaults((_, _, _, side, high, into) =>
        {
            if (fails-- > 0) throw new InvalidOperationException("not now");
            for (var i = 0; i < into.Length; i++) into[i] = (byte)(i / side % high < high / 2 ? 3 : 0);
            return true;
        });
        var says = VaultSays.NotYet;
        for (var i = 0; i < 60 && (says = vaults.Says(200, 100, 200, Hole)) == VaultSays.NotYet; i++)
        {
            try { vaults.Step(); }
            catch (InvalidOperationException) { }
        }
        Assert.NotEqual(VaultSays.NotYet, says);
    }

    /// <summary>The bowl goes out to thirteen metres behind the middle of the hole, and her blow breaks trees within eight: no tree and no rock is left standing in the air over it. Where only the hole is dug they stand on their ground.</summary>
    [Theory]
    [InlineData(true), InlineData(false)]
    public void NothingIsLeftStandingInTheAirOverTheBowl(bool bowl)
    {
        var (hunt, earth) = HuntAirTests.Up(3, 2, earth: new() { NoBowls = !bowl });
        hunt.Until(HuntStage.Loose, 150);
        var hole = hunt.Signs.Last(static s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }).Sign.At;
        var crater = earth.Shown.Last(static m => m.What == HuntGroundWord.CraterOpens && m.Size >= 9);
        Assert.Equal(bowl ? HuntGround.BowlWide : HuntGround.DiveWide, crater.Size);
        var broke = earth.Broke.Where(static b => b.Radius >= HuntGround.BowlWide / 2).ToList();
        if (!bowl)
        {
            Assert.Empty(broke);
            return;
        }
        var (at, radius, burnt) = Assert.Single(broke);
        Assert.False(burnt);
        Assert.InRange(DragonPrey.Flat(at - hole), HuntGround.BowlBehind - 0.1f, HuntGround.BowlBehind + 0.1f);
        // Everywhere where the ground is gone.
        Assert.All(earth.Cut, d => Assert.True(DragonPrey.Flat(d.At - at) + d.Radius <= radius));
    }

    // ------------------------------------------------------------------------------------------------- the steps of her health

    /// <summary>However hard one blow is: she takes to the air twice, the second time with her dive, and only then she can be beaten. And there is no moment in which nothing hurts her.</summary>
    [Fact]
    public void NoSingleBlowSkipsAPartOfHerFight()
    {
        var hunt = HuntLooseTests.Loose(3, null, true, (FakeHunt.Ada, 8, 14));
        hunt.For(1);
        foreach (var step in HuntNumbers.UpAt)
        {
            Assert.True(hunt.Health > step);
            Assert.InRange(hunt.Hit(FakeHunt.Ada, 100), 0.01, 0.4);
            Assert.InRange(hunt.Health, step - 0.02, step - 0.001);
            hunt.Until(HuntStage.Up, 30).Until(HuntStage.Loose, 150).For(1);
        }
        Assert.Contains(hunt.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now } or { What: DragonDoes.Leap, Phase: DragonPhase.Over });
        Assert.True(hunt.Hit(FakeHunt.Ada, 100) > 0.1);
        hunt.Until(HuntStage.Dazed, 12);
        Assert.Equal(HuntNumbers.WeakAt, hunt.Health, 6);
    }

    /// <summary>Out of the bushes too, before she knows of anybody.</summary>
    [Fact]
    public void AMightyShotOutOfTheBushesEndsAtTheFirstStep()
    {
        var hunt = new FakeHunt(seed: 4);
        hunt.Put(FakeHunt.Ada, hunt.At(30, 5));
        hunt.Until(HuntStage.Eats);
        Assert.True(hunt.Hit(FakeHunt.Ada, 100) > 0.2);
        Assert.InRange(hunt.Health, HuntNumbers.UpAt[0] - 0.02, HuntNumbers.UpAt[0]);
    }

    // ------------------------------------------------------------------------------------------------- and where there is no dive after all

    /// <summary>How many flights. By hand: 400.</summary>
    private const int Flights = 40;

    /// <summary>
    /// She is a hundred metres up and more, and only there it turns out that nothing may be dug any more: from so high, among rocks that stand anywhere, she still finds a way down on her feet, and the fight goes on. It never ends because
    /// she can't get down.
    /// </summary>
    [Fact]
    public void WithNoPlaceLeftAtTheTopSheComesDownAmongAnyRocks()
    {
        ConcurrentBag<(int Number, bool Climbed, double Lasts, string Ends)> all = [];
        Parallel.For(0, Flights, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            var dice = new Random(5000 + n);
            var stand = new List<HuntSolid>();
            for (var i = dice.Next(0, 13); i > 0; i--)
            {
                var (far, yaw) = (14 + 56 * dice.NextDouble(), dice.NextDouble() * Math.Tau);
                var (x, z, w, d, high) = (far * Math.Sin(yaw), far * Math.Cos(yaw), 0.5 + 5 * dice.NextDouble(), 0.5 + 5 * dice.NextDouble(), dice.Next(3) == 0 ? 60 : 8 + 40 * dice.NextDouble());
                stand.Add(new("rock", new(FakeHunt.Bait.X + x - w, FakeHunt.Bait.Y - 1, FakeHunt.Bait.Z + z - d), new(FakeHunt.Bait.X + x + w, FakeHunt.Bait.Y + high, FakeHunt.Bait.Z + z + d)));
            }
            var taken = false;
            try
            {
                var (hunt, _) = HuntAirTests.Up((ulong)(n + 1), 2, n % 5 == 4 ? 0.1 : 1 / 30.0, new() { Stands = [.. stand], Land = _ => taken ? OwnLand.Spared : OwnLand.Wild });
                while (!hunt.Mind.Over && hunt.Mind.Stage == HuntStage.Up && hunt.Mind.InTheAir != HuntUp.Soars && hunt.Clock < 600) hunt.Step();
                if (hunt.Mind.InTheAir != HuntUp.Soars) { all.Add((n, false, 0, "")); return; }
                // Somewhere on her way up: once she is over the top nothing holds her any more.
                hunt.For(0.2 + (RageCourse.Rises - 0.5) * dice.NextDouble());
                taken = true;
                var began = hunt.Clock;
                while (!hunt.Mind.Over && hunt.Mind.Stage == HuntStage.Up && hunt.Clock - began < 60) hunt.Step();
                all.Add((n, true, hunt.Clock - began, hunt.Mind.Stage != HuntStage.Loose ? $"{hunt.Mind.Stage} {hunt.Mind.InTheAir}, {hunt.Mind.End}\n{string.Join('\n', hunt.Log.TakeLast(8).Select(l => $"  {l.At:0.0} {l.Line}"))}"
                    : hunt.Signs.Any(s => s.Sign.What == DragonDoes.Bomb) ? "a dive" : hunt.Said(DragonDoes.Leap).LastOrDefault() != DragonPhase.Over ? "no hard landing" : ""));
            }
            catch (Exception e) { all.Add((n, true, 0, e.Message.Split('\n')[0])); }
        });
        var climbed = all.Where(static f => f.Climbed).ToList();
        var told = $"{climbed.Count} of {all.Count} climbed for a dive; down {(climbed.Count > 0 ? climbed.Max(static f => f.Lasts) : 0):0} s later at the latest\n{string.Join('\n', climbed.Where(static f => f.Ends != "").OrderBy(static f => f.Number).Select(static f => $"{f.Number}, {f.Lasts:0} s: {f.Ends}"))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(climbed.Count >= Flights / 2 && climbed.All(static f => f.Ends == "" && f.Lasts < 45), told);
    }

    // ------------------------------------------------------------------------------------------------- nothing hurts who can't see it

    /// <summary>From the moment the film glides in, while she still stands on the ground, nothing at all hurts whoever may have the shot, as long as nothing of hers does: also who only looks on. Who is farther away has no shot, and fights on as before.</summary>
    [Theory]
    [InlineData(1 / 30.0), InlineData(0.1)]
    public void AsTheFilmBeginsNothingAtAllHurtsWhoeverMayHaveIt(double step)
    {
        EntityId looksOn = new(21), away = new(22);
        var (hunt, _) = HuntAirTests.Up(2, 2, step);
        hunt.Put(looksOn, hunt.At(0, 78));
        hunt.Put(away, hunt.At(0, 140));
        hunt.Until(HuntStage.Loose, 150);
        var springs = hunt.Signs.Single(s => s.Sign is { What: DragonDoes.Charges, Phase: DragonPhase.Now }).At;
        var (at, who, seconds) = Assert.Single(hunt.Sheltered);
        Assert.InRange(springs - at, RageCourse.Films - RageCourse.Springs - 2 * step, RageCourse.Films - RageCourse.Springs + 2 * step);
        Assert.InRange(seconds, RageCourse.Films - RageCourse.Back + RageCourse.Spares - 0.2, RageCourse.Films - RageCourse.Back + RageCourse.Spares + 0.2);
        Assert.True(who.Contains(FakeHunt.Ada) && who.Contains(looksOn) && !who.Contains(away), string.Join(' ', who));
    }

    /// <summary>It goes by the clock alone: whatever becomes of the hunt, it is over in time, and then nobody is kept from anything any more.</summary>
    [Fact]
    public void TheShelterIsOverByTheClockAlone()
    {
        var clock = 100.0;
        var (kept, says) = (new List<(int Many, Func<bool> Still, bool[] Over)>(), new List<string>());
        var shelter = new HuntShelter(() => clock, (who, still) =>
        {
            kept.Add((who.Count, still, [false]));
            return new Ends(kept[^1].Over);
        }, says.Add);
        shelter.For([], 3);
        shelter.For([FakeHunt.Ada], 0);
        Assert.True(kept.Count == 0 && !shelter.Any);
        shelter.For([FakeHunt.Ada, FakeHunt.Bo], 3.3, after: 0.4);
        clock += 0.39;
        Assert.False(kept[0].Still());
        clock += 0.02;
        Assert.True(kept[0].Still());
        clock += 3.2;
        shelter.Step();
        Assert.True(shelter.Any && kept[0].Still());
        clock += 0.2;
        // Before the next step already.
        Assert.False(kept[0].Still());
        shelter.Step();
        Assert.True(!shelter.Any && kept[0].Over[0]);
        // A second one takes the place of the first, and the end of the hunt ends it.
        shelter.For([FakeHunt.Ada], 3);
        shelter.For([FakeHunt.Bo], 3);
        Assert.True(kept[1].Over[0] && !kept[2].Over[0]);
        shelter.Ends();
        shelter.Ends();
        Assert.True(kept[2].Over[0] && !shelter.Any);
        // Where the game can't, it is said, and nothing breaks.
        var none = new HuntShelter(() => clock, static (_, _) => throw new InvalidOperationException("no hits here"), says.Add);
        none.For([FakeHunt.Ada], 3);
        none.Step();
        Assert.True(!none.Any && says.Single().Contains("no hits here", StringComparison.Ordinal));
    }

    [Fact]
    public void AnOldHurtHandlerStopsProtectingThemEvenIfItCannotBeUnhooked()
    {
        List<Func<bool>> active = [];
        List<string> says = [];
        var shelter = new HuntShelter(() => 0, (_, still) => { active.Add(still); return new Refuses(); }, says.Add);
        shelter.For([FakeHunt.Ada], 10);
        shelter.For([FakeHunt.Bo], 10);
        Assert.Single(says);
        Assert.False(active[0]());
        Assert.True(active[1]());
    }

    [Fact]
    public void OnlyTheOneBeingHitIsSheltered()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<FinishSceneTests.HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var ada = kiln.Players.Join("Ada").Entity;
        var bo = kiln.Players.Join("Bo").Entity;
        kiln.Step();
        kiln.Combat.SetHealth(ada, 100, 100);
        kiln.Combat.SetHealth(bo, 100, 100);
        var clock = 0.0;
        var shelter = new HuntShelter(() => clock, LiveHunts.Kept, Assert.Fail);
        // Now and then (12-26, not found out why) Ada had 85 left: the hit went through, most likely before Kiln held any. A mod's call starts its listener at once; if it isn't holding by the hit, the test says so.
        kiln.As(mod, () => Assert.True(Combat.Available));
        kiln.As(mod, () => shelter.For([ada], 2));
        Assert.True(Events.HasSubscribers<EntityFallEvent>());
        kiln.Step(); // The fake combat service reads the subscriptions at its next step.
        kiln.As(mod, () => Assert.True(Combat.Status is { Holding: true }, $"Kiln holds no hits yet: {Combat.Status}"));
        kiln.Combat.Hit(ada, 15, bo);
        kiln.Combat.Hit(bo, 16, ada);
        kiln.Step(3);
        kiln.As(mod, () => Assert.True(kiln.Combat.Health(ada)!.Current == 100, $"Ada has {kiln.Combat.Health(ada)!.Current} of 100: {Combat.Status}"));
        Assert.Equal(84, kiln.Combat.Health(bo)!.Current);
        clock = 2;
        kiln.Combat.Hit(ada, 20, bo);
        kiln.Step(3);
        Assert.Equal(80, kiln.Combat.Health(ada)!.Current);
        kiln.As(mod, shelter.Ends);
        Assert.False(Events.HasSubscribers<EntityFallEvent>());
    }

    [Fact]
    public void TheGameProtectsFromDirectHealthLossOnlyWhileTheViewIsTaken()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<FinishSceneTests.HandsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Boot();
        var ada = kiln.Players.Join("Ada").Entity;
        kiln.Step();
        kiln.Combat.SetHealth(ada, 100, 100);
        var clock = 0.0;
        var shelter = new HuntShelter(() => clock, LiveHunts.Kept, Assert.Fail, LiveHunts.SafeFor);
        kiln.As(mod, () =>
        {
            shelter.For([ada], 7.7, after: 0.2);
            shelter.Step();
            Assert.False(Combat.GetHealth(ada)!.Value.Invulnerable);
            clock = 0.5;
            shelter.Step();
            Assert.True(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.True(Kiln.Rules.Of(ada).FreezeShroudTimer);
            shelter.Step();
            Assert.Single(Kiln.Rules.Active);
            clock = 7.91;
            shelter.Step();
            Assert.False(Combat.GetHealth(ada)!.Value.Invulnerable);
            Assert.Empty(Kiln.Rules.Active);
        });
    }

    [Fact]
    public void EveryBodyGetsOnlyTheTimeLeftAndOneBadReleaseDoesNotKeepTheOthersSafe()
    {
        var clock = 0.0;
        var over = new[] { false };
        List<string> said = [];
        List<(EntityId, double)> applied = [];
        var shelter = new HuntShelter(() => clock, (_, _) => new Ends([false]), said.Add, (who, time) =>
        {
            applied.Add((who, time.TotalSeconds));
            return who == FakeHunt.Ada ? new Refuses() : new Ends(over);
        });
        shelter.For([FakeHunt.Ada, FakeHunt.Bo], 7.7, after: 0.3);
        shelter.Step();
        Assert.Empty(applied);
        clock = 0.5;
        shelter.Step();
        shelter.Step();
        Assert.Equal([(FakeHunt.Ada, 7.5), (FakeHunt.Bo, 7.5)], applied);
        shelter.Ends();
        Assert.Single(said);
        Assert.True(over[0]);
        Assert.False(shelter.Any);
    }

    [Fact]
    public void ShelterStaysActiveWhileDirectLossProtectionStands()
    {
        var clock = 0.0;
        var over = new[] { false };
        List<string> said = [];
        var shelter = new HuntShelter(() => clock, static (_, _) => throw new InvalidOperationException("no hits"), said.Add,
            (_, _) => new Ends(over));
        shelter.For([FakeHunt.Ada], 1.0);
        Assert.True(shelter.Any);
        Assert.False(shelter.Complete);
        shelter.Step();
        Assert.True(shelter.Any);
        Assert.False(shelter.Complete);
        Assert.False(over[0]);
        clock = 1.01;
        shelter.Step();
        Assert.True(over[0]);
        Assert.False(shelter.Any);
    }

    private sealed class Refuses : IDisposable
    {
        public void Dispose() => throw new InvalidOperationException("could not unsubscribe");
    }

    private sealed class Ends(bool[] over) : IDisposable
    {
        public void Dispose() => over[0] = true;
    }
}
