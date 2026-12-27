using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The fight once the net has burst: over the whole clearing, and once from above.</summary>
public sealed class HuntLooseTests
{
    /// <summary>Out of the net, with these around her: metres to her right and ahead of her as she stands there.</summary>
    internal static FakeHunt Loose(ulong seed = 1, HuntSolid[]? stand = null, bool clearing = true, params (EntityId Who, float Right, float Ahead)[] hunters) => Loose(1 / 30.0, seed, stand, clearing, hunters);

    /// <param name="step">Seconds between two steps of the server.</param>
    internal static FakeHunt Loose(double step, ulong seed = 1, HuntSolid[]? stand = null, bool clearing = true, params (EntityId Who, float Right, float Ahead)[] hunters)
    {
        var hunt = new FakeHunt(seed: seed, step: step, clearing: clearing, stand: stand ?? []);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        Assert.Equal(clearing, hunt.Floor is { Known: true });
        Assert.False(hunt.Eaten);
        hunt.Until(HuntStage.Loose);
        // The bait's stake would stand in her way now.
        Assert.True(hunt.Eaten);
        hunt.Harmed.Clear();
        hunt.HarmedBy.Clear();
        hunt.Hunters.Clear();
        foreach (var (who, right, ahead) in hunters) hunt.Put(who, hunt.Beside(right, ahead));
        return hunt;
    }

    private static bool IsNone(FakeHunt hunt) => hunt.Mind.Blow == HuntBlow.None;

