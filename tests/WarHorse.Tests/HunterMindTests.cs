// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A flat meadow for the mind of a hunting animal (src/Wild/Hunter/HunterMind.cs): where its body is, and what it said and did to people. A leap takes it where the orders say.</summary>
internal sealed class FakeProwl : IPlayHost
{
    internal WorldPosition At;
    internal double Yaw;
    internal Func<WorldPosition, (Probe, WorldPosition)> GroundAt = above => (Probe.Yes, above with { Y = 0 });
    /// <summary>How high the ground is.</summary>
    internal Func<Flat, double> Height = static _ => 0;
    internal bool Refuses;
    /// <summary>Seconds a body moves in one step (<see cref="SaddleTick.Moved"/>).</summary>
    internal double Moves = 1.0 / 30;
    internal List<ProwlOrder> Orders { get; } = [];
    internal List<Call> Calls { get; } = [];
    internal List<(EntityId Player, double Share, double Leaves)> Harmed { get; } = [];
    internal List<double> Hushed { get; } = [];
    /// <summary>Whom it threw down, where they are in its picture, and whether they had taken harm by then.</summary>
    internal List<(EntityId Player, WorldPosition Stands, double Yaw, double Ago, bool Harmed)> Knocked { get; } = [];

    internal List<KnockDown> Falls { get; } = [];

    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down)
    {
        var (found, at) = GroundAt(from);
        return found == Probe.Yes && (at.Y < from.Y - down || at.Y > from.Y) ? (Probe.No, default) : (found, at);
    }

    internal Func<WorldPosition, Probe> ClearFrom = _ => Probe.Yes;
    /// <summary>The same by both ends, for whoever has something in the land.</summary>
    internal Func<WorldPosition, WorldPosition, Probe>? Between;
    public Probe Clear(WorldPosition from, WorldPosition to) => Between?.Invoke(from, to) ?? ClearFrom(from);
    /// <summary>What lies between two places is still loading.</summary>
    internal bool Loads;
    public Probe AwaitsClear(WorldPosition from, WorldPosition to) => Loads ? Probe.Later : Clear(from, to);
    public bool Water(WorldPosition at) => false;

    public LeapAnswer Leap(in ProwlOrder order)
    {
        if (Refuses) return LeapAnswer.Refused;
        Orders.Add(order);
        var step = Moves;
        var up = At.Y + order.Velocity.Y * step;
        var to = new Flat(At.X + order.Velocity.X * step, At.Z + order.Velocity.Z * step);
        var ground = Height(to);
        var down = up <= ground && order.Velocity.Y <= 0;
        (At, Yaw) = (new(to.X, Math.Max(up, ground), to.Z), order.Yaw);
        return down ? LeapAnswer.Grounded : LeapAnswer.Airborne;
    }

    public void Says(Call call) => Calls.Add(call);
    public void Harms(EntityId player, double share, double leaves) => Harmed.Add((player, share, leaves));
    public void Strikes(EntityId player, double share, double leaves) => Assert.Fail("she has no blow that a shield keeps off");
    public void Hushes(EntityId player, double seconds) => Hushed.Add(seconds);

    /// <summary>Whether they have room to fall.</summary>
    internal Probe Room = Probe.Yes;
    public Probe Knocks(in WildVisitor who, KnockDown how, WorldPosition stands, double yaw, double ago)
    {
        if (Room != Probe.Yes) return Room;
        Knocked.Add((who.Entity, stands, yaw, ago, Harmed.Count > 0));
        Falls.Add(how);
        return Probe.Yes;
    }

    internal List<string> Told { get; } = [];
    internal List<string> Noted { get; } = [];
    public void Notes(string line) => Noted.Add(line);
    public void Tells(EntityId player, StableReply line) => Told.Add(line.Key);
    public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within) => null;
    public bool GetsOn(WildVisitor who) => throw new InvalidOperationException("nobody gets on in this game");
    public bool Won(WildVisitor who) => throw new InvalidOperationException("this game doesn't win it by itself");
}

