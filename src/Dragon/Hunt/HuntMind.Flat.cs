// SPDX-License-Identifier: MIT
// Her storm lays the ground under her flat (HuntFlat; out/dragon/rage/FLAT.md), and the fight goes by the new ground at once.
using System.Globalization;
using System.Numerics;

namespace WarHorse;

internal partial interface IHuntHost
{
    /// <summary>The ground so far round that place has been laid anew: what lies on it lies on the new ground.</summary>
    /// <param name="high">How high it is now. Null: as it was.</param>
    void Laid(Vector3 middle, float radius, Func<Vector3, float?> high) { }
}

internal sealed partial class HuntMind
{
    private HuntFlat? _flat;
    private Vector3 _flatUnder;
    private int _flatSeen;
    private readonly List<HuntBody> _down = [];

    /// <summary>The floor her storm lays just now; and the last one it has laid: for tests.</summary>
    internal HuntFlat? Laying => _flat;
    internal HuntFlat? Laid { get; private set; }

    /// <summary>Her storm comes: from its sign on the ground under it is looked at.</summary>
    private void Flattens()
    {
        _flat?.GivesItUp();
        _flat = null;
        if (_floor is not { } floor || _scars is not { } scars || _host.Earth is not { Voxels: { } cells, Destroys: not FireDestroys.Nothing } earth) return;
        scars.Forgets(_under, HuntFlat.Far);
        (_flat, _flatUnder, _flatSeen) = (new(cells, earth, scars.Known, _under, floor.Posts), _under, 0);
    }

    /// <summary>In every step, as long as there is something left to lay.</summary>
    /// <param name="t">The second of her storm.</param>
    private void Lays(double t)
    {
        if (_flat is not { } flat) return;
        flat.Step(t, DownThere());
        if (flat.Changes != _flatSeen)
        {
            _flatSeen = flat.Changes;
            Knows(flat);
        }
        if (!flat.Done) return;
        var (writes, cells, refused) = flat.Written;
        _host.Say(string.Create(CultureInfo.InvariantCulture,
            $"her storm has laid the floor under it: {cells} cells in {writes} writes, {flat.Owing} squares left as they were for who stood there, {refused} refused, {flat.Lifted} put on top; its longest step {flat.Longest:0.0} ms"));
        (_flat, Laid) = (null, flat);
    }

    /// <summary>Who and what stands and lies down there: whoever rides goes with their mount.</summary>
    private List<HuntBody> DownThere()
    {
        _down.Clear();
        foreach (var hunter in _hunters.Values)
            if (!hunter.Now.OnDragon) _down.Add(new(hunter.Now.Entity, hunter.Now.At));
        foreach (var mount in _host.Mounts())
        {
            if (mount.Flies) continue;
            if (!mount.Rider.IsNone) _down.RemoveAll(b => b.Who == mount.Rider);
            _down.Add(new(mount.Entity, mount.At));
        }
        _host.Earth?.Others(_flatUnder, HuntFlat.Far + 3, _down);
        return _down;
    }

    /// <summary>The ground is other now: where she walks, what counts as a hole, where her dive can dig, and what burns on it.</summary>
    private void Knows(HuntFlat flat)
    {
        _floor!.Laid(flat.Made, _flatUnder, HuntFlat.Far);
        _scars!.Laid(flat.Made, _flatUnder, HuntFlat.Far);
        _holes?.Forgets();
        // A line of her fire that has been filled is none for a later one to run across.
        _trenches.RemoveAll(line => DragonPrey.Flat(line.At + line.Way * ((line.Pieces - 1) * HuntNumbers.SeamEvery / 2) - _flatUnder) <= HuntFlat.Wide);
        foreach (var pool in _pools)
            if (DragonPrey.Flat(pool.At - _flatUnder) <= HuntFlat.Far && flat.Made(pool.At) is { } high) pool.At.Y = high;
        _host.Laid(_flatUnder, HuntFlat.Far, flat.Made);
    }
}
