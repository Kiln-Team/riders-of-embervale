// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="BurntSeen"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface IBurntScreen
{
    WorldPosition? Here();
    /// <summary>A mark is painted straight down on the ground, so many metres wide, deep and long, and stays until it is ended.</summary>
    /// <param name="cracks">Cracks that glow; else burnt earth.</param>
    VfxHandle Burnt(bool cracks, WorldPosition at, Quaternion turn, Vector3 metres);
    void Lies(VfxHandle mark, WorldPosition at, Quaternion turn, Vector3 metres);
    /// <summary>The game still draws it. It drops effects when there are too many.</summary>
    bool Lives(VfxHandle mark);
    /// <summary>It fades (blocks/dragon-burnt.json says how long), and the grass comes back.</summary>
    void End(VfxHandle look, bool atOnce);
    /// <summary>What lies on a burnt place, of our own: burnt earth, ash, bare soil, embers, and singed grass round it (<see cref="DragonKinds.BurntEdge"/>). It stays until it is ended.</summary>
    /// <param name="turn">As the ground lies there, and the way the mark is long.</param>
    /// <param name="numbers">number0 to number7, as shaders/burnt.hlsl reads them.</param>
    VfxHandle LiesOnIt(WorldPosition at, Quaternion turn, float wide, ReadOnlySpan<float> numbers);
    void Tell(VfxHandle look, ReadOnlySpan<float> numbers);
    /// <summary>All there is of it can be seen through: 1 not at all, 0 it isn't seen any more.</summary>
    void Fades(VfxHandle look, float left);
    /// <summary>Flames stand on this place now (<see cref="GroundLights"/>).</summary>
    bool Burns(in BurntMark place);
    /// <summary>How much of the effects this player wants to see.</summary>
    EffectsAmount Amount { get; }
}

/// <summary>The ground that dragons have burnt, on one player's screen: of all the server tells of, the marks that are near enough.</summary>
/// <remarks>
/// The game's picture of a burn mark is a star with rays, and grass doesn't burn like that. So where one can see it a place is not one of them but a few, turned and small enough that their rays end within it: <see cref="Close"/> where the
/// viewer stands, <see cref="Few"/> as far as rays can be told from her back. They make the ground dark and take the grass away. What one looks at from near by lies over them and is our own. Farther away one mark is enough.
/// Each of them is one of the game's effects, which it moves, sorts and asks for at every point of the ground, however little of the picture it covers: their number is what costs (out/dragon/FIRE.md).
/// </remarks>
internal sealed class BurntSeen(IBurntScreen screen)
{
    /// <summary>Metres from which one is painted, and to which it stays then; and so many at once, the nearest.</summary>
    internal const double Far = 220, StaysTo = 240;
    internal const int Most = 80;
    /// <summary>So many more where her lines of fire lie, after a hunt, one mark each: a fight of twelve minutes leaves up to 108 places, and without these one that is only 27 metres away was bare. With them it is still under <see cref="Top"/>.</summary>
    internal const int Lines = 28;
    /// <summary>Seconds in which the black eats its way out, and between two looks at which are near.</summary>
    internal const double Grows = 0.8, LooksEvery = 0.5;
    /// <summary>It begins as this share of its size.</summary>
    internal const float Begins = 0.35f;
    /// <summary>The game's picture of a burn mark is black as far as a third of its width from the middle; its rays go on to nearly a half.</summary>
    internal const float Picture = 2.9f;
    /// <summary>So many of the game's marks make a place on which the viewer nearly stands, within so many metres; it keeps them to so many; and so many places have them, the nearest.</summary>
    internal const int Close = 6, Closes = 4;
    internal const double CloseFar = 35, CloseLeaves = 45;
    /// <summary>The same for places one looks down at from her back.</summary>
    internal const int Few = 3, Fews = 24;
    internal const double FewFar = 130, FewLeaves = 145;
    /// <summary>What takes the place of other marks has begun for so many seconds when those are cut: nothing fades over it.</summary>
    internal const double Cuts = 0.3;
    /// <summary>Never more of them than so many, those with them that are cut soon: whoever flies fast over much burnt ground changes many places at once, and then some wait until others have gone.</summary>
    internal const int Top = 180;
    /// <summary>Metres from which a place gets what lies on it, and to which it keeps it; and so many places have it, the nearest. For who wants fewer effects half as many.</summary>
    internal const double EdgeFar = 75, EdgeLeaves = 90;
    internal const int Edges = 8;
    /// <summary>Who has it keeps it until another place is nearer by so many metres.</summary>
    internal const double Nearer = 8;
    /// <summary>Seconds in which it comes; in which it goes when the viewer goes; when the mark has grown and another lies there; and when the ground heals, as the game's own mark fades.</summary>
    internal const double EdgeComes = 0.6, EdgeGoes = 1, EdgeGrows = 3, Heals = 15;
    /// <summary>A mark that has burnt in the last few seconds still glows.</summary>
    internal const double Fresh = 4;

