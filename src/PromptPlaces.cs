// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>The two places on an animal where a prompt may be, one for each side: X right, Y up, Z ahead of its feet, in metres of one as big as it is made.</summary>
internal readonly record struct PromptSpots(Vector3 Left, Vector3 Right)
{
    /// <summary>Beside the saddle, so far from the middle of its back.</summary>
    private const float Aside = 0.35f;
    /// <summary>Beside a dragon's neck, so high over the ground she lies on: in front of whoever stands where one gets on her.</summary>
    internal const float AtHerNeck = 1;
    /// <summary>Metres the other side has to be nearer before the prompt goes over to it: whoever stands right in front of the animal doesn't make it jump.</summary>
    private const float Stays = 0.15f;

    /// <summary>To get on: at the saddle.</summary>
    internal static PromptSpots Of(Mount mount) => Of(mount, PromptPart.Saddle);

    /// <summary>Where the prompt of this part of the animal is drawn.</summary>
    internal static PromptSpots Of(Mount mount, PromptPart part)
    {
        var seat = mount.Times.Seat.Position;
        return part switch
        {
            PromptPart.Muzzle => Beside((mount.Wild ?? Mounts.Default.Wild)?.OffersAt ?? seat with { X = Aside }),
            // What the fox has forgotten in the snow.
            PromptPart.Tail => Beside(new(0.15f, 1.4f, -1.2f)),
            // It is on its side, and its flank half as high as its back was.
            PromptPart.Lying => Beside(seat with { X = Aside, Y = Math.Max(0.6f, seat.Y / 2) }),
            PromptPart.Low when mount.Wild?.Plays?.Low is { } low => new(low with { X = low.X - Aside }, low with { X = low.X + Aside }),
            _ => Beside(seat with { X = Aside }),
        };
    }

    private static PromptSpots Beside(Vector3 right) => new(right with { X = -right.X }, right);

    /// <summary>Where the walk to her ends, on either side.</summary>
    internal static readonly PromptSpots Dragon = new(BesideHer(MountSide.Left), BesideHer(MountSide.Right));
    private static Vector3 BesideHer(MountSide side) => ClimbsOnWay.Stand(side) is var at ? new(at.X, AtHerNeck, at.Y) : default;

    /// <summary>Where the prompt belongs, in the world as seen from the animal's own place.</summary>
    /// <param name="turn">How the animal is drawn, and <paramref name="scale"/> how large.</param>
    /// <param name="player">Where the player at this screen stands, from there too; null: nobody knows, and it is on the near side.</param>
    /// <param name="now">Where it is now.</param>
    internal Vector3 For(Quaternion turn, Vector3 scale, Vector3? player, Vector3 now)
    {
        var (left, right) = (Vector3.Transform(Left * scale, turn), Vector3.Transform(Right * scale, turn));
        if (player is not { } at) return left;
        var stays = Along(now, right) < Along(now, left) ? -Stays : Stays;
        return Along(at, left) - Along(at, right) > stays ? right : left;
    }

    /// <summary>Along the ground.</summary>
    private static float Along(Vector3 from, Vector3 to) => new Vector2(to.X - from.X, to.Z - from.Z).Length();
}

/// <summary>
/// The part on a player's own game: the prompt of an animal is at that part of it that it is about, on the side the player stands: to get on at the saddle, to feed it at its muzzle; and at a dragon beside her neck. Left alone, the game shows it over the
/// animal's own middle at a bit more than half its height: in the belly of a horse, and between a dragon's wings.
/// Every creature has its own note of where its prompt goes, and nothing in the game ever changes it. This screen writes its own there, in every picture, from where the animal is drawn in it.
/// Which side somebody gets on from is the server's to say (<see cref="Sides.Of"/>), and it goes by the nearer one as well.
/// Where this can't be, the prompt stays in the middle, and works all the same.
/// </summary>
/// <param name="mountOf">Which animal it is, any thread; null: none of ours, or nobody knows yet.</param>
/// <param name="isDragon">Whether it is a dragon, any thread.</param>
/// <param name="partOf">Which part of the animal the prompt is about that this player has just now, any thread; null: they have none.</param>
internal sealed class PromptPlaces(Logger log, Func<EntityId, Mount?> mountOf, Func<EntityId, bool> isDragon, Func<EntityId, PromptPart?> partOf)
{
    internal const string Capability = "systems.wraps.client", Program = "ui_possible_interactions", Component = "UiOffsets", Drawn = "RenderTransform";
    private const double TriesAgain = 1;
    /// <summary>What it may be off, in metres. An animal that stands still costs nothing.</summary>
    private const float Good = 0.01f;

