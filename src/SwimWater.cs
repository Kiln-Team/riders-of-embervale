// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary><c>handling.water.wake</c>: where the water's face cuts an animal that swims, in metres from its middle.</summary>
/// <param name="Half">Half its width there.</param>
/// <param name="Chest">So far ahead its chest pushes the water.</param>
/// <param name="Rump">So far behind it ends: at its rump, or at the tip of a tail that lies on the water.</param>
/// <param name="Push">Where a push of its strokes stirs the water, ahead of its middle or below 0 behind it. As far back as it ends, that is its tail; anywhere else its legs, by turns.</param>
internal sealed record SwimShape(double Half, double Chest, double Rump, double Push)
{
    internal static SwimShape? Read(MountPart water)
    {
        if (water.Find("wake") is not { } wake) return null;
        var shape = new SwimShape(wake.Number("half"), wake.Number("chest"), wake.Number("rump"), wake.Number("push", 0));
        if (shape is not { Half: > 0, Chest: > 0, Rump: > 0 }) throw water.Wrong("wake", "needs a half width, a chest and a rump over 0");
        if (shape.Push > shape.Chest || shape.Push < -shape.Rump) throw wake.Wrong("push", "isn't between its rump and its chest");
        return shape;
    }
}

/// <summary>What the water around one animal has to know at a picture.</summary>
/// <param name="At">On the water's face over its feet, turned as its body is (<paramref name="Turn"/>).</param>
/// <param name="Speed">Metres per second ahead.</param>
/// <param name="Turns">How hard its way bends: -1 left to 1 right.</param>
/// <param name="Share">How much of it all is shown, 0 to 1.</param>
/// <param name="Push">How hard it pushes now, below 0 with its left.</param>
internal readonly record struct WaterWord(WorldPosition At, Quaternion Turn, double Speed, double Turns, double Share, double Push);

/// <summary>How one animal goes over the water, by where this screen draws it.</summary>
internal sealed class SwimMotion
{
    /// <summary>Metres between two pictures that are no swimming: it was moved.</summary>
    private const double Jump = 8;
    /// <summary>Seconds over which its speed, the bend of its way and the turn of its body are taken.</summary>
    private const double Calm = 0.15, CalmBend = 0.25, CalmTurn = 0.1;
    /// <summary>Degrees each second that are the hardest turn, and the speed under which it has no way that could bend.</summary>
    internal const double Hardest = 50, Slowest = 1;
    /// <summary>It lies on the water while it goes up or down no faster than this, and is no deeper than <see cref="Under"/> below where it lay. The water itself may fall by <see cref="Falls"/> m/s.</summary>
    private const double Dives = 1, Under = 0.4, Falls = 0.25;
    /// <summary>And it lies there only after so many seconds without: one that jumps in goes down and comes up again.</summary>
    private const double Settles = 0.25;

    private double _x, _y, _z, _vx, _vy, _vz, _level = double.NaN, _way = double.NaN, _yaw = double.NaN, _when = double.NaN, _calm;

