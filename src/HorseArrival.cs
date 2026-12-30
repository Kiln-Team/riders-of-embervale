// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal enum Probe { Yes, No, Later }

internal interface IArrivalHost
{
    EntityTransform? TransformOf(EntityId entity);
    /// <summary>The ground under a point, at most <paramref name="down"/> metres below it.</summary>
    (Probe Found, WorldPosition At) Ground(WorldPosition from, double down);
    /// <summary>Nothing solid between two points.</summary>
    Probe Clear(WorldPosition from, WorldPosition to);
    bool DeepWater(WorldPosition at);
    /// <summary>Whether this ground is tar, which swallows whoever stands on it.</summary>
    bool InTar(WorldPosition ground) => false;
    /// <summary>Whether <paramref name="owner"/> is the only nearby player whose mount of <paramref name="livery"/> could be being made at <paramref name="made"/>.</summary>
    bool OnlyBodyOf(EntityId owner, string livery, WorldPosition made) => true;
    void Move(EntityId horse, WorldPosition at, double yawDegrees);
    /// <summary>Lets the horse run faster than it follows, with the gallop to go with it. Disposing gives both back.</summary>
    IDisposable? Hurry(EntityId horse);
    EntityId RiderOf(EntityId horse);
    Task NextStep();
}

/// <summary>
/// The horse comes at a gallop. Kiln.Pets makes a body two to four metres from its owner; a called horse is moved to a place some twenty
/// metres off in the step it is made, before anybody saw it, and runs in from there. One that is out but far away comes as a new body too.
/// Without a good place it stays where Kiln.Pets put it.
/// </summary>
internal sealed class HorseArrival(IArrivalHost host, Logger log)
{
    internal const double Distance = 22, Nearest = 16;
    internal const double HeightDifference = 5;
    /// <summary>From here it comes at its own pace.</summary>
    internal const double There = 9;
    internal const double LongestRun = 10;
    /// <summary>A new body stands beside its owner and is moved off some steps later: this long it may still be there.</summary>
    internal const double MovedWithin = 2;
    /// <summary>The way in is looked at this often, and may rise or fall this much from one look to the next.</summary>
    internal const double Stride = 2.5, Climb = 2;
    /// <summary>Questions the server may put off to the next step, in all.</summary>
    internal const int Patience = 40;

    // Degrees from where the owner looks: first well inside their view, for they should see it break out of the embers. Straight ahead
    // comes last, because there they would run into each other.
    private static readonly double[] Turns = [35, -35, 50, -50, 20, -20, 70, -70, 100, -100, 130, -130, 180, 0];

    /// <param name="Yaw">The way it faces; null: to its owner.</param>
    /// <param name="Runs">It was announced and comes running. Else it stands there.</param>
    private readonly record struct Expected(string Livery, WorldPosition At, double? Yaw, bool Runs);
    private sealed class Run(EntityId owner, IDisposable? hurry)
    {
        internal EntityId Owner { get; } = owner;
        internal IDisposable? Hurry { get; } = hurry;
        internal double Seconds;
        internal bool SeenAway;
    }

    private readonly Dictionary<EntityId, Expected> _expected = [];
    private readonly Dictionary<EntityId, Run> _runs = [];
    private readonly List<(double Due, TaskCompletionSource<bool> Done)> _announced = [];
    private double _now;

    internal int Running => _runs.Count;
    /// <summary>It was called and runs up.</summary>
    internal bool Comes(EntityId horse) => _runs.ContainsKey(horse);
    internal int Waiting => _expected.Count;

    /// <summary>The player's next body stands at <paramref name="at"/>, or runs in from a place looked for now. False when there is none.</summary>
    internal async Task<bool> Expect(EntityId player, string livery, WorldPosition? at, double? yaw = null)
    {
        _expected.Remove(player);
        if (at is { } there) _expected[player] = new(livery, there, yaw, Runs: false);
        else if (await Announce(player, Mounts.Of(livery)) is { } far) _expected[player] = new(livery, far.At, far.Yaw, Runs: true);
        else if (await Aside(player, Mounts.Of(livery)) is { } dry) _expected[player] = new(livery, dry, null, Runs: false);
        else return false;
        return true;
    }

