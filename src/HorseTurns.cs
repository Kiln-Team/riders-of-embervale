// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>What the engine gives a creature's animation graph, as it lies in its component: the named numbers.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct GraphNumbers
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Number
    {
        internal uint Name;
        internal float Value;
    }

    [InlineArray(Count)]
    internal struct Table { private Number _first; }

    internal const int Count = 16;
    private readonly long _state, _more;
    internal Table Numbers;

    /// <summary>Sets a number of ours. The engine fills the first twelve of the sixteen itself; false when none is free.</summary>
    internal bool Set(uint name, float value)
    {
        foreach (ref var number in (Span<Number>)Numbers)
        {
            if (number.Name != name && number.Name != 0) continue;
            number = new() { Name = name, Value = value };
            return true;
        }
        return false;
    }

    internal readonly float? Get(uint name)
    {
        foreach (ref readonly var number in (ReadOnlySpan<Number>)Numbers)
            if (number.Name == name) return number.Value;
        return null;
    }
}

/// <summary>The same component up to the state the graph is told to show.</summary>
[StructLayout(LayoutKind.Explicit, Size = 560)]
internal struct GraphState
{
    [FieldOffset(556)] internal uint State;
}

/// <summary>
/// Tells the graph of a ridden horse how it turns (its input "turn", blocks/animations.json and art/anim/turning.py): from -1, as sharp to the
/// left as it can at its speed, to 1. The engine has no word for it. The game's program locomotion_animation is the last to write a
/// creature's numbers before they go to the graph and to the players, so ours go in right after it.
/// Where this can't be, the horse turns without leaning.
/// </summary>
internal sealed class HorseTurns(Logger log)
{
    internal const string Program = "locomotion_animation", Component = "ServerAnimationGraphInput", Capability = "systems.wraps";
    /// <summary>The number's name in the graph: kiln-warhorse:input/turn.</summary>
    internal static readonly uint Turn = PlayerAnimStates.IdOf(new Guid("7796b712-eb94-589c-8b75-4c3401114592"));
    /// <summary>The same for the metres per second that one brakes from as it comes down from a leap (<see cref="LeapBrake"/>): kiln-warhorse:input/lands.</summary>
    internal static readonly uint Lands = PlayerAnimStates.IdOf(new Guid("06f9c541-c58c-5f78-9523-c25975d74b01"));
    // A ledge hop has no landing brake. Reserve a negative value in that same
    // number while it is in progress, keeping the graph within its 16 inputs.
    internal const float ShortHop = -1;
    private const double TriesAgain = 1;

    /// <summary>What a body is told: its turn, and for one that flies how steeply, and for one whose hind legs hang the same two for them. For one that leaps, what it brakes from. For one whose gaits lie in one state, which.</summary>
    private readonly record struct Told(float Turn, float? Climb, (float Turn, float Climb)? Hind = null, float? Lands = null, float? Gait = null);
    /// <summary>What was seen of a flying one: how often the program ran for it, and what its graph showed then.</summary>
    private sealed class Watch
    {
        internal int Ran;
        internal uint State;
    }

    private readonly ConcurrentDictionary<EntityId, Told> _turns = new();
    private readonly ConcurrentDictionary<EntityId, Watch> _seen = new();
    private readonly ConcurrentDictionary<EntityId, (HindLegs Legs, long Since)> _legs = new();
    private volatile int _count;
    private ProgramWrap? _wrap;
    private long _tried;
    private volatile bool _off;

    /// <summary>The tick thread, every step of a ride. <paramref name="bend"/>: -1 to 1, to the right.</summary>
    /// <param name="climb">Only in the air: -1 to 1, up. The graph has a number for it as well (<see cref="AirLooks.Climb"/>).</param>
    /// <param name="hind">With <paramref name="climb"/>: how its hind legs hang (<see cref="AirLooks.Hind"/>); null: they don't, and the graph's two numbers for them are not set.</param>
    /// <param name="brakes">Metres per second that it brakes from out of a leap; null: its graph has no such landing.</param>
    /// <param name="gait">The number for its gait (<see cref="Goes"/>); null: its graph has none.</param>
    internal void Tell(EntityId horse, double bend, double? climb = null, HindHang? hind = null, double? brakes = null, double? gait = null)
    {
        _turns[horse] = new((float)bend, (float?)climb, climb is { } up && hind is not null ? Hangs(horse, hind, bend, up) : null, (float?)brakes, (float?)gait);
        _count = _turns.Count;
        if (_wrap is null && !_off && Stopwatch.GetElapsedTime(_tried).TotalSeconds > TriesAgain) Begin();
    }

