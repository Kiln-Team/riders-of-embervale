// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>The game's tar (<see cref="TarBath"/>). The game sinks whoever stands on such ground: it keeps how deep a body is in <c>ServerSubmerge</c>, lowers the body by it and lifts the shape
/// that meets the ground by as much, so that it can still go. Ours is told its depth there in every step it stands in it, and the game does the rest.</summary>
internal sealed class LiveTar(Logger log)
{
    private const string Meets = "MovementCollider", Sinks = "ServerSubmerge", Speeds = "Movement", Slots = "dataStorage";
    private const int Near = 80, Deeps = 28, PaceSlot = 1, TurnSlot = 11;
    private bool _looked;
    private int _ground = -1, _now = -1, _from = -1, _to = -1, _pace = -1, _turn = -1;
    /// <summary>To whom it is water, and who only turns in it as on land: what is put back on their pace and their turning as long as the game takes it off.</summary>
    private readonly Dictionary<EntityId, Swimmer> _swimmers = [];

    private sealed class Swimmer(TarBath bath, bool goes)
    {
        internal readonly TarBath Bath = bath;
        /// <summary>It gets its pace back too, not only its turning.</summary>
        internal readonly bool Goes = goes;
        internal TarLift Pace, Turn;
    }
    private Task<VoxelMaterialCatalog>? _materials;
    private (WorldPosition At, int Cell) _seen;
    /// <summary>What still keeps the effects off somebody who isn't on its back any more, and until when.</summary>
    private readonly List<(IReadOnlyList<IDisposable> All, long Until)> _spares = [];
    private string? _said;

    /// <summary>How an effect is kept off a body; null: through Kiln (<see cref="Abilities.GrantImmunity"/>).</summary>
    internal Func<EntityId, uint, IDisposable>? Grants { get; set; }

    /// <summary>How many bodies are watched in tar now.</summary>
    internal int Swimmers => _swimmers.Count;

    /// <summary>The front of what the game keeps of how a body meets the world.</summary>
    [InlineArray(Near)]
    private struct Front { private byte _first; }

    /// <summary>What the game keeps of how deep a body stands in the ground.</summary>
    [InlineArray(Deeps)]
    private struct Submerged { private byte _first; }

    /// <summary>Whether a ground's material is this one. No, until the game's list of them has been read.</summary>
    internal bool Is(int cell, TarBath bath) => cell > 0 && Materials is { Available: true } all && all.Get(cell)?.LootItem.Value == bath.Item;

