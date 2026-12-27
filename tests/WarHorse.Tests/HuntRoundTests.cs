using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where nothing goes from the place she is at in the air she flies a round over the clearing, looks again and again, and goes on as soon as there is a way: as tons fly, without a kink.</summary>
public sealed class HuntRoundTests
{
    private static HuntOrder Order(HuntAct act) => new(HuntBlow.None, act);
    private static float YawOf(Vector3 goes) => HuntWay.YawOf(goes);
    private static float Bank(Vector3 goes, Vector3 pull) => MathF.Atan2((pull.X * goes.Z - pull.Z * goes.X) / (goes with { Y = 0 }).Length(), DragonFlight.Gravity) * 180 / MathF.PI;

    /// <summary>She stands on the ground among three of them, somewhere else round her with every seed, and takes off for that one piece.</summary>
    private static (FakeHunt Hunt, FakeEarth Earth) For(HuntAct act, ulong seed, double step = 1 / 30.0, params HuntSolid[] stand)
    {
        FakeEarth earth = new() { Stands = stand };
        var hunt = new FakeHunt(seed: seed, step: step, clearing: true, land: earth);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        foreach (var (who, right, ahead) in ((EntityId, float, float)[])[(FakeHunt.Ada, 8, 14), (FakeHunt.Bo, -10, 12), (FakeHunt.Cy, 12, -6)]) hunt.Put(who, hunt.Mind.Way!.Feet + Vector3.Transform(new Vector3(right, 0, ahead) * (0.7f + seed * 0.2f), HuntWay.Level(seed * 77)));
        hunt.For(seed * 1.5);
        // Asked once: while she is still at something she takes off as soon as that is over.
        Assert.Contains(hunt.Mind.Order(Order(act), FakeHunt.Ada), (HuntDo[])[HuntDo.TakesOff, HuntDo.Next]);
        hunt.Until(HuntStage.Up, 20);
        return (hunt, earth);
    }

    /// <summary>Two rocks right ahead of there, one on each side, higher than she flies: whatever way she takes, it comes too near to one of them in the first second. After that she is past them.</summary>
    private static HuntSolid[] Gate(Vector3 at, Vector3 goes)
    {
        var ahead = Vector3.Normalize(goes with { Y = 0 });
        Vector3 right = new(ahead.Z, 0, -ahead.X);
        return [.. ((float[])[1, -1]).Select(side => at + ahead * 16 + right * side * 7).Select(p => FakeHunt.Tree(p.X, p.Z, 150))];
    }

    /// <summary>Where she is, and how she flies, when she finds the way for that piece at the first look.</summary>
    private static (Vector3 At, Vector3 Goes) Looks(HuntAct act, ulong seed, double step)
    {
        var (hunt, _) = For(act, seed, step);
        var (at, goes) = (Vector3.Zero, Vector3.Zero);
        hunt.Until(h =>
        {
            if (h.Mind.InTheAir is HuntUp.Lands or HuntUp.ComesRound or HuntUp.Nears) return true;
            (at, goes) = (h.Feet + Vector3.Transform(DragonNumbers.Turns, h.Flown.Count > 0 ? h.Flown[^1].Attitude : Quaternion.Identity), h.Mind.Way!.Velocity);
            return false;
        }, 60);
        Assert.DoesNotContain(hunt.Log, l => l.Line.Contains(" yet: "));
        return (at + goes * (float)step, goes);
    }

