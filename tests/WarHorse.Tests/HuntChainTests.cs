// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeHunt
{
    internal readonly List<(EntityId Player, HarpoonReply Reply)> Replies = [];
    public void AnswerShot(EntityId player, HarpoonReply reply) => Replies.Add((player, reply));

    internal void Crossing(Vector3 at, Quaternion turn)
    {
        (_at, _attitude) = (at, turn);
        Step();
    }
}

/// <summary>The harpoon throwers: one chain holds her in the air, two bring her down, and however it ends nothing of them stays.</summary>
public sealed class HuntChainTests
{
    private static (FakeHunt Hunt, FakeEarth Earth) Up(ulong seed, int time = 1, double step = 1 / 30.0, params HuntSolid[] stand)
    {
        var (hunt, earth) = HuntAirTests.Up(seed, time, step, null, stand);
        hunt.Armed = true;
        // What of hers falls on whoever stands at a thrower is looked at by itself.
        hunt.Dry = true;
        // Nobody stands so near to a post that a strip for them would go over its thrower by chance.
        hunt.Put(FakeHunt.Cy, hunt.Beside(14, 22));
        return (hunt, earth);
    }

    private static Vector3 Middle(FakeHunt hunt) => hunt.Feet + Vector3.Transform(DragonNumbers.Turns, hunt.Now!.Value.Attitude);

    /// <summary>So late is the picture of whoever shoots here.</summary>
    private const double Late = 0.1;

    /// <summary>The point she turns about as whoever shoots sees it at that moment. The server looks at where she is before it moves her: so what a step has made of her is where she is in the next one.</summary>
    private static Vector3 Seen(FakeHunt hunt, double when)
    {
        static Vector3 Of(FakeHunt hunt, int i) => hunt.Flown[i].Feet + Vector3.Transform(DragonNumbers.Turns, hunt.Flown[i].Attitude);
        var before = hunt.Flown.FindLastIndex(f => f.At + hunt.StepLasts <= when);
        if (before < 0) return Middle(hunt);
        if (before == hunt.Flown.Count - 1) return Of(hunt, before);
        var (a, b) = (hunt.Flown[before].At, hunt.Flown[before + 1].At);
        return Vector3.Lerp(Of(hunt, before), Of(hunt, before + 1), (float)((when - hunt.StepLasts - a) / (b - a)));
    }

    /// <summary>The way to look so that a bolt from there meets her, by what is seen of her: she is led by as fast as she has just gone.</summary>
    private static Vector3 Leads(FakeHunt hunt, HuntThrower from)
    {
        var (looks, at) = (Vector3.UnitZ, Seen(hunt, hunt.Clock - Late));
        var goes = (at - Seen(hunt, hunt.Clock - Late - 0.15)) / 0.15f;
        for (var i = 0; i < 6; i++)
        {
            var there = at + goes * ((at - from.Pivot).Length() / ChainNumbers.BoltFast);
            looks = Vector3.Normalize(there - from.Pivot);
        }
        // The view is beside the thrower and over it.
        return ChainBolt.LooksFor(looks);
    }

    private static HuntThrower Awake(FakeHunt hunt, int index)
    {
        hunt.Until(h => h.Mind.Throwers.Count == 2 && h.Mind.Throwers[index].Does == ThrowerDoes.Stands, 40);
        return hunt.Mind.Throwers[index];
    }

    private static readonly EntityId[] s_at = [FakeHunt.Ada, FakeHunt.Bo];

    /// <summary>Takes hold of it, winds it, and shoots as soon as she is near enough. Again and again until it holds.</summary>
    private static bool Holds(FakeHunt hunt, int index, double most = 70)
    {
        var (thrower, who) = (hunt.Mind.Throwers[index], s_at[index]);
        for (var end = hunt.Clock + most; hunt.Clock < end && !hunt.Mind.Over;)
        {
            if (thrower.Does == ThrowerDoes.Holds) return true;
            if (thrower.Who != who && thrower.MayBeTaken)
            {
                hunt.Put(who, thrower.Foot);
                // They are nimble: what of hers comes at the thrower never gets them.
                hunt.Hunters[who] = hunt.Hunters[who] with { Rolls = true };
                hunt.Step();
                hunt.Mind.TakesThrower(who, index);
            }
            if (thrower.Does == ThrowerDoes.Loaded && thrower.Who == who && (Middle(hunt) - thrower.Pivot).Length() < ChainNumbers.BoltFar - 6) hunt.Mind.Shoots(who, Leads(hunt, thrower), Late);
            hunt.Step();
        }
        return false;
    }

