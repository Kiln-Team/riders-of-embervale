// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>From the command to the end: the trap is built, a dragon is called and lent, and everything is taken away again.</summary>
public sealed partial class HuntsTests
{
    private const double Step = 1 / 30.0;

    /// <summary>A server with one meadow; the dragon and what she does are <see cref="FakeHunt"/>'s.</summary>
    private sealed class Meadow : IHuntsHost, IHuntScene
    {
        private readonly FakeHunt _hunt = new();
        internal StableReply? Refused { get; init; }
        internal bool Base { get; init; }
        internal bool? BuiltAfter { get; init; } = true;
        internal int Builds { get; private set; }
        internal bool Sends { get; init; } = true;
        internal int LendsAfter { get; init; } = 30;
        private int _asked;
        internal List<string> Trace { get; } = [];
        internal List<string> Told { get; } = [];
        internal List<EntityId> ToldTo { get; } = [];
        internal FakeHunt Hunt => _hunt;

        public double? Ground(WorldPosition place) => FakeHunt.Bait.Y;
        public bool? Clear(WorldPosition from, WorldPosition to) => true;
        internal Func<WorldPosition, bool?> Kills { get; init; } = _ => false;
        public bool? Deadly(WorldPosition feet) => Kills(feet);
        public bool NearBase(WorldPosition place) => Base;
        /// <summary>A tree wherever she could come down.</summary>
        internal bool Wood { get; init; }
        internal WorldPosition Ada { get; set; } = FakeHunt.Bait;
        public IHuntLook Around(WorldPosition min, WorldPosition max) => new Look(Wood ? [new("a wood", min, max)] : []);
        private sealed class Look(HuntSolid[] found) : IHuntLook
        {
            public IReadOnlyList<HuntSolid>? Next() => found;
        }

        public void Blocks(in HuntSolid by) => Trace.Add("blocked by " + by.Name);
        public StableReply? Refuses(EntityId player) => Refused;
        public (WorldPosition At, Vector3 Looks)? Stance(EntityId player) => (player == FakeHunt.Ada ? Ada : FakeHunt.Bait, Vector3.UnitZ);
        public StableReply Call(EntityId player)
        {
            Trace.Add("called");
            return Sends ? StableReply.Done("admin/dragon-stands") : StableReply.No("admin/dragon-there");
        }

        public bool Comes => LendsAfter < 10_000;
        public IHuntSteed? Lend(string why) => ++_asked > LendsAfter ? _hunt : null;
        public IHuntScene Build(HuntTrap trap, EntityId by)
        {
            Trace.Add("built");
            return this;
        }

        public void Answer(EntityId player, StableReply line)
        {
            Told.Add(line.Key);
            if (line.Key == "dragon-hunt/have-one") ToldTo.Add(player);
        }

        internal List<string> OfRides { get; } = [];
        public void SayOfRide(string line) => OfRides.Add(line);
        public ulong Seed() => 1;

        // ---- the trap
        bool? IHuntScene.Builds() => ++Builds < 5 ? false : BuiltAfter;
        public EntityId Dragon { set => Trace.Add($"dragon {value.Value}"); }
        internal HuntOffer? Offer { get; private set; }
        internal Action<EntityId>? Taken => Offer?.Climbs;
        internal List<double> Left { get; } = [];
        public void Offers(HuntOffer? offer)
        {
            Offer = offer;
            Trace.Add(offer is null ? "offer gone" : "offered");
        }

        public void Lies(double left) => Left.Add(left);
        /// <summary>The scene in which somebody finishes her; null: there is none.</summary>
        internal Func<EntityId, IFinishStage?> Stage { get; set; } = static _ => null;
        public IFinishStage? Finisher(EntityId player) => Stage(player);

        /// <summary>Where she comes down once more, and who counts from afar then.</summary>
        internal Vector3? Falls { get; private set; }
        internal IReadOnlyCollection<EntityId> From { get; private set; } = [];
        public void ComesDownTo(Vector3? feet) => Falls = feet;
        public void Again(IReadOnlyCollection<EntityId> who) => From = who;

        public void Remove() => Trace.Add("removed");
        public DragonRules Rules => _hunt.Rules;
        public IReadOnlyList<DragonVisitor> Players() => _hunt.Players();
        public bool Sneaks(EntityId player) => true;
        bool? IHuntHost.Clear(Vector3 from, Vector3 to) => true;
        public void Lands(in HuntHit hit, Action<HuntThrow> became) { }
        /// <summary>What the bar on their screens goes by.</summary>
        internal HuntStage? Shown { get; private set; }
        public void Shows(HuntStage stage, double seconds, bool rages, HuntHigh high) => Shown = stage;
        public void Sounds(DragonCue cue) { }
        public void Net(HuntNet net) => Trace.Add($"net {net}");
        public void Does(in HuntSign sign) { }
        public void BaitIsEaten() => Trace.Add("eaten");
        public void Tell(HuntNews news, EntityId who) => Told.Add($"{news}");
        /// <summary>Set: the game says no to the first thing that is wanted of it at the end.</summary>
        internal bool Breaks { get; set; }
        public void Say(string line)
        {
            if (Breaks) throw new InvalidOperationException("the game says no");
        }
    }

    private static Hunts Runs(Hunts hunts, double seconds)
    {
        for (var t = 0.0; t < seconds; t += Step) hunts.Tick(Step);
        return hunts;
    }

    [Fact]
    public void FirstTheTrapStandsThenSheIsCalledThenSheIsLent()
    {
        var meadow = new Meadow();
        var hunts = new Hunts(meadow);
        Assert.Equal((true, "dragon-hunt/looks"), Of(hunts.Begin(FakeHunt.Ada)));
        Assert.Empty(meadow.Trace);
        Found(hunts);
        Assert.Equal(["dragon-hunt/stands"], meadow.Told);
        meadow.Told.Clear();
        Assert.Equal((false, "dragon-hunt/already"), Of(hunts.Begin(FakeHunt.Bo)));
        Assert.Equal(["built"], meadow.Trace);
        Runs(hunts, 0.3);
        Assert.Equal(["built", "called"], meadow.Trace);
        Assert.Null(hunts.Mind);
        Runs(hunts, 1.2);
        Assert.Equal(["built", "called", "dragon 3"], meadow.Trace);
        Assert.NotNull(hunts.Mind);
        Assert.Equal(["Comes"], meadow.Told);
        // An admin ends it: she is free again, and nothing is left of the trap.
        Assert.Equal((true, "dragon-hunt/stopped"), Of(hunts.Stop()!.Value));
        Assert.Equal(1, meadow.Hunt.GivenBack);
        Assert.Equal("removed", meadow.Trace[^1]);
        Assert.Null(hunts.Stop());
        Assert.False(hunts.Busy);
    }

