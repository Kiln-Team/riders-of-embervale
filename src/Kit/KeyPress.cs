// SPDX-License-Identifier: MIT
// What a key on the screen says back to whoever presses it, for every ride that asks for keys. Three things, one after the other: it goes down with their finger, in their own game, before the server has heard of it;
// it turns green or red by what was asked for; and it says what came of it once the server knows. No colour says anything alone: a right one has a ring that goes out from it, a wrong one shakes and is crossed out.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a rider holds down now.</summary>
[Flags]
internal enum PressedKey { None = 0, Left = 1, Right = 2, Forward = 4, Back = 8, Sprint = 16, Jump = 32, Interact = 64 }

/// <summary>What this player holds down, from the steps of their game to the frames that draw it: a tap that is shorter than a frame is still in one.</summary>
internal sealed class PressedKeys
{
    /// <summary>So far a stick has to be pushed. Two keys at once give 0.7 each. The server asks for as much (<see cref="StabKeys.Pressed"/>, <see cref="DragonRideNumbers.Pushed"/>).</summary>
    internal const float Pushed = DragonRideNumbers.Pushed;

    private int _now, _since;

    internal static PressedKey Of(Vector2 stick, bool sprint, bool jump, bool interact) =>
        (stick.X <= -Pushed ? PressedKey.Left : stick.X >= Pushed ? PressedKey.Right : 0) | (stick.Y <= -Pushed ? PressedKey.Back : stick.Y >= Pushed ? PressedKey.Forward : 0)
        | (sprint ? PressedKey.Sprint : 0) | (jump ? PressedKey.Jump : 0) | (interact ? PressedKey.Interact : 0);

    internal static PressedKey Of(RideAction action) => action switch
    {
        RideAction.Left => PressedKey.Left,
        RideAction.Right => PressedKey.Right,
        RideAction.Forward => PressedKey.Forward,
        RideAction.Back => PressedKey.Back,
        RideAction.Sprint => PressedKey.Sprint,
        RideAction.Jump => PressedKey.Jump,
        RideAction.Interact => PressedKey.Interact,
        _ => PressedKey.None,
    };

    /// <summary>One step of the game (main thread).</summary>
    internal void Step(PressedKey keys)
    {
        Volatile.Write(ref _now, (int)keys);
        Interlocked.Or(ref _since, (int)keys);
    }

    /// <summary>For one frame (render thread).</summary>
    internal PressedKey Take()
    {
        var now = Volatile.Read(ref _now);
        return (PressedKey)(Interlocked.Exchange(ref _since, 0) | now);
    }
}

internal enum KeySays : byte { Nothing, Right, Wrong }

/// <summary>How one key looks at this moment, or what else answers in the same way: the grip, the plate of the dragon's keys. Nothing in it draws.</summary>
internal sealed class KeyPress
{
    internal const double GoesDown = 0.03, ComesUp = 0.09, Fades = 0.2, PopsFor = 0.35, ShakesFor = 0.3;
    private const double Swings = 3;
    private const float ShakesBy = 4;

    private KeySays _said;
    private double _stays;

    /// <summary>1: all the way down.</summary>
    internal double Down { get; private set; }
    /// <summary>What it says, or said last, and how much of that is there.</summary>
    internal KeySays Says { get; private set; }
    internal double Tint { get; private set; }
    /// <summary>1 as it is right, 0 once the ring has gone out. And the same as it is wrong, for the shaking.</summary>
    internal double Pop { get; private set; }
    internal double Shake { get; private set; }
    /// <summary>So far from its place it is while it shakes.</summary>
    internal float Aside => Shake <= 0 ? 0 : (float)(Math.Sin((1 - Shake) * Swings * 2 * Math.PI) * Shake) * ShakesBy;

    /// <param name="says">By what is asked for. It stays as long as that is so.</param>
    internal void Step(bool pressed, KeySays says, double seconds)
    {
        Down = Toward(Down, pressed ? 1 : 0, seconds / (pressed ? GoesDown : ComesUp));
        (Pop, Shake, _stays) = (Toward(Pop, 0, seconds / PopsFor), Toward(Shake, 0, seconds / ShakesFor), Math.Max(0, _stays - seconds));
        // A slip is seen for a moment, also when it was a short one. A right one that is let go is asked for again at once.
        if (says != _said && says != KeySays.Nothing) Tells(says, says == KeySays.Wrong ? ShakesFor : 0);
        _said = says;
        if (says == KeySays.Nothing && _stays <= 0) Tint = Toward(Tint, 0, seconds / Fades);
    }

    /// <summary>That is how it came out, for a moment.</summary>
    internal void Tells(KeySays what, double stays = PopsFor)
    {
        (Says, Tint, _stays) = (what, 1, stays);
        if (what == KeySays.Right) (Pop, Shake) = (1, 0);
        else (Pop, Shake) = (0, 1);
    }

