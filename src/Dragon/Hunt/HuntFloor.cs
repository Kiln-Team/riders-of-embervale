// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The clearing around a trap, as far as she can fight in it: where the ground bears her, where the Shroud lets people live, and what stands in it. It is looked at a little in each step while she still circles, so that later nobody has to ask.
/// All places are metres from the bait. Where nobody could tell she doesn't go.
/// </summary>
internal sealed partial class HuntFloor(IHuntPlace place, HuntTrap trap)
{
    /// <summary>One look at the ground for each square so wide, as far around the place where she lands as this; and so many of them in a step.</summary>
    internal const float Every = 3, Around = 30;
    private const int Cells = (int)(Around / Every), LooksPerStep = 8;
    /// <summary>Whether the Shroud kills is asked in every third square each way, and what is said there goes for the squares two around it. Such a question counts as so many looks.</summary>
    private const int Asks = 3, Goes = 2, Costs = 4;
    /// <summary>From one square to the next the ground may rise or fall so much, and in all so much.</summary>
    private const float Step = 1.1f, Most = 6;
    /// <summary>Whatever is higher than this over the ground has to be so far from the middle of her body; and more when she comes down with open wings.</summary>
    private const float Low = 1.3f * Made, BodyNeeds = 4.5f * Made, WingsNeed = 7 * Made, Made = DragonNumbers.MadeAt;
    /// <summary>Trees and rocks are looked for so far around, up to this height: she flies between them and over them. As far as she comes down for a strip: out there on her round she is high over all of it.</summary>
    internal const float Seeks = 125;
    private const float Tall = 60;
    /// <summary>In the air everything stays so far from her middle, and so far below her feet.</summary>
    private const float WingsWide = 12 * Made, Below = 3;

    private readonly Vector3 _middle = -trap.Ahead * HuntNumbers.StandsBehind;
    private readonly float?[,] _heights = new float?[2 * Cells + 1, 2 * Cells + 1];
    private readonly bool[,] _bears = new bool[2 * Cells + 1, 2 * Cells + 1], _lands = new bool[2 * Cells + 1, 2 * Cells + 1], _deadly = new bool[2 * Cells + 1, 2 * Cells + 1];
    private IHuntLook? _look;
    private List<HuntSolid>? _solids;
    /// <summary>The same by the squares they stand in, so wide each: in a wood she asks for hundreds of places in one step.</summary>
    private const float Square = 12;
    private const int Squares = (int)(2 * Seeks / Square) + 1;
    private readonly List<HuntSolid>?[,] _stands = new List<HuntSolid>?[Squares, Squares];
    private int _next;
    // The first question may only start loading the land. Ask again on later steps, within the same budget.
    private readonly Queue<(int Cell, int Tried)> _cold = [];

    /// <summary>All of it has been looked at.</summary>
    internal bool Known { get; private set; }
    /// <summary>The place where she comes down from outside.</summary>
    internal Vector3 Middle => _middle;
    /// <summary>The share of it that bears her, 0 to 1: for the log.</summary>
    internal double Free { get; private set; }

    /// <summary>Looks at a little more of it.</summary>
    internal void Look()
    {
        if (Known)
        {
            LooksAgain();
            return;
        }
        if (_solids is null)
        {
            Vector3 round = new(Seeks, 0, Seeks);
            _look ??= place.Around(HuntTrap.At(trap.Bait, -round - Vector3.UnitY * 15), HuntTrap.At(trap.Bait, round + Vector3.UnitY * Tall));
            if (_look.Next() is not { } all) return;
            _solids = [.. all];
            foreach (var solid in all) Puts(solid);
            return;
        }
        const int side = 2 * Cells + 1;
        var waiting = _cold.Count;
        for (var looks = 0; looks < LooksPerStep && (_next < side * side || waiting-- > 0);)
        {
            var (cell, tried) = _next < side * side ? (_next++, 0) : _cold.Dequeue();
            var (i, k) = (cell % side, cell / side);
            if (DragonPrey.Flat(Cell(i, k) - _middle) > Around) continue;
            looks++;
            if (HuntTrap.On(place, trap.Bait, Cell(i, k)) is not { } ground)
            {
                if (tried + 1 < Vain) _cold.Enqueue((cell, tried + 1));
                continue;
            }
            Finds(i, k, (float)(ground.Y - trap.Bait.Y));
            if (i % Asks != 0 || k % Asks != 0) continue;
            looks += Costs;
            if (place.Deadly(ground) is not true) continue;
            for (var a = Math.Max(i - Goes, 0); a <= Math.Min(i + Goes, 2 * Cells); a++)
                for (var b = Math.Max(k - Goes, 0); b <= Math.Min(k + Goes, 2 * Cells); b++) _deadly[a, b] = true;
        }
        if (_next < side * side || _cold.Count > 0) return;
        var (inside, free) = (0, 0);
        for (var i = 0; i < side; i++)
            for (var k = 0; k < side; k++)
            {
                if (_heights[i, k] is null) continue;
                inside++;
                Judges(i, k);
                if (_bears[i, k]) free++;
            }
        (Known, Free) = (true, inside == 0 ? 0 : (double)free / inside);
    }

