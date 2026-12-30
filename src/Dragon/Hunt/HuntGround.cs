// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What one of her blows leaves on the ground (out/dragon/fight2/GROUND.md says what each takes).</summary>
internal enum HuntScar : byte { Dive, Pounce, Slam, Fall, Spit, Kick, Trench, Swipe, Lash, Burnt, Fan, Edge, Claw, Cloud, Sweep, Tear, Bowl, Place, Plough }

/// <summary>What there is to see of it, once the ground has really changed: for whoever makes its looks.</summary>
internal enum HuntGroundWord : byte { CraterOpens, TrenchOpens, FurrowOpens, GroundBurnt, EdgeBreaks }

/// <param name="At">Metres from the bait, on the ground as it was.</param>
/// <param name="Size">The width of a crater, a furrow or a piece of trench; the radius of burnt ground.</param>
internal readonly record struct HuntGroundMoment(HuntGroundWord What, Vector3 At, Vector3 Way, float Size);

/// <summary>One bite out of the world, one patch of burnt paint, or one heap of thrown earth on it (<paramref name="Heap"/>): a ball, in metres from the bait.</summary>
/// <param name="Bowl">No ball but a wide, soft bowl: so deep under the land as it was at its lowest, and up to that land at its edge, which is <paramref name="Radius"/> from <paramref name="At"/>.</param>
/// <param name="Low">And where its lowest is, from the middle of that edge. For a level place: how much it rises on each metre.</param>
/// <param name="Level">No ball either but the place beside her head (<see cref="HuntGround.HeadFalls"/>): level so far round <paramref name="At"/>, and rising from there on, up to <paramref name="Radius"/>.</param>
internal readonly record struct HuntDig(Vector3 At, float Radius, bool Paint, bool Heap = false, float Bowl = 0, Vector3 Low = default, float Level = 0)
{
    /// <summary>No ball: everything over a ground that can be reckoned goes (<see cref="Floor"/>).</summary>
    internal bool Cuts => Bowl > 0 || Level > 0;
    /// <summary>That ground; null: that is beside it.</summary>
    /// <param name="was">How high the land was there.</param>
    internal float? Floor(float was, Vector3 at) => Level > 0 ? HuntGround.PlaceFloor(at, At, Radius, Level, Low) : HuntGround.BowlFloor(was, at, At, Radius, Bowl, Low);
    /// <summary>A heap's ball has so many times its height as its radius: low and wide, and walked over (44 degrees at the very foot, flatter everywhere else).</summary>
    internal const float HeapBall = 3.5f;
    /// <summary>The height of the ground a heap lies on.</summary>
    internal float Lies => At.Y + Radius - Radius / HeapBall;
}

/// <summary>What the ground of the hunt asks the running game (<see cref="LiveHuntGround"/>). All places are metres from the bait.</summary>
internal interface IHuntGroundWorld
{
    /// <summary>The height of the ground there as it is now; null: nobody can tell.</summary>
    float? Ground(Vector3 at);
    /// <summary>Whose is what a ball of that radius there would take.</summary>
    OwnLand Whose(Vector3 at, float radius, HuntDig? place = null);
    /// <summary>An altar, a shrine, a portal, a chest, a station, a bed or a villager is nearer to it than that. Where nobody can tell: no.</summary>
    bool Precious(Vector3 at, float within) => false;
    /// <summary>Why <see cref="Whose"/> spared the last place it did, for the log.</summary>
    string LastSpared => "";
    /// <summary>Water stands at that place. Null: nobody can tell now.</summary>
    bool? Water(Vector3 at);
    /// <summary>Whoever stands there dies of the Shroud. Null: nobody can tell now.</summary>
    bool? Deadly(Vector3 feet);
    /// <summary>The cells her storm lays flat (<see cref="HuntFlat"/>). Null: nobody can.</summary>
    IHuntCells? Voxels => null;
    /// <summary>Creatures and things that lie about, so far round that place.</summary>
    void Others(Vector3 middle, float radius, List<HuntBody> into) { }
    /// <summary>Puts somebody there.</summary>
    void Lifts(EntityId who, Vector3 to) { }
    /// <summary>A blast will come there soon: whoever has to look at what stands there may begin.</summary>
    void Expects(Vector3 at) { }
    /// <summary>Asked in every step in which a blast there is due: whether <see cref="Whose"/> can say anything by now.</summary>
    bool Ready(Vector3 at) => true;
    /// <summary>What has been left out so far, the most milliseconds a step has taken, where those went, and of which blows what was left out.</summary>
    void Sums(in HuntGroundCount count, double longest, string worst, Func<string> leftOut) { }
    /// <summary>The blast itself. <paramref name="changed"/> is called with the game's answer, in a later step: whether the ground is any other now.</summary>
    void Digs(in HuntDig dig, Action<bool> changed);
    /// <summary>The same for what is no ball (<see cref="HuntDig.Cuts"/>). A bowl follows the land as it was, which <paramref name="was"/> knows.</summary>
    void Bowls(in HuntDig dig, Func<Vector3, float?> was, Action<bool> changed) => changed(false);
    /// <summary><see cref="Whose"/>, asked ahead of time for one of many places: nothing comes there yet, so nothing is counted or told.</summary>
    OwnLand Asked(Vector3 at, float radius) => Whose(at, radius);
    /// <summary>Trees and rocks so far round that place fall, after so many seconds; <paramref name="burnt"/>: of her fire, and leave nothing.</summary>
    void Breaks(Vector3 at, float radius, double after, bool burnt, bool wildOnly = false) { }
    void Shows(in HuntGroundMoment moment) { }
    /// <summary>So many milliseconds of a step of the server may go into trying out bites; what is left waits for the next. A step always takes at least one.</summary>
    double StepMs => double.PositiveInfinity;
    /// <summary>Where the time of this step has gone in the game itself: for the log.</summary>
    string Spent => "";
    /// <summary>What has fallen since last asked: she may walk where it stood.</summary>
    IReadOnlyList<EntityId> Gone() => [];
    /// <summary>One step of the server.</summary>
    void Step(double seconds) { }
    /// <summary>What the server lets a dragon's fire destroy: her blows go by the same.</summary>
    FireDestroys Destroys => FireDestroys.WildAndRuins;
}

/// <summary>Why a bite was left out. <see cref="Started"/> are those that were not.</summary>
internal readonly record struct HuntGroundCount(int Started, int Dropped, int Late, int Shallow, int Water, int Shroud, int Posts, int Base, int Spared, int Unchanged, int Heaps = 0, int HeapsLeft = 0);

