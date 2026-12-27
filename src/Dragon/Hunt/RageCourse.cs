// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How the last act of a fight begins (out/dragon/rage/RAGE.md). Out of the air she comes down hard before them, charges herself up there, springs straight up out of a crater of her own, and falls on one of
/// them from so high that everybody has their own view back long before she strikes. All of it goes by one clock, on the server and on every screen: seconds before her blow. Each word about it carries them.
/// </summary>
internal static class RageCourse
{
    /// <summary>She stands there, her breast low; the glow in her begins, and whoever is near is scorched; the sky begins to turn; and she springs.</summary>
    internal const double Begins = 26, Glows = Begins - 2.5, Reddens = Begins - 6, Springs = 12;
    /// <summary>From here on nothing hurts anybody: the film glides in, out of their own view.</summary>
    internal const double Films = 13.2;
    /// <summary>The clip of the top begins, her wings still shut from the climb; and whoever has the film has their own view back.</summary>
    internal const double Opens = 8.4, Back = 6;
    /// <summary>She begins to tip over; she is at the top; and the place she falls on is fixed.</summary>
    internal const double Tips = 7.35, Top = 7.1, Fixed = 7;
    /// <summary>So long nothing of hers hurts anybody after their own view is back.</summary>
    internal const double Spares = 0.5;
    /// <summary>Even a server doing two steps a second keeps up with the shot. A longer pause stops her clock too.</summary>
    internal const double Step = 0.5;

    // ---- on the ground
    internal const double Charges = Begins - Springs;
    /// <summary>It is said again every so many seconds, for whoever comes later.</summary>
    internal const double SaidAgain = 1;
    /// <summary>The nearest to them that she comes down, and the farthest, from the middle of them all; and so far at most beside it where there is no room.</summary>
    internal const float Before = 16, BeforeOff = 2, Beside = 14;
    /// <summary>Straight down out of her storm she comes down no farther than that from right under her, and turns no farther on the way, in degrees.</summary>
    internal const float DropsBeside = 5, DropsRound = 30;
    /// <summary>Whoever is no farther from her is scorched, twice a second; and the blast of her roar gets so far, and takes that much.</summary>
    internal const float Scorches = 6, Blast = 12;
    internal const double BlastTakes = 0.05;
    /// <summary>However hard they hit her, until she strikes she keeps so much of her health: nobody beats her out of her rage.</summary>
    internal const double Keeps = 0.4;
    /// <summary>The game sends a creature to a player only up to 98 m along the ground. So from her launch until she strikes she is no farther than that from anybody who stands so near the middle of the clearing: wherever that can be
    /// had she falls on a place, and from a side, that keeps it. For the last second of her charge she takes any.</summary>
    internal const double Seen = 86, SeenFrom = 60, AnySide = Charges - 1;
    /// <summary>She goes straight up, and what the place she falls on lies aside she is led in her fall (<see cref="HuntNumbers.DiveAims"/>). What is more than that she has to make up for on her way up: a metre of it is as bad as so
    /// many degrees she has to turn, and until the last second of her charge she takes no more than that many metres.</summary>
    internal const float AsideTurns = 10, AsideMost = 1.5f;
    /// <summary>For the first second she only takes a place that has room for the whole bowl, no more than so many metres farther from them than the nearest.</summary>
    internal const double AnyBowl = Looks + 1;
    internal const float BowlWithin = 8;
    /// <summary>From that second of the charge on she looks for the place she will fall on: a moment before she springs, so that it is near where they are then, and early enough to look more than once.</summary>
    internal const double Looks = Charges - 3;

    // ---- the launch
    /// <summary>Her feet leave the ground so long after she springs, as the clip has it (`feetLeave`): then it bursts, and leaves a crater so wide.</summary>
    internal const double Leaves = 0.42;
    internal const float Crater = 4.6f;
    /// <summary>So long she is on her way up; the place she turns about is so high over the ground at the top. So far up nothing may hang over the place she springs from; so long after it she is
    /// that high, and only from then on she goes to the side, if she has to at all.</summary>
    internal const double Rises = Springs - Top;
    internal const float High = 240, Free = 42, Aside = 2.2f;
    /// <summary>Seconds after she springs; how far up she is; and how fast she goes up. Her legs and one stroke of her wings lift her, she nearly stands over the ground, and the second stroke shoots her up. The clip is made for exactly
    /// this way (art/dragon/charge.py, `height`): slower, and she hangs over the ground on bent legs; faster, and it pulls her off it before they are straight.</summary>
    internal static readonly (float At, float High, float Goes)[] Way =
    [
        (0, 0, 0), (0.1f, 0.03f, 0.7f), (0.25f, 0.33f, 3.8f), (0.42f, 1.46f, 9.6f), (0.6f, 3.65f, 13.9f), (0.8f, 6.42f, 12.9f), (1, 8.58f, 8.4f), (1.2f, 9.85f, 4.6f), (1.4f, 10.66f, 4.6f), (1.55f, 11.73f, 10.7f),
        (1.75f, 15.62f, 30.1f), (2, 27.14f, 62.4f), (2.25f, 46.78f, 93.2f), (2.5f, 73.33f, 117.9f), (2.75f, 104.61f, 130.9f), (3, 137.65f, 129.7f), (3.3f, 174.24f, 111), (3.6f, 202.88f, 79.9f), (4, 226.68f, 40.9f), (4.4f, 237.18f, 14.4f),
        (4.9f, High, 0),
    ];
    /// <summary>Her nose (`nose_goes`): from that second on, within so many, it goes up by so many degrees. The first when her feet are off the ground, for until then her own legs raise her; the second with the second stroke; and the
    /// last down out of the straight way up, to where it is as she hangs there.</summary>
    internal static readonly (float From, float In, float By)[] Noses = [((float)Leaves, 0.75f, 56), (1.36f, 0.9f, 32), (3.3f, 1.25f, -48)];
    /// <summary>Where there is nowhere to fall on somebody she comes down on her feet from up there: so fast at most, and that is what it may ask of her.</summary>
    internal const float DownFastest = 62, DownPulls = 40;

    /// <summary>So far up she is so long after she springs.</summary>
    internal static float Up(float at)
    {
        at = Math.Clamp(at, 0, Way[^1].At);
        var next = Math.Max(1, Array.FindIndex(Way, w => w.At >= at));
        var (from, to) = (Way[next - 1], Way[next]);
        var lasts = to.At - from.At;
        var t = (at - from.At) / lasts;
        return from.High * (1 + 2 * t) * (1 - t) * (1 - t) + from.Goes * lasts * t * (1 - t) * (1 - t) + to.High * t * t * (3 - 2 * t) + to.Goes * lasts * t * t * (t - 1);
    }

    /// <summary>And so high her nose.</summary>
    internal static float Nose(float at)
    {
        var nose = 0f;
        foreach (var (from, lasts, by) in Noses)
        {
            var t = Math.Clamp((at - from) / lasts, 0, 1);
            nose += by * t * t * t * (10 + t * (6 * t - 15));
        }
        return nose;
    }
}
