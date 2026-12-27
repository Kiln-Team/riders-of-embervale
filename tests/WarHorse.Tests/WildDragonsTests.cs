// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using WarHorseLab;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The dragons of a world from their being due to their being gone, over a field that is only numbers.</summary>
public sealed class WildDragonsTests
{
    private const double Dt = 1 / 30.0;
    private static readonly WorldPosition Here = new(5400, 800, -3200);

    private sealed class Player(uint id)
    {
        internal readonly EntityId Entity = new(id);
        internal string Character = "p" + id;
        internal WorldPosition At = Here;
        internal bool InCountry = true;
        internal DragonVisitor Is = new(new(id), "p" + id, default);
    }

    /// <summary>Flat land. A body flies as it is told, a step later.</summary>
    private sealed class Field : IDragonsHost
    {
        internal sealed class Body
        {
            internal required string Name;
            internal WorldPosition Feet;
            internal Quaternion Attitude;
            internal double Health = 1;
            internal bool Dead, Shielded;
            internal int Asked;
            internal ControlLeaseId? Rider;
            internal bool Ridden;
            internal DragonClip? Clip;
        }

        /// <summary>Bodies nobody of ours holds any more.</summary>
        internal readonly Dictionary<EntityId, Body> LetGone = [];

        internal WildDragonsRecord Record = new();
        private DragonBook? _book;
        internal bool Closed;
        internal readonly WildDragons Dragons;
        internal readonly List<Player> All = [new(1)];
        internal readonly List<(EntityId Entity, WorldPosition At)> Foes = [];
        internal readonly Dictionary<EntityId, Body> Bodies = [];
        internal readonly List<string> Log = [];
        internal readonly List<DragonMoment> Moments = [];
        internal readonly List<DragonBurn> Harmed = [];
        /// <summary>Each time one was beaten: who gets experience for it, for how many Vukahs, and whether the record knew it as dead by then.</summary>
        internal readonly List<(EntityId[] By, double Vukahs, bool KnownAsDead)> Beatings = [];
        /// <summary>What lies about, and all that ever did.</summary>
        internal readonly Dictionary<EntityId, (string Item, int Count, WorldPosition At)> Things = [];
        internal readonly List<(string Item, int Count, WorldPosition At)> Dropped = [];
        internal bool Drops = true, LootFails;
        /// <summary>Every body there ever was.</summary>
        internal readonly Dictionary<EntityId, string> Named = [];
        internal readonly List<(string Name, WorldPosition Feet)> Born = [];
        internal TaskCompletionSource<EntityId>? Birth;
        internal bool Makes = true, Awake = true, Moves = true, Obeys = true;
        internal int Fires;
        internal double Clock;
        private uint _next = 900;
        private ulong _seed = 40;
        /// <summary>Over the shroud's creatures.</summary>
        internal bool? OpenSky = true;

        internal Field() => Dragons = new(this);

        public DragonRules Rules { get; internal set; } = new();
        public DragonBook? Book => Closed ? null : _book ??= new(Record, 3);
        public ulong Seed() => _seed++;
        public IReadOnlyList<DragonWatcher> Watchers() => [.. All.Select(p => new DragonWatcher(p.Character, Flat.Of(p.At), p.InCountry))];
        public (EntityId Entity, WorldPosition At)? Find(string character) => All.Find(p => p.Character == character) is { } one ? (one.Entity, one.At) : null;
        public IReadOnlyList<DragonVisitor> Players(WorldPosition from) => [.. All.Select(p => p.Is with { Character = p.Character, At = Off(p.At, from) })];
        public IReadOnlyList<DragonCreature> Creatures(WorldPosition from, WorldPosition middle, double within) =>
            [.. Foes.Where(f => Flat.Of(f.At).To(Flat.Of(middle)) <= within).Select(f => new DragonCreature(f.Entity, Off(f.At, from)) { OpenSky = OpenSky })];
        /// <summary>Metres over the plain.</summary>
        internal Func<Vector3, double> Hills = _ => 0;
        public double? Ground(WorldPosition place) => Here.Y + Hills(Off(place, Here));
        public bool? Clear(WorldPosition from, WorldPosition to) => Math.Min(from.Y, to.Y) >= Here.Y;
        public string Between => "a rock";
        public string NameOf(EntityId entity) => entity.IsNone ? "nobody" : "#" + entity.Value;

        public Task<EntityId> Make(string name, WorldPosition feet, double yawDegrees)
        {
            Born.Add((name, feet));
            if (Birth is { } birth) return birth.Task;
            return Task.FromResult(Makes ? Put(name, feet, yawDegrees) : EntityId.None);
        }

        internal EntityId Put(string name, WorldPosition feet, double yawDegrees)
        {
            EntityId id = new(_next++);
            Named[id] = name;
            Bodies[id] = new() { Name = name, Feet = feet, Attitude = DragonWay.Attitude((float)(yawDegrees * Math.PI / 180), 0, 0) };
            return id;
        }

        public DragonBody? Look(EntityId body) => Bodies.TryGetValue(body, out var it)
            ? new(it.Feet, it.Attitude, (float)(it.Feet.Y - Here.Y), it.Health, Awake) { Dead = it.Dead } : null;

        /// <summary>As the game does it: the level in one step, what comes of it some steps later.</summary>
        public int? Strengthen(EntityId body, int level, double vukahs, double share)
        {
            if (++Bodies[body].Asked < 6) return null;
            Bodies[body].Health = share;
            return (int)(1000 * vukahs);
        }

        internal readonly List<DragonOrder> Flown = [];
        public bool Fly(EntityId body, in DragonOrder order)
        {
            Flown.Add(order);
            if (!Obeys) return false;
            var it = Bodies[body];
            if (!Moves) return true;
            // It turns about the point the orders mean, not about its feet.
            var at = Off(it.Feet, Here) + Vector3.Transform(DragonNumbers.Turns, it.Attitude) + order.Velocity * (float)Dt;
            it.Attitude = order.Attitude;
            var feet = at - Vector3.Transform(DragonNumbers.Turns, order.Attitude);
            it.Feet = new(Here.X + feet.X, Here.Y + feet.Y, Here.Z + feet.Z);
            return true;
        }

        public void Show(EntityId body, in DragonStep step) => Bodies[body].Clip = step.Clip;
        public void Happens(EntityId body, DragonMoment what, WorldPosition mouth, DragonStrip? strip)
        {
            Moments.Add(what);
            if (what == DragonMoment.Burns) Fires++;
            Assert.Equal(what is DragonMoment.Burns, strip is not null && what is DragonMoment.Burns);
        }
        public void BurntOut() => Fires--;
        public void Harm(EntityId body, in DragonBurn burn)
        {
            Harmed.Add(burn);
            var who = burn.Entity;
            if (burn.Kills) Foes.RemoveAll(f => f.Entity == who);
        }
        public void Beaten(EntityId body, IReadOnlyCollection<EntityId> by, double vukahs)
        {
            // As LiveDragons does it: full of health again, and no blow reaches it.
            if (Bodies.TryGetValue(body, out var it)) it.Health = 1;
            Beatings.Add(([.. by], vukahs, !Book!.Alive(Named[body])));
        }
        public void Remove(EntityId body) => Bodies.Remove(body);
        public void LetGo(EntityId body) { if (Bodies.Remove(body, out var it)) LetGone[body] = it; }
        public void Shield(EntityId body, bool on) => Bodies[body].Shielded = on;
        public void Heal(EntityId body, double share) => Bodies[body].Health = share;
        public void Steers(EntityId body, ControlLeaseId? lease) => Bodies[body].Rider = lease;
        public void Sits(EntityId body, bool on) => Bodies[body].Ridden = on;
        public IReadOnlyList<(string Item, int Count)> Loot() => LootFails ? throw new InvalidOperationException("no loot") : [("Scales", 7), ("Bones", 5), ("Sulfur", 6)];
        public Task<EntityId> Drop(string item, int count, WorldPosition at)
        {
            if (!Drops) return Task.FromResult(EntityId.None);
            EntityId id = new(_next++);
            Things[id] = (item, count, at);
            Dropped.Add((item, count, at));
            return Task.FromResult(id);
        }
        public bool There(EntityId thing) => Things.ContainsKey(thing);
        public void TakeBack(EntityId thing) => Things.Remove(thing);
        public void Say(string line) => Log.Add(line);

        internal static Vector3 Off(WorldPosition at, WorldPosition from) => new((float)(at.X - from.X), (float)(at.Y - from.Y), (float)(at.Z - from.Z));