/// <summary>
/// The ground her blows tear up: what each leaves (<see cref="HuntScar"/>) becomes single blasts, spread over the steps and within a budget for the whole fight, the least important left out first. A blast
/// only comes where it may (bases only if the server lets fire do that, never water, never the deadly Shroud), never deeper than somebody can climb out of, and never so that a wall is left that nobody
/// gets up: no deeper than <see cref="Wall"/> under the ground around it but for a slope that can be walked. The land itself heals at the next restart. Plain numbers; the game is behind
/// <see cref="IHuntGroundWorld"/>.
/// </summary>
internal sealed partial class HuntGround(IHuntGroundWorld world, HuntFloor? floor, ulong seed = 0)
{
    /// <summary>Nothing goes deeper under the ground as it was than this: her dive and its bowl.</summary>
    internal const float Deepest = 4;
    /// <summary>Every other hole goes no deeper: she fights on in what she has made, and holes in holes are no ground to fight on.</summary>
    internal const float DeepestHole = 1.6f;
    /// <summary>All her craters but the great one are so much wider than the blow that makes them, and no deeper for it: walkable, and still as much ground torn up as when its walls stood.</summary>
    internal const float Wider = 1.14f;
    /// <summary>
    /// What is steeper than 45 degrees is no higher than this: a player steps up 0.9 m without a jump, and the game's ground is up to 0.35 m off what is reckoned. Higher
    /// ones were only in the way. The second is her great crater's.
    /// </summary>
    internal const float Wall = 0.7f, GreatWall = 0.8f;
    /// <summary>Thrown earth stands no higher over the land as it was. Its sides are less than 45 degrees, so it is no wall.</summary>
    internal const float HeapHigh = 1.25f;
    /// <summary>Nor deeper where somebody stands: that much they climb out of.</summary>
    internal const float ClimbOut = 2.5f;
    /// <summary>A blast that would take less off the ground than this is left out.</summary>
    internal const float DigsAtLeast = 0.4f;
    /// <summary>
    /// The great blows (rank 0: her dive and its rocks, a leap, a slam, shot down, a gob, a trench, the edge she breaks) are never left out for the budget: they are only spread over the steps. The small
    /// ones (a kick, a claw, the furrows of a wing or the tail, cracks, paint) go without once so many bites have been taken in the fight: a whole one of six minutes against four has 550 in all. The last
    /// number is only there so that a fight without an end ends somewhere.
    /// </summary>
    internal const int MostAFight = 900, MostEver = 1800;
    /// <summary>Bites of one step (Kiln starts 8 for a mod in a step, and the own dragons have their use for them).</summary>
    internal const int PerStep = 3;
    /// <summary>So many small ones are saved up at most, and so many come back each second; every great one takes from them too.</summary>
    internal const double Saved = 80, Refill = 2;
    /// <summary>A small bite or a heap that can't come within so many seconds of its moment is left out; a great one only where nobody can tell for so long what is there.</summary>
    internal const double Waits = 4, GreatWaits = 12;
    /// <summary>So long after its answer the game's own ground is surely as a blast has left it.</summary>
    private const double Settles = 0.3;
    /// <summary>What the game's ground differs from the reckoned by no more than this is only its own coarseness.</summary>
    private const float Coarse = 0.35f;
    /// <summary>Where a great blow comes down in ground that can't go any deeper, the bank beside it breaks instead: so many times it is tried farther aside.</summary>
    private const int Banks = 3;
    /// <summary>A small bite of this rank is only taken while more than so many are saved: a kick before a furrow, and paint last.</summary>
    private static readonly int[] s_keeps = [0, 0, 4, 12, 24];
    private const float Steep = 0.7071f;
    /// <summary>A wall or a rock this far over the ground is what is struck, not the ground under it.</summary>
    private const float OnSomething = 1.5f;
    /// <summary>So far beyond a bite's edge the land has to be known: the walls are measured there too.</summary>
    private const float Beyond = 3;
    /// <summary>The trench: a bite so wide and deep, so far from the next; burnt so long after. Wide and flat: one walks across it.</summary>
    internal const float TrenchWide = 5;
    private const float TrenchDeep = 1.1f, TrenchEvery = 3.2f;
    /// <summary>
    /// Her lines of fire keep out of holes (she made a crater, breathed out of it, and hole and trench were one pit): no bite where the ground is dug more than this already, and
    /// none so near the rim of a hole of hers. Lines may cross each other. The fire burns and hurts there as everywhere.
    /// </summary>
    private const float LineDug = 0.5f, LineKeepsOff = 2;
    /// <summary>So much a slope that is walked up rises on each metre.</summary>
    private const float Ramp = 0.6f;
    /// <summary>The lip of her crater in front of her, from its middle; so wide is each of its bites, and so much later come those beside the middle one (her clip has two moments).</summary>
    private const float LipAt = 3.95f, LipWide = 1.1f;
    private const double LipLater = 0.18;
    private const double BurntAfter = 1.5;
    /// <summary>Thrown earth so far beyond the edge of her great crater is swept away with it, by a bite that goes so deep under the land.</summary>
    private const float SweptBeyond = 2.5f, SweptDeep = DigsAtLeast + 0.02f;
    /// <summary>What a claw scrapes away: so wide and so deep.</summary>
    private const int TearBites = 5, TearReach = 8;
    private const float TearEvery = 3.2f, TearWide = 5.2f, TearDeep = 1.3f, TearsWithin = 28;
    private const float ClawWide = 1.1f, ClawDeep = 0.45f;

    /// <summary>Heaps of the whole fight, beside the blasts' own budget; so long after its hole has opened the earth comes down, so far from its edge, and on no ground lowered by more than this.</summary>
    internal const int MostHeaps = 160;
    private const float HeapGap = 0.6f, HeapInHole = 0.3f;
    private const double HeapAfter = 0.1;

    /// <summary>What is waiting for its step. <paramref name="Heaps"/>: so many heaps a hole throws up when it opens. A heap (<paramref name="Heap"/>) is <paramref name="Depth"/> high instead of deep. <paramref name="Fire"/>: when her flames reach it, if it belongs to a stream that can break off.</summary>
    private sealed record Want(HuntScar Scar, Vector3 Spot, float Half, float Depth, int Rank, double Due, Vector3 Way, bool Paint, int Heaps = 0, bool Heap = false, int Bank = 0, double Fire = double.NegativeInfinity);

    private enum Verdict { Digs, Waits, Shallow, Water, Shroud, Posts, Base, Spared, Holed }

    private readonly List<Want> _queue = [];
    /// <summary>Trees and rocks in the way of a stream of fire: broken only once the flames get there, so none fall past where her fire broke off.</summary>
    private readonly List<(Vector3 Spot, float Radius, double Due)> _breaks = [];
    /// <summary>One ball that has been taken or thrown up, and from when on the game's own ground shows it.</summary>
    private sealed class Taken(HuntDig dig)
    {
        internal readonly Vector3 Middle = dig.At;
        internal readonly float Radius = dig.Radius;
        internal readonly bool Heap = dig.Heap;
        internal readonly HuntDig Dig = dig;
        internal double Shows = double.PositiveInfinity;
        /// <summary>A bite of a line of her fire; and one of a hole she has fallen, leapt or spat into the ground.</summary>
        internal bool Line, Great;
    }

    /// <summary>What has been taken and thrown up so far, in its order: what the ground is like now, before anybody has looked at it again.</summary>
    private readonly List<Taken> _taken = [];
    /// <summary>Those of them that the game's own ground may not show yet, the oldest first.</summary>
    private readonly Queue<Taken> _settling = [];
    /// <summary>The land as it was.</summary>
    private readonly HuntLand _land = new(world.Ground, at => floor?.First(at), floor?.Middle ?? Vector3.Zero);
    /// <summary>Tried out, and to be sent first thing in the next step: this one had no time left.</summary>
    private (Want Want, HuntDig Dig)? _held;
    private bool _waited;
    private WildDice _dice = new(seed), _thrown = new(WildDice.Mix(seed, 1));
    /// <summary>The side her last great crater is left open to: there the edge becomes a slope when she breaks out, and no earth is thrown.</summary>
    private Vector3 _open;
    /// <summary>The blow being marked struck something that stands high over the ground: its marks keep its height. All others are laid on the ground, each where it is.</summary>
    private bool _on;
    private readonly Dictionary<string, int> _left = [];
    private Func<string>? _leftOut;
    private double _now, _saved = Saved;
    /// <summary>Of the step that runs: milliseconds in the world's own step, in asking how the land is, in trying out bites and heaps, and in sending them.</summary>
    private double _inWorld, _inLand, _inShapes, _inSends;

    /// <summary>The net is on its posts or on her: nothing is dug under the posts.</summary>
    internal bool NetHangs { get; set; } = true;
    internal HuntGroundCount Count { get; private set; }
    internal int Queued => _queue.Count + _breaks.Count + (_held is null ? 0 : 1);

    // ---------------------------------------------------------------------------------------------- what a blow leaves