    /// <summary>Another question on this key. Their finger may still be on it.</summary>
    internal void ClearAnswer() => (Says, _said, Tint, Pop, Shake, _stays) = (KeySays.Nothing, KeySays.Nothing, 0, 0, 0, 0);

    /// <summary>Another ride.</summary>
    internal void Clear()
    {
        Down = 0;
        ClearAnswer();
    }

    private static double Toward(double from, double to, double by) => from < to ? Math.Min(to, from + by) : Math.Max(to, from - by);
}

/// <summary>Draws it.</summary>
internal static class KeyLook
{
    internal static readonly Color Right = Color.FromRgba(0x7abb74_ff), Wrong = Color.FromRgba(0xe8604c_ff);
    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff);
    /// <summary>So much smaller is one that is down; so far a ring goes out, and how strong it begins; what a stick's arrow lies on while it is pushed, of the arrow's own room.</summary>
    private const float Sinks = 0.1f, Goes = 6, Rings = 0.85f, Disc = 0.88f;

    internal static Color Tinted(Color plain, KeyPress p) => p.Says == KeySays.Nothing ? plain : HorseHudColors.Mix(plain, p.Says == KeySays.Right ? Right : Wrong, p.Tint);

    /// <summary>A key's cap, as <see cref="KeyCap.Draw"/> has it.</summary>
    /// <param name="alpha">The pen's: it is that again afterwards.</param>
    internal static void Cap(IWildPen pen, double alpha, string key, float x, float y, float high, Color frame, Color ink, KeyPress p, float most = float.PositiveInfinity)
    {
        var (wide, small) = (Math.Min(most, KeyCap.WidthOf(pen, key, high)), 1 - Sinks * (float)p.Down);
        x += p.Aside;
        Box at = new(x - wide * small / 2, y - high * small / 2, wide * small, high * small);
        Ring(pen, alpha, at, high * 0.17f, p);
        pen.Alpha = alpha;
        KeyCap.Draw(pen, key, x, y, high * small, Tinted(frame, p), HorseHudColors.Mix(Tinted(ink, p), Ink, p.Down), wide * small, (float)p.Down);
        Cross(pen, alpha, at, p);
    }

    /// <summary>A controller has no key for it, but a stick that goes there.</summary>
    internal static void Arrow(IWildPen pen, double alpha, string picture, float x, float y, float side, Color colour, KeyPress p)
    {
        var small = side * (1 - Sinks * (float)p.Down);
        x += p.Aside;
        Box at = new(x - small / 2, y - small / 2, small, small), disc = new(x - small * Disc / 2, y - small * Disc / 2, small * Disc, small * Disc);
        Ring(pen, alpha, disc, disc.Width / 2, p);
        colour = Tinted(colour, p);
        if (p.Down > 0)
        {
            pen.Alpha = alpha * 0.45 * p.Down;
            pen.Fill(disc, colour, disc.Width / 2);
        }
        pen.Alpha = alpha;
        pen.Picture(picture, at, HorseHudColors.Mix(colour, Ink, 0.6 * p.Down));
        Cross(pen, alpha, disc, p);
    }

    /// <summary>Under what is right, before it is drawn: it goes out from it and fades.</summary>
    internal static void Ring(IWildPen pen, double alpha, Box round, float corner, KeyPress p)
    {
        if (p.Pop <= 0) return;
        var goes = Goes * (1 - (float)(p.Pop * p.Pop));
        pen.Alpha = alpha * Rings * p.Pop;
        pen.Fill(new(round.X - goes, round.Y - goes, round.Width + 2 * goes, round.Height + 2 * goes), Right, corner + goes);
        pen.Alpha = alpha;
    }

    /// <summary>On the upper right corner of what is wrong.</summary>
    internal static void Cross(IWildPen pen, double alpha, Box on, KeyPress p)
    {
        if (p.Says != KeySays.Wrong || p.Tint <= 0) return;
        var wide = Math.Clamp(on.Height * 0.36f, 13, 22);
        var (x, y) = (on.Right - wide * 0.3f, on.Y + wide * 0.3f);
        pen.Alpha = alpha * p.Tint;
        pen.Fill(new(x - wide / 2, y - wide / 2, wide, wide), Wrong, wide / 2);
        // The pen draws no slanted line: two rows of little squares that overlap.
        const int dots = 9;
        var (arm, dot) = (wide * 0.21f, wide * 0.13f);
        for (var i = 0; i < dots; i++)
        {
            var along = arm * (2f * i / (dots - 1) - 1);
            pen.Fill(new(x + along - dot / 2, y + along - dot / 2, dot, dot), Ink);
            if (i != dots / 2) pen.Fill(new(x + along - dot / 2, y - along - dot / 2, dot, dot), Ink);
        }
        pen.Alpha = alpha;
    }
}
