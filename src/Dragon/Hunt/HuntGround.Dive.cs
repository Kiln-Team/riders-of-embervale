// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// The crater of her dive. In its middle is the hole she lies in: twelve metres wide and as deep as her clips need, and ahead of it the ground stays whole, for there her hands come down as she climbs out. So its middle lies a step
/// behind where she lies. Round it goes a wide, soft bowl. It is deepest where she lies, but its round edge lies so far back that it ends where that ground begins: together the crater of More Spells' Orbital Strike, only
/// smaller. Where there is no room for the bowl, the hole comes alone.
/// </summary>
internal sealed partial class HuntGround
{
    /// <summary>
    /// She chooses only ground that hasn't been dug any deeper than the first of these. Once she is on her way there, gobs may have torn it up and the land may slope: then a crater that is less deep will do, but no less than the
    /// second. Where hardly any place is whole any more, the last says how deep it may be dug already.
    /// </summary>
    internal const float DivesInto = 0.7f, DivesAtLeast = 1.4f, TornInto = 1.6f;
    /// <summary>The hole: so wide, and so deep in its middle.</summary>
    internal const float DiveWide = 12, DiveDeep = 2.9f;
    /// <summary>The ball that cuts it.</summary>
    internal static readonly float DiveBall = Ball(DiveWide / 2, DiveDeep);
    /// <summary>So far round her as she strikes the ground is painted black: no blast of the game's is wider than 8 m.</summary>
    private const float DivePaint = 6.75f;
    /// <summary>The bowl: so wide; so deep where it is deepest, in the middle of the hole, or on uneven land no less than that; and the middle of its edge lies so far behind there.</summary>
    internal const float BowlWide = 18, BowlDeep = 3, BowlAtLeast = 1.6f, BowlBehind = 4.5f;
    /// <summary>Ahead of where she lies the hole ends where the bowl does.</summary>
    private const float DiveAhead = BowlWide / 2 - BowlBehind;
    /// <summary>The bowl is cut right after the hole. Heaps of the crater; and bites out of its rim, so far from ahead of her in degrees at least.</summary>
    private const double BowlAfter = 0.03;
    private const int CraterHeaps = 14, RimBites = 7, RimFrom = 60;

    /// <summary>The hole whose bowl hasn't come yet.</summary>
    private (Vector3 At, Vector3 Way, float Wide)? _bowl;
    /// <summary>A place is only asked about.</summary>
    private bool _asks;

    /// <summary>What has been taken so far, in its order: whoever keeps what the ground says of a place asks again when something comes near it.</summary>
    internal int Bites => _taken.Count;
    internal (Vector3 At, float Radius) Bite(int one) => (_taken[one].Middle, _taken[one].Radius);

    /// <summary>Wherever she looks, nothing opens under her any more.</summary>
    internal bool DigsNoMore => world.Destroys == FireDestroys.Nothing || Count.Started >= MostEver;

    /// <summary>If she falls on that place now: so deep under the land as it was her crater will be where she lies. 0: none may be dug, or none that deserves the name. Null: nobody can tell yet, but whoever has to look has been asked.</summary>
    /// <param name="way">Where her nose will point as she strikes: the middle of the hole lies behind the place. Default: not known yet (<see cref="HuntHoles"/>), and it is tried out round the place itself, which is
    /// near enough to choose by; whoever chooses it asks again.</param>
    internal float? DivesTo(Vector3 at, Vector3 way = default) => DivesTo(at, out _, way: way);

