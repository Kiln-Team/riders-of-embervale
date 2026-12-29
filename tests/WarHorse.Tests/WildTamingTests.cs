// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How a wild horse is won: trust by food, and holding on while it bucks.</summary>
public sealed class WildTamingTests
{
    private const double Dt = 1 / 30.0;

    private static void Wait(WildBond bond, double seconds, double? metres = 3, bool calm = true)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += 0.25) bond.Tick(0.25, metres, calm);
    }

    /// <summary>Feeds until it lets the player on. Returns the meals.</summary>
    private static int Feed(WildBond bond, double worth)
    {
        Assert.True(bond.Begin(1));
        for (var meals = 1; meals < 20; meals++)
        {
            Assert.Equal(0, bond.Chews);
            bond.Fed(worth);
            Wait(bond, TheWild.Acts.EatHand.Seconds);
            // Somebody who stays with it a little.
            for (var i = 0; i < 40 && !bond.Full && bond.Trust > WildNumbers.FromMeals; i++) Wait(bond, 0.5);
            if (bond.Full) return meals;
        }
        throw new InvalidOperationException("It trusts nobody.");
    }

    [Theory]
    [InlineData(0, 2, 2)]
    [InlineData(1, 2, 2)]
    [InlineData(2, 3, 2)]
    [InlineData(3, 4, 3)]
    [InlineData(4, 5, 4)]
    public void ItTakesMoreThanOneMealAndMoreForABetterHorse(int rarity, int plain, int sweet)
    {
        Assert.Equal(plain, Feed(new WildBond((HorseRarity)rarity), 1));
        Assert.Equal(sweet, Feed(new WildBond((HorseRarity)rarity), 1.5));
    }

    [Fact]
    public void StandingAboutAloneTamesNothing()
    {
        var bond = new WildBond(HorseRarity.Common);
        bond.Begin(1);
        Wait(bond, 100);
        Assert.Equal(0, bond.Trust);
    }

    [Fact]
    public void OneTamerAtATimeAndTheTrustIsTheirsAlone()
    {
        var bond = new WildBond(HorseRarity.Common);
        Assert.False(bond.Begin(0));
        Assert.True(bond.Begin(1));
        bond.Fed(1);
        Assert.False(bond.MayTame(2));
        Assert.False(bond.Begin(2));
        Assert.True(bond.Trust > 0);

        // The first one goes off: after half a minute it is anybody's, but it still knows them.
        Wait(bond, WildNumbers.TamerAway - 1, metres: 60);
        Assert.Equal(1u, bond.Tamer);
        Wait(bond, 1.5, metres: 60);
        Assert.Equal((0u, 1u), (bond.Tamer, bond.Friend));
        var trust = bond.Trust;
        Assert.True(bond.Begin(1));
        Assert.Equal(trust, bond.Trust);
        bond.Tick(0.25, null, true);  // dead
        Assert.True(bond.Begin(2));
        Assert.Equal((2u, 0.0), (bond.Friend, bond.Trust));
    }

    [Fact]
    public void WhoDoesNothingLosesTheirTurnAndWhoStaysAwayIsForgotten()
    {
        var bond = new WildBond(HorseRarity.Rare);
        bond.Begin(1);
        bond.Fed(1);
        Wait(bond, WildNumbers.TamerIdle + 1);
        Assert.Equal((0u, 1u), (bond.Tamer, bond.Friend));

        bond.Begin(1);
        bond.Tick(0.25, null, true);                                                             // dead, or out of the game
        Assert.Equal((0u, 1u), (bond.Tamer, bond.Friend));
        Wait(bond, WildNumbers.Forgets + 1, metres: null);
        Assert.Equal((0u, 0.0), (bond.Friend, bond.Trust));
    }

    /// <summary>The bar can run empty between two throws, by the air: the arrow for the next one goes with it. It stayed on the screen of whoever had lost, all the way to the bank.</summary>
    [Fact]
    public void WhoLosesItBetweenTwoThrowsSeesNoArrowAnyMore()
    {
        var bucking = new Bucking(7, HorseRarity.Common, 1);
        for (var i = 0; i < 1200 && !(bucking is { Phase: BuckPhase.Gathered, Sign: not null }); i++) bucking.Tick(1 / 60.0, default);
        Assert.NotNull(bucking.Sign);
        bucking.Drains(1);
        Assert.Equal(BuckPhase.Fell, bucking.Phase);
        Assert.Null(bucking.Sign);
    }

    [Fact]
    public void AFallTakesHalfTheTrustAndSomeTimeAndNothingElse()
    {
        var bond = new WildBond(HorseRarity.Epic);
        Feed(bond, 1);
        bond.Threw();
        Assert.Equal(WildNumbers.AfterFall, bond.Trust, 1e-6);
        Assert.Equal(100, bond.CalmsIn);
        Assert.Equal(1u, bond.Tamer);
        Wait(bond, 100, metres: 20);
        Assert.Equal(0, bond.CalmsIn, 1e-6);
        Assert.Equal(1u, bond.Tamer);
        bond.Hurt();
        Assert.InRange(bond.Trust, 0.01, 0.06);
        bond.Frightened();
        Assert.True(bond.Trust < 0.02);
    }

    // ----------------------------------------------------------------------------------------------------------- bucking

    /// <summary>A player who sees a sign and answers it after a while. <paramref name="answers"/> says which of the row they get right.</summary>
    private static Bucking Ride(HorseRarity rarity, ulong seed, double reacts, Func<int, bool>? answers = null, double hard = 1, double dt = Dt, bool wrong = false)
    {
        var ride = new Bucking(seed, rarity, hard);
        Queue<(double Due, Vector2 Keys)> coming = new();
        Vector2? last = null;
        var keys = Vector2.Zero;
        var number = -1;
        var now = 0.0;
        while (ride.Phase is not (BuckPhase.Won or BuckPhase.Fell))
        {
            if (ride.Sign != last)
            {
                last = ride.Sign;
                if (last is { } sign)
                {
                    number++;
                    coming.Enqueue((now + reacts, answers?.Invoke(number) ?? true ? sign : wrong ? -sign : Vector2.Zero));
                }
            }
            while (coming.TryPeek(out var next) && next.Due <= now) keys = coming.Dequeue().Keys;
            ride.Tick(dt, keys);
            now += dt;
            Assert.True(now < 60, "It bucks for ever.");
        }
        return ride;
    }

    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void WhoAnswersInTimeWinsEveryHorseAndWhoDoesNothingFalls(int rarity)
    {
        for (ulong seed = 0; seed < 40; seed++)
        {
            // 0.45 s to see it and press, and 0.1 s on the line: slower than the last horses allow without a loss.
            var won = Ride((HorseRarity)rarity, seed, 0.45);
            Assert.Equal((BuckPhase.Won, 1.0), (won.Phase, won.Done));
            Assert.Equal(BuckPhase.Fell, Ride((HorseRarity)rarity, seed, 0.45, _ => false).Phase);
        }
    }

    /// <summary>"Tame without quick keys": each throw is answered for them, whatever their hands do, on every horse, on a hard server and on one that is slow.</summary>
    [Theory]
    [InlineData(0), InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void AnsweredForThemEveryHorseIsWonAndTheyLeanAsAnybodyDoes(int rarity)
    {
        for (ulong seed = 0; seed < 40; seed++)
            foreach (var dt in new[] { 1 / 60.0, Dt, 0.1 })
            {
                var ride = new Bucking(seed, (HorseRarity)rarity, 2) { Answered = true };
                var (hands, leans) = (new Random((int)seed), 0f);
                for (var t = 0.0; ride.Phase is not (BuckPhase.Won or BuckPhase.Fell); t += dt)
                {
                    ride.Tick(dt, new Vector2(hands.Next(-1, 2), hands.Next(-1, 2)));
                    leans = Math.Max(leans, ride.Lean.Length());
                    Assert.True(t < 60, "It bucks for ever.");
                }
                Assert.Equal((BuckPhase.Won, 1.0), (ride.Phase, ride.Grip));
                Assert.Equal(ride.Decided, ride.Rights);
                Assert.True(leans > 0.8, $"they hardly lean: {leans:0.00}");
            }
    }

    /// <summary>Before a sign is there nobody can know what comes: they sit as still as anybody.</summary>
    [Fact]
    public void AnsweredForThemTheyLeanNoSoonerThanTheSign()
    {
        var ride = new Bucking(5, HorseRarity.Common, 1) { Answered = true };
        while (ride.Sign is null)
        {
            ride.Tick(Dt, Vector2.UnitX);
            if (ride.Sign is null) Assert.Equal(Vector2.Zero, ride.Lean);
        }
    }

    /// <summary>The numbers the design gives the owner.</summary>
    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 1)]
    public void AHorseForgivesAFewMistakes(int rarity, int forgives)
    {
        for (ulong seed = 0; seed < 20; seed++)
        {
            Assert.Equal(BuckPhase.Won, Ride((HorseRarity)rarity, seed, 0.3, i => i >= forgives).Phase);
            Assert.Equal(BuckPhase.Fell, Ride((HorseRarity)rarity, seed, 0.3, i => i > forgives).Phase);
        }
    }

    [Fact]
    public void AWrongLeanIsWorseThanNoneAndAHardServerIsHarder()
    {
        double After(bool wrong, double hard)
        {
            var ride = new Bucking(3, HorseRarity.Common, hard);
            while (ride.Phase != BuckPhase.Throwing || ride.Holds is null) ride.Tick(Dt, default);
            var right = Bucking.Against(ride.Now!.Value.Kind)!.Value;
            while (ride.Phase == BuckPhase.Throwing) ride.Tick(Dt, wrong ? -right : default);
            return ride.Grip;
        }
        Assert.Equal(0.64, After(false, 1), 0.02);
        Assert.Equal(1 - 0.36 * 1.3, After(true, 1), 0.03);
        Assert.Equal(1 - 0.36 * 1.3, After(false, 1.3), 0.03);
        Assert.Equal(1 - 0.36 * 0.7, After(false, 0.7), 0.03);
    }

    /// <summary>The rider's screen says of each throw whether they stood it: once, as the lean stops to count, and by what it did to their grip.</summary>
    [Fact]
    public void EachThrowIsDecidedOnce()
    {
        for (ulong seed = 0; seed < 20; seed++)
        {
            // Every third one isn't answered. On this server that costs little.
            var (ride, told) = (new Bucking(seed, HorseRarity.Rare, 0.3), 0);
            while (ride.Phase is not (BuckPhase.Won or BuckPhase.Fell))
            {
                var (at, answers) = (ride.At, ride.At % 3 != 1);
                ride.Tick(Dt, answers ? ride.Sign ?? default : default);
                if (ride.Decided == told) continue;
                Assert.Equal((++told, answers, at), (ride.Decided, ride.Well, told - 1));
                Assert.Null(ride.Sign);
            }
            Assert.Equal((BuckPhase.Won, TheWild.Of(HorseRarity.Rare).Throws), (ride.Phase, told));
        }
        // The one they fall off of wasn't stood.
        var falls = new Bucking(3, HorseRarity.Common, 1);
        while (falls.Phase != BuckPhase.Fell) falls.Tick(Dt, default);
        Assert.Equal((falls.At + 1, false), (falls.Decided, falls.Well));
    }

    [Fact]
    public void TheRowIsTheSameForEverySeedAndFrameRate()
    {
        for (ulong seed = 0; seed < 200; seed++)
            foreach (var rarity in Enum.GetValues<HorseRarity>())
            {
                var row = new Bucking(seed, rarity, 1).Row;
                Assert.Equal(row, new Bucking(seed, rarity, 1).Row);
                Assert.Equal(TheWild.Of(rarity).Throws + WildNumbers.TiredHops, row.Count);
                Assert.All(row.TakeLast(WildNumbers.TiredHops), m => Assert.Equal(BuckThrow.Hop, m.Kind));
                Assert.All(row.SkipLast(WildNumbers.TiredHops), m => Assert.NotEqual(BuckThrow.Hop, m.Kind));
                for (var i = 2; i < row.Count - WildNumbers.TiredHops; i++) Assert.False(row[i].Kind == row[i - 1].Kind && row[i].Kind == row[i - 2].Kind);
            }
        double Time(double dt)
        {
            var (ride, t) = (new Bucking(5, HorseRarity.Rare, 0), 0.0);
            for (; ride.Phase != BuckPhase.Won; t += dt) ride.Tick(dt, default);
            return t;
        }
        Assert.Equal(Time(1 / 60.0), Time(1 / 15.0), 0.08);
        Assert.InRange(Time(Dt), 9, 16);
    }

    /// <summary>The time from the sign to where the lean counts is what the table says, in every throw.</summary>
    [Fact]
    public void TheSignComesEarlyEnough()
    {
        foreach (var rarity in Enum.GetValues<HorseRarity>())
        {
            var ride = new Bucking(8, rarity, 0);
            double since = -1, now = 0;
            var signs = 0;
            while (ride.Phase != BuckPhase.Won)
            {
                var had = ride.Sign;
                ride.Tick(0.01, default);
                now += 0.01;
                if (had is null && ride.Sign is not null) (since, signs) = (now, signs + 1);
                if (ride.Holds is null || since < 0) continue;
                Assert.Equal(TheWild.Of(rarity).Answer, now - since, 0.03);
                since = -1;
            }
            Assert.Equal(TheWild.Of(rarity).Throws, signs);
        }
    }

    [Fact]
    public void TheBodyFollowsTheKeysSoftlyAndOddKeysDoNoHarm()
    {
        var ride = new Bucking(1, HorseRarity.Common, 1);
        ride.Tick(Dt, new(float.NaN, 5));
        Assert.Equal(Vector2.Zero, ride.Lean);
        // Both hands hold on until it has gathered itself.
        while (ride.Phase == BuckPhase.In) ride.Tick(Dt, Vector2.UnitX);
        Assert.Equal(Vector2.Zero, ride.Lean);
        List<float> went = [0];
        ride.Tick(Dt, new(9, 0));
        went.Add(ride.Lean.X);
        for (var i = 0; i < 20; i++)
        {
            ride.Tick(Dt, Vector2.UnitX);
            went.Add(ride.Lean.X);
        }
        var steps = went.Zip(went.Skip(1), (a, b) => b - a).ToArray();
        Assert.InRange(went[^1], 0.99f, 1f);
        Assert.InRange(went[8], 0.8f, 1f);                                          // a quarter of a second
        // Softly out of the middle and softly into the lean, never past it.
        Assert.True(steps[0] < 0.6f * steps.Max() && steps[^1] < 0.01f && steps.Min() >= 0, string.Join(' ', steps));
        // The way there is the same at every frame rate.
        Bucking Leans(double dt)
        {
            var other = new Bucking(1, HorseRarity.Common, 0);
            for (var t = 0.0; t < 1.0 - 1e-9; t += dt) other.Tick(dt, default);
            for (var t = 0.0; t < 0.2 - 1e-9; t += dt) other.Tick(dt, new(0, -1));
            return other;
        }
        Assert.Equal(Leans(0.1).Lean.Y, Leans(0.02).Lean.Y, 0.001f);
    }

    /// <summary>Whoever loses their hold in a throw flies off in the picture in which the horse's back throws them up; nobody comes off sooner, and the ride knew before that it could come to that.</summary>
    [Fact]
    public void TheyComeOffWithTheKick()
    {
        var atTheKick = 0;
        foreach (var rarity in Enum.GetValues<HorseRarity>())
            for (ulong seed = 0; seed < 40; seed++)
            {
                var ride = new Bucking(seed, rarity, 1);
                var loose = 0.0;
                while (ride.Phase != BuckPhase.Fell)
                {
                    loose = ride.Loose ? loose + Dt : 0;
                    ride.Tick(Dt, default);
                    Assert.True(ride.Phase != BuckPhase.Won);
                }
                Assert.Equal(Bucking.KicksAt(ride.Fallen!.Value), ride.Into, 1e-6);
                Assert.Equal(Bucking.SecondsOf(ride.Fallen.Value) - ride.Into, ride.Left, 1e-6);
                Assert.True(loose > 0.8, $"{loose:0.00} s before");
                atTheKick++;
            }
        Assert.Equal(200, atTheKick);
    }

    /// <summary>The right lean from the kick on, however late, still saves whoever has something left to hold on with.</summary>
    [Fact]
    public void WhoLeansTheRightWayAtTheKickStaysOn()
    {
        var ride = new Bucking(3, HorseRarity.Common, 1);
        while (!ride.Loose || ride.Phase != BuckPhase.Gathered) ride.Tick(Dt, default);
        var last = ride.At;
        while (ride.At == last) ride.Tick(Dt, ride.Phase == BuckPhase.Throwing && ride.Into >= 0.5 ? Bucking.Against(ride.Now!.Value.Kind)!.Value : default);
        Assert.InRange(ride.Grip, 0.05, 0.4);
    }

    /// <summary>What horse and rider show, part after part without a gap. Each begins when the bucking says so, whichever step asks for it, and a throw is known before it comes.</summary>
    [Fact]
    public void EachPartBeginsWhenTheBuckingSaysAndAThrowIsKnownBefore()
    {
        var ride = new Bucking(4, HorseRarity.Rare, 0);
        List<(string Clip, double At, double Known)> parts = [];
        var now = 0.0;
        while (WildClips.Now(ride) is { } part)
        {
            var at = now + part.StartsIn;
            if (parts.Count == 0 || parts[^1].Clip != part.Clip) parts.Add((part.Clip, at, now));
            else Assert.Equal(parts[^1].At, at, 1e-6);
            ride.Tick(Dt, default);
            now += Dt;
        }
        Assert.Equal(BuckPhase.Won, ride.Phase);
        Assert.Equal([HorseClips.Gathers, .. ride.Row.SelectMany(m => (string[])[HorseClips.Waits, WildClips.Of(m.Kind)])], parts.Select(p => p.Clip));
        var begins = WildNumbers.Ahead;
        Assert.Equal(begins, parts[0].At, 1e-6);
        begins += Bucking.SecondsIn;
        for (var i = 0; i < ride.Row.Count; i++)
        {
            var (waits, throws) = (parts[2 * i + 1], parts[2 * i + 2]);
            Assert.Equal(begins, waits.At, 1e-6);
            Assert.Equal(begins += ride.Row[i].Pause, throws.At, 1e-6);
            Assert.InRange(throws.At - throws.Known, WildNumbers.Ahead - Dt, WildNumbers.Ahead + 1e-6);
            begins += ride.Row[i].Seconds;
        }
        // Each lasts on the horse for as long as it can be shown.
        Assert.All(HorseClips.Timed.Where(c => c.Name.StartsWith("buck_set", StringComparison.Ordinal)), c => Assert.True(c.Seconds >= Enum.GetValues<HorseRarity>().Max(r => TheWild.Of(r).PauseMost)));
    }

    [Fact]
    public void EveryThrowHasItsAnswer()
    {
        Assert.Equal(Vector2.UnitX, Bucking.Against(BuckThrow.Left));
        Assert.Equal(-Vector2.UnitX, Bucking.Against(BuckThrow.Right));
        Assert.Equal(-Vector2.UnitY, Bucking.Against(BuckThrow.Forward));
        Assert.Equal(Vector2.UnitY, Bucking.Against(BuckThrow.Back));
        Assert.Null(Bucking.Against(BuckThrow.Hop));
    }
}