    /// <summary>A trap that a player has set up: the same hunt, and whoever keeps the traps is told how it ended. If none came, nothing is taken away.</summary>
    [Fact]
    public void AHuntAtATrapThatStandsAlready()
    {
        HuntTrap trap = new(FakeHunt.Bait, Vector3.UnitZ, 0, [FakeHunt.Bait, FakeHunt.Bait], FakeHunt.Bait);
        Meadow slow = new() { LendsAfter = 9_000 }, early = new() { LendsAfter = 9_000 }, there = new();
        List<TrapEnd> ends = [];
        var hunts = new Hunts(slow);
        Assert.Null(hunts.At(trap, slow, FakeHunt.Ada, ends.Add));
        Assert.Equal("dragon-hunt/already", hunts.At(trap, slow, FakeHunt.Bo, ends.Add)!.Value.Key);
        Runs(hunts, Hunts.ComesIn + 2);
        Assert.Equal([TrapEnd.NoneCame], ends);
        Assert.False(hunts.Busy);

        hunts = new(early);
        Assert.Null(hunts.At(trap, early, FakeHunt.Ada, ends.Add));
        Runs(hunts, 1);
        hunts.KnotHit(FakeHunt.Bo);
        Assert.Equal([TrapEnd.NoneCame, TrapEnd.FellEarly], ends);
        Runs(hunts, 60);
        foreach (var one in new[] { slow, early }) Assert.DoesNotContain("removed", one.Trace);
        Assert.Empty(slow.Told.Concat(early.Told));

        hunts = new(there);
        Assert.Null(hunts.At(trap, there, FakeHunt.Ada, ends.Add));
        Runs(hunts, 3);
        Assert.NotNull(hunts.Mind);
        Assert.Equal(HuntStage.Circles, there.Shown);
        hunts.Stop();
        Assert.Equal(TrapEnd.Stopped, ends[^1]);
        // The trap goes on standing there, but her name and health go from every screen at once.
        Assert.Equal(HuntStage.Over, there.Shown);
        Assert.DoesNotContain("removed", there.Trace);
    }

    [Fact]
    public void WhereNoTrapCanStandNoneIsBuilt()
    {
        Assert.Equal((false, "ride/not-now"), Of(new Hunts(new Meadow { Refused = StableReply.No("ride/not-now") }).Begin(FakeHunt.Ada)));
        var at = new Meadow { Base = true };
        var hunts = new Hunts(at);
        Assert.True(hunts.Begin(FakeHunt.Ada).Ok);
        Found(hunts);
        Assert.Equal(["dragon-hunt/at-base"], at.Told);
        Assert.Empty(at.Trace);
    }

    /// <summary>The bait is laid out with the trap, and nothing of either before there is a place: not in a wood, not when whoever lays it walks off, and not when somebody else asks after them.</summary>
    [Fact]
    public void NoBaitIsUsedUpWithoutAPlace()
    {
        var wood = new Meadow { Wood = true };
        var hunts = new Hunts(wood);
        Assert.True(hunts.Begin(FakeHunt.Ada).Ok);
        Found(hunts);
        Assert.Equal(["dragon-hunt/blocked"], wood.Told);
        Assert.Equal(["blocked by a wood"], wood.Trace);
        Runs(hunts, 5);
        Assert.Equal((1, 1, false), (wood.Told.Count, wood.Trace.Count, hunts.Busy));
        Assert.Null(hunts.Stop());

        var meadow = new Meadow();
        hunts = new(meadow);
        Assert.True(hunts.Begin(FakeHunt.Ada).Ok);
        hunts.Tick(Step);
        meadow.Ada = HuntTrap.At(meadow.Ada, Vector3.UnitX * 6);
        Runs(hunts, 5);
        Assert.Equal(["dragon-hunt/walked-off"], meadow.Told);
        Assert.Equal((0, false), (meadow.Trace.Count, hunts.Looks));

        Assert.True(hunts.Begin(FakeHunt.Ada).Ok);
        hunts.Tick(Step);
        Assert.True(hunts.Begin(FakeHunt.Bo).Ok);
        Assert.Equal("dragon-hunt/somebody-else", meadow.Told[^1]);
        Found(hunts);
        Assert.Equal((3, "dragon-hunt/stands"), (meadow.Told.Count, meadow.Told[^1]));
        Assert.Equal(["built"], meadow.Trace);
    }

    [Theory]
    [InlineData(false, "dragon-hunt/not-here", Hunts.StandsIn)]
    [InlineData(null, "dragon-hunt/not-here", 1)]
    public void ATrapThatCantBeBuiltIsTakenAwayAgain(bool? built, string says, double after)
    {
        var meadow = new Meadow { BuiltAfter = built };
        var hunts = new Hunts(meadow);
        hunts.Begin(FakeHunt.Ada);
        Found(hunts);
        meadow.Told.Clear();
        Runs(hunts, after + 0.5);
        Assert.Equal([says], meadow.Told);
        Assert.False(hunts.Busy);
        Assert.DoesNotContain("called", meadow.Trace);
        Runs(hunts, Hunts.Stays + 0.5);
        Assert.Equal("removed", meadow.Trace[^1]);
    }

    [Fact]
    public void WhenNoneComesTheirWaitIsOver()
    {
        var none = new Meadow { LendsAfter = 20_000 };
        Runs(With(none), 2);
        Assert.Equal(["dragon-ride/none-came"], none.Told);
        var slow = new Meadow { LendsAfter = 9_000 };
        Runs(With(slow), Hunts.ComesIn + 2);
        Assert.Equal(["dragon-ride/none-came"], slow.Told);
        var refused = new Meadow { Sends = false };
        Runs(With(refused), 2);
        Assert.Equal(["admin/dragon-there"], refused.Told);
    }

