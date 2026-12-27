// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeHunt
{
    long IHuntHost.Clock => (long)(Clock * 1e9);
    /// <summary>What blows at each of them now, and all that has been told of it.</summary>
    internal Dictionary<EntityId, StormBlown> Blown { get; } = [];
    internal List<(double At, EntityId Who, StormBlown? Blown)> Blows { get; } = [];
    void IHuntHost.Blows(EntityId who, StormBlown? blown)
    {
        Blows.Add((Clock, who, blown));
        if (blown is null) Assert.True(Blown.Remove(who), $"{who} is told that it is over, and nothing blew at them");
        else Blown[who] = blown;
    }

    internal Func<EntityId, StormPace> Paces { get; set; } = static _ => StormPace.Player;
    StormPace IHuntHost.Pace(EntityId player) => Paces(player);

    /// <summary>One step of the game for somebody who goes that way by themself: as StormWinds does it.</summary>
    internal void Goes(EntityId who, Vector3 own)
    {
        var one = Hunters[who];
        var push = Blown.TryGetValue(who, out var blown) ? blown.Pushed(blown.Wind.At((long)(Clock * 1e9)), HuntTrap.At(Bait, one.At), own, out _) : default;
        Hunters[who] = one with { At = one.At + (own + push) * (float)_step };
    }
}

/// <summary>Her storm on the server: how hard its wind drives whoever does what, where its ring burns, and who gets a gob in it.</summary>
public sealed class HuntStormTests(ITestOutputHelper output)
{
    private const double Step = 1 / 60.0;
    private const float Run = FightPace.Runs, Sprint = FightPace.Sprints;
    private static readonly StormCourse s_course = new(30);
    private static string M(double value) => value.ToString("0.0#", CultureInfo.InvariantCulture);

    /// <summary>Somebody in it, straight out from the middle, and what they have to give: a sprint costs ten a second, and it comes back as fast from a second after it on.</summary>
    private sealed class Body(float far, float share = 1)
    {
        internal float Far { get; private set; } = far;
        internal double Stamina { get; private set; } = 100;
        internal double Rested { get; private set; } = double.PositiveInfinity;
        internal double Burnt { get; private set; }
        internal int Burns { get; private set; }

        internal void Tires(double to) => Stamina = to;

        internal void Goes(double t, float own, StormPace? pace = null)
        {
            if (own > Run) (Stamina, Rested) = (Stamina - 10 * Step, 0);
            else if ((Rested += Step) > 1) Stamina = Math.Min(100, Stamina + 10 * Step);
            var push = StormPush.On(s_course, t, new(Far, 0, 0), new(-own, 0, 0), pace ?? StormPace.Player, share, out _);
            Far = Math.Max(0.3f, Far + (push.X - own) * (float)Step);
            if (Far < s_course.RingAt(t) - HuntNumbers.RingWide || t >= StormCourse.Over || t < Burnt) return;
            (Burnt, Burns) = (t + HuntNumbers.PoolEvery, Burns + 1);
        }
    }

    private static IEnumerable<double> Blowing { get { for (var t = StormCourse.Pushes[0]; t < StormCourse.Over; t += Step) yield return t; } }
    private static bool InAGust(double t, float far) => StormCourse.Gust(t, far) > 0.05f;

    // ------------------------------------------------------------------------------------------------ how hard it blows

    /// <summary>The numbers of STORM.md: what is left of somebody's own speed against the wind, between the gusts and in one.</summary>
    [Theory]
    [InlineData(0, -1.2, -4.5)]
    [InlineData(Run / 2, -0.6, -3)]
    [InlineData(Run, 0, -1.5)]
    [InlineData(Sprint, 3.5, 1.25)]
    // A roll: all that is faster than a sprint they keep.
    [InlineData(11, 6.5, 4.25)]
    public void WhoStandsIsDrivenOutAndWhoSprintsWinsGroundInAGustToo(float own, double lull, double gust)
    {
        Assert.Equal(lull, own - StormPush.Drives(1, 0, own, StormPace.Player), 1e-4);
        Assert.Equal(gust, own - StormPush.Drives(1, 1, own, StormPace.Player), 1e-4);
    }

    /// <summary>Whoever goes with it, or across it, is pushed like one who stands: nobody is thrown.</summary>
    [Fact]
    public void ItNeverPushesHarderThanItHasTo()
    {
        for (var t = 0.0; t < StormCourse.Still + 1; t += 0.05)
            for (var far = 0f; far < 50; far += 0.5f)
                foreach (var (x, z) in ((float, float)[])[(0, 0), (Sprint, 0), (0, Sprint), (0, -Run)])
                {
                    var push = StormPush.On(s_course, t, new(far, 0, 0), new(x, 0, z), StormPace.Player, 1, out var felt);
                    Assert.True(push.Z == 0 && push.Y == 0 && push.X is >= 0 and <= 4.5001f, $"{t} {far} {push}");
                    if (t < StormCourse.Pushes[0] || t > StormCourse.Still || far >= StormCourse.FrontTo) Assert.Equal((Vector3.Zero, 0), (push, felt.Strength));
                    Assert.InRange(felt.Strength, 0, 1);
                }
    }

    /// <summary>From one step to the next it never jumps: the first gust comes while the wind itself still rises, and with the last one it dies away.</summary>
    [Fact]
    public void ItSwellsAndSinks()
    {
        foreach (var own in (float[])[0, -Run, -Sprint])
            for (var far = 1f; far < 34; far += 0.5f)
            {
                var last = 0f;
                for (var t = 2.5; t < StormCourse.Still + 0.5; t += Step)
                {
                    var now = StormPush.On(s_course, t, new(far, 0, 0), new(own, 0, 0), StormPace.Player, 1, out _).X;
                    Assert.True(Math.Abs(now - last) < 0.8f, $"{own} {far} {t}: {last} {now}");
                    last = now;
                }
            }
    }

    /// <summary>Whoever only stands there is driven out at two and a half to three metres a second, and is at the ring six to eight seconds after her first beat when they stood under her. Whoever runs against it holds between the gusts, and there is most of half a second of that between two of them.</summary>
    [Fact]
    public void ItIsFeltAsSingleShoves()
    {
        foreach (var from in (float[])[StormCourse.Eye + 0.1f, StormCourse.EyeTo, 8, 12])
        {
            Body stands = new(from);
            double? there = null;
            foreach (var t in Blowing)
            {
                stands.Goes(t, 0);
                if (stands.Far >= StormCourse.Ring) there ??= t - StormCourse.Pushes[0];
            }
            var (takes, fast) = (there ?? 99, (StormCourse.Ring - from) / (there ?? 99));
            output.WriteLine($"stands {M(from)} m out: at the ring after {M(takes)} s, {M(fast)} m/s");
            Assert.InRange(fast, 2.4, 3);
            if (from < 3) Assert.InRange(takes, 6, 8);
        }

        foreach (var far in (float[])[5, 10, 15, 19])
        {
            var (since, most, pauses) = (0.0, new List<double>(), 0);
            foreach (var t in Blowing.Where(t => t > StormCourse.Pushes[0] + 0.7 + far / StormCourse.FrontRuns && t < StormCourse.Pushes[^1]))
            {
                var wins = Run - StormPush.On(s_course, t, new(far, 0, 0), new(-Run, 0, 0), StormPace.Player, 1, out _).X > -0.1f;
                if (wins) since += Step;
                else if (since > 0) (_, since, pauses) = (Add(most, since), 0, pauses + 1);
            }
            Assert.True(pauses >= 4 && most.Skip(1).All(p => p >= 0.4), $"{far} m out: {string.Join(' ', most.Select(p => M(p)))}");
        }
        static bool Add(List<double> all, double one) { all.Add(one); return true; }
    }

