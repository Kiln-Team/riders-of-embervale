using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Whoever is in the air near her: on a glider, on a pegasus.</summary>
public sealed class HuntFlyerTests(ITestOutputHelper output)
{
    private static readonly HuntBlow[] s_upwards = [HuntBlow.SnapUp, HuntBlow.Gust, HuntBlow.Spit];

    private static void Fly(FakeHunt hunt, EntityId who, Vector3 at)
    {
        hunt.Put(who, at);
        hunt.Hunters[who] = hunt.Hunters[who] with { Flies = true };
    }

    /// <summary>Round and round her in the air, alone or while somebody fights her on the ground: again and again she gets at them, and nothing that goes low over the ground does.</summary>
    [Theory]
    [InlineData(10, 6, 9, false)]
    [InlineData(10, 6, 9, true)]
    [InlineData(13, 11, 8, true)]
    [InlineData(7, 8, 6, true)]
    [InlineData(12, 9, -10, true)]
    public void WhoeverFliesRoundHerIsBeatenDown(float far, float high, float fast, bool others)
    {
        var (answers, hits, longest) = (0, 0, 0.0);
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, far, 0), (FakeHunt.Bo, 2, 9));
            if (!others) hunt.Hunters.Remove(FakeHunt.Bo);
            var (began, turns, last, blow) = (hunt.Clock, 0.0, hunt.Clock, HuntBlow.None);
            while (hunt.Clock < began + 60)
            {
                turns += fast / far / 30;
                var feet = hunt.Mind.Way!.Feet;
                Fly(hunt, FakeHunt.Ada, feet with { Y = 0 } + new Vector3(far * (float)Math.Sin(turns), high, far * (float)Math.Cos(turns)));
                if (others) hunt.Put(FakeHunt.Bo, hunt.Beside(2, 9) is var before && (before - hunt.Hunters[FakeHunt.Bo].At).Length() > 6 ? hunt.Hunters[FakeHunt.Bo].At + Vector3.Normalize(before - hunt.Hunters[FakeHunt.Bo].At) * 5 / 30 : hunt.Hunters[FakeHunt.Bo].At);
                hunt.Step();
                if (hunt.Mind.Blow != blow && s_upwards.Contains(hunt.Mind.Blow))
                {
                    answers++;
                    (longest, last) = (Math.Max(longest, hunt.Clock - last), hunt.Clock);
                }
                blow = hunt.Mind.Blow;
            }
            longest = Math.Max(longest, hunt.Clock - last);
            var harmed = hunt.Harmed.Where(h => h.Harm.Who == FakeHunt.Ada).ToList();
            hits += harmed.Count;
            Assert.All(harmed, h => Assert.Contains(h.Harm.Blow, high > 4 ? s_upwards : [.. s_upwards, h.Harm.Blow]));
            // Down with them; but from high up nobody falls to their death.
            Assert.All(harmed, h => Assert.True(high > HuntFlyers.DownFrom ? h.Harm.Throws <= HuntThrow.Shoves : h.Harm.Throws <= HuntThrow.Down, $"{h}"));
        }
        var told = $"{answers} answers in 6 minutes, {hits} of them hit, longest without one {longest:0.0} s";
        Assert.True(answers >= 18 && hits >= 0.4 * answers && longest < 35, told);
    }

    /// <summary>Somebody hangs in the air behind her, where they think neither jaws nor wings get to.</summary>
    [Theory]
    [InlineData(0, -9, 7)]
    [InlineData(-9, -3, 9)]
    [InlineData(11, 2, 5)]
    public void SheTurnsToWhoeverHangsThere(float right, float ahead, float high)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, right, ahead), (FakeHunt.Bo, 2, 9));
            var at = hunt.Hunters[FakeHunt.Ada].At + Vector3.UnitY * high;
            var began = hunt.Clock;
            while (!hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Ada) && hunt.Clock < began + 40)
            {
                Fly(hunt, FakeHunt.Ada, at);
                hunt.Step();
            }
            Assert.True(hunt.Clock - began < 16, $"seed {seed}: {hunt.Clock - began:0.0} s; {string.Join(' ', hunt.Played.Where(p => p.At > began).Select(p => $"{p.At - began:0.0} {p.Clip.Shown}"))}");
        }
    }

    /// <summary>Right over her nose: her jaws, and only where they shut.</summary>
    [Fact]
    public void HerJawsShutOverHer()
    {
        Assert.True(HuntStroke.Reaches(HuntBlow.SnapUp, new(0, 6.7f, 3.5f)));
        Assert.True(HuntStroke.Reaches(HuntBlow.SnapUp, new(1, 7.6f, 4.5f)));
        Assert.False(HuntStroke.Reaches(HuntBlow.SnapUp, new(0, 3, 3.5f)));
        Assert.False(HuntStroke.Reaches(HuntBlow.SnapUp, new(0, 6.7f, 7)));
        var snapped = 0;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 0, 3.5f));
            var began = hunt.Clock;
            while (hunt.Clock < began + 12 && hunt.Harmed.Count == 0)
            {
                Fly(hunt, FakeHunt.Ada, hunt.Beside(0, 3.5f) + Vector3.UnitY * 6.7f);
                hunt.Step();
            }
            if (hunt.Harmed.Any(h => h.Harm.Blow == HuntBlow.SnapUp)) snapped++;
        }
        Assert.True(snapped >= 6, $"{snapped} of 8");
    }

    /// <summary>In the air herself she flies through whoever is in her way, once; whoever keeps away from her and from her fire is left alone.</summary>
    [Fact]
    public void InTheAirSheFliesThroughWhoeverIsInHerWay()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.ComesRound, 30).For(0.1);
            hunt.Harmed.Clear();
            // Before her nose and off to her side, along with her.
            for (var i = 0; i < 85; i++)
            {
                var wing = Vector3.Transform(new Vector3(6, 0, 0), hunt.Now!.Value.Attitude);
                Fly(hunt, FakeHunt.Ada, hunt.Feet + Vector3.Transform(DragonNumbers.Turns, hunt.Now!.Value.Attitude) + wing);
                Fly(hunt, FakeHunt.Bo, hunt.Feet + 4 * wing);
                hunt.Step();
            }
            var hit = Assert.Single(hunt.Harmed, h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers);
            Assert.DoesNotContain(hunt.Harmed, h => h.Harm is { Blow: HuntBlow.Rams, Who: var who } && who != FakeHunt.Ada);
            Assert.Equal(HuntBlow.Rams, hit.Harm.Blow);
        }
    }

    // -------------------------------------------------------------------------------------------- on a dragon of their own

    private static void Ride(FakeHunt hunt, EntityId who, Vector3 at, bool dragon = true)
    {
        Fly(hunt, who, at);
        hunt.Hunters[who] = hunt.Hunters[who] with { Dragon = dragon ? new(4096) : EntityId.None };
    }

    /// <summary>Over her and back again as fast as a dragon flies: her gobs come down where they are then, and whoever turns aside once they can see it is out of it.</summary>
    [Theory]
    [InlineData(24, 14)]
    [InlineData(35, 14)]
    [InlineData(35, 30)]
    [InlineData(56, 20)]
    public void HerGobsMeetWhoeverFliesTheirOwnDragon(float fast, float high)
    {
        var (gobs, met, hits, thrown) = (0, 0, 0, 0);
        // Straight over the clearing, so far beyond it, and straight back: five seconds in one go at least.
        var end = Math.Max(80, 2.5 * fast);
        Vector3 At(double t) => new(3, high, (float)(end - Math.Abs(t * fast % (4 * end) - 2 * end)));
        double Way(double t) => Math.Floor(t * fast / (2 * end));
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 0, 60));
            var (began, heard, open) = (hunt.Clock, hunt.Signs.Count, new List<(double From, double At, Vector3 To)>());
            for (; hunt.Clock < began + 60; heard = hunt.Signs.Count)
            {
                Ride(hunt, FakeHunt.Ada, At(hunt.Clock - began));
                hunt.Step();
                foreach (var (at, sign) in hunt.Signs.Skip(heard).Where(s => s.Sign is { What: DragonDoes.Spit, Phase: DragonPhase.Sign })) open.Add((at, at + sign.Seconds, sign.At));
            }
            foreach (var (from, when, to) in open.Where(o => o.At < hunt.Clock))
            {
                // Whoever turns round while it flies gets out of it, and right after that she doesn't know yet how they fly.
                if (Way(from - began - 1) != Way(when - began)) continue;
                gobs++;
                if ((At(when - began) - to).Length() < HuntLump.Gob.Wide) met++;
            }
            hits += hunt.Harmed.Count(h => h.Harm is { Who: var who, Blow: HuntBlow.Spit or HuntBlow.Rains } && who == FakeHunt.Ada);
            thrown += hunt.Harmed.Count(h => h.Harm.Who == FakeHunt.Ada && h.Harm.Throws > HuntThrow.Shoves);
        }
        output.WriteLine($"{fast} m/s, {high} m up: {gobs} gobs, {met} of them right at them, {hits} hits, {thrown} throws");
        Assert.True(gobs >= 8 && met >= 0.7 * gobs && hits >= 5, $"{gobs} gobs, {met} met them, {hits} hits");
        Assert.Equal(0, thrown);
    }

    /// <summary>High up or far off, where a glider has nothing to fear, whoever burns her from the back of their own dragon still gets an answer.</summary>
    [Theory]
    [InlineData(20, 55)]
    [InlineData(-60, 45)]
    [InlineData(75, 20)]
    public void NoPlaceInTheAirIsSafeOnADragon(float ahead, float high)
    {
        var (answered, plain) = (0, 0);
        foreach (var dragon in (bool[])[true, false])
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var hunt = HuntLooseTests.Loose(seed, null, true, (FakeHunt.Ada, 0, ahead));
                var at = hunt.Hunters[FakeHunt.Ada].At + Vector3.UnitY * high;
                for (var (end, next) = (hunt.Clock + 40, hunt.Clock); hunt.Clock < end && !hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Ada);)
                {
                    Ride(hunt, FakeHunt.Ada, at, dragon);
                    if (hunt.Clock >= next)
                    {
                        next += 2;
                        hunt.Hit(FakeHunt.Ada, 0.002);
                    }
                    hunt.Step();
                }
                if (!hunt.Harmed.Any(h => h.Harm.Who == FakeHunt.Ada)) continue;
                if (dragon) answered++;
                else plain++;
            }
        output.WriteLine($"{ahead} m ahead, {high} m up: {answered} of 4 on a dragon, {plain} of 4 on a glider");
        Assert.Equal(4, answered);
    }

    /// <summary>Their fire gets more than twice as far as anything of hers. From where she can't answer it does nothing to her, in the air or from the ground, and after a moment they read that they have to come closer: once, not at every hit.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void FromFartherThanSheCanAnswerTheirFireDoesNothing(bool flies)
    {
        var hunt = HuntLooseTests.Loose(1, null, true, (FakeHunt.Ada, 0, 60), (FakeHunt.Bo, 4, 12));
        // So far from her feet as they are now.
        void Burns(float far, double lasts, bool nothing)
        {
            for (var (end, next) = (hunt.Clock + lasts, hunt.Clock); hunt.Clock < end; hunt.Step())
            {
                var off = new Vector3(0, flies ? 20 : 0, 0);
                Ride(hunt, FakeHunt.Ada, hunt.Feet + off + Vector3.UnitZ * MathF.Sqrt(far * far - off.Y * off.Y));
                hunt.Hunters[FakeHunt.Ada] = hunt.Hunters[FakeHunt.Ada] with { Flies = flies };
                hunt.Mind.Tick(0);
                if (hunt.Clock < next) continue;
                next += 0.25;
                var (was, took) = (hunt.Health, hunt.Hit(FakeHunt.Ada, 0.001));
                Assert.Equal(nothing, took == 0);
                Assert.Equal(nothing, hunt.Health == was);
            }
        }
        int Told() => hunt.News.Count(n => n == (HuntNews.TooFar, FakeHunt.Ada));

        Burns(HuntFlyers.DragonsTo - 3, 4, nothing: false);
        Assert.Equal(0, Told());
        // On the way to her at full speed they are out there for a moment only: nobody has to be told of that.
        Burns(HuntFlyers.DragonsTo + 8, 2, nothing: true);
        Assert.Equal(0, Told());
        Burns(HuntFlyers.DragonsTo + 8, 8, nothing: true);
        Assert.Equal(1, Told());
        Assert.DoesNotContain(hunt.News, n => n.News == HuntNews.TooFar && n.Who != FakeHunt.Ada);
        // What she still burns with from a hit that counted counts as well.
        hunt.Lingers = true;
        Burns(HuntFlyers.DragonsTo + 40, 1, nothing: false);
        hunt.Lingers = false;
        // Whoever stays out there reads it again, much later.
        Burns(HuntFlyers.DragonsTo + 8, HuntFlyers.VainAgain, nothing: true);
        Assert.Equal(2, Told());
    }

    /// <summary>Two dragons don't fly through each other for nothing: what carries them is in her way as well as they are.</summary>
    [Fact]
    public void SheRamsTheDragonThatCarriesThem()
    {
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var (hunt, _) = HuntAirTests.Up(seed);
            hunt.Until(h => h.Mind.InTheAir == HuntUp.ComesRound, 30).For(0.1);
            hunt.Harmed.Clear();
            for (var i = 0; i < 85; i++)
            {
                var wing = Vector3.Transform(new Vector3(6, 0, 0), hunt.Now!.Value.Attitude);
                var middle = hunt.Feet + Vector3.Transform(DragonNumbers.Turns, hunt.Now!.Value.Attitude) + wing;
                Ride(hunt, FakeHunt.Ada, middle + Vector3.UnitY * HuntFlyers.Carrier);
                Ride(hunt, FakeHunt.Bo, middle + Vector3.UnitY * HuntFlyers.Carrier, dragon: false);
                hunt.Step();
            }
            // Once, and first of all; what she throws from the air at whoever flies along beside her is another matter.
            var hit = hunt.Harmed.First(h => h.Harm.Who == FakeHunt.Ada && !h.Harm.Lingers);
            Assert.Equal((HuntBlow.Rams, HuntThrow.Shoves), (hit.Harm.Blow, hit.Harm.Throws));
            Assert.Single(hunt.Harmed, h => h.Harm is { Blow: HuntBlow.Rams, Who: var who } && who == FakeHunt.Ada);
            Assert.DoesNotContain(hunt.Harmed, h => h.Harm is { Blow: HuntBlow.Rams, Who: var who } && who == FakeHunt.Bo);
        }
    }
}