    /// <summary>One of her blows has landed.</summary>
    /// <param name="at">Metres from the bait. Its height only matters when it is far over the ground: then something stands there, and that is struck.</param>
    /// <param name="way">Flat, one metre long: along a trench, to the side of a swipe, the middle of a sweep.</param>
    /// <param name="size">0: as the fight's plan has it. A crater's width; a trench's length; how far a swipe, a spin or a sweep reaches; the radius of burnt ground.</param>
    /// <param name="over">Seconds in which a trench runs from its beginning to its end.</param>
    /// <param name="digs">False: it only falls what stands there and burns what it burns, and the ground stays as it is.</param>
    internal void Struck(HuntScar kind, Vector3 at, Vector3 way = default, float size = 0, double over = 0, bool digs = true)
    {
        _digs = digs;
        Strikes(kind, at, way, size, over);
        _digs = true;
    }

    private bool _digs = true;

    private void Strikes(HuntScar kind, Vector3 at, Vector3 way, float size, double over)
    {
        if (world.Destroys == FireDestroys.Nothing) return;
        var ahead = kind == HuntScar.Slam ? way : default;
        way = (way with { Y = 0 }).LengthSquared() < 0.01f ? Vector3.UnitZ : Vector3.Normalize(way with { Y = 0 });
        _on = First(at) is { } under && at.Y > under + OnSomething;
        float Or(float normal) => size > 0 ? size : normal;
        switch (kind)
        {
            case HuntScar.Dive:
            {
                var wide = Or(DiveWide);
                var aside = Vector3.Cross(Vector3.UnitY, way);
                _open = _thrown.Whole(0, 1) == 0 ? aside : -aside;
                var deep = Math.Clamp(wide / 3, 1, DiveDeep);
                // Its edge, its thrown earth and its cracks come with the bowl round it, or without one if it gets none (HuntGround.Dive.cs).
                Crater(kind, at - way * Behind(wide), wide, deep, 0, way: way);
                Bowl(at, way, wide, deep);
                Paint(at, Math.Min(wide * 0.75f, DivePaint), 0);
                world.Breaks(at, wide / 2 + 2, 0.1, false);
                break;
            }
            case HuntScar.Pounce or HuntScar.Slam:
            {
                var wide = Or(5);
                Crater(kind, at, wide, wide * 0.3f, 0, 4, ahead);
                world.Breaks(at, wide / 2 + 1.5f, 0.1, false);
                break;
            }
            case HuntScar.Fall:
            {
                var wide = Or(7);
                Crater(kind, at, wide, Math.Min(wide * 0.31f, 2.5f), 0, 6);
                world.Breaks(at, wide / 2 + 1.5f, 0.1, false);
                break;
            }
            case HuntScar.Spit:
            {
                var wide = Or(3);
                Crater(kind, at, wide, wide / 3, 0);
                Paint(at, wide * 0.7f, 0.2);
                world.Breaks(at, wide / 2 + 0.5f, 0.1, true);
                break;
            }
            case HuntScar.Kick:
            {
                var wide = Or(2.5f);
                Crater(kind, at, wide, wide * 0.32f, 2);
                world.Breaks(at, 3, 0.1, false);
                break;
            }
            case HuntScar.Claw:
            {
                // Four claws a hand apart, which ground of half a metre can't show: one shallow scrape along their way, as she draws the hand in. The four lines are for the look.
                var length = Or(1.1f);
                Adds(kind, at + way * length * 0.2f, ClawWide, ClawDeep, 3, 0.09, way);
                Adds(kind, at + way * length * 0.85f, ClawWide, ClawDeep, 3, 0.27, way);
                break;
            }
            case HuntScar.Cloud:
            {
                // The fire under her: black ground, and what grows there burns.
                var radius = Or(6);
                Paint(at, radius, 0);
                world.Breaks(at, radius + 3, 0.2, true);
                break;
            }
            case HuntScar.Trench:
                Trench(at, way, Or(45), over);
                break;
            case HuntScar.Edge:
                Edge(at, way, Or(4));
                break;
            // All of her on her side, dragged along: wide and shallow, with the earth thrown up on both sides of it.
            case HuntScar.Plough:
            {
                var length = Or(ChainNumbers.Slides);
                for (var (i, on) = (0, 1.5f); on <= length; (i, on) = (i + 1, on + 1.6f))
                {
                    Adds(kind, at + way * on, 4.2f, 0.9f * (1 - 0.4f * on / length), 2, ChainNumbers.SlidAt(on / length) * over / ChainNumbers.SlidesFor, way, heaps: i % 2 == 1 ? 2 : 0);
                    if (i % 3 == 0) world.Breaks(at + way * on, 3.5f, ChainNumbers.SlidAt(on / length), false);
                }
                break;
            }
            case HuntScar.Swipe:
            {
                var reach = Or(14);
                // The wing lies flat as it goes over the ground: five furrows, nearer and farther.
                for (var i = -2; i <= 2; i++)
                    Furrow(kind, at + Turned(way, i * 25) * reach * ((i & 1) == 0 ? 0.6f : 0.85f), 1);
                world.Breaks(at + way * reach * 0.6f, reach * 0.5f, 0.15, false);
                break;
            }
            case HuntScar.Lash:
            {
                var reach = Or(9.5f);
                // Her tail goes through the half circle behind her: way is straight back.
                var begins = _dice.Whole(-10, 10);
                for (var i = -2; i <= 2; i++) Furrow(kind, at + Turned(way, begins + i * 38) * reach * 0.8f, 0.05 * (i + 2));
                world.Breaks(at + way * reach * 0.5f, reach * 0.6f, 0.2, false);
                break;
            }
            case HuntScar.Burnt:
                Paint(at, Or(3), 0);
                break;
            case HuntScar.Fan:
            {
                var reach = Or(28);
                var i = 0;
                foreach (var far in (float[])[12, 19, 26])
                {
                    if (far > reach) continue;
                    foreach (var turn in (int[])[-28, 0, 28])
                    {
                        var spot = at + Turned(way, turn) * far;
                        var wait = 0.08 * i++;
                        Paint(spot, 4, wait, fire: wait);
                        Breaks(spot, 4, wait);
                    }
                }
                break;
            }
        }
    }

    /// <summary>Her fire broke off: what her flames haven't reached yet doesn't dig, burn or fall.</summary>
    internal void BreaksOff()
    {
        _queue.RemoveAll(w => w.Fire > _now);
        _breaks.RemoveAll(b => b.Due > _now);
    }

    private static Vector3 Turned(Vector3 way, float degrees) => Vector3.Transform(way, HuntWay.Level(degrees));

    private void Adds(HuntScar scar, Vector3 spot, float wide, float deep, int rank, double wait, Vector3 way = default, bool paint = false, int heaps = 0, double fire = double.NegativeInfinity)
    {
        if (!_digs && !paint) return;
        // A blow comes from her feet or her mouth; what it leaves lies where the ground is, however far down a trench runs into a hollow.
        if (!_on && First(spot) is { } there) spot.Y = there;
        // What the ground is like there is asked before the first bite near it.
        if (!paint)
        {
            _ = _land.Knows(spot, Ball(wide / 2, deep) + Beyond);
            world.Expects(spot);
        }
        _queue.Add(new(scar, spot, wide / 2, deep, rank, _now + wait, way, paint, heaps, Fire: double.IsFinite(fire) ? _now + fire : double.NegativeInfinity));
    }

    private void Crater(HuntScar scar, Vector3 at, float wide, float deep, int rank, int heaps = 0, Vector3 way = default)
    {
        if (scar != HuntScar.Dive) (wide, deep) = (wide * Wider, Math.Min(deep, DeepestHole));
        Adds(scar, at, wide, deep, rank, 0, way, heaps: heaps);
    }
    private void Furrow(HuntScar scar, Vector3 at, double wait) => Adds(scar, at, 2.5f, 0.6f, 3, wait);
    private void Paint(Vector3 at, float radius, double wait, double fire = double.NegativeInfinity) => Adds(HuntScar.Burnt, at, 2 * radius, 0, 4, wait, paint: true, fire: fire);

