// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The place beside her head. She lies in ground that a whole fight has torn up, and whoever finishes her (<see cref="FinishWay"/>) stands there as high as she lies: in every second fight a bank or thrown earth stood in their way, and she
/// died without the scene. So as her head comes down it breaks a level place into what stands there, with sides that are walked up. It only ever takes what stands higher than she lies: nothing goes from under her own neck, hands or body,
/// and where the ground is low or level already nothing happens.
/// </summary>
internal sealed partial class HuntGround
{
    /// <summary>Level so far round its middle, and so high over the plane she lies in: the game's own ground is a little uneven, and hers is what she lies on.</summary>
    internal const float PlaceHalf = 2, PlaceOver = 0.1f;
    /// <summary>So far from its middle anything is taken at all; and where a bank there is so high that its sides would end in front of a wall, so far.</summary>
    private const float PlaceReach = 5.3f, PlaceMost = 7.3f;
    /// <summary>It goes down cut by cut, each a step deeper and so many seconds after the last: whoever stands there goes down with it, and falls nowhere. So many at most, and where there are many all of them within that time.</summary>
    private const float PlaceStep = 0.45f;
    private const double PlaceEvery = 0.2, PlaceWithin = 1.2;
    private const int PlaceCuts = 9;
    /// <summary>What was found when all of it was tried, how far its sides go, and how many cuts are left; null: that is still to come.</summary>
    private (Verdict Says, float Reach, int Cuts, double Every)? _place;
    private double _placeUntil, _nextCut;
    private bool _cleared;
    internal bool MakingPlace => _placeUntil > 0 && _now <= _placeUntil;
    /// <summary>Where nothing stands higher than this over it nothing is taken: that much is no more than how uneven the ground is.</summary>
    private const float PlaceAtLeast = 0.25f;

    /// <summary>On her: in the middle between where they come to her head and where they stand at it. A wild one is as large as she is made.</summary>
    internal static readonly Vector2 PlaceAt = (FinishWay.From.At + FinishWay.To.At) / 2;

    /// <summary>
    /// Where the ground is lower than this under her, the same blow throws earth up there: one heap as all of hers, its top so far under her. Nobody finishes her from deeper than a metre, and the game's ground isn't quite what is reckoned.
    /// </summary>
    private const float PlaceLow = -0.75f, PlaceFull = -0.4f;
    /// <summary>Under her still, where the highest heap isn't high enough: deeper than that it is no use, and none comes.</summary>
    private const float PlaceUse = -0.85f, PlaceEnough = -FinishWay.Lower + 0.05f;
    private const double PlaceHeapAfter = 0.1;
    /// <summary>While somebody stands there it waits so long for them to go; then it is left out, for soon after that somebody is asked to finish her, on the ground as it is.</summary>
    private const double PlaceHeapWaits = 1.2;
    /// <summary>All of it has come so soon after her head has struck: a moment later somebody is asked to finish her, and stands there.</summary>
    internal const double PlaceWaits = 1.4;
    /// <summary>Where whoever finishes her comes to her head, and where they stand at it, on the plane she lies in.</summary>
    private readonly Vector3[] _placeFeet = new Vector3[2];

    /// <summary>A hill may stand so high over the place, where it isn't as steep itself already.</summary>
    private const float PlaceBank = 3.5f;

    /// <summary>Why there is no place beside her head although something stands there, or although the ground is too low there; null: there is one, or it was level already.</summary>
    internal string? NoPlace { get; private set; }

