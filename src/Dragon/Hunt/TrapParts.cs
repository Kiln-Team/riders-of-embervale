// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What a trap is made of: things of its own (content/dragon-trap.json, made by art/trap/wire.py), each with its model in the size it has there, so nobody has to ask the game how large they are. Outside a base the game
/// keeps none of them, so after a restart no trap stands there half finished; where somebody has built one round it, the old pieces go before the new ones come.
/// </summary>
/// <remarks>Of post and core there are two, for they lean and hang towards each other. The first of each pair belongs on that side of the net which <see cref="Side"/> calls so.</remarks>
internal sealed class TrapParts(Logger log)
{
    internal const string Net = "kiln-warhorse.trap-net", Lying = "kiln-warhorse.trap-net-lies", Bait = "kiln-warhorse.trap-bait";
    internal static readonly string[] Posts = ["kiln-warhorse.trap-post-b", "kiln-warhorse.trap-post-a"];
    /// <summary>What holds the net's ropes: a core in its claws, one on each post. Whoever breaks one throws the net. They are the straw doll for practice that players build, with another look: it has health, so the game says
    /// when somebody has hit it; it says nothing about a target without any, nor about other things from the menu.</summary>
    internal static readonly string[] Cores = ["kiln-warhorse.trap-core-b", "kiln-warhorse.trap-core-a"];
    internal static IEnumerable<string> All => [Net, Lying, Bait, .. Posts, .. Posts.Select(TrapMoves.SolidOf), .. Cores, HarpoonPlay.Solid];
    /// <summary>Metres, as in the sculpt (art/trap): the middle of a core is so far beyond the middle of its post's foot, and so high over it.</summary>
    internal const float KnotBeyond = 1.4436f, KnotHigh = 2.62f, KnotWide = 0.45f;
    /// <summary>How high the stake with the bait is.</summary>
    internal const float BaitHigh = 2.9f;

    /// <summary>What stands there of a trap, and until when it counts as ours after it was taken away: it may still be there when the next one is laid. Later its number is somebody else's.</summary>
    private readonly Dictionary<EntityId, (OurThing Thing, long Until)> _ours = [];
    private const long GoneIn = 10_000;

    internal bool Ours(EntityId thing) => _ours.TryGetValue(thing, out var mine) && mine.Until > Environment.TickCount64;

    /// <summary>What was put there under this number is gone, and another thing has it, or nothing.</summary>
    internal bool IsAnothers(EntityId thing) => !_ours.TryGetValue(thing, out var mine) || mine.Thing.IsAnothers();

