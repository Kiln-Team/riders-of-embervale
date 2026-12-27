// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// How a burning rock of her dive flies, from the place where it leaves to the place where it bursts, in exactly the seconds the server gives it (<see cref="DragonDoes.Rock"/>). The solid rock is moved by Kiln,
/// step by step, out of the effect's own turn and its "speed"; the fire behind it by shaders/meteor.hlsl out of number1 to number3. Both are worked out here, so that they are at the same place.
/// </summary>
/// <param name="Leaves">How fast it leaves, metres a second in the world's axes.</param>
/// <param name="Seconds">Until it is at its goal.</param>
/// <param name="Gravity">Metres a second a second: how fast it falls (blocks/dragon.vfx.json has the same number twice, in the rock and in what burns behind it).</param>
internal readonly record struct RockFlight(Vector3 Leaves, float Seconds, float Gravity)
{
    /// <summary>The large ones come down steeply, the small ones that she throws up as she climbs out go flat and low.</summary>
    internal const float Steep = 20, Flat = 12;
    /// <summary>Metres a second in the block: "speed" says how many times as fast it leaves.</summary>
    internal const float InBlock = 10;
    /// <summary>One step of the picture. Kiln takes a rock's fall at the end of each step and not in its middle, so it is lower by half a step's fall than the curve: it leaves so much faster.</summary>
    private const float Step = 1 / 60f;
    /// <summary>At most so many are in the air at once.</summary>
    internal const int Most = 14;

    /// <summary>Of a rock's moment <see cref="DragonSign.Hard"/> says which it is: 1 a large one, 0.6 a small one.</summary>
    internal static bool Large(float hard) => hard >= 0.8f;
    /// <summary>And so large are its sign, its burst and the place it leaves burning.</summary>
    internal static float Size(float hard) => Large(hard) ? 1 : 0.64f;

    /// <param name="way">From where it starts to where it bursts, metres.</param>
    internal static RockFlight To(Vector3 way, float seconds, bool large)
    {
        var gravity = large ? Steep : Flat;
        return new((way + new Vector3(0, gravity / 2 * seconds * (seconds + Step), 0)) / seconds, seconds, gravity);
    }

    /// <summary>A meteor of the last act: straight, and as fast from its beginning to its end.</summary>
    internal static RockFlight Straight(Vector3 way, float seconds) => new(way / seconds, seconds, 0);

    /// <summary>Its effect's own up is the way it leaves.</summary>
    internal Quaternion Turn => DragonBreaths.Up(Vector3.Normalize(Leaves));

    /// <summary>The effect's "speed". Kiln multiplies it by the size the effect is played in, and the way is as long for a small rock.</summary>
    internal float Speed(float size) => Leaves.Length() / (InBlock * size);

    /// <summary>Where it is after so many seconds, seen from where it started, if the picture is drawn every <paramref name="step"/> seconds.</summary>
    internal Vector3 At(float t, float step = Step) => Leaves * t - new Vector3(0, Gravity / 2 * t * (t + step), 0);
}
