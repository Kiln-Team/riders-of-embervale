// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the felling asks the world.</summary>
internal interface IOwnTreesWorld
{
    /// <summary>What reaches into that box and can be bumped into, each shape for itself, over some steps.</summary>
    IHuntLook Around(WorldPosition min, WorldPosition max);
    /// <summary>How high the ground is below a place, from high up too; null: nobody can tell.</summary>
    double? Ground(WorldPosition below) => null;
    /// <summary>Where that thing stands; null: nobody can tell.</summary>
    WorldPosition? Stands(EntityId tree) => null;
    /// <summary>Whose the land is a tree stands on.</summary>
    OwnLand Whose(EntityId rider, WorldPosition foot);
    /// <summary>It falls, if it is one that may.</summary>
    /// <param name="rider">In whose name; nobody: in the dragon's own, and nobody gets its wood.</param>
    /// <param name="planted">One that somebody planted may.</param>
    /// <param name="burnt">Her fire did it: it leaves no wood.</param>
    bool Fells(EntityId dragon, EntityId rider, EntityId tree, bool planted, bool burnt);
    /// <summary>One goes down, for everybody near to see by what.</summary>
    /// <param name="at">On its trunk: where she strikes it, or the middle of its flames.</param>
    /// <param name="way">The way she flies, one metre long; nothing: her fire did it.</param>
    /// <param name="size">1: as large as it is made.</param>
    /// <param name="after">Seconds until she is there.</param>
    void Shows(WorldPosition at, Vector3 way, float size, double after) { }
    /// <summary>A ride is over in which she met trees, or a wild one's visit (nobody).</summary>
    void Felled(EntityId rider, in OwnFelled came) { }
}

/// <summary>What came of the trees of one ride: how many her body and her fire brought down, how many stand because of whose the land is, how many because they are something else, and how many never had their turn.</summary>
internal readonly record struct OwnFelled(int ByBody, int ByFire, int Spared, int NoTree, int Late);

/// <summary>
/// The trees a dragon brings down: those her body goes into, a moment before it does, and those in her fire. It only says which and when; how one falls is the game's own. A tamed one without a rider
/// fells none, and in a base both do only where the server says so. Where nobody can tell what stands there, nothing falls.
/// </summary>
internal sealed class OwnTrees(IOwnTreesWorld world)
{
    /// <summary>A trunk, or a piece of a crown.</summary>
    private readonly record struct Part(EntityId Tree, Vector3 Min, Vector3 Max);

    /// <summary>Where one stands and how high it is.</summary>
    private readonly record struct Stands(WorldPosition Foot, float High);

    /// <summary>A piece of land whose trees are known. Its places are metres from its middle.</summary>
    private sealed class Land(WorldPosition min, WorldPosition max, double at, int step)
    {
        private const float Cell = 16;
        internal readonly WorldPosition Min = min, Max = max, Middle = new((min.X + max.X) / 2, (min.Y + max.Y) / 2, (min.Z + max.Z) / 2);
        internal readonly double At = at;
        internal readonly int Step = step;
        private readonly Dictionary<(int, int), List<Part>> _cells = [];
        /// <summary>Where one stands, the lowest of its parts, and how high it is.</summary>
        internal readonly Dictionary<EntityId, Stands> Of = [];

        internal Vector3 Off(WorldPosition place) => new((float)(place.X - Middle.X), (float)(place.Y - Middle.Y), (float)(place.Z - Middle.Z));

        internal void Takes(in HuntSolid solid)
        {
            Part part = new(solid.One, Off(solid.Min), Off(solid.Max));
            var had = Of.TryGetValue(solid.One, out var stands);
            var foot = had && stands.Foot.Y <= solid.Min.Y ? stands.Foot : new((solid.Min.X + solid.Max.X) / 2, solid.Min.Y, (solid.Min.Z + solid.Max.Z) / 2);
            Of[solid.One] = new(foot, (float)(Math.Max(had ? stands.Foot.Y + stands.High : solid.Max.Y, solid.Max.Y) - foot.Y));
            for (var x = In(part.Min.X); x <= In(part.Max.X); x++)
                for (var z = In(part.Min.Z); z <= In(part.Max.Z); z++)
                {
                    if (!_cells.TryGetValue((x, z), out var there)) _cells[(x, z)] = there = [];
                    there.Add(part);
                }
        }

