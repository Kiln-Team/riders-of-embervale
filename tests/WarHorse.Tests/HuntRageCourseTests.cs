// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How her last act begins (<see cref="RageCourse"/>, out/dragon/rage/RAGE.md): down before them, fourteen seconds in which she charges herself up, straight up, and down on one of them; all by one clock.</summary>
public sealed class HuntRageCourseTests
{
    private static HuntSign[] Of(FakeHunt hunt, DragonDoes what, DragonPhase phase) => [.. hunt.Signs.Where(s => s.Sign.What == what && s.Sign.Phase == phase).Select(s => s.Sign)];
    private static double When(FakeHunt hunt, DragonDoes what, DragonPhase phase) => hunt.Signs.First(s => s.Sign.What == what && s.Sign.Phase == phase).At;
    private static Vector3 Middle(FakeHunt hunt) => hunt.Hunters.Values.Aggregate(Vector3.Zero, (sum, h) => sum + h.At) / hunt.Hunters.Count;
    private static string Told(FakeHunt hunt) => string.Join('\n', hunt.Log.TakeLast(12).Select(l => $"{l.At:0.0} {l.Line}")) + "\n"
        + string.Join(' ', hunt.Signs.TakeLast(60).Where(s => s.Sign.What is not (DragonDoes.GroundBurns or DragonDoes.Steps or DragonDoes.Beats)).Select(s => $"{s.At:0.0}:{s.Sign.What}/{s.Sign.Phase}"));

    /// <summary>As she begins to charge herself up, on land with nothing on it. The fire of her strips is out.</summary>
    private static (FakeHunt Hunt, FakeEarth Earth) Charging(ulong seed, double step = 1 / 30.0, FakeEarth? land = null)
    {
        var (hunt, earth) = HuntAirTests.Up(seed, 2, step, land);
        hunt.Until(h => h.Mind.Charged >= 0, 150);
        Assert.True(hunt.Mind.Charged >= 0, Told(hunt));
        return (hunt, earth);
    }

    [Theory]
    [InlineData(1 / 30.0), InlineData(0.05), InlineData(0.1)]
    public void AllOfItGoesByTheSecondsBeforeHerBlow(double step)
    {
        List<string> told = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, earth) = Charging(seed, step);
            var (began, stands, middle, yaw) = (hunt.Clock, hunt.Feet, Middle(hunt), hunt.Mind.Way!.Yaw);
            // Before them, and her nose at them; or straight down out of her storm, which hangs over the middle of them.
            var before = DragonPrey.Flat(middle - stands);
            var drops = hunt.Log.Exists(l => l.Line.Contains("out of where she hangs she drops"));
            Assert.InRange(before, drops ? 0 : RageCourse.Before / 2, drops ? HuntNumbers.HangsAside[^1] + RageCourse.DropsBeside : RageCourse.Before + RageCourse.Beside);
            if (!drops) Assert.InRange(Math.Abs(HuntWay.Off(yaw, HuntWay.YawOf(middle - stands))), 0, 12);
            hunt.Until(HuntStage.Loose, 60);
            var blow = When(hunt, DragonDoes.Bomb, DragonPhase.Now);
            var off = 2 * step + 0.02;
            Assert.InRange(blow - began, RageCourse.Begins - off, RageCourse.Begins + off + 0.1);
            Assert.InRange(blow - When(hunt, DragonDoes.Charges, DragonPhase.Now), RageCourse.Springs - off, RageCourse.Springs + off + 0.1);
            Assert.InRange(blow - When(hunt, DragonDoes.RedSky, DragonPhase.Sign), RageCourse.Reddens - off, RageCourse.Reddens + off + 0.1);
            Assert.InRange(blow - When(hunt, DragonDoes.Tops, DragonPhase.Now), RageCourse.Top - off, RageCourse.Top + off + 0.1);
            Assert.InRange(blow - When(hunt, DragonDoes.Bomb, DragonPhase.Sign), RageCourse.Fixed - off, RageCourse.Fixed + off);
            // Whoever hears a word of it, early or late, knows the same moment by it.
            foreach (var (at, sign) in hunt.Signs.Where(s => s.Sign is { What: DragonDoes.Charges, Phase: not DragonPhase.Over } or { What: DragonDoes.Tops or DragonDoes.Bomb, Phase: DragonPhase.Sign or DragonPhase.Now } && s.At < blow - 0.01))
                Assert.InRange(at + sign.Seconds - (sign is { What: DragonDoes.Tops, Phase: DragonPhase.Sign } ? When(hunt, DragonDoes.Tops, DragonPhase.Now) : blow), -off, off + 0.1);
            Assert.InRange(Of(hunt, DragonDoes.Charges, DragonPhase.Sign).Length, RageCourse.Charges - 1, RageCourse.Charges + 1);

