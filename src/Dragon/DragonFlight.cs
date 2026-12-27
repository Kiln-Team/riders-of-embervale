// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One moment of tipping over.</summary>
/// <param name="At">Seconds since it began.</param>
/// <param name="Speed">Metres a second.</param>
/// <param name="Down">The share of its fall it has by then, 0 to 1.</param>
/// <param name="Turn">Degrees a second to the right.</param>
internal readonly record struct DragonTip(float At, float Speed, float Down, float Turn);

/// <summary>One of its two ways to strike the ground. They can't be mixed, and each has its own dead: the wings lie differently.</summary>
/// <param name="Looks">Metres: the ground it slides over is looked at so far ahead of where the clip begins, and so far to each side of there.</param>
internal sealed record DragonCrash(DragonClip Clip, DragonClip Dead, float Looks)
{
    /// <summary>The clip begins with its feet so many metres over the ground, and so many seconds of its fall before that.</summary>
    internal (float Metres, float Seconds) Begins { get; } = DragonTables.Of(Clip.Name)!.Begins!.Value;
    /// <summary>Nose, roll and turning, the same on every ground; and how it slides on level ground (<see cref="DragonTables.Mix"/> for the others).</summary>
    internal IReadOnlyList<DragonPose> Way { get; } = DragonTables.Of(Clip.Name)!.Way;
    /// <summary>Degrees it turns to the right from its first moment until it lies still.</summary>
    internal float Turns => Way.Zip(Way.Skip(1)).Sum(two => (two.First.Turn + two.Second.Turn) / 2 * (two.Second.At - two.First.At));
}

/// <summary>How a dragon flies: speeds, turns, g and lengths, all in one place. The measure is our first film of her (23 December); what
/// belongs to a clip comes with it (<see cref="DragonTables"/>), the rest is here. What it needs along the ground was measured with out/dragon/way/room.py.</summary>
internal static class DragonFlight
{
    internal const float Gravity = 9.81f;

    // ---- the circle. At this speed and 74 m from the middle it leans by 43 degrees: what its glide was made for
    internal const float Cruise = 26, CruiseGains = 4, CircleTurns = 35, CircleRises = 5, CircleSinks = 8;
    /// <summary>How hard it goes back to its circle from outside, and from inside.</summary>
    internal const float HomesFromOutside = 3, HomesFromInside = 1;
    /// <summary>So far it stays above any ground while it circles.</summary>
    internal const float OverHills = 60;

    // ---- tipping over: one slow roll over the inner wing, on the way its clip was made for
    internal static readonly double TipsFor = DragonClips.DiveIn.Seconds;
    private static readonly IReadOnlyList<DragonPose> s_tips = DragonTables.Of(DragonClips.DiveIn.Name)!.Way;
    /// <summary>The share of that turn it takes, or it would be in the middle of its circle before it falls; until this second it still turns with the circle.</summary>
    internal const float TipTurns = 0.15f, TipTurnsFrom = 0.8f;
    /// <summary>It bends towards its prey (<see cref="DragonNumbers.Curves"/>) from so long before the end of tipping over, and takes so long until it does so with all it has.</summary>
    internal const float BendsBefore = 2, BendsIn = 1.2f;

    // ---- the fall
    internal const float FallGains = 12, Fastest = 53;
    /// <summary>It never puts its nose further down or up than this. Kiln measured up to 80 as safe.</summary>
    internal const float Steepest = 80;

    // ---- the pull-out: the wings thrown open, about a second of held wings behind the lowest point, then the first hard beat
    private static readonly IReadOnlyList<DragonPose> s_pulls = DragonTables.Of(DragonClips.PullOut.Name)!.Way;
    /// <summary>What it weighs at most, and the seconds until its wings hold and until they hold all of that.</summary>
    internal const float MostG = 4.2f, HoldsAfter = 0.15f, HoldsIn = 0.65f;
    /// <summary>Metres a second it loses in a second on open wings, but for what climbing takes, and from which second of the pull-out on.</summary>
    internal const float Brakes = 3, BrakesFrom = 1.8f;

    // ---- up again
    /// <summary>Degrees it climbs at, and metres a second it keeps.</summary>
    internal const float Rises = 52, Climbs = 29;
    /// <summary>It turns back to the middle the shorter way round while it would be outside its circle in so many seconds.</summary>
    internal const float LooksAhead = 1.5f;
    /// <summary>But when it comes from the ground, straight away from the middle, it turns the way it circles as soon as the other way is more than so many degrees.</summary>
    internal const float EitherWay = 90;
    /// <summary>It climbs less steeply from here on below its circle, degrees for each metre, and goes over the top so gently, radians a second: without weight on its wings it can't turn.</summary>
    internal const float RoundsOff = 0.4f, OverTop = 0.12f;
    /// <summary>Degrees it leans into a turn on its way up, as soon as the wing is clear of the ground by so many metres.</summary>
    internal const float LeansUp = 66, WingClear = 2;