    internal EntityId Put(string name, WorldPosition at, Quaternion turned, float? scale, EntityId by)
    {
        // Nobody gets anything for taking it apart, and nothing of it is written down for undoing.
        try
        {
            var thing = Build.PlaceProp(name, at, turned, uint.MaxValue, new BuildOptions { Journal = false, Actor = by, Scale = scale, Label = "a trap for a dragon" });
            if (!thing.IsNone) _ours[thing] = (OurThing.Of(thing, at), long.MaxValue);
            return thing;
        }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or ArgumentException or InvalidOperationException)
        {
            log.Warn($"The hunt: {name} can't be put there: {e.Message}");
            return EntityId.None;
        }
    }

    internal void Remove(EntityId thing)
    {
        foreach (var gone in _ours.Where(o => o.Value.Until <= Environment.TickCount64).Select(o => o.Key).ToArray()) _ours.Remove(gone);
        if (!_ours.TryGetValue(thing, out var mine)) return;
        _ours[thing] = mine with { Until = Environment.TickCount64 + GoneIn };
        try { mine.Thing.Goes(); }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { log.Warn($"The hunt: a piece of a trap is still there: {e.Message}"); }
    }

    /// <summary>Before a trap is set up: what the world has saved of one that stood there.</summary>
    internal void Clears(WorldPosition about)
    {
        if (OurThing.Clears(about, HuntNumbers.PostsBehind + HuntNumbers.PostsApart / 2, static kind => All.Contains(kind), _ours.ContainsKey) is > 0 and var left) log.Info($"The hunt: {left} pieces of an old trap were still there, and are gone now.");
    }

    internal void Warn(string line) => log.Warn($"The hunt: {line}");
    private readonly HashSet<string> _said = [];
    internal void Once(string about, string line)
    {
        if (_said.Add(about)) Warn(line);
    }
    internal Logger Log => log;

    // ----------------------------------------------------------------------------------------------------- where they go

    /// <summary>One piece of a trap: how it is turned, how large, and where its own origin comes to.</summary>
    internal readonly record struct Piece(string Name, WorldPosition At, Quaternion Turned, float Scale = 1);

    private static Vector3 Off(WorldPosition from, WorldPosition at) => new((float)(at.X - from.X), (float)(at.Y - from.Y), (float)(at.Z - from.Z));
    private static WorldPosition On(WorldPosition from, Vector3 off) => new(from.X + off.X, from.Y + off.Y, from.Z + off.Z);

    /// <summary>All models look the way she does, z ahead.</summary>
    internal static Quaternion Looks(Vector3 ahead) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(ahead.X, ahead.Z));
    /// <summary>And their x is this way.</summary>
    internal static Vector3 Side(Vector3 ahead) => new(ahead.Z, 0, -ahead.X);
    /// <summary>Which of a pair belongs to that post: 0 for the one at x, 1 for the other.</summary>
    private static int Which(WorldPosition foot, WorldPosition other, Vector3 ahead) => Vector3.Dot(Off(other, foot), Side(ahead)) >= 0 ? 0 : 1;

    /// <summary>A post on its ground. What it stands on may be a slope: its foot goes deep enough.</summary>
    internal static Piece PostAt(WorldPosition foot, WorldPosition other, Vector3 ahead) => new(Posts[Which(foot, other, ahead)], foot, Looks(ahead));

    /// <summary>Its core, chained to an arm of the post's foot: it goes with the post, whatever the ground under it does.</summary>
    internal static Piece CoreAt(WorldPosition foot, WorldPosition other, Vector3 ahead)
    {
        var which = Which(foot, other, ahead);
        return new(Cores[which], On(foot, Side(ahead) * (which == 0 ? KnotBeyond : -KnotBeyond) + Vector3.UnitY * KnotHigh), Looks(ahead));
    }

    /// <summary>The stake: its bait looks where she looks.</summary>
    internal static Piece BaitAt(WorldPosition at, Vector3 ahead) => new(Bait, at, Looks(ahead));

    /// <summary>The net between the tops of two posts. Where one of them stands higher the net hangs askew, and it is a little larger, for the way from one to the other is longer then.</summary>
    internal static Piece Hangs(WorldPosition foot, WorldPosition other, Vector3 ahead)
    {
        var (one, two) = Which(foot, other, ahead) == 0 ? (foot, other) : (other, foot);
        var across = Off(two, one);
        var (scale, askew) = (across.Length() / HuntNumbers.PostsApart, MathF.Atan2(across.Y, Vector3.Dot(across, Side(ahead))));
        var turned = Quaternion.Normalize(Looks(ahead) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, askew));
        // It is held up there, not at the ground.
        return new(Net, On(two, across / 2 + Vector3.UnitY * HuntNumbers.PostsHigh - Vector3.Transform(Vector3.UnitY * (HuntNumbers.PostsHigh * scale), turned)), turned, scale);
    }

    /// <summary>The net on the ground, as even or as steep as that is there.</summary>
    /// <param name="ground">The height of the ground at a place; null: nobody can tell.</param>
    internal static Piece Lies(WorldPosition middle, Vector3 ahead, float scale, Func<WorldPosition, double?> ground)
    {
        const float far = 4;
        float Up(Vector3 way) => ground(On(middle, way + Vector3.UnitY * 8)) is { } high ? (float)(high - middle.Y) : 0;
        var side = Side(ahead);
        var (z, x) = (ahead * (2 * far) + Vector3.UnitY * (Up(ahead * far) - Up(-ahead * far)), side * (2 * far) + Vector3.UnitY * (Up(side * far) - Up(-side * far)));
        return new(Lying, On(middle, Vector3.UnitY * 0.03f), Over(z, x), scale);
    }

    /// <summary>The net in the air: that edge of it which is ahead is higher, for that is the way it is thrown.</summary>
    internal static Piece Flies(WorldPosition middle, Vector3 ahead) => new(Lying, middle, Over(ahead + Vector3.UnitY * 0.7f, Side(ahead)), 1);

    /// <summary>Turned so that its z goes along the one and its x, as far as it can, along the other.</summary>
    private static Quaternion Over(Vector3 z, Vector3 x)
    {
        z = Vector3.Normalize(z);
        var y = Vector3.Normalize(Vector3.Cross(z, x));
        x = Vector3.Cross(y, z);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1)));
    }
}