public sealed class HunterMindTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private const uint Id = 5;
    private readonly IDisposable _lives = WildCat.Lives();
    private readonly FakeProwl _game = new();
    private readonly HunterMind _cat;
    private WildVisitor _who = new(new EntityId(500), Id, default, Looks: Vector3.UnitZ);
    private readonly List<WildVisitor> _others = [];
    private readonly List<Prowl> _phases = [Prowl.Creeps];
    private WildStep? _last;
    private double _clock;
    /// <summary>Seconds of the next steps. The game moves a body no further than <see cref="SaddleTick.Moved"/> in one.</summary>
    private double _dt = Dt;

    public HunterMindTests()
    {
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, HorseGifts.Average, WildCat.Coat));
        var walk = new WildWalk(mind.Mount);
        _cat = new HunterMind(Life, mind, () => walk, _game);
        Begins(14);
    }

    public void Dispose() => _lives.Dispose();

    private static HunterLife Life => WildCat.Life.Hunts!;

    /// <summary>So far behind the player, who looks along Z.</summary>
    private void Begins(double behind)
    {
        _game.At = new(0, 0, -behind);
        _cat.Begins(Id);
    }

    private void Step()
    {
        _game.Moves = SaddleTick.Moved(_dt);
        _last = _cat.Step(_dt, _game.At, _game.Yaw, [_who, .. _others]);
        _clock += _dt;
        if (_last is { } step)
        {
            var to = Flat.Of(_game.At).Along(step.Way, step.Speed * _game.Moves);
            (_game.At, _game.Yaw) = (new(to.X, 0, to.Z), step.Yaw);
        }
        if (_cat.Does != _phases[^1]) _phases.Add(_cat.Does);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++) Step();
    }

    private void Until(Func<bool> done, double within = 40)
    {
        for (var i = 0; i < within / Dt && !done(); i++) Step();
        Assert.True(done(), $"not within {within} s: {string.Join(" ", _phases)}, {Far:0.0} m off");
    }

    private double Far => Flat.Of(_game.At).To(Flat.Of(_who.At));

    private void Looks(double atZ) => _who = _who with { Looks = new(0, 0, (float)atZ) };

    /// <summary>They turn their back on it.</summary>
    private void TurnsAway()
    {
        var (x, z) = (_who.At.X - _game.At.X, _who.At.Z - _game.At.Z);
        if (x * x + z * z > 0.01) _who = _who with { Looks = Vector3.Normalize(new((float)x, 0, (float)z)) };
    }

    /// <summary>They step to the side of the way it is coming.</summary>
    private void StepsAside(double metres)
    {
        var way = Flat.Of(_game.At).Toward(Flat.Of(_who.At));
        var to = Flat.Of(_who.At).Along(way + 90, metres);
        _who = _who with { At = new(to.X, 0, to.Z) };
    }

    /// <summary>Until it is off the ground: from there on it can't change its mind.</summary>
    private void Flies() => Until(() => _cat.Does == Prowl.Leaps && _last is null);

    private void Dodges()
    {
        Flies();
        StepsAside(1.5);
        Until(() => _cat.Does is not (Prowl.Leaps or Prowl.Lands));
    }

    // ------------------------------------------------------------------------------------------------------------- where it comes from

    [Fact]
    public void ItComesBehindThemOutOfTheirSight()
    {
        var dice = new WildDice(3);
        for (var i = 0; i < 20; i++)
        {
            var place = HunterLeap.Behind(Life, 2.2, _who, false, [_who], _game, ref dice);
            Assert.NotNull(place);
            var (at, yaw) = place.Value;
            Assert.InRange(Flat.Of(at).To(default), Life.Behind.Least, Life.Behind.Most);
            Assert.True(at.Z < 0, $"{at}");
            Assert.False(HunterLeap.Faces(_who, at with { Y = Life.Height }, Life.Unseen));
            Assert.InRange(Math.Abs(Handling.Off(yaw, Flat.Of(at).Toward(default))), 0, 0.01);
        }
    }

    /// <summary>Another player who looks that way would see it come into the world.</summary>
    [Fact]
    public void ItDoesntComeWhereAnotherOneLooks()
    {
        var dice = new WildDice(3);
        var other = new WildVisitor(new EntityId(501), 6, new(0, 0, -55), Looks: Vector3.UnitZ);
        Assert.Null(HunterLeap.Behind(Life, 2.2, _who, false, [_who, other], _game, ref dice));
    }

    /// <summary>One look for a place from which it can walk to them, and the whole way from there.</summary>
    private WorldPosition? Walks(int nth, ref WildDice dice)
    {
        if (HunterLeap.Behind(Life, 2.2, _who, false, [_who], _game, ref dice, nth) is not { } place) return null;
        var comes = new HunterComes(Life, _who, place, nth);
        var found = Probe.Later;
        while (found == Probe.Later) found = comes.Step(_game);
        return found == Probe.Yes ? place.At : null;
    }

    /// <summary>Straight behind them a rock stands between, 8 m high. It comes from beside it, from where it can walk up to them; and where there is no such place it comes all the same.</summary>
    [Fact]
    public void ItComesFromWhereItCanWalkToThem()
    {
        var dice = new WildDice(3);
        var wide = 6.0;
        _game.GroundAt = above =>
        {
            var y = above.Z is < -14 and > -20 && Math.Abs(above.X) < wide ? 8 : 0;
            return y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        };
        var straight = HunterLeap.Behind(Life, 2.2, _who, false, [_who], _game, ref dice);
        Assert.InRange(Math.Abs(straight!.Value.At.X), 0, 0.1);
        List<WorldPosition> found = [];
        for (var nth = 0; nth < 40; nth++)
            if (Walks(nth, ref dice) is { } place)
                found.Add(place);
        Assert.InRange(found.Count, 10, 39);
        // Where its straight way crosses the rock's depth it is beside it.
        Assert.All(found, at => Assert.True(Math.Abs(at.X * 17 / at.Z) > wide - 1.5, $"{at}"));
        wide = 100;
        for (var nth = 0; nth < 40; nth++) Assert.Null(Walks(nth, ref dice));
        Assert.NotNull(HunterLeap.Behind(Life, 2.2, _who, false, [_who], _game, ref dice));
    }

    /// <summary>Straight behind them the last metres go up more steeply than it creeps (35 degrees). First it looks for a place beside that; only when it has found none does it come up there, and then it goes aside on its way.</summary>
    [Fact]
    public void UnderASlopeItDoesntCreepUpItComesOnlyWhereThereIsNothingBetter()
    {
        var dice = new WildDice(3);
        var wide = 6.0;
        _game.GroundAt = above =>
        {
            var y = Math.Abs(above.X) < wide ? 0.7 * Math.Clamp(above.Z + 14, -6, 0) : 0;
            return y < above.Y ? (Probe.Yes, above with { Y = y }) : (Probe.No, default);
        };
        List<WorldPosition> Found(int from, int looks) => [.. Enumerable.Range(0, looks).Select(nth => Walks(from + nth % 10, ref dice)).OfType<WorldPosition>()];

        var beside = Found(0, 40);
        Assert.InRange(beside.Count, 10, 39);
        Assert.All(beside, at => Assert.True(Math.Abs(at.X * 17 / at.Z) > wide - 1.5, $"{at}"));
        Assert.Contains(Found(HunterComes.Looks, 40), at => Math.Abs(at.X) < 4);
        wide = 100;
        Assert.Empty(Found(0, 40));
        Assert.NotEmpty(Found(HunterComes.Looks, 10));
    }

    // ------------------------------------------------------------------------------------------------------------------- coming up

    /// <summary>While the game has no looks left in two of three steps she creeps on as she did, and nobody is taken to have seen her. She lay down for each of those steps.</summary>
    [Fact]
    public void AStepWithoutAnAnswerDoesntStopHerOnHerWay()
    {
        Until(() => _last?.Shows == Life.Creep.Id);
        // They look her way, with something between.
        Looks(-1);
        var (step, free) = (0, _game.GroundAt);
        _game.GroundAt = above => step % 3 != 0 ? (Probe.Later, default) : free(above);
        _game.ClearFrom = from => step % 3 != 0 ? Probe.Later : from.Y == _who.At.Y + HunterLeap.Eyes ? Probe.No : Probe.Yes;
        var from = Far;
        for (; step < 45; step++)
        {
            Step();
            Assert.Equal((Prowl.Creeps, Life.Creep.Id), (_cat.Does, _last!.Value.Shows));
        }
        Assert.Equal(45 * Dt * Life.Creeps, from - Far, 2);
    }

    /// <summary>In a step in which the game has no looks left at the end of her sign she waits for the next one, ready to spring. She began the whole sign again (prowl-33).</summary>
    [Fact]
    public void WhatTheGameCannotSayAtOnceDoesntBeginHerSignAgain()
    {
        Until(() => _cat.Does == Prowl.Gathers);
        var (busy, free) = (true, _game.GroundAt);
        _game.GroundAt = above => busy ? (Probe.Later, default) : free(above);
        Run(Life.Gathers.Seconds + 0.3);
        Assert.Equal(Prowl.Gathers, _cat.Does);
        busy = false;
        Until(() => _cat.Does == Prowl.Leaps, 0.1);
        Assert.Single(_phases, Prowl.Gathers);
    }

    /// <summary>A server at ten steps a second moves a body only half as far in a second, and one that hangs for two seconds doesn't move it at all meanwhile. By the clock her leap was over half way, or where it had
    /// begun, high over the ground: she fell short of everybody, and Kiln held her up there.</summary>
    [Theory]
    [InlineData(0.1, 0), InlineData(0.07, 0), InlineData(Dt, 2), InlineData(0.1, 2)]
    [InlineData(Dt, 0.5), InlineData(0.1, 0.5)]
    public void OnASlowServerSheComesDownWhereSheLeaptToAsWell(double dt, double hangs)
    {
        Until(() => _cat.Does == Prowl.Gathers);
        _dt = dt;
        Until(() => _cat.Does == Prowl.Leaps);
        while (_game.Orders.Count < 3) Step();
        if (hangs > 0)
        {
            _dt = hangs;
            Step();
            _dt = dt;
        }
        Until(() => _cat.Does == Prowl.Lands, 8);
        Assert.InRange(_game.At.Y, 0, 1);
        var away = Life.Knocks!.Away;
        Assert.InRange(Far, away.Blow - 1.05, away.Blow + 0.8);
        Until(() => _cat.Does == Prowl.StepsOff, 8);
        // It reaches whoever stood still, and stands over them.
        Assert.Single(_game.Harmed);
        Assert.InRange(Far, 0.5, away.Over + 1);
        Assert.Equal(0, _game.At.Y);
    }

    /// <summary>What lies between them and her is still loading: she may be in their picture, and vanished before their eyes.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void AsLongAsTheWorldLoadsSomebodyMaySeeHer(bool faces)
    {
        _who = _who with { Looks = new(0, 0, faces ? -1 : 1) };
        // Asked without waiting, the game says that something is in the way.
        (_game.Loads, _game.ClearFrom) = (true, static _ => Probe.No);
        var her = new WorldPosition(0, 0, -10);
        Assert.Equal(faces ? Probe.Later : Probe.No, HunterLeap.Sees(_who, her with { Y = Life.Height }, Life.Unseen, _game));
        Assert.Equal(!faces, HunterLeap.Unseen(Life, her, [_who], _game));
        _game.Loads = false;
        Assert.True(HunterLeap.Unseen(Life, her, [_who], _game));
    }

    /// <summary>But not for ever: what it can't say for a second counts as a drop.</summary>
    [Fact]
    public void WhereTheGameNeverSaysSheDoesntLeap()
    {
        Until(() => _cat.Does == Prowl.Gathers);
        _game.GroundAt = static _ => (Probe.Later, default);
        Run(Life.Gathers.Seconds + 1.2);
        Assert.Equal(Prowl.Creeps, _cat.Does);
        Run(3);
        Assert.DoesNotContain(Prowl.Leaps, _phases);
    }

    [Fact]
    public void ItCreepsWhileTheyLookAwayAndLiesStillWhileTheyLook()
    {
        Run(2);
        Assert.InRange(Far, 14 - 2 * Life.Creeps - 0.1, 14 - 1);
        Assert.Equal(Life.Creep.Id, _last!.Value.Shows);

        Looks(-1);
        var held = _game.At;
        Run(2);
        Assert.Equal(held, _game.At);
        Assert.Equal(Life.Lies.Id, _last!.Value.Shows);

        Looks(1);
        Run(1);
        Assert.True(_game.At.Z > held.Z + 0.5);
        Assert.Equal(Life.Creep.Id, _last!.Value.Shows);
    }

    /// <summary>One growl when it is within 20 m, and it is over before it gathers.</summary>
    [Fact]
    public void ItGrowlsOnce()
    {
        Begins(24);
        Run(1);
        Assert.Empty(_game.Calls);
        Until(() => _game.Calls.Count > 0);
        var growled = _clock;
        Assert.InRange(Far, 19, Life.WarnsWithin);
        Until(() => _cat.Does == Prowl.Gathers);
        Assert.True(_clock - growled >= 2);
        Assert.Equal(Call.Warns, Assert.Single(_game.Calls));
    }

    [Fact]
    public void ItGathersNearAndLeapsWhereTheyStood()
    {
        Until(() => _cat.Does == Prowl.Gathers);
        Assert.InRange(Far, Life.LeapsWithin - 0.5, Life.LeapsWithin);
        var gathers = _clock;
        Until(() => _cat.Does == Prowl.Leaps);
        // Its feet push it off within the sign, and its place is faster under it in every step; only then it is off the ground, at the same moment as ever.
        var (from, last) = (_game.At.Z, 0.0);
        for (; _last is { } step; Step())
        {
            Assert.Equal(Life.Springs.Id, step.Shows);
            Assert.True(step.Speed > last, $"{step.Speed:0.0} after {last:0.0}");
            last = step.Speed;
        }
        Assert.InRange(_clock - gathers, Life.Gathers.Seconds - 0.05, Life.Gathers.Seconds + 0.08);
        Assert.InRange(_game.At.Z - from, 0.5, 1.8);
        var first = _game.Orders[0];
        Assert.InRange(first.Velocity.Z, last, last + 3);
        Assert.InRange(first.Velocity.Z, 8, Life.Fastest);
        Assert.InRange(first.Velocity.Y, 3, 9);
        Assert.Equal((0.0, false), (first.Nose, first.Lands));
        Until(() => _game.At.Y > 0.35, 1);
        Assert.InRange(_game.Orders[^1].Nose, 3, 30);
        Until(() => _cat.Does == Prowl.Lands, 2);
        Until(() => _game.At.Y == 0, 1);
        // Its feet are on the ground as its paws strike, and not a moment later: its clip was made for that.
        Assert.InRange(Far, Life.Knocks!.Away.Blow - 0.6, Life.Knocks.Away.Blow + 0.1);
        Run(Life.Skids.Struck);
        Assert.InRange(Far, Life.Knocks.Away.Over - 0.05, Life.Knocks.Away.Over + 0.05);
        Assert.InRange(_game.Orders.Max(o => o.Nose), 4, 20);
        Assert.InRange(_game.Orders.Min(o => o.Nose), -20, -0.5);
        Assert.Equal(0, _game.Orders[^1].Nose);
        Assert.True(_game.Orders[^1].Lands);
    }

    [Fact]
    public void SheDoesntSpringUpToSomebodyWhoLeftTheGroundInThePush()
    {
        Until(() => _cat.Does == Prowl.Leaps);
        _who = _who with { Away = true, At = _who.At with { Y = 20 } };
        Flies();
        Assert.InRange(_game.Orders[0].Velocity.Y, 3, 9);
        Until(() => _cat.Does == Prowl.Lost, 5);
        Assert.Empty(_game.Harmed);
    }

    [Fact]
    public void WhoStandsStillIsHit()
    {
        Until(() => _cat.Does == Prowl.Lands);
        Assert.Empty(_game.Harmed);
        Run(Life.HarmAfter + 0.05);
        Assert.Equal((_who.Entity, 0.2, 0.1), Assert.Single(_game.Harmed));
        Assert.Equal(Life.FallsFree, Assert.Single(_game.Hushed));
        Assert.Equal((1, 0), (_cat.Strikes, _cat.Misses));
    }

    /// <summary>At the blow both are where the two clips have them, and it stands over them at the end: also over somebody who took a step meanwhile that wasn't enough.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 0.8)]
    [InlineData(0, -1)]
    public void WhomItHitsLiesBeforeItsPaws(double aside, double onward)
    {
        Flies();
        // Slowly: so many metres a second.
        for (var i = 0; i < 40 && _cat.Does != Prowl.Lands; i++)
        {
            _who = _who with { At = new(_who.At.X + aside * Dt, 0, _who.At.Z + onward * Dt) };
            Step();
        }
        var away = Life.Knocks!.Away;
        Assert.InRange(Far, away.Blow - 1.05, away.Blow + 0.9);
        Until(() => _game.Knocked.Count > 0, 1);
        var (player, stands, yaw, ago, harmed) = Assert.Single(_game.Knocked);
        Assert.Equal((_who.Entity, false), (player, harmed));
        Assert.InRange(ago, 0, Dt + 0.001);
        Assert.InRange(Flat.Of(stands).To(Flat.Of(_who.At)), 0, 1);
        Until(() => _cat.Does == Prowl.StepsOff, 1);
        var here = Flat.Of(_game.At);
        Assert.InRange(here.To(Flat.Of(stands)), away.Over - 0.03, away.Over + 0.03);
        Assert.InRange(Math.Abs(Handling.Off(yaw, Flat.Of(stands).Toward(here))), 0, 1);
        Assert.InRange(yaw, 0, 360);
    }

    /// <summary>On a steep slope or before a wall nobody goes down. It comes down before their feet then: it stood in them up to its shoulders.</summary>
    [Fact]
    public void WhoHasNoRoomToFallIsHurtAndNotStoodIn()
    {
        _game.Room = Probe.No;
        Until(() => _game.Harmed.Count > 0);
        Run(Life.Skids.Struck);
        Assert.InRange(Far, Life.StopsShort - 0.05, Life.Knocks!.Away.Blow);
        Assert.Equal(1, _cat.Strikes);
        Assert.Contains("they stay on their feet", Assert.Single(_game.Noted));
    }

    /// <summary>On their back or on their face, the way it strikes them, and turned as little as that takes.</summary>
    [Theory]
    [InlineData(180.0, false, 180), InlineData(165.0, false, 165), InlineData(120.0, false, 160), InlineData(-120.0, false, 200)]
    [InlineData(0.0, true, 0), InlineData(15.0, true, 15), InlineData(-15.0, true, 345), InlineData(80.0, true, 20)]
    [InlineData(null, false, 180)]
    public void TheyFallTheWayItStrikesThem(double? faces, bool behind, double yaw)
    {
        var knocks = Life.Knocks!;
        var how = knocks.For(faces, 0);
        Assert.Same(behind ? knocks.Behind : knocks, how);
        Assert.Equal(yaw, how.Yaw(faces, 0), 6);
    }

    /// <summary>It brakes evenly from the blow on and is over them in the time its clip takes for it, never backwards.</summary>
    [Fact]
    public void ItComesToAStandOverThemInTime()
    {
        Until(() => _cat.Does == Prowl.Lands);
        var (last, speeds) = (_game.At.Z, new List<double>());
        for (var i = 0; i < 12; i++)
        {
            Step();
            speeds.Add((_game.At.Z - last) / Dt);
            last = _game.At.Z;
        }
        Assert.All(speeds.Zip(speeds.Skip(1)), two => Assert.True(two.First >= two.Second - 0.001, string.Join(" ", speeds.Select(s => $"{s:0.0}"))));
        Assert.InRange(speeds[0], 5, 10);
        Assert.InRange(speeds[(int)Math.Ceiling(Life.Skids.Struck / Dt)], 0, 0.001);
    }

    [Fact]
    public void WhoGetsAwayIsNotThrownDown()
    {
        Until(() => _cat.Does == Prowl.Lands);
        StepsAside(1.5);
        Run(1);
        Dodges();
        Assert.Empty(_game.Knocked);
    }

    [Fact]
    public void AStepAsideWhileItIsInTheAirIsAMiss()
    {
        Dodges();
        Assert.Empty(_game.Harmed);
        Assert.Equal((0, 1), (_cat.Strikes, _cat.Misses));
    }

    /// <summary>Who is gone when the paws come down takes no harm, and it counts as a miss.</summary>
    [Fact]
    public void WhoGetsAwayAtTheLastMomentTakesNoHarm()
    {
        Until(() => _cat.Does == Prowl.Lands);
        StepsAside(1.5);
        Run(1);
        Assert.Empty(_game.Harmed);
        Assert.Equal((0, 1), (_cat.Strikes, _cat.Misses));
    }

    [Theory]
    [InlineData("away"), InlineData("dead"), InlineData("left")]
    public void WhoLeavesInTheLastLeapDoesntWinIt(string how)
    {
        Dodges();
        Dodges();
        Flies();
        _who = how switch
        {
            "away" => _who with { Away = true },
            "dead" => _who with { Up = false },
            _ => _who with { Id = 77, At = new(0, 0, 300) },
        };
        Until(() => _cat.Does is Prowl.Lost or Prowl.Sits, 12);
        Assert.Equal(Prowl.Lost, _cat.Does);
        Assert.Equal(0u, _cat.Keeps);
        Assert.Empty(_game.Harmed);
        Assert.Empty(_game.Knocked);
    }

    [Fact]
    public void AHitTakesAShareAndNeverGoesBelowATenth()
    {
        Assert.Equal(20, HunterLeap.Harm(100, 100, Life.Harm, Life.Leaves));
        Assert.Equal(5, HunterLeap.Harm(15, 100, Life.Harm, Life.Leaves));
        Assert.Equal(0, HunterLeap.Harm(10, 100, Life.Harm, Life.Leaves));
        Assert.Equal(0, HunterLeap.Harm(3, 100, Life.Harm, Life.Leaves));
    }

    [Fact]
    public void AfterAMissItTurnsRoundAndGathersAgain()
    {
        Dodges();
        Assert.Contains(Prowl.Whirls, _phases);
        var calls = _game.Calls.Count;
        Until(() => _cat.Does == Prowl.Gathers);
        Assert.Equal(calls, _game.Calls.Count);
    }

    [Fact]
    public void NoEndlessWaitForATurnWhenTheyStandRightUnderIt()
    {
        for (var i = 0; i < 3; i++) Dodges();
        Until(() => _cat.Does == Prowl.Comes);
        for (var i = 0; i < 35 / Dt && _cat.Does == Prowl.Comes; i++)
        {
            var behind = Flat.Of(_game.At).Along(_game.Yaw + 180, 0.2);
            _who = _who with { At = new(behind.X, 0, behind.Z) };
            Step();
        }
        Assert.Equal(Prowl.SitsDown, _cat.Does);
    }

    [Fact]
    public void AfterThreeMissesItComesAndSitsByThem()
    {
        for (var i = 0; i < 3; i++) Dodges();
        Assert.Equal((3, 0), (_cat.Misses, _cat.Strikes));
        Until(() => _cat.Does == Prowl.Sits);
        Assert.Contains(Prowl.Comes, _phases);
        Assert.Contains(Prowl.SitsDown, _phases);
        Assert.InRange(Far, Life.Sits - 1, Life.Sits + 1);
        Assert.InRange(Math.Abs(Handling.Off(Flat.Of(_game.At).Toward(Flat.Of(_who.At)), _game.Yaw)), 0, 30);
        Assert.False(_cat.Plays);
        Run(1);
        Assert.Equal(Life.Sitting.Id, _last!.Value.Shows);
    }

    [Fact]
    public void AfterThreeHitsItGoesForTheDay()
    {
        for (var i = 0; i < 3; i++)
        {
            Until(() =>
            {
                TurnsAway();
                return _cat.Does == Prowl.Lands;
            });
            Until(() => _cat.Does != Prowl.Lands);
            // It gets off them first, backwards.
            Assert.Equal((Prowl.StepsOff, i == 2), (_cat.Does, _cat.GoneToday));
            var (from, yaw) = (Flat.Of(_game.At), _game.Yaw);
            Until(() => _cat.Does != Prowl.StepsOff, 3);
            Assert.InRange(Flat.Of(_game.At).To(from.Along(yaw + 180, 1.34)), 0, 0.05);
            Assert.Equal(i < 2 ? Prowl.GoesOff : Prowl.Flees, _cat.Does);
            Assert.Equal(i < 2 ? [] : ["wild/gone"], _game.Told);
        }
        Assert.Equal(3, _game.Harmed.Count);
        Until(() =>
        {
            TurnsAway();
            return _cat.Gone;
        });
    }

    /// <summary>Somebody else stands where she comes down, and the one she hunts has stepped aside: that is no leap that hit, or they would lose her by it.</summary>
    [Fact]
    public void WhoeverElseStandsUnderHerCostsTheOneSheHuntsNothing()
    {
        for (var i = 0; i < 4; i++)
        {
            _others.Clear();
            Until(() =>
            {
                TurnsAway();
                return _cat.Does == Prowl.Leaps && _last is null;
            });
            _others.Add(new(new EntityId(501), 6, _who.At));
            StepsAside(3);
            Until(() => _cat.Does is not (Prowl.Leaps or Prowl.Lands));
            Assert.Equal(i + 1, _game.Harmed.Count(h => h.Player == new EntityId(501)));
        }
        Assert.Equal((0, 0, false), (_cat.Strikes, _cat.Misses, _cat.GoneToday));
        Assert.Equal(Id, _cat.Prey);
    }

    /// <summary>She is theirs from the first leap they got away from, until she has had enough of it and runs.</summary>
    [Fact]
    public void SheIsWhoseWhoGotAwayFromHer()
    {
        Assert.Equal(0u, _cat.Keeps);
        Dodges();
        Assert.Equal(Id, _cat.Keeps);
        for (var i = 0; i < 2; i++) Dodges();
        Until(() => _cat.Does == Prowl.Sits);
        Assert.Equal(Id, _cat.Keeps);
        _cat.Hurt(Id);
        Step();
        _cat.Hurt(Id);
        Step();
        Assert.Equal(0u, _cat.Keeps);
    }

    /// <summary>Whoever got away from her dies, leaves the server or goes away: she is nobody's then, and goes.</summary>
    [Theory]
    [InlineData("dies", 1), InlineData("leaves", 1), InlineData("goes", 60)]
    public void WhoGotAwayFromHerDoesntKeepHerForEver(string how, double within)
    {
        Dodges();
        Until(() => _cat.Does == Prowl.Creeps);
        Assert.Equal(Id, _cat.Keeps);
        _who = how switch { "dies" => _who with { Up = false }, "leaves" => _who with { Id = 77 }, _ => _who with { At = new(0, 0, 500) } };
        Until(() => _cat.Keeps == 0, within);
        Until(() => _cat.Gone);
    }

    /// <summary>A wall across her way as she goes off: she runs along it, and not to and fro before it.</summary>
    [Fact]
    public void GoingOffSheRunsAlongAWall()
    {
        _cat.Hurt(Id);
        Step();
        Until(() => _cat.Does == Prowl.Creeps, 3);
        _cat.Hurt(Id);
        var wall = _game.At.Z - 25;
        _game.GroundAt = above => above.Z < wall ? (Probe.No, default) : (Probe.Yes, above with { Y = 0 });
        Until(() => _cat.Does == Prowl.Flees, 3);
        List<double> way = [];
        // They look after her, or she would be gone at once.
        for (var i = 0; i < 8 * 30 && !_cat.Gone; i++)
        {
            _who = _who with { Looks = Vector3.Normalize(new((float)(_game.At.X - _who.At.X), 0, (float)(_game.At.Z - _who.At.Z))) };
            Step();
            if (i % 30 == 29) way.Add(_game.At.X);
        }
        var side = Math.Sign(way[^1]);
        Assert.True(Math.Abs(way[^1]) > 20, string.Join(" ", way.Select(x => $"{x:0}")));
        Assert.All(way.Zip(way.Skip(1)), w => Assert.True((w.Second - w.First) * side > -1, string.Join(" ", way.Select(x => $"{x:0}"))));
    }

    [Fact]
    public void ABlowBeginsItsLeapsAnewAndTheSecondDrivesItOff()
    {
        Dodges();
        _cat.Hurt(Id);
        Step();
        Assert.Equal((Prowl.Hisses, 1, 0), (_cat.Does, _cat.Blows, _cat.Misses));
        Assert.Equal(Life.Hisses.Id, _last!.Value.Shows);
        Until(() => _cat.Does == Prowl.Creeps, 3);
        Assert.False(_cat.GoneToday);

        _cat.Hurt(Id);
        Step();
        // It looks at them: it starts back, round and away, and is in a run at the end of that.
        Assert.Equal((Prowl.Startles, true), (_cat.Does, _cat.GoneToday));
        // Who has done that is told, once: they would look for it in vain today.
        Assert.Equal(["wild/gone"], _game.Told);
        var yaw = _game.Yaw;
        Until(() => _cat.Does != Prowl.Startles, 1.4);
        Assert.Equal(Prowl.Flees, _cat.Does);
        Assert.InRange(Math.Abs(Handling.Off(_game.Yaw, yaw + 180)), 0, 2);
        Step();
        Assert.InRange(_last!.Value.Speed, 7, 9);
        // Its body stays while they see it go.
        var from = Far;
        Run(1);
        Assert.False(_cat.Gone);
        Until(() => _cat.Gone);
        Assert.True(Far > from);
    }

    /// <summary>A blow while it springs and another while it lands both count once the leap is over: the leap still finishes, and with two blows it leaves for the day instead of hissing.</summary>
    [Theory]
    [InlineData(true, false), InlineData(true, true), InlineData(false, true)]
    public void BlowsDuringOneLeapAllCountOnceItHasLanded(bool dodges, bool second)
    {
        Until(() => _cat.Does == Prowl.Leaps);
        _cat.Hurt(Id);
        Flies();
        Assert.Equal((Prowl.Leaps, 0, false), (_cat.Does, _cat.Blows, _cat.GoneToday));
        if (dodges) StepsAside(1.5);
        Until(() => _cat.Does == Prowl.Lands);
        if (second)
        {
            _cat.Hurt(Id);
            Step();
            Assert.Equal((Prowl.Lands, 0, false), (_cat.Does, _cat.Blows, _cat.GoneToday));
        }
        Until(() => _cat.Does is not (Prowl.Leaps or Prowl.Lands));
        Step();
        if (!second)
        {
            Assert.Equal((Prowl.Hisses, 1, 0, false), (_cat.Does, _cat.Blows, _cat.Misses, _cat.GoneToday));
            Assert.Empty(_game.Told);
            return;
        }
        Assert.Equal((Life.Blows, 0, true, 0u), (_cat.Blows, _cat.Misses, _cat.GoneToday, _cat.Keeps));
        Assert.True(_cat.Does is Prowl.Startles or Prowl.Flees, $"expected Startles or Flees, got {_cat.Does}");
        Assert.DoesNotContain(Prowl.Hisses, _phases);
        Assert.Equal(["wild/gone"], _game.Told);
        Until(() =>
        {
            TurnsAway();
            return _cat.Gone;
        });
    }

    /// <summary>Beside them the ground falls off, so far away and so deep.</summary>
    [Theory]
    [InlineData(5, 10), InlineData(5, 4.4), InlineData(2.5, 3.2)]
    public void ItDoesntLeapAtSomebodyByAnEdge(double far, double deep)
    {
        _game.GroundAt = above => (Probe.Yes, above with { Y = above.X > far ? -deep : 0 });
        Until(() => Far < 3, 25);
        Until(() => _cat.Does == Prowl.Rounds, 12);
        Assert.Empty(_game.Orders);
        Assert.DoesNotContain(Prowl.Gathers, _phases);
    }

    /// <summary>Somebody runs from it at the full speed of a player, straight on or aslant. It catches them, no matter how far behind it was, and they hear it seconds before it leaps. With a goal that it braked for it stayed
    /// 13 m behind them for good.</summary>
    [Theory]
    // As near as it comes into the world behind a runner.
    [InlineData(15, 0, 4.5), InlineData(18, 0, 5)]
    // From where they hear it creep.
    [InlineData(20, 0, 5.3), InlineData(20, 40, 5.3)]
    // From where it begins to creep behind somebody who stands.
    [InlineData(25, 0, 6.2), InlineData(30, 0, 7), InlineData(30, 40, 7)]
    public void WhoRunsAwayHasItOnTheirBackWithoutTheSign(double behind, double aslant, double most)
    {
        Begins(behind);
        double began = _clock, warned = -1, leapt = -1, struck = -1, fastest = 0;
        var way = Math.SinCos(aslant * Math.PI / 180);
        for (var i = 0; i < 30 * 15 && struck < 0; i++)
        {
            _who = _who with { At = new(_who.At.X + 8 * Dt * way.Sin, 0, _who.At.Z + 8 * Dt * way.Cos) };
            Step();
            if (_cat.Does == Prowl.Creeps) fastest = Math.Max(fastest, _last?.Speed ?? 0);
            if (warned < 0 && _game.Calls.Contains(Call.Warns)) warned = _clock - began;
            if (leapt < 0 && _cat.Does == Prowl.Leaps) leapt = _clock - began;
            if (_game.Harmed.Count > 0) struck = _clock - began;
        }
        Assert.DoesNotContain(Prowl.Gathers, _phases);
        Assert.True(struck > 0 && struck <= most, $"from {behind} m, {aslant} degrees aslant: growls at {warned:0.00}, leaps at {leapt:0.00}, strikes at {struck:0.00} s, {fastest:0.0} m/s");
        Assert.InRange(leapt - warned, 2, most);
        Assert.InRange(fastest, 12.5, Life.Rushes);
    }

    /// <summary>Out of the gallop its last stride goes over into the spring that begins where its feet are: they push it off while it still gallops, it has turned to where they will be before that, and whoever is struck
    /// from behind falls on their face, the way they ran.</summary>
    [Theory]
    [InlineData(15, 0), InlineData(17, 25), InlineData(18, -25)]
    public void OutOfTheGallopItPushesOffInItsStride(double behind, double aslant)
    {
        Begins(behind);
        var way = Math.SinCos(aslant * Math.PI / 180);
        void Runs()
        {
            _who = _who with { At = new(_who.At.X + 8 * Dt * way.Sin, 0, _who.At.Z + 8 * Dt * way.Cos), Looks = new((float)way.Sin, 0, (float)way.Cos), Faces = aslant };
            Step();
        }
        for (var i = 0; i < 30 * 8 && _cat.Does != Prowl.Leaps; i++) Runs();
        var spring = Assert.Single(Life.FromRun.Springs, one => one.Look.State == _last!.Value.Shows);
        var (pushed, pace, yaw) = (0.0, _last!.Value.Speed, _last.Value.Yaw);
        for (; _last is { } step; Runs())
        {
            Assert.Equal(spring.Look.State, step.Shows);
            Assert.InRange(step.Speed, pace - 1.5, pace + Life.FromRun.Gains);
            Assert.InRange(Math.Abs(Handling.Off(step.Yaw, yaw)), 0, Life.Turns * Dt + 0.01);
            (pushed, yaw) = (pushed + Dt, step.Yaw);
        }
        Assert.InRange(pushed, spring.Lifts - Dt, spring.Lifts + Dt);
        Assert.InRange(Math.Abs(Handling.Off(_game.Orders[0].Yaw, yaw)), 0, 8.01);
        for (var i = 0; i < 30 && _game.Knocked.Count == 0; i++) Runs();
        var shown = _game.Orders.Select(order => order.Shows).Distinct().ToArray();
        Assert.Equal((spring.Look.State, Life.Struck.Id), (shown[0], shown[^1]));
        Assert.Same(Life.Knocks!.Behind, Assert.Single(_game.Falls));
        Assert.InRange(Math.Abs(Handling.Off(Assert.Single(_game.Knocked).Yaw, aslant)), 0, 20);
    }

    /// <summary>They stop, or turn round to it, while it comes flat out: it brakes as an animal does, doesn't run past them, and gives them the sign before it leaps.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void WhoStopsBeforeItIsThereGetsTheSignAfterAll(bool looks)
    {
        Begins(30);
        var (was, jerk) = (0.0, 0.0);
        for (var i = 0; i < 30 * 12 && !_phases.Contains(Prowl.Gathers); i++)
        {
            if (Far > 14 || i < 30) _who = _who with { At = _who.At with { Z = _who.At.Z + 8 * Dt } };
            else if (looks) Looks(-1);
            Step();
            var now = _last?.Speed ?? 0;
            jerk = Math.Max(jerk, was - now);
            was = now;
            Assert.True(_game.At.Z < _who.At.Z, "it ran past them");
        }
        Assert.DoesNotContain(Prowl.Leaps, _phases);
        Assert.Contains(Prowl.Gathers, _phases);
        // The last bit is a step at a walk.
        Assert.InRange(jerk, 0, Mounts.Find(WildCat.Key)!.Reins.Walk + 0.2);
    }

    /// <summary>A walker gets no leap on their back: it follows upright until it is within 20 m, and low from there on.</summary>
    [Fact]
    public void WhoWalksAwayIsFollowedUprightAndThenLow()
    {
        Begins(30);
        for (var i = 0; i < 30 * 20; i++)
        {
            _who = _who with { At = _who.At with { Z = _who.At.Z + 2 * Dt } };
            Step();
        }
        // Near enough that they have heard her growl, and too far for her to leap at a back that walks on.
        Assert.InRange(Far, Life.LowWithin, Life.LowWithin + 3);
        Assert.InRange(Far, Life.LeapsWithin, Life.WarnsWithin);
        Assert.Equal(Prowl.Creeps, _cat.Does);
        Run(30);
        Assert.Contains(Prowl.Gathers, _phases);
    }

    /// <summary>Jogging is how everybody gets about, and nobody who does it knows yet that it is there: it keeps up with them, growls, and doesn't leap at their back as it does at somebody who sprints from it.</summary>
    [Fact]
    public void WhoJogsOnIsFollowedAndNotLeaptAt()
    {
        Begins(30);
        for (var i = 0; i < 30 * 30; i++)
        {
            _who = _who with { At = _who.At with { Z = _who.At.Z + 5 * Dt } };
            Step();
        }
        Assert.InRange(Far, Life.LeapsWithin, Life.WarnsWithin);
        Assert.Equal([Prowl.Creeps], _phases);
        Assert.Contains(Call.Warns, _game.Calls);
        Run(30);
        Assert.Contains(Prowl.Gathers, _phases);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void WhoGetsFarOffOrTakesToTheAirIsLost(bool flies)
    {
        Run(1);
        _who = flies ? _who with { Away = true } : _who with { At = new(0, 0, 300) };
        Run(flies ? 0.1 : Life.LosesAfter - 0.5);
        if (!flies) Assert.Equal(Prowl.Creeps, _cat.Does);
        Run(1);
        Assert.Equal((Prowl.Lost, false), (_cat.Does, _cat.GoneToday));
        Until(() => _cat.Gone);
    }

    [Fact]
    public void WhereItMayNotLeapThereIsNoHunt()
    {
        _game.Refuses = true;
        Until(() => _cat.Refused is not null);
        Assert.Equal(Prowl.Lost, _cat.Does);
        Assert.Equal(3, _phases.Count(does => does == Prowl.Leaps));
    }

    /// <summary>A game that only had its hands full for a moment: it gathers again, and leaps.</summary>
    [Fact]
    public void OneRefusedTakeOffIsTriedAgain()
    {
        _game.Refuses = true;
        Until(() => _cat.Does == Prowl.Leaps);
        Until(() => _cat.Does != Prowl.Leaps);
        _game.Refuses = false;
        Until(() => _cat.Does == Prowl.Lands);
        Assert.Null(_cat.Refused);
    }

    /// <summary>The values of <c>turned</c> in art/leopard/tame.py: metres to the left and ahead, degrees to the left. Her file has thirty a second of them, and what lies between is straight.</summary>
    [Theory]
    [InlineData(0.1, 0, 0, 0), InlineData(0.255, 0.223651, -0.036694, 18.6328), InlineData(0.41, 0.7, -0.7, 90), InlineData(0.6, 0.11620, -1.39029, 170.4447), InlineData(0.72, 0, -1.4, 180), InlineData(1.1, 0, -1.4, 180)]
    public void TheWhirlTurnsItsPlaceAsItWasDrawn(double at, double left, double ahead, double degrees)
    {
        foreach (var (clip, side) in (IEnumerable<(string, int)>)[("whirl_left", 1), ("whirl_right", -1)])
        {
            var (right, a, turned) = Mounts.Find(WildCat.Key)!.Ways[clip].At(at);
            Assert.InRange(a - ahead, -0.02, 0.02);
            Assert.InRange(right + side * left, -0.02, 0.02);
            Assert.InRange(turned + side * degrees, -1.5, 1.5);
        }
    }

    /// <summary>Stepped through, it ends 1.4 m back from where it began and faces the other way.</summary>
    [Fact]
    public void ItWhirlsThroughThoseSteps()
    {
        Until(() => _cat.Does == Prowl.Leaps);
        StepsAside(1.5);
        Until(() => _cat.Does == Prowl.Whirls);
        var (from, yaw) = (Flat.Of(_game.At), _game.Yaw);
        Until(() => _cat.Does != Prowl.Whirls, 2);
        var back = from.Along(yaw + 180, 1.4);
        Assert.InRange(Flat.Of(_game.At).To(back), 0, 0.05);
        Assert.InRange(Math.Abs(Handling.Off(_game.Yaw, yaw + 180)), 0, 1);
    }

    // ---------------------------------------------------------------------------------------------------------------------- tracks

    [Fact]
    public void TheTracksAreTheSameForTheSameDayAndEndBeforeTheSpot()
    {
        var spot = new Flat(100, 200);
        var line = HunterTracks.Line(Life, spot, 9, 3);
        Assert.Equal(line, HunterTracks.Line(Life, spot, 9, 3));
        Assert.NotEqual(line, HunterTracks.Line(Life, spot, 9, 4));
        for (var seed = 0UL; seed < 30; seed++)
        {
            var prints = HunterTracks.Line(Life, spot, seed, 1);
            var length = Life.Stops + (prints.Count - 1) * Life.Stride;
            Assert.InRange(length, Life.Line.Least - 2 * Life.Stride, Life.Line.Most);
            for (var i = 1; i < prints.Count; i++)
            {
                Assert.Equal(Life.Stride, prints[i - 1].At.To(prints[i].At), 6);
                Assert.InRange(Math.Abs(Handling.Off(prints[i].Yaw, prints[i - 1].Yaw)), 0, 10.1);
            }
            // They go towards the spot, and stop well short of it.
            Assert.InRange(prints[^1].At.To(spot), Life.Stops * 0.85, Life.Stops + Life.Stride);
            Assert.True(prints[0].At.To(spot) > prints[^1].At.To(spot) + 25);
        }
    }
}
