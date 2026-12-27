// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What an animal that swims does to the surface of the game's own water, under what <see cref="SwimWater"/> lays on it: its chest draws a furrow, and the water makes the wake of it by itself, for the animal is faster than
/// the water's rings; each push of its strokes presses a small hollow, and at rest the rings of those run out all round it. Two or three presses (<see cref="IPresses"/>), where a dragon needs forty.
/// </summary>
/// <param name="strong">The one number for all of it: 1 is as it was made.</param>
internal sealed class SwimRipples(IPresses player, SwimShape shape, double strong = SwimRipples.Strong)
{
    /// <summary>The number to correct if it is too much or too little in the game.</summary>
    internal const double Strong = 1;
    /// <summary>In quarters of a metre: the furrow, and the hollow of the hardest push. On the weak side: the game has a loop of its own for what swims, that presses too, and if it runs for these animals both come together.</summary>
    internal const double Furrow = 0.5, Push = 0.3;
    /// <summary>Metres from the camera beyond which it doesn't move the water: the game's own goes 32 m to each side of the player.</summary>
    internal const double Reach = 45;
    /// <summary>Metres a second from which the chest draws one, and at which it is as deep as it gets.</summary>
    internal static readonly (double From, double Full) Goes = (0.4, 1.8);
    /// <summary>A push rises to 1 and sinks again (<see cref="Strokes.Push"/>): how hard it has to be to count, and how weak it has to have become before the next one counts; seconds between two.</summary>
    private const double Hits = 0.35, Rests = 0.15, Between = 0.25;
    private const double PushLasts = 0.12, Fades = 0.12;

    private readonly Lock _lock = new();
    private readonly StillPresses _still = new(player);
    private readonly HeldPress _furrow = new();
    private PictureRate _rate = new();
    private double _pushedAt = double.NegativeInfinity;
    /// <summary>A push is due, on its left (below 0) or its right.</summary>
    private int _side;
    private bool _ready = true, _loaded, _over;
    private WaterWord _word;

    internal int Presses
    {
        get { lock (_lock) return _still.Many + _furrow.Many; }
    }

    /// <summary>The game's own threads, at every picture of it.</summary>
    internal void Drawn(in WaterWord word, double now)
    {
        lock (_lock)
        {
            _rate.Next(now);
            _word = word;
            var hard = Math.Abs(word.Push);
            if (hard < Rests) _ready = true;
            else if (hard >= Hits && _ready && now - _pushedAt >= Between) (_ready, _pushedAt, _side) = (false, now, Math.Sign(word.Push));
            if (_furrow.Many > 0) _furrow.Moves(player, Chest);
        }
    }

    private WorldPosition Chest => Beside(0, shape.Chest - 0.6 * shape.Half);

    private WorldPosition Beside(double aside, double ahead)
    {
        var way = Vector3.Transform(new((float)aside, 0, (float)ahead), _word.Turn);
        return new(_word.At.X + way.X, _word.At.Y, _word.At.Z + way.Z);
    }

    /// <summary>The game's main thread, at every step. <paramref name="word"/>: with no share of anything all of it ends.</summary>
    internal void Step(in WaterWord word, double now)
    {
        lock (_lock)
        {
            if (_over) return;
            if (!_loaded) player.Loads();
            _loaded = true;
            var share = word.Share * strong;
            if (!(share > 0))
            {
                Ends();
                return;
            }
            var pictures = _rate.Pictures;
            _still.Step(now);
            if (_side != 0)
            {
                // Its tail is in the middle, its legs are by turns on either side.
                var aside = shape.Push <= -shape.Rump ? 0 : _side * 0.7 * shape.Half;
                var strength = WaterPress.Once(Push * share, PushLasts, Fades, pictures);
                _side = 0;
                _still.Lays(Beside(aside, shape.Push), 0.9 * shape.Half + 0.25, strength, Fades, now + PushLasts);
            }
            // For a moment longer than it is drawn it still counts as one that swims: a furrow that stands still would be a hole.
            var wide = WaterPress.Joins(1.5 * shape.Half, _word.Speed, pictures);
            var wants = _rate.Stands(now, _word.Speed) ? 0 : WaterPress.Drawn(Furrow * share * AirBurst.Smooth(_word.Speed, Goes.From, Goes.Full), wide, _word.Speed, pictures);
            _furrow.Keeps(player, now, wants, wide, Fades, Chest);
        }
    }

    /// <summary>It is gone, and so is all of this: nothing begins any more.</summary>
    internal void End()
    {
        lock (_lock)
        {
            _over = true;
            Ends();
        }
    }

    /// <summary>It is ashore, dives, or isn't drawn any more.</summary>
    private void Ends()
    {
        _still.Ends();
        _side = 0;
        _furrow.Ends(player);
    }
}