    /// <summary>Whether that square bears her, by the ground as it was: what she digs herself stops her nowhere (<see cref="HuntGround"/> takes no more than she gets over).</summary>
    private void Judges(int i, int k)
    {
        if (_heights[i, k] is not { } here) return;
        // She would stand well in deadly Shroud, but nobody could follow her there or climb onto her.
        _bears[i, k] = !_deadly[i, k] && Math.Abs(here - trap.Ground) <= Most && Even(i, k, here) && IsFree(Cell(i, k) with { Y = here }, BodyNeeds);
        _lands[i, k] = _bears[i, k] && IsFree(Cell(i, k) with { Y = here }, WingsNeed);
    }

    private Vector3 Cell(int i, int k) => _middle + new Vector3((i - Cells) * Every, 0, (k - Cells) * Every);

    private bool Even(int i, int k, float here)
    {
        for (var a = Math.Max(i - 1, 0); a <= Math.Min(i + 1, 2 * Cells); a++)
            for (var b = Math.Max(k - 1, 0); b <= Math.Min(k + 1, 2 * Cells); b++)
                // Beyond the edge of what was looked at nobody knows, and she doesn't go there anyway.
                if (_heights[a, b] is { } there && Math.Abs(there - here) > Step * (a != i && b != k ? 1.4f : 1)) return false;
        return true;
    }

    /// <summary>Nothing that is higher than her ankles stands there.</summary>
    private bool IsFree(Vector3 at, float needs)
    {
        // The posts of the trap still stand when the net has burst.
        foreach (var post in Standing)
            if (new Vector2((float)(post.X - trap.Bait.X) - at.X, (float)(post.Z - trap.Bait.Z) - at.Z).Length() < needs) return false;
        return !Stands(at, needs, at.Y + Low);
    }

    private static int In(double off) => Math.Clamp((int)Math.Floor((off + Seeks) / Square), 0, Squares - 1);

    private void Puts(in HuntSolid solid)
    {
        for (var a = In(solid.Min.X - trap.Bait.X); a <= In(solid.Max.X - trap.Bait.X); a++)
            for (var b = In(solid.Min.Z - trap.Bait.Z); b <= In(solid.Max.Z - trap.Bait.Z); b++) (_stands[a, b] ??= []).Add(solid);
    }

    /// <summary>Something that is higher than that is nearer to the place than so far.</summary>
    private bool Stands(Vector3 at, float near, float over)
    {
        for (var a = In(at.X - near); a <= In(at.X + near); a++)
            for (var b = In(at.Z - near); b <= In(at.Z + near); b++)
                if (_stands[a, b] is { } all)
                    foreach (var solid in all)
                        if (solid.Max.Y - trap.Bait.Y > over && Off(solid, at) < near) return true;
        return false;
    }

    private float Off(in HuntSolid solid, Vector3 at)
    {
        var (x, z) = (trap.Bait.X + at.X, trap.Bait.Z + at.Z);
        return new Vector2((float)Math.Max(Math.Max(solid.Min.X - x, x - solid.Max.X), 0), (float)Math.Max(Math.Max(solid.Min.Z - z, z - solid.Max.Z), 0)).Length();
    }

