// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Kiln;

namespace WarHorse;

/// <summary>What a rider's body is to show, by the names of our clips. Nothing at all: they don't sit.</summary>
/// <param name="Pose">The riding clip of the moment, which Kiln plays on them (<see cref="RiderPose"/>).</param>
/// <param name="Seat">What takes its place while they aim (<see cref="AimSeat.Body"/>).</param>
/// <param name="Hold">What lies over the seat (<see cref="AimSeat.Held"/>).</param>
/// <param name="Turn">The way they turn at the waist for as long as they swing a weapon (<see cref="AimSeat.Turned"/>).</param>
/// <param name="Arms">The weapon they swing.</param>
/// <param name="Again">Another number: the pose they are in begins once more (<see cref="RiderPose.Again"/>).</param>
internal readonly record struct AimShown(string? Pose, string? Seat, string? Hold, string? Turn = null, AimArms Arms = AimArms.None, byte Again = 0);

/// <summary>The same by the numbers the graph goes by. 0: nothing.</summary>
/// <param name="Says">The numbers that go with the pose.</param>
internal sealed record AimTold(uint Pose, uint Seat, uint Hold, uint Turn = 0, AimArms Arms = AimArms.None, PoseSays Says = default, byte Again = 0)
{
    internal static readonly AimTold Off = new(0, 0, 0);

    /// <summary>
    /// The state the body goes into in this step, or 0 for whatever the game chose. <paramref name="action"/>: the state of the action that plays on them. <paramref name="spells"/>: those of a single spell, and of a wand's own.
    /// The game ends our seat as an aim begins and chooses standing legs from then on, up to the step in which Kiln seats the rider again: all that time is ours.
    /// A bolt, a ball, a meteor is a move of the whole body from the feet up: in the saddle the staff alone makes it, and the rider stays seated. So they do for a blow (<see cref="SaddleFight"/>).
    /// </summary>
    internal uint BodyFor(uint action, FrozenSet<uint> poses, FrozenDictionary<uint, AimCast> spells)
    {
        if (Pose == 0) return 0;
        var free = action == 0 || spells.ContainsKey(action);
        return !free && !poses.Contains(action) ? 0 : Seat != 0 ? Seat : free ? Pose : 0;
    }

}

/// <summary>What a layer the game sends for a bow or a staff is to somebody in the saddle.</summary>
internal enum AimCast
{
    /// <summary>A weapon raised, a single shot: they hold it as they did.</summary>
    None,
    /// <summary>A spell at the mark, for as long as it lasts: a beam, a breath, a stream of bolts.</summary>
    Beam,
    /// <summary>A spell round oneself: a shield, a healing light.</summary>
    Raised,
    /// <summary>The spell is over, and the staff comes back.</summary>
    Over,
}

/// <summary>
/// Our layers by the numbers the graph goes by. Which of them a rider needs next is read off the last one that was sent: a player's own game works the same step out more than once, and
/// nothing that is kept anywhere else would come out the same each time.
/// </summary>
/// <param name="ids">Those that are live, by the names of their clips.</param>
internal sealed class AimLayers(IReadOnlyDictionary<string, uint> ids)
{
    private readonly FrozenDictionary<uint, uint> _beams = Pairs(ids, (a, u) => AimSeat.Beam(a, u)), _raised = Pairs(ids, (a, _) => AimSeat.Raised(a));
    private readonly FrozenDictionary<uint, AimCast> _casts = AimSeat.AllBeams.Append(SaddleAim.RestBeam).Select(n => (n, AimCast.Beam)).Concat(AimSeat.AllRaised.Append(SaddleAim.RestHigh).Select(n => (n, AimCast.Raised)))
        .Append((SaddleAim.LowerCast, AimCast.Over)).Where(c => ids.ContainsKey(c.Item1)).ToFrozenDictionary(c => ids[c.Item1], c => c.Item2);
    private readonly FrozenDictionary<uint, uint> _downs = new[] { (Arms: AimArms.Bow, Down: SaddleAim.Lower), (Arms: AimArms.Staff, Down: SaddleAim.LowerStaff) }.Where(w => ids.ContainsKey(w.Down))
        .SelectMany(w => AimSeat.AllHolds(w.Arms).Concat(w.Arms == AimArms.Bow ? AimSeat.AllTurns : []).Where(ids.ContainsKey).Select(h => (Hold: ids[h], Down: ids[w.Down])))
        .Concat(ids.ContainsKey(SaddleAim.Lower) ? SaddleFight.States.Where(s => ids.ContainsKey(s.Name)).Select(s => (Hold: ids[s.Name], Down: ids[SaddleAim.Lower])) : []).ToFrozenDictionary(p => p.Hold, p => p.Down);

    /// <summary>The arms at rest, for whatever of the game's has to go. 0: ours aren't live.</summary>
    internal uint Down { get; } = ids.GetValueOrDefault(SaddleAim.Lower);
    private readonly uint _over = ids.GetValueOrDefault(SaddleAim.LowerCast), _restBeam = ids.GetValueOrDefault(SaddleAim.RestBeam), _restHigh = ids.GetValueOrDefault(SaddleAim.RestHigh);

    // The cast for each way to hold the staff.
    private static FrozenDictionary<uint, uint> Pairs(IReadOnlyDictionary<string, uint> ids, Func<int, int, string> cast) =>
        AimSeat.AsideSteps.SelectMany(a => AimSeat.UpSteps.Select(u => (Hold: AimSeat.Hold(AimArms.Staff, a, u), Cast: cast(a, u)))).Where(p => ids.ContainsKey(p.Hold) && ids.ContainsKey(p.Cast))
            .ToFrozenDictionary(p => ids[p.Hold], p => ids[p.Cast]);

    /// <summary>What takes the place of a layer of the game. <paramref name="hold"/>: the way they hold the weapon now, or 0.</summary>
    internal uint For(uint hold, AimCast cast) => hold == 0 ? Rest(cast) : cast switch
    {
        AimCast.Beam => _beams.GetValueOrDefault(hold, hold),
        AimCast.Raised => _raised.GetValueOrDefault(hold, hold),
        AimCast.Over when _over != 0 => _over,
        _ => hold,
    };

    // Nobody holds anything up now, on a horse that rears for one: the arms are down, and which spell goes on stays known by the way they are.
    private uint Rest(AimCast cast) => cast switch { AimCast.Beam when _restBeam != 0 => _restBeam, AimCast.Raised when _restHigh != 0 => _restHigh, _ => Down };

