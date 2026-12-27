// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How wild horses take somebody who comes near, what they do all day, and how they walk.</summary>
public sealed class WildMindTests
{
    private static Reins Reins => Mounts.Default.Reins;

    private const double Think = 0.25, Dt = 1 / 30.0;
    private static readonly Flat Home = new(1000, 2000);
    private static WildHorseDeal Deal(int place, HorseRarity rarity = HorseRarity.Common) =>
        new(place, 0, WildDice.Mix(77, (ulong)place), HorseGifts.Average with { Speed = rarity == HorseRarity.Legendary ? 1 : .5, Stamina = rarity == HorseRarity.Legendary ? 1 : .5,
            Jump = rarity == HorseRarity.Legendary ? 1 : .5, Health = rarity == HorseRarity.Legendary ? 1 : .5, Turning = .5, Strength = rarity == HorseRarity.Legendary ? .9 : .5 }, "bay");

    /// <summary>A herd on a flat meadow whose horses walk as their steering says.</summary>
    private sealed class Meadow
    {
        internal readonly HerdMind Herd;
        internal readonly Dictionary<WildMind, (Flat At, double Yaw)> Bodies = [];
        private readonly Dictionary<WildMind, WildWalk> _walks = [];
        internal readonly List<Passer> Passers = [];
        internal Func<Flat, bool> Solid = _ => false;
        /// <summary>Seconds each horse has stood and let another one pass.</summary>
        internal readonly Dictionary<WildMind, double> Waits = [];
        internal double LongestWait;
        internal double Fastest, Clock;
        private double _thinks;

        internal Meadow(int count = 5, HorseRarity rarity = HorseRarity.Common)
        {
            Herd = new HerdMind(Home, 77);
            foreach (var place in HerdMind.Places(Home, 77, count))
            {
                var mind = Herd.Join(Deal(Bodies.Count, rarity));
                (Bodies[mind], _walks[mind]) = ((place, 0), new WildWalk(Mounts.Default));
            }
        }

        internal Flat At(WildMind horse) => Bodies[horse].At;

