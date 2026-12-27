// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The cloud of fire that rolls out from under her when she breathes down between her own hands ("belly_fire"). Where it is at which second is worked out in one way, here and in shaders/cloud.hlsl, which
/// draws it: what burns hurts, and what hurts burns. Its middle walks back under her with the breath while it grows, to <see cref="Full"/> metres on every side; the ground and walls change how far it gets
/// on each of <see cref="Bearings"/> bearings. Seconds are those of the clip. Plain numbers, nothing of the game.
/// </summary>
internal sealed class FireCloud
{
    // ---- as in shaders/cloud.hlsl, by the same names (FireCloudTests compares them). Metres are those of a dragon in the size she is in the game.
    /// <summary>Metres ahead of her feet: its middle at last, and how much further ahead it begins.</summary>
    internal const float Middle = 1, Walks = 3.2f;
    /// <summary>Metres round its middle at last, and how many of them it still has to go when it begins; seconds until then; and how: fast at first.</summary>
    internal const float Full = 11, Opens = 9.5f, Grows = 1.4f, Eases = 1.7f;
    /// <summary>How high it stands in its middle, and by how much less at its rim.</summary>
    internal const float High = 2.9f, Falls = 2.3f;
    /// <summary>From then to then, in seconds of the breath, her body comes down again and presses it flat.</summary>
    internal const float Presses = 1.65f, Lies = 2;
    internal const int Bearings = 14;
    /// <summary>Seconds of the breath until which the patches burn that it leaves.</summary>
    internal const float Cools = 5.9f;
    /// <summary>These patches: metres to her right, ahead, and how wide.</summary>
    internal static readonly IReadOnlyList<Vector3> Patches = [new(0.6f, 2.6f, 1.9f), new(-2.9f, 4.4f, 1.5f), new(4.3f, 0.7f, 1.6f), new(-4.6f, -1.2f, 1.7f), new(1.8f, -4.2f, 1.6f), new(3.6f, 6, 1.4f)];
    /// <summary>What is left of its height then.</summary>
    private const float Pressed = 0.42f;

    // ---- whom it hurts, seconds of the clip
    /// <summary>The breath begins and with it the cloud; from then on it hurts half as much; its rim has gone out; all of it has: nobody is hurt by fire they don't see, so each ends while three quarters of it still burn. The patches burn on until <see cref="Cooled"/>.</summary>
    internal const double From = 1.10, Halves = 2.9, RimGone = 2.95, Until = 3.1, Cooled = 7.0;
    /// <summary>Shares of the way to its front: up to there it hurts in full, and up to there half as much. What licks out beyond is only seen.</summary>
    private const double Core = 0.75, Rim = 0.96;
    /// <summary>A cellar so many metres under it is safe; and so high over the ground the flames of a patch reach.</summary>
    private const double Under = 1.5, Flames = 1.3;

    // ---- the ground
    /// <summary>It rolls over what is lower than this. Two lines so far apart must both be blocked: a tree stops nothing. Metres.</summary>
    private const float Over = 0.9f, Beside = 0.7f;
    /// <summary>All the looks at ground and walls together: Kiln has only so many for a step.</summary>
    internal const int Looks = 70;
    /// <summary>A rim higher or lower than this by so many metres is looked at once more on half its way: is it a slope, or a roof? And two walls that end within so many metres are one.</summary>
    private const float Steep = 1.2f, Alike = 2.5f;
    /// <summary>A wall is found this well, as a share of <see cref="Full"/>, if there are looks enough.</summary>
    private const float Fine = 0.032f;

    /// <summary>For each bearing, 0 ahead and on to her right: how much of <see cref="Full"/> it gets, and how many metres higher the ground lies there. As the picture has them (<see cref="Words"/>).</summary>
    private readonly (float Reach, float Height)[] _lies;
    private readonly float[] _words;
    private readonly Vector3 _right, _nose;
    private double _broken = double.PositiveInfinity;

    private FireCloud(Vector3 root, float yaw, float size, (float, float)[] lies)
    {
        (Root, Yaw, Size) = (root, yaw, size);
        (_nose, _right) = Axes(yaw);
        _words = new float[Bearings / 2];
        _lies = new (float, float)[Bearings];
        for (var i = 0; i < Bearings; i += 2)
        {
            var word = Word(lies[i]) + (Word(lies[i + 1]) << 12);
            _words[i / 2] = word;
            (_lies[i], _lies[i + 1]) = (Read(word & 4095), Read(word >> 12));
        }
    }