    /// <summary>What her body did from then until then: degrees a second round, metres a second in a second, and degrees a second in all.</summary>
    private static (double Turns, double Pulls, double Rolls, double Slowest, string Told) Moved(FakeHunt hunt, double from, double to, double step)
    {
        // Where a step is longer than the game moves a body in one she is sent so much faster.
        var by = (float)Math.Max(1, step / DragonNumbers.MovesMost);
        var all = hunt.Flown.Where(f => f.At >= from && f.At <= to).Select(f => (f.At, Velocity: f.Velocity / by, f.Attitude)).ToList();
        var (turns, pulls, rolls, slowest) = (0.0, 0.0, 0.0, 99.0);
        // Over a tenth of a second, or two steps: each new way begins half a step further on than the one before ended, and that alone would look like a turn half as fast again in a single step.
        var apart = Math.Max(2, (int)Math.Round(0.1 / step));
        foreach (var (one, next) in all.Zip(all.Skip(apart)))
        {
            // Where she goes up steeply she turns about herself, and the way that is left along the ground says nothing.
            if (MathF.Min((one.Velocity with { Y = 0 }).Length(), (next.Velocity with { Y = 0 }).Length()) > 12) turns = Math.Max(turns, Math.Abs(HuntWay.Off(YawOf(one.Velocity), YawOf(next.Velocity))) / (apart * step));
            pulls = Math.Max(pulls, (next.Velocity - one.Velocity).Length() / (apart * step));
            rolls = Math.Max(rolls, HuntWay.Between(one.Attitude, next.Attitude) / (apart * step));
            slowest = Math.Min(slowest, next.Velocity.Length());
        }
        // What she did all the way, for whoever has to find out where it was too much.
        var every = Math.Max(1, (int)Math.Round(0.2 / step));
        var told = string.Join(' ', all.Zip(all.Skip(1)).Where((_, i) => i % every == 0).Select(p => $"{p.First.At - from:0.0}:{HuntWay.Off(YawOf(p.First.Velocity), YawOf(p.Second.Velocity)) / step:0}/{p.First.Velocity.Length():0}/{Vector3.Transform(Vector3.UnitX, p.First.Attitude).Y * -90:0}"));
        return (turns, pulls, rolls, slowest, told);
    }

    // --------------------------------------------------------------------------------------------------- in the lab, h4

