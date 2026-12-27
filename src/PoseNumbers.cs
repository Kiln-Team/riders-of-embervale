// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>What the graph of a rider is told.</summary>
/// <param name="Whose">The number that goes with the pose where animals share it (<see cref="RiderRoom.Whose"/>); 0: none.</param>
/// <param name="Gait">Where their pose lies among the gaits of the animal, or lay last (<see cref="Goes.Gait"/>), and <paramref name="Seat"/> how they sit in it (<see cref="Goes.Seat"/>).</param>
/// <param name="Own">How many of those two the pose of this moment has itself: 2 in a gait, 1 (the seat) sitting still, 0 anywhere else. Kiln says these while it plays, and with none of them whose it is.</param>
internal readonly record struct PoseSays(byte Whose = 0, short Gait = 0, short Seat = 0, byte Own = 0);

/// <summary>
/// Where the game keeps the numbers a body's animation graph blends by: a list of places, each an id and its value, up to the first empty one. Kiln puts the numbers of a pose in there itself while the
/// pose plays (<see cref="PlayerAnimStates.SetPoseInput"/>). While a rider aims or strikes the game plays something else, and the pose under it is shown by us (<see cref="SaddleAim"/>): then the number that
/// says whose pose it is (<see cref="RiderRoom.Whose"/>) has to come from us as well.
/// </summary>
/// <param name="At">Bytes from the start of the component to the first place.</param>
/// <param name="Each">Bytes from one place to the next.</param>
/// <param name="Count">How many there are.</param>
/// <param name="Id">Bytes from the start of a place to its id, and to its value.</param>
internal sealed record PoseNumbers(int At, int Each, int Count, int Id, int Value)
{
    /// <summary>Numbers the game gives every player although nothing in their graph reads them (targetLookYaw, ledgeHeight, hitDirection): Kiln puts those of a pose over them, and so do we.</summary>
    internal static readonly uint[] Spare = [0x8A0FF150u, 0x168AF2E0u, 0x232A4502u];

    /// <summary>Asked of the running game; null: this one keeps them otherwise.</summary>
    internal static PoseNumbers? Ask(string component)
    {
        if (GameTypes.Find(component)?.AllFields.Where(f => f.Name == "animationInputs").Select(f => (GameField?)f).FirstOrDefault() is not { } inputs) return null;
        if (inputs.Type.Resolved.AllFields.Where(f => f.Name == "floatInputs").Select(f => (GameField?)f).FirstOrDefault() is not { } list) return null;
        var (all, one) = (list.Type.Resolved, list.Type.Resolved.Inner?.Resolved);
        if (one is null || all.ArrayLength < 2 || Of("hash") is not { } id || Of("value") is not { } value) return null;
        return new(inputs.Offset + list.Offset, one.Size, all.ArrayLength, id, value);

        int? Of(string name) => one!.AllFields.Where(f => f.Name == name && f.Type.Resolved.Size == 4).Select(f => (int?)f.Offset).FirstOrDefault();
    }

    /// <summary>The number has this value here.</summary>
    internal bool Has(ref byte body, uint id, float value)
    {
        for (var at = 0; at < Count && IdAt(ref body, at) is not 0 and var there; at++)
            if (there == id) return Unsafe.ReadUnaligned<float>(ref Place(ref body, at, Value)) == value;
        return false;
    }

    internal bool Has(ref byte body, uint id)
    {
        for (var at = 0; at < Count && IdAt(ref body, at) is not 0 and var there; at++)
            if (there == id) return true;
        return false;
    }

    /// <summary>Writes it: where it is already, else over one that nothing reads, else into the first empty place, but the last one stays the game's.</summary>
    /// <returns>False: there was no place.</returns>
    internal bool Put(ref byte body, uint id, float value)
    {
        var (to, spare) = (-1, -1);
        for (var at = 0; at < Count; at++)
        {
            var there = IdAt(ref body, at);
            if (there == id || there == 0)
            {
                if (there == id || spare < 0 && at + 1 < Count) to = at;
                break;
            }
            if (spare < 0 && Array.IndexOf(Spare, there) >= 0) spare = at;
        }
        if (to < 0) to = spare;
        if (to < 0) return false;
        Unsafe.WriteUnaligned(ref Place(ref body, to, Id), id);
        Unsafe.WriteUnaligned(ref Place(ref body, to, Value), value);
        return true;
    }

    /// <summary>Takes it out, and those behind it move up.</summary>
    internal void Take(ref byte body, uint id)
    {
        var to = 0;
        for (var at = 0; at < Count; at++)
        {
            var there = IdAt(ref body, at);
            if (there == 0) break;
            if (there == id) continue;
            if (to != at) Unsafe.CopyBlockUnaligned(ref Place(ref body, to, 0), ref Place(ref body, at, 0), (uint)Each);
            to++;
        }
        for (; to < Count && IdAt(ref body, to) != 0; to++) Unsafe.InitBlockUnaligned(ref Place(ref body, to, 0), 0, (uint)Each);
    }

    private uint IdAt(ref byte body, int at) => Unsafe.ReadUnaligned<uint>(ref Place(ref body, at, Id));
    private ref byte Place(ref byte body, int at, int field) => ref Unsafe.Add(ref body, At + Each * at + field);
}