    private void Breaks(Vector3 spot, float radius, double wait)
    {
        if (wait <= 0) world.Breaks(spot, radius, 0, true);
        else _breaks.Add((spot, radius, _now + wait));
    }

    /// <summary>
    /// Earth thrown up where the rim of her great crater comes is swept away with it: left standing, the wall there would be higher by that, and the crater had to be less deep than she lies in it. So the
    /// crater is tried out as if it were gone already, and a flat bite takes each heap right after.
    /// </summary>
    private void Sweeps(Vector3 at, float within)
    {
        _queue.RemoveAll(w => w.Heap && Flat(w.Spot - at) < within * within);
        foreach (var (middle, radius, heap) in _taken.Select(static t => (t.Middle, t.Radius, t.Heap)))
        {
            if (!heap || Flat(middle - at) >= within * within) continue;
            // As wide at the ground as the heap is there.
            var half = radius / HuntDig.HeapBall * MathF.Sqrt(2 * HuntDig.HeapBall - 1);
            Adds(HuntScar.Sweep, middle with { Y = at.Y }, 2 * half + 0.4f, SweptDeep, 0, 0);
        }
    }

    /// <summary>
    /// Under a heavy blow the ground tears open, away from her, and most where it is whole yet: so the land is wrecked everywhere in the end, and not three times over where she likes to stand. Nothing where
    /// all of it is torn already.
    /// </summary>
    private void Tears(Vector3 at, float wide, Vector3 ahead)
    {
        var (best, first, most, begins) = (default(Vector3), 0, 0, _thrown.Whole(0, 359));
        Span<int> whole = stackalloc int[TearReach];
        for (var i = 0; i < 12; i++)
        {
            var way = Turned(Vector3.UnitZ, begins + 30 * i);
            // From between her hands the crack can run out to either side, never back under her feet.
            if (Vector3.Dot(way, ahead) < -0.5f) continue;
            for (var bite = 0; bite < TearReach; bite++)
            {
                var there = at + way * (wide / 2 + 1 + TearEvery * bite);
                whole[bite] = 0;
                if (Flat(there - (floor?.Middle ?? Vector3.Zero)) >= TearsWithin * TearsWithin) break;
                // As wide as it will be: a strip left between two rows of holes isn't whole ground.
                for (var side = -1; side <= 1; side++)
                    if (there + Vector3.Cross(Vector3.UnitY, way) * side * 1.4f is var here && First(here) is { } was && Now(here) is { } now && MathF.Abs(was - now) < 0.15f) whole[bite]++;
            }
            for (var from = 0; from + TearBites <= TearReach; from++)
            {
                var here = 0;
                foreach (var one in whole.Slice(from, TearBites)) here += one;
                if (whole[from] > 1 && here > most) (best, first, most) = (way, from, here);
            }
            whole.Clear();
        }
        if (most * 2 < 3 * TearBites) return;
        // It runs a little crooked, and gets narrower. What it goes under on the way is torn already.
        for (var (bite, spot) = (0, at + best * (wide / 2 + 1 + TearEvery * first)); bite < TearBites; bite++, spot += Turned(best, _thrown.Whole(-25, 25)) * TearEvery)
            if (Flat(spot - (floor?.Middle ?? Vector3.Zero)) < TearsWithin * TearsWithin) Adds(HuntScar.Tear, spot, TearWide - 0.25f * bite, TearDeep - 0.1f * bite, 2, 0.06 * (first + bite), best);
    }

    /// <summary>The radius of a ball cut by the ground: so wide there, and so deep under its middle.</summary>
    private static float Ball(float half, float depth) => (half * half + depth * depth) / (2 * depth);

    /// <summary>
    /// She bursts out of her crater. In front of her only the lip may come off, so that her breast goes over it: beyond it her hands and hind feet find whole ground, and where the cut would leave a wall nobody steps
    /// up, the lip stays. For the others a wall to one side of her becomes a slope one walks up.
    /// </summary>
    private void Edge(Vector3 middle, Vector3 way, float wide)
    {
        var aside = Vector3.Cross(Vector3.UnitY, way);
        // Three small bites side by side, the middle one first: a ball cut into a slope leaves no more behind it than the ground is low where its middle is.
        foreach (var (side, wait) in ((float, double)[])[(0, 0), (-1, LipLater), (1, LipLater)])
            Adds(HuntScar.Edge, middle + way * LipAt + aside * side, LipWide, DigsAtLeast + 0.02f, 0, wait, way);
        Ramps(middle, Math.Abs(Vector3.Dot(_open, aside)) > 0.7f ? _open : _dice.Whole(0, 1) == 0 ? aside : -aside, wide);
        // Cracks and thrown earth where she comes down on her hands: nothing is dug there.
        Paint(middle + way * (LipAt + 2.5f), 2.5f, LipLater);
        world.Breaks(middle + way * (LipAt + 2), 2, 0.1, false);
    }

    /// <summary>From where the wall of a hole grows steep going that way, it is taken down to a slope.</summary>
    private void Ramps(Vector3 middle, Vector3 way, float wide)
    {
        float Under(float on) => First(middle + way * on) is { } was && Now(middle + way * on) is { } now ? was - now : 0;
        var from = 0f;
        while (from < 8 && Under(from) - Under(from + 0.5f) <= 0.5f * Ramp) from += 0.25f;
        // No wall that way.
        if (from >= 8) return;
        var top = Under(from);
        for (var on = from + 1.5f; top - Ramp * (on - from) > 0; on += 1.2f)
            if (top - Ramp * (on - from) - Under(on) is var more && more >= DigsAtLeast) Adds(HuntScar.Edge, middle + way * on, wide, more, 0, 0, way);
    }

    private void Trench(Vector3 from, Vector3 way, float length, double over)
    {
        var bites = (int)MathF.Floor(length / TrenchEvery) + 1;
        // Every third bite throws its earth to both sides.
        for (var i = 0; i < bites; i++)
        {
            var at = over * i / bites;
            Adds(HuntScar.Trench, from + way * Math.Min(i * TrenchEvery, length), TrenchWide, TrenchDeep, 0, at, way, heaps: i % 3 == 1 ? 2 : 0, fire: at);
        }
        for (var on = 3f; on < length; on += 6)
        {
            var spot = from + way * on;
            var at = over * on / length;
            Paint(spot, 3, at + BurntAfter, fire: at);
            Breaks(spot, 4, at);
        }
    }

    /// <summary>The earth a hole throws up lands in low heaps round it, or beside a trench: none ahead of her great crater, where she comes out, nor on the side it is left open to.</summary>
    private void Throws(Want hole)
    {
        if (hole.Scar is HuntScar.Trench or HuntScar.Plough)
        {
            var aside = Vector3.Cross(Vector3.UnitY, hole.Way);
            Heap(hole, aside, 0.4f, 0.6f);
            Heap(hole, -aside, 0.4f, 0.6f);
            return;
        }
        var great = hole.Scar is HuntScar.Dive or HuntScar.Bowl;
        var first = _thrown.Whole(0, 359);
        for (var i = 0; i < hole.Heaps; i++)
        {
            var way = Turned(Vector3.UnitZ, first + 360f * i / hole.Heaps + _thrown.Whole(-8, 8));
            if (great && (Vector3.Dot(way, hole.Way) > 0.7f || Vector3.Dot(way, _open) > 0.65f)) continue;
            Heap(hole, way, great ? 0.5f : 0.4f, hole.Scar == HuntScar.Bowl ? 1 : great ? 0.8f : 0.6f);
        }
    }

