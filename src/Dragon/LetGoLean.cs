// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace WarHorse;

/// <summary>
/// What Kiln does with a tilted body in a step in which nobody tells it how to lie: it takes its nose and its roll back towards upright, each for itself, about its feet. The step in which somebody is let out of the seat on it is always such
/// a one, and takes them along: six metres ahead of the feet that is half a metre into the ground. Since <see cref="Keeps"/> Kiln leaves it as it lies in that step, and then it mustn't lean: they would be let go in the air, or in the ground.
/// </summary>
internal static partial class LetGoLean
{
    /// <summary>The first Kiln that keeps a body as it lies through such a step: 0.2.0-dev.33.36.</summary>
    internal static readonly (int Major, int Minor, int Patch, int Wave, int Number) Keeps = (0, 2, 0, 33, 36);

    /// <summary>The server's Kiln is older than <see cref="Keeps"/>. One whose version can't be read is taken for an older one.</summary>
    internal static bool Needed(string? kiln)
    {
        if (kiln is null || Version().Match(kiln) is not { Success: true } is_) return true;
        int Part(string name) => int.TryParse(is_.Groups[name].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue;
        var (its, first) = ((Part("major"), Part("minor"), Part("patch")), (Keeps.Major, Keeps.Minor, Keeps.Patch));
        if (its != first) return its.CompareTo(first) < 0;
        // The finished 0.2.0 comes after all of its waves. Something else than a wave, as a Kiln somebody has built for themselves, says nothing.
        if (!is_.Groups["pre"].Success) return false;
        return !is_.Groups["wave"].Success || (Part("wave"), Part("number")).CompareTo((Keeps.Wave, Keeps.Number)) < 0;
    }

    [GeneratedRegex(@"^v?(?<major>\d+)\.(?<minor>\d+)\.(?<patch>\d+)(?<pre>-(?:dev\.(?<wave>\d+)\.(?<number>\d+)(?=[.+]|$))?[^+]*)?(?:\+.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Version();

    /// <summary>So much of each in a sixtieth of a second, and no more than that of so many of them at once.</summary>
    internal const double Levels = 1.5 * Math.PI / 180;
    internal const int LevelsMost = 12;
    /// <summary>Less than this isn't tilted.</summary>
    private const double Upright = 1e-3;

    /// <summary>So much more tilted that one such step brings it exactly to where it lies now.</summary>
    /// <param name="seconds">How long that step will be.</param>
    internal static Quaternion Over(Quaternion lies, double seconds)
    {
        var (heading, nose, roll) = Angles(lies);
        // Not every step is as long as the last ones. Whichever way it is wrong then, their place by its head comes out above the ground and not in it: they fall that bit.
        var steps = nose < 0 ? Math.Ceiling(seconds * 60 - 0.1) : Math.Floor(seconds * 60 + 0.1);
        var by = Math.Clamp(steps, 1, LevelsMost) * Levels;
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)More(nose)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)More(roll)));

        double More(double angle) => Math.Abs(angle) < Upright ? angle : angle + Math.CopySign(by, angle);
    }

    /// <summary>As Kiln reads them: the heading about the world's up, then the nose (down is more than 0), then the roll.</summary>
    internal static (double Heading, double Nose, double Roll) Angles(Quaternion q)
    {
        double x = q.X, y = q.Y, z = q.Z, w = q.W, right = 2 * (x * y + z * w), up = 1 - 2 * (x * x + z * z);
        return (Math.Atan2(2 * (x * z + y * w), 1 - 2 * (x * x + y * y)), Math.Atan2(2 * (x * w - y * z), Math.Sqrt(right * right + up * up)), Math.Atan2(right, up));
    }
}