    // ---- the body
    /// <summary>Degrees it leans at most: in level flight, and where it tips over. And how fast it rolls.</summary>
    internal const float MostBank = 60, MostRoll = 120, Rolls = 86;
    /// <summary>Its nose above the way it flies, in degrees: on its circle, and in the dive. In the pull-out its clip says it (<see cref="Nose"/>), and after that it goes down again in so many seconds.</summary>
    internal const float NoseUp = 3, NoseFalling = 1, NoseSinksIn = 3;

    // ---- away
    internal const float LeavesUp = 28, FleesUp = 40, FleesGains = 9, AwayTurns = 45;

    // ---- beaten: limp, down in a spiral, onto the ground, and on over it to a stand (out/dragon/CRASH-PLAN.md)
    /// <summary>One that can't fly any more falls no faster, and its limp wings brake it by so much, metres a second in a second: down to that, and along the ground to what its clip says.</summary>
    internal const float FallsAt = 30, FallBrakes = 28;
    /// <summary>It falls round to the right as in its clip. Where the edge of what players see is near it falls round towards the middle, by so many degrees a second: from the first of
    /// these distances on a little, from the second on wholly.</summary>
    internal const float FallTurns = 60, FallTurnsFrom = 40, FallTurnsWholly = 65;
    /// <summary>What it is faster than its clip when it strikes, the ground takes from it, metres a second in a second.</summary>
    internal const float GroundBrakes = 40;
    /// <summary>It lies as level as its clip has it so many seconds after its crash began; and so far its feet stay above the ground as long as it slides, or its flight would end there.</summary>
    internal const float FlatIn = 1.1f, SlidesOver = 0.3f;
    /// <summary>The seconds in which it goes from how it was hit to what its clip has.</summary>
    internal static readonly double LimpIn = DragonClips.FallIn.Seconds;
    /// <summary>The way of fall_in.</summary>
    internal static readonly IReadOnlyList<DragonPose> Limp = DragonTables.Of(DragonClips.FallIn.Name)!.Way;
    /// <summary>It comes down out of the height, on its head; or it is killed low and fast, and skids along the ground.</summary>
    internal static readonly DragonCrash Steep = new(DragonClips.Crash, DragonClips.Dead, 8 * DragonNumbers.MadeAt), Low = new(DragonClips.CrashLow, DragonClips.DeadLow, 14 * DragonNumbers.MadeAt);
    /// <summary>The low one it is with its nose less than so many degrees down when it reaches the ground. Then its feet are so far over the ground as it strikes, and when it sinks too slowly for its
    /// clip's own beginning, that begins at <see cref="SlidesOver"/>.</summary>
    internal const float LowUnder = 35, LowOver = 0.6f * DragonNumbers.MadeAt;
    /// <summary>The ground its clips were made for: 20 degrees, metres up for each along it. There the graph's numbers "turn" and "climb" are 1 while it crashes and lies.</summary>
    internal const float GroundAt1 = 0.364f;
    /// <summary>It slides along no steeper ground than this: what looks steeper is a wall or an edge, and that must not throw it up.</summary>
    internal const float GroundMost = 0.8f;

    /// <summary>The moment so many seconds after it began to tip over.</summary>
    internal static DragonTip Tip(double at) => DragonTables.At(s_tips, at) is var now ? new((float)at, now.Speed, now.Up / s_tips[^1].Up, now.Turn) : default;

    /// <summary>How far its nose is above its way so many seconds after the pull-out began.</summary>
    internal static float Nose(double pulls)
    {
        var now = DragonTables.At(s_pulls, pulls);
        return float.Lerp(now.Nose - now.Up, NoseUp, Soft((float)(pulls - s_pulls[^1].At) / NoseSinksIn));
    }

    /// <summary>What it weighs so many seconds after its wings began to open.</summary>
    internal static float G(double pulls) => 1 + (MostG - 1) * Soft((float)(pulls - HoldsAfter) / HoldsIn);

    /// <summary>The height a pull-out takes until it sinks no more.</summary>
    /// <param name="sink">Radians its way goes down, and <paramref name="bank"/> how many degrees it leans when it begins.</param>
    internal static float Depth(float speed, float sink, float bank)
    {
        const float step = 0.1f;
        float up = -sink, deep = 0;
        for (var t = step / 2; up < 0 && t < 8; t += step)
        {
            var holds = MathF.Max(MathF.Cos(MathF.Max(MathF.Abs(bank) - Rolls * t, 0) * MathF.PI / 180), 0);
            var bends = (G(t) * holds - MathF.Cos(up)) * Gravity / MathF.Max(speed, 10) * step;
            deep -= speed * MathF.Sin(up + bends / 2) * step;
            up += bends;
            speed = MathF.Min(speed + step, Fastest);
        }
        return deep;
    }

    /// <summary>From 0 to 1 without a corner at either end.</summary>
    internal static float Soft(float share) => Math.Clamp(share, 0, 1) is var s ? s * s * s * (s * (6 * s - 15) + 10) : 0;
}