    /// <summary>
    /// Three things hold: nobody has to sprint through all of it. Whoever sprints in the gusts only and runs between them holds their place; whoever has just fought, with 40 left, is singed at the ring once or twice and
    /// not more; and in a hole or behind something one needs no sprint at all.
    /// </summary>
    [Fact]
    public void NobodyHasToSprintThroughAllOfIt()
    {
        List<string> told = [];
        foreach (var from in (float[])[8, 12, 16])
            foreach (var (name, stamina, share, how) in ((string, double, float, Func<Body, double, float>)[])
            [
                ("stands", 100, 1, static (_, _) => 0),
                ("runs", 100, 1, static (_, _) => Run),
                ("sprints in the gusts, 100", 100, 1, static (b, t) => b.Stamina > 0 && InAGust(t, b.Far) ? Sprint : Run),
                ("sprints in the gusts, 40 left", 40, 1, static (b, t) => b.Stamina > 0 && InAGust(t, b.Far) ? Sprint : Run),
                ("sprints until nothing is left, 100", 100, 1, static (b, t) => b.Stamina > 0 ? Sprint : Run),
                ("in a hole, runs", 100, HuntNumbers.StormLess, static (_, _) => Run),
                ("in a hole, half a run", 100, HuntNumbers.StormLess, static (_, _) => Run / 2),
                ("in a hole behind a guard, stands", 100, HuntNumbers.StormLess * HuntNumbers.StormLess, static (_, _) => 0),
            ])
            {
                Body one = new(from, share);
                one.Tires(stamina);
                var most = from;
                foreach (var t in Blowing)
                {
                    one.Goes(t, one.Far < 1 ? 0 : how(one, t));
                    most = Math.Max(most, one.Far);
                }
                told.Add($"{name}, from {from} m: ends at {M(one.Far)}, at most {M(most)}, stamina {one.Stamina:0}, burnt {one.Burns}");
                if (name.StartsWith("sprints in the gusts, 100", StringComparison.Ordinal)) Assert.True(one.Far <= from + 0.5 && one.Stamina > 20 && one.Burns == 0, told[^1]);
                if (name.StartsWith("sprints in the gusts, 40", StringComparison.Ordinal)) Assert.True(one.Burns <= 2, told[^1]);
                if (name.StartsWith("in a hole, runs", StringComparison.Ordinal)) Assert.True(one.Far < from && one.Stamina == 100, told[^1]);
                if (name == "in a hole, half a run") Assert.True(one.Far <= from + 0.5, told[^1]);
            }
        output.WriteLine(string.Join('\n', told));
    }

    /// <summary>A horse's gallop is its sprint: what is left of it against the wind is as much more as it is faster, and as it canters it holds between the gusts.</summary>
    [Fact]
    public void AGallopIsAHorsesSprint()
    {
        StormPace horse = new(9, 13);
        Assert.Equal(0, horse.Runs - StormPush.Drives(1, 0, horse.Runs, horse), 1e-3);
        Assert.Equal(-1.5, horse.Runs - StormPush.Drives(1, 1, horse.Runs, horse), 1e-3);
        Assert.Equal(1.25 * horse.Sprints / Sprint, horse.Sprints - StormPush.Drives(1, 1, horse.Sprints, horse), 1e-3);
        Assert.Equal(4.5, StormPush.Drives(1, 1, 0, horse), 1e-3);
    }

    /// <summary>What reaches somebody changes a little after it was said, and never in one step.</summary>
    [Fact]
    public void AGuardCountsAMomentLater()
    {
        var one = new StormShare(1, 1, 0).Turns(0.5f, 5);
        Assert.Equal((1f, 1f, 0.5f), (one.Now(5), one.Now(5 + StormShare.Ahead), one.Now(5 + StormShare.Ahead + StormShare.Takes)));
        // Let go in the middle of it.
        var back = one.Turns(1, 5.2);
        Assert.Equal(one.Now(5.2 + StormShare.Ahead), back.Now(5.2 + StormShare.Ahead), 1e-5f);
        Assert.Equal(1, back.Now(6));
    }

    /// <summary>
    /// A player's own game is ahead of what it has heard by as long as a message takes there and back, and the server puts it right afterwards. The gusts themselves it knows from the beginning, so there is nothing to put right;
    /// only what somebody does against the wind (a guard, a hole) is said while it blows, a quarter of a second ahead. On a worse line than that the server corrects them by a hand or two, over several steps.
    /// </summary>
    [Theory]
    [InlineData(0.05, 0, 0.001)]
    [InlineData(0.25, 0, 0.001)]
    [InlineData(0.45, 0, 0.25)]
    // And where the step doesn't say what time it is, so that the clock itself is a little off.
    [InlineData(0.15, 0.03, 0.15)]
    public void ABadLineJerksNobody(double trip, double off, double most)
    {
        StormWind wind = new(new(0, 0, 0), s_course, 0);
        StormShare open = new(1, 1, 0);
        var (worst, late) = (0.0, (int)Math.Round(trip / Step));
        static double T(int step) => 3 + step * Step;
        // The guard goes up at any moment of a gust or a lull.
        for (var up = 60; up < 240; up += 3)
            foreach (var own in (float[])[0, Run, Sprint])
            {
                StormBlown before = new(wind, StormPace.Player, open), after = before with { Share = open.Turns(HuntNumbers.StormLess, T(up)) };
                // Where they are by the server, and by their own game: that one begins from what the server said last, and takes all the steps since then by what it knows now.
                List<double> there = [9];
                for (var i = 0; i < 300; i++) there.Add(there[i] + Goes(i < up ? before : after, T(i), there[i], own));
                for (var i = late; i < 300; i++)
                {
                    var (here, knows) = (there[i - late], i - late < up ? before : after);
                    for (var k = i - late; k < i; k++) here += Goes(knows, T(k) + off, here, own);
                    worst = Math.Max(worst, Math.Abs(here - there[i]));
                }
            }
        output.WriteLine($"{trip * 1000:0} ms there and back, clock off by {off * 1000:0} ms: at most {worst * 100:0.0} cm to put right");
        Assert.True(worst <= most, $"{worst}");

        static double Goes(StormBlown blown, double t, double far, float own) => (blown.Pushed(t, new(far, 0, 0), new(-own, 0, 0), out _).X - own) * Step;
    }