        internal void Run(double seconds, Func<bool>? until = null)
        {
            for (var t = 0.0; t < seconds && until?.Invoke() != true; t += Dt)
            {
                Dragons.Tick(Dt);
                Clock += Dt;
                Assert.InRange(Bodies.Values.Count(b => !b.Dead), 0, 2);
            }
        }

        internal void RunOut(double seconds = 600)
        {
            Run(seconds, () => !Dragons.Flies);
            Assert.False(Dragons.Flies, $"still there after {seconds} s: {Log[^1]}");
        }

        /// <summary>The first line with each of these words, one after the other.</summary>
        internal void Said(params string[] words)
        {
            var at = 0;
            foreach (var word in words)
            {
                var found = Log.FindIndex(at, l => l.Contains(word, StringComparison.Ordinal));
                Assert.True(found >= 0, $"no \"{word}\" after line {at}:\n{string.Join("\n", Log)}");
                at = found + 1;
            }
        }

        /// <summary>The first player goes to where a dead one left its things.</summary>
        internal void GoThere() => All[0].At = new(Record.Leaves[0].X, Here.Y, Record.Leaves[0].Z);

        /// <summary>What happened until now and in so many seconds more.</summary>
        internal IReadOnlyList<DragonMoment> MomentsAfter(double seconds)
        {
            Run(seconds);
            return Moments;
        }

        internal EntityId Body1 => Assert.Single(Bodies).Key;
        internal DragonRecord Dragon(string name) => Record.Dragons[name];

        /// <summary>The server stops and starts again: what was saved is all there is.</summary>
        internal Field Restarted(bool stopped)
        {
            if (stopped) Dragons.Reset();
            var again = new Field { Record = JsonSerializer.Deserialize<WildDragonsRecord>(JsonSerializer.Serialize(Record))!, Rules = Rules };
            return again;
        }
    }

    private static Field Due()
    {
        var field = new Field();
        field.Run(1.1);
        field.Record.Players["p1"].Waited = 10;
        // Both live next door.
        foreach (var dragon in field.Record.Dragons.Values) (dragon.X, dragon.Z) = (Here.X + 250, Here.Z);
        return field;
    }

    private static Field Called(DragonVisit what, double height = 0, Action<Field>? before = null)
    {
        var field = new Field();
        field.Run(1.1);
        if (what == DragonVisit.Shroud) field.Foes.Add((new(70), new(Here.X + 30, Here.Y, Here.Z + 20)));
        before?.Invoke(field);
        var reply = field.Dragons.Call(new(1), new(what, Height: height));
        Assert.True(reply.Ok, reply.Key);
        return field;
    }

    // ------------------------------------------------------------------------------------------------------------- whole visits

    [Fact]
    public void SomebodyWhoIsDueIsVisitedByItselfAndWaitsAnew()
    {
        var field = Due();
        field.Run(30, () => field.Dragons.Flies);
        Assert.True(field.Dragons.Flies);
        field.Run(5);
        Assert.Single(field.Bodies);
        Assert.Equal(0, field.Record.Players["p1"].Waited, 2);
        field.RunOut();
        Assert.Empty(field.Bodies);
        field.Said("by itself", "is steered", "roars", "circles", "leaves:", "is gone");
        Assert.True(field.Record.NextVisit > field.Record.Hours);
        // Whoever has just seen one is not due.
        field.Run(120);
        Assert.Single(field.Born);
    }

    [Fact]
    public void OneCalledForTheShroudBurnsACreatureAndEveryPhaseIsInTheLog()
    {
        var field = Called(DragonVisit.Shroud);
        field.RunOut();
        field.Said("called to hunt the shroud's creatures", "health at level", "is steered", "roars", "circles", "has chosen #70", "roars", "dives at #70", "breathes fire", "flames on the ground from",
            "burns #70", "climbs; nearest to its prey", "leaves:", "is gone");
        Assert.Contains(new DragonBurn(new(70), 1, true), field.Harmed);
        Assert.DoesNotContain(field.Harmed, h => h.Entity == new EntityId(1));
        Assert.Equal((0, 0), (field.Bodies.Count, field.Fires));
    }