    /// <summary>The game's component UiOffsets: where a creature's health bar goes, and where its prompt does. Each is a place on the creature, one beside it in the world, and a turn.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Offsets
    {
        internal Vector3 BarOnIt, BarInWorld;
        internal Quaternion BarTurn;
        internal Vector3 OnIt, InWorld;
        internal Quaternion Turn;

        /// <summary>All of it in the world: the game's own list takes over what is on the creature without turning it with the creature.</summary>
        /// <returns>False: it is there already.</returns>
        internal bool Puts(Vector3 at)
        {
            if (OnIt == default && (InWorld - at).LengthSquared() <= Good * Good) return false;
            (OnIt, InWorld) = (default, at);
            return true;
        }
    }

    /// <summary>Where the game draws a creature, how it is turned, and how large.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Picture
    {
        internal HorseSprings.Stance Stance;
        internal Vector3 Scale;

        internal readonly bool Sound => Math.Abs(Stance.Turn.LengthSquared() - 1) < 0.01f && Scale is { X: > 0.01f and < 100, Y: > 0.01f and < 100, Z: > 0.01f and < 100 };

        /// <summary>A place in the world, seen from there.</summary>
        internal readonly Vector3 From(WorldPosition at) => new((float)(at.X - Stance.X / HorseSprings.Stance.One), (float)(at.Y - Stance.Y / HorseSprings.Stance.One), (float)(at.Z - Stance.Z / HorseSprings.Stance.One));
    }

    private sealed record Standing(WorldPosition At);

    private const int MaxRapidDisables = 5;
    private const double RapidWindowSeconds = 60;
    private static readonly double[] RetryBackoff = [0, 1, 2, 5, 15, 30];

    /// <summary>Visible mounts currently on this screen (<see cref="DrawnLooks.Mounts"/>); used to flush Kiln's <c>WhenArchetype</c> cache. In the round of the screen.</summary>
    internal Func<IEnumerable<EntityId>>? VisibleAnimals { get; set; }
    /// <summary>Optional clock override (seconds) for deterministic tests; null uses the wall stopwatch.</summary>
    internal Func<double>? Clock { get; set; }
    /// <summary>World the wrap binds to; tests on the offline server harness override this to <see cref="WorldKind.Server"/>.</summary>
    internal WorldKind WrapWorld { get; set; } = WorldKind.Client;

    private readonly ConcurrentDictionary<EntityId, double> _seenAt = new();
    private readonly ConcurrentDictionary<EntityId, byte> _skipped = new();
    private readonly ArchetypeWatch _archetypes = new();
    private ProgramWrap? _wrap;
    private double _triesAt, _rapidWindowStart = double.NegativeInfinity;
    private int _rapidDisables;
    private Func<EntityId, double, bool>? _seen;
    private bool _said, _hadDisable;
    private volatile bool _asked;
    private volatile Standing? _player;
    private volatile string? _first;

    private double Now => Clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    private string WrapCapability => WrapWorld == WorldKind.Client ? Capability : "systems.wraps";

    /// <summary>The tick thread, every step: puts the stage in, and reads where the player stands, which can be asked only there.</summary>
    internal void Tick()
    {
        if (_wrap is null)
        {
            var now = Now;
            if (now >= _triesAt) Begin(now);
            return;
        }
        _archetypes.Applies(Now);
        // Only while an animal with a prompt is about.
        if (!_asked) return;
        _asked = false;
        _player = Player();
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>): which animals the stage has passed over, and those that are gone.</summary>
    internal void Round()
    {
        if (_wrap is null) return;
        var now = Now;
        _archetypes.Check(now, VisibleAnimals?.Invoke(), _seen ??= Seen);
        foreach (var (id, at) in _seenAt)
            if (now - at > 5) _seenAt.TryRemove(new(id, at));
        if (_first is { } first && !_said) log?.Info(first);
        _said |= _first is not null;
    }