        private static int In(float at) => (int)MathF.Floor(at / Cell);

        /// <summary>All that may reach into that box; a wide one can come twice.</summary>
        internal void Near(Vector3 min, Vector3 max, List<Part> into)
        {
            into.Clear();
            for (var x = In(min.X); x <= In(max.X); x++)
                for (var z = In(min.Z); z <= In(max.Z); z++)
                    if (_cells.TryGetValue((x, z), out var there))
                        foreach (var part in there)
                            if (part.Max.X >= min.X && part.Min.X <= max.X && part.Max.Y >= min.Y && part.Min.Y <= max.Y && part.Max.Z >= min.Z && part.Min.Z <= max.Z) into.Add(part);
        }

        internal bool Covers(WorldPosition from, WorldPosition to, double beside) =>
            Math.Min(from.X, to.X) - beside >= Min.X && Math.Max(from.X, to.X) + beside <= Max.X && Math.Min(from.Z, to.Z) - beside >= Min.Z && Math.Max(from.Z, to.Z) + beside <= Max.Z;
    }

    /// <summary>One dragon with somebody on her, or a wild one.</summary>
    private sealed class Her(EntityId dragon, EntityId rider, double reaches, double speed)
    {
        internal readonly EntityId Dragon = dragon, Rider = rider;
        /// <summary>So far her fire goes at most, and so fast, metres a second.</summary>
        internal readonly double Reaches = reaches, Speed = speed;
        /// <summary>How far her fire has come out of her mouth.</summary>
        internal double Front;
        /// <summary>Seconds since somebody went over what stands in it.</summary>
        internal double Looked;
        internal OwnBreath? Breath;
        internal DragonBody? Body;
        internal (float Size, Vector3 Velocity)? Goes;
        internal ulong TouchedIn;
        /// <summary>What burns or was struck, and when it falls, though not before that step. <c>Way</c> is from where the blow came; nothing: her fire did it.</summary>
        internal readonly Dictionary<EntityId, (double When, int Step, Stands One, Vector3 Way, bool WildOnly)> Burns = [];
        /// <summary>What she flew into though no look had known it: where it stands, and since when it is known.</summary>
        internal readonly Dictionary<EntityId, (double At, int Step, WorldPosition Foot)> Met = [];
        /// <summary>So many may fall now.</summary>
        internal double May = OwnNumbers.TreesAtOnce;
        internal OwnFelled Came;
    }

    private readonly Dictionary<EntityId, Her> _rides = [];
    private readonly List<Land> _lands = [];
    /// <summary>Those a new look has taken the place of. They still say what has been known for longer, until the new one can.</summary>
    private readonly List<(Land Land, double At, int Step)> _before = [];
    /// <summary>What has been dealt with, and until when nobody asks about it again.</summary>
    private readonly Dictionary<EntityId, double> _done = [];
    private readonly List<Part> _near = [];
    private (WorldPosition Min, WorldPosition Max, IHuntLook Look)? _looks;
    private double _now;
    private int _step;
    /// <summary>So many may still fall in this step, and so many may be asked about, whosever dragon it is.</summary>
    private int _falls, _asks;