    private sealed class Edge(VfxHandle look, double since, bool fresh)
    {
        internal readonly VfxHandle Look = look;
        internal readonly double Since = since;
        /// <summary>Its pieces come one after the other by themselves.</summary>
        internal readonly bool Fresh = fresh;
        internal bool Glows = fresh;
        internal BurntMark Of;
        internal int Taken;
        internal bool Burns;
        internal double GoesSince = double.PositiveInfinity, GoesFor;
        internal float Told = 1;
        internal float Left(double now) => (float)(Fresh ? 1 : Math.Clamp((now - Since) / EdgeComes, 0, 1)) * (double.IsPositiveInfinity(GoesSince) ? 1 : (float)Math.Clamp(1 - (now - GoesSince) / GoesFor, 0, 1));
    }

    private sealed class Seen
    {
        internal BurntMark Mark, From;
        internal double Since = double.NegativeInfinity, GrownAt = double.NegativeInfinity, GlowsUntil;
        /// <summary>One, or a whole set of them.</summary>
        internal VfxHandle[] Black = [];
        internal VfxHandle Cracks;
        internal Edge? Edge;
        internal bool Near, Edged;
        /// <summary>So many marks it is to have, and how the ground lay under those it has.</summary>
        internal int Many = 1;
        internal BurntLies Laid;
        /// <summary>The game had no effect left for it: when it is tried again.</summary>
        internal double TriesAt = double.NegativeInfinity;
        internal bool Moves(double now) => now - Since < Grows + 0.1;
    }

    private readonly List<Edge> _leave = [];
    /// <summary>What is cut soon.</summary>
    private readonly Queue<(double At, VfxHandle Look)> _cuts = new();

    /// <summary>Null: the world is left.</summary>
    private readonly ConcurrentQueue<DragonBurntWord?> _heard = new();
    private readonly Dictionary<int, Seen> _marks = [];
    private double _looks = double.NegativeInfinity;
    /// <summary>So many marks lie there now, those that are cut soon too.</summary>
    private int _lie;

    /// <summary>Any thread.</summary>
    internal void Hear(DragonBurntWord word) => _heard.Enqueue(word);

    /// <summary>The world is left, and the next one has none of these places. What waits is dropped with it, and what is heard after it is the next world's: in the menu no step comes. Any thread.</summary>
    internal void WorldLeft()
    {
        _heard.Clear();
        _heard.Enqueue(null);
    }

    internal bool Any => !_heard.IsEmpty || _marks.Count > 0 || _leave.Count > 0 || _cuts.Count > 0;
    internal int Painted => _marks.Values.Count(m => m.Black.Length > 0 || !m.Cracks.IsNone);

