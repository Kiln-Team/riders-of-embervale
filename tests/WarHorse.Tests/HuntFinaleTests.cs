// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Reflection;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The last act of the fight: a red sky and meteors out of it, deadly and never without a way out, and nothing of it left when it is over.</summary>
public sealed class HuntFinaleTests
{
    private static readonly EntityId s_horse = new(2048);

    private static readonly EntityId[] s_all = [FakeHunt.Ada, FakeHunt.Bo, FakeHunt.Cy, new(14)];

    /// <summary>She takes to the air for the second time, with so many of them there; nothing but her dive is left to do up there.</summary>
    internal static (FakeHunt Hunt, FakeEarth Earth) Last(ulong seed, int players = 4, double step = 1 / 30.0, FakeEarth? earth = null, params HuntSolid[] stand)
    {
        (var hunt, earth) = HuntAirTests.Up(seed, 2, step, earth, stand);
        foreach (var gone in s_all.Skip(players)) hunt.Hunters.Remove(gone);
        var acts = (Queue<HuntAct>)typeof(HuntMind).GetField("_acts", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(hunt.Mind)!;
        while (acts.Count > 1) acts.Dequeue();
        return (hunt, earth);
    }

    private static List<(double At, HuntSign Sign)> Of(FakeHunt hunt, DragonDoes what, DragonPhase phase) => [.. hunt.Signs.Where(s => s.Sign.What == what && s.Sign.Phase == phase)];
    private static double Struck(FakeHunt hunt) => Of(hunt, DragonDoes.Bomb, DragonPhase.Now)[^1].At;
    internal static FakeHunt UntilStruck(FakeHunt hunt) => hunt.Until(h => Of(h, DragonDoes.Bomb, DragonPhase.Now).Count > 0, 90);

    /// <summary>They run about in the clearing, each on a round of their own.</summary>
    private static void Run(FakeHunt hunt, double step)
    {
        for (var i = 0; i < s_all.Length; i++)
        {
            if (!hunt.Hunters.TryGetValue(s_all[i], out var one)) continue;
            // One runs round and round and stops at times, one to and fro, one goes slowly, one stands.
            var to = i switch { 0 when (int)(hunt.Clock / 5) % 3 == 2 => one.At, 0 => new Vector3(MathF.Sin((float)hunt.Clock * 0.4f) * 14, 0, MathF.Cos((float)hunt.Clock * 0.4f) * 14), 1 => new((int)(hunt.Clock / 3) % 2 * 24 - 12, 0, -6), 2 => new(MathF.Sin((float)hunt.Clock * 0.1f) * 10, 0, 16), _ => one.At };
            var way = (to - one.At) with { Y = 0 };
            hunt.Put(s_all[i], one.At + (way.Length() > FightPace.Runs * (float)step ? way * (FightPace.Runs * (float)step / way.Length()) : way));
        }
    }

    /// <summary>What is called off is called off for good: nothing on its way, a clear sky, and nothing new.</summary>
    private static void IsOver(FakeHunt hunt, string why)
    {
        Assert.False(hunt.Mind.IsRed, why);
        Assert.Equal(DragonPhase.Over, hunt.Said(DragonDoes.RedSky).Last());
        Assert.Equal((float)HuntFinale.SkyOut, Of(hunt, DragonDoes.RedSky, DragonPhase.Over)[^1].Sign.Seconds);
        Assert.Equal(Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Count, Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count + Of(hunt, DragonDoes.Meteor, DragonPhase.Over).Count);
        var said = hunt.Signs.Count(s => s.Sign.What is DragonDoes.Meteor or DragonDoes.RedSky);
        if (!hunt.Mind.Over) hunt.Until(h => h.Mind.Over || h.Clock > Of(h, DragonDoes.RedSky, DragonPhase.Over)[^1].At + 12, 20);
        Assert.Equal(said, hunt.Signs.Count(s => s.Sign.What is DragonDoes.Meteor or DragonDoes.RedSky));
    }

    // ------------------------------------------------------------------------------------------------------------- its course

    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.05)]
    [InlineData(0.12)]
    public void TheSkyTurnsRedAsSheClimbsAndMeteorsComeFromHerBlowOnUntilSheIsBeaten(double step)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = Last(seed, step: step);
            Assert.False(hunt.Mind.IsRed);
            UntilStruck(hunt);
            var struck = hunt.Clock;
            var red = Of(hunt, DragonDoes.RedSky, DragonPhase.Sign);
            // In good time before her blow, and not all of it yet.
            Assert.True(struck - red[0].At >= HuntFinale.SkyIn, $"seed {seed}: red {struck - red[0].At:0.0} s before her blow");
            Assert.Equal(((float)HuntFinale.SkyIn, HuntFinale.SkyAtFirst, HuntFinale.SkyReach), (red[0].Sign.Seconds, red[0].Sign.Hard, red[0].Sign.Reach));
            Assert.Empty(Of(hunt, DragonDoes.Meteor, DragonPhase.Sign));
            while (hunt.Clock < struck + 50)
            {
                Run(hunt, step);
                hunt.Step();
            }
            red = Of(hunt, DragonDoes.RedSky, DragonPhase.Sign);
            // Said again every second, one way all along, and all of it from her blow on.
            Assert.All(red.Zip(red.Skip(1)), two => Assert.InRange(two.Second.At - two.First.At, 0, HuntFinale.SkyAgain + step + 0.001));
            Assert.All(red, r => Assert.Equal((red[0].Sign.Way, red[0].Sign.At, r.At < struck ? HuntFinale.SkyAtFirst : 1), (r.Sign.Way, r.Sign.At, r.Sign.Hard)));
            var comes = Of(hunt, DragonDoes.Meteor, DragonPhase.Sign);
            Assert.InRange(comes[0].At - struck, HuntFinale.First - step - 0.001, HuntFinale.First + 2 * step);
            hunt.Health = 0.26;
            hunt.Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Way!.IsOnHerFeet, 20);
            hunt.Hit(FakeHunt.Ada, 0.5);
            hunt.Step();
            IsOver(hunt, $"seed {seed}: beaten");
            Assert.Equal(HuntStage.Dazed, hunt.Mind.Stage);
        }
    }

    /// <summary>
    /// For two seconds after her blow whoever stands before her crater sees nothing but fire. So until it has cleared nothing strikes, no sign begins that they would miss, and she herself begins nothing: she lies in her crater. What burns on
    /// the ground burns on.
    /// </summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.1)]
    public void WhileTheFireOfHerBlowHidesEverythingNothingElseComes(double step)
    {
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (hunt, _) = Last(seed, step: step);
            UntilStruck(hunt);
            var (struck, signs, harmed) = (hunt.Clock, hunt.Signs.Count, hunt.Harmed.Count);
            hunt.Until(h => h.Mind.Blow != HuntBlow.None || h.Mind.Stage == HuntStage.Loose || h.Signs.Skip(signs).Any(s => s.Sign.What == DragonDoes.Climbs), 20);
            Assert.True(hunt.Clock - struck >= HuntFinale.HersFrom, $"seed {seed}: {hunt.Mind.Blow} {hunt.Clock - struck:0.0} s after her blow");
            hunt.For(2);
            Assert.All(hunt.Signs.Skip(signs).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }), s => Assert.True(s.At - struck >= 2 && s.At + s.Sign.Seconds - struck >= HuntFinale.Clears, $"{s}"));
            Assert.All(hunt.Harmed.Skip(harmed).Where(h => h.At - struck < HuntFinale.HersFrom), h => Assert.True(h.Harm.Lingers, $"seed {seed}: {h.At - struck:0.0} s after her blow {h.Harm}"));
        }
    }

    /// <summary>The first time in the air ends on her feet, and nothing of the last act comes before its time.</summary>
    [Fact]
    public void NothingOfItComesTheFirstTime()
    {
        var (hunt, _) = HuntAirTests.Up(3);
        hunt.Until(HuntStage.Loose, 120).For(20);
        Assert.DoesNotContain(hunt.Signs, s => s.Sign.What is DragonDoes.Meteor or DragonDoes.RedSky);
        Assert.True(Of(hunt, DragonDoes.Rock, DragonPhase.Now).Count > 0);
    }

    /// <summary>However a hunt ends, and whenever: nothing stays in the sky, nothing comes down any more.</summary>
    [Theory]
    [InlineData("stops")]
    [InlineData("her body is gone")]
    [InlineData("everybody is gone")]
    [InlineData("everybody is gone, and she sleeps")]
    [InlineData("beaten in her crater")]
    [InlineData("beaten in a leap")]
    [InlineData("stops as she climbs")]
    public void HoweverItEndsNothingOfItStays(string how)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var (hunt, _) = Last(seed);
            var why = $"seed {seed}: {how}";
            if (how.EndsWith("climbs"))
            {
                hunt.Until(h => h.Mind.IsRed, 60).For(2);
                hunt.Mind.Stop();
                IsOver(hunt, why);
                continue;
            }
            UntilStruck(hunt).For(how == "beaten in her crater" ? 3.5 : 14);
            Assert.True(hunt.Mind.IsRed);
            switch (how)
            {
                case "stops":
                    hunt.Until(h => Of(h, DragonDoes.Meteor, DragonPhase.Sign).Count > Of(h, DragonDoes.Meteor, DragonPhase.Now).Count, 10).Mind.Stop();
                    Assert.NotEmpty(Of(hunt, DragonDoes.Meteor, DragonPhase.Over));
                    break;
                case "her body is gone":
                    hunt.GiveBack();
                    hunt.Step();
                    break;
                case "everybody is gone" or "everybody is gone, and she sleeps":
                    foreach (var one in s_all) hunt.Put(one, new(400, 0, 0));
                    hunt.For(3);
                    // Nobody is there: none comes any more, and she waits for them.
                    var comes = Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Count;
                    if (how.EndsWith("sleeps")) hunt.Asleep = true;
                    hunt.For(10);
                    Assert.Equal(comes, Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Count);
                    hunt.Until(h => !h.Mind.IsRed, 400);
                    break;
                case "beaten in her crater":
                    hunt.Health = 0.26;
                    hunt.Hit(FakeHunt.Ada, 0.5);
                    hunt.Step();
                    break;
                case "beaten in a leap":
                    hunt.Until(h => h.Mind.Way!.Part == HuntPart.Leaps, 120);
                    hunt.Health = 0.26;
                    hunt.Hit(FakeHunt.Ada, 0.5);
                    hunt.Step();
                    break;
            }
            IsOver(hunt, why);
        }
    }

    /// <summary>Where there is no place for her dive, and where she is shot down before it, the last act comes all the same.</summary>
    [Theory]
    [InlineData("nothing may be dug")]
    [InlineData("a base all round")]
    [InlineData("shot down")]
    public void WithoutADiveItComesAllTheSame(string why)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            FakeEarth earth = new();
            if (why == "a base all round") earth.Land = static _ => OwnLand.Theirs;
            var (hunt, _) = why == "shot down" ? HuntAirTests.Up(seed, 2, earth: earth) : Last(seed, earth: earth);
            if (why == "nothing may be dug")
            {
                earth.Destroys = FireDestroys.Nothing;
                // What the game was given in the step before comes in this one.
                hunt.Step();
            }
            if (why == "shot down")
            {
                hunt.Until(h => h.Mind.InTheAir is HuntUp.ComesRound or HuntUp.Burns or HuntUp.Turns, 60);
                while (hunt.Mind.InTheAir != HuntUp.Falls)
                {
                    hunt.Hit(FakeHunt.Ada, 0.01);
                    hunt.Step();
                    hunt.Health = Math.Max(hunt.Health, 0.3);
                }
                // Where she lies she charges herself up, and the sky turns red over her.
                hunt.Until(h => h.Mind.IsRed, 30);
                Assert.True(hunt.Mind.Charged > 0);
            }
            var dug = earth.Dug.Count(d => !d.Paint);
            hunt.Until(HuntStage.Loose, 60);
            hunt.For(15);
            Assert.True(hunt.Mind.IsRed);
            // However soon she is down: the sky is half red before the first one is seen.
            var (red, first) = (Of(hunt, DragonDoes.RedSky, DragonPhase.Sign)[0].At, Of(hunt, DragonDoes.Meteor, DragonPhase.Sign)[0].At);
            Assert.True(first - red >= HuntFinale.SkyIn * HuntFinale.RedBefore - 0.05, $"seed {seed}, {why}: {first - red:0.00} s after the sky began to turn");
            Assert.True(Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count >= 4, $"seed {seed}, {why}: {Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count}");
            if (why != "shot down") Assert.Equal(dug, earth.Dug.Count(d => !d.Paint));
            hunt.Mind.Stop();
            IsOver(hunt, why);
        }
    }

    /// <summary>An admin who asks for her dive sees all that belongs to it, and the fight goes on under a clear sky; her own last act comes later all the same.</summary>
    [Fact]
    public void AnOrderedDiveBringsItForAWhile()
    {
        var hunt = new FakeHunt(seed: 4, clearing: true, land: new FakeEarth());
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose).Put(FakeHunt.Ada, hunt.Beside(8, 14));
        Assert.Equal(HuntDo.TakesOff, hunt.Mind.Order(new(HuntBlow.None, HuntAct.Dive), FakeHunt.Ada));
        UntilStruck(hunt).For(HuntFinale.Clears + HuntFinale.Heavy - 1);
        Assert.True(hunt.Mind.IsRed && Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count > 5);
        hunt.For(2);
        IsOver(hunt, "ordered");
        hunt.Health = HuntNumbers.UpAt[1] - 0.001;
        hunt.Until(h => h.Mind.IsRed, 120);
    }

    // -------------------------------------------------------------------------------------------------------------- the rain

    /// <summary>One to four of them who run about: how often, from where, how long one sees each, and where they strike.</summary>
    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(2, 1 / 30.0)]
    [InlineData(4, 1 / 30.0)]
    [InlineData(4, 0.1)]
    public void TheyComeAtRandomAndAreSeenInGoodTime(int players, double step)
    {
        var (all, near) = (0, 0);
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var (hunt, _) = Last(seed, players, step);
            UntilStruck(hunt);
            var struck = hunt.Clock;
            List<(double At, Vector3 Her)> her = [];
            while (hunt.Clock < struck + 60)
            {
                Run(hunt, step);
                hunt.Step();
                her.Add((hunt.Clock, hunt.Mind.Way!.Feet));
            }
            var slant = Of(hunt, DragonDoes.RedSky, DragonPhase.Sign)[0].Sign.Way;
            var (comes, strikes) = (Of(hunt, DragonDoes.Meteor, DragonPhase.Sign), Of(hunt, DragonDoes.Meteor, DragonPhase.Now));
            foreach (var (at, sign) in comes)
            {
                Assert.InRange(sign.Seconds, HuntFinale.Falls.From - 0.001, HuntFinale.Falls.To + 0.001);
                Assert.True(sign.Seconds >= HuntFinale.SeenAtLeast && -sign.Way.Y >= 120 && sign.Way.Length() <= HuntFinale.Longest + 0.1f, $"{sign}");
                Assert.InRange(MathF.Asin(-sign.Way.Y / sign.Way.Length()) * 180 / MathF.PI, HuntFinale.Steep.From - 0.1f, HuntFinale.Steep.To + 0.1f);
                Assert.True(Vector3.Dot(Vector3.Normalize(sign.Way with { Y = 0 }), slant) >= MathF.Cos((HuntFinale.Aside + 0.5f) * MathF.PI / 180), $"{sign}");
                // It strikes there, and when it was said.
                if (at + sign.Seconds < hunt.Clock - step) Assert.Contains(strikes, s => s.Sign.At == sign.At && Math.Abs(s.At - at - sign.Seconds) <= step + 0.001);
            }
            foreach (var (at, sign) in strikes)
                if (at < struck + HuntFinale.Clears) Assert.Fail($"one {at - struck:0.0} s after her blow");
            var often = players switch { 1 => 1, 2 => 1 + HuntFinale.ForFour / 3, _ => 1 + HuntFinale.ForFour };
            foreach (var (from, until, (least, most)) in ((double, double, (double, double))[])[(HuntFinale.Clears, HuntFinale.Clears + HuntFinale.Heavy, HuntFinale.Heavily), (HuntFinale.Clears + HuntFinale.Heavy + 4, 60, HuntFinale.Later)])
            {
                var some = strikes.Where(s => s.At - struck >= from && s.At - struck <= until).Select(s => s.At).ToList();
                var gaps = some.Zip(some.Skip(1)).Select(p => p.Second - p.First).ToList();
                Assert.True(gaps.Count > 0 && gaps.Min() >= least / often - 2.1 * step, $"seed {seed}: {string.Join(' ', gaps.Select(g => $"{g:0.0}"))}");
                // One in a while has no place that leaves everybody a way out.
                Assert.InRange(gaps.Average(), least / often, most / often * 1.25);
            }
            all += comes.Count;
            near += comes.Count(c => DragonPrey.Flat(c.Sign.At - her.MinBy(h => Math.Abs(h.At - c.At)).Her) <= HuntFinale.Around + 0.5);
        }
        // Those that are for somebody at the edge may lie farther out.
        Assert.True(near >= 0.85 * all, $"{near} of {all}");
    }

    /// <summary>Wherever they are, whatever else comes down: at the moment one first sees it there is a place near them that all of it leaves alone, no farther than they walk in 1.2 s.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void ThereIsAlwaysAWayOut(int players)
    {
        var (all, close) = (0, 0);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (hunt, _) = Last(seed, players);
            UntilStruck(hunt);
            List<(Vector3 At, double Strikes)> open = [];
            for (var (end, heard) = (hunt.Clock + 50, hunt.Signs.Count); hunt.Clock < end; heard = hunt.Signs.Count)
            {
                Run(hunt, 1 / 30.0);
                var before = hunt.Hunters.Values.ToArray();
                hunt.Step();
                open.RemoveAll(o => o.Strikes < hunt.Clock - HuntFinale.WalksFor);
                foreach (var (at, sign) in hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }))
                {
                    open.Add((sign.At, at + sign.Seconds));
                    all++;
                    foreach (var one in before)
                    {
                        if (DragonPrey.Flat(one.At - sign.At) > HuntFinale.Rim) continue;
                        close++;
                        var together = open.Where(o => Math.Abs(o.Strikes - at - sign.Seconds) < HuntFinale.WalksFor - 0.05).ToList();
                        var found = false;
                        for (var x = -HuntFinale.Walks; x <= HuntFinale.Walks && !found; x += 0.5f)
                            for (var z = -HuntFinale.Walks; z <= HuntFinale.Walks && !found; z += 0.5f)
                                found = x * x + z * z <= HuntFinale.Walks * HuntFinale.Walks + 0.01f && together.All(o => DragonPrey.Flat(o.At - one.At - new Vector3(x, 0, z)) > HuntFinale.Rim);
                        Assert.True(found, $"seed {seed}: {together.Count} at once round {one.At}: {string.Join(", ", together)}");
                    }
                }
            }
        }
        // One alone who runs is hardly ever where one comes down: it is meant for where they will be.
        Assert.True(close >= 4 * players, $"{close} of {all}");
    }

    /// <summary>Whoever stands about is dead before long, in the best armor too; and no meteor hits somebody who was just thrown and hasn't stood for a second.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void StandingStillIsNeverSafeAndWhoeverWasThrownIsSpared(int players)
    {
        var (dies, hits) = (new List<double>(), 0);
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (hunt, _) = Last(seed, players);
            UntilStruck(hunt).For(2);
            var struck = Struck(hunt);
            hunt.Harmed.Clear();
            hunt.For(40);
            foreach (var one in hunt.Hunters.Keys)
            {
                var (stands, health, last, dead) = (double.MinValue, 1.0, struck, 99.0);
                foreach (var (when, hit) in hunt.Harmed.Where(h => h.Harm.Who == one))
                {
                    // They get well again as fast as somebody does who has eaten and slept.
                    health = Math.Min(1, health + (when - last) * 0.018) - hit.Share;
                    (last, dead) = (when, health <= 0 ? Math.Min(dead, when - struck) : dead);
                    if (hit.Lingers) continue;
                    if (hit.Blow == HuntBlow.Meteors)
                    {
                        hits++;
                        Assert.True(when >= stands + HuntFinale.Spares - 0.05, $"seed {seed}: {when - stands:0.00} s after they stood");
                    }
                    if (HuntThrows.Up(hit.Throws) is > 0 and var up) stands = when + up;
                }
                dies.Add(dead);
            }
        }
        dies.Sort();
        var told = $"{hits} hits, dead after {string.Join(' ', dies.Select(f => $"{f:0}"))}";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(dies[dies.Count / 2] < 15 && dies[^1] < 35 && hits > 10, told);
    }

    // ---------------------------------------------------------------------------------------------------------- what it does

    /// <summary>The next one that is on its way, with somebody so far from where it strikes, and nothing else that gets them.</summary>
    internal static HuntHit[] Under(ulong seed, float aside, Func<DragonVisitor, DragonVisitor>? how = null, Action<FakeHunt, Vector3>? puts = null)
    {
        var (hunt, _) = Last(seed, 1);
        UntilStruck(hunt).For(2);
        // However angry she is.
        typeof(HuntMind).GetField("_angry", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(hunt.Mind, 3);
        for (var heard = hunt.Signs.Count; ; hunt.Step())
        {
            if (hunt.Signs.Skip(heard).FirstOrDefault(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }) is not { Sign.Seconds: > 0 } one) continue;
            hunt.Put(FakeHunt.Ada, new(60, 0, 60));
            hunt.Until(h => h.Clock > one.At + one.Sign.Seconds - 0.1);
            hunt.Harmed.Clear();
            hunt.Put(FakeHunt.Ada, one.Sign.At + new Vector3(aside, 0, 0));
            if (how is not null) hunt.Hunters[FakeHunt.Ada] = how(hunt.Hunters[FakeHunt.Ada]);
            puts?.Invoke(hunt, one.Sign.At);
            hunt.Until(h => h.Signs.Any(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Now } && s.Sign.At == one.Sign.At));
            return [.. hunt.Harmed.Where(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false }).Select(h => h.Harm)];
        }
    }

    /// <summary>
    /// Whoever stands right in the middle of its place and needs eight tenths of a second to see it still gets out of the inner circle on a run, and out of all of it on a sprint.
    /// </summary>
    [Theory]
    [InlineData(FightPace.Runs, HuntFinale.RimTakes)]
    [InlineData(FightPace.Sprints, 0)]
    public void WhoeverStandsRightUnderItGetsOutOfIt(float fast, double most)
    {
        const double looks = 0.8;
        // By the numbers, for the shortest there may be.
        Assert.True((HuntFinale.SeenAtLeast - looks) * fast > (most > 0 ? HuntFinale.Direct : HuntFinale.Rim));
        Assert.True(HuntFinale.Falls.From >= HuntFinale.SeenAtLeast);
        const double step = 1 / 30.0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (hunt, _) = Last(seed, 1, step);
            UntilStruck(hunt).For(4);
            // Out of the way until one begins.
            hunt.Put(FakeHunt.Ada, new(30, 0, 30));
            var heard = hunt.Signs.Count;
            hunt.Until(h => h.Signs.Skip(heard).Any(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign }));
            var (at, sign) = hunt.Signs.Skip(heard).First(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Sign });
            hunt.Put(FakeHunt.Ada, sign.At);
            var way = Vector3.Normalize((sign.At - hunt.Mind.Way!.Feet) with { Y = 0 });
            while (hunt.Clock < at + sign.Seconds + 0.2)
            {
                if (hunt.Clock >= at + looks) hunt.Put(FakeHunt.Ada, hunt.Hunters[FakeHunt.Ada].At + way * (fast * (float)step));
                hunt.Step();
            }
            Assert.All(hunt.Harmed.Where(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false } && h.Harm.From == sign.At), h => Assert.True(h.Harm.Share <= most, $"seed {seed}: {h.Harm}, seen for {sign.Seconds:0.00} s"));
        }
    }

    [Fact]
    public void ADirectHitTakesNineTenthsAndItsRimHalfOfThatHoweverAngrySheIs()
    {
        var far = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var direct = Under(seed, 1).Single();
            Assert.Equal((0.9, false, false), (direct.Share, direct.Blocks, direct.Burns));
            // Where there is nowhere to fly to they go down where they are.
            Assert.True(direct.Throws is HuntThrow.Far or HuntThrow.Near or HuntThrow.Down, $"{direct}");
            if (direct.Throws == HuntThrow.Far) far++;
            var rim = Under(seed, 4).Single();
            Assert.Equal((0.45, HuntThrow.Down, true), (rim.Share, rim.Throws, rim.Blocks));
            Assert.Empty(Under(seed, 5.2f));
            // Rolled at the right moment, high in the air, in a base.
            Assert.Empty(Under(seed, 1, static who => who with { Rolls = true }));
            Assert.Empty(Under(seed, 1, static who => who with { Flies = true, At = who.At + 9 * Vector3.UnitY }));
            Assert.Empty(Under(seed, 1, static who => who with { AtBase = true }));
        }
        Assert.True(far >= 2, $"{far} of 4 thrown far");
        // In the best armor whoever was whole lives through it, and in any other hardly.
        Assert.Equal(0.9, HuntHarm.Takes(HuntFinale.DirectTakes, HuntHarm.BestAgainstBlows, false, 1), 6);
        Assert.True(HuntHarm.Takes(HuntFinale.DirectTakes, 340, false, 1) > 1);
        Assert.True(HuntNumbers.DiveTakes.Under > 1 && HuntHarm.Takes(HuntNumbers.DiveTakes.Near, 340, false, 1) > 1);
    }

    [Theory]
    [InlineData(false, 0.225)]
    [InlineData(true, 0.9)]
    public void AMountAloneTakesAQuarterOfIt(bool ridden, double takes)
    {
        FakeHunt? of = null;
        Under(2, ridden ? 0.5f : 40, puts: (hunt, at) =>
        {
            of = hunt;
            hunt.Knocked.Clear();
            hunt.Stable[s_horse] = new(s_horse, at + new Vector3(0.5f, 0, 0)) { Owner = FakeHunt.Ada, Rider = ridden ? FakeHunt.Ada : EntityId.None };
        });
        Assert.Equal(takes, of!.Knocked.Single(k => k.Knock is { Blow: HuntBlow.Meteors, Lingers: false }).Knock.Share, 6);
    }

    // ------------------------------------------------------------------------------------------------------------ over an edge

    /// <summary>
    /// A cliff goes down, or up, not far from the bait: what strikes the ground beyond it nobody sees (a fight on December 25). None does, and as many come as on a meadow. On a long slope that everybody can walk there is no edge.
    /// </summary>
    [Theory]
    [InlineData(-20)]
    [InlineData(20)]
    public void NoneIsWastedOnGroundBeyondACliff(float high)
    {
        var (all, meadow, moved) = (0, 0, 0);
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var hunt = Rains(seed, new((x, _) => x > 16 ? high : 0));
            Assert.All(Of(hunt, DragonDoes.Meteor, DragonPhase.Sign), m => Assert.True(m.Sign.At.X <= 17, $"seed {seed}: {m}"));
            var told = Told(hunt);
            (all, moved) = (all + told.All, moved + told.Moved);
            told = Told(Rains(seed, new()));
            Assert.Equal(0, told.Moved);
            meadow += told.All;
        }
        Assert.True(moved > 0);
        Assert.InRange(all, 0.8 * meadow, 1.2 * meadow);

        static FakeHunt Rains(ulong seed, FakeEarth earth)
        {
            var (hunt, _) = Last(seed, earth: earth);
            UntilStruck(hunt);
            for (var end = hunt.Clock + 40; hunt.Clock < end; hunt.Step())
            {
                Run(hunt, 1 / 30.0);
                foreach (var (who, one) in hunt.Hunters.ToArray()) hunt.Put(who, one.At with { X = Math.Min(one.At.X, 14) });
            }
            Beats(hunt);
            return hunt;
        }
    }

    /// <summary>Whoever is down there themselves is as little safe as anybody else, and sees it.</summary>
    [Fact]
    public void WhoeverClimbsDownACliffIsNoSaferThere()
    {
        var beyond = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = Last(seed, 1, earth: new(static (x, _) => x > 16 ? -20 : 0));
            UntilStruck(hunt);
            hunt.Put(FakeHunt.Ada, new(20, -20, 0));
            hunt.For(25);
            beyond += Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Count(m => m.Sign.At.Y < -15);
        }
        Assert.True(beyond >= 4, $"{beyond}");
    }

    [Fact]
    public void ALongSlopeIsNoCliff()
    {
        var (low, high) = (0f, 0f);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, earth) = Last(seed, earth: new(static (x, _) => x * 0.2f));
            UntilStruck(hunt);
            for (var end = hunt.Clock + 40; hunt.Clock < end; hunt.Step())
            {
                Run(hunt, 1 / 30.0);
                foreach (var (who, one) in hunt.Hunters.ToArray()) hunt.Put(who, one.At with { Y = earth.High(one.At.X, one.At.Z) });
            }
            low = Math.Min(low, Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Min(m => m.Sign.At.Y));
            high = Math.Max(high, Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Max(m => m.Sign.At.Y));
        }
        Assert.True(low < -3 && high > 3, $"{low:0.0} to {high:0.0}");
    }

    // ------------------------------------------------------------------------------------------------------------ the log

    private static void Beats(FakeHunt hunt)
    {
        hunt.Health = 0.26;
        hunt.Until(h => h.Mind.Blow == HuntBlow.None && h.Mind.Way!.IsOnHerFeet, 20);
        hunt.Hit(FakeHunt.Ada, 0.5);
        hunt.Step();
    }

    private static (int All, int Meant, double Nearest, int Hits, int Moved) Told(FakeHunt hunt)
    {
        var line = Assert.Single(hunt.Log, l => l.Line.StartsWith("the last act is over, ")).Line;
        var told = System.Text.RegularExpressions.Regex.Match(line, @": (\d+) meteors, (\d+) of them for somebody; (?:the nearest struck ([\d.]+) m from somebody|none struck near anybody), (\d+) hits; (\d+) were looked another place for");
        Assert.True(told.Success, line);
        double Number(int group) => told.Groups[group].Success ? double.Parse(told.Groups[group].Value, System.Globalization.CultureInfo.InvariantCulture) : double.PositiveInfinity;
        return ((int)Number(1), (int)Number(2), Number(3), (int)Number(4), (int)Number(5));
    }

    /// <summary>What there was of it, in one line, once: so that a log tells it without the film.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void AtItsEndTheLogSaysWhatThereWasOfIt(int players)
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = Last(seed, players);
            UntilStruck(hunt);
            var nearest = double.PositiveInfinity;
            for (var end = hunt.Clock + 40; hunt.Clock < end;)
            {
                Run(hunt, 1 / 30.0);
                var (heard, there) = (hunt.Signs.Count, hunt.Hunters.Values.Select(h => h.At).ToArray());
                hunt.Step();
                foreach (var (_, sign) in hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Meteor, Phase: DragonPhase.Now })) nearest = Math.Min(nearest, there.Min(at => (at - sign.At).Length()));
            }
            Assert.DoesNotContain(hunt.Log, l => l.Line.StartsWith("the last act is over, "));
            var hits = hunt.Harmed.Count(h => h.Harm is { Blow: HuntBlow.Meteors, Lingers: false });
            var strikes = Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count;
            Beats(hunt);
            var told = Told(hunt);
            Assert.Equal(Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Count, told.All);
            Assert.InRange(told.Meant, 1, told.All);
            Assert.True(told.Hits >= hits, $"{told} {hits}");
            Assert.True(told.Nearest <= nearest + 0.06, $"{told} {nearest:0.00}");
            // Nothing struck in the moment she was beaten: then it is the same.
            if (Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count > strikes) continue;
            Assert.Equal(hits, told.Hits);
            Assert.InRange(told.Nearest, nearest - 0.06, nearest + 0.06);
        }
    }

    // ------------------------------------------------------------------------------------------------------------ the ground

    /// <summary>
    /// They come in showers, each thicker than the one before, and between two of them there is none for a while. The sky stays red all the time, and in the calm she goes after them herself.
    /// </summary>
    [Theory]
    [InlineData(1, 1 / 30.0), InlineData(4, 0.1)]
    public void TheyComeInShowersAndBetweenThemSheHuntsThemHerself(int players, double step)
    {
        List<double> thick = [0, 0, 0];
        var blows = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = Last(seed, players, step);
            UntilStruck(hunt);
            var struck = Struck(hunt);
            const double round = HuntFinale.Shower + HuntFinale.Calm;
            // Whoever goes on hitting her is no less alive for it: nothing here takes anything from them.
            var stalks = new double[3];
            while (hunt.Clock < struck + HuntFinale.Clears + 3 * round)
            {
                Run(hunt, step);
                hunt.Hit(FakeHunt.Ada, 0.00001);
                hunt.Step();
                Assert.True(hunt.Mind.IsRed && hunt.Clock - Of(hunt, DragonDoes.RedSky, DragonPhase.Sign)[^1].At <= HuntFinale.SkyAgain + 2 * step, $"seed {seed}: {hunt.Clock - struck:0.0} s after her blow the sky isn't red");
                var into = hunt.Clock - struck - HuntFinale.Clears;
                if (into > 0 && into < 3 * round && into % round > HuntFinale.Shower && hunt.Mind.Blow != HuntBlow.None) stalks[(int)(into / round)] += step;
            }
            Assert.Empty(Of(hunt, DragonDoes.RedSky, DragonPhase.Over));
            // From when one first sees it until it strikes it takes up to 2.6 s: what was on its way still comes down.
            var (first, last) = (Of(hunt, DragonDoes.Meteor, DragonPhase.Sign).Select(m => m.At - struck - HuntFinale.Clears).ToList(), Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Select(m => m.At - struck - HuntFinale.Clears).ToList());
            Assert.All(first.Where(at => at > 0), at => Assert.True(at % round <= HuntFinale.Shower + 2 * step || at % round >= round - 0.001, $"seed {seed}: one comes {at % round:0.0} s into it"));
            for (var i = 0; i < 3; i++) thick[i] += last.Count(at => at >= i * round && at < (i + 1) * round);
            Assert.True(stalks.All(s => s > 3), $"seed {seed}: in the calm she does nothing: {string.Join(' ', stalks.Select(s => $"{s:0.0}"))} s");
            blows++;
        }
        var told = $"{players}: {string.Join(' ', thick.Select(t => $"{t / blows:0.0}"))} meteors in the first three showers";
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        Assert.True(thick[1] > thick[0] && thick[2] > thick[1] && thick[2] < thick[0] * 1.6, told);
    }

    /// <summary>Holes as long as the server keeps up, and not without an end; after that only burnt places. And nothing near a base.</summary>
    [Fact]
    public void TheyTearUpTheGroundOnlySoFar()
    {
        int Holes(FakeEarth earth, FakeHunt hunt) => Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count(m => earth.Dug.Any(d => !d.Paint && DragonPrey.Flat(d.At - m.Sign.At) < 0.01));
        // What is dug out from under their feet lets them down with it.
        static void Stand(FakeHunt hunt, double seconds)
        {
            for (var end = hunt.Clock + seconds; hunt.Clock < end; hunt.For(0.5))
                foreach (var (who, at) in hunt.Hunters.Select(h => (h.Key, h.Value.At)).ToArray()) hunt.Put(who, at with { Y = hunt.Mind.Ground(at) ?? 0 });
        }
        var (hunt, earth) = Last(1);
        Stand(UntilStruck(hunt), 30);
        Assert.True(Holes(earth, hunt) > 8, $"{Holes(earth, hunt)}");
        // Nobody beats her for long.
        for (var end = hunt.Clock + 200; hunt.Clock < end; hunt.Hit(FakeHunt.Ada, 0.0001))
            Stand(hunt, 5);
        Assert.True(Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count > HuntFinale.Holes + 10);
        // Where it is torn up already hardly anything is left to dig.
        Assert.InRange(Holes(earth, hunt), HuntFinale.Holes / 4, HuntFinale.Holes);

        // A server that can't keep up.
        (hunt, earth) = Last(1, step: 0.15);
        Stand(UntilStruck(hunt), 30);
        Assert.True(Holes(earth, hunt) == 0, string.Join('\n', Of(hunt, DragonDoes.Meteor, DragonPhase.Now).SelectMany(m => earth.Dug.Where(d => !d.Paint && DragonPrey.Flat(d.At - m.Sign.At) < 0.01).Select(d => $"{m.At:0.00} {m.Sign} | {d}"))));
        Assert.True(Of(hunt, DragonDoes.Meteor, DragonPhase.Now).Count > 8);

        // A base begins eight metres from her.
        (hunt, _) = Last(1);
        hunt.FromBase = static at => 8 - at.X;
        UntilStruck(hunt).For(40);
        Assert.All(Of(hunt, DragonDoes.Meteor, DragonPhase.Sign), m => Assert.True(m.Sign.At.X <= 8 - HuntFinale.FromBase + 0.01f, $"{m}"));
    }
}
