// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A look around for everything one can bump into, in bites: a server has thousands of things loaded, and looking at all of them at once is a jolt for everybody on it.</summary>
internal interface IHuntLook
{
    /// <summary>One bite. Null: there is more to look at.</summary>
    IReadOnlyList<HuntSolid>? Next();
}

/// <summary>Looks for the place of a trap, a little of it in each step, and ends at the first place that fits.</summary>
internal sealed class HuntSearch(IHuntPlace place, WorldPosition from, Vector3 looks)
{
    /// <summary>So far ahead of whoever lays it the bait lies.</summary>
    private const double From = 9;
    /// <summary>So far around the bait anything counts: as far as she needs it free, and the metres it may move aside.</summary>
    private const float Seeks = 44;
    /// <summary>Where a tree is in the way, the trap moves by so much: X further off, Z along her way, and never back onto whoever lays it. She needs 22 m for her wings, so less than 13 m gets round no
    /// tree in the middle; and nobody wants to look for the one place where it fits.</summary>
    private static readonly Vector3[] s_aside = [Vector3.Zero, .. new[] { 5, 9, 13 }.SelectMany(far => Enumerable.Range(0, 8).Select(i => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 45)) * far)).Where(off => off.X > -4)];
    /// <summary>And at each of those places it turns by so many degrees, as long as she doesn't come down closer than that to whoever lays it: between trees there is more often a lane than a clearing.</summary>
    private static readonly float[] s_turns = [0, 25, -25, 45, -45];
    private const float FromLayer = 8.5f;
    /// <summary>So many places are looked at closely, enough for each of <see cref="s_aside"/> on uneven ground, with some twenty looks over the land each; and one is asked about again so often while nobody can tell: a step has only so many looks for everybody.</summary>
    private const int LooksMost = 20, Again = 5;

    private readonly Vector3 _looks = (looks with { Y = 0 }).Length() < 0.01f ? Vector3.UnitZ : Vector3.Normalize(looks with { Y = 0 });
    private IHuntLook? _around;
    private IReadOnlyList<HuntSolid>? _solids;
    private WorldPosition _wanted;
    private WorldPosition? _bait;
    private HuntSolid? _first;
    /// <summary>Why it doesn't fit where it was meant: that is the answer when it fits nowhere.</summary>
    private HuntNo _why;
    private int _aside, _turn, _looked, _asked;
    /// <summary>It stands here; what is still open is beside which post the knot goes, and from how many sides an arrow gets to the nearer one.</summary>
    private HuntTrap? _fits;
    private int? _nearer;

    /// <summary>The trap, once there is a place for it.</summary>
    internal HuntTrap? Trap { get; private set; }

    /// <summary>One step. Null: it goes on. The bait lies ahead of whoever lays the trap, and she comes down across their view, from their left to their right: they see her from the side, and the knot is on the
    /// post nearer to them, unless arrows get to it much better beside the other one.</summary>
    internal HuntNo? Step()
    {
        if (_around is null)
        {
            if (HuntTrap.On(place, from, _looks * (float)From) is not { } wanted) return ++_asked < Again ? null : HuntNo.NotReady;
            if (place.NearBase(wanted)) return HuntNo.AtBase;
            if (place.Deadly(wanted) is true) return HuntNo.Shroud;
            Vector3 round = new(Seeks, 0, Seeks);
            (_wanted, _bait, _asked) = (wanted, wanted, 0);
            // One look around for all the places it is tried at.
            _around = place.Around(HuntTrap.At(wanted, -round - Vector3.UnitY * 4), HuntTrap.At(wanted, round + Vector3.UnitY * 40));
            return null;
        }
        if (_solids is null)
        {
            _solids = _around.Next();
            return null;
        }

        // Last of all the knot. Each post is a step of its own.
        if (_fits is { } fits)
        {
            if (_nearer is not { } nearer)
            {
                _nearer = fits.Reached(place, 0, true);
                if (_nearer < HuntTrap.SidesEnough) return null;
                Trap = fits;
                return HuntNo.None;
            }
            Trap = fits.Reached(place, 1, false) > nearer + 1 && fits.Mirrored(_solids) is { } other ? other : fits;
            return HuntNo.None;
        }

        // One place with all its turns, or one close look.
        var ahead = new Vector3(_looks.Z, 0, -_looks.X);
        for (; _bait is { } bait && _turn < s_turns.Length; _turn++)
        {
            var (seen, way) = (Vector3.Transform(_looks, HuntWay.Level(s_turns[_turn])), Vector3.Transform(ahead, HuntWay.Level(s_turns[_turn])));
            var feet = HuntTrap.At(bait, -way * HuntNumbers.StandsBehind);
            if (_turn != 0 && new Vector2((float)(feet.X - from.X), (float)(feet.Z - from.Z)).Length() < FromLayer) continue;
            if (HuntTrap.InTheWay(_solids, bait, way) is { } solid)
            {
                if (_why == HuntNo.None) (_why, _first) = (HuntNo.Blocked, solid);
                continue;
            }
            var no = HuntTrap.Stands(place, bait, seen, way, out var trap);
            if (no == HuntNo.NotReady && ++_asked < Again) return null;
            _asked = 0;
            if (no == HuntNo.None)
            {
                _fits = trap;
                return null;
            }
            // Where nobody can tell what the land is like nobody can a few metres on.
            if (no == HuntNo.NotReady && _why == HuntNo.None) return no;
            if (_why == HuntNo.None) _why = no;
            if (++_looked == LooksMost) return Ends();
            // Uneven ground is uneven whichever way the trap lies on it, and deadly Shroud is deadly.
            _turn = no is HuntNo.Uneven or HuntNo.Shroud ? s_turns.Length : _turn + 1;
            return null;
        }
        if (++_aside == s_aside.Length) return Ends();
        (_turn, _bait) = (0, HuntTrap.On(place, _wanted, _looks * s_aside[_aside].X + ahead * s_aside[_aside].Z));
        return null;
    }

    private HuntNo Ends()
    {
        if (_first is { } by) place.Blocks(by);
        return _why == HuntNo.None ? HuntNo.Blocked : _why;
    }
}
