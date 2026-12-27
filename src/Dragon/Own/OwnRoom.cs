// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>The land as a tamed dragon asks for it, in the metres of her flight.</summary>
internal interface IOwnLand
{
    /// <summary>The height of the ground below a place; null: nobody can tell.</summary>
    double? Ground(Vector3 place);
    /// <summary>No rock and no wall between two places; null: nobody can tell.</summary>
    bool? Clear(Vector3 from, Vector3 to);
    /// <summary>Deep water.</summary>
    bool Wet(Vector3 ground);
    /// <summary>The Shroud there kills whoever stands in it. Null: nobody can tell now, because it isn't loaded there yet or too much was asked in this step.</summary>
    bool? Deadly(Vector3 ground);
    /// <summary>Trees, rocks and houses that reach into that box.</summary>
    IHuntLook Around(Vector3 min, Vector3 max);
    Vector3 Off(Kiln.WorldPosition at);
}

/// <summary>A place to be looked at: where her feet would stand, and the ways she could look there, the best first.</summary>
/// <param name="Straight">Too near for any way in but straight down.</param>
internal readonly record struct OwnPlace(Vector3 At, IReadOnlyList<float> Yaws, bool Straight = false);

/// <summary>One way down: where her feet will stand, the way she will look, and the clip that takes her there.</summary>
/// <param name="Size">Hers (<see cref="OwnRide.Size"/>): the clips' metres are those of 1.</param>
/// <param name="Sinks">Straight down: from so many metres over where her clip begins.</param>
/// <param name="Poor">How uneven the ground is there: 1 is what she likes.</param>
internal readonly record struct OwnWayIn(Vector3 Feet, float Yaw, DragonClip Clip, float Size = 1, float Sinks = OwnNumbers.SinksFrom, float Poor = 0)
{
    private (float Above, float Behind) From => DragonTables.Of(Clip.Name)!.From!.Value;
    internal Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(Yaw));
    /// <summary>The point she turns about, once she stands and where her clip begins.</summary>
    internal Vector3 Stands => Feet + Vector3.Transform(DragonNumbers.Turns * Size, HuntWay.Level(Yaw));
    internal Vector3 Gate => Stands + (Vector3.UnitY * From.Above - Ahead * From.Behind) * Size;
}

/// <summary>Something that stands about, as somebody sees it who looks a certain way: metres to the right and ahead, half its width and depth, and its foot and top.</summary>
internal readonly record struct OwnBox(float X, float Z, float Wide, float Deep, float Foot, float Top)
{
    internal static OwnBox Of(in HuntSolid solid, Func<Kiln.WorldPosition, Vector3> off, Vector3 from, float yaw) => Of(off(solid.Min), off(solid.Max), from, yaw);
    internal static OwnBox Of(Vector3 min, Vector3 max, Vector3 from, float yaw)
    {
        var (middle, half) = ((min + max) / 2 - from, (max - min) / 2);
        var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
        Vector3 side = new(ahead.Z, 0, -ahead.X);
        return new(Vector3.Dot(middle with { Y = 0 }, side), Vector3.Dot(middle with { Y = 0 }, ahead), half.X * MathF.Abs(side.X) + half.Z * MathF.Abs(side.Z), half.X * MathF.Abs(ahead.X) + half.Z * MathF.Abs(ahead.Z),
            min.Y - from.Y, max.Y - from.Y);
    }

    /// <summary>A young tree: thinner than <see cref="OwnNumbers.Thin"/> whichever way one looks at it.</summary>
    private bool Thin => MathF.Max(Wide, Deep) < OwnNumbers.Thin / 2;

    /// <summary>It would go through her as she flies there, her feet at that place: what is solid of her takes nothing at all, her trunk no more than a step, her wings what reaches up to them.</summary>
    /// <param name="squeezes">Her wings may reach into something.</param>
    internal bool Strikes(float size, bool squeezes)
    {
        if (MathF.Abs(Z) - Deep > OwnNumbers.TrunkLong * size) return false;
        if (Beside(OwnNumbers.SolidWide * size) && Top > OwnNumbers.SolidFrom * size && Foot < OwnNumbers.SolidTo * size) return true;
        return !Thin && (Beside(OwnNumbers.TrunkWide * size) && Top > OwnNumbers.Free[0].High * size && Foot < OwnNumbers.SolidTo * size
            || !squeezes && Beside(OwnNumbers.WingsBrush * size) && Top > OwnNumbers.WingsFrom * size && Foot < OwnNumbers.WingsTo * size);
    }

    /// <summary>It would where she sets down, whichever way she looks there, and over her as she comes down to that.</summary>
    /// <param name="squeezes">Her wings may reach into something: only her feet and her body count.</param>
    /// <param name="any">The least bad place will do: only what stands right under her counts.</param>
    /// <param name="near">How far round her feet nothing may stand; null: as the numbers say.</param>
    internal bool Fills(float size, float over, bool squeezes, bool any = false, float? near = null)
    {
        if (Foot > over + OwnNumbers.SolidTo * size) return false;
        if (Away < OwnNumbers.SolidWide * size && Top > OwnNumbers.SolidFrom * size) return true;
        if (Thin) return false;
        foreach (var (off, high) in OwnNumbers.Free)
        {
            if (Top > high * size && Away < (near ?? off) * size * (any ? OwnNumbers.AnyFree : 1)) return true;
            if (squeezes) return false;
            near = null;
        }
        return false;
    }

    /// <summary>Metres from there to it, along the ground.</summary>
    internal float Away => new Vector2(MathF.Max(MathF.Abs(X) - Wide, 0), MathF.Max(MathF.Abs(Z) - Deep, 0)).Length();
    internal bool Beside(float wide) => MathF.Abs(X) - Wide < wide;
}

