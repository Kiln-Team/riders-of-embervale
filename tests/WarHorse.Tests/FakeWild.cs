// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A flat meadow without end for the horses in the wild. Players, seats and keys are those of <see cref="FakeWorld"/>; a body goes where
/// it is steered, and only in the step it is told to.</summary>
internal class FakeWild : IWildHost
{
    internal FakeWorld World { get; } = new() { CanMoveRiders = true };
    internal HorseSettings Settings { get; } = new();
    internal HerdBook Notes { get; } = new(new WildRecord { World = 5 });
    internal bool Closed;
    internal Dictionary<EntityId, WildVisitor> Players { get; } = [];
    internal HashSet<EntityId> Bodies { get; } = [];
    internal Dictionary<EntityId, string> CoatOf { get; } = [];
    internal HashSet<EntityId> Dead { get; } = [];
    internal HashSet<EntityId> Riding { get; } = [];
    internal Dictionary<EntityId, (string Key, EntityId Reader, Action<EntityId> Accept)> Prompts { get; } = [];
    internal List<(EntityId Player, StableReply Line)> Told { get; } = [];
    internal List<(EntityId Body, string Cue)> Sounds { get; } = [];
    /// <summary>The state each body shows, and the number "turn" with it; nothing for one that was told to rest.</summary>
    internal Dictionary<EntityId, WildStep> Shows { get; } = [];
    internal sealed class OpenHand(EntityId player, uint item) : IOpenHand
    {
        internal EntityId Player { get; } = player;
        internal uint Item { get; } = item;
        internal bool IsEmpty, Disposed;
        public void Empty() => IsEmpty = true;
        public void Dispose() => (IsEmpty, Disposed) = (true, true);
    }
    internal List<OpenHand> Hands { get; } = [];
    /// <summary>A body that goes at any speed it is told; else it knows three.</summary>
    internal bool Exact = true;
    internal List<WildHorse> TakenIn { get; } = [];
    internal IReadOnlyList<EntityId> Guarded { get; private set; } = [];
    /// <summary>Where each body was made.</summary>
    internal List<WorldPosition> Born { get; } = [];
    internal int Food = 100, GivenBack, Most;
    internal Func<Flat, bool> Base = _ => false;
    internal Func<Flat, double> Liked = _ => 1;
    internal StableReply Room = StableReply.Done(""), Answer = StableReply.Done("stable/tamed");
    /// <summary>With one of these the next request waits for it.</summary>
    internal TaskCompletionSource<WildMeal?>? Bag;
    internal Func<Task<WildMeal?>>? Pantry;
    internal TaskCompletionSource<EntityId>? Birth;
    internal TaskCompletionSource<TameResult>? Desk;
    internal bool Steers = true;
    private readonly Dictionary<EntityId, WildStep> _orders = [];
    private uint _next = 4000;
    /// <summary>The numbers of the next bodies, for a test that needs to know one.</summary>
    internal Queue<EntityId> Numbers { get; } = [];

    public HorseRules Rules => new(Settings);
    public HerdBook? Book => Closed ? null : Notes;
    internal bool MissesNextLook;
    internal Action? OnVisitors;
    public IReadOnlyList<WildVisitor> Visitors()
    {
        OnVisitors?.Invoke();
        if (!MissesNextLook) return [.. Players.Values];
        MissesNextLook = false;
        throw new InvalidOperationException("the world went away during the look");
    }

