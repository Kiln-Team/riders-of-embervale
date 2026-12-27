// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One of those her fire may burn, and where they stand.</summary>
internal readonly record struct OwnFoe(EntityId Entity, Vector3 At, OwnFoeKind Kind);

/// <summary>A piece of ground that begins to burn.</summary>
internal readonly record struct OwnPatch(Vector3 At, float Yaw);

/// <summary>What a tamed dragon's fire looks at in the world. All places are metres from the same point.</summary>
internal interface IOwnFireWorld
{
    /// <summary>The height of the ground under a place; null: nobody knows.</summary>
    double? Ground(Vector3 place);
    /// <summary>Nothing solid stands between two places. Null: nobody could look in this step.</summary>
    bool? Clear(Vector3 from, Vector3 to);
    /// <summary>The first ground or wall on the way from one place to another; no place: it is free. Not known: nobody can tell in this step.</summary>
    (bool Known, Vector3? At) Meets(Vector3 from, Vector3 to);
    /// <summary>A place in somebody's base: nothing burns there.</summary>
    bool AtBase(Vector3 place);
}

/// <summary>
/// The fire of a tamed dragon: a jet out of her mouth for as long as her rider wants it, and the ground that burns where it comes down. Only whoever it is given can be hurt by it: players, their
/// animals, villagers and everything that is built are never asked for.
/// </summary>
internal sealed class OwnFire(IOwnFireWorld world)
{
    private sealed class Burnt
    {
        /// <summary>What the fire has done to them and they haven't felt yet: it comes in bites.</summary>
        internal double Owes, PaysAt;
        internal bool Clear;
        internal double LooksAt;
    }

    private readonly Dictionary<EntityId, Burnt> _burnt = [];
    private readonly List<(Vector3 At, double Until)> _patches = [];
    private double _now, _front;

    /// <summary>Metres from her mouth along the jet to the first thing in its way, though it hasn't got there yet; null: nothing within its reach.</summary>
    internal float? Meets { get; private set; }
    /// <summary>Where the jet meets the ground or a wall, once it has got there.</summary>
    internal Vector3? Lands { get; private set; }
    /// <summary>What it comes down on there.</summary>
    internal OwnStruck Struck { get; private set; }
    /// <summary>Metres the jet reaches in this step.</summary>
    internal double Reaches { get; private set; }
    /// <summary>The ground that began to burn in this step.</summary>
    internal IReadOnlyList<OwnPatch> Lit { get; private set; } = [];
    /// <summary>Nothing burns any more, and nobody.</summary>
    internal bool Out => _front <= 0 && _patches.Count == 0 && _burnt.Values.All(b => b.Owes <= 0);
    internal int Patches => _patches.Count;

    /// <param name="burns">Fire leaves her mouth.</param>
    /// <param name="mouth">Where that is.</param>
    /// <param name="jet">The way it goes, one metre long.</param>
    /// <param name="foes">Whoever is near enough and may burn.</param>
    /// <param name="marked">Whom her rider has in the mark: them it needn't meet so exactly.</param>
    /// <param name="reaches">Metres it gets from her mouth.</param>
    /// <param name="hot">How many times more it burns them than the least does. What burns on the ground is grass, and burns as grass does.</param>
    /// <returns>What it does to whom in this step.</returns>
    internal IReadOnlyList<DragonBurn> Step(double seconds, bool burns, Vector3 mouth, Vector3 jet, IReadOnlyList<OwnFoe> foes, EntityId marked = default, double reaches = OwnNumbers.ReachLeast, double hot = 1, bool leavesPatches = true)
    {
        _now += seconds;
        Lit = [];
        _patches.RemoveAll(p => p.Until <= _now);
        Goes(seconds, burns, mouth, jet, reaches, leavesPatches);

        List<DragonBurn> takes = [];
        var looks = OwnNumbers.LooksPerStep;
        foreach (var foe in foes)
        {
            var burnt = _burnt.GetValueOrDefault(foe.Entity);
            var more = marked != EntityId.None && foe.Entity == marked ? OwnNumbers.MarkedMore : 0;
            var share = (InJet(burns, mouth, jet, foe.At, more) || InSplash(foe.At, more)) && IsClear(ref burnt, foe, mouth, jet, more, ref looks) ? hot : InGrass(foe.At) ? OwnNumbers.GrassTakes : 0;
            if (share > 0 && !world.AtBase(foe.At))
            {
                burnt = _burnt.TryGetValue(foe.Entity, out var known) ? known : _burnt[foe.Entity] = new();
                if (burnt.Owes <= 0 && _now >= burnt.PaysAt) burnt.PaysAt = _now + OwnNumbers.Bites;
                burnt.Owes += share * OwnNumbers.Burns(foe.Kind) * seconds;
            }
            if (burnt is not { Owes: > 0 } || _now < burnt.PaysAt) continue;
            takes.Add(new(foe.Entity, burnt.Owes));
            (burnt.Owes, burnt.PaysAt) = (0, _now + OwnNumbers.Bites);
        }
        // Whoever is gone feels nothing any more.
        if (_burnt.Count > 0)
            foreach (var gone in _burnt.Keys.Where(k => !foes.Any(f => f.Entity == k)).ToArray()) _burnt.Remove(gone);
        return takes;
    }