    /// <summary>Where her feet stood as it began, which way her nose pointed (degrees, as <see cref="HuntWay.Yaw"/>), and how big she is (<see cref="DragonNumbers.MadeAt"/>).</summary>
    internal Vector3 Root { get; }
    internal float Yaw { get; }
    internal float Size { get; }
    private float Scale => Size / DragonNumbers.MadeAt;

    /// <summary>It begins, at second <see cref="From"/> of the clip: looks once at the ground round her, and it stays as it is.</summary>
    /// <param name="root">Her feet, metres from the bait.</param>
    /// <param name="yaw">The way her nose points, degrees.</param>
    /// <param name="ground">The height of the ground at a place. Null: nobody knows, and it is level.</param>
    /// <param name="clear">Is the line between two places free? Null: nobody knows, and it is.</param>
    /// <param name="size">How big she is.</param>
    internal static FireCloud Begins(Vector3 root, float yaw, Func<Vector3, float?> ground, Func<Vector3, Vector3, bool?> clear, float size = DragonNumbers.MadeAt)
    {
        var looks = 0;
        var scale = size / DragonNumbers.MadeAt;
        var (nose, right) = Axes(yaw);
        // The height a bearing has at its rim; what a line along it goes by, which must not climb onto a roof; and what it gets as the ground lies.
        Span<float> height = stackalloc float[Bearings], line = stackalloc float[Bearings], most = stackalloc float[Bearings], least = stackalloc float[Bearings];
        Span<bool> shut = stackalloc bool[Bearings], alone = stackalloc bool[Bearings];

        Vector3 Way(int i) => nose * MathF.Cos(MathF.Tau * i / Bearings) + right * MathF.Sin(MathF.Tau * i / Bearings);
        Vector3 At(int i, float share) => root + (nose * Middle + Way(i) * (Full * share)) * scale;
        float? Height(int i, float share)
        {
            looks++;
            return ground(At(i, share)) is { } y && float.IsFinite(y) ? y - root.Y : null;
        }
        bool Free(int i, float share, float slope, float beside)
        {
            looks++;
            var (off, up) = (Vector3.Cross(Vector3.UnitY, Way(i)) * beside, Vector3.UnitY);
            return clear(At(i, 0) + off + up * Over, At(i, share) + off + up * (Over + slope * share)) ?? true;
        }

        for (var i = 0; i < Bearings; i++)
        {
            var rim = Height(i, 1) ?? 0;
            (height[i], line[i]) = (rim, rim);
            // The lesser of the two slopes: a hill has both, a roof only one of them.
            if (Math.Abs(rim) > Steep && Height(i, 0.5f) * 2 is { } half && Math.Abs(half) < Math.Abs(rim)) line[i] = half;
            most[i] = Gets(rim);
        }
        for (var i = 0; i < Bearings; i++) shut[i] = !Free(i, most[i], line[i], 0);
        for (var i = 0; i < Bearings; i++) alone[i] = shut[i] && !shut[(i + 1) % Bearings] && !shut[(i + Bearings - 1) % Bearings];
        for (var i = 0; i < Bearings; i++)
            if (alone[i] && looks < Looks && Free(i, most[i], line[i], Beside)) shut[i] = false;

        // How far it gets where something stands: halved again and again, all of them in turn.
        Span<float> over = stackalloc float[Bearings];
        most.CopyTo(over);
        for (var again = true; again && looks < Looks;)
        {
            again = false;
            for (var i = 0; i < Bearings && looks < Looks; i++)
            {
                if (!shut[i] || over[i] - least[i] <= Fine) continue;
                var half = (least[i] + over[i]) / 2;
                if (Free(i, half, line[i], 0) || alone[i] && looks < Looks && Free(i, half, line[i], Beside)) least[i] = half;
                else over[i] = half;
                again = true;
            }
        }
        // Two trees side by side are no wall either. First those that can't be one, for that would end at about the same distance on both bearings; then the rest, if there are looks left.
        for (var i = 0; i < 2 * Bearings && looks < Looks; i++)
        {
            var (it, before, after) = (i % Bearings, (i + Bearings - 1) % Bearings, (i + 1) % Bearings);
            if (!shut[it] || alone[it]) continue;
            var wall = shut[before] && Math.Abs(least[before] - least[it]) * Full < Alike || shut[after] && Math.Abs(least[after] - least[it]) * Full < Alike;
            if (wall == i >= Bearings && Free(it, most[it], line[it], Beside)) shut[it] = false;
        }

        var lies = new (float, float)[Bearings];
        for (var i = 0; i < Bearings; i++) lies[i] = shut[i] ? (least[i], line[i]) : (most[i], height[i]);
        return new(root, yaw, size, lies);
    }