    /// <summary>The layer to send now, or 0 for none. <paramref name="last"/>: the last one sent, by us or by the game. <paramref name="casts"/>: what the game plays on them for the spell still goes on.
    /// <paramref name="single"/>: the single spell whose move the game plays, which it sends no layer for. <paramref name="turn"/>: the way they are turned while they swing, or 0.</summary>
    internal uint Next(uint hold, uint last, bool casts, AimCast single = AimCast.None, uint turn = 0)
    {
        var cast = _casts.GetValueOrDefault(last);
        var layer = hold != 0 ? For(hold, single != AimCast.None ? single : casts ? cast : AimCast.None)
            : cast is not (AimCast.Beam or AimCast.Raised) ? turn != 0 ? turn : _downs.GetValueOrDefault(last) : casts ? Rest(cast) : _over != 0 ? _over : Down;
        return layer == last ? 0 : layer;
    }

    private readonly FrozenSet<uint> _all = ids.Values.ToFrozenSet();

    internal bool Has(uint layer) => _all.Contains(layer);

    /// <summary>One of a spell that goes on, shown or at rest.</summary>
    internal bool IsCast(uint layer) => _casts.GetValueOrDefault(layer) is AimCast.Beam or AimCast.Raised;
}

/// <summary>Whether a blow of ours begins in a step: another one, or the one before once more, which the graph had let go of.</summary>
internal enum BlowBegins : byte { No, Again, Another }

/// <summary>What a rider's body is in, and since when. A seat that is on goes on, and so does a riding clip under a swing: as Kiln's pose comes back the game counts a new beginning, and either would
/// begin again in the middle of the horse's stride. The count stays as it was when they came on.</summary>
internal sealed class SeatRuns
{
    /// <summary>Seconds a state is named before the graph is surely in it, on every screen near.</summary>
    internal const double Enters = 0.15;
    /// <summary>Seconds a wand's swing takes: by then the arm is on its way back, and the game lets go of it.</summary>
    internal const double Swing = 1.15;
    /// <summary>A step is worked out more than once, at first within so many seconds.</summary>
    private const double Same = 0.01;
    private readonly record struct Run(uint Body, uint Count, double Since, bool Keeps, double Swings = double.NegativeInfinity, double Lasts = Swing, double Ready = double.NaN, uint Action = 0);
    private readonly ConcurrentDictionary<EntityId, Run> _on = new();

    /// <summary><paramref name="body"/>: what they are in now, or 0 for something of the game's. <paramref name="keeps"/>: it is a seat. <paramref name="swings"/>: a swing plays, which lies over it.
    /// <paramref name="blow"/>: it is one of ours, for this <paramref name="action"/> of the game.</summary>
    /// <returns>The count to put back, or null; whether the swing can have the body: the graph is in this state and stays there by itself; and whether our blow begins in this step.</returns>
    internal (uint? Count, bool Under, BlowBegins Begins) Step(EntityId rider, uint body, uint count, double now, bool keeps, bool swings, Strike? blow = null, uint action = 0)
    {
        if (body == 0)
        {
            _on.TryRemove(rider, out _);
            return (null, false, BlowBegins.No);
        }
        var known = _on.TryGetValue(rider, out var on);
        var next = !known ? new Run(body, count, now, keeps) : on.Body == body ? on : new Run(body, count, now, keeps, on.Swings, on.Lasts, Action: on.Action);
        var under = swings && now - next.Since >= Enters;
        // One attack after the other: the game counts the same one anew. This comes out the same in a step that is worked out again; whatever goes by the clock may only be wrong for a moment.
        var again = blow is { Held: false } && known && count != on.Count;
        var fresh = !double.IsFinite(next.Swings) || again || blow is not null && next.Action != action;
        next = next with { Keeps = next.Keeps || under, Swings = !swings ? double.NegativeInfinity : fresh ? now : next.Swings, Lasts = blow?.Lasts ?? Swing, Action = swings ? action : 0 };
        // What began before the body was ready was let go of at once, and begins again: a ward at any time, a blow only if it began in this state, for else its hit is over.
        if (blow is { } ours && under && double.IsNaN(next.Ready)) next = next with { Ready = ours.Held || next.Swings >= next.Since && next.Swings < now ? now : double.NegativeInfinity };
        else if (blow is null) next = next with { Ready = double.NaN };
        if (!next.Keeps) next = next with { Count = count };
        if (!known || next != on) _on[rider] = next;
        return (next.Count == count ? null : next.Count, under, again ? BlowBegins.Another : now - next.Ready < Same ? BlowBegins.Again : BlowBegins.No);
    }

    internal void Forget() => _on.Clear();

    internal void Forget(EntityId rider) => _on.TryRemove(rider, out _);

    /// <summary>Since when they have been in what they are in.</summary>
    internal double? Since(EntityId rider) => _on.TryGetValue(rider, out var on) ? on.Since : null;

    /// <summary>They are in the middle of a swing.</summary>
    internal bool Swings(EntityId rider, double now) => _on.TryGetValue(rider, out var on) && now - on.Swings < on.Lasts;
}

/// <summary>What is done with a rider's body in one step.</summary>
/// <param name="Body">The state it goes into, or 0: the one it is in.</param>
/// <param name="Count">The number of its beginnings to put back, or null.</param>
/// <param name="Draws">Layers of the game lie there that no rider gets.</param>
/// <param name="Casts">What the game plays on them is no pose.</param>
/// <param name="Single">The single spell whose move the game plays.</param>
/// <param name="Turn">The way they are turned as they swing, or 0.</param>
/// <param name="Blow">Our swing that begins now, or 0.</param>
/// <param name="Mark">What is sent right before it (<see cref="Strike.Mark"/>).</param>
/// <param name="Strikes">A swing of ours goes on, and nothing else is sent.</param>
/// <param name="Again">It is the swing from before once more, only for the eye: the game counts its hit from the first time.</param>
internal readonly record struct AimChange(uint Body, uint? Count, bool Draws, bool Casts, AimCast Single, uint Turn, uint Blow = 0, uint Mark = 0, bool Strikes = false, bool Again = false);

