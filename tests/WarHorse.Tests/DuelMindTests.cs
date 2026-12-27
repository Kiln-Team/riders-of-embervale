// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Flat sand for an animal that fights (src/Wild/Duel/DuelMind.cs), and what it did to people there.</summary>
internal sealed class FakeSand : IPlayHost
{
    internal Func<WorldPosition, (Probe, WorldPosition)> GroundAt = above => (Probe.Yes, above with { Y = 0 });
    internal List<Call> Calls { get; } = [];
    internal List<(EntityId Player, double Share, double Leaves)> Struck { get; } = [];
    internal List<(EntityId Player, string Key)> Told { get; } = [];
    internal List<EntityId> Hushed { get; } = [];
    internal List<uint> On { get; } = [];

    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down)
    {
        var (found, at) = GroundAt(from);
        return found == Probe.Yes && (at.Y < from.Y - down || at.Y > from.Y) ? (Probe.No, default) : (found, at);
    }

    /// <summary>What Kiln still loads: no ground for who asks once, later for who waits.</summary>
    internal Func<WorldPosition, bool> Loads = _ => false;
    public (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => Loads(from) ? (Probe.Later, default) : Ground(from, down);
    public Probe Clear(WorldPosition from, WorldPosition to) => Probe.Yes;
    internal Func<WorldPosition, bool> WaterAt = _ => false;
    public bool Water(WorldPosition at) => WaterAt(at);
    public LeapAnswer Leap(in ProwlOrder order) => throw new InvalidOperationException("it doesn't leap");
    public void Says(Call call) => Calls.Add(call);
    public void Harms(EntityId player, double share, double leaves) => throw new InvalidOperationException("armour counts against its blows");
    public void Strikes(EntityId player, double share, double leaves) => Struck.Add((player, share, leaves));
    public void Hushes(EntityId player, double seconds) => Hushed.Add(player);
    public void Tells(EntityId player, StableReply line) => Told.Add((player, line.Key));
    public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within) => null;
    internal bool Seats = true;
    public bool GetsOn(WildVisitor who)
    {
        if (Seats) On.Add(who.Id);
        return Seats;
    }
    public bool Won(WildVisitor who) => throw new InvalidOperationException("it is won on its back");
}