    /// <summary>Kiln.Pets makes a body within these metres of its owner and knows no tar: with some of it there we look for a place around them ourselves.</summary>
    private static readonly double[] Beside = [3, 5.5];
    private static readonly double[] Sides = [0, 45, -45, 90, -90, 135, -135, 180];

    /// <summary>Firm ground beside somebody at the edge of a tar pit, where there was none to come running over. Null: there is no tar beside them.</summary>
    private async Task<WorldPosition?> Aside(EntityId player, Mount mount)
    {
        var (patience, tar) = (Patience, false);
        foreach (var distance in Beside)
        {
            WorldPosition? dry = null;
            foreach (var turn in Sides)
                while (true)
                {
                    if (host.TransformOf(player) is not { } owner) return null;
                    var yaw = (owner.YawDegrees + turn) * Math.PI / 180;
                    var from = new WorldPosition(owner.Position.X + Math.Sin(yaw) * distance, owner.Position.Y + Climb, owner.Position.Z + Math.Cos(yaw) * distance);
                    var (found, place) = host.Ground(from, 2 * Climb);
                    if (found == Probe.Yes && host.InTar(place)) (tar, found) = (true, Probe.No);
                    if (found == Probe.Yes && dry is null && !host.DeepWater(place))
                    {
                        found = host.Clear(place with { Y = place.Y + 0.4 }, place with { Y = place.Y + mount.Headroom });
                        if (found == Probe.Yes) dry = place;
                    }
                    if (found != Probe.Later) break;
                    // The game says nothing more, but some tar has been seen: their own place then, not the one Kiln.Pets takes.
                    if (--patience <= 0) return tar ? host.TransformOf(player)?.Position : null;
                    await host.NextStep();
                }
            if (tar && dry is not null) return dry;
        }
        // Their own place is firm, or nothing would have been called (LiveWorld.RoomFor).
        return tar ? host.TransformOf(player)?.Position : null;
    }

    /// <summary>Finds a place and says so a moment before the horse is there; null when it has to do without.</summary>
    private async Task<(WorldPosition At, double Yaw)?> Announce(EntityId player, Mount mount)
    {
        if (await FindPlace(player, mount) is not { } at || host.TransformOf(player) is not { } owner) return null;
        var yaw = Heading(at, owner.Position);
        HorseEvents.RaiseArriving(player, at, yaw, log);
        var moment = new TaskCompletionSource<bool>();
        _announced.Add((_now + HorseEvents.ArrivalLead, moment));
        if (!await moment.Task) return null;
        // Its owner can have left meanwhile, or have been taken to the other end of the world.
        return host.TransformOf(player) is { } now && now.Position.DistanceTo(at) <= 2 * Distance ? (at, yaw) : null;
    }

    internal void Forget(EntityId player) => _expected.Remove(player);

    /// <summary>A pet's body of ours was made at <paramref name="made"/>. It belongs to the expecting owner who stands there, when only one could own it.</summary>
    /// <returns>Whose horse it is; none when nobody waits for one here or another nearby player could own it.</returns>
    internal EntityId Made(EntityId horse, string livery, WorldPosition made)
    {
        EntityId owner = default;
        foreach (var (player, expected) in _expected)
        {
            if (expected.Livery != livery || host.TransformOf(player) is not { } t || t.Position.DistanceTo(made) > 8.0) continue;
            if (!owner.IsNone) return EntityId.None;
            owner = player;
        }
        if (owner.IsNone || !host.OnlyBodyOf(owner, livery, made) || !_expected.Remove(owner, out var mine)) return EntityId.None;
        Place(owner, horse, mine);
        return owner;
    }

    /// <summary>Kiln.Pets has named whose body this is. Places it now if its arrival waited on that.</summary>
    internal void Arrived(EntityId owner, EntityId horse, string livery)
    {
        if (owner.IsNone || horse.IsNone || !_expected.TryGetValue(owner, out var mine) || mine.Livery != livery) return;
        _expected.Remove(owner);
        Place(owner, horse, mine);
    }