        internal void Run(double seconds, Action? each = null)
        {
            for (var t = 0.0; t < seconds; t += Dt)
            {
                Clock += Dt;
                each?.Invoke();
                if ((_thinks += Dt) >= Think)
                {
                    Herd.Think(_thinks, Passers, h => At(h));
                    _thinks = 0;
                }
                foreach (var horse in Herd.Horses)
                {
                    var (at, yaw) = Bodies[horse];
                    // As WildHerds looks ahead.
                    var far = WildNumbers.Stride + Math.Max(0, _walks[horse].Pace - Reins.Walk) * WildNumbers.LooksOn;
                    var step = _walks[horse].Next(Dt, at, yaw, horse, way => Enumerable.Range(1, (int)Math.Ceiling(far)).Any(i => Solid(at.Along(way, Math.Min(i, far)))) ? Probe.No : Probe.Yes);
                    LongestWait = Math.Max(LongestWait, Waits[horse] = horse.Yields && step.Speed == 0 ? Waits.GetValueOrDefault(horse) + Dt : 0);
                    if (!_walks[horse].Shying) Fastest = Math.Max(Fastest, Math.Abs(Handling.Off(step.Yaw, yaw)) / Dt);
                    Bodies[horse] = (at.Along(step.Way, step.Speed * Dt), step.Yaw);
                }
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------------- nerves

    /// <summary>Somebody comes straight at a horse from far off. Returns the most fear it had and how near they were when it wanted to run.</summary>
    private static (double Fear, double RanAt) Approach(double speed, bool sneaks, HorseRarity rarity, double until = 4, double trust = 0)
    {
        double fear = 0, most = 0, ran = -1;
        for (var far = 45.0; far > until; far -= speed * Think)
        {
            fear = TheWild.Nerves.After(fear, Think, new(0, 0), TheWild.Of(rarity).Nerves, [new Passer(1, new(far, 0), speed, sneaks)], trust > 0 ? (1u, trust) : null);
            most = Math.Max(most, fear);
            if (fear >= WildNumbers.BoltFrom && ran < 0) ran = far;
        }
        return (most, ran);
    }

    [Fact]
    public void SneakingBringsAnybodyToAnyHorse()
    {
        Assert.InRange(Approach(2, true, HorseRarity.Common).Fear, 0, WildNumbers.WatchFrom);
        Assert.InRange(Approach(2, true, HorseRarity.Legendary).Fear, 0, WildNumbers.LeaveFrom);
    }

    [Fact]
    public void JoggingStraightOnMakesItStepAwayAndSprintingFrightensIt()
    {
        var jog = Approach(5, false, HorseRarity.Common);
        Assert.InRange(jog.Fear, WildNumbers.LeaveFrom, WildNumbers.BoltFrom - 0.01);
        Assert.InRange(Approach(8, false, HorseRarity.Common).RanAt, 8, 20);
        Assert.True(Approach(8, false, HorseRarity.Legendary).RanAt > Approach(8, false, HorseRarity.Common).RanAt);
        // The one it trusts may jog up to it.
        Assert.InRange(Approach(5, false, HorseRarity.Common, trust: 1).Fear, 0, WildNumbers.LeaveFrom);
    }

    /// <summary>The way up to a herd as the players are told: they jog until heads come up, and sneak from there on. Nobody of the herd so much as steps away, and it takes no patience of more than some seconds.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void WhoJogsUntilHeadsComeUpAndThenSneaksGetsToAHorse(bool rare)
    {
        for (var side = 0; side < 8; side++)
        {
            var meadow = new Meadow(rarity: rare ? HorseRarity.Legendary : HorseRarity.Common);
            var at = Home.Along(45 * side, 60);
            HashSet<WildMood> moods = [];
            double heard = 0, sneaked = 0;
            var near = 99.0;
            meadow.Run(40, () =>
            {
                var to = meadow.At(meadow.Herd.Horses.MinBy(h => meadow.At(h).To(at))!);
                near = at.To(to);
                if (heard == 0 && meadow.Herd.Horses.Any(h => h.Mood == WildMood.Watching)) heard = near;
                var speed = near <= TheWild.OffersWithin ? 0 : heard > 0 ? 2 : 5;
                if (speed == 2) sneaked += Dt;
                at = at.Along(at.Toward(to), speed * Dt);
                meadow.Passers.Clear();
                meadow.Passers.Add(new Passer(1, at, speed, Sneaks: heard > 0));
                foreach (var horse in meadow.Herd.Horses) moods.Add(horse.Mood);
            });
            Assert.InRange(heard, 15, 35);
            Assert.True(near <= TheWild.OffersWithin + 1, $"from side {side} they are {near:0.0} m off");
            Assert.InRange(sneaked, 3, 16);
            Assert.DoesNotContain(WildMood.Leaving, moods);
            Assert.DoesNotContain(WildMood.Running, moods);
        }
    }

    [Fact]
    public void StandingStillAndBeingFarOffFrightensNobody()
    {
        Assert.Equal(0, TheWild.Nerves.After(0.05, 1, new(0, 0), 1.5, [new Passer(1, new(3, 0), 0)], null));
        Assert.Equal(0, TheWild.Nerves.After(0, 1, new(0, 0), 1.5, [new Passer(1, new(41, 0), 9, Armed: true)], null));
        Assert.True(WildNerves.Noise(new Passer(1, default, 0, Armed: true)) >= 1);
        // A walk with stops: the fear is gone again.
        var fear = 0.5;
        for (var i = 0; i < 28; i++) fear = TheWild.Nerves.After(fear, Think, new(0, 0), 1, [new Passer(1, new(6, 0), 0.1)], null);
        Assert.Equal(0, fear, 1e-3);
    }

    // ------------------------------------------------------------------------------------------------------------- the day

    [Fact]
    public void ALongDayAloneTheHerdStaysTogetherAtItsSpot()
    {
        var meadow = new Meadow(6);
        HashSet<WildMood> seen = [];
        double grazes = 0, all = 0, nearest = double.MaxValue;
        meadow.Run(1200, () =>
        {
            foreach (var horse in meadow.Herd.Horses)
            {
                seen.Add(horse.Mood);
                all++;
                if (horse.Mood == WildMood.Grazing) grazes++;
                Assert.InRange(meadow.At(horse).To(Home), 0, WildNumbers.HerdRoams + WildNumbers.HerdWide + 2);
                foreach (var other in meadow.Herd.Horses)
                    if (other != horse) nearest = Math.Min(nearest, meadow.At(horse).To(meadow.At(other)));
            }
        });
        Assert.Equal([WildMood.Grazing, WildMood.Looking, WildMood.Wandering], seen.Order());
        Assert.InRange(grazes / all, 0.45, 0.85);
        TestContext.Current.SendDiagnosticMessage($"nearest two horses {nearest:0.0} m, grazing {grazes / all:0.00}");
        Assert.True(meadow.Fastest <= TheWild.Turns * 1.01);
        Assert.NotEqual(Home, meadow.Herd.Middle);
    }

    [Fact]
    public void HorsesComeApartFromEachOther()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            var places = HerdMind.Places(Home, seed, TheWild.Herd.Most);
            Assert.Equal(TheWild.Herd.Most, places.Count);
            for (var i = 0; i < places.Count; i++)
                for (var j = 0; j < i; j++) Assert.True(places[i].To(places[j]) >= TheWild.Apart);
        }
    }