/// <summary>All that is known of the player's graph, by the numbers it goes by, and what a rider's body needs from it in each step.</summary>
/// <param name="Rides">Every pose Kiln seats a rider in.</param>
/// <param name="Poses">Those of them that have a seat.</param>
/// <param name="Draws">The game's own layers for a bow or a staff (<see cref="SaddleAim.Draws"/>).</param>
/// <param name="Singles">The game's own moves of the whole body that a rider makes from the waist up (<see cref="SaddleAim.Singles"/>), its blows too.</param>
/// <param name="Blows">What they make of the game's blows (<see cref="SaddleFight"/>).</param>
internal sealed record AimGraph(AimPlaces At, AimLayers Layers, FrozenSet<uint> Rides, FrozenSet<uint> Poses, FrozenDictionary<uint, AimCast> Draws, FrozenDictionary<uint, AimCast> Singles, Strikes Blows)
{
    /// <summary>
    /// A body state the graph has never heard of. Kiln's poses and our seats are states like the game's own, and in any of those the graph lets go of what the arms do on top: a wand's swing was over after
    /// a third of a second. The legs go from state to state only where the graph knows the number, and stay where they are on this one: the riding clip goes on, and the swing plays to its end over it.
    /// </summary>
    internal static uint Unknown { get; } = PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, "nothing the graph knows"));

    /// <summary>What to change now, or null for nothing. <paramref name="actor"/> and <paramref name="body"/> are only read.</summary>
    internal AimChange? Step(SeatRuns runs, EntityId rider, AimTold told, ref byte actor, ref byte body, double now)
    {
        var action = Number(ref actor, At.Action);
        // The pose Kiln seats them in is an action too, and no spell.
        var casts = At.IsPlaying(ref actor) && !Rides.Contains(action);
        var shows = told.BodyFor(action, Poses, Singles);
        var single = Singles.GetValueOrDefault(action);
        var swings = casts && shows != 0 && told.Hold == 0;
        var blow = swings ? Blows.Of(action, told.Arms) : null;
        var (count, under, begins) = runs.Step(rider, shows != 0 ? shows : told.Pose != 0 && Rides.Contains(action) ? action : 0, Number(ref body, At.Restarts), now, keeps: shows != 0 && shows == told.Seat, swings, blow, action);
        if (under) shows = Unknown;
        // They are off the horse in the middle of a blow. The game says only once what an attack does with the body, as it begins: ours would lie there until it is over, and for a guard that is
        // as long as the key is down. So the attack gets its own back. A wand's swing is let be: it plays on for the moment until the way down begins.
        else if (shows == 0 && Number(ref body, At.Shown) == Unknown && Blows.Of(action, told.Arms) is not null) shows = action;
        var turn = swings && blow is null && told.Arms == AimArms.Wand ? told.Turn : 0;
        var draws = told.Pose != 0 && Layers.Down != 0 && At.Holds(ref body, Draws);
        if (shows == Number(ref body, At.Shown)) shows = 0;
        // A swing of ours is sent once, as the attack begins, to the side they look to then.
        uint strikes = 0, mark = 0;
        var same = false;
        if (blow is { Ahead: not 0 } ours)
        {
            var (begun, last) = (At.Begun(ref body, ours, Layers), At.LastOf(ref body, Layers));
            if (!begun || begins == BlowBegins.Another) (mark, strikes) = ours.Layer(Blows.SideOf(told.Turn), last);
            else if (begins == BlowBegins.Again) (mark, strikes, same) = (ours.Mark, last, true);
        }
        var quiet = blow is not null ? strikes == 0 : Layers.Next(told.Hold, At.LastLayer(ref body), casts, single, turn) == 0;
        return shows == 0 && count is null && !draws && quiet ? null : new AimChange(shows, count, draws, casts, single, turn, strikes, mark, blow is not null, same);
    }

    /// <summary>Does it.</summary>
    internal void Write(in AimChange change, AimTold told, ref byte body)
    {
        if (change.Body != 0) Unsafe.WriteUnaligned(ref Unsafe.Add(ref body, At.Shown), change.Body);
        if (change.Count is { } same) Unsafe.WriteUnaligned(ref Unsafe.Add(ref body, At.Restarts), same);
        if (change.Draws) At.Replace(ref body, Draws, Layers, told.Hold);
        if (change.Blow != 0)
        {
            if (change.Mark != 0) At.Send(ref body, change.Mark);
            At.Send(ref body, change.Blow);
        }
        else if (!change.Strikes && Layers.Next(told.Hold, At.LastLayer(ref body), change.Casts, change.Single, change.Turn) is not 0 and var layer) At.Send(ref body, layer);
    }

    /// <summary>The numbers of an animal's own poses, wherever Kiln doesn't say them: it does as long as the pose plays that they were set for, and no others.</summary>
    /// <param name="says">Those that belong there; 0 is as good as none.</param>
    /// <returns>Whether one of them has to be written, or taken out (<see cref="Write(in PoseSays, ref byte, ref byte)"/>).</returns>
    internal bool Lacks(in PoseSays says, ref byte actor, ref byte body)
    {
        if (At.Numbers is not { } numbers) return false;
        var kilns = Kilns(ref actor);
        return !(kilns && says.Own == 0) && Differs(RiderRoom.WhoseId, says.Whose, numbers, ref body)
            || !(kilns && says.Own > 1) && Differs(Goes.GaitId, says.Gait, numbers, ref body) || !(kilns && says.Own > 0) && Differs(Goes.SeatId, says.Seat, numbers, ref body);

        static bool Differs(uint id, short value, PoseNumbers numbers, ref byte body) => value == 0 ? numbers.Has(ref body, id) : !numbers.Has(ref body, id, value);
    }

    internal void Write(in PoseSays says, ref byte actor, ref byte body)
    {
        if (At.Numbers is not { } numbers) return;
        var kilns = Kilns(ref actor);
        if (!(kilns && says.Own == 0)) Puts(RiderRoom.WhoseId, says.Whose, numbers, ref body);
        if (!(kilns && says.Own > 1)) Puts(Goes.GaitId, says.Gait, numbers, ref body);
        if (!(kilns && says.Own > 0)) Puts(Goes.SeatId, says.Seat, numbers, ref body);

        static void Puts(uint id, short value, PoseNumbers numbers, ref byte body)
        {
            if (value == 0) numbers.Take(ref body, id);
            else numbers.Put(ref body, id, value);
        }
    }

    /// <summary>A pose of ours plays, and Kiln says its numbers.</summary>
    private bool Kilns(ref byte actor) => At.IsPlaying(ref actor) && Rides.Contains(Number(ref actor, At.Action));

    private static uint Number(ref byte component, int at) => Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref component, at));
}

/// <summary>Where the game keeps what the body goes by, asked of the running game itself. A game that keeps it otherwise has no places, and riders aim as the game has it.</summary>
internal sealed record AimPlaces(int Action, int Plays, int Abilities, int Shown, int Restarts, int Events, int Event, int Counter, int Next, int Arms, byte Bow, byte Staff, byte Wand, FrozenDictionary<byte, AimArms>? Blades = null, PoseNumbers? Numbers = null)
{
    internal const string Actor = "Actor", Body = "ServerAnimationGraphInput", Sets = "EquipmentAnimationSets";
    /// <summary>The game remembers so many layers it was sent, in a ring.</summary>
    internal const int Ring = 5;
    /// <summary>The ability without which the game ends no action for an aim: there is room to stand up.</summary>
    private const int StandsUp = 14;