    private void Heap(Want hole, Vector3 way, float low, float high)
    {
        var height = (float)_thrown.Between(low, high);
        // As wide at the ground as its ball is there.
        var half = height * MathF.Sqrt(2 * HuntDig.HeapBall - 1);
        var spot = hole.Spot + way * (hole.Half + half + HeapGap);
        if (First(spot) is { } there) spot.Y = there;
        _queue.Add(new(hole.Scar, spot, half, height, 0, _now + HeapAfter, way, false, Heap: true));
    }

    // ------------------------------------------------------------------------------------------------------------ each step

    /// <param name="players">Where everybody on their feet stands.</param>
    internal void Step(double seconds, IReadOnlyList<Vector3> players)
    {
        var began = Stopwatch.GetTimestamp();
        (_inWorld, _inShapes, _inSends) = (0, 0, 0);
        Works(seconds, players, began);
        if (Stopwatch.GetElapsedTime(began).TotalMilliseconds is var took && took > Longest)
        {
            Longest = took;
            Worst = string.Create(CultureInfo.InvariantCulture, $"{took:0.0} ms: the world {_inWorld:0.0}, the land {_inLand:0.0}, trying out {_inShapes:0.0}, sending {_inSends:0.0}{(world.Spent is { Length: > 0 } spent ? $"; {spent}" : "")}");
        }
        world.Sums(Count, Longest, Worst, _leftOut ??= LeftOut);
    }

    /// <summary>Milliseconds of the longest step so far, and where they went.</summary>
    internal double Longest { get; private set; }
    internal string Worst { get; private set; } = "";

    private void Works(double seconds, IReadOnlyList<Vector3> players, long began)
    {
        _now += seconds;
        double Took() => Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        var destroys = world.Destroys;
        _saved = Math.Min(Saved, _saved + Refill * seconds);
        foreach (var one in world.Gone()) floor?.Gone(one);
        // From when she is loose it has to be known at any time what stands there: a crater that opens a second after her blow is no crater of hers.
        if (!NetHangs) world.Expects(floor?.Middle ?? Vector3.Zero);
        if (destroys == FireDestroys.Nothing) _breaks.Clear();
        else
            for (var i = 0; i < _breaks.Count;)
                if (_breaks[i].Due <= _now)
                {
                    var (spot, radius, _) = _breaks[i];
                    _breaks.RemoveAt(i);
                    world.Breaks(spot, radius, 0, true);
                }
                else i++;
        world.Step(seconds);
        while (_settling.TryPeek(out var one) && one.Shows <= _now)
        {
            _settling.Dequeue();
            floor?.Changed(one.Middle, one.Radius);
        }
        _inWorld = Took();
        if (destroys == FireDestroys.Nothing)
        {
            _queue.Clear();
            _held = null;
            return;
        }
        _land.Step(world.StepMs * 0.3);
        _inLand = Took() - _inWorld;
        // The world has had all of this step: the ground goes on in the next, whatever comes then.
        if (_waited = !_waited && Took() > world.StepMs) return;
        var count = Count;
        var (started, heaped, did) = (0, false, false);
        if (_held is { } held)
        {
            _held = null;
            if (held.Want.Scar == HuntScar.Place && !StillFree(held.Want, held.Dig, players))
            {
                _queue.RemoveAll(static w => w.Scar == HuntScar.Place);
                NoPlace = "the ground was no longer clear in time";
                return;
            }
            if (held.Dig.Heap && players.Any(feet => Flat(feet - held.Dig.At) < MathF.Pow(held.Dig.Radius + HeapGap, 2)))
            {
                Count = count with { Heaps = count.Heaps - 1, HeapsLeft = count.HeapsLeft + 1 };
                return;
            }
            Sends(held.Want, held.Dig);
            if (Alone(held.Want)) return;
            (started, heaped, did) = (1, held.Dig.Heap, true);
        }
        foreach (var want in _queue.Where(w => w.Due <= _now).OrderBy(w => w.Heap).ThenBy(w => w.Rank).ThenBy(w => w.Due).ToArray())
        {
            if (started >= PerStep || started > 0 && Alone(want) || did && Took() > world.StepMs) break;
            if (_now > (want.Scar == HuntScar.Place ? _placeUntil + 0.001 : want.Due + (want.Heap || want.Rank > 0 ? Waits : GreatWaits)))
            {
                if (want is { Scar: HuntScar.Place, Heap: false }) NoPlace = "nobody could tell in time what is there";
                _queue.Remove(want);
                Left(want, "late");
                count = want.Heap ? count with { HeapsLeft = count.HeapsLeft + 1 } : count with { Late = count.Late + 1 };
                continue;
            }
            // One heap a step, after whatever digs.
            if (want.Heap && heaped) continue;
            if (!want.Heap && (want.Rank > 0 ? count.Started >= MostAFight || _saved < 1 + s_keeps[want.Rank] : count.Started >= MostEver))
            {
                _queue.Remove(want);
                Left(want, "dropped");
                count = count with { Dropped = count.Dropped + 1 };
                continue;
            }
            // Before the ground is tried out, which costs more than the question.
            if (!world.Ready(want.Spot)) continue;
            HuntDig dig = default;
            var from = Stopwatch.GetTimestamp();
            var verdict = want is { Scar: HuntScar.Bowl, Heap: false } ? Bowls(want, destroys, out dig) : want.Scar == HuntScar.Place ? want.Heap ? Raises(want, players, out dig) : Places(want, seconds, out dig) : !want.Heap ? Shapes(want, players, destroys, out dig, out _) : count.Heaps >= MostHeaps ? Verdict.Spared : Lies(want, players, out dig);
            _inShapes += Stopwatch.GetElapsedTime(from).TotalMilliseconds;
            did = true;
            if (verdict == Verdict.Waits) continue;
            _queue.Remove(want);
            if (verdict == Verdict.Shallow && Bank(want) is { } bank)
            {
                _queue.Add(bank);
                continue;
            }
            if (verdict != Verdict.Digs) Left(want, verdict.ToString().ToLowerInvariant());
            if (want is { Scar: HuntScar.Bowl, Heap: false } && verdict != Verdict.Digs) NoBowl();
            count = verdict switch
            {
                Verdict.Digs when want.Heap => count with { Heaps = count.Heaps + 1 },
                _ when want.Heap => count with { HeapsLeft = count.HeapsLeft + 1 },
                Verdict.Shallow or Verdict.Holed => count with { Shallow = count.Shallow + 1 },
                Verdict.Water => count with { Water = count.Water + 1 },
                Verdict.Shroud => count with { Shroud = count.Shroud + 1 },
                Verdict.Posts => count with { Posts = count.Posts + 1 },
                Verdict.Base => count with { Base = count.Base + 1 },
                Verdict.Spared => count with { Spared = count.Spared + 1 },
                _ => count with { Started = count.Started + 1 },
            };
            if (verdict != Verdict.Digs) continue;
            if (!want.Heap) _saved = Math.Max(_saved - 1, 0);
            // The blast itself is a call into the game: where trying out has used the step up it comes in the next.
            if (Took() > world.StepMs)
            {
                _held = (want, dig);
                break;
            }
            (heaped, started) = (heaped || want.Heap, started + 1);
            Sends(want, dig);
            if (Alone(want)) break;
        }
        Count = count;
    }

    /// <summary>The same blow half a width farther to one side, then to the other. Null: it has been tried often enough, or it has to be there and nowhere else.</summary>
    private Want? Bank(Want want)
    {
        if (want.Rank > 0 || want.Heap || want.Bank >= Banks || want.Scar is HuntScar.Bowl or HuntScar.Dive or HuntScar.Edge or HuntScar.Sweep or HuntScar.Place) return null;
        // Beside a trench, not farther along it.
        var way = want.Scar == HuntScar.Trench || want.Bank > 0 ? want.Way : Turned(Vector3.UnitZ, _thrown.Whole(0, 359));
        var aside = Vector3.Cross(Vector3.UnitY, way) * want.Half;
        // From where the last try was: one to the right, two back to the left, three to the right again.
        var spot = want.Spot + aside * (1 + want.Bank) * ((want.Bank & 1) == 0 ? 1 : -1);
        if (First(spot) is { } there) spot.Y = there;
        return want with { Spot = spot, Way = way, Bank = want.Bank + 1, Due = _now };
    }