/// <summary>One trap as it stands in the world. As long as nothing happens it is still things; what of it moves is <see cref="TrapPlay"/>'s, and where that can't be had the still things show all of it.</summary>
internal sealed class TrapInTheWorld
{
    private readonly TrapParts parts;
    private readonly HuntTrap trap;
    private readonly EntityId by;
    private readonly Func<WorldPosition, double?> ground;
    private readonly Action<EntityId> cut;
    private readonly LiveTrapMoves _moves;
    private readonly TrapPlay _play;

    internal TrapInTheWorld(TrapParts parts, HuntTrap trap, EntityId by, Func<WorldPosition, double?> ground, Action<EntityId> cut, bool fallen = false)
    {
        (this.parts, this.trap, this.by, this.ground, this.cut, _thrown) = (parts, trap, by, ground, cut, fallen);
        _moves = new(parts, trap, by, ground, NetGoes, () => Goes(_posts), Stays, LiesAtOnce);
        _play = new(_moves);
    }

    private readonly List<EntityId> _posts = [], _cores = [], _net = [];
    private EntityId _bait, _broken;
    private IDisposable? _hits;
    private bool _placed, _fails, _thrown, _comes, _gone;

    /// <summary>The harpoon throwers at its posts. Null: it has none.</summary>
    internal LiveHarpoons? Harpoons { get; set; }
    /// <summary>The post that moves leans so. Nothing, as long as only the still one stands there.</summary>
    internal void Leans(string post, Quaternion turn) => _moves.Leans(post, turn);

    /// <summary>None as long as it isn't there, and once it is eaten.</summary>
    internal EntityId Bait => _bait.IsNone || parts.IsAnothers(_bait) ? EntityId.None : _bait;
    /// <summary>The core at the first post, as long as the net hangs.</summary>
    internal EntityId Core => _thrown || _cores.Count == 0 ? EntityId.None : _cores[0];

    /// <returns>Null: it can't stand there.</returns>
    internal bool? Builds()
    {
        if (_fails) return null;
        if (_placed) return true;
        _placed = true;
        parts.Clears(trap.Bait);
        PostsStay();
        if (!_thrown) foreach (var (foot, other) in Feet) _cores.Add(Put(TrapParts.CoreAt(foot, other, trap.Ahead)));
        _bait = Put(TrapParts.BaitAt(trap.Bait, trap.Ahead));
        if (_thrown) Still(HuntNet.OnTheGround);
        else Net(HuntNet.Hangs);
        _fails |= _bait.IsNone || _posts.Concat(_cores).Any(p => p.IsNone) || _net.Count == 0;
        if (_fails) return null;
        Guards();
        return true;
    }

    /// <summary>Hears who hits what stands there now.</summary>
    private void Guards()
    {
        _hits?.Dispose();
        _hits = null;
        EntityId[] there = [.. _posts.Concat(_cores).Append(_bait).Where(thing => !thing.IsNone)];
        if (there.Length == 0) return;
        // None of it is there to be broken as long as it stands: three arrows that missed the core would fell its post (a lab, 23 December). What is gone already isn't kept whole: its number may be a creature's by now, or that of something a player has built.
        _hits = Events.On<EntityHurtEvent>(e =>
        {
            var core = _cores.Contains(e.Target);
            if (!core && e.Target != _bait && !_posts.Contains(e.Target) || parts.IsAnothers(e.Target)) return;
            e.Cancel();
            var who = e.OwnerPlayer.IsNone ? e.Attacker : e.OwnerPlayer;
            if (!core || _thrown || !who.IsPlayer) return;
            _broken = e.Target;
            cut(who);
        }, EventFilter.ForEntities(there));
    }

    internal void Net(HuntNet net)
    {
        if (net != HuntNet.Hangs) Throws();
        if (_play.Does(net)) return;
        if (net == HuntNet.OnTheGround)
        {
            LiesAtOnce();
            return;
        }
        Still(net);
        // Seconds of her clips: the still ones only know the moments in which it falls and has burst.
        if (net == HuntNet.Falls) _moves.Flings(NetLooks.Falls);
        else if (net is HuntNet.Burst or HuntNet.Slips) _moves.Flings(NetLooks.Tears, net == HuntNet.Burst ? 0 : 2, NetLooks.Beaten);
    }

    /// <summary>A net that can't move doesn't fall: it is down, and its bars have dug in already, a second after it was let go.</summary>
    private void LiesAtOnce()
    {
        Still(HuntNet.OnTheGround);
        _moves.Flings(NetLooks.Falls, 1, 1);
    }

    /// <summary>A dragon comes to it, or is here already: whatever will move of it has to be there before anybody shoots.</summary>
    internal EntityId Dragon
    {
        set
        {
            _moves.Dragon = value;
            _comes = true;
        }
    }