    /// <summary>
    /// As it was in the lab (h4, 25 December): 48 m from the bait, 24 m/s, something right ahead of her. All eighteen ways were shut at the one look she had, eleven were open 0.93 s later, and she came down on her feet. Now she
    /// begins her round, looks again, and comes down before them to charge herself up for it; and everything that announces it comes as long before it as ever.
    /// </summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.05)]
    [InlineData(0.1)]
    public void ShutAtTheFirstLookAndOpenASecondLaterSheDives(double step)
    {
        List<string> told = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (at, goes) = Looks(HuntAct.Dive, seed, step);
            var (hunt, earth) = For(HuntAct.Dive, seed, step, stand: Gate(at, goes));
            double comes = 0, soars = 0, tips = 0;
            hunt.Until(h =>
            {
                if (comes == 0 && h.Mind.InTheAir == HuntUp.Lands) comes = h.Clock;
                if (soars == 0 && h.Mind.InTheAir == HuntUp.Soars) soars = h.Clock;
                if (tips == 0 && h.Mind.Way!.Part == HuntPart.Tips) tips = h.Clock;
                return h.Mind.Stage == HuntStage.Loose;
            }, 120);
            var log = string.Join('\n', hunt.Log.Where(l => l.Line.StartsWith("up there")).Select(l => $"{l.At:0.00} {l.Line}"));
            told.Add($"seed {seed}: she comes down for it at {comes:0.00}\n{log}");
            var first = hunt.Log.FirstOrDefault(l => l.Line.Contains("no dive yet: "));
            Assert.True(first.Line?.Contains("something in the way") == true, told[^1]);
            Assert.Single(hunt.Log, l => l.Line.Contains("a way for the dive at look"));
            // Not before she is past them, and before her round is over: there has to be a way to a place before them.
            Assert.True(comes - first.At >= HuntNumbers.LooksUp - 1e-6 && comes - first.At < 10, told[^1]);
            // She charges herself up, and then into a crater of her own.
            Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Charges, Phase: DragonPhase.Now });
            Assert.Contains(earth.Dug, d => !d.Paint && d.Radius > 7);
            // What announces it. One hears her as long after she has sprung, sees the comet as long, and where she strikes as long before it.
            Assert.InRange(hunt.Heard.First(h => h.Cue == DragonKinds.Tips && h.At > first.At).At - soars, HuntNumbers.CallsUp - 1e-6, HuntNumbers.CallsUp + step + 1e-6);
            var (sign, blow) = (hunt.Signs.Single(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Sign }), hunt.Signs.Single(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }));
            Assert.InRange(blow.At - sign.At, HuntWay.StrikesIn - HuntNumbers.DiveFixed - 0.15, HuntWay.StrikesIn - HuntNumbers.DiveFixed + 0.4);
            Assert.InRange(blow.At - tips, HuntWay.StrikesIn - 0.1, HuntWay.StrikesIn + 0.4);
            // And on her round, until she comes down out of it, she flies as tons do.
            var (turns, pulls, rolls, slowest, way) = Moved(hunt, first.At + step, comes, step);
            Assert.True(turns <= HuntNumbers.EasesTurns + 5 && pulls <= 16 && rolls <= 95 && slowest > HuntNumbers.EasesSlowest - 0.5, $"{told[^1]}\n{turns:0} deg/s round, {pulls:0.0} m/s2, {rolls:0} deg/s in all, slowest {slowest:0.0} m/s\n{way}");
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
    }

    /// <summary>Where nothing can be dug at all, or nobody is there, a round would be no use: she comes down at once, and charges herself up all the same.</summary>
    [Fact]
    public void NoRoundWhereItWouldBeNoUse()
    {
        var (hunt, earth) = For(HuntAct.Dive, 1);
        earth.Destroys = FireDestroys.Nothing;
        hunt.Until(HuntStage.Loose, 90);
        Assert.DoesNotContain(hunt.Log, l => l.Line.Contains(" yet: "));
        Assert.Contains(hunt.Log, l => l.Line.StartsWith("up there: no dive: "));
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Charges, Phase: DragonPhase.Now });
        Assert.Contains(hunt.Signs, s => s.Sign is { What: DragonDoes.Leap, Phase: DragonPhase.Over });
        Assert.DoesNotContain(hunt.Signs, s => s.Sign.What == DragonDoes.Bomb);

        (hunt, _) = For(HuntAct.Dive, 1);
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Rises, 20);
        foreach (var who in hunt.Hunters.Keys.ToList()) hunt.Put(who, new(150, 0, 150));
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Charges, 30);
        Assert.Contains(hunt.Log, l => l.Line.StartsWith("up there: no dive: nobody in sight"));
        Assert.DoesNotContain(hunt.Log, l => l.Line.Contains(" yet: "));
    }

    // ----------------------------------------------------------------------------------------------------- the last strip

    /// <summary>The last strip gets its second chance the same way.</summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.1)]
    public void TheLastStripIsLookedForAgainOnTheRoundToo(double step)
    {
        var again = 0;
        List<string> told = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (at, goes) = Looks(HuntAct.Strip, seed, step);
            var (hunt, _) = For(HuntAct.Strip, seed, step, stand: Gate(at, goes));
            double comes = 0, burns = 0;
            hunt.Until(h =>
            {
                if (comes == 0 && h.Mind.InTheAir == HuntUp.ComesRound) comes = h.Clock;
                if (burns == 0 && h.Mind.InTheAir == HuntUp.Burns) burns = h.Clock;
                return h.Mind.Stage == HuntStage.Loose;
            }, 90);
            var log = string.Join('\n', hunt.Log.Where(l => l.Line.StartsWith("up there")).Select(l => $"{l.At:0.00} {l.Line}"));
            told.Add($"seed {seed}: comes {comes:0.00}, burns {burns:0.00}\n{log}");
            Assert.True(burns > 0, told[^1]);
            if (hunt.Log.FirstOrDefault(l => l.Line.Contains("no strip yet: ")) is not { Line: not null } first) continue;
            again++;
            Assert.True(comes - first.At >= HuntNumbers.LooksUp - 1e-6 && comes - first.At < 9, told[^1]);
            var (turns, pulls, rolls, slowest, way) = Moved(hunt, first.At + step, burns - 1e-6, step);
            Assert.True(turns <= HuntNumbers.EasesTurns + 5 && pulls <= 20 && rolls <= 75 && slowest > HuntNumbers.EasesSlowest - 0.5, $"{told[^1]}\n{turns:0} deg/s round, {pulls:0.0} m/s2, {rolls:0} deg/s in all, slowest {slowest:0.0} m/s");
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(again >= 4, $"{again} of 6 were shut at the first look\n{string.Join('\n', told)}");
    }

    /// <summary>A whole time in the air with rocks in her way before her last strip: she still does all of it, and it doesn't last for ever.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void WithTheWayShutInTheMiddleOfItSheStillDoesAllOfItInTime(int time)
    {
        List<string> told = [];
        var (dives, strips, runs) = (0, 0, 0);
        for (ulong seed = 1; seed <= 5; seed++)
            foreach (var before in (HuntAct[])[HuntAct.Strip, HuntAct.Dive])
            {
                // Where she is when she looks for the last strip, or for her dive, if nothing stands there.
                var (open, _) = HuntAirTests.Up(seed, time);
                var (at, goes, jets, was) = (Vector3.Zero, Vector3.Zero, 0, HuntUp.None);
                // The first time ends with the hard landing, and that always finds a way.
                if (time == 1 && before == HuntAct.Dive) continue;
                open.Until(h =>
                {
                    var up = h.Mind.InTheAir;
                    if (up == HuntUp.Burns && was != up) jets++;
                    was = up;
                    if (jets == HuntNumbers.Strips[time - 1] - (before == HuntAct.Strip ? 1 : 0) && up is HuntUp.ComesRound or HuntUp.Lands) return true;
                    (at, goes) = (h.Feet + Vector3.Transform(DragonNumbers.Turns, h.Flown.Count > 0 ? h.Flown[^1].Attitude : Quaternion.Identity), h.Mind.Way!.Velocity);
                    return h.Mind.Stage == HuntStage.Loose;
                }, 150);
                if (open.Mind.Stage == HuntStage.Loose) continue;
                var (hunt, _) = HuntAirTests.Up(seed, time, earth: new() { Stands = Gate(at + goes / 30, goes) });
                var (began, log) = (hunt.Clock, hunt.Log.Count);
                hunt.Until(HuntStage.Loose, 150);
                var lines = hunt.Log.Skip(log).Where(l => l.Line.StartsWith("up there")).ToList();
                var burnt = hunt.Signs.Count(s => s.Sign is { What: DragonDoes.Breath, Phase: DragonPhase.Now });
                var lasts = hunt.Clock - began;
                told.Add($"{time}/{seed} {before}: {lasts:0.0} s, {burnt} strips\n{string.Join('\n', lines.Select(l => $"   {l.At - began:0.0} {l.Line}"))}");
                (runs, strips) = (runs + 1, strips + burnt);
                dives += lines.Any(l => l.Line.Contains(": no dive: ")) ? 0 : 1;
                Assert.True(lasts <= HuntNumbers.AirLongest + 12, told[^1]);
            }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(runs >= (time == 1 ? 4 : 8) && dives >= runs - 1 && strips >= HuntNumbers.Strips[time - 1] * runs - 1, $"{runs} times up: a dive in {dives}, {strips} strips\n{string.Join('\n', told)}");
    }

    /// <summary>
    /// As it was in the lab (d2, 25 December, the fourth flight): something high beside her when she looked for the storm, and storm and two strips were gone within three steps. Everything she does up there gets its second look
    /// now, on the same round; into the storm she comes out of it as tons do.
    /// </summary>
    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(2, 1 / 30.0)]
    [InlineData(2, 0.1)]
    public void WithTheWayShutAtTheBeginningOfItNothingIsLeftOut(int time, double step)
    {
        List<string> told = [];
        var runs = 0;
        for (ulong seed = 1; seed <= 5; seed++)
            foreach (var before in (HuntUp[])[HuntUp.Nears, HuntUp.ComesRound])
            {
                // Where she is when she looks for what she hangs there for, or for the first strip, if nothing stands there.
                var (open, _) = HuntAirTests.Up(seed, time, step);
                var (at, goes) = (Vector3.Zero, Vector3.Zero);
                open.Until(h =>
                {
                    if (h.Mind.InTheAir == before) return true;
                    (at, goes) = (h.Feet + Vector3.Transform(DragonNumbers.Turns, h.Flown.Count > 0 ? h.Flown[^1].Attitude : Quaternion.Identity), h.Mind.Way!.Velocity);
                    return h.Mind.Stage == HuntStage.Loose;
                }, 60);
                // Out of hanging there she goes slowly: then nothing is ahead of her that she would only have to get past.
                if (open.Mind.Stage == HuntStage.Loose || goes.Length() < 8) continue;
                var (hunt, _) = HuntAirTests.Up(seed, time, step, earth: new() { Stands = Gate(at + goes * (float)step, goes) });
                var (began, log, hangs) = (hunt.Clock, hunt.Log.Count, 0.0);
                hunt.Until(h =>
                {
                    if (hangs == 0 && h.Mind.InTheAir == HuntUp.Hangs) hangs = h.Clock;
                    return h.Mind.Stage == HuntStage.Loose;
                }, 150);
                var lines = hunt.Log.Skip(log).Where(l => l.Line.StartsWith("up there")).ToList();
                var burnt = hunt.Signs.Count(s => s.At > began && s.Sign is { What: DragonDoes.Breath, Phase: DragonPhase.Now });
                told.Add($"{time}/{seed} {before}: {hunt.Clock - began:0.0} s, hangs at {hangs - began:0.0}, {burnt} strips\n{string.Join('\n', lines.Select(l => $"   {l.At - began:0.0} {l.Line}"))}");
                runs++;
                Assert.True(hangs > 0 && burnt == HuntNumbers.Strips[time - 1], told[^1]);
                // Her swings are wide, and the look she needs more comes on top.
                Assert.True(hunt.Clock - began <= HuntNumbers.AirLongest + 12, told[^1]);
                if (lines.FirstOrDefault(l => l.Line.Contains(" yet: ")) is not { Line: not null } first) continue;
                if (!first.Line.Contains("strip") && first.At < hangs)
                {
                    var (turns, pulls, rolls, _, way) = Moved(hunt, first.At + step, hangs - 3, step);
                    Assert.True(turns <= HuntNumbers.EasesTurns + 5 && pulls <= 20 && rolls <= 75, $"{told[^1]}\n{turns:0} deg/s round, {pulls:0.0} m/s2, {rolls:0} deg/s in all\n{way}");
                }
            }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(runs >= 4, $"{runs} times up\n{string.Join('\n', told)}");
    }

    // ----------------------------------------------------------------------------------------------------- what may not happen on it

    /// <summary>Something stands on both sides of her, so no round is quite free: then she takes the side on which less of it stands, and doesn't fly through a tower because the other way is only narrow.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void WhereNoRoundIsQuiteFreeSheTurnsAwayFromTheTower(int side)
    {
        List<string> told = [];
        var (rounds, through) = (0, 0);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (at, goes) = Looks(HuntAct.Dive, seed, 1 / 30.0);
            var ahead = Vector3.Normalize(goes with { Y = 0 });
            var tower = at + ahead * 32 + new Vector3(ahead.Z, 0, -ahead.X) * (22 * side);
            HuntSolid stands = new("tower", new(FakeHunt.Bait.X + tower.X - 9, FakeHunt.Bait.Y - 1, FakeHunt.Bait.Z + tower.Z - 9), new(FakeHunt.Bait.X + tower.X + 9, FakeHunt.Bait.Y + 150, FakeHunt.Bait.Z + tower.Z + 9));
            var (hunt, _) = For(HuntAct.Dive, seed, stand: [.. Gate(at, goes), stands]);
            var (nearest, began) = (99.0, 0.0);
            hunt.Until(h =>
            {
                if (began == 0 && h.Log.Any(l => l.Line.Contains("no dive yet: "))) began = h.Clock;
                if (began > 0 && h.Mind.InTheAir == HuntUp.Turns)
                    nearest = Math.Min(nearest, new Vector2(Math.Max(Math.Abs(h.Feet.X - tower.X) - 9, 0), Math.Max(Math.Abs(h.Feet.Z - tower.Z) - 9, 0)).Length());
                return h.Mind.Stage == HuntStage.Loose || began > 0 && h.Mind.InTheAir != HuntUp.Turns;
            }, 90);
            told.Add($"seed {seed}: {(began > 0 ? $"no nearer than {nearest:0.0} m" : "no round")}");
            if (began == 0) continue;
            rounds++;
            if (nearest < 3) through++;
        }
        Assert.True(rounds >= 4 && through == 0, string.Join('\n', told));
    }

    /// <summary>What they do to her while she hangs there brings her down only if it is as much as belongs to that. She has borne it: it doesn't make her fall the moment she sets out on a round.</summary>
    [Fact]
    public void WhatSheBoreWhileSheHungThereDoesNotBringHerDownOnTheRound()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = For(HuntAct.Rains, seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Hangs, 60);
            Assert.Equal(HuntDo.Next, hunt.Mind.Order(Order(HuntAct.Strip), FakeHunt.Ada));
            hunt.For(2);
            Bears(hunt);
            hunt.Until(h => h.Mind.InTheAir != HuntUp.Hangs, 30);
            Assert.Contains(hunt.Mind.InTheAir, (HuntUp[])[HuntUp.Turns, HuntUp.ComesRound]);
            var goes = hunt.Mind.InTheAir;
            hunt.For(2);
            Assert.True(hunt.Mind.InTheAir == goes, $"seed {seed}: {hunt.Mind.InTheAir}");
            // As much on the round itself does.
            Bears(hunt);
            hunt.For(0.2);
            Assert.True(hunt.Mind.InTheAir == HuntUp.Falls, $"seed {seed}: {hunt.Mind.InTheAir}");
        }

        // More than she bears as she flies, less than while she hangs there.
        static void Bears(FakeHunt hunt)
        {
            for (var before = hunt.Health; before - hunt.Health < (HuntNumbers.ShotDown + HuntNumbers.ShotHanging) / 2 * hunt.Mind.AsMuch;) hunt.Hit(FakeHunt.Ada, 0.005);
        }
    }

    /// <summary>The whole server stands still while she looks: she has got no farther in that time, so she hasn't looked for long either.</summary>
    [Fact]
    public void WhileTheServerStandsStillHerLooksDoNotRunOut()
    {
        List<string> told = [];
        var rounds = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (at, goes) = Looks(HuntAct.Storm, seed, 1 / 30.0);
            var (hunt, _) = For(HuntAct.Storm, seed, stand: Gate(at, goes));
            bool Looked() => hunt.Log.Any(l => l.Line.Contains("no storm yet: "));
            hunt.Until(h => Looked() || h.Mind.Stage == HuntStage.Loose, 60);
            if (!Looked()) continue;
            rounds++;
            hunt.Hangs(HuntNumbers.LooksShort + 1);
            hunt.Until(HuntStage.Loose, 120);
            told.Add($"seed {seed}: {string.Join("; ", hunt.Log.Where(l => l.Line.StartsWith("up there")).Select(l => $"{l.At:0.0} {l.Line}"))}");
            Assert.True(hunt.Signs.Any(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Now }), told[^1]);
        }
        Assert.True(rounds >= 3, $"{rounds}\n{string.Join('\n', told)}");
    }

    // --------------------------------------------------------------------------------------------------- the round itself

    /// <summary>From wherever she is and however she flies there: she rolls into it slowly, never turns faster than tons do, never slows down to a stop, and is level over the middle at the end.</summary>
    [Fact]
    public void TheRoundIsFlownAsTonsFly()
    {
        List<string> bad = [];
        WildDice dice = new(7);
        var near = 0;
        for (var i = 0; i < 400; i++)
        {
            var at = Vector3.Transform(Vector3.UnitZ * (float)dice.Between(5, 60), HuntWay.Level((float)dice.Between(0, 360))) + Vector3.UnitY * (float)dice.Between(20, 45);
            var goes = Vector3.Transform(new Vector3(0, (float)dice.Between(-2, 7), 24), HuntWay.Level((float)dice.Between(0, 360)));
            Vector3 over = new(2, 45, -3);
            var (left, right) = (new HuntRound(at, goes, 0, 0, over, -1), new HuntRound(at, goes, 0, 0, over, 1));
            // She takes the shorter one if both are free.
            if (DragonPrey.Flat((left.Lasts < right.Lasts ? left : right).To - over) < 20) near++;
            var round = i % 2 == 0 ? right : left;
            var (turns, bank, rolls, slowest, off) = (0f, 0f, 0f, 99f, 0f);
            const float every = 0.02f;
            var last = 0f;
            for (var t = 0f; t < round.Lasts - every; t += every)
            {
                var (now, next) = ((round.At(t + every) - round.At(t)) / every, (round.At(t + 2 * every) - round.At(t + every)) / every);
                var leans = Bank(now, round.Pull(t + every / 2));
                (turns, bank, slowest) = (Math.Max(turns, MathF.Abs(HuntWay.Off(YawOf(now), YawOf(next))) / every), Math.Max(bank, MathF.Abs(leans)), Math.Min(slowest, now.Length()));
                if (t > 0) rolls = Math.Max(rolls, MathF.Abs(leans - last) / every);
                last = leans;
                if (t < round.Lasts - 3 * every) off = Math.Max(off, ((next - now) / every - round.Pull(t + every)).Length());
            }
            var ends = Bank(round.Goes, round.Pull(round.Lasts - 0.01f));
            if ((round.At(0) - at).Length() > 0.01f || turns > 27 || bank > HuntNumbers.TurnLeans + 0.5f || rolls > HuntNumbers.TurnRolls + 2 || slowest < 17 || off > 6 || MathF.Abs(ends) > 11 || round.Lasts < HuntNumbers.TurnLeast - 0.01f || round.Lasts > HuntNumbers.TurnMost + 0.1f || round.To.Y is < 38 or > 50)
                bad.Add($"{at:0} {goes:0} side {(i % 2 == 0 ? 1 : -1)}: {round.Lasts:0.0} s, {turns:0} deg/s, leans {bank:0}, rolls {rolls:0} deg/s, slowest {slowest:0.0}, off {off:0.0}, ends leaning {ends:0} at {round.To:0}");
        }
        Assert.True(bad.Count == 0 && near > 360, $"{near} of 400 end over the middle, {bad.Count} bad\n{string.Join('\n', bad.Take(12))}");
    }

    /// <summary>What goes on out of the middle of a round begins with the pull she already flies with, and she comes out of it level. Without one everything is as it was.</summary>
    [Fact]
    public void AWayOutOfATurnBeginsWithThatTurn()
    {
        Vector3 from = new(-48.4f, 32.5f, -3.4f), goes = new(-20, 4, -8), to = new(20, 95, 40), comes = new(10, 0, 24), pull = new(4, -1, -11);
        HuntCurve plain = new(from, goes, to, comes, 7), eased = new(from, goes, to, comes, 7, pull);
        Assert.True((eased.Pull(0) - pull).Length() < 0.01f && eased.Pull(7).Length() < 0.01f, $"{eased.Pull(0)} {eased.Pull(7)}");
        foreach (var curve in (HuntCurve[])[plain, eased])
        {
            Assert.True((curve.At(0) - from).Length() < 0.001f && (curve.At(7) - to).Length() < 0.01f && (curve.Goes(0) - goes).Length() < 0.01f && (curve.Goes(7) - comes).Length() < 0.01f);
            for (var t = 0.1f; t < 6.9f; t += 0.3f)
            {
                Assert.True(((curve.At(t + 0.05f) - curve.At(t - 0.05f)) / 0.1f - curve.Goes(t)).Length() < 0.1f, $"{t}");
                Assert.True(((curve.Goes(t + 0.05f) - curve.Goes(t - 0.05f)) / 0.1f - curve.Pull(t)).Length() < 0.1f, $"{t}");
            }
        }
        // A hook is no way for her, however much time she takes for it.
        Assert.Null(HuntCurve.Eased(from, goes, pull, from + goes * 0.5f, -goes, 4, 10, HuntNumbers.RoundFastest));
    }
}