    private void Left(Want want, string why)
    {
        var what = want.Heap ? $"{want.Scar} heap {why}" : want.Paint ? $"{want.Scar} paint {why}" : want.Scar == HuntScar.Dive && want.Rank > 0 ? $"Dive crack {why}" : $"{want.Scar} {why}";
        _left[what] = _left.GetValueOrDefault(what) + 1;
    }

    /// <summary>What was left out, by the blow and why: "Claw dropped 4, Slam spared 1".</summary>
    internal string LeftOut() => string.Join(", ", _left.OrderByDescending(l => l.Value).Select(l => $"{l.Key} {l.Value}"));

    private void Sends(Want want, HuntDig dig)
    {
        if (want is { Scar: HuntScar.Place, Heap: false }) CutsPlace(want);
        var taken = new Taken(dig) { Line = want.Scar == HuntScar.Trench, Great = Great(want) };
        if (!dig.Paint) _taken.Add(taken);
        var from = Stopwatch.GetTimestamp();
        if (dig.Cuts) world.Bowls(dig, First, changed => Answers(want, dig, taken, changed));
        else world.Digs(dig, changed => Answers(want, dig, taken, changed));
        _inSends += Stopwatch.GetElapsedTime(from).TotalMilliseconds;
    }

    private void Answers(Want want, HuntDig dig, Taken taken, bool changed)
    {
        taken.Shows = _now + Settles;
        if (!changed)
        {
            // It is as it was, for all we know.
            if (!dig.Paint) _taken.Remove(taken);
            Count = Count with { Unchanged = Count.Unchanged + 1 };
            if (want is { Scar: HuntScar.Bowl, Heap: false }) NoBowl();
            return;
        }
        // Her floor looks at once, and again when the game surely shows it: the first look may still have seen the ground as it was.
        if (!dig.Paint)
        {
            floor?.Changed(dig.At, dig.Radius);
            _settling.Enqueue(taken);
        }
        if (dig.Heap || want.Scar is HuntScar.Sweep or HuntScar.Place) return;
        // Her great crater is said once, when the bowl round its hole is there or there is none (IsThere): with its width, and where she lies.
        if (want is { Scar: HuntScar.Dive, Rank: 0 }) return;
        if (want.Scar == HuntScar.Bowl)
        {
            IsThere(want.Spot, want.Half, want.Way, 0);
            return;
        }
        if (want.Heaps > 0) Throws(want);
        // Not from her great crater: ahead of it her hands come down on whole ground, and it has its own cracks.
        if (want.Scar is HuntScar.Pounce or HuntScar.Slam or HuntScar.Fall) Tears(want.Spot, 2 * want.Half, want.Way);
        var what = dig.Paint ? HuntGroundWord.GroundBurnt : want.Scar switch
        {
            HuntScar.Trench => HuntGroundWord.TrenchOpens,
            HuntScar.Edge => HuntGroundWord.EdgeBreaks,
            HuntScar.Swipe or HuntScar.Lash or HuntScar.Claw or HuntScar.Tear or HuntScar.Plough => HuntGroundWord.FurrowOpens,
            HuntScar.Dive when want.Rank > 0 => HuntGroundWord.FurrowOpens,
            _ => HuntGroundWord.CraterOpens,
        };
        world.Shows(new(what, want.Spot, want.Way, dig.Paint ? want.Half : 2 * want.Half));
    }

    /// <summary>The ball for what is wanted, if it may be taken at all.</summary>
    /// <param name="deep">So deep under the ground as it is there now.</param>
    private Verdict Shapes(Want want, IReadOnlyList<Vector3> players, FireDestroys destroys, out HuntDig dig, out float deep)
    {
        (dig, deep) = (default, 0);
        var spot = want.Spot;
        if (Now(spot) is not { } ground) return Verdict.Waits;
        // Far over the land as it was, somebody stands on something: what bears them is struck. (Over a hole she has dug it is only the old ground.)
        var up = First(spot) is { } land && spot.Y > land + OnSomething;
        if (up) ground = spot.Y;
        if (want.Paint)
        {
            var burnt = spot with { Y = ground };
            var paints = Whose(burnt, want.Half, destroys);
            if (paints != Verdict.Digs) return paints;
            dig = new(burnt, want.Half, true);
            return Verdict.Digs;
        }
        var radius = Ball(want.Half, want.Depth);
        if (!_land.Knows(spot, radius + Beyond)) return Verdict.Waits;
        var line = want.Scar == HuntScar.Trench;
        if (line && Holed(spot, want.Half) is var holed && holed != Verdict.Digs) return holed;
        // What is reckoned is one thing, and what the game has there another: a blast may have taken less than its ball, and somebody else may have dug.
        var off = up ? 0 : Off(spot, ground);
        if (line && off < -LineDug) return Verdict.Holed;
        // What a sweep was to take is gone already.
        if (want.Scar == HuntScar.Sweep && !Thrown(spot, want.Half)) return Verdict.Shallow;
        // So deep under the land as it was: earth thrown up there before is taken with it, and makes no hole shallower.
        // A sweep takes what lies on that old land and no more: where the crater has taken the ground already, it digs nothing further down. And a line of fire is as deep under the old land all the way, wherever she
        // breathes from.
        if (!up && First(spot) is { } old) ground = line || want.Scar == HuntScar.Sweep ? old : Math.Min(ground, old);
        var middle = ground + radius - want.Depth;
        var great = want is { Scar: HuntScar.Dive, Rank: 0 };
        var wall = great ? GreatWall : Wall;
        // As low as it may go at all: no matter what was reckoned.
        var least = float.MinValue;
        // A sweep only takes down what was thrown there: the rules against walls are for holes.
        var sweeps = want.Scar == HuntScar.Sweep;
        if (!up && !sweeps)
        {
            // Nowhere a wall: what is steeper than a slope one can walk is no higher than one can jump.
            middle = Math.Max(middle, OverRim(static (_, _, now) => now));
            // Never deeper under where it was than this.
            var down = great ? Deepest : DeepestHole;
            foreach (var aside in (ReadOnlySpan<Vector3>)[default, new(radius / 2, 0, 0), new(-radius / 2, 0, 0), new(0, 0, radius / 2), new(0, 0, -radius / 2)])
                if (First(spot + aside) is { } was) least = Math.Max(least, was - down + Half(radius, aside));
            foreach (var feet in players)
                if (Flat(feet - spot) is var from && from < radius * radius && First(feet) is { } was) least = Math.Max(least, was - ClimbOut + MathF.Sqrt(radius * radius - from));
            middle = Math.Max(middle, least);
        }
        // Where bites lie in each other their steep sides may stand on top of each other: it is tried out, and taken less deep where it would leave a wall.
        if (!up && !sweeps && ground - (middle - radius) >= DigsAtLeast)
        {
            var patch = Looks(spot, radius, swept: great ? radius + SweptBeyond : 0);
            for (var tries = 0; ground - (middle - radius) >= DigsAtLeast && Walls(patch, spot with { Y = middle }, radius, wall); tries++)
            {
                if (tries >= 8) return Verdict.Shallow;
                middle += 0.2f;
            }
        }
        middle = Math.Max(middle + off, least);
        // Lower there than reckoned may be the one spot and not what is round it: no wall to the ground as the game has it either.
        if (off < 0 && !sweeps) middle = Math.Max(middle, OverRim(static (of, there, now) => of.Ground(there with { Y = now })));
        var bottom = middle - radius;
        deep = ground + off - bottom;
        if (deep < DigsAtLeast) return Verdict.Shallow;
        if (NetHangs && floor is not null)
            foreach (var post in floor.Posts)
                if (Flat(post - spot) < (want.Half + 1) * (want.Half + 1)) return Verdict.Posts;
        for (var i = -1; i < 4; i++)
        {
            var beside = i < 0 ? spot : spot + Turned(Vector3.UnitZ, 90 * i) * want.Half * 1.3f;
            // Where the hole will be, and on top of the ground round it.
            if ((world.Water(beside with { Y = bottom + 0.2f }), Now(beside) is { } there ? world.Water(beside with { Y = there + 0.1f }) : false) is var (under, over) && (under == true || over == true)) return Verdict.Water;
            else if (under is null || over is null) return Verdict.Waits;
        }
        switch (world.Deadly(spot with { Y = bottom }))
        {
            case null: return Verdict.Waits;
            case true: return Verdict.Shroud;
        }
        var at = spot with { Y = middle };
        var whose = Whose(at, radius, destroys);
        if (whose != Verdict.Digs) return whose;
        dig = new(at, radius, false);
        return Verdict.Digs;

        // No lower may the middle of the ball be, or its side would be a wall at the rim. The rim is where the ball meets level ground: the ball of a wide, flat hole reaches much farther than that, and on a slope
        // the ground out there would forbid what makes no wall.
        float OverRim(Func<IHuntGroundWorld, Vector3, float, float?> high)
        {
            var most = float.MinValue;
            foreach (var far in (ReadOnlySpan<float>)[want.Half, want.Half + 0.5f])
                for (var i = 0; i < 8; i++)
                {
                    var there = spot + Turned(Vector3.UnitZ, 45 * i) * far;
                    if (Now(there) is { } now && First(there) is { } before && high(world, there, now) is { } rim) most = Math.Max(most, Math.Min(rim, before) - wall + Steep * radius);
                }
            return most;
        }
    }