    /// <param name="why">Of a 0: for the log.</param>
    /// <param name="had">The hole has been tried out already, and nothing was dug there since: so deep it was. Then only whose land it is counts.</param>
    internal float? DivesTo(Vector3 at, out string why, float? had = null, Vector3 way = default)
    {
        why = "";
        var destroys = world.Destroys;
        if (destroys == FireDestroys.Nothing) return No("the server lets her break nothing", out why);
        if (Count.Started >= MostEver) return No("too much has been dug in this fight", out why);
        if (First(at) is not { } was) return null;
        world.Expects(at);
        _asks = true;
        try
        {
            // Whose land it is costs little, and trying out the hole much.
            var behind = Behind(DiveWide);
            var middle = way == default ? at : at - Vector3.Normalize(way with { Y = 0 }) * behind;
            if (First(middle) is not { } under) return null;
            middle.Y = under;
            if (Whose(middle with { Y = under - DiveDeep + DiveBall }, DiveBall, destroys) is var whose && whose == Verdict.Waits) return null;
            if (whose != Verdict.Digs) return No(Told(whose), out why);
            if (had is { } known) return known;
            var verdict = Shapes(new(HuntScar.Dive, middle, DiveWide / 2, DiveDeep, 0, _now, way, false), [], destroys, out var dig, out _);
            if (verdict == Verdict.Waits) return null;
            if (verdict != Verdict.Digs) return No(Told(verdict), out why);
            // So deep it is where she lies, which is a little behind the place itself.
            var off = way == default ? 0 : behind - HuntWay.LiesBehind;
            return was - (dig.At.Y - MathF.Sqrt(dig.Radius * dig.Radius - off * off)) is var deep && deep >= DivesAtLeast ? deep : No("the hole would be too shallow", out why);
        }
        finally { _asks = false; }

        static float No(string because, out string why)
        {
            why = because;
            return 0;
        }
    }

    /// <summary>Why there is no hole, for the log.</summary>
    private string Told(Verdict of) => of switch
    {
        Verdict.Spared => world.LastSpared is { Length: > 0 } spared ? spared : "land that is spared",
        Verdict.Base => "somebody's base",
        Verdict.Water => "water",
        Verdict.Shroud => "deadly Shroud under it",
        Verdict.Posts => "the posts of the trap",
        _ => "no hole without a wall",
    };

    /// <summary>Whose land it is lets the bowl come there too, if she falls that way: at the edge of a vault it may be only the hole. As long as nobody can tell, it does.</summary>
    /// <param name="way">Where her nose points as she strikes.</param>
    internal bool BowlMay(Vector3 at, Vector3 way)
    {
        var spot = at - way * BowlBehind;
        if (First(spot) is not { } ground) return true;
        _asks = true;
        try
        {
            var radius = Ball(BowlWide / 2, BowlDeep);
            return Whose(spot with { Y = ground - BowlDeep + radius }, radius, FireDestroys.WildAndRuins) is Verdict.Digs or Verdict.Waits;
        }
        finally { _asks = false; }
    }

    /// <summary>As she strikes: the bowl comes with it, by all that is known now.</summary>
    internal bool BowlComes(Vector3 at, Vector3 way)
    {
        _asks = true;
        try { return Bowls(new(HuntScar.Bowl, at - way * BowlBehind, BowlWide / 2, BowlDeep, 0, _now, way, false), world.Destroys, out _) == Verdict.Digs; }
        finally { _asks = false; }
    }

    /// <summary>Round the hole of her dive.</summary>
    private void Bowl(Vector3 at, Vector3 way, float wide, float deep)
    {
        _bowl = (at, way, wide);
        // Nothing but her great dive has one.
        if (wide < DiveWide)
        {
            NoBowl();
            return;
        }
        var middle = at - way * BowlBehind;
        Sweeps(at - way * Behind(wide), Ball(wide / 2, deep) + SweptBeyond);
        Sweeps(middle, BowlWide / 2 + SweptBeyond);
        Adds(HuntScar.Bowl, middle, BowlWide, BowlDeep, 0, BowlAfter, way, heaps: CraterHeaps);
    }

    /// <summary>So far behind where she lies the middle of a hole so wide lies.</summary>
    private static float Behind(float wide) => Math.Max(wide / 2 - DiveAhead, 0);

    /// <summary>There is no room for it: then the hole has the rim.</summary>
    private void NoBowl()
    {
        if (_bowl is not { } hole) return;
        IsThere(hole.At - hole.Way * Behind(hole.Wide), hole.Wide / 2, hole.Way, 0.5f);
    }