    [Fact]
    public void WhatBlowsAtAPlayerIsToldToTheirOwnGame()
    {
        StormBlown blown = new(new(new(4051.25, 818.5, -4117.75), new(33.5f), 123_456_789_012, 6.25), new(6.5f, 8), new(1, 0.5f, 4.75));
        foreach (var said in (StormBlowsMessage[])[new(new(11), 987_654_321_098, 0.08f, blown), new(new(12), 5, 0, blown with { Wind = blown.Wind with { Ends = double.PositiveInfinity } }), new(new(11), 7, 0, null)])
        {
            var writer = new NetWriter();
            said.Encode(writer);
            var reader = new NetReader(writer.ToArray());
            Assert.Equal(said, StormBlowsMessage.Decode(ref reader));
        }
    }

    // ----------------------------------------------------------------------------------------------------- in the hunt

    /// <summary>At the sign of her storm, everybody away but the ones a test puts there.</summary>
    private static (FakeHunt Hunt, Vector3 Under) Storm(ulong seed, double step = 1 / 30.0, float? farthest = null)
    {
        var (hunt, _) = HuntAirTests.Up(seed, 2, step);
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Nears, 80);
        if (farthest is { } far) hunt.Put(FakeHunt.Bo, hunt.Hunters.Values.Aggregate(Vector3.Zero, (sum, h) => sum + h.At) / hunt.Hunters.Count + far * Vector3.UnitX);
        hunt.Until(h => h.Signs.Any(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Sign }), 40);
        return (hunt, hunt.Signs.Last(s => s.Sign.What == DragonDoes.Storm).Sign.At);
    }

    /// <summary>A place in the open so far from under her; out where nobody has looked at the ground, any.</summary>
    private static Vector3 Open(FakeHunt hunt, Vector3 under, float far) =>
        Enumerable.Range(0, 36).Select(i => under + Vector3.Transform(new(0, 0, far), HuntWay.Level(i * 10))).First(p => hunt.Floor!.Height(p) is null || hunt.Floor.Dug(p) < 0.1f && hunt.Floor.Bears(p));

    /// <summary>The same, and no trench or crater of hers from there on out: at the edge of one the wind drives nobody.</summary>
    internal static Vector3 OpenOn(FakeHunt hunt, Vector3 under, float far) => FindsOpenOn(hunt, under, far) ?? throw new InvalidOperationException($"no open place {far} m from under her");

    /// <summary>Null: her strips lie so that there is none.</summary>
    private static Vector3? FindsOpenOn(FakeHunt hunt, Vector3 under, float far) => Enumerable.Range(0, 36).Select(i => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 10)))
        .Where(w => Enumerable.Range(0, 12).Select(i => under + w * (far + 1.5f * i)).All(p => hunt.Floor!.Height(p) is null || hunt.Floor.Dug(p) < 0.1f && hunt.Floor.Bears(p))).Select(w => (Vector3?)(w * far + under)).FirstOrDefault();

    private static void Alone(FakeHunt hunt, params (EntityId Who, Vector3 At)[] they)
    {
        hunt.Hunters.Clear();
        foreach (var (who, at) in they) hunt.Put(who, at);
        hunt.Harmed.Clear();
    }

    /// <summary>Its sign says how far out the ring lights up, outside everybody, and when she will hang there; its gusts are said as they come, and her clips push when the course says so.</summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.08)]
    public void TheRingLightsUpOutsideOfThemAll(double step)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, under) = Storm(seed, step, seed == 1 ? null : 14 + 10 * seed);
            var sign = hunt.Signs.Last(s => s.Sign.What == DragonDoes.Storm);
            var far = hunt.Hunters.Values.Select(h => DragonPrey.Flat(h.At - under)).Where(f => f <= StormCourse.Most).Max();
            Assert.Equal(Math.Clamp(far + StormCourse.Beyond, StormCourse.Least, StormCourse.Most), sign.Sign.Reach, 0.01);
            hunt.Until(h => h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs), 25);
            var (now, over) = (hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Now }), hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Over }));
            Assert.Equal((sign.Sign.At, sign.Sign.Reach, sign.Sign.At, sign.Sign.Reach), (now.Sign.At, now.Sign.Reach, over.Sign.At, over.Sign.Reach));
            Assert.Equal(sign.Sign.Seconds, now.At - sign.At, 3 * step);
            Assert.Equal(StormCourse.Over, over.At - now.At, 3 * step);
            var gusts = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Gust).ToList();
            Assert.Equal(StormCourse.Pushes.Count, gusts.Count);
            foreach (var (gust, push) in gusts.Zip(StormCourse.Pushes)) Assert.Equal(push, gust.At - now.At, 1.5 * step + 1e-6);
            // What her wings do then is what one sees: the clips follow one another where they fit.
            var clips = hunt.Played.Where(p => p.At > sign.At).Select(p => (At: p.At - now.At, p.Clip)).ToList();
            foreach (var (clip, at) in ((DragonClip, double)[])[(HuntClips.StormIn, HuntClips.StormBegins), (HuntClips.Storm, HuntClips.StormBegins + HuntClips.StormIn.Seconds), (HuntClips.StormOut, HuntClips.StormOver - HuntClips.StormOut.Seconds)])
                Assert.Equal(at, clips.First(c => c.Clip == clip).At, 3 * step);
            Assert.Contains(clips, c => c.Clip == HuntClips.Hover && c.At <= 3 * step);
        }
        // The storm may be left after each of its beats, the hover after each of its own (models/dragon-flight.json).
        Assert.Equal(0, HuntClips.StormRounds / 1.3 % 1, 1e-6);
    }

    /// <summary>Who stands is driven into the fire and burns there; who runs against it and sprints in the gusts isn't. Nobody is thrown by it, and nothing hurts but the fire.</summary>
    [Fact]
    public void TheWindDrivesThemIntoTheRing()
    {
        var tried = 0;
        for (ulong seed = 1; seed <= 12 && tried < 4; seed++)
        {
            var (hunt, under) = Storm(seed);
            if (FindsOpenOn(hunt, under, 9) is not { } idle || FindsOpenOn(hunt, under, 11) is not { } tired) continue;
            tried++;
            var runs = Open(hunt, under, 14);
            Alone(hunt, (FakeHunt.Ada, idle), (FakeHunt.Bo, tired), (FakeHunt.Cy, runs));
            hunt.Until(h =>
            {
                var t = h.Mind.InTheStorm;
                foreach (var (who, way) in ((EntityId, float)[])[(FakeHunt.Ada, 0), (FakeHunt.Bo, Run), (FakeHunt.Cy, 0)])
                {
                    var off = (h.Hunters[who].At - under) with { Y = 0 };
                    var fast = who == FakeHunt.Cy ? InAGust(t, off.Length()) ? Sprint : Run : way;
                    h.Goes(who, t < StormCourse.Pushes[0] ? default : -Vector3.Normalize(off) * fast);
                }
                return h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs);
            }, 25);
            double Far(EntityId who) => DragonPrey.Flat(hunt.Hunters[who].At - under);
            var told = $"seed {seed}: {M(Far(FakeHunt.Ada))} {M(Far(FakeHunt.Bo))} {M(Far(FakeHunt.Cy))}, {string.Join(' ', hunt.Harmed.Select(h => $"{h.Harm.Who} {h.Harm.Blow} {M(h.Harm.Share)}"))}; {string.Join(' ', hunt.Signs.Where(s => s.At > hunt.Clock - 25 && s.Sign.What is DragonDoes.Spit or DragonDoes.Storm).Select(s => $"{s.At:0.0} {s.Sign.What}/{s.Sign.Phase}"))}";
            output.WriteLine(told);
            Assert.True(Far(FakeHunt.Ada) > StormCourse.Ring && Far(FakeHunt.Cy) < 14.6, told);
            var fire = hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Storm).ToList();
            Assert.All(fire, h => Assert.True(h.Harm is { Burns: true, Lingers: true, Throws: HuntThrow.None }, told));
            Assert.True(fire.Count(h => h.Harm.Who == FakeHunt.Ada) >= 2 && fire.All(h => h.Harm.Who != FakeHunt.Cy), told);
            // Its last front is still on its way when she goes on; then it is over for all of them.
            hunt.For(StormCourse.Still - StormCourse.Over + 0.5);
            Assert.Empty(hunt.Blown);
        }
        Assert.Equal(4, tried);
    }

    /// <summary>The ring runs in, and all it has passed burns until it is over: once every half second, whoever is there, on a horse or not.</summary>
    [Fact]
    public void WhatTheRingHasPassedBurns()
    {
        var (hunt, under) = Storm(2, farthest: 24);
        var course = hunt.Mind.Course;
        var (inside, passed, outside) = (Open(hunt, under, 15), Open(hunt, under, 25), Open(hunt, under, course.From + 3));
        Alone(hunt, (FakeHunt.Ada, inside), (FakeHunt.Bo, passed), (FakeHunt.Cy, outside));
        List<double> burns = [];
        var seen = 0;
        hunt.Until(h =>
        {
            foreach (var (_, hit) in h.Harmed.Skip(seen).Where(x => x.Harm.Blow == HuntBlow.Storm))
            {
                Assert.Equal(FakeHunt.Bo, hit.Who);
                Assert.Equal(HuntNumbers.PoolTakes, hit.Share, HuntNumbers.PoolTakes * HuntNumbers.AngerTakes + 1e-6);
                burns.Add(h.Mind.InTheStorm);
            }
            seen = h.Harmed.Count;
            return h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs);
        }, 25);
        var from = Enumerable.Range(0, 1000).Select(i => course.Starts + i * 0.01).First(t => course.RingAt(t) - HuntNumbers.RingWide <= 25);
        Assert.InRange(burns[0], from - 0.05, from + 0.1);
        Assert.InRange(burns[^1], StormCourse.Over - 0.6, StormCourse.Over + 0.1);
        Assert.All(burns.Zip(burns.Skip(1)), two => Assert.InRange(two.Second - two.First, HuntNumbers.PoolEvery - 0.05, HuntNumbers.PoolEvery + 0.1));
    }

    /// <summary>What one sees burning burns, all the way round and all the way out: she hangs as far off the middle of the clearing as she ever does, and a good part of the ring lies where nobody has looked at the ground.</summary>
    [Fact]
    public void ItBurnsWhereverOneSeesIt()
    {
        var unknown = 0;
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2);
            foreach (var (i, who) in hunt.Hunters.Keys.ToArray().Index()) hunt.Put(who, new(26 + i, 0, 3 * i - 4));
            hunt.Until(h => h.Signs.Any(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Sign }), 90);
            var (under, course) = (hunt.Signs.Last(s => s.Sign.What == DragonDoes.Storm).Sign.At, hunt.Mind.Course);
            Dictionary<EntityId, Vector3> all = [];
            for (var turn = 0; turn < 360; turn += 20)
                foreach (var far in (float[])[StormCourse.Ring + 0.5f, 24, course.From - 0.5f])
                    if (under + Vector3.Transform(new(0, 0, far), HuntWay.Level(turn)) is var at && !(hunt.Floor!.Dug(at) > 0.1f)) all.Add(new((uint)(500 + all.Count)), at);
            Alone(hunt, [.. all.Select(p => (p.Key, p.Value))]);
            hunt.Until(h => h.Mind.InTheStorm > StormCourse.Closed + HuntNumbers.PoolEvery + 0.1, 12);
            var burnt = hunt.Harmed.Where(h => h.Harm.Blow == HuntBlow.Storm).Select(h => h.Harm.Who).ToHashSet();
            Assert.All(all, p => Assert.True(burnt.Contains(p.Key), $"seed {seed}: {p.Value} isn't burnt, under {under}, from {course.From}"));
            unknown += all.Values.Count(p => hunt.Floor!.Height(p) is null);
        }
        Assert.True(unknown > 20, $"{unknown}");
    }

    /// <summary>Down in a hole, behind a guard and behind something solid half of it is left, and it is told as it changes and no more often.</summary>
    [Fact]
    public void AHoleAWallAndAGuardHalveIt()
    {
        var (hunt, under) = Storm(3);
        Alone(hunt, (FakeHunt.Ada, Open(hunt, under, 10)));
        hunt.Until(h => h.Mind.InTheStorm > 4, 10);
        Assert.Equal(1, hunt.Blown[FakeHunt.Ada].Share.To);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Shield = true };
        hunt.For(0.1);
        Assert.Equal((1f, 0.5f), (hunt.Blown[FakeHunt.Ada].Share.Was, hunt.Blown[FakeHunt.Ada].Share.To));
        hunt.Wall = true;
        hunt.For(0.4);
        Assert.Equal(0.25f, hunt.Blown[FakeHunt.Ada].Share.To);
        (hunt.Wall, hunt.Hunters[FakeHunt.Ada]) = (false, hunt.Hunters[FakeHunt.Ada] with { Shield = false });
        hunt.For(1);
        Assert.Equal(1, hunt.Blown[FakeHunt.Ada].Share.Now(hunt.Mind.InTheStorm));
        Assert.InRange(hunt.Blows.Count(b => b.Who == FakeHunt.Ada), 4, 6);
        // Whoever is down, or at a base, is left alone.
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { AtBase = true };
        hunt.For(0.7);
        Assert.Equal(0, hunt.Blown[FakeHunt.Ada].Share.Now(hunt.Mind.InTheStorm));
    }

    /// <summary>A mount that goes behind its claws or into its shell holds as much of it off as a player's shield does.</summary>
    [Fact]
    public void AMountsGuardHalvesItToo()
    {
        EntityId turtle = new(2048);
        var (hunt, under) = Storm(1);
        var at = Open(hunt, under, 10);
        Alone(hunt, (FakeHunt.Ada, at + Vector3.UnitY));
        hunt.Stable[turtle] = new(turtle, at) { Owner = FakeHunt.Ada, Rider = FakeHunt.Ada };
        hunt.Until(h => h.Mind.InTheStorm > 4, 10);
        Assert.Equal(1, hunt.Blown[turtle].Share.To);
        hunt.Stable[turtle] = hunt.Stable[turtle] with { Guards = true };
        hunt.For(0.1);
        Assert.Equal(HuntNumbers.StormLess, hunt.Blown[turtle].Share.To);
        hunt.Stable[turtle] = hunt.Stable[turtle] with { Guards = false };
        hunt.For(0.1);
        Assert.Equal(1, hunt.Blown[turtle].Share.To);
    }

    /// <summary>Whoever is thrown flies where the blow sends them, and nothing pushes them besides, from the first moment on: where they come down was looked at before. When they stand again it swells once more.</summary>
    [Fact]
    public void NoWindPushesWhoeverIsThrown()
    {
        var (hunt, under) = Storm(2);
        Alone(hunt, (FakeHunt.Ada, under + 1.5f * Vector3.UnitX));
        hunt.Becomes = static _ => HuntThrow.Near;
        hunt.Until(h => h.Mind.InTheStorm > StormCourse.Pushes[0], 10);
        Assert.Equal(1, hunt.Blown[FakeHunt.Ada].Share.Now(hunt.Mind.InTheStorm));
        hunt.Until(h => h.Harmed.Any(x => x.Harm.Blow != HuntBlow.Storm), 8);
        var thrown = hunt.Harmed.First(x => x.Harm.Blow != HuntBlow.Storm).At;
        // What the game made of it is heard two steps later.
        hunt.Put(FakeHunt.Ada, Open(hunt, under, 8));
        hunt.For(0.1);
        float Share() => hunt.Blown[FakeHunt.Ada].Share.Now(hunt.Mind.InTheStorm);
        for (; hunt.Clock < thrown + HuntThrows.Up(HuntThrow.Near) - 0.05; hunt.Step()) Assert.True(Share() == 0, $"{hunt.Clock - thrown:0.00} s after the blow {Share()}");
        hunt.Until(_ => Share() > 0, 1);
        Assert.InRange(hunt.Clock - thrown, HuntThrows.Up(HuntThrow.Near), HuntThrows.Up(HuntThrow.Near) + StormShare.Ahead + 0.2);
        hunt.For(StormShare.Takes + 0.05);
        Assert.Equal(1, Share());
    }

    /// <summary>Nobody is torn off a wall, a ladder or the rope of a hook: the game puts whoever climbs where it wants them.</summary>
    [Fact]
    public void WhoHoldsOnToSomethingIsNotPushed()
    {
        var (hunt, under) = Storm(3);
        Alone(hunt, (FakeHunt.Ada, Open(hunt, under, 10)));
        hunt.Until(h => h.Mind.InTheStorm > 4, 10);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Holds = true };
        hunt.For(StormShare.Ahead + StormShare.Takes + 0.1);
        Assert.Equal(0, hunt.Blown[FakeHunt.Ada].Share.Now(hunt.Mind.InTheStorm));
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Holds = false };
        hunt.For(StormShare.Ahead + StormShare.Takes + 0.1);
        Assert.Equal(1, hunt.Blown[FakeHunt.Ada].Share.Now(hunt.Mind.InTheStorm));
    }

    /// <summary>And yet no wall is a place to sit it out: whoever hangs on to something in it for two seconds, over the ring's fire too, gets a gob right where they hang. Letting go and climbing on both get them out of it.</summary>
    [Theory]
    // Metres from the middle, and over the ground. The last one is outside of it all.
    [InlineData(10, 6)]
    [InlineData(10, 1.5)]
    [InlineData(24, 6)]
    [InlineData(52, 6)]
    public void WhoHangsOnToSomethingGetsAGobThere(float far, float high)
    {
        foreach (var (falls, climbs) in ((float, float)[])[(0, 0), (high, 0), (0, 4)])
        {
            var (hunt, under) = Storm(1, farthest: 24);
            var foot = Open(hunt, under, far);
            var at = foot with { Y = (hunt.Floor!.Height(foot) ?? foot.Y) + high };
            Alone(hunt, (FakeHunt.Ada, at));
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Holds = true };
            var began = hunt.Signs.Count;
            bool Is(HuntSign s, DragonPhase phase) => s.What == DragonDoes.Spit && s.Phase == phase;
            hunt.Until(h => h.Signs.Skip(began).Any(s => Is(s.Sign, DragonPhase.Sign) && h.Mind.InTheStorm > 0), 15);
            var sign = hunt.Signs.Last(s => Is(s.Sign, DragonPhase.Sign));
            output.WriteLine($"{M(hunt.Mind.InTheStorm)} s: {sign.Sign}");
            if (far < hunt.Mind.Course.From) Assert.InRange(hunt.Mind.InTheStorm, StormCourse.Pushes[0] + HuntNumbers.EyeFor - 0.05, StormCourse.Pushes[0] + HuntNumbers.EyeFor + 0.1);
            // The same sign as anywhere else, as long before it bursts, and it comes out of what burns.
            Assert.True(sign.Sign.Seconds >= HuntNumbers.TossFalls - 0.01 && sign.Sign.Way.Length() >= HuntNumbers.TossLeast, $"{sign}");
            var there = high > HuntNumbers.PoolHigh ? at : at with { Y = at.Y - high };
            Assert.True((sign.Sign.At - there).Length() < 0.05, $"{sign.Sign.At}, and they hang at {at}");
            hunt.For(0.5);
            hunt.Harmed.Clear();
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { At = at + (climbs - falls) * Vector3.UnitY, Holds = falls == 0 };
            hunt.Until(h => h.Signs.Any(s => Is(s.Sign, DragonPhase.Now) && s.At > sign.At), 3);
            // High up it bursts in the air, and nothing of it burns on the ground.
            Assert.Equal(high <= HuntNumbers.PoolHigh, hunt.Signs.Last(s => Is(s.Sign, DragonPhase.Now)).Sign.Seconds > 0);
            var hit = hunt.Harmed.Any(h => h.Harm.Blow == HuntBlow.Rains);
            // Near the ground it is a fire on the ground: from there one has to run.
            if (falls == 0 || high > HuntNumbers.PoolHigh) Assert.Equal((falls, climbs) == (0, 0), hit);
        }
    }

    /// <summary>Whoever only climbs over something in less than two seconds gets none, nor does whoever hangs higher than it blows.</summary>
    [Fact]
    public void WhoHangsNoLongerThanTwoSecondsGetsNone()
    {
        var (hunt, under) = Storm(1);
        var foot = Open(hunt, under, 10);
        Alone(hunt, (FakeHunt.Ada, foot + 5 * Vector3.UnitY), (FakeHunt.Bo, foot + 40 * Vector3.UnitY));
        hunt.Hunters[FakeHunt.Bo] = hunt.Hunters[FakeHunt.Bo] with { Holds = true };
        var began = hunt.Signs.Count;
        hunt.Until(h =>
        {
            h.Hunters[FakeHunt.Ada] = h.Hunters[FakeHunt.Ada] with { Holds = h.Mind.InTheStorm % (HuntNumbers.EyeFor + 0.3) < HuntNumbers.EyeFor - 0.1 };
            return h.Mind.InTheStorm >= StormCourse.Over - 0.1;
        }, 25);
        // One she spat on her way there may still fall.
        Assert.DoesNotContain(hunt.Signs.Skip(began), s => s.Sign is { What: DragonDoes.Spit, Phase: DragonPhase.Sign });
    }

    /// <summary>It drives nobody over an edge: right before one it lets go of whoever stands there, and as under her something falls there soon. A few metres before it, and on a slope one can stand on, it blows as anywhere.</summary>
    [Fact]
    public void ItBlowsNobodyOffACliff()
    {
        const float Edge = 16;
        var (tried, gobs) = (0, 0);
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2, earth: new(static (x, _) => x > Edge ? -20 : 0.15f * Math.Min(x, 0)));
            hunt.Until(h => h.Signs.Any(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Sign }) || h.Mind.InTheAir >= HuntUp.Soars, 90);
            if (hunt.Signs.LastOrDefault(s => s.Sign.What == DragonDoes.Storm).Sign is not { What: DragonDoes.Storm } sign || Edge - sign.At.X is < 12 or > 26) continue;
            var under = sign.At;
            // Where she hasn't dug before.
            Vector3? Place(float x) => Enumerable.Range(0, 12).Select(i => new Vector3(x, 0.15f * Math.Min(x, 0), under.Z + (i % 2 == 0 ? i : -i))).Where(p => hunt.Floor!.Dug(p) < 0.1f).Select(static p => (Vector3?)p).FirstOrDefault();
            if (Place(Edge - 8) is not { } stands || Place(under.X - 10) is not { } slope) continue;
            tried++;
            Alone(hunt, (FakeHunt.Ada, stands), (FakeHunt.Bo, slope));
            hunt.Until(h => h.Mind.InTheStorm > StormCourse.Pushes[0] + 0.1, 10);
            Assert.Equal((1f, 1f), (hunt.Blown[FakeHunt.Ada].Share.To, hunt.Blown[FakeHunt.Bo].Share.To));
            hunt.Until(h =>
            {
                h.Goes(FakeHunt.Ada, default);
                Assert.True(h.Hunters[FakeHunt.Ada].At.X < Edge - 0.5, $"seed {seed}: at {M(h.Mind.InTheStorm)} s of the storm it has blown them over the edge, {h.Hunters[FakeHunt.Ada].At}");
                return h.Mind.InTheStorm > StormCourse.Still;
            }, 20);
            Assert.True(hunt.Hunters[FakeHunt.Ada].At.X > Edge - 7, $"seed {seed}: {hunt.Hunters[FakeHunt.Ada].At}");
            if (DragonPrey.Flat(hunt.Hunters[FakeHunt.Ada].At - under) < StormCourse.Ring - 1)
            {
                Assert.Contains(hunt.Signs, s => s.Sign is { What: DragonDoes.Spit, Phase: DragonPhase.Sign } && s.At > hunt.Clock - StormCourse.Still && DragonPrey.Flat(s.Sign.At - hunt.Hunters[FakeHunt.Ada].At) < 3);
                gobs++;
            }
        }
        Assert.True(tried >= 3 && gobs >= 2, $"{tried} {gobs}");
    }

    /// <summary>The whole server stood still in the middle of it. On everybody's screen the ring went on and is over when the second for that has come: from then on nothing burns there that nobody sees.</summary>
    [Fact]
    public void AfterAPauseOfTheServerNothingBurnsThatIsOver()
    {
        var (hunt, under) = Storm(2, farthest: 24);
        Alone(hunt, (FakeHunt.Bo, Open(hunt, under, 25)));
        hunt.Until(h => h.Harmed.Any(x => x.Harm.Blow == HuntBlow.Storm), 20);
        hunt.Hangs(StormCourse.Over - hunt.Mind.InTheStorm + 0.2);
        hunt.Harmed.Clear();
        hunt.Until(h => h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs), 25);
        Assert.DoesNotContain(hunt.Harmed, h => h.Harm.Blow == HuntBlow.Storm);
        hunt.For(0.5);
        Assert.Empty(hunt.Blown);
    }

    /// <summary>Right under her it hardly blows: whoever stays there has two seconds, and then something falls there. Whoever stands outside of it all gets gobs as long as it lasts.</summary>
    [Fact]
    public void WhoStaysInTheEyeOrOutsideGetsGobs()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, under) = Storm(seed);
            var out_ = Open(hunt, under, 52);
            Alone(hunt, (FakeHunt.Ada, under + 1.5f * Vector3.UnitX), (FakeHunt.Bo, out_), (FakeHunt.Cy, Open(hunt, under, 12)));
            var began = hunt.Signs.Count;
            hunt.Until(h => h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs), 25);
            var now = hunt.Signs.Last(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Now }).At;
            var gobs = hunt.Signs.Skip(began).Where(s => s.Sign is { What: DragonDoes.Spit, Phase: DragonPhase.Sign }).ToList();
            var told = $"seed {seed}: " + string.Join("; ", gobs.Select(g => $"{M(g.At - now)} at {M(DragonPrey.Flat(g.Sign.At - under))} from {M(DragonPrey.Flat(g.Sign.At - g.Sign.Way - under))}"));
            output.WriteLine(told);
            var eye = gobs.Where(g => DragonPrey.Flat(g.Sign.At - under) < 3).ToList();
            Assert.InRange(eye.Count, 2, 4);
            Assert.InRange(eye[0].At - now, StormCourse.Pushes[0] + HuntNumbers.EyeFor - 0.05, StormCourse.Pushes[0] + HuntNumbers.EyeFor + 0.1);
            Assert.InRange(gobs.Count(g => DragonPrey.Flat(g.Sign.At - out_) < 3), 3, 5);
            Assert.Equal(gobs.Count, eye.Count + gobs.Count(g => DragonPrey.Flat(g.Sign.At - out_) < 3));
            // Each comes out of what burns there, and one has the time to see it.
            Assert.All(gobs, g =>
            {
                Assert.True(DragonPrey.Flat(g.Sign.At - g.Sign.Way - under) >= StormCourse.Ring - 0.5 && DragonPrey.Flat(g.Sign.At - g.Sign.Way - under) <= hunt.Mind.Course.From + 0.5 && g.Sign.Way.Length() >= HuntNumbers.TossLeast, told);
                Assert.True(g.Sign.Seconds >= HuntNumbers.TossFalls - 0.01, told);
            });
        }
    }

    /// <summary>Whoever sits on a mount goes with it: it is the mount that is pushed, by how fast that is. Off it they have their own.</summary>
    [Fact]
    public void AMountIsPushedAndNotItsRider()
    {
        EntityId horse = new(2048);
        var (hunt, under) = Storm(1);
        var at = Open(hunt, under, 10);
        Alone(hunt, (FakeHunt.Ada, at + 1.3f * Vector3.UnitY), (FakeHunt.Bo, Open(hunt, under, 12)));
        // In boots that make them faster.
        StormPace fast = new(5, 8.8f);
        hunt.Paces = who => who == FakeHunt.Bo ? fast : StormPace.Player;
        hunt.Stable[horse] = new(horse, at) { Owner = FakeHunt.Ada, Rider = FakeHunt.Ada, Pace = new(9, 13) };
        hunt.Until(h => h.Mind.InTheStorm > 1, 10);
        Assert.Equal([FakeHunt.Bo, horse], hunt.Blown.Keys.OrderBy(k => k.Value));
        Assert.Equal((new StormPace(9, 13), fast), (hunt.Blown[horse].Pace, hunt.Blown[FakeHunt.Bo].Pace));
        hunt.Stable[horse] = hunt.Stable[horse] with { Rider = EntityId.None };
        hunt.For(0.1);
        Assert.Equal([FakeHunt.Ada, FakeHunt.Bo, horse], hunt.Blown.Keys.OrderBy(k => k.Value));
        hunt.Stable[horse] = hunt.Stable[horse] with { Rider = FakeHunt.Ada };
        hunt.For(0.1);
        Assert.DoesNotContain(FakeHunt.Ada, hunt.Blown.Keys);
    }

    /// <summary>Their own dragon is carried aside a little while they steer her, never they themselves, and neither of them as she comes down to a place or stands there. Off her they have the wind of anybody.</summary>
    [Fact]
    public void TheirOwnDragonIsCarriedAsideAndNotHerRider()
    {
        EntityId dragon = new(4096);
        var (hunt, under) = Storm(1);
        Alone(hunt, (FakeHunt.Ada, Open(hunt, under, 14) + 5 * Vector3.UnitY), (FakeHunt.Bo, Open(hunt, under, 12)));
        // However fast she flies, and whatever they are on foot: it is one push for all of them.
        hunt.Paces = static _ => new(7, 11);
        void Rides(bool up, bool drifts) => hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Dragon = dragon, Flies = up, Drifts = drifts };
        Rides(true, true);
        hunt.Until(h => h.Mind.InTheStorm > 1, 10);
        Assert.Equal([FakeHunt.Bo, dragon], hunt.Blown.Keys.OrderBy(k => k.Value));
        Assert.Equal((StormPace.Player, HuntFlyers.WindOnThem, 1f), (hunt.Blown[dragon].Pace, hunt.Blown[dragon].Share.To, hunt.Blown[FakeHunt.Bo].Share.To));

        // Down to a place, and on the ground: it goes over into nothing.
        foreach (var up in (bool[])[true, false])
        {
            Rides(up, false);
            hunt.For(0.1);
            Assert.Equal([FakeHunt.Bo, dragon], hunt.Blown.Keys.OrderBy(k => k.Value));
            Assert.Equal(0, hunt.Blown[dragon].Share.To);
        }

        // Off her, and on again.
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Dragon = EntityId.None, At = Open(hunt, under, 14) };
        hunt.For(0.1);
        Assert.Equal([FakeHunt.Ada, FakeHunt.Bo], hunt.Blown.Keys.OrderBy(k => k.Value));
        Assert.Equal(new StormPace(7, 11), hunt.Blown[FakeHunt.Ada].Pace);
        Rides(true, true);
        hunt.For(0.1);
        Assert.Equal([FakeHunt.Bo, dragon], hunt.Blown.Keys.OrderBy(k => k.Value));
        // Her last front is still on its way as she leaves.
        hunt.Until(h => h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs), 20).For(StormCourse.Still - StormCourse.Over + 0.5);
        Assert.Empty(hunt.Blown);
        Assert.All(hunt.Blows.GroupBy(b => b.At), step => Assert.False(step.Any(b => b.Who == FakeHunt.Ada && b.Blown is not null) && step.Any(b => b.Who == dragon && b.Blown is not null)));
    }

    /// <summary>There is no safe spot against her. The wind hardly moves a dragon of their own, and her rider sits high over what burns on the ground: so the ring's fire comes to them, in the air and where she stands. Whoever is there
    /// on foot has enough of the wind.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void WhoeverSitsOnTheirOwnDragonIsNotSafeInIt(bool up)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, under) = Storm(seed);
            Alone(hunt, (FakeHunt.Ada, Open(hunt, under, 10) + (up ? 12 : 4.3f) * Vector3.UnitY), (FakeHunt.Bo, Open(hunt, under, 14)));
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Dragon = new(4096), Flies = up, Drifts = up };
            var began = hunt.Signs.Count;
            hunt.Until(h => h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs), 25).For(HuntNumbers.TossFalls + 0.5);
            var hits = hunt.Harmed.Where(h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers).ToList();
            var gobs = hunt.Signs.Skip(began).Where(s => s.Sign is { What: DragonDoes.Spit, Phase: DragonPhase.Sign }).ToList();
            output.WriteLine($"seed {seed}, {(up ? "in the air" : "on the ground")}: {gobs.Count} gobs, {hits.Count} hits: {string.Join(", ", hits.Select(h => $"{h.Harm.Blow} {h.Harm.Share:0.00}"))}");
            Assert.InRange(hits.Count(h => h.Harm.Blow == HuntBlow.Rains), 2, 8);
            Assert.All(hits, h => Assert.True(h.Harm.Throws <= HuntThrow.Shoves));
            // Each has its sign, long enough to get out of it.
            Assert.All(gobs, g => Assert.True(g.Sign.Seconds >= HuntNumbers.TossFalls - 0.01));
        }
    }

    /// <summary>Where the ring burns the ground it burns whoever's dragon stands there, as it would burn them on foot. Over it they fly.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void TheRingBurnsARiderWhoseDragonStandsInIt(bool up)
    {
        var (hunt, under) = Storm(2, farthest: 24);
        var at = Open(hunt, under, hunt.Mind.Course.From - 1);
        Alone(hunt, (FakeHunt.Ada, at + (up ? 9 : 4.3f) * Vector3.UnitY), (FakeHunt.Bo, at));
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Dragon = new(4096), Flies = up, Drifts = up };
        hunt.Until(h => h.Harmed.Any(x => x.Harm is { Blow: HuntBlow.Storm } harm && harm.Who == FakeHunt.Bo), 20).For(2);
        Assert.Equal(!up, hunt.Harmed.Any(h => h.Harm is { Blow: HuntBlow.Storm } harm && harm.Who == FakeHunt.Ada));
    }

    /// <summary>What that comes to, at every speed she has: enough to be carried a few metres in a gust, and never so much that they couldn't fly against it.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(24)]
    [InlineData(56)]
    public void SheIsCarriedAsideAndNotAway(float against)
    {
        var (most, carried) = (0f, 0f);
        for (var t = 0.0; t < StormCourse.Over; t += Step)
        {
            var push = StormPush.On(s_course, t, new(14, 0, 0), new(-against, 0, 0), StormPace.Player, HuntFlyers.WindOnThem, out _).X;
            (most, carried) = (Math.Max(most, push), carried + push * (float)Step);
        }
        output.WriteLine($"{against} m/s against it: {most:0.0} m/s at most, {carried:0.0} m in the whole storm");
        Assert.InRange(most, 1, 3);
        Assert.True(carried > 2);
    }

    /// <summary>Somebody on a horse in a storm whose middle is there; it looks along +z.</summary>
    private sealed class Ridden
    {
        private static readonly EntityId s_body = new(2048), s_rider = new(16);
        private readonly SaddleCoordinator _saddle;
        private ulong _step;

        internal readonly FakeWorld World = new() { SeatBody = s_body, CanDrive = true, KnowsFeet = true };
        /// <summary>The second of the storm.</summary>
        internal double T;
        internal WorldPosition At => World.Places[s_body];
        /// <summary>What it is told to go, and what its rider's body is told of that.</summary>
        internal double Pace => World.Driven.Count > 0 ? World.Driven[^1].Speed : 0;

        internal Ridden(Vector3 middle)
        {
            CharacterKey owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
            var reins = Mounts.Default.Reins;
            StormPace pace = new((float)reins.Canter, (float)reins.Gallop);
            World.Characters[s_rider] = owner;
            World.Places[s_body] = new(0, 0, 0);
            World.SetHealth(s_body, 500, 500);
            _saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!);
            _saddle.Offer(new HorseBody(s_body, owner, default, Mounts.Default.Coats[0].Key));
            World.Press(s_rider, s_body);
            World.SeatAll();
            World.Gale = (at, own) => StormPush.On(s_course, T, new((float)at.X - middle.X, 0, (float)at.Z - middle.Z), own, pace, 1, out _);
        }

        internal void Goes(bool ahead, bool gallops)
        {
            _step++;
            World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Look, _step, _step,
                new Vector2(0, ahead ? 1 : 0), Vector3.UnitZ, gallops ? PlayerInputButtons.Sprint : 0, 0, 0);
            World.Obey(s_body, Step);
            _saddle.Tick(new SaddleTick(_step, Step));
            World.StepMoves();
            World.SeatAll();
            T += Step;
        }
    }

    /// <summary>A lab on a real server: a horse that ran against the wind was taken for one that runs against a wall, lost all of its pace, and no gallop got it in. It keeps the pace its rider asks for,
    /// wins ground with a gallop even in a gust, and with a canter it holds out in the ring as long as somebody who runs.</summary>
    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 11)]
    public void NoHorseTakesTheWindForAWall(bool gallops, float from)
    {
        // She hangs so far ahead of it.
        Ridden horse = new(from * Vector3.UnitZ) { T = StormCourse.Pushes[0] - 1 };
        var (way, asked) = (new List<(double T, double Far, double Pace)>(), gallops ? Mounts.Default.Reins.Gallop : Mounts.Default.Reins.Canter);
        while (horse.T < 12.5 && (way.Count == 0 || way[^1].Far > 3))
        {
            var t = horse.T;
            horse.Goes(t > StormCourse.Pushes[0] - 0.5, gallops);
            way.Add((t, from - horse.At.Z, horse.Pace));
        }
        var fast = way.SkipWhile(w => w.Pace < asked * 0.97).ToArray();
        output.WriteLine($"{asked} m/s asked: there after {M(fast[0].T - StormCourse.Pushes[0] + 0.5)} s at {M(fast[0].Far)} m; farthest out {M(way.Max(w => w.Far))} m, at the end {M(way[^1].Far)} m after {M(way[^1].T)} s");
        Assert.InRange(fast[0].T, 0, StormCourse.Pushes[0] + 4);
        Assert.All(fast, w => Assert.InRange(w.Pace, asked * 0.95, asked * 1.01));
        Assert.True(way.Max(w => w.Far) < StormCourse.Ring, "it is driven through the ring");
        // At its full speed it gets nearer in every single second.
        if (gallops) Assert.All(fast.Zip(fast.Skip(60)), two => Assert.True(two.Second.Far < two.First.Far - 0.8, $"at {M(two.First.T)} s it is {M(two.First.Far)} m out, a second later {M(two.Second.Far)} m"));
        if (gallops) Assert.InRange(way[^1].Far, 0, from - 6);
    }

    /// <summary>But what it really runs into in the wind takes its pace from it as anywhere else: against the wind, before it and across it, in a gust and between two.</summary>
    [Theory]
    [InlineData("against it", 0, 40, 20)]
    [InlineData("before it", 0, -4, 18)]
    [InlineData("across it", -12, 14, 14)]
    [InlineData("across it", 9, 18, 14)]
    public void AndAWallInTheWindIsAWall(string how, float x, float z, float wall)
    {
        for (var from = 2.5; from < 6; from += 0.25)
        {
            Ridden horse = new(new(x, 0, z)) { T = from };
            var (touched, blows, told) = (false, false, $"{how}, off at {M(from)} s");
            horse.World.Keeps = to => (touched |= to.Z > wall) ? to with { Z = Math.Min(to.Z, wall) } : to;
            while (!touched)
            {
                horse.Goes(true, true);
                Assert.True(horse.T < 11, $"{told}: it never gets there, {horse.At}, {M(horse.Pace)} m/s");
            }
            var (at, fast) = (horse.T, horse.Pace);
            blows = horse.World.Gale!(horse.At, default) != default;
            Assert.True(blows && fast > Mounts.Default.Reins.Gallop * 0.9, $"{told}: {blows}, {M(fast)} m/s");
            while (horse.Pace > Reins.StuckSpeed + 0.5)
            {
                horse.Goes(true, true);
                Assert.True(horse.T < at + 1.6, $"{told}: {M(horse.T - at)} s after it ran into it at {M(fast)} m/s it goes on with {M(horse.Pace)} m/s in the same place");
            }
            output.WriteLine($"{told}: into it at {M(at)} s with {M(fast)} m/s, stopped after {M(horse.T - at)} s");
        }
    }

    /// <summary>Struck down in the middle of it she can't blow any more: the wind drops in a moment, the ring is over, and everybody is told.</summary>
    [Fact]
    public void StruckDownTheWindDrops()
    {
        var (hunt, under) = Storm(1);
        Alone(hunt, (FakeHunt.Ada, Open(hunt, under, 10)));
        hunt.Until(h => h.Mind.InTheStorm > 5, 10);
        var before = hunt.Health;
        for (var i = 0; i < 20 && before - hunt.Health < HuntNumbers.ShotHanging * hunt.Mind.AsMuch; i++) hunt.Hit(FakeHunt.Ada, 0.0101);
        hunt.Until(h => h.Mind.InTheAir == HuntUp.Falls, 3);
        Assert.Contains(hunt.Signs, s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Over });
        hunt.For(0.05);
        Assert.InRange(hunt.Blown[FakeHunt.Ada].Wind.Ends - hunt.Mind.InTheStorm, 0, StormShare.Ahead);
        hunt.For(StormShare.Ahead + StormWind.Drops + 0.1);
        Assert.Empty(hunt.Blown);
        // And a hunt that ends at once leaves nothing either.
        (hunt, under) = Storm(2);
        Alone(hunt, (FakeHunt.Ada, Open(hunt, under, 10)));
        hunt.Until(h => h.Mind.InTheStorm > 5, 10);
        Assert.NotEmpty(hunt.Blown);
        hunt.Mind.Stop();
        Assert.Empty(hunt.Blown);
    }
}