    [Fact]
    public void ANetThatFallsBeforeSheIsThereIsWasted()
    {
        var meadow = new Meadow();
        var hunts = With(meadow);
        Runs(hunts, 0.5);
        hunts.KnotHit(FakeHunt.Bo);
        Assert.Equal(["dragon-hunt/fell-early"], meadow.Told);
        Assert.Contains("net OnTheGround", meadow.Trace);
        Assert.False(hunts.Busy);
        // And another trap can stand at once, in place of what is left.
        Assert.True(hunts.Begin(FakeHunt.Bo).Ok);
        Found(hunts);
        Assert.Equal(["removed", "built", "called"], meadow.Trace[^3..]);
    }

    /// <summary>A hunt in which she lies dazed, with Ada at her shoulder and Bo farther off.</summary>
    private static (Meadow Meadow, Hunts Hunts, Action<Func<bool>> Until) Dazed()
    {
        var meadow = new Meadow();
        var hunts = With(meadow);
        void Until(Func<bool> there)
        {
            for (var i = 0; !there(); i++)
            {
                Assert.True(i < 6000, $"still {hunts.Mind?.Stage}");
                hunts.Tick(Step);
                meadow.Hunt.Moves();
            }
        }

        meadow.Hunt.Put(FakeHunt.Ada, new(20, 0, 3));
        meadow.Hunt.Put(FakeHunt.Bo, new(-15, 0, 9));
        Until(() => hunts.Mind?.Stage == HuntStage.Eats);
        hunts.KnotHit(FakeHunt.Ada);
        var way = hunts.Mind!.Way!;
        meadow.Hunt.Put(FakeHunt.Ada, way.Feet + Vector3.Transform(new Vector3(3, 0, 5), HuntWay.Level(way.Yaw)));
        // One blow alone goes no farther than under the next step of her health: three do it.
        Assert.True(meadow.Hunt.Hit(FakeHunt.Ada, 1) + meadow.Hunt.Hit(FakeHunt.Ada, 1) + meadow.Hunt.Hit(FakeHunt.Ada, 1) > 0.5);
        Assert.Equal(HuntStage.Dazed, hunts.Mind.Stage);
        Assert.Null(meadow.Taken);
        Until(() => hunts.Mind.MayBeClimbed);
        Assert.Equal("offered", meadow.Trace[^1]);
        return (meadow, hunts, Until);
    }

    [Fact]
    public void WhoeverTakesThePromptOfADazedDragonGetsHer()
    {
        var (meadow, hunts, until) = Dazed();
        List<EntityId> asked = [];
        hunts.Climbs = p =>
        {
            asked.Add(p);
            return StableReply.Done("");
        };
        var taken = meadow.Taken!;
        taken(FakeHunt.Bo);
        Assert.Equal("dragon-hunt/closer", meadow.Told[^1]);
        Assert.Empty(asked);
        Assert.Null(hunts.Climb(FakeHunt.Bo));
        taken(FakeHunt.Ada);
        Assert.Equal([FakeHunt.Ada], asked);
        // Until their game has answered she lies there as before.
        Assert.True(hunts.Busy);
        // Somebody else who takes it after them reads that, wherever they stand.
        taken(FakeHunt.Bo);
        Assert.Equal("admin/dragon-ridden", meadow.Told[^1]);
        Assert.Equal([FakeHunt.Ada], asked);
        var mount = hunts.Climb(FakeHunt.Ada);
        Assert.Same(meadow.Hunt, mount?.Steed);
        Assert.Equal((hunts.Trap!.Bait, HuntPart.Stands), (mount!.Value.Middle, mount.Value.Stands.Part));
        Assert.Equal("offer gone", meadow.Trace[^1]);
        // It came off her as she sank.
        Assert.Contains("net Slips", meadow.Trace);
        Assert.DoesNotContain("net Burst", meadow.Trace);
        Assert.Null(hunts.Climb(FakeHunt.Ada));
        until(() => !hunts.Busy);
        Assert.Equal((HuntEnd.Climbed, 0, false), (hunts.Mind!.End, meadow.Hunt.GivenBack, meadow.Hunt.CanBeHit));
        // What is left of the trap goes later, and nobody takes her prompt off again.
        taken(FakeHunt.Ada);
        Assert.Single(asked);
        // Each press that nothing came of has its line in the log, and the one that got her has none.
        string InVain(EntityId who, string why) => DragonRides.InVain(who, meadow.Hunt.Body, why);
        Assert.Equal([InVain(FakeHunt.Bo, "they are too far from it, or not at its shoulders"), InVain(FakeHunt.Bo, "somebody else took it first"), InVain(FakeHunt.Ada, "it doesn't lie there any more")], meadow.OfRides);
        Runs(hunts, Hunts.Stays + 1);
        Assert.Equal(["offer gone", "removed"], meadow.Trace[^2..]);
    }

    /// <summary>Their game has to answer first, and they have to come to a stand. Whoever took the prompt in the last moment gets her all the same, and she stays down for that once. For
    /// everybody else her time is over when it always is; and where nobody took it nothing of it is any different.</summary>
    [Fact]
    public void AClimbBegunInTimeCounts()
    {
        // Seconds from shortly before the end until nobody can climb on or finish her any more, and until she stirs.
        (double Open, double Lies, bool Gets) Ends(bool presses, double answers = 100)
        {
            var (meadow, hunts, until) = Dazed();
            hunts.Climbs = _ => StableReply.Done("");
            meadow.Hunt.Put(FakeHunt.Bo, meadow.Hunt.Hunters[FakeHunt.Ada].At);
            until(() => hunts.Mind!.MayActFor < 0.1);
            Assert.True(hunts.Mind!.IsBeside(FakeHunt.Bo));
            if (presses) meadow.Taken!(FakeHunt.Ada);
            var (open, lies) = (0.0, 0.0);
            for (; meadow.Hunt.Played[^1].Clip != HuntClips.DazedOut && lies < 10; lies += Step)
            {
                if (lies > answers) return (open, lies, hunts.Climb(FakeHunt.Ada) is not null);
                if (hunts.Mind!.MayBeClimbed) open += Step;
                // It is over for them: neither do they get on her nor finish her, and there is no prompt.
                else Assert.True(!hunts.Mind.Climb(FakeHunt.Bo) && !hunts.Mind.Slay(FakeHunt.Bo) && meadow.Trace[^1] == "offer gone");
                hunts.Tick(Step);
            }
            return (open, lies, hunts.Climb(FakeHunt.Ada) is not null);
        }

        var (as_, waits) = (Ends(false), Ends(true));
        Assert.Equal((as_.Open, false, false), (waits.Open, as_.Gets, waits.Gets));
        Assert.InRange(waits.Lies - as_.Lies, HuntNumbers.AwaitsFor - 0.15, HuntNumbers.AwaitsFor + 0.05);
        Assert.InRange(Ends(true, 0.6).Lies, 0.6, 0.7);
        Assert.True(Ends(true, 0.6).Gets);
    }