    /// <summary>The game's main thread.</summary>
    internal void Step(double now)
    {
        while (_cuts.TryPeek(out var cut) && cut.At <= now) screen.End(_cuts.Dequeue().Look, true);
        while (_heard.TryDequeue(out var word))
        {
            if (word is null)
            {
                Clear();
                continue;
            }
            if (word.Anew) foreach (var number in _marks.Keys.ToArray()) Gone(number, now);
            foreach (var number in word.Gone) Gone(number, now);
            foreach (var mark in word.Marks)
                if (mark.Sound) Lies(mark, now, !word.Anew);
            _looks = double.NegativeInfinity;
        }
        for (var i = _leave.Count - 1; i >= 0; i--)
        {
            if (now - _leave[i].GoesSince >= _leave[i].GoesFor)
            {
                screen.End(_leave[i].Look, true);
                _leave.RemoveAt(i);
            }
            else Fades(_leave[i], now);
        }
        if (_marks.Count == 0) return;
        if (now - _looks >= LooksEvery)
        {
            _looks = now;
            Look(now);
        }
        _lie = _cuts.Count + _marks.Values.Sum(m => m.Black.Length);
        foreach (var seen in _marks.Values) Paints(seen, now);
    }

    /// <summary>The mod goes.</summary>
    internal void End()
    {
        _heard.Clear();
        Clear();
    }

    private void Clear()
    {
        foreach (var seen in _marks.Values)
        {
            foreach (var black in seen.Black) screen.End(black, true);
            if (!seen.Cracks.IsNone) screen.End(seen.Cracks, true);
            if (seen.Edge is { } edge) screen.End(edge.Look, true);
        }
        foreach (var edge in _leave) screen.End(edge.Look, true);
        foreach (var (_, look) in _cuts) screen.End(look, true);
        _marks.Clear();
        _leave.Clear();
        _cuts.Clear();
    }

    private void Lies(BurntMark mark, double now, bool grows)
    {
        var known = _marks.TryGetValue(mark.Number, out var seen);
        seen ??= _marks[mark.Number] = new();
        var same = known && Same(seen.Mark, mark);
        seen.GlowsUntil = mark.Glows < 0 ? double.PositiveInfinity : now + mark.Glows;
        if (same)
        {
            // Only how the ground lies there, or how long it glows.
            seen.Mark = mark;
            return;
        }
        // From where it is now to where it goes; a new one out of its own middle.
        seen.From = known ? Now(seen, now) : mark with { Long = mark.Long * Begins, Wide = mark.Wide * Begins };
        (seen.Mark, seen.Since) = (mark, grows ? now : double.NegativeInfinity);
        seen.GrownAt = seen.Since;
    }

    private static bool Same(in BurntMark one, in BurntMark other) => one with { Glows = 0, Lies = default } == other with { Glows = 0, Lies = default };

    private void Gone(int number, double now)
    {
        if (!_marks.Remove(number, out var seen)) return;
        Ends(ref seen.Black);
        Ends(ref seen.Cracks);
        Leaves(seen, now, Heals);
    }

    private void Leaves(Seen seen, double now, double seconds)
    {
        if (seen.Edge is not { } edge) return;
        (edge.GoesSince, edge.GoesFor, seen.Edge) = (now, seconds, null);
        _leave.Add(edge);
    }

    private void Fades(Edge edge, double now)
    {
        var left = edge.Left(now);
        if (left == edge.Told || left is > 0 and < 1 && Math.Abs(left - edge.Told) < 0.02f) return;
        edge.Told = left;
        screen.Fades(edge.Look, left);
    }

    /// <summary>The place heals: they fade.</summary>
    private void Ends(ref VfxHandle[] looks)
    {
        foreach (var look in looks) screen.End(look, false);
        looks = [];
    }

    private void Ends(ref VfxHandle look)
    {
        if (!look.IsNone) screen.End(look, false);
        look = VfxHandle.None;
    }

    private void Cut(ref VfxHandle[] looks, double now)
    {
        foreach (var look in looks) _cuts.Enqueue((now + Cuts, look));
        looks = [];
    }