    internal static AimPlaces? Ask(out string why)
    {
        if (!GameTypes.Available)
        {
            why = Capabilities.Why("kiln.types");
            return null;
        }
        const string keen = "keen::ecs::", one = "keen::OverlayInputsEvent";
        var missing = new List<string>();
        (int At, GameType? Type) Find(string type, int size, params string[] path)
        {
            var (at, found) = (0, GameTypes.Find(type));
            foreach (var name in path)
            {
                if (found?.AllFields.Where(f => f.Name == name).Select(f => (GameField?)f).FirstOrDefault() is not { } field)
                {
                    found = null;
                    break;
                }
                (at, found) = (at + field.Offset, field.Type.Resolved);
            }
            if (found?.Size != size) missing.Add($"{type}.{string.Join('.', path)}");
            return (at, found);
        }
        // Riders aim without these.
        int Known(string component, int size, params string[] path)
        {
            var (needed, at) = (missing.Count, Find(keen + component, size, path).At);
            if (missing.Count == needed) return at;
            missing.RemoveAt(needed);
            return -1;
        }
        // What is struck with. A game without one of them has a rider strike as with bare hands.
        FrozenDictionary<byte, AimArms> Blades(GameType? type) => new[] { ("SingleAndShield", AimArms.Shield), ("SingleNoShield", AimArms.Blade), ("TwoHanded", AimArms.Long), ("GreatSword", AimArms.Long), ("DualWield", AimArms.Pair) }
            .SelectMany(k => type?.EnumValues.Where(v => v.Name == k.Item1 && v.Value is >= 0 and < 256).Select(v => (Set: (byte)v.Value, Arms: k.Item2)) ?? []).ToFrozenDictionary(k => k.Set, k => k.Arms);
        byte Value(GameType? type, string name)
        {
            var found = type?.EnumValues.Where(v => v.Name == name).Select(v => (long?)v.Value).FirstOrDefault();
            if (found is not (>= 0 and < 256)) missing.Add(name);
            return (byte)(found ?? 0);
        }

        var arms = Find(keen + Sets, 1, "primaryAnimationSet");
        var layer = Find(one, 8);
        var places = new AimPlaces(Find(keen + Actor, 4, "currentServerAction", "animationStateId").At, Known(Actor, 1, "currentAction", "playbackContext", "state"), Known(Actor, 4, "currentAbilityMask"), Find(keen + Body, 4, "animationStateId").At,
            Find(keen + Body, 4, "retriggerCount").At, Find(keen + Body, Ring * 8, "animationInputs", "overlayInputs").At, layer.Type?.Size ?? 0, Find(one, 1, "changeCounter").At, Find(keen + Body, 1, "overlayRingbufferIndex").At,
            arms.At, Value(arms.Type, "Bow"), Value(arms.Type, "Staff"), Value(arms.Type, "Wand"), Blades(arms.Type), PoseNumbers.Ask(keen + Body));
        if (Find(one, 4, "animationStateId").At != 0) missing.Add(one);
        why = missing.Count == 0 ? "" : $"this game has no {string.Join(", ", missing)}";
        return missing.Count == 0 ? places : null;
    }

    internal AimArms ArmsOf(ReadOnlySpan<byte> sets) => sets.Length <= Arms ? AimArms.None : sets[Arms] == Bow ? AimArms.Bow : sets[Arms] == Staff ? AimArms.Staff : sets[Arms] == Wand ? AimArms.Wand : Blades?.GetValueOrDefault(sets[Arms]) ?? AimArms.None;
    internal bool HasRoom(ReadOnlySpan<byte> actor) => Abilities < 0 || actor.Length < Abilities + 4 || (BitConverter.ToUInt32(actor[Abilities..]) >> StandsUp & 1) != 0;

    /// <summary>The game plays an action on them: its flags' first bit. Where that isn't known, a spell that is broken off shows until the next draw.</summary>
    internal bool IsPlaying(ref byte actor) => Plays < 0 || (Unsafe.Add(ref actor, Plays) & 1) != 0;

    private int LastSlot(ref byte body, int before = 0) => Events + Event * ((Unsafe.Add(ref body, Next) + Ring - 1 - before) % Ring);
    private uint Layer(ref byte body, int before) => Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref body, LastSlot(ref body, before)));
    internal uint LastLayer(ref byte body) => Layer(ref body, 0);

    /// <summary>The last layer of ours they were sent, or 0. The game may have sent something of its own since.</summary>
    internal uint LastOf(ref byte body, AimLayers ours)
    {
        for (var before = 0; before < Ring; before++)
            if (Layer(ref body, before) is var layer && ours.Has(layer)) return layer;
        return 0;
    }

    /// <summary>This attack has its swing already: the last layer of ours is one of its swings, with its mark before it. The game may have sent something of its own since.</summary>
    internal bool Begun(ref byte body, in Strike strike, AimLayers ours)
    {
        for (var before = 0; before < Ring - 1; before++)
        {
            var layer = Layer(ref body, before);
            if (strike.Is(layer)) return strike.Mark == 0 || Layer(ref body, before + 1) == strike.Mark;
            if (ours.Has(layer)) return false;
        }
        return false;
    }

    /// <summary>As the game does it in every place where it sends one: into the next slot of the ring, and that slot's counter goes on.</summary>
    internal void Send(ref byte body, uint layer)
    {
        var slot = Unsafe.Add(ref body, Next) % Ring;
        Unsafe.Add(ref body, Next) = (byte)(slot + 1);
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref body, Events + Event * slot), layer);
        Unsafe.Add(ref body, Events + Event * slot + Counter)++;
    }

    internal bool Holds(ref byte body, FrozenDictionary<uint, AimCast> draws)
    {
        for (var slot = 0; slot < Ring; slot++)
            if (draws.ContainsKey(Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref body, Events + Event * slot)))) return true;
        return false;
    }

    /// <summary>
    /// Puts ours into the slots of these, before the graph has seen them. The last one counts as sent anew, whenever it came.
    /// Only a spell that goes on is no news: the game sends its loop after its start, and for some spells the loop twice, and the arms would begin again each time.
    /// </summary>
    internal void Replace(ref byte body, FrozenDictionary<uint, AimCast> draws, AimLayers ours, uint hold)
    {
        var (newest, before) = (LastSlot(ref body), Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref body, LastSlot(ref body, 1))));
        for (var slot = 0; slot < Ring; slot++)
        {
            var at = Events + Event * slot;
            if (!draws.TryGetValue(Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref body, at)), out var cast)) continue;
            var layer = at == newest ? ours.For(hold, cast) : ours.Down;
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref body, at), layer);
            if (at != newest) continue;
            if (layer == before && ours.IsCast(layer)) Unsafe.Add(ref body, at + Counter)--;
            else Unsafe.Add(ref body, at + Counter)++;
        }
    }
}