    [Theory]
    [InlineData(1, 1 / 30.0)]
    [InlineData(1, 0.08)]
    [InlineData(2, 1 / 30.0)]
    public void TwoChainsBringHerDown(int time, double step)
    {
        var down = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = Up(seed, time, step);
            Awake(hunt, 0);
            if (!Holds(hunt, 0) || !Holds(hunt, 1, 11)) continue;
            down++;
            Assert.Equal(HuntTied.Taut, hunt.Mind.IsTied);
            var taut = hunt.Clock;
            hunt.Until(h => h.Mind.IsTied == HuntTied.Falls, 4);
            IsAHeldBreath(hunt.Clock - taut, step);
            var high = hunt.Feet.Y;
            var whole = hunt.Health;
            hunt.Hit(FakeHunt.Cy, 0.004);
            whole -= hunt.Health;
            hunt.Until(h => h.Mind.IsTied == HuntTied.Lies, 5);
            // All her weight, in the step in which she strikes the ground.
            var strikes = hunt.Signs.Last(s => s.Sign.What == DragonDoes.Crashes).At;
            foreach (var cue in new[] { DragonKinds.Lands, DragonKinds.SpatFar }) Assert.Equal(strikes, hunt.Heard.Last(s => s.Cue == cue).At, 3);
            Assert.Equal([strikes + HuntClips.HeadStrikes, strikes + HuntClips.WingStrikes], hunt.Signs.Where(s => s.Sign.What == DragonDoes.Settles).Select(s => s.At), (a, b) => Math.Abs(a - b) <= step + 1e-6);
            Assert.True(high > 4, $"seed {seed}: only {high:0.0} m up");
            // On the ground, before the posts, her head towards them.
            var feet = hunt.Mind.Way!.Feet;
            var middle = (hunt.Mind.Throwers[0].Foot + hunt.Mind.Throwers[1].Foot) / 2 - hunt.Ahead * ChainNumbers.Ahead;
            Assert.InRange(DragonPrey.Flat(hunt.Feet - feet), 0, 0.6);
            // The furrow is dug to its end as she stops: for a moment she may still be over what has just gone from under her.
            Assert.InRange(hunt.Feet.Y - hunt.Floor!.Height(feet)!.Value, -0.5, 1.5);
            Assert.InRange(DragonPrey.Flat(feet - middle), ChainNumbers.RestsAt - 1, ChainNumbers.RestsAt + 10);
            Assert.True(Vector3.Dot(Vector3.Normalize((middle - feet) with { Y = 0 }), Vector3.Transform(Vector3.UnitZ, HuntWay.Level(hunt.Mind.Way.Yaw))) > 0.97f);
            // Half as much again, and no shot of hers for as long.
            var (health, lies) = (hunt.Health, hunt.Clock);
            hunt.Hit(FakeHunt.Cy, 0.004);
            Assert.Equal(whole * 1.5, health - hunt.Health, 5);
            // But then she lies on it, and nothing holds her up any more.
            hunt.For(0.7);
            for (var until = lies + ChainNumbers.LiesBefore - 0.2; hunt.Clock < until; hunt.Step()) Assert.InRange(hunt.Feet.Y - hunt.Floor!.Height(hunt.Mind.Way!.Feet)!.Value, -0.4, 0.4);
            if (time > 1)
            {
                BurnsOff(hunt, lies);
                continue;
            }
            hunt.Until(h => h.Mind.IsTied == HuntTied.Frees, 12);
            Assert.InRange(hunt.Clock - lies, ChainNumbers.LiesFor - 0.1, ChainNumbers.LiesFor + 0.3);
            // Dust flies as she heaves, by the seconds of her clip: twice in each time of the loop.
            var heaves = hunt.Signs.Where(s => s.Sign.What == DragonDoes.Bound).Select(s => s.At - lies - ChainNumbers.Settles).ToList();
            Assert.Equal(6, heaves.Count);
            Assert.All(heaves, at => Assert.Contains(HuntClips.BoundHeaves, h => Math.Abs(at % ChainNumbers.LiesOnce - h) < 2 * step + 0.05));
            var frees = hunt.Clock;
            hunt.Until(h => h.Mind.IsTied == HuntTied.None, 5);
            Assert.Equal(6, hunt.Signs.Count(s => s.Sign.What == DragonDoes.Links && s.Sign.Phase == DragonPhase.Sign));
            // Her neck, then her wing, as her clip has it.
            var tears = hunt.Signs.Where(s => s.Sign.What == DragonDoes.BreaksFree).Select(s => s.At - frees).ToList();
            Assert.Equal(2, tears.Count);
            Assert.All(tears.Zip(HuntClips.ChainsTear), t => Assert.InRange(t.First - t.Second, -2 * step, 2 * step));
            // What was left of her time in the air has fallen away.
            hunt.Until(HuntStage.Loose, 1);
            hunt.For(3);
            Assert.All(hunt.Mind.Throwers, t => Assert.Equal((ThrowerDoes.Sleeps, ChainDoes.None, true), (t.Does, t.Chain, t.Who.IsNone)));
        }
        Assert.True(down >= 4, $"only {down} of 6");
    }

    /// <summary>All of them are made, on both sides alike, and the numbers of the fight are those they were drawn to.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HerClipsAreThereAndFitTheFight(bool left)
    {
        Assert.All([HuntClips.Jerked(left), HuntClips.PullsAt(left), HuntClips.Between(left), HuntClips.TornDown(left), HuntClips.Strikes(left), HuntClips.Bound(left), HuntClips.Frees(left)], c => Assert.True(c.Name.StartsWith("chained_", StringComparison.Ordinal) && c.Name.EndsWith(left ? "_left" : "_right", StringComparison.Ordinal), c.Name));
        Assert.True(HuntClips.PullsAt(left).Loops && HuntClips.Between(left).Loops && HuntClips.Bound(left).Loops);
        // Her clips were drawn to these numbers.
        Assert.Equal((ChainNumbers.FallsFor, ChainNumbers.SlidesFor + ChainNumbers.Settles, ChainNumbers.LiesOnce, ChainNumbers.FreesFor), (Math.Round(HuntClips.TornDown(left).Seconds, 3), Math.Round(HuntClips.Strikes(left).Seconds, 3), Math.Round(HuntClips.Bound(left).Seconds, 3), Math.Round(HuntClips.Frees(left).Seconds, 3)));
        Assert.True(HuntClips.ChainsTear[^1] < ChainNumbers.FreesFor);
        var side = left ? "left" : "right";
        foreach (var (clip, what, read) in new[] { ("chained_lies", "heaves", HuntClips.BoundHeaves), ("chained_free", "heaves", HuntClips.FreeHeaves), ("chained_free", "tears", HuntClips.ChainsTear) }) Assert.Equal(read, DragonTables.Moments($"{clip}_{side}", what));

        // The chain pulls as she is thrown back in her clip, and never while she still flies at it.
        var (jerk, pulls, back) = (HuntClips.Jerked(left).Seconds, HuntClips.PullsAt(left).Seconds, DragonTables.Moments($"chained_pulls_{side}", "thrownBack"));
        foreach (var holds in new[] { ChainNumbers.HoldsFor, ChainNumbers.HoldsForOne })
        {
            var all = HuntClips.ChainPulls(holds);
            Assert.Equal(0, all[0]);
            Assert.True(all.Count >= 4 && all[^1] <= holds - ChainNumbers.PullsUntil && all.Zip(all.Skip(1)).All(static p => p.Second - p.First is > 1 and < 5), string.Join(", ", all));
            Assert.All(all.Skip(1), p => Assert.Contains(back, b => Math.Abs((p - jerk - b) / pulls - Math.Round((p - jerk - b) / pulls)) < 1e-6));
        }
    }

    /// <summary>The second time her rage begins where she lies: the chains glow with her and burst with her roar, and all the rest of it goes on as if she had come down on her feet. Her storm is left out.</summary>
    private static void BurnsOff(FakeHunt hunt, double lies)
    {
        hunt.Until(h => h.Mind.IsTied == HuntTied.Burns, 5);
        var (began, feet) = (hunt.Clock, hunt.Feet);
        Assert.InRange(began - lies, ChainNumbers.LiesBefore - 0.1, ChainNumbers.LiesBefore + 0.3);
        Assert.True(hunt.Mind.Charged is not null && hunt.Mind.IsBound);
        // Everybody's game knows by that that nothing groans any more: the music of her rage plays.
        Assert.All(hunt.Mind.Throwers, t => Assert.Equal((ChainDoes.Binds, ChainNumbers.GlowsAt), (t.Chain, t.ChainLasts)));
        hunt.Until(h => h.Mind.Throwers[0].Chain == ChainDoes.Glows, 4);
        Assert.InRange(hunt.Clock - began, ChainNumbers.GlowsAt - 0.1, ChainNumbers.GlowsAt + 0.3);
        // One after the other: what is in the arm of a wing first, for the wing opens.
        hunt.Until(h => h.Mind.Throwers.Any(t => t.Chain == ChainDoes.Melts), 8);
        Assert.InRange(hunt.Clock - began, HuntClips.ChainsBurst[0] - 0.1, HuntClips.ChainsBurst[0] + 0.2);
        Assert.Equal(HuntTied.Burns, hunt.Mind.IsTied);
        var (gone, still) = (hunt.Mind.Throwers.Single(t => t.Chain == ChainDoes.Melts), hunt.Mind.Throwers.Single(t => t.Chain == ChainDoes.Glows));
        Assert.True(ChainHold.All[gone.Sits].Slot is "ArmL" or "Block" || ChainHold.All[still.Sits].Slot is not ("ArmL" or "Block"));
        hunt.Until(h => still.Chain == ChainDoes.Melts, 2);
        Assert.InRange(hunt.Clock - began, HuntClips.ChainsBurst[^1] - 0.1, HuntClips.ChainsBurst[^1] + 0.2);
        Assert.InRange(HuntClips.ChainsBurst[^1], HuntClips.ChargeRoars - 0.2, HuntClips.ChargeRoars + 0.2);
        Assert.Equal(HuntTied.None, hunt.Mind.IsTied);
        hunt.Until(h => h.Signs.Exists(s => s.Sign is { What: DragonDoes.Charges, Phase: DragonPhase.Now }), RageCourse.Charges);
        Assert.InRange(hunt.Clock - began, RageCourse.Charges - 0.2, RageCourse.Charges + 0.3);
        Assert.True(DragonPrey.Flat(hunt.Signs.Last(s => s.Sign.What == DragonDoes.Charges).Sign.At - feet) < 1.5);
        Assert.All(hunt.Mind.Throwers, t => Assert.Equal((ThrowerDoes.Sleeps, ChainDoes.None, true), (t.Does, t.Chain, t.Who.IsNone)));
        hunt.Until(HuntStage.Loose, 40);
        Assert.Single(hunt.Signs, s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now });
        Assert.Equal(2, hunt.Signs.Count(s => s.Sign.What == DragonDoes.BreaksFree));
        Assert.DoesNotContain(hunt.Signs, s => s.Sign.What == DragonDoes.Links);
    }

    /// <summary>The wind of her storm drives everybody out but whoever holds on to a thrower. A chain that takes her in it stops it at once.</summary>
    [Fact]
    public void WhoeverHoldsOnToOneIsntBlownAwayAndAChainEndsTheStorm()
    {
        var held = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = Up(seed, 2);
            var thrower = Awake(hunt, 0);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.Hangs && h.Blown.Count > 0, 90);
            if (!thrower.MayBeTaken || DragonPrey.Flat(thrower.Foot - hunt.Feet) > ChainNumbers.BoltFar - 8) continue;
            hunt.Put(FakeHunt.Ada, thrower.Foot);
            hunt.Put(FakeHunt.Bo, thrower.Foot + hunt.Ahead * 2);
            hunt.Step();
            Assert.True(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
            hunt.For(0.5);
            Assert.Equal((0f, 1f), (hunt.Blown[FakeHunt.Ada].Share.To, hunt.Blown[FakeHunt.Bo].Share.To));
            if (!Holds(hunt, 0, 5)) continue;
            held++;
            hunt.For(1);
            Assert.True(hunt.Blown.Count == 0 || hunt.Blown.Values.All(b => b.Wind.Left(hunt.Mind.InTheStorm) == 0), $"seed {seed}");
            Assert.Equal(DragonPhase.Over, hunt.Said(DragonDoes.Storm).Last());
        }
        Assert.True(held >= 2, $"{held}");
    }

    [Fact]
    public void AJetsFirstHitDoesNotBreakANewlyTakenThrower()
    {
        var t = new HuntThrower(0);
        t.Goes(ThrowerDoes.Stands);
        Assert.True(t.CanBurn(0));
        t.Takes(FakeHunt.Ada, 100);
        Assert.False(t.CanBurn(101.6));
        t.Leaves(); // The jet can knock them off in the same step.
        Assert.False(t.CanBurn(102.99));
        Assert.True(t.CanBurn(103));
    }

    /// <summary>One of her strips may go for whoever stands there: the thrower recovers eight seconds after the burn.</summary>
    [Fact]
    public void AStripMayGoForWhoeverStandsAtOne()
    {
        var broken = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var (hunt, _) = Up(seed);
            var thrower = Awake(hunt, 0);
            // They never shoot, and always come back.
            hunt.Until(h =>
            {
                if (thrower.MayBeTaken)
                {
                    h.Put(FakeHunt.Ada, thrower.Foot);
                    h.Mind.TakesThrower(FakeHunt.Ada, 0);
                }
                return h.Mind.Stage != HuntStage.Up || thrower.Does == ThrowerDoes.Broken;
            }, 120);
            if (thrower.Does != ThrowerDoes.Broken) continue;
            broken++;
            Assert.True(thrower.Who.IsNone);
            Assert.True(hunt.Mind.Throwers[1].Does is ThrowerDoes.Stands, $"seed {seed}: {hunt.Mind.Throwers[1].Does}");
            Assert.True(double.IsFinite(thrower.ReadyAt));
            var ready = thrower.ReadyAt;
            hunt.Until(h => thrower.MayBeTaken || h.Mind.Stage != HuntStage.Up || h.Clock >= ready + 0.1, 10);
            if (hunt.Mind.Stage == HuntStage.Up && hunt.Mind.InTheAir < HuntUp.Soars)
            {
                Assert.True(thrower.MayBeTaken);
                Assert.InRange(hunt.Clock, ready - 0.0001, ready + hunt.StepLasts + 0.0001);
            }
            // The ground says so before her fire is there.
            Assert.Contains(hunt.Signs, s => s.Sign is { What: DragonDoes.Cracks, Phase: DragonPhase.Sign } && s.At < ready - ChainNumbers.BurntFor - 0.8 && DragonPrey.Flat(s.Sign.At - thrower.Foot) < 6);
        }
        Assert.InRange(broken, 2, 10);
    }

    /// <summary>The V lasts as long as her clip goes until the picture in which her fall begins: once, or as the winches haul her there one or two loops more.</summary>
    private static void IsAHeldBreath(double seconds, double step) =>
        Assert.True(Enumerable.Range(0, ChainNumbers.HaulsMost + 1).Any(n => seconds - ChainNumbers.HeldBreath - n * HuntClips.Between(true).Seconds is var over && over > -0.05 - step && over < 0.05 + 2 * step), $"{seconds:0.00} s");

    /// <summary>Wherever they take her, before the posts or behind them, one after the other or both at once: she comes down in the clearing before the posts, with room to both throwers and both posts. The chains run through a
    /// post for a moment at most, and never while she lies there.</summary>
    [Theory]
    [InlineData(1, false, 1 / 30.0)]
    [InlineData(1, true, 1 / 30.0)]
    [InlineData(2, false, 0.08)]
    [InlineData(2, true, 1 / 30.0)]
    public void SheComesDownBeforeThePostsWhereverTheyTakeHer(int time, bool behind, double step)
    {
        var told = new List<string>();
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var (hunt, _) = Up(seed, time, step);
            Awake(hunt, 0);
            var (throwers, side) = (hunt.Mind.Throwers, new Vector3(hunt.Ahead.Z, 0, -hunt.Ahead.X) * (HuntNumbers.PostsApart / 2));
            Vector3[] posts = [side - hunt.Ahead * HuntNumbers.PostsBehind, -side - hunt.Ahead * HuntNumbers.PostsBehind];
            // How near to the axis of a post a chain runs, where the post is as high as that; and no nearer than a hand's breadth beyond the thrower it hangs on.
            float Off(HuntThrower thrower) => posts.Min(post =>
            {
                var (way, to) = (Middle(hunt) - thrower.Pivot, post - thrower.Pivot);
                var (flat, there) = (new Vector2(way.X, way.Z), new Vector2(to.X, to.Z));
                var share = Math.Clamp(Vector2.Dot(there, flat) / Math.Max(flat.LengthSquared(), 0.01f), 0, 1);
                return thrower.Pivot.Y + way.Y * share > thrower.Foot.Y + HuntNumbers.PostsHigh ? 99 : (there - flat * share).Length();
            });
            var (first, through, last, taut, most, from, burnt) = (0.0, 0.0, HuntTied.None, 0.0, 0.0, Vector3.Zero, false);
            for (var end = hunt.Clock + 70; hunt.Clock < end && !hunt.Mind.Over && hunt.Mind.IsTied != HuntTied.Lies;)
            {
                for (var i = 0; i < 2; i++)
                {
                    var (thrower, who) = (throwers[i], s_at[i]);
                    if (thrower.Who != who && thrower.MayBeTaken)
                    {
                        hunt.Put(who, thrower.Foot);
                        hunt.Hunters[who] = hunt.Hunters[who] with { Rolls = true };
                        hunt.Mind.TakesThrower(who, i);
                    }
                    if (thrower.Does == ThrowerDoes.Loaded && thrower.Who == who && (Middle(hunt) - thrower.Pivot).Length() < ChainNumbers.BoltFar - 6
                        && (!behind || hunt.Mind.IsTied == HuntTied.One || Vector3.Dot(Middle(hunt), hunt.Ahead) < -HuntNumbers.PostsBehind - 4)) hunt.Mind.Shoots(who, Leads(hunt, thrower), Late);
                }
                var was = Middle(hunt);
                hunt.Step();
                var tied = hunt.Mind.IsTied;
                if (tied == HuntTied.One && last == HuntTied.None) first = hunt.Clock;
                if (tied == HuntTied.Taut && last != HuntTied.Taut) (taut, from) = (hunt.Clock, Middle(hunt));
                if (tied == HuntTied.Falls && last == HuntTied.Taut) IsAHeldBreath(hunt.Clock - taut, step);
                // What she really does: on a slow server her orders are faster than that, for the game carries each of them out for a part of the step only.
                if (tied != HuntTied.None && hunt.Clock - first > 0.5) most = Math.Max(most, (Middle(hunt) - was).Length() / step);
                if (throwers.Any(t => t.Does == ThrowerDoes.Holds && Off(t) < 0.6f)) through += step;
                burnt |= tied == HuntTied.One && throwers.Any(static t => t.Does is ThrowerDoes.Breaks or ThrowerDoes.Broken);
                last = tied;
            }
            if (hunt.Mind.IsTied != HuntTied.Lies)
            {
                // She may never come that way in all of her time up there, or have burnt the other one. But if she is held and that is whole, there is time enough for it.
                told.Add(first == 0 ? $"seed {seed}: never there" : burnt ? $"seed {seed}: the other one is burnt" : FormattableString.Invariant($"WRONG seed {seed}: held at {first:0.0} s, and not down"));
                continue;
            }
            var feet = hunt.Mind.Way!.Feet;
            var room = throwers.Select(t => t.Foot).Concat(posts).Min(p => DragonPrey.Flat(feet - p));
            var lies = throwers.Min(Off);
            var good = room >= ChainNumbers.KeepsOff - 0.6 && Vector3.Dot(feet, hunt.Ahead) > -HuntNumbers.PostsBehind + 6 && through <= 1.8 && lies > 1 && most < 26;
            told.Add(FormattableString.Invariant($"{(good ? "" : "WRONG ")}seed {seed}: second {taut - first:0.0} s after the first with her at {from.X:0} {from.Y:0} {from.Z:0}, at rest {feet.X:0.0} {feet.Z:0.0}, {room:0.0} m from the next of them, chains through a post for {through:0.00} s, {lies:0.0} m off as she lies, {most:0} m/s"));
        }
        Assert.True(told.Count(t => t.Contains("at rest", StringComparison.Ordinal)) >= (behind ? 2 : 4) && !told.Exists(t => t.StartsWith("WRONG", StringComparison.Ordinal)), string.Join('\n', told));
    }

    /// <summary>Wherever the first one takes her, she comes up over the throwers and stays there: her wings don't beat into the ground, and whoever stands at the other thrower can reach her all the while.</summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.08)]
    public void OnOneChainSheHangsHighEnoughForHerWings(double step)
    {
        var told = new List<string>();
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (hunt, _) = Up(seed, 1 + (int)(seed % 2), step);
            var index = (int)(seed / 2 % 2);
            Awake(hunt, index);
            if (!Holds(hunt, index)) continue;
            var foot = hunt.Mind.Throwers[index].Foot.Y;
            // Farther out nobody knows the ground: there it is as high as at the thrower.
            float High() => hunt.Feet.Y - (hunt.Mind.Ground(hunt.Feet) ?? foot);
            var (began, hit, low, far, other) = (hunt.Clock, High(), float.MaxValue, 0f, hunt.Mind.Throwers[1 - index].Pivot);
            var beats = began + HuntClips.ChainPulls(ChainNumbers.HoldsFor)[1];
            hunt.Until(h =>
            {
                if (h.Mind.IsTied != HuntTied.One) return true;
                if (h.Clock < beats) return false;
                low = Math.Min(low, High());
                far = Math.Max(far, (Middle(h) - other).Length());
                return false;
            }, 20);
            told.Add(FormattableString.Invariant($"{(low >= ChainNumbers.WingsReach && far < ChainNumbers.BoltFar - 2 ? "" : "WRONG ")}seed {seed}: hit {hit:0.0} m up, then {low:0.0} m at the lowest, {far:0} m from the other thrower at most"));
        }
        Assert.True(told.Count >= 5 && !told.Exists(t => t.StartsWith("WRONG", StringComparison.Ordinal)), string.Join('\n', told));
    }

    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.1)]
    public void OneChainHoldsHerForAWhileAndBursts(double step)
    {
        var (hunt, _) = Up(3, step: step);
        Awake(hunt, 0);
        Assert.True(Holds(hunt, 0));
        var thrower = hunt.Mind.Throwers[0];
        var (began, far, fastest) = (hunt.Clock, 0f, 0f);
        // Whoever stands behind the post when it bursts is hit by it.
        var ways = new List<float>();
        hunt.Until(h =>
        {
            far = Math.Max(far, (Middle(h) - thrower.Pivot).Length());
            if (h.Clock - began > 5) ways.Add((float)DragonPrey.Flat(Middle(h) - thrower.Pivot));
            fastest = Math.Max(fastest, h.Clock - began > 1 ? h.Velocity.Length() : 0);
            return h.Mind.IsTied == HuntTied.None;
        }, 20);
        Assert.InRange(hunt.Clock - began, ChainNumbers.HoldsFor - 0.2, ChainNumbers.HoldsFor + 0.3);
        // Never beyond the end of the chain, and later on where she can be hit.
        Assert.True(far <= ChainNumbers.ChainLong, $"{far:0.0} m");
        Assert.True(ways.Count > 0 && ways.Max() < 30 && ways.Min() > 12, $"{ways.Min():0.0} to {ways.Max():0.0} m");
        // The farther off she is caught the faster she comes round, though hardly faster than she flies.
        Assert.True(fastest < 25, $"{fastest:0.0} m/s");
        Assert.Equal((ThrowerDoes.Breaks, ChainDoes.Whips), (thrower.Does, thrower.Chain));
        // Four pulls at least, and her gobs come where the players shoot from.
        Assert.True(hunt.Signs.Count(s => s.Sign.What == DragonDoes.Chained) >= 4);
        // It hurts as it goes into her, and then she snarls at it with each pull.
        Assert.Equal(began, Assert.Single(hunt.Heard, s => s.Cue == DragonKinds.Pain).At, 0.15);
        Assert.Equal(hunt.Signs.Count(s => s.Sign.What == DragonDoes.Chained) - 1, hunt.Heard.Count(s => s.Cue == DragonKinds.Snarls && s.At >= began));
        Assert.Contains(hunt.Signs, s => s.At >= began && s.Sign.What == DragonDoes.Spit && s.Sign.Phase == DragonPhase.Sign && DragonPrey.Flat(s.Sign.At - thrower.Foot) < 3);
        // It whips over whoever still stands there, with a sign first.
        hunt.Put(FakeHunt.Cy, thrower.Foot + thrower.Strip.Way * 6);
        hunt.Put(FakeHunt.Bo, thrower.Foot + thrower.Strip.Way * 6 + new Vector3(thrower.Strip.Way.Z, 0, -thrower.Strip.Way.X) * 4);
        var bursts = hunt.Clock;
        hunt.For(2);
        var hit = Assert.Single(hunt.Harmed, h => h.Harm.Blow == HuntBlow.Chains);
        Assert.Equal((FakeHunt.Cy, HuntThrow.Near), (hit.Harm.Who, hit.Harm.Throws == HuntThrow.Down ? HuntThrow.Near : hit.Harm.Throws));
        Assert.InRange(hit.At - bursts, ChainNumbers.WhipSign - 0.1, ChainNumbers.WhipSign + ChainNumbers.WhipGoes + 0.2);
        // And she goes on at once, with what it has kept her from or what comes next.
        Assert.NotEqual(HuntUp.Tied, hunt.Mind.InTheAir);
        hunt.Until(h => h.Mind.InTheAir is HuntUp.ComesRound or HuntUp.Nears or HuntUp.Lands, 2);
        Assert.Equal(ThrowerDoes.Broken, thrower.Does);
        Assert.False(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        // She comes down as ever, and then all of it is folded up and whole.
        hunt.Until(HuntStage.Loose, 90).For(3);
        Assert.Equal((ThrowerDoes.Sleeps, ChainDoes.None), (thrower.Does, thrower.Chain));
    }

    [Fact]
    public void AMissIsWoundAgainAndWhoeverIsAloneHasLonger()
    {
        var (hunt, _) = Up(2);
        var thrower = Awake(hunt, 0);
        foreach (var other in hunt.Hunters.Keys.Where(k => k != FakeHunt.Ada).ToList()) hunt.Hunters.Remove(other);
        hunt.Put(FakeHunt.Ada, thrower.Foot);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Rolls = true };
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        Assert.False(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.UnitY, 0));
        hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 2);
        // Into the ground behind it.
        var shot = hunt.Clock;
        Assert.True(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.Normalize(-hunt.Ahead - Vector3.UnitY * 0.2f), 0.1));
        hunt.Until(h => thrower.Chain == ChainDoes.Falls, 1);
        hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 6);
        // Two seconds, and it is loaded again.
        Assert.InRange(hunt.Clock - shot, 1.9, 2.1);
        Assert.Equal(FakeHunt.Ada, thrower.Who);
        Assert.True(Holds(hunt, 0));
        var began = hunt.Clock;
        hunt.Until(h => h.Mind.IsTied == HuntTied.None, 20);
        Assert.InRange(hunt.Clock - began, ChainNumbers.HoldsForOne - 0.2, ChainNumbers.HoldsForOne + 0.3);
    }

    [Fact]
    public void WhenTheFightEndsInMidShotTheChainDrops()
    {
        var (hunt, _) = Up(4);
        var thrower = Awake(hunt, 1);
        hunt.Put(FakeHunt.Bo, thrower.Foot);
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Bo, 1));
        hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 2);
        Assert.True(hunt.Mind.Shoots(FakeHunt.Bo, Vector3.UnitY, Late));
        hunt.Mind.Stop();
        Assert.Null(thrower.Bolt);
        Assert.True(thrower.Who.IsNone);
        Assert.Equal(ChainDoes.Drops, thrower.Chain);
        Assert.Equal(HarpoonPlay.DropsFor, thrower.ChainLasts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeatenOnTheChainsSheFallsOnceAndCanBeClimbed(bool both)
    {
        var (hunt, _) = Up(1);
        Awake(hunt, 0);
        Assert.True(Holds(hunt, 0));
        if (both) Assert.True(Holds(hunt, 1, 11));
        Assert.Equal(both ? HuntTied.Taut : HuntTied.One, hunt.Mind.IsTied);

        // Enough blows together that she is beaten before the next step, even across a health threshold.
        for (var i = 0; i < 4; i++) hunt.Hit(FakeHunt.Cy, 1);
        Assert.Equal(HuntNumbers.WeakAt, hunt.Health, 6);
        hunt.Until(h => h.Mind.Way!.Part == HuntPart.Drops, 2);
        Assert.Equal(HuntTied.None, hunt.Mind.IsTied);
        Assert.All(hunt.Mind.Throwers, t => Assert.True(t.Who.IsNone));
        hunt.Until(HuntStage.Dazed, 6);
        Assert.Equal(HuntStage.Dazed, hunt.Mind.Stage);
        hunt.Until(h => h.Mind.MayBeClimbed, 5);
        Assert.All(hunt.Mind.Throwers, t => Assert.Equal(ChainDoes.None, t.Chain));
        Assert.True(hunt.Mind.MayBeClimbed);
        Assert.Single(hunt.Signs, s => s.Sign.What == DragonDoes.Crashes);
    }

    [Theory]
    [InlineData("above")]
    [InlineData("died")]
    [InlineData("gone")]
    [InlineData("mounted")]
    [InlineData("hit")]
    [InlineData("down")]
    [InlineData("off")]
    public void OnlySomebodyStillAtTheGripsCanShoot(string why)
    {
        var (hunt, _) = Up(4);
        var thrower = Awake(hunt, 1);
        var who = FakeHunt.Bo;
        hunt.Put(who, thrower.Foot);
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(who, 1));
        hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 2);
        switch (why)
        {
            case "above": hunt.Put(who, thrower.Foot + Vector3.UnitY * 20); hunt.Step(); break;
            case "died": hunt.Hunters[who] = hunt.Hunters[who] with { Up = false }; break;
            case "gone": hunt.Hunters.Remove(who); break;
            case "hit": hunt.Mind.Lands(new(who, HuntBlow.Slam, 0.2) { Throws = HuntThrow.Shoves, Way = Vector3.UnitZ }); break;
            case "down": hunt.Hunters[who] = hunt.Hunters[who] with { Health = 0 }; break;
            case "mounted": hunt.Hunters[who] = hunt.Hunters[who] with { Horse = new(123) }; break;
            case "off": hunt.Put(who, thrower.Foot + Vector3.UnitX * 80); break;
        }
        // The word can arrive before the fight's next step, even on the step of a teleport.
        Assert.False(hunt.Mind.Shoots(who, Vector3.UnitZ, 0));
        Assert.True(thrower.Who.IsNone);
        Assert.Null(thrower.Bolt);
        Assert.Equal(ThrowerDoes.Loaded, thrower.Does);
    }

    [Fact]
    public void DeathStillReleasesTheGunnerWhileHerBodySleeps()
    {
        var (hunt, _) = Up(4);
        var thrower = Awake(hunt, 1);
        var who = FakeHunt.Bo;
        hunt.Put(who, thrower.Foot);
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(who, 1));
        hunt.Asleep = true;
        hunt.Hunters[who] = hunt.Hunters[who] with { Up = false };
        hunt.Step();
        Assert.True(thrower.Who.IsNone);
        hunt.Hunters[who] = hunt.Hunters[who] with { Up = true };
        hunt.Asleep = false;
        hunt.Step();
        Assert.True(thrower.MayBeTaken);
    }

    [Fact]
    public void AReturnedPromptCannotRetakeEitherThrowerForHalfASecond()
    {
        var (hunt, _) = Up(4);
        var one = Stands(hunt, FakeHunt.Ada, 0);
        var two = hunt.Mind.Throwers[1];
        hunt.Mind.LetsGoOfThrower(FakeHunt.Ada);
        hunt.For(0.16);
        Assert.False(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        hunt.Put(FakeHunt.Ada, two.Foot);
        hunt.Put(FakeHunt.Bo, one.Foot);
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Bo, 0));
        Assert.False(hunt.Mind.TakesThrower(FakeHunt.Ada, 1));
        hunt.For(0.31);
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Ada, 1));
    }

    [Theory]
    [InlineData("Rains", false)]
    [InlineData("Spit", false)]
    [InlineData("Fire", true)]
    [InlineData("Rains", true)]
    public void FireHurtsAGunnerByHalfWithoutThrowingThem(string blow, bool ground)
    {
        var (hunt, _) = Up(4);
        var t = Stands(hunt, FakeHunt.Ada, 0);
        var before = hunt.Harmed.Count;
        hunt.Mind.Lands(new(FakeHunt.Ada, Enum.Parse<HuntBlow>(blow), 0.2)
            { Throws = ground ? HuntThrow.None : HuntThrow.Near, Way = Vector3.UnitZ, Burns = true, Lingers = ground });
        var hit = Assert.Single(hunt.Harmed.Skip(before)).Harm;
        Assert.Equal(0.1, hit.Share, 5);
        Assert.Equal(HuntThrow.None, hit.Throws);
        Assert.Equal(HuntThrow.None, hit.Guarded.Throws);
        Assert.Equal(FakeHunt.Ada, t.Who);
    }

    [Fact]
    public void AnOldPromptCannotTakeSomebodyBackToTheThrower()
    {
        var (hunt, _) = Up(4);
        var thrower = Awake(hunt, 1);
        var who = FakeHunt.Bo;
        hunt.Put(who, thrower.Foot);
        hunt.Step();
        hunt.Put(who, thrower.Foot + Vector3.UnitY * 20);
        Assert.False(hunt.Mind.TakesThrower(who, 1));
        Assert.True(thrower.MayBeTaken);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(null)]
    public void EvenTheLastPieceOfABoltsWayHasToBeClear(bool? wall)
    {
        var (hunt, _) = Up(1);
        var thrower = Awake(hunt, 0);
        hunt.Until(h => (Middle(h) - thrower.Pivot).Length() < 38, 40);
        var way = Vector3.Normalize(Middle(hunt) - thrower.Pivot);
        // The last metre to her, with either rock in the way or the ground not loaded yet.
        var bolt = new ChainBolt(Middle(hunt) - way, way);
        hunt.Wall = wall;
        thrower.Shoots(bolt, 0);
        hunt.Step();
        Assert.Equal(wall == false ? HuntTied.One : HuntTied.None, hunt.Mind.IsTied);
        Assert.Equal(wall == false ? ChainDoes.Snaps : ChainDoes.Falls, thrower.Chain);
        Assert.Equal(wall switch { false => HarpoonCame.Hit, true => HarpoonCame.Blocked, null => HarpoonCame.Missed }, Assert.Single(hunt.Replies).Reply.Came);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void AMissEndsAtTheReachOfItsChainEvenOnASlowServer(double step)
    {
        var (hunt, _) = Up(1);
        var thrower = Awake(hunt, 0);
        hunt.Put(FakeHunt.Ada, thrower.Foot);
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 2);
        hunt.Steps(step, Math.Min(step, DragonNumbers.MovesMost));
        Assert.True(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.UnitY, 0));
        Assert.False(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.UnitY, 0));
        hunt.Until(h => thrower.Chain == ChainDoes.Falls, 2);
        Assert.InRange(Vector3.Distance(thrower.Ended, thrower.Pivot), ChainNumbers.BoltFar - 0.01f, ChainNumbers.BoltFar + 0.001f);
    }

    [Fact]
    public void TheGlintStopsAtTheEndOfTheChain()
    {
        var bolt = new ChainBolt(ChainBolt.InItsRail(Vector3.UnitZ), Vector3.UnitZ);
        // A bolt may miss her by four metres and hold: but the place on her it then sits in is never farther off than its chain is long.
        var last = 0f;
        for (var far = 40f; far < 60; far += 0.1f)
        {
            Vector3 her = new(0, 0, far);
            var nearest = Enumerable.Range(0, ChainHold.All.Count).Min(i => ChainHold.Far(i, her, Quaternion.Identity));
            if (ChainPicture.Meets(bolt, her, Quaternion.Identity, default) is not var (sits, _))
            {
                Assert.True(nearest > ChainNumbers.BoltFar - 0.2f, $"none at {nearest:0.0} m");
                continue;
            }
            last = ChainHold.Far(sits, her, Quaternion.Identity);
            Assert.True(last <= ChainNumbers.BoltFar);
        }
        Assert.InRange(last, ChainNumbers.BoltFar - 0.3f, ChainNumbers.BoltFar);
        // Then all of it is out, and it still holds: with the bolt itself before it, and as far as she goes on until it has stopped her.
        Assert.InRange(ChainNumbers.BoltFar - (ChainNumbers.BoltLong - ChainNumbers.BoltIn) + 3.2f, 0, ChainNumbers.ChainLong);
    }

    /// <summary>At the thrower, with a bolt in it, and nothing of hers gets them out of the way.</summary>
    private static HuntThrower Stands(FakeHunt hunt, EntityId who, int index)
    {
        var thrower = Awake(hunt, index);
        hunt.Put(who, thrower.Foot);
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(who, index));
        return thrower;
    }

    /// <summary>As the screen shows her: by how far she has really gone. On a slow server she is told to go faster than the game then moves her.</summary>
    private static HarpoonLead Lead(FakeHunt hunt, HuntThrower thrower) =>
        HarpoonLead.Of(Vector3.UnitY, Middle(hunt) - thrower.Pivot, hunt.Now!.Value.Attitude, (Seen(hunt, hunt.Clock - Late) - Seen(hunt, hunt.Clock - Late - 0.15)) / 0.15f);

    /// <summary>
    /// Right at her, and a slam throws them off while the bolt is in flight. The bolt goes on, and holds her as if they still stood there. And the log says all of it: who took hold of it, the shot, why they left, and that it hit.
    /// </summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.08)]
    public void ABoltThatHasLeftHoldsHerWhoeverIsThrownOffMeanwhile(double step)
    {
        var held = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var (hunt, _) = Up(seed, step: step);
            var thrower = Stands(hunt, FakeHunt.Ada, 0);
            for (var end = hunt.Clock + 30; hunt.Clock < end && !(thrower is { Does: ThrowerDoes.Loaded, Who.IsNone: false } && Lead(hunt, thrower) is { Looks: not null, Metres: > 34 and < 44 }); hunt.Step())
                if (thrower.Who.IsNone && thrower.MayBeTaken)
                {
                    hunt.Put(FakeHunt.Ada, thrower.Foot);
                    hunt.Step();
                    hunt.Mind.TakesThrower(FakeHunt.Ada, 0);
                }
            if (thrower is not { Does: ThrowerDoes.Loaded, Who.IsNone: false } || Lead(hunt, thrower).Metres is < 34 or > 44 || !hunt.Mind.Shoots(FakeHunt.Ada, Leads(hunt, thrower), Late)) continue;
            hunt.For(0.1);
            // Her blow comes while it flies.
            Assert.True(thrower.Bolt is not null, $"seed {seed}: {string.Join('\n', hunt.Log.TakeLast(3).Select(l => $"{l.At:0.00} {l.Line}"))}, now {hunt.Clock:0.00}");
            hunt.Mind.Lands(new(FakeHunt.Ada, HuntBlow.Slam, 0.2) { Throws = HuntThrow.Shoves, Way = Vector3.UnitZ });
            Assert.Null(hunt.Mind.At(FakeHunt.Ada));
            hunt.For(0.5);
            if (thrower.Does != ThrowerDoes.Holds) continue;
            held++;
            Assert.Equal(HuntTied.One, hunt.Mind.IsTied);
            Assert.Equal((FakeHunt.Ada, new HarpoonReply(HarpoonCame.Hit)), Assert.Single(hunt.Replies));
            var log = hunt.Log.Select(l => l.Line).ToList();
            Assert.Contains(log, l => l.StartsWith("thrower 0: player 11 takes hold of it, she is ", StringComparison.Ordinal));
            Assert.Contains(log, l => l.StartsWith("thrower 0: player 11 leaves it after ", StringComparison.Ordinal) && l.Contains(" 1 shots, thrown off it by Slam; they turned ", StringComparison.Ordinal));
            Assert.Contains(log, l => l.StartsWith($"thrower 0, shot {thrower.Shot} of player 11: hit, ", StringComparison.Ordinal));
        }
        Assert.True(held >= 5, $"{held} of 8");
    }

    [Fact]
    public void TheLogSaysWhyAShotDoesNothing()
    {
        var (hunt, _) = Up(2);
        var thrower = Stands(hunt, FakeHunt.Ada, 0);
        hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Rolls = true };
        string Last() => hunt.Log[^1].Line;
        Assert.False(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.UnitY, 0));
        Assert.Equal("thrower 0: a shot of player 11 doesn't count, it isn't loaded: Winds", Last());
        string Shoots(Vector3 looks)
        {
            hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 3);
            var before = hunt.Log.Count;
            Assert.True(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.Normalize(looks), Late));
            hunt.Until(h => thrower.Chain == ChainDoes.Falls, 1);
            return Assert.Single(hunt.Log.Skip(before), l => l.Line.StartsWith($"thrower 0, shot {thrower.Shot} of player 11: no hit, it ", StringComparison.Ordinal)).Line;
        }
        Assert.Contains("goes into the ground", Shoots(-hunt.Ahead - Vector3.UnitY * 0.2f), StringComparison.Ordinal);
        Assert.Equal((FakeHunt.Ada, new HarpoonReply(HarpoonCame.Missed)), Assert.Single(hunt.Replies));
        // Away from her: past her, or she is out of its reach.
        Assert.Matches(@"goes past her, 4[78] m from it; at the nearest it was [\d.]+ m off her, and she \d+ m from it|is too far: its chain is at its end, 4[78] m from it; at the nearest it was [\d.]+ m off her, and she \d+ m from it",
            Shoots((thrower.Pivot - Middle(hunt)) with { Y = 30 }));
        Assert.Equal(2, hunt.Replies.Count);
        var answer = hunt.Replies[^1];
        Assert.Equal(FakeHunt.Ada, answer.Player);
        Assert.Equal(thrower.Past.Far > ChainNumbers.BoltFar ? new HarpoonReply(HarpoonCame.TooFar, thrower.Past.Far) : new HarpoonReply(HarpoonCame.Missed, thrower.Past.Off), answer.Reply);
        hunt.Mind.LetsGoOfThrower(FakeHunt.Ada);
        Assert.Matches(@"^thrower 0: player 11 leaves it after [\d.]+ s and 2 shots, by themselves; they turned \d+ degrees with it, \d+ a second at the most$", Last());
        Assert.False(hunt.Mind.Shoots(FakeHunt.Ada, Vector3.UnitY, 0));
        Assert.Equal("thrower 0: a shot of player 11 doesn't count, they have just left it", Last());
        // Of somebody who never stood there it says nothing.
        var all = hunt.Log.Count;
        Assert.False(hunt.Mind.Shoots(FakeHunt.Cy, Vector3.UnitY, 0));
        Assert.Equal(all, hunt.Log.Count);
    }

    [Fact]
    public void RainAvoidsBothPostsAndOtherGobsWaitFiveSeconds()
    {
        var (hunt, _) = Up(1);
        var t = Stands(hunt, FakeHunt.Ada, 0);
        var other = hunt.Mind.Throwers[1];
        hunt.Put(FakeHunt.Bo, other.Foot);
        hunt.Step();
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var gob = typeof(HuntMind).GetMethod("MayGob", flags)!.CreateDelegate<Func<EntityId, bool>>(hunt.Mind);
        var rain = typeof(HuntMind).GetMethod("RainsDown", flags)!.CreateDelegate<Action>(hunt.Mind);
        var before = hunt.Signs.Count;
        rain();
        var shots = hunt.Signs.Skip(before).Where(s => s.Sign.What == DragonDoes.Spit).ToList();
        Assert.True(shots.Count >= HuntNumbers.AirGobs);
        foreach (var (_, shot) in shots)
            foreach (var post in hunt.Mind.Throwers)
                Assert.True(DragonPrey.Flat(shot.At - post.Foot) > ChainNumbers.Room + HuntLump.Rains.Wide);
        Assert.True(gob(FakeHunt.Bo));
        // Same gunner, just before and just after five seconds.
        var now = typeof(HuntMind).GetField("_clock", flags)!;
        now.SetValue(hunt.Mind, t.Since + 4.99);
        for (int i = 0; i < 100; i++) Assert.False(gob(FakeHunt.Ada));
        now.SetValue(hunt.Mind, t.Since + 5.01);
        Assert.InRange(Enumerable.Range(0, 3000).Count(_ => gob(FakeHunt.Ada)), 1375, 1625);
    }

    /// <summary>At the very end of its reach, and she flies away from it: she is stopped before all of the chain is out.</summary>
    [Fact]
    public void AlsoAtTheEndOfItsReachTheChainIsLongEnough()
    {
        var (tried, longest) = (0, 0f);
        for (ulong seed = 1; seed <= 16; seed++)
        {
            var (hunt, _) = Up(seed, 1 + (int)(seed % 2));
            var index = (int)(seed / 2 % 2);
            var thrower = Stands(hunt, FakeHunt.Ada, index);
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Rolls = true };
            var was = 0.0;
            for (var end = hunt.Clock + 40; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Up; hunt.Step())
            {
                var lead = Lead(hunt, thrower);
                var goes = lead.Metres > was;
                was = lead.Metres;
                if (thrower is not { Does: ThrowerDoes.Loaded, Who.IsNone: false } || !goes || lead is not { Looks: { } looks, Metres: > 45 and < 47.8 }) continue;
                hunt.Mind.Shoots(FakeHunt.Ada, Leads(hunt, thrower), Late);
                hunt.For(0.7);
                break;
            }
            if (thrower.Does != ThrowerDoes.Holds) continue;
            tried++;
            hunt.Until(h =>
            {
                longest = Math.Max(longest, ChainHold.Far(thrower.Sits, Middle(h) - thrower.Pivot, h.Now!.Value.Attitude) - (ChainNumbers.BoltLong - ChainNumbers.BoltIn));
                return h.Mind.IsTied != HuntTied.One;
            }, 20);
        }
        Assert.True(tried >= 3 && longest <= ChainNumbers.ChainLong, FormattableString.Invariant($"{tried} times, {longest:0.0} m"));
    }

    /// <summary>The second time she springs from where they bring her down. The floor goes by squares three metres wide, so a tree may stand beside a place that bears her: she lies rather where there is room for her leap.</summary>
    [Fact]
    public void SheIsBroughtDownWhereSheCanSpring()
    {
        var (told, lay, ahead) = (new List<string>(), 0, Up(1).Hunt.Ahead);
        for (var turn = -40; turn <= 40; turn += 16)
            foreach (var aside in (float[])[-2.6f, 2.6f])
            {
                // Beside a place where she might come to rest.
                var from = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(HuntWay.YawOf(ahead) + turn));
                var at = -ahead * HuntNumbers.PostsBehind + from * ChainNumbers.RestsAt + new Vector3(from.Z, 0, -from.X) * aside;
                var (hunt, _) = HuntAirTests.Up(2, 2, 1 / 30.0, new() { Stands = [FakeHunt.Tree(at.X, at.Z)] });
                (hunt.Armed, hunt.Dry) = (true, true);
                hunt.Put(FakeHunt.Cy, hunt.Beside(14, 22));
                Awake(hunt, 0);
                if (!Holds(hunt, 0) || !Holds(hunt, 1, 11)) continue;
                hunt.Until(h => h.Mind.IsTied == HuntTied.Lies, 9);
                lay++;
                var off = hunt.Mind.Way!.Feet - at;
                var room = new Vector2(Math.Max(Math.Abs(off.X) - 0.5f, 0), Math.Max(Math.Abs(off.Z) - 0.5f, 0)).Length();
                if (room < HuntNumbers.BodyWide) told.Add(FormattableString.Invariant($"turn {turn}, {aside} m aside: the tree is {room:0.0} m from her"));
            }
        Assert.True(lay >= 6 && told.Count == 0, $"she lay {lay} times\n{string.Join('\n', told)}");
    }

    [Fact]
    public void TheWinchesChooseDryGroundWhenALakeIsInTheWay()
    {
        static FakeHunt Down(Func<Vector3, bool> wet)
        {
            var (hunt, earth) = Up(1);
            Awake(hunt, 0);
            Assert.True(Holds(hunt, 0));
            earth.Wet = wet;
            Assert.True(Holds(hunt, 1, 11));
            hunt.Until(h => h.Mind.IsTied == HuntTied.Lies, 9);
            Assert.Equal(HuntTied.Lies, hunt.Mind.IsTied);
            return hunt;
        }

        var wouldLie = Down(static _ => false).Mind.Way!.Feet;
        bool Lake(Vector3 at) => DragonPrey.Flat(at - wouldLie) < 4;
        var dry = Down(Lake);
        Assert.False(Lake(dry.Mind.Way!.Feet));
        Assert.DoesNotContain(dry.Flown, step => step.Part == HuntPart.Torn && step.Feet.Y < 1 && Lake(step.Feet));
    }

    [Fact]
    public void ASeatOutsideTheHerdAlsoKeepsThePlayerOffTheThrower()
    {
        var (hunt, _) = Up(1);
        var thrower = Awake(hunt, 0);
        hunt.Put(FakeHunt.Ada, thrower.Foot);
        hunt.Step();
        // The saddle list in a visitor does not include a wild mount being tamed.
        hunt.Seated = FakeHunt.Ada;
        Assert.False(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        hunt.Seated = default;
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        hunt.Seated = FakeHunt.Ada;
        hunt.Step();
        Assert.True(thrower.Who.IsNone);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void TwoBoltsInOneStepOnlyBringHerDownOnce(double step)
    {
        var (hunt, _) = Up(1);
        var first = Awake(hunt, 0);
        var second = Awake(hunt, 1);
        hunt.Put(FakeHunt.Ada, first.Foot);
        hunt.Put(FakeHunt.Bo, second.Foot);
        foreach (var player in s_at) hunt.Hunters[player] = hunt.Hunters[player] with { Rolls = true };
        hunt.Step();
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Ada, 0));
        Assert.True(hunt.Mind.TakesThrower(FakeHunt.Bo, 1));
        hunt.Until(h => h.Mind.Throwers.All(t => t.Does == ThrowerDoes.Loaded && Vector3.Distance(Middle(h), t.Pivot) < 36), 35);
        // She crosses both lines while the two shots are on the way to the server.
        hunt.Steps(step, Math.Min(step, DragonNumbers.MovesMost));
        foreach (var t in hunt.Mind.Throwers)
        {
            Assert.Equal(s_at[t.Index], t.Who);
            var way = Vector3.Normalize(Middle(hunt) - t.Pivot);
            Assert.True(hunt.Mind.Shoots(t.Who, way, Vector3.Distance(Middle(hunt), t.Pivot) / ChainNumbers.BoltFast));
            Assert.False(hunt.Mind.Shoots(t.Who, way, 0));
        }
        hunt.Step();
        Assert.Equal(HuntTied.Taut, hunt.Mind.IsTied);
        Assert.All(hunt.Mind.Throwers, t => Assert.Equal(ChainDoes.Taut, t.Chain));
        Assert.Equal(2, hunt.Replies.Count);
        foreach (var player in s_at) Assert.Contains((player, new HarpoonReply(HarpoonCame.Hit)), hunt.Replies);
        hunt.Until(h => h.Mind.IsTied == HuntTied.Lies, 16);
        Assert.Equal(HuntTied.Lies, hunt.Mind.IsTied);
        Assert.Single(hunt.Signs, s => s.Sign.What == DragonDoes.Crashes);
        var bound = hunt.Clock;
        hunt.Until(h => h.Mind.IsTied == HuntTied.Frees, 24);
        Assert.Equal(HuntTied.Frees, hunt.Mind.IsTied);
        Assert.InRange(hunt.Clock - bound, ChainNumbers.LiesFor - 0.001, ChainNumbers.LiesFor * 2 + step);
        hunt.Until(h => h.Mind.IsTied == HuntTied.None, 8);
        Assert.Equal(HuntTied.None, hunt.Mind.IsTied);
    }

    [Fact]
    public void WhoeverIsHitOrGoneLetsGoOfIt()
    {
        var (hunt, _) = Up(4);
        var thrower = Awake(hunt, 1);
        void Takes()
        {
            hunt.Put(FakeHunt.Bo, thrower.Foot);
            hunt.Step();
            Assert.True(hunt.Mind.TakesThrower(FakeHunt.Bo, 1));
        }
        Takes();
        // One each, and one player for each.
        hunt.Put(FakeHunt.Ada, thrower.Foot);
        hunt.Step();
        Assert.False(hunt.Mind.TakesThrower(FakeHunt.Ada, 1));
        Assert.False(hunt.Mind.TakesThrower(FakeHunt.Bo, 0));
        hunt.Mind.Lands(new(FakeHunt.Bo, HuntBlow.Slam, 0.2) { Throws = HuntThrow.Shoves, Way = Vector3.UnitZ });
        hunt.For(0.1);
        Assert.True(thrower.Who.IsNone && thrower.Does == ThrowerDoes.Stands);
        hunt.For(1);
        Takes();
        hunt.Until(h => thrower.Does == ThrowerDoes.Loaded, 2);
        hunt.Hunters.Remove(FakeHunt.Bo);
        hunt.For(0.1);
        // It stays loaded for whoever comes next.
        Assert.True(thrower.Who.IsNone && thrower.Does == ThrowerDoes.Loaded);
        Takes();
        Assert.Equal(ThrowerDoes.Loaded, thrower.Does);
        hunt.Mind.LetsGoOfThrower(FakeHunt.Bo);
        Assert.True(thrower.Who.IsNone);
    }

    [Theory]
    [InlineData(nameof(HuntTied.One))]
    [InlineData(nameof(HuntTied.Taut))]
    [InlineData(nameof(HuntTied.Falls))]
    [InlineData(nameof(HuntTied.Lies))]
    [InlineData(nameof(HuntTied.Frees))]
    public void HoweverItEndsNothingStays(string tied)
    {
        var when = Enum.Parse<HuntTied>(tied);
        foreach (var how in (int[])[0, 1, 2])
        {
            FakeHunt? hunt = null;
            for (ulong seed = 1; hunt is null && seed <= 8; seed++)
            {
                var (one, _) = Up(seed);
                Awake(one, 0);
                if (Holds(one, 0) && (when == HuntTied.One || Holds(one, 1, 11))) hunt = one;
            }
            hunt!.Until(h => h.Mind.IsTied == when, 20);
            switch (how)
            {
                // An admin ends it, or the mod stops.
                case 0:
                    hunt.Mind.Stop();
                    break;
                // Everybody has left.
                case 1:
                    hunt.Hunters.Clear();
                    hunt.Until(h => h.Mind.Over, 400);
                    break;
                // The throwers are gone, posts and all.
                default:
                    hunt.Armed = false;
                    // In the air she is free at once; on the ground she gets up first.
                    hunt.For(when is HuntTied.One or HuntTied.Taut ? 0.2 : 8);
                    Assert.Empty(hunt.Mind.Throwers);
                    Assert.Equal(HuntTied.None, hunt.Mind.IsTied);
                    hunt.Armed = true;
                    hunt.Until(HuntStage.Loose, 100);
                    hunt.For(4);
                    Assert.All(hunt.Mind.Throwers, t => Assert.Equal((ThrowerDoes.Sleeps, ChainDoes.None), (t.Does, t.Chain)));
                    continue;
            }
            Assert.Equal(HuntTied.None, hunt.Mind.IsTied);
            Assert.All(hunt.Mind.Throwers, t => Assert.True(t.Who.IsNone && t.Bolt is null && t.Chain is ChainDoes.None or ChainDoes.Drops && t.Does is ThrowerDoes.Sleeps or ThrowerDoes.Folds, $"{when} {how}: {t.Does} {t.Chain}"));
        }
    }

    /// <summary>A whole fight in which two of them go to the throwers each time, and never miss.</summary>
    private static (double[] Parts, double[] Aloft, HuntStage Ends, int Down, int Hits) Whole(int players, ulong seed, bool harpoons)
    {
        const double step = 1 / 30.0;
        var (party, damage, down, was, aloft) = (HuntLengthTests.Party(players), HuntPace.Damage(players), 0, false, new double[3]);
        var full = HuntNumbers.Strength(players, new()).Vukahs * HuntPace.Vukah;
        void Each(FakeHunt hunt)
        {
            var mind = hunt.Mind;
            if (mind.Stage == HuntStage.Up) aloft[mind.Part] += step;
            if (!harpoons) return;
            hunt.Armed = true;
            for (var i = 0; mind.Stage == HuntStage.Up && i < mind.Throwers.Count; i++)
            {
                var (thrower, one) = (mind.Throwers[i], party[i]);
                if (hunt.Clock < one.Lies) continue;
                if (thrower.MayBeTaken || thrower.Who == one.Who) hunt.Put(one.Who, thrower.Foot);
                if (thrower.MayBeTaken) mind.TakesThrower(one.Who, i);
                if (thrower.Does == ThrowerDoes.Loaded && thrower.Who == one.Who && (Middle(hunt) - thrower.Pivot).Length() < ChainNumbers.BoltFar - 6) mind.Shoots(one.Who, Leads(hunt, thrower), Late);
            }
            if (mind.IsBound && !was) down++;
            was = mind.IsBound;
            // Bound she lies in front of all of them, and each does to her what they do on the ground.
            if (was && (int)(hunt.Clock / 0.7) != (int)((hunt.Clock - step) / 0.7))
                foreach (var one in party) hunt.Hit(one.Who, damage[mind.Part] * 0.7 / full);
        }
        var fight = HuntReviewTests.Fights(seed, 2700, step, new FakeEarth(), () => party, each: Each, damage: damage);
        return (fight.Parts, aloft, fight.Hunt.Mind.Stage, down, party.Sum(static p => p.Hits.Count(static h => !h.Hit.Lingers)));
    }

    /// <summary>
    /// The best there is: nobody ever misses, and she is torn down both times. Then most of her time in the air falls away, and that is what they have earned; on the ground she needs nearly as many blows as without. She has twice
    /// the health she had before there were harpoons (HuntNumbers.Vukahs), so it is still far longer than it was then.
    /// </summary>
    [Theory, InlineData(2), InlineData(4)]
    public void PullingHerDownEachTimeSavesHerTimeInTheAirAndLittleElse(int players)
    {
        var all = (from seed in Enumerable.Range(1, 2) from harpoons in new[] { false, true } select (Seed: (ulong)seed, Harpoons: harpoons)).AsParallel().WithDegreeOfParallelism(4)
            .Select(one => (one.Seed, one.Harpoons, Fight: Whole(players, one.Seed, one.Harpoons))).ToList();
        var told = string.Join('\n', all.Select(r => FormattableString.Invariant(
            $"{players} players, seed {r.Seed}, {(r.Harpoons ? "harpoons" : "without")}: {r.Fight.Parts[0]:0} / {r.Fight.Parts[1]:0} / {r.Fight.Parts[2]:0} = {r.Fight.Parts.Sum():0} s, of it up {r.Fight.Aloft[1]:0} and {r.Fight.Aloft[2]:0} s, ends {r.Fight.Ends}, down {r.Fight.Down} times, {r.Fight.Hits} hits on them")));
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        var (with, without) = (OnTheGround(true), OnTheGround(false));
        Assert.True(all.All(r => r.Fight.Ends == HuntStage.Dazed) && all.Where(r => r.Harpoons).All(r => r.Fight.Down == 2) && with / without is > 0.88 and < 1.05, told);

        double OnTheGround(bool harpoons) => all.Where(r => r.Harpoons == harpoons).Average(static r => r.Fight.Parts.Sum() - r.Fight.Aloft.Sum());
    }

    [Fact]
    public void WithoutThrowersHerTimeInTheAirIsAsItWas()
    {
        var (with, _) = Up(5);
        var (without, _) = HuntAirTests.Up(5);
        without.Put(FakeHunt.Cy, without.Beside(14, 22));
        without.Dry = true;
        foreach (var hunt in (FakeHunt[])[with, without]) hunt.Until(HuntStage.Loose, 100);
        Assert.Equal(without.Clock, with.Clock, 6);
        Assert.Equal(without.Feet, with.Feet);
        Assert.Empty(without.Mind.Throwers);
        Assert.DoesNotContain(without.Signs, s => s.Sign.What == DragonDoes.Harpoon);
    }

    [Fact]
    public void ABoltGoesToWhatIsInTheMiddleOfTheView()
    {
        foreach (var looks in (Vector3[])[new(0, 0.4f, 1), new(1, 0.8f, -0.3f), new(-1, -0.1f, 0.2f), new(0.1f, 3, 0.1f)])
        {
            var way = Vector3.Normalize(looks);
            var bolt = ChainBolt.Shot(default, way);
            Assert.Equal(1, bolt.Way.Length(), 3);
            Assert.True(Vector3.Dot(bolt.Way, way) > 0.99f, $"{looks} {bolt.Way}");
            // Half a second to the end of its reach, and it falls less than a metre on it.
            Assert.InRange(bolt.At(0.52).Length(), ChainNumbers.BoltFar - 1.5, ChainNumbers.BoltFar + 1.5);
        }
    }

    // Controlled constant-speed crossings fill the slower end of the range. The picture is
    // sometimes 50 ms younger or older than the server estimates. Only her pose is scripted.
    [Theory]
    [InlineData(0)]
    [InlineData(80)]
    [InlineData(200)]
    public void CenteredCrossingsWithUncertainPictureAge(int ping)
    {
        foreach (var speed in new[] { 14, 18, 21, 25 })
        foreach (var side in new[] { -1, 1 })
        foreach (var far in new[] { 22, 42 })
        {
            var (hunt, _) = Up(2);
            var t = Stands(hunt, FakeHunt.Ada, side > 0 ? 1 : 0);
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Rolls = true };
            hunt.Until(_ => t.Does == ThrowerDoes.Loaded, 5);
            var goes = Vector3.UnitX * (side * speed);
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, side * MathF.PI / 2);
            var seen = new Vector3(0, 14, far) - goes * 0.3f;
            var late = ping / 1000.0 + ChainNumbers.LateDrawn;
            void At(int step) => hunt.Crossing(t.Pivot + seen + goes * (float)(late + side * 0.05 + step * hunt.StepLasts), turn);
            for (var step = -14; step <= 0; step++) At(step);
            var look = HarpoonLead.Of(Vector3.UnitY, seen, turn, goes).Looks!.Value;
            Assert.Equal(HarpoonReach.Holds, HarpoonLead.Of(look, seen, turn, goes).Reach);
            Assert.True(hunt.Mind.Shoots(FakeHunt.Ada, look, late));
            for (var step = 1; step <= 18 && t.Bolt is not null; step++) At(step);
            Assert.Equal((FakeHunt.Ada, new HarpoonReply(HarpoonCame.Hit)), Assert.Single(hunt.Replies));
        }
    }

    // The click is when the displayed ring is centered. Model the network by feeding the real
    // server a direction found on the earlier, interpolated client timeline. No future samples.
    [Theory]
    [InlineData(0)]
    [InlineData(80)]
    [InlineData(160)]
    [InlineData(200)]
    [InlineData(400)]
    public void CenteredShotsOnDelayedPasses(int ping)
    {
        const double frame = 1.0 / 60;
        var trip = ping / 1000.0;
        var (tried, hit, nearEnd, missedEnd, fastest, slowest) = (0, 0, 0, 0, 0f, 100f);
        List<string> misses = [];
        for (ulong seed = 1; seed <= 24; seed++)
        for (var index = 0; index < 2; index++)
        {
            var (hunt, _) = Up(seed, 1 + (int)(seed % 2));
            var t = Stands(hunt, FakeHunt.Ada, index);
            hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Rolls = true };
            var skip = (int)((seed * 17 + (ulong)index * 31) % 58);
            for (var end = hunt.Clock + 39; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Up; hunt.Step())
            {
                if (t.Does != ThrowerDoes.Loaded || t.Who != FakeHunt.Ada) continue;
                // Age of what the shooter saw as of receipt. DrawnSlots gives root velocity,
                // including the turn of the root about the point she turns around.
                var stamp = hunt.Clock - trip - 0.10 - frame;
                (Vector3 Feet, Quaternion Turn) Root(double at)
                {
                    var k = hunt.Flown.FindLastIndex(f => f.At + hunt.StepLasts <= at);
                    var (a, b) = (hunt.Flown[k], hunt.Flown[k + 1]);
                    var w = (float)((at - hunt.StepLasts - a.At) / (b.At - a.At));
                    return (Vector3.Lerp(a.Feet, b.Feet, w), Quaternion.Slerp(a.Attitude, b.Attitude, w));
                }
                var root = Root(stamp);
                var goes = (root.Feet - Root(stamp - 0.1).Feet) / 0.1f;
                if (goes.Length() is < 14 or > 25) continue;
                var her = root.Feet + Vector3.Transform(DragonNumbers.Turns, root.Turn) + goes * (float)frame - t.Pivot;
                var lead = HarpoonLead.Of(Vector3.UnitY, her, root.Turn, goes);
                if (lead.Looks is not { } look || lead.Reach == HarpoonReach.TooFar || skip-- > 0) continue;
                var centered = HarpoonLead.Of(look, her, root.Turn, goes);
                tried++;
                fastest = Math.Max(fastest, goes.Length());
                slowest = Math.Min(slowest, goes.Length());
                if (lead.Metres >= 45) nearEnd++;
                Assert.True(hunt.Mind.Shoots(FakeHunt.Ada, look, trip + ChainNumbers.LateDrawn));
                hunt.Until(_ => t.Bolt is null, 1);
                if (t.Does == ThrowerDoes.Holds) hit++;
                else
                {
                    if (lead.Metres >= 45) missedEnd++;
                    misses.Add($"{seed}/{index} {lead.Metres:0.0} m {centered.Reach} {t.Past.Off:0.0} off, {t.Past.Far:0.0} far, {hunt.Mind.InTheAir}");
                }
                break;
            }
        }
        var line = $"{ping} ms RTT: {hit}/{tried}, of which {nearEnd - missedEnd}/{nearEnd} at 45 m+, {slowest:0.00} to {fastest:0.00} m/s. {string.Join(", ", misses)}";
        TestContext.Current.TestOutputHelper?.WriteLine(line);
        Assert.True(tried >= 40 && hit == tried, line);
    }
}
