using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her time in the air: strips, fire down on everybody, the storm, and the fall into a crater of her own.</summary>
public sealed class HuntAirTests
{
    private static readonly EntityId s_dee = new(14);

    /// <summary>At the moment she takes to the air for the first time or the second, on ground that can be dug.</summary>
    internal static (FakeHunt Hunt, FakeEarth Earth) Up(ulong seed, int time = 1, double step = 1 / 30.0, FakeEarth? earth = null, params HuntSolid[] stand) => Up(seed, time, step, earth, true, 1, stand);

    /// <param name="sentFar">The server sends her up to 200 m.</param>
    /// <param name="spread">So many times as far apart as usual they stand.</param>
    internal static (FakeHunt Hunt, FakeEarth Earth) Up(ulong seed, int time, double step, FakeEarth? earth, bool sentFar, float spread, HuntSolid[] stand)
    {
        earth ??= new();
        var hunt = new FakeHunt(seed: seed, step: step, clearing: true, land: earth, sentFar: sentFar, stand: stand);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        foreach (var (who, right, ahead) in ((EntityId, float, float)[])[(FakeHunt.Ada, 8, 14), (FakeHunt.Bo, -10, 12), (FakeHunt.Cy, 12, -6), (s_dee, -4, 20)]) hunt.Put(who, hunt.Beside(right * spread, ahead * spread));
        // So that the first time is over already.
        if (time > 1) hunt.Health = 0.74;
        if (time > 1) hunt.Until(HuntStage.Up, 30).Until(HuntStage.Loose, 120).For(3);
        hunt.Health = HuntNumbers.UpAt[time - 1] - 0.001;
        hunt.Until(HuntStage.Up, 30);
        foreach (var list in (System.Collections.IList[])[hunt.Harmed, hunt.HarmedBy, hunt.Signs, hunt.Played, hunt.Flown]) list.Clear();
        return (hunt, earth);
    }

