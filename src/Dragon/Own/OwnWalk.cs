// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The way she walks where her rider looks: straight there if she can, else round what stands in it, as near to that as there is room for her. She goes in wide bends and needs some metres until she
/// stands, so each way is gone along beforehand, stride by stride, as her clips would take her. Where she could stand to land she can walk: what counts is <see cref="OwnBox.Fills"/>.
/// </summary>
internal sealed class OwnWalk(IOwnLand land)
{
    /// <summary>Where she is and how she goes.</summary>
    /// <param name="Turns">How far she is into a bend, -1 to 1.</param>
    /// <param name="Straight">Metres she still goes the way she looks before she can turn.</param>
    internal readonly record struct Start(Vector3 Feet, float Yaw, float Turns, float Straight);

    private static readonly (float Speed, float Turns) s_walks = DragonTables.Of(OwnGround.Walk.Name)!.Walks;
    /// <summary>Seconds from one look at the land to the next, along a way.</summary>
    private const float Stride = 0.4f;

    /// <summary>What stands about her, and how far that is from her now: she may be too near to something already, and is only kept from going nearer.</summary>
    private readonly List<(Vector3 Min, Vector3 Max, float Away)> _stand = [];
    private readonly List<(Vector3 Min, Vector3 Max)> _near = [];
    /// <summary>The side on which she went round the last thing: the next one, too, if both are as good.</summary>
    private int _side = 1;
    internal IReadOnlyList<Vector3> Bystanders { get; set; } = [];

    /// <summary>One step of how far she is into a bend, towards a way so many degrees beside hers.</summary>
    internal static float Bends(float turns, float off, float seconds) => turns + Math.Clamp(Math.Clamp(off / 25, -1, 1) - turns, -1.6f * seconds, 1.6f * seconds);

    /// <summary>Degrees beside the way asked for on which there is room for her, the least there are; null: there is no such way.</summary>
    /// <param name="needs">Metres until she could stand again.</param>
    /// <param name="most">No farther beside it than this. 0: straight on only.</param>
    internal float? Looks(in Start from, float asked, float needs, OwnBoxes boxes, float size, float most = OwnNumbers.WalksBeside)
    {
        var far = MathF.Max(OwnNumbers.WalksLook * size, needs);
        var reach = far + OwnNumbers.RiddenFree * size;
        var feet = from.Feet;
        boxes.Near(feet.X - reach, feet.X + reach, feet.Z - reach, feet.Z + reach, _near);
        _stand.Clear();
        foreach (var (min, max) in _near) _stand.Add((min, max, OwnBox.Of(min, max, feet, 0).Away));

        // The first way that is free as far as she looks; else the one on which she comes clearly farther than on those before it. And the same where only what is solid of her has room.
        (float Far, float Off) wide = default, close = default;
        Tries(from, asked, 0);
        if (most > 0)
        {
            foreach (var off in OwnNumbers.WalksRound)
                for (var i = 0; i < 2 && off <= most && wide.Far < far; i++) Tries(from, asked, i == 0 ? off * _side : -off * _side);
            // The way she looks already: after a step on the spot that is the one she has turned to.
            if (wide.Far < needs && HuntWay.Off(asked, from.Yaw) is var own && MathF.Abs(own) <= OwnNumbers.WalksBeside) Tries(from, asked, own);
        }
        var best = wide.Far >= needs ? wide : close;
        if (best.Far < needs) return null;
        if (best.Off != 0) _side = MathF.Sign(best.Off);
        return best.Off;

        void Tries(in Start start, float to, float off)
        {
            var (w, c) = Goes(start, to + off, far, needs, size, off != 0);
            if (w > wide.Far + size) wide = (w, off);
            if (c > close.Far + size) close = (c, off);
        }
    }

    /// <summary>Metres she can go that way with room for her wings, and with room for her body alone.</summary>
    /// <param name="herself">Nobody has asked for this one: then not into Shroud that kills.</param>
    private (float Wide, float Close) Goes(in Start from, float way, float far, float needs, float size, bool herself)
    {
        var (feet, yaw, turns, straight) = from;
        var pace = s_walks.Speed * size * Stride;
        Span<float> highs = stackalloc float[OwnNumbers.WalksStrides];
        highs.Fill(feet.Y);
        float? wide = null;
        Vector3? stops = null;
        var (gone, steep) = (0f, false);
        for (var i = 0; gone < far; i++)
        {
            if (gone >= straight)
            {
                turns = Bends(turns, HuntWay.Off(yaw, way), Stride);
                yaw += s_walks.Turns * turns * Stride;
            }
            var next = feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw)) * pace;
            if (land.Ground(next + Vector3.UnitY * 5) is not { } ground) break;
            next.Y = (float)ground;
            if (Bystanders.Count > 0 && (!OwnBeside.CanStep(feet, next, size, Bystanders) ||
                land.Wet(next) || land.Deadly(next) != false)) break;
            // No higher than she steps from one stride to the next, and no steeper than she climbs over several.
            ref var before = ref highs[i % highs.Length];
            if (MathF.Abs(next.Y - feet.Y) > OwnNumbers.WalksHigh * size || MathF.Abs(next.Y - before) > highs.Length * pace * OwnNumbers.WalksSteep)
            {
                steep = true;
                break;
            }
            before = next.Y;
            // And not across a slope that nobody walks up: aslant every face of rock is less steep.
            if (i % 4 == 3)
            {
                var side = Vector3.Transform(Vector3.UnitX, HuntWay.Level(yaw)) * (OwnNumbers.WalksWide * size);
                if (land.Ground(next + side + Vector3.UnitY * 5) is { } right && land.Ground(next - side + Vector3.UnitY * 5) is { } left &&
                    new Vector2((next.Y - highs[(i + 4) % highs.Length]) / (4 * pace), (float)(right - left) / (2 * OwnNumbers.WalksWide * size)).Length() > OwnNumbers.WalksSteepest)
                {
                    steep = true;
                    break;
                }
            }
            if (wide is null && Stands(next, OwnNumbers.RiddenFree, size)) wide = gone;
            if (Stands(next, OwnNumbers.SolidWide, size)) break;
            (feet, gone) = (next, gone + pace);
            if (stops is null && gone >= needs) stops = feet;
        }
        // Before a face of rock, not with her forefeet up on it and the others in the air (lab 74).
        if (steep) gone = MathF.Max(0, gone - OwnNumbers.WalksWide * size);
        if (stops is not { } there || gone < needs) return (MathF.Min(wide ?? gone, gone), gone);
        // Rock and walls, over the first part of the way and over the rest of it.
        var over = Vector3.UnitY * OwnNumbers.WalksOver * size;
        if (land.Wet(there) || land.Clear(from.Feet + over, there + over) == false || herself && (land.Deadly(there) == true || land.Deadly(feet) == true)) return default;
        if (gone > needs + pace && (land.Wet(feet) || land.Clear(there + over, feet + over) == false)) gone = needs;
        return (MathF.Min(wide ?? gone, gone), gone);
    }

    /// <summary>Something would go through her there, and more than it does now.</summary>
    private bool Stands(Vector3 feet, float near, float size)
    {
        var round = near * size;
        foreach (var (min, max, away) in _stand)
        {
            if (min.X > feet.X + round || max.X < feet.X - round || min.Z > feet.Z + round || max.Z < feet.Z - round) continue;
            if (OwnBox.Of(min, max, feet, 0) is var box && box.Away < away - 0.05f && box.Fills(size, 0, true, near: near)) return true;
        }
        return false;
    }
}