/// <summary>The server to a rider's own game: what their body is to show from now on.</summary>
internal sealed record RiderShowsMessage(EntityId Rider, AimTold Told) : INetMessage<RiderShowsMessage>
{
    public void Encode(NetWriter w) => w.Entity(Rider).UInt32(Told.Pose).UInt32(Told.Seat).UInt32(Told.Hold).UInt32(Told.Turn).UInt32((uint)Told.Arms).UInt32(Told.Says.Whose)
        .UInt32(unchecked((ushort)Told.Says.Gait)).UInt32(unchecked((ushort)Told.Says.Seat)).UInt32(Told.Says.Own).UInt32(Told.Again);
    public static RiderShowsMessage Decode(ref NetReader r) => new(r.Entity(), new AimTold(r.UInt32(), r.UInt32(), r.UInt32(), r.UInt32(), (AimArms)(byte)r.UInt32(),
        new((byte)r.UInt32(), (short)(ushort)r.UInt32(), (short)(ushort)r.UInt32(), (byte)r.UInt32()), (byte)r.UInt32()));
}

/// <summary>
/// The body of a rider who aims, on the player's animation graph. On foot the game ends every pose as an aim begins and its program locomotion_animation chooses the legs:
/// in the saddle that would be somebody standing on the horse. Right after it chose, a rider's body goes into the seat <see cref="AimSeat"/> chose,
/// and the way they hold the weapon is sent as a layer over it, as the game sends its own. The game's layers for a draw, a shot and a spell never reach a rider's body:
/// a spell that lasts has layers of ours in their place. A wand is not aimed: its swings are the game's own, over the riding clip, turned at the waist to where the rider looks.
/// Blows with everything else are ours (<see cref="SaddleFight"/>), over the same riding clip.
/// The server decides, and everybody near sees it by the game's own means. A player's own body is worked out ahead of the server on their own game, so the server
/// tells that one too, and the same is done there (<see cref="WorldKind.Prediction"/>).
/// Where this can't be, riders aim standing, as the game has it: every service of Kiln this goes through can be missing, and the ride needs none of them.
/// </summary>
internal sealed class SaddleAim(Logger log)
{
    internal const string Lower = "saddle_aim_lower", LowerStaff = "saddle_aim_lower_staff", LowerCast = "saddle_aim_lower_cast";
    /// <summary>The arms at rest too, while the spell goes on: which of the two it is, is what brings the staff back up.</summary>
    internal const string RestBeam = "saddle_aim_rest_beam", RestHigh = "saddle_aim_rest_high";
    /// <summary>The states of the game that ours are like: where they stand in the graph, how they are entered and left. The bow and the staff lie in two machines, as one has no room for both;
    /// a staff at the mark has a third, the one around those two.</summary>
    internal const string SeatLike = "SM_Main/Parry_FullBody", BowLike = "SM_Ground_Bow_Overlay/Bow_Reload", StaffLike = "SM_Air_Bow_Overlay/Bow_Air_Reload", CastLike = "SM_Ranged_Attack_Additive/Bow_Sneak_Reload";
    /// <summary>Seconds in which the body goes over from one to the next, and in which the staff comes back from a spell.</summary>
    internal const float Blends = 0.2f, ComesBack = 0.3f;
    /// <summary>The game leaves each layer of a bow or a staff by itself, 0.3 s before its clip is over, and a clip that starts over is no exception. While it leaves one it
    /// also misses the next that is sent. Ours are one picture in all their frames, the lowered arms too: played this slowly each stays on for minutes, or until the next one comes.</summary>
    internal const float HoldSpeed = 0.001f;
    /// <summary>A spell lives: those clips are drawn so many times faster than they play, and go on for two minutes (SLOW and LASTS in art/anim/aiming.py).</summary>
    internal const float CastSpeed = 0.1f;
    private const string ChannelName = "kiln-warhorse:aim", Program = "locomotion_animation", Capability = "anim.player_states";
    private const double TriesAgain = 1, Forgets = 2;
    /// <summary>The game's own layers for a bow or a staff, and what each is to a rider. They start from somebody on their feet or in the air and take the legs with them: nobody who rides gets one.
    /// F is a spell at the mark, U one with the staff held up.</summary>
    internal static readonly IReadOnlyDictionary<string, AimCast> Draws = new Dictionary<string, AimCast>(StringComparer.Ordinal)
    {
        ["Bow_Reload"] = AimCast.None, ["Bow_Reload_Fast"] = AimCast.None, ["Bow_Shoot"] = AimCast.None, ["Bow_Shoot_SpecialAbility"] = AimCast.None,
        ["Bow_Air_Reload"] = AimCast.None, ["Bow_Air_Reload_Fast"] = AimCast.None, ["Bow_Air_Shoot"] = AimCast.None, ["Bow_Air_Shoot_SpecialAbility"] = AimCast.None,
        ["Bow_Sneak_Reload"] = AimCast.None, ["Bow_Sneak_Reload_Fast"] = AimCast.None, ["Bow_Sneak_Shoot"] = AimCast.None,
        ["Staff_Cast_U_Reload"] = AimCast.None, ["Staff_Cast_F_Reload"] = AimCast.None, ["Staff_Reload_Heal"] = AimCast.None,
        ["Staff_Cast_U_Shoot"] = AimCast.Raised, ["Staff_Cast_F_Shoot"] = AimCast.Beam,
        ["Staff_Channel_U_Start"] = AimCast.Raised, ["Staff_Channel_U_Loop"] = AimCast.Raised, ["Staff_Channel_U_End"] = AimCast.Over,
        ["Staff_Channel_F_Start"] = AimCast.Beam, ["Staff_Channel_F_Loop"] = AimCast.Beam, ["Staff_Channel_F_End"] = AimCast.Over,
        ["Staff_Channel_Flame_Start"] = AimCast.Beam, ["Staff_Channel_Flame_Loop"] = AimCast.Beam, ["Staff_Channel_Flame_End"] = AimCast.Over,
    };

    /// <summary>The game's moves of the whole body for a single spell from a staff, and what the staff does meanwhile. A bow has none; a wand has one for its own spell, with its swing on top as ever.</summary>
    internal static readonly IReadOnlyDictionary<string, AimCast> Singles = new Dictionary<string, AimCast>(StringComparer.Ordinal)
    {
        ["Attack_Fireball_Fast_FullBody"] = AimCast.Beam, ["Attack_Fireball_FullBody"] = AimCast.Beam, ["Attack_Chain_Lightning_FullBody"] = AimCast.Beam, ["Attack_Meteor_FullBody"] = AimCast.Raised,
        ["SM_Attack_Wand_FullBody/Attack_Weapon_Skill"] = AimCast.None,
    };

