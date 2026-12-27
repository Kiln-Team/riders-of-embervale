// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The leopard's way over the cliffs with somebody on her bare back (src/Wild/Cliffs): the round, the search for it, and the ride on it, on ground made up for each test.</summary>
public sealed class CliffTests : IDisposable
{
    private const double Dt = 1.0 / 30, High = 5;
    private static readonly EntityId Cat = new(40), Ann = new(16);

    private readonly IDisposable _lives = WildCat.Lives();
    private readonly FakeWild _wild = new();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true, KnowsFeet = true };
    /// <summary>How high the ground is: a terrace, from 14 m north of her on.</summary>
    private Func<Flat, double> _height = at => at.Z > 14 ? High : 0;

    public CliffTests()
    {
        _wild.Land = at => (Probe.Yes, new(at.X, _height(at), at.Z), true);
        _wild.World.Sight = Sees;
        _world.Sight = Sees;
        _world.Floor = at => _height(Flat.Of(at));
        _world.GroundAt = above => (Probe.Yes, above with { Y = _height(Flat.Of(above)) });
    }

    public void Dispose() => _lives.Dispose();

    private static WildLife Life => WildCat.Life;
    private static RunLife Run => Life.Runs!;
    private static CliffLife Cliffs => Run.Cliffs!;

    /// <summary>Nothing of the ground is between two places.</summary>
    private Probe Sees(WorldPosition from, WorldPosition to)
    {
        for (var i = 0; i <= 10; i++)
        {
            var (x, y, z) = (from.X + (to.X - from.X) * i / 10, from.Y + (to.Y - from.Y) * i / 10, from.Z + (to.Z - from.Z) * i / 10);
            if (_height(new(x, z)) > y) return Probe.No;
        }
        return Probe.Yes;
    }

    private CliffSearch Looks(double yaw = 0, int most = 6000)
    {
        var search = new CliffSearch(Run, Cliffs, Life, default, yaw);
        for (var i = 0; i < most && !search.Over; i++)
        {
            _wild.Looked = 0;
            search.Step(_wild, Dt);
            // Where the ground isn't there yet it asks for a few places more.
            Assert.InRange(_wild.Looked, 0, 2 * CliffNumbers.Asks);
        }
        Assert.True(search.Over, "it never ends");
        return search;
    }

    // ---------------------------------------------------------------------------------------------------------- the round

    [Fact]
    public void ARoundGoesToTheLeftThroughItsPlaceAndKnowsWhereSomebodyIsOnIt()
    {
        var round = new CliffRound(new(10, 20), 90, 120, []);
        Assert.Equal(0, round.At(0).To(new(10, 20)), 1e-9);
        // East first, and then to the north: that is to its left.
        Assert.True(round.At(10) is { X: > 18, Z: > 21 }, $"{round.At(10)}");
        for (var metres = 0.0; metres < 120; metres += 7)
        {
            Assert.Equal(0, round.At(round.Of(round.At(metres))).To(round.At(metres)), 1e-6);
            Assert.Equal(0, round.Outside(round.At(metres)), 1e-9);
            var (from, to) = (round.At(metres - 0.01), round.At(metres + 0.01));
            Assert.Equal(0, Handling.Off(from.Toward(to), round.Yaw(metres)), 1e-3);
            Assert.Equal(2, round.Outside(round.At(metres).Along(round.Yaw(metres) + 90, 2)), 1e-6);
        }
    }

    [Fact]
    public void TheNextLeapIsTheOneAhead()
    {
        CliffLeap first = new(20, 0, 28, 5, 6.2), second = new(70, 5, 80, 0, 2.2);
        var round = new CliffRound(default, 0, 120, [first, second]);
        Assert.Equal<(double, CliffLeap)?>((20, first), round.Next(0));
        Assert.Equal<(double, CliffLeap)?>((49, second), round.Next(21));
        Assert.Equal<(double, CliffLeap)?>((40, first), round.Next(100));
        Assert.Null(new CliffRound(default, 0, 120, []).Next(5));
    }

    [Fact]
    public void ALeapEndsWhereItIsToLand()
    {
        foreach (var leap in new CliffLeap[] { new(20, 0, 28, 5, 6.2), new(70, 5, 80, -3, 2.2), new(0, 1, 10, 1, 2.2) })
        {
            Assert.Equal(leap.FromY, leap.HeightAt(0), 1e-9);
            Assert.Equal(leap.ToY, leap.HeightAt(leap.Far), 1e-6);
            Assert.Equal(leap.FromY + leap.High, Enumerable.Range(0, 1001).Max(i => leap.HeightAt(leap.Far * i / 1000)), 0.01);
        }
    }

    // --------------------------------------------------------------------------------------------------------- the leaps

    private static double[] Ground(int pieces, params (int From, int Until, double High)[] terraces)
    {
        var all = new double[pieces];
        foreach (var (from, until, high) in terraces) Array.Fill(all, high, from, until - from);
        return all;
    }

    private static CliffLeap[]? Leaps(params (int From, int Until, double High)[] terraces) => CliffSearch.Leaps(Ground(60, terraces), 2, Run, Cliffs);

    [Fact]
    public void SheLeapsUpOneCliffAndDownTheOther()
    {
        var leaps = Leaps((12, 40, High))!;
        Assert.Equal(2, leaps.Length);
        var (up, down) = (leaps[0], leaps[1]);
        Assert.Equal((0.0, High, High, 0.0), (up.FromY, up.ToY, down.FromY, down.ToY));
        // Off the ground before the edge, over it with room, and down behind it: at a pace she can run.
        foreach (var leap in leaps)
        {
            var edge = leap == up ? 22 : 78;
            Assert.InRange(edge - leap.From, 0, 2 * CliffNumbers.Before);
            Assert.True(leap.To >= edge + 2);
            Assert.True(leap.HeightAt(edge - leap.From) >= Math.Max(leap.FromY, leap.ToY) * (leap == up ? 1 : 0) + CliffNumbers.Clears, $"{leap}");
            Assert.InRange(leap.Speed, Run.Speed * CliffNumbers.Slowest, Run.Speed * CliffNumbers.Fastest);
        }
    }

    [Theory]
    [InlineData(2.0, false)]
    [InlineData(3.0, true)]
    [InlineData(7.0, true)]
    [InlineData(7.5, false)]
    public void OnlyWhatSheDaresIsACliffForHer(double high, bool leaps) => Assert.Equal(leaps, Leaps((12, 40, high)) is not null);

    [Fact]
    public void WhereTheGroundGoesOnSheHasNothingToLeap()
    {
        Assert.Empty(Leaps()!);
        // A slope she can run up and down again.
        var slope = new double[60];
        for (var i = 0; i < 60; i++) slope[i] = Math.Min(i, 60 - i) * 0.9;
        Assert.Empty(CliffSearch.Leaps(slope, 2, Run, Cliffs)!);
    }

    [Fact]
    public void SheNeedsARunUpAndRoomToLand()
    {
        // The cliff is too near to where it begins.
        Assert.Null(Leaps((4, 40, High)));
        // The terrace is too short to land on and run up again.
        Assert.Null(Leaps((12, 16, High)));
        // Nor does she leap from one step of a stair to the next.
        Assert.Null(Leaps((12, 14, High), (14, 40, 2 * High)));
    }

    // -------------------------------------------------------------------------------------------------------- the search

    [Fact]
    public void SheFindsARoundUpACliffAndDownAgain()
    {
        var search = Looks();
        var round = search.Found;
        Assert.NotNull(round);
        Assert.Contains("takes one of 1", search.Told);
        Assert.Contains("+5.0 m after", search.Told);
        Assert.Contains("-5.0 m after", search.Told);
        Assert.Equal(2, round.Leaps.Count);
        Assert.Equal(0, round.At(0).To(default), 1e-9);
        Assert.Contains(round.Leaps, leap => leap.ToY > leap.FromY);
        Assert.Contains(round.Leaps, leap => leap.ToY < leap.FromY);
        foreach (var leap in round.Leaps)
        {
            Assert.Equal(leap.FromY, _height(round.At(leap.From)));
            Assert.Equal(leap.ToY, _height(round.At(leap.To)));
        }
        // And everything else of it is even.
        for (var metres = 0.0; metres < round.Length; metres += 0.25)
            if (!round.Leaps.Any(leap => metres >= leap.From - 0.25 && metres <= leap.To))
                Assert.Equal(_height(round.At(metres)), _height(round.At(metres + 0.25)));
    }

    [Fact]
    public void OnEvenGroundThereIsNone()
    {
        _height = _ => 0;
        var search = Looks();
        Assert.Null(search.Found);
        Assert.Contains("36 of 36 rounds; none found: 36 without a cliff", search.Told);
    }

    [Fact]
    public void SheLeapsOverNobodysHouse()
    {
        _wild.Land = at => (Probe.Yes, new(at.X, _height(at), at.Z), at.Z <= 14);
        var search = Looks();
        Assert.Null(search.Found);
        Assert.Contains("not on natural ground", search.Told);
    }

    [Fact]
    public void WhereTheRocksStandInTheWaySheTakesAnother()
    {
        var free = Looks().Found!;
        var stone = free.At(free.Leaps[0].From - 6);
        _wild.World.Sight = (from, to) => Flat.Of(from).To(stone) < 2.5 || Flat.Of(to).To(stone) < 2.5 ? Probe.No : Sees(from, to);
        if (Looks().Found is not { } other) return;
        for (var metres = 0.0; metres < other.Length; metres += 0.25)
            if (!other.Leaps.Any(leap => metres >= leap.From && metres <= leap.To)) Assert.True(other.At(metres).To(stone) > 1, "it goes through the stone");
    }

    [Fact]
    public void NoWaterIsOnHerRound()
    {
        _wild.World.Water = at => at.X > 6 && at.Y < 1;
        if (Looks().Found is not { } round) return;
        for (var metres = 0.0; metres < round.Length; metres += 0.5)
            if (!round.Leaps.Any(leap => metres >= leap.From && metres <= leap.To))
                Assert.True(round.At(metres).X <= 8 || _height(round.At(metres)) > 1);
    }

    [Fact]
    public void WhereTheGroundNeverComesTheSearchEnds()
    {
        _wild.Loads = _ => true;
        var search = Looks();
        Assert.Null(search.Found);
        Assert.Contains("36 where the ground never came", search.Told);
    }

    // --------------------------------------------------------------------------------------------------------- on the way

    private static Reins Reins => Mounts.Find(WildCat.Key)!.Reins;

    /// <summary>The body does exactly what it is told.</summary>
    private static List<(Flat At, RunStep Now)> Goes(RunWay way, double seconds, Flat at = default)
    {
        var all = new List<(Flat, RunStep)>();
        for (var t = 0.0; t < seconds; t += Dt)
        {
            var now = way.Step(Dt, at, 0);
            at = at.Along(now.Yaw - now.Turn * Dt / 2, now.Speed * Dt);
            all.Add((at, now));
        }
        return all;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    [InlineData(-120)]
    [InlineData(180)]
    public void SheTurnsToHerRoundAndStaysOnIt(double yaw)
    {
        var round = new CliffRound(default, yaw, 120, []);
        var way = new RunWay(Run, Reins, 0, (Flat _, double y, Flat _, out double there) => (there = y) == y ? Probe.Yes : Probe.No);
        way.Takes(round);
        var all = Goes(way, 16);
        Assert.False(way.Lost);
        Assert.InRange(all.Max(step => Math.Abs(round.Outside(step.At))), 0, 1.5);
        Assert.InRange(all.Skip(200).Max(step => Math.Abs(round.Outside(step.At))), 0, 0.5);
        Assert.Equal(Run.Speed, all[^1].Now.Speed, 0.1);
        // Round to the left, in the way of the round.
        Assert.InRange(Math.Abs(Handling.Off(all[^1].Now.Yaw, round.Yaw(round.Of(all[^1].At)))), 0, 8);
        Assert.InRange(all[^1].Now.Turn, -50, -20);
    }

    [Fact]
    public void WhereSomethingHasComeInItsWaySheGoesHerOrdinaryRound()
    {
        var round = new CliffRound(default, 0, 120, []);
        var stone = round.At(50);
        var way = new RunWay(Run, Reins, 0, (Flat _, double y, Flat to, out double there) => (there = y) == y && to.To(stone) < 3 ? Probe.No : Probe.Yes);
        way.Takes(round);
        var all = Goes(way, 20);
        Assert.False(way.Lost);
        Assert.True(all.Min(step => step.At.To(stone)) > 2.5, "she runs into it");
        Assert.InRange(all.Max(step => Math.Abs(round.Outside(step.At))), 5, 60);
    }

    // ---------------------------------------------------------------------------------------------------------- the ride

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SheCarriesThemUpTheCliffAndDownAgainAndEachLeapHasItsSign(int seed)
    {
        var round = Looks().Found!;
        _world.Places[Cat] = new(0, 0, 0);
        _world.Places[Ann] = new(1.6, 0, 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _world.SeatBody = Cat;
        var bucking = new Bucking((ulong)seed, HorseRarity.Legendary, 1, Life);
        var ride = new WildRide(_world, new HorseBody(Cat, CharacterKey.None, default, WildCat.Coat), Ann, _world.Characters[Ann], default, bucking, () => true, null!);
        var run = (RunRide)ride.Run!;
        run.Takes(round);
        ulong step = 0;
        // How long a sign has been there when its throw counts, for each of the row; and how often she stood up there and down here again.
        var (signed, since, ups, downs, above, wrong) = (new Dictionary<int, double>(), new Dictionary<int, double>(), 0, 0, false, 0);
        for (var t = 0.0; t < 90 && !ride.Over; t += Dt)
        {
            _world.Input.Current = FakeWorld.Keys(step + 1) with { Move = bucking.Sign ?? default };
            ride.Tick(new SaddleTick(++step, Dt), false);
            _world.Obey(Cat, Dt);
            _world.StepMoves();
            _world.SeatAll();
            if (!ride.Bucks) continue;
            if (bucking.Sign is not null) signed[bucking.At] = signed.GetValueOrDefault(bucking.At) + Dt;
            if (bucking.Phase == BuckPhase.Throwing && bucking.Into >= Run.Counts.From) since.TryAdd(bucking.At, signed.GetValueOrDefault(bucking.At));
            var (at, floor) = (_world.Places[Cat], _height(Flat.Of(_world.Places[Cat])));
            if (at.Y - floor > 1 && bucking.Now is not { Kind: BuckThrow.Leap }) wrong++;
            if (at.Y - floor > 0.01) continue;
            if (floor > 0 && !above) ups++;
            if (floor <= 0 && above) downs++;
            above = floor > 0;
        }
        Assert.Equal(WildRideEnd.Won, ride.End);
        Assert.False(run.Lost);
        Assert.True(ups >= 1 && downs >= 1, $"up {ups} times, down {downs} times");
        Assert.Contains("times at a cliff", Assert.Single(_world.Notes));
        Assert.True(wrong <= 3, $"{wrong} steps in the air without a leap of her row");
        Assert.True(since.Count >= 8, $"only {since.Count} throws");
        Assert.All(since, one => Assert.True(one.Value >= bucking.Answer - 3 * Dt, $"the sign of throw {one.Key} ({bucking.Row[one.Key].Kind}) was there for only {one.Value:0.00} s"));
    }

    [Fact]
    public void AServerThatLetsNothingJumpKeepsHerToHerRound()
    {
        var round = Looks().Found!;
        _world.JumpAvailable = false;
        _world.Places[Cat] = new(0, 0, 0);
        _world.Places[Ann] = new(1.6, 0, 0);
        _world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
        _world.SeatBody = Cat;
        var ride = new WildRide(_world, new HorseBody(Cat, CharacterKey.None, default, WildCat.Coat), Ann, _world.Characters[Ann], default, new Bucking(1, HorseRarity.Common, 1, Life), () => true, null!);
        ((RunRide)ride.Run!).Takes(round);
        var highest = 0.0;
        for (ulong step = 1; step < 300; step++)
        {
            ride.Tick(new SaddleTick(step, Dt), false);
            _world.Obey(Cat, Dt);
            _world.StepMoves();
            _world.SeatAll();
            highest = Math.Max(highest, _world.Places[Cat].Y);
            Assert.Null(((RunRide)ride.Run!).ToCliff);
        }
        Assert.Equal(0, highest, 0.01);
    }
}