    /// <summary>Four minutes with two who run about: whatever she does, her feet are where her clip has them, she keeps to the ground that bears her, and she doesn't stand and bite.</summary>
    [Fact]
    public void SheGoesOverTheWholeClearingAndHerFeetGoWithHerClips()
    {
        Dictionary<HuntBlow, int> blows = [];
        HashSet<HuntMove> moves = [];
        double stood = 0, all = 0, widest = 0;
        // No faster than the animator's own feet in the longest lunge.
        var lunge = HuntClips.LungeWay.Zip(HuntClips.LungeWay.Skip(1)).Where(w => w.Second.At > w.First.At).Max(w => (w.Second.Ahead - w.First.Ahead) / (w.Second.At - w.First.At)) * HuntNumbers.LungeMost;
        var (longest, did, most) = (0, "", "");
        for (ulong seed = 1; seed <= 12; seed++)
        {
            HuntSolid[] trees = [FakeHunt.Tree(18, 6), FakeHunt.Tree(-20, -2), FakeHunt.Tree(4, 24), FakeHunt.Tree(-12, 20)];
            var hunt = Loose(seed, trees, true, (FakeHunt.Ada, 6, 12), (FakeHunt.Bo, -14, 4));
            WildDice dice = new(seed * 77);
            var (last, spot, since) = (HuntBlow.None, hunt.Feet, 0);
            (Vector3 Ada, Vector3 Bo) to = (hunt.At(5, 5), hunt.At(-5, -5));
            var feet = hunt.Feet;
            while (hunt.Mind.Stage == HuntStage.Loose && !hunt.Mind.Over)
            {
                // They run about in the clearing, and now and then stand still to shoot.
                if (dice.Whole(1, 60) == 1) to.Ada = hunt.At((float)dice.Between(-24, 24), (float)dice.Between(-26, 18));
                if (dice.Whole(1, 60) == 1) to.Bo = hunt.At((float)dice.Between(-24, 24), (float)dice.Between(-26, 18));
                foreach (var (who, there) in ((EntityId, Vector3)[])[(FakeHunt.Ada, to.Ada), (FakeHunt.Bo, to.Bo)])
                {
                    var way = there - hunt.Hunters[who].At;
                    if (way.Length() > 1) hunt.Put(who, hunt.Hunters[who].At + Vector3.Normalize(way) * 5 / 30);
                }
                hunt.Step();
                // She has had enough, and gathers herself to fly in the same step.
                if (hunt.Mind.Stage != HuntStage.Loose) break;
                var way2 = hunt.Mind.Way!;
                var fast = (float)DragonPrey.Flat(hunt.Feet - feet) * 30;
                feet = hunt.Feet;
                all++;
                widest = Math.Max(widest, DragonPrey.Flat(hunt.Feet - hunt.Floor!.Middle));
                var clip = hunt.Played[^1].Clip;
                var said = $"seed {seed}, {hunt.Clock:0.00} s, {way2.Part}, {hunt.Mind.Moving}, {hunt.Mind.Blow}, {clip.Name}: {feet}, {fast:0.0} m/s";
                switch (way2.Part)
                {
                    case HuntPart.Stands:
                        stood++;
                        Assert.True(Math.Abs(feet.Y) < 0.15f && fast < (way2.In < 0.1 ? lunge + 0.1 : 1.5), said);     // the last order of a leap or a lunge is carried out in the step after it
                        foreach (var tree in trees) Assert.True(new Vector2((float)((tree.Min.X + tree.Max.X) / 2 - FakeHunt.Bait.X) - feet.X, (float)((tree.Min.Z + tree.Max.Z) / 2 - FakeHunt.Bait.Z) - feet.Z).Length() > 2.5f, said);
                        break;
                    case HuntPart.Goes:
                        Assert.True(Math.Abs(feet.Y) < 0.15f && fast <= (hunt.Mind.Moving == HuntMove.None ? lunge : 3) + 0.1, said);
                        Assert.Contains(clip, new[] { HuntClips.WalksIn, HuntClips.Walks, HuntClips.WalksOut, HuntClips.Wheels.Left, HuntClips.Wheels.Right, HuntClips.Of(HuntBlow.Lunge), HuntClips.Of(HuntBlow.SwipeLeft), HuntClips.Of(HuntBlow.SwipeRight) });
                        break;
                    case HuntPart.Leaps:
                        Assert.True(clip == HuntClips.Leap.Off || clip == HuntClips.Pounce.Off || clip == HuntClips.LeapLand, said);
                        Assert.True(feet.Y is > -0.1f and < 4 && fast < 30, said);
                        break;
                    default:
                        Assert.Fail(said);
                        break;
                }
                moves.Add(hunt.Mind.Moving);
                var blow = hunt.Mind.Blow;
                if (blow != last && blow != HuntBlow.None)
                {
                    blows[blow] = blows.GetValueOrDefault(blow) + 1;
                    since = DragonPrey.Flat(feet - spot) > 3 * DragonNumbers.MadeAt ? 1 : since + 1;
                    if (since == 1) spot = feet;
                    did = since == 1 ? $"seed {seed} {hunt.Clock:0.0}: {blow}" : $"{did} {hunt.Clock:0.0} {blow}";
                    if (since > longest) (longest, most) = (since, did);
                }
                last = blow;
            }
            Assert.Equal(HuntStage.Leaves, hunt.Mind.Stage);
            Assert.NotEmpty(hunt.Harmed);
        }
        var told = string.Join(", ", blows.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {b.Value}")) + $"; stands {stood / all:P0} of the time, up to {widest:0} m from the middle, at most {longest} blows from one place ({most}); {string.Join(' ', moves)}";
        Assert.True(blows.Count >= 9, told);
        Assert.True(blows.Values.Sum() / 12.0 > 35, told);
        Assert.True((blows.GetValueOrDefault(HuntBlow.Leap) + blows.GetValueOrDefault(HuntBlow.Lunge)) / (double)blows.Values.Sum() is > 0.1 and < 0.6, told);
        Assert.True(widest > 15, told);
        // Now and then somebody stays right beside her, where only blows from the spot get to, while she can't leap yet.
        Assert.True(longest <= 9, told);
        // Something of hers gets nearly everywhere: she only sets out on foot now and then.
        Assert.Contains(HuntMove.WalksIn, moves);
        TestContext.Current.TestOutputHelper?.WriteLine(told);
    }

    /// <summary>Nobody has looked at the ground, or it is all trees: she stays where she is and fights there.</summary>
    [Fact]
    public void WithoutRoomSheStaysWhereSheIs()
    {
        List<HuntSolid> wood = [];
        for (var x = -33; x <= 33; x += 6)
            for (var z = -40; z <= 27; z += 6)
                if (Math.Abs(x) > 7 || z is < -16 or > 6) wood.Add(FakeHunt.Tree(x, z));
        foreach (var hunt in (FakeHunt[])[Loose(3, null, false, (FakeHunt.Ada, 9, 1)), Loose(3, [.. wood], true, (FakeHunt.Ada, 9, 1))])
        {
            var from = hunt.Feet;
            hunt.For(30);
            Assert.True(DragonPrey.Flat(hunt.Feet - from) < 12, $"{hunt.Feet - from}");
            Assert.NotEmpty(hunt.Harmed);
            // Over trees she can still fly; where nobody has looked she doesn't.
            if (hunt.Floor is not null) continue;
            while (hunt.Health > HuntNumbers.UpAt[0] - 0.1) hunt.For(1).Hit(FakeHunt.Ada, 0.02);
            hunt.For(10);
            Assert.DoesNotContain(HuntStage.Up, hunt.Stages.Select(s => s.Stage));
        }
    }

    // ------------------------------------------------------------------------------------------------------- blow by blow

    [Fact]
    public void ALeapComesDownBesideThemAndOneHasTimeToGetAway()
    {
        var (seen, away) = (0, 0);
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var hunt = Loose(seed, null, true, (FakeHunt.Ada, 0, 22));
            hunt.Until(h => !IsNone(h), 8);
            if (hunt.Mind.Blow != HuntBlow.Leap) continue;
            var (began, from) = (hunt.Clock, hunt.Feet);
            hunt.For(HuntClips.Leap.LeavesGround + 0.05);
            var signs = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Leap).ToList();
            Assert.Equal([DragonPhase.Sign, DragonPhase.Now], signs.Select(s => s.Sign.Phase));
            var there = signs[1].Sign.At;
            Assert.Equal(HuntClips.Leap.AllOfHer - HuntClips.Leap.LeavesGround, signs[1].Sign.Seconds, 0.05);
            // Her breast comes down on whoever stays; half of them run.
            Assert.InRange(DragonPrey.Flat(hunt.Hunters[FakeHunt.Ada].At - there), 1, 6);
            var runs = seen % 2 == 1;
            // In the outer part of its wave, whichever way she looks as she comes down.
            hunt.Put(FakeHunt.Bo, there + Vector3.UnitX * 5);
            var end = hunt.Clock + HuntClips.Leap.AllOfHer - HuntClips.Leap.LeavesGround + 0.1;
            var off = Vector3.Normalize((hunt.Hunters[FakeHunt.Ada].At - there) with { Y = 0 });
            while (hunt.Clock < end)
            {
                if (runs) hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At + off * 5.5f / 30);
                hunt.Step();
            }
            Assert.True(DragonPrey.Flat(hunt.Feet - there) < 0.3 && Math.Abs(hunt.Feet.Y) < 0.1f, $"{hunt.Feet} {there}");
            Assert.InRange(DragonPrey.Flat(there - from), HuntNumbers.LeapLeast, HuntNumbers.LeapMost);
            Assert.Equal(DragonPhase.Over, hunt.Said(DragonDoes.Leap).Last());
            Assert.Equal(!runs, hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Ada));
            Assert.Equal(HuntStroke.Of(HuntBlow.Leap).Takes * 0.6, Assert.Single(hunt.Harmed, h => h.Harm.Who == FakeHunt.Bo).Harm.Share, 6);
            seen++;
            if (runs) away++;
            // Down she stays down until she stands safely, and goes on.
            hunt.Until(IsNone, 2);
            Assert.InRange(hunt.Clock - began, HuntStroke.Of(HuntBlow.Leap).Lasts - 0.05, HuntStroke.Of(HuntBlow.Leap).Lasts + 0.05);
            Assert.Equal(HuntClips.LeapLand, hunt.Played[^1].Clip);
        }
        Assert.True(seen >= 6 && away >= 3, $"{seen} leaps, {away} got away");
    }

    [Fact]
    public void ALungeGoesAsFarAsTheyAreAndHasToBeSidestepped()
    {
        var (stay, side) = (0, 0);
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var hunt = Loose(seed, null, true, (FakeHunt.Ada, 1, (13.5f + seed % 4) * DragonNumbers.MadeAt));
            hunt.Until(h => !IsNone(h), 8);
            if (hunt.Mind.Blow != HuntBlow.Lunge) continue;
            var from = hunt.Feet;
            hunt.For(0.6);
            // To the side in the last moment: it doesn't turn after them any more.
            var aside = seed % 2 == 0;
            if (aside) hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At + Vector3.Transform(Vector3.UnitX, HuntWay.Level(hunt.Mind.Way!.Yaw)) * 4);
            hunt.Until(IsNone, 4);
            Assert.Equal([DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], hunt.Said(DragonDoes.Lunge));
            var said = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Lunge).ToList();
            // Where one was told they would shut, her jaws shut.
            Assert.True(DragonPrey.Flat(said[0].Sign.At - said[1].Sign.At) < 1.5, $"{said[0]} {said[1]}");
            Assert.InRange(DragonPrey.Flat(hunt.Feet - from), HuntNumbers.LungeAll * HuntNumbers.LungeLeast - 0.1, HuntNumbers.LungeAll * HuntNumbers.LungeMost + 0.1);
            if (aside)
            {
                side++;
                Assert.Empty(hunt.Harmed);
                continue;
            }
            stay++;
            Assert.Equal(HuntStroke.Of(HuntBlow.Lunge).Takes, Assert.Single(hunt.Harmed).Harm.Share);
        }
        Assert.True(stay >= 2 && side >= 2, $"{stay} stayed, {side} went aside");
    }

    /// <summary>The jet that hurts is the one that is seen: it comes over a place when her head points there, and close to her it goes over them.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFireSweepsAsHerHeadDoes(bool back)
    {
        var blow = back ? HuntBlow.FireBack : HuntBlow.Fire;
        (float First, float Last)? Burns(float side, float far)
        {
            var off = Vector3.Transform(Vector3.UnitZ * far, HuntWay.Level(side));
            var hits = Enumerable.Range(0, 201).Select(i => i / 200f).Where(done => HuntStroke.Hits(blow, off, done)).ToList();
            return hits.Count == 0 ? null : (hits[0], hits[^1]);
        }
        var turn = blow == HuntBlow.Fire ? 1 : -1;
        foreach (var far in (float[])[14, 20, 27])
        {
            var (left, middle, right) = (Burns(-30 * turn, far)!.Value, Burns(0, far)!.Value, Burns(30 * turn, far)!.Value);
            Assert.True(left.Last < middle.First && middle.Last < right.First, $"{far}: {left} {middle} {right}");
            // One place after the other, and not for long.
            foreach (var one in new[] { left, middle, right }) Assert.InRange(one.Last - one.First, 0.01, 0.35);
        }
        Assert.Null(Burns(0, 4));
        Assert.Null(Burns(0, 33));
        Assert.Null(Burns(70, 20));
        Assert.Null(Burns(180, 20));
    }

    // ---------------------------------------------------------------------------------------------------------- hit hard

    [Fact]
    public void MuchAtOnceMakesHerReelAndBreaksOffWhatSheWasAboutToDo()
    {
        var hunt = Loose(2, null, true, (FakeHunt.Ada, 9, 1));
        hunt.Until(h => !IsNone(h) && h.Mind.Blow != HuntBlow.Leap, 20).For(0.3);
        var blow = HuntStroke.Seen(hunt.Mind.Blow).What;
        for (var i = 0; i < 4; i++) hunt.Hit(FakeHunt.Ada, HuntNumbers.StaggersAt * hunt.Mind.AsMuch / 5);
        Assert.Empty(hunt.Said(DragonDoes.Staggers));
        var right = hunt.IsRight(FakeHunt.Ada);
        hunt.Hit(FakeHunt.Ada, HuntNumbers.StaggersAt * hunt.Mind.AsMuch / 4.5);
        Assert.Single(hunt.Said(DragonDoes.Staggers));
        Assert.Equal((HuntBlow.None, DragonPhase.Over), (hunt.Mind.Blow, hunt.Said(blow).Last()));
        hunt.Step();
        // Hit from her right she reels to her left.
        Assert.Equal(right ? HuntClips.StaggersLeft : HuntClips.StaggersRight, hunt.Played[^1].Clip);
        hunt.For(HuntClips.Caught - 0.2);
        Assert.Equal(HuntBlow.None, hunt.Mind.Blow);
        // Then she is steady for a while, however hard one hits.
        var began = hunt.Clock;
        while (hunt.Clock < began + HuntNumbers.SteadyFor - 3) hunt.For(0.5).Hit(FakeHunt.Ada, 0.006);
        Assert.Single(hunt.Said(DragonDoes.Staggers));
        Assert.NotEmpty(hunt.Harmed);
    }

    [Fact]
    public void BeatenInALeapSheLiesDazedWhenSheIsDown()
    {
        for (ulong seed = 1; seed <= 120; seed++)
        {
            var hunt = Loose(seed, null, true, (FakeHunt.Ada, 0, 22));
            hunt.Until(h => !IsNone(h), 8);
            if (hunt.Mind.Blow != HuntBlow.Leap) continue;
            hunt.For(1.6);
            Assert.True(hunt.Feet.Y > 1);
            for (var i = 0; i < 20; i++) hunt.Hit(FakeHunt.Ada, 0.05);
            Assert.Equal((HuntStage.Loose, 0.25), (hunt.Mind.Stage, Math.Round(hunt.Health, 6)));
            hunt.Until(HuntStage.Dazed, 2);
            Assert.True(Math.Abs(hunt.Feet.Y) < 0.1f && !hunt.Dead, $"{hunt.Feet}");
            hunt.For(HuntClips.DazedIn.Seconds + 0.2);
            Assert.True(hunt.Mind.MayBeClimbed);
            // The net is gone long since: it doesn't burst again when somebody climbs on.
            hunt.Put(FakeHunt.Ada, hunt.Mind.Places.Seat with { Y = 0 });
            hunt.Step();
            Assert.True(hunt.Mind.Climb(FakeHunt.Ada));
            Assert.Single(hunt.Nets, n => n == HuntNet.Burst);
            return;
        }
        Assert.Fail("she never leapt");
    }

    // ----------------------------------------------------------------------------------------------------------- up there

    /// <summary>An admin sees all of the fight in one sitting: each time they ask, its next part begins.</summary>
    [Fact]
    public void ByCommandTheFightGoesOnPartByPart()
    {
        var hunt = Loose(5, null, true, (FakeHunt.Ada, 8, 14));
        hunt.For(1);
        Assert.Equal(1, hunt.Health);
        Assert.Equal(HuntNext.TakesOff, hunt.Mind.Next(FakeHunt.Ada));
        hunt.Until(HuntStage.Up, 12);
        Assert.Equal(HuntNumbers.UpAt[0], hunt.Health);
        // Up there nothing can be skipped: she has to come down first.
        Assert.Equal(HuntNext.NotNow, hunt.Mind.Next(FakeHunt.Ada));
        hunt.Until(HuntStage.Loose, 120).For(1);
        Assert.Equal(HuntNext.TakesOff, hunt.Mind.Next(FakeHunt.Ada));
        hunt.Until(HuntStage.Up, 12).Until(HuntStage.Loose, 170).For(1);
        Assert.Equal(HuntNumbers.UpAt[1], hunt.Health);
        Assert.Equal(HuntNext.Beaten, hunt.Mind.Next(FakeHunt.Ada));
        hunt.Until(HuntStage.Dazed, 12);
        Assert.Equal(HuntNumbers.WeakAt, hunt.Health, 6);
        Assert.Equal(1 - HuntNumbers.WeakAt, hunt.Mind.Hurt[FakeHunt.Ada], 6);
        Assert.Equal(HuntNext.NotNow, hunt.Mind.Next(FakeHunt.Ada));
    }

    [Fact]
    public void ByCommandTheNetFallsAndBursts()
    {
        var hunt = new FakeHunt(clearing: true);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        Assert.Equal(HuntNext.NotNow, hunt.Mind.Next(FakeHunt.Ada));
        hunt.Until(HuntStage.Eats);
        Assert.Equal(HuntNext.NetFalls, hunt.Mind.Next(FakeHunt.Ada));
        Assert.Equal(HuntStage.Netted, hunt.Mind.Stage);
        Assert.Equal(HuntNext.NetBursts, hunt.Mind.Next(FakeHunt.Ada));
        hunt.Until(HuntStage.Loose, 20);
        Assert.Equal(1, hunt.Health);
    }

    /// <summary>At the moment she takes to the air for the only time.</summary>
    private static FakeHunt Up(ulong seed, params HuntSolid[] stand)
    {
        var hunt = Loose(seed, stand, true, (FakeHunt.Ada, 8, 14), (FakeHunt.Bo, -10, 12));
        hunt.For(1);
        while (hunt.Health > HuntNumbers.UpAt[0]) hunt.For(0.8).Hit(FakeHunt.Ada, 0.012);
        return hunt.Until(HuntStage.Up, 20);
    }

    [Fact]
    public void OnceSheBurnsTheClearingFromAboveAndComesDownAgain()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = Up(seed, FakeHunt.Tree(24, 10, 15), FakeHunt.Tree(-26, -10, 12));
            hunt.Harmed.Clear();
            hunt.HarmedBy.Clear();
            hunt.Signs.Clear();
            var began = hunt.Clock;
            hunt.For(HuntClips.RoarEnds - 0.2);
            Assert.Equal((HuntClips.RoarsThere, HuntPart.Stands), (hunt.Played[^1].Clip, hunt.Mind.Way!.Part));
            hunt.Until(HuntStage.Loose, 120);
            var told = $"seed {seed}: {hunt.Clock - began:0.0} s, {string.Join(' ', hunt.Played.Where(p => p.At >= began).Select(p => $"{p.At - began:0.0} {p.Clip.Name}"))}";
            Assert.InRange(hunt.Clock - began, 50, 85);
            // Her landing is seen as she lands.
            Assert.Contains(hunt.Played, p => p.Clip.Name == HuntClips.Flares.Name && p.At > hunt.Clock - 3);
            Assert.Equal(Enumerable.Repeat((DragonPhase[])[DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], HuntNumbers.Strips[0]).SelectMany(p => p), hunt.Said(DragonDoes.Breath));
            // The ground burns where they stood, and whoever stays there burns with it.
            var burns = hunt.Signs.Where(s => s.Sign.What == DragonDoes.GroundBurns).ToList();
            Assert.Equal(5 * HuntNumbers.Strips[0], burns.Count);
            Assert.All(burns, b => Assert.Equal(0, b.Sign.At.Y, 0.01));
            Assert.Contains(burns, b => hunt.Hunters.Values.Any(h => DragonPrey.Flat(h.At - b.Sign.At) < 5));
            Assert.Contains(HuntBlow.Fire, hunt.HarmedBy);
            // Her fire is seen for as long as there is some, and she flies low but over everything.
            var (first, last) = (hunt.Signs.First(s => s.Sign.What == DragonDoes.Breath).At, hunt.Signs.Last(s => s.Sign.What == DragonDoes.Breath).At);
            foreach (var (at, feet, velocity, _, part) in hunt.Flown.Where(f => f.At > began && f.Part == HuntPart.Flies))
            {
                Assert.True(feet.Y > (at < first || at > last ? 6.5f : HuntNumbers.StripHigh[0] - 2) && velocity.Length() < 42, $"{told}\n{at - began:0.0}: {feet} {velocity}");
            }
            Assert.Contains(HuntClips.FireIn, hunt.Played.Where(p => p.At > began).Select(p => p.Clip));
            Assert.Contains(HuntClips.Fire, hunt.Played.Where(p => p.At > began).Select(p => p.Clip));
            Assert.True(hunt.Floor!.Bears(hunt.Feet, wings: true), told);
            Assert.True(Math.Abs(hunt.Feet.Y) < 0.3f, told);
            // Never again.
            hunt.For(40).Hit(FakeHunt.Ada, 0.05);
            hunt.For(20);
            Assert.Equal(1, hunt.Stages.Count(s => s.Stage == HuntStage.Up));
        }
    }

    /// <summary>Over their heads she drives up only a little dust: they have to see the marks of her blows, and where it burns.</summary>
    [Fact]
    public void SheHidesNothingOnTheGroundAsSheFliesOverThem()
    {
        var (hunt, air, last, low) = (Up(1), new WildMoments(), 0.0, 0);
        last = hunt.Clock;
        hunt.Watches = step =>
        {
            var flies = air.Step(hunt.Clock - last, step, default, hunt.Feet.Y, 1);
            last = hunt.Clock;
            if (hunt.Mind.Way!.Part == HuntPart.Stands) Assert.True(flies is null, $"{step.Clip.Name} at {hunt.Clock:0.0}, {hunt.Mind.Stage}, {hunt.Mind.InTheAir}: {flies}");
            if (flies is not { } now || now.Moments.Low < OwnWash.Least) return;
            low++;
            Assert.InRange(now.Leaves, 0, 0.36);
        };
        hunt.Until(HuntStage.Loose, 120);
        Assert.True(low > 30, $"{low} steps low over the ground");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShotDownSheFallsOntoTheClearing(bool beaten)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = Up(seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.ComesRound, 30).For(0.5 + seed * 0.4);
            Assert.True(hunt.Feet.Y > 8);
            var before = hunt.Health;
            // For two of them she is stronger than for one.
            while (beaten ? hunt.Health > 0.2501 : before - hunt.Health < HuntNumbers.ShotDown * hunt.Mind.AsMuch) hunt.Hit(FakeHunt.Ada, 0.0101);
            Assert.Equal(HuntStage.Up, hunt.Mind.Stage);
            // Over the clearing or on her way back to it: outside of it there is nowhere to fall.
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Falls, 20);
            Assert.InRange(hunt.Health, beaten ? 0.2499 : before - HuntNumbers.ShotDown * hunt.Mind.AsMuch - 0.011, beaten ? 0.2501 : before - HuntNumbers.ShotDown * hunt.Mind.AsMuch + 0.0001);
            var began = hunt.Clock;
            hunt.Until(beaten ? HuntStage.Dazed : HuntStage.Loose, 5);
            Assert.InRange(hunt.Clock - began, 1, 3.6);
            // Nothing here stops her but her own orders, and the last one of the fall is carried out in the step after it. In the game the ground does. Then her feet come to where they belong.
            Assert.True(Math.Abs(hunt.Feet.Y) < 0.6f && hunt.Floor!.Bears(hunt.Feet), $"{hunt.Feet}");
            Assert.Single(hunt.Said(DragonDoes.Crashes));
            Assert.NotEqual(DragonPhase.Now, hunt.Said(DragonDoes.Breath).LastOrDefault(DragonPhase.Over));
            Assert.Equal(hunt.Moments.Count(m => m == DragonMoment.Breathes), hunt.Moments.Count(m => m == DragonMoment.StopsBreathing));
            if (beaten) continue;
            // She lies there for a moment: that is what one shot for.
            var free = hunt.Clock;
            hunt.Until(h => !IsNone(h) || h.Mind.Moving != HuntMove.None, 12);
            Assert.True(hunt.Clock - free >= HuntNumbers.Gasps - 0.1, $"{hunt.Clock - free}");
        }
    }

    /// <summary>Shot down in the middle of a strip: the ground burns as far as her fire came, and no farther.</summary>
    [Fact]
    public void ShotDownHerFireGoesNoFarther()
    {
        var falls = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = Up(seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Burns, 45).For(0.5);
            var before = hunt.Health;
            while (before - hunt.Health < HuntNumbers.ShotDown * hunt.Mind.AsMuch) hunt.Hit(FakeHunt.Ada, 0.0101);
            hunt.Step();
            if (hunt.Mind.InTheAir != HuntUp.Falls) continue;
            falls++;
            int Burning() => hunt.Signs.Count(s => s.Sign.What == DragonDoes.GroundBurns);
            var burn = Burning();
            Assert.InRange(burn, 1, 4);
            hunt.For(3);
            Assert.Equal(burn, Burning());
        }
        Assert.True(falls > 0, "she never fell out of a strip");

        // The rule itself: 20 m in a second, and out after half of it.
        DragonFire fire = new(new(0, 0, 0), new(0, 0, 20), 1, new DragonRules());
        DragonVisitor Stands(EntityId who, float ahead) => new(who, "burnt", new(0, 0, ahead));
        DragonVisitor[] both = [Stands(FakeHunt.Ada, 5), Stands(FakeHunt.Bo, 15)];
        List<DragonBurn> burnt = [];
        for (var i = 0; i < 15; i++) burnt.AddRange(fire.Step(1 / 30.0, both, [], _ => false));
        fire.Stops();
        for (var i = 0; i < 90; i++) burnt.AddRange(fire.Step(1 / 30.0, both, [], _ => false));
        Assert.Contains(burnt, b => b.Entity == FakeHunt.Ada);
        Assert.DoesNotContain(burnt, b => b.Entity == FakeHunt.Bo);
        Assert.Equal(10, fire.Front, 0.01);
    }

    /// <summary>One player with plain weapons takes a hundredth of her health in ten seconds: she stays for it, and goes when they stop.</summary>
    [Fact]
    public void SheStaysForAsLongAsSomebodyStillHurtsHer()
    {
        var hunt = Loose(3, [], true, (FakeHunt.Ada, 6, 12));
        var began = hunt.Clock;
        while (hunt.Clock < began + HuntNumbers.LooseFor + 110) hunt.For(10).Hit(FakeHunt.Ada, 0.01);
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        var last = hunt.Clock;
        hunt.Until(HuntStage.Leaves, HuntNumbers.LeftAlone + 15);
        Assert.InRange(hunt.Clock - last, HuntNumbers.LeftAlone - 1, HuntNumbers.LeftAlone + 10);
        hunt.Until(h => h.Mind.Over);
        Assert.Equal((HuntEnd.TorLoose, 1), (hunt.Mind.End, hunt.GivenBack));
    }

    /// <summary>With a bow on her body one player alone needs up to 20 minutes, the time she circles not counted.</summary>
    [Fact]
    public void ALoneArcherMayTakeTwentyMinutes()
    {
        var hunt = Loose(3, [], true, (FakeHunt.Ada, 6, 12));
        var began = hunt.Clock;
        while (hunt.Clock < began + 20 * 60 && !hunt.Mind.Over)
        {
            hunt.For(10).Hit(FakeHunt.Ada, 0.004);
            if (hunt.Mind.Way is not null) hunt.Put(FakeHunt.Ada, hunt.Beside(6, 12));
        }
        Assert.Contains(hunt.Mind.Stage, new[] { HuntStage.Loose, HuntStage.Up });
    }

    /// <summary>The only hunter lies dead for a while and wakes a way off: she stands and waits, hurts nobody and keeps her wounds, and the fight goes on when they are back.</summary>
    [Fact]
    public void WhoDiedHasTimeToComeBack()
    {
        var hunt = Loose(3, [], true, (FakeHunt.Ada, 6, 12));
        hunt.For(5).Hit(FakeHunt.Ada, 0.05);
        var health = hunt.Health;
        hunt.Put(FakeHunt.Ada, hunt.At(125, 5));
        hunt.For(5).Harmed.Clear();
        hunt.For(HuntNumbers.AloneFor - 20);
        Assert.Equal((HuntStage.Loose, health, 0), (hunt.Mind.Stage, hunt.Health, hunt.Harmed.Count));
        hunt.Put(FakeHunt.Ada, hunt.Beside(6, 12));
        hunt.For(1);
        Assert.True(hunt.Hit(FakeHunt.Ada, 0.01) > 0);
        hunt.For(HuntNumbers.LeftAlone - 5);
        Assert.False(hunt.Mind.Over);
        Assert.NotEmpty(hunt.Harmed);
    }

    /// <summary>Late in the fight too, when she leaves whoever stops hurting her: from their fall on they have three minutes, and then as long as anybody for the next hit.</summary>
    [Theory]
    [InlineData(125)]
    // An altar so near that they are there as soon as they wake.
    [InlineData(80)]
    public void WhoDiesLateInTheFightHasTheSameTime(float wakes)
    {
        var hunt = Loose(3, [], true, (FakeHunt.Ada, 6, 12));
        var began = hunt.Clock;
        while (hunt.Clock < began + HuntNumbers.LooseFor + 30) hunt.For(10).Hit(FakeHunt.Ada, 0.002);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Up = false };
        hunt.For(20);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Up = true, At = hunt.At(wakes, 5) };
        hunt.For(HuntNumbers.AloneFor - 30);
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        hunt.Put(FakeHunt.Ada, hunt.Beside(6, 12));
        hunt.For(8);
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        Assert.True(hunt.Hit(FakeHunt.Ada, 0.002) > 0);
        hunt.For(HuntNumbers.LeftAlone - 5);
        Assert.False(hunt.Mind.Over || hunt.Mind.Stage == HuntStage.Leaves);

        // They lie there and nobody comes: it ends all the same.
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Up = false };
        hunt.Until(h => h.Mind.Over, HuntNumbers.AloneFor + 60);
        Assert.Equal((HuntEnd.Alone, 1), (hunt.Mind.End, hunt.GivenBack));
    }

    [Fact]
    public void AnAdminOrNobodyAtAllEndsItInTheAirToo()
    {
        var hunt = Up(1);
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Burns, 45);
        hunt.Mind.Stop();
        Assert.Equal((HuntEnd.Broken, 1, DragonPhase.Over), (hunt.Mind.End, hunt.GivenBack, hunt.Said(DragonDoes.Breath).Last()));

        var alone = Up(2);
        alone.Hunters.Clear();
        alone.Until(h => h.Mind.Over, HuntNumbers.AloneFor + 60);
        Assert.Contains(alone.Mind.End, new[] { HuntEnd.Alone, HuntEnd.TorLoose });
        Assert.Equal(1, alone.GivenBack);
        Assert.True(alone.Feet.Y > 15, $"{alone.Feet}");
    }
}
