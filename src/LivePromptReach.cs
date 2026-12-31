// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>The server tells a player's own game which animal's prompt they have (<see cref="Reached"/>).</summary>
/// <param name="Count">Goes up with every change, as the game's own number does.</param>
internal sealed record ReachedMessage(EntityId Who, bool Is, Reached What, ushort Count) : INetMessage<ReachedMessage>
{
    public void Encode(NetWriter w) => w.Entity(Who).Bool(Is).Entity(What.Body).UInt32(What.Offer).Byte((byte)What.Part).Entity(What.Over).UInt32(Count);
    public static ReachedMessage Decode(ref NetReader r) => new(r.Entity(), r.Bool(), new(r.Entity(), r.UInt32(), (PromptPart)r.Byte(), r.Entity()), (ushort)r.UInt32());
}

/// <summary>
/// Puts what <see cref="PromptReach"/> picks into the game. In each of its steps the game notes for every player which thing they would take up: on the server, where a press of the key takes up what is
/// noted there, and in the player's own game, which works that step out ahead of the server and shows the prompt. Right after it has done so the animal is noted in its place, in both.
/// Where this can't be, the game's own choice stands: then the prompts work from as near as before.
/// </summary>
internal sealed class LivePromptReach(Logger log, LiveWorld world, Func<EntityId, bool> sits, Func<EntityId, Mount?> drawn) : IReachHost
{
    private const string ChannelName = "kiln-warhorse:reach", Program = "interaction_query_new", Slots = "SelectedTargets", Query = "ClientInteractionQuery", Runtime = "InteractionOfferRuntime";
    private const double TriesAgain = 1;
    /// <summary>The game's number of a prompt, in bytes from the beginning of <see cref="Runtime"/>.</summary>
    private const int OfferAt = 40;

    /// <summary>The game's component SelectedTargets: sixteen things a player may be after, 136 bytes each. The third is what they take up with the key.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 16 * One + 8)]
    internal struct Targets
    {
        internal const int One = 136, Mine = 2 * One;
        [FieldOffset(96)] internal uint CombatRoot;
        [FieldOffset(100)] internal uint CombatEntity;
        [FieldOffset(Mine + 96)] internal uint Root;
        [FieldOffset(Mine + 100)] internal uint Entity;
        [FieldOffset(Mine + 104)] internal ulong Box;
        [FieldOffset(Mine + 128)] internal ushort Count;
        [FieldOffset(Mine + 130)] internal byte Flags;
    }

    /// <summary>The game's component ClientInteractionQuery: the prompt that is shown to them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Asked
    {
        internal uint Offer;
        internal byte Special;
        private readonly byte _a, _b, _c;
    }

    private sealed record Given(Reached What, ushort Count, double At);

    private sealed class Side(WorldKind kind, string capability)
    {
        internal WorldKind Kind { get; } = kind;
        internal string Capability { get; } = capability;
        internal readonly ConcurrentDictionary<EntityId, Given> Has = new();
        /// <summary>The other thing the game had for them in its last step.</summary>
        internal readonly ConcurrentDictionary<EntityId, EntityId> Other = new();
        internal ProgramWrap? Wrap;
        internal double TriesAt;
        internal volatile bool Off;
        internal volatile string? First;
        internal bool Said;
    }

    private readonly Side _server = new(WorldKind.Server, "systems.wraps"), _own = new(WorldKind.Prediction, Systems.PredictionCapability);
    private readonly ConcurrentDictionary<EntityId, byte> _lit = new();
    internal Action<ReachedMessage>? Send { private get; set; }
    /// <summary>True when another prop (such as a mount's bed or stall) always gives way to a mount prompt.</summary>
    internal Func<EntityId, EntityId, bool>? YieldsTo { get; set; }
    private double _again;
    private bool _saidSend;
    private ushort _count;
    private PromptReach? _picks;

    internal void Attach()
    {
        _picks = new(this);
        var channel = Network.Channel(ChannelName, version: "2").Register<ReachedMessage>((m, _) => Hears(m, Now), NetDirection.ToClient);
        Send = m => channel.SendTo(m.Who, m);
        Events.On<ServerStoppingEvent>(_ => Forget());
        Network.Disconnected += Left;
    }

    internal void Detach()
    {
        Network.Disconnected -= Left;
        Forget();
        foreach (var side in (Side[])[_server, _own])
        {
            side.Off = true;
            side.Wrap?.Dispose();
        }
        (Send, _picks) = (null, null);
    }