    [Fact]
    public void WhoRunsAtTheHerdSendsAllOfItOffAndItComesBack()
    {
        var meadow = new Meadow();
        var at = Home.Along(90, 40);
        var ran = new HashSet<WildMind>();
        double first = -1, last = -1, scared = -1;
        meadow.Run(18, () =>
        {
            // They run at the herd until it runs from them.
            if (first < 0) at = at.Along(270, 8 * Dt);
            meadow.Passers.Clear();
            meadow.Passers.Add(new Passer(1, at, first < 0 ? 8 : 0));
            foreach (var horse in meadow.Herd.Horses)
                if (horse.Mood == WildMood.Running && ran.Add(horse))
                {
                    if (first < 0) (first, scared) = (meadow.Clock, meadow.Herd.Horses.Min(h => meadow.At(h).To(at)));
                    last = meadow.Clock;
                }
        });
        Assert.InRange(scared, 5, 20);
        Assert.Equal(5, ran.Count);
        Assert.InRange(last - first, 0.01, WildNumbers.PanicSpreads + 2 * Think);
        Assert.All(meadow.Herd.Horses, h => Assert.InRange(meadow.At(h).To(at), 45, 130));
        Assert.All(meadow.Herd.Horses, h => Assert.Equal(WildMood.Settling, h.Mood));
        Assert.All(meadow.Herd.Horses, h => Assert.True(meadow.At(h).X < Home.X));             // away from who came
        meadow.Passers.Clear();
        // The last one stays the longest there, and has the whole way back to walk.
        meadow.Run(WildNumbers.StaysMost + 70);
        Assert.All(meadow.Herd.Horses, h => Assert.InRange(meadow.At(h).To(Home), 0, WildNumbers.HerdRoams + WildNumbers.HerdWide + 2));
    }

    /// <summary>Some of the herd are still where it fled to last time, behind whoever comes now: those at home run away from them all the same, not to the others and through them.</summary>
    [Fact]
    public void OnesThatStrayedDontLeadTheHerdThroughWhoFrightensIt()
    {
        var meadow = new Meadow(6);
        var home = meadow.Herd.Horses.Take(3).ToArray();
        for (var i = 0; i < 6; i++) meadow.Bodies[meadow.Herd.Horses[i]] = ((i < 3 ? Home : Home.Along(90, 50)).Along(120 * i, 5), 0);
        foreach (var horse in meadow.Herd.Horses) horse.FollowsIn = 100;
        double far = 28, nearest = 99;
        meadow.Run(12, () =>
        {
            var runs = meadow.Clock > 3 && far > 9;
            if (runs) far -= 8 * Dt;
            meadow.Passers.Clear();
            meadow.Passers.Add(new Passer(1, Home.Along(90, far), runs ? 8 : 0));
            nearest = Math.Min(nearest, home.Min(h => meadow.At(h).To(Home.Along(90, far))));
        });
        Assert.All(home, h => Assert.True(meadow.At(h).X < Home.X - 25, $"{meadow.At(h).X - Home.X:0} m"));
        Assert.True(nearest > 3.5, $"{nearest:0.0} m");
    }

    /// <summary>People on all sides of it, and no way is clear of all of them: it runs between two, and over nobody.</summary>
    [Fact]
    public void AmongManyItRunsBetweenThem()
    {
        var herd = new HerdMind(Home, 77);
        var horse = herd.Join(Deal(0));
        herd.Bolt(horse, Home.Along(180, 4), Home, herd: true);
        var ahead = Home.Along(0, 4);
        Passer[] people = [new(1, Home.Along(180, 4), 8), new(2, ahead, 8), new(3, Home.Along(100, 5), 8), new(4, Home.Along(-100, 5), 8)];
        herd.Think(Think, people, _ => Home);
        var way = Home.Toward(horse.Goal!.Value) + horse.Bends;
        foreach (var one in people)
            if (Math.Abs(Handling.Off(Home.Toward(one.At), way)) is < 90 and var off) Assert.True(one.At.To(Home) * Math.Sin(off * Math.PI / 180) > 2, $"it runs {off:0} degrees beside one of them");
    }

    /// <summary>One horse stands with somebody it trusts. That can last for minutes, and nobody waits until it is over: they go round it.</summary>
    [Fact]
    public void NobodyWaitsForOneThatStandsWithItsFriend()
    {
        for (var with = 0; with < 3; with++)
        {
            var meadow = new Meadow();
            meadow.Herd.Horses[with].Trusts = (1, 1);
            meadow.Passers.Add(new Passer(1, meadow.At(meadow.Herd.Horses[with]).Along(30, 6), 0));
            meadow.Run(900);
            Assert.Equal(WildMood.Trusting, meadow.Herd.Horses[with].Mood);
            Assert.InRange(meadow.LongestWait, 0, WildNumbers.WaitsMost + 2 * Think);
        }
    }