public sealed class DuelMindTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private const uint Id = 5;
    private readonly IDisposable _lives = WildSting.Lives();
    private readonly FakeSand _game = new();
    private readonly DuelMind _it;
    private readonly List<Duel> _phases = [Duel.Lies];
    private readonly List<WildVisitor> _others = [];
    private WildVisitor? _who = new(new EntityId(500), Id, new(0, 0, 40));
    private WorldPosition _at;
    private double _yaw;
    private WildStep? _last;
    /// <summary>Something that nobody sees holds it where this says.</summary>
    private Func<Flat, bool> _holds = _ => false;

    public DuelMindTests()
    {
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, HorseGifts.Average, WildSting.Coat));
        var walk = new WildWalk(mind.Mount);
        _it = new DuelMind(Life, mind, () => walk, _game);
    }

    public void Dispose() => _lives.Dispose();

    private static DuelLife Life => WildSting.Life.Duels!;
    private WildVisitor Who => _who!.Value;
    private IReadOnlyList<WildVisitor> All => _who is { } who ? [who, .. _others] : _others;

    private void Step()
    {
        _last = _it.Step(Dt, _at, _yaw, All, fine: true);
        if (_last is { } step)
        {
            var to = Flat.Of(_at).Along(step.Way, step.Speed * Dt);
            if (_holds(to)) to = Flat.Of(_at);
            (_at, _yaw) = (new(to.X, 0, to.Z), step.Yaw);
        }
        if (_it.Does != _phases[^1]) _phases.Add(_it.Does);
    }

    private void Run(double seconds)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt); i++) Step();
    }

    private void Until(Func<bool> done, double within = 60)
    {
        for (var i = 0; i < within / Dt && !done(); i++) Step();
        Assert.True(done(), $"not within {within} s: {string.Join(" ", _phases)}, {Far:0.0} m off");
    }

    private double Far => _who is { } who ? Flat.Of(_at).To(Flat.Of(who.At)) : -1;

    private void Goes(double x, double z) => _who = Who with { At = new(x, 0, z) };

    /// <summary>From where they stand, seen by it: metres to its right and ahead.</summary>
    private void Stands(double right, double ahead)
    {
        var to = Flat.Of(_at).Along(_yaw, ahead).Along(_yaw + 90, right);
        Goes(to.X, to.Z);
    }

    /// <summary>They come near, and stay until it draws its tail back.</summary>
    private void UntilItDraws()
    {
        if (Far > 10) Goes(0, 6);
        Until(() => _it.Does == Duel.Draws);
    }

    /// <summary>They step to its left as its tail is drawn back.</summary>
    private void UntilItSticks(double right = -2, double ahead = 2.4)
    {
        UntilItDraws();
        Run(0.5);
        Stands(right, ahead);
        Until(() => _it.Does == Duel.Stuck, 3);
    }

    // ------------------------------------------------------------------------------------------------------------- it lies there

    [Fact]
    public void ItLiesOnItsSpotUntilSomebodyComesNear()
    {
        Run(5);
        Assert.Equal([Duel.Lies], _phases);
        Assert.Equal(Life.Lies.Id, _last!.Value.Shows);
        Assert.Equal(0, Flat.Of(_at).To(default));
        Goes(0, Life.WakesWithin - 0.5);
        Until(() => _it.Does == Duel.Threatens, 3);
        Assert.Equal([Duel.Lies, Duel.GetsUp, Duel.Threatens], _phases);
        Assert.Empty(_game.Struck);
    }

    [Fact]
    public void WhoeverGoesAwayWhileItThreatensIsLeftAlone()
    {
        Goes(0, 12);
        Until(() => _it.Does == Duel.Threatens);
        Goes(0, Life.LetsGoBeyond + 2);
        Until(() => _it.Does == Duel.Lies);
        Assert.DoesNotContain(Duel.Closes, _phases);
    }

    [Fact]
    public void SomebodyWhoFliesOverItOrRidesDoesntWakeIt()
    {
        _who = Who with { At = new(0, 0, 5), Away = true };
        Run(5);
        _who = Who with { At = new(0, Life.Over + 1, 5), Away = false };
        Run(5);
        Assert.Equal([Duel.Lies], _phases);
    }

    // ------------------------------------------------------------------------------------------------------------- it fights

    [Fact]
    public void ItGoesForWhoeverStaysAndEverySecondOrThirdBlowIsItsSting()
    {
        Goes(0, 10);
        Until(() => _it.Does == Duel.Closes);
        List<Duel> blows = [];
        Until(() =>
        {
            // They roll out of every blow with the claws, and let every sting pass on the left.
            if (_it.Does == Duel.Draws) Stands(-2, 2.4);
            else if (_it.Does == Duel.Closes && Far > 5) Stands(0, 3);
            _who = Who with { Dodges = _it.Does == Duel.Claws };
            if (_it.Does is Duel.Claws or Duel.Draws && (blows.Count == 0 || _phases[^2] == Duel.Closes && _phases.Count(p => p is Duel.Claws or Duel.Draws) > blows.Count)) blows.Add(_it.Does);
            return blows.Count >= 14;
        }, 200);
        Assert.Empty(_game.Struck);
        var runs = string.Concat(blows.Select(b => b == Duel.Draws ? "S" : "c"));
        Assert.DoesNotContain("SS", runs);
        Assert.DoesNotContain("ccc", runs);
        Assert.Contains("cS", runs);
    }

    [Fact]
    public void ItsClawsHitWhoeverStandsBeforeItAndArmourCounts()
    {
        Goes(0, 6);
        Until(() => _game.Struck.Count > 0);
        Assert.Equal((Who.Entity, Life.Claws.Harm, Life.Leaves), _game.Struck[0]);
        Assert.Equal([Who.Entity], _game.Hushed);
        Assert.InRange(Far, 1, Life.Reach);
    }

    [Fact]
    public void ADodgeGetsThemOutOfItsClaws()
    {
        Goes(0, 6);
        Until(() => _it.Does == Duel.Claws);
        _who = Who with { Dodges = true };
        Until(() => _it.Does == Duel.Closes);
        Assert.Empty(_game.Struck);
    }

    [Fact]
    public void ItIsHeardAsItsRaisedTailTrembles()
    {
        UntilItDraws();
        Assert.Empty(_game.Calls);
        var signed = _phases.Count;
        var seconds = 0.0;
        var before = _game.Struck.Count;
        Until(() => (seconds += Dt) > 0 && _game.Struck.Count > before, 3);
        Assert.Equal([Call.Stings], _game.Calls);
        // As long as the tail is back, and then as long as it takes to come over.
        Assert.Equal(Life.Draws!.Seconds + Life.Sting.At, seconds, 0.1);
        Assert.Equal((Who.Entity, Life.Sting.Harm, Life.Leaves), _game.Struck[^1]);
        Assert.Equal(Duel.Stings, _phases[signed]);
        Assert.DoesNotContain(Duel.Stuck, _phases);
    }

    /// <summary>Long enough for a slow line: the drawn tail trembles for 0.35 s before it comes down (sting_ready is 1.10 s long).</summary>
    [Fact]
    public void TheyHaveASecondFromTheSignToTheHit()
    {
        UntilItDraws();
        Until(() => _game.Calls.Count > 0, 1);
        var (seconds, before) = (0.0, _game.Struck.Count);
        Until(() => (seconds += Dt) > 0 && _game.Struck.Count > before, 3);
        Assert.Equal(Life.Draws!.Seconds - Life.Signs + Life.Sting.At, seconds, 0.1);
        Assert.InRange(seconds, 1.0, 1.2);
    }

    [Fact]
    public void ItTurnsAfterThemOnlyInTheFirstMomentOfTheSign()
    {
        UntilItDraws();
        Run(Life.Follows + 2 * Dt);
        var yaw = _yaw;
        Stands(-2, 2.4);
        Run(0.2);
        Assert.Equal(yaw, _yaw);
    }

    [Fact]
    public void WhoeverSteppedAsideInTimeHasItsStingStuckInTheGround()
    {
        UntilItSticks();
        Assert.Empty(_game.Struck.Where(s => s.Share == Life.Sting.Harm));
        Assert.Equal(Life.Stuck.Id, _last!.Value.Shows == Life.Misses.Id ? Life.Stuck.Id : _last.Value.Shows);
        Assert.Contains((Who.Entity, "duel/sticks"), _game.Told);
    }

    [Fact]
    public void SomebodyWhoIsRunningThroughIsMissedToo()
    {
        UntilItDraws();
        // Straight before it when it decides, and well past it when the sting is there.
        var decides = Life.Draws!.Seconds;
        var speed = 6.0;
        for (var t = 0.0; t < decides + Life.Sting.At; t += Dt)
        {
            Stands((t - decides + 0.1) * speed * -1, 2.8);
            Step();
        }
        Until(() => _it.Does is Duel.Stuck or Duel.Closes, 3);
        Assert.Equal(Duel.Stuck, _it.Does);
    }

    /// <summary>Whoever sees its tail go back on a slow line begins to move only as it comes down. They are on their way then, and that counts, not that they stood a moment before.</summary>
    [Theory]
    [InlineData(0.07), InlineData(0.1), InlineData(0.2)]
    public void WhoeverIsOnTheirWayAsItComesDownHasItsStingStuckToo(double before)
    {
        UntilItDraws();
        Run(Life.Draws!.Seconds - before);
        var (right, ahead) = (0.0, Far);
        for (var i = 0; i < 1 / Dt && _it.Does is not Duel.Stuck; i++)
        {
            right -= 5 * Dt;
            Stands(Math.Max(right, -3), ahead);
            Step();
        }
        Until(() => _it.Does == Duel.Stuck, 1);
    }

    [Fact]
    public void WhoeverStepsToWhereItMissesIsHitAndItSticksAllTheSame()
    {
        UntilItSticks(Life.Lands.Right, Life.Lands.Ahead);
        Assert.Equal((Who.Entity, Life.Sting.Harm, Life.Leaves), _game.Struck[^1]);
    }

    [Fact]
    public void ItsStingComesAgainAfterSomebodyWhoGotAwayInTheLastMoment()
    {
        UntilItDraws();
        Until(() => _it.Does == Duel.Stings, 2);
        var struck = _game.Struck.Count;
        _who = Who with { Dodges = true };
        Until(() => _it.Does == Duel.Closes, 3);
        _who = Who with { Dodges = false };
        Assert.Equal(struck, _game.Struck.Count);
        Until(() => _it.Does is Duel.Claws or Duel.Draws);
        Assert.Equal(Duel.Draws, _it.Does);
    }

    [Fact]
    public void EverybodyWhoStandsThereIsHit()
    {
        _others.Add(new(new EntityId(501), 6, new(0.4, 0, 6)));
        UntilItDraws();
        _game.Struck.Clear();
        _others[0] = _others[0] with { At = Who.At with { X = Who.At.X + 0.3 } };
        Until(() => _it.Does == Duel.Closes, 3);
        Assert.Equal([500u, 501u], _game.Struck.Select(s => (uint)s.Player.Value).Order());
    }

    // ------------------------------------------------------------------------------------------------------------- it sticks

    [Fact]
    public void ABlowThatHitsTwoIsOneBlow()
    {
        _others.Add(new(new EntityId(501), 6, new(0.3, 0, 6)));
        Goes(0, 6);
        Until(() => _game.Struck.Count > 0);
        Assert.Equal(1, _it.Landed);
        Assert.Equal(2, _game.Struck.Count);
    }

    [Fact]
    public void TheyCanGetOnFromItsLeftOnlyWhileItSticks()
    {
        Goes(0, 6);
        Until(() => _it.Does == Duel.Claws);
        Assert.Null(_it.Offer(All));
        UntilItSticks();
        Assert.Equal(("prompt/jump-on", Who.Entity), _it.Offer(All));
        Stands(2, 0);
        Step();
        Assert.Null(_it.Offer(All));
        Stands(-2.5, -1);
        Assert.NotNull(_it.Offer(All));
        Stands(-Life.MountsWithin - 0.5, 0);
        Assert.Null(_it.Offer(All));
    }

    /// <summary>Its sting is stuck because somebody stepped aside: they get on, and nobody who stands nearer. Unless they can't any more.</summary>
    [Fact]
    public void OnlyWhoeverGotAwayFromItsStingGetsOn()
    {
        UntilItSticks();
        Assert.Equal(Id, _it.Keeps);
        var near = Flat.Of(_at).Along(_yaw - 90, 1.2);
        var ben = new WildVisitor(new EntityId(501), 6, new(near.X, 0, near.Z));
        _others.Add(ben);
        Step();
        Assert.Equal(("prompt/jump-on", Who.Entity), _it.Offer(All));
        _it.Accepts(ben);
        Assert.Equal(Duel.Stuck, _it.Does);
        // Too far to its right for the moment: it is still theirs.
        Stands(3, 0);
        Step();
        Assert.Null(_it.Offer(All));
        _who = Who with { Up = false };
        Step();
        Assert.Equal(("prompt/jump-on", ben.Entity), _it.Offer(All));
        _it.Accepts(ben);
        Assert.Equal((Duel.Carries, 6u), (_it.Does, _it.Keeps));
    }

    /// <summary>From the first sting somebody got away from it is theirs, whoever it goes for after that; and as long as it is, nobody's blow kills it.</summary>
    [Fact]
    public void ItStaysTheirsWhileTheFightGoesOn()
    {
        Assert.Equal((0u, 0.0), (_it.Keeps, _it.Spares));
        UntilItSticks();
        Assert.Equal([(Who.Entity, "duel/sticks")], _game.Told.Take(1));
        Assert.Equal((Id, 0.1), (_it.Keeps, _it.Spares));
        // Ben comes nearer, and it goes for him: it isn't his for that.
        Goes(_at.X, _at.Z + 12);
        var ben = Flat.Of(_at).Along(_yaw, 3);
        _others.Add(new(new EntityId(501), 6, new(ben.X, 0, ben.Z)));
        Until(() => _it.Does == Duel.Draws);
        Assert.Equal((6u, Id), (_it.Foe, _it.Keeps));
        Assert.Equal(Life.Shell, _it.Takes(6));
    }

    /// <summary>Whoever got away from its sting dies, leaves the server, goes away for good, is thrown off and gives up, or is beaten by it, or it goes home: it is anybody's again, and can be killed.</summary>
    [Theory]
    [InlineData("dies", 1), InlineData("leaves", 1), InlineData("goes", DuelMind.GoneFor + 1), InlineData("thrown", DuelMind.GoneFor + 1), InlineData("beaten", 90), InlineData("home", 30)]
    public void WhoGotAwayFromItsStingDoesntKeepItForEver(string how, double within)
    {
        UntilItSticks();
        Assert.Equal(Id, _it.Keeps);
        // Somebody else goes on with the fight, or it would go home by itself.
        if (how is not ("home" or "beaten")) _others.Add(new(new EntityId(501), 6, new(_at.X, 0, _at.Z + 6)));
        switch (how)
        {
            case "dies": _who = Who with { Up = false }; break;
            case "leaves": _who = null; break;
            case "goes" or "home": Goes(200, 200); break;
            case "thrown":
                _it.Accepts(Who);
                Assert.Equal((Duel.Carries, Id), (_it.Does, _it.Keeps));
                _it.Rode(WildRideEnd.Threw, Id);
                Assert.Equal(Id, _it.Keeps);
                Goes(200, 200);
                break;
        }
        Until(() => _it.Keeps == 0, within);
        Assert.Equal(0, _it.Spares);
        if (how is "home" or "beaten") Assert.Equal(Duel.GoesHome, _it.Does);
    }

    /// <summary>A friend who only stands there is struck again and again: that doesn't end the fight of whoever tames it. As many blows that hit themselves do, and then it is they who are told.</summary>
    [Fact]
    public void ItsBlowsAtAFriendEndNothingForWhoeverTamesIt()
    {
        // They get out of its claws until then, or one of its blows would count already.
        _who = Who with { Dodges = true };
        UntilItSticks();
        _who = Who with { Dodges = false };
        Assert.Empty(_game.Struck);
        Goes(_at.X, _at.Z + 12);
        var before = Flat.Of(_at).Along(_yaw, 3);
        var ben = new WildVisitor(new EntityId(501), 6, new(before.X, 0, before.Z));
        _others.Add(ben);
        Until(() => _game.Struck.Count >= Life.Wins + 2, 120);
        Assert.All(_game.Struck, blow => Assert.Equal(ben.Entity, blow.Player));
        Assert.Equal((Id, 0), (_it.Keeps, _it.Landed));
        Assert.DoesNotContain(Duel.GoesHome, _phases);
        _others.Clear();
        _game.Struck.Clear();
        Goes(_at.X, _at.Z + 3);
        Until(() => _it.Does == Duel.GoesHome, 120);
        Assert.Equal(Life.Wins, _game.Struck.Count);
        Assert.Equal([Who.Entity], _game.Told.Where(t => t.Key == "duel/won").Select(t => t.Player));
        Assert.Equal((0u, 0), (_it.Keeps, _it.Landed));
    }

    /// <summary>Somebody it never hits and who never gets on would keep it for good. After three times in a row it is anybody's, as if nobody had begun.</summary>
    [Fact]
    public void WhoeverLetsItsStingStickThreeTimesKeepsItNoLonger()
    {
        // It never hits them.
        _who = Who with { Dodges = true };
        for (var time = 1; time <= DuelMind.Unused; time++)
        {
            UntilItSticks();
            Assert.Equal(Id, _it.Keeps);
            Until(() => _it.Does == Duel.TearsLoose, 10);
            Assert.Equal(time < DuelMind.Unused ? Id : 0u, _it.Keeps);
        }
        Assert.Equal((0, 0.0), (_it.Landed, _it.Spares));
        Assert.DoesNotContain(Duel.GoesHome, _phases);
        _who = new WildVisitor(new EntityId(501), 6, Who.At, Dodges: true);
        UntilItSticks();
        Assert.Equal(6u, _it.Keeps);
        Assert.Equal([new EntityId(500), new EntityId(501)], _game.Told.Where(t => t.Key == "duel/sticks").Select(t => t.Player));
    }

    /// <summary>Ann steps out of its sting, and Ben shoots at it from afar as it is drawn back: it is hers. It was his, and she couldn't get on.</summary>
    [Fact]
    public void WhoeverStrikesItAsItDrawsItsStingDoesntGetItForThat()
    {
        _others.Add(new(new EntityId(501), 6, new(_at.X, 0, _at.Z + 14)));
        UntilItDraws();
        Run(0.5);
        _it.Hurt(6);
        Stands(-2, 2.4);
        Until(() => _it.Does == Duel.Stuck, 3);
        Assert.Equal((Id, ("prompt/jump-on", Who.Entity)), (_it.Keeps, _it.Offer(All)));
        Assert.Equal([(Who.Entity, "duel/sticks")], _game.Told);
    }

    /// <summary>Whoever let it stick three times had it back with the next sting they got away from, and so for good but for some seconds. Now it is anybody's until they get on; and they hear once more where.</summary>
    [Fact]
    public void WhoeverLetItGoGetsItBackOnlyByGettingOn()
    {
        _who = Who with { Dodges = true };
        for (var time = 1; time <= DuelMind.Unused + 2; time++)
        {
            UntilItSticks();
            Assert.Equal(time <= DuelMind.Unused ? Id : 0u, _it.Keeps);
            Until(() => _it.Does == Duel.TearsLoose, 10);
        }
        Assert.Equal(2, _game.Told.Count(t => t == (Who.Entity, "duel/sticks")));
        UntilItSticks();
        Assert.Equal(("prompt/jump-on", Who.Entity), _it.Offer(All));
        _it.Accepts(Who);
        _it.Rode(WildRideEnd.Threw, Id);
        Assert.Equal(Id, _it.Keeps);
        // In the next fight they begin like anybody.
        Goes(200, 200);
        Until(() => _it.Does == Duel.Lies);
        Goes(_at.X, _at.Z + 6);
        UntilItSticks();
        Assert.Equal(Id, _it.Keeps);
    }

    /// <summary>The third sting they don't use comes down beside them and is the last blow it needs: it has won, and doesn't forget all its blows for that.</summary>
    [Fact]
    public void TheThirdStingThatBeatsThemStillBeatsThem()
    {
        _who = Who with { Dodges = true };
        for (var time = 1; time < DuelMind.Unused; time++)
        {
            UntilItSticks();
            Until(() => _it.Does == Duel.TearsLoose, 10);
        }
        // All blows but one.
        Until(() => _it.Does == Duel.Closes, 5);
        _who = Who with { Dodges = false };
        Until(() => _it.Landed == Life.Wins - 1 || _it.Does == Duel.Draws, 30);
        while (_it.Landed < Life.Wins - 1)
        {
            // Its sting hits them like its claws.
            var (landed, close) = (_it.Landed, Flat.Of(_at).Along(_yaw, 2.4));
            Goes(close.X, close.Z);
            Until(() => _it.Landed > landed, 30);
        }
        _who = Who with { Dodges = true };
        UntilItDraws();
        Run(0.5);
        Stands(-2, 2.4);
        Until(() => _it.Does == Duel.Stings, 3);
        // Where it comes down.
        _who = Who with { Dodges = false };
        Stands(Life.Lands.Right, Life.Lands.Ahead);
        Until(() => _it.Does == Duel.TearsLoose, 10);
        Assert.Equal((Life.Wins, Id), (_it.Landed, _it.Keeps));
        Until(() => _it.Does == Duel.GoesHome, 5);
        Assert.Contains((Who.Entity, "duel/won"), _game.Told);
    }

    /// <summary>In a row: whoever has got on in between and was thrown has all three again.</summary>
    [Fact]
    public void WhoeverGetsOnInBetweenKeepsItOn()
    {
        _who = Who with { Dodges = true };
        for (var time = 1; time < DuelMind.Unused; time++)
        {
            UntilItSticks();
            Until(() => _it.Does == Duel.TearsLoose, 10);
        }
        UntilItSticks();
        _it.Accepts(Who);
        _it.Rode(WildRideEnd.Threw, Id);
        for (var time = 1; time < DuelMind.Unused; time++)
        {
            UntilItSticks();
            Until(() => _it.Does == Duel.TearsLoose, 10);
            Assert.Equal(Id, _it.Keeps);
        }
    }

    [Fact]
    public void ItSticksForAsLongAsItsFileSaysAndTearsLoose()
    {
        UntilItSticks();
        var since = 0.0;
        Until(() => (since += Dt) > 0 && _it.Does == Duel.TearsLoose, 10);
        Assert.Equal(Life.Sticks - (Life.Misses.Seconds - Life.Sting.At), since, 0.1);
        Assert.Null(_it.Offer(All));
        Until(() => _it.Does == Duel.Closes, 3);
    }

    [Fact]
    public void ItRestsWhileSomebodyIsOnItAndGoesOnWhenItHasThrownThem()
    {
        UntilItSticks();
        _it.Accepts(Who);
        Assert.Equal([Id], _game.On);
        // The herd asks for no step while they ride.
        Assert.Equal(Duel.Carries, _it.Does);
        Assert.Null(_it.Offer(All));
        Assert.True(_it.Plays);
        _it.Rode(WildRideEnd.Threw, Id);
        var struck = _game.Struck.Count;
        // Whoever lies on the ground isn't struck at once.
        Run(Life.Threatens);
        Assert.Equal(struck, _game.Struck.Count);
        Until(() => _it.Does == Duel.Closes, 1);
        Assert.True(_it.Plays);
    }

    [Fact]
    public void ItTearsItsStingOutWhenTheyNeverGotOn()
    {
        UntilItSticks();
        _it.Accepts(Who);
        _it.Rode(WildRideEnd.Never, Id);
        Step();
        Assert.Equal(Duel.TearsLoose, _it.Does);
    }

    [Fact]
    public void ItTearsItsStingOutWhenTheSeatTookNobodyAndFightsOn()
    {
        _game.Seats = false;
        UntilItSticks();
        _it.Accepts(Who);
        Assert.Equal(Duel.TearsLoose, _it.Does);
        Assert.Null(_it.Offer(All));
        Until(() => _it.Does == Duel.Closes, 3);
        Assert.True(_it.Plays);
    }

    [Fact]
    public void ItsFightIsOverOnceItIsWon()
    {
        UntilItSticks();
        _it.Accepts(Who);
        _it.Rode(WildRideEnd.Won, Id);
        Assert.False(_it.Plays);
        Step();
        Assert.Null(_last);
    }

    /// <summary>Whoever won it had no room for it, went off and was forgotten. It was still theirs as it began to fight again: nobody else got on, and no blow killed it.</summary>
    [Fact]
    public void WonAndLeftThereItIsAnybodysAgain()
    {
        UntilItSticks();
        _it.Accepts(Who);
        _it.Rode(WildRideEnd.Won, Id);
        // Its herd still has to be told whose it is.
        Assert.Equal(Id, _it.Keeps);
        ((IWildPlay)_it).Looks(Dt, _at, _yaw, All);
        Assert.Equal((true, 0u, 0.0), (_it.Plays, _it.Keeps, _it.Spares));
        // Whoever gets away from its sting next is told where to get on, though somebody was before.
        _who = new WildVisitor(new EntityId(501), 6, Who.At);
        UntilItSticks();
        Assert.Equal(6u, _it.Keeps);
        Assert.Equal([new EntityId(500), new EntityId(501)], _game.Told.Where(t => t.Item2 == "duel/sticks").Select(t => t.Item1));
    }

    [Fact]
    public void AKeyThatComesTooLateDoesNothing()
    {
        UntilItSticks();
        Until(() => _it.Does == Duel.TearsLoose, 10);
        _it.Accepts(Who);
        Assert.Empty(_game.On);
        Assert.Equal(Duel.TearsLoose, _it.Does);
    }

    // ------------------------------------------------------------------------------------------------------------- how it ends

    [Fact]
    public void AfterSoManyBlowsItHasWonAndLiesInPeaceUntilTheyHaveBeenAway()
    {
        Goes(0, 6);
        Until(() => _game.Struck.Count >= Life.Wins, 120);
        Until(() => _it.Does == Duel.Lies);
        Assert.Contains((Who.Entity, "duel/won"), _game.Told);
        Goes(0, 3);
        Run(30);
        Assert.Equal(Duel.Lies, _it.Does);
        Assert.Equal(Life.Wins, _game.Struck.Count);
        Goes(0, Life.ForgetsBeyond + 1);
        Run(1);
        Goes(0, 6);
        Until(() => _it.Does == Duel.Closes, 10);
    }

    [Fact]
    public void WhoeverStrikesItInItsPeaceHasTheFightAgain()
    {
        Goes(0, 6);
        Until(() => _game.Struck.Count >= Life.Wins, 120);
        Until(() => _it.Does == Duel.Lies);
        _it.Hurt(Id);
        Until(() => _it.Does == Duel.Closes, 8);
    }

    [Fact]
    public void ItGoesNoFartherThanItsLeashAndHomeAgain()
    {
        Goes(0, 10);
        Until(() => _it.Does == Duel.Closes);
        // They walk away from it, always just out of its reach.
        var most = 0.0;
        for (var i = 0; i < 60 / Dt && _it.Does is not Duel.GoesHome; i++)
        {
            Goes(0, _at.Z + 7);
            Step();
            most = Math.Max(most, _at.Z);
        }
        Assert.Equal(Duel.GoesHome, _it.Does);
        Assert.InRange(most, 20, Life.Leash + 1);
        Goes(0, 80);
        Until(() => _it.Does == Duel.Lies);
        Assert.InRange(Flat.Of(_at).To(default), 0, 2);
    }

    [Fact]
    public void NobodyHurtsItFromWhereItCantCome()
    {
        Goes(0, 8);
        Step();
        Assert.Equal(Life.Shell, _it.Takes(Id));
        Goes(0, Life.Leash + Life.Reach + 1);
        Step();
        Assert.Equal(0, _it.Takes(Id));
        Assert.Equal(0, _it.Takes(99));
    }

    [Fact]
    public void ItGoesForAnotherWhoIsMuchNearer()
    {
        Goes(0, 12);
        Until(() => _it.Does == Duel.Closes);
        Assert.Equal(Id, _it.Foe);
        _others.Add(new(new EntityId(501), 6, _at with { X = _at.X + 3 }));
        Step();
        Assert.Equal(6u, _it.Foe);
    }

    /// <summary>A lab, 24 December: somebody stood still 3.1 m from it and well to its side. That was nearer than it sets off for, and further than it turns for: it stood there for 24 s and did nothing.</summary>
    [Theory]
    [InlineData(2.5, 1.8), InlineData(-2.5, 1.8), InlineData(3.1, 0), InlineData(0, -3.2), InlineData(3.3, 0.8), InlineData(1.9, 1.9), InlineData(3.4, -1.2)]
    public void WhoeverStandsBesideItIsTurnedToAndStruck(double right, double ahead)
    {
        Goes(0, 10);
        Until(() => _it.Does == Duel.Closes && Far < 4);
        Stands(right, ahead);
        Until(() => _it.Does is Duel.Claws or Duel.Draws, 6);
    }

    /// <summary>Whoever stands only a little to its side: too far for its claws or its sting, and too little for one that only looks at somebody to turn.</summary>
    [Theory]
    [InlineData(18), InlineData(-20), InlineData(24)]
    public void ItTurnsAsStraightAsItsClawsNeedIt(double aside)
    {
        Goes(0, 10);
        Until(() => _it.Does == Duel.Closes && Far < 4);
        Stands(2.6 * Math.Sin(aside * Math.PI / 180), 2.6 * Math.Cos(aside * Math.PI / 180));
        Until(() => _it.Does is Duel.Claws or Duel.Draws, 6);
    }

    [Theory]
    [InlineData(12), InlineData(-14)]
    public void ItTurnsAsStraightAsItsStingNeedsIt(double aside)
    {
        Goes(0, 10);
        Until(() => _it.Does == Duel.Closes && Far < 4);
        Stands(2.6 * Math.Sin(aside * Math.PI / 180), 2.6 * Math.Cos(aside * Math.PI / 180));
        Until(() => _it.Does == Duel.Draws, 40);
    }

    // ------------------------------------------------------------------------------------------------------------- the ground

    [Fact]
    public void ItUsesNoStingNearAnEdgeAndGoesBackFromThere()
    {
        // The sand ends 12 m from its spot.
        _game.GroundAt = above => above.Z > 12 ? (Probe.Yes, above with { Y = -40 }) : (Probe.Yes, above with { Y = 0 });
        Goes(0, 10);
        Until(() => _it.Does == Duel.Closes);
        for (var i = 0; i < 90 / Dt; i++)
        {
            Goes(0, Math.Min(11.5, _at.Z + 3));
            _who = Who with { Dodges = _it.Does == Duel.Claws };
            Step();
            if (_it.Does is Duel.Draws) break;
        }
        Assert.Equal(Duel.Draws, _it.Does);
        Assert.True(_at.Z + Life.Edge <= 12.5, $"its sting at {_at.Z:0.0} m, the edge is at 12");
    }

    [Fact]
    public void OnASpotWithEdgesAllAboutItHasItsClawsOnly()
    {
        _game.GroundAt = above => above.Z * above.Z + above.X * above.X > 25 ? (Probe.Yes, above with { Y = -40 }) : (Probe.Yes, above with { Y = 0 });
        Goes(0, 4);
        Until(() => _it.Does == Duel.Closes);
        for (var i = 0; i < 30 / Dt; i++)
        {
            Goes(0, 3.5);
            _who = Who with { Dodges = true };
            Step();
        }
        Assert.Contains(Duel.Claws, _phases);
        Assert.DoesNotContain(Duel.Draws, _phases);
    }

    /// <summary>A lab, 24 December: it went back from an edge for its sting, came again, saw the edge, and went back, for a minute and without a blow. And once something held it on its way back: it stood there.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void WhoeverStaysAtAnEdgeIsStruckAllTheSame(bool held)
    {
        _game.GroundAt = above => above.Z > 12 ? (Probe.Yes, above with { Y = -40 }) : (Probe.Yes, above with { Y = 0 });
        if (held) _holds = to => to.Z < 5 && _phases.Contains(Duel.Claws);
        Goes(0, 10);
        Until(() => _it.Does == Duel.GoesHome, 90);
        Assert.Equal(Life.Wins, _game.Struck.Count);
        Assert.DoesNotContain(Duel.Draws, _phases);
    }

    /// <summary>The first question about a piece of the world only fetches it (lab land-1: Kiln said "not loaded" for a step or two). That is no edge: it waits for the answer, and stings.</summary>
    [Fact]
    public void GroundThatIsStillBeingLoadedIsNoEdge()
    {
        // The same fight on known ground and on ground that has to be fetched, up to its first sting. Going back from an edge would take it 2.5 s.
        static double Takes(int loads)
        {
            using var fight = new DuelMindTests();
            var asked = new Dictionary<(int, int), int>();
            fight._game.Loads = above =>
            {
                var cell = ((int)Math.Floor(above.X / 8), (int)Math.Floor(above.Z / 8));
                return (asked[cell] = asked.GetValueOrDefault(cell) + 1) <= loads;
            };
            fight.Goes(0, 10);
            var steps = 0;
            for (; fight._it.Does != Duel.Draws && steps < 90 / Dt; steps++) fight.Step();
            Assert.Equal(Duel.Draws, fight._it.Does);
            Assert.NotEmpty(asked);
            return steps * Dt;
        }

        Assert.InRange(Takes(8) - Takes(0), 0, 1);
    }

    [Fact]
    public void WhereTheGroundIsNeverKnownItHasItsClaws()
    {
        Goes(0, 4);
        Until(() => _it.Does == Duel.Closes);
        _game.Loads = _ => true;
        _who = Who with { Dodges = true };
        Until(() => _it.Does == Duel.Claws, 10);
        Assert.DoesNotContain(Duel.Draws, _phases);
    }

    // ------------------------------------------------------------------------------------------------------------- its file

    [Fact]
    public void ItsFileMakesSense()
    {
        Assert.Empty(Mounts.Faults);
        Assert.Same(Life, WildSting.Life.Plays);
        // They never die of it: the blows it wins with take less than all they have.
        Assert.True((Life.Wins - 1) * Life.Sting.Harm + Life.Claws.Harm < 1);
        // One step to its left is out of the sting's way, and there they can get on.
        Assert.True(Life.Sting.Within <= 1);
        Assert.True(Life.MountsWithin > Life.Sting.To);
    }

    [Theory]
    [InlineData("leaves", 0)]
    [InlineData("shell", 1.5)]
    [InlineData("forgets_beyond", 5)]
    public void AFileThatMakesNoSenseIsRefused(string name, double value)
    {
        using var other = WildSting.Lives(herds => ((JsonObject)herds["duels"]!)[name] = value);
        Assert.Contains(Mounts.Faults, fault => fault.Contains("duels", StringComparison.Ordinal));
    }
}
