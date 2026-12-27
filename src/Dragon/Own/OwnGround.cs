// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How she goes about on her feet, all of it at one pace. To the left and to the right: on the spot, and one step of it.</summary>
/// <param name="WalkOff">The walk after a turn on the spot, from a foot that has just come down: she sets off softly.</param>
/// <param name="WalkOn">The walk once more, and it goes on in the stride she is in; the same for <paramref name="TurnOn"/> and the faster <paramref name="Hurry"/>. Null: at this pace she always stands in between.</param>
/// <param name="WalkBack">And the same out of a clip that was bringing her to a stand; <paramref name="TurnBack"/> too.</param>
internal sealed record OwnSteps(DragonClip LieOut, DragonClip WalkIn, DragonClip Walk, DragonClip WalkOut, DragonClip[] TurnIn, DragonClip[] Turn, DragonClip[] TurnOut, DragonClip[] Step,
    DragonClip? WalkOff = null, DragonClip? WalkOn = null, DragonClip? Hurry = null, DragonClip[]? TurnOn = null, DragonClip? WalkBack = null, DragonClip[]? TurnBack = null)
{
    /// <summary>Those her rider's fire can go on over (art/dragon/standfire.py), beside standing: no turn on the spot, and no hurry.</summary>
    internal IEnumerable<DragonClip> Burns => [.. Step, WalkIn, Walk, .. new[] { WalkOff, WalkOn, WalkBack }.OfType<DragonClip>(), WalkOut];
    internal IEnumerable<DragonClip> All => [LieOut, WalkIn, Walk, WalkOut, .. TurnIn, .. Turn, .. TurnOut, .. Step, .. new[] { WalkOff, WalkOn, Hurry, WalkBack }.OfType<DragonClip>(), .. TurnOn ?? [], .. TurnBack ?? []];
}

/// <summary>The clips of a tamed one that comes down, stands about, lies down, walks and flies up again. The names are those of art/dragon/CLIPS.md.</summary>
internal static class OwnGround
{
    // The loops come first: the clips that lead to them name them.
    internal static readonly DragonClip
        Stand = Of("stand"), Waits = Of("waits"), Lie = Of("lie"), Walk = Of("walk"),
        Land = Of("land", Stand), LandBeat = Of("land_beat", Stand),
        LieIn = Of("lie_in", Lie), LieOut = Of("lie_out", Stand), WalkIn = Of("walk_in", Walk), WalkOut = Of("walk_out", Stand),
        TakesOff = Of("take_off", Stand), Rise = Of("rise_up", DragonClips.Beat);

    /// <summary>The same with somebody on her back: a shorter crouch, and her wings open sooner.</summary>
    internal static readonly DragonClip RiddenTakesOff = Of("ride_take_off", Stand), RiddenRise = Of("ride_rise_up", DragonClips.Beat);

    /// <summary>To the left and to the right: on the spot, and one step of it.</summary>
    internal static readonly DragonClip[]
        Turn = [Of("turn_left"), Of("turn_right")],
        TurnIn = [Of("turn_left_in", Turn[0]), Of("turn_right_in", Turn[1])],
        TurnOut = [Of("turn_left_out", Stand), Of("turn_right_out", Stand)],
        Step = [Of("step_left", Stand), Of("step_right", Stand)];

    /// <summary>By herself; and with somebody on her back who wants to get on. The same clips, played faster, and out of one loop into another in the middle of a stride: states of the graph of their own
    /// (art/dragon/game.py, PACES). One should be able to turn her around and simply ride.</summary>
    internal static readonly OwnSteps
        Calm = new(LieOut, WalkIn, Walk, WalkOut, TurnIn, Turn, TurnOut, Step),
        Ridden = new(Quick(LieOut, "lie_out_ridden", 1.4f, 0.3f),
            Quick(WalkIn, "walk_in_ridden", OwnNumbers.RiddenWalks, 0.3f), Quick(Walk, "walk_ridden", OwnNumbers.RiddenWalks, 0.25f), Quick(WalkOut, "walk_out_ridden", OwnNumbers.RiddenWalks, 0.35f),
            Both(TurnIn, "in_ridden", 0.3f), Both(Turn, "ridden", 0.3f), Both(TurnOut, "out_ridden", 0.3f), [Quick(Step[0], "step_left_ridden", OwnNumbers.RiddenTurns, 0.3f), Quick(Step[1], "step_right_ridden", OwnNumbers.RiddenTurns, 0.3f)],
            Quick(Walk, "walk_ridden_off", OwnNumbers.RiddenWalks, 0.5f), Quick(Walk, "walk_ridden_on", OwnNumbers.RiddenWalks, 0.5f, 0), Quick(Walk, "walk_hurry_on", OwnNumbers.RiddenHurry, 0.6f, 0), Both(Turn, "ridden_on", 0.7f, 0),
            Quick(Walk, "walk_ridden_back", OwnNumbers.RiddenWalks, 0.5f, Back), Both(Turn, "ridden_back", 0.7f, Back));
    /// <summary>Out of a clip that brings her to a stand the pictures are up to 0.9 m apart: so many seconds the graph takes for that.</summary>
    private const float Back = 0.2f;