/// <summary>
/// Looks for a place where she can land: even ground, nothing standing on it, and a way in with room for her wings. In a clearing without such a way she comes straight down. A little of it in each
/// step, and it ends at the first place that fits.
/// </summary>
/// <param name="straight">She stands in the air over it, so there is no way in for her but straight down.</param>
/// <param name="size">Hers.</param>
internal sealed class OwnRoom(IOwnLand land, IReadOnlyList<OwnPlace> places, bool straight = false, float size = 1)
{
    /// <summary>So many ways in are enough to choose from as she comes.</summary>
    private const int WaysEnough = 3;

    /// <summary>Metres down in which something may stand: from the air a place is as high as she is until its ground is known.</summary>
    internal const float Deep = 450;

    private IHuntLook? _around;
    private int _place, _yaw, _looks;
    private Vector3? _feet, _even;
    private bool _askedAgain;
    private readonly List<OwnWayIn> _ways = [], _below = [];
    private int _more;
    private bool _near;
    private int _found;
    private float _poor;
    /// <summary>The solids in the metres of her flight.</summary>
    private OwnBoxes? _boxes;
    private readonly List<(Vector3 Min, Vector3 Max)> _stand = [];

    /// <summary>So many steps more she looks for a way in at an angle once she could come straight down: it is quicker, and looks better.</summary>
    internal int More { get; init; }

    /// <summary>The ground may be so many times as uneven as she likes it (<see cref="OwnNumbers.Rough"/>).</summary>
    internal float Rough { get; init; } = 1;

    /// <summary>
    /// Where she is, when her rider flies her onto the ground: the places are as high as she is then, and on a hillside before her that is in the rock, where no ground is found. So there it is looked
    /// for from higher up as well, if nothing is between her and there: under a roof of rock that would be the top of the mountain.
    /// </summary>
    internal Vector3? FlownFrom { get; init; }

    /// <summary>Any place will do where nothing stands in her body itself.</summary>
    internal bool Squeezes { get; init; }
    /// <summary>The least bad one (<see cref="OwnDown.TakesAny"/>).</summary>
    internal bool TakesAny { get; init; }

    /// <summary>With somebody on her back: every second counts, and how she gets to the place is looked at as she sets out for it.</summary>
    internal bool Ridden { get; init; }