    /// <summary>The names the game has for what one would call a tree; those with fruit to be picked, branches one picks up by hand, the roots that give skill points and what somebody planted are something else.</summary>
    internal static bool IsTree(string name)
    {
        if (name.Contains("SkillPoint", StringComparison.OrdinalIgnoreCase) || name.Contains("Well_Core", StringComparison.OrdinalIgnoreCase) || name.Contains("Planted", StringComparison.OrdinalIgnoreCase)
            || name.Contains("_harvest", StringComparison.OrdinalIgnoreCase) || name.Contains("branch", StringComparison.OrdinalIgnoreCase) || name.Contains("InstantLoot", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (var part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
            foreach (var word in s_words)
                if (part.StartsWith(word, StringComparison.OrdinalIgnoreCase) || part.EndsWith(word, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static readonly string[] s_words = ["Tree", "Trees", "Palm", "Mountainpine", "Bananaplant", "Bambooplant", "Cactus", "Yucca"];
    private readonly Dictionary<string, bool> _named = new(StringComparer.Ordinal);

    /// <summary>What may fall here, by its name: trees, and for a wild one's blows rocks too.</summary>
    internal Func<string, bool> Counts { get; set; } = IsTree;

    /// <summary>A rock that stands on the land, and no vein of anything one mines.</summary>
    internal static bool IsRock(string name)
    {
        // What is made and set down is no rock, but for the land's own stones, which the game keeps as such things.
        if (name.StartsWith("Prop_", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("Prop_Destructible_Resource_Stone", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("Planted", StringComparison.OrdinalIgnoreCase)) return false;
        var rock = false;
        foreach (var part in name.Split('_', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Equals("ore", StringComparison.OrdinalIgnoreCase) || part.StartsWith("Ore", StringComparison.Ordinal) || part.EndsWith("Ore", StringComparison.Ordinal)) return false;
            foreach (var word in s_mined)
                if (part.StartsWith(word, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var word in s_rocks)
                rock |= part.StartsWith(word, StringComparison.OrdinalIgnoreCase) || part.EndsWith(word, StringComparison.OrdinalIgnoreCase);
        }
        return rock;
    }

    private static readonly string[] s_rocks = ["Rock", "Rocks", "Stone", "Stones", "Boulder", "Boulders"];
    private static readonly string[] s_mined = ["Vein", "Copper", "Tin", "Iron", "Silver", "Gold", "Salt", "Flint", "Crystal", "Quartz", "Sulfur", "Coal", "Obsidian", "Amber", "Fossil", "SkillPoint"];

    /// <summary>Has a look at what stands between two corners, unless one goes on already: for whoever strikes without flying or breathing.</summary>
    internal void Looks(WorldPosition min, WorldPosition max) => _looks ??= (min, max, world.Around(min, max));

    /// <summary>What is known to reach into that circle falls after so many seconds: a wild one's blow comes down there, or her fire.</summary>
    /// <param name="burnt">Of her fire.</param>
    internal void Breaks(EntityId dragon, WorldPosition at, float radius, double after, bool burnt, bool wildOnly = false)
    {
        if (!_rides.TryGetValue(dragon, out var her)) return;
        foreach (var land in _lands)
        {
            if (!land.Covers(at, at, radius)) continue;
            var middle = land.Off(at);
            var round = new Vector3(radius, radius + 4, radius);
            land.Near(middle - round, middle + round, _near);
            foreach (var part in _near)
            {
                if (her.Burns.ContainsKey(part.Tree) || _done.ContainsKey(part.Tree) || her.Burns.Count >= OwnNumbers.TreesBurn) continue;
                var off = middle - Vector3.Clamp(middle, part.Min, part.Max);
                if (off.X * off.X + off.Z * off.Z > radius * radius) continue;
                var (when, one) = (_now + after, land.Of[part.Tree]);
                // Away from the blow.
                var away = land.Off(one.Foot) - middle;
                away = (away with { Y = 0 }).LengthSquared() > 0.01f ? Vector3.Normalize(away with { Y = 0 }) : Vector3.UnitZ;
                var way = burnt ? Vector3.Zero : away;
                her.Burns[part.Tree] = MayAsk(part.Tree, one.Foot) ? (when, 0, one, way, wildOnly) : (Math.Max(when, _now + OwnNumbers.TreeKnown), _step + OwnNumbers.TreeKnownSteps, one, way, wildOnly);
            }
            // The newest look says it.
            return;
        }
    }

    internal void Begins(EntityId dragon, EntityId rider) => _rides[dragon] = new(dragon, rider, OwnNumbers.ReachMost, OwnNumbers.JetSpeed);

    /// <summary>A wild one is there.</summary>
    internal void Comes(EntityId dragon) => _rides[dragon] = new(dragon, EntityId.None, DragonNumbers.JetReaches, DragonNumbers.JetReaches / DragonNumbers.FireFalls);

    /// <summary>They are off her, or she is gone.</summary>
    internal void Ends(EntityId dragon)
    {
        if (_rides.Remove(dragon, out var her) && her.Came != default) world.Felled(her.Rider, her.Came);
    }

    internal void Ended(EntityId rider)
    {
        foreach (var (dragon, her) in _rides.ToArray())
            if (her.Rider == rider) Ends(dragon);
    }

    internal void Reset()
    {
        _rides.Clear();
        _lands.Clear();
        _before.Clear();
        _done.Clear();
        _named.Clear();
        _looks = null;
    }

    /// <summary>Somebody has looked at what stands on a piece of land: its trees are known then.</summary>
    internal void Knows(WorldPosition min, WorldPosition max, IReadOnlyList<HuntSolid> all)
    {
        Land land = new(min, max, _now, _step);
        foreach (var solid in all)
        {
            if (solid.One == EntityId.None) continue;
            if (!_named.TryGetValue(solid.Name, out var tree)) _named[solid.Name] = tree = Counts(solid.Name);
            if (tree) land.Takes(solid);
        }
        // What the new one covers whole it knows better, but for how long that has been known.
        _lands.RemoveAll(l =>
        {
            if (l.Min.X < min.X || l.Max.X > max.X || l.Min.Z < min.Z || l.Max.Z > max.Z) return false;
            _before.Add((l, _now, _step));
            return true;
        });
        _lands.Insert(0, land);
        if (_lands.Count > OwnRules.MostOut * 2) _lands.RemoveAt(_lands.Count - 1);
    }

    /// <summary>Where she is in this step.</summary>
    internal void Sees(EntityId dragon, in DragonBody body)
    {
        if (_rides.TryGetValue(dragon, out var her)) her.Body = body;
    }

    /// <summary>And what she was told to do in it.</summary>
    internal void Flies(EntityId dragon, float size, Vector3 velocity)
    {
        if (_rides.TryGetValue(dragon, out var her)) her.Goes = (size, velocity);
    }

    internal void Breathes(EntityId dragon, OwnBreath? now)
    {
        if (_rides.TryGetValue(dragon, out var her)) her.Breath = now;
    }

    internal void Step(double seconds, FireDestroys destroys)
    {
        _now += seconds;
        _step++;
        if (_rides.Count == 0 || destroys == FireDestroys.Nothing)
        {
            _looks = null;
            _lands.Clear();
            _before.Clear();
            foreach (var her in _rides.Values)
            {
                her.Burns.Clear();
                her.Met.Clear();
            }
            return;
        }
        _lands.RemoveAll(l => _now - l.At > OwnNumbers.TreesGood);
        _before.RemoveAll(b => Long(b.At, b.Step));
        if (_done.Count > 0)
            foreach (var over in _done.Where(d => d.Value <= _now).Select(d => d.Key).ToArray()) _done.Remove(over);
        if (_looks is { } look && look.Look.Next() is { } all)
        {
            _looks = null;
            Knows(look.Min, look.Max, all);
        }
        (_falls, _asks) = (OwnNumbers.TreesAStep, OwnNumbers.TreesAsked);
        foreach (var her in _rides.Values)
        {
            her.May = Math.Min(OwnNumbers.TreesAtOnce, her.May + OwnNumbers.TreesASecond * seconds);
            if (her is { Goes: { } goes, Body: { } body }) Strikes(her, body, goes.Size, goes.Velocity, destroys);
            (her.Goes, her.Body) = (null, null);
            Fires(her, seconds);
            Falls(her, destroys);
        }
    }

    // ------------------------------------------------------------------------------------------------------------- her body

    private void Strikes(Her her, in DragonBody body, float size, Vector3 velocity, FireDestroys destroys)
    {
        var speed = velocity.Length();
        var way = Vector3.Normalize(speed > 0.1f ? velocity : Vector3.Transform(Vector3.UnitZ, body.Attitude));
        // What it really touched it need not look for, if the world can say where it stands.
        if (body.Against is { IsNone: false } against && body.Met is { } met && met.Step != her.TouchedIn)
        {
            her.TouchedIn = met.Step;
            if (met.Hits >= OwnNumbers.FellsFrom && !_done.ContainsKey(against) && world.Stands(against) is { } foot)
            {
                if (MayAsk(against, foot, OwnNumbers.TreeMet))
                {
                    her.Met.Remove(against);
                    Meets(against, foot);
                }
                else if (!her.Met.TryGetValue(against, out var had) || had.Foot.DistanceTo(foot) >= 1)
                    her.Met[against] = (_now, _step, foot);
            }
        }
        if (her.Met.Count > 0)
            foreach (var (one, (at, step, stood)) in her.Met.ToArray())
                if ((Long(at, step) || MayAsk(one, stood, OwnNumbers.TreeMet)) && her.Met.Remove(one)
                    && !_done.ContainsKey(one) && world.Stands(one) is { } now && now.DistanceTo(stood) < 1)
                    Meets(one, now);
        // A look takes seconds: it is known what stands about before she is down there, while she still stands on it, and wherever her fire reaches it.
        // From high up the game itself doesn't say how high.
        var over = body.OverGround ?? (world.Ground(body.Feet) is { } ground ? body.Feet.Y - ground : 0);
        if (over + Math.Min(0, velocity.Y) * OwnNumbers.TreesSoon > Math.Max(her.Reaches, OwnNumbers.TreesBelow)) return;
        var moves = speed >= OwnNumbers.FellsFrom;
        if (LandAt(body.Feet, HuntTrap.At(body.Feet, velocity * (float)OwnNumbers.TreesSoon), 20 * size, moves) is not { } land || !moves || over > OwnNumbers.TreesBelow) return;
        var ahead = velocity * (float)OwnNumbers.FellsAhead;

        var attitude = body.Attitude;
        var turns = land.Off(body.Feet) + Vector3.Transform(DragonNumbers.Turns * size, attitude);
        Vector3 Of(Vector3 off) => turns + Vector3.Transform(off * size, attitude);
        var (tail, nose) = (Of(OwnNumbers.FellsTail), Of(OwnNumbers.FellsNose));
        var wings = speed >= OwnNumbers.WingsFellFrom || velocity.Y <= -OwnNumbers.FellsFrom;
        var (left, right) = (Of(new(-OwnNumbers.FellsWing, 0, 0)), Of(new(OwnNumbers.FellsWing, 0, 0)));
        var thick = new Vector3(OwnNumbers.FellsBody * size);
        var (min, max) = (Vector3.Min(Vector3.Min(tail, nose), Vector3.Min(left, right)) - thick, Vector3.Max(Vector3.Max(tail, nose), Vector3.Max(left, right)) + thick);
        land.Near(Vector3.Min(min, min + ahead), Vector3.Max(max, max + ahead), _near);
        if (_near.Count == 0) return;
        // What stands in the way of her body comes first: that would stop her.
        Takes(tail, nose, OwnNumbers.FellsBody * size, 1);
        if (wings) Takes(left, right, OwnNumbers.FellsArm * size, 2);

        void Takes(Vector3 from, Vector3 to, float within, double needs)
        {
            var steps = Math.Max(1, (int)MathF.Ceiling(ahead.Length() / OwnNumbers.FellsEvery));
            foreach (var part in _near)
            {
                if (her.May < needs || _falls <= 0 || _asks <= 0) return;
                if (_done.ContainsKey(part.Tree)) continue;
                for (var i = 0; i <= steps; i++)
                {
                    var (off, on) = Apart(from + ahead * i / steps, to + ahead * i / steps, part.Min, part.Max);
                    if (off > within) continue;
                    var one = land.Of[part.Tree];
                    if (!MayAsk(part.Tree, one.Foot)) break;
                    // On its trunk, as high as she is.
                    var high = land.Middle.Y + float.Lerp(from.Y, to.Y, on) + ahead.Y * i / steps;
                    if (Fell(her, part.Tree, one.Foot, destroys, fire: false))
                        Crashes(one.Foot with { Y = Math.Clamp(high, one.Foot.Y + Math.Min(OwnNumbers.TreeStruck, one.High / 2), one.Foot.Y + one.High) }, OwnNumbers.FellsAhead * i / steps);
                    break;
                }
            }
        }

        void Meets(EntityId one, WorldPosition foot)
        {
            if (Fell(her, one, foot, destroys, fire: false)) Crashes(HuntTrap.At(foot, new(0, DragonNumbers.Hangs * size, 0)), 0);
        }

        void Crashes(WorldPosition at, double after) => world.Shows(at, way, DragonFeel.Weight(size), after);
    }

    // ------------------------------------------------------------------------------------------------------------- her fire

    /// <summary>What stands in the jet, or where it comes down, has caught fire.</summary>
    private void Fires(Her her, double seconds)
    {
        if (her.Breath is not { Burns: true } breath)
        {
            (her.Front, her.Looked) = (0, OwnNumbers.TreesLooked);
            return;
        }
        her.Front = Math.Min(Math.Min(her.Reaches, breath.Reach), her.Front + her.Speed * seconds);
        if ((her.Looked += seconds) < OwnNumbers.TreesLooked) return;
        her.Looked = 0;
        var reaches = (float)Math.Min(her.Front, breath.Meets ?? double.PositiveInfinity);
        var end = HuntTrap.At(breath.Mouth, breath.Way * reaches);
        if (LandAt(breath.Mouth, HuntTrap.At(breath.Mouth, breath.Way * (float)Math.Min(her.Reaches, breath.Reach)), OwnNumbers.SplashWide, true) is not { } land) return;
        var (from, to) = (land.Off(breath.Mouth), land.Off(end));
        var lands = breath.Meets is { } meets && her.Front >= meets;
        var round = new Vector3((float)(lands ? OwnNumbers.SplashWide : OwnNumbers.JetWide));
        land.Near(Vector3.Min(from, to) - round, Vector3.Max(from, to) + round, _near);
        foreach (var part in _near)
        {
            if (her.Burns.ContainsKey(part.Tree) || _done.ContainsKey(part.Tree) || her.Burns.Count >= OwnNumbers.TreesBurn) continue;
            var (off, on) = Apart(from, to, part.Min, part.Max);
            var wide = double.Lerp(OwnNumbers.JetWideFirst, OwnNumbers.JetWide, Math.Min(1, on * reaches / OwnNumbers.JetWidens));
            if (off > wide && !(lands && Apart(to, to, part.Min, part.Max).Off <= OwnNumbers.SplashWide)) continue;
            // By the tree, never by chance: some go at once, others stand a moment longer.
            var late = (part.Tree.Value * 0x9E3779B97F4A7C15UL >> 40) / (double)(1 << 24);
            var (when, one) = (_now + double.Lerp(OwnNumbers.TreeFallsFirst, OwnNumbers.TreeFallsLast, late), land.Of[part.Tree]);
            her.Burns[part.Tree] = MayAsk(part.Tree, one.Foot) ? (when, 0, one, Vector3.Zero, false) : (Math.Max(when, _now + OwnNumbers.TreeKnown), _step + OwnNumbers.TreeKnownSteps, one, Vector3.Zero, false);
        }
    }

    private void Falls(Her her, FireDestroys destroys)
    {
        if (her.Burns.Count == 0) return;
        foreach (var (tree, (when, step, one, way, wildOnly)) in her.Burns.OrderBy(b => b.Value.When).ToArray())
        {
            if (when > _now) break;
            if (step > _step) continue;
            if (_now > when + OwnNumbers.TreeLate) her.Came = her.Came with { Late = her.Came.Late + 1 };
            // One turn stays free for what stands in the way of her body.
            else if (her.May < 2 || _falls <= 0 || _asks <= 0) break;
            else if (!_done.ContainsKey(tree) && Fell(her, tree, one.Foot, wildOnly ? FireDestroys.WildAndRuins : destroys, fire: way == Vector3.Zero))
                world.Shows(HuntTrap.At(one.Foot, new(0, Math.Min(one.High * 0.4f, way == Vector3.Zero ? OwnNumbers.TreeBurnsAt : OwnNumbers.TreeStruck), 0)), way, Math.Clamp(one.High / OwnNumbers.TreeBurnsHigh, 0.6f, 1.6f), 0);
            her.Burns.Remove(tree);
        }
    }

    // ---------------------------------------------------------------------------------------------------------- what they share

    /// <summary>So long that one may ask about what is known since then (<see cref="OwnNumbers.TreeKnown"/>).</summary>
    private bool Long(double at, int step) => _now - at >= OwnNumbers.TreeKnown && _step - step >= OwnNumbers.TreeKnownSteps;

    /// <summary>Whether that one has been known for so long, at that place: the game gives the number of one that is gone to a new one elsewhere.</summary>
    private bool MayAsk(EntityId tree, WorldPosition at, double within = 1)
    {
        foreach (var land in _lands)
            if (Says(land)) return true;
        foreach (var before in _before)
            if (Says(before.Land)) return true;
        return false;

        bool Says(Land land) => Long(land.At, land.Step) && land.Of.TryGetValue(tree, out var one) && one.Foot.DistanceTo(at) < within;
    }

    /// <returns>It falls.</returns>
    private bool Fell(Her her, EntityId tree, WorldPosition foot, FireDestroys destroys, bool fire)
    {
        if (_done.ContainsKey(tree)) return false;
        _asks--;
        // Asked for once, whatever comes of it: the game takes a step or two to fell it, and somebody else's won't be hers in a moment.
        _done[tree] = _now + OwnNumbers.TreeDone;
        var whose = world.Whose(her.Rider, foot);
        // Kiln itself asks nobody's leave for a wild one's blow (Harvesting.HitWith): it is asked for here, before every one, for her body and for her fire.
        if (whose == OwnLand.Spared || whose == OwnLand.Theirs && destroys != FireDestroys.AlsoBases)
        {
            her.Came = her.Came with { Spared = her.Came.Spared + 1 };
            return false;
        }
        var fell = world.Fells(her.Dragon, her.Rider, tree, planted: whose == OwnLand.Theirs, burnt: fire);
        if (fell) (her.May, _falls) = (her.May - 1, _falls - 1);
        her.Came = !fell ? her.Came with { NoTree = her.Came.NoTree + 1 } : fire ? her.Came with { ByFire = her.Came.ByFire + 1 } : her.Came with { ByBody = her.Came.ByBody + 1 };
        return fell;
    }

    /// <summary>The land there, if it is known; else a look at it begins, unless one goes on already.</summary>
    /// <param name="renews">Not good enough if it is old.</param>
    private Land? LandAt(WorldPosition from, WorldPosition to, double beside, bool renews)
    {
        Land? known = null;
        foreach (var land in _lands)
            if (land.Covers(from, to, beside))
            {
                if (!renews || _now - land.At < OwnNumbers.TreesRenew) return land;
                known ??= land;
            }
        if (_looks is null)
        {
            // As far ahead as she herself is still well in it: so it lasts longest.
            var ahead = Math.Min(1, (OwnNumbers.TreesWide - 60) / Math.Max(1, from.DistanceTo(to)));
            WorldPosition middle = new(double.Lerp(from.X, to.X, ahead), double.Lerp(from.Y, to.Y, ahead), double.Lerp(from.Z, to.Z, ahead));
            Vector3 round = new(OwnNumbers.TreesWide, OwnNumbers.TreesHigh, OwnNumbers.TreesWide);
            var (min, max) = (HuntTrap.At(middle, -round), HuntTrap.At(middle, round));
            _looks = (min, max, world.Around(min, max));
        }
        if (known is not null) return known;
        // Where she is now may be known though not all of what comes.
        foreach (var land in _lands)
            if (land.Covers(from, from, beside)) return land;
        return null;
    }

    /// <summary>How far a line is from a box, and where on the line that is, from 0 to 1.</summary>
    internal static (float Off, float On) Apart(Vector3 from, Vector3 to, Vector3 min, Vector3 max)
    {
        var along = to - from;
        float Off(float on) => Vector3.Distance(from + along * on, Vector3.Clamp(from + along * on, min, max));
        // Along the line it only comes nearer and then goes away again, so each look leaves two thirds of it.
        var (low, high) = (0f, along == Vector3.Zero ? 0f : 1f);
        for (var i = 0; i < 14 && low < high; i++)
        {
            var (a, b) = (low + (high - low) / 3, high - (high - low) / 3);
            if (Off(a) <= Off(b)) high = b;
            else low = a;
        }
        var mean = (low + high) / 2;
        return (Off(mean), mean);
    }
}
