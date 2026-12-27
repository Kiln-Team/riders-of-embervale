// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the floor learns while she tears it up: where something was dug it is looked at again, metre by metre and a few in each step, and what has fallen stands in nobody's way.</summary>
internal sealed partial class HuntFloor
{
    /// <summary>One look for each metre of dug ground, and so many of them in a step; and after so many looks in vain one is left as it was.</summary>
    private const int LooksAgainPerStep = 24, Vain = 4;

    private readonly Dictionary<(int, int), float> _fine = [];
    private readonly Queue<(int, int)> _again = [];
    private readonly Dictionary<(int, int), int> _waits = [];

    /// <summary>Something has been dug.</summary>
    internal bool IsDug => _fine.Count > 0;
    /// <summary>So many places still wait to be looked at again.</summary>
    internal int Waiting => _again.Count;

    /// <summary>The ground so far round that place is other now.</summary>
    internal void Changed(Vector3 at, float radius)
    {
        var (x, z) = (at.X - _middle.X, at.Z - _middle.Z);
        var far = radius + 1;
        for (var i = (int)MathF.Floor(x - far); i <= (int)MathF.Ceiling(x + far); i++)
            for (var k = (int)MathF.Floor(z - far); k <= (int)MathF.Ceiling(z + far); k++)
                if ((i - x) * (i - x) + (k - z) * (k - z) <= far * far && _waits.TryAdd((i, k), 0)) _again.Enqueue((i, k));
    }

    private void LooksAgain()
    {
        for (var looks = Math.Min(LooksAgainPerStep, _again.Count); looks > 0; looks--)
        {
            var square = _again.Dequeue();
            var (i, k) = square;
            if (HuntTrap.On(place, trap.Bait, _middle + new Vector3(i, 0, k)) is { } ground) _fine[square] = (float)(ground.Y - trap.Bait.Y);
            else if (++_waits[square] < Vain)
            {
                _again.Enqueue(square);
                continue;
            }
            _waits.Remove(square);
        }
    }

    /// <summary>The height of the ground there as it is now, as far as it has been looked at again.</summary>
    internal float? Height(Vector3 at)
    {
        if (_fine.Count == 0) return First(at, rim: false);
        var (x, z) = (at.X - _middle.X, at.Z - _middle.Z);
        var (i, k) = ((int)MathF.Floor(x), (int)MathF.Floor(z));
        var dug = false;
        float? Corner(int a, int b)
        {
            if (!_fine.TryGetValue((a, b), out var high)) return First(_middle + new Vector3(a, 0, b));
            dug = true;
            return high;
        }
        if (Corner(i, k) is not { } nw || Corner(i + 1, k) is not { } ne || Corner(i, k + 1) is not { } sw || Corner(i + 1, k + 1) is not { } se || !dug) return First(at);
        var (u, v) = (x - i, z - k);
        return float.Lerp(float.Lerp(nw, ne, u), float.Lerp(sw, se, u), v);
    }

    /// <summary>Her storm has laid the ground anew so far round that place: what she dug there is gone, and where it was too uneven for her it may be even now.</summary>
    /// <param name="made">How high it is now. Null: as it was.</param>
    internal void Laid(Func<Vector3, float?> made, Vector3 middle, float radius)
    {
        for (var i = 0; i <= 2 * Cells; i++)
            for (var k = 0; k <= 2 * Cells; k++)
                if (_heights[i, k] is not null && DragonPrey.Flat(Cell(i, k) - middle) <= radius && made(Cell(i, k)) is { } high) _heights[i, k] = high;
        foreach (var (a, b) in _fine.Keys.ToArray())
            if (_middle + new Vector3(a, 0, b) is var at && DragonPrey.Flat(at - middle) <= radius && made(at) is not null) _fine.Remove((a, b));
        if (!Known) return;
        for (var i = 0; i <= 2 * Cells; i++)
            for (var k = 0; k <= 2 * Cells; k++)
                if (DragonPrey.Flat(Cell(i, k) - middle) <= radius + Every) Judges(i, k);
    }

    /// <summary>So far it is under where it was.</summary>
    internal float Dug(Vector3 at) => _fine.Count > 0 && First(at) is { } was && Height(at) is { } now ? Math.Max(was - now, 0) : 0;

    /// <summary>The feet of the trap's posts, from the bait, and those of the harpoon throwers beside them: there the ground stays as it is.</summary>
    internal IEnumerable<Vector3> Posts => trap.Posts.Select(p => new Vector3((float)(p.X - trap.Bait.X), (float)(p.Y - trap.Bait.Y), (float)(p.Z - trap.Bait.Z))).Concat(HuntThrowers.Feet(trap.Ahead, trap.Ground));

    /// <summary>A tree or a rock has fallen: where only it was in her way she may walk now.</summary>
    internal void Gone(EntityId one)
    {
        if (_solids is null || one.IsNone) return;
        List<HuntSolid> fell = [.. _solids.Where(s => s.One == one)];
        if (fell.Count == 0) return;
        _solids.RemoveAll(s => s.One == one);
        foreach (var there in _stands) there?.RemoveAll(s => s.One == one);
        if (!Known) return;
        for (var i = 0; i <= 2 * Cells; i++)
            for (var k = 0; k <= 2 * Cells; k++)
                if (fell.Any(s => Off(s, Cell(i, k)) < WingsNeed)) Judges(i, k);
    }
}