    /// <summary>The same for a test in which one animal likes what another doesn't.</summary>
    internal Func<Flat, WildLife, double>? LikedBy;
    public double Likes(Flat at, WildLife life) => LikedBy?.Invoke(at, life) ?? Liked(at);
    public bool Taken(Flat at, WildLife life) => Base(at);
    /// <summary>Which part of the world a place is in, where a test says.</summary>
    internal Func<Flat, Biome?> Parts = _ => null;
    public Biome? BiomeAt(Flat at) => Parts(at);
    /// <summary>The marks of /horse find, one for each player at the most; and what a player gets of one here.</summary>
    internal Dictionary<EntityId, (WorldPosition At, string Text)> Pins { get; } = [];
    internal Marked Draws = Marked.Map;
    /// <summary>Something that goes wrong as a mark is set.</summary>
    internal Action? MarkTrips;
    public Marked Marks(EntityId player, WorldPosition at, string text)
    {
        MarkTrips?.Invoke();
        if (Draws != Marked.Nowhere) Pins[player] = (at, text);
        return Draws;
    }
    public void Unmarks(EntityId player) => Pins.Remove(player);
    /// <summary>What there is to see from the sky; and how many looks the game has time for in one step.</summary>
    internal Func<Flat, (Probe Found, WorldPosition At, bool Earth)> Land = at => (Probe.Yes, new(at.X, 0, at.Z), true);
    internal int LooksAStep = int.MaxValue, Looked;
    public (Probe Found, WorldPosition At, bool Earth) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null) => ++Looked > LooksAStep || Loads(at) ? (Probe.Later, default, false) : Below(Land(at), from, down);
    /// <summary>Ground that isn't there yet.</summary>
    internal Func<Flat, bool> Loads = _ => false;
    private static (Probe Found, WorldPosition At, bool Earth) Below((Probe Found, WorldPosition At, bool Earth) land, double from, double down) =>
        land.Found != Probe.Yes || land.At.Y < from && land.At.Y >= from - down ? land : (Probe.No, land.At.Y >= from ? land.At with { Y = from } : default, false);
    public bool Water(WorldPosition at) => World.Water(at);
    /// <summary>Metres of water over the ground, where a test has any.</summary>
    internal Func<WorldPosition, double?>? Deep;
    public double? Depth(WorldPosition ground) => Deep is { } deep ? deep(ground) : World.Water(ground) ? 2 : 0;
    /// <summary>Where the ground is tar.</summary>
    internal Func<Flat, bool> Pool = _ => false;
    public bool Tar(WorldPosition ground, WildLife life) => life.Waters?.Tar is not null && Pool(Flat.Of(ground));
    /// <summary>What Kiln still loads: who asks once hears that there is no ground, and that something is in the way; who waits hears Later.</summary>
    internal Func<WorldPosition, bool> Unloaded = _ => false;
    /// <summary>How often the mod has looked at the ground or along a line, or asked about the shroud: Kiln counts that alike.</summary>
    internal int Looks;
    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) => ++Looks > 0 && Unloaded(from) ? (Probe.No, default) : World.Ground(from, down);
    public (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => ++Looks > 0 && Unloaded(from) ? (Probe.Later, default) : World.Ground(from, down);
    public Probe Clear(WorldPosition from, WorldPosition to) => ++Looks > 0 && Unloaded(from) || Unloaded(to) ? Probe.No : World.Clear(from, to);
    public Probe AwaitsClear(WorldPosition from, WorldPosition to) => ++Looks > 0 && Unloaded(from) || Unloaded(to) ? Probe.Later : World.Clear(from, to);
    // Read, not asked for with a ray: it costs no look.
    public (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down) => Unloaded(from) ? Awaits(from, down) : World.FromAbove(from, down);
    public Probe ClearAbove(WorldPosition from, WorldPosition to) => Unloaded(from) || Unloaded(to) ? AwaitsClear(from, to) : World.ClearAbove(from, to);
    internal Func<Flat, Probe> Fog = _ => Probe.No;
    public Probe Shroud(WorldPosition ground) => ++Looks > 0 ? Fog(Flat.Of(ground)) : default;

    public Task<EntityId> Make(string coat, WorldPosition at, double yawDegrees)
    {
        if (Birth is { } later) return later.Task;
        return Task.FromResult(Body(coat, at, yawDegrees));
    }

    internal EntityId Body(string coat, WorldPosition at, double yaw)
    {
        if (!Numbers.TryDequeue(out var id)) id = new(++_next);
        Bodies.Add(id);
        Born.Add(at);
        (World.Places[id], World.Yaws[id], CoatOf[id]) = (at, yaw, coat);
        Most = Math.Max(Most, Bodies.Count);
        return id;
    }

    /// <summary>Somebody's own now: whatever touches one of these from here on is a fault.</summary>
    internal List<EntityId> HandedOver { get; } = [];
    /// <summary>The game took the body away in this very step.</summary>
    internal bool NothingToHandOver;
    public Action? HandOver(EntityId body)
    {
        Assert.False(Prompts.ContainsKey(body), "its prompt is still there");
        if (NothingToHandOver) return null;
        Assert.True(Bodies.Remove(body));
        _orders.Remove(body);
        Shows.Remove(body);
        HandedOver.Add(body);
        return () =>
        {
            Assert.True(HandedOver.Remove(body), "it was taken back twice");
            Bodies.Add(body);
        };
    }

    private void IsOurs(EntityId body) => Assert.DoesNotContain(body, HandedOver);

    /// <summary>Something that goes wrong as a body is taken away.</summary>
    internal Action? RemoveTrips { get; set; }
    public void Remove(EntityId body)
    {
        RemoveTrips?.Invoke();
        Assert.True(Bodies.Remove(body), $"{body} was removed twice");
        World.Gone.Add(body);
        Shows.Remove(body);
    }

    /// <summary>The dead ones that the mod doesn't hold any more.</summary>
    public List<EntityId> Forgotten { get; } = [];
    public void Forget(EntityId body)
    {
        Assert.Contains(body, Bodies);
        Forgotten.Add(body);
    }

    public EntityTransform? TransformOf(EntityId body) => World.TransformOf(body);
    public bool IsDead(EntityId body) => Dead.Contains(body);
    public double ShareOf(EntityId body) => 0.8;
    public bool IsExact(EntityId body) => Exact;
    /// <summary>Something that goes wrong with a body as it is told where to go.</summary>
    internal Action<EntityId>? Trips { get; set; }
    public bool Steer(EntityId body, in WildStep step)
    {
        Trips?.Invoke(body);
        Assert.Contains(body, Bodies);
        Assert.True(step.Speed >= 0 && Math.Abs(step.Bend) <= 1.01, $"{step}");
        if (Steers) _orders[body] = Shows[body] = step;
        return Steers;
    }

    public void Rest(EntityId body)
    {
        Assert.Contains(body, Bodies);
        Shows.Remove(body);
    }

    /// <summary>Off: somebody can have been carried off since the herds looked last.</summary>
    internal bool ChecksRange = true;

    /// <summary>By which pose the last one held out their hand.</summary>
    public string? HandPose { get; private set; }

    /// <summary>Why nobody can hold out their hand here; null: they can.</summary>
    internal string? NoHand;
    public (IOpenHand? Hand, string? WhyNot) HoldsOut(EntityId player, uint item, string pose)
    {
        HandPose = pose;
        Assert.True(WildPoses.HasStart(pose), $"{pose} is asked for with a start, and has none");
        if (NoHand is { } why) return (null, why);
        Hands.Add(new OpenHand(player, item));
        return (Hands[^1], null);
    }

    /// <summary>A pose of somebody on foot.</summary>
    internal sealed class Posed(EntityId player, string pose, double startsIn) : IDisposable
    {
        internal EntityId Player { get; } = player;
        internal string Pose { get; } = pose;
        internal double StartsIn { get; } = startsIn;
        internal bool Over { get; private set; }
        public void Dispose()
        {
            Assert.False(Over, "it was let go twice");
            Over = true;
        }
    }

    internal List<Posed> OnFoot { get; } = [];
    /// <summary>Something that goes wrong as somebody on foot is to take a pose.</summary>
    internal Action? PoseTrips { get; set; }
    public IDisposable? Poses(EntityId player, string pose, double startsIn)
    {
        PoseTrips?.Invoke();
        if (!World.CanShow(pose)) return null;
        // Some tests have names of their own.
        Assert.True(WildPoses.HasStart(pose) || !WildPoses.All.Contains(pose), $"{pose} is asked for with a start, and has none");
        OnFoot.Add(new(player, pose, startsIn));
        return OnFoot[^1];
    }

    /// <summary>Who was put where, and which way they face since.</summary>
    internal List<(EntityId Player, WorldPosition At, double Yaw)> Aside { get; } = [];
    public void Puts(EntityId player, WorldPosition at, double yaw)
    {
        Aside.Add((player, at, yaw));
        if (Players.TryGetValue(player, out var who)) Players[player] = who with { At = at };
        (World.Places[player], World.Yaws[player]) = (at, yaw);
    }

    /// <summary>The last enemies that were asked for, to come for a turtle.</summary>
    internal FakeRaid? Raid;
    internal List<FakeRaid> AllRaids { get; } = [];
    public IRaid? Raids(EntityId body, EntityId feeder)
    {
        AllRaids.Add(Raid = new FakeRaid());
        return Raid;
    }

    public void Guard(IReadOnlyList<EntityId> bodies, IReadOnlyList<WorldPosition> herds, EntityId arrived = default)
    {
        foreach (var body in bodies) IsOurs(body);
        Guarded = bodies;
    }

    public void Offer(EntityId body, string? key, EntityId reader, double within, bool plays, Action<EntityId> accept)
    {
        IsOurs(body);
        // Kiln turns down who presses from beyond its range, without a word: whoever sees a prompt has to be within it.
        if (ChecksRange && key is not null && World.TransformOf(reader) is { } they && World.TransformOf(body) is { } it)
            Assert.True(they.Position.DistanceTo(it.Position) <= WarHorse.Prompts.RangeFor(within), $"{key} is offered from {they.Position.DistanceTo(it.Position):0.0} m, and Kiln takes it from {WarHorse.Prompts.RangeFor(within)} m");
        // And the mod's own pick gives it to them there: in the game a prompt was offered from farther than the game showed it.
        if (ChecksRange && key is not null && World.TransformOf(reader) is { } reads && World.TransformOf(body) is { } has)
            Assert.True(FakeReach.Has(Mounts.Of(CoatOf[body]), key, reader, plays, has, reads.Position), $"{key} is offered to somebody who doesn't get it where they stand");
        Prompts.Remove(body);
        if (key is null) return;
        Assert.Contains(body, Bodies);
        Prompts[body] = (key, reader, accept);
    }

    public bool Carries(EntityId player, WildLife life) => Food > 0;

    public Task<WildMeal?> TakeMeal(EntityId player, WildLife life)
    {
        if (Bag is { } later) return later.Task;
        if (Pantry is { } pantry) return pantry();
        return Task.FromResult(Food > 0 && Food-- > 0 ? Meal() : null);
    }

    internal const uint Apple = 77;
    internal WildMeal Meal() => new(1, () => GivenBack++, Apple);
    public void Tell(EntityId player, StableReply line) => Told.Add((player, line));
    internal IEnumerable<string> Lines => Told.Select(t => t.Line.Key);
    internal List<EntityId> Hasty { get; } = [];
    internal Func<EntityId, StableReply>? Hint;
    public void TooQuick(EntityId player)
    {
        Hasty.Add(player);
        if (Hint?.Invoke(player) is { Key.Length: > 0 } line) Tell(player, line);
    }
    public void Sound(EntityId who, string cue)
    {
        if (!Players.ContainsKey(who)) IsOurs(who);
        Sounds.Add((who, cue));
    }
    public bool Rides(EntityId player) => Riding.Contains(player);
    /// <summary>With these the horses go into a real stable.</summary>
    internal Func<EntityId, StableReply>? Gate;
    internal Func<EntityId, WildHorse, Task<TameResult>>? Stall;
    public StableReply MayTame(EntityId player) => Gate?.Invoke(player) ?? Room;
    public Task<TameResult> Take(EntityId player, WildHorse horse)
    {
        TakenIn.Add(horse);
        if (Stall is { } stall) return stall(player, horse);
        if (Desk is { } later) return later.Task;
        if (Answer.Ok) horse.Leave();
        return Task.FromResult(new TameResult(Answer, Answer.Ok ? new TamedHorse() : null));
    }
    public void Warn(string message) => World.Warn(message);
    internal List<string> Infos { get; } = [];
    public void Info(string message) => Infos.Add(message);

    /// <summary>Whether a creature can be made to leap here; and whether the game lets it take off.</summary>
    public bool CanLeap { get; set; } = true;
    internal bool Refuses;
    /// <summary>The orders a body in the air was told, those who took harm, and the tracks that show.</summary>
    internal List<(EntityId Body, ProwlOrder Order)> Leaps { get; } = [];
    internal List<(EntityId Player, double Share, double Leaves)> Harmed { get; } = [];
    internal List<Laid> Prints { get; } = [];
    internal bool HasPrints = true;
    /// <summary>Something that goes wrong as a print is laid.</summary>
    internal Action? PrintTrips { get; set; }

    internal sealed class Laid(List<Laid> all, string effect, WorldPosition at, Quaternion turn, IReadOnlyList<float>? numbers, HashSet<uint> reached) : IDisposable
    {
        internal IReadOnlyList<float>? Numbers => numbers;
        internal string Effect => effect;
        internal WorldPosition At => at;
        internal Quaternion Turn => turn;
        internal bool Reached(uint player) => reached.Contains(player);
        public void Dispose() => Assert.True(all.Remove(this), "it was taken up twice");
    }

    public IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within, IReadOnlyList<float>? numbers = null)
    {
        PrintTrips?.Invoke();
        if (!HasPrints) return null;
        HashSet<uint> reached = [.. Players.Values.Where(who => who.At.DistanceTo(at) <= within + 10).Select(who => who.Id)];
        Prints.Add(new(Prints, effect, at, turn, numbers, reached));
        return Prints[^1];
    }

    /// <summary>Things that stand there, and looks that hang on a body, until each is taken away again.</summary>
    internal sealed class Thing(List<Thing> all, string name, WorldPosition at, EntityId on) : IDisposable
    {
        internal string Name => name;
        internal WorldPosition At => at;
        internal EntityId On => on;
        public void Dispose() => Assert.True(all.Remove(this), $"{name} was taken away twice");
    }

    internal List<Thing> Things { get; } = [];
    internal List<Thing> Carried { get; } = [];
    internal bool HasThings = true, HasLooks = true;
    internal List<(string Effect, WorldPosition At, double Much)> Bursted { get; } = [];

    public IDisposable? Stands(string thing, WorldPosition at, Quaternion turn)
    {
        if (!HasThings) return null;
        Things.Add(new(Things, thing, at, EntityId.None));
        return Things[^1];
    }

    public IDisposable? Holds(EntityId body, string look)
    {
        IsOurs(body);
        if (!HasLooks) return null;
        Carried.Add(new(Carried, look, default, body));
        return Carried[^1];
    }

    public void Bursts(string effect, WorldPosition at, double much) => Bursted.Add((effect, at, much));

    /// <summary>Where a leap comes down the ground is so many metres higher than where it began.</summary>
    internal double Rises;
    /// <summary>Seconds a body moves in one step (<see cref="SaddleTick.Moved"/>).</summary>
    internal double Moves = 1.0 / 30;

    public LeapAnswer Leap(EntityId body, in ProwlOrder order)
    {
        Assert.Contains(body, Bodies);
        if (Refuses) return LeapAnswer.Refused;
        Leaps.Add((body, order));
        var step = Moves;
        var at = World.Places[body];
        var up = at.Y + order.Velocity.Y * step;
        var down = up <= Rises && order.Velocity.Y <= 0;
        (World.Places[body], World.Yaws[body]) = (new(at.X + order.Velocity.X * step, down ? 0 : up, at.Z + order.Velocity.Z * step), order.Yaw);
        _orders.Remove(body);
        return down ? LeapAnswer.Grounded : LeapAnswer.Airborne;
    }

    /// <summary>What the mod asks in the game about each hit an animal has to do with (<see cref="WildHerds.Counts"/>). Null: a blow is left as it is.</summary>
    internal Func<EntityId, EntityId, double>? Counts;

    /// <summary>The share of a hit that is left once our handler has seen it. As Kiln does, it is handed every hit that a guarded body takes or deals.</summary>
    internal double Left(EntityId target, EntityId dealer, EntityId by) =>
        Counts is { } counts && (Guarded.Contains(target) || Guarded.Contains(dealer)) ? LiveWild.Share(Guarded, target, new(dealer, by), counts) : 1;

    /// <summary>Both ways: every blow of this animal has done harm, one of them just so much; and of somebody's blow at it so much counts.</summary>
    internal void BlowsCountBothWays(EntityId body, EntityId by, double harm, double takes)
    {
        Assert.NotNull(Counts);
        Assert.Contains(body, Guarded);
        Assert.Contains(Harmed, blow => blow.Share == harm);
        Assert.All(Harmed, blow => Assert.True(blow.Share > 0, "a blow of its own that does nothing"));
        Assert.Equal(takes, Left(body, by, by));
        // Nobody's hit on it is an enemy's, and does nothing.
        Assert.Equal(0, Left(body, new(4711), EntityId.None));
        // And one of somebody's summons, which the game puts down to them.
        Assert.Equal(0, LiveWild.Share(Guarded, body, new(new(4712), by, Faction.PlayerAlly), Counts));
    }

    public void Harm(EntityId player, EntityId body, double share, double leaves) => Harmed.Add((player, share * Left(player, body, EntityId.None), leaves));
    public void Strike(EntityId player, EntityId body, double share, double leaves) => Harmed.Add((player, share * Left(player, body, EntityId.None), leaves));

    /// <summary>The air of each body that has asked for it. A seat on one of them has the same.</summary>
    internal Dictionary<EntityId, FakeSky> Skies { get; } = [];
    internal bool HasWings = true;
    public IFlightHost? Wings(EntityId body)
    {
        IsOurs(body);
        if (!HasWings) return null;
        if (!Skies.TryGetValue(body, out var sky)) World.Sky = Skies[body] = sky = new FakeSky(World, body) { Tells = true };
        return sky;
    }

    /// <summary>With this one that is won in the air goes into a real stable at once.</summary>
    internal Func<EntityId, WildHorse, Guid?>? Stalls;
    /// <summary>Those that were won up there, and the number each got.</summary>
    internal List<(EntityId Player, WildHorse Horse, Guid Id)> Won { get; } = [];
    public Guid? Wins(EntityId player, WildHorse horse)
    {
        if ((Stalls is { } stalls ? stalls(player, horse) : Room.Ok ? Guid.NewGuid() : null) is not { } id) return null;
        Won.Add((player, horse, id));
        return id;
    }

    /// <summary>What the game does between two steps of the server.</summary>
    internal void Obey(double seconds)
    {
        foreach (var (body, step) in _orders)
        {
            if (!Bodies.Contains(body)) continue;
            var at = Flat.Of(World.Places[body]).Along(step.Way, step.Speed * seconds);
            (World.Places[body], World.Yaws[body]) = (new(at.X, 0, at.Z), step.Yaw);
        }
        _orders.Clear();
        foreach (var (body, sky) in Skies)
            if (sky.Has && !World.Gone.Contains(body)) sky.Step(seconds);
    }

    /// <summary>What the mod still holds of any horse or player.</summary>
    internal int Held => World.Held + Hands.Count(h => !h.Disposed) + OnFoot.Count(p => !p.Over);
}
