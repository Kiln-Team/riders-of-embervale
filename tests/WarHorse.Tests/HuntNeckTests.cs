using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Between the reach of her jaws and that of her wings nobody is safe either: whoever fights her beside her neck, standing, running to and fro or going round her, is hit all the same.</summary>
public sealed class HuntNeckTests
{
    public enum Keeps { Stands, ToAndFro, Circles }

    [Theory]
    [InlineData(Keeps.Stands, 6, 14)]
    [InlineData(Keeps.ToAndFro, 8, 22)]
    [InlineData(Keeps.Circles, 6, 12)]
    public void BesideHerNeckIsNoSafePlace(Keeps keeps, double usual, double most)
    {
        List<string> told = [];
        List<double> waited = [];
        var (worst, blows, all) = (0.0, 0, 0.0);
        foreach (var right in (float[])[-6, -4.5f, -3, 3, 4.5f, 6])
            foreach (var ahead in (float[])[4, 5.5f, 7])
            {
                if (keeps == Keeps.Circles && (ahead > 4 || right < 0)) continue;
                Dictionary<HuntBlow, (int Begun, int Lands)> which = [];
                var (longest, hits, struck, minutes) = Waits(keeps, right, ahead, 3, which, waited, told);
                (worst, blows, all) = (Math.Max(worst, longest), blows + struck, all + minutes);
                told.Add($"{right:0.0} aside {ahead:0.0} ahead: longest {longest:0.0} s, {hits / minutes:0.0} hits a minute; {string.Join(' ', which.OrderByDescending(w => w.Value.Begun).Select(w => $"{w.Key} {w.Value.Lands}/{w.Value.Begun}"))}");
            }
        waited.Sort();
        var often = waited[waited.Count * 9 / 10];
        var text = $"{keeps}, {blows / all:0.0} blows a minute, longest {worst:0.0} s, nine of ten {often:0.0}, half {waited[waited.Count / 2]:0.0}\n{string.Join('\n', told)}";
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        // Whoever never stops running to and fro gets past many of them.
        Assert.True(often <= usual && worst <= most, text);
    }

    /// <summary>A minute for each seed, alone with her at one place in her own axes. The longest they were there, on their feet, without one of her blows landing on them; the seconds in which they lie or run back don't count, nor those in which she is in the air.</summary>
    internal static (double Longest, int Hits, int Blows, double Minutes) Waits(Keeps keeps, float right, float ahead, ulong seeds, Dictionary<HuntBlow, (int Begun, int Lands)>? which = null, List<double>? waited = null, List<string>? told = null)
    {
        var (longest, hits, blows, all) = (0.0, 0, 0, 0.0);
        for (ulong seed = 1; seed <= seeds; seed++)
        {
            EntityId who = new(31);
            var hunt = HuntLooseTests.Loose(seed, null, true, (who, right, ahead));
            var (began, last, lies, there) = (hunt.Clock, HuntBlow.None, 0.0, 0.0);
            var (far, first) = (new Vector2(right, ahead).Length(), Math.Atan2(right, ahead));
            var side = 1.0;
            // People see where she has turned to a third of a second later.
            Queue<Vector3> seen = [];
            List<string> did = [];
            while (hunt.Clock < began + 60 && hunt.Mind.Stage == HuntStage.Loose)
            {
                var leaps = hunt.Mind.Way!.Part == HuntPart.Leaps;
                var now = hunt.Clock - began;
                seen.Enqueue(keeps switch
                {
                    // Two metres to and fro along her neck, as fast as one runs.
                    Keeps.ToAndFro => hunt.Beside(right, ahead + 2 * (float)Math.Sin(now * 2.5)),
                    Keeps.Circles => hunt.Beside(far * (float)Math.Sin(first + now * 5 / far), far * (float)Math.Cos(first + now * 5 / far)),
                    _ => hunt.Beside(right, ahead),
                });
                var place = seen.Count > 9 ? seen.Dequeue() : seen.Peek();
                if (hunt.Clock >= lies)
                {
                    var at = hunt.Hunters[who].At;
                    var way = (place - at) with { Y = 0 };
                    // Whoever stands there goes on only when she has turned well away from them.
                    side = keeps != Keeps.Stands || way.Length() > 2.5f ? 1 : way.Length() < 0.6f ? 0 : side;
                    if (side > 0 && way.Length() > 0.05f) hunt.Put(who, (at + way * Math.Min(1, 6.5f / 30 / way.Length())) with { Y = 0 });
                    if (way.Length() <= 2.5f && !leaps) longest = Math.Max(longest, there += 1 / 30.0);
                    if ((int)(hunt.Clock * 30) % 18 == 0) hunt.Hit(who, 0.0002);
                }
                var harmed = hunt.Harmed.Count;
                hunt.Step();
                all += 1 / 30.0;
                if (hunt.Mind.Blow != last && hunt.Mind.Blow != HuntBlow.None)
                {
                    blows++;
                    did.Add($"{now:0.0} {hunt.Mind.Blow}");
                    if (which is not null) which[hunt.Mind.Blow] = which.GetValueOrDefault(hunt.Mind.Blow) is var w ? (w.Begun + 1, w.Lands) : default;
                }
                last = hunt.Mind.Blow;
                foreach (var (_, harm) in hunt.Harmed.Skip(harmed).Where(h => !h.Harm.Lingers || h.Harm.Blow == HuntBlow.Belly && h.Harm.Share >= HuntNumbers.CloudTakes / 2).ToArray())
                {
                    if (there > 12) told?.Add($"  {there:0.0} s until {now:0.0}: {string.Join(", ", did.TakeLast(9))}");
                    if (harm.Lingers)
                    {
                        // Whoever stands in the fire under her is hurt, too.
                        there = 0;
                        continue;
                    }
                    if (which is not null) which[harm.Blow] = which.GetValueOrDefault(harm.Blow) is var w ? (w.Begun, w.Lands + 1) : default;
                    waited?.Add(there);
                    (hits, there, lies) = (hits + 1, 0, hunt.Clock + HuntThrows.Up(harm.Throws));
                    var flies = harm.Throws switch { HuntThrow.Far => HuntThrows.Far, HuntThrow.Near => HuntThrows.Near, _ => 0 };
                    if (flies > 0) hunt.Put(who, hunt.Hunters[who].At + harm.Way * flies);
                }
            }
        }
        return (longest, hits, blows, all / 60);
    }
}