    /// <summary>The tick thread, every step, after the animals have said what they offer.</summary>
    /// <param name="animals">Every animal with a prompt.</param>
    internal void Tick(IReadOnlyDictionary<EntityId, LitPrompt> animals)
    {
        Begins(_server);
        Begins(_own);
        if (_picks is not null && _server.Wrap is not null && !_server.Off) Pick(animals);
        Refresh(Now);
    }

    private void Pick(IReadOnlyDictionary<EntityId, LitPrompt> animals)
    {
        var lit = animals;
        if (_things.Count > 0)
        {
            _all.Clear();
            foreach (var one in (IReadOnlyDictionary<EntityId, LitPrompt>[])[animals, _things])
                foreach (var (body, prompt) in one) _all[body] = prompt;
            lit = _all;
        }
        foreach (var body in lit.Keys) _lit[body] = 0;
        foreach (var body in _lit.Keys)
            if (!lit.ContainsKey(body)) _lit.TryRemove(body, out _);
        _picks!.Step(lit);
    }

    private readonly Dictionary<EntityId, LitPrompt> _things = [], _all = [];

    /// <summary>A small thing that carries a prompt has it from so far on, and not only from as near as the game gives it. The prompt itself has to be on it already, and Kiln to take it from there.</summary>
    /// <param name="within">Metres along the ground.</param>
    /// <param name="reader">The only one who has it; none: whoever is near enough.</param>
    internal void Lights(EntityId thing, string key, double within, EntityId reader = default) => _things[thing] = new(null, key, reader, within);

    /// <summary>It has none any more, or is gone.</summary>
    internal void Dark(EntityId thing) => _things.Remove(thing);

    /// <summary>On a player's own game: which part of this animal its prompt belongs to for them. Null: they don't have it.</summary>
    internal PromptPart? PartOf(EntityId body)
    {
        foreach (var (_, given) in _own.Has)
            if (given.What.Body == body) return given.What.Part;
        return null;
    }

    // ------------------------------------------------------------------------------------------------ on the server

    public EntityTransform? TransformOf(EntityId entity) => world.TransformOf(entity);

    public IEnumerable<(EntityId Who, WorldPosition At, Vector3 Looks)> Players
    {
        get
        {
            foreach (var player in world.InGame)
                if (world.PositionOf(player) is { } at) yield return (player, at, LooksOf(player));
        }
    }

    private static Vector3 LooksOf(EntityId player)
    {
        try { return PlayerStates.Available && PlayerStates.AimOf(player) is { } aim ? aim.Direction : default; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return default; }
    }

    public bool MayReach(EntityId player) => !sits(player) &&
        (!PlayerStates.Available || PlayerStates.Check(player, PlayerStateId.Dead) != true && PlayerStates.Check(player, PlayerStateId.AbilityCanChangeInteractionTarget) != false);

    public uint OfferOn(EntityId body)
    {
        try { return World.ReadBytes(body, Runtime) is { Length: >= OfferAt + 4 } bytes ? BitConverter.ToUInt32(bytes, OfferAt) : 0; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return 0; }
    }