    /// <summary>Level ground and nothing in the way.</summary>
    internal static FireCloud Level(Vector3 root = default, float yaw = 0, float size = DragonNumbers.MadeAt) => Begins(root, yaw, _ => null, (_, _) => null, size);

    /// <summary>A place in the cloud's own axes: to her right, up, ahead of her feet as she stood when it began.</summary>
    internal Vector3 In(Vector3 place)
    {
        var off = place - Root;
        return new(Vector3.Dot(off, _right), off.Y, Vector3.Dot(off, _nose));
    }

    /// <summary>She was struck out of it: from this second of the clip on nothing of it is there.</summary>
    internal void BreaksOff(double second) => _broken = Math.Min(_broken, second);

    /// <summary>How much of its harm somebody gets whose feet are at a place (<see cref="In"/>) at a second of the clip: 0 to 1.</summary>
    internal double Harm(Vector3 point, double second)
    {
        var t = second - From;
        if (!(t > 0) || second >= Until || second >= _broken) return 0;
        var left = (float)Math.Pow(1 - Math.Min(t / Grows, 1), Eases);
        // With a wall close ahead of her it doesn't begin beyond that.
        var (metres, reach, height) = Way(point, Middle + Math.Min(Walks, Opens * _lies[0].Reach) * left);
        var share = metres / ((Full - Opens * left) * reach);
        if (share >= (second < RimGone ? Rim : Core)) return 0;
        var up = point.Y - height * Math.Min(metres / Full, 1.2f);
        if (up < -Under || up > Top(Math.Min(metres / (Full * reach), 1), (float)t) * Scale) return 0;
        return (share < Core ? 1 : 0.5) * (second < Halves ? 1 : 0.5);
    }

    /// <summary>One of the patches it leaves burns at a place (<see cref="In"/>), from <see cref="Halves"/> to <see cref="Cooled"/>.</summary>
    internal bool Burns(Vector3 point, double second)
    {
        if (second < Halves || second >= Cooled || second >= _broken) return false;
        var (metres, reach, height) = Way(point, Middle);
        // Behind a wall it never was.
        if (metres > Full * reach) return false;
        var up = point.Y - height * Math.Min(metres / Full, 1.2f);
        if (up < -Under || up > Flames * Scale) return false;
        foreach (var patch in Patches)
            if (Vector2.DistanceSquared(new(point.X / Scale, point.Z / Scale), new(patch.X, patch.Y)) < patch.Z * patch.Z) return true;
        return false;
    }

    /// <summary>What the look <see cref="DragonKinds.Belly"/> is told of the ground: its number1 to number7, two bearings in each.</summary>
    internal IReadOnlyList<float> Words => _words;

    /// <summary>Metres from a middle, how much of <see cref="Full"/> it gets that way, and how high the ground lies there at its rim.</summary>
    private (float Metres, float Reach, float Height) Way(Vector3 point, float middle)
    {
        var (x, z) = (point.X / Scale, point.Z / Scale - middle);
        var bearing = (MathF.Atan2(x, z) / MathF.Tau + 1) % 1 * Bearings;
        var (one, next) = (_lies[(int)bearing % Bearings], _lies[((int)bearing + 1) % Bearings]);
        var between = bearing - MathF.Floor(bearing);
        return (MathF.Sqrt(x * x + z * z), float.Lerp(one.Reach, next.Reach, between), float.Lerp(one.Height, next.Height, between));
    }

    private static float Top(float far, float t)
    {
        var pressed = Math.Clamp((t - Presses) / (Lies - Presses), 0, 1);
        return (High - Falls * far * far) * float.Lerp(1, Pressed, pressed * pressed * (3 - 2 * pressed));
    }

    /// <summary>Fire runs down a slope and climbs one badly.</summary>
    private static float Gets(float higher) => Math.Clamp(1 - 0.07f * higher, 0.7f, 1.15f);

    private static (Vector3 Nose, Vector3 Right) Axes(float yaw)
    {
        var (sin, cos) = MathF.SinCos(yaw * MathF.PI / 180);
        return (new(sin, 0, cos), new(cos, 0, -sin));
    }

    /// <summary>12 bits for a bearing: its reach in fiftieths, its height in eighths of a metre from -4 on. Never 0: that is level ground to the shader.</summary>
    private static int Word((float Reach, float Height) lies) =>
        Math.Max(1, (int)MathF.Round(Math.Clamp(lies.Reach, 0.1f, 1.26f) * 50) + 64 * (int)MathF.Round(Math.Clamp(lies.Height, -4, 3.875f) * 8 + 32));
    private static (float, float) Read(int word) => ((word & 63) / 50f, ((word >> 6) - 32) / 8f);
}