    [Theory]
    [InlineData(DragonsHuntPlayers.Yes)]
    [InlineData(DragonsHuntPlayers.WhenAttacked)]
    public void OneCalledForAPlayerHuntsThemEachTime(DragonsHuntPlayers hunt)
    {
        var field = Called(DragonVisit.Player, before: f =>
        {
            f.Rules = new() { Hunt = hunt };
            f.Foes.Add((new(70), new(Here.X + 30, Here.Y, Here.Z)));
        });
        for (var visit = 1; visit <= 2; visit++)
        {
            field.RunOut();
            Assert.Equal(visit, field.Moments.Count(m => m == DragonMoment.Burns));
            Assert.Equal(visit, field.Log.Count(l => l.Contains("flames on the ground")));
            Assert.InRange(field.Harmed.Where(h => h.Entity == new EntityId(1)).Sum(h => h.Share), visit * DragonNumbers.JetTakes, visit * DragonNumbers.TakesMost + 1e-9);
            // The hour of peace after the first one doesn't hold it back: an admin called it.
            if (visit == 1) Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Player)).Ok);
        }
        field.Said("called to hunt them", "has chosen #1", "roars", "dives at #1", "breathes fire", "flames on the ground", "burns #1", "climbs", "leaves: it has had its dives", "is gone");
        // It came for them, not for what stood beside them.
        Assert.DoesNotContain(field.Harmed, h => h.Kills && h.Entity != new EntityId(70));
        Assert.DoesNotContain(field.Log, l => l.Contains("has chosen #70"));
    }

    /// <summary>What the owner was told: her fire hurts nobody below level 10, wherever they stand and whomever it is meant for.</summary>
    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void HerFireNeverHurtsAPlayerBelowLevelTen(int level, bool burns)
    {
        var field = Called(DragonVisit.Player, before: f =>
        {
            for (uint id = 2; id < 12; id++) f.All.Add(new(id) { At = new(Here.X + (id - 6) * 3, Here.Y, Here.Z + (id % 3 - 1) * 3) });
            foreach (var one in f.All.Skip(1)) one.Is = one.Is with { Level = level };
        });
        field.RunOut();
        Assert.Contains(field.Harmed, h => h.Entity == new EntityId(1));
        Assert.Equal(burns, field.Harmed.Exists(h => h.Entity != new EntityId(1)));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(260)]
    [InlineData(320)]
    public void OneCalledToBeLookedAtCirclesAtThatHeightUntilItIsSentAway(double height)
    {
        var field = Called(DragonVisit.Look, height, f =>
        {
            f.All[0].Is = f.All[0].Is with { AtBase = true, Level = 1 };
            f.Foes.Add((new(70), Here));
        });
        List<double> heights = [];
        for (var i = 0; i < 240; i++)
        {
            field.Run(1);
            if (i > 5) heights.Add(field.Bodies[field.Body1].Feet.Y - Here.Y + DragonNumbers.Turns.Y);
        }
        Assert.InRange(heights.Min(), height - 6, height + 6);
        Assert.InRange(heights.Max(), height - 6, height + 6);
        Assert.Empty(field.Harmed);
        // Another height takes the first one away.
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Look, Height: 230)).Ok);
        field.Run(2);
        Assert.InRange(field.Bodies[field.Body1].Feet.Y - Here.Y, 215, 240);
        Assert.True(field.Dragons.SendAway().Ok);
        field.RunOut(60);
        Assert.Empty(field.Bodies);
    }

    // ------------------------------------------------------------------------------------------------------------------ commands

    [Theory]
    [InlineData("setting", "admin/dragon-not-setting")]
    [InlineData("level", "admin/dragon-not-level")]
    [InlineData("spawn", "admin/dragon-not-spawn")]
    [InlineData("base", "admin/dragon-not-base")]
    [InlineData("roof", "admin/dragon-not-roof")]
    [InlineData("flying", "admin/dragon-not-flying")]
    [InlineData("hurt", "admin/dragon-not-hurt")]
    [InlineData("nobody", "horse/not-ready")]
    [InlineData("closed", "admin/dragon-none")]
    public void WhoIsNotHuntedIsToldWhy(string how, string key)
    {
        var field = new Field();
        field.Run(1.1);
        var one = field.All[0];
        switch (how)
        {
            case "setting": field.Rules = new() { Hunt = DragonsHuntPlayers.No }; break;
            case "level": one.Is = one.Is with { Level = 9 }; break;
            case "spawn": one.Is = one.Is with { FromFirstSpawn = 299 }; break;
            case "base": one.Is = one.Is with { AtBase = true }; break;
            case "roof": one.Is = one.Is with { Open = 0 }; break;
            case "flying": one.Is = one.Is with { Flies = true }; break;
            case "hurt": one.Is = one.Is with { Health = 0.5 }; break;
            case "nobody": field.All.Clear(); break;
            case "closed": field.Closed = true; break;
        }
        var reply = field.Dragons.Call(new(1), new(DragonVisit.Player));
        Assert.Equal((false, key), (reply.Ok, reply.Key));
        field.Run(3);
        Assert.Empty(field.Born);
        Assert.Contains(reply.Key, Texts.EnglishLines.Keys);
    }

    [Fact]
    public void WithoutACreatureOfTheShroudNearNobodyIsCalledForOne()
    {
        var field = new Field();
        field.Run(1.1);
        field.Foes.Add((new(70), new(Here.X + 5, Here.Y, Here.Z)));   // too near to the player
        field.Foes.Add((new(71), new(Here.X + 90, Here.Y, Here.Z)));
        field.Foes.Add((new(72), new(Here.X + 30, Here.Y, Here.Z)));
        field.OpenSky = false;
        Assert.Equal("admin/dragon-no-prey", field.Dragons.Call(new(1), new(DragonVisit.Shroud)).Key);
        Assert.Empty(field.Born);
    }

    [Fact]
    public void ThereIsOneAtATimeAndASecondEndTakesItAwayAtOnce()
    {
        var field = Called(DragonVisit.Player);
        field.Run(12);
        Assert.Equal("admin/dragon-there", field.Dragons.Call(new(1), new(DragonVisit.Shroud)).Key);
        Assert.Equal("admin/dragon-there", field.Dragons.Call(new(1), new(DragonVisit.Look, Height: 200)).Key);
        // Whoever only wants to know hears the same, and nothing comes of it.
        Assert.Equal("admin/dragon-there", field.Dragons.CantCall(DragonVisit.Look)?.Key);
        Assert.Equal("admin/dragon-leaves", field.Dragons.SendAway().Key);
        field.Run(3);
        Assert.Equal(DragonMood.Leaves, field.Dragons.Mind!.Mood);
        Assert.Equal("admin/dragon-gone", field.Dragons.SendAway().Key);
        Assert.Empty(field.Bodies);
        Assert.Equal("admin/dragon-not-there", field.Dragons.SendAway().Key);
        field.Said("is sent away by command", "leaves: it was sent away", "taken away by command");
        Assert.Single(field.Born);
    }

    // ------------------------------------------------------------------------------------------------ in somebody else's hands

    /// <summary>A visit until its dragon can be taken over, and it is.</summary>
    private static (Field Field, DragonLoan Loan) Lent(DragonVisit what = DragonVisit.Look, Func<Field, bool>? when = null)
    {
        var field = Called(what, what == DragonVisit.Look ? 250 : 0);
        Assert.Null(field.Dragons.Lend("too early"));
        field.Run(120, () => when?.Invoke(field) ?? field.Dragons.Mind is not null && field.Clock > 8);
        var loan = field.Dragons.Lend("a test");
        Assert.NotNull(loan);
        Assert.Null(field.Dragons.Lend("a second one"));
        return (field, loan);
    }

    /// <summary>One that is lured is as tough as those who are near and on their feet as it is called, and whoever fights it goes by the same count.</summary>
    [Fact]
    public void ALuredOneKnowsForHowManyItWasMade()
    {
        var field = Called(DragonVisit.Look, 250, f =>
        {
            f.All.Add(new(2) { At = new(Here.X + 40, Here.Y, Here.Z) });
            f.All.Add(new(3) { At = new(Here.X + 40, Here.Y, Here.Z + 5) });
            f.All[2].Is = f.All[2].Is with { Up = false };
            f.All.Add(new(4) { At = new(Here.X + 300, Here.Y, Here.Z) });
        });
        field.Run(120, () => field.Dragons.Mind is not null && field.Clock > 8);
        Assert.Equal(2, field.Dragons.Lend("a test")!.MadeFor);
        var other = Called(DragonVisit.Player);
        other.Run(120, () => other.Dragons.Mind is not null && other.Clock > 8);
        if (other.Dragons.Lend("a test") is { } loan) Assert.Equal(0, loan.MadeFor);
    }

    private static DragonOrder Order(float yaw, float pitch, float bank, float speed) =>
        new(Vector3.Transform(Vector3.UnitZ, DragonWay.Attitude(yaw, pitch, 0)) * speed, DragonWay.Attitude(yaw, pitch, bank), bank, pitch);

    [Fact]
    public void InSomebodyElsesHandsItGoesByTheirOrdersAlone()
    {
        var (field, loan) = Lent();
        var body = field.Bodies[field.Body1];
        Assert.Equal((field.Body1, true), (loan.Body, body.Shielded));
        field.Moments.Clear();
        var from = body.Feet;
        for (var t = 0.0; t < 20; t += Dt)
        {
            Assert.True(loan.Fly(Order(1.2f, 0, 0, 30)));
            field.Run(Dt);
            loan.Health = 0.6;
        }
        Assert.InRange(Field.Off(body.Feet, from).Length(), 596, 604);   // it turns about its middle, not about its feet
        Assert.Empty(field.Moments);
        Assert.Equal(0, field.Dragons.Hit(loan.Body, new(1), 0.2));
        Assert.Equal("admin/dragon-ridden", field.Dragons.SendAway().Key);
        Assert.Equal("admin/dragon-ridden", field.Dragons.CantCall(DragonVisit.Look)?.Key);
        Assert.Equal("admin/dragon-ridden", field.Dragons.Call(new(1), new(DragonVisit.Player)).Key);
        Assert.Equal("admin/dragon-ridden", field.Dragons.Call(new(1), new(DragonVisit.Look, Height: 200)).Key);
        var record = field.Dragon(body.Name);
        Assert.Equal(0.6, record.Health, 6);
        Assert.InRange(Flat.Of(body.Feet).To(new(record.X, record.Z)), 0, 40);

        // It sounds as on a visit, and nothing burns.
        loan.Show(new(Order(1.2f, 0, 0, 30), DragonClips.Beat, true, 0, 0, 0, [DragonMoment.Roars, DragonMoment.Beats, DragonMoment.Breathes, DragonMoment.Burns], []));
        Assert.Equal([DragonMoment.Roars, DragonMoment.Beats, DragonMoment.Breathes], field.Moments);
        Assert.Equal(0, field.Fires);
    }

    /// <summary>However it was flown last, it goes on from there: no jump in where it is, how fast, or how it hangs in the air.</summary>
    [Theory]
    [InlineData(0f, 0f, 24f)]
    [InlineData(30f, -60f, 40f)]
    [InlineData(-70f, 20f, 60f)]
    [InlineData(10f, 170f, 35f)]
    [InlineData(0f, 0f, 0f)]
    public void GivenBackItFliesOffWithItsWoundsAndWithoutAJump(float pitch, float bank, float speed)
    {
        var (field, loan) = Lent();
        var body = field.Bodies[field.Body1];
        for (var i = 0; i < 60; i++)
        {
            loan.Fly(Order(0.4f, pitch * i / 60, bank * i / 60, speed));
            field.Run(Dt);
        }
        loan.Health = 0.4;
        var attitude = body.Attitude;
        var feet = body.Feet;
        loan.GiveBack();
        Assert.True(loan.Over);
        Assert.False(loan.Fly(Order(0, 0, 0, 30)));
        Assert.Equal((false, 0.4), (body.Shielded, body.Health));
        // One that was flown up high is out of sight sooner.
        for (var i = 0; i < 60 && field.Dragons.Flies; i++)
        {
            Assert.Equal(DragonMood.Leaves, field.Dragons.Mind!.Mood);
            field.Run(Dt);
            var turned = 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(attitude, body.Attitude)))) * 180 / Math.PI;
            Assert.True(turned < (i == 0 ? 6 : 9), $"step {i}: turned {turned:0.0} degrees");
            Assert.InRange(Field.Off(body.Feet, feet).Length(), 0, (Math.Max(speed, 30) + 60) * Dt);
            (attitude, feet) = (body.Attitude, body.Feet);
        }
        field.RunOut();
        field.Said("somebody else's orders", "is free again: given back", "leaves: it is free again", "is gone");
        Assert.Equal(0.4, field.Dragon(body.Name).Health, 6);
        Assert.Empty(field.Record.Leaves);
        Assert.Equal(0, field.Dragon(body.Name).DeadUntil);
    }

    [Fact]
    public void WhoeverForgetsItLosesIt()
    {
        var (field, loan) = Lent();
        // An order the game refuses is an order, and a rider who sits down or gets off costs a few.
        field.Obeys = false;
        for (var i = 0; i < 300; i++)
        {
            Assert.False(loan.Fly(Order(0, 0, 0, 30)));
            field.Run(Dt);
        }
        Assert.False(loan.Over);
        field.Obeys = true;
        field.Run(DragonLoan.SilentMost - 0.1);
        Assert.False(loan.Over);
        field.Run(0.3);
        Assert.True(loan.Over);
        field.Said("no order came for 5 s");
        field.RunOut();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneThatIsTamedIsGoneFromTheWild(bool keepBody)
    {
        var (field, loan) = Lent();
        var name = loan.Name;
        loan.Gone(keepBody);
        Assert.True(loan.Over);
        Assert.False(field.Dragons.Flies);
        Assert.Empty(field.Bodies);
        Assert.Equal(keepBody ? [loan.Body] : [], field.LetGone.Keys);
        Assert.Equal(field.Record.Hours + field.Rules.BackAfter, field.Dragon(name).DeadUntil, 6);
        Assert.Empty(field.Record.Leaves);
        Assert.Empty(field.Beatings);
        // The next one can come.
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Look, Height: 200)).Ok);
    }

    [Fact]
    public void AServerThatStopsHasItInTheWildAgain()
    {
        var (field, loan) = Lent();
        var name = loan.Name;
        for (var i = 0; i < 60; i++)
        {
            loan.Fly(Order(0, 0, 0, 30));
            field.Run(Dt);
        }
        loan.Health = 0.35;
        var again = field.Restarted(stopped: true);
        Assert.True(loan.Over);
        Assert.Empty(field.Bodies);
        again.Run(1.1);
        Assert.Equal((0.35, 0.0), (Math.Round(again.Dragon(name).Health, 3), again.Dragon(name).DeadUntil));   // it heals a little in the second since
        Assert.Empty(again.Bodies);
    }

    /// <summary>Taken over with fire in its mouth and on the ground: both are out at once.</summary>
    [Fact]
    public void TakenOverInItsDiveItsFireGoesOut()
    {
        var (field, loan) = Lent(DragonVisit.Player, f => f.Fires > 0);
        Assert.Equal(0, field.Fires);
        Assert.Contains(DragonMoment.StopsBreathing, field.Moments);
        field.Harmed.Clear();
        for (var i = 0; i < 90; i++)
        {
            loan.Fly(Order(0, 20, 0, 40));
            field.Run(Dt);
        }
        Assert.Empty(field.Harmed);
        loan.GiveBack();
        field.RunOut();
    }

    [Fact]
    public void ARidersSeatSteersItUntilTheyGetOff()
    {
        var (field, loan) = Lent();
        var body = field.Bodies[loan.Body];
        loan.Rider = new(7);
        Assert.Equal(new ControlLeaseId(7), body.Rider);
        loan.Rider = null;
        Assert.Null(body.Rider);
        loan.Rider = new(8);
        loan.GiveBack();
        Assert.Null(body.Rider);
    }

    // ---------------------------------------------------------------------------------- hit and killed in somebody else's hands

    /// <summary>One that is down on the ground in somebody else's hands.</summary>
    private static (Field Field, DragonLoan Loan) Down()
    {
        var (field, loan) = Lent();
        var body = field.Bodies[field.Body1];
        (body.Feet, body.Attitude) = (body.Feet with { Y = Here.Y }, DragonWay.Attitude(0.8f, 4, 0));
        Lying(field, loan, 1);
        field.Moments.Clear();
        return (field, loan);
    }

    private static void Lying(Field field, DragonLoan loan, double seconds)
    {
        for (var t = 0.0; t < seconds; t += Dt)
        {
            loan.Fly(new(default, DragonWay.Attitude(0.8f, 4, 0), 0, 4));
            field.Run(Dt);
        }
    }

    [Fact]
    public void WhoeverHasItSaysWhatOfAHitReachesIt()
    {
        var (field, loan) = Down();
        var body = field.Bodies[loan.Body];
        List<(EntityId By, double Share, WorldPosition? At)> asked = [];
        loan.Health = 0.8;
        Assert.Equal(1, body.Health);          // nobody fights it yet: its bar is given back with it
        loan.Takes = (by, share, at) =>
        {
            asked.Add((by, share, at));
            return by == new EntityId(1) ? share / 2 : by == new EntityId(2) ? share * 3 : by == new EntityId(3) ? double.NaN : -1;
        };
        Assert.Equal((false, 0.8), (body.Shielded, body.Health));
        Assert.Equal(0.05, field.Dragons.Hit(loan.Body, new(1), 0.1, Here)!.Value, 9);
        Assert.False(loan.Lingers);
        Assert.Equal(0.3, field.Dragons.Hit(loan.Body, new(2), 0.1)!.Value, 9);
        Assert.Equal(0, field.Dragons.Hit(loan.Body, new(3), 0.1));
        Assert.Equal(0, field.Dragons.Hit(loan.Body, new(4), 0.1, lingers: true));
        Assert.True(loan.Lingers);
        Assert.Null(field.Dragons.Hit(new(77), new(1), 0.1));
        // Her own blow at somebody comes here as well, and is left as it is.
        Assert.Null(field.Dragons.Hit(new(1), EntityId.None, 0.3));
        Assert.Equal([(new(1), 0.1, Here), (new(2), 0.1, null), (new(3), 0.1, null), (new(4), 0.1, null)], asked);
        Assert.Equal(0.45, loan.Health, 9);
        // In the record a second later, as everything of it.
        Lying(field, loan, 1.2);
        Assert.Equal(0.45, field.Dragon(body.Name).Health, 6);
        // Set by hand it is on its bar at once.
        loan.Health = 0.3;
        Assert.Equal(0.3, body.Health);
        // The last of it no hit takes.
        Assert.Equal(0.3 - DragonNumbers.HeldAt, field.Dragons.Hit(loan.Body, new(2), 0.9)!.Value, 9);
        Assert.Equal(0, field.Dragons.Hit(loan.Body, new(2), 0.9)!.Value, 9);
        Assert.Equal(DragonNumbers.HeldAt, loan.Health, 9);
        Assert.False(loan.Over);

        loan.Takes = null;
        Assert.True(body.Shielded);
        Assert.Equal(0, field.Dragons.Hit(loan.Body, new(1), 0.1));
        Assert.Equal(6, asked.Count);
        Assert.Empty(field.Beatings);
    }

    /// <summary>Whoever hurt it while it was in somebody's hands is not forgotten when it flies on.</summary>
    [Fact]
    public void GivenBackItCanBeHurtAgainAndKnowsWhoHurtIt()
    {
        var (field, loan) = Down();
        loan.Takes = static (_, share, _) => share;
        field.Dragons.Hit(loan.Body, new(5), 0.3);
        field.Dragons.Hit(loan.Body, EntityId.None, 0.1);
        loan.Ridden = true;
        loan.GiveBack();
        Assert.Equal((false, false), (field.Bodies[loan.Body].Shielded, field.Bodies[loan.Body].Ridden));
        field.Run(1);
        field.Dragons.Hit(loan.Body, new(1), 1);
        field.Run(1);
        var (by, _, known) = Assert.Single(field.Beatings);
        Assert.Equal([new(1), new(5)], by.OrderBy(b => b.Value));
        Assert.True(known);
    }

    [Fact]
    public void WhoeverKeepsItsBodyGetsItSafeFromEveryBlow()
    {
        var (field, loan) = Down();
        loan.Takes = static (_, share, _) => share;
        loan.Gone(keepBody: true);
        Assert.True(field.LetGone[loan.Body].Shielded);
    }

    /// <summary>The hunters kill it where it lies: at once dead for everybody, once, and what it leaves lies beside it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KilledWhereItLiesItIsDeadLikeOneThatWasBeatenAndDoesNotFall(bool byAHit)
    {
        var (field, loan) = Down();
        var body = field.Bodies[loan.Body];
        var (name, feet) = (body.Name, body.Feet);
        loan.Takes = (_, share, _) => share;
        field.Dragons.Hit(loan.Body, new(5), 0.2);
        if (byAHit)
        {
            // The blow that kills does nothing itself: there is nothing left for it to hurt.
            loan.Takes = (by, share, _) =>
            {
                Assert.True(loan.Dies([new(1), by]));
                return share;
            };
            Assert.Equal(0, field.Dragons.Hit(loan.Body, new(6), 0.2));
        }
        else Assert.True(loan.Dies([new(1), new(6), EntityId.None]));
        Assert.True(loan.Over);
        Assert.False(loan.Dies([new(1)]));
        Assert.False(loan.Fly(Order(0, 0, 0, 0)));
        Assert.Equal(0, field.Dragons.Hit(loan.Body, new(1), 0.5));

        field.Run(Dt);
        var (by, vukahs, known) = Assert.Single(field.Beatings);
        Assert.Equal([new(1), new(5), new(6)], by.OrderBy(b => b.Value));
        Assert.True(known && vukahs > 0);
        Assert.False(field.Book!.Alive(name));
        Assert.Single(field.Record.Leaves);

        field.GoThere();
        field.Run(4);
        Assert.Equal([DragonMoment.LiesStill], field.Moments);
        Assert.InRange(Field.Off(body.Feet, feet).Length(), 0, 1.5);
        Assert.Equal(3, field.Dropped.Count);
        Assert.All(field.Dropped, d => Assert.InRange(Flat.Of(d.At).To(Flat.Of(feet)), 5, 18));
        field.Run(DragonNumbers.LiesFor - 8);
        Assert.Single(field.Bodies);
        field.Run(8);
        Assert.False(field.Dragons.Flies);
        Assert.Empty(field.Bodies);
        Assert.Single(field.Beatings);
        Assert.Equal(3, field.Dropped.Count);
        field.Said("is killed in somebody else's hands, by #1, #6", "is dead: killed where it lay", "lies still", "it has lain there long enough");
    }

    /// <summary>Killed in the trap: dead for everybody at once, but it is seen to die, and what it leaves comes when it lies still.</summary>
    [Fact]
    public void KilledInTheTrapItDiesBeforeItLiesThere()
    {
        var (field, loan) = Down();
        var body = field.Bodies[loan.Body];
        var (name, feet, how) = (body.Name, body.Feet, HuntClips.Killed);
        Assert.True(field.Dragons.Lives);
        Assert.True(loan.Dies([new(1)], how));
        field.Run(Dt);
        Assert.False(field.Book!.Alive(name));
        // Whoever calls one now needn't wait for it.
        Assert.Equal((true, false), (field.Dragons.Flies, field.Dragons.Lives));
        Assert.Equal(how.Clip, body.Clip);
        field.GoThere();
        field.Run(how.Clip.Seconds - 3 * Dt);
        Assert.Equal((how.Clip, 0), (body.Clip, field.Dropped.Count));
        field.Run(2);
        Assert.Equal((how.Dead, 3), (body.Clip, field.Dropped.Count));
        Assert.Equal([DragonMoment.Calls, DragonMoment.Settles, DragonMoment.LiesStill], field.Moments);
        Assert.InRange(Field.Off(body.Feet, feet).Length(), 0, 1.5);
        field.Run(DragonNumbers.LiesFor);
        Assert.False(field.Dragons.Flies);
        Assert.Empty(field.Bodies);
        Assert.Single(field.Beatings);
    }

    /// <summary>In the lab the game set her upright as she died, and turned her by up to 137 degrees in half a second, to where her last small step had led. Whoever finished her was tied to her.</summary>
    [Fact]
    public void KilledInTheTrapItStaysAsItLay()
    {
        var (field, loan) = Down();
        var body = field.Bodies[loan.Body];
        var leans = DragonWay.Attitude(0.8f, 0.2f, 6);
        for (var t = 0.0; t < 1; t += Dt)
        {
            loan.Fly(new(default, leans, 0, 0));
            field.Run(Dt);
        }
        var feet = body.Feet;
        // In the very step of it too: with one step left out the game set her upright by 3 degrees at once, and whoever was tied to her sank half a metre into the ground with it.
        var orders = field.Flown.Count;
        Assert.True(loan.Dies([new(1)], HuntClips.Killed));
        Assert.Equal(orders + 1, field.Flown.Count);
        Assert.True(field.Flown[^1] is { Rests: true, Lies: false } stays && stays.Velocity.Length() < 0.001f);
        Assert.InRange(Quaternion.Dot(field.Flown[^1].Attitude, leans), 0.99999f, 1.00001f);
        for (var t = 0.0; t < 20; t += Dt)
        {
            // Somebody gets off, and for some steps nobody steers it.
            if (Math.Abs(t - 5) < Dt / 2) body.Feet = body.Feet with { X = body.Feet.X + 0.4 };
            field.Run(Dt);
            Assert.InRange(Quaternion.Dot(body.Attitude, leans), 0.99999f, 1.00001f);
        }
        Assert.InRange(Field.Off(body.Feet, feet).Length(), 0, 0.02);
    }

    /// <summary>What the game goes by when nobody steers it: as it lies there, not as it last moved an inch. In flight that is the way it flies.</summary>
    [Fact]
    public void WhoeverLiesStillFacesWhereTheyLie()
    {
        foreach (var velocity in (Vector3[])[default, new(-0.2f, 0, -0.05f), new(0, -1, 0)])
        {
            var faces = Vector3.Normalize(new DragonOrder(velocity, DragonWay.Attitude(2, 0.2f, 6), 0, 0).Faces);
            Assert.InRange(MathF.Atan2(faces.X, faces.Z), 1.999f, 2.001f);
        }
        Assert.Equal(new(12, 0, 5), new DragonOrder(new(12, -7, 5), DragonWay.Attitude(2, 0, 0), 0, 0).Faces);
    }

    /// <summary>Its things roll. On a hillside they come where it is level, and that is still beside its body.</summary>
    [Fact]
    public void WhatItLeavesLiesWhereItIsLevel()
    {
        var (field, loan) = Down();
        var feet = field.Bodies[loan.Body].Feet;
        var here = Field.Off(feet, Here);
        // A slope across the way it looks, but for a ledge to one side of it.
        var ledge = here + new Vector3(MathF.Sin(0.8f + MathF.PI / 2), 0, MathF.Cos(0.8f + MathF.PI / 2)) * (float)DragonNumbers.LeavesAhead;
        field.Hills = p => DragonPrey.Flat(p - ledge) < 5 ? 0 : 0.2 * Vector3.Dot(p - here, new(MathF.Sin(0.8f), 0, MathF.Cos(0.8f)));
        Assert.True(loan.Dies([new(1)]));
        field.Run(1);
        Assert.InRange(Flat.Of(feet).To(new(field.Record.Leaves[0].X, field.Record.Leaves[0].Z)), DragonNumbers.LeavesAhead - 2, DragonNumbers.LeavesAhead + 2);
        Assert.InRange(DragonPrey.Flat(Field.Off(new(field.Record.Leaves[0].X, Here.Y, field.Record.Leaves[0].Z), Here) - ledge), 0, 2);
    }

    [Fact]
    public void KilledHighUpItFalls()
    {
        var (field, loan) = Lent();
        for (var t = 0.0; t < 2; t += Dt)
        {
            loan.Fly(Order(1.2f, 0, 0, 30));
            field.Run(Dt);
        }
        Assert.True(loan.Dies([new(1)]));
        field.Run(Dt);
        Assert.Equal(DragonMood.Falls, field.Dragons.Mind!.Mood);
        field.Run(40, () => field.Dragons.Mind?.Mood == DragonMood.Lies);
        Assert.Contains(DragonMoment.HitsGround, field.MomentsAfter(6));
        Assert.Single(field.Beatings);
        Assert.Single(field.Record.Leaves);
    }

    [Fact]
    public void WhereWildOnesCannotBeBeatenNobodyKillsThemInTheirHandsEither()
    {
        var (field, loan) = Down();
        field.Rules = field.Rules with { CanBeBeaten = false };
        Assert.False(loan.Dies([new(1)]));
        Assert.False(loan.Over);
        Lying(field, loan, 1);
        Assert.Empty(field.Beatings);
        Assert.True(field.Book!.Alive(field.Bodies[loan.Body].Name));
    }

    /// <summary>The server stops between the last blow and its next step, or later.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0.1)]
    [InlineData(5)]
    public void AServerThatStopsAfterItWasKilledHasItDeadAndItsThingsOnce(double after)
    {
        var (field, loan) = Down();
        var name = field.Bodies[loan.Body].Name;
        loan.Dies([new(1)]);
        if (after > 0) field.Run(after);
        var again = field.Restarted(stopped: true);
        Assert.Empty(field.Bodies);
        again.Run(1.1);
        Assert.False(again.Book!.Alive(name));
        Assert.Equal(3, Assert.Single(again.Record.Leaves).Things.Count);
    }

    [Fact]
    public void WhenTheGameTakesItsBodyNobodyHasItAnyMore()
    {
        var (field, loan) = Lent();
        field.Bodies.Clear();
        field.Run(Dt);
        Assert.True(loan.Over);
        Assert.Null(loan.Now);
        Assert.False(field.Dragons.Flies);
        loan.GiveBack();
        loan.Gone();
        Assert.Equal(0, field.Dragon(loan.Name).DeadUntil);
    }

    [Fact]
    public void OneThatDivesFinishesItsDiveBeforeItGoes()
    {
        var field = Called(DragonVisit.Player);
        field.Run(120, () => field.Dragons.Mind?.Mood == DragonMood.Dives);
        field.Dragons.SendAway();
        field.RunOut();
        field.Said("dives at", "is sent away", "flames on the ground", "climbs", "leaves: it was sent away", "is gone");
    }

    [Fact]
    public void ACalledOneCostsNobodyTheirTurnAndComesEvenIfBothAreDead()
    {
        var field = new Field();
        field.Run(1.1);
        field.Record.Players["p1"].Waited = 1;
        foreach (var dragon in field.Record.Dragons.Values) (dragon.DeadUntil, dragon.Health) = (50, 1);
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Player)).Ok);
        Assert.Equal("a", Assert.Single(field.Born).Name);
        field.RunOut();
        Assert.True(field.Record.Players["p1"].Waited > 1);
        Assert.Equal((0, 50), (field.Dragon("a").DeadUntil, field.Dragon("b").DeadUntil));
    }

    [Fact]
    public void WhereSaysHowBothAreAndWhatIsMissing()
    {
        var field = Called(DragonVisit.Player, before: f => f.Dragon("b").DeadUntil = 7);
        field.Run(3);
        Assert.Equal(["admin/dragon-here", "admin/dragon-dead", "admin/dragon-wait-here"], field.Dragons.Where(new(1)).Select(l => l.Key));
        field.All[0].InCountry = false;
        Assert.Equal("admin/dragon-wait-not-here", field.Dragons.Where(new(1))[^1].Key);
        // Nobody waits for one where none comes.
        Assert.True(field.Dragons.ComesByItself);
        field.Rules = new() { Amount = WildDragonsAmount.Off };
        Assert.Equal("admin/dragon-off", field.Dragons.Where(new(1))[^1].Key);
        Assert.False(field.Dragons.ComesByItself);
        field.Closed = true;
        Assert.Equal("admin/dragon-none", Assert.Single(field.Dragons.Where(new(1))).Key);
    }

    // ------------------------------------------------------------------------------------------------------------------- restart

    /// <summary>In every phase of a visit: stopped as a server stops, or gone in the middle of a step.</summary>
    [Theory]
    [InlineData(nameof(DragonMood.Circles), true)]
    [InlineData(nameof(DragonMood.Circles), false)]
    [InlineData(nameof(DragonMood.Dives), true)]
    [InlineData(nameof(DragonMood.Dives), false)]
    [InlineData(nameof(DragonMood.Climbs), true)]
    public void ARestartInTheMiddleOfAVisitLosesNothingAndDoublesNothing(string phase, bool stopped)
    {
        var when = Enum.Parse<DragonMood>(phase);
        var field = Called(DragonVisit.Player);
        field.Run(300, () => field.Dragons.Mind?.Mood == DragonMood.Circles);
        // Somebody has hurt it.
        var body = field.Body1;
        var name = field.Bodies[body].Name;
        field.Bodies[body].Health -= field.Dragons.Hit(body, new(1), 0.25)!.Value;
        field.Run(300, () => field.Dragons.Mind?.Mood == when);
        Assert.Equal(when, field.Dragons.Mind!.Mood);
        field.Run(1.2);
        var health = field.Bodies[body].Health;

        var again = field.Restarted(stopped);
        if (stopped) Assert.Empty(field.Bodies);
        Assert.Empty(field.Beatings);
        again.Run(20);
        // Its wounds are still there, it isn't dead, nobody is visited a second time at once, and there is no body left over.
        Assert.Empty(again.Bodies);
        Assert.Empty(again.Born);
        Assert.Equal((0, 0, 0), (again.Beatings.Count, again.Dropped.Count, again.Record.Leaves.Count));
        Assert.InRange(again.Dragon(name).Health, health - 1e-6, health + 0.01);
        Assert.True(again.Book!.Alive(name));
        Assert.Equal(1, again.Dragon(name == "a" ? "b" : "a").Health, 6);
        Assert.True(Here.X - 600 < again.Dragon(name).X && again.Dragon(name).X < Here.X + 600);
    }

    // --------------------------------------------------------------------------------------------------------------------- death

    /// <summary>One that gets its last hit as soon as it does this.</summary>
    private static (Field Field, EntityId Body, string Name) Beaten(string mood = nameof(DragonMood.Climbs), double after = 0.5, DragonVisit what = DragonVisit.Player, Action<Field>? before = null)
    {
        var field = Called(what, before: before);
        field.Run(300, () => field.Dragons.Mind?.Mood.ToString() == mood);
        field.Run(after);
        var body = field.Body1;
        var name = field.Bodies[body].Name;
        for (uint i = 0; i < 12; i++)
        {
            field.Bodies[body].Health -= field.Dragons.Hit(body, new(i % 2 + 1), 0.1)!.Value;
            Assert.True(field.Bodies[body].Health >= DragonNumbers.HeldAt - 1e-9);
        }
        return (field, body, name);
    }

    private static readonly (string Item, int Count)[] s_loot = [("Bones", 5), ("Scales", 7), ("Sulfur", 6)];
    private static IEnumerable<(string Item, int Count)> What(IEnumerable<(string Item, int Count, WorldPosition At)> things) => things.Select(t => (t.Item, t.Count)).Order();

    /// <summary>An admin's last blow is a blow like any other: with everything that comes after it, for the admin alone. Before it has its health, and once it is dead, there is none to give.</summary>
    [Fact]
    public void AnAdminMayGiveItItsLastBlow()
    {
        var field = Called(DragonVisit.Look, 260);
        field.Run(8);
        var name = field.Bodies[field.Body1].Name;
        Assert.Equal("admin/dragon-falls", field.Dragons.Kill(new(1)).Key);
        field.Run(Dt / 2);
        Assert.False(field.Book!.Alive(name));
        Assert.Equal([1u], Assert.Single(field.Beatings).By.Select(b => b.Value));
        Assert.Equal("admin/dragon-not-there", field.Dragons.Kill(new(1)).Key);
        field.Run(40, () => field.Dragons.Mind?.Mood == DragonMood.Lies);
        Assert.Equal(DragonMood.Lies, field.Dragons.Mind!.Mood);
        // It lies still some seconds after it has struck the ground: then its things are there.
        field.GoThere();
        field.Run(6);
        Assert.Equal(s_loot, What(field.Things.Values));
        Assert.Equal("admin/dragon-gone", field.Dragons.SendAway().Key);
        Assert.Equal("admin/dragon-not-there", field.Dragons.Kill(new(1)).Key);
        Assert.Single(field.Beatings);
    }

    [Fact]
    public void OneThatIsBeatenIsDeadAtOnceFallsAndLeavesItsThingsOnce()
    {
        var (field, body, name) = Beaten();
        field.Run(Dt / 2);
        // Dead for everybody from the last hit on, long before it is down: in the record, with what it leaves, and with their experience for the two who hit it.
        Assert.False(field.Book!.Alive(name));
        Assert.InRange(field.Dragon(name).DeadUntil - field.Record.Hours, 19.9, 20);
        Assert.Equal(s_loot, Assert.Single(field.Record.Leaves).Things.Select(t => (t.Item, t.Count)).Order());
        var beating = Assert.Single(field.Beatings);
        Assert.Equal([1u, 2u], beating.By.Select(b => b.Value).Order());
        Assert.Equal((DragonNumbers.Vukahs, true), (beating.Vukahs, beating.KnownAsDead));
        Assert.Empty(field.Dropped);
        var (harmed, moments) = (field.Harmed.Count, field.Moments.Count);
        while (field.Dragons.Flies)
        {
            if (field.Record.Leaves.Count > 0) field.GoThere();
            Assert.Equal(0, field.Dragons.Hit(body, new(1), 1));
            field.Run(0.5, () => !field.Dragons.Flies);
        }
        Assert.Equal((harmed, 1, 1), (field.Harmed.Count, field.Beatings.Count, field.Moments.Count(m => m == DragonMoment.LiesStill)));
        Assert.All(field.Moments.Skip(moments), m => Assert.True(m is DragonMoment.HitsGround or DragonMoment.Settles or DragonMoment.LiesStill or DragonMoment.StopsBreathing, m.ToString()));
        // Its things lie on the ground, within reach of each other, ahead of where it lay.
        Assert.Equal(s_loot, What(field.Dropped));
        Assert.All(field.Dropped, d => Assert.InRange(d.At.Y - Here.Y, 0, 2));
        Assert.InRange(field.Dropped.Max(d => field.Dropped.Max(e => d.At.DistanceTo(e.At))), 0.5, 2.5);
        Assert.Empty(field.Bodies);
        field.Said("has nothing left, last hit by #2", "is dead: beaten. It leaves 7 Scales, 5 Bones, 6 Sulfur", "is down", "strikes the ground", "lies still", "its body is taken away");
    }

    /// <summary>The game takes a hit a step late, so in the step after one it still says more than there is. The last blow counts all the same, and it doesn't fly off with nothing left.</summary>
    [Fact]
    public void ABlowRightAfterAnotherOneCanBeItsLast()
    {
        var field = Called(DragonVisit.Look, 260);
        field.Run(8);
        var body = field.Body1;
        Assert.Equal(0.6, field.Dragons.Hit(body, new(1), 0.6, left: 1)!.Value, 6);
        field.Run(Dt / 2);
        // Only now the game has taken that one, and the next one comes.
        field.Bodies[body].Health = 0.4;
        Assert.InRange(field.Dragons.Hit(body, new(2), 0.6, left: 0.4)!.Value, 0.3, 0.4);
        Assert.Equal(DragonMood.Falls, field.Dragons.Mind!.Mood);
        field.Run(Dt / 2);
        Assert.Equal([1u, 2u], Assert.Single(field.Beatings).By.Select(b => b.Value).Order());
    }

    /// <summary>It has got its last blow, and before its next step it is nobody's to take over, its body is gone or the server stops: it is dead, with everything that comes after that, once.</summary>
    [Theory]
    [InlineData("lent")]
    [InlineData("gone")]
    [InlineData("stopped")]
    public void BetweenItsLastBlowAndItsNextStepItIsDeadToo(string what)
    {
        var field = Called(DragonVisit.Look, 260);
        field.Run(8);
        var name = field.Bodies[field.Body1].Name;
        field.Dragons.Hit(field.Body1, new(1), 1);
        if (what == "lent") Assert.Null(field.Dragons.Lend("too late"));
        if (what == "gone") field.Bodies.Clear();
        if (what == "stopped") field.Dragons.Reset();
        else field.Run(Dt / 2);
        Assert.False(new DragonBook(field.Record, 1).Alive(name));
        Assert.Equal(3, Assert.Single(field.Record.Leaves).Things.Count);
        var beating = Assert.Single(field.Beatings);
        Assert.Equal((1u, true), (Assert.Single(beating.By).Value, beating.KnownAsDead));
        if (what != "lent") Assert.Empty(field.Bodies);
    }

    /// <summary>The server stops, and something about the one in the air goes wrong: what lies about is taken away all the same.</summary>
    [Fact]
    public void WhatGoesWrongWithOneKeepsNothingElseFromBeingPutAway()
    {
        var (field, _, _) = Beaten();
        field.RunOut();
        field.GoThere();
        field.Run(2);
        Assert.Equal(3, field.Things.Count);
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Look, Height: 260)).Ok);
        field.Run(8);
        field.LootFails = true;
        field.Dragons.Hit(field.Body1, new(1), 1);
        Assert.Throws<InvalidOperationException>(field.Dragons.Reset);
        Assert.Empty(field.Things);
        Assert.Equal(3, Assert.Single(field.Record.Leaves).Things.Count);
        field.Dragons.Reset();
    }

    /// <summary>The server stops while it falls, slides or lies there, in order or in the middle of a step: it is dead after that, no body is left over, and what it leaves comes once.</summary>
    [Theory]
    [InlineData(0.2, true)]
    [InlineData(0.2, false)]
    [InlineData(3, true)]
    [InlineData(3, false)]
    [InlineData(12, true)]
    [InlineData(12, false)]
    [InlineData(30, true)]
    [InlineData(30, false)]
    public void ARestartWhileItFallsOrLiesThereLeavesItDeadAndItsThingsOnce(double after, bool stopped)
    {
        var (field, _, name) = Beaten(nameof(DragonMood.Circles), 3);
        field.Run(after);
        Assert.True(field.Dragons.Flies);
        if (after >= 30)
        {
            field.GoThere();
            field.Run(2);
            Assert.Equal(3, field.Things.Count);
        }
        var again = field.Restarted(stopped);
        if (stopped) Assert.Equal((0, 0), (field.Bodies.Count, field.Things.Count));
        again.Run(1.1);
        again.GoThere();
        again.Run(20);
        Assert.False(again.Book!.Alive(name));
        Assert.Empty(again.Bodies);
        Assert.Empty(again.Beatings);
        // The game had forgotten what lay about, so all of it is there again, and once.
        Assert.Equal(s_loot, What(again.Things.Values));
        Assert.Equal(3, again.Dropped.Count);
        Assert.All(again.Dropped, d => Assert.InRange(Flat.Of(d.At).To(Flat.Of(Here)), 0, DragonNumbers.Sight + 15));
        Assert.All(again.Dropped, d => Assert.InRange(d.At.Y - Here.Y, 0, 2));
        // Picked up, and the server starts once more: nothing comes a second time.
        again.All[0].At = again.Dropped[0].At;
        again.Run(2);
        again.Things.Clear();
        again.Run(3);
        Assert.Empty(again.Record.Leaves);
        var third = again.Restarted(stopped);
        third.Run(20);
        Assert.Empty(third.Dropped);
    }

    [Fact]
    public void WhatIsTakenIsStruckOffAndTheRestStaysOwed()
    {
        var (field, _, _) = Beaten();
        field.RunOut();
        field.GoThere();
        field.Run(2);
        field.Things.Remove(field.Things.First(t => t.Value.Item == "Scales").Key);
        field.Run(2);
        Assert.Equal([("Bones", 5), ("Sulfur", 6)], Assert.Single(field.Record.Leaves).Things.Select(t => (t.Item, t.Count)).Order());
        // They go away, the game clears the place, and they come back: the rest is there, once.
        field.All[0].At = new(Here.X + 900, Here.Y, Here.Z);
        field.Run(2);
        field.Things.Clear();
        field.Run(5);
        Assert.Empty(field.Things);
        field.All[0].At = field.Dropped[0].At;
        field.Run(10);
        Assert.Equal([("Bones", 5), ("Sulfur", 6)], What(field.Things.Values));
        Assert.Equal(5, field.Dropped.Count);
    }

    /// <summary>Things roll down a slope, and mods pick them up from afar: whoever takes them doesn't stand on the place. They must not come again and again for that.</summary>
    [Theory]
    [InlineData(17)]
    [InlineData(50)]
    [InlineData(58)]
    public void WhatIsTakenFromAfarDoesNotComeAgain(double away)
    {
        var (field, _, _) = Beaten();
        field.RunOut();
        var pile = Assert.Single(field.Record.Leaves);
        field.All[0].At = new(pile.X + away, Here.Y, pile.Z);
        for (var i = 0; i < 10; i++)
        {
            field.Run(2);
            field.Things.Clear();
        }
        Assert.Equal(3, field.Dropped.Count);
        Assert.Empty(field.Record.Leaves);
    }

    /// <summary>They are looked at once a second. What somebody took in the last one before the server stops is theirs, and doesn't come a second time; what the game cleared with nobody there does.</summary>
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 3)]
    public void WhatWasTakenJustBeforeTheServerStopsDoesNotComeAgain(bool near, int left)
    {
        var (field, _, _) = Beaten();
        field.RunOut();
        field.GoThere();
        field.Run(3.2);
        if (!near)
        {
            field.All[0].At = new(Here.X + 900, Here.Y, Here.Z);
            field.Run(3);
        }
        field.Things.Remove(field.Things.First(t => t.Value.Item == "Scales").Key);
        var again = field.Restarted(stopped: true);
        Assert.Equal(left, Assert.Single(again.Record.Leaves).Things.Count);
        again.GoThere();
        again.Run(5);
        Assert.Equal(left, again.Things.Count);
    }

    /// <summary>Everybody goes while it falls: its things wait for whoever comes back.</summary>
    [Fact]
    public void WhenEverybodyLeavesWhileItFallsNothingIsLost()
    {
        var (field, _, name) = Beaten(nameof(DragonMood.Circles), 3);
        var all = field.All.ToArray();
        field.Run(1);
        field.All.Clear();
        // Nobody is there, so the game takes the body too.
        field.Run(2);
        field.Bodies.Clear();
        field.RunOut(60);
        field.Run(60);
        Assert.Empty(field.Dropped);
        Assert.False(field.Book!.Alive(name));
        field.All.AddRange(all);
        field.GoThere();
        field.Run(10);
        Assert.Equal(s_loot, What(field.Things.Values));
        Assert.Single(field.Beatings);
    }

    [Fact]
    public void WhatDoesNotComeIsAskedForAgain()
    {
        var (field, _, _) = Beaten(before: f => f.Drops = false);
        field.RunOut();
        field.GoThere();
        field.Run(2);
        Assert.Empty(field.Dropped);
        field.Drops = true;
        field.Run(12);
        Assert.Equal(s_loot, What(field.Things.Values));
    }

    [Fact]
    public void OnlySoMuchIsKeptAndARecordWithNonsenseIsReadToo()
    {
        var field = new Field();
        for (var i = 0; i < 6; i++) field.Record.Leaves.Add(new() { X = i, Things = [new() { Item = "Scales", Count = i }] });
        field.Record.Leaves.Add(null!);
        field.Record.Leaves.Add(new() { X = double.NaN, Things = [new() { Item = "Scales", Count = 1 }] });
        field.Record.Leaves.Add(new() { Things = [new() { Item = null!, Count = 1 }] });
        // The one with none of anything is nonsense too.
        Assert.Equal([1.0, 2, 3, 4, 5], field.Book!.Record.Leaves.Select(l => l.X));
        new DragonHoard(field, field.Book!).Owe([("Bones", 2)], Here);
        Assert.Equal([3.0, 4, 5, Here.X], field.Record.Leaves.Select(l => l.X));
        // A record of before there were any.
        Assert.Empty(new DragonBook(JsonSerializer.Deserialize<WildDragonsRecord>("{\"Leaves\":null}")!, 1).Record.Leaves);
    }

    [Fact]
    public void AnotherOneCanBeCalledWhileADeadOneLiesThere()
    {
        var (field, _, name) = Beaten();
        field.Run(3);
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Look, Height: 200)).Ok);
        Assert.NotEqual(name, field.Born[^1].Name);
        field.GoThere();
        field.Run(20);
        Assert.Single(field.Bodies);
        Assert.False(field.Book!.Alive(name));
        Assert.Equal(3, field.Dropped.Count);
        Assert.Equal(DragonMood.Circles, field.Dragons.Mind!.Mood);
    }

    [Fact]
    public void SomethingElseThatKillsItCountsAsItsDeathAndNobodyGetsExperienceForIt()
    {
        var field = Called(DragonVisit.Player);
        field.Run(20);
        field.Bodies[field.Body1].Dead = true;
        field.RunOut(1);
        Assert.Empty(field.Bodies);
        Assert.Empty(field.Beatings);
        Assert.False(field.Book!.Alive("a") && field.Book.Alive("b"));
        field.GoThere();
        field.Run(3);
        Assert.Equal(s_loot, What(field.Things.Values));
    }

    // ----------------------------------------------------------------------------------------------------- when the game won't

    [Theory]
    [InlineData("none", "the game made no body")]
    [InlineData("late", "no body in time")]
    [InlineData("asleep", "nobody may steer it")]
    [InlineData("deaf", "takes no orders")]
    [InlineData("hangs", "it hangs in the air")]
    [InlineData("taken", "took its body away")]
    [InlineData("world", "the world is gone")]
    public void WhatGoesWrongEndsTheVisitAndLeavesNoBody(string how, string says)
    {
        var field = new Field();
        field.Run(1.1);
        switch (how)
        {
            case "none": field.Makes = false; break;
            case "late": field.Birth = new(); break;
            case "asleep": field.Awake = false; break;
            case "deaf": field.Obeys = false; break;
            case "hangs": field.Moves = false; break;
        }
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Player)).Ok);
        field.Run(5);
        if (how == "taken") field.Bodies.Clear();
        if (how == "world") field.Closed = true;
        field.RunOut(40);
        Assert.Contains(says, field.Log[^1]);
        if (how == "late")
        {
            field.Birth!.SetResult(field.Put("a", Here, 0));
            field.Run(1);
        }
        Assert.Empty(field.Bodies);
        Assert.Equal((0, 0), (field.Beatings.Count, field.Record.Leaves.Count));
        // None of it is a death, and the next one can come.
        field.Closed = false;
        Assert.All(DragonBook.Names, n => Assert.True(field.Book!.Alive(n)));
        (field.Makes, field.Birth, field.Awake, field.Obeys, field.Moves) = (true, null, true, true, true);
        field.Run(2);
        Assert.True(field.Dragons.Call(new(1), new(DragonVisit.Player)).Ok);
        field.RunOut();
        Assert.Contains(field.Harmed, h => h.Entity == new EntityId(1));
    }

    [Fact]
    public void WhenEverybodyIsGoneItGoesToo()
    {
        var field = Called(DragonVisit.Player);
        field.Run(15);
        field.All.Clear();
        field.RunOut(60);
        Assert.Empty(field.Bodies);
        field.Said("leaves: nobody is near any more", "is gone");
    }

    /// <summary>lab/DragonLab asks the mod by reflection: a name that changes here must change there.</summary>
    [Fact]
    public void TheLabsProbeFindsWhatItAsksFor()
    {
        Reach.Find = static () => typeof(LiveDragons).Assembly;
        var field = new Field();
        field.Run(1);
        field.Foes.Add((new(70), Here with { X = Here.X + 45 }));
        Assert.True(field.Dragons.Call(field.All[0].Entity, new(DragonVisit.Shroud)).Ok);
        field.Run(200, () => field.Dragons.Mind?.Fire is not null);
        var visit = Reach.Get(field.Dragons, "_visit")!;
        var mind = Reach.Get(visit, "Mind")!;
        foreach (var name in (string[])["Body", "Name", "Dead", "Strong"]) Assert.NotNull(Reach.Get(visit, name));
        foreach (var name in (string[])["Mood", "Left", "GaveUp"]) Assert.NotNull(Reach.Get(mind, name));
        Assert.Contains((string)Reach.Get(Reach.Get(Reach.Get(mind, "_looks")!, "Clip")!, "Name")!, DragonClips.All.Select(c => c.Name));
        Assert.All(DragonClips.All, clip => Assert.IsType<string>(Reach.Get(clip, "Shown")));
        var from = (WorldPosition)Reach.Call(visit, "Place", Reach.Get(Reach.Get(mind, "Fire")!, "From"))!;
        Assert.InRange(Flat.Of(from).To(Flat.Of(Here)), 5, 100);

        var record = Reach.Get(field.Book!, "Record")!;
        Assert.Equal("9", Reach.Set(Reach.Call(field.Book!, "Met", "p1")!, "Waited", "9")!.ToString());
        Reach.Set(record, "NextVisit", "0");
        foreach (var dragon in ((System.Collections.IDictionary)Reach.Get(record, "Dragons")!).Values)
            foreach (var (name, value) in new[] { ("X", "4"), ("Z", "5"), ("Placed", "true"), ("Health", "1"), ("DeadUntil", "0") }) Reach.Set(dragon!, name, value);

        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        Assert.NotNull(typeof(Kit).GetField("_mod", any));
        Assert.NotNull(typeof(WarHorseMod).GetField("_dragons", any));
        Assert.NotNull(typeof(WarHorseMod).GetField("_sky", any));
        Assert.NotNull(typeof(WarHorseMod).GetProperty("StepMs", any));
        Assert.NotNull(typeof(LiveDragons).GetProperty("Book", any));
        foreach (var name in (string[])["Watchers", "Find"]) Assert.Single(typeof(LiveDragons).GetMethods(any), m => m.Name == name);
    }
}
