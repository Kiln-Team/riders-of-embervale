// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// Where an animal's place goes in a clip that takes it somewhere (made.ways): its feet stand still only when the body goes just so. The clips' makers write it, <see cref="Rows"/> rows a second: metres to its
/// left, metres ahead, and degrees round to its left, all from where it stood and faced as the clip began.
/// </summary>
internal sealed class PlaceWay(double[][] rows)
{
    internal const int Rows = 30;

    internal double Seconds => (rows.Length - 1) / (double)Rows;
    /// <summary>Metres a second it goes at the end: what comes after it goes on with this.</summary>
    internal double Leaves
    {
        get
        {
            var ((right0, ahead0, _), (right1, ahead1, _)) = (At(Seconds - 1.0 / Rows), At(Seconds));
            return Math.Sqrt((right1 - right0) * (right1 - right0) + (ahead1 - ahead0) * (ahead1 - ahead0)) * Rows;
        }
    }

    /// <summary>After so many seconds: metres to its right and ahead, and degrees turned to its right.</summary>
    internal (double Right, double Ahead, double Turned) At(double seconds)
    {
        var at = Math.Clamp(seconds * Rows, 0, rows.Length - 1);
        var row = Math.Min((int)at, Math.Max(0, rows.Length - 2));
        var (a, b, share) = (rows[row], rows[Math.Min(row + 1, rows.Length - 1)], at - row);
        double Mix(int i) => a[i] + (b[i] - a[i]) * share;
        return (-Mix(0), Mix(1), -Mix(2));
    }

    internal static IReadOnlyDictionary<string, PlaceWay> Read(MountPart? ways)
    {
        Dictionary<string, PlaceWay> all = [];
        foreach (var clip in ways?.Names ?? [])
            if (!clip.EndsWith("comment", StringComparison.Ordinal))
                all[clip] = ways!.Rows(clip, 3) is { Length: > 1 } rows ? new(rows) : throw ways!.Wrong(clip, "needs two rows at least");
        return all;
    }
}