    private void Place(EntityId owner, EntityId horse, Expected mine)
    {
        host.Move(horse, mine.At, mine.Yaw ?? (host.TransformOf(owner) is { } t ? Heading(mine.At, t.Position) : 0));
        if (!mine.Runs) return;
        Finish(horse);
        _runs[horse] = new Run(owner, host.Hurry(horse));
    }

    internal void Tick(double seconds)
    {
        _now += seconds;
        for (var i = _announced.Count - 1; i >= 0; i--)
            if (_announced[i] is var (due, done) && due <= _now)
            {
                _announced.RemoveAt(i);
                done.SetResult(true);
            }
        foreach (var (horse, run) in _runs.ToArray())
        {
            run.Seconds += seconds;
            if (run.Seconds < LongestRun && host.RiderOf(horse).IsNone && host.TransformOf(run.Owner) is { } owner)
            {
                var away = host.TransformOf(horse) is { } body && owner.Position.DistanceTo(body.Position) > There;
                run.SeenAway |= away;
                if (away || !run.SeenAway && run.Seconds < MovedWithin) continue;
            }
            Finish(horse);
        }
    }

    /// <summary>The horse runs no more: it arrived, was mounted, or is gone.</summary>
    internal void Finish(EntityId horse)
    {
        if (_runs.Remove(horse, out var run) && run.Hurry is { } hurry) SaddleCoordinator.Quietly(hurry.Dispose);
    }

    internal void Reset()
    {
        foreach (var horse in _runs.Keys.ToArray()) Finish(horse);
        _expected.Clear();
        var waiting = _announced.ToArray();
        _announced.Clear();
        foreach (var (_, done) in waiting) done.SetResult(false);
    }

    /// <summary>Open ground some way off that the owner can see: a horse that finds no way in is worse than one that stands there.</summary>
    internal async Task<WorldPosition?> FindPlace(EntityId player, Mount mount)
    {
        var patience = Patience;
        foreach (var distance in (double[])[Distance, Nearest])
            foreach (var turn in Turns)
            {
                while (true)
                {
                    if (host.TransformOf(player) is not { } owner) return null;
                    var answer = Try(owner, mount, turn, distance, out var place);
                    if (answer == Probe.Yes) return place;
                    if (answer == Probe.No) break;
                    if (--patience <= 0) return null;
                    await host.NextStep();
                }
            }
        return null;
    }

    private Probe Try(EntityTransform owner, Mount mount, double turn, double distance, out WorldPosition place)
    {
        var yaw = (owner.YawDegrees + turn) * Math.PI / 180;
        var feet = owner.Position;
        var above = new WorldPosition(feet.X + Math.Sin(yaw) * distance, feet.Y + HeightDifference + 1, feet.Z + Math.Cos(yaw) * distance);
        (var found, place) = host.Ground(above, 2 * HeightDifference + 1);
        if (found != Probe.Yes) return found;
        if (host.InTar(place) || host.DeepWater(place)) return Probe.No;
        var headroom = host.Clear(place with { Y = place.Y + 0.4 }, place with { Y = place.Y + mount.Headroom });
        if (headroom != Probe.Yes) return headroom;
        var sight = host.Clear(place with { Y = place.Y + 1.6 }, feet with { Y = feet.Y + 1.6 });
        return sight == Probe.Yes ? Way(place, feet) : sight;
    }

    /// <summary>It comes on foot: ground all the way, no step it can't take, no deep water and no tar.</summary>
    private Probe Way(WorldPosition from, WorldPosition to)
    {
        double x = to.X - from.X, z = to.Z - from.Z, length = Math.Sqrt(x * x + z * z);
        var at = from;
        for (var gone = Stride; gone < length; gone += Stride)
        {
            var part = gone / length;
            (var found, at) = host.Ground(new WorldPosition(from.X + x * part, at.Y + Climb, from.Z + z * part), 2 * Climb);
            if (found != Probe.Yes) return found;
            if (host.InTar(at) || host.DeepWater(at)) return Probe.No;
        }
        return Math.Abs(to.Y - at.Y) <= Climb ? Probe.Yes : Probe.No;
    }

    private static double Heading(WorldPosition from, WorldPosition to) => Math.Atan2(to.X - from.X, to.Z - from.Z) * 180 / Math.PI;
}
