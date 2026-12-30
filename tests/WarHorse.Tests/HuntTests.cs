// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A trap on a meadow, a dragon that flies as she is told, and hunters who go where the test puts them.</summary>
internal sealed partial class FakeHunt : IHuntHost, IHuntSteed
{
    internal static readonly WorldPosition Bait = new(-700, 310, 2400);
    internal static readonly EntityId Ada = new(11), Bo = new(12), Cy = new(13);
    private double _step;
    /// <summary>The game moves a body for no longer than this in a step, however long the step was.</summary>
    private float _moves;
    private readonly float _ground;
    private Vector3 _at, _velocity;
    private Quaternion _attitude;
    /// <summary>The last order, and the one before, which is carried out in this step: as Kiln does it.</summary>
    private (Vector3 Velocity, Quaternion Attitude) _told, _sent;
    private Func<EntityId, double, WorldPosition?, double>? _takes;

    internal FakeHunt(float yaw = 0, ulong seed = 1, double step = 1 / 30.0, float ground = 0, double health = 1, float from = 1.1f, bool clearing = false, IHuntPlace? land = null, bool sentFar = true, params HuntSolid[] stand)
    {
        IsSentFar = sentFar;
        (_step, _moves, _ground, Health, Ahead) = (step, (float)Math.Min(step, DragonNumbers.MovesMost), ground, health, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw)));
        // As the ride takes her over: she has been sent to be looked at, and circles.
        var way = new DragonWay(HuntNumbers.Height, DragonNumbers.Radius);
        _at = way.Start(from, DragonNumbers.Radius, HuntNumbers.Height);
        for (var i = 0; i < 90; i++)
        {
            var order = way.Step(_moves, _at, null);
            (_velocity, _attitude) = (order.Velocity, order.Attitude);
            _at += _velocity * _moves;
        }
        _told = _sent = (_velocity, _attitude);
        Earth = land as IHuntGroundWorld;
        if (clearing) Floor = new HuntFloor(land ?? new Land(ground, stand), Trap(ground));
        Mind = new HuntMind(this, this, Bait, Ahead, ground, seed, Floor);
    }

    /// <summary>Even land with nothing but these on it.</summary>
    private sealed class Land(float ground, HuntSolid[] stand) : IHuntPlace
    {
        public double? Ground(WorldPosition place) => Bait.Y + ground;
        public bool? Clear(WorldPosition from, WorldPosition to) => true;
        public bool? Deadly(WorldPosition feet) => false;
        public bool NearBase(WorldPosition place) => false;
        public IHuntLook Around(WorldPosition min, WorldPosition max) => new Look(stand);
        public void Blocks(in HuntSolid by) { }
        private sealed class Look(HuntSolid[] all) : IHuntLook { public IReadOnlyList<HuntSolid>? Next() => all; }
    }

    private HuntTrap Trap(float ground)
    {
        var side = new Vector3(Ahead.Z, 0, -Ahead.X) * HuntNumbers.PostsApart / 2;
        WorldPosition Post(Vector3 aside) => HuntTrap.At(Bait, -Ahead * HuntNumbers.PostsBehind + aside + Vector3.UnitY * ground);
        return new(Bait, Ahead, ground, [Post(side), Post(-side)], HuntTrap.At(Bait, -Ahead * HuntNumbers.PostsBehind));
    }

    /// <summary>A tree so far from the bait.</summary>
    internal static HuntSolid Tree(float x, float z, float high = 20) => new("tree", new(Bait.X + x - 0.5, Bait.Y - 1, Bait.Z + z - 0.5), new(Bait.X + x + 0.5, Bait.Y + high, Bait.Z + z + 0.5));

    internal HuntFloor? Floor { get; }
    public bool IsSentFar { get; }
    /// <summary>The harpoon throwers at its posts, where the trap has any.</summary>
    internal bool Armed { get; set; }
    public IReadOnlyList<Vector3> Throwers => Armed ? HuntThrowers.Feet(Ahead, _ground) : [];
    public IHuntGroundWorld? Earth { get; }
    internal EntityId Seated { get; set; }
    public bool Sits(EntityId player) => Seated == player;
    internal HuntMind Mind { get; }
    internal Vector3 Ahead { get; }
    internal double Clock { get; private set; }
    /// <summary>The hunters by their places, metres from the bait.</summary>
    internal Dictionary<EntityId, DragonVisitor> Hunters { get; } = [];
    internal HashSet<EntityId> Sneaking { get; } = [];
    internal bool Beatable { get; set; } = true;
    internal bool? Wall { get; set; } = false;
    internal List<(double At, HuntStage Stage)> Stages { get; } = [];
    internal List<HuntNet> Nets { get; } = [];
    internal List<(HuntNews News, EntityId Who)> News { get; } = [];
    internal List<(double At, HuntHit Harm)> Harmed { get; } = [];
    internal List<HuntBlow> HarmedBy { get; } = [];
    internal List<DragonMoment> Moments { get; } = [];
    internal List<(double At, DragonClip Clip)> Played { get; } = [];
    internal List<(double At, Vector3 Feet, Vector3 Velocity, Quaternion Attitude, HuntPart Part)> Flown { get; } = [];
    internal int GivenBack { get; private set; }
    internal bool Dead { get; private set; }
    internal bool Eaten { get; private set; }
    internal int Growls { get; private set; }
    internal bool CanBeHit => _takes is not null;
    /// <summary>Metres a second in a second, and degrees a second.</summary>
    internal double Jolts { get; private set; }
    internal double Turns { get; private set; }

    internal FakeHunt Until(Func<FakeHunt, bool> there, double most = 200)
    {
        for (var end = Clock + most; !there(this) && !Mind.Over;)
        {
            Assert.True(Clock < end, $"still {Mind.Stage} after {Clock:0} s, {Mind.InTheAir}; she said last:\n{string.Join('\n', Log.TakeLast(12).Select(l => $"{l.At:0.0} {l.Line}"))}");
            Step();
        }
        return this;
    }

    internal FakeHunt Until(HuntStage stage, double most = 200) => Until(h => h.Mind.Stage == stage, most);
    internal FakeHunt For(double seconds)
    {
        var end = Clock + seconds;
        return Until(h => h.Clock >= end, seconds + 1);
    }

    internal void Step()
    {
        Clock += _step;
        while (_became.TryPeek(out var next) && next.At <= Clock) _became.Dequeue().Tells();
        if (Dry) s_meteorIn.SetValue(Mind, 1e6);
        Mind.Tick(_step);
        if (Stages.Count == 0 || Stages[^1].Stage != Mind.Stage) Stages.Add((Clock, Mind.Stage));
        if (Asleep) return;
        Moves();
        if (Mind.Way is { } way) Flown.Add((Clock, Feet, _velocity, _attitude, way.Part));
    }

    /// <summary>No meteor comes out of the red sky: for what is only about herself.</summary>
    internal bool Dry { get; set; }
    private static readonly System.Reflection.FieldInfo s_meteorIn = typeof(HuntMind).GetField("_meteorIn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    /// <summary>The next steps take so long by the clock, and so much less in the game.</summary>
    internal void Steps(double seconds, double moves) => (_step, _moves) = (seconds, (float)moves);
    internal double StepLasts => _step;

    /// <summary>The whole server stands still for so long: the game moves her body for no longer than in any step.</summary>
    internal void Hangs(double seconds)
    {
        Clock += seconds;
        while (_became.TryPeek(out var next) && next.At <= Clock) _became.Dequeue().Tells();
        Mind.Tick(seconds);
        (_velocity, _attitude) = _sent;
        _at += _velocity * (float)DragonNumbers.MovesMost;
        _sent = _told;
    }

    /// <summary>For whoever has a mind of their own for her: she goes on as she was told.</summary>
    internal void Moves()
    {
        (_velocity, _attitude) = _sent;
        _at += _velocity * _moves;
        _sent = _told;
        if (Rests && Holds is { } holds && Mind.Way is { } way) _at.Y = way.Feet.Y + holds(way.Feet) + Vector3.Transform(DragonNumbers.Turns, _attitude).Y;
    }

    /// <summary>While she lies there the game has her so much higher than the ground right under her, for her body rests on what is highest round it. Null: on that ground, as nowhere in the game.</summary>
    internal Func<Vector3, float>? Holds { get; set; }

    /// <summary>Somebody hits her for so much of her full health.</summary>
    /// <param name="at">Where on her, metres from the bait.</param>
    internal double Hit(EntityId by, double share, Vector3? at = null)
    {
        if (_takes is not { } takes) return 0;
        var reaches = takes(by, share, at is { } there ? HuntTrap.At(Bait, there) : null);
        Health -= reaches;
        return reaches;
    }

    /// <summary>A place in her own axes when she stands at the bait, from the bait.</summary>
    internal Vector3 At(float right, float ahead) => Vector3.Transform(new Vector3(right, 0, ahead), HuntWay.Level(HuntWay.YawOf(Ahead)));
    /// <summary>The same, from her feet as she stands now.</summary>
    internal Vector3 Beside(float right, float ahead) => Mind.Way!.Feet + Vector3.Transform(new Vector3(right, 0, ahead), HuntWay.Level(Mind.Way.Yaw));
    internal bool IsRight(EntityId who) => Vector3.Dot(Hunters[who].At - Mind.Way!.Feet, Vector3.Transform(Vector3.UnitX, HuntWay.Level(Mind.Way.Yaw))) >= 0;
    internal void Put(EntityId who, Vector3 at) => Hunters[who] = Hunters.TryGetValue(who, out var known) ? known with { At = at } : new(who, "", at);

    internal Vector3 Feet => _at - Vector3.Transform(DragonNumbers.Turns, _attitude);

    // ---- the steed
    public EntityId Body => new(3);
    public DragonBody? Now => new(new(Bait.X + Feet.X, Bait.Y + Feet.Y, Bait.Z + Feet.Z), _attitude, Feet.Y - _ground, Health, !Asleep);
    /// <summary>The game has put her body to sleep, for no player is near.</summary>
    internal bool Asleep { get; set; }
    /// <summary>How often she was told to wait.</summary>
    internal int Waited { get; private set; }
    public void Waits() => Waited++;
    public bool Over => Dead || GivenBack > 0;
    public ControlLeaseId? Rider { get; set; }
    public double Health { get; set; }
    public bool Lingers { get; internal set; }
    public Vector3 Velocity => _velocity;
    public Func<EntityId, double, WorldPosition?, double>? Takes { set => _takes = value; }

    /// <summary>Her last order: she lies there, and is held as she lies.</summary>
    internal bool Rests { get; private set; }

    public bool Fly(in DragonOrder order)
    {
        Assert.InRange(order.Attitude.Length(), 0.999f, 1.001f);
        if (Mind.Way is { Part: HuntPart.Falls or HuntPart.Flares })
        {
            Jolts = Math.Max(Jolts, (order.Velocity - _told.Velocity).Length() / _step);
            Turns = Math.Max(Turns, 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(_told.Attitude, order.Attitude)), 0, 1)) * 180 / Math.PI / _step);
        }
        (_told, Rests) = ((order.Velocity, order.Attitude), order.Rests);
        return true;
    }

    /// <summary>Whoever wants to see each step of hers.</summary>
    internal Action<DragonStep>? Watches { get; set; }

    public void Show(in DragonStep step)
    {
        Watches?.Invoke(step);
        Moments.AddRange(step.Moments);
        if (step.Began) Played.Add((Clock, step.Clip));
    }

    public void GiveBack() => GivenBack++;
    public bool Dies(IReadOnlyCollection<EntityId> by) => Dead = Beatable;
    /// <summary>Every time somebody has asked for her death, and how it was to look.</summary>
    internal List<DragonDeath> Deaths { get; } = [];
    public bool Dies(IReadOnlyCollection<EntityId> by, DragonDeath how)
    {
        Deaths.Add(how);
        return Dies(by);
    }

    // ---- the game
    public DragonRules Rules => new() { CanBeBeaten = Beatable };
    public IReadOnlyList<DragonVisitor> Players() => [.. Hunters.Values];
    public bool Sneaks(EntityId player) => Sneaking.Contains(player);
    internal Func<Vector3, Vector3, bool?>? Clears { get; set; }
    public bool? Clear(Vector3 from, Vector3 to) => Clears is not null ? Clears(from, to) : !Wall;
    /// <summary>Metres from a base there.</summary>
    internal Func<Vector3, float> FromBase { get; set; } = static _ => 200;
    public bool NearBase(Vector3 at, float within) => FromBase(at) < within;
    /// <summary>What the game made of a blow; as it was meant, if a test says nothing else. The mind hears of it two steps later.</summary>
    internal Func<HuntHit, HuntThrow> Becomes { get; set; } = static hit => hit.Throws;
    private readonly Queue<(double At, Action Tells)> _became = [];
    /// <summary>For how many her health was made; 0: she doesn't know.</summary>
    public int MadeFor { get; init; }
    /// <summary>The launch-time throw check passed with the last hit.</summary>
    internal Func<Vector3, HuntThrow, float, (HuntThrow How, Vector3 Way)>? LastFlies { get; private set; }
    public void Lands(in HuntHit hit, Action<HuntThrow> became)
    {
        var how = Becomes(hit);
        _became.Enqueue((Clock + 1.5 * _step, () => became(how)));
        Assert.True(hit.Way == default || Math.Abs(hit.Way.Length() - 1) < 0.001f, $"{hit}");
        Harmed.Add((Clock, hit));
        HarmedBy.Add(hit.Blow);
    }

    public void Lands(in HuntHit hit, Action<HuntThrow> became, Func<Vector3, HuntThrow, float, (HuntThrow How, Vector3 Way)> flies)
    {
        LastFlies = flies;
        Lands(hit, became);
    }

    public void Sounds(DragonCue cue)
    {
        Growls += cue == DragonKinds.Growl ? 1 : 0;
        Heard.Add((Clock, cue));
    }
    internal List<(double At, DragonCue Cue)> Heard { get; } = [];
    public void Net(HuntNet net) => Nets.Add(net);
    public void Cloud(FireCloud fire) => Clouds.Add((Clock, fire));
    public void CloudEnds() => CloudsEnded++;
    internal List<(double At, FireCloud Fire)> Clouds { get; } = [];
    internal int CloudsEnded { get; private set; }

    /// <summary>Whatever has a sign before it is told in order, and nothing of it is left open or told twice.</summary>
    public void Does(in HuntSign sign)
    {
        var what = sign.What;
        // Her wings push again and again in the storm: that is nothing that is left open.
        DragonPhase? last = Signs.Where(s => s.Sign.What == what && !(what == DragonDoes.Gust && _pushed.Contains(s.At))).Select(s => (DragonPhase?)s.Sign.Phase).LastOrDefault();
        if (what is DragonDoes.TakesOff or DragonDoes.NetFalls or DragonDoes.NetOnHer or DragonDoes.NetTears or DragonDoes.NetBursts or DragonDoes.Staggers or DragonDoes.GroundBurns or DragonDoes.Crashes or DragonDoes.Enrages or DragonDoes.Cools or DragonDoes.Douses) Assert.Equal(DragonPhase.Now, sign.Phase);
        // The blow of her dive and of her hands as she climbs out is over with itself; that she falls on somebody may be taken back.
        else if (what == DragonDoes.Gust && Mind.InTheAir == HuntUp.Hangs)
        {
            Assert.Equal(DragonPhase.Now, sign.Phase);
            _pushed.Add(Clock);
        }
        else if (what == DragonDoes.RedSky) Assert.True(sign.Phase == DragonPhase.Sign || sign.Phase == DragonPhase.Over && last == DragonPhase.Sign, $"{sign}");
        // It is said again and again while she charges herself up, and then she springs, or it is taken back.
        else if (what == DragonDoes.Charges) Assert.True(sign.Phase == DragonPhase.Sign || last == DragonPhase.Sign, $"{sign}");
        // Several are on their way at once, each at a place of its own.
        else if (what == DragonDoes.Meteor)
        {
            var at = sign.At;
            var of = Signs.Where(s => s.Sign.What == what && s.Sign.At == at).Select(s => (DragonPhase?)s.Sign.Phase).LastOrDefault();
            Assert.True(sign.Phase == DragonPhase.Sign ? of != DragonPhase.Sign : of == DragonPhase.Sign, $"{of}, then {sign}");
        }
        // Her hard landing out of the air is her leap without the crouching before it.
        else if (what == DragonDoes.Leap && sign.Phase == DragonPhase.Now && last != DragonPhase.Sign) Assert.True(last is null or DragonPhase.Over && Mind.InTheAir != HuntUp.None, $"{what}: {sign.Phase} after {last}");
        // She climbs for her dive, is at the top, and either may be taken back.
        else if (what == DragonDoes.Tops) Assert.True(sign.Phase switch { DragonPhase.Sign => last is null or DragonPhase.Over or DragonPhase.Now, DragonPhase.Now => last == DragonPhase.Sign, _ => last is DragonPhase.Sign or DragonPhase.Now }, $"{what}: {sign.Phase} after {last}");
        else if (what is DragonDoes.Bomb or DragonDoes.Climbs) Assert.True(last == DragonPhase.Sign ? sign.Phase == DragonPhase.Now || what == DragonDoes.Bomb && sign.Phase == DragonPhase.Over : sign.Phase == DragonPhase.Sign, $"{sign.Phase} after {last}: {sign}");
        // Each of two throwers does its own, several links fly at once, and the chains pull at her and she heaves at them again and again.
        else if (what is DragonDoes.Harpoon or DragonDoes.Links) { }
        else if (what is DragonDoes.Chained or DragonDoes.Bound or DragonDoes.BreaksFree or DragonDoes.Settles) Assert.Equal(DragonPhase.Now, sign.Phase);
        // Several gobs and rocks may be on their way at once, several pieces of a trench glow, the ground cracks all along a strip, and both wings sweep.
        else if (what is not (DragonDoes.Spit or DragonDoes.Rock or DragonDoes.Erupts or DragonDoes.Cracks) && Mind.Blow != HuntBlow.SwipeBoth) Assert.True(sign.Phase switch { DragonPhase.Sign => last is null or DragonPhase.Over, DragonPhase.Now => last == DragonPhase.Sign, _ => last is DragonPhase.Sign or DragonPhase.Now }, $"{what}: {sign.Phase} after {last}");
        Assert.True(sign.Way == default || what is DragonDoes.Spit or DragonDoes.Rock or DragonDoes.Meteor or DragonDoes.Links || Math.Abs(sign.Way.Length() - 1) < 0.001f, $"{sign}");
        Signs.Add((Clock, sign));
    }

    private readonly HashSet<double> _pushed = [];
    internal List<(double At, HuntSign Sign)> Signs { get; } = [];
    internal IEnumerable<DragonPhase> Said(DragonDoes what) => Signs.Where(s => s.Sign.What == what).Select(s => s.Sign.Phase);
    public void BaitIsEaten() => Eaten = true;
    public void Tell(HuntNews news, EntityId who) => News.Add((news, who));
    public void Say(string line) => Log.Add((Clock, line));
    internal List<(double At, string Line)> Log { get; } = [];
}

