// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeHunt
{
    /// <summary>The players' mounts.</summary>
    internal Dictionary<EntityId, HuntMount> Stable { get; } = [];
    internal List<(double At, HuntKnock Knock)> Knocked { get; } = [];
    public IReadOnlyList<HuntMount> Mounts() => [.. Stable.Values];
    public void Lands(in HuntKnock knock)
    {
        Assert.Contains(knock.Mount, Stable.Keys);
        Assert.True(knock.Way == default || Math.Abs(knock.Way.Length() - 1) < 0.001f && knock.Way.Y == 0, $"{knock}");
        Knocked.Add((Clock, knock));
    }
}

/// <summary>Her blows on what the players ride.</summary>
public sealed class HuntMountsTests
{
    private static readonly EntityId s_horse = new(2048), s_other = new(2049);
    private static string M(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>High in the saddle, over the feet of what carries them.</summary>
    private static void Sit(FakeHunt hunt, EntityId rider, EntityId mount, Vector3 at, bool flies = false)
    {
        hunt.Hunters[rider] = new(rider, "", at + 1.3f * Vector3.UnitY) { Horse = mount, Flies = flies };
        hunt.Stable[mount] = new(mount, at) { Owner = rider, Rider = rider, Flies = flies };
    }

    /// <summary>Beside her in one place after another on a horse, for a minute, whole or in her rage.</summary>
    private static FakeHunt Rides(ulong seed, double step, bool rages, Func<HuntHit, HuntThrow> becomes)
    {
        var hunt = HuntLooseTests.Loose(step, seed, null, true, (FakeHunt.Ada, 4, -2));
        if (rages)
        {
            HuntRotationTests.IsAt(hunt, 0.38);
            hunt.Until(h => h.Mind.Rages, 20);
            hunt.Harmed.Clear();
        }
        hunt.Becomes = becomes;
        (float Right, float Ahead)[] places = [(4, -2), (0.5f, 7), (-5, 1), (1, -6), (9, 14)];
        for (var began = hunt.Clock; hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
        {
            var (right, ahead) = places[(int)((hunt.Clock - began) / 6) % places.Length];
            if (hunt.Mind.Way!.Part != HuntPart.Leaps) Sit(hunt, FakeHunt.Ada, s_horse, hunt.Beside(right, ahead) with { Y = 0 });
        }
        return hunt;
    }

    /// <summary>Whatever reaches the one reaches the other, in the same moment, and nothing gets either of them twice: a wing, a slam's wave under a rider who sits high above it, fire, what lies there and burns on.</summary>
    [Theory]
    [InlineData(0.02)]
    [InlineData(1 / 30.0)]
    [InlineData(0.08)]
    [InlineData(0.15)]
    public void EachBlowGetsTheRiderOnceAndTheMountOnce(double step)
    {
        HashSet<HuntBlow> blows = [];
        var (all, fire) = (0, 0);
        foreach (var rages in (bool[])[false, true])
            for (ulong seed = 1; seed <= 4; seed++)
            {
                // The saddle lets go of nobody here, so none of them ever lies there and is spared.
                var hunt = Rides(seed, step, rages, static _ => HuntThrow.None);
                string Told(IEnumerable<(double At, HuntBlow Blow, bool Lingers)> them) => string.Join(", ", them.Select(h => $"{h.Blow} {M(h.At)}"));
                var began = hunt.Harmed.Count > 0 ? hunt.Harmed[0].At : 0;
                var rider = hunt.Harmed.Where(h => !Up(h.Harm.Blow)).Select(h => (h.At, h.Harm.Blow, h.Harm.Lingers)).ToArray();
                var mount = hunt.Knocked.Where(k => k.At >= began - 0.001 && !Up(k.Knock.Blow)).Select(k => (k.At, k.Knock.Blow, k.Knock.Lingers)).ToArray();
                // Between a throw and the game's word that it threw nobody the rider counts as thrown, for two steps: only fire gets at them then, and less of it. A mount never does.
                bool Lies(double at) => hunt.Harmed.Any(h => h.Harm.Throws >= HuntThrow.Down && at > h.At - 0.001 && at <= h.At + 2 * step + 0.001);
                var missed = mount.Except(rider).Where(m => !Lies(m.At)).ToArray();
                Assert.True(missed.Length == 0, $"seed {seed}{(rages ? " in her rage" : "")}, only the mount: {Told(missed)}");
                Assert.True(!rider.Except(mount).Any(), $"seed {seed}{(rages ? " in her rage" : "")}, only the rider: {Told(rider.Except(mount))}");
                // And as much of it, before anybody's armor.
                foreach (var (at, harm) in hunt.Harmed.Where(h => !Up(h.Harm.Blow) && !(h.Harm.Lingers && Lies(h.At))))
                    Assert.Contains(hunt.Knocked, k => k.At == at && k.Knock.Blow == harm.Blow && Math.Abs(k.Knock.Share - harm.Share) < 1e-9);
                foreach (var same in mount.Where(m => !m.Lingers).GroupBy(m => m.Blow))
                    Assert.All(same.Zip(same.Skip(1)), two => Assert.True(two.Second.At - two.First.At > 0.3 || two.First.Blow is HuntBlow.Spit or HuntBlow.Rains or HuntBlow.Rocks or HuntBlow.Line, $"{two.First.Blow} twice, {M(two.First.At)} and {M(two.Second.At)}"));
                blows.UnionWith(mount.Select(m => m.Blow));
                (all, fire) = (all + mount.Count(m => !m.Lingers), fire + mount.Count(m => m.Lingers));
            }
        TestContext.Current.TestOutputHelper?.WriteLine($"{all} blows, {fire} times fire that burns on: {string.Join(' ', blows.Order())}");
        Assert.True(all >= 60 && fire >= 10 && blows.Count >= 10, $"{all} {fire} {string.Join(' ', blows.Order())}");

        // Her blows from the air belong to HuntMind.Air.cs.
        static bool Up(HuntBlow blow) => blow is HuntBlow.Storm or HuntBlow.Climbs or HuntBlow.Bombs;
    }

    /// <summary>Under the net her heaves as she struggles and as each rope gives reach a ridden mount and one standing alone there, once each, as they reach a rider.</summary>
    [Fact]
    public void UnderTheNetHerHeavesGetTheRiderAndTheMountOnce()
    {
        const float by = DragonNumbers.MadeAt;
        var flying = new EntityId(2050);
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        var began = hunt.Clock;
        hunt.Hunters.Clear();
        // Right flank: mounted pair and a flying mount. Left flank: mount standing alone, its owner out of reach.
        Sit(hunt, FakeHunt.Ada, s_horse, hunt.Beside(4.5f * by, 2 * by));
        hunt.Put(FakeHunt.Bo, hunt.Beside(0, -35));
        hunt.Stable[s_other] = new(s_other, hunt.Beside(-4.5f * by, 2 * by)) { Owner = FakeHunt.Bo };
        hunt.Stable[flying] = new(flying, hunt.Beside(4.5f * by, 2 * by)) { Owner = FakeHunt.Bo, Flies = true };
        hunt.Until(HuntStage.Fights, 9);

        var first = began + HuntClips.NetFalls.Seconds;
        var rider = Assert.Single(hunt.Harmed);
        Assert.Equal((FakeHunt.Ada, HuntBlow.Treads, HuntNumbers.HeaveTakes), (rider.Harm.Who, rider.Harm.Blow, rider.Harm.Share));
        Assert.InRange(rider.At - first, 0.7 - 0.08, 0.7 + 0.08);
        var ridden = Assert.Single(hunt.Knocked, k => k.Knock.Mount == s_horse);
        Assert.Equal((rider.At, HuntBlow.Treads, HuntNumbers.HeaveTakes, default(Vector3), false), (ridden.At, ridden.Knock.Blow, ridden.Knock.Share, ridden.Knock.Way, ridden.Knock.Lingers));
        // The third heave comes a second after the second one: the mount alone is hit once too.
        var alone = Assert.Single(hunt.Knocked, k => k.Knock.Mount == s_other);
        Assert.Equal((HuntBlow.Treads, HuntNumbers.HeaveTakes, default(Vector3), false), (alone.Knock.Blow, alone.Knock.Share, alone.Knock.Way, alone.Knock.Lingers));
        Assert.InRange(alone.At - first, 3.28 - 0.08, 3.28 + 0.08);
        Assert.DoesNotContain(hunt.Knocked, k => k.Knock.Mount == flying);

        // As each rope gives in turn: left flank first, then right flank.
        foreach (var (count, side) in ((int, float)[])[(1, -4.5f), (2, 4.5f)])
        {
            hunt.Harmed.Clear();
            hunt.Knocked.Clear();
            // Wait out of reach of her blows until the rope starts giving.
            Sit(hunt, FakeHunt.Ada, s_horse, hunt.Beside(0, -35));
            hunt.Stable[s_other] = new(s_other, hunt.Beside(side * by, 2 * by)) { Owner = FakeHunt.Bo };
            hunt.Stable[flying] = new(flying, hunt.Beside(side * by, 2 * by)) { Owner = FakeHunt.Bo, Flies = true };
            hunt.Until(h => h.Signs.Count(s => s.Sign.What == DragonDoes.NetTears) == count, 12);
            Sit(hunt, FakeHunt.Ada, s_horse, hunt.Beside(side * by, 2 * by));
            hunt.For(0.5);

            var gave = Assert.Single(hunt.Harmed);
            Assert.Equal((FakeHunt.Ada, HuntBlow.Treads, HuntNumbers.HeaveTakes), (gave.Harm.Who, gave.Harm.Blow, gave.Harm.Share));
            var mount = Assert.Single(hunt.Knocked, k => k.Knock.Mount == s_horse);
            Assert.Equal((gave.At, HuntBlow.Treads, HuntNumbers.HeaveTakes, default(Vector3), false), (mount.At, mount.Knock.Blow, mount.Knock.Share, mount.Knock.Way, mount.Knock.Lingers));
            var standing = Assert.Single(hunt.Knocked, k => k.Knock.Mount == s_other);
            Assert.Equal((gave.At, HuntBlow.Treads, HuntNumbers.HeaveTakes, default(Vector3), false), (standing.At, standing.Knock.Blow, standing.Knock.Share, standing.Knock.Way, standing.Knock.Lingers));
            Assert.DoesNotContain(hunt.Knocked, k => k.Knock.Mount == flying);
        }
    }

    /// <summary>
    /// Whoever is thrown is spared until they stand again, and the horse stands where the next blow comes down: it is spared as long. It was hit again in every fourth throw, and one blow and the next within
    /// three seconds took all of a whole horse's health.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhileItsRiderLiesThereTheHorseIsSparedToo(bool rages)
    {
        var throws = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var hunt = HuntLooseTests.Loose(1 / 30.0, seed, null, true, (FakeHunt.Ada, 4, -2));
            if (rages)
            {
                HuntRotationTests.IsAt(hunt, 0.38);
                hunt.Until(h => h.Mind.Rages, 20);
            }
            hunt.Harmed.Clear();
            hunt.Knocked.Clear();
            (float Right, float Ahead)[] places = [(4, -2), (0.5f, 7), (-5, 1), (1, -6), (9, 14), (0, 12)];
            var (off, left, sits) = (double.MinValue, default(Vector3), false);
            HashSet<double> rode = [];
            for (var began = hunt.Clock; hunt.Clock < began + 90 && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
            {
                if (hunt.Harmed.LastOrDefault(IsThrown) is { At: > 0 } hit && hit.At > off && hunt.Stable.TryGetValue(s_horse, out var stands))
                {
                    (off, left) = (hit.At, stands.At);
                    // Not back in the saddle yet when the next one threw them: then the horse stood there by itself, and is no longer spared for them.
                    if (sits) rode.Add(hit.At);
                }
                if (hunt.Clock - off < 3)
                {
                    sits = false;
                    // They lie some way off, and the horse stands where it stood.
                    hunt.Put(FakeHunt.Ada, left + new Vector3(6, 0, 0));
                    hunt.Stable[s_horse] = new(s_horse, left) { Owner = FakeHunt.Ada };
                    continue;
                }
                var (right, ahead) = places[(int)((hunt.Clock - began) / 6) % places.Length];
                if (hunt.Mind.Way!.Part == HuntPart.Leaps) continue;
                Sit(hunt, FakeHunt.Ada, s_horse, hunt.Beside(right, ahead) with { Y = 0 });
                sits = true;
            }
            foreach (var (at, harm) in hunt.Harmed.Where(h => IsThrown(h) && rode.Contains(h.At)))
            {
                throws++;
                Assert.DoesNotContain(hunt.Knocked, k => !k.Knock.Lingers && k.At > at + 0.001 && k.At < at + HuntThrows.Up(harm.Throws));
            }
        }
        Assert.True(throws >= 60, $"{throws}");

        static bool IsThrown((double At, HuntHit Harm) hit) => !hit.Harm.Lingers && hit.Harm.Throws >= HuntThrow.Down;
    }

    /// <summary>A horse that stands there with nobody on it changes nothing in what she does, wherever it stands; and what happens to reach it hurts it.</summary>
    [Theory]
    [InlineData(1 / 30.0)]
    [InlineData(0.1)]
    public void AMountWithNobodyOnItDrawsNothing(double step)
    {
        var knocked = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var with = Fights(seed, true);
            var without = Fights(seed, false);
            Assert.Equal(without.Signs, with.Signs);
            Assert.Equal(without.Flown.Select(f => f.Feet), with.Flown.Select(f => f.Feet));
            Assert.Equal(without.Harmed, with.Harmed);
            knocked += with.Knocked.Count;
        }
        Assert.True(knocked >= 20, $"{knocked}");

        FakeHunt Fights(ulong seed, bool horses)
        {
            var hunt = HuntLooseTests.Loose(step, seed, null, true, (FakeHunt.Ada, 4, -2), (FakeHunt.Bo, -9, 12));
            for (var began = hunt.Clock; hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
            {
                if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(FakeHunt.Ada, hunt.Beside(4, -2) with { Y = 0 });
                if (!horses) continue;
                hunt.Stable[s_horse] = new(s_horse, hunt.Beside(0, 6) with { Y = 0 }) { Owner = FakeHunt.Ada };
                hunt.Stable[s_other] = new(s_other, hunt.Beside(-3, -5) with { Y = 0 }) { Owner = FakeHunt.Bo };
            }
            return hunt;
        }
    }

    /// <summary>Whom she never hurts has nothing to fear for their horse: a beginner, one at their base, all of them where the server says so. Nor does one whose owner nobody can tell.</summary>
    [Fact]
    public void WhatBelongsToSomebodySheSparesIsSparedToo()
    {
        Assert.True(Knocks(new(FakeHunt.Bo, "", default), static m => m) >= 5);
        Assert.Equal(0, Knocks(new(FakeHunt.Bo, "", default) { Level = 3 }, static m => m));
        Assert.Equal(0, Knocks(new(FakeHunt.Bo, "", default) { FromFirstSpawn = 100 }, static m => m));
        Assert.Equal(0, Knocks(new(FakeHunt.Bo, "", default), static m => m with { AtBase = true }));
        Assert.Equal(0, Knocks(new(FakeHunt.Bo, "", default), static m => m with { Up = false }));
        Assert.Equal(0, Knocks(new(FakeHunt.Bo, "", default), static m => m with { Owner = EntityId.None }));
        // Its owner has fallen, or is at home: the horse still stands before her.
        Assert.True(Knocks(new(FakeHunt.Bo, "", default) { Up = false }, static m => m) >= 5);
        Assert.True(Knocks(new(FakeHunt.Bo, "", default) { AtBase = true }, static m => m) >= 5);

        static int Knocks(DragonVisitor owner, Func<HuntMount, HuntMount> made)
        {
            var hunt = HuntLooseTests.Loose(1 / 30.0, 2, null, true, (FakeHunt.Ada, 4, -2));
            hunt.Hunters[FakeHunt.Bo] = owner with { At = hunt.Beside(0, 45) with { Y = 0 } };
            for (var began = hunt.Clock; hunt.Clock < began + 45 && hunt.Mind.Stage == HuntStage.Loose; hunt.Step())
            {
                if (hunt.Mind.Way!.Part != HuntPart.Leaps) hunt.Put(FakeHunt.Ada, hunt.Beside(4, -2) with { Y = 0 });
                hunt.Stable[s_horse] = made(new(s_horse, hunt.Beside(3, -3) with { Y = 0 }) { Owner = FakeHunt.Bo });
            }
            return hunt.Knocked.Count(k => !k.Knock.Lingers);
        }
    }

    /// <summary>What throws a player shoves a mount, and nothing else does; one in the air stays where it is, and so does one with no ground behind it.</summary>
    [Fact]
    public void WhatThrowsItsRiderOnlyShovesTheMount()
    {
        var (shoved, stood) = (0, 0);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var hunt = Rides(seed, 1 / 30.0, false, static _ => HuntThrow.None);
            foreach (var (at, knock) in hunt.Knocked)
            {
                var hits = hunt.Harmed.Where(h => Math.Abs(h.At - at) < 0.001 && h.Harm.Blow == knock.Blow).Select(h => h.Harm).ToArray();
                if (hits is not [var hit, ..] || hit.Lingers != knock.Lingers) continue;
                if (knock.Way != default) shoved++;
                else stood++;
                // Somebody who has just stood up is only pushed; what they sit on isn't asked how it feels.
                if (hit.Throws < HuntThrow.Down) continue;
                Assert.True(knock.Way == default || Vector3.Dot(knock.Way, hit.Way) > 0.999f, $"{knock} {hit}");
            }
            Assert.All(hunt.Knocked.Where(k => k.Knock.Lingers), k => Assert.Equal(default, k.Knock.Way));
        }
        Assert.True(shoved >= 20 && stood >= 5, $"{shoved} {stood}");

        var up = HuntLooseTests.Loose(1 / 30.0, 3, null, true, (FakeHunt.Ada, 4, -2));
        for (var began = up.Clock; up.Clock < began + 60 && up.Mind.Stage == HuntStage.Loose; up.Step())
            if (up.Mind.Way!.Part != HuntPart.Leaps) Sit(up, FakeHunt.Ada, s_horse, up.Beside(4, -2) with { Y = 0.8f }, flies: true);
        Assert.NotEmpty(up.Knocked);
        Assert.All(up.Knocked, k => Assert.Equal(default, k.Knock.Way));
    }

    /// <summary>The storm's wind blows at a horse that stands there without its rider as at anybody, and no blow of it hits the horse. In the ring of fire it burns, once every half second, as whoever stands there does.</summary>
    [Fact]
    public void TheStormAndItsRingGetAHorseWithNobodyOnIt()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed, 2);
            hunt.Until(h => h.Signs.Any(s => s.Sign is { What: DragonDoes.Storm, Phase: DragonPhase.Sign }), 90);
            var under = hunt.Signs.Last(s => s.Sign.What == DragonDoes.Storm).Sign.At;
            var (open, fire) = (HuntStormTests.OpenOn(hunt, under, 9), HuntStormTests.OpenOn(hunt, under, HuntNumbers.StormRing));
            // Whose they are stands in the ring themself, and nobody sits on either.
            hunt.Hunters.Clear();
            hunt.Put(FakeHunt.Ada, fire);
            hunt.Stable[s_horse] = new(s_horse, open) { Owner = FakeHunt.Ada };
            hunt.Stable[s_other] = new(s_other, fire) { Owner = FakeHunt.Ada };
            hunt.Harmed.Clear();
            hunt.Knocked.Clear();
            hunt.Until(h => h.Mind.InTheAir is not (HuntUp.Nears or HuntUp.Hangs), 15);
            Assert.DoesNotContain(hunt.Knocked, k => k.Knock.Blow == HuntBlow.Storm && (k.Knock.Mount == s_horse || !k.Knock.Lingers));
            Assert.Equal((1f, 1f), (hunt.Blows.First(b => b.Who == s_horse).Blown!.Share.To, hunt.Blows.First(b => b.Who == s_other).Blown!.Share.To));
            var burns = hunt.Knocked.Where(k => k.Knock.Mount == s_other && k.Knock.Lingers).ToList();
            Assert.True(burns.Count >= 4, $"seed {seed}: {burns.Count}");
            Assert.All(burns.Zip(burns.Skip(1)), two => Assert.True(two.Second.At - two.First.At >= HuntNumbers.PoolEvery - 0.05, $"seed {seed}: {two}"));
            // A quarter of what whoever stands there loses: nobody leads it away.
            Assert.All(burns, b => Assert.InRange(b.Knock.Share, HuntNumbers.PoolTakes * HuntHarm.Alone - 1e-9, HuntNumbers.PoolTakes * HuntHarm.Alone * (1 + HuntNumbers.AngerTakes) + 1e-9));
            Assert.All(burns, b => Assert.Equal(default, b.Knock.Way));
        }
    }

    /// <summary>In the air herself she flies through whoever is in her way on a pegasus: once through them, and once through what carries them, however long they stay in it.</summary>
    [Fact]
    public void InTheAirSheRamsThePegasusOnceToo()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.ComesRound, 30).For(0.1);
            hunt.Harmed.Clear();
            for (var i = 0; i < 85; i++)
            {
                var at = hunt.Feet + Vector3.Transform(DragonNumbers.Turns + new Vector3(6, 0, 0), hunt.Now!.Value.Attitude);
                hunt.Put(FakeHunt.Ada, at);
                hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Flies = true };
                hunt.Stable[s_horse] = new(s_horse, at - 0.8f * Vector3.UnitY) { Owner = FakeHunt.Ada, Rider = FakeHunt.Ada, Flies = true };
                hunt.Step();
            }
            Assert.Equal(HuntBlow.Rams, Assert.Single(hunt.Harmed, h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers).Harm.Blow);
            Assert.Equal(HuntBlow.Rams, Assert.Single(hunt.Knocked, k => !k.Knock.Lingers).Knock.Blow);
        }
    }

    /// <summary>As much as somebody in weaker armor loses of theirs: half as much again as in the best. Better armor of its own leaves more of it, and only what is meant to kill does.</summary>
    [Fact]
    public void AMountLosesWhatSomebodyInWeakerArmorWould()
    {
        // The armor in which a player gets half as much again.
        var points = HuntHarm.BestAgainstBlows * (HuntHarm.Bare - HuntHarm.Mounts) / (HuntHarm.Bare - 1);
        foreach (var share in (double[])[0.05, 0.12, 0.35, 0.5])
            foreach (var hurts in (double[])[0.65, 1, 1.4])
                Assert.Equal(HuntHarm.Takes(share, points, false, hurts), HuntHarm.OnMount(share, hurts, 1), 6);
        Assert.Equal(0.35 * 1.5 / 1.25, HuntHarm.OnMount(0.35, 1, 1 / 1.25), 6);
        // One hard blow isn't meant to kill, whatever it stands there in.
        Assert.Equal(HuntHarm.Most, HuntHarm.OnMount(0.7, 1.4, 1.25));
        Assert.Equal(1, HuntHarm.OnMount(HuntHarm.Deadly, 1, 1));
        Assert.Equal(0, HuntHarm.OnMount(0.35, 1, 0));
    }

    /// <summary>What throws takes them out of the saddle first; what a guard may hold doesn't before the game has said that it didn't.</summary>
    [Theory]
    [InlineData(HuntThrow.None, false, false, false)]
    [InlineData(HuntThrow.Shoves, false, false, false)]
    [InlineData(HuntThrow.Down, false, false, true)]
    [InlineData(HuntThrow.Near, true, false, true)]
    [InlineData(HuntThrow.Far, true, true, false)]
    [InlineData(HuntThrow.Far, false, true, true)]
    public void WhatThrowsTakesThemOutOfTheSaddleFirst(object how, bool blocks, bool guards, bool first) =>
        Assert.Equal(first, HuntUnseats.First(new(FakeHunt.Ada, HuntBlow.SwipeLeft, 0.3) { Throws = (HuntThrow)how, Blocks = blocks }, guards));

    /// <summary>What a guard leaves of a whole swipe still throws somebody on foot. In the saddle it doesn't: whoever holds one stays on.</summary>
    [Fact]
    public void AGuardThatHoldsKeepsThemInTheSaddle()
    {
        Assert.Equal(HuntThrow.Near, HuntHarm.Behind(HuntThrow.Far));
        Assert.All(Enum.GetValues<HuntThrow>(), how =>
        {
            Assert.False(HuntUnseats.After(how, true));
            Assert.Equal(how >= HuntThrow.Down, HuntUnseats.After(how, false));
        });
    }

    /// <summary>The game moves what hits a rider to their horse first, if the horse can be hit by it. A dragon is on none of the sides that pets fight: what she does to a rider stays theirs, and the horse gets
    /// its own part from her. On another side it would get both.</summary>
    [Fact]
    public void HerBlowsOnARiderAreNotMovedToTheHorse()
    {
        var bodies = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.json")), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
        var sides = Sides(bodies).ToArray();
        Assert.NotEmpty(sides);
        Assert.All(sides, side => Assert.DoesNotContain(Enum.Parse<Faction>(side), PetTargetPolicy.DefaultHostileFactions));

        static IEnumerable<string> Sides(JsonNode? node) => node switch
        {
            JsonObject one => one.SelectMany(p => p.Key == "faction" ? [(string)p.Value!] : Sides(p.Value)),
            JsonArray all => all.SelectMany(Sides),
            _ => [],
        };
    }
}