    /// <summary>The herd's own round begins while it is away: that is no reason to go back at once to where it was frightened.</summary>
    [Fact]
    public void AfterAFlightItStaysAwayForAWhile()
    {
        for (var later = 0; later < 5; later++)
        {
            var meadow = new Meadow();
            meadow.Run(12 * later);
            var at = Home.Along(90, 40);
            Dictionary<WildMind, double> stood = [], back = [];
            meadow.Run(90, () =>
            {
                meadow.Passers.Clear();
                if (stood.Count == 0) meadow.Passers.Add(new Passer(1, at = at.Along(270, 8 * Dt), 8));
                foreach (var horse in meadow.Herd.Horses)
                {
                    if (horse.Mood == WildMood.Settling) stood.TryAdd(horse, meadow.Clock);
                    if (stood.ContainsKey(horse) && meadow.At(horse).To(Home) < WildNumbers.HerdRoams + WildNumbers.HerdWide) back.TryAdd(horse, meadow.Clock);
                }
            });
            Assert.Equal(5, stood.Count);
            Assert.All(back, b => Assert.True(b.Value - stood[b.Key] > WildNumbers.StaysLeast, $"one was back after {b.Value - stood[b.Key]:0} s"));
        }
    }

    /// <summary>A lake lies where the herd runs to. A horse at a gallop comes round only in a wide bend: it brakes before the water and goes along it.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void AFrightenedHerdStopsBeforeTheWater(bool bay)
    {
        var meadow = new Meadow();
        double Deep(Flat p) => Math.Max(Home.X - 30 - p.X, bay && p.X < Home.X + 40 ? Math.Abs(p.Z - Home.Z) - 18 : -99);
        meadow.Solid = p => Deep(p) > 0;
        double far = 38, deepest = -99, most = 0;
        meadow.Run(40, () =>
        {
            if (meadow.Clock > 3 && far > 2) far -= 8 * Dt;
            meadow.Passers.Clear();
            meadow.Passers.Add(new Passer(1, Home.Along(90, far), far > 2 && meadow.Clock > 3 ? 8 : 0));
            deepest = Math.Max(deepest, meadow.Herd.Horses.Max(h => Deep(meadow.At(h))));
            most = Math.Max(most, meadow.Herd.Horses.Max(h => meadow.At(h).To(Home)));
        });
        Assert.True(most > 25, "none of them ran");
        // Its feet may get wet.
        Assert.True(deepest < 1.2, $"one ran {deepest:0.0} m into the water");
    }

    /// <summary>Trees stand in the way of a herd that runs. Each horse goes round its own and then on to where the others run: with a new way after every tree they came to stand 44 m apart, one herd 108 m.</summary>
    [Fact]
    public void AFrightenedHerdStaysTogetherInAWood()
    {
        List<double> apart = [];
        for (var wood = 1UL; wood <= 24; wood++)
        {
            var dice = new WildDice(WildDice.Mix(wood, 99));
            var trees = Enumerable.Range(0, 220).Select(_ => new Flat(Home.X + dice.Between(-70, 70), Home.Z + dice.Between(-70, 70))).Where(tree => tree.To(Home) > 16).ToList();
            var meadow = new Meadow { Solid = p => trees.Exists(tree => tree.To(p) < 0.9) };
            var far = 38.0;
            meadow.Run(26, () =>
            {
                if (meadow.Clock > 3 && far > 2) far -= 8 * Dt;
                meadow.Passers.Clear();
                meadow.Passers.Add(new Passer(1, Home.Along(90, far), far > 2 && meadow.Clock > 3 ? 8 : 0));
            });
            Assert.True(meadow.Herd.Horses.Max(h => meadow.At(h).To(Home)) > 25, "none of them ran");
            apart.Add(meadow.Herd.Horses.Max(a => meadow.Herd.Horses.Max(b => meadow.At(a).To(meadow.At(b)))));
        }
        Assert.True(apart.Average() < 32, $"they came to stand {apart.Average():0} m apart: {string.Join(" ", apart.Select(a => $"{a:0}"))}");
    }

    /// <summary>How often it went back for more than 2 m along the way it had come, looked at every half second.</summary>
    private static int Turnings(List<Flat> way)
    {
        var (turnings, before) = (0, default(double?));
        for (var i = 15; i < way.Count; i += 15)
        {
            if (way[i - 15].To(way[i]) < 1) continue;
            var yaw = way[i - 15].Toward(way[i]);
            if (before is { } was && Math.Abs(Handling.Off(yaw, was)) > 100) turnings++;
            before = yaw;
        }
        return turnings;
    }