    private void Look(double now)
    {
        var here = screen.Here();
        var (left, closes, fews, edges) = (_marks.Values.Any(static m => m.Mark.Line) ? Most + Lines : Most, Closes, Fews, screen.Amount == EffectsAmount.Full ? Edges : Edges / 2);
        foreach (var (seen, metres) in _marks.Values.Select(m => (m, here is { } at ? at.DistanceTo(m.Mark.At) - m.Mark.Long : 0)).OrderBy(m => m.Item2 - Keeps(m.m)).ToArray())
        {
            seen.Near = metres < (seen.Near ? StaysTo : Far) && left-- > 0;
            var burnt = seen.Near && seen.Mark is { Black: true, Star: false };
            seen.Many = !burnt ? 1
                : metres < (seen.Many == Close ? CloseLeaves : CloseFar) && !seen.Mark.Line && !Dug(seen.Mark) && closes-- > 0 ? Close
                : metres < (seen.Many > 1 ? FewLeaves : FewFar) && fews-- > 0 ? Few : 1;
            seen.Edged = burnt && !seen.Mark.Lies.Hole && metres < (seen.Edged ? EdgeLeaves : EdgeFar) && edges-- > 0;
            // One of them that the game has dropped: all anew.
            if (seen.Black.Length > 0 && !seen.Black.All(screen.Lives)) Cut(ref seen.Black, now);
            if (!seen.Cracks.IsNone && !screen.Lives(seen.Cracks)) seen.Cracks = VfxHandle.None;
            if (seen.Edge is { } edge && !screen.Lives(edge.Look)) seen.Edge = null;
        }

        // Who has more than others keeps it until another place is nearer by so much.
        static double Keeps(Seen seen) => (seen.Near ? Nearer : 0) + (seen.Many > 1 ? Nearer : 0) + (seen.Many == Close ? Nearer : 0) + (seen.Edged ? Nearer : 0);

        foreach (var seen in _marks.Values)
        {
            if (seen.Edge is not { } edge || (Taken(edge.Of), screen.Burns(edge.Of)) is var (taken, burns) && taken == edge.Taken && burns == edge.Burns) continue;
            // What burns again glows again.
            (edge.Taken, edge.Burns, edge.Glows) = (taken, burns, edge.Glows || burns);
            screen.Tell(edge.Look, Numbers(edge.Of, taken, edge.Glows, burns));
        }
    }

    private void Paints(Seen seen, double now)
    {
        var lies = Now(seen, now);
        Blackens(seen, seen.Near && lies.Black, seen.Moves(now), lies, now);
        CracksOpen(seen, seen.Near && now < seen.GlowsUntil, seen.Moves(now), lies, now);
        if (!seen.Edged) Leaves(seen, now, EdgeGoes);
        // As long as a mark grows nobody knows how the ground lies there: what lay on it before stays until then.
        else if (now >= seen.TriesAt && seen.Mark.Lies.Known && (seen.Edge is not { } old || old.Of != seen.Mark with { Glows = 0 }))
        {
            var (taken, burns) = (Taken(seen.Mark), screen.Burns(seen.Mark));
            var fresh = burns || now - seen.GrownAt < Fresh;
            var look = screen.LiesOnIt(seen.Mark.At with { Y = seen.Mark.At.Y + seen.Mark.Lies.Middle }, Lies(seen.Mark, out _), seen.Mark.Wide, Numbers(seen.Mark, taken, fresh, burns));
            if (look.IsNone)
            {
                seen.TriesAt = now + LooksEvery;
                return;
            }
            // Where the ground has been dug the last one hangs in the air: it goes at once.
            Leaves(seen, now, seen.Edge is { } last && Same(last.Of, seen.Mark) ? EdgeGoes : EdgeGrows);
            seen.Edge = new(look, now, fresh) { Of = seen.Mark with { Glows = 0 }, Taken = taken, Burns = burns };
        }
        if (seen.Edge is { } edge) Fades(edge, now);
    }