            // She stands there on her feet all that time, and never flies off between.
            var stood = hunt.Flown.Where(f => f.At > began && f.At < began + RageCourse.Charges - step).ToList();
            Assert.All(stood, f => Assert.True(f.Part == HuntPart.Stands && DragonPrey.Flat(f.Feet - stands) < 0.3f, $"seed {seed}: {f}"));
            // Straight up, out of a crater of her own; and so high that she takes her time to come down.
            var rises = hunt.Flown.Where(f => f.Part == HuntPart.Soars).ToList();
            Assert.All(rises.Where(f => f.At < rises[0].At + 0.9), f => Assert.True(DragonPrey.Flat(f.Feet - stands) < 4, $"seed {seed}: {f.Feet} from {stands}"));
            Assert.Contains(earth.Dug, d => !d.Paint && d.Radius is > 3 and < 6 && DragonPrey.Flat(d.At - stands) < 3);
            var high = hunt.Flown.Max(f => f.Feet.Y) - stands.Y;
            Assert.InRange(high, 220, 250);
            // Up there she never stands still by a jerk: from step to step her speed changes by no more than what her launch asks of her.
            var air = hunt.Flown.Where(f => f.At > began && f.Part is HuntPart.Soars or HuntPart.Tips or HuntPart.Hovers).ToList();
            var by = (float)Math.Max(1, step / DragonNumbers.MovesMost);
            var (up, turns) = (0.0, 0.0);
            foreach (var (one, next) in air.Skip((int)(1.1 / step)).Zip(air.Skip((int)(1.1 / step) + 1)))
            {
                up = Math.Max(up, (next.Velocity - one.Velocity).Length() / by / step);
                turns = Math.Max(turns, HuntWay.Between(one.Attitude, next.Attitude) / step);
            }
            told.Add($"seed {seed}, step {step:0.00}: {before:0.0} m before them, {high:0} m high, {air.Max(f => f.Velocity.Length() / by):0} m/s, {up:0} m/s2, {turns:0} deg/s, strikes with {hunt.Flown.Last(f => f.Part == HuntPart.Tips).Velocity.Length() / by:0} m/s");
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.All(told, t => Assert.True(Number(t, @"(\d+) m/s2") <= 145 && Number(t, @"(\d+) deg/s") <= 115, string.Join('\n', told)));