    private static string Told(List<Flat> way) => string.Join(" ", way.Where((_, i) => i % 15 == 0).Select(p => $"{p.X:0.0}/{p.Z:0.0}"));

    /// <summary>Who is seen sprinting twice beside a horse has it leap aside at once. One quick step has nobody run yet; and a hiccup of the line makes nobody loud who sneaks, however nervous it was.</summary>
    [Fact]
    public void WhoSprintsRightBesideItStartlesItAtOnce()
    {
        var there = new Flat(4, 0);
        double After(double fear, double speed, bool keeps = true) => TheWild.Nerves.After(fear, WildNumbers.ThinksEvery, default, 1, [new Passer(1, there, speed, Keeps: keeps)], null);
        Assert.InRange(After(0.05, 8, false), WildNumbers.WatchFrom, WildNumbers.BoltFrom - 0.1);
        // A third of a second of their way at once.
        var hiccup = TheWild.Nerves.After(0.6, WildNumbers.ThinksEvery, default, 1, [new Passer(1, there, 2 + 2 / 3.0 / WildNumbers.ThinksEvery, Sneaks: true)], null);
        Assert.InRange(hiccup, 0, 0.65);
        Assert.True(After(0, 8) >= WildNumbers.BoltFrom, $"{After(0, 8):0.00}");
        // However long somebody jogs there, it is no fright.
        Assert.InRange(After(0.05, 5), 0, WildNumbers.WatchFrom);
        // Farther off it has its time.
        there = new Flat(TheWild.Nerves.StartlesWithin + 0.1, 0);
        Assert.InRange(After(After(0.05, 8, false), 8), 0, WildNumbers.BoltFrom - 0.1);
    }

    [Fact]
    public void SomebodyWhoJogsUpIsLookedAtAndThenAvoided()
    {
        var meadow = new Meadow(1);
        var horse = meadow.Herd.Horses[0];
        var at = meadow.At(horse).Along(0, 25);
        List<WildMood> moods = [];
        meadow.Run(14, () =>
        {
            at = at.Along(at.Toward(meadow.At(horse)), 5 * Dt);
            meadow.Passers.Clear();
            meadow.Passers.Add(new Passer(1, at, 5));
            if (moods.Count == 0 || moods[^1] != horse.Mood) moods.Add(horse.Mood);
        });
        Assert.Contains(WildMood.Watching, moods);
        Assert.Contains(WildMood.Leaving, moods);
        Assert.True(moods.IndexOf(WildMood.Watching) < moods.IndexOf(WildMood.Leaving));
        Assert.DoesNotContain(WildMood.Running, moods.Take(moods.IndexOf(WildMood.Leaving)));
    }

    [Fact]
    public void AHorseThatTrustsComesACloserAndStaysOutOfReachOfNobody()
    {
        var meadow = new Meadow(1);
        var horse = meadow.Herd.Horses[0];
        horse.Trusts = (4, 0.4);
        var friend = meadow.At(horse).Along(30, 7);
        meadow.Passers.Add(new Passer(4, friend, 0));
        meadow.Run(8);
        Assert.Equal(WildMood.Trusting, horse.Mood);
        Assert.InRange(meadow.At(horse).To(friend), TheWild.ComesTo - 0.3, 3.4);
        Assert.InRange(Math.Abs(Handling.Off(meadow.At(horse).Toward(friend), meadow.Bodies[horse].Yaw)), 0, WildNumbers.LooksAside);
        // And stays there, without going to and fro.
        var stands = meadow.At(horse);
        meadow.Run(20);
        Assert.Equal(stands, meadow.At(horse));
        // Somebody else at the same place is nobody to it.
        meadow.Passers[0] = new Passer(5, friend, 0);
        meadow.Run(1);
        Assert.NotEqual(WildMood.Trusting, horse.Mood);
    }

    [Fact]
    public void AHeldHorseGoesNowhereAndOneThatFellItsRiderBoltsAlone()
    {
        var meadow = new Meadow(3);
        var horse = meadow.Herd.Horses[1];
        horse.Hold(true);
        var stood = meadow.At(horse);
        meadow.Passers.Add(new Passer(1, stood.Along(0, 4), 7, Armed: true));
        meadow.Run(5);
        Assert.Equal((WildMood.Held, stood), (horse.Mood, meadow.At(horse)));

        var other = new Meadow(3);
        horse = other.Herd.Horses[1];
        other.Herd.Bolt(horse, other.At(horse).Along(0, 1), other.At(horse), herd: false);
        Assert.Equal(WildMood.Running, horse.Mood);
        other.Run(2);
        Assert.Equal([horse], other.Herd.Horses.Where(h => h.Mood == WildMood.Running));
        horse.Hold(true);
        horse.Hold(false);
        Assert.Equal(WildMood.Looking, horse.Mood);
    }

