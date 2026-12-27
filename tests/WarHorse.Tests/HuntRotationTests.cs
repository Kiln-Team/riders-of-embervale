// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The fight as a whole: all of her blows come, each in its part, and what she leaves behind her does what one sees.</summary>
public sealed class HuntRotationTests
{
    private static readonly EntityId s_dee = new(14);
    private static string M(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Four who fight as people do: one before her, beside her neck or under her, one at her side, one behind her, one far away with a bow; and now and then each goes somewhere else.</summary>
    private static Dictionary<HuntBlow, int>[] Fights(ulong seed, double seconds, out double all)
    {
        Dictionary<HuntBlow, int>[] by = [[], [], []];
        all = 0;
        for (var part = 0; part < 3; part++)
        {
            var (right, ahead) = (seed % 3) switch { 0 => (-4.5f, 4.5f), 1 => (0.4f, 2.8f), _ => (0.5f, 7f) };
            (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, right, ahead), (FakeHunt.Bo, -4, -1), (FakeHunt.Cy, 1, -6), (s_dee, 10, 20)];
            var hunt = HuntLooseTests.Loose(seed * 10 + (ulong)part, null, true, stand);
            // Half the fights the other way round.
            if (seed % 2 == 0) stand = [.. stand.Select(s => (s.Who, -s.Right, s.Ahead))];
            IsAt(hunt, part switch { 0 => 0.95, 1 => 0.7, _ => 0.38 });
            WildDice dice = new(seed * 97 + (ulong)part);
            var (last, end) = (HuntBlow.None, hunt.Clock + seconds);
            Dictionary<EntityId, (Vector3 To, double Until)> goes = [];
            for (; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose; all += 1 / 30.0)
            {
                foreach (var (who, aside, on) in stand)
                {
                    if (dice.Whole(1, 240) == 1) goes[who] = (hunt.Feet + Vector3.Transform(Vector3.UnitZ * (float)dice.Between(3, 26), HuntWay.Level((float)dice.Between(0, 360))), hunt.Clock + 4);
                    var to = goes.TryGetValue(who, out var other) && other.Until > hunt.Clock ? other.To : hunt.Beside(aside, on);
                    var way = (to - hunt.Hunters[who].At) with { Y = 0 };
                    if (way.Length() > 0.3f) hunt.Put(who, (hunt.Hunters[who].At + Vector3.Normalize(way) * Math.Min(way.Length(), 6f / 30)) with { Y = 0 });
                    if (dice.Whole(1, 45) == 1) hunt.Hit(who, 0.00002);
                }
                hunt.Step();
                if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None) by[part][hunt.Mind.Blow] = by[part].GetValueOrDefault(hunt.Mind.Blow) + 1;
                last = hunt.Mind.Blow;
            }
        }
        return by;
    }

    [Fact]
    public void EveryBlowOfHersComesInANormalFight()
    {
        Dictionary<HuntBlow, int>[] all = [[], [], []];
        var time = 0.0;
        for (ulong seed = 1; seed <= 36; seed++)
        {
            var one = Fights(seed, 200, out var took);
            time += took;
            for (var part = 0; part < 3; part++)
                foreach (var (blow, n) in one[part]) all[part][blow] = all[part].GetValueOrDefault(blow) + n;
        }
        var told = $"{M(time / 60)} minutes; " + string.Join("; ", all.Select((by, part) => $"part {part + 1}: {string.Join(' ', by.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {b.Value}"))}"));
        TestContext.Current.TestOutputHelper?.WriteLine(told);
        // The one upwards is for flyers (HuntFlyerTests), and her tail falls flat only under the net (HuntTests).
        var every = Enum.GetValues<HuntBlow>().Where(b => HuntStroke.IsGiven(b) && b is not (HuntBlow.SnapUp or HuntBlow.TailSlap)).ToList();
        Assert.DoesNotContain(all, by => by.ContainsKey(HuntBlow.TailSlap));
        // To which side she bites after a stalk is up to the foot she comes down on.
        foreach (var by in all)
            if (by.GetValueOrDefault(HuntBlow.RageLeft) + by.GetValueOrDefault(HuntBlow.RageRight) is > 0 and var bites) by[HuntBlow.RageRight] = by[HuntBlow.RageLeft] = bites;
        // Somebody stands at her one shoulder in one of these fights, and at the other in another: ten minutes each, and both together count.
        foreach (var (left, right) in ((HuntBlow, HuntBlow)[])[(HuntBlow.BiteLeft, HuntBlow.BiteRight), (HuntBlow.ClawLeft, HuntBlow.ClawRight)])
            foreach (var by in all)
                if (by.GetValueOrDefault(left) > 0 && by.GetValueOrDefault(right) > 0) by[left] = by[right] = by[left] + by[right];
        Assert.True(every.All(b => all.Sum(by => by.GetValueOrDefault(b)) >= 6), $"never or hardly ever: {string.Join(' ', every.Where(b => all.Sum(by => by.GetValueOrDefault(b)) < 6))}; {told}");
        foreach (var blow in every)
            for (var part = 0; part < HuntNumbers.ComesIn(blow); part++) Assert.True(!all[part].ContainsKey(blow), $"{blow} in part {part + 1}");
        // What belongs to a part is there often enough to be seen: a line, a rain in the second, both wings at once in the third.
        Assert.True(all[1].GetValueOrDefault(HuntBlow.Line) >= 8 && all[2].GetValueOrDefault(HuntBlow.Line) >= 8 && all[2].GetValueOrDefault(HuntBlow.Rains) >= 12 && all[2].GetValueOrDefault(HuntBlow.SwipeBoth) >= 12, told);
        // And no single one is most of the fight.
        foreach (var by in all) Assert.True(by.Values.Max() <= by.Values.Sum() * 0.2, told);
    }

    /// <summary>What one hardly sees coming takes a fifth at most, however angry she is, throws nobody, and two in a row leave whoever still had a third of their health alive.</summary>
    [Fact]
    public void TwoQuickOnesInARowNeverTakeAThird()
    {
        var (light, pairs) = (0, 0);
        for (ulong seed = 1; seed <= 9; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, -4.5f, 4.5f), (FakeHunt.Cy, 4, -1), (s_dee, 1, -6));
            IsAt(hunt, (seed % 3) switch { 0 => 0.95, 1 => 0.7, _ => 0.38 });
            (EntityId Who, float Right, float Ahead)[] stand = [(FakeHunt.Ada, 0.5f, 6), (FakeHunt.Bo, -4.5f, 4.5f), (FakeHunt.Cy, 4, -1), (s_dee, 1, -6)];
            var seen = hunt.Harmed.Count;
            Dictionary<EntityId, (double At, double Share)> last = [];
            // Long enough for her to be as angry as she gets.
            for (var end = hunt.Clock + HuntNumbers.AngerEvery * 4; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
            {
                foreach (var (who, right, ahead) in stand)
                {
                    var way = (hunt.Beside(right, ahead) - hunt.Hunters[who].At) with { Y = 0 };
                    if (way.Length() > 0.3f) hunt.Put(who, (hunt.Hunters[who].At + Vector3.Normalize(way) * Math.Min(way.Length(), 6f / 30)) with { Y = 0 });
                }
                hunt.Step();
                foreach (var (at, harm) in hunt.Harmed.Skip(seen))
                {
                    if (harm.Lingers) continue;
                    if (!HuntStroke.IsLight(harm.Blow) && harm.Throws != HuntThrow.Nudges)
                    {
                        last.Remove(harm.Who);
                        continue;
                    }
                    light++;
                    Assert.True(harm.Share <= HuntNumbers.LightTakes + 1e-6 && harm.Throws <= HuntThrow.Nudges, $"{harm}");
                    if (last.TryGetValue(harm.Who, out var before) && at - before.At < HuntNumbers.LightIn)
                    {
                        pairs++;
                        Assert.True(before.Share + harm.Share < 1 / 3.0, $"{before} {harm}");
                    }
                    last[harm.Who] = (at, harm.Share);
                }
                seen = hunt.Harmed.Count;
            }
        }
        Assert.True(light > 100 && pairs > 20, $"{light} light ones, {pairs} soon after another");
    }

    /// <summary>Her line of fire runs away from her, and what it has passed bursts a second and a half later: whoever has stepped back into it flies.</summary>
    [Fact]
    public void TheTrenchBurstsAfterHerBreath()
    {
        var hunt = Until(HuntBlow.Line, 0.7, (FakeHunt.Ada, 0, 18));
        List<(double At, float Far)> signs = [], bursts = [];
        var (from, seen) = (hunt.Clock, hunt.Signs.Count);
        var harmed = hunt.Harmed.Count;
        var feet = hunt.Feet;
        while (hunt.Clock < from + 6)
        {
            // Out of it before the fire comes, and back into it a moment after it has gone by there and the ground glows: whoever the jet has just burnt gets nothing more in that second.
            var way = hunt.Mind.Way!;
            var line = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(way.Yaw));
            hunt.Put(FakeHunt.Ada, feet + line * 17 + (signs.Exists(s => s.Far is > 16 and < 18 && hunt.Clock > s.At + 0.3) ? default : new Vector3(line.Z, 0, -line.X) * 9));
            hunt.Step();
            foreach (var sign in hunt.Signs.Skip(seen).Where(s => s.Sign.What == DragonDoes.Erupts)) (sign.Sign.Phase == DragonPhase.Sign ? signs : bursts).Add((sign.At, (float)DragonPrey.Flat(sign.Sign.At - feet)));
            seen = hunt.Signs.Count;
        }
        Assert.Equal(HuntNumbers.Seams, signs.Count);
        Assert.Equal(HuntNumbers.Seams, bursts.Count);
        Assert.Equal(signs.OrderBy(s => s.Far).Select(s => s.Far), signs.Select(s => s.Far));
        Assert.All(signs.Zip(bursts.OrderBy(b => b.At).ThenBy(b => b.Far)), pair => Assert.Equal(HuntNumbers.SeamBursts, pair.Second.At - pair.First.At, 0.05));
        var hit = Assert.Single(hunt.Harmed.Skip(harmed), h => h.Harm.Blow == HuntBlow.Line && h.Harm.Share == HuntNumbers.SeamTakes);
        Assert.Equal(HuntThrow.Near, hit.Harm.Throws);
    }

    /// <summary>Her fire rain comes down on everybody, nowhere without a sign long enough to walk out of it, and never two at the same moment.</summary>
    [Fact]
    public void TheFireRainIsForEverybodyAndCanBeWalkedOutOf()
    {
        var hunt = Until(HuntBlow.Rains, 0.38, (FakeHunt.Ada, 6, 14), (FakeHunt.Bo, -9, 12), (FakeHunt.Cy, 14, -8), (s_dee, -3, 24));
        var from = hunt.Signs.Count;
        var at = hunt.Hunters.ToDictionary(h => h.Key, h => h.Value.At);
        while (hunt.Mind.Blow == HuntBlow.Rains) hunt.Step();
        var signs = hunt.Signs.Skip(from).Where(s => s.Sign.What == DragonDoes.Spit && s.Sign.Phase == DragonPhase.Sign).ToList();
        hunt.For(3.5);
        var bursts = hunt.Signs.Skip(from).Where(s => s.Sign.What == DragonDoes.Spit && s.Sign.Phase == DragonPhase.Now && signs.Any(g => g.Sign.At == s.Sign.At)).ToList();
        Assert.True(signs.Count >= 4 && bursts.Count >= 4, $"{signs.Count} signs, {bursts.Count} bursts");
        Assert.All(signs, s => Assert.True(s.Sign.Seconds >= 1.3, $"{s.Sign.Seconds}"));
        Assert.All(at.Values, there => Assert.Contains(signs, s => DragonPrey.Flat(s.Sign.At - there) < 1.5));
        var times = bursts.Select(b => b.At).Order().ToList();
        Assert.All(times.Zip(times.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 0.2, $"{pair.First} {pair.Second}"));
    }

    /// <summary>Both wings get whoever stands at her sides and nobody at her nose; the wind gets those before her.</summary>
    [Fact]
    public void BothWingsLeaveHerNoseFreeAndTheWindDoesNot()
    {
        for (var side = -180f; side <= 180; side += 5)
            foreach (var far in (float[])[3, 6, 10, 15])
            {
                var off = Vector3.Transform(Vector3.UnitZ * far, HuntWay.Level(side));
                bool Hits(HuntBlow blow) => Enumerable.Range(0, 21).Any(i => HuntStroke.Hits(blow, off, i / 20f));
                Assert.Equal(Math.Abs(side) is >= 45 and <= 150, Hits(HuntBlow.SwipeBoth));
                if (Math.Abs(side) <= 40) Assert.True(Hits(HuntBlow.Gust), $"{side} {far}");
                if (Math.Abs(side) > 110) Assert.False(Hits(HuntBlow.Gust), $"{side} {far}");
            }
    }

    /// <summary>She has so much of her health left, and has been in the air for it.</summary>
    internal static void IsAt(FakeHunt hunt, double health)
    {
        hunt.Health = health;
        if (health <= HuntNumbers.UpAt[0]) hunt.Until(HuntStage.Up).Until(HuntStage.Loose);
    }

    /// <summary>Her fight until that blow begins, with the others round her.</summary>
    private static FakeHunt Until(HuntBlow blow, double health, params (EntityId Who, float Right, float Ahead)[] stand)
    {
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, stand);
            IsAt(hunt, health);
            for (var end = hunt.Clock + 90; hunt.Clock < end && hunt.Mind.Stage == HuntStage.Loose;)
            {
                foreach (var (who, right, ahead) in stand) hunt.Put(who, hunt.Beside(right, ahead) with { Y = 0 });
                hunt.Step();
                if (hunt.Mind.Blow == blow) return hunt;
            }
        }
        throw new InvalidOperationException($"{blow} never came");
    }
}