        static double Number(string of, string what) => double.Parse(System.Text.RegularExpressions.Regex.Match(of, what).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The clips of it are made for exactly this way up and these turns of her nose (art/dragon/charge.py, `height`, `nose_goes`, `top_nose`): her feet stand until her legs are straight, and up there she tips over as the clip
    /// has it.</summary>
    [Fact]
    public void SheGoesUpAsHerClipsAreMadeForIt()
    {
        foreach (var (at, high) in ((float, float)[])[(0, 0), (0.25f, 0.3f), (0.42f, 1.5f), (0.75f, 5.8f), (1.25f, 10.1f), (1.5f, 11.3f), (2, 27.1f), (3, 137.7f), (3.8f, 217), (4.9f, 240)]) Assert.Equal(high, RageCourse.Up(at), 1f);
        Assert.Equal((0f, 88f, 40f), (RageCourse.Nose((float)RageCourse.Leaves), RageCourse.Nose(2.3f), RageCourse.Nose((float)(RageCourse.Springs - RageCourse.Tips))));
        // And in between it never goes back or stands still by a jerk.
        for (var t = 0f; t < 4.88f; t += 0.02f) Assert.True(RageCourse.Up(t + 0.02f) >= RageCourse.Up(t) - 0.001f, $"{t}");
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, _) = Charging(seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Soars, 20);
            // The step in which she is there for the first time has already gone up with it.
            var (sprang, from) = (hunt.Clock - 1 / 30.0, hunt.Feet.Y + DragonNumbers.Turns.Y);
            // On sloping ground she stands as it does, until she is off it.
            var stood = Nose(hunt.Flown[^1].Attitude);
            hunt.Until(HuntStage.Loose, 40);
            foreach (var (before, high, nose) in ((double, float, float)[])[(11.7, 0.6f, 0), (11, 8.6f, 52), (10.5, 11.3f, 57), (10, 27, 84), (9.5, 73, 88), (9, 138, 88), (8.3, 210, 79), (7.6, 238, 40)])
            {
                var there = hunt.Flown.Where(f => f.Part == HuntPart.Soars).MinBy(f => Math.Abs(f.At - (sprang + RageCourse.Springs - before)));
                var is_ = (High: there.Feet.Y + Vector3.Transform(DragonNumbers.Turns, there.Attitude).Y - from, Nose: Nose(there.Attitude) - (before > RageCourse.Springs - RageCourse.Leaves ? stood : 0));
                // The point she turns about: her feet go round it as her nose goes up.
                Assert.True(Math.Abs(is_.High - high) < 7 && Math.Abs(is_.Nose - nose) < 7, $"seed {seed}, {before} s before: {is_.High:0.0} m, nose {is_.Nose:0}; {high} m, {nose}");
            }
            // From where she tips over it only goes down, at the very top too.
            var tips = hunt.Flown.Where(f => f.At > sprang + RageCourse.Springs - RageCourse.Tips + 0.05 && f.At < sprang + RageCourse.Springs - RageCourse.Back).ToList();
            Assert.All(tips.Zip(tips.Skip(1)), p => Assert.True(Nose(p.Second.Attitude) < Nose(p.First.Attitude) + 0.05f, $"seed {seed}, {p.First.At - sprang:0.00} s after she springs: {Nose(p.First.Attitude):0.0}, then {Nose(p.Second.Attitude):0.0}"));
        }