    /// <summary>Whoever has a dragon already reads that before anything else, wherever they stand. The moment they set it free they may climb on, and for the others nothing of it counts.</summary>
    [Fact]
    public void WhoeverHasADragonClimbsOnOnlyOnceItIsFree()
    {
        var (meadow, hunts, _) = Dazed();
        HashSet<EntityId> have = [FakeHunt.Ada, FakeHunt.Bo];
        List<EntityId> asked = [];
        hunts.NoRoom = p => have.Contains(p) ? StableReply.No("own-dragon/full") : null;
        hunts.Climbs = p =>
        {
            asked.Add(p);
            return StableReply.Done("");
        };
        var offer = meadow.Offer!;
        Assert.True(offer.Full(FakeHunt.Ada));
        offer.Climbs(FakeHunt.Bo);
        Assert.Equal("own-dragon/full", meadow.Told[^1]);
        offer.Climbs(FakeHunt.Ada);
        Assert.Equal("own-dragon/full", meadow.Told[^1]);
        Assert.Empty(asked);
        have.Remove(FakeHunt.Ada);
        Assert.Equal((false, true), (offer.Full(FakeHunt.Ada), offer.Full(FakeHunt.Bo)));
        offer.Climbs(FakeHunt.Ada);
        Assert.Equal([FakeHunt.Ada], asked);
        // What can't be read stops no hunt: it is asked in every step.
        hunts.NoRoom = _ => throw new InvalidDataException("their dragons");
        Assert.False(offer.Full(FakeHunt.Ada));
    }

    /// <summary>Not only after the whole fight: once, as they lay the trap or as they bring the net down on her.</summary>
    [Fact]
    public void WhoeverHasADragonReadsEarlyThatThisOneIsNotForThem()
    {
        // Ada lays the trap, and cuts the net as well: she has read it already.
        var (laid, hunts) = Caught([FakeHunt.Ada], FakeHunt.Ada);
        Assert.Equal([FakeHunt.Ada], laid.ToldTo);
        hunts.KnotHit(FakeHunt.Ada);
        Assert.Single(laid.ToldTo);
        // Bo cuts it. With no dragon of Bo's there is nothing to say, whatever Ada has.
        Assert.Equal([FakeHunt.Ada], Caught([FakeHunt.Ada], FakeHunt.Bo).Meadow.ToldTo);
        Assert.Equal([FakeHunt.Bo], Caught([FakeHunt.Bo], FakeHunt.Bo).Meadow.ToldTo);
        Assert.Equal([FakeHunt.Ada, FakeHunt.Bo], Caught([FakeHunt.Ada, FakeHunt.Bo], FakeHunt.Bo).Meadow.ToldTo);
        Assert.Empty(Caught([], FakeHunt.Ada).Meadow.ToldTo);
        // Nothing is in the net yet.
        var (early, still) = Caught([FakeHunt.Bo], null);
        still.KnotHit(FakeHunt.Bo);
        Assert.Empty(early.ToldTo);
    }

    /// <param name="have">Who has a dragon already.</param>
    /// <param name="cuts">Null: she is on her way, and nobody has cut anything.</param>
    private static (Meadow Meadow, Hunts Hunts) Caught(EntityId[] have, EntityId? cuts)
    {
        var meadow = new Meadow();
        var hunts = new Hunts(meadow) { NoRoom = p => have.Contains(p) ? StableReply.No("own-dragon/full") : null };
        Assert.True(hunts.Begin(FakeHunt.Ada).Ok);
        Found(hunts);
        meadow.Hunt.Put(FakeHunt.Ada, new(20, 0, 3));
        meadow.Hunt.Put(FakeHunt.Bo, new(-15, 0, 9));
        for (var i = 0; cuts is null ? hunts.Mind is null : hunts.Mind?.Stage != HuntStage.Eats; i++)
        {
            Assert.True(i < 6000, $"still {hunts.Mind?.Stage}");
            hunts.Tick(Step);
            meadow.Hunt.Moves();
        }
        if (cuts is not { } by) return (meadow, hunts);
        hunts.KnotHit(by);
        Assert.Equal(HuntStage.Netted, hunts.Mind!.Stage);
        return (meadow, hunts);
    }

    /// <summary>She throws them off: she comes down for a last time, where anybody may climb on or finish her, and the ride goes on where it was. Thrown off again they have lost her.</summary>
    [Fact]
    public void ThrownOffOnceSheLiesThereOnceMore()
    {
        var (meadow, hunts, until) = Dazed();
        Assert.Equal((HuntNumbers.MayActFor, false), (meadow.Offer!.Of, meadow.Offer.Last));
        var mount = hunts.Climb(FakeHunt.Ada)!.Value;
        Assert.Equal(0, mount.Breaks);
        Runs(hunts, Hunts.Stays + 1);
        Assert.Equal((false, null), (hunts.Busy, hunts.Mind));
        Assert.Equal("removed", meadow.Trace[^1]);
        meadow.Told.Clear();

        meadow.Hunt.Ridden(new(0, 250, 90), new(24, 0, 0), HuntWay.Level(90));
        meadow.Hunt.Put(FakeHunt.Ada, new(0, 245, 90));
        Assert.True(mount.Thrown!(1));
        // Bo hurt nothing of her, and stands there; whoever fell counts from afar.
        Assert.Equal([FakeHunt.Ada], meadow.From);
        Assert.True(hunts.Busy);
        Assert.Equal("dragon-hunt/already", hunts.Begin(FakeHunt.Bo).Key);
        Assert.False(mount.Thrown(1));
        until(() => meadow.Falls is not null);
        Assert.Equal(["ComesDown"], meadow.Told);
        until(() => hunts.Mind!.MayBeClimbed);
        Assert.Equal((null, HuntStage.Dazed), (meadow.Falls, meadow.Shown));
        Assert.Equal((HuntNumbers.AgainFor, true), (meadow.Offer!.Of, meadow.Offer.Last));
        Assert.InRange(meadow.Left[^1], HuntNumbers.AgainFor - 0.1, HuntNumbers.AgainFor);
        Assert.Equal(["ComesDown", "DownAgain"], meadow.Told);

        var way = hunts.Mind!.Way!;
        meadow.Hunt.Put(FakeHunt.Bo, way.Feet + Vector3.Transform(new Vector3(3, 0, 3), HuntWay.Level(way.Yaw)));
        hunts.Tick(Step);
        var last = hunts.Climb(FakeHunt.Bo)!.Value;
        Assert.Equal((1, true, 0), (last.Breaks, last.Thrown is null, meadow.Hunt.GivenBack));
        Assert.False(mount.Thrown(2));
        Runs(hunts, Hunts.Stays + 1);
        Assert.Equal((false, null), (hunts.Busy, hunts.Mind));
        Assert.Equal(["offer gone", "removed"], meadow.Trace[^2..]);
    }