    internal double Seen => _when;
    internal double Speed { get; private set; }
    internal double Bends { get; private set; }
    /// <summary>It is on top. An animal that dives swims for the game too, and may swim level down there.</summary>
    internal bool OnTop => _when - _calm > Settles && _level - _y < Under;
    internal WorldPosition At => new(_x, _y, _z);
    internal Quaternion Turn => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)((double.IsNaN(_yaw) ? 0 : _yaw) * Math.PI / 180));

    /// <summary>One picture: where its feet are, and the line from its hips to its chest. False: nothing new.</summary>
    internal bool Step(double x, double y, double z, Vector3 along, double now)
    {
        var passed = now - _when;
        if (passed == 0) return false;
        var (mx, my, mz) = (x - _x, y - _y, z - _z);
        var yaw = along.X * along.X + along.Z * along.Z > 0.0025f ? Degrees(along.X, along.Z) : _yaw;
        if (!(passed is > 0 and < SwimWater.Forgets) || mx * mx + my * my + mz * mz > Jump * Jump)
        {
            (_vx, _vy, _vz, _level, _way, _yaw, _calm, Speed, Bends) = (0, 0, 0, double.NaN, double.NaN, yaw, now, 0, 0);
        }
        else
        {
            var share = Share(Calm);
            (_vx, _vy, _vz) = (_vx + (mx / passed - _vx) * share, _vy + (my / passed - _vy) * share, _vz + (mz / passed - _vz) * share);
            _yaw = double.IsNaN(_yaw) ? yaw : _yaw + Handling.Off(yaw, _yaw) * Share(CalmTurn);
            if (Math.Abs(_vy) >= Dives) _calm = now;
            if (!double.IsNaN(_level)) _level = Math.Max(y, _level - Falls * passed);
            else if (now - _calm > Settles) _level = y;
            // By its way and not by its body: that sways with every stroke of a tail.
            var way = _vx * _vx + _vz * _vz > Slowest * Slowest ? Degrees(_vx, _vz) : double.NaN;
            var bend = double.IsNaN(way) || double.IsNaN(_way) ? 0 : Math.Clamp(Handling.Off(way, _way) / passed / Hardest, -1, 1);
            Bends += (bend - Bends) * Share(CalmBend);
            _way = way;
            // Backwards it makes no wave at its chest.
            var (sin, cos) = double.IsNaN(_yaw) ? (0, 0) : Math.SinCos(_yaw * Math.PI / 180);
            Speed = Math.Max(0, _vx * sin + _vz * cos);
        }
        (_x, _y, _z, _when) = (x, y, z, now);
        return true;

        double Share(double calm) => 1 - Math.Exp(-passed / calm);
    }

    private static double Degrees(double x, double z) => Math.Atan2(x, z) * 180 / Math.PI;
}

/// <summary>What <see cref="SwimWater"/> needs of the game's effects. Tests put their own in its place.</summary>
internal interface ISwimPlayer
{
    /// <summary>Begins the water around one; none, if it can't be shown now.</summary>
    VfxHandle Begin(SwimShape shape, in WaterWord word);
    bool Plays(VfxHandle water);
    void Tell(VfxHandle water, in WaterWord word);
    /// <summary>Nothing new comes. What lies on the water goes by itself.</summary>
    void End(VfxHandle water);
}