    /// <summary>What goes on the graph, each with the name it has everywhere else in here: that of its clip.</summary>
    internal static IEnumerable<(string Name, PlayerAnimState State)> States =>
    [
        .. AimSeat.AllSeats.Select(n => (n, new PlayerAnimState(RiderStates.NameOf(n), ClipOf(n), SeatLike) { Loop = !AimSeat.Once.Skip(1).Any(p => AimSeat.Seat(p, 0) == n), BlendIn = Blends })),
        .. AimSeat.AllHolds(AimArms.Bow).Select(n => Layer(n, n, BowLike)), .. AimSeat.AllHolds(AimArms.Staff).Select(n => Layer(n, n, StaffLike)),
        .. AimSeat.AllTurns.Select(n => Layer(n, n, BowLike)), Layer(Lower, Lower, BowLike), Layer(LowerStaff, Lower, StaffLike),
        .. AimSeat.AllBeams.Select(n => Layer(n, n, CastLike, CastSpeed)), .. AimSeat.AllRaised.Select(n => Layer(n, n, StaffLike, CastSpeed)), Layer(LowerCast, Lower, CastLike, blends: ComesBack),
        Layer(RestBeam, Lower, CastLike, blends: ComesBack), Layer(RestHigh, Lower, CastLike, blends: ComesBack),
    ];

    private static (string, PlayerAnimState) Layer(string name, string clip, string like, float speed = HoldSpeed, float blends = Blends) =>
        (name, new PlayerAnimState(RiderStates.NameOf(name), ClipOf(clip), like) { Loop = true, Speed = speed, BlendIn = blends });

    /// <summary>The GUID art/make_aim_pose.py gives a clip: the fifth kind, from its name.</summary>
    internal static string ClipOf(string name) => ClipOn("", name);

    /// <summary>That of a clip for the rider of one animal alone (art/rider_clips.py --animal); "": everyone's.</summary>
    internal static string ClipOn(string animal, string name)
    {
        var names = new Guid("6ba7b810-9dad-11d1-80b4-00c04fd430c8").ToByteArray(bigEndian: true);
        var made = SHA1.HashData([.. names, .. Encoding.UTF8.GetBytes($"kiln-warhorse:clip/{animal}{(animal.Length == 0 ? "" : "/")}rider_{name}")]).AsSpan(0, 16);
        made[6] = (byte)(made[6] & 0x0f | 0x50);
        made[8] = (byte)(made[8] & 0x3f | 0x80);
        return new Guid(made, bigEndian: true).ToString();
    }

    private static SaddleAim? _here;
    private static NetChannel? _channel;

    private sealed class World(WorldKind kind, string capability)
    {
        internal WorldKind Kind { get; } = kind;
        internal string Capability { get; } = capability;
        /// <summary>Why Kiln has no wraps in this world, or null. A dedicated server never has them in a player's own world, and nobody there needs to know.</summary>
        internal string? Lacks;
        internal bool Said;
        internal ProgramWrap? Wrap, Blows;
        internal double TriesAt;
        internal bool Off, NoBlows;
        internal SeatRuns Runs { get; } = new();
        internal OnTheGround Ground { get; } = new();
    }

    private readonly World _server = new(WorldKind.Server, "systems.wraps"), _own = new(WorldKind.Prediction, Systems.PredictionCapability);
    private readonly ConcurrentDictionary<EntityId, AimTold> _riders = new();
    private readonly Dictionary<EntityId, double> _leaving = [];
    /// <summary>The number of the animal they sit on, and for a moment longer: until their body has gone over into standing, the pose is still seen.</summary>
    private readonly ConcurrentDictionary<EntityId, PoseSays> _says = new();
    private volatile int _count;
    private FrozenDictionary<string, uint> _ids = FrozenDictionary<string, uint>.Empty;
    private AimGraph? _graph;
    /// <summary>For each swing that strikes: when its blade passes, how long it takes and how heavy it is.</summary>
    private FrozenDictionary<uint, ((double From, double To) When, double Lasts, double Weight)> _passes = FrozenDictionary<uint, ((double, double), double, double)>.Empty;
    private int _airBlows = -1;
    private BlowFooting? _footing;

    /// <summary>Tried, not asked beforehand: while another mod's states from a file wait for the merge, Capabilities.Is says no to a service that takes ours.</summary>
    internal static void Define(BootContext boot, Logger log)
    {
        try
        {
            var refused = States.Concat(SaddleFight.States).Select(s => (s.Name, Made: PlayerAnimStates.Define(s.State))).Where(d => d.Made.Status is not (PlayerAnimStateStatus.Pending or PlayerAnimStateStatus.Live)).ToArray();
            if (refused.Length > 0) log.Warn($"{refused.Length} of the rider's aims could not be staged, {refused[0].Name} for one: {refused[0].Made.Reason}");
        }
        catch (KilnUnavailableException) { }                                              // Find says it, once the mod is loaded
    }

    internal static void Attach(Logger log)
    {
        _here = new SaddleAim(log);
        _channel = Network.Channel(ChannelName, version: "6").Register<RiderShowsMessage>((m, _) => _here?.Take(_here._own, m.Rider, m.Told), NetDirection.ToClient);
        _here.Find();
        // A player's own game hears from the server that they got off. Without a connection it never does, and on the next server they may have the same number, on foot.
        Network.Disconnected += Left;
        _channel.Ready += Joined;
    }

    private static void Left(NetPeer server) => _here?.Forget();

    // On a player who hosts, it is raised for each friend who joins too.
    private static void Joined(NetPeer peer)
    {
        if (peer.IsServer) _here?.Forget();
    }

    internal static void Detach()
    {
        Network.Disconnected -= Left;
        if (_channel is { } channel) channel.Ready -= Joined;
        if (_here is { } here)
            foreach (var wrap in (ProgramWrap?[])[here._server.Wrap, here._server.Blows, here._own.Wrap, here._own.Blows]) wrap?.Dispose();
        (_here, _channel) = (null, null);
    }

