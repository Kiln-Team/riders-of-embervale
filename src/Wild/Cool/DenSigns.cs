// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One lifetime for everything this den adds. The wet seam drips into the puddle below it.
/// It is scenery, never a voxel edit or a damaging Ember Trail.</summary>
internal sealed class DenSigns : IDisposable
{
    private readonly ICoolHost _host;
    private readonly CoolLife _life;
    private readonly Vents _vents;
    private readonly int _id;
    private readonly List<IDisposable> _marks = [], _prints = [];
    private readonly HashSet<EntityId> _near = [];
    private double _heard;
    private int _track;
    internal WorldPosition Vent { get; }

    internal DenSigns(ICoolHost host, CoolLife life)
    {
        (_host, _life, _vents) = (host, life, host.Rules.Vents);
        Vent = host.Den.Vent;
        _id = _vents.Add(Vent);
    }

    internal void Step(double seconds, IReadOnlyList<WildVisitor> players)
    {
        // Kiln relays a loop only to clients in range when it begins. A den is already
        // awake at 140 m, long before its visitor can see the vent.
        var fresh = false;
        foreach (var who in players)
            if (who.At.DistanceTo(Vent) <= _life.Visible) fresh |= _near.Add(who.Entity);
        if (_near.Count == 0) return;
        _near.RemoveWhere(Gone);
        bool Gone(EntityId player)
        {
            foreach (var who in players)
                if (who.Entity == player && who.At.DistanceTo(Vent) <= _life.Visible + _life.Back) return false;
            return true;
        }
        var den = _host.Den;
        if (fresh || _near.Count == 0)
        {
            Clear(_marks);
            Clear(_prints);
            _track = 0;
            if (_near.Count == 0) { _heard = 0; return; }
            Add(_marks, _life.Hot, Vent, Quaternion.Identity);
            // One effect with two halves: upright on the ground it is the puddle, out from the wall the stain.
            Add(_marks, _life.Wet, den.Puddle, Quaternion.Identity);
            Add(_marks, _life.Wet, den.Stain, WallRide.Rotation(den.Site.Normal, Vector3.UnitY));
        }
        if ((_heard -= seconds) <= 0)
        {
            _heard = _life.HissEvery;
            _host.Hiss(_life.Hiss, Vent, _life.Volume);
        }
        if (!_host.Dusk)
        {
            if (_track > 0) Clear(_prints);
            _track = 0;
            return;
        }
        // Seat the impressions on the actual rock. Stagger both the rays and the effects over steps.
        var up = (_track + 1) * _life.TrackStep;
        if (up >= den.Height) return;
        var side = _track % 2 == 0 ? _life.TrackSide : -_life.TrackSide;
        var y = den.Stone.Y - den.Site.Foot.Y + up;
        var (found, hit, item) = _host.GroundOfDen.Rock(den.Site.At(_life.Out, y, side), den.Site.At(-_life.Out, y, side));
        if (found == Probe.Later) return;
        _track++;
        if (found != Probe.Yes || !_life.Rocks.Contains(item)) return;
        var at = WallSense.Add(hit, den.Site.Normal * (float)_life.Offset);
        var bright = (float)(1 - (1 - _life.Faint) * up / den.Height);
        Add(_prints, _life.Print, at, WallRide.Rotation(den.Site.Normal, Vector3.UnitY), bright);
    }

    private void Add(List<IDisposable> all, string key, WorldPosition at, Quaternion turn, float brightness = 1)
    {
        if (_host.Mark(key, at, turn, _life.Visible + _host.Den.Height, brightness) is { } mark) all.Add(mark);
    }

    private static void Clear(List<IDisposable> all)
    {
        foreach (var mark in all) SaddleCoordinator.Quietly(mark.Dispose);
        all.Clear();
    }

    public void Dispose()
    {
        _vents.Remove(_id);
        Clear(_prints);
        Clear(_marks);
    }
}
