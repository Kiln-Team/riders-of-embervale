// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>How a thing hangs on an animal that is at its game: the name of that look, its model (what assets/cook.json calls it, or "item:" and one of the game's), the point of its body (art/kit/blocks.py),
/// and where and how it is turned there, in the joint's own axes.</summary>
internal sealed record PlayHold(string Look, string Model, string Point, Vector3 At, Quaternion Turned)
{
    internal static PlayHold Read(MountPart part, string look = "look") => new(part.Text(look), part.Text("model"), part.Text("at"), Place(part, "hangs"), Turn(part, "hangs_turned"));

    internal static Vector3 Place(MountPart part, string name) => part.Numbers(name, 3) is var p ? new((float)p[0], (float)p[1], (float)p[2]) : default;

    internal static Quaternion Turn(MountPart part, string name) => part.Numbers(name, 4) is var q ? Quaternion.Normalize(new((float)q[0], (float)q[1], (float)q[2], (float)q[3])) : default;
}
