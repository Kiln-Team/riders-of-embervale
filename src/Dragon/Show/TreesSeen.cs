// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The server to everybody near: a dragon brings a tree down.</summary>
/// <param name="At">On its trunk: where she strikes it, or the middle of its flames.</param>
/// <param name="Way">The way she flies, one metre long; nothing: her fire did it.</param>
/// <param name="After">Seconds until she is there: it is felled a moment before.</param>
internal sealed record DragonFellsWord(WorldPosition At, Vector3 Way, float Size, float After) : INetMessage<DragonFellsWord>
{
    public void Encode(NetWriter w) => w.Position(At).Single(Way.X).Single(Way.Y).Single(Way.Z).Single(Size).Single(After);
    public static DragonFellsWord Decode(ref NetReader r) => new(r.Position3(), new(r.Single(), r.Single(), r.Single()), r.Single(), r.Single());

    internal bool Burns => Way == Vector3.Zero;
    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => double.IsFinite(At.X) && double.IsFinite(At.Y) && double.IsFinite(At.Z) && (Burns || Math.Abs(Way.Length() - 1) < 0.01f) && Size is >= 0.2f and <= 3 && After is >= 0 and <= 1;
}

/// <summary>The trees that dragons bring down, on one player's screen: splinters, leaves and dust where her body goes through one, flames up the trunk where her fire does.</summary>
internal sealed class TreesSeen(IBreathScreen screen)
{
    /// <summary>So many wait for their moment at most: a server fells no more than a third of that in a second.</summary>
    internal const int Most = 48;

    private readonly ConcurrentQueue<DragonFellsWord> _heard = new();
    private readonly List<(double At, DragonFellsWord Word)> _due = [];

    /// <summary>Any thread.</summary>
    internal void Hear(DragonFellsWord word)
    {
        if (word.Sound && _heard.Count < Most) _heard.Enqueue(word);
    }

    internal bool Any => !_heard.IsEmpty || _due.Count > 0;

    /// <summary>The game's main thread.</summary>
    internal void Step(double now)
    {
        while (_heard.TryDequeue(out var word))
            if (_due.Count < Most) _due.Add((now + word.After, word));
        for (var i = 0; i < _due.Count; i++)
        {
            var (at, word) = _due[i];
            if (at > now) continue;
            _due.RemoveAt(i--);
            if (word.Burns) screen.Once(DragonKinds.Torch, word.At, Quaternion.Identity, word.Size);
            // On along her way, and a little up.
            else screen.Once(DragonKinds.Fells, word.At, DragonBreaths.Up(Vector3.Normalize(word.Way with { Y = Math.Max(word.Way.Y, -0.3f) } + new Vector3(0, 0.45f, 0))), word.Size);
        }
    }

    /// <summary>The mod goes, or everything begins anew.</summary>
    internal void End()
    {
        _heard.Clear();
        _due.Clear();
    }
}