        static float Nose(Quaternion of) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitZ, of).Y, -1, 1)) * 180 / MathF.PI;
    }

    /// <summary>The clearing's own places, metres from its middle, that somebody stands at from her second time in the air on; nobody given: where they are.</summary>
    internal static readonly Dictionary<string, (float X, float Z)[]> s_spots = new()
    {
        ["near"] = [], ["at all four edges"] = [(50, 0), (-50, 0), (0, 50), (0, -50)], ["two at her, one at each end"] = [(4, 3), (52, 0), (-52, 0), (-3, 6)], ["in one corner"] = [(38, 38), (36, 40), (40, 34), (30, 40)],
        ["three and an archer"] = [(35, 5), (33, 8), (38, 2), (-52, 0)], ["alone at the edge"] = [(54, 0)],
    };
    public static TheoryData<string> Spots => [.. s_spots.Keys];

    /// <summary>She goes straight up: whatever lies aside she makes up for in her fall. And no farther than 90 m along the ground from anybody, for the game sends her to nobody much farther off.</summary>
    [Theory]
    [MemberData(nameof(Spots))]
    public void SheGoesStraightUpAndEverybodySeesHerAllTheTime(string where)
    {
        var all = new (double Far, double Aside, double Turned, double Hits, double Beside, string Told)[8];
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = Falls(s_spots[where], (ulong)i + 1));
        var told = $"{where}\n{string.Join('\n', all.Select(a => a.Told))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(all.All(a => a.Far <= 90 && a.Aside < 2 && a.Turned < 5 && a.Hits < 30), told);
        // What she still has to turn she turns in her fall: the film, which is turned by what everybody is told here, sees her from where it was made for.
        Assert.True(all.All(a => a.Beside < 5), told);
    }

    internal static (double Far, double Aside, double Turned, double Hits, double Beside, string Told) Falls((float X, float Z)[] spots, ulong seed)
    {
        var (hunt, _) = HuntAirTests.Up(seed, 2);
        var middle = hunt.Floor!.Middle;
        EntityId[] who = [.. hunt.Hunters.Keys];
        foreach (var gone in who.Skip(spots.Length == 0 ? who.Length : spots.Length)) hunt.Hunters.Remove(gone);
        bool Stand()
        {
            foreach (var ((x, z), one) in spots.Zip(who)) hunt.Put(one, middle + new Vector3(x, 0, z));
            return true;
        }
        hunt.Until(h => Stand() && h.Mind.InTheAir == HuntUp.Soars, 200);
        var (sprang, yaw, began) = (Body(), hunt.Mind.Way!.Yaw, hunt.Clock);
        var (far, when, aside, turned) = (0.0, 0.0, 0.0, 0.0);
        hunt.Until(h =>
        {
            Stand();
            if (hunt.Hunters.Values.Max(p => DragonPrey.Flat(p.At - h.Feet)) is var now && now > far) (far, when) = (now, h.Clock - began);
            if (h.Mind.InTheAir != HuntUp.Soars) return h.Mind.InTheAir == HuntUp.Stuck;
            (aside, turned) = (Math.Max(aside, DragonPrey.Flat(Body() - sprang)), Math.Max(turned, Math.Abs(HuntWay.Off(yaw, h.Mind.Way!.Yaw))));
            return false;
        }, 60);
        var hits = hunt.Hunters.Values.Min(p => DragonPrey.Flat(p.At - hunt.Mind.Dives));
        var beside = Math.Abs(HuntWay.Off(yaw, HuntWay.YawOf(Of(hunt, DragonDoes.Tops, DragonPhase.Sign)[^1].Way)));
        return (far, aside, turned, hits, beside, FormattableString.Invariant($"seed {seed}: the film {beside:0} degrees beside her, springs {DragonPrey.Flat(sprang - middle):0} m off the middle, {aside:0.0} m aside, turns {turned:0} going up and {Math.Abs(HuntWay.Off(yaw, hunt.Mind.Way!.Yaw)):0} in all, at most {far:0} m from somebody ({when:0.0} s), strikes {hits:0.0} m from the nearest"));

        Vector3 Body() => hunt.Feet + Vector3.Transform(DragonNumbers.Turns, hunt.Flown[^1].Attitude);
    }

    /// <summary>Her storm comes right before it: out of the hover she drops straight onto what it has laid flat, within two seconds, and all of it goes on from there by the same clock.</summary>
    [Theory]
    [InlineData(1 / 30.0), InlineData(0.05), InlineData(0.1)]
    public void OutOfHerStormSheDropsStraightDown(double step)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2, step);
            var acts = (Queue<HuntAct>)typeof(HuntMind).GetField("_acts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(hunt.Mind)!;
            acts.Clear();
            acts.Enqueue(HuntAct.Storm);
            acts.Enqueue(HuntAct.Dive);
            hunt.Until(h => h.Mind.Charged >= 0, 90);
            var (over, began) = (hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Over }).At, hunt.Clock);
            Assert.True(began - over <= 2 + 3 * step, $"seed {seed}: she stands {began - over:0.00} s after the storm\n{Told(hunt)}");
            var falls = hunt.Flown.Where(f => f.At > over && f.At <= began).ToList();
            Assert.True(falls.Max(f => DragonPrey.Flat(f.Feet - hunt.Feet)) < RageCourse.DropsBeside + 2 && falls.Min(f => f.Feet.Y) > hunt.Mind.Way!.Feet.Y - 0.6f, Told(hunt));
            // Round no faster than tons turn; and all of it, her nose going up against the air too, no faster than in any landing of hers.
            var (round, turns) = (falls.Zip(falls.Skip(1)).Max(p => Math.Abs(HuntWay.Off(Yaws(p.First.Attitude), Yaws(p.Second.Attitude))) / step), falls.Zip(falls.Skip(1)).Max(p => HuntWay.Between(p.First.Attitude, p.Second.Attitude) / step));
            Assert.True(round < 60 && turns < 135, $"seed {seed}: {round:0} deg/s round, {turns:0} deg/s in all");
            // One is told where she comes down, and she does.
            Assert.True(hunt.Signs.Exists(s => s.At >= over && s.Sign is { What: DragonDoes.Leap, Phase: DragonPhase.Now }) && hunt.Said(DragonDoes.Leap).Last() == DragonPhase.Over, Told(hunt));
            hunt.Until(HuntStage.Loose, 60);
            Assert.InRange(When(hunt, DragonDoes.Bomb, DragonPhase.Now) - began, RageCourse.Begins - 0.1, RageCourse.Begins + 0.3);
        }

        static float Yaws(Quaternion of) => HuntWay.YawOf(Vector3.Transform(Vector3.UnitZ, of));
    }

    /// <summary>Her glow burns whoever stands under her, twice a second; her roar throws whoever is near back; and whoever keeps away has all that time in which nothing comes at them.</summary>
    [Theory]
    [InlineData(1 / 30.0), InlineData(0.1)]
    public void OnlyWhoeverStandsTooNearIsHurt(double step)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = Charging(seed, step);
            var began = hunt.Clock;
            hunt.Hunters.Clear();
            foreach (var (who, ahead) in ((EntityId, float)[])[(FakeHunt.Ada, 4), (FakeHunt.Bo, 9), (FakeHunt.Cy, 16)]) hunt.Put(who, hunt.Beside(ahead * 0.6f, ahead * 0.8f));
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Soars, 20);
            var hits = hunt.Harmed.Where(h => h.At > began + 0.6).Select(h => (At: h.At - began, h.Harm.Who, h.Harm.Blow, h.Harm.Throws, h.Harm.Lingers)).ToList();
            var log = $"seed {seed}: {string.Join(' ', hits.Select(h => $"{h.At:0.0}:{(h.Who == FakeHunt.Ada ? "4 m" : h.Who == FakeHunt.Bo ? "9 m" : "16 m")}/{h.Blow}/{h.Throws}"))}";
            Assert.All(hits, h => Assert.True(h.Blow is HuntBlow.Belly or HuntBlow.Gust, log));
            var scorched = hits.Where(h => h.Blow == HuntBlow.Belly).ToList();
            Assert.All(scorched, h => Assert.True(h.Who == FakeHunt.Ada && h.At >= RageCourse.Begins - RageCourse.Glows - 0.01, log));
            Assert.InRange(scorched.Count, 2 * (RageCourse.Glows - RageCourse.Films) - 3, 2 * (RageCourse.Glows - RageCourse.Films) + 1);
            // Once the film glides in nothing hurts anybody, however near they are.
            Assert.All(hits, h => Assert.True(h.At <= RageCourse.Begins - RageCourse.Films + step + 0.01, log));
            var blast = hits.Where(h => h.Blow == HuntBlow.Gust).ToList();
            Assert.Equal([FakeHunt.Ada, FakeHunt.Bo], blast.Select(h => h.Who).OrderBy(static w => w.Value).ToArray());
            Assert.All(blast, h => Assert.True(h.Throws != HuntThrow.None && Math.Abs(h.At - HuntClips.ChargeRoars) < 2 * step + 0.05, log));
        }
    }

    /// <summary>Whatever hits her counts, but nobody beats her out of her rage: until she has struck she keeps two fifths of her health.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void HoweverHardTheyHitHerSheStrikes(bool inTheAir)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = Charging(seed);
            hunt.For(3);
            if (inTheAir) hunt.Until(h => h.Mind.InTheAir == HuntUp.Soars, 20).For(1);
            // As much as ever: her health was made for one, and four are there.
            Assert.Equal(0.05 * HuntNumbers.For(1) / HuntNumbers.For(4), hunt.Hit(FakeHunt.Ada, 0.05), 0.0001);
            hunt.Hit(FakeHunt.Ada, 5);
            hunt.Hit(FakeHunt.Bo, 5);
            Assert.Equal(RageCourse.Keeps, hunt.Health, 0.001);
            hunt.Until(HuntStage.Loose, 60);
            Assert.True(Of(hunt, DragonDoes.Bomb, DragonPhase.Now).Length == 1 && Math.Abs(hunt.Health - RageCourse.Keeps) < 0.001, Told(hunt));
            // Then she can be beaten as ever.
            hunt.For(4).Hit(FakeHunt.Ada, 5);
            hunt.Until(h => h.Mind.Stage == HuntStage.Dazed, 40);
            Assert.Equal(HuntStage.Dazed, hunt.Mind.Stage);
        }
    }

    /// <summary>Shot out of the air on one of her strips she charges herself up where she lies, once she is up again: as long as ever, and then all the rest.</summary>
    [Fact]
    public void ShotDownSheDoesItWhereSheLies()
    {
        var fell = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Burns, 60).For(0.3);
            for (var before = hunt.Health; before - hunt.Health < HuntNumbers.ShotDown * hunt.Mind.AsMuch;) hunt.Hit(FakeHunt.Ada, 0.0101);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Falls || h.Mind.Charged is not null, 120);
            if (hunt.Mind.InTheAir != HuntUp.Falls) continue;
            fell++;
            hunt.Until(h => h.Mind.Charged is not null || h.Mind.Stage != HuntStage.Up, 30);
            var (lies, at) = (hunt.Clock, hunt.Feet);
            Assert.True(hunt.Mind.Charged < 0, Told(hunt));
            Assert.Empty(Of(hunt, DragonDoes.Charges, DragonPhase.Sign));
            hunt.Until(HuntStage.Loose, 60);
            var (begins, blow) = (When(hunt, DragonDoes.Charges, DragonPhase.Sign), When(hunt, DragonDoes.Bomb, DragonPhase.Now));
            Assert.InRange(begins - lies, HuntNumbers.Gasps - 0.1, HuntNumbers.Gasps + 0.2);
            Assert.InRange(blow - begins, RageCourse.Begins - 0.1, RageCourse.Begins + 0.2);
            Assert.True(DragonPrey.Flat(Of(hunt, DragonDoes.Charges, DragonPhase.Now).Single().At - at) < 1, Told(hunt));
        }
        Assert.True(fell >= 4, $"{fell} of 6 fell");
    }

    /// <summary>Nowhere may anything be dug: she comes down, charges herself up and springs all the same, and comes down on her feet as hard as she can. It is taken back that she falls on somebody.</summary>
    [Fact]
    public void WhereNothingMayBeDugSheNeverLeavesItOut()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, earth) = HuntAirTests.Up(seed, 2, earth: new() { Land = static _ => OwnLand.Spared });
            hunt.Until(HuntStage.Loose, 200);
            Assert.True(Of(hunt, DragonDoes.Charges, DragonPhase.Now).Length == 1 && Of(hunt, DragonDoes.Bomb, DragonPhase.Now).Length == 0 && Of(hunt, DragonDoes.Bomb, DragonPhase.Sign).Length == 0, Told(hunt));
            Assert.Equal([DragonPhase.Sign, DragonPhase.Over], hunt.Said(DragonDoes.Tops));
            Assert.True(hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Leap, Phase: DragonPhase.Over }).At > When(hunt, DragonDoes.Charges, DragonPhase.Now), Told(hunt));
            Assert.Equal([DragonPhase.Sign], hunt.Said(DragonDoes.RedSky).Distinct());
            Assert.DoesNotContain(earth.Dug, d => d is { Paint: false, Heap: false });
            Assert.True(Math.Abs(hunt.Feet.Y - (hunt.Floor!.Height(hunt.Feet) ?? 0)) < 0.5, $"{hunt.Feet}");
        }
    }

    /// <summary>An admin ends the fight while she charges herself up, springs or falls: whatever was said of it is taken back, once.</summary>
    [Theory]
    [InlineData(1), InlineData(8), InlineData(14.1), InlineData(16), InlineData(20), InlineData(25)]
    public void EndedInTheMiddleOfItNothingOfItIsLeft(double after)
    {
        var (hunt, _) = Charging(3);
        hunt.For(after);
        Assert.Equal(HuntStage.Up, hunt.Mind.Stage);
        Assert.True(hunt.Mind.Tune(null).Blow > 0);
        hunt.Mind.Stop();
        Assert.True(hunt.Mind.Over);
        Assert.Null(hunt.Mind.Tune(null).Blow);
        Assert.Equal(TuneStage.None, hunt.Mind.Tune(null).Stage);
        foreach (var what in (DragonDoes[])[DragonDoes.Charges, DragonDoes.Tops, DragonDoes.Bomb, DragonDoes.RedSky])
        {
            var all = hunt.Said(what).ToList();
            Assert.True(all.Count == 0 || all[^1] == DragonPhase.Over || what is DragonDoes.Charges && all[^1] == DragonPhase.Now, $"{after:0.0} s: {what} {string.Join(' ', all)}\n{Told(hunt)}");
        }
        Assert.Null(hunt.Mind.Charged);
    }
}