    /// <summary>The tick thread, every step.</summary>
    internal static void Tick() => _here?.Begin(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

    /// <summary>On the server: what this player's body shows from now on.</summary>
    internal static void Tell(EntityId rider, in AimShown shown)
    {
        if (_here is not { } here) return;
        var last = here._riders.GetValueOrDefault(rider, AimTold.Off);
        var told = here.Numbers(shown, last.Says);
        if (told == last) return;
        here.Take(here._server, rider, told);
        _channel?.SendTo(rider, new RiderShowsMessage(rider, told));
    }

    internal static AimArms ArmsOf(EntityId rider) => _here?._graph is { } graph && Kiln.World.Available && Kiln.World.ReadBytes(rider, AimPlaces.Sets) is { } sets ? graph.At.ArmsOf(sets) : AimArms.None;
    internal static bool HasRoom(EntityId rider) => _here?._graph is not { } graph || !Kiln.World.Available || Kiln.World.ReadBytes(rider, AimPlaces.Actor) is not { } actor || graph.At.HasRoom(actor);

    /// <summary>On the server: a swing plays on them, and a change of the legs under it would end it.</summary>
    internal static bool Swings(EntityId rider) => _here is { } here && here._server.Runs.Swings(rider, Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);

    /// <summary>On the server: since when their body has been in our state, by its own clock; null: it isn't, or nobody knows.</summary>
    internal static double? SitsSince(EntityId rider) => _here?._server.Runs.Since(rider);

    // A clip this game didn't take: the riding clip stays, and nothing lies over arms that hold the reins.
    private AimTold Numbers(in AimShown shown, PoseSays last)
    {
        uint Id(string? name) => name is null ? 0 : _ids.GetValueOrDefault(name);
        var seat = Id(shown.Seat);
        return shown.Pose is null ? AimTold.Off : new AimTold(Id(shown.Pose), seat, seat == 0 ? 0 : Id(shown.Hold), Id(shown.Turn), shown.Arms, RiderRoom.Says(seat == 0 ? shown.Pose : shown.Seat!, last), shown.Again);
    }

    /// <summary><paramref name="world"/>: where this side shows it.</summary>
    private void Take(World world, EntityId rider, AimTold told)
    {
        if (rider.IsNone) return;
        if (told.Pose != 0 && world.Lacks is { } why) Say(world, why);
        if (told.Says != default) _says[rider] = told.Says;
        else if (told != AimTold.Off) _says.TryRemove(rider, out _);
        // Kiln begins their pose once more, and this time that has to get through. On a player who hosts, both worlds hear it from the first.
        if (_riders.TryGetValue(rider, out var last) && last.Again != told.Again)
        {
            _server.Runs.Forget(rider);
            _own.Runs.Forget(rider);
        }
        _riders[rider] = told;
        _count = _riders.Count;
        lock (_leaving)
        {
            // Whoever gets off still has to lower the weapon: they are forgotten a little later.
            if (told == AimTold.Off && world == _server) RiderReach.Gone(rider);
            if (told == AimTold.Off) _leaving[rider] = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency + Forgets;
            else _leaving.Remove(rider);
        }
    }

    /// <summary>Nobody sits, as far as this game knows.</summary>
    private void Forget()
    {
        lock (_leaving) _leaving.Clear();
        _riders.Clear();
        _says.Clear();
        _count = _riders.Count;
        _server.Runs.Forget();
        _own.Runs.Forget();
    }

    /// <summary>Every pose Kiln seats a rider in, on whichever animal: what plays on them then is no spell, and a blow lies over it.</summary>
    internal static IEnumerable<string> Poses => RiderPose.Clips.Concat(RiderPose.Others).Select(c => c.Name)
        .Concat(Mounts.All.SelectMany(mount => mount.Rider.InTheAir.Keys.Select(mount.Rider.Full))).Distinct(StringComparer.Ordinal);

    /// <summary>Those of them with a seat for aiming, on an animal with a back of its own too.</summary>
    internal static IEnumerable<string> Seated => AimSeat.Strides.Keys.Concat(AimSeat.Once).Concat(Mounts.All.SelectMany(mount => mount.Rider.Aimed)).Distinct(StringComparer.Ordinal);

    private void Find()
    {
        var states = States.Concat(SaddleFight.States).ToArray();
        var found = states.Select(s => s.Name).Concat(Poses).Select(n => (Name: n, Info: PlayerAnimStates.Find(SaddlePolicy.ModId, RiderClips.StateFor(n)))).ToArray();
        var missing = found.Take(states.Length).Where(f => f.Info is not { Status: PlayerAnimStateStatus.Live }).ToArray();
        if (missing.Length == states.Length && !Capabilities.Is(Capability))
        {
            log.Warn($"Riders have no pose for aiming here, everything else of a ride is as ever: {Capabilities.Why(Capability)}");
            return;
        }
        if (AimPlaces.Ask(out var why) is not { } places)
        {
            log.Warn($"Riders stand while they aim: {why}");
            return;
        }
        _ids = found.Where(f => f.Info is { Status: PlayerAnimStateStatus.Live }).ToFrozenDictionary(f => f.Name, f => f.Info!.Id, StringComparer.Ordinal);
        static FrozenDictionary<uint, AimCast> OfTheGame(IReadOnlyDictionary<string, AimCast> names, PlayerAnimStateKind kind) =>
            names.SelectMany(d => PlayerAnimStates.FindGameStates(d.Key).Where(s => s.Kind == kind).SelectMany(s => s.Ids).Where(i => i != 0).Select(i => (Id: i, Cast: d.Value)))
                .GroupBy(d => d.Id).ToFrozenDictionary(d => d.Key, d => d.First().Cast);
        static IEnumerable<uint> NumbersOf(string attack) => PlayerAnimStates.FindGameStates(attack).Where(s => s.Kind == PlayerAnimStateKind.State).SelectMany(s => s.Ids);
        var blows = new Strikes(_ids, NumbersOf);
        var singles = OfTheGame(Singles, PlayerAnimStateKind.State);
        var graph = new AimGraph(places, new AimLayers(_ids), Poses.Where(_ids.ContainsKey).Select(n => _ids[n]).ToFrozenSet(), Seated.Where(_ids.ContainsKey).Select(n => _ids[n]).ToFrozenSet(),
            OfTheGame(Draws, PlayerAnimStateKind.Overlay), singles.Concat(blows.Actions.Except(singles.Keys).Select(a => KeyValuePair.Create(a, AimCast.None))).ToFrozenDictionary(), blows);
        _graph = graph;
        _passes = _ids.Where(i => i.Key.StartsWith(SaddleFight.Root, StringComparison.Ordinal)).Select(i => (i.Value, i.Key, When: SaddleFight.Passes(i.Key))).Where(i => i.When is not null)
            .ToFrozenDictionary(i => i.Value, i => (i.When!.Value, SaddleFight.Lasts(i.Key), SaddleFight.Weight(i.Key)));
        _airBlows = AirBlows.Ask();
        if (_airBlows < 0) log.Warn("Where this game counts blows in the air is not known here: a rider strikes once, and again only after they got off.");
        _footing = BlowFooting.Ask();
        if (_footing is null) log.Warn("Where this game keeps who stands on the ground is not known here: the heavy blow of a rider meets nobody.");
        if (places.Numbers is null && Mounts.All.Any(mount => !mount.Rider.Shared)) log.Warn("Where this game keeps the numbers of a pose is not known here: while they aim or strike, riders of other animals than a horse sit as on a dragon.");
        if (graph.Draws.Count == 0) log.Warn("The game's own moves for a draw and a shot are not known here: a rider's legs twitch as they aim.");
        if (graph.Singles.Count == 0) log.Warn("The game's own moves for a single spell are not known here: a rider stands up for one.");
        var unknown = SaddleFight.Attacks.Keys.Where(a => !NumbersOf(a).Any(n => n != 0)).ToArray();
        if (unknown.Length > 0) log.Warn($"{unknown.Length} of the game's own moves for a blow are not known here, {unknown[0]} for one: a rider stands up for those.");
        if (missing.Length > 0) log.Warn($"{missing.Length} of {states.Length} ways to sit and aim are not live here, {missing[0].Name} for one: {missing[0].Info?.Reason ?? "not defined in this boot"}");
        else log.Info($"All {states.Length} ways to sit and aim are live.");
    }

    private void Begin(double now)
    {
        if (_graph is null) return;
        if (_leaving.Count > 0)
            lock (_leaving)
                foreach (var (rider, _) in _leaving.Where(l => now > l.Value).ToArray())
                {
                    _leaving.Remove(rider);
                    if (!_riders.TryRemove(new(rider, AimTold.Off))) continue;
                    _says.TryRemove(rider, out _);
                    _count = _riders.Count;
                    // Whoever left the game takes no step any more in which their body would tell that the ride is over.
                    _server.Runs.Forget(rider);
                    _own.Runs.Forget(rider);
                }
        Begin(_server, now);
        Begin(_own, now);
    }

    private void Begin(World world, double now)
    {
        var (aims, strikes) = (world.Wrap is null && !world.Off, world.Blows is null && !world.NoBlows && _airBlows >= 0);
        if (!aims && !strikes || now < world.TriesAt) return;
        world.TriesAt = now + TriesAgain;
        world.Lacks = Capabilities.Is(world.Capability) ? null : Capabilities.Why(world.Capability);
        if (world.Lacks is not null) return;
        if (aims) Put(world, Program, ref world.Wrap, () => _count > 0, w => w.AfterEach((ref EntityView e) => Show(world, ref e)), why => Off(world, why), "Riders keep their seat while they aim");
        if (strikes) Put(world, AirBlows.Program, ref world.Blows, () => _count > 0 || world.Ground.Holds, w => w.BeforeEach((ref EntityView e) => Free(world, ref e)).AfterEach((ref EntityView e) => Lift(world, ref e)), why => OffBlows(world, why), "Riders strike as often as they like");
    }

    private void Put(World world, string program, ref ProgramWrap? at, Func<bool> when, Action<ProgramWrap> stage, Action<string> off, string says)
    {
        try
        {
            // Not yet: in the main menu there is no world.
            if (Systems.Wrap(program, new WrapOptions { World = world.Kind }) is not { Ok: true, Wrap: { } wrap }) return;
            at = wrap;
            wrap.Disabled += e => off($"{e.Stage}: {e.Reason}");
            stage(wrap.When(_ => when()));
            log.Info($"{says} ({world.Kind}).");
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { off(e.Message); }
    }

    private void OffBlows(World world, string why)
    {
        if (world.NoBlows) return;
        world.NoBlows = true;
        log.Warn($"A rider strikes once, and again only after they got off ({world.Kind}): {why}");
    }

    private void Off(World world, string why)
    {
        world.Off = true;
        Say(world, why);
    }

    private void Say(World world, string why)
    {
        if (world.Said) return;
        world.Said = true;
        log.Warn($"Riders stand while they aim ({world.Kind}): {why}");
    }

    // On the game's own threads, like the next one: before the game looks at the keys. Marked, as the game marks it: what a player's own game starts from comes from the server.
    private void Free(World world, ref EntityView e)
    {
        if (!_riders.TryGetValue(e.Entity, out var told)) return;
        if (AirBlows.Counted(told, ref Unsafe.AsRef(in e.Read<byte>(AirBlows.State)), _airBlows)) Unsafe.Add(ref e.Write<byte>(AirBlows.State), _airBlows) = 0;
        // Unmarked: it is taken back in the same step, and nobody is to be sent it. Once either half of this is off, neither is done.
        if (_footing is { } at && !world.NoBlows && e.Has(OnTheGround.Actor) && e.Has(OnTheGround.Input))
            world.Ground.Puts(e.Entity, told, ref Unsafe.AsRef(in e.Read<byte>(OnTheGround.Actor)), ref Unsafe.AsRef(in e.Read<byte>(OnTheGround.Input)), at);
    }

    private void Lift(World world, ref EntityView e)
    {
        if (_footing is { } at && e.Has(OnTheGround.Actor)) world.Ground.TakesOff(e.Entity, ref Unsafe.AsRef(in e.Read<byte>(OnTheGround.Actor)), at);
    }

    // On the game's own threads, one player at a time. A player's own game works the same step out more than once: what is done here comes out the same each time.
    private void Show(World world, ref EntityView e)
    {
        if (_graph is not { } graph || !_riders.TryGetValue(e.Entity, out var told)) return;
        ref var actor = ref Unsafe.AsRef(in e.Read<byte>(AimPlaces.Actor));
        var says = _says.GetValueOrDefault(e.Entity);
        if (graph.Lacks(says, ref actor, ref Unsafe.AsRef(in e.Read<byte>(AimPlaces.Body)))) graph.Write(says, ref actor, ref e.WriteUnmarked<byte>(AimPlaces.Body));
        var change = graph.Step(world.Runs, e.Entity, told, ref actor, ref Unsafe.AsRef(in e.Read<byte>(AimPlaces.Body)), Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        // Unmarked: the game saves none of these, and sends them on from a component of their own.
        if (change is not { } now) return;
        graph.Write(now, told, ref e.WriteUnmarked<byte>(AimPlaces.Body));
        if (now is { Blow: not 0, Again: false } && world.Kind == WorldKind.Server && _passes.TryGetValue(now.Blow, out var passes)) RiderReach.Swings(e.Entity, graph.Blows.SideOf(told.Turn), passes.When, passes.Lasts, passes.Weight);
    }
}