    /// <summary>An admin has ended the hunt, or the server stops, while she is ridden: nothing comes down any more.</summary>
    [Fact]
    public void AfterTheEndNothingComesDownOnceMore()
    {
        var (meadow, hunts, _) = Dazed();
        var mount = hunts.Climb(FakeHunt.Ada)!.Value;
        hunts.Reset();
        Assert.False(mount.Thrown!(1));
        Assert.Equal((false, null, 0), (hunts.Busy, hunts.Mind, meadow.Hunt.GivenBack));

        // And in the middle of it: she is free, her place isn't marked any more.
        var (other, stops, until) = Dazed();
        mount = stops.Climb(FakeHunt.Ada)!.Value;
        stops.Tick(Step);
        other.Hunt.Ridden(new(0, 250, 90), new(24, 0, 0), HuntWay.Level(90));
        // The trap still stands there: it goes at once, and once.
        Assert.True(mount.Thrown!(0));
        Assert.Single(other.Trace, t => t == "removed");
        until(() => other.Falls is not null);
        stops.Reset();
        Assert.Equal((false, null, 1), (stops.Busy, other.Falls, other.Hunt.GivenBack));
    }

    [Fact]
    public void WhoeverTakesThePromptAtHerHeadFinishesHer()
    {
        var (meadow, hunts, _) = Dazed();
        var offer = meadow.Offer!;
        // One prompt at her shoulders, the other at her head, a few metres apart.
        Assert.InRange(Vector3.Distance(offer.Seat, offer.Head), 4, 12);
        Assert.Equal(0, meadow.Hunt.Hit(FakeHunt.Ada, 1));
        Assert.False(meadow.Hunt.Dead);
        offer.Finishes!(FakeHunt.Bo);
        Assert.Equal((true, HuntEnd.Killed), (meadow.Hunt.Dead, hunts.Mind!.End));
        hunts.Tick(Step);
        Assert.Equal((null, 0.0), (meadow.Offer, meadow.Left[^1]));
        // Too late for the other one, and the line isn't said again.
        var lines = meadow.Left.Count;
        offer.Climbs(FakeHunt.Ada);
        Runs(hunts, 1);
        Assert.Equal((lines, HuntEnd.Killed), (meadow.Left.Count, hunts.Mind.End));
    }

    [Fact]
    public void ThePromptGoesWhenSheComesToOrAnAdminEndsIt()
    {
        var (meadow, hunts, until) = Dazed();
        Assert.InRange(meadow.Left[0], HuntNumbers.MayActFor - 0.1, HuntNumbers.MayActFor);
        until(() => !hunts.Mind!.MayBeClimbed);
        // Not while she shakes herself awake either.
        Assert.Equal((HuntStage.Dazed, "offer gone"), (hunts.Mind!.Stage, meadow.Trace[^1]));
        Assert.InRange(hunts.Mind.DazedLeft, HuntClips.DazedOut.Seconds - 2 * Step, HuntClips.DazedOut.Seconds);
        Assert.Null(hunts.Climb(FakeHunt.Ada));

        var (other, stops, _) = Dazed();
        stops.Stop();
        Assert.Equal(["offer gone", "removed"], other.Trace[^2..]);
        Assert.Equal(1, other.Hunt.GivenBack);
    }

    private static Hunts With(Meadow meadow)
    {
        var hunts = new Hunts(meadow);
        Assert.True(hunts.Begin(FakeHunt.Ada).Ok);
        Found(hunts);
        meadow.Told.Clear();
        return hunts;
    }

    /// <summary>Until the look for a place has ended.</summary>
    private static void Found(Hunts hunts)
    {
        for (var i = 0; i < 100 && hunts.Looks; i++) hunts.Tick(Step);
        Assert.False(hunts.Looks);
    }

    private static (bool, string) Of(StableReply reply) => (reply.Ok, reply.Key);
}

/// <summary>Where the pieces of a trap go.</summary>
public sealed class TrapPartsTests
{
    private static PlacedProp Prop(int kind, WorldPosition at) => new(new(77), new Guid(kind, 0, 0, new byte[8]), "a thing", at, Quaternion.Identity, Vector3.One, 0, default, default);

    /// <summary>A trap stands for hours, and its pieces go by their numbers. A piece that is gone meanwhile has left its number to whatever was built next: a chest went with all that was in it.</summary>
    [Fact]
    public void OnlyWhatWePutThereIsTakenAway()
    {
        var at = new WorldPosition(100, 20, 300);
        OurThing post = new(new(77), at, Prop(1, at with { Y = 20.02 }));
        Assert.True(post.Is(Prop(1, at with { Y = 20.02 })));
        Assert.False(post.Is(null));
        // Another thing in the same place, and the same kind of thing elsewhere.
        Assert.False(post.Is(Prop(2, at)));
        Assert.False(post.Is(Prop(1, at with { X = 104 })));
        // The game said something odd of where it stands, in the step in which it was put there.
        Assert.True((post with { Was = Prop(1, new(0, 0, 0)) }).Is(Prop(1, at)));
        // It couldn't say then what we had put there: where it stands has to do.
        Assert.True((post with { Was = null }).Is(Prop(1, at)));
        Assert.False((post with { Was = null }).Is(Prop(2, at with { X = 140 })));
    }