    /// <summary>The graph's number "turn" for a turn on the spot: 2 to her right, -2 to her left. From -1 to 1 it is a walk and its bends.</summary>
    internal const float OnTheSpot = 2;
    /// <summary>What she shows goes by that number.</summary>
    internal static bool Reads(DragonClip clip) => Walks(clip) || clip.Joins is not null;
    private static readonly (float Speed, float Turns) s_walks = DragonTables.Of(Walk.Name)!.Walks, s_spins = DragonTables.Of(Turn[1].Name)!.Walks;
    /// <summary>Metres ahead and degrees to the right in a second, as the feet go in the picture that number shows, at the pace it was made with.</summary>
    internal static (float Ahead, float Turned) Goes(float row)
    {
        var (far, side) = (MathF.Abs(row), MathF.Sign(row));
        return far <= 1 ? (s_walks.Speed, s_walks.Turns * row) : (float.Lerp(s_walks.Speed, s_spins.Speed, far - 1), side * float.Lerp(s_walks.Turns, s_spins.Turns, far - 1));
    }

    internal static readonly IReadOnlyList<DragonClip> All = [Stand, Waits, Lie, Land, LandBeat, LieIn, TakesOff, Rise, RiddenTakesOff, RiddenRise, .. Calm.All, .. Ridden.All];

    private static DragonClip Quick(DragonClip clip, string shown, float fast, float fades, float? joins = null) =>
        clip with { Seconds = clip.Seconds / fast, Seam = clip.Seam / fast, Pushes = [.. clip.Pushes.Select(p => p / fast)], Shown = shown, Fast = fast, Fades = fades, Joins = joins };
    private static DragonClip[] Both(DragonClip[] clips, string shown, float fades, float? joins = null) => [Quick(clips[0], "turn_left_" + shown, OwnNumbers.RiddenTurns, fades, joins), Quick(clips[1], "turn_right_" + shown, OwnNumbers.RiddenTurns, fades, joins)];

    /// <summary>She walks, at whatever pace; and the same for the clips before it and after it.</summary>
    internal static bool Walks(DragonClip clip) => clip.Name == Walk.Name;
    internal static bool Sets(DragonClip clip) => clip.Name == WalkIn.Name;
    internal static bool Stops(DragonClip clip) => clip.Name == WalkOut.Name;
    internal static bool GetsUp(DragonClip clip) => clip.Name == LieOut.Name;
    /// <summary>She comes back onto four feet out of a turn: 0 out of one to her left, 1 to her right.</summary>
    internal static int? Ends(DragonClip clip) => clip.Name == TurnOut[0].Name ? 0 : clip.Name == TurnOut[1].Name ? 1 : null;

    /// <summary>The second, as the clip was made, from which all of her feet stand and don't move any more; and that in which the first foot of a turn comes down, from where on it goes as its loop does.</summary>
    private const double StandsAgain = 2.7, StandsAfterAStep = 3;
    internal const double FirstFoot = 1.3;
    /// <summary>So long after it began, as it was made, the way back onto four feet can still go over into the loop again: until then the feet come down as in that.</summary>
    internal const double GoesOnUntil = 1.2;

    /// <summary>Degrees she still turns on her way back onto four feet, and in one half of the loop, after which it can be left.</summary>
    internal static readonly float
        TurnsOut = MathF.Abs(DragonTables.At(DragonTables.Of(TurnOut[1].Name)!.Walked, TurnOut[1].Seconds).Turned),
        TurnsHalf = MathF.Abs(DragonTables.Of(Turn[1].Name)!.Walks.Turns) * (float)Turn[1].Seam;

    /// <summary>The second at which her feet stand on the ground.</summary>
    internal static double Touches(DragonClip clip) => DragonTables.Of(clip.Name)!.Touches ?? clip.Seconds;
    /// <summary>A landing after which she stands and her wings are shut: the rest of the clip is one sway, and whatever is wanted of her may begin. With somebody on her back the same as soon as her feet
    /// stand after a walk, a turn or a step.</summary>
    internal static bool Settles(DragonClip clip, double at, bool carries = false) => (clip == Land || clip == LandBeat) && at >= Touches(clip) + (carries ? OwnNumbers.RiddenSettlesIn : OwnNumbers.SettlesIn)
        || carries && at * clip.Fast >= (Stops(clip) || Ends(clip) is not null ? StandsAgain : clip.Name == Step[0].Name || clip.Name == Step[1].Name ? StandsAfterAStep : double.PositiveInfinity);

    /// <summary>She turns on the spot, and may turn on: 0 to her left, 1 to her right. Null: she does something else.</summary>
    internal static int? SideOf(DragonClip clip) => clip.Name == TurnIn[0].Name || clip.Name == Turn[0].Name ? 0 : clip.Name == TurnIn[1].Name || clip.Name == Turn[1].Name ? 1 : null;

    private static DragonClip Of(string name, DragonClip? ends = null) => DragonTables.Of(name) is { } row
        ? new(name, row.Seconds, row.Loops, row.Seam) { Pushes = row.Pushes, Shown = DragonClips.Listed(name), Ends = ends, Fades = row.Fades }
        : throw new InvalidOperationException($"{DragonTables.File} has no clip {name}");
}