    /// <summary>The height of the ground there as it was when she came. Null: nobody knows, or it is outside.</summary>
    /// <param name="rim">Asked for what she digs: at the rim, where not all four corners round a place have been looked at, those that have been say it. Else nobody knows there.</param>
    internal float? First(Vector3 at, bool rim = true)
    {
        var (x, z) = ((at.X - _middle.X) / Every + Cells, (at.Z - _middle.Z) / Every + Cells);
        var (i, k) = ((int)MathF.Floor(x), (int)MathF.Floor(z));
        var (u, v) = (x - i, z - k);
        if (i >= 0 && k >= 0 && i < 2 * Cells && k < 2 * Cells && _heights[i, k] is { } a && _heights[i + 1, k] is { } b && _heights[i, k + 1] is { } c && _heights[i + 1, k + 1] is { } d)
            return float.Lerp(float.Lerp(a, b, u), float.Lerp(c, d, u), v);
        if (!rim) return null;
        // She stands and digs there too: those that have been say it, if one of them is as near as the square she is judged by.
        var (high, known) = (0f, 0f);
        for (var e = 0; e < 2; e++)
            for (var f = 0; f < 2; f++)
                if (i + e >= 0 && k + f >= 0 && i + e <= 2 * Cells && k + f <= 2 * Cells && _heights[i + e, k + f] is { } one)
                {
                    var counts = (e == 0 ? 1 - u : u) * (f == 0 ? 1 - v : v);
                    (high, known) = (high + counts * one, known + counts);
                }
        return known > 0.2f ? high / known : null;
    }

    /// <summary>The height of the ground there if somebody could come down on it and live: not where nobody has looked, and not in deadly Shroud.</summary>
    internal float? Lives(Vector3 at)
    {
        var (i, k) = ((int)MathF.Round((at.X - _middle.X) / Every) + Cells, (int)MathF.Round((at.Z - _middle.Z) / Every) + Cells);
        return i < 0 || k < 0 || i > 2 * Cells || k > 2 * Cells || _deadly[i, k] ? null : Height(at);
    }

    /// <summary>Whoever goes there dies of the Shroud, as far as anybody has looked.</summary>
    internal bool IsDeadly(Vector3 at) => Height(at) is not null && Lives(at) is null && Math.Abs(at.X - _middle.X) <= Around && Math.Abs(at.Z - _middle.Z) <= Around;
    /// <summary>A tree, a rock or a wall stands there, too high to step on: nobody walks through it.</summary>
    internal bool IsShut(Vector3 at) => Stands(at, 0.4f, at.Y + 1);

    /// <summary>She can stand there; <paramref name="wings"/>: and come down there with open wings.</summary>
    internal bool Bears(Vector3 at, bool wings = false)
    {
        if (!Known) return false;
        var (i, k) = ((int)MathF.Round((at.X - _middle.X) / Every) + Cells, (int)MathF.Round((at.Z - _middle.Z) / Every) + Cells);
        return i >= 0 && k >= 0 && i <= 2 * Cells && k <= 2 * Cells && (wings ? _lands : _bears)[i, k];
    }

    /// <summary>How far below the old ground she will put her feet by choice.</summary>
    private const float StepDown = 0.4f;

    /// <summary>Come down beside a hole if there is room. She must still find her way down in a torn clearing.</summary>
    internal Vector3? Footing(Vector3 wanted, float within, Func<Vector3, bool>? fits = null)
    {
        var near = Near(wanted, within, fits);
        return near is { } feet && Dug(feet) > StepDown
            ? Near(wanted, within, at => Dug(at) <= StepDown && (fits is null || fits(at))) ?? near
            : near;
    }

    /// <summary>Prefer a walk on firm ground. A hole she is already in must never stop her leaving it.</summary>
    internal bool CanWalk(Vector3 from, Vector3 ahead, float far)
    {
        if (!Leads(from, from + ahead * far)) return false;
        if (!IsDug || Dug(from) > StepDown) return true;
        for (var on = far; on > 0; on--)
            if (Dug(from + ahead * on) > StepDown) return false;
        return true;
    }

    /// <summary>She can go straight from one place to the other. Where she stands already doesn't count: she has to be able to leave a bad place.</summary>
    internal bool Leads(Vector3 from, Vector3 to, bool wings = false)
    {
        var way = (to - from) with { Y = 0 };
        var far = way.Length();
        for (var on = 2f; on < far; on += 2)
            if (!Bears(from + way * (on / far))) return false;
        return Bears(to, wings);
    }