    /// <summary>Dust, wind and shake of her take-off come 0.05 to 0.1 s before the first of her feet leaves the ground, however long a step of the server is, and only once.</summary>
    [Theory]
    [InlineData(1, 1 / 60.0)]
    [InlineData(1, 1 / 30.0)]
    [InlineData(1, 0.05)]
    [InlineData(2, 1 / 30.0)]
    public void TheGroundFeelsHerPushAsHerFeetLeave(int time, double step)
    {
        // Of her clip rise_up, as art/dragon/airfeet.py stretches her legs in it: the right foot first.
        const double leaves = 0.30;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = Up(seed, time, step);
            // As it is seen: from when the clip begins, which isn't the step in which her way does.
            hunt.Until(h => h.Played.Any(p => p.Clip == HuntClips.Rises), 10);
            Assert.Equal(HuntClips.Crouches, hunt.Played[^2].Clip);
            var rises = hunt.Played[^1].At;
            Assert.Empty(hunt.Said(DragonDoes.TakesOff));
            hunt.For(1);
            var said = Assert.Single(hunt.Signs, s => s.Sign.What == DragonDoes.TakesOff);
            Assert.InRange(rises + leaves - said.At, 0.05 - 1e-6, 0.1 + 1e-6);
        }
    }

    /// <summary>Out of the place she hangs at there is no ground to push from: it comes with the first stroke, at once.</summary>
    [Fact]
    public void OutOfTheAirItComesAtOnce()
    {
        var (hunt, _) = Up(1);
        hunt.Until(h => h.Mind.Way!.Part == HuntPart.Hovers, 120);
        var before = hunt.Said(DragonDoes.TakesOff).Count();
        // Nobody is there any more: she lets go of the air she hangs in and flies away.
        typeof(HuntMind).GetMethod("Leaves", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(hunt.Mind, [HuntEnd.Alone]);
        hunt.Step();
        Assert.Equal(HuntPart.Rises, hunt.Flown[^1].Part);
        Assert.Equal(before + 1, hunt.Said(DragonDoes.TakesOff).Count());
        Assert.Equal(hunt.Flown[^1].At, hunt.Signs.Last(s => s.Sign.What == DragonDoes.TakesOff).At);
    }

    private static string Told(FakeHunt hunt, double began) => $"{hunt.Clock - began:0.0} s: {string.Join(' ', hunt.Played.Select(p => $"{p.At - began:0.0} {p.Clip.Shown}"))}\n{string.Join(' ', hunt.Signs.Where(s => s.Sign.What is not (DragonDoes.GroundBurns or DragonDoes.Steps or DragonDoes.Beats)).Select(s => $"{s.At - began:0.0} {s.Sign.What}/{s.Sign.Phase}"))}\n{string.Join(' ', hunt.Harmed.Where(h => !h.Harm.Lingers).Select(h => $"{h.At - began:0.0} {h.Harm.Blow} {h.Harm.Share:0.00} {h.Harm.Throws}"))}";

    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(1, 0.05)]
    [InlineData(1, 0.12)]
    [InlineData(2, 1 / 30.0)]
    [InlineData(2, 0.08)]
    public void SheDoesAllOfItOneAfterTheOther(int time, double step)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, earth) = Up(seed, time, step);
            var began = hunt.Clock;
            var bodies = new List<(double At, HuntUp Up, HuntPart Part, double In, Vector3 Feet, float Speed, float Nose)>();
            Vector3? hole = null;
            hunt.Until(h =>
            {
                var way = h.Mind.Way!;
                bodies.Add((h.Clock, h.Mind.InTheAir, way.Part, way.In, h.Feet, h.Flown.Count > 0 ? h.Flown[^1].Velocity.Length() : 0, 0));
                if (way.Part == HuntPart.Bombs) hole = way.FallsOn;
                return h.Mind.Stage == HuntStage.Loose;
            }, 150);
            var told = $"seed {seed}: {Told(hunt, began)}\n";
            HuntSign[] Of(DragonDoes what, DragonPhase phase) => [.. hunt.Signs.Where(s => s.Sign.What == what && s.Sign.Phase == phase).Select(s => s.Sign)];
            double When(DragonDoes what, DragonPhase phase) => hunt.Signs.Last(s => s.Sign.What == what && s.Sign.Phase == phase).At;

            // All of it, and not for ever.
            Assert.True(hunt.Clock - began < (time == 1 ? 84 : 134), told);
            Assert.Equal(HuntNumbers.Strips[time - 1], Of(DragonDoes.Breath, DragonPhase.Now).Length);
            // And some with each strip, some again and again on her way round to the next one, and in the storm for those outside it.
            var gobs = Of(DragonDoes.Spit, DragonPhase.Sign).Length - (time == 1 ? 12 : 0);
            Assert.True(gobs >= 4 * HuntNumbers.Strips[time - 1] && gobs <= (hunt.Clock - began) / HuntNumbers.TossEvery * HuntNumbers.TossesMost, $"{gobs} gobs; {told}");
            Assert.Equal(time == 1 ? 0 : 7, Of(DragonDoes.Gust, DragonPhase.Now).Length);
            Assert.Equal((time == 1 ? 0 : 1, time == 1 ? 0 : 1), (Of(DragonDoes.Storm, DragonPhase.Now).Length, Of(DragonDoes.Storm, DragonPhase.Over).Length));

            // While she hangs there her tail doesn't touch the ground.
            var hangs = bodies.Where(b => b.Part == HuntPart.Hovers && b.In > 0.6).ToList();
            Assert.True(hangs.Count > 0 && hangs.All(b => b.Feet.Y >= 7 && b.Speed < 1.5), told + string.Join(' ', hangs.Select(b => $"{b.In:0.0}:{b.Feet.Y:0.0}/{b.Speed:0.0}")));

            // The dive is the end of the fight: the first time she comes down on her feet, on whole ground, and digs nothing.
            if (time == 1)
            {
                Assert.True(hole is null && !earth.Dug.Any(d => !d.Paint && d.Radius > 4 && d.At.Y > d.Radius - 3.5f), told);
                Assert.DoesNotContain(hunt.Played, p => p.Clip == HuntClips.BombStuck || p.Clip == HuntClips.InTheCrater(true).Lies);
                Assert.True(hunt.Floor!.Bears(hunt.Feet), $"{told}{hunt.Feet}");
                continue;
            }

            // One sees where she comes down for as long as it was said, and there she comes down.
            var (sign, blow) = (Of(DragonDoes.Bomb, DragonPhase.Sign).Single(), Of(DragonDoes.Bomb, DragonPhase.Now).Single());
            Assert.Equal(sign.At, blow.At);
            Assert.InRange(When(DragonDoes.Bomb, DragonPhase.Now) - When(DragonDoes.Bomb, DragonPhase.Sign), HuntWay.StrikesIn - HuntNumbers.DiveFixed - 0.15, HuntWay.StrikesIn - HuntNumbers.DiveFixed + 0.4);
            Assert.InRange(sign.Seconds, HuntWay.StrikesIn - HuntNumbers.DiveFixed - 0.15, HuntWay.StrikesIn - HuntNumbers.DiveFixed + 0.4);
            Assert.True((blow.At - hole!.Value).Length() < 0.001f, told);
            // Its middle lies a step and a half behind it.
            Assert.Contains(earth.Dug, d => !d.Paint && d.Radius > 7 && DragonPrey.Flat(d.At - blow.At) is > 1.4 and < 1.6);
            var strikes = When(DragonDoes.Bomb, DragonPhase.Now);
            var body = bodies.Last(b => b.At <= strikes);
            Assert.True(DragonPrey.Flat(body.Feet - blow.At) < 3.5 && Math.Abs(body.Feet.Y) < 3.5, $"{told}{body}");
            // There she lies, in the hole, and nowhere else: so deep under the ground as it was there, which a strip may have torn open before.
            foreach (var one in bodies.Where(b => b.Part == HuntPart.Bombs && b.In > 1.4 && b.In < 4.8))
                Assert.True(Math.Abs(one.Feet.Y - blow.At.Y + HuntWay.Lies) < 0.12 && DragonPrey.Flat(one.Feet - blow.At) is > 0.6 and < 1.2, $"{told}{one} {blow.At}");
            // She stands on whole ground again.
            Assert.True(hunt.Floor!.Bears(hunt.Feet) && Math.Abs(hunt.Feet.Y - hunt.Floor.Height(hunt.Feet)!.Value) < Math.Max(0.3, 6 * step), $"{told}{hunt.Feet} {hunt.Floor.Height(hunt.Feet)}");
            Assert.True(DragonPrey.Flat(hunt.Feet - blow.At) is > 5.5 and < 7, $"{told}{hunt.Feet} {blow.At}");

            // The rocks: each is seen for long enough, comes down where it was said, and never two at once.
            hunt.For(4);
            foreach (var (what, flies) in ((float, (double From, double To))[])[(1, HuntNumbers.RockFalls), (0.6f, HuntNumbers.ChipFlies)])
            {
                // Out of the crater of her dive only the small ones: what falls out of the sky then is no rock of hers (HuntFinaleTests).
                if (what == 1 && time == 2) continue;
                var thrown = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Rock && s.Sign.Phase == DragonPhase.Sign && s.Sign.Hard == what).ToList();
                // The last ones of her first landing may still be in the air as she rises again.
                var burst = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Rock && s.Sign.Phase == DragonPhase.Now && s.Sign.Hard == what && s.At > strikes - 1).ToList();
                Assert.InRange(thrown.Count, what == 1 ? HuntNumbers.Rocks[time - 1] - 1 : HuntNumbers.Chips, what == 1 ? HuntNumbers.Rocks[time - 1] : HuntNumbers.Chips);
                Assert.Equal(thrown.Count, burst.Count);
                foreach (var one in thrown)
                {
                    Assert.InRange(one.Sign.Seconds, flies.From - 0.01, flies.To + 0.01);
                    Assert.Contains(burst, b => b.Sign.At == one.Sign.At && Math.Abs(b.At - one.At - one.Sign.Seconds) <= step + 0.001);
                }
                if (what == 1) Assert.All(burst, b => Assert.InRange(b.At - strikes, HuntNumbers.RocksFrom - step, HuntNumbers.RocksFrom + HuntNumbers.RocksFor + 2.5 * step));
                foreach (var (one, next) in burst.Zip(burst.Skip(1))) Assert.True(next.At - one.At >= 0.249 - 1.5 * step, $"{told}{one.At - strikes} {next.At - strikes}");
            }
        }
    }

    /// <summary>People with swords can only dodge and shoot meanwhile: so it doesn't last too long, and there is never much time in which nothing happens and nothing is announced.</summary>
    [Theory]
    [InlineData(1, 82)]
    [InlineData(2, 134)]
    public void NowhereUpThereIsItEmpty(int time, double most)
    {
        List<string> all = [];
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = Up(seed, time);
            var began = hunt.Clock;
            hunt.Until(HuntStage.Loose, 150);
            var ends = hunt.Clock;
            // What there is to see and to dodge: from the sign of each until it is over; what burns on the ground doesn't count.
            List<(double From, double To, string What)> busy = [(began, began + HuntClips.RoarEnds, "roars"), .. hunt.Heard.Where(h => h.At > began && h.Cue == DragonKinds.Tips).Select(h => (h.At, h.At + 1.5, "calls")),
                .. hunt.Played.Where(p => p.Clip == DragonClips.PlungeIn).Select(p => (p.At, p.At + 1.5, "tips over, calling"))];
            Dictionary<DragonDoes, (double From, double Now)> open = [];
            foreach (var (at, sign) in hunt.Signs.Where(s => s.At >= began))
            {
                if (sign.What is DragonDoes.GroundBurns or DragonDoes.Enrages or DragonDoes.Leap or DragonDoes.RedSky) continue;
                // She springs up over their heads: dust and wind, and everybody looks after her.
                if (sign.What is DragonDoes.TakesOff) busy.Add((at, at + 3, "rises"));
                else if (sign.What is DragonDoes.Gust) busy.Add((at, at + 1, "pushes"));
                // At the top of her dive: some see it in the film shot, and the others from below.
                // She charges herself up before their eyes, springs, and is seen at it.
                else if (sign.What is DragonDoes.Charges) busy.Add((at, at + (sign.Phase == DragonPhase.Now ? RageCourse.Springs - RageCourse.Top : RageCourse.SaidAgain + 0.2), "charges herself up"));
                else if (sign.What is DragonDoes.Tops) { if (sign.Phase == DragonPhase.Now) busy.Add((at, at + HuntNumbers.DiveSeen, "tips over")); }
                else if (sign.What is DragonDoes.Spit or DragonDoes.Rock or DragonDoes.Erupts or DragonDoes.Meteor && sign.Phase == DragonPhase.Sign) busy.Add((at, at + sign.Seconds, $"{sign.What} falls"));
                else if (sign.What is DragonDoes.Meteor) continue;
                else if (sign.Phase == DragonPhase.Sign) open[sign.What] = (at, at + sign.Seconds);
                else if (sign.What is DragonDoes.Bomb or DragonDoes.Climbs) busy.Add((open[sign.What].From, at, $"{sign.What}, blow {at - began:0.0}"));
                else if (sign.Phase == DragonPhase.Now && open.TryGetValue(sign.What, out var since)) open[sign.What] = (since.From, at);
                else if (sign.Phase == DragonPhase.Over && open.Remove(sign.What, out var was)) busy.Add((was.From, at, $"{sign.What}, from {was.Now - began:0.0} on"));
            }
            var (until, gaps, told) = (began, new List<string>(), new List<string>());
            foreach (var (from, to, what) in busy.OrderBy(b => b.From))
            {
                if (from > ends) continue;
                if (from - until > 0.05) told.Add($"  {until - began:0.0}-{from - began:0.0} nothing, {from - until:0.0} s");
                if (from - until > 5) gaps.Add($"{until - began:0.0}-{from - began:0.0}");
                told.Add($"{from - began:0.0}-{to - began:0.0} {what}");
                until = Math.Max(until, to);
            }
            if (ends - until > 5) gaps.Add($"{until - began:0.0}-{ends - began:0.0}");
            if (gaps.Count > 0 || ends - began > most) all.Add($"{time}/{seed}: {ends - began:0.0} s, empty {string.Join(' ', gaps)}; {(seed == 1 ? string.Join('\n', told) + "\n" + Told(hunt, began) : "")}");
        }
        if (all.Count > 0) Assert.Fail(string.Join('\n', all));
    }

    /// <summary>Nothing of it jerks: from one step to the next her velocity changes no more than a body of tons can, but for where she strikes.</summary>
    [Fact]
    public void NothingOfItJerks()
    {
        List<string> all = [];
        foreach (var time in (int[])[1, 2])
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var (hunt, _) = Up(seed, time);
                var began = hunt.Clock;
                (Vector3 Velocity, Quaternion Attitude, HuntPart Part)? last = null;
                Dictionary<HuntPart, (float Pulls, float Turns, double At)> worst = [];
                var lies = "";
                hunt.Until(h =>
                {
                    if (h.Flown.Count == 0) return false;
                    var now = h.Flown[^1];
                    var part = h.Mind.Way!.Part;
                    if (last is { } was && !(part == HuntPart.Bombs && h.Mind.Way.In is > 0.1 and < 1.2 || part == HuntPart.Stands && h.Mind.Way.In < 0.15
                        // As she springs her legs drive her up, as fast as her clip has it (HuntRageCourseTests).
                        || part == HuntPart.Soars && h.Mind.Way.In < 1.1))
                    {
                        var (pulls, turns) = ((now.Velocity - was.Velocity).Length() * 30, HuntWay.Between(was.Attitude, now.Attitude) * 30);
                        var most = worst.GetValueOrDefault(part);
                        worst[part] = (Math.Max(most.Pulls, pulls), Math.Max(most.Turns, turns), pulls > most.Pulls ? h.Mind.Way.In : most.At);
                    }
                    if (part == HuntPart.Bombs && h.Mind.Way.In is > 0.4 and < 2) lies += $" {h.Mind.Way.In:0.00}:{h.Feet.Y:0.00}/{now.Velocity.Y:0.0}";
                    last = (now.Velocity, now.Attitude, part);
                    return h.Mind.Stage == HuntStage.Loose;
                }, 150);
                float Most(HuntPart part) => part switch { HuntPart.Hovers => 16, HuntPart.Bombs => 60, HuntPart.Soars => 145, _ => 40 };
                if (worst.Any(w => w.Value.Pulls > Most(w.Key)) && seed == 1) all.Add(lies);
                if (worst.Any(w => w.Value.Pulls > Most(w.Key))) all.Add($"{time}/{seed}: {string.Join(", ", worst.Select(w => $"{w.Key} {w.Value.Pulls:0} m/s2 {w.Value.Turns:0} deg/s {w.Value.At:0.00} s into it"))}");
            }
        if (all.Count > 0) Assert.Fail(string.Join('\n', all));
    }

    /// <summary>A strip is for one of them; the two who have waited longest get a gob each, with a sign of its own, and never while there is fire on the strip. So nobody is left out for long.</summary>
    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(2, 1 / 30.0)]
    [InlineData(2, 0.1)]
    public void WithEachStripTheTwoWhoHaveWaitedLongestGetAGob(int time, double step)
    {
        List<string> told = [];
        var (gobs, strips, longest) = (0, 0, 0.0);
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var (hunt, _) = Up(seed, time, step);
            var (began, seen, wait, when) = (hunt.Clock, 0, 0.0, 0.0);
            List<(double At, double Bursts, Vector3 There)> thrown = [];
            List<double> jets = [];
            hunt.Until(h =>
            {
                foreach (var (at, sign) in h.Signs.Skip(seen).Select(s => (s.At, s.Sign)))
                {
                    if (sign.What == DragonDoes.Breath && sign.Phase == DragonPhase.Now) jets.Add(at);
                    if (sign.What != DragonDoes.Spit || sign.Phase != DragonPhase.Sign || jets.Count == 0) continue;
                    // The first time what she spits out of the place she hangs at is her rain of fire.
                    if (time == 1 && h.Mind.InTheAir == HuntUp.Hangs) continue;
                    thrown.Add((at, at + sign.Seconds, sign.At));
                    // Never out of her mouth, back through her own body. In the climb they fall off her jaws and behind her (HuntMouthTests), and she is on by a step already.
                    var from = sign.At - sign.Way;
                    Assert.True(sign.Way.Length() >= HuntNumbers.TossLeast - 1e-3 && (h.Mind.InTheAir is not (HuntUp.Burns or HuntUp.Hangs) || (from - h.Feet).Length() > 4.9f), $"{sign} from {from}, she is at {h.Feet}, {h.Mind.InTheAir}");
                    Assert.True(sign.Seconds >= HuntNumbers.TossFalls - 0.01 && h.Hunters.Values.Min(p => DragonPrey.Flat(p.At - sign.At)) < 1, $"{sign}");
                }
                seen = h.Signs.Count;
                // What they waited before that is the ground's.
                if (Math.Min(h.Mind.Waited.Max(), h.Clock - began) is var most && most > wait) (wait, when) = (most, h.Clock - began);
                // From when she charges herself up nobody is meant until her blow.
                return h.Mind.InTheAir == HuntUp.Charges || h.Mind.Stage == HuntStage.Loose;
            }, 150);
            var one = $"seed {seed}: longest wait {wait:0.0} at {when:0.0}; jets {string.Join(' ', jets.Select(j => $"{j - began:0.0}"))}; gobs {string.Join(' ', thrown.Select(g => $"{g.At - began:0.0}-{g.Bursts - began:0.0}"))}; {string.Join(' ', hunt.Signs.Where(s => s.Sign.What is DragonDoes.Bomb or DragonDoes.Storm).Select(s => $"{s.At - began:0.0} {s.Sign.What}/{s.Sign.Phase}"))}";
            told.Add(one);
            Assert.Equal(HuntNumbers.Strips[time - 1], jets.Count);
            // The fire of a strip, and the second time what bursts out of its trench.
            var fire = HuntNumbers.StripLong / HuntNumbers.StripSpeed + (time > 1 ? HuntNumbers.StripBursts : 0);
            Assert.All(thrown, g => Assert.All(jets, j => Assert.True(g.Bursts <= j - 1 || g.Bursts >= j + fire + 0.9, one)));
            Assert.All(thrown, g => Assert.DoesNotContain(thrown, o => o != g && Math.Abs(o.Bursts - g.Bursts) < 1 && DragonPrey.Flat(o.There - g.There) < 2 * HuntLump.Rains.Wide));
            (gobs, strips, longest) = (gobs + thrown.Count, strips + jets.Count, Math.Max(longest, wait));
        }
        // The second time her storm comes last, and no gob flies while she comes down out of it.
        Assert.True(gobs >= strips * 1.8 && longest < (time == 1 ? 17 : 21), $"{gobs} gobs in {strips} strips, longest wait {longest:0.0}\n{string.Join('\n', told)}");
    }

    /// <summary>Late in the fight she leaves whoever stops hurting her. Whoever only gets at her on the ground has as long for the next hit after her time in the air as they had before it.</summary>
    [Fact]
    public void WhoeverOnlyHasASwordIsNotLeftAfterHerTimeInTheAir()
    {
        var hunt = new FakeHunt(seed: 3, clearing: true, land: new FakeEarth());
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        for (var began = hunt.Clock; hunt.Clock < began + HuntNumbers.LooseFor; hunt.Hit(FakeHunt.Ada, 0.0001)) hunt.For(5);
        hunt.Health = HuntNumbers.UpAt[0] - 0.001;
        hunt.Until(HuntStage.Up, 30);
        var rose = hunt.Clock;
        hunt.Until(HuntStage.Loose, 120);
        Assert.True(hunt.Clock - rose > HuntNumbers.LeftAlone, $"{hunt.Clock - rose} s in the air");
        hunt.For(HuntNumbers.LeftAlone - 20);
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        hunt.Until(HuntStage.Leaves, 30);
    }

    /// <summary>Over a wood nobody sees her draw breath: the ground cracks all along the strip, in good time. If she is shot down before, that is called off.</summary>
    [Theory]
    [InlineData(1, 1 / 30.0, false)]
    [InlineData(2, 0.1, false)]
    [InlineData(1, 1 / 30.0, true)]
    public void TheGroundSaysWhereAStripWillBurn(int time, double step, bool shot)
    {
        var falls = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = Up(seed, time, step);
            (double At, HuntSign Sign)[] Cracks(DragonPhase phase) => [.. hunt.Signs.Where(s => s.Sign.What == DragonDoes.Cracks && s.Sign.Phase == phase).Select(s => (s.At, s.Sign))];
            if (shot)
            {
                hunt.Until(_ => Cracks(DragonPhase.Sign).Length > 0, 60).For(0.5);
                var before = hunt.Health;
                while (before - hunt.Health < HuntNumbers.ShotDown * hunt.Mind.AsMuch) hunt.Hit(FakeHunt.Ada, 0.0101);
                hunt.Step();
                // Not everywhere can she fall.
                if (hunt.Mind.InTheAir != HuntUp.Falls) continue;
                falls++;
                Assert.Equal(Cracks(DragonPhase.Sign).Select(c => c.Sign.At).ToHashSet(), Cracks(DragonPhase.Over).Select(c => c.Sign.At).ToHashSet());
                Assert.DoesNotContain(hunt.Signs, s => s.Sign.What == DragonDoes.Breath && s.Sign.Phase == DragonPhase.Now);
                continue;
            }
            hunt.Until(h => h.Mind.Stage == HuntStage.Loose, 150);
            Assert.Empty(Cracks(DragonPhase.Over));
            var jets = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Breath && s.Sign.Phase == DragonPhase.Now).ToList();
            Assert.Equal(HuntNumbers.Strips[time - 1], jets.Count);
            foreach (var jet in jets)
            {
                var signs = Cracks(DragonPhase.Sign).Where(c => c.At < jet.At && c.At > jet.At - 3).ToList();
                var burns = hunt.Signs.Where(s => s.Sign.What == DragonDoes.GroundBurns && s.At >= jet.At && s.At < jet.At + 2.5).ToList();
                Assert.Equal(6, signs.Count);
                foreach (var (at, sign) in signs)
                {
                    Assert.True(sign.Seconds >= 1.2 && jet.At - at >= 1.2, $"{at} {sign} {jet.At}");
                    // There it burns, and then.
                    var there = burns.MinBy(b => DragonPrey.Flat(b.Sign.At - sign.At));
                    Assert.True(DragonPrey.Flat(there.Sign.At - sign.At) <= HuntNumbers.PieceEvery / 2 && Math.Abs(there.At - at - sign.Seconds) < 0.3 + 2 * step, $"{at} {sign} {there}");
                }
            }
        }
        Assert.True(!shot || falls >= 3, $"{falls}");
    }

    /// <summary>Traps stand in the Shroud, and round them there is wood: she burns her strips there too, right over its tops.</summary>
    [Fact]
    public void OverADenseWoodSheBurnsHerStripsFromHigherUp()
    {
        List<string> told = [];
        var (none, strips, high) = (0, 0, 0f);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            WildDice dice = new(seed);
            HuntSolid[] wood = [.. Enumerable.Range(0, 500).Select(_ =>
            {
                var at = Vector3.Transform(Vector3.UnitZ * MathF.Sqrt((float)dice.Between(30 * 30, 95 * 95)), HuntWay.Level((float)dice.Between(0, 360)));
                return FakeHunt.Tree(at.X, at.Z, (float)dice.Between(15, 25));
            })];
            var time = seed % 2 == 0 ? 2 : 1;
            var (hunt, _) = Up(seed, time, earth: new() { Stands = wood });
            var (began, over) = (hunt.Clock, new List<float>());
            hunt.Until(h =>
            {
                if (h.Mind.InTheAir == HuntUp.Burns) over.Add(h.Feet.Y);
                return h.Mind.Stage == HuntStage.Loose;
            }, 150);
            var jets = hunt.Signs.Count(s => s.Sign.What == DragonDoes.Breath && s.Sign.Phase == DragonPhase.Now);
            told.Add($"seed {seed}, time {time}: {jets} strips, her feet {(over.Count == 0 ? 0 : over.Min()):0} to {(over.Count == 0 ? 0 : over.Max()):0} m up, {hunt.Clock - began:0.0} s, longest wait {hunt.Mind.Waited.Max():0.0}");
            (none, strips, high) = (none + (jets == 0 ? 1 : 0), strips + jets, Math.Max(high, over.DefaultIfEmpty().Max()));
        }
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        Assert.True(none == 0 && strips >= 14 && high > 22, string.Join('\n', told));
    }

    /// <summary>Stuck in her crater she is open: what hits her there takes half as much again. And whoever stands there when she bursts out is thrown.</summary>
    [Fact]
    public void WhileSheLiesStuckEveryHitCountsForMore()
    {
        var (hunt, _) = Up(3, 2);
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Hangs, 90);
        var usual = hunt.Hit(FakeHunt.Ada, 0.001);
        hunt.Until(h => h.Mind.IsStuck, 170);
        Assert.InRange(hunt.Mind.Way!.In, HuntNumbers.OpenFrom, HuntNumbers.OpenFrom + 0.1);
        Assert.Equal(usual * HuntNumbers.StuckTakes, hunt.Hit(FakeHunt.Ada, 0.001), 6);
        var since = hunt.Clock;
        // At her head, where the swords are.
        hunt.Put(FakeHunt.Ada, hunt.Mind.Dives + Vector3.Transform(new(1.5f, 0, 5.5f), HuntWay.Level(hunt.Mind.Way.Yaw)));
        // And two at the sides of it: a rock may have got one of them just before her hands come down, and then those do nothing to them.
        hunt.Put(FakeHunt.Bo, hunt.Mind.Dives + Vector3.Transform(new(7, 0, 3), HuntWay.Level(hunt.Mind.Way.Yaw)));
        hunt.Put(FakeHunt.Cy, hunt.Mind.Dives + Vector3.Transform(new(-7, 0, 3), HuntWay.Level(hunt.Mind.Way.Yaw)));
        hunt.Until(h => !h.Mind.IsStuck, 10);
        Assert.InRange(hunt.Clock - since, 4, 4.7);
        Assert.Equal(usual, hunt.Hit(FakeHunt.Ada, 0.001), 6);
        hunt.Until(HuntStage.Loose, 10);
        Assert.Contains(hunt.Harmed, h => h.Harm.Blow == HuntBlow.Climbs && h.Harm.Throws >= HuntThrow.Near);
    }

    /// <summary>What stands under her name: "In the air" from when she leaves the ground until all of her strikes it, and not for as long as she lies in her crater. On a slow server too.</summary>
    [Theory, InlineData(1 / 30.0), InlineData(0.1)]
    public void WithHerBlowIntoTheGroundSheIsNotInTheAirAnyMore(double step)
    {
        var (hunt, _) = Up(3, 2, step);
        List<HuntHigh> all = [hunt.Mind.High];
        hunt.Until(h =>
        {
            if (h.Mind.High != all[^1]) all.Add(h.Mind.High);
            // In the very step in which whoever is near her is thrown, and not before.
            Assert.Equal(all.Contains(HuntHigh.Struck), h.Said(DragonDoes.Bomb).Contains(DragonPhase.Now));
            return h.Mind.Stage == HuntStage.Loose;
        }, 170);
        // Between her storm and her dive she stands before them and charges herself up.
        Assert.Equal([HuntHigh.OnHerFeet, HuntHigh.InTheAir, HuntHigh.OnHerFeet, HuntHigh.InTheAir, HuntHigh.Struck, HuntHigh.OnHerFeet], all);
    }

    /// <summary>Beaten down there she climbs out first, and then lies dazed on whole ground.</summary>
    [Fact]
    public void BeatenInHerCraterSheClimbsOutFirst()
    {
        var (hunt, _) = Up(2, 2);
        hunt.Until(h => h.Mind.IsStuck, 170);
        while (hunt.Health > 0.2501) hunt.Hit(FakeHunt.Ada, 0.05);
        hunt.Until(HuntStage.Dazed, 9);
        Assert.Equal(HuntPart.Stands, hunt.Mind.Way!.Part);
        // Whole but for the trenches of her own strips.
        Assert.True(hunt.Floor!.Bears(hunt.Feet) && Math.Abs(hunt.Feet.Y - hunt.Floor.Height(hunt.Feet)!.Value) < 0.4f, $"{hunt.Feet}");
        Assert.Single(hunt.Said(DragonDoes.Climbs), DragonPhase.Now);
    }

    /// <summary>In a base, on water or where the server lets nothing be dug no crater opens: she comes down on her feet as hard as that, and doesn't lie in the ground.</summary>
    [Theory]
    [InlineData("nothing")]
    [InlineData("water")]
    [InlineData("base")]
    public void WhereNoCraterMayBeDugSheComesDownOnHerFeet(string why)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            FakeEarth earth = new();
            if (why == "nothing") earth.Destroys = FireDestroys.Nothing;
            if (why == "water") earth.Wet = static _ => true;
            if (why == "base") earth.Land = static _ => OwnLand.Theirs;
            var (hunt, _) = Up(seed, earth: earth);
            hunt.Until(h =>
            {
                Assert.True(h.Feet.Y > -0.4f, $"{h.Feet}");
                return h.Mind.Stage == HuntStage.Loose;
            }, 90);
            Assert.DoesNotContain(hunt.Played, p => p.Clip == HuntClips.BombStuck || p.Clip == HuntClips.InTheCrater(true).Lies);
            // It doesn't look like a dive that failed: nothing is said of one.
            Assert.DoesNotContain(hunt.Signs, s => s.Sign.What is DragonDoes.Bomb or DragonDoes.Tops);
            var (sign, now) = (hunt.Signs.Single(s => s.Sign is { What: DragonDoes.Leap, Phase: DragonPhase.Now }), hunt.Signs.Single(s => s.Sign is { What: DragonDoes.Leap, Phase: DragonPhase.Over }));
            Assert.InRange(now.At - sign.At, HuntNumbers.DownSign - 0.2, HuntNumbers.DownSign + 0.2);
            Assert.DoesNotContain(earth.Dug, d => d.Radius > 4 && !d.Paint);
            hunt.For(8);
            Assert.True(hunt.Signs.Count(s => s.Sign is { What: DragonDoes.Rock, Phase: DragonPhase.Now }) >= HuntNumbers.Rocks[0] - 1);
        }
    }

    /// <summary>
    /// As it was in the lab (d3, 25 December, the fourth flight): something high in the middle of them, and from wherever she looked every way to that one place was shut, and there was no storm. She hangs a few metres beside it now.
    /// </summary>
    [Fact]
    public void WhereATreeStandsInTheMiddleOfThemTheStormIsBesideIt()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var open = Hangs(Up(seed, 2).Hunt);
            var tree = FakeHunt.Tree(open.X, open.Z, 24);
            var beside = Hangs(Up(seed, 2, earth: new() { Stands = [tree] }).Hunt);
            Assert.True(beside != default && DragonPrey.Flat(beside - open) is > 7 and < 13, $"seed {seed}: {open} {beside}");
        }
    }

    /// <summary>And no farther from the middle of the clearing than where all of them stand far out: a part of her ring would lie where she doesn't know the ground, and one would see fire there that burns nobody.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void AndTheStormStaysOverTheClearing(int side)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            Vector3 Out(int way, params HuntSolid[] stand)
            {
                var (hunt, _) = Up(seed, 2, earth: new() { Stands = stand });
                foreach (var (i, who) in hunt.Hunters.Keys.ToArray().Index()) hunt.Put(who, new(way * (26 + i), 0, 3 * i - 4));
                return Hangs(hunt);
            }

            // They are far out on one side, and on the other: between the two places lies the middle of the clearing.
            var (here, there) = (Out(side), Out(-side));
            var middle = (here + there) / 2;
            Assert.InRange(DragonPrey.Flat(here - middle), HuntNumbers.HangsWithin - 0.5, HuntNumbers.HangsWithin + 0.1);
            var tree = FakeHunt.Tree(here.X, here.Z, 24);
            var beside = Out(side, tree);
            Assert.True(DragonPrey.Flat(beside - here) > 7 && DragonPrey.Flat(beside - middle) < HuntNumbers.HangsWithin + 0.5, $"seed {seed}: {here} {beside}, the middle is {middle}");
            // A wood stands on the inner side of it, and only farther out there is room.
            var inner = Vector3.Normalize((middle - here) with { Y = 0 });
            var wood = ((float[])[0, 45, -45]).SelectMany(turn => ((float[])[5, 11]).Select(far => here + Vector3.Transform(inner * far, HuntWay.Level(turn)))).Select(at => FakeHunt.Tree(at.X, at.Z, 24));
            var shut = Out(side, [tree, .. wood]);
            Assert.True(shut == default || DragonPrey.Flat(shut - middle) < HuntNumbers.HangsWithin + 0.5, $"seed {seed}: {here} {shut}, the middle is {middle}");
        }
    }

    /// <summary>Where her storm comes down; nothing if there is none.</summary>
    private static Vector3 Hangs(FakeHunt hunt) => hunt.Until(h => h.Signs.Any(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Sign }) || h.Mind.InTheAir >= HuntUp.Soars, 90)
        .Signs.LastOrDefault(s => s.Sign.What == DragonDoes.Storm).Sign.At;
}