    /// <summary>How far the jet has come, where it comes down, and the ground that catches fire there.</summary>
    private void Goes(double seconds, bool burns, Vector3 mouth, Vector3 jet, double reaches, bool leavesPatches)
    {
        if (!burns)
        {
            (_front, Meets, Lands, Reaches) = (0, null, null, 0);
            return;
        }
        _front = Math.Min(reaches, _front + OwnNumbers.JetSpeed * seconds);
        // Where nobody can look now it is as it was.
        if (world.Meets(mouth, mouth + jet * (float)reaches) is { Known: true } met) Meets = met.At is { } there ? (there - mouth).Length() : null;
        Reaches = Meets is { } meets ? Math.Min(meets, _front) : _front;
        Lands = Meets is { } far && _front >= far ? mouth + jet * far : null;
        if (!leavesPatches || Lands is not { } at) return;
        // Ground burns on; a wall doesn't.
        var ground = world.Ground(at + Vector3.UnitY * 0.6f);
        Struck = ground is { } high && Math.Abs(high - at.Y) <= 1.5 ? OwnStruck.Ground : OwnStruck.Wall;
        if (Struck == OwnStruck.Wall || _patches.Count >= OwnNumbers.MostPatches || _patches.Any(p => DragonPrey.Flat(p.At - at) < OwnNumbers.PatchEvery) || world.AtBase(at)) return;
        at.Y = (float)ground!.Value;
        _patches.Add((at, _now + DragonNumbers.StripBurns));
        Lit = [new(at, MathF.Atan2(jet.X, jet.Z))];
    }

    private bool InJet(bool burns, Vector3 mouth, Vector3 jet, Vector3 feet, double more)
    {
        if (!burns) return false;
        if (Lands is { } at && DragonPrey.Flat(feet - at) <= OwnNumbers.PatchWide && Math.Abs(feet.Y - at.Y) <= OwnNumbers.SplashHigh) return true;
        var off = feet + new Vector3(0, (float)OwnNumbers.FoeHigh, 0) - mouth;
        var on = Vector3.Dot(off, jet);
        if (on < 0 || on > Reaches + OwnNumbers.FoeHigh) return false;
        return (off - jet * on).Length() <= double.Lerp(OwnNumbers.JetWideFirst, OwnNumbers.JetWide, Math.Min(1, on / OwnNumbers.JetWidens)) + OwnNumbers.FoeWide + more;
    }

    private bool InSplash(Vector3 feet, double more) => Lands is { } at && (Middle(feet) - at).Length() <= OwnNumbers.SplashWide + more;

    private static Vector3 Middle(Vector3 feet) => feet + new Vector3(0, (float)OwnNumbers.FoeHigh, 0);

    private bool InGrass(Vector3 feet)
    {
        foreach (var (at, _) in _patches)
            if (DragonPrey.Flat(feet - at) <= OwnNumbers.PatchWide && Math.Abs(feet.Y - at.Y) <= OwnNumbers.SplashHigh) return true;
        return false;
    }

    /// <summary>Nobody burns through a wall because nobody could look: that is asked again in the next step, for as long as the jet is there.</summary>
    private bool IsClear(ref Burnt? burnt, in OwnFoe foe, Vector3 mouth, Vector3 jet, double more, ref int looks)
    {
        burnt ??= _burnt[foe.Entity] = new() { LooksAt = _now };
        if (_now < burnt.LooksAt || looks <= 0) return burnt.Clear;
        looks--;
        if (world.Clear(mouth, Middle(foe.At)) is not { } clear) return false;
        // What the jet itself doesn't reach its splash may.
        if (!clear && InSplash(foe.At, more))
        {
            if (looks <= 0) return burnt.Clear;
            looks--;
            if (world.Clear(Lands!.Value - jet * OwnNumbers.SplashBack + Vector3.UnitY * OwnNumbers.SplashUp, Middle(foe.At)) is not { } splashed) return false;
            clear = splashed;
        }
        (burnt.Clear, burnt.LooksAt) = (clear, _now + OwnNumbers.ClearFor);
        return clear;
    }
}