    // ----------------------------------------------------------------------------------------------------------- the way

    private static WildMind Goes(Flat goal, WildPace pace)
    {
        var horse = new WildMind(Deal(0));
        horse.Do(pace == WildPace.Gallop ? WildMood.Running : WildMood.Wandering, 60, goal, pace);
        return horse;
    }

    private static (Flat At, List<Flat> Way) Walk(WildMind horse, double seconds, Func<Flat, bool> solid, double yaw = 0)
    {
        var walk = new WildWalk(Mounts.Default);
        var at = new Flat(0, 0);
        List<Flat> way = [];
        for (var t = 0.0; t < seconds; t += Dt)
        {
            var step = walk.Next(Dt, at, yaw, horse, to => Enumerable.Range(1, 6).Any(i => solid(at.Along(to, i * 0.5))) ? Probe.No : Probe.Yes);
            at = at.Along(step.Way, step.Speed * Dt);
            yaw = step.Yaw;
            way.Add(at);
        }
        return (at, way);
    }

    [Fact]
    public void ItGoesRoundWhatIsInItsWayAndNeverThroughIt()
    {
        var goal = new Flat(0, 18);
        bool Wall(Flat p) => Math.Abs(p.Z - 9) < 0.6 && p.X is > -4 and < 3;
        var (at, way) = Walk(Goes(goal, WildPace.Walk), 40, Wall);
        Assert.InRange(at.To(goal), 0, WildNumbers.ArrivedWithin + 0.1);
        // It may brush along it.
        Assert.DoesNotContain(way, p => Math.Abs(p.Z - 9) < 0.55 && p.X is > -3.95 and < 2.95);
    }

    /// <summary>As a snow leopard ran on a server: from whoever fell off her, a wall 20 m on, her goal far behind it. She went round a little, turned back to the same goal, and so to and fro for eight seconds.</summary>
    [Theory, InlineData("bay", 0), InlineData("leopard-snow", 0), InlineData("leopard-snow", 20), InlineData("leopard-snow", -20), InlineData("leopard-snow", 40), InlineData("leopard-snow", -40)]
    public void OneThatRunsOffGoesAlongAWallAndNotToAndFroBeforeIt(string coat, double aslant)
    {
        double Behind(Flat p) => Math.Cos((default(Flat).Toward(p) - aslant) * Math.PI / 180) * default(Flat).To(p) - 24;
        var mount = Mounts.Of(coat);
        var horse = new WildMind(Deal(0) with { Coat = coat });
        horse.Do(WildMood.Running, WildNumbers.FleeLongest, new Flat(0, 57), WildPace.Gallop);
        horse.Away = true;
        var walk = new WildWalk(mount);
        Flat at = default;
        List<Flat> way = [];
        for (var (t, yaw) = (0.0, 0.0); t < 9; t += Dt)
        {
            // As WildHerds looks ahead.
            var far = WildNumbers.Stride + Math.Max(0, walk.Pace - mount.Reins.Walk) * WildNumbers.LooksOn;
            var step = walk.Next(Dt, at, yaw, horse, to => Enumerable.Range(1, (int)Math.Ceiling(far)).Any(i => Behind(at.Along(to, Math.Min(i, far))) > 0) ? Probe.No : Probe.Yes);
            (at, yaw) = (at.Along(step.Way, step.Speed * Dt), step.Yaw);
            way.Add(at);
        }
        Assert.True(way.Max(Behind) < 0.5, $"{way.Max(Behind):0.0} m into the wall: {Told(way)}");
        Assert.True(Turnings(way) == 0, $"to and fro {Turnings(way)} times: {Told(way)}");
        Assert.True(at.To(default) > 40, $"after 9 s it is only {at.To(default):0} m away: {Told(way)}");
    }

    [Fact]
    public void ACornerItCantLeaveEndsTheWay()
    {
        var horse = Goes(new Flat(0, 18), WildPace.Walk);
        var (at, way) = Walk(horse, 10, p => p.To(default) > 2);
        Assert.Null(horse.Goal);
        Assert.InRange(at.To(default), 0, 2);
    }

    /// <summary>It looks at who comes, and flees the other way: first round on the spot, not in a bend through them. Both when it is thrown round and when it has to turn.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void AFrightenedHorseTurnsRoundBeforeItRuns(bool shies)
    {
        var horse = Goes(new Flat(0, -50), WildPace.Gallop);
        horse.Shies = shies;
        var (at, way) = Walk(horse, shies ? 3.5 : 5, _ => false);
        Assert.True(way.Max(p => p.Z) < 0.8, $"it ran {way.Max(p => p.Z):0.0} m at who frightened it");
        Assert.True(at.Z < -20, $"{at.Z}");
    }

