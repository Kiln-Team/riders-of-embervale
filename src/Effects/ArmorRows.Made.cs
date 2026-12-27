// SPDX-License-Identifier: MIT
// Made by art/tools/armor_effects.py from art/armour/*.effects.json: change it there and run it again.
using Kiln;

namespace WarHorse;

internal static class ArmorRows
{
    /// <summary>What runs on a horse in armour. Places and turns are in the axes of the joint.</summary>
    internal static readonly ArmorRow[] Made =
    [
        new("l1", "l1-heart", Slot.Chest, new(0f, 0.15817f, -0.94439f), new(-0.9998f, 0f, 0f, 0.02015f)) { Breath = new(2, 3, 0.35, 1.5), Held = true },
        new("l1", "l1-flank", Slot.Pelvis, new(-0.42f, 0.09462f, -0.09512f), new(-0.81202f, 0f, 0f, 0.58363f)) { Held = true },
        new("l1", "l1-flank", Slot.Pelvis, new(0.42f, 0.09462f, -0.09512f), new(-0.81202f, 0f, 0f, 0.58363f)) { Held = true },
        new("l1", "l1-motes", Slot.Pelvis, new(0f, 0.50621f, 0.09353f), new(-0.81202f, 0f, 0f, 0.58363f)),
        new("l1", "l1-wake", Slot.Pelvis, new(-0.42f, 0.02827f, -0.07281f), new(0.98687f, 0f, 0f, 0.16149f)) { Speed = new(6.2, 10.5) },
        new("l1", "l1-wake", Slot.Pelvis, new(0.42f, 0.02827f, -0.07281f), new(0.98687f, 0f, 0f, 0.16149f)) { Speed = new(6.2, 10.5) },
        new("l2", "l2-letters", Slot.Chest, new(0.42f, -0.59468f, -0.14407f), new(0.95189f, 0f, 0f, 0.30645f)),
        new("l2", "l2-heart", Slot.Chest, new(-0.1f, 0.01813f, -0.44963f), new(-0.9998f, 0f, 0f, 0.02015f)),
        new("l2", "l2-croup", Slot.Pelvis, new(0f, -0.19041f, -0.25248f), new(-0.81202f, 0f, 0f, 0.58363f)),
        new("l2", "l2-wake", Slot.Root, new(0f, 0f, 0f), new(0f, 0f, 0f, 1f)) { Speed = new(5, 11), Air = false, Drives = Drives.Count },
        new("l2", "l2-script", Slot.Generic04, new(0f, 0f, 0f), new(0.25837f, -0.04814f, -0.96469f, 0.01706f)) { Wings = true, Speed = new(10, 24), Air = true, Drives = Drives.Count },
        new("l2", "l2-script", Slot.Generic05, new(0f, 0f, 0f), new(0.04814f, -0.25837f, -0.01706f, 0.96469f)) { Wings = true, Speed = new(10, 24), Air = true, Drives = Drives.Count },
        new("l3", "l3-lantern", Slot.Pelvis, new(-0.565f, 0.52651f, 0.59311f), new(-0.81202f, 0f, 0f, 0.58363f)),
        new("l3", "l3-hem", Slot.Pelvis, new(0f, 0.36572f, 0.77379f), new(-0.81202f, 0f, 0f, 0.58363f)),
        new("l3", "l3-tail", Slot.Pelvis, new(0f, -0.53557f, 0.76037f), new(-0.81202f, 0f, 0f, 0.58363f)) { Speed = new(6.2, 11), Drives = Drives.Count },
        new("l3", "l3-gilt", Slot.Pelvis, new(-0.1f, -0.91723f, -0.06081f), new(-0.81202f, 0f, 0f, 0.58363f)) { Speed = new(6.2, 11), Drives = Drives.Count },
        new("l4", "l4-creep", Slot.Root, new(0f, 0.06f, 0f), new(-0.70711f, 0f, 0f, 0.70711f)) { Air = false },
        new("l4", "l4-mane", Slot.Head, new(0.00877f, -0.28507f, 0.36818f), new(-0.89614f, 0.00548f, 0.01071f, 0.44361f)),
        new("l4", "l4-breath", Slot.Chest, new(0f, 0.24045f, -0.75092f), new(-0.9998f, 0f, 0f, 0.02015f)) { Breath = new(2, 3, 0.35), Held = true },
        new("l4", "l4-wake", Slot.Root, new(0f, 0.07f, -0.8f), new(-0.70711f, 0f, 0f, 0.70711f)) { Speed = new(4.5, 9), Air = false, Drives = Drives.Count },
        new("l4", "l4-torn", Slot.Head, new(0.0102f, -0.36459f, 0.4288f), new(-0.89614f, 0.00548f, 0.01071f, 0.44361f)) { Speed = new(6, 10), Drives = Drives.Count },
        new("l4", "l4-trail", Slot.Generic04, new(0f, 0f, 0f), new(0.25837f, -0.04814f, -0.96469f, 0.01706f)) { Wings = true, Speed = new(6, 16), Air = true, Drives = Drives.Count },
        new("l4", "l4-trail", Slot.Generic05, new(0f, 0f, 0f), new(0.04814f, -0.25837f, -0.01706f, 0.96469f)) { Wings = true, Speed = new(6, 16), Air = true, Drives = Drives.Count },
        new("t5", "armor-mist", Slot.Chest, new(-0.42f, 0.04971f, -0.48839f), new(-0.58423f, 0.3722f, 0.3875f, 0.60826f)) { Wings = false, Breath = new(2, 3, 0.75), Drives = Drives.Count },
        new("t5", "armor-mist", Slot.Chest, new(-0.42f, 0.1261f, -0.64544f), new(-0.58423f, 0.3722f, 0.3875f, 0.60826f)) { Wings = true, Breath = new(2, 3, 0.75), Drives = Drives.Count },
        new("t5", "armor-glow-near", Slot.Chest, new(-0.52f, 0.02095f, -0.51958f), new(-0.9998f, 0f, 0f, 0.02015f)) { Wings = false, Color = new(200, 28, 240), Breath = new(2, 3, 0.35) },
        new("t5", "armor-glow-near", Slot.Chest, new(-0.5f, 0.09975f, -0.73658f), new(-0.9998f, 0f, 0f, 0.02015f)) { Wings = true, Color = new(200, 28, 240), Breath = new(2, 3, 0.35) },
        new("t6", "armor-feathers", Slot.Pelvis, new(0f, -0.14218f, 0.04781f), new(-0.81202f, 0f, 0f, 0.58363f)) { Gaits = [0, 0.0625, 0.25, 0.5, 1], Drives = Drives.Count, Burst = new(16, [ArmorMoment.Land, ArmorMoment.Kick]) },
        new("t7", "armor-embers", Slot.Pelvis, new(0f, -0.85557f, -0.66181f), new(-0.81202f, 0f, 0f, 0.58363f)) { Wings = false, Gaits = [0.11429, 0.11429, 0.28571, 0.57143, 1], Drives = Drives.Count },
        new("t7", "armor-embers-croup", Slot.Pelvis, new(0f, -0.52215f, -0.14092f), new(-0.81202f, 0f, 0f, 0.58363f)) { Wings = true, Gaits = [0.11429, 0.11429, 0.28571, 0.57143, 1], Drives = Drives.Count },
        new("t7", "armor-glow-wide", Slot.Chest, new(0f, 0.19008f, -0.74295f), new(-0.9998f, 0f, 0f, 0.02015f)) { Color = new(255, 148, 72), Breath = new(1.75, 1.75, 0.35, 1.2) },
    ];