    /// <summary>Her great hole and the bowl round it are by far the largest of all, and what is painted black round them comes next: in the step in which the game gets one of them it gets nothing else.</summary>
    private static bool Alone(Want want) => want is { Rank: 0, Heap: false, Scar: HuntScar.Dive or HuntScar.Bowl };

    private static bool Great(Want want) => want is { Rank: 0, Heap: false, Paint: false, Scar: HuntScar.Dive or HuntScar.Bowl or HuntScar.Pounce or HuntScar.Slam or HuntScar.Fall or HuntScar.Spit };

    /// <summary>Whether a bite of a line of her fire has to keep out of there (<see cref="LineDug"/>). Waits: one of her holes is still to open there.</summary>
    private Verdict Holed(Vector3 spot, float half)
    {
        var reach = half + LineKeepsOff;
        if (_queue.Exists(w => Great(w) && Flat(w.Spot - spot) < (reach + w.Half) * (reach + w.Half))) return Verdict.Waits;
        foreach (var far in (float[])[0, half / 2, half, half + LineKeepsOff / 2, reach])
            for (var i = 0; i < (far > 0 ? 16 : 1); i++)
            {
                var there = spot + Turned(Vector3.UnitZ, 22.5f * i) * far;
                if (First(there) is not { } was) continue;
                // Under the bite itself by anything but her lines; beside it by her holes.
                var (all, holes) = (was, was);
                foreach (var one in _taken)
                {
                    if (one.Line) continue;
                    if (far <= half) all = one.Dig.Cuts ? Then(all, was, there, one.Dig) : Then(all, there, one.Middle, one.Radius, one.Heap);
                    if (one.Great || one.Heap) holes = one.Dig.Cuts ? Then(holes, was, there, one.Dig) : Then(holes, there, one.Middle, one.Radius, one.Heap);
                }
                if (was - Math.Min(all, holes) > LineDug) return Verdict.Holed;
            }
        return Verdict.Digs;
    }

    /// <summary>The ball for a heap, if earth may lie there: on wild land only (nobody's base gets it, whatever fire may destroy), not in a hole, on a player, in water or by the posts, and never so that it makes a wall.</summary>
    private Verdict Lies(Want want, IReadOnlyList<Vector3> players, out HuntDig dig)
    {
        dig = default;
        var spot = want.Spot;
        var radius = HuntDig.HeapBall * want.Depth;
        if (Now(spot) is not { } ground || First(spot) is not { } was || !_land.Knows(spot, radius + Beyond)) return Verdict.Waits;
        if (want.Scar != HuntScar.Place && (spot.Y > was + OnSomething || was - ground > HeapInHole)) return Verdict.Shallow;
        if (NetHangs && floor is not null)
            foreach (var post in floor.Posts)
                if (Flat(post - spot) < (want.Half + 1) * (want.Half + 1)) return Verdict.Posts;
        foreach (var feet in players)
            if (Flat(feet - spot) < (want.Half + 0.6f) * (want.Half + 0.6f)) return Verdict.Spared;
        switch (world.Water(spot with { Y = ground + 0.1f }))
        {
            case null: return Verdict.Waits;
            case true: return Verdict.Water;
        }
        var at = spot with { Y = ground + want.Depth - radius };
        var off = Off(spot, ground);
        switch (world.Whose(at, radius))
        {
            case OwnLand.NotYet: return Verdict.Waits;
            case OwnLand.Theirs: return Verdict.Base;
            case OwnLand.Spared: return Verdict.Spared;
        }
        var patch = Looks(spot, radius);
        if (SticksOut(patch, at with { Y = at.Y + off }, radius) || Walls(patch, at, radius, Wall, heap: true)) return Verdict.Shallow;
        dig = new(at with { Y = at.Y + off }, radius, false, Heap: true);
        return Verdict.Digs;
    }

    private Verdict Whose(Vector3 at, float radius, FireDestroys destroys, HuntDig? place = null) => (_asks ? world.Asked(at, radius) : world.Whose(at, radius, place)) switch
    {
        OwnLand.NotYet => Verdict.Waits,
        OwnLand.Spared => Verdict.Spared,
        OwnLand.Theirs when destroys != FireDestroys.AlsoBases => Verdict.Base,
        _ => Verdict.Digs,
    };

    // --------------------------------------------------------------------------------------------------- what the ground is

    /// <summary>How high the ground was there before any of this.</summary>
    internal float? First(Vector3 at) => _land.High(at, asks: true) ?? floor?.First(at);

    /// <summary>The same as far as anybody knows by now: nothing is asked.</summary>
    internal float? Known(Vector3 at) => _land.High(at) ?? floor?.First(at, rim: false);

    /// <summary>Her storm is going to lay the ground so far round that place: what was still to be dug or thrown up there doesn't come.</summary>
    internal void Forgets(Vector3 middle, float radius)
    {
        _queue.RemoveAll(w => Flat(w.Spot - middle) < radius * radius);
        _breaks.RemoveAll(b => Flat(b.Spot - middle) < radius * radius);
        if (_held is { } held && Flat(held.Want.Spot - middle) < radius * radius) _held = null;
    }

    /// <summary>The ground there is laid anew: what was taken or thrown up before counts no more, and the land is what it is now.</summary>
    /// <param name="made">How high it is now. Null: as it was.</param>
    internal void Laid(Func<Vector3, float?> made, Vector3 middle, float radius)
    {
        _taken.RemoveAll(one => one.Shows <= _now && Flat(one.Middle - middle) < radius * radius);
        _land.Laid(made, middle, radius);
    }

    /// <summary>And how high it is by all that has been taken: before anybody has looked again.</summary>
    internal float? Now(Vector3 at)
    {
        if (First(at) is not { } high) return null;
        var was = high;
        foreach (var one in _taken) high = one.Dig.Cuts ? Then(high, was, at, one.Dig) : Then(high, at, one.Middle, one.Radius, one.Heap);
        return high;
    }