    /// <summary>Her head strikes the ground.</summary>
    /// <param name="feet">Where she lies, and <paramref name="lies"/> how.</param>
    /// <param name="last">The fight is long over: what is still waiting from it doesn't come any more.</param>
    internal void HeadFalls(Vector3 feet, Quaternion lies, bool last, double within = PlaceWaits)
    {
        NoPlace = null;
        if (last)
        {
            _queue.Clear();
            _breaks.Clear();
        }
        else _queue.RemoveAll(static w => w.Scar == HuntScar.Place);
        if (last || _held is { Want.Scar: HuntScar.Place }) _held = null;
        if (world.Destroys == FireDestroys.Nothing || within <= 0) return;
        _placeUntil = _now + Math.Min(within, PlaceWaits);
        _cleared = false;
        var up = Vector3.Transform(Vector3.UnitY, lies);
        // The plane she lies in rises by so much on each metre.
        var rises = new Vector3(-up.X, 0, -up.Z) / up.Y;
        var middle = feet + Vector3.Transform(new Vector3(PlaceAt.X, 0, PlaceAt.Y), lies) + Vector3.UnitY * PlaceOver;
        _place = null;
        _ = _land.Knows(middle, PlaceMost + Beyond);
        world.Expects(middle);
        _queue.Add(new(HuntScar.Place, middle, PlaceHalf, 0, 0, _now, rises, false));
        (_placeFeet[0], _placeFeet[1]) = (On(FinishWay.From.At), On(FinishWay.To.At));
        _queue.Add(new(HuntScar.Place, middle, 0, 0, 0, _now + PlaceHeapAfter, rises, false, Heap: true));

        Vector3 On(Vector2 at) => feet + Vector3.Transform(new(at.X, 0, at.Y), lies);
    }

    /// <summary>One cut of it, if there may be one: on wild land only, and none where nothing stands.</summary>
    private Verdict Places(Want want, double seconds, out HuntDig dig)
    {
        dig = default;
        if (_place is null && !_land.Knows(want.Spot, PlaceMost + Beyond)) return Verdict.Waits;
        // Try the two shapes only once. Permission, unlike the shape, can change between cuts.
        var whole = _place ??= Whole(want.Spot, want.Way, want.Half);
        var says = whole.Says;
        if (says == Verdict.Digs)
        {
            if (!_cleared && _now + (whole.Cuts - 1) * Math.Max(seconds, whole.Every) > _placeUntil + 0.001) return Verdict.Waits;
            says = Free(want.Spot, want.Way, want.Half, whole.Reach);
        }
        if (says == Verdict.Waits) return says;
        if (says != Verdict.Digs)
        {
            if (says != Verdict.Shallow) NoPlace = Told(says);
            _place = whole with { Says = says, Cuts = 0 };
            return says;
        }
        _place = whole with { Cuts = whole.Cuts - 1 };
        dig = new(want.Spot + Vector3.UnitY * (PlaceStep * (whole.Cuts - 1)), whole.Reach, false, Low: want.Way, Level: want.Half);
        return Verdict.Digs;
    }

    /// <summary>A step spent trying the ground can leave the actual cut or heap to the next. A player can have walked in, or the land become protected.</summary>
    private bool StillFree(Want want, HuntDig dig, IReadOnlyList<Vector3> players)
    {
        if (_now > _placeUntil + 0.001) return false;
        if (!want.Heap) return Free(want.Spot, want.Way, want.Half, dig.Radius) == Verdict.Digs;
        return !players.Any(feet => Flat(feet - dig.At) < MathF.Pow(dig.Radius + HeapGap, 2))
            && Whose(dig.At, dig.Radius, FireDestroys.WildAndRuins) == Verdict.Digs;
    }

    private void CutsPlace(Want want)
    {
        if (!_cleared)
        {
            _cleared = true;
            _nextCut = _now;
            world.Breaks(want.Spot, PlaceHalf + 1, 0, false, wildOnly: true);
        }
        // Count from the first cut. Rounding every interval up to a whole server step made even a steady server miss the last one.
        if (_place is { Cuts: > 0 } whole)
        {
            _nextCut += whole.Every;
            _queue.Add(want with { Due = _nextCut - 0.001 });
        }
    }