    private (float, float) Hangs(EntityId horse, HindHang own, double bend, double climb)
    {
        var now = Stopwatch.GetTimestamp();
        var (legs, since) = _legs.TryGetValue(horse, out var had) ? had : (new HindLegs(own), now);
        legs.Step(bend, climb, Stopwatch.GetElapsedTime(since, now).TotalSeconds);
        _legs[horse] = (legs, now);
        return (legs.Turn, legs.Climb);
    }

    /// <summary>What it is told gets there. Not before it has been told something once.</summary>
    internal bool Works => _wrap is not null && !_off;

    /// <summary>The ride is over: it stands straight again.</summary>
    internal void Free(EntityId horse)
    {
        if (_turns.ContainsKey(horse)) _turns[horse] = new(float.NaN, null);
        _seen.TryRemove(horse, out _);
        _legs.TryRemove(horse, out _);
    }

    /// <summary>The body is gone: its number may be another creature's by now.</summary>
    internal void Forget(EntityId horse)
    {
        if (_turns.TryRemove(horse, out _)) _count = _turns.Count;
        Free(horse);
    }

    /// <summary>For the log of a flight: what the body's graph got since the last time somebody asked.</summary>
    internal string? Seen(EntityId horse)
    {
        if (_off) return "the graph's numbers can't be written here";
        if (!_seen.TryGetValue(horse, out var watch)) return "locomotion_animation has not run";
        return $"locomotion_animation ran {Interlocked.Exchange(ref watch.Ran, 0)} times, state 0x{Volatile.Read(ref watch.State):x8}";
    }

    private void Begin()
    {
        _tried = Stopwatch.GetTimestamp();
        if (!Capabilities.Is(Capability)) return;
        try
        {
            var made = Systems.Wrap(Program);
            if (made is not { Ok: true, Wrap: { } wrap }) return;
            _wrap = wrap;
            wrap.Disabled += e => Off($"{e.Stage}: {e.Reason}");
            wrap.When(_ => _count > 0).AfterEach((ref EntityView e) => After(ref e));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    // On the game's own threads, one creature at a time.
    private void After(ref EntityView e)
    {
        if (!_turns.TryGetValue(e.Entity, out var told)) return;
        var turn = told.Turn;
        // Unmarked: the game saves none of these, and sends them on from a component of their own.
        ref var numbers = ref e.WriteUnmarked<GraphNumbers>(Component);
        numbers.Set(Turn, float.IsNaN(turn) ? 0 : turn);
        if (told.Lands is { } lands) numbers.Set(Lands, lands);
        else if (numbers.Get(Lands) == ShortHop) numbers.Set(Lands, 0);
        if (told.Gait is { } gait) numbers.Set(Goes.GaitId, gait);
        if (told.Climb is { } climb)
        {
            numbers.Set(AirLooks.Climb, climb);
            if (told.Hind is { } legs)
            {
                numbers.Set(HindLegs.TurnName, legs.Turn);
                numbers.Set(HindLegs.ClimbName, legs.Climb);
            }
            var watch = _seen.GetOrAdd(e.Entity, static _ => new Watch());
            Interlocked.Increment(ref watch.Ran);
            Volatile.Write(ref watch.State, e.Read<GraphState>(Component).State);
        }
        if (float.IsNaN(turn) && _turns.TryRemove(new(e.Entity, told))) _count = _turns.Count;
    }

    private void Off(string why)
    {
        if (_off) return;
        _off = true;
        log.Warn($"Horses turn without leaning here: {why}");
    }
}