    /// <summary>So much higher the game's own ground is there than it is reckoned. Where a blast has only just come it isn't asked, nor where something stands on it.</summary>
    private float Off(Vector3 spot, float reckoned)
    {
        foreach (var one in _taken)
            if (one.Shows > _now && Flat(one.Middle - spot) < (one.Radius + 0.5f) * (one.Radius + 0.5f)) return 0;
        // At a steep bank half a metre aside is a metre up or down: the middle one of five says it.
        Span<float> offs = stackalloc float[5];
        var n = 0;
        foreach (var aside in (ReadOnlySpan<Vector3>)[default, new(0.5f, 0, 0), new(-0.5f, 0, 0), new(0, 0, 0.5f), new(0, 0, -0.5f)])
            if (Now(spot + aside) is { } here && world.Ground((spot + aside) with { Y = Math.Max(here, reckoned) }) is { } now) offs[n++] = now - here;
        if (n < 3) return 0;
        offs[..n].Sort();
        var off = offs[n / 2];
        return off < OnSomething && MathF.Abs(off) > Coarse ? Math.Max(off, -Deepest) : 0;
    }

    /// <summary>Whether earth she has thrown up still lies there: a heap half taken by a crater stands at its rim with the other half.</summary>
    private bool Thrown(Vector3 spot, float half)
    {
        for (var i = -1; i < 16; i++)
            if (spot + (i < 0 ? default : Turned(Vector3.UnitZ, 45 * i) * half * (i < 8 ? 0.5f : 0.9f)) is var there && Now(there) > First(there) + 0.03f) return true;
        return false;
    }

    /// <summary>
    /// How high the ground is after that ball. The game takes the cells of a blast: where all of the ball lies under the ground, what is over it stays. A heap fills them: where all of it is over the
    /// ground, nothing changes under it.
    /// </summary>
    private static float Then(float high, Vector3 at, Vector3 middle, float radius, bool heap)
    {
        var off = Flat(at - middle);
        if (off >= radius * radius) return high;
        var half = MathF.Sqrt(radius * radius - off);
        if (heap) return middle.Y - half <= high + 0.01f ? Math.Max(high, middle.Y + half) : high;
        return middle.Y + half >= high - 0.01f ? Math.Min(high, middle.Y - half) : high;
    }

    /// <summary>So far apart the ground is tried out: the game's own terrain is no finer.</summary>
    private const float Grid = 0.25f;

    /// <summary>The ground round a bite as it is, tried out a quarter of a metre apart, and the highest wall in it already.</summary>
    private sealed class Patch(Vector3 corner, float[,] ground, float wall)
    {
        internal readonly Vector3 Corner = corner;
        internal readonly float[,] Ground = ground, Tried = new float[ground.GetLength(0), ground.GetLength(1)];
        internal readonly float Wall = wall;
        /// <summary>The land as it was, where a bowl asks for it.</summary>
        internal float[,]? Was { get; init; }
    }

    /// <param name="swept">Thrown earth this near is going (<see cref="Sweeps"/>): it isn't there. 0: all of it counts.</param>
    /// <param name="formula">It is for a cut that is no ball: the land as it was is asked for.</param>
    private Patch Looks(Vector3 spot, float radius, float swept = 0, bool formula = false)
    {
        var half = (int)MathF.Ceiling((radius + Beyond) / Grid);
        var side = 2 * half + 1;
        // On one net for every bite, so that one bite and the next are measured alike.
        var corner = new Vector3((MathF.Round(spot.X / Grid) - half) * Grid, 0, (MathF.Round(spot.Z / Grid) - half) * Grid);
        var near = _taken.Where(t => Flat(t.Middle - spot) is var far && far < MathF.Pow(t.Radius + half * Grid * 1.42f, 2) && (!t.Heap || far >= swept * swept)).ToArray();
        var ground = new float[side, side];
        for (var i = 0; i < side; i++)
            for (var k = 0; k < side; k++) ground[i, k] = _land.High(corner + new Vector3(i * Grid, 0, k * Grid)) ?? float.NaN;
        var was = formula || near.Any(static t => t.Dig.Cuts) ? (float[,])ground.Clone() : null;
        // Each of them only where it is: there are hundreds, and most are small.
        foreach (var one in near)
        {
            int From(float at, float begins) => Math.Max((int)MathF.Floor((at - one.Radius - begins) / Grid), 0);
            int To(float at, float begins) => Math.Min((int)MathF.Ceiling((at + one.Radius - begins) / Grid), side - 1);
            for (var i = From(one.Middle.X, corner.X); i <= To(one.Middle.X, corner.X); i++)
                for (var k = From(one.Middle.Z, corner.Z); k <= To(one.Middle.Z, corner.Z); k++) ground[i, k] = one.Dig.Cuts ? Then(ground[i, k], was![i, k], corner + new Vector3(i * Grid, 0, k * Grid), one.Dig)
                    : Then(ground[i, k], corner + new Vector3(i * Grid, 0, k * Grid), one.Middle, one.Radius, one.Heap);
        }
        return new(corner, ground, Highest(ground)) { Was = was };
    }

    /// <summary>
    /// Whether a heap would stand higher over the land as it was than a wall may, anywhere, or hang over the ground. Most of its ball lies under the ground: at a ledge that comes out of the side of the rock,
    /// high over the land below. Where nobody knows the land it isn't tried.
    /// </summary>
    private bool SticksOut(Patch patch, Vector3 middle, float radius)
    {
        var side = patch.Ground.GetLength(0);
        for (var i = 0; i < side; i++)
            for (var k = 0; k < side; k++)
            {
                var at = patch.Corner + new Vector3(i * Grid, 0, k * Grid);
                if (Flat(at - middle) >= radius * radius) continue;
                var (half, now) = (Half(radius, at - middle), patch.Ground[i, k]);
                // All of it is under the ground there.
                if (middle.Y + half <= now) continue;
                if (float.IsNaN(now) || _land.Foot(at) is not { } foot || middle.Y + half - foot > HeapHigh || middle.Y - half > now) return true;
            }
        return false;
    }

    /// <summary>Whether that ball would leave a wall there that isn't there already.</summary>
    private static bool Walls(Patch patch, Vector3 middle, float radius, float most, bool heap = false)
    {
        var side = patch.Ground.GetLength(0);
        for (var i = 0; i < side; i++)
            for (var k = 0; k < side; k++)
                patch.Tried[i, k] = Then(patch.Ground[i, k], patch.Corner + new Vector3(i * Grid, 0, k * Grid), middle, radius, heap);
        return Highest(patch.Tried) is var then && then > most && then > patch.Wall + 0.01f;
    }

    /// <summary>What one rises without a break over ground steeper than 45 degrees, at most, metres: along the rows, the columns and across.</summary>
    private static float Highest(float[,] of)
    {
        var (side, worst) = (of.GetLength(0), 0f);
        foreach (var (di, dk) in s_ways)
        {
            var step = Grid * MathF.Sqrt(di * di + dk * dk);
            for (var i = 0; i < side; i++)
                for (var k = 0; k < side; k++)
                {
                    // A line begins where the place before it would be outside.
                    if (i - di >= 0 && i - di < side && k - dk >= 0 && k - dk < side) continue;
                    var rises = 0f;
                    for (var (x, z) = (i, k); x + di >= 0 && x + di < side && z + dk >= 0 && z + dk < side; x += di, z += dk)
                    {
                        var up = of[x + di, z + dk] - of[x, z];
                        rises = up > step * 1.05f ? rises + up : 0;
                        worst = Math.Max(worst, rises);
                    }
                }
        }
        return worst;
    }

    private static readonly (int, int)[] s_ways = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)];

    private static float Flat(Vector3 off) => off.X * off.X + off.Z * off.Z;
    private static float Half(float radius, Vector3 off) => MathF.Sqrt(Math.Max(radius * radius - Flat(off), 0));
}