/// <summary>
/// The part on a player's own game that moves the water around every animal that swims: rings at rest, a wake behind one that goes on, foam and spray when it is fast, a swirl at each
/// push (the effect <see cref="Look"/>, shaders/wake.hlsl). It goes by what this screen draws, picture by picture, and the server knows nothing of it. The game says of an animal that
/// it swims (<see cref="HorseSplash"/>), and its file where the water touches it (<see cref="SwimShape"/>). On land, under water and once it isn't drawn any more nothing runs.
/// </summary>
/// <param name="mountOf">Which animal it is; null as long as nobody knows.</param>
/// <param name="shown">The state its graph shows, and for how many seconds it has.</param>
/// <param name="presses">What moves the surface of the game's own water under it (<see cref="SwimRipples"/>); null: nothing does.</param>
/// <param name="near">Whether a place is near enough to the camera for that: the game's water moves only round the player. Null: everywhere.</param>
internal sealed class SwimWater(ISwimPlayer player, Func<EntityId, Mount?> mountOf, Func<EntityId, (uint State, double Seconds)?> shown, Action<string>? say = null, Func<double>? clock = null, IPresses? presses = null,
    Func<WorldPosition, bool>? near = null)
{
    internal const string Look = "swim-water";
    /// <summary>Seconds without a picture of it swimming after which it doesn't any more.</summary>
    internal const double Forgets = 0.25;
    /// <summary>Seconds it goes on empty: at the shore an animal swims and stands by turns.</summary>
    internal const double Rests = 0.6;
    /// <summary>What a server that wants less of the effects shows of it.</summary>
    internal const double Reduced = 0.5;
    /// <summary>Seconds until one that couldn't begin, or ended by itself, is tried again, and seconds of swimming after which it is said what the game does itself.</summary>
    private const double Again = 2, Says = 2;

    private sealed class One(Mount mount, SwimShape shape, IPresses? presses)
    {
        internal readonly Lock Gate = new();
        internal readonly SwimRipples? Ripples = presses is null ? null : new(presses, shape);
        internal readonly Mount Mount = mount;
        internal readonly SwimShape Shape = shape;
        internal readonly SwimMotion Motion = new();
        internal VfxHandle Water = VfxHandle.None;
        internal double Since = double.NaN, WantedAt = double.NegativeInfinity, TryAt = double.NegativeInfinity;
        internal uint Loop;
    }

    private readonly ConcurrentDictionary<EntityId, One> _all = new();
    private readonly ConcurrentDictionary<string, bool> _said = new();
    private volatile bool _off;

    private double Now => clock?.Invoke() ?? Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>One that swims is drawn. The game's own threads, one creature at a time.</summary>
    /// <param name="loop">What the game has noted down as its own water around it.</param>
    internal void Swims(EntityId animal, in HorseSprings.Slotted slots, uint loop)
    {
        const ulong both = 1UL << (int)Slot.Pelvis | 1UL << (int)Slot.Chest;
        if ((slots.Ready & both) != both) return;
        const double one = HorseSprings.Stance.One;
        // It is seen to by the program that makes the splashes: those go on.
        try { Swims(animal, slots.X / one, slots.Y / one, slots.Z / one, slots.All[(int)Slot.Chest].At - slots.All[(int)Slot.Pelvis].At, loop); }
        catch (Exception e) when (e is not OutOfMemoryException) { Fails(e); }
    }

    private void Fails(Exception e)
    {
        if (!_off) say?.Invoke($"No water moves around the animals that swim, until the game starts again: {e}");
        _off = true;
    }

    internal void Swims(EntityId animal, double x, double y, double z, Vector3 along, uint loop = 0)
    {
        if (_off) return;
        if (!_all.TryGetValue(animal, out var it))
        {
            if (mountOf(animal) is not { Reins.Wake: { } shape } mount) return;
            it = _all.GetOrAdd(animal, static (_, made) => new One(made.mount, made.shape, made.presses), (mount, shape, presses));
        }
        if (!Briefly.Enter(it.Gate)) return;
        try
        {
            var now = Now;
            if (!(now - it.Motion.Seen < Forgets)) it.Since = now;
            it.Loop = loop;
            // At every picture: laid at the steps of the world alone, the foam of a fast one would have gaps.
            if (!it.Motion.Step(x, y, z, along, now) || it.Water.IsNone && it.Ripples is null) return;
            var word = Word(animal, it, now);
            if (!it.Water.IsNone) player.Tell(it.Water, word);
            it.Ripples?.Drawn(word, now);
        }
        finally { it.Gate.Exit(); }
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>). An error here ends the water alone, and not the mod after some of them.</summary>
    internal void Step()
    {
        if (_all.IsEmpty) return;
        try { Goes(); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Fails(e);
            End();
        }
    }

    private void Goes()
    {
        var now = Now;
        foreach (var (id, it) in _all)
            lock (it.Gate)
            {
                var word = Word(id, it, now);
                if (word.Share > 0) it.WantedAt = now;
                it.Ripples?.Step(word.Share > 0 && near?.Invoke(word.At) == false ? word with { Share = 0 } : word, now);
                if (it.Water.IsNone)
                {
                    if (word.Share > 0 && now >= it.TryAt) (it.Water, it.TryAt) = (player.Begin(it.Shape, word), now + Again);
                    else if (now - it.Motion.Seen > Again) _all.TryRemove(new(id, it));
                }
                else if (now - it.WantedAt > Rests) End(it, word);
                else if (now >= it.TryAt)
                {
                    it.TryAt = now + Again;
                    if (!player.Plays(it.Water)) (it.Water, it.TryAt) = (VfxHandle.None, now);       // the world ended under it
                }
                // One that isn't drawn any more tells nothing by itself.
                else if (word.Share <= 0) player.Tell(it.Water, word);
                if (now - it.Since > Says && now - it.Motion.Seen < Forgets && _said.TryAdd(it.Mount.Key, true))
                    say?.Invoke($"The water around a swimming {it.Mount.Key}: ours {(it.Water.IsNone ? "isn't shown" : "is shown")}, the game's own loop is {it.Loop:x8}.");
            }
    }

    /// <summary>Stops all of it, for good.</summary>
    internal void End()
    {
        _off = true;
        foreach (var (id, it) in _all)
            lock (it.Gate)
            {
                try
                {
                    it.Ripples?.End();
                    if (!it.Water.IsNone) End(it, Word(id, it, Now));
                }
                // The others' end all the same, and this one's with the mod.
                catch (Exception e) when (e is not OutOfMemoryException) { it.Water = VfxHandle.None; }
            }
        _all.Clear();
    }

    private void End(One it, in WaterWord word)
    {
        // The wave at its chest goes on with the last speed it was told.
        player.Tell(it.Water, word with { Speed = 0, Share = 0, Push = 0 });
        player.End(it.Water);
        // Out of the water and in again: that one doesn't wait.
        (it.Water, it.TryAt) = (VfxHandle.None, double.NegativeInfinity);
    }

    private WaterWord Word(EntityId animal, One it, double now)
    {
        var (motion, reins, state) = (it.Motion, it.Mount.Reins, shown(animal));
        var amount = HorseEffects.Amount();
        // Two signs that it dives: the state of its own it has for that, and how deep it is.
        var there = !_off && amount != EffectsAmount.Off && now - motion.Seen < Forgets && motion.OnTop && !(state is { } shows && shows.State == reins.Swimmer?.Dive?.Clip);
        var at = motion.At;
        return new(at with { Y = at.Y + reins.FloatsFrom }, motion.Turn, there ? motion.Speed : 0, motion.Bends, !there ? 0 : amount == EffectsAmount.Reduced ? Reduced : 1,
            there && state is { } strokes ? reins.Strokes?.Push(strokes.State, strokes.Seconds) ?? 0 : 0);
    }
}

/// <summary>Shows the water through Kiln.Vfx, on this screen alone. It is moved by hand: hung on the animal it would have to know whose turn it gets.</summary>
internal sealed class LiveSwims(Logger log) : ISwimPlayer
{
    private bool _said;

    public VfxHandle Begin(SwimShape shape, in WaterWord word)
    {
        try
        {
            if (!Vfx.Available || !Vfx.MoveAvailable) return VfxHandle.None;
            var first = new VfxParams().Set("number0", (float)word.Speed).Set("number1", (float)word.Turns).Set("number2", (float)shape.Half).Set("number3", (float)shape.Chest)
                .Set("number4", (float)shape.Rump).Set("number5", (float)word.Share).Set("number6", (float)word.Push).Set("number7", (float)shape.Push);
            return Vfx.PlayAt(HorseLooks.Id(SwimWater.Look), word.At, word.Turn, 1, first, Vfx.UntilStopped);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (!_said) log.Info($"The water around an animal that swims is not drawn: {e.Message}");
            _said = true;
            return VfxHandle.None;
        }
    }

    public bool Plays(VfxHandle water) => Vfx.IsPlaying(water);

    public void Tell(VfxHandle water, in WaterWord word)
    {
        Vfx.Move(water, word.At, word.Turn);
        Vfx.Set(water, "number0", (float)word.Speed);
        Vfx.Set(water, "number1", (float)word.Turns);
        Vfx.Set(water, "number5", (float)word.Share);
        Vfx.Set(water, "number6", (float)word.Push);
    }

    public void End(VfxHandle water) => Vfx.Stop(water);
}