    /// <summary>In every step of the game, also after it was taken away: until it <see cref="Rests"/>.</summary>
    internal void Step(double seconds)
    {
        if (_comes && _placed && !_fails && !_gone) _play.Comes();
        _moves.Step(seconds);
        _play.Step(seconds);
        if (_placed && !_fails || _gone) Harpoons?.Step(seconds);
    }

    /// <summary>It stands there, and that is so near to its bait.</summary>
    internal bool Stands(WorldPosition near, double within) => _placed && !_gone && Flat.Of(near).To(Flat.Of(trap.Bait)) < within;

    /// <summary>Taken away, and the dragon has her own look again.</summary>
    internal bool Rests => _gone && _play.Rests && Harpoons is not { Rests: false };

    private IEnumerable<(WorldPosition Foot, WorldPosition Other)> Feet => [(trap.Posts[0], trap.Posts[1]), (trap.Posts[1], trap.Posts[0])];

    /// <summary>The posts one sees, as long as none that move have taken their place.</summary>
    private void PostsStay()
    {
        if (_posts.Count > 0 || _gone) return;
        foreach (var (foot, other) in Feet) _posts.Add(Put(TrapParts.PostAt(foot, other, trap.Ahead)));
    }

    /// <summary>What moved of it is gone: whatever had made way for that is there again, and is guarded as before.</summary>
    private void Stays(HuntNet net)
    {
        if (_gone) return;
        PostsStay();
        if (net != HuntNet.OnHer && _net.Count == 0) Still(net);
        Guards();
    }

    private void Goes(List<EntityId> pieces)
    {
        foreach (var piece in pieces) parts.Remove(piece);
        pieces.Clear();
    }

    private void NetGoes() => Goes(_net);

    private void Still(HuntNet net)
    {
        NetGoes();
        foreach (var piece in Places(net))
            if (Put(piece) is { IsNone: false } there) _net.Add(there);
    }

    /// <summary>Where nothing of it can move: it lies on the ground round her feet, and in two pieces when it has burst.</summary>
    private IEnumerable<TrapParts.Piece> Places(HuntNet net)
    {
        var lies = Off(trap.Bait, -trap.Ahead * HuntNumbers.StandsBehind, trap.Ground);
        switch (net)
        {
            case HuntNet.Hangs:
                yield return TrapParts.Hangs(trap.Posts[0], trap.Posts[1], trap.Ahead);
                break;
            case HuntNet.Falls:
                yield return TrapParts.Flies(new((trap.Net.X + lies.X) / 2, (trap.Net.Y + lies.Y) / 2 + 1, (trap.Net.Z + lies.Z) / 2), trap.Ahead);
                break;
            case HuntNet.Burst or HuntNet.Slips:
                foreach (var way in new[] { 1, -1 })
                {
                    var there = Off(lies, TrapParts.Side(trap.Ahead) * (way * 12 * DragonNumbers.MadeAt), 0);
                    yield return TrapParts.Lies(there with { Y = ground(there with { Y = there.Y + 8 }) ?? there.Y }, Vector3.Transform(trap.Ahead, HuntWay.Level(way * 35)), 0.5f, ground);
                }
                break;
            default:
                yield return TrapParts.Lies(lies, trap.Ahead, 1, ground);
                break;
        }
    }

    private static WorldPosition Off(WorldPosition from, Vector3 off, float up) => new(from.X + off.X, from.Y + off.Y + up, from.Z + off.Z);

    internal void BaitIsEaten()
    {
        parts.Remove(_bait);
        _bait = EntityId.None;
    }

    /// <summary>The core that somebody broke is gone. The other one still hangs there, and nothing comes of it any more.</summary>
    private void Throws()
    {
        _thrown = true;
        if (_broken.IsNone) return;
        var (foot, other) = Feet.ElementAt(_cores.IndexOf(_broken));
        _moves.Bursts(TrapParts.CoreAt(foot, other, trap.Ahead).At);
        _cores.Remove(_broken);
        parts.Remove(_broken);
        _broken = EntityId.None;
    }

    internal void Remove()
    {
        _gone = true;
        _hits?.Dispose();
        _hits = null;
        Harpoons?.Ends();
        _play.Ends();
        _moves.Ends();
        BaitIsEaten();
        Goes(_net);
        Goes(_cores);
        Goes(_posts);
    }

    private EntityId Put(TrapParts.Piece piece) => parts.Put(piece.Name, piece.At, piece.Turned, piece.Scale == 1 ? null : piece.Scale, by);
}
