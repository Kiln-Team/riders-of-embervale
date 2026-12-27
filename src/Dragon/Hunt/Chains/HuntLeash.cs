// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// A dragon on one chain: it stops her in the air, and then she beats against it, from one place to the next round the thrower, while the winch draws her in with every pull. Her wings can do so much and no more, and the
/// chain is as long as it is: her way comes out of that. Plain numbers, nothing of the game.
/// </summary>
/// <param name="pivot">Where the chain begins.</param>
/// <param name="places">Where she wants to go, the next one with each pull; at the end she stays at the last: of the point she turns about.</param>
/// <param name="pulls">The seconds at which it pulls at her; the first is when it goes tight.</param>
internal sealed class HuntLeash(Vector3 pivot, IReadOnlyList<Vector3> places, IReadOnlyList<double> pulls)
{
    /// <summary>What her wings do for her, metres a second in a second; how the chain stops her as it goes tight, and for how long; how it draws her in at each pull after that, and how much of what goes downwards in it her
    /// wings leave: more of it, and they would beat into the ground.</summary>
    internal const float Beats = 11, Stops = 90, Draws = 17, DrawsDown = 0.7f;
    internal const double StopsFor = 0.35, DrawsFor = 0.35;
    /// <summary>The way she goes to a place: as if a soft spring held her there, damped so that she goes a little too far.</summary>
    private const float Wants = 1.1f, Damps = 1.7f;
    /// <summary>Each pull leaves her so much less chain, down to so much beyond where she hangs. As much as that she has from the first: hit low and near, she has to come up to there.</summary>
    private const float Shorter = 3, Spare = 2.5f;

    private double _in;
    private float _long;
    /// <summary>How fast they haul her, and how hard they pull for that.</summary>
    internal const float HaulsFast = 20, HaulsHard = 28;

    internal Vector3 Pivot => pivot;
    internal IReadOnlyList<double> Pulls => pulls;
    /// <summary>How many of them there have been.</summary>
    internal int Pulled { get; private set; }
    /// <summary>Seconds since the last.</summary>
    internal double Since => Pulled == 0 ? 0 : _in - pulls[Pulled - 1];
    /// <summary>How hard it pulls at her now, 0 to 1.</summary>
    internal float Pull => Pulled == 0 ? 0 : 0.4f + 0.6f * MathF.Exp(-(float)Since * 1.6f);
    /// <summary>She doesn't go on to another place any more, but hangs where she is.</summary>
    internal bool Holds { get; set; }
    /// <summary>Both winches haul her there, whatever she does.</summary>
    internal Vector3? Hauls { get; set; }

    private Vector3 Place => places[Math.Clamp(Pulled - 1, 0, places.Count - 1)];

    /// <summary>How fast she is after the next step.</summary>
    /// <param name="at">Where she will be as that step begins.</param>
    internal Vector3 Step(float seconds, Vector3 at, Vector3 goes)
    {
        _in += seconds;
        while (Pulled < pulls.Count && _in >= pulls[Pulled])
        {
            var far = (at - pivot).Length();
            _long = MathF.Max(Pulled++ == 0 ? far + 0.5f : MathF.Min(_long, far) - Shorter, (Place - pivot).Length() + Spare);
        }
        if (Hauls is { } place && _in - pulls[0] >= StopsFor)
        {
            var hard = (Most((place - at) * 1.6f, HaulsFast) - goes) * 5;
            return goes + Most(hard, HaulsHard) * seconds;
        }
        var (off, dist) = (at - pivot, MathF.Max((at - pivot).Length(), 0.01f));
        var out_ = off / dist;
        // Her wings.
        var wants = Holds ? -goes * 2 * Damps : (Place - at) * Wants - goes * Damps;
        if (wants.Length() > Beats) wants = Vector3.Normalize(wants) * Beats;
        // And the chain: as it goes tight it takes all of her way, whichever that was.
        var pull = Vector3.Zero;
        if (_in - pulls[0] < StopsFor && goes.Length() > 2) pull = -goes / seconds;
        else if (Pulled > 1 && Since < DrawsFor) pull = -(out_ with { Y = out_.Y * DrawsDown }) * Draws;
        // At its end it lets her no farther.
        if (dist > _long) pull -= out_ * ((dist - _long) * 14 + MathF.Max(Vector3.Dot(goes, out_), 0) * 7);
        if (pull.Length() > Stops) pull = Vector3.Normalize(pull) * Stops;
        return goes + (wants + pull) * seconds;

        static Vector3 Most(Vector3 way, float most) => way.Length() > most ? Vector3.Normalize(way) * most : way;
    }
}