    /// <summary>What stands about there.</summary>
    internal IReadOnlyList<HuntSolid>? Solids { get; private set; }
    /// <summary>The same in the metres of her flight.</summary>
    internal OwnBoxes Boxes => _boxes ??= new(Solids!, land.Off);
    internal IReadOnlyList<OwnWayIn> Ways => _ways;
    /// <summary>Of the places it looked at so many were even, for the log.</summary>
    internal int WereEven { get; private set; }
    /// <summary>Even places on which the Shroud kills.</summary>
    internal int Deadly { get; private set; }
    /// <summary>And those of which nobody could tell whether it does: no place to put anybody down either.</summary>
    internal int Unknown { get; private set; }
    internal int LookedAt => Math.Min(_place + 1, places.Count);

    /// <summary>One step. Null: it goes on. True: there are <see cref="Ways"/>. False: there is no room.</summary>
    internal bool? Step()
    {
        if (places.Count == 0) return false;
        if (_around is null)
        {
            Vector3 min = new(float.MaxValue), max = new(float.MinValue);
            foreach (var place in places) (min, max) = (Vector3.Min(min, place.At), Vector3.Max(max, place.At));
            const float round = 40 + OwnNumbers.ComesIn;
            _around = land.Around(min - new Vector3(round, Deep, round), max + new Vector3(round, 50, round));
            return null;
        }
        if (Solids is null)
        {
            Solids = _around.Next();
            return null;
        }
        if (Ridden) return Gathers();
        if (_below.Count > 0 && ++_more > More) return Straight();
        for (_looks = 0; _looks < (Ridden ? OwnNumbers.RiddenLooks : OwnNumbers.RoomLooks);)
        {
            if (_place == places.Count) return _below.Count > 0 && Straight();
            var place = places[_place];
            if (_feet is null)
            {
                if (_even is null && (place.Straight && _near || (_even = Even(place.At)) is null))
                {
                    _place++;
                    continue;
                }
                var deadly = Kills(_even!.Value);
                // So much may be asked in a step for all of the mod: once more in the next one, where it comes first.
                if (deadly is null && !_askedAgain)
                {
                    _askedAgain = true;
                    return null;
                }
                if (deadly == false) (_feet, WereEven) = (_even, WereEven + 1);
                else (_place, Deadly, Unknown) = (_place + 1, Deadly + (deadly is null ? 0 : 1), Unknown + (deadly is null ? 1 : 0));
                (_even, _askedAgain) = (null, false);
                continue;
            }
            if (!straight && !place.Straight && _yaw < place.Yaws.Count && _ways.Count < WaysEnough)
            {
                var yaw = place.Yaws[_yaw++];
                if (ComesIn(_feet.Value, yaw)) _ways.Add(new(_feet.Value, yaw, OwnGround.LandBeat, size));
                continue;
            }
            // Whichever way she looks there: from above it is the same room.
            if (_ways.Count == 0 && (_below.Count == 0 || place.Straight) && ComesDown(_feet.Value))
            {
                _below.Clear();
                _near = place.Straight;
                _below.AddRange(place.Yaws.Take(WaysEnough).Select(yaw => new OwnWayIn(_feet.Value, yaw, OwnGround.Land, size, Sinks(_feet.Value, yaw))));
            }
            if (_ways.Count > 0) return true;
            if (_below.Count > 0 && (straight || More == 0)) return Straight();
            (_place, _yaw, _feet) = (_place + 1, 0, null);
        }
        return null;
    }

    /// <summary>With a rider: all the places near there, and which of them she takes shows as she sets out (<see cref="OwnFeet.TryLand"/>). The first that fits may be one she can't get to.</summary>
    private bool? Gathers()
    {
        for (_looks = 0; _looks < OwnNumbers.RiddenLooks;)
        {
            if (_place == places.Count || _found >= OwnNumbers.RiddenPlaces) return _ways.Count > 0;
            var place = places[_place];
            if (_even is null && (_even = Even(place.At)) is null)
            {
                _place++;
                continue;
            }
            var (feet, deadly) = (_even!.Value, Kills(_even.Value));
            if (deadly is null && !_askedAgain)
            {
                _askedAgain = true;
                return null;
            }
            (_even, _askedAgain, _place) = (null, false, _place + 1);
            if (deadly != false)
            {
                (Deadly, Unknown) = (Deadly + (deadly is null ? 0 : 1), Unknown + (deadly is null ? 1 : 0));
                continue;
            }
            WereEven++;
            var ways = _ways.Count;
            if (!straight && !place.Straight) _ways.AddRange(place.Yaws.Where(yaw => ComesIn(feet, yaw)).Select(yaw => new OwnWayIn(feet, yaw, OwnGround.LandBeat, size, 0, _poor)));
            if (ComesDown(feet)) _ways.AddRange(s_turns.Select(turn => place.Yaws[0] + turn).Where(yaw => !InHer(feet, yaw)).Take(2).Select(yaw => new OwnWayIn(feet, yaw, OwnGround.Land, size, 0, _poor)));
            if (_ways.Count > ways) _found++;
        }
        return null;
    }