    private void Blackens(Seen seen, bool wanted, bool moves, in BurntMark lies, double now)
    {
        if (!wanted)
        {
            // It is as far off as it is seen at all.
            Cut(ref seen.Black, now);
            return;
        }
        var many = seen.Many;
        if (seen.Black.Length != many)
        {
            if (now < seen.TriesAt || !Room(seen.Black.Length, many)) return;
            // The others go from under them.
            var made = new VfxHandle[many];
            for (var i = 0; i < many; i++)
            {
                var one = Piece(lies, many, i);
                if (!(made[i] = screen.Burnt(false, one.At, Turn(one), Metres(one))).IsNone) continue;
                // None is left. Each try takes the last ones from whoever else wants one: not again in the next picture.
                foreach (var look in made.Take(i)) screen.End(look, true);
                seen.TriesAt = now + LooksEvery;
                return;
            }
            Cut(ref seen.Black, now);
            (seen.Black, seen.Laid) = (made, lies.Lies);
            _lie += many;
        }
        else if (moves || seen.Laid != lies.Lies)
        {
            seen.Laid = lies.Lies;
            for (var i = 0; i < many; i++)
                if (Piece(lies, many, i) is var one) screen.Lies(seen.Black[i], one.At, Turn(one), Metres(one));
        }
    }

    /// <summary>A place that is to have fewer goes first, or none could wait for the room it makes; what it needs for that is kept free.</summary>
    private bool Room(int has, int many) => many < has ? _lie + many <= Top || _cuts.Count == 0 : _lie + many <= Top - Few;

    /// <summary>One of the few that make a place black: they lie round its middle, over each other there, no two places the same. Their rays go 1.4 times as far as they are black.</summary>
    internal static BurntMark Piece(in BurntMark place, int many, int i)
    {
        if (many == 1) return place;
        if (many == Few && place.Long > place.Wide * Row) return InARow(place, i);
        // How far each is black and how far its rays may go, of the place (out/dragon/ground/tools/few.py). In a trench as good as all of it is black.
        var (least, more, rays) = many == Close ? (0.44f, 0.04f, 1.06f) : place.Line ? (0.76f, 0.04f, 1.20f) : (0.64f, 0.04f, 1.10f);
        var number = place.Number;
        float Any(int k) => (float)((number * 0.6180339887 + k * 0.7548776662) % 1);
        var black = least + more * Any(3 * i + 2);
        var (sin, cos) = MathF.SinCos(MathF.Tau * (i + 0.2f * Any(3 * i + 1) + Any(77)) / many);
        var off = rays - 1.4f * black;
        var (aside, along) = (off * place.Wide * sin, off * place.Long * cos);
        var (east, north) = MathF.SinCos(place.Yaw);
        var longer = place.Long / place.Wide;
        return place with
        {
            At = new(place.At.X + aside * north + along * east, place.At.Y, place.At.Z + along * north - aside * east),
            // A round one may lie any way. A long one only turned by half and hardly aslant, or its ends would look out.
            Yaw = place.Yaw + (longer < 1.15f ? 2.4f * i : MathF.PI * (i % 2)) + (Any(3 * i + 3) - 0.5f) * 0.6f / (longer * longer * longer),
            Long = black * place.Long,
            Wide = black * place.Wide,
        };
    }

    /// <summary>A place this much longer than wide has its few one behind the other: they reach into its ends, where the next place of a trail begins, and none is drawn out much.</summary>
    private const float Row = 1.6f;

    private static BurntMark InARow(in BurntMark place, int i)
    {
        var number = place.Number;
        float Any(int k) => (float)((number * 0.6180339887 + k * 0.7548776662) % 1) - 0.5f;
        // Now wider and now narrower, more to one side or to the other, or a trail would look like a road from the air.
        // Along a trench it is as wide as that all the way.
        var (moved, wide, varies) = place.Line ? (0.10f, 0.86f, 0.10f) : (0.28f, 0.69f, 0.24f);
        var (aside, along) = (moved * Any(3 * i + 1) * place.Wide, (0.55f * (i - 1) + 0.06f * Any(3 * i + 2)) * place.Long);
        var (east, north) = MathF.SinCos(place.Yaw);
        return place with
        {
            At = new(place.At.X + aside * north + along * east, place.At.Y, place.At.Z + along * north - aside * east),
            Yaw = place.Yaw + MathF.PI * (i % 2) + 0.3f * Any(3 * i + 3),
            Long = (0.43f + 0.04f * Any(7 * i + 5)) * place.Long,
            Wide = (wide + varies * Any(5 * i + 4)) * place.Wide,
        };
    }