    // A Kiln that can't look through the land leaves the prompt where it is near enough.
    public Probe Clear(WorldPosition from, WorldPosition to) => Capabilities.Is("queries.voxel_ray") ? world.Clear(from, to, waits: true) : Probe.Yes;
    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) => world.Ground(from, down, waits: true);
    public EntityId OtherThing(EntityId player) => _server.Other.GetValueOrDefault(player);
    bool IReachHost.YieldsTo(EntityId other, EntityId animal) => YieldsTo?.Invoke(other, animal) == true;

    public void Failed(Exception error) => Ends(_server, error.Message);

    public void Gives(EntityId player, Reached? what)
    {
        var given = what is { } one ? new Given(one, ++_count, Now) : null;
        if (given is null)
        {
            _server.Has.TryRemove(player, out _);
            _server.Other.TryRemove(player, out _);
        }
        else _server.Has[player] = given;
        Tell(player, given);
    }

    private void Tell(EntityId player, Given? given)
    {
        try { Send?.Invoke(new(player, given is not null, given?.What ?? default, given?.Count ?? 0)); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (!_saidSend) log.Warn($"An animal's prompt could not be sent to {player}: {e.Message}");
            _saidSend = true;
        }
    }

    /// <summary>A player may arrive before their channel is ready. Repeat without changing the game's counter.
    /// If even the last message is lost, a silent server can't keep a chest or a door out of reach.</summary>
    internal void Refresh(double now)
    {
        if (now < _again) return;
        _again = now + WildHudServer.AgainEvery;
        foreach (var (player, given) in _server.Has)
            if (now - given.At >= WildHudServer.AgainEvery) Tell(player, given);
        foreach (var (player, given) in _own.Has)
            if (now - given.At >= HorseHudPanel.SilenceMs / 1000.0) _own.Has.TryRemove(player, out _);
    }

    internal void Forget()
    {
        _picks?.Reset();
        _server.Has.Clear();
        _server.Other.Clear();
        _own.Has.Clear();
        _own.Other.Clear();
        _lit.Clear();
        _things.Clear();
        _all.Clear();
    }

    // ------------------------------------------------------------------------------------------ on a player's own game

    internal void Hears(ReachedMessage told, double now)
    {
        if (told.Is && !_own.Off) _own.Has[told.Who] = new(told.What, told.Count, now);
        else _own.Has.TryRemove(told.Who, out _);
    }

    private void Left(NetPeer server) => _own.Has.Clear();

    // ------------------------------------------------------------------------------------------- in the game's own step

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private void Begins(Side side)
    {
        if (side.First is { } first && !side.Said)
        {
            side.Said = true;
            log.Info(first);
        }
        if (side.Off || side.Wrap is not null || Now < side.TriesAt) return;
        side.TriesAt = Now + TriesAgain;
        if (!Capabilities.Is(side.Capability)) return;
        try
        {
            // Not yet: in the main menu there is no world.
            if (Systems.Wrap(Program, new WrapOptions { World = side.Kind }) is not { Ok: true, Wrap: { } wrap }) return;
            side.Wrap = wrap;
            wrap.Disabled += e => Ends(side, $"{e.Stage}: {e.Reason}");
            if (Wrong() is { } wrong) Ends(side, wrong);
            else wrap.When(_ => !side.Off && !side.Has.IsEmpty).AfterEach((ref EntityView e) => Puts(side, ref e));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Ends(side, e.Message); }
    }

    /// <summary>What the game says of its own notes, where it says it: another build may have them elsewhere.</summary>
    private static string? Wrong()
    {
        if (!GameTypes.Available) return null;
        if (GameTypes.Find("keen::ecs::SelectedTargets") is { } slots)
        {
            if (slots.Size != Unsafe.SizeOf<Targets>()) return $"{Slots} has {slots.Size} bytes";
            if (slots.Field("targets") is { Type.Inner: { } one } all && (all.Offset != 0 || one.Size != Targets.One || one.Field("targetRootEntityId") is { Offset: not 96 } || one.Field("changeCounter") is { Offset: not 128 }))
                return $"{Slots} is laid out in another way";
        }
        if (GameTypes.Find("keen::ecs::ClientInteractionQuery") is { } asked && asked.Size != Unsafe.SizeOf<Asked>()) return $"{Query} has {asked.Size} bytes";
        return GameTypes.Find("keen::ecs::InteractionOfferRuntime")?.Field("offerId") is { } offer && offer.Offset != OfferAt ? $"{Runtime} has its number at {offer.Offset}" : null;
    }

    private void Ends(Side side, string why)
    {
        if (side.Off) return;
        side.Off = true;
        if (side == _server) Forget();
        else _own.Has.Clear();
        log.Warn($"The prompts on the animals are there only from as near as the game's own ({side.Kind}): {why}");
    }

    private bool IsOurs(Side side, EntityId body) => side == _server ? _lit.ContainsKey(body) : drawn(body) is not null;

    // The game's own threads, one player at a time.
    private void Puts(Side side, ref EntityView e)
    {
        if (!side.Has.TryGetValue(e.Entity, out var given))
        {
            side.Other.TryRemove(e.Entity, out _);
            return;
        }
        var now = new EntityId(e.Read<Targets>(Slots).Root);
        var other = !now.IsNone && now != given.What.Body && !IsOurs(side, now);
        if (other) side.Other[e.Entity] = now;
        else side.Other.TryRemove(e.Entity, out _);
        if (other && given.What.Over != now) return;
        // Nothing to put, and nothing of an animal's to take away.
        if (given.What.Body.IsNone && (now.IsNone || other && given.What.Over != now)) return;
        Puts(ref e.WriteUnmarked<Targets>(Slots), ref e.WriteUnmarked<Asked>(Query), given.What, given.Count);
        if (!given.What.Body.IsNone && side.First is null) side.First = $"A player has the prompt of the animal {given.What.Body} from its skin on ({side.Kind}).";
    }

    /// <summary>As the game notes it itself.</summary>
    internal static void Puts(ref Targets slots, ref Asked asked, in Reached what, ushort count)
    {
        (slots.Root, slots.Entity, slots.Box, slots.Count, slots.Flags) = (what.Body.Value, what.Body.Value, 0, count, 0);
        (asked.Offer, asked.Special) = (what.Offer, 0);
    }
}