    /// <summary>Straight down she can look this way, and as far beside it.</summary>
    private static readonly float[] s_turns = [0, 35, -35, 70, -70];

    /// <summary>As she stands there something would go through her neck, her trunk or the root of her tail.</summary>
    private bool InHer(Vector3 feet, float yaw)
    {
        var round = OwnNumbers.TrunkLong * 1.3f * size;
        Boxes.Near(feet.X - round, feet.X + round, feet.Z - round, feet.Z + round, _stand);
        foreach (var (min, max) in _stand)
            if (min.X < feet.X + round && max.X > feet.X - round && min.Z < feet.Z + round && max.Z > feet.Z - round && OwnBox.Of(min, max, feet, yaw).Strikes(size, true)) return true;
        return false;
    }

    /// <summary>What is left of the ground's shape there once she leans with it, against what she likes; null: nobody knows it all round.</summary>
    private float? Leans(Vector3 feet)
    {
        const float near = 4 * DragonNumbers.MadeAt, far = 9 * DragonNumbers.MadeAt;
        Span<float> close = stackalloc float[8];
        var (middle, slope) = (feet.Y, Vector2.Zero);
        for (var i = 0; i < 8; i++)
        {
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 45));
            if (Ground(feet + way * near * size) is not { } high) return null;
            // Nothing of it is worth a look any more.
            if (MathF.Abs(high - feet.Y) > 3 * near * size) return null;
            (close[i], middle, slope) = (high, middle + high, slope + new Vector2(way.X, way.Z) * high / (4 * near * size));
        }
        middle /= 9;
        var most = MathF.Tan(OwnNumbers.LeansMost * MathF.PI / 180);
        if (slope.Length() is var steep && steep > most) slope *= most / steep;
        var left = MathF.Abs(feet.Y - middle) / (OwnNumbers.RiddenFeet * size);
        for (var i = 0; i < 8; i++) left = MathF.Max(left, MathF.Abs(close[i] - On(i, near)) / (OwnNumbers.RiddenFeet * size));
        if (left > Rough) return null;
        for (var i = 0; i < 8; i++)
        {
            if (Ground(feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 45)) * far * size) is not { } high) return null;
            left = MathF.Max(left, high > On(i, far) ? (high - On(i, far)) / (OwnNumbers.RiddenOver * size) : (On(i, far) - high) / (OwnNumbers.RiddenUnder * size));
            if (left > Rough) return null;
        }
        return left;

        float On(int i, float off) => middle + Vector2.Dot(slope, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 45)) is var way ? new(way.X, way.Z) : default) * off * size;
    }

    private bool Straight()
    {
        _ways.AddRange(_below);
        return true;
    }

    /// <summary>From how high over the beginning of her clip she can come straight down there: above all that stands on the way to it.</summary>
    private float Sinks(Vector3 feet, float yaw)
    {
        if (Ridden) return 0;
        var top = 0f;
        foreach (var solid in Solids!)
        {
            var box = OwnBox.Of(solid, land.Off, feet, yaw);
            if (box.Away < OwnNumbers.WingsWide * size || box.Beside(OwnNumbers.WingsWide * size) && box.Z < 0 && box.Z + box.Deep > -OwnNumbers.ComesIn) top = MathF.Max(top, box.Top);
        }
        return Math.Clamp(top + OwnNumbers.SinksOver - s_low.Above * size, OwnNumbers.SinksLeast, OwnNumbers.SinksFrom);
    }

    /// <summary>The ground there, when it is even enough for her and nothing stands on it.</summary>
    private Vector3? Even(Vector3 at)
    {
        if ((Ground(at) ?? Uphill(at)) is not { } ground) return null;
        var feet = at with { Y = ground };
        const float round = 10 * DragonNumbers.MadeAt;
        Boxes.Near(feet.X - round * size, feet.X + round * size, feet.Z - round * size, feet.Z + round * size, _stand);
        foreach (var (min, max) in _stand)
        {
            if (min.X > feet.X + round * size || max.X < feet.X - round * size || min.Z > feet.Z + round * size || max.Z < feet.Z - round * size) continue;
            if (OwnBox.Of(min, max, feet, 0).Fills(size, s_low.Above * size, Squeezes, TakesAny, Ridden ? OwnNumbers.RiddenFree : null)) return null;
        }
        if (Ridden)
        {
            if (Leans(feet) is not { } left) return null;
            _poor = left;
            return land.Wet(feet) ? null : feet;
        }
        foreach (var (off, high) in OwnNumbers.Even)
            for (var i = 0; i < 8; i++)
                if (Ground(feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 45)) * off * size) is not { } there || Math.Abs(there - ground) > high * size * Rough) return null;
        return land.Wet(feet) ? null : feet;
    }

    /// <summary>Shroud that kills on the place, or so near to it that they walk into it as they get off.</summary>
    private bool? Kills(Vector3 feet)
    {
        for (var i = 0; i < 5; i++)
            if (land.Deadly(i == 0 ? feet : feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 90)) * OwnNumbers.KeepsOff) is not false and var deadly) return deadly;
        return false;
    }

    /// <summary>The way in along the ground, from behind her: as low as her clip goes, and before that a little steeper.</summary>
    private bool ComesIn(Vector3 feet, float yaw)
    {
        var before = Ridden ? OwnNumbers.RiddenComesIn : OwnNumbers.ComesIn;
        // Farther away than that nothing reaches into it, whichever way it lies.
        var reach = new Vector2(OwnNumbers.WingsBrush * size, s_from.Behind * size + before).Length() + 1;
        foreach (var (min, max) in Boxes.All)
        {
            var (x, z, most) = ((min.X + max.X) / 2 - feet.X, (min.Z + max.Z) / 2 - feet.Z, reach + (max.X - min.X + max.Z - min.Z) / 2);
            if (x * x + z * z > most * most) continue;
            var box = OwnBox.Of(min, max, feet, yaw);
            // Lowest over its far end, highest over its near one.
            var over = MathF.Min(box.Z + box.Deep, 0);
            if (box.Z - box.Deep >= 0 || over <= -s_from.Behind * size - before) continue;
            if ((box with { Z = 0, Foot = box.Foot - High(MathF.Max(box.Z - box.Deep, -s_from.Behind * size - before), size), Top = box.Top - High(over, size) + (Ridden ? 0 : 1.2f) }).Strikes(size, Squeezes)) return false;
        }
        var (level, side) = (HuntWay.Level(yaw), OwnNumbers.WingsWide * size);
        Vector3 Way(float x, float z) => feet + Vector3.Transform(new(x, High(z, size) + 1.5f, z), level);
        ReadOnlySpan<float> beside = [0, -side, side], back = [-1, -14 * DragonNumbers.MadeAt * size, -s_from.Behind * size, -s_from.Behind * size - before];
        foreach (var x in beside)
            for (var i = 1; i < back.Length; i++)
                if (!Clear(Way(x, back[i]), Way(x, back[i - 1]))) return false;
        // Low over the land in front of it there may be Shroud that kills, too: as far back as ever.
        foreach (var far in (ReadOnlySpan<float>)[back[1], back[2], back[2] - OwnNumbers.ComesIn])
            if (land.Deadly(Way(0, far)) == true) return false;
        return true;
    }

    /// <summary>Open sky over the place, as wide as her wings.</summary>
    private bool ComesDown(Vector3 feet)
    {
        var high = Vector3.UnitY * (OwnNumbers.SinksFrom + 16);
        for (var i = 0; i < 5; i++)
        {
            var foot = feet + Vector3.UnitY * 3 + (i == 0 ? default : Vector3.Transform(Vector3.UnitZ, HuntWay.Level(i * 90)) * OwnNumbers.WingsWide * size);
            if (!Clear(foot + high, foot)) return false;
        }
        return true;
    }

    private static readonly (float Above, float Behind) s_from = DragonTables.Of("land_beat")!.From!.Value, s_low = DragonTables.Of("land")!.From!.Value;
    /// <summary>The speed at which that clip begins.</summary>
    private static readonly float s_ends = DragonTables.Of("land_beat")!.Way[0].Speed;

    /// <summary>Seconds she needs to come down so far, and from that speed to the one her clip begins with. A place nearer than that she flies past, and has to come back to it.</summary>
    private static float Takes(float down, float speed, float least) => MathF.Max(least, MathF.Max(MathF.Sqrt(6 * down / OwnNumbers.RiddenPulls), (speed - s_ends) / OwnNumbers.RiddenPulls));

    /// <summary>How high her feet are over the place, so many metres before it.</summary>
    internal static float High(float ahead, float size = 1)
    {
        if (size != 1) return High(ahead / size) * size;
        if (ahead < -s_from.Behind) return s_from.Above + (-ahead - s_from.Behind) * OwnNumbers.ComesDown;
        var way = DragonTables.Of("land_beat")!.Way;
        var i = 1;
        while (i < way.Count - 1 && way[i].Ahead - s_from.Behind < ahead) i++;
        var (a, b) = (way[i - 1], way[i]);
        var share = b.Ahead > a.Ahead ? Math.Clamp((ahead + s_from.Behind - a.Ahead) / (b.Ahead - a.Ahead), 0, 1) : 1;
        return s_from.Above + float.Lerp(a.High, b.High, share);
    }

    /// <summary>From a little above: the next metres may be higher, but a bridge or a rock over them is no ground of ours.</summary>
    private float? Ground(Vector3 at)
    {
        _looks++;
        return (float?)land.Ground(at with { Y = at.Y + 6 });
    }

    private float? Uphill(Vector3 at)
    {
        var over = at with { Y = at.Y + OwnNumbers.UphillFrom };
        return FlownFrom is { } from && Clear(from, over) ? Ground(over) : null;
    }

    /// <summary>Where nobody can tell nothing is known to be in the way.</summary>
    private bool Clear(Vector3 from, Vector3 to)
    {
        _looks++;
        return land.Clear(from, to) != false;
    }

    // ------------------------------------------------------------------------------------------------------------ where to look

    /// <summary>Around whoever calls her: before them rather than behind, near rather than far, and with her left side to them, where one gets on.</summary>
    /// <param name="looks">Degrees, the way they look.</param>
    /// <param name="again">So many times there was no room among them: then between those of the time before.</param>
    internal static IReadOnlyList<OwnPlace> Around(Vector3 middle, float looks, int again = 0) =>
        [.. from ring in OwnNumbers.LandsOff
            let off = ring + (again % 2 == 0 ? 0 : OwnNumbers.PlacesApart / 2)
            // Close enough to each other that a clearing just big enough for her isn't missed between two of them.
            let parts = (int)MathF.Ceiling(MathF.Tau * off / OwnNumbers.PlacesApart)
            from part in Enumerable.Range(0, parts)
            // A little to the right of their way first, so that she doesn't stand in front of all they see; from there to both sides.
            let turned = 30 + (again % 2 == 0 ? 0 : 180f / parts) + (part % 2 == 0 ? 1 : -1) * ((part + 1) / 2) * 360f / parts
            let way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(looks + turned))
            select new OwnPlace(middle + way * off, AllRound(looks + turned - 90))];

    /// <summary>All ways to look, the nearest to this one first.</summary>
    private static float[] AllRound(float yaw) => [.. new float[] { 0, 45, -45, 90, -90, 135, -135, 180 }.Select(more => yaw + more)];

    /// <summary>Ahead of one that flies with her rider: as far as it takes her to come down, and a little to each side. One that stands in the air comes down right below. The ground is looked for from
    /// her own height.</summary>
    /// <param name="again">So many looks went before this one: then farther to the sides.</param>
    internal static IReadOnlyList<OwnPlace> Before(Vector3 at, Vector3 velocity, float heading, float overGround, int again = 0)
    {
        var speed = (velocity with { Y = 0 }).Length();
        var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(heading));
        if (speed < OwnNumbers.Stands)
            return [.. new[] { new Vector3(0, 0, 4), new(0, 0, 12), new(-10, 0, 6), new(10, 0, 6), new(0, 0, 22), new(-14, 0, -6), new(14, 0, -6) }
                .Select(off => new OwnPlace(at + Vector3.Transform(off, HuntWay.Level(heading)), [heading]))];
        var far = s_from.Behind + Takes(MathF.Max(overGround - s_from.Above, 0), speed, 3) * (speed + s_ends) / 2;
        // Straight down she needs less of a way there. What she flies on while she looks goes off it.
        var near = s_low.Behind + 3 + MathF.Max(2.5f, MathF.Max(MathF.Sqrt(6 * MathF.Max(overGround - s_low.Above, 0) / OwnNumbers.RiddenPulls), (speed - OwnNumbers.StraightAt) / OwnNumbers.RiddenPulls)) *
            (speed + OwnNumbers.StraightAt) / 2 + speed * 0.5f;
        List<OwnPlace> all = [], beside = [];
        foreach (var more in (ReadOnlySpan<float>)(again % 3 == 0 ? [0, 18, 36, 60, -14] : [0, 24, 48, 80]))
            foreach (var turned in (ReadOnlySpan<float>)((again % 3) switch { 0 => [0, 12, -12, 25, -25], 1 => [0, 40, -40, 58, -58], _ => [0, 75, -75, 95, -95] }))
            {
                var yaw = heading + turned;
                all.Add(new(at + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw)) * (far + more), [yaw, yaw + 25, yaw - 25]));
                if (more != 0) continue;
                beside.Add(new(at + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw)) * near, [yaw, yaw + 25, yaw - 25], true));
                if (beside.Count == 5 && near < far - 10) all.AddRange(beside);
            }
        return all;
    }

    /// <summary>Right where she comes down when her rider flies her there: as near as her landing can begin, which is a flat one.</summary>
    internal static IReadOnlyList<OwnPlace> Under(Vector3 at, Vector3 velocity, float heading, float size)
    {
        var speed = velocity.Length();
        List<OwnPlace> all = [];
        // So slow she is there already, and any side is as good as ahead.
        if (speed < OwnNumbers.Stands)
        {
            for (var off = 4f; off < 36; off += OwnNumbers.RiddenApart - 1)
            {
                var parts = (int)MathF.Ceiling(MathF.Tau * off / OwnNumbers.RiddenApart);
                for (var part = 0; part < parts; part++)
                {
                    var turned = (part % 2 == 0 ? 1 : -1) * ((part + 1) / 2) * 360f / parts;
                    all.Add(new(at + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(heading + turned)) * off, [heading + turned / 2]));
                }
            }
            return all;
        }
        // The shortest way that OwnFeet flies, and what goes by until the look is over.
        var near = s_from.Behind * size + Takes(0, speed, 2.6f) * (speed + s_ends) / 2 + 0.3f * speed;
        // Straight down she can be caught nearer than that: among trees such a place is the first there is.
        var nearest = s_low.Behind * size + 3 + MathF.Max(2.5f, (speed - OwnNumbers.StraightAt) / OwnNumbers.RiddenPulls) * (speed + OwnNumbers.StraightAt) / 2 + 0.25f * speed;
        for (var on = nearest; on < nearest + 60; on += OwnNumbers.RiddenApart)
            for (var row = 0; row < 9; row++)
            {
                var aside = (row % 2 == 0 ? 1 : -1) * ((row + 1) / 2) * OwnNumbers.RiddenApart;
                if (MathF.Abs(aside) > on * 0.6f) continue;
                var turned = MathF.Atan2(aside, on) * 180 / MathF.PI;
                all.Add(new(at + Vector3.Transform(new Vector3(aside, 0, on), HuntWay.Level(heading)), [heading + turned], on < near));
            }
        return all;
    }
}
