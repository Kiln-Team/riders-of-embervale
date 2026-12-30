// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A dragon's whole visit, over ground that is only numbers.</summary>
public sealed class DragonMindTests
{
    private const double Dt = 1 / 30.0;

    /// <summary>Flat land with players and the shroud's creatures. The body flies as it is told, a step later.</summary>
    private sealed class Sky : IDragonHost
    {
        internal DragonRules Rules = new();
        internal readonly DragonBook Book = new(new(), 5);
        internal readonly DragonMind Mind;
        internal readonly List<DragonVisitor> Players = [];
        internal readonly List<DragonCreature> Shroud = [];
        internal readonly List<(double At, DragonMoment What)> Moments = [];
        internal readonly List<(double At, DragonBurn What)> Burns = [];
        internal readonly List<string> Clips = [];
        internal readonly List<DragonMood> Moods = [];
        internal Func<Vector3, float?> Land = _ => 0;
        /// <summary>Besides the land itself, which nobody sees through.</summary>
        internal Func<Vector3, Vector3, bool> Free = (_, _) => true;
        /// <summary>The server has no time to look.</summary>
        internal Func<bool> Blind = () => false;
        internal Vector3 At;
        internal double Clock, Health = 1, Furthest, Lowest = 9999;
        internal int Rays, MostRays;
        internal DragonStep Last;
        /// <summary>Sixtieths of a second between two steps, as a real server has them. Then the body does what the game does: it moves for 0.05 s of a step at most, and as it was told a step before.</summary>
        internal Func<int>? Ticks;
        private Vector3 _told;

        internal Sky(ulong seed, params DragonVisitor[] players)
        {
            Players.AddRange(players);
            Mind = new(Book, () => Rules, this, Health, seed);
            At = Mind.Start(0, Players);
        }

        public IReadOnlyList<DragonCreature> Creatures(Vector3 middle, double within) => Shroud.FindAll(c => DragonPrey.Flat(c.At - middle) <= within);
        public float? Ground(Vector3 place) { Rays++; return Land(place); }
        
        public bool? Clear(Vector3 from, Vector3 to)
        {
            Rays++;
            if (Blind()) return null;
            return Free(from, to) && Enumerable.Range(0, 41).Select(i => Vector3.Lerp(from, to, i / 40f)).All(p => p.Y >= (Land(p) ?? 0));
        }


        /// <summary>Over the ground.</summary>
        internal float Feet => At.Y - Vector3.Transform(DragonNumbers.Turns, Last.Clip is null ? Quaternion.Identity : Last.Order.Attitude).Y - (Land(At) ?? 0);

        internal void Step()
        {
            Rays = 0;
            var seconds = Ticks?.Invoke() / 60.0 ?? Dt;
            Last = Mind.Step(seconds, At, Feet, Health, Players);
            MostRays = Math.Max(MostRays, Rays);
            Clock += seconds;
            At += Ticks is null ? Last.Order.Velocity * (float)Dt : _told * (float)Math.Min(seconds, 0.05);
            _told = Last.Order.Velocity;
            (Furthest, Lowest) = (Math.Max(Furthest, DragonWay.FeetOff(At, Last.Order.Attitude, Mind.Eyes)), Math.Min(Lowest, At.Y));
            Moments.AddRange(Last.Moments.Select(m => (Clock, m)));
            foreach (var burn in Last.Burns)
            {
                Burns.Add((Clock, burn));
                if (burn.Kills) Shroud.RemoveAll(c => c.Entity == burn.Entity);
            }
            if (Clips.Count == 0 || Last.Began) Clips.Add(Last.Clip.Name);
            if (Moods.Count == 0 || Moods[^1] != Mind.Mood) Moods.Add(Mind.Mood);
        }

        /// <summary>Until something holds, or the visit is over, or so long.</summary>
        internal bool Until(Func<bool> holds, double seconds = 400, Action? each = null)
        {
            for (var t = 0.0; t < seconds && Mind.End is null; t += Dt)
            {
                if (holds()) return true;
                each?.Invoke();
                Step();
            }
            return holds();
        }

        internal void Finish() => Assert.True(Until(() => Mind.End is not null, 600), $"still there after 10 minutes, {Mind.Mood}");
        internal double When(DragonMoment what) => Moments.First(m => m.What == what).At;
        internal int Count(DragonMoment what) => Moments.Count(m => m.What == what);
        internal void Hit(uint who, double share) => Health -= Mind.Hurt(new(who), share);
    }

    private static DragonVisitor Player(uint id = 1, float x = 0, float z = 0) => new(new EntityId(id), "p" + id, new(x, 0, z));
    private static DragonCreature Creature(uint id, float x, float z) => new(new EntityId(id), new(x, 0, z));

    /// <summary>A visit that is meant for players, or one that isn't and goes for the shroud's creatures.</summary>
    private static ulong Seed(bool hunts, int dives = 1, int nth = 0)
    {
        for (ulong seed = 1; ; seed++)
        {
            // The same dice as DragonMind throws when it is made.
            var dice = new WildDice(seed);
            var players = dice.Share() < DragonNumbers.HuntsPlayers;
            var looks = !players && dice.Share() < DragonNumbers.OnlyLooks;
            if (players == hunts && !looks && dice.Whole(1, DragonNumbers.MostDives) >= dives && nth-- == 0) return seed;
        }
    }

    private static Sky Hunting(int nth = 0, params DragonVisitor[] players) => new(Seed(true, nth: nth), players.Length > 0 ? players : [Player()]);

    // ------------------------------------------------------------------------------------------------------------- a whole visit

    [Fact]
    public void AVisitToAPlayerIsWarningDiveFireAndFarewell()
    {
        for (var nth = 0; nth < 8; nth++)
        {
            var sky = Hunting(nth);
            sky.Finish();
            Assert.Equal(DragonEnd.Flew, sky.Mind.End);
            Assert.Equal([DragonMood.Comes, DragonMood.Circles, DragonMood.Warns, DragonMood.Dives, DragonMood.Climbs, DragonMood.Circles], sky.Moods.Take(6));
            Assert.Equal(DragonMood.Leaves, sky.Moods[^1]);
            // One dive at each player on a visit, and nothing else to burn here.
            Assert.Equal((1, 1, 1, 1), (sky.Count(DragonMoment.TipsOver), sky.Count(DragonMoment.Breathes), sky.Count(DragonMoment.Burns), sky.Count(DragonMoment.StopsBreathing)));
            Assert.InRange(sky.Clock, 60, 240);
            Assert.InRange(sky.Lowest, DragonNumbers.Low - 1.5, DragonNumbers.Low + 4);
            // Whoever stands still is hit.
            Assert.InRange(sky.Burns.Sum(b => b.What.Share), DragonNumbers.JetTakes, DragonNumbers.TakesMost + 1e-9);
            Assert.True(sky.Book.InPeace("p1"));
            // Farther off nobody would see it (23 December).
            Assert.InRange(sky.Furthest, 0, DragonNumbers.Sight + 3);
            // It isn't seen to begin: comes from the edge.
            Assert.Equal("roar_air", sky.Clips.First(c => c != "glide"));
        }
    }