    /// <summary>What is seen once, as a clip tells of it: a hoof comes down, the wings beat, it kicks or rears. Each player's own game shows it.</summary>
    internal static readonly ArmorOnce[] Heard =
    [
        new("l1", "l1-print", ArmorMoment.Step, null, new(0f, 0f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 2.2) { From = HorseGait.Canter },
        new("l1", "l1-flare", ArmorMoment.Beat, Slot.Generic02, new(0f, 0f, 0f), new(0.03482f, -0.00842f, -0.99932f, 0.00903f), 0.55),
        new("l1", "l1-flare", ArmorMoment.Beat, Slot.Generic03, new(0f, 0f, 0f), new(0.00842f, -0.03482f, -0.00903f, 0.99932f), 0.55),
        new("l1", "l1-pinion", ArmorMoment.Beat, Slot.Generic04, new(0f, 0f, 0f), new(0.25837f, -0.04814f, -0.96469f, 0.01706f), 1.2),
        new("l1", "l1-pinion", ArmorMoment.Beat, Slot.Generic05, new(0f, 0f, 0f), new(0.04814f, -0.25837f, -0.01706f, 0.96469f), 1.2),
        new("l2", "l2-print", ArmorMoment.Step, null, new(0f, 0.02f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 0.85) { From = HorseGait.Walk },
        new("l2", "l2-beat", ArmorMoment.Beat, Slot.Generic02, new(0f, 0f, 0f), new(-0.00903f, 0.99932f, -0.00842f, 0.03482f), 1),
        new("l2", "l2-beat", ArmorMoment.Beat, Slot.Generic03, new(0f, 0f, 0f), new(-0.99932f, 0.00903f, -0.03482f, 0.00842f), 1),
        new("l2", "l2-kick", ArmorMoment.Kick, Slot.Pelvis, new(0f, -1.00949f, 0.91974f), new(-0.81202f, 0f, 0f, 0.58363f), 0.8),
        new("l4", "l4-print", ArmorMoment.Step, null, new(0f, 0f, 0f), new(0f, 0f, 0f, 1f), 3.32) { From = HorseGait.Walk },
        new("l4", "l4-beat", ArmorMoment.Beat, Slot.Generic02, new(0f, 0f, 0f), new(0.03482f, -0.00842f, -0.99932f, 0.00903f), 1.5),
        new("l4", "l4-beat", ArmorMoment.Beat, Slot.Generic03, new(0f, 0f, 0f), new(0.00842f, -0.03482f, -0.00903f, 0.99932f), 1.5),
        new("l4", "l4-flare", ArmorMoment.Rear, Slot.Chest, new(0f, 0.19887f, -0.71257f), new(-0.9998f, 0f, 0f, 0.02015f), 2.5),
    ];

    /// <summary>What is seen once, at moments the server tells of.</summary>
    internal static readonly ArmorOnce[] Told =
    [
        new("l1", "l1-dawn", ArmorMoment.Arrive, null, new(0f, 0.04f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 3),
        new("l1", "l1-dawn", ArmorMoment.Land, null, new(0f, 0.04f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 3) { Size = 0.7 },
        new("l2", "l2-gather", ArmorMoment.Arrive, null, new(0f, 0f, 0f), new(0f, 0f, 0f, 1f), 1.4),
        new("l2", "l2-gather", ArmorMoment.Up, null, new(0f, 0f, 0f), new(0f, 0f, 0f, 1f), 1.4),
        new("l2", "l2-scatter", ArmorMoment.Leave, null, new(0f, 0f, 0f), new(0f, 0f, 0f, 1f), 2.8),
        new("l2", "l2-seal", ArmorMoment.Mount, null, new(0f, 0.05f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 1.7),
        new("l2", "l2-seal", ArmorMoment.Land, null, new(0f, 0.05f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 1.7) { Size = 1.3 },
        new("l2", "l2-seal", ArmorMoment.Stop, null, new(0f, 0.05f, 0f), new(-0.70711f, 0f, 0f, 0.70711f), 1.7),
        new("l2", "l2-fall", ArmorMoment.Down, null, new(0f, 0f, 0f), new(0f, 0f, 0f, 1f), 1.8),
        new("l4", "l4-overtake", ArmorMoment.Stop, null, new(0f, 0.3f, -1.9f), new(0.70711f, 0f, 0f, 0.70711f), 4.3),
        new("l4", "l4-rise", ArmorMoment.Arrive, null, new(0f, 0.06f, 0f), new(0f, 0f, 0f, 1f), 5),
        new("l4", "l4-sink", ArmorMoment.Leave, null, new(0f, 0.06f, 0f), new(0f, 0f, 0f, 1f), 5.5),
        new("l4", "l4-flare", ArmorMoment.Up, Slot.Chest, new(0f, 0.19887f, -0.71257f), new(-0.9998f, 0f, 0f, 0.02015f), 2.5),
    ];

    /// <summary>What sounds as a clip tells of it.</summary>
    internal static readonly ArmorSound[] HeardSounds =
    [
        new("l2", "l2-crack", ArmorMoment.Kick),
        new("l3", "l3-knife", ArmorMoment.Kick),
        new("l4", "l4-lantern", ArmorMoment.Rear),
    ];

    /// <summary>What sounds at moments the server tells of.</summary>
    internal static readonly ArmorSound[] ToldSounds =
    [
        new("l2", "l2-chord", ArmorMoment.Arrive),
        new("l2", "l2-leaf", ArmorMoment.Stop),
        new("l4", "l4-roots", ArmorMoment.Arrive),
    ];

    /// <summary>What sounds in place of a sound that every horse has, whenever that would be heard.</summary>
    internal static readonly ArmorInstead[] Instead =
    [
        new("l1", "l1-chord", "whinny"),
        new("l1", "l1-chord-3", "whinny"),
        new("l1", "l1-chord-5", "whinny"),
        new("l2", "l2-open", "stirrup"),
        new("l3", "l3-come", "whinny"),
        new("l3", "l3-up", "stirrup"),
        new("l3", "l3-seat", "mount"),
        new("l3", "l3-down", "dismount"),
        new("l4", "l4-whisper", "whinny"),
        new("l4", "l4-breath", "breath-heavy"),
        new("l4", "l4-creak", "mount"),
    ];

    /// <summary>What goes on and on, louder with the speed.</summary>
    internal static readonly ArmorLoop[] Loops =
    [
        new("l1", "l1-choir", 8, 11),
        new("l2", "l2-hum", 0.5, 7),
        new("l2", "l2-ring", 5.5, 11),
        new("l3", "l3-mantle", 4, 10),
        new("l4", "l4-wind", 5, 11),
    ];
}