    /// <summary>The ground in it isn't as it was: a trench goes through it, or a hole. There is no grass to take away.</summary>
    internal static bool Dug(in BurntMark mark)
    {
        if (!mark.Lies.Known) return false;
        if (mark.Lies.Hole) return true;
        Lies(mark, out var rises);
        for (var ring = 0; ring < 2; ring++)
            for (var i = 0; i < BurntLies.Spots; i++)
                if (Math.Abs(Over(mark, rises, ring, i)) > Uneven) return true;
        return false;
    }
    /// <summary>Metres by which ground that nobody has dug is higher or lower than its plane within one mark.</summary>
    private const float Uneven = 0.9f;

    /// <summary>Metres that the ground is higher at such a spot than the plane.</summary>
    private static float Over(in BurntMark mark, (float Aside, float Along) rises, int ring, int i)
    {
        var (aside, along) = BurntLies.At(i);
        return mark.Lies.Spot(ring, i) - mark.Lies.Middle - BurntLies.Rings[ring] * (rises.Aside * aside * mark.Wide + rises.Along * along * mark.Long);
    }

    /// <summary>At which of the seven spots round its end another place is burnt too, a bit for each: no singed grass lies there.</summary>
    private int Taken(in BurntMark mark)
    {
        var taken = 0;
        var (sin, cos) = Math.SinCos(mark.Yaw);
        foreach (var seen in _marks.Values)
        {
            var other = seen.Mark;
            if (other.Number == mark.Number || !other.Black || Math.Abs(other.At.Y - mark.At.Y) > 3 + 0.8 * (other.Long + mark.Long)) continue;
            var (east, north) = (mark.At.X - other.At.X, mark.At.Z - other.At.Z);
            if (Math.Abs(east) > mark.Long + other.Long || Math.Abs(north) > mark.Long + other.Long) continue;
            var (s, c) = Math.SinCos(other.Yaw);
            for (var i = 0; i < BurntLies.Spots; i++)
            {
                var (aside, along) = BurntLies.At(i);
                var (x, z) = (east + aside * mark.Wide * cos + along * mark.Long * sin, north + along * mark.Long * cos - aside * mark.Wide * sin);
                var (u, v) = ((x * c - z * s) / other.Wide, (x * s + z * c) / other.Long);
                if (u * u + v * v < 1) taken |= 1 << i;
            }
        }
        return taken;
    }

    /// <summary>The ground breaks off there: a hole beside it, a wall down. It says nothing of how the rest lies.</summary>
    private static bool Falls(in BurntMark mark, int ring, int i)
    {
        var (aside, along) = BurntLies.At(i);
        var metres = BurntLies.Rings[ring] * Math.Sqrt(aside * aside * mark.Wide * mark.Wide + along * along * mark.Long * mark.Long);
        return mark.Lies.Spot(ring, i) - mark.Lies.Middle < -BurntLies.Steepest(metres);
    }

    /// <summary>The plane nearest to the spots, through the middle, turned the way the mark is long.</summary>
    internal static Quaternion Lies(in BurntMark mark, out (float Aside, float Along) rises)
    {
        var (aside, along, all) = (0f, 0f, 0f);
        for (var ring = 0; ring < BurntLies.Rings.Length; ring++)
        {
            var out_ = BurntLies.Rings[ring];
            all += BurntLies.Spots / 2f * out_ * out_;
            for (var i = 0; i < BurntLies.Spots; i++)
            {
                if (Falls(mark, ring, i)) continue;
                var (x, z) = BurntLies.At(i);
                var up = mark.Lies.Spot(ring, i) - mark.Lies.Middle;
                (aside, along) = (aside + up * x * out_, along + up * z * out_);
            }
        }
        rises = (aside / (all * mark.Wide), along / (all * mark.Long));
        return Turn(mark) * DragonBreaths.Up(Vector3.Normalize(new(-rises.Aside, 1, -rises.Along)));
    }