    /// <summary>The heap where the ground is too low, once nothing is taken there any more: by the rules of every heap, so none on a player, none that makes a wall, and none that hangs over a hollow.</summary>
    private Verdict Raises(Want want, IReadOnlyList<Vector3> players, out HuntDig dig)
    {
        dig = default;
        if (_place is not { } place || place is { Says: Verdict.Digs, Cuts: > 0 }) return Verdict.Waits;
        if (place.Says is not (Verdict.Digs or Verdict.Shallow or Verdict.Holed)) return place.Says;
        // How high the ground is where they come to her head and where they stand at it, over the plane she lies in.
        var stand = (Come: 0f, At: 0f);
        for (var i = 0; i < 2; i++)
        {
            if ((world.Ground(_placeFeet[i]) ?? Now(_placeFeet[i])) is not { } there) return Verdict.Waits;
            if (i == 0) stand.Come = there - _placeFeet[i].Y;
            else stand.At = there - _placeFeet[i].Y;
        }
        var lowest = Math.Min(stand.Come, stand.At);
        if (lowest > PlaceLow) return Verdict.Shallow;
        var (says, under) = (Verdict.Holed, false);
        // In the middle between the two, or where only one of them is in a dip, in that one.
        foreach (var spot in (ReadOnlySpan<Vector3>)[want.Spot - Vector3.UnitY * PlaceOver, _placeFeet[stand.Come < stand.At ? 0 : 1]])
        {
            if (Now(spot) is not { } ground) return Verdict.Waits;
            var height = Math.Clamp(PlaceFull + spot.Y - ground, 0, HeapHigh);
            if (height < DigsAtLeast || !Helps(0, stand.Come) || !Helps(1, stand.At)) continue;
            var heap = want with { Spot = spot with { Y = ground }, Depth = height, Half = height * MathF.Sqrt(2 * HuntDig.HeapBall - 1) };
            under = players.Any(feet => Flat(feet - spot) < MathF.Pow(heap.Half + HeapGap, 2));
            if (under && _now < want.Due + PlaceHeapWaits) return Verdict.Waits;
            says = Lies(heap, players, out dig);
            if (says is Verdict.Digs or Verdict.Waits) return says;
            if (under) break;

            // It is round: beside its middle it is lower than there. What is there already the game has said itself, so that may be nearly as low as they can stand.
            bool Helps(int one, float now)
            {
                var (aside, ball) = (Flat(_placeFeet[one] - spot), HuntDig.HeapBall * height);
                return now >= PlaceEnough || aside < ball * ball && ground + height - ball + MathF.Sqrt(ball * ball - aside) - _placeFeet[one].Y >= PlaceUse;
            }
        }
        if (lowest < -FinishWay.Lower)
            NoPlace ??= FormattableString.Invariant($"the ground is {-lowest:0.0} m lower there than she lies, and no earth can be thrown up: {(says is Verdict.Holed or Verdict.Shallow ? "it wouldn't hold" : under ? "somebody stands there" : Told(says))}");
        return says;
    }

    /// <summary>
    /// Whether there may be a place, and how far its sides go. The best has a side all round that is walked up. Where there is none such, beside a steep hill or a ledge, the hill may stand over it as a bank, as long as one walks out of it
    /// to another side.
    /// </summary>
    private (Verdict Says, float Reach, int Cuts, double Every) Whole(Vector3 spot, Vector3 rises, float half)
    {
        // What is reckoned is one thing, and what the game has there another.
        var stands = Stands(spot, rises, half);
        (int Grade, float Reach, float Most) best = (3, 0, 0);
        foreach (var reach in (ReadOnlySpan<float>)[PlaceReach, PlaceMost])
        {
            var patch = Looks(spot, reach, formula: true);
            var (most, deepest) = Tries(patch, new(spot, reach, false, Low: rises, Level: half), stands);
            if (most < PlaceAtLeast) return (Verdict.Shallow, 0, 0, 0);
            if (deepest > Deepest) continue;
            var wall = Highest(patch.Tried);
            var grade = wall <= GreatWall ? 0 : wall <= patch.Wall + 0.01f ? 1 : wall <= PlaceBank ? 2 : 3;
            // Nobody is shut in who could walk out of there before.
            if (grade is 1 or 2 && !LeadsOut(patch, patch.Tried, spot, reach) && (grade == 2 || LeadsOut(patch, patch.Ground, spot, reach))) grade = 3;
            if (grade < best.Grade) best = (grade, reach, most);
            if (grade == 0) break;
        }
        if (best.Grade == 3) return (Verdict.Holed, 0, 0, 0);
        var cuts = Math.Clamp((int)MathF.Ceiling((best.Most - PlaceOver) / PlaceStep), 1, PlaceCuts);
        return (Verdict.Digs, best.Reach, cuts, Math.Min(PlaceEvery, PlaceWithin / Math.Max(cuts - 1, 1)));
    }

    /// <summary>What a cut would leave of the ground there, and how much it takes at most: from what is there now, and from the land as it was.</summary>
    private static (float Most, float Deepest) Tries(Patch patch, in HuntDig dig, float most)
    {
        var (deepest, side) = (0f, patch.Ground.GetLength(0));
        for (var i = 0; i < side; i++)
            for (var k = 0; k < side; k++)
            {
                var (now, was) = (patch.Ground[i, k], patch.Was![i, k]);
                var then = patch.Tried[i, k] = Then(now, was, patch.Corner + new Vector3(i * Grid, 0, k * Grid), dig);
                if (then < now) (most, deepest) = (Math.Max(most, now - then), Math.Max(deepest, was - then));
            }
        return (most, deepest);
    }

    /// <summary>On that ground somebody in the middle walks out of it, over nothing steeper than 45 degrees, to where nothing is taken. So they walk in there as well.</summary>
    private static bool LeadsOut(Patch patch, float[,] of, Vector3 spot, float reach)
    {
        var side = of.GetLength(0);
        var been = new bool[side, side];
        Queue<(int I, int K)> next = new([((int)MathF.Round((spot.X - patch.Corner.X) / Grid), (int)MathF.Round((spot.Z - patch.Corner.Z) / Grid))]);
        while (next.TryDequeue(out var at))
        {
            if (been[at.I, at.K]) continue;
            been[at.I, at.K] = true;
            if (Flat(patch.Corner + new Vector3(at.I * Grid, 0, at.K * Grid) - spot) > (reach + 1) * (reach + 1)) return true;
            foreach (var (di, dk) in s_ways)
                if (at.I + di is var i && at.K + dk is var k && i >= 0 && k >= 0 && i < side && k < side && !been[i, k] && Math.Abs(of[i, k] - of[at.I, at.K]) <= Grid * MathF.Sqrt(di * di + dk * dk) * 1.05f) next.Enqueue((i, k));
        }
        return false;
    }

    /// <summary>So high something stands over it where it is level, as the game has it.</summary>
    private float Stands(Vector3 spot, Vector3 rises, float half)
    {
        var high = 0f;
        for (var i = -1; i < 16; i++)
        {
            var beside = i < 0 ? spot : spot + Turned(Vector3.UnitZ, 45 * i) * half * (i < 8 ? 0.45f : 0.9f);
            beside.Y = Plane(beside, spot, rises);
            if (world.Ground(beside) is { } there) high = Math.Max(high, there - beside.Y);
        }
        return high;
    }

    private static float Plane(Vector3 at, Vector3 spot, Vector3 rises) => spot.Y + Vector3.Dot((at - spot) with { Y = 0 }, rises);

    /// <summary>Nobody's base, no chest and no villager, no water and no deadly Shroud.</summary>
    private Verdict Free(Vector3 spot, Vector3 rises, float half, float reach)
    {
        for (var i = -1; i < 8; i++)
        {
            var beside = i < 0 ? spot : spot + Turned(Vector3.UnitZ, 45 * i) * half;
            switch (world.Water(beside with { Y = Plane(beside, spot, rises) + 0.2f }))
            {
                case null: return Verdict.Waits;
                case true: return Verdict.Water;
            }
        }
        switch (world.Deadly(spot))
        {
            case null: return Verdict.Waits;
            case true: return Verdict.Shroud;
        }
        // The tool takes columns, not a ball tangent at the middle. Include both the downhill edge and the tops of the columns.
        var below = rises.Length() * reach;
        var above = below + Ramp * (reach - half) + Deepest + LiveHuntGround.BowlClears;
        var radius = float.Hypot(reach, (above + below) / 2);
        return Whose(spot with { Y = spot.Y + (above - below) / 2 }, radius, FireDestroys.WildAndRuins, new HuntDig(spot, reach, false, Low: rises, Level: half));
    }

    /// <summary>The ground of the place there: level with her in its middle, and rising from there to all sides. Null: that is beyond it.</summary>
    internal static float? PlaceFloor(Vector3 at, Vector3 middle, float reach, float half, Vector3 rises)
    {
        var off = Flat(at - middle);
        if (off >= reach * reach) return null;
        return middle.Y + rises.X * (at.X - middle.X) + rises.Z * (at.Z - middle.Z) + Math.Max(0, MathF.Sqrt(off) - half) * Ramp;
    }
}