    /// <summary>Whoever stands still is hit on a busy server too, and sees all of it. The first lab with the final clips had steps of 55 ms, and there it gave up a dive on a bot that never moved.</summary>
    /// <param name="ticks">The lengths of its steps, one after the other, in sixtieths of a second.</param>
    /// <param name="wall">How high the land rises 26 m from the prey: with 6 m only the second way over it is left.</param>
    [Theory]
    [InlineData("2,3", 0)]
    [InlineData("2,3", 6)]
    [InlineData("3,3,4", 0)]
    [InlineData("3,3,4", 6)]
    [InlineData("4,5,3", 0)]
    [InlineData("4,5,3", 6)]
    [InlineData("3,3,3,3,3,3,3,3,3,15", 0)]
    [InlineData("3,3,3,3,3,3,3,3,3,15", 6)]
    public void ABusyServerSpoilsNoDive(string ticks, float wall)
    {
        var steps = ticks.Split(',').Select(int.Parse).ToArray();
        List<string> bad = [];
        for (var nth = 0; nth < 12; nth++)
        {
            var (sky, n) = (Hunting(nth), nth);
            sky.Land = p => DragonPrey.Flat(p) > 26 ? wall : 0;
            sky.Ticks = () => steps[n++ % steps.Length];
            var low = 9999f;
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Climbs, 150, each: () => low = Math.Min(low, sky.At.Y)), $"{nth}: no dive, {sky.Mind.Mood}");
            if (sky.Mind.GaveUp != DragonGaveUp.No || sky.Burns.Count == 0 || sky.Furthest > 98) bad.Add($"{nth}: {sky.Mind.GaveUp}, burnt {sky.Burns.Count} times, {sky.Furthest:0.0} m away, {low:0.0} m low");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of 12\n" + string.Join("\n", bad));
    }

    /// <summary>The warning: a roar, then time enough to get away, and a place that is settled.</summary>
    [Fact]
    public void FromTheRoarToTheFireThereIsTimeAndThePlaceIsSettledBefore()
    {
        for (var nth = 0; nth < 4; nth++)
        {
            var sky = Hunting(nth: nth);
            double? settled = null;
            Vector3 place = default;
            Assert.True(sky.Until(() => sky.Count(DragonMoment.Burns) > 0, each: () =>
            {
                if (settled is not null || sky.Mind.Settled is not { } dive) return;
                (settled, place) = (sky.Clock, dive.From);
            }));
            var roar = sky.Moments.Last(m => m.What == DragonMoment.Roars).At;
            Assert.True(sky.When(DragonMoment.TipsOver) - roar >= DragonNumbers.WarnsLeast);
            Assert.True(sky.Clock - roar >= DragonNumbers.WarnsForFire, $"only {sky.Clock - roar:0.0} s of warning");
            Assert.InRange(sky.Clock - settled!.Value, DragonNumbers.SettlesBefore - 0.05, DragonNumbers.SettlesBefore + DragonNumbers.ThinksEvery + 0.05);
            Assert.InRange(sky.Clock - sky.When(DragonMoment.Breathes), DragonNumbers.FireFalls - 0.1, DragonNumbers.FireFalls + 0.1);
            Assert.Equal(place, sky.Mind.Fire!.From);
            // The flames really leave the mouth there.
            Assert.InRange(Vector3.Distance(DragonAim.Lands(sky.At, sky.Last.Order.Attitude, default)!.Value, place), 0, 10);
        }
    }

    [Fact]
    public void SixMetresToTheSideAreEnough()
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Settled is not null));
        var dive = sky.Mind.Settled!.Value;
        var on = Vector3.Normalize(dive.To - dive.From);
        // They run once the place is settled, 5 m a second, and need a moment to see it.
        var from = sky.Clock + 0.3;
        sky.Until(() => sky.Mind.Mood == DragonMood.Circles, each: () =>
        {
            var gone = Math.Clamp((sky.Clock - from) * 5, 0, 6);
            sky.Players[0] = Player() with { At = new Vector3(on.Z, 0, -on.X) * (float)gone };
        });
        Assert.Equal(1, sky.Count(DragonMoment.Burns));
        Assert.Empty(sky.Burns);
    }

    [Theory]
    [InlineData("roof")]
    [InlineData("base")]
    [InlineData("wall")]
    [InlineData("glider")]
    public void WhoGetsUnderARoofInTimeSeesItTurnAway(string how)
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives));
        var hidden = sky.Clock + 1;
        sky.Until(() => sky.Mind.Mood == DragonMood.Circles, each: () =>
        {
            if (sky.Clock < hidden) return;
            sky.Players[0] = how switch
            {
                "roof" => Player() with { Open = 0 },
                "base" => Player() with { AtBase = true },
                "glider" => Player() with { Flies = true },
                _ => Player(),
            };
            if (how == "wall") sky.Free = (_, _) => false;
        });
        Assert.Equal((1, 0, 0), (sky.Count(DragonMoment.BreaksOff), sky.Count(DragonMoment.Breathes), sky.Count(DragonMoment.Burns)));
        Assert.True(sky.Lowest > DragonNumbers.Low + 10);
        Assert.False(sky.Book.InPeace("p1"));
        Assert.DoesNotContain("plunge_out_fire", sky.Clips);
        Assert.DoesNotContain("pull_out_fire", sky.Clips);
    }

    /// <summary>All mods together get only so many looks in a step from the server. A look that nobody could take is no wall: the first dives in the lab ended with one.</summary>
    [Theory]
    [InlineData(2, DragonNumbers.JetTakes)]
    [InlineData(6, 6 * DragonNumbers.GroundTakes)]      // the jet is there for a moment only: when nobody can look in it, it burns nobody, and the grass does
    public void ALookNobodyCouldTakeIsTakenAgain(int oneOf, double burnsAtLeast)
    {
        for (var nth = 0; nth < 8; nth++)
        {
            var (sky, asked) = (Hunting(nth), nth);
            sky.Blind = () => asked++ % oneOf != 0;
            sky.Finish();
            Assert.Equal((1, 0, 1), (sky.Count(DragonMoment.TipsOver), sky.Count(DragonMoment.BreaksOff), sky.Count(DragonMoment.Burns)));
            Assert.InRange(sky.Burns.Sum(b => b.What.Share), burnsAtLeast - 1e-9, DragonNumbers.TakesMost + 1e-9);
        }
    }

    /// <summary>The first meadow of the lab has a hill of 11 m beside it, 32 m from its middle: the dragon tipped over, saw it, gave up, and that was its visit. It waits on its circle
    /// for a side from which nothing is in the way.</summary>
    [Fact]
    public void WithAHillBesideItsPreyItComesFromAnotherSide()
    {
        for (var nth = 0; nth < 12; nth++)
        {
            var sky = Hunting(nth);
            sky.Land = p => p is { X: > 32 and < 60, Z: > -25 and < 25 } ? 15 : 0;
            sky.Finish();
            Assert.Equal((1, 0, 1), (sky.Count(DragonMoment.TipsOver), sky.Count(DragonMoment.BreaksOff), sky.Count(DragonMoment.Burns)));
        }
    }

    /// <summary>The three low-over-the-ground rays of a pass, one for each wing and one for its body.</summary>
    private static bool WayClear(Sky sky, DragonDive dive, float preyY)
    {
        var on = Vector3.Normalize((dive.To - dive.From) with { Y = 0 });
        foreach (var off in new[] { DragonNumbers.Wing, -DragonNumbers.Wing, 0 })
        {
            var aside = new Vector3(on.Z, 0, -on.X) * (float)off;
            Vector3 start = dive.From + aside, end = dive.To + on * 20 + aside;
            start.Y = end.Y = preyY + dive.Pass.Low;
            if (sky.Clear(start, end) != true) return false;
        }
        return true;
    }

    /// <summary>When its prey runs across a clearing towards a hillside during the dive, the dragon rechecks the shifted route and does not commit with a wing in the hillside.</summary>
    [Fact]
    public void ItDoesNotFollowARunnerIntoAHillside()
    {
        List<string> bad = [];
        var wayBlocked = 0;
        for (var nth = 0; nth < 8; nth++)
        {
            var sky = Hunting(nth);
            var (sin, cos) = MathF.SinCos(nth * MathF.PI / 4);
            var (towards, perp) = (new Vector3(sin, 0, cos), new Vector3(cos, 0, -sin));
            sky.Land = p => Vector3.Dot(p, towards) is >= 31 and < 61 && Math.Abs(Vector3.Dot(p, perp)) < 35 ? 18 : 0;
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives, 200), $"{nth}: never dived");
            var began = sky.Clock + 0.3;
            DragonDive? settled = null;
            float settledPreyY = 0;
            Assert.True(sky.Until(() => sky.Mind.Mood != DragonMood.Dives, 30, each: () =>
            {
                if (sky.Clock > began)
                {
                    var far = (float)Math.Min((sky.Clock - began) * 3.5, 14);
                    sky.Players[0] = Player() with { At = towards * far };
                }
                if (settled is null && sky.Mind.Settled is { } dive) (settled, settledPreyY) = (dive, sky.Players[0].At.Y);
            }));
            if (settled is { } chosen && !WayClear(sky, chosen, settledPreyY))
                bad.Add($"{nth}: settled on blocked route ({chosen.From} -> {chosen.To}) with prey at {sky.Players[0].At}");
            if (sky.Mind.GaveUp == DragonGaveUp.WayBlocked) wayBlocked++;
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of 8 committed into hillside:\n" + string.Join("\n", bad));
        Assert.True(wayBlocked >= 4, $"only {wayBlocked} of 8 broke off with WayBlocked");
    }

    /// <summary>A late sideways move or a downhill drop into an obstacle beside the pass is checked before committing, and a runner on clear ground is still hunted when some looks wait.</summary>
    [Fact]
    public void ItRechecksALateMoveBeforeSettlingAndHuntsARunnerWithPartialLooks()
    {
        // Late sideways step right before settling (left and right wings): the hillside starts 2.5 m outside the initial wing, so the first descent is clear.
        foreach (var sign in new[] { 1f, -1f })
        {
            var sky = Hunting();
            List<(Vector3 From, Vector3 To)> initial = [];
            var dived = false;
            sky.Free = (from, to) =>
            {
                if (dived && initial.Count < 3 && Math.Abs(from.Y - to.Y) < 0.01f) initial.Add((from, to));
                return true;
            };
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives, 200));
            dived = true;
            for (var i = 0; i < 4; i++) sky.Step();
            Assert.Equal(3, initial.Count);
            var on = Vector3.Normalize((initial[2].To - initial[2].From) with { Y = 0 });
            var side = new Vector3(on.Z, 0, -on.X) * sign;
            sky.Land = p => Vector3.Dot(p, side) >= DragonNumbers.Wing + 2.5f ? 24 : 0;
            var started = sky.Clock;
            DragonDive? settled = null;
            Assert.True(sky.Until(() => sky.Mind.Mood != DragonMood.Dives, 30, each: () =>
            {
                var step = (float)Math.Clamp((sky.Clock - started - 2.0) * 3.5, 0, 5);
                sky.Players[0] = Player() with { At = side * step };
                settled ??= sky.Mind.Settled;
            }));
            Assert.Null(settled);
            Assert.Equal(DragonGaveUp.WayBlocked, sky.Mind.GaveUp);
            Assert.Equal(0, sky.Count(DragonMoment.Burns));
        }

        // Running downhill lowers the pass into a 10 m rise beside the strip that was clear at height 11 m.
        {
            var sky = Hunting();
            List<(Vector3 From, Vector3 To)> initial = [];
            var dived = false;
            sky.Free = (from, to) =>
            {
                if (dived && initial.Count < 3 && Math.Abs(from.Y - to.Y) < 0.01f) initial.Add((from, to));
                return true;
            };
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives, 200));
            dived = true;
            for (var i = 0; i < 4; i++) sky.Step();
            var on = Vector3.Normalize((initial[2].To - initial[2].From) with { Y = 0 });
            var right = new Vector3(on.Z, 0, -on.X);
            sky.Land = p => Vector3.Dot(p, right) >= DragonNumbers.Wing - 1 ? 10 : 0;
            var started = sky.Clock;
            DragonDive? settled = null;
            Assert.True(sky.Until(() => sky.Mind.Mood != DragonMood.Dives, 30, each: () =>
            {
                var drop = (float)Math.Clamp((sky.Clock - started) * 1.5, 0, 3);
                sky.Players[0] = Player() with { At = new(0, -drop, 0) };
                settled ??= sky.Mind.Settled;
            }));
            Assert.Null(settled);
            Assert.Equal(DragonGaveUp.WayBlocked, sky.Mind.GaveUp);
            Assert.Equal(0, sky.Count(DragonMoment.Burns));
        }

        // Runner across clear ground with every second server look unavailable: should still commit and burn on several seeds.
        var burnt = 0;
        for (var nth = 0; nth < 12; nth++)
        {
            var (sky, asked) = (Hunting(nth), nth);
            sky.Blind = () => asked++ % 2 != 0;
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives, 200));
            var (from, way) = (sky.Clock, nth * MathF.Tau / 8);
            sky.Until(() => sky.Mind.Mood != DragonMood.Dives, 30, each: () =>
                sky.Players[0] = Player() with { At = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)) * 2 * (float)(sky.Clock - from) });
            if (sky.Count(DragonMoment.Burns) > 0) burnt++;
        }
        Assert.InRange(burnt, 2, 12);
    }

    /// <summary>On a hillside its fire is reckoned for the slope: it lies on the ground, on its prey, and nothing of the dragon comes near the ground.</summary>
    [Theory]
    [InlineData(0.15f, 0)]
    [InlineData(0.15f, 60)]
    [InlineData(0.25f, 0)]
    [InlineData(0.25f, 130)]
    [InlineData(0.35f, 0)]
    [InlineData(0.35f, 45)]
    [InlineData(0.35f, 90)]
    [InlineData(0.35f, 200)]
    public void OnAHillsideItsFireLiesOnTheGround(float steep, float towards)
    {
        var (x, z) = (steep * MathF.Sin(towards * MathF.PI / 180), steep * MathF.Cos(towards * MathF.PI / 180));
        var dived = 0;
        for (var nth = 0; nth < 6; nth++)
        {
            var sky = Hunting(nth);
            sky.Land = p => x * p.X + z * p.Z;
            var air = double.MaxValue;
            DragonFire? fire = null;
            Assert.True(sky.Until(() => sky.Mind.Mood is DragonMood.Climbs or DragonMood.Leaves, 300, () =>
            {
                fire ??= sky.Mind.Fire;
                if (sky.Mind.Mood == DragonMood.Dives) air = Math.Min(air, sky.Feet);
            }));
            if (fire is null) continue;
            dived++;
            foreach (var place in new[] { fire.From, (fire.From + fire.To) / 2, fire.To }) Assert.Equal(sky.Land(place)!.Value, place.Y, 1f);
            Assert.NotNull(fire.Along(default));
            Assert.InRange(air, 2, 30);
            Assert.InRange(sky.Furthest, 0, DragonNumbers.SightAtLast + 0.5);
        }
        Assert.InRange(dived, 5, 6);
    }

    /// <summary>As low as the wood allows, and only where it doesn't allow the lowest: over trees of 13 m it burns less ground, over higher ones less still, and over the highest it finds no way.</summary>
    [Theory]
    [InlineData(5, 11, 45)]
    [InlineData(13, 15, 35)]
    [InlineData(17, 19, 25)]
    [InlineData(21, 0, 0)]
    public void OverAWoodItStaysHigherAndBurnsLess(double trees, double low, double burns)
    {
        var dived = 0;
        for (var nth = 0; nth < 6; nth++)
        {
            var sky = Hunting(nth);
            // Its looks along its way are level; those from its mouth to its prey come from above.
            sky.Free = (a, b) => Math.Abs(a.Y - b.Y) > 1 || a.Y > trees;
            DragonFire? fire = null;
            var warned = 0.0;
            sky.Until(() => sky.Mind.Mood is DragonMood.Climbs || sky.Mind.End is not null, 300, () =>
            {
                fire ??= sky.Mind.Fire;
                if (sky.Mind.Mood == DragonMood.Warns) warned += Dt;
            });
            if (fire is null) continue;
            dived++;
            Assert.Equal(burns, fire.Long, 0.2);
            Assert.InRange(sky.Lowest, low - 1.5, low + 4);
            Assert.NotNull(fire.Along(default));
            Assert.True(warned >= DragonNumbers.HigherAfter * Array.FindIndex(DragonNumbers.Passes, p => p.Low == (float)low), $"after {warned:0.0} s");
        }
        Assert.InRange(dived, low > 0 ? 5 : 0, low > 0 ? 6 : 0);
    }

    /// <summary>The ground before the place that burns counts too: it comes over no hill so low that it has to pull up early. In a lab it did: 60 m before its prey the land was 36 m higher, and it got 105 m away.</summary>
    /// <param name="high">How high a ridge of earth is that lies half round its prey, and <paramref name="off"/> how far from it. The nearer and higher, the fewer sides are left: of 12 visits at least <paramref name="least"/> burn it.</param>
    [Theory]
    [InlineData(12, 30, 8)]
    [InlineData(22, 30, 1)]
    [InlineData(30, 38, 1)]
    [InlineData(38, 45, 1)]
    [InlineData(25, 50, 6)]
    public void NoHillBeforeTheFireIsInItsWay(float high, float off, int least)
    {
        List<string> bad = [];
        var burnt = 0;
        for (var nth = 0; nth < 12; nth++)
        {
            var (sky, turn) = (Hunting(nth % 6), Quaternion.CreateFromAxisAngle(Vector3.UnitY, nth * MathF.PI / 6));
            var side = Vector3.Transform(Vector3.UnitZ, turn);
            // Up over 8 m, and down again.
            sky.Land = p => Vector3.Dot(p, side) > 0 ? high * (float)Math.Clamp(Math.Min(DragonPrey.Flat(p) - off, off + 20 - DragonPrey.Flat(p)) / 8, 0, 1) : 0;
            var air = 9999f;
            sky.Until(() => sky.Mind.Mood is DragonMood.Climbs or DragonMood.Leaves, 200, () =>
            {
                if (sky.Mind.Mood == DragonMood.Dives) air = Math.Min(air, sky.Feet);
            });
            sky.Until(() => sky.Mind.Mood is DragonMood.Circles or DragonMood.Leaves, 60);
            burnt += sky.Count(DragonMoment.Burns);
            // A dive once begun leads to a prey that stands still: a lab saw one given up a moment after it had tipped over, for another way that nobody had looked at.
            if (sky.Furthest > 98 || air < DragonNumbers.AirAtLast || sky.Mind.PulledUpAt is not null || sky.Count(DragonMoment.TipsOver) != sky.Count(DragonMoment.Burns))
                bad.Add($"{nth}: {sky.Mind.GaveUp}, {sky.Furthest:0.0} m away, {air:0.0} m of air at least, pulled up early at {sky.Mind.PulledUpAt} m");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of 12, {burnt} burnt\n" + string.Join("\n", bad));
        Assert.True(burnt >= least, $"only {burnt} of 12 burn it");
    }

    /// <summary>In a narrow valley there is no such side: it roars, circles on, and never dives.</summary>
    [Fact]
    public void WithHillsAllAroundItDoesNotDive()
    {
        var sky = Hunting();
        sky.Land = p => DragonPrey.Flat(p) is > 20 and < 90 ? 15 : 0;
        var refused = (Uneven: 0, Blocked: 0);
        sky.Until(() => sky.Mind.End is not null, 600, () => refused = (Math.Max(refused.Uneven, sky.Mind.Refused.Uneven), Math.Max(refused.Blocked, sky.Mind.Refused.Blocked)));
        Assert.Equal((0, 0), (sky.Count(DragonMoment.TipsOver), sky.Count(DragonMoment.Burns)));
        Assert.Contains(DragonMood.Warns, sky.Moods);
        // The log can say why.
        Assert.True(refused.Uneven + refused.Blocked > 20, refused.ToString());
        // It doesn't hang about: one roar for them, and away.
        Assert.Equal((1, DragonLeft.FoundNoWay), (sky.Moods.Count(m => m == DragonMood.Warns), sky.Mind.Left));
        Assert.InRange(sky.Clock, 0, 120);
    }

    /// <summary>No way leads to the first of the shroud's creatures. It goes for another one without a second roar, and when none leads there either, or there is none, it leaves.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void WithoutAWayToOneItLooksForAnotherOnceAndGoes(bool level, bool alone)
    {
        var sky = new Sky(Seed(false, 2), Player());
        sky.Shroud.Add(Creature(100, -34, 0));
        // A wall of earth round each of them.
        sky.Land = p => DragonPrey.Flat(p - new Vector3(-34, 0, 0)) is > 8 and < 16 || !level && DragonPrey.Flat(p - new Vector3(34, 0, 0)) is > 8 and < 16 ? 18 : 0;
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Warns));
        if (!alone)
            for (uint i = 0; i < 3; i++) sky.Shroud.Add(Creature(101 + i, 34 + i, i));
        sky.Until(() => sky.Mind.End is not null || level && sky.Count(DragonMoment.Burns) > 0, 600);
        // One as it comes, one for the first.
        Assert.Equal(2, sky.Count(DragonMoment.Roars));
        Assert.Equal((level ? 1 : 0, alone ? 1 : 2), (sky.Count(DragonMoment.Burns), sky.Moods.Count(m => m == DragonMood.Warns)));
        if (!level) Assert.Equal(DragonLeft.FoundNoWay, sky.Mind.Left);
        else Assert.All(sky.Burns, b => Assert.NotEqual(100u, b.What.Entity.Value));
    }

    /// <summary>Where nobody can look for long there may be a wall: no fire then, and nobody is burnt through one.</summary>
    [Fact]
    public void WhereNobodyCanLookAtAllItGivesUp()
    {
        var sky = Hunting();
        sky.Blind = () => true;
        Assert.True(sky.Until(() => sky.Count(DragonMoment.BreaksOff) > 0));
        Assert.Equal(DragonGaveUp.SomethingBetween, sky.Mind.GaveUp);
        Assert.InRange(sky.Clock - sky.When(DragonMoment.TipsOver), DragonNumbers.BlindMost - 0.01, DragonNumbers.BlindMost + 0.2);
        sky.Finish();
        Assert.Empty(sky.Burns);
        Assert.Equal(0, sky.Count(DragonMoment.Burns));
    }

    [Theory]
    [InlineData("steep")]
    [InlineData("hollow")]
    [InlineData("unknown")]
    [InlineData("walls")]
    public void WhereNoDiveIsPossibleThereIsNoneAndItLeavesInTheEnd(string land)
    {
        var sky = Hunting();
        if (land == "steep") sky.Land = place => place.X * 0.8f / DragonNumbers.MadeAt;   // steep enough for a wing of any size to be in it
        if (land == "hollow") sky.Land = place => (float)DragonPrey.Flat(place) * 0.5f;
        if (land == "unknown") sky.Land = place => DragonPrey.Flat(place) < 30 ? null : 0;
        if (land == "walls") sky.Free = (from, to) => Math.Abs(from.Y - to.Y) > 1;   // what it sees is free, its way low over the ground isn't
        sky.Finish();
        Assert.Equal(0, sky.Count(DragonMoment.Burns));
        Assert.Empty(sky.Burns);
        Assert.InRange(sky.Clock, 40, 400);
    }

    [Fact]
    public void ItGoesForTheShroudsCreaturesAndBurnsNoPlayerWithThem()
    {
        for (var nth = 0; nth < 4; nth++)
        {
            var sky = new Sky(Seed(false, 2, nth), Player());
            for (uint i = 0; i < 6; i++) sky.Shroud.Add(Creature(100 + i, 30 + 3 * i, 25 - 6 * i));
            sky.Finish();
            Assert.True(sky.Count(DragonMoment.Burns) >= 1);
            Assert.NotEmpty(sky.Burns);
            Assert.All(sky.Burns, b => Assert.True(b.What.Kills));
            Assert.False(sky.Book.InPeace("p1"));
        }
    }

    /// <summary>One hunt an hour for a player, whichever dragon it was.</summary>
    [Fact]
    public void WhoWasHuntedLessThanAnHourAgoIsLeftAlone()
    {
        // The one who has their peace stands nearer to the middle, and out of the other one's fire.
        var sky = Hunting(players: [Player(1), Player(2, 50)]);
        sky.Book.Hunts("p1");
        HashSet<uint> prey = [];
        Assert.True(sky.Until(() => sky.Mind.End is not null, 600, () => { if (sky.Mind.Prey is { } one) prey.Add(one.Entity.Value); }));
        Assert.Equal([2u], prey);
        Assert.Equal((false, true), (sky.Burns.Exists(b => b.What.Entity.Value == 1), sky.Burns.Exists(b => b.What.Entity.Value == 2)));
        var alone = Hunting();
        alone.Book.Hunts("p1");
        alone.Finish();
        Assert.Equal(0, alone.Count(DragonMoment.TipsOver));
    }

    /// <summary>All those it never hunts, on a visit that is meant for players.</summary>
    [Theory]
    [InlineData("new")]
    [InlineData("first spawn")]
    [InlineData("roof")]
    [InlineData("base")]
    public void AVisitEndsWithoutADiveWhereNobodyMayBeHunted(string why)
    {
        var sky = Hunting(players: why switch
        {
            "new" => Player() with { Level = 9 },
            "first spawn" => Player() with { FromFirstSpawn = 299 },
            "roof" => Player() with { Open = 0 },
            _ => Player() with { AtBase = true },
        });
        sky.Finish();
        Assert.Equal(0, sky.Count(DragonMoment.TipsOver));
        Assert.Empty(sky.Burns);
    }

    /// <summary>A player who walks into the strip that is meant for one of the shroud's creatures, far enough from that one itself.</summary>
    [Fact]
    public void ItSparesTheShroudsCreatureWhenAPlayerComesIntoItsFire()
    {
        var sky = new Sky(Seed(false), Player(1, -30));
        sky.Shroud.Add(Creature(100, 18, 0));
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives));
        // Behind it, seen from the dragon.
        sky.Until(() => sky.Mind.Mood == DragonMood.Circles, each: () =>
        {
            if (sky.Mind.Settled is not null) return;
            var on = Vector3.Normalize((new Vector3(18, 0, 0) - sky.At) with { Y = 0 });
            sky.Players[0] = Player() with { At = new Vector3(18, 0, 0) + on * 16 };
        });
        Assert.Equal((1, 0), (sky.Count(DragonMoment.BreaksOff), sky.Count(DragonMoment.Burns)));
    }

    /// <summary>No building, no horse, no pet: whoever burns is a player or one of the shroud's creatures it was told of, by name.</summary>
    [Fact]
    public void NothingBurnsButWhomItWasToldOf()
    {
        for (var nth = 0; nth < 6; nth++)
        {
            var sky = new Sky(Seed(nth % 2 == 0, 3, nth), Player(1) with { Horse = new(50) }, Player(2, 2) with { Horse = new(51) });
            for (uint i = 0; i < 4; i++) sky.Shroud.Add(Creature(100 + i, 40, 10 - 9 * i));
            sky.Finish();
            Assert.NotEmpty(sky.Burns);
            Assert.All(sky.Burns, b => Assert.True(b.What.Entity.Value is 1 or 2 or >= 100 and < 104, $"{b.What.Entity} burns"));
        }
    }

    [Fact]
    public void SomeVisitsOnlyPassByAndMostAreNotForPlayers()
    {
        int hunts = 0, burns = 0, quiet = 0;
        const int all = 60;
        for (ulong seed = 1; seed <= all; seed++)
        {
            var sky = new Sky(WildDice.Mix(seed), Player());
            for (uint i = 0; i < 3; i++) sky.Shroud.Add(Creature(100 + i, 40, 10 - 9 * i));
            sky.Finish();
            if (sky.Book.InPeace("p1")) hunts++;
            else if (sky.Count(DragonMoment.Burns) > 0) burns++;
            else quiet++;
            Assert.InRange(sky.Count(DragonMoment.TipsOver), 0, DragonNumbers.MostDives);
        }
        Assert.InRange(hunts, all * 0.12, all * 0.4);
        Assert.InRange(quiet, all * 0.08, all * 0.45);
        Assert.True(burns > hunts, $"{hunts} for players, {burns} for the shroud's creatures, {quiet} only passed by");
    }

    // ------------------------------------------------------------------------------------------------------------- hurt

    [Fact]
    public void WhoeverHurtsItBadlyIsNextWhateverTheVisitWasFor()
    {
        var sky = new Sky(Seed(false, 2), Player(1), Player(2, 30)) { Rules = new() { Hunt = DragonsHuntPlayers.WhenAttacked } };
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Hit(2, 0.35);
        sky.Finish();
        Assert.Equal([2u], sky.Burns.Select(b => b.What.Entity.Value).Distinct());
        // Once: not again at the same one, though it had more dives in it and is still angry.
        Assert.Equal(1, sky.Count(DragonMoment.TipsOver));
        Assert.Contains("hit_air", sky.Clips);
    }

    /// <summary>Farther off the game doesn't draw it (23 December), so nothing leads it there: not its prey at the edge, and not a dive it gives up.</summary>
    [Theory]
    [InlineData(46, 99)]
    [InlineData(46, 1)]
    [InlineData(46, 3)]
    [InlineData(46, 4.5)]
    [InlineData(35, 99)]
    [InlineData(35, 3)]
    [InlineData(20, 1)]
    [InlineData(20, 4.5)]
    // In the middle of its turn, just before the fire.
    [InlineData(46, 5.75)]
    [InlineData(35, 5.75)]
    [InlineData(35, 6.25)]
    [InlineData(20, 6.25)]
    public void WhereverItsPreyStandsItStaysNearEnoughToBeSeen(float far, double givesUpAfter)
    {
        List<string> wrong = [];
        for (var nth = 0; nth < 12; nth++)
        {
            var sky = new Sky(Seed(false, 2, nth), Player());
            var (sin, cos) = MathF.SinCos(nth * MathF.PI / 6);
            for (uint i = 0; i < 4; i++) sky.Shroud.Add(Creature(100 + i, (far + i) * sin, (far + i) * cos));
            var tips = 999.0;
            sky.Free = (_, _) => sky.Clock < tips + givesUpAfter;
            double most = 0, opens = 0, open = 99;
            var worst = "";
            HashSet<DragonGaveUp> gaveUp = [];
            Assert.True(sky.Until(() => sky.Mind.End is not null, 600, () =>
            {
                gaveUp.Add(sky.Mind.GaveUp);
                if (sky.Last.Moments?.Contains(DragonMoment.TipsOver) == true) tips = sky.Clock;
                if (sky.Mind.Mood == DragonMood.Circles) tips = 999;
                if (sky.Last.Began && sky.Last.Clip == DragonClips.PlungeFireIn) opens = sky.Clock;
                if (sky.Last.Moments?.Contains(DragonMoment.Breathes) == true) open = Math.Min(open, sky.Clock - opens);
                var off = DragonWay.FeetOff(sky.At, sky.Last.Order.Attitude, sky.Mind.Eyes);
                if (off > most) (most, worst) = (off, $"{sky.Mind.Mood} {sky.At.Y:0} m up");
            }));
            // So late the flame may have left its mouth in some of the directions: then it burns, and there is nothing left to give up.
            var did = sky.Count(givesUpAfter > 9 ? DragonMoment.Burns : DragonMoment.BreaksOff) + (givesUpAfter > 6 ? sky.Count(DragonMoment.Breathes) : 0);
            if (most > 98.5 || open < DragonClips.DiveFireIn.Seconds - 0.15 || did < 1)
                wrong.Add($"{nth}: {most:0.0} m away ({worst}), its mouth opens {open:0.00} s before the flame, {sky.Count(DragonMoment.TipsOver)} dives, {did} as they should be; gave up: {string.Join(", ", gaveUp)}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    /// <summary>It follows its prey until the place is settled and doesn't aim ahead of it: whoever stands is burnt, whoever strolls often, and whoever runs on without a stop never.</summary>
    [Theory]
    [InlineData(0, 12, 12)]
    [InlineData(2, 2, 11)]
    [InlineData(7, 0, 0)]
    public void WhoRunsOnIsNotBurnt(float speed, int least, int most)
    {
        var burnt = 0;
        for (var nth = 0; nth < 12; nth++)
        {
            var sky = Hunting(nth);
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives));
            var (from, way) = (sky.Clock, nth * MathF.Tau / 8);
            sky.Until(() => sky.Mind.Mood != DragonMood.Dives, each: () => sky.Players[0] = Player() with { At = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)) * speed * (float)(sky.Clock - from) });
            if (sky.Burns.Count > 0) burnt++;
        }
        Assert.InRange(burnt, least, most);
    }

    /// <summary>However its prey runs, up and down the way it comes: no clip of the fire twice, and the mouth is shut again only after the jet.</summary>
    [Fact]
    public void ItsMouthOpensOnceInADive()
    {
        var dives = 0;
        for (var nth = 0; nth < 12; nth++)
        {
            var sky = Hunting(nth);
            Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Dives));
            var from = sky.Clips.Count;
            sky.Until(() => sky.Mind.Mood != DragonMood.Dives, each: () =>
                sky.Players[0] = Player() with { At = new Vector3(0, 0, 5 * MathF.Sin((float)sky.Clock * 1.6f + nth)) });
            var shown = sky.Clips.Skip(from - 1).ToList();
            Assert.Equal(shown.Distinct().Count(), shown.Count);
            if (sky.Count(DragonMoment.Burns) > 0) dives++;
        }
        Assert.InRange(dives, 4, 12);
    }

    [Fact]
    public void WhereItHuntsOnlyWhoAttacksItItLeavesTheOthersAlone()
    {
        var sky = Hunting();
        sky.Rules = new() { Hunt = DragonsHuntPlayers.WhenAttacked };
        sky.Finish();
        Assert.Equal(0, sky.Count(DragonMoment.TipsOver));
    }

    [Fact]
    public void WhereItMayNotHuntPlayersItNeverDoesHoweverHurt()
    {
        var sky = new Sky(Seed(true, 3), Player()) { Rules = new() { Hunt = DragonsHuntPlayers.No } };
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Hit(1, 0.4);
        sky.Finish();
        Assert.Empty(sky.Burns);
        Assert.Equal(0, sky.Count(DragonMoment.TipsOver));
    }

    [Fact]
    public void BadlyHurtItFleesFast()
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Hit(1, 0.75);
        sky.Step();
        Assert.Equal(DragonMood.Leaves, sky.Mind.Mood);
        var fastest = 0f;
        Assert.False(sky.Until(() => false, 15, () => fastest = MathF.Max(fastest, sky.Last.Order.Velocity.Length())));
        Assert.Equal(DragonEnd.Flew, sky.Mind.End);
        Assert.InRange(fastest, 30, DragonNumbers.FleesAt + 0.1f);
        Assert.Equal(0.25, sky.Mind.Health, 6);
    }

    /// <summary>The fight itself never says "dead": it holds the last hit back, lets it fall, and ends with one that lies there (<see cref="DragonEnding"/>).</summary>
    [Theory]
    [InlineData("Circles")]
    [InlineData("Dives")]
    [InlineData("Climbs")]
    public void TheLastHitIsHeldBackAndItFallsAndLiesBeaten(string mood)
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood.ToString() == mood));
        for (var i = 0; i < 30; i++) sky.Step();
        sky.Hit(1, 0.4);
        sky.Hit(7, 9);
        Assert.Equal(DragonNumbers.HeldAt, sky.Health, 9);
        Assert.Equal(7u, sky.Mind.BeatenBy.Value);
        Assert.Equal([1u, 7u], sky.Mind.HurtBy.Select(h => h.Value).Order());
        // Nothing reaches it any more, and whatever the game does with its body's health changes nothing.
        Assert.Equal(0, sky.Mind.Hurt(new(1), 1));
        sky.Health = 1;
        var fell = sky.Clock;
        sky.Finish();
        Assert.Equal(DragonEnd.Beaten, sky.Mind.End);
        Assert.Equal(DragonNumbers.HeldAt, sky.Mind.Health, 9);
        Assert.Equal([DragonMood.Falls, DragonMood.Lies], sky.Moods.TakeLast(2));
        Assert.Equal((1, 1), (sky.Count(DragonMoment.HitsGround), sky.Count(DragonMoment.LiesStill)));
        Assert.InRange(sky.When(DragonMoment.LiesStill) - sky.When(DragonMoment.HitsGround), DragonClips.Crash.Seconds - 0.32 - 0.1, DragonClips.Crash.Seconds - 0.32 + 0.1);
        Assert.InRange(sky.Clock - sky.When(DragonMoment.LiesStill), DragonNumbers.LiesFor - 0.1, DragonNumbers.LiesFor + 0.1);
        Assert.InRange(sky.Feet, 0, 0.5f);
        // From the last hit on it does nothing any more: no roar, no fire, no wing beat.
        Assert.Equal([DragonMoment.HitsGround, DragonMoment.Settles, DragonMoment.Settles, DragonMoment.Settles, DragonMoment.LiesStill], sky.Moments.Where(m => m.At > fell + Dt / 2 && m.What != DragonMoment.StopsBreathing).Select(m => m.What));
        Assert.DoesNotContain(sky.Burns, b => b.At > fell);
        Assert.Equal(sky.Count(DragonMoment.Breathes), sky.Count(DragonMoment.StopsBreathing));
        // One that is beaten low has no time for the whole fall.
        Assert.Contains(string.Join(" ", sky.Clips[sky.Clips.IndexOf("fall_in")..]), new[] { "fall_in fall crash dead", "fall_in crash dead", "fall_in crash_low dead_low" });
        Assert.Equal(0, sky.Last.Order.Velocity.Length());
        Assert.Equal(0, sky.Last.Looks);
    }

    /// <summary>Before it tips over it looks whether its way low over the ground is free. As long as its prey stands still it flies just that way: a lab saw it change to another one a moment later, with
    /// something in it, and give up. Here nothing but the way it looked at is free, on a server that takes its time.</summary>
    [Fact]
    public void ToAPreyThatStandsStillItFliesTheWayItLookedAt()
    {
        List<string> bad = [], ways = [];
        for (var nth = 0; nth < 12; nth++)
        {
            var (sky, n) = (Hunting(nth), nth);
            if (nth % 2 == 1) sky.Ticks = () => 2 + ++n * 7 % 4;
            List<(Vector3 From, Vector3 To)> looked = [];
            var (dives, most) = (false, 0f);
            sky.Free = (from, to) =>
            {
                // Its look at its prey comes from above.
                if (Math.Abs(from.Y - to.Y) > 0.01f) return true;
                if (!dives) looked.Add((from, to));
                var off = looked.TakeLast(3).Min(l => MathF.Max(Vector3.Distance(l.From, from), Vector3.Distance(l.To, to)));
                most = MathF.Max(most, off);
                return off < 1.5f;
            };
            if (!sky.Until(() => sky.Count(DragonMoment.TipsOver) > 0, 200)) continue;
            dives = true;
            sky.Until(() => sky.Mind.Mood is DragonMood.Circles or DragonMood.Leaves, 60);
            ways.Add($"{most:0.0}");
            if (sky.Count(DragonMoment.Burns) != 1) bad.Add($"{nth}: {sky.Mind.GaveUp}, asked for a way {most:0.0} m beside the one it looked at");
        }
        Assert.True(bad.Count == 0, $"{bad.Count} of 12, metres beside it: {string.Join(" ", ways)}\n" + string.Join("\n", bad));
    }

    /// <summary>The ground it crashes on goes into its clips: as it lies from the way it looked at the first moment, and the same until its body is gone. It counts as level when nobody can look.</summary>
    [Theory]
    [InlineData(0.2f, -0.1f, 0)]
    [InlineData(-0.15f, 0.25f, 2)]
    [InlineData(0.6f, 0.1f, 0)]
    [InlineData(0.2f, -0.1f, 99)]
    public void TheGroundItCrashesOnGoesIntoItsClips(float x, float z, int blind)
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        Vector3 middle = default;
        // The game measures the air below its feet by itself; the looks for the slope come from higher up.
        sky.Land = p => sky.Mind.Mood == DragonMood.Lies && p.Y > sky.At.Y + 1 && blind-- > 0 ? null : x * (p.X - middle.X) + z * (p.Z - middle.Z);
        sky.Hit(7, 9);
        // Under where it falls the ground is as high as where the players stand.
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Lies, 40, () => middle = sky.Mind.Mood == DragonMood.Falls ? sky.At : middle));
        var looks = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, sky.Last.Order.Attitude) with { Y = 0 });
        for (var i = 0; i < 3; i++) sky.Step();
        double Slope(Vector3 way) => blind > 9 ? 0 : Math.Clamp((x * way.X + z * way.Z) / DragonFlight.GroundAt1, -1, 1);
        var wants = (-Slope(new(looks.Z, 0, -looks.X)), Slope(looks));
        while (sky.Mind.End is null)
        {
            Assert.Equal(wants.Item1, sky.Last.Turn, 0.06);
            Assert.Equal(wants.Item2, sky.Last.Climb, 0.06);
            sky.Step();
        }
        Assert.Equal(DragonEnd.Beaten, sky.Mind.End);
    }

    /// <summary>One that is killed where it stands lies there at once, on the ground as it is there: its clip is seen from the way it would have looked before its crash had turned it.</summary>
    [Fact]
    public void KilledWhereItStandsItLiesAsTheGroundDoes()
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.At = new(10, DragonNumbers.Turns.Y, 0);
        sky.Land = p => 0.2f * (p.X - 10);
        sky.Mind.Dies(0, default, DragonWay.Attitude(0.5f, 0, 0), [new(1)]);
        for (var i = 0; i < 4; i++) sky.Step();
        var from = 0.5 - DragonFlight.Steep.Turns * Math.PI / 180;
        Assert.Equal(-0.2 * Math.Cos(from) / DragonFlight.GroundAt1, sky.Last.Turn, 2);
        Assert.Equal(0.2 * Math.Sin(from) / DragonFlight.GroundAt1, sky.Last.Climb, 2);
        Assert.Equal(0, sky.Count(DragonMoment.HitsGround));
        Assert.Equal("dead", sky.Clips[^1]);
    }

    /// <summary>Whenever on a visit it gets the last hit: it comes down where players see it, not into the ground, and lies level.</summary>
    [Theory]
    [InlineData("Circles", 0.5, 5.0, 9.5, 14.0)]
    [InlineData("Dives", 0.5, 2.0, 3.5, 5.0)]
    [InlineData("Dives", 5.5, 6.0, 6.5, 7.0)]
    [InlineData("Dives", 7.5, 8.0, 8.5, 9.0)]
    [InlineData("Climbs", 0.2, 1.0, 2.0, 3.0)]
    [InlineData("Climbs", 4.0, 5.0, 6.5, 8.0)]
    [InlineData("Leaves", 1.0, 4.0, 7.0, 10.0)]
    public void WhereverItIsBeatenItComesDownWhereItIsSeen(string mood, params double[] after)
    {
        List<string> wrong = [], all = [];
        for (var nth = 0; nth < 3; nth++)
            foreach (var later in after)
            {
                var sky = Hunting(nth);
                Assert.True(sky.Until(() => sky.Mind.Mood.ToString() == mood));
                var from = sky.Clock;
                sky.Until(() => sky.Clock >= from + later);
                if (sky.Mind.End is not null) continue;
                var (part, high) = (sky.Mind.Mood, sky.At.Y);
                sky.Hit(7, 9);
                float lowest = 99, furthest = 0;
                Assert.True(sky.Until(() => sky.Count(DragonMoment.LiesStill) > 0, 40, () => (lowest, furthest) = (MathF.Min(lowest, sky.Feet), MathF.Max(furthest, (float)DragonPrey.Flat(sky.At - sky.Mind.Eyes)))));
                var line = $"{mood} +{later} s ({part}, {high:0} m up, visit {nth}, {sky.Clips[^1]}): down {DragonPrey.Flat(sky.At - sky.Mind.Eyes):0} m away, at most {furthest:0}, feet at least {lowest:0.0} m, {sky.When(DragonMoment.HitsGround) - from - later:0.0} s to the ground";
                all.Add(line);
                if (furthest > DragonNumbers.Sight + 4 || lowest < -0.3 || sky.Feet > 0.6 || Math.Abs(sky.Last.Order.Bank) > 0.1 || Math.Abs(sky.Last.Order.Pitch) > 0.1) wrong.Add(line);
            }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong) + "\n\nall:\n" + string.Join("\n", all));
        Assert.True(all.Count >= after.Length);
    }

    [Fact]
    public void WhereItCannotBeBeatenItFleesWithItsLastBreath()
    {
        var sky = Hunting();
        sky.Rules = new() { CanBeBeaten = false };
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Hit(1, 5);
        sky.Finish();
        Assert.Equal(DragonEnd.Flew, sky.Mind.End);
        Assert.Equal(0, sky.Count(DragonMoment.HitsGround));
    }

    // ------------------------------------------------------------------------------------------------------------- players come and go

    [Fact]
    public void WithoutAnybodyNearItLeaves()
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Players.Clear();
        var from = sky.Clock;
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Leaves, 30));
        Assert.InRange(sky.Clock - from, DragonNumbers.AloneFor - 0.1, DragonNumbers.AloneFor + 0.2);
        sky.Finish();
    }

    [Fact]
    public void WhenEverybodyIsAtHomeItLeaves()
    {
        var sky = new Sky(Seed(false, 3), Player(1), Player(2, 5));
        for (uint i = 0; i < 4; i++) sky.Shroud.Add(Creature(100 + i, 40, 10 - 9 * i));
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Players[0] = Player(1) with { AtBase = true };
        // One of them is still out there.
        sky.Until(() => false, DragonNumbers.AloneFor + 1);
        Assert.NotEqual(DragonMood.Leaves, sky.Mind.Mood);
        sky.Players[1] = Player(2, 5) with { AtBase = true };
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Leaves, 90));
    }

    [Fact]
    public void SwitchedOffWhileItIsThereItFliesAway()
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        sky.Rules = new() { Amount = WildDragonsAmount.Off };
        sky.Step();
        Assert.Equal(DragonMood.Leaves, sky.Mind.Mood);
    }

    [Fact]
    public void ItFollowsTheLargerPartOfAGroupThatSplits()
    {
        var sky = new Sky(Seed(false, 3), Player(1), Player(2, 5), Player(3, -5));
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Circles));
        var began = sky.Clock;
        sky.Until(() => sky.Clock > began + 18, each: () =>
        {
            var far = (float)Math.Min(5 * (sky.Clock - began), 70);
            (sky.Players[0], sky.Players[1], sky.Players[2]) = (Player(1, 0, far), Player(2, 5, far), Player(3, -5, -far));
        });
        Assert.InRange(sky.Mind.Middle.Z, 40, 72);
        Assert.InRange(sky.Mind.Middle.X, -1, 5);
    }

    /// <summary>Nobody sees it come out of nothing.</summary>
    [Fact]
    public void ItComesFromItsOwnSideButNotWhereSomebodyLooks()
    {
        // Straight on, as most people walk about: it comes high over their heads.
        Assert.Equal(40, DragonMind.ComesFrom(40, [Player()]));
        Assert.Equal(0, DragonMind.ComesFrom(0, [Player()]));
        // Somebody looks right there: the nearest side out of their sight.
        var side = DragonMind.ComesFrom(0, [Player() with { Looks = new(0, 1, 1) }]);
        Assert.InRange(Math.Abs(Handling.Off(side, 0)), 60, 180);
        // Straight up they see every side.
        Assert.Equal(40, DragonMind.ComesFrom(40, [Player() with { Looks = Vector3.UnitY }]));
    }

    /// <summary>And nobody sees it vanish: it goes up, and is gone when nobody looks at it, or after a while.</summary>
    [Fact]
    public void ItIsGoneWhenNobodyLooksAtIt()
    {
        var sky = Hunting();
        Assert.True(sky.Until(() => sky.Mind.Mood == DragonMood.Leaves));
        var left = sky.Clock;
        sky.Until(() => sky.Clock > left + 25, each: () => sky.Players[0] = Player() with { Looks = sky.At });
        Assert.Null(sky.Mind.End);
        Assert.True(sky.At.Y > DragonNumbers.ComesAt);
        sky.Players[0] = Player() with { Looks = -Vector3.UnitY };
        sky.Step();
        sky.Step();
        Assert.Equal(DragonEnd.Flew, sky.Mind.End);

        var stared = Hunting();
        Assert.True(stared.Until(() => stared.Mind.Mood == DragonMood.Leaves));
        left = stared.Clock;
        stared.Until(() => false, 60, () => stared.Players[0] = Player() with { Looks = stared.At });
        Assert.InRange(stared.Clock - left, DragonNumbers.LeavesMost - 0.1, DragonNumbers.LeavesMost + 0.2);
        Assert.InRange(stared.Furthest, 0, DragonNumbers.Sight + 3);
    }

    /// <summary>In one step the ground under a strip and beyond it, the way of both wings and its body, how the land rises about its prey, and the places before the strip for the body and both wings: that many only in the step it tips over. Of loaded land these cost no rays, but where nothing is loaded each of them is one, and all
    /// mods together may send 64.</summary>
    [Fact]
    public void ItAsksTheWorldLittle()
    {
        var sky = Hunting();
        sky.Finish();
        Assert.InRange(sky.MostRays, 1, DragonNumbers.GroundLooks + DragonNumbers.GroundBeyond + 3 + 4 + 22);
        foreach (var name in sky.Clips) Assert.Contains(DragonClips.All, c => c.Name == name);
    }

    /// <summary>What it shows on a dive, in this order.</summary>
    [Fact]
    public void ADiveWithFireShowsItsClipsInOrder()
    {
        for (var nth = 0; nth < 8; nth++)
        {
            var sky = Hunting(nth);
            double opens = 0, leaves = 0, pulls = 0, ends = 0;
            sky.Until(() => sky.Mind.Mood == DragonMood.Climbs, each: () =>
            {
                if (sky.Last.Began && sky.Last.Clip == DragonClips.PlungeFireIn) opens = sky.Clock;
                if (sky.Last.Began && sky.Last.Clip == DragonClips.PlungeOutFire) pulls = sky.Clock;
                if (leaves == 0 && sky.Count(DragonMoment.Breathes) > 0) leaves = sky.Clock;
                if (ends == 0 && sky.Count(DragonMoment.StopsBreathing) > 0) ends = sky.Clock;
            });
            sky.Until(() => sky.Mind.Mood == DragonMood.Circles);
            // Where the fire begins early there is no time to fall without it.
            Assert.Equal(["plunge_in_right", "plunge_fire_in"], sky.Clips.SkipWhile(c => c != "plunge_in_right").Where(c => c != "plunge").Take(2));
            Assert.Equal(["plunge_out_fire", "launch"], sky.Clips.SkipWhile(c => c != "plunge_out_fire").Take(2));
            // Its mouth is open before the flame leaves it and before it comes out of its fall, and closes after the last flame.
            Assert.True(Math.Min(leaves, pulls) - opens >= DragonClips.DiveFireIn.Seconds - 0.1, $"it opens at {opens:0.00}, the flame leaves it at {leaves:0.00}, it pulls out at {pulls:0.00}");
            Assert.InRange(ends, pulls + DragonClips.PullOutBurns - 0.1, pulls + DragonClips.PullOutBurns + 0.1);
            // Long enough for the loop of its voice, which begins when the lighting is over.
            Assert.True(ends - leaves > DragonKinds.LightsFor + 1, $"it breathes for {ends - leaves:0.00} s");
        }
    }

    /// <summary>Shut wings for long steep dives, the other one for short dips. Out of its circle it is always far enough down.</summary>
    [Fact]
    public void ItShutsItsWingsForALongDive()
    {
        var sky = Hunting();
        sky.Finish();
        Assert.Equal(["plunge_in_right", "plunge_out_fire"], sky.Clips.Where(c => c is "dive_in_right" or "plunge_in_right" or "pull_out_fire" or "plunge_out_fire" or "pull_out" or "plunge_out"));
        Assert.True(DragonClips.Shuts(55, 200));
        Assert.False(DragonClips.Shuts(54, 239));
        Assert.False(DragonClips.Shuts(78, 199));
    }
}