    /// <summary>
    /// As shaders/burnt.hlsl reads them. number0: how much longer than wide, 10 more if it still glows, 20 more as long as flames stand on it. number1 to number7, one for each of the seven bearings: how much higher the ground is than that plane on the three rings,
    /// each as 0 to 255 in steps of 1/32 m with 128 for the plane itself, the first ring in the lowest byte; one less than its negative where another place is burnt.
    /// </summary>
    internal static float[] Numbers(in BurntMark mark, int taken, bool fresh, bool burns)
    {
        Lies(mark, out var rises);
        var numbers = new float[1 + BurntLies.Spots];
        numbers[0] = Math.Clamp(mark.Long / mark.Wide, 1, 4) + (fresh ? 10 : 0) + (burns ? 20 : 0);
        for (var i = 0; i < BurntLies.Spots; i++)
        {
            var told = 0;
            for (var ring = 0; ring < BurntLies.Rings.Length; ring++) told |= Math.Clamp((int)MathF.Round(Over(mark, rises, ring, i) * 32) + 128, 0, 255) << (8 * ring);
            // No singed grass hangs over a hole either.
            numbers[1 + i] = (taken >> i & 1) != 0 || Falls(mark, 1, i) || Falls(mark, 2, i) ? -told - 1 : told;
        }
        return numbers;
    }

    private void CracksOpen(Seen seen, bool wanted, bool moves, in BurntMark lies, double now)
    {
        if (!wanted) Ends(ref seen.Cracks);
        else if (!seen.Cracks.IsNone)
        {
            if (moves) screen.Lies(seen.Cracks, lies.At, Turn(lies), Metres(lies));
        }
        else if (now >= seen.TriesAt && (seen.Cracks = screen.Burnt(true, lies.At, Turn(lies), Metres(lies))).IsNone) seen.TriesAt = now + LooksEvery;
    }

    private static Quaternion Turn(in BurntMark lies) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, lies.Yaw);

    /// <summary>As deep as the ground goes up and down in it and <see cref="Spare"/> more; where nobody knows how it lies, deep enough for a slope and for a trench under it. The game asks for each mark at every point round about, also far over it and under it.</summary>
    internal static Vector3 Metres(in BurntMark lies)
    {
        var deep = 6 + 1.4f * Math.Max(lies.Long, lies.Wide);
        if (lies is { Star: false, Lies.Known: true })
        {
            // The middle of it stays where the place is, for that is how the game is told.
            var most = Math.Abs(lies.Lies.Middle);
            for (var ring = 0; ring < BurntLies.Rings.Length; ring++)
                for (var i = 0; i < BurntLies.Spots; i++) most = Math.Max(most, Math.Abs(lies.Lies.Spot(ring, i)));
            deep = Math.Min(deep, 2 * most + Spare);
        }
        return new(lies.Wide * Picture, deep, lies.Long * Picture);
    }
    private const float Spare = 2;

    /// <summary>How it lies now, on its way from what it was to what it becomes.</summary>
    private static BurntMark Now(Seen seen, double now)
    {
        var (from, to) = (seen.From, seen.Mark);
        var way = (float)Math.Clamp((now - seen.Since) / Grows, 0, 1);
        if (way >= 1) return to;
        way = 1 - (1 - way) * (1 - way);
        // The picture looks the same enough turned by half: the shorter way round.
        var turn = MathF.IEEERemainder(to.Yaw - from.Yaw, MathF.PI);
        return to with
        {
            At = new(from.At.X + (to.At.X - from.At.X) * way, from.At.Y + (to.At.Y - from.At.Y) * way, from.At.Z + (to.At.Z - from.At.Z) * way),
            Yaw = to.Yaw - turn * (1 - way),
            Long = float.Lerp(from.Long, to.Long, way),
            Wide = float.Lerp(from.Wide, to.Wide, way),
        };
    }
}
