// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The view from a tamed dragon (<see cref="DragonShots.Steers"/>: 19 m behind her and 5.5 above at the size she is modelled in, so 14 and 4 in the game, 60 degrees high), as numbers a camera can follow by itself.
/// Metres here are the game's. She is twenty tons, so everything is slow and goes far: the view falls back and opens as she gets faster, until her wings are as wide as the picture; in a dive, faster than she can fly on her
/// own wings, it comes in close behind her head and opens wide. What is ahead comes after her in a turn, so she hangs to the inside of it. And what she does goes through it (<see cref="OwnFeel"/>).
/// </summary>
internal static class OwnCamera
{
    /// <summary>Seconds from one word about where it hangs to the next (<see cref="AirHang"/>).</summary>
    internal const double HangsEvery = 1;
    /// <summary>And from one word to the next while it stays over her back out of a dive: that is over in a second and a half.</summary>
    internal const double StaysEvery = 0.2;

    /// <summary>All of it.</summary>
    internal static readonly AirCamera Full = new(
        [
            new(8, -2.2, -3), new(18, -0.5, 0), new(26, 1.8, 4), new(38, 4.2, 11), new(48, 5.2, 16), new(OwnNumbers.Boosts, 5.8, 20),
            // Only a dive is faster, and only that is faster than she likes: it trembles.
            new(60, 5.7, 22.5, 0.02), new(66, 5.4, 25.5, 0.1), new(OwnNumbers.Fastest, 5, 28, 0.11),
        ],
        1.1, (0.12, 6.5, 1.25), (14, 9, 0.9),
        Beat: new(-0.85, 0.8, 0.38, 0.95), Boost: new(-0.5, 2.6, 0.45, 2.2), TakeOff: new(-1.2, 1.5, 0.45, 1.6), Hit: new(-0.6, -1.4, 0.09, 0.9), Landing: new(-0.7, -0.6, 0.14, 0.9))
    {
        Opening = new(-3.2, 1.5, 0.7, 2.6), Top = new(1.4, -2.2, 1.1, 1.9), Brake = new(0.5, -1.8, 0.5, 1.9), Hangs = new(HangsEvery, 2, (-2.4, 3), (2.6, -5.5), -4.5),
        // Some 25 degrees higher than the look alone would have it. Hardly farther off: her wings slam open in that moment, and they are to fill the picture.
        Over = new(7.5, 2, StaysEvery, StaysEvery),
        Knock = new(0.09, 0, 0.07, 0.17),
    };

    /// <summary>For whoever gets sick of it: hardly any width, no tilt, no trembling, and all of it slower.</summary>
    internal static readonly AirCamera Calm = DragonShots.Calm;

    /// <summary>
    /// While they aim her fire: from as far away as always, but round a point high over her head and a little to her right. So her head and the fire out of it are in the picture and nothing of her is
    /// before what they aim at (out/dragon/fly/aim/cover.py: all looks, in level flight, standing, in a dive and leaning). Metres of hers. No lead, no tilt, nothing by speed: the middle of the
    /// picture is what burns.
    /// </summary>
    internal static readonly RideView Aims = new(0, 0.35, DragonNumbers.Turns + new Vector3(3, 0, 7) * DragonNumbers.MadeAt, 10 * DragonNumbers.MadeAt, 19 * DragonNumbers.MadeAt, 0, 9, 60) { Turns = true, Aims = true };
    /// <summary>Seconds in which the view goes back behind her.</summary>
    internal const double AimsBack = 0.7;

    /// <summary>Pulled back and higher for a dive strike and crater climb-out: shows the blast and crater without dipping underground (wrapped in OutOfRock by <see cref="DragonRideCamera"/>).</summary>
    internal static readonly RideView Dive = new(0, 0.45, DragonNumbers.Turns, 11 * DragonNumbers.MadeAt, 31 * DragonNumbers.MadeAt, 0, 14, 68) { Aims = true };
    /// <summary>Seconds in which the view returns behind her on the rim.</summary>
    internal const double DiveBack = 1.1;

    /// <summary>The point that view goes round.</summary>
    /// <param name="at">The point she turns about.</param>
    internal static Vector3 AimsRound(Vector3 at, Quaternion attitude, float size) => at + Vector3.Transform((Aims.Round - DragonNumbers.Turns) * size, attitude) + Vector3.UnitY * Aims.Up * size;

    /// <summary>Null: it stays as far as it is.</summary>
    internal static AirCamera? Of(FlightFeel wanted) => wanted switch { FlightFeel.Full => Full, FlightFeel.Calm => Calm, _ => null };
}