    private VoxelMaterialCatalog? Materials
    {
        get
        {
            try { _materials ??= Content.LoadVoxelMaterialsAsync("en"); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
            return _materials is { IsCompletedSuccessfully: true, Result: var all } ? all : null;
        }
    }

    /// <summary>Only a loaded catalog can rule out tar at a dive site.</summary>
    internal bool MaterialsReady => Materials is { Available: true };

    /// <summary>The game's list of them is still being read.</summary>
    internal bool Reads => Materials is null && _materials is { IsCompleted: false };

    /// <summary>What a look at the ground met: whoever asked for the ground asks about it next.</summary>
    internal void Saw(in VoxelRayHit hit) => _seen = (hit.Position, hit.Voxel & 0xFF);

    /// <summary>Whether the ground that the last look met there is this one; null: it met another place.</summary>
    internal bool? At(WorldPosition ground, TarBath bath) => _seen.At == ground ? Is(_seen.Cell, bath) : null;

    /// <summary>It stands in it, or on it.</summary>
    internal bool Under(EntityId body, TarBath bath) =>
        Looks() && _ground < Near && World.TryRead<Front>(body, Meets, out var front) && Is(front[_ground], bath);

    /// <summary>How deep the game has it now.</summary>
    internal double Sunk(EntityId body) => Looks() && World.TryRead<Submerged>(body, Sinks, out var all) ? BitConverter.ToSingle(((ReadOnlySpan<byte>)all)[_now..]) : 0;

    /// <summary>So many metres are its feet below the top of the ground from this step on; at 0 the game goes on by itself.</summary>
    internal void Lies(EntityId body, double depth)
    {
        if (!Looks() || !World.Available) return;
        // Where the game's own way down begins and ends too: else it goes on with it in the same step.
        World.WriteRaw(body, Sinks, _from, (float)depth);
        World.WriteRaw(body, Sinks, _to, (float)depth);
        World.WriteRaw(body, Sinks, _now, (float)depth);
    }

    private bool Looks()
    {
        if (_looked) return _ground >= 0;
        if (!World.Available || !GameTypes.Available) return false;
        _looked = true;
        var sinks = GameTypes.Find(Sinks);
        if (Place(GameTypes.Find(Meets), "results", "m_value", "groundVoxelTypeId") is not { } ground || Place(sinks, "submergeDepth") is not { } now ||
            Place(sinks, "lerpStartValue") is not { } from || Place(sinks, "lerpEndValue") is not { } to)
        {
            log.Info("Tar is no water to any mount here: this game keeps it elsewhere.");
            return false;
        }
        if (now > Deeps - 4) return false;
        (_ground, _now, _from, _to) = (ground, now, from, to);
        if (GameTypes.Find(Speeds)?.Field(Slots) is { Type: { Kind: GameTypeKind.StaticArray, Inner.Size: 4, ArrayLength: > TurnSlot } } speeds)
            (_pace, _turn) = (speeds.Offset + PaceSlot * 4, speeds.Offset + TurnSlot * 4);
        else log.Info("Tar holds back even the animals that swim in it: this game keeps their pace elsewhere.");
        return true;
    }

    private static int? Place(GameType? type, params ReadOnlySpan<string> names)
    {
        var at = 0;
        foreach (var name in names)
        {
            if (type?.Field(name) is not { } field) return null;
            (at, type) = (at + field.Offset, field.Type);
        }
        return at;
    }

    /// <summary>Tar is water to this body, until it is disposed of: nothing of the tar's comes to it, and it goes and turns there as fast as it is told. Kiln keeps an effect off a body only when it is
    /// put on it, or once when it sees it: a ground gives it again in every step, and it stays. So what it takes is put back (<see cref="TarLift"/>).</summary>
    internal IDisposable? SwimsIn(EntityId body, TarBath bath)
    {
        // Whoever saw to it before gives it back first: a wild one that is tamed.
        if (_swimmers.ContainsKey(body) || KeepsOff(body, bath) is not { } off) return null;
        _swimmers[body] = new(bath, goes: true);
        return new Undone(() =>
        {
            off.Dispose();
            Leaves(body);
        });
    }

    /// <summary>This body turns in the tar as on land, until it is disposed of; all else in there comes to it as the game has it. A player on foot goes back the way they look, however slowly: an animal
    /// needed five seconds to turn round, and went under meanwhile (tar-13).</summary>
    internal IDisposable? TurnsIn(EntityId body, TarBath bath) => _swimmers.TryAdd(body, new(bath, goes: false)) ? new Undone(() => Leaves(body)) : null;

    private void Leaves(EntityId body)
    {
        if (_swimmers.Remove(body, out var mine) && _pace >= 0 && World.Available) Lifts(body, mine, over: true);
    }

    private void Lifts(EntityId body, Swimmer mine, bool over = false)
    {
        var bathes = !over && Under(body, mine.Bath);
        if (!bathes && mine.Pace.Put == 0 && mine.Turn.Put == 0) return;
        if (World.ReadBytes(body, Speeds) is not { } bytes || bytes.Length < _turn + 4) return;
        var (pace, turn) = (BitConverter.ToSingle(bytes, _pace), BitConverter.ToSingle(bytes, _turn));
        if (mine.Goes && (over ? mine.Pace.Ends(pace) : mine.Pace.Step(pace, bathes)) is { } goes) World.WriteRaw(body, Speeds, _pace, (float)goes);
        if ((over ? mine.Turn.Ends(turn) : mine.Turn.Step(turn, bathes)) is { } turns) World.WriteRaw(body, Speeds, _turn, (float)turns);
    }

    private sealed class Undone(Action does) : IDisposable
    {
        private Action? _does = does;
        public void Dispose() => Interlocked.Exchange(ref _does, null)?.Invoke();
    }

    /// <summary>These effects don't come to them, until it is disposed of and so many seconds more. Null where this server can't keep them off, or not yet. The game gives them by the ground, and
    /// Kiln takes them away again a step later: what one of them does at once can still land. What keeps a body alive in tar is its depth.</summary>
    internal IDisposable? KeepsOff(EntityId body, TarBath bath, double after = 0)
    {
        if (bath.Effects.Count == 0 || Grants is null && (!Capabilities.Is("abilities.buffs") || !Capabilities.Is("abilities.buff_list"))) return null;
        List<IDisposable> all = [];
        try
        {
            foreach (var effect in bath.Effects) all.Add(Grants is { } grant ? grant(body, effect) : Abilities.GrantImmunity(body, effect));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            // It is asked for again until it works, and the reason stays the same.
            if (_said != e.Message) log.Info($"The tar sticks to {body}: {e.Message}");
            _said = e.Message;
            foreach (var one in all) one.Dispose();
            return null;
        }
        return new Together(this, all, after);
    }

    /// <summary>Another step of the server.</summary>
    internal void Passes()
    {
        if (Looks() && _pace >= 0)
            foreach (var (body, mine) in _swimmers) Lifts(body, mine);
        if (_spares.Count == 0) return;
        var now = Environment.TickCount64;
        for (var i = _spares.Count - 1; i >= 0; i--)
        {
            if (_spares[i].Until > now) continue;
            var over = _spares[i].All;
            _spares.RemoveAt(i);
            foreach (var one in over) one.Dispose();
        }
    }

    private sealed class Together(LiveTar tar, List<IDisposable> all, double after) : IDisposable
    {
        private bool _over;

        public void Dispose()
        {
            if (_over) return;
            _over = true;
            tar._spares.Add((all, Environment.TickCount64 + (long)(after * 1000)));
        }
    }
}