    /// <summary>The crater is there: its earth lies round it, its rim is torn, and it is said how wide it is.</summary>
    private void IsThere(Vector3 middle, float half, Vector3 way, float cracks)
    {
        _bowl = null;
        // The bowl takes the ground from under whatever stands on it, twice as far out as her blow alone breaks trees and rocks: they would stay there in the air.
        if (half > DiveWide / 2) world.Breaks(middle, half + 0.5f, 0, false);
        Throws(new(half > DiveWide / 2 ? HuntScar.Bowl : HuntScar.Dive, middle, half, 0, 0, _now, way, false, CraterHeaps));
        // Three cracks run out of it, none of them ahead of her: there her hands and feet come down.
        var begins = 180 + _dice.Whole(-15, 15);
        for (var ray = 0; ray < 3; ray++)
        {
            var along = Turned(way, begins + 120 * ray);
            for (var i = 0; i < 2; i++) Adds(HuntScar.Dive, middle + along * (half + 0.6f + 1.4f * i), 1.6f, 0.6f, 3, 0.1 * (i + 1));
        }
        // The rim of a great one isn't round.
        for (var i = 0; cracks == 0 && i < RimBites; i++)
        {
            var along = Turned(way, RimFrom + (360 - 2 * RimFrom) * (i + 0.5f) / RimBites + _dice.Whole(-12, 12));
            Adds(HuntScar.Dive, middle + along * (half - 0.4f), (float)_dice.Between(1.8, 3), 0.7f, 3, 0.05 * i);
        }
        // Everything one sees of it has its middle where she lies.
        world.Shows(new(HuntGroundWord.CraterOpens, middle + way * (half > DiveWide / 2 ? BowlBehind : Behind(2 * half)), way, 2 * half));
    }

    /// <summary>The bowl for what is wanted, if there may be one: on wild land only, and as deep as it can be without a wall anywhere.</summary>
    private Verdict Bowls(Want want, FireDestroys destroys, out HuntDig dig)
    {
        dig = default;
        var (spot, half) = (want.Spot, want.Half);
        if (!_land.Knows(spot, half + Beyond) || First(spot) is not { } ground) return Verdict.Waits;
        var bottom = ground - want.Depth;
        for (var i = -1; i < 8; i++)
        {
            var beside = i < 0 ? spot with { Y = bottom + 0.2f } : spot + Turned(Vector3.UnitZ, 45 * i) * half * 0.9f;
            if (i >= 0 && First(beside) is { } there) beside.Y = there + 0.1f;
            switch (world.Water(beside))
            {
                case null: return Verdict.Waits;
                case true: return Verdict.Water;
            }
        }
        switch (world.Deadly(spot with { Y = bottom }))
        {
            case null: return Verdict.Waits;
            case true: return Verdict.Shroud;
        }
        // Asked for the ball the ground would cut in the same way.
        var radius = Ball(half, want.Depth);
        switch (Whose(spot with { Y = bottom + radius }, radius, FireDestroys.WildAndRuins))
        {
            case Verdict.Digs: break;
            case var other: return other;
        }
        var patch = Looks(spot, half, swept: half + SweptBeyond, formula: true);
        for (var deep = want.Depth; deep >= BowlAtLeast; deep -= 0.4f)
        {
            dig = new(spot with { Y = ground }, half, false, Bowl: deep, Low: want.Way * BowlBehind);
            if (!BowlWalls(patch, dig)) return Verdict.Digs;
        }
        return Verdict.Shallow;
    }

    /// <summary>Whether that bowl would leave a wall there that isn't there already.</summary>
    private static bool BowlWalls(Patch patch, HuntDig bowl)
    {
        var side = patch.Ground.GetLength(0);
        for (var i = 0; i < side; i++)
            for (var k = 0; k < side; k++)
                patch.Tried[i, k] = Then(patch.Ground[i, k], patch.Was![i, k], patch.Corner + new Vector3(i * Grid, 0, k * Grid), bowl);
        return Highest(patch.Tried) is var then && then > GreatWall && then > patch.Wall + 0.01f;
    }

    /// <summary>How high the ground is after a cut that is no ball: everything over it is gone.</summary>
    private static float Then(float high, float was, Vector3 at, in HuntDig cut) => Math.Min(high, cut.Floor(was, at) ?? high);

    /// <summary>The ground of a bowl there; null: that is beside it. It lies under the land as it was, so on a slope it slopes too, and no roof is left over it.</summary>
    internal static float? BowlFloor(float was, Vector3 at, Vector3 middle, float half, float deep, Vector3 low)
    {
        if (Flat(at - middle) >= half * half) return null;
        // So far it is from the lowest place to the edge that way: a circle seen from a point that isn't its middle.
        var off = (at - middle - low) with { Y = 0 };
        var far = off.Length();
        if (far < 0.01f) return was - deep;
        var along = Vector3.Dot(off, low) / far;
        var edge = MathF.Sqrt(half * half - low.LengthSquared() + along * along) - along;
        return was - deep * (1 - far * far / (edge * edge));
    }
}