/// <summary>What such a blow does to a mount and to whoever sits on it.</summary>
public sealed class SaddleStruckTests
{
    private static readonly CharacterKey s_owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId s_rider = new(16), s_horse = new(2048), s_dragon = new(3);
    private readonly FakeWorld _world = new() { SeatBody = s_horse };
    private readonly SaddleCoordinator _saddle;
    private ulong _step;

    public SaddleStruckTests()
    {
        _world.Characters[s_rider] = s_owner;
        _world.Places[s_horse] = new(0, 0, 0);
        _world.SetHealth(s_horse, 1000, 1000);
        _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!);
        _saddle.Offer(new HorseBody(s_horse, s_owner, default, Liveries.Default));
    }

    private void Tick(int steps = 1)
    {
        for (var i = 0; i < steps; i++) _saddle.Tick(new SaddleTick(++_step, 1 / 30.0));
    }

    private void Ride()
    {
        _world.Press(s_rider, s_horse);
        _world.SeatAll();
        Tick();
        Assert.Equal(s_rider, _saddle.RiderOf(s_horse));
    }

    private double Struck(double share, Vector3 way = default) => _saddle.Struck(s_horse, s_dragon, through => HuntHarm.OnMount(share, 1, through), way, true);

    [Fact]
    public void ItGoesStraightFromItsHealthAndNoHitIsMade()
    {
        Assert.Equal(0.3, Struck(0.2), 6);
        Assert.Equal(700, _world.Healths[s_horse].Current);
        // A server that makes its horses twice as tough: half of it.
        _world.Rules.HealthFactor = 2;
        Assert.Equal(0.15, Struck(0.2), 6);
        Assert.Equal(550, _world.Healths[s_horse].Current);
        Assert.Empty(_world.Forwarded);
        // Somebody's who isn't there.
        Assert.Equal(0, _saddle.Struck(new(99), s_dragon, _ => 1, default, true));
    }

    /// <summary>What it wears counts as against everybody: by the same table.</summary>
    [Fact]
    public void ItsOwnArmorCounts()
    {
        _saddle.Withdraw(s_horse);
        var bare = new HorseBody(s_horse, s_owner, default, Liveries.Default, Worn: new Worn(null));
        _saddle.Offer(bare);
        var none = Struck(0.2);
        Assert.Equal(0.3 / bare.Toughness(_world.Rules), none, 6);
        bare.Worn!.Armor = "t7";
        Assert.True(Struck(0.2) is var best && best < none * 0.75, $"{best} {none}");
    }

    /// <summary>With nothing left it falls as from any other death, and nothing is done to one that lies there.</summary>
    [Fact]
    public void OneThatDiesDiesAsAlways()
    {
        Ride();
        Assert.Equal(1, Struck(HuntHarm.Deadly, Vector3.UnitX));
        Assert.True(_world.IsHorseDead(s_horse));
        Assert.Equal(0, Struck(0.3, Vector3.UnitX));
        _saddle.HorseFell(s_horse);
        Tick(30);
        Assert.Equal(0, _saddle.RideCount);
        Assert.Empty(_world.Shoves);
    }

    /// <summary>They come off right where they are and in that step, nobody looks for a place beside the horse and nobody gets down; and the horse is there for them again.</summary>
    [Fact]
    public void WhoeverIsThrownIsOffAtOnce()
    {
        Ride();
        var before = _world.LetGoCalls;
        Assert.Equal(new ThrownOff(1, false), _saddle.ThrowsOff(s_rider, s_dragon));
        Assert.Equal((before + 1, 0), (_world.LetGoCalls, _saddle.RideCount));
        Tick(3);
        Assert.Equal(before + 1, _world.LetGoCalls);
        Assert.Empty(_world.Told);
        Assert.Contains(s_horse, _world.Prompts.Keys);
        Assert.Null(_saddle.ThrowsOff(s_rider, s_dragon));
    }

    /// <summary>The seat doesn't let go of anybody while a move of theirs is on its way: it is asked again in each step.</summary>
    [Fact]
    public void TheSeatIsAskedUntilItLetsGo()
    {
        Ride();
        _world.EndAnswer = (RideStatus.Active, RideReason.None);
        Assert.NotNull(_saddle.ThrowsOff(s_rider, s_dragon));
        Tick(4);
        Assert.Equal(1, _saddle.RideCount);
        _world.EndAnswer = (RideStatus.Ended, RideReason.Voluntary);
        Tick();
        Assert.Equal(0, _saddle.RideCount);
        Assert.Equal(_world.LetGoCalls, _world.EndCalls);
    }

    /// <summary>Another mod keeps them in the saddle: then they have taken the blow there, and nothing throws them off a minute later, when nothing hits them.</summary>
    [Fact]
    public void WhomTheSeatKeepsIsNotThrownOffLater()
    {
        Ride();
        _world.EndAnswer = (RideStatus.Active, RideReason.None);
        Assert.NotNull(_saddle.ThrowsOff(s_rider, s_dragon));
        Tick(30);
        var asked = _world.LetGoCalls;
        _world.EndAnswer = (RideStatus.Ended, RideReason.Voluntary);
        Tick(60);
        Assert.Equal((1, asked), (_saddle.RideCount, _world.LetGoCalls));
        // The next one does.
        Assert.NotNull(_saddle.ThrowsOff(s_rider, s_dragon));
        Assert.Equal(0, _saddle.RideCount);
    }

    /// <summary>It really goes: a step or two that way, on its feet again within the second, and then nobody holds it any more. A speed alone that is written to it moves nothing: on a real server it stood there as if nothing had been.</summary>
    [Fact]
    public void ItGoesAStepOrTwoAndStandsThere()
    {
        Struck(0.1, Vector3.UnitX);
        Tick(30);
        var one = Assert.Single(_world.Shoves);
        Assert.Equal((s_horse, 1, true, false), (one.Horse, one.Jumps, one.Free, one.InAir));
        Assert.InRange(one.At.X, 1.2f, 2.2f);
        Assert.Equal(0, one.At.Y, 3);
        Assert.InRange(one.Highest, 0.1, 0.5);
    }

    [Fact]
    public void WhatCantJumpGoesAStep()
    {
        _world.CanJump = false;
        Struck(0.1, -Vector3.UnitZ);
        Tick(30);
        var one = Assert.Single(_world.Shoves);
        Assert.Equal((0, true, 0.0), (one.Jumps, one.Free, one.Highest));
        Assert.InRange(one.At.Y, -1.2f, -0.4f);
    }

    /// <summary>It is shoved once nobody sits on it: a ridden one goes as its reins say.</summary>
    [Fact]
    public void ItIsShovedOnlyWithNobodyOnIt()
    {
        // Her blow only pushed the rider: they ride on, and so does it.
        Ride();
        Struck(0.1, Vector3.UnitX);
        Tick(60);
        Assert.Empty(_world.Shoves);
        Struck(0.1, -Vector3.UnitZ);
        _saddle.ThrowsOff(s_rider, s_dragon);
        Tick(30);
        Assert.InRange(Assert.Single(_world.Shoves).At.Y, -2.2f, -1.2f);
    }

    /// <summary>Whoever gets on has it to themselves at once, and so has whatever else takes it; and two blows in one moment are one shove.</summary>
    [Fact]
    public void WhoeverGetsOnHasIt()
    {
        Struck(0.05, Vector3.UnitX);
        Struck(0.05, Vector3.UnitX);
        Tick(4);
        var one = Assert.Single(_world.Shoves);
        Assert.False(one.Free);
        Ride();
        Assert.True(one.Free);

        _saddle.ThrowsOff(s_rider, s_dragon);
        Struck(0.05, Vector3.UnitX);
        Tick(4);
        _world.Shoves[^1].Taken = true;
        Tick();
        Assert.Equal((2, true), (_world.Shoves.Count, _world.Shoves[^1].Free));
        Struck(0.05, Vector3.UnitX);
        Tick(4);
        _saddle.Withdraw(s_horse);
        Tick();
        Assert.True(_world.Shoves[^1].Free);
    }
}