    /// <summary>No horse is in full gallop with its first step, or stops dead out of it: it goes up through its gaits and down again, and no step is a jerk.</summary>
    [Fact]
    public void ItCantersIntoTheGallopAndOutOfItAgain()
    {
        var horse = Goes(new Flat(0, 60), WildPace.Gallop);
        var walk = new WildWalk(Mounts.Default);
        var at = new Flat(0, 0);
        List<Legs> gaits = [];
        double speed = 0, most = 0;
        for (var i = 0; i < 500; i++)
        {
            var step = walk.Next(Dt, at, 0, horse, _ => Probe.Yes);
            at = at.Along(step.Way, step.Speed * Dt);
            if (step.Speed > 0) Assert.InRange(step.Speed - speed, -WildNumbers.BrakesWalking * 1.7 * Dt, i == 0 ? Reins.SetOff : Reins.Push * 1.05 * Dt);
            // The last step of it.
            else Assert.InRange(speed, 0, Reins.Stand + WildNumbers.BrakesWalking * 1.7 * Dt);
            (speed, most) = (step.Speed, Math.Max(most, step.Speed));
            var legs = Enum.GetValues<Legs>().First(l => HorseClips.IdOf(l) == step.Shows);
            if (gaits.Count == 0 || gaits[^1] != legs) gaits.Add(legs);
        }
        Assert.InRange(most, Reins.Gallop - 0.5, Reins.Gallop);
        Assert.Equal([Legs.Walk, Legs.Trot, Legs.Canter, Legs.Gallop, Legs.Canter, Legs.Trot, Legs.Walk, Legs.Stand], gaits.Where(g => g is not (Legs.Stop or Legs.StopShort)));
        Assert.InRange(at.To(new Flat(0, 60)), 0, WildNumbers.ArrivedWithin + 0.3);
    }

    /// <summary>A tree is in nobody's rays: the ground ahead looks free, and still the horse doesn't come on.</summary>
    [Fact]
    public void OneThatIsHeldByWhatNobodySeesGoesRoundIt()
    {
        var horse = Goes(new Flat(0, 18), WildPace.Walk);
        var walk = new WildWalk(Mounts.Default);
        Flat at = default, tree = new(0.2, 6);
        var yaw = 0.0;
        for (var i = 0; i < 40 * 30; i++)
        {
            var step = walk.Next(Dt, at, yaw, horse, _ => Probe.Yes);
            var next = at.Along(step.Way, step.Speed * Dt);
            yaw = step.Yaw;
            if (next.To(tree) > 1 || next.To(tree) > at.To(tree)) at = next;
        }
        Assert.InRange(at.To(new Flat(0, 18)), 0, WildNumbers.ArrivedWithin + 0.1);

        // Between four walls nobody sees it gives up and stands.
        horse = Goes(new Flat(0, 18), WildPace.Walk);
        (walk, yaw) = (new WildWalk(Mounts.Default), 0);
        WildStep last = default;
        for (var i = 0; i < 30 * 30; i++) yaw = (last = walk.Next(Dt, default, yaw, horse, _ => Probe.Yes)).Yaw;
        Assert.Null(horse.Goal);
        Assert.Equal((0, HorseClips.IdOf(Legs.Stand)), (last.Speed, last.Shows));
    }

    /// <summary>Waiting for news of the ground isn't being stuck: the way isn't given up for it.</summary>
    [Fact]
    public void WaitingForNewsIsNotBeingStuck()
    {
        var horse = Goes(new Flat(0, 30), WildPace.Walk);
        var walk = new WildWalk(Mounts.Default);
        var at = new Flat(0, 0);
        for (var i = 0; i < 900; i++)
        {
            var waits = i % 90 < 60;
            var step = walk.Next(Dt, at, 0, horse, _ => waits ? Probe.Later : Probe.Yes);
            at = at.Along(step.Way, step.Speed * Dt);
            Assert.Equal(0, at.X, 1e-6);
        }
        Assert.InRange(at.Z, 15, 30);
    }

    /// <summary>On a server with too much to do a step takes a quarter of a second, and the game moves a body for 0.05 s of it: slow, but nothing holds it.</summary>
    [Fact]
    public void GettingLessFarOnAServerThatLagsIsNotBeingStuck()
    {
        var horse = Goes(new Flat(0, 30), WildPace.Walk);
        var walk = new WildWalk(Mounts.Default);
        var at = new Flat(0, 0);
        for (var i = 0; i < 160; i++)
        {
            var step = walk.Next(0.25, at, 0, horse, _ => Probe.Yes);
            at = at.Along(step.Way, step.Speed * 0.05);
            Assert.Equal(0, at.X, 1e-6);
        }
        Assert.InRange(at.Z, 8, 30);
    }