    /// <summary>The place nearest to another one where she can come down, no farther from it than that. Null: there is none.</summary>
    internal Vector3? Near(Vector3 wanted, float within, Func<Vector3, bool>? fits = null)
    {
        Vector3? best = null;
        var least = within;
        if (!Known) return null;
        // Only the squares that lie so near: she looks for many places in one step, and mostly for one a few metres off.
        var ((from, to), (first, last)) = (Squares(wanted.X - _middle.X), Squares(wanted.Z - _middle.Z));
        for (var i = from; i <= to; i++)
            for (var k = first; k <= last; k++)
            {
                if (!_lands[i, k] || DragonPrey.Flat(Cell(i, k) - wanted) is var far && far > least) continue;
                var there = Cell(i, k) with { Y = Height(Cell(i, k)) ?? _heights[i, k]!.Value };
                if (fits is not null && !fits(there)) continue;
                (best, least) = (there, (float)DragonPrey.Flat(Cell(i, k) - wanted));
            }
        return best;

        (int From, int To) Squares(float off) => ((int)Math.Clamp(MathF.Floor((off - within) / Every) + Cells, 0, 2 * Cells + 1), (int)Math.Clamp(MathF.Ceiling((off + within) / Every) + Cells, -1, 2 * Cells));
    }

    /// <summary>In the air: nothing reaches up to her from the ground there. <paramref name="feet"/>: where her feet are.</summary>
    internal bool IsAir(Vector3 feet, float wide = WingsWide)
    {
        if (!Known) return false;
        foreach (var post in Standing)
            if (feet.Y < post.Y - trap.Bait.Y + HuntNumbers.PostsHigh + 1 && new Vector2((float)(post.X - trap.Bait.X) - feet.X, (float)(post.Z - trap.Bait.Z) - feet.Z).Length() < wide) return false;
        if (Stands(feet, wide, feet.Y - Below)) return false;
        // Farther out only the land itself counts, and there somebody has to be asked.
        return Height(feet) is not { } ground || feet.Y >= ground + Below;
    }

    /// <summary>Nothing stands in a way through the air, from so many seconds after its beginning on: as she takes off she is still among what stands around her.</summary>
    /// <param name="until">And up to there: at the end of a fall she is among it again. Null: to its end.</param>
    internal bool Clears(in HuntCurve way, float from = 0, float? until = null)
    {
        var end = until ?? way.Lasts;
        for (var t = from; ; t += 0.25f)
        {
            if (!IsAir(way.At(MathF.Min(t, end)) - Vector3.UnitY * DragonNumbers.Turns.Y)) return false;
            if (t >= end) return true;
        }
    }

    /// <summary>A leap from one place to another gets over or past whatever stands between them.</summary>
    internal bool Jumps(Vector3 from, Vector3 to)
    {
        if (!Known) return false;
        // The posts are higher than any leap.
        for (var t = HuntClips.Leap.LeavesGround + 0.2; t < HuntClips.Leap.ComesDown; t += 0.15)
        {
            var (share, up) = HuntClips.Leap.Hop(t);
            var feet = Vector3.Lerp(from, to, share) + Vector3.UnitY * up;
            if (Height(feet) is { } ground && feet.Y < ground || !IsFree(feet, BodyNeeds)) return false;
        }
        return true;
    }

    /// <summary>The land itself is below her feet there, asked now. Null: nobody can tell.</summary>
    internal bool? IsOverLand(Vector3 feet) => Land(feet) is { } land ? feet.Y >= land + Below : null;

    /// <summary>How high the land is there, far out too, seen from a little over that place. Null: nobody can tell.</summary>
    internal float? Land(Vector3 at) => Height(at) ?? (place.Ground(HuntTrap.At(trap.Bait, at with { Y = at.Y + 30 })) is { } ground ? (float)(ground - trap.Bait.Y) : null);

    /// <summary>How far that place is from the nearest post of the trap that still stands. Null: none does.</summary>
    internal float? ToAPost(Vector3 at)
    {
        float? least = null;
        foreach (var post in Standing)
            if (new Vector3((float)(post.X - trap.Bait.X) - at.X, (float)(post.Y - trap.Bait.Y) - at.Y, (float)(post.Z - trap.Bait.Z) - at.Z).Length() is var far && !(far >= least)) least = far;
        return least;
    }
}