    private bool Seen(EntityId id, double now) => _skipped.ContainsKey(id) || _seenAt.TryGetValue(id, out var at) && now - at <= 0.5;

    private static Standing? Player()
    {
        try { return Client.HasLocalPlayer && World.Position(Client.LocalPlayer) is { } at ? new(at) : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is(WrapCapability)) return;
        try
        {
            if (Systems.Wrap(Program, new WrapOptions { World = WrapWorld }) is not { Ok: true, Wrap: { } wrap }) return;      // in the main menu there is no world yet
            _wrap = wrap;
            wrap.Disabled += e => StageDisabled(wrap, e);
            // Every chest and every plant has a prompt. Those that never move by themselves are passed over at once.
            _archetypes.Register(wrap, Component, RiderLeans.Input);
            wrap.When(_ => ReferenceEquals(_wrap, wrap)).BeforeEach((ref EntityView e) => Place(ref e));
            if (_hadDisable) log?.Info($"Prompt placement stage {Program} is back in.");
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_wrap is { } partial) Release(partial);
            RecordDisable(null, e.Message);
        }
    }

    private void StageDisabled(ProgramWrap wrap, WrapDisabledEvent e)
    {
        if (!ReferenceEquals(_wrap, wrap)) return;
        Release(wrap);
        RecordDisable(e.Stage.ToString(), e.Reason);
    }

    private void Release(ProgramWrap wrap)
    {
        _wrap = null;
        _archetypes.Unregister(wrap);
        try { wrap.Dispose(); }
        catch (Exception ex) when (ex is KilnUnavailableException or InvalidOperationException or ObjectDisposedException) { }
    }

    private void RecordDisable(string? stage, string reason)
    {
        var now = Now;
        _hadDisable = true;
        if (now - _rapidWindowStart >= RapidWindowSeconds)
        {
            _rapidWindowStart = now;
            _rapidDisables = 0;
        }
        _rapidDisables++;
        var where = stage is null ? Program : $"{Program}, {stage}";
        if (_rapidDisables >= MaxRapidDisables)
        {
            _triesAt = now + RapidWindowSeconds;
            log?.Warn($"The prompt to get on an animal is in its middle, and not at the saddle: {where}: {reason} (retrying in one minute)");
            return;
        }
        _triesAt = now + RetryBackoff[Math.Min(_rapidDisables - 1, RetryBackoff.Length - 1)];
        log?.Warn($"Prompt placement stage {where} was taken out: {reason}; putting it back in.");
    }

    // The game's own threads, one creature at a time.
    private void Place(ref EntityView e)
    {
        if (_skipped.ContainsKey(e.Entity)) return;
        try
        {
            PromptSpots spots;
            if (mountOf(e.Entity) is { } mount) spots = PromptSpots.Of(mount, partOf(e.Entity) ?? PromptPart.Saddle);
            else if (isDragon(e.Entity)) spots = PromptSpots.Dragon;
            else return;
            _seenAt[e.Entity] = Now;
            _asked = true;
            if (!e.Has(Drawn) || !e.Has(Component)) return;
            ref readonly var drawn = ref e.Read<Picture>(Drawn);
            if (!drawn.Sound) return;
            // This screen's own: neither saved nor sent, and the game itself never writes it.
            ref var offsets = ref Unsafe.AsRef(in e.Read<Offsets>(Component));
            var was = offsets.OnIt + offsets.InWorld;
            var at = spots.For(drawn.Stance.Turn, drawn.Scale, _player is { } player ? drawn.From(player.At) : null, offsets.InWorld);
            if (offsets.Puts(at)) _first ??= FormattableString.Invariant($"The prompt of the first animal here is beside it, where it belongs: ({at.X:0.00}, {at.Y:0.00}, {at.Z:0.00}) from its feet, and was at ({was.X:0.00}, {was.Y:0.00}, {was.Z:0.00}).");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (_skipped.Count < 1024 && _skipped.TryAdd(e.Entity, 1))
                log?.Warn($"Prompt placement skipped {e.Entity}: {ex.GetType().Name}: {ex.Message}");
        }
    }
}