    [Fact]
    public void WithoutNewsOfTheGroundItGoesOnlyAsFarAsItHasSeen()
    {
        var horse = Goes(new Flat(0, 30), WildPace.Walk);
        var walk = new WildWalk(Mounts.Default);
        var at = new Flat(0, 0);
        var asked = 0;
        for (var i = 0; i < 300; i++)
        {
            var step = walk.Next(Dt, at, 0, horse, _ => asked++ == 0 ? Probe.Yes : Probe.Later);
            at = at.Along(step.Way, step.Speed * Dt);
        }
        Assert.InRange(at.Z, 2, WildNumbers.Stride + 0.2);
        Assert.NotNull(horse.Goal);
    }

    [Fact]
    public void OneThatStandsTurnsToWhatItLooksAt()
    {
        var horse = new WildMind(Deal(0));
        var walk = new WildWalk(Mounts.Default);
        Assert.Equal(new WildStep(12, 12, 0, HorseClips.IdOf(Legs.Stand), 0), walk.Next(Dt, default, 12, horse, _ => Probe.Yes));
        Assert.False(walk.Busy);
        horse.Do(WildMood.Watching, 0, faces: new Flat(10, 0));
        double yaw = 12, most = 0, last = 0;
        HashSet<uint> seen = [];
        for (var i = 0; i < 120; i++)
        {
            var step = walk.Next(Dt, default, yaw, horse, _ => Probe.Yes);
            var turned = Handling.Off(step.Yaw, yaw) / Dt;
            // It begins and ends softly.
            Assert.InRange(Math.Abs(turned - last), 0, 25);
            (yaw, last, most) = (step.Yaw, turned, Math.Max(most, turned));
            Assert.Equal(0, step.Speed);
            seen.Add(step.Shows);
        }
        Assert.InRange(yaw, 86, 91);
        Assert.InRange(most, 40, TheWild.Turns + 0.01);
        Assert.Contains(HorseClips.IdOf(Legs.TurnRight), seen);
        Assert.DoesNotContain(HorseClips.IdOf(Legs.TurnLeft), seen);
        Assert.False(walk.Busy);
    }

    /// <summary>A fallen tree lies between it and its friend, or a wall behind it when it is too near: it stands there, and doesn't walk on the spot or ask for the ground in every step.</summary>
    [Theory, InlineData(4.3), InlineData(2.6)]
    public void WhereItCantComeUpToAFriendItStandsStill(double far)
    {
        var horse = new WildMind(Deal(0));
        horse.Meet(WildMood.Trusting, new Flat(0, far));
        var walk = new WildWalk(Mounts.Default);
        var (goes, asks) = (0, 0);
        for (var i = 0; i < 20 * 30; i++)
            if (walk.Next(Dt, default, 0, horse, _ =>
                {
                    asks++;
                    return far < TheWild.ComesTo ? Probe.No : Probe.Yes;
                }).Speed > 0) goes++;
        Assert.InRange(goes * Dt, 0, WildNumbers.StuckAfter + 0.5);
        Assert.InRange(asks, 0, 5);
        Assert.False(walk.Busy);

        // Food it takes there as well.
        horse.Eat(new Flat(0, far));
        for (var i = 0; i < 3 * 30; i++) walk.Next(Dt, default, 0, horse, _ => Probe.No);
        Assert.True(horse is { Act: { } act, Acted: > 0 } && act == HorseActs.EatHand);
    }

    /// <summary>It has its nose in the grass and goes on so. Before it turns to go elsewhere, and before it comes for an apple, its head comes up.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void OutOfTheGrassItsHeadComesUpFirst(bool eats)
    {
        var horse = Goes(new Flat(0, 30), WildPace.Browse);
        var walk = new WildWalk(Mounts.Default);
        var (at, yaw) = (new Flat(0, 0), 0.0);
        List<uint> shows = [];
        for (var i = 0; i < 6 * 30; i++)
        {
            if (i == 60 && eats) horse.Eat(at.Along(0, 4));
            // Somebody stands in its way now.
            else if (i == 60) horse.Bends = 100;
            var step = walk.Next(Dt, at, yaw, horse, _ => Probe.Yes);
            (at, yaw) = (at.Along(step.Way, step.Speed * Dt), step.Yaw);
            if (shows.Count == 0 || shows[^1] != step.Shows) shows.Add(step.Shows);
        }
        Assert.Equal([HorseActs.WalkLow.Id, HorseActs.Rest.Id], shows.SkipWhile(s => s != HorseActs.WalkLow.Id).Take(2));
        Assert.True(shows.Count > 2);
    }
}