public sealed class HuntTests
{
    // -------------------------------------------------------------------------------------------------- she comes down

    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 30.0)]
    [InlineData(1 / 20.0)]
    [InlineData(1 / 15.0)]
    public void SheFallsOverTheNetOntoTheBaitFromWhereverSheCircles(double step)
    {
        List<string> bad = [];
        for (var i = 0; i < 24; i++)
        {
            var hunt = new FakeHunt(yaw: i * 15, step: step, ground: i % 3 - 1, from: i * 0.7f);
            hunt.Put(FakeHunt.Ada, hunt.At(30, 5));
            hunt.Until(HuntStage.Eats, 60);
            var falls = hunt.Flown.Where(f => f.Part is HuntPart.Falls or HuntPart.Flares).ToList();
            var (stands, touch) = (hunt.Mind.Way!.Feet, falls[^1]);
            // The net is between the posts, and she is over it when she passes them.
            var over = falls.Where(f => Math.Abs(Vector3.Dot(f.Feet, hunt.Ahead) + HuntNumbers.PostsBehind) < 1.5f).Select(f => f.Feet.Y - (i % 3 - 1)).DefaultIfEmpty(99).Min();
            var told = $"yaw {i * 15}: strikes at {hunt.Stages.First(s => s.Stage == HuntStage.Strikes).At:0.0} s with {hunt.Mind.Way.Pulls:0} m/s², fastest {falls.Max(f => f.Velocity.Length()):0} m/s, {over:0.0} m over the net, "
                + $"lands {(touch.Feet - stands).Length():0.00} m off with {touch.Velocity.Length():0.0} m/s, lowest {falls.Min(f => f.Feet.Y - (i % 3 - 1)):0.0} m, {hunt.Jolts:0} m/s², {hunt.Turns:0}°/s";
            if (over < HuntNumbers.PostsHigh || (touch.Feet - stands).Length() > 1 || touch.Velocity.Length() > 5 || falls.Min(f => f.Feet.Y - (i % 3 - 1)) < -0.6f || hunt.Jolts > 90 || hunt.Turns > 200
                || falls.Max(f => f.Velocity.Length()) > HuntNumbers.StrikeFastest + 4 || hunt.Stages.First(s => s.Stage == HuntStage.Strikes).At > 35) bad.Add(told);
            hunt.For(1);
            Assert.True((hunt.Feet - stands).Length() < 0.05f && Vector3.Transform(Vector3.UnitY, hunt.Flown[^1].Attitude).Y > 0.999f, told);
            Assert.InRange(Vector3.Dot(Vector3.Transform(Vector3.UnitZ, hunt.Flown[^1].Attitude), hunt.Ahead), 0.999f, 1.001f);
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad));
    }

    [Fact]
    public void WhoeverIsStillOrSneaksIsNotHeardAndSheEatsAllOfIt()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(20, 5));
        hunt.Sneaking.Add(FakeHunt.Bo);
        hunt.Put(FakeHunt.Bo, hunt.At(-30, 5));
        hunt.Until(HuntStage.Eats);
        Assert.True(hunt.CanBeHit);
        // Bo creeps all the way to her.
        while (hunt.Mind.Stage == HuntStage.Eats)
        {
            var at = hunt.Hunters[FakeHunt.Bo].At;
            if (at.Length() > 6) hunt.Put(FakeHunt.Bo, at - Vector3.Normalize(at) * 2 / 30);
            hunt.Step();
        }
        Assert.Equal((0, 0, true), (hunt.Mind.Caught, hunt.Growls, hunt.Eaten));
        hunt.Until(h => h.Mind.Over);
        Assert.Equal((HuntEnd.Ate, 1), (hunt.Mind.End, hunt.GivenBack));
        Assert.Empty(hunt.Harmed);
        Assert.False(hunt.CanBeHit);
        Assert.DoesNotContain(HuntNet.Falls, hunt.Nets);
    }

    [Fact]
    public void WhoeverRunsIsHeardGrowledAtBurntAndTheSecondTimeSheLeaves()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(-14, 2));
        hunt.Until(HuntStage.Eats).For(2);
        double growled = 0;
        void Runs()
        {
            for (var way = 1; hunt.Mind.Stage == HuntStage.Eats; )
            {
                var at = hunt.Hunters[FakeHunt.Ada].At;
                if (Math.Abs(at.Z) > 11) way = -Math.Sign(at.Z);
                hunt.Put(FakeHunt.Ada, at + Vector3.UnitZ * way * 6 / 30);
                hunt.Step();
                if (growled == 0 && hunt.Growls > 0) growled = hunt.Clock;
            }
        }
        Runs();
        // First the growl, and time to stand still.
        Assert.Equal((HuntStage.Snaps, 1), (hunt.Mind.Stage, hunt.Growls));
        Assert.InRange(hunt.Clock - growled, 0.8, 4);
        Assert.Contains((HuntNews.HeardYou, FakeHunt.Ada), hunt.News);
        hunt.Until(HuntStage.Eats, 10);
        var burnt = Assert.Single(hunt.Harmed);
        Assert.Equal((FakeHunt.Ada, HuntStroke.Of(HuntBlow.Fire).Takes), (burnt.Harm.Who, burnt.Harm.Share));
        Assert.Equal((0.0, 1), (hunt.Mind.Heard, hunt.Mind.Caught));
        Assert.Equal(1, hunt.Moments.Count(m => m == DragonMoment.Breathes));
        Assert.Equal(1, hunt.Moments.Count(m => m == DragonMoment.StopsBreathing));
        Runs();
        Assert.Equal(HuntStage.Leaves, hunt.Mind.Stage);
        hunt.Until(h => h.Mind.Over);
        Assert.Equal((HuntEnd.Heard, 1), (hunt.Mind.End, hunt.GivenBack));
    }

    [Fact]
    public void BehindAWallNobodyIsBurnt()
    {
        var hunt = new FakeHunt { Wall = true };
        hunt.Put(FakeHunt.Ada, hunt.At(15, 8));
        hunt.Until(HuntStage.Eats);
        // An arrow tells her where they are.
        Assert.Equal(0.02, hunt.Hit(FakeHunt.Ada, 0.02));
        hunt.Step();
        Assert.Equal(HuntStage.Snaps, hunt.Mind.Stage);
        hunt.Until(HuntStage.Eats);
        Assert.Empty(hunt.Harmed);
    }

    // ------------------------------------------------------------------------------------------------------------ the net

    [Fact]
    public void TheKnotLetsTheNetFallAndItHoldsHerForAWhileAndInTheEndSheHasHadEnough()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).For(3);
        hunt.Mind.KnotHit(FakeHunt.Ada);
        Assert.Equal((HuntStage.Netted, HuntNet.Falls), (hunt.Mind.Stage, hunt.Nets[^1]));
        hunt.Mind.KnotHit(FakeHunt.Ada);
        Assert.Single(hunt.Nets);
        hunt.For(HuntClips.NetStrikes - 0.1);
        Assert.Equal(HuntNet.Falls, hunt.Nets[^1]);
        hunt.Until(HuntStage.Fights, 9);
        Assert.Equal(HuntNet.OnHer, hunt.Nets[^1]);
        var began = hunt.Clock;
        // A blow that has begun comes to its end first.
        hunt.Until(HuntStage.Tears);
        Assert.InRange(hunt.Clock - began, 11, HuntNumbers.NetHolds + 3);
        // Its left side has gone first.
        Assert.Equal([HuntNet.Falls, HuntNet.OnHer, HuntNet.Half, HuntNet.Tears], hunt.Nets);
        Assert.Equal(0.0, hunt.Mind.Hold);
        Assert.Equal([0.4f, 0.7f], hunt.Signs.Where(s => s.Sign.What == DragonDoes.NetTears).Select(s => s.Sign.Hard));
        hunt.For(HuntClips.RopesBurst - 0.1);
        Assert.DoesNotContain(HuntNet.Burst, hunt.Nets);
        hunt.For(0.2);
        Assert.Equal((HuntNet.Burst, HuntClips.Tears), (hunt.Nets[^1], hunt.Played[^1].Clip));
        Assert.Equal(1f, Assert.Single(hunt.Signs, s => s.Sign.What == DragonDoes.NetBursts).Sign.Hard);
        Assert.Contains((HuntNews.TornLoose, EntityId.None), hunt.News);
        hunt.Until(HuntStage.Loose, 3);
        var loose = hunt.Clock;
        hunt.Until(HuntStage.Leaves, 300);
        Assert.InRange(hunt.Clock - loose, HuntNumbers.LooseFor - 1, HuntNumbers.LooseFor + 10);
        Assert.Single(hunt.Nets, n => n == HuntNet.Burst);
        Assert.Contains((HuntNews.Flew, EntityId.None), hunt.News);
        hunt.Until(h => h.Mind.Over);
        Assert.Equal((HuntEnd.TorLoose, 1), (hunt.Mind.End, hunt.GivenBack));
        // Up and away, and well over the ground when nobody holds her any more.
        Assert.True(hunt.Feet.Y > 20 && hunt.Flown[^1].Velocity.Y > 3 && hunt.Flown[^1].Velocity.Length() > 15, $"{hunt.Feet} {hunt.Flown[^1].Velocity}");
    }

    [Fact]
    public void ANetThatFallsWithoutHerSendsHerAway()
    {
        var early = new FakeHunt();
        early.Put(FakeHunt.Ada, early.At(30, 0));
        early.For(3).Mind.KnotHit(FakeHunt.Ada);
        early.Until(h => h.Mind.Over, 5);
        Assert.Equal((HuntEnd.Missed, 1, HuntNet.OnTheGround), (early.Mind.End, early.GivenBack, early.Nets[^1]));
        Assert.Single(early.News, n => n.News == HuntNews.FellEarly);
        // Already falling: she comes all the same and eats, but nothing holds her.
        var late = new FakeHunt();
        late.Put(FakeHunt.Ada, late.At(30, 0));
        late.Until(HuntStage.Strikes).Mind.KnotHit(FakeHunt.Ada);
        late.Until(HuntStage.Eats).For(1).Mind.KnotHit(FakeHunt.Ada);
        Assert.Equal(HuntStage.Eats, late.Mind.Stage);
        Assert.Equal(HuntNet.OnTheGround, Assert.Single(late.Nets));
        // Whoever waits for her to eat has to know that there is no net any more.
        Assert.Single(late.News, n => n.News == HuntNews.FellEarly);
    }

    [Fact]
    public void SheIsAsStrongAsForAllWhoEverFoughtHerThere()
    {
        // Two of them from the beginning: her health was made for two.
        var two = new FakeHunt();
        two.Put(FakeHunt.Ada, two.At(34, 5));
        two.Put(FakeHunt.Bo, two.At(34, -5));
        two.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        two.Until(HuntStage.Fights).For(1);
        Assert.Equal(0.1, two.Hit(FakeHunt.Ada, 0.1), 6);
        // One lured her, and the second comes when she lies in the net.
        var later = Fighting(hunters: (FakeHunt.Ada, 0, 40)).For(1);
        Assert.Equal(0.1, later.Hit(FakeHunt.Ada, 0.1), 6);
        later.Put(FakeHunt.Bo, later.Beside(0, 42));
        later.For(0.2);
        Assert.Equal(0.1 * HuntNumbers.For(1) / HuntNumbers.For(2), later.Hit(FakeHunt.Bo, 0.1), 6);
        // She doesn't get weaker with somebody beaten or gone.
        later.Hunters.Remove(FakeHunt.Bo);
        later.For(0.2);
        Assert.Equal(0.1 * HuntNumbers.For(1) / HuntNumbers.For(2), later.Hit(FakeHunt.Ada, 0.1), 6);
    }

    // ---------------------------------------------------------------------------------------------------------- the fight

    internal static FakeHunt Fighting(ulong seed = 1, bool beatable = true, params (EntityId Who, float Right, float Ahead)[] hunters)
    {
        var hunt = new FakeHunt(seed: seed) { Beatable = beatable };
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Fights);
        hunt.Hunters.Clear();
        foreach (var (who, right, ahead) in hunters) hunt.Put(who, hunt.Beside(right, ahead));
        return hunt;
    }

    [Theory]
    [InlineData(0, 9, "Bite")]
    [InlineData(-5.5f, 6, "BiteLeft")]
    [InlineData(5.5f, 5, "BiteRight ClawRight")]
    [InlineData(4, 24, "Fire")]
    [InlineData(-4, 24, "FireBack")]
    [InlineData(9, 13, "Fire")]
    [InlineData(0, 2, "Drops")]
    [InlineData(1, 0, "Drops KickRight")]
    [InlineData(1, -8, "TailSlap")]
    [InlineData(-1, -10, "TailSlap")]
    [InlineData(0, 4.6, "Snaps")]
    [InlineData(-1.5, 5.8, "Snaps")]
    [InlineData(1.8, 4.5, "Snaps ClawRight")]
    public void HerBlowGoesToWhereTheyStandAndHitsWhoeverStays(float right, float ahead, string blows)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            // Places at her body as she was made.
            var hunt = Fighting(seed, true, (FakeHunt.Ada, right * DragonNumbers.MadeAt, ahead * DragonNumbers.MadeAt));
            hunt.Until(h => h.Mind.Blow != HuntBlow.None, 6);
            var blow = hunt.Mind.Blow;
            Assert.Contains(blow.ToString(), blows.Split(' '));
            var began = hunt.Clock;
            hunt.Until(h => h.Mind.Blow == HuntBlow.None, 6).Step();
            var stroke = HuntStroke.Of(blow);
            // What there is to see and feel of it, when it comes and where it does its harm.
            var said = hunt.Signs.Where(s => s.Sign.What == HuntStroke.Seen(blow).What && s.At >= began - 0.001).ToList();
            Assert.Equal([DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], said.Select(s => s.Sign.Phase));
            Assert.Equal(stroke.Sign, said[0].Sign.Seconds, 0.001);
            Assert.Equal(stroke.Falls, said[1].Sign.Seconds, 0.001);
            Assert.InRange(said[1].At - began, stroke.Sign - 0.05, stroke.Sign + 0.05);
            Assert.InRange(said[2].At - began, stroke.Sign + stroke.Falls - 0.05, stroke.Sign + stroke.Falls + 0.05);
            if (!HuntStroke.IsFire(blow)) Assert.True(HuntStroke.Reaches(blow, Vector3.Transform(said[1].Sign.At - hunt.Mind.Way!.Feet, Quaternion.Conjugate(HuntWay.Level(hunt.Mind.Way.Yaw)))), $"{blow}: {said[1]}");
            Assert.True(hunt.Harmed.Count == 1, $"seed {seed}: {blow} from {HuntStroke.Turn(blow, new(right * DragonNumbers.MadeAt, 0, ahead * DragonNumbers.MadeAt))}, {string.Join(' ', hunt.Harmed)}");
            var (at, harm) = hunt.Harmed[0];
            Assert.Equal((FakeHunt.Ada, stroke.Takes), (harm.Who, harm.Share));
            Assert.InRange(at - began, stroke.Sign - 0.05, stroke.Sign + stroke.Falls + 0.05);
            // One sees it from its first moment on, and nothing of the next before she can do something else; if nothing comes, until its end.
            hunt.For(1.5);
            var shown = hunt.Played.FindIndex(p => p.At >= began - 0.001);
            Assert.Equal(HuntClips.Held(HuntClips.Of(blow)), hunt.Played[shown].Clip);
            Assert.StartsWith("net_", hunt.Played[shown].Clip.Shown, StringComparison.Ordinal);
            Assert.InRange(hunt.Played[shown].At - began, -0.001, 0.05);
            Assert.InRange(hunt.Played[shown + 1].At - began, stroke.Lasts - 0.05, HuntClips.Of(blow).Seconds + 0.05);
        }
    }

    [Fact]
    public void WhoeverGetsAwayDuringTheSignIsNotHitAndAShieldHelps()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            // Away from before her, out of the reach of her jaws, just before they shut.
            const float by = DragonNumbers.MadeAt;
            var hunt = Fighting(seed, true, (FakeHunt.Ada, 0, 9 * by));
            hunt.Until(h => h.Mind.Blow == HuntBlow.Bite, 12).For(0.4);
            hunt.Put(FakeHunt.Ada, hunt.Beside(12 * by, 24 * by));
            hunt.Until(h => h.Mind.Blow == HuntBlow.None, 6);
            Assert.Empty(hunt.Harmed);

            var before = Fighting(seed, true, (FakeHunt.Ada, 0, 9 * by));
            before.Hunters[FakeHunt.Ada] = before.Hunters[FakeHunt.Ada] with { Shield = true };
            before.Until(h => h.Harmed.Count > 0, 8);
            // What the shield holds off the game says (HuntHarm.PastShield): the blow lets it.
            Assert.True(before.Harmed[0].Harm is { Blocks: true, Share: > 0.1 }, $"{before.Harmed[0]}");

            var rolls = Fighting(seed, true, (FakeHunt.Ada, 0, 9 * by));
            rolls.Hunters[FakeHunt.Ada] = rolls.Hunters[FakeHunt.Ada] with { Rolls = true };
            rolls.For(5);
            Assert.Empty(rolls.Harmed);
        }
    }

    /// <summary>The net is staked to the ground on both sides of her: she doesn't turn, doesn't lash, and all she does has clips in which nothing of her rises through it. Whoever is right behind her has to come round to be hit, but not for long.</summary>
    [Fact]
    public void UnderTheNetSheDoesNotTurnAndWhoeverHurtHerComesFirst()
    {
        const float by = DragonNumbers.MadeAt;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            foreach (var (who, blow) in ((EntityId, HuntBlow)[])[(FakeHunt.Ada, HuntBlow.Bite), (FakeHunt.Bo, HuntBlow.TailSlap)])
            {
                var first = Fighting(seed, true, (FakeHunt.Ada, 0, 9 * by), (FakeHunt.Bo, 0, -8 * by));
                // Less than what makes her stagger.
                first.Hit(who, 0.003);
                first.Until(h => h.Mind.Blow != HuntBlow.None, 4);
                Assert.Equal(blow, first.Mind.Blow);
            }
            var hunt = Fighting(seed, true, (FakeHunt.Ada, 32, -8), (FakeHunt.Bo, 1, -6), (FakeHunt.Cy, 5 * by, 5 * by));
            var (yaw, played) = (hunt.Mind.Way!.Yaw, hunt.Played.Count);
            HashSet<HuntBlow> did = [];
            while (hunt.Mind.Stage == HuntStage.Fights)
            {
                Assert.Equal(yaw, hunt.Mind.Way.Yaw);
                did.Add(hunt.Mind.Blow);
                hunt.Step();
            }
            Assert.DoesNotContain(did, HuntStroke.IsLash);
            Assert.True(did.Count > 1, string.Join(' ', did));
            Assert.All(hunt.Played.Skip(played).Where(p => p.Clip != HuntClips.Tears), p => Assert.Matches("^(net_|rope_gives_)", p.Clip.Shown));
            // First on her left, then on her right, and each of them out of standing.
            var ropes = hunt.Played.Select((p, i) => (p.Clip, Before: i == 0 ? null : hunt.Played[i - 1].Clip)).Where(p => p.Clip == HuntClips.RopeGives.Left || p.Clip == HuntClips.RopeGives.Right).ToList();
            Assert.Equal([HuntClips.RopeGives.Left, HuntClips.RopeGives.Right], ropes.Select(r => r.Clip));
            Assert.All(ropes, r => Assert.Equal("net_stand", r.Before!.Shown));
            Assert.Equal(["-1", "1"], hunt.Signs.Where(s => s.Sign.What == DragonDoes.NetTears).Select(s => MathF.Round(Vector3.Transform(s.Sign.Way, Quaternion.Conjugate(HuntWay.Level(yaw))).X).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>As she throws herself against the net whoever leans against that side of her is shoved, once each time and lightly; nobody else is.</summary>
    [Fact]
    public void AsSheHeavesSheShovesWhoeverLeansAgainstHer()
    {
        const float by = DragonNumbers.MadeAt;
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        var began = hunt.Clock;
        hunt.Hunters.Clear();
        hunt.Put(FakeHunt.Ada, hunt.Beside(4.5f * by, 2 * by));
        hunt.Put(FakeHunt.Bo, hunt.Beside(-4.5f * by, 2 * by));
        hunt.Put(FakeHunt.Cy, hunt.Beside(0, -8));
        hunt.Until(HuntStage.Fights, 9);
        var first = began + HuntClips.NetFalls.Seconds;
        Assert.Equal([(FakeHunt.Ada, 0.7), (FakeHunt.Bo, 3.28)], hunt.Harmed.Select(h => (h.Harm.Who, Math.Round(h.At - first, 2))), (a, b) => a.Item1 == b.Item1 && Math.Abs(a.Item2 - b.Item2) < 0.08);
        // The third heave comes a second after the second one: whoever has only just been shoved is left alone.
        Assert.All(hunt.Harmed, h => Assert.True(h.Harm is { Throws: HuntThrow.Shoves or HuntThrow.Nudges, Share: <= HuntNumbers.HeaveTakes }, $"{h}"));
    }

    // ------------------------------------------------------------------------------------------------------- and the end

    [Fact]
    public void WithAQuarterOfHerHealthLeftSheIsDazedAndMayBeKilledOrClimbed()
    {
        FakeHunt Dazed(bool beatable = true)
        {
            var hunt = Fighting(1, beatable, (FakeHunt.Ada, 9, 1), (FakeHunt.Bo, 34, 4));
            // Each counts in full. (No single one jumps over a step of her health, so none of these does.)
            foreach (var share in (double[])[0.1, 0.1, 0.023, 0.1, 0.1, 0.029, 0.1, 0.1, 0.048]) Assert.Equal(share, hunt.Hit(FakeHunt.Bo, share), 9);
            // The last one takes only what is there above it.
            Assert.Equal(0.05, hunt.Hit(FakeHunt.Ada, 0.4), 9);
            Assert.Equal((HuntStage.Dazed, HuntNumbers.DazedFor), (hunt.Mind.Stage, hunt.Mind.DazedLeft));
            Assert.Equal((0.7, 0.05), (Math.Round(hunt.Mind.Hurt[FakeHunt.Bo], 6), Math.Round(hunt.Mind.Hurt[FakeHunt.Ada], 6)));
            // She goes down with it at once, in the middle of a blow too.
            hunt.Step();
            Assert.Equal(HuntClips.DazedIn, hunt.Played[^1].Clip);
            Assert.Equal([DragonPhase.Sign], hunt.Said(DragonDoes.Dazed));
            return hunt;
        }
        // No weapon kills her any more: not the shot that was on its way when she gave in, and none later.
        var kills = Dazed();
        Assert.Equal((0.0, false), (kills.Hit(FakeHunt.Ada, 0.2), kills.Dead));
        Assert.False(kills.Mind.Slay(FakeHunt.Ada));
        kills.For(HuntClips.DazedIn.Seconds + 0.1);
        Assert.Equal((0.0, false), (kills.Hit(FakeHunt.Ada, 0.9), kills.Dead));
        Assert.Equal(HuntNumbers.MayActFor, kills.Mind.MayActFor, 0.2);
        // A hunter does, with the prompt at her head; also one who never hit her, and they count then.
        Assert.False(kills.Mind.Slay(new EntityId(99)));
        kills.Put(FakeHunt.Cy, kills.Beside(1, 8));
        kills.Step();
        Assert.True(kills.Mind.Slay(FakeHunt.Cy));
        Assert.Equal((true, HuntEnd.Killed, 0), (kills.Dead, kills.Mind.End, kills.GivenBack));
        Assert.Equal([DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], kills.Said(DragonDoes.Dazed));
        Assert.Contains(FakeHunt.Cy, kills.Mind.Hurt.Keys);
        Assert.Equal((false, 0.0), (kills.Mind.Slay(FakeHunt.Ada), kills.Mind.MayActFor));
        // Not once she stirs.
        var stirs = Dazed();
        stirs.For(HuntNumbers.DazedFor - HuntClips.DazedOut.Seconds + 0.1);
        Assert.Equal((HuntClips.DazedOut, false, false), (stirs.Played[^1].Clip, stirs.Mind.Slay(FakeHunt.Ada), stirs.Dead));

        var climbs = Dazed();
        climbs.Put(FakeHunt.Bo, climbs.Beside(3, 5));
        // Not before her head is down.
        climbs.For(HuntClips.DazedIn.Seconds - 0.1);
        Assert.False(climbs.Mind.MayBeClimbed);
        climbs.For(0.2);
        Assert.False(climbs.Mind.Climb(new EntityId(99)));
        Assert.True(climbs.Mind.IsBeside(FakeHunt.Bo));
        Assert.True(climbs.Mind.Climb(FakeHunt.Bo));
        Assert.False(climbs.CanBeHit);
        // Beaten under the net: it came off her as she sank, and nothing of it is there to burst when somebody climbs on.
        Assert.Equal(HuntNet.Slips, climbs.Nets[^1]);
        // Still in the hunt's hands: the ride takes her over.
        Assert.Equal((HuntEnd.Climbed, 0, false), (climbs.Mind.End, climbs.GivenBack, climbs.Dead));
        Assert.Equal([DragonPhase.Sign, DragonPhase.Now, DragonPhase.Over], climbs.Said(DragonDoes.Dazed));
        // And it only slips off her: the ground doesn't shake as when she tears loose.
        Assert.Equal(HuntNumbers.SlipsHard, Assert.Single(climbs.Signs, s => s.Sign.What == DragonDoes.NetBursts).Sign.Hard);
        Assert.Equal(DragonDoes.Dazed, climbs.Signs[^1].Sign.What);

        var waits = Dazed();
        Assert.False(waits.Mind.Climb(FakeHunt.Bo));
        waits.Until(h => h.Mind.Over);
        Assert.Equal((HuntEnd.CameTo, 1), (waits.Mind.End, waits.GivenBack));
        Assert.Equal(0.25, waits.Health, 6);
        Assert.Equal(DragonPhase.Over, waits.Said(DragonDoes.Dazed).Last());
        Assert.Single(waits.Said(DragonDoes.TakesOff));

        var never = Dazed(beatable: false);
        never.For(HuntClips.DazedIn.Seconds + 0.1);
        never.Mind.Slay(FakeHunt.Ada);
        Assert.Equal((false, HuntStage.Dazed, 1), (never.Dead, never.Mind.Stage, never.News.Count(n => n.News == HuntNews.CantBeKilled)));
    }

    /// <summary>The net falls on her while she draws breath, and an admin ends it in the middle of a blow: what one saw coming doesn't come, and nothing of it stays.</summary>
    [Fact]
    public void ABlowThatIsBrokenOffIsOverWithoutHavingCome()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(15, 8));
        hunt.Until(HuntStage.Eats);
        hunt.Hit(FakeHunt.Ada, 0.02);
        // Half round to them first.
        hunt.Until(HuntStage.Snaps).Until(h => h.Said(DragonDoes.Breath).Any(), 1.5).For(0.3);
        Assert.Equal([DragonPhase.Sign], hunt.Said(DragonDoes.Breath));
        hunt.Mind.KnotHit(FakeHunt.Ada);
        Assert.Equal([DragonPhase.Sign, DragonPhase.Over], hunt.Said(DragonDoes.Breath));
        Assert.DoesNotContain(DragonMoment.Breathes, hunt.Moments);
        hunt.Until(HuntStage.Fights);
        Assert.Single(hunt.Said(DragonDoes.NetFalls));
        Assert.Single(hunt.Said(DragonDoes.NetOnHer));

        var ends = Fighting(1, true, (FakeHunt.Ada, 0, 9 * DragonNumbers.MadeAt));
        ends.Until(h => h.Mind.Blow == HuntBlow.Bite, 12).For(0.3);
        ends.Mind.Stop();
        Assert.Equal([DragonPhase.Sign, DragonPhase.Over], ends.Said(HuntStroke.Seen(HuntBlow.Bite).What).TakeLast(2));
    }

    /// <summary>A creature that comes by, and the fire of an arrow from before: both take of her health, but neither tells her where the hunters are.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyANewBlowOfAHunterTellsHerSomething(bool burns)
    {
        var by = burns ? FakeHunt.Ada : EntityId.None;
        var eats = new FakeHunt { Lingers = burns };
        eats.Put(FakeHunt.Ada, eats.At(20, 5));
        eats.Until(HuntStage.Eats).For(1);
        Assert.Equal(0.02, eats.Hit(by, 0.02), 6);
        eats.For(1);
        Assert.Equal((HuntStage.Eats, 0.0, 0), (eats.Mind.Stage, eats.Mind.Heard, eats.Mind.Caught));

        var hunt = Fighting(1, true, (FakeHunt.Ada, 34, 4));
        hunt.Lingers = burns;
        Assert.Equal(0.2, hunt.Hit(by, 0.2), 6);
        Assert.Equal(burns, hunt.Mind.Hurt.ContainsKey(FakeHunt.Ada));
        Assert.DoesNotContain(EntityId.None, hunt.Mind.Hurt.Keys);
        // One goes no farther than under the next step of her health.
        for (var i = 0; i < 3; i++) hunt.Hit(by, 0.9);
        Assert.Equal(HuntStage.Dazed, hunt.Mind.Stage);
        hunt.For(HuntClips.DazedIn.Seconds + 1);
        Assert.Equal((0.0, false, HuntStage.Dazed), (hunt.Hit(by, 0.2), hunt.Dead, hunt.Mind.Stage));
    }

    [Fact]
    public void AStepWithoutAnyTimeMakesNobodyLoud()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(6, 2));
        hunt.Until(HuntStage.Eats).For(1);
        hunt.Mind.Tick(0);
        hunt.For(3);
        Assert.Equal((0.0, 0), (hunt.Mind.Heard, hunt.Growls));
    }

    /// <summary>Whoever dies and wakes far away: no player is near her, and the game puts her body to sleep. She waits as long as she does awake, and longer than a moment for her body once they are back.</summary>
    [Fact]
    public void SheWaitsAsleepTooForWhoeverComesBack()
    {
        FakeHunt Asleep()
        {
            var hunt = new FakeHunt();
            hunt.Put(FakeHunt.Ada, hunt.At(30, 5));
            hunt.Until(HuntStage.Eats).For(1).Mind.KnotHit(FakeHunt.Ada);
            hunt.Until(HuntStage.Loose).For(5);
            hunt.Put(FakeHunt.Ada, hunt.At(3000, 5));
            hunt.For(2).Asleep = true;
            return hunt;
        }

        var hunt = Asleep();
        hunt.For(HuntNumbers.AloneFor - 10);
        Assert.Equal(HuntStage.Loose, hunt.Mind.Stage);
        Assert.True(hunt.Waited > 100);
        hunt.Put(FakeHunt.Ada, hunt.At(30, 5));
        hunt.For(10).Asleep = false;
        hunt.For(20);
        Assert.Equal((HuntStage.Loose, 0), (hunt.Mind.Stage, hunt.GivenBack));

        // Nobody comes back.
        var alone = Asleep();
        alone.Until(h => h.Mind.Over, HuntNumbers.AloneFor + 5);
        Assert.Equal((HuntEnd.Alone, 1), (alone.Mind.End, alone.GivenBack));

        // Her body can't be steered though somebody is there: something else is wrong, and it doesn't go on for long.
        var broken = Asleep();
        broken.Asleep = false;
        broken.Put(FakeHunt.Ada, broken.At(30, 5));
        broken.For(5).Asleep = true;
        broken.Until(h => h.Mind.Over, 5);
        Assert.Equal((HuntEnd.Broken, 1), (broken.Mind.End, broken.GivenBack));
    }

    [Fact]
    public void SheLeavesWhenNobodyIsThereAnyMoreAndAnAdminCanEndIt()
    {
        var hunt = new FakeHunt();
        hunt.Put(FakeHunt.Ada, hunt.At(30, 5));
        hunt.Until(HuntStage.Eats).For(1).Mind.KnotHit(FakeHunt.Ada);
        hunt.Put(FakeHunt.Ada, hunt.At(400, 5));
        hunt.Until(h => h.Mind.Over, HuntNumbers.AloneFor + 60);
        Assert.Contains(hunt.Mind.End, new[] { HuntEnd.Alone, HuntEnd.TorLoose });
        Assert.Equal(1, hunt.GivenBack);

        var ends = new FakeHunt();
        ends.Put(FakeHunt.Ada, ends.At(30, 5));
        ends.For(5).Mind.Stop();
        Assert.Equal((HuntEnd.Broken, 1, true), (ends.Mind.End, ends.GivenBack, ends.Mind.Over));
    }

    [Fact]
    public void WhereverSheLooksSheTakesOffAwayFromThePosts()
    {
        for (var yaw = -180; yaw < 180; yaw += 20)
        {
            var way = new HuntWay(Vector3.UnitZ, 0, new(0, 0, 26), Quaternion.Identity);
            var at = new Vector3(0, (float)HuntNumbers.Height, -110);
            for (var pulls = 10f; !way.TryStrike(at, pulls); pulls += 0.5f)
            {
                Assert.True(pulls < 60);
                at += way.Step(1 / 30f, at, null).Velocity / 30;
            }
            while (way.Part != HuntPart.Stands) at += way.Step(1 / 30f, at, null).Velocity / 30;
            way.Wanted = yaw;
            for (var i = 0; i < 300; i++) at += way.Step(1 / 30f, at, null).Velocity / 30;
            Assert.InRange(HuntWay.Off(way.Yaw, yaw), -1, 1);
            way.TakeOff();
            while (way.Part != HuntPart.Away)
            {
                at += way.Step(1 / 30f, at, null).Velocity / 30;
                Assert.True(at.Z > -HuntNumbers.PostsBehind || at.Y > HuntNumbers.PostsHigh + 6, $"{yaw}: {at}");
            }
            Assert.InRange(at.Y, 30, 45);
        }
    }
}