    /// <summary>Somebody built a base round a trap, the game saved its pieces with it, and after the restart they stood there twice, the old ones for good.</summary>
    [Fact]
    public void WhatAnEarlierRunHasLeftOfOneGoesAndNothingElse()
    {
        PlacedProp One(uint id, string kind) => Prop(1, default) with { Entity = new(id), TemplateName = kind };
        PlacedProp[] there = [One(1, TrapParts.Posts[0]), One(2, TrapParts.Net), One(3, "Prop_Storage_24_T1_Box"), One(4, TrapParts.Bait), One(5, "kiln-warhorse.finish-prompt")];
        Assert.Equal([new EntityId(1), new EntityId(2)], OurThing.Left(there, static kind => TrapParts.All.Contains(kind), static thing => thing == new EntityId(4)));
    }

    private static readonly WorldPosition Place = new(100, 50, -200);

    /// <summary>A corner or the middle of a piece as it stands in the world, from the place.</summary>
    private static Vector3 Of(TrapParts.Piece piece, Vector3 own)
    {
        var off = Vector3.Transform(own * piece.Scale, piece.Turned);
        return new((float)(piece.At.X - Place.X) + off.X, (float)(piece.At.Y - Place.Y) + off.Y, (float)(piece.At.Z - Place.Z) + off.Z);
    }

