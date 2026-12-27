// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a wild horse shows and where its body goes meanwhile: the two have to fit, and nothing may be cut off or jump.</summary>
public sealed class WildActsTests
{
    private static Reins Reins => Mounts.Default.Reins;

    private static WildMind Horse(int place = 0) => new(new WildHorseDeal(place, 0, WildDice.Mix(77, (ulong)place), HorseGifts.Average, "bay"));

    // -------------------------------------------------------------------------------------------------- hooves on the ground

    /// <summary>The points under the four hooves in a clip, as the clip's file has them (art/anim/hoof_ways.py): to the right, up and ahead of the horse's middle.</summary>
    private static readonly Dictionary<string, double[][][]> s_hooves = Read();
    private const double Fps = 60;

    private static Dictionary<string, double[][][]> Read()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "hooves.json")));
        return file.RootElement.GetProperty("clips").EnumerateObject().ToDictionary(c => c.Name, c => c.Value.EnumerateObject().Select(h =>
            h.Value.EnumerateArray().Select(p => p.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray()).ToArray());
    }

    /// <summary>Lets a horse do something, and says how far the hooves that are down slide on the ground, in metres: the most of any hoof in any one of its steps.</summary>
    /// <param name="clip">What the graph shows of a state, and for the number "turn".</param>
    private static double Slides(WildMind horse, double seconds, double dt, uint state, Func<double, string> clip)
    {
        var walk = new WildWalk(Mounts.Default);
        var (at, yaw, t) = (new Flat(0, 0), 0.0, 0.0);
        List<(double X, double Y, double Z)>[] ways = [[], [], [], []];
        while (t < seconds - 1e-9)
        {
            var step = walk.Next(dt, at, yaw, horse, _ => Probe.Yes);
            (at, yaw) = (at.Along(step.Way, step.Speed * dt), step.Yaw);
            if (step.Shows != state)
            {
                Assert.Equal(0, t);
                continue;
            }
            t += dt;
            var hooves = s_hooves[clip(step.Bend)];
            var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
            for (var i = 0; i < 4; i++)
            {
                var p = hooves[i][(int)Math.Round(t * Fps) % (hooves[i].Length - 1)];
                ways[i].Add((at.X + p[0] * cos + p[2] * sin, p[1], at.Z - p[0] * sin + p[2] * cos));
            }
        }
        var most = 0.0;
        foreach (var way in ways)
            for (var i = 0; i < way.Count; i++)
            {
                if (way[i].Y > 0.006) continue;
                var end = i;
                while (end + 1 < way.Count && way[end + 1].Y <= 0.006) end++;
                // The frame it comes down in is still on its way.
                var from = i + (int)Math.Ceiling(0.034 / dt);
                for (var k = from; k <= end; k++) most = Math.Max(most, Math.Sqrt(Math.Pow(way[k].X - way[from].X, 2) + Math.Pow(way[k].Z - way[from].Z, 2)));
                i = end;
            }
        return most;
    }

    [Theory, InlineData(60), InlineData(30)]
    public void AHoofThatIsDownStaysWhereItIsAsTheBodyIsThrownRound(int steps)
    {
        foreach (var side in (int[])[-1, 1])
        {
            var horse = Horse();
            horse.Do(WildMood.Running, 9, new Flat(0, 0).Along(side * TheWild.Acts.Ways.Turns, 60), WildPace.Gallop);
            horse.Shies = true;
            var slid = Slides(horse, TheWild.Acts.Ways.Shies, 1.0 / steps, HorseActs.Startle.Id, bend =>
            {
                Assert.Equal(side, bend, 6);
                return side < 0 ? "startle_left" : "startle_right";
            });
            Assert.InRange(slid, 0.0001, 0.045);
        }
    }

    [Theory, InlineData(60), InlineData(30)]
    public void AHoofThatIsDownStaysWhereItIsInAStepAsideAndWithTheNoseInTheGrass(int steps)
    {
        foreach (var act in (WildAct[])[HorseActs.UneasyLeft, HorseActs.UneasyRight])
        {
            var horse = Horse();
            horse.Do(WildMood.Watching, 0, act: act);
            Assert.InRange(Slides(horse, act.Seconds, 1.0 / steps, act.Id, _ => act.Name), 0.0001, 0.03);
        }
        // Not in its first steps: there the body only comes to its pace, while the clip comes up out of the one before.
        var grazes = Horse();
        grazes.Do(WildMood.Wandering, 0, new Flat(0, 60), WildPace.Browse);
        var walk = new WildWalk(Mounts.Default);
        var at = new Flat(0, 0);
        for (var i = 0; i < 3 * steps; i++) at = at.Along(0, walk.Next(1.0 / steps, at, 0, grazes, _ => Probe.Yes).Speed / steps);
        for (var i = 0; i < 5 * steps; i++)
        {
            var step = walk.Next(1.0 / steps, at, 0, grazes, _ => Probe.Yes);
            Assert.Equal((TheWild.Browses, HorseActs.WalkLow.Id), (step.Speed, step.Shows));
            at = at.Along(step.Way, step.Speed / steps);
        }
    }

    /// <summary>However far it is thrown round, it leaves in the direction it runs in, and as fast as the canter after it begins.</summary>
    [Fact]
    public void ItLeavesTheWayItRunsWithoutAJerk()
    {
        for (var way = -180; way <= 180; way += 15)
        {
            var horse = Horse();
            horse.Do(WildMood.Running, 9, new Flat(0, 0).Along(way, 70), WildPace.Gallop);
            horse.Shies = true;
            var walk = new WildWalk(Mounts.Default);
            var (at, yaw, speed, dt) = (new Flat(0, 0), 0.0, 0.0, 1 / 30.0);
            for (var t = 0.0; t < 4; t += dt)
            {
                var shied = walk.Shying;
                var step = walk.Next(dt, at, yaw, horse, _ => Probe.Yes);
                if (t > 0 && !shied) Assert.InRange(step.Speed - speed, -0.01, Reins.Push * 1.05 * dt);
                if (shied && !walk.Shying) Assert.InRange(step.Speed, TheWild.Acts.Ways.Leaves - 0.35, TheWild.Acts.Ways.Leaves + 0.01);
                (at, yaw, speed) = (at.Along(step.Way, step.Speed * dt), step.Yaw, step.Speed);
                if (!walk.Shying && t > 0) Assert.Contains(step.Shows, (uint[])[HorseClips.IdOf(Legs.Canter), HorseClips.IdOf(Legs.Gallop), HorseClips.IdOf(Legs.CanterOff), HorseClips.IdOf(Legs.GallopOff), HorseActs.Startle.Id]);
            }
            Assert.InRange(Math.Abs(Handling.Off(way, yaw)), 0, 12);
            Assert.InRange(at.To(default), 20, 40);
        }
    }

    // ------------------------------------------------------------------------------------------------------ a herd in its day

    private sealed class One(WildMind mind, Flat at, double yaw)
    {
        internal WildMind Mind { get; } = mind;
        internal WildWalk Walk { get; } = new(Mounts.Default);
        internal Flat At = at;
        internal double Yaw = yaw, Turned, Speed;
        internal WildStep Step;
        /// <summary>Each state it showed, from when and for how long.</summary>
        internal readonly List<(uint State, double From, double Lasts)> Showed = [];
    }

    private static readonly Dictionary<uint, WildAct> s_acts = HorseActs.All.ToDictionary(a => a.Id);
    private static readonly Flat Home = new(500, 500);
    private static string Name(uint state) => s_acts.TryGetValue(state, out var act) ? act.Name : state == 0 ? "nothing" : Enum.GetValues<Legs>().First(l => HorseClips.IdOf(l) == state).ToString();

    /// <summary>A herd on a flat meadow, step by step. No horse turns or gets faster by a jerk, whatever happens.</summary>
    private static List<One> Lives(double seconds, Func<double, IReadOnlyList<Passer>> who, bool fine = true, ulong seed = 77, Action<double, List<One>>? each = null)
    {
        const double dt = 1 / 30.0;
        var herd = new HerdMind(Home, seed);
        List<One> all = [];
        foreach (var place in HerdMind.Places(Home, seed, 5)) all.Add(new One(herd.Join(new WildHorseDeal(all.Count, 0, WildDice.Mix(seed, (ulong)all.Count), HorseGifts.Average, "bay")), place, 60 * all.Count));
        var thinks = 0.0;
        for (var t = 0.0; t < seconds; t += dt)
        {
            if ((thinks += dt) >= WildNumbers.ThinksEvery)
            {
                herd.Think(thinks, who(t), mind => all.Find(o => o.Mind == mind)!.At);
                thinks = 0;
            }
            foreach (var one in all)
            {
                var shies = one.Walk.Shying;
                var step = one.Walk.Next(dt, one.At, one.Yaw, one.Mind, _ => Probe.Yes, fine);
                var turned = Handling.Off(step.Yaw, one.Yaw) / dt;
                if (!shies && !one.Walk.Shying)
                {
                    // Out of being thrown round it goes on straight.
                    if (one.Step.Shows != HorseActs.Startle.Id && one.Step.Shows != HorseActs.StartleLow.Id) Assert.True(Math.Abs(turned - one.Turned) < 45, $"{t:0.00} s: it turned by {one.Turned:0} and turns by {turned:0} degrees a second, {Name(one.Step.Shows)} and {Name(step.Shows)}");
                    if (fine && Math.Abs(step.Speed - one.Speed) is var jerk && jerk > 0.5) Assert.True(one.Speed == 0 && step.Speed <= Reins.SetOff + 0.01 || step.Speed == 0 && one.Speed <= Reins.SetOff + 0.1, $"from {one.Speed:0.00} to {step.Speed:0.00} m/s");
                }
                if (one.Showed.Count > 0 && one.Showed[^1].State == step.Shows) one.Showed[^1] = one.Showed[^1] with { Lasts = one.Showed[^1].Lasts + dt };
                else one.Showed.Add((step.Shows, t, dt));
                (one.At, one.Yaw, one.Turned, one.Speed, one.Step) = (one.At.Along(step.Way, step.Speed * dt), step.Yaw, turned, step.Speed, step);
            }
            each?.Invoke(t, all);
        }
        return all;
    }

    /// <summary>Metres between the two that are nearest to each other.</summary>
    private static double Nearest(List<One> all) => all.SelectMany((one, i) => all.Skip(i + 1).Select(other => one.At.To(other.At))).Min();

    /// <summary>Everything it begins it does to the end, and its head comes out of the grass before it walks.</summary>
    [Fact]
    public void InAQuietDayNothingIsCutOff()
    {
        HashSet<WildAct> seen = [];
        var nearest = double.MaxValue;
        var all = Lives(1500, _ => [], each: (_, now) => nearest = Math.Min(nearest, Nearest(now)));
        Assert.True(nearest > 1.2, $"two of them came within {nearest:0.0} m");
        foreach (var one in all)
            // The last one is still going on.
            for (var i = 0; i < one.Showed.Count - 1; i++)
            {
                var (state, _, lasts) = one.Showed[i];
                var next = one.Showed[i + 1].State;
                if (!s_acts.TryGetValue(state, out var act)) continue;
                seen.Add(act);
                if (!act.Loops) Assert.InRange(lasts, act.Seconds - 0.05, act.Seconds + 5);
                else if (act == HorseActs.Rest) Assert.InRange(lasts, act.Seconds - 0.05, act.Seconds + WildNumbers.NotInStep + 0.1);
                if (act.Low) Assert.True(next == HorseActs.Rest.Id || s_acts.TryGetValue(next, out var other) && (other.Low || other == HorseActs.Look || other == HorseActs.Shake) || !act.Loops && next == HorseClips.IdOf(Legs.Stand), $"{act.Name}, then {Name(next)}");
            }
        Assert.Equal([.. HorseActs.Grazing, HorseActs.WalkLow, HorseActs.Rest, HorseActs.Look, HorseActs.Shake], HorseActs.All.Where(seen.Contains));
    }

    /// <summary>A horse that turns on the spot again and again has lost its way.</summary>
    [Fact]
    public void WhereverItWalksItDoesntTurnToAndFro()
    {
        for (ulong seed = 1; seed <= 10; seed++)
            foreach (var one in Lives(400, _ => [], seed: seed))
            {
                var turns = one.Showed.Where(s => s.State == HorseClips.IdOf(Legs.TurnLeft) || s.State == HorseClips.IdOf(Legs.TurnRight)).Select(s => s.From).ToArray();
                for (var i = 3; i < turns.Length; i++) Assert.True(turns[i] - turns[i - 3] > 12, $"seed {seed}: four turns from {turns[i - 3]:0.0} to {turns[i]:0.0} s");
            }
    }

    /// <summary>The steps of a horse that turns on the spot are as wide as its turn is fast, or its hooves slide: the graph mixes them by the same number.</summary>
    [Fact]
    public void OnTheSpotItStepsAsFastAsItTurns()
    {
        List<double> off = [];
        for (ulong seed = 1; seed <= 5; seed++)
            Lives(300, _ => [], seed: seed, each: (_, now) => off.AddRange(now
                .Where(o => (o.Step.Shows == HorseClips.IdOf(Legs.TurnLeft) || o.Step.Shows == HorseClips.IdOf(Legs.TurnRight)) && Math.Abs(o.Turned) >= HorseLegs.TurnFrom)
                .Select(o => o.Step.Bend * Reins.TurnRate(0) - o.Turned)));
        Assert.True(off.Count > 500, $"only {off.Count} pictures of a turn");
        Assert.True(off.Average(Math.Abs) < 6, $"its steps are off by {off.Average(Math.Abs):0} degrees a second");
        Assert.True(off.Max(Math.Abs) < 30, $"once its steps were off by {off.Max(Math.Abs):0} degrees a second");
    }

    /// <summary>Somebody jogs up to the herd and stands there: heads come up long before anybody goes, and down again after a while.</summary>
    [Fact]
    public void ItLooksAtWhoComesAndGrazesOnWhenTheyStandStill()
    {
        var from = Home.Along(90, 40);
        const double starts = 23.5, stops = 28;
        var looked = 0;
        foreach (var one in Lives(60, t => [new Passer(1, from.Along(270, 5 * Math.Clamp(t - starts, 0, stops - starts)), t is > starts and < stops ? 5 : 0)]))
        {
            Assert.DoesNotContain(one.Showed, s => s.State == HorseClips.IdOf(Legs.Canter));
            // The farthest of them don't hear anything.
            if (one.Showed.Find(s => s.State == HorseActs.Uneasy.Id) is not { Lasts: > 0 } looks) continue;
            looked++;
            Assert.InRange(looks.From, starts, stops + 1.5);
            Assert.Contains(one.Showed, s => s.From is > stops and < stops + WildNumbers.CalmsMost + 12 && s_acts.TryGetValue(s.State, out var act) && act.Low);
        }
        Assert.InRange(looked, 3, 5);
    }

    /// <summary>Two horses that begin with the same clip at the same moment look like one horse twice.</summary>
    [Fact]
    public void NoTwoOfThemDoTheSameInStep()
    {
        var all = Lives(1500, _ => []);
        var begins = all.SelectMany((one, i) => one.Showed.Where(s => s_acts.TryGetValue(s.State, out var act) && act is { Loops: false }).Select(s => (Horse: i, s.State, s.From))).OrderBy(b => b.From).ToArray();
        for (var i = 1; i < begins.Length; i++)
            for (var k = i - 1; k >= 0 && begins[i].From - begins[k].From < 1.5; k--) Assert.False(begins[i].State == begins[k].State && begins[i].Horse != begins[k].Horse, $"{s_acts[begins[i].State].Name}: {begins[k].From:0.00} and {begins[i].From:0.00} s");
        foreach (var one in all)
        {
            var grazed = one.Showed.Where(s => HorseActs.Grazing.Any(g => g.Id == s.State)).Select(s => s.State).ToArray();
            for (var i = 1; i < grazed.Length; i++) Assert.NotEqual(grazed[i - 1], grazed[i]);
        }
    }

    /// <summary>Somebody runs at a herd that grazes: heads up, and all of it is thrown round and gone, one a moment after the other and none through another.</summary>
    [Fact]
    public void AHerdIsStartledTogether()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var from = Home.Along(seed * 77, 70);
            var nearest = double.MaxValue;
            // Before the herd moves on for the first time. They stop at its edge, or in the midst of it.
            double At(double t) => Math.Max(seed % 2 == 0 ? 4 : 9, 70 - Math.Max(0, t - 40) * 8);
            var all = Lives(62, t => [new Passer(1, from.Along(from.Toward(Home), 70 - At(t)), t > 40 && At(t) > (seed % 2 == 0 ? 4 : 9) ? 8 : 0)], seed: seed, each: (_, now) => nearest = Math.Min(nearest, Nearest(now)));
            List<double> began = [];
            var (saw, ranOn) = (0, 0);
            foreach (var one in all)
            {
                var i = one.Showed.FindIndex(s => s.State == HorseActs.Startle.Id || s.State == HorseActs.StartleLow.Id);
                if (i < 0)
                {
                    // It was on its way off already.
                    Assert.Contains(one.Showed, s => s.State == HorseClips.IdOf(Legs.Canter));
                    ranOn++;
                    continue;
                }
                Assert.Equal(TheWild.Acts.Ways.Shies, one.Showed[i].Lasts, 0.05);
                // Out of the middle of a step aside it goes right into it.
                if (i > 1 && (one.Showed[i - 2].State == HorseActs.UneasyLeft.Id || one.Showed[i - 2].State == HorseActs.UneasyRight.Id) && one.Showed[i - 2].Lasts < TheWild.Acts.Ways.AsideStands)
                    Assert.True(one.Showed[i - 1].Lasts > 0.1, $"seed {seed}: it stood for {one.Showed[i - 1].Lasts:0.00} s between a step aside and its fright");
                Assert.Equal(HorseClips.IdOf(Legs.Canter), one.Showed[i + 1].State);
                Assert.Contains(one.Showed.Skip(i + 1), s => s.State == HorseClips.IdOf(Legs.Gallop) || s.State == HorseClips.IdOf(Legs.GallopOff));
                if (one.Showed[i].State == HorseActs.Startle.Id) saw++;
                began.Add(one.Showed[i].From);
                Assert.InRange(one.At.To(from), 60, 155);
            }
            // Most had lifted their heads before, the others run with them out of the grass.
            Assert.InRange(saw, 1, 5);
            // And they come to a stand together, and look back before they do anything else.
            foreach (var one in all)
            {
                var after = one.Showed.Skip(one.Showed.FindIndex(s => s.State == HorseClips.IdOf(Legs.Canter))).FirstOrDefault(s => s_acts.ContainsKey(s.State));
                Assert.True(after.Lasts == 0 || after.State == HorseActs.Uneasy.Id, $"seed {seed}: after the run {Name(after.State)}");
            }
            foreach (var one in all) Assert.InRange(one.At.To(new Flat(all.Average(o => o.At.X), all.Average(o => o.At.Z))), 0, WildNumbers.HerdWide + 9);
            Assert.InRange(ranOn, 0, 2);
            Assert.InRange(began.Max() - began.Min(), 0.1, WildNumbers.PanicSpreads + 3 * WildNumbers.ThinksEvery);
            Assert.True(began.Distinct().Count() >= 3, "they all go in the same step");
            // Side by side is fine, and there is room between them.
            Assert.True(nearest > 1.1, $"seed {seed}: two of them came within {nearest:0.0} m");
        }
    }

    /// <summary>After it has run it looks back, gets its breath, shakes itself and grazes.</summary>
    [Fact]
    public void AfterTheRunItSettles()
    {
        var from = Home.Along(90, 20);
        List<double> shook = [], breathed = [];
        foreach (var one in Lives(140, t => t is > 5 and < 6.9 ? [new Passer(1, from.Along(270, (t - 5) * 8), 8)] : []))
        {
            var after = one.Showed.Skip(one.Showed.FindIndex(s => s.State == HorseActs.Startle.Id || s.State == HorseActs.StartleLow.Id) + 1).Where(s => s_acts.ContainsKey(s.State)).Select(s => (Act: s_acts[s.State], s.From)).ToArray();
            Assert.Equal([HorseActs.Uneasy, HorseActs.Winded], after.Take(2).Select(a => a.Act));
            breathed.Add(after[1].From);
            if (after[2].Act == HorseActs.Shake) shook.Add(after[2].From);
            // It grazes where it has come to, and goes back to the meadow later.
            Assert.Contains(after.TakeWhile(a => a.From < 5 + WildNumbers.StaysLeast), a => a.Act.Low);
            Assert.InRange(one.At.To(Home), 0, WildNumbers.HerdRoams + WildNumbers.HerdWide + 1);
        }
        // Some of them shake themselves, and no two in the same moment.
        Assert.InRange(shook.Count, 1, 5);
        shook.Sort();
        for (var i = 1; i < shook.Count; i++) Assert.True(shook[i] - shook[i - 1] > 2, $"two shook themselves at {shook[i]:0.0} s");
        Assert.True(breathed.Max() - breathed.Min() > 1);
    }

    /// <summary>Somebody jogs up to a horse from the side, and stops again and again: it keeps its eyes on them, and steps away to the other side.</summary>
    [Fact]
    public void ItStepsAsideFromWhoComesNearer()
    {
        var steps = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var from = Home.Along(90 * seed, 40);
            // Four metres on, and four seconds still.
            double Went(double t) => Math.Min(30, (Math.Floor(t / 5) * 0.8 + Math.Min(0.8, t % 5)) * 5);
            foreach (var one in Lives(60, t => [new Passer(1, from.Along(from.Toward(Home), Went(t)), t % 5 < 0.8 && Went(t) < 30 ? 5 : 0)], seed: seed))
                foreach (var (state, _, lasts) in one.Showed.SkipLast(1))
                    if (state == HorseActs.UneasyLeft.Id || state == HorseActs.UneasyRight.Id)
                    {
                        steps++;
                        // It holds its last picture until its herd thinks again and it begins with something else.
                        Assert.InRange(lasts, HorseActs.UneasyLeft.Seconds - 0.05, HorseActs.UneasyLeft.Seconds + 2 * WildNumbers.ThinksEvery + WildNumbers.NotInStep + 0.1);
                    }
        }
        Assert.InRange(steps, 1, 40);
    }

    /// <summary>Somebody holds an apple out to it as it steps aside, or shakes itself: a hoof is in the air, so it ends that first. A fright doesn't wait.</summary>
    [Fact]
    public void AnAppleCutsNoStepAsideOff()
    {
        foreach (var act in (WildAct[])[HorseActs.UneasyLeft, HorseActs.UneasyRight, HorseActs.Shake])
            foreach (var frightened in (bool[])[false, true])
            {
                var horse = Horse();
                horse.Do(WildMood.Watching, 0, act: act);
                var walk = new WildWalk(Mounts.Default);
                var (at, dt) = (new Flat(0, 0), 1 / 30.0);
                double showed = 0, ate = 0;
                for (var t = 0.0; t < 6; t += dt)
                {
                    if (showed > 0.3 && ate == 0 && horse.Mood == WildMood.Watching)
                    {
                        horse.Eat(new Flat(0, TheWild.ComesTo));
                        // There is no way out for it, so it doesn't even turn.
                        if (frightened) horse.Do(WildMood.Running, 9, new Flat(0, 60), WildPace.Gallop);
                    }
                    var step = walk.Next(dt, at, 0, horse, _ => horse.Mood == WildMood.Running ? Probe.No : Probe.Yes);
                    at = at.Along(step.Way, step.Speed * dt);
                    if (step.Shows == act.Id) showed += dt;
                    if (step.Shows == HorseActs.EatHand.Id) ate += dt;
                }
                if (frightened) Assert.InRange(showed, 0.3, 0.4);
                else
                {
                    Assert.InRange(showed, act.Until - 0.05, act.Until + 0.08);
                    Assert.InRange(ate, 0.5, 6);
                    if (act != HorseActs.Shake) Assert.InRange(Math.Abs(at.X), TheWild.Acts.Ways.StepsAside - 0.01, TheWild.Acts.Ways.StepsAside + 0.01);
                }
            }
    }

    /// <summary>What it has made up its mind to it does: its herd thinks again before it begins, and that is no reason to leave it.</summary>
    [Fact]
    public void AStepAsideThatItChoseItTakes()
    {
        var (chosen, taken) = (0, 0);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var from = Home.Along(90 * seed, 40);
            double Went(double t) => Math.Min(30, (Math.Floor(t / 5) * 0.8 + Math.Min(0.8, t % 5)) * 5);
            Dictionary<One, WildAct?> had = [];
            foreach (var one in Lives(60, t => [new Passer(1, from.Along(from.Toward(Home), Went(t)), t % 5 < 0.8 && Went(t) < 30 ? 5 : 0)], seed: seed, each: (_, now) =>
                     {
                         foreach (var one in now)
                         {
                             if (one.Mind.Act != had.GetValueOrDefault(one) && (one.Mind.Act == HorseActs.UneasyLeft || one.Mind.Act == HorseActs.UneasyRight)) chosen++;
                             had[one] = one.Mind.Act;
                         }
                     }))
                taken += one.Showed.Count(s => s.State == HorseActs.UneasyLeft.Id || s.State == HorseActs.UneasyRight.Id);
        }
        Assert.InRange(chosen, 10, 60);
        // The last of them may just be about to.
        Assert.InRange(taken, chosen - 1, chosen);
    }

    /// <summary>A body that knows only the game's three speeds does nothing that needs any other: it would slide.</summary>
    [Fact]
    public void ACoarseBodyDoesNothingThatGoesByTheHoof()
    {
        var from = Home.Along(90, 30);
        foreach (var one in Lives(90, t => t is > 20 and < 26 ? [new Passer(1, from.Along(270, (t - 20) * 8), 8)] : [], fine: false, each: (_, now) =>
                 {
                     foreach (var one in now) Assert.Contains(one.Step.Speed, (double[])[0, Reins.Walk, Reins.Canter, Reins.Gallop]);
                 }))
        {
            Assert.DoesNotContain(one.Showed, s => s.State == HorseActs.WalkLow.Id || s.State == HorseActs.Startle.Id || s.State == HorseActs.StartleLow.Id || s.State == HorseActs.UneasyLeft.Id || s.State == HorseActs.UneasyRight.Id);
            Assert.True(one.Showed.Exists(s => s.State == HorseClips.IdOf(Legs.Gallop) || s.State == HorseClips.IdOf(Legs.GallopOff)), $"no gallop: {string.Join(" ", one.Showed.Select(s => $"{Name(s.State)} {s.From:0.0}"))}");
        }
    }
}
