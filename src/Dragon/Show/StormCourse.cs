// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The course of her storm: where the ring of fire is, when each gust comes past, and how hard it blows. The rules on the server, the push on a player's own body and all that is seen and heard
/// of it go by this one, so that they are at the same place. It has no state: everything follows from <paramref name="From"/> and the seconds.
/// <para>All seconds count from the moment she hangs over the middle (<see cref="DragonDoes.Storm"/> <see cref="DragonPhase.Now"/>). Its sign comes <see cref="Sign"/> seconds before: there they are negative.</para>
/// </summary>
/// <param name="From">Metres from the middle to the ring where it lights up: outside everybody. <see cref="DragonSign.Reach"/> of both words says it.</param>
internal readonly record struct StormCourse(float From)
{
    /// <summary>Seconds from the sign, in which the ring lights up far out, to when she hangs there.</summary>
    internal const double Sign = 2.5;
    /// <summary>The ring stands here in the end. It begins so far beyond the farthest of them, no nearer and no farther than this; and it never runs in faster than somebody runs.</summary>
    internal const float Ring = 19, Beyond = 6, Least = 30, Most = 45, RingRuns = 4.8f;
    /// <summary>It is closed at this second, and takes so long at least to run in.</summary>
    internal const double Closed = 3, ClosesFor = 4;
    /// <summary>The seconds at which her wings push: with each one a front goes out from under her, so fast, and is gone so far out.</summary>
    internal static IReadOnlyList<double> Pushes => HuntClips.StormPushes;
    internal const float FrontRuns = 14, FrontTo = 32;
    /// <summary>What a gust is at one place, from when its front is there: it swells, holds, and is gone.</summary>
    internal const double Swells = 0.12, Holds = 0.35, Sinks = 0.35;
    /// <summary>Under her it is still, so far out; from there on it grows, and here it is whole. Beyond the ring it gets less again, but never less than this share.</summary>
    internal const float Eye = 2.5f, EyeTo = 4.5f, Behind = 0.5f;

    /// <summary>All of it is over at this second, and the ring sinks.</summary>
    internal static double Over => HuntClips.StormOver;

    /// <summary>And at this one the last front is gone, and with it all the wind.</summary>
    internal static double Still => Pushes[^1] + FrontTo / FrontRuns + Swells + Holds + Sinks;

    /// <summary>When the ring begins to run in.</summary>
    internal double Starts => Closed - Math.Max(ClosesFor, (From - Ring) / RingRuns);

    /// <summary>Metres from the middle to the ring now. All the ground between here and <see cref="From"/> burns until it is over.</summary>
    internal float RingAt(double t) => float.Lerp(From, Ring, (float)Math.Clamp((t - Starts) / (Closed - Starts), 0, 1));

    /// <summary>The ring runs, and nothing but this is what one sees move.</summary>
    internal bool Closes(double t) => t > Starts && t < Closed;

    /// <summary>Metres from the middle to the front of the <paramref name="push"/>th gust; below 0: it hasn't come yet; <see cref="FrontTo"/>: it is gone.</summary>
    internal static float Front(int push, double t) => (float)Math.Min(FrontTo, (t - Pushes[push]) * FrontRuns);

    /// <summary>0 to 1: how much of a gust there is so far from the middle now.</summary>
    internal static float Gust(double t, float far)
    {
        var most = 0.0;
        foreach (var push in Pushes)
        {
            var since = t - push - far / FrontRuns;
            if (since <= 0) break;
            most = Math.Max(most, since < Swells ? since / Swells : 1 - Math.Clamp((since - Swells - Holds) / Sinks, 0, 1));
        }
        return (float)most;
    }

    /// <summary>0 to 1: how much of the steady wind there is. It rises with her first push and dies away after her last.</summary>
    internal static float Wind(double t) => (float)(Math.Clamp((t - Pushes[0]) / 0.6, 0, 1) * (1 - Math.Clamp((t - Pushes[^1] - Holds) / 0.5, 0, 1)));

    /// <summary>What of it is left at that place: next to nothing under her, all of it from there to the ring, less beyond.</summary>
    internal static float Share(float far) => far < EyeTo ? Math.Clamp((far - Eye) / (EyeTo - Eye), 0, 1) * 0.85f + 0.15f : far <= Ring ? 1 : Math.Max(Behind, 1 - (far - Ring) / 8);
}