    /// <summary>Which way she looks, and how much higher the post at her x is than the other.</summary>
    public static TheoryData<float, float> Ways => new() { { 0, 0 }, { 65, 0 }, { 200, 1.5f }, { -90, -2 } };
    private static (Vector3 Ahead, Vector3 Side, WorldPosition One, WorldPosition Two) Stands(float yaw, float higher)
    {
        var (ahead, side) = (Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw)), Vector3.Transform(Vector3.UnitX, HuntWay.Level(yaw)));
        return (ahead, side, HuntTrap.At(Place, side * (HuntNumbers.PostsApart / 2) + Vector3.UnitY * higher), HuntTrap.At(Place, -side * (HuntNumbers.PostsApart / 2)));
    }

    /// <summary>Whichever of the two is the first, each post leans to the other and has its core outside: the models of a pair aren't alike.</summary>
    [Theory, MemberData(nameof(Ways))]
    public void EachPostHasItsOwnModelAndItsCoreOutside(float yaw, float higher)
    {
        var (ahead, side, one, two) = Stands(yaw, higher);
        foreach (var (foot, other, which) in new[] { (one, two, 0), (two, one, 1) })
        {
            var (post, core) = (TrapParts.PostAt(foot, other, ahead), TrapParts.CoreAt(foot, other, ahead));
            Assert.Equal((TrapParts.Posts[which], TrapParts.Cores[which], foot, 1f, 1f), (post.Name, core.Name, post.At, post.Scale, core.Scale));
            Near(ahead, Vector3.Transform(Vector3.UnitZ, post.Turned));
            Near(side, Vector3.Transform(Vector3.UnitX, post.Turned));
            var outwards = Vector3.Normalize(Between(other, foot) with { Y = 0 });
            Near(outwards * TrapParts.KnotBeyond + Vector3.UnitY * TrapParts.KnotHigh, Between(foot, core.At));
        }
        var bait = TrapParts.BaitAt(Place, ahead);
        Assert.Equal((TrapParts.Bait, Place), (bait.Name, bait.At));
        Near(ahead, Vector3.Transform(Vector3.UnitZ, bait.Turned));
    }

    /// <summary>It is tied to both tops, also where one of them stands higher.</summary>
    [Theory, MemberData(nameof(Ways))]
    public void TheNetHangsFromTopToTop(float yaw, float higher)
    {
        var (ahead, _, one, two) = Stands(yaw, higher);
        foreach (var net in new[] { TrapParts.Hangs(one, two, ahead), TrapParts.Hangs(two, one, ahead) })
        {
            Assert.Equal(TrapParts.Net, net.Name);
            foreach (var (foot, x) in new[] { (one, 1), (two, -1) })
                Near(Between(Place, foot) + Vector3.UnitY * HuntNumbers.PostsHigh, Of(net, new(x * HuntNumbers.PostsApart / 2, HuntNumbers.PostsHigh, 0)));
            Near(ahead, Vector3.Transform(Vector3.UnitZ, net.Turned));
            Assert.InRange(net.Scale, 0.999f, 1.02f);
        }
    }

    /// <summary>On the ground it follows a slope, and where nobody can tell what is there it is level.</summary>
    [Theory, MemberData(nameof(Ways))]
    public void TheNetLiesAsTheGroundDoes(float yaw, float _)
    {
        var (ahead, side, _, _) = Stands(yaw, 0);
        double Slope(WorldPosition at) => Place.Y + 0.15 * Vector3.Dot(Between(Place, at), ahead) - 0.05 * Vector3.Dot(Between(Place, at), side);
        var lies = TrapParts.Lies(Place, ahead, 1, at => Slope(at));
        Assert.Equal(TrapParts.Lying, lies.Name);
        foreach (var (x, z) in new[] { (0, 0), (4, 0), (-4, 0), (0, 6), (0, -6), (3, 5) })
        {
            var at = Of(lies, new(x, 0, z));
            Assert.InRange(Place.Y + at.Y - Slope(HuntTrap.At(Place, at)), 0, 0.06);
            Assert.True(MathF.Abs(Vector3.Dot(at, ahead) - z) < 0.12f && MathF.Abs(Vector3.Dot(at, side) - x) < 0.12f, $"{at}");
        }
        var level = TrapParts.Lies(Place, ahead, 0.5f, static _ => null);
        Near(ahead, Vector3.Transform(Vector3.UnitZ, level.Turned));
        Near(Vector3.UnitY, Vector3.Transform(Vector3.UnitY, level.Turned));
        Assert.Equal(0.5f, level.Scale);

        // In the air that edge is up which is ahead.
        var flies = TrapParts.Flies(Place, ahead);
        Assert.True(Of(flies, Vector3.UnitZ * 7).Y > 3 && Of(flies, Vector3.UnitZ * -7).Y < -3 && Vector3.Transform(Vector3.UnitY, flies.Turned).Y > 0.7f);
        Near(side, Vector3.Transform(Vector3.UnitX, flies.Turned));
    }

    private static Dictionary<string, System.Text.Json.JsonElement> Things()
    {
        // What one bumps into at the harpoon throwers is made by itself (art/harpoon/moves.py).
        return new[] { "dragon-trap.json", "harpoon.json" }.SelectMany(static name =>
        {
            using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "content", name)), new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
            return file.RootElement.GetProperty("templates").GetProperty("add").EnumerateArray().Select(static m => m.Clone()).ToArray();
        }).ToDictionary(m => m.GetProperty("name").GetString()!);
    }

    /// <summary>In the lab the game took away what hung without ground under it, fence, doll and post alike: the mod's own have nothing that looks for it. And nobody bumps into the net: the dragon stood on it, almost a metre
    /// over the ground.</summary>
    [Fact]
    public void EveryPieceMayHangAndNobodyBumpsIntoTheNet()
    {
        var made = Things();
        Assert.Equal(TrapParts.All.Append(LiveDown.Thing).Order(StringComparer.Ordinal), made.Keys.Order(StringComparer.Ordinal));
        // They are in worlds that were saved.
        Assert.Equal("f9e61cf0-4c51-57b5-9143-ca316e884619", made[TrapParts.Net].GetProperty("guid").GetString());
        Assert.Equal("a561f181-78cd-5fef-a897-3a93b0427340", made[LiveDown.Thing].GetProperty("guid").GetString());
        Assert.Equal("46b3d586-e48c-5e0d-810b-7e6101e5d61f", made[HarpoonPlay.Solid].GetProperty("guid").GetString());
        Assert.All(made, one =>
        {
            // By the item that places it: the piece itself has another name, and the lab's server knew none by the item's.
            Assert.StartsWith("item:", one.Value.GetProperty("base").GetString());
            var gone = one.Value.GetProperty("removeComponents").EnumerateArray().Select(c => c.GetString()!).ToArray();
            Assert.Contains("AttachToSurface", gone);
            Assert.Contains("AttachToSurfaceIsSleeping", gone);
            foreach (var body in new[] { "StaticCollider", "StaticClientCollider" }) Assert.Equal(one.Key is TrapParts.Net or TrapParts.Lying, gone.Contains(body));
        });
        // Only what has health says who hit it. On the doll's head a hit counts double, and that is a thing of its own in the air over it.
        Assert.All(TrapParts.Cores, core =>
        {
            Assert.Equal("item:Prop_Decoration_T3_TrainingDoll_01", made[core].GetProperty("base").GetString());
            Assert.Contains("SubEntities", made[core].GetProperty("removeComponents").EnumerateArray().Select(c => c.GetString()));
        });
    }

    /// <summary>The core hangs above every sword's swing, and in the lab one went through under it. Its body reaches down over the chain that holds it, so whoever stands beside it needs no bow; it stays clear of the ground.</summary>
    [Fact]
    public void ASwordReachesACoreByItsChain()
    {
        var made = Things();
        Assert.All(TrapParts.Cores, core =>
        {
            float Of(string field) => made[core].GetProperty("fields").GetProperty($"ColliderResourceComponent.colliders[0].dataArray[0].{field}").GetSingle();
            // The game measures a capsule from the middle of its lower ball, and its length from there to the middle of the upper one.
            var (radius, lower) = (Of("shape.radius"), TrapParts.KnotHigh + Of("offset.y"));
            Assert.Equal(TrapParts.KnotWide, radius);
            Assert.InRange(lower - radius, 0.6f, 0.8f);
            Assert.InRange(lower + Of("shape.length") + radius, TrapParts.KnotHigh + 0.4f, TrapParts.KnotHigh + 0.5f);
        });
    }

    /// <summary>A core carries its light as the game's lamps do, so it burns for whoever comes by later too. It is only a light: the store for effect pictures is full.</summary>
    [Fact]
    public void EachCoreCarriesItsLight()
    {
        var (light, looks) = Assert.Single(AssetAndProjectTests.Blocks("trap.vfx").RootElement.GetProperty("vfx").EnumerateObject().Select(l => (l.Name, l.Value)));
        Assert.True(looks.TryGetProperty("light", out var shines) && !looks.TryGetProperty("particles", out _));
        Assert.False(shines.TryGetProperty("lifetime", out _));          // it doesn't burn out
        var made = Things();
        Assert.All(TrapParts.All, piece =>
        {
            var carries = made[piece].TryGetProperty("addComponents", out var more) && more.EnumerateArray().Any(c => c.GetString() == "VfxComponentResource");
            Assert.Equal(TrapParts.Cores.Contains(piece), carries);
            if (!carries) return;
            Assert.Contains("VfxComponent", more.EnumerateArray().Select(c => c.GetString()));
            var fields = made[piece].GetProperty("fields");
            Assert.Equal(BlockDataTests.Uuid5(new("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77"), $"{HorseKinds.ModId}:vfx:{light}").ToString(), fields.GetProperty("VfxComponentResource.vfx").GetString());
            Assert.Equal(1, fields.GetProperty("VfxComponent.attachmentOffset.orientationOffset.w").GetInt32());          // added components start at zero, and zero is no turn at all
        });
    }

    /// <summary>Each piece shows the model that is cooked for it, and none has the shape of another one: the physics keeps them by a number.</summary>
    [Fact]
    public void EveryPieceShowsItsModel()
    {
        System.Text.Json.JsonElement Read(string file) => System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", file))).RootElement;
        var steps = Read("cook.json").GetProperty("steps").EnumerateArray().Where(s => s.TryGetProperty("name", out var name) && name.GetString()!.StartsWith("models/trap/", StringComparison.Ordinal)).ToDictionary(s => s.GetProperty("name").GetString()!["models/trap/".Length..]);
        var cooked = Read("assets.json").GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("guid", out _)).ToLookup(e => e.GetProperty("file").GetString()!, e => e.GetProperty("guid").GetString()!);
        var materials = AssetAndProjectTests.Blocks("trap.materials").RootElement.GetProperty("materials");
        var made = Things();
        Dictionary<string, string> shows = new() { [TrapParts.Net] = "net", [TrapParts.Lying] = "net_lies", [TrapParts.Bait] = "bait", [TrapParts.Posts[0]] = "post_b", [TrapParts.Posts[1]] = "post_a", [TrapParts.Cores[0]] = "core_b", [TrapParts.Cores[1]] = "core_a" };
        // What stands in for a post while its creature moves: the same hard sides, and nothing one sees.
        var solids = TrapParts.Posts.ToDictionary(TrapMoves.SolidOf);
        Assert.Equal(TrapParts.All.Order(StringComparer.Ordinal), shows.Keys.Concat(solids.Keys).Append(HarpoonPlay.Solid).Order(StringComparer.Ordinal));
        // The one under a harpoon thrower shows as little.
        Assert.Equal(made[solids.Keys.First()].GetProperty("fields").GetProperty("ModelResource.model").GetString(), made[HarpoonPlay.Solid].GetProperty("fields").GetProperty("ModelResource.model").GetString());
        foreach (var (solid, post) in solids)
        {
            string[] Sides(string of) => [.. made[of].GetProperty("fields").EnumerateObject().Where(f => f.Name.EndsWith(".hash.value", StringComparison.Ordinal)).Select(f => f.Value.GetRawText())];
            Assert.Equal(Sides(post), Sides(solid));
            Assert.Equal(BlockDataTests.Uuid5(new("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77"), $"{HorseKinds.ModId}:model:models/trap/post_solid").ToString(), made[solid].GetProperty("fields").GetProperty("ModelResource.model").GetString());
        }
        // What moves of it, and the net once it is torn (TrapMoves).
        string[] moves = ["net_moves", "net_rags", "post_a_whips", "post_b_whips"];
        Assert.Equal(shows.Values.Concat(moves).Append("post_solid").Order(StringComparer.Ordinal), steps.Keys.Order(StringComparer.Ordinal));
        void Levels(string model)
        {
            var wears = steps[model].GetProperty("materialMap");
            var levels = steps[model].GetProperty("lods").EnumerateArray().Select(l => l.GetString()!).Prepend(steps[model].GetProperty("gltf").GetString()!).ToArray();
            Assert.Equal((4, 4), (levels.Length, steps[model].GetProperty("pixelSizes").GetArrayLength()));
            var triangles = int.MaxValue;
            foreach (var level in levels)
            {
                var file = new ModelFilesTests.Glb(level["../models/".Length..]);
                var parts = file.Primitives().ToArray();
                Assert.All(parts, p => Assert.True(file.PicturesOff(p.Material) < .002f, $"{level} {p.Material}: off by {file.PicturesOff(p.Material)}, run art/trap/wrap.py on it"));
                Assert.All(parts, p => Assert.True(p.Positions.Length < 65_535 && materials.TryGetProperty(wears.GetProperty(p.Material).GetString()!, out _), $"{level} {p.Material}: {p.Positions.Length}"));
                Assert.InRange(parts.Sum(p => p.Indices.Length / 3), 1, triangles - 1);
                triangles = parts.Sum(p => p.Indices.Length / 3);
            }
        }
        Assert.All(moves, Levels);
        List<double> shapes = [];
        foreach (var (piece, model) in shows)
        {
            var fields = made[piece].GetProperty("fields");
            var shown = fields.GetProperty("ModelResource.model").GetString();
            Assert.Equal(BlockDataTests.Uuid5(new("6f6d2a44-53c1-5c52-9d51-0a3c6e1f2b77"), $"{HorseKinds.ModId}:model:models/trap/{model}").ToString(), shown);          // the cook makes it from the step's name
            Assert.All(cooked[$"cooked/{steps[model].GetProperty("stem").GetString()}.bin"], line => Assert.Equal(shown, line));          // its line is there once it is cooked
            shapes.AddRange(fields.EnumerateObject().Where(f => f.Name.EndsWith(".hash.value", StringComparison.Ordinal)).Select(f => f.Value.GetDouble()));
            Levels(model);
        }
        Assert.Equal(5, shapes.Distinct().Count());
        Assert.Equal(5, shapes.Count);
    }

    /// <summary>The code knows from the sculpt how high things are and where the core is. The cook turns x round, so the post that leans to its x- in the file leans to x+ in the game.</summary>
    [Fact]
    public void TheModelsHaveTheMeasuresTheCodeSays()
    {
        static (Vector3 Min, Vector3 Max) Box(string model, Func<string, bool>? of = null)
        {
            var all = new ModelFilesTests.Glb($"trap/{model}.glb").Primitives().Where(p => of?.Invoke(p.Material) ?? true).SelectMany(p => p.Positions).ToArray();
            return (all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max));
        }
        foreach (var (model, inwards) in new[] { ("post_a", -1), ("post_b", 1) })
        {
            var (min, max) = Box(model, m => m == "trap_post");
            Assert.InRange(max.Y, HuntNumbers.PostsHigh, HuntNumbers.PostsHigh + 1);
            // For slopes.
            Assert.InRange(min.Y, -1.2f, -0.3f);
            var top = new ModelFilesTests.Glb($"trap/{model}.glb").Primitives().Where(p => p.Material == "trap_post").SelectMany(p => p.Positions).Where(p => p.Y > 6).Average(p => p.X);
            Assert.True(top * inwards > 0.4f, $"{model} leans to {top}");
        }
        foreach (var model in new[] { "core_a", "core_b" })
        {
            var (min, max) = Box(model, m => m == "trap_core");
            Assert.True(((min + max) / 2).Length() < 0.05f && (max - min).X is > 0.4f and < 2 * TrapParts.KnotWide, $"{model}: {min} to {max}");
        }
        Assert.InRange(Box("bait").Max.Y, TrapParts.BaitHigh - 0.2f, TrapParts.BaitHigh + 0.4f);
        Assert.InRange(Box("net").Max.Y, HuntNumbers.PostsHigh, HuntNumbers.PostsHigh + 1);
        var lies = Box("net_lies");
        Assert.True(lies.Max.Y < 0.6f && lies.Min.Y > -0.4f && (lies.Min + lies.Max).Length() < 2.5f, $"{lies}");
    }

    private static Vector3 Between(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
    private static void Near(Vector3 should, Vector3 at) => Assert.True((should - at).Length() < 0.02f, $"{at}, not {should}");
}
